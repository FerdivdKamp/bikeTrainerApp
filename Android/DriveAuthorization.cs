using Android.App;
using Android.Content;
using Android.Gms.Auth.Api.Identity;
using Android.Gms.Common.Apis;
using IOnSuccessListener = Android.Gms.Tasks.IOnSuccessListener;
using IOnFailureListener = Android.Gms.Tasks.IOnFailureListener;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace ErgTrainer.AndroidApp;

public partial class MainActivity
{
    private const int DriveAuthorizationRequest = 43;
    private const string DriveScope = "https://www.googleapis.com/auth/drive.file";
    private const string DrivePreference = "drive-sync";
    private readonly SemaphoreSlim driveGate = new(1, 1);
    private static readonly HttpClient driveHttp = new();
    private TextView? driveStatus;
    private CancellationTokenSource? driveCancellation;
    private bool driveSyncAgain;

    private sealed class DriveSuccess(Action<Java.Lang.Object?> action) : Java.Lang.Object, IOnSuccessListener
    {
        public void OnSuccess(Java.Lang.Object? result) => action(result);
    }
    private sealed class DriveFailure(Action<Java.Lang.Exception> action) : Java.Lang.Object, IOnFailureListener
    {
        public void OnFailure(Java.Lang.Exception error) => action(error);
    }

    private void ConnectDrive()
    {
        if (sessionClock.IsActive || sessionStarting) { SetDriveStatus("Stop the session before connecting Drive."); return; }
        try
        {
            var request = AuthorizationRequest.InvokeBuilder()
                .SetRequestedScopes(new List<Scope> { new Scope(DriveScope) }).Build();
            var task = Identity.GetAuthorizationClient(this).Authorize(request);
            task.AddOnSuccessListener(new DriveSuccess(result =>
            {
                try
                {
                    var authorization = (AuthorizationResult)result!;
                    if (authorization.HasResolution)
                        StartIntentSenderForResult(authorization.PendingIntent!.IntentSender!, DriveAuthorizationRequest, null, 0, 0, 0);
                    else DriveAuthorized(authorization);
                }
                catch (Exception ex) { SetDriveStatus($"Drive authorization failed: {ex.Message}"); }
            }));
            task.AddOnFailureListener(new DriveFailure(error => SetDriveStatus($"Drive authorization failed: {error.Message}")));
        }
        catch (Exception ex) { SetDriveStatus($"Drive authorization failed: {ex.Message}"); }
    }

    private void DriveAuthorized(AuthorizationResult result)
    {
        if (string.IsNullOrEmpty(result.AccessToken)) { SetDriveStatus("Google did not provide Drive access."); return; }
        GetSharedPreferences(DrivePreference, FileCreationMode.Private)!.Edit()!.PutBoolean("enabled", true)!.Apply();
        _ = SyncDriveAsync(result.AccessToken);
    }

    private void RequestAutomaticDriveSync()
    {
        if (destroyed || GetSharedPreferences(DrivePreference, FileCreationMode.Private)?.GetBoolean("enabled", false) != true) return;
        try
        {
            var request = AuthorizationRequest.InvokeBuilder()
                .SetRequestedScopes(new List<Scope> { new Scope(DriveScope) }).Build();
            var task = Identity.GetAuthorizationClient(this).Authorize(request);
            task.AddOnSuccessListener(new DriveSuccess(result =>
            {
                if (GetSharedPreferences(DrivePreference, FileCreationMode.Private)?.GetBoolean("enabled", false) != true) return;
                var authorization = (AuthorizationResult)result!;
                if (authorization.HasResolution || string.IsNullOrEmpty(authorization.AccessToken))
                    SetDriveStatus("Drive needs authorization again. Tap Connect Google Drive.");
                else _ = SyncDriveAsync(authorization.AccessToken);
            }));
            task.AddOnFailureListener(new DriveFailure(error => SetDriveStatus($"Drive sync pending: {error.Message}")));
        }
        catch (Exception ex) { SetDriveStatus($"Drive sync pending: {ex.Message}"); }
    }

    private void DisableDriveSync()
    {
        GetSharedPreferences(DrivePreference, FileCreationMode.Private)!.Edit()!.PutBoolean("enabled", false)!.Apply();
        driveCancellation?.Cancel();
        SetDriveStatus("Drive sync disabled. Existing Drive files are unchanged.");
    }

    private void SetDriveStatus(string message)
    {
        if (!destroyed && driveStatus != null) driveStatus.Text = message;
    }

    private async Task SyncDriveAsync(string token)
    {
        if (!await driveGate.WaitAsync(0)) { driveSyncAgain = true; return; }
        using var syncCancellation = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        driveCancellation = syncCancellation;
        try
        {
            SetDriveStatus("Syncing saved rides to Google Drive…");
            Directory.CreateDirectory(RecordingDirectory);
            Directory.CreateDirectory(WorkoutDirectory);
            // Never copy the ride that is currently being written.
            string? activeFile = (recording?.BaseStream as FileStream)?.Name;
            var rides = Directory.GetFiles(RecordingDirectory, "*.csv")
                .Where(path => !string.Equals(path, activeFile, StringComparison.OrdinalIgnoreCase)).ToArray();
            var folderId = await FindOrCreateDriveFolderAsync(token, syncCancellation.Token);
            foreach (var path in rides)
            {
                await UploadDriveFileAsync(token, folderId, path, "text/csv", syncCancellation.Token);
            }
            foreach (var path in Directory.GetFiles(WorkoutDirectory, "*.ergsession.json"))
                await UploadDriveFileAsync(token, folderId, path, "application/json", syncCancellation.Token);
            SetDriveStatus("Saved rides and workouts synced to Google Drive.");
        }
        catch (System.OperationCanceledException) { }
        catch (Exception ex) { SetDriveStatus($"Drive sync pending: {ex.Message}. Try again when online."); }
        finally
        {
            driveCancellation = null;
            driveGate.Release();
            if (driveSyncAgain && !destroyed)
            {
                driveSyncAgain = false;
                RequestAutomaticDriveSync();
            }
        }
    }

    private async Task<JsonDocument> DriveRequestAsync(HttpRequestMessage request, string token, CancellationToken cancellation)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await driveHttp.SendAsync(request, cancellation);
        if (!response.IsSuccessStatusCode) throw new IOException($"Google Drive returned {(int)response.StatusCode}");
        var json = await response.Content.ReadAsStringAsync(cancellation);
        return JsonDocument.Parse(json);
    }

    private async Task<string?> FindDriveFileAsync(string token, string query, CancellationToken cancellation)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            "https://www.googleapis.com/drive/v3/files?fields=files(id)&pageSize=1&q=" + Uri.EscapeDataString(query));
        using var doc = await DriveRequestAsync(request, token, cancellation);
        var files = doc.RootElement.GetProperty("files");
        return files.GetArrayLength() == 0 ? null : files[0].GetProperty("id").GetString();
    }

    private async Task<string> FindOrCreateDriveFolderAsync(string token, CancellationToken cancellation)
    {
        const string query = "trashed = false and mimeType = 'application/vnd.google-apps.folder' and appProperties has { key='ergtrainer' and value='rides' }";
        string? found = await FindDriveFileAsync(token, query, cancellation);
        if (found != null) return found;
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://www.googleapis.com/drive/v3/files?fields=id");
        request.Content = new StringContent("{\"name\":\"ErgTrainer\",\"mimeType\":\"application/vnd.google-apps.folder\",\"appProperties\":{\"ergtrainer\":\"rides\"}}", Encoding.UTF8, "application/json");
        using var doc = await DriveRequestAsync(request, token, cancellation);
        return doc.RootElement.GetProperty("id").GetString() ?? throw new IOException("Drive did not return a folder ID.");
    }

    private async Task UploadDriveFileAsync(string token, string folderId, string path, string mime, CancellationToken cancellation)
    {
        string name = Path.GetFileName(path);
        string query = $"trashed = false and '{folderId}' in parents and name = '{name}'";
        if (await FindDriveFileAsync(token, query, cancellation) != null) return;
        using var content = new MultipartContent("related");
        content.Add(new StringContent(JsonSerializer.Serialize(new { name, parents = new[] { folderId } }), Encoding.UTF8, "application/json"));
        var file = new StreamContent(File.OpenRead(path));
        file.Headers.ContentType = new MediaTypeHeaderValue(mime);
        content.Add(file);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://www.googleapis.com/upload/drive/v3/files?uploadType=multipart&fields=id") { Content = content };
        using var result = await DriveRequestAsync(request, token, cancellation);
    }
}
