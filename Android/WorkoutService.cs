using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;

namespace ErgTrainer.AndroidApp;

[Service(Exported = false, ForegroundServiceType = ForegroundService.TypeConnectedDevice)]
public sealed class WorkoutService : Service
{
    private const string ChannelId = "workout";
    private static TaskCompletionSource<bool>? starting;
    private PowerManager.WakeLock? wakeLock;
    private bool foreground;

    public static async Task StartAsync(Context context)
    {
        starting = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var intent = new Intent(context, typeof(WorkoutService));
        context.StartForegroundService(intent);
        await starting.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    public static void Stop(Context context) => context.StopService(new Intent(context, typeof(WorkoutService)));

    public override IBinder? OnBind(Intent? intent) => null;

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        try
        {
            var manager = (NotificationManager)GetSystemService(NotificationService)!;
            manager.CreateNotificationChannel(new NotificationChannel(ChannelId, "Active workout", NotificationImportance.Low));
            var openIntent = new Intent(this, typeof(MainActivity));
            openIntent.SetFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop);
            var pending = PendingIntent.GetActivity(this, 0, openIntent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);
            var notification = new Notification.Builder(this, ChannelId)
                .SetContentTitle("ErgTrainer workout")
                .SetContentText("Workout in progress. Tap to return.")
                .SetSmallIcon(global::Android.Resource.Drawable.IcMediaPlay)
                .SetContentIntent(pending)
                .SetOngoing(true)
                .Build();
            if (OperatingSystem.IsAndroidVersionAtLeast(29))
                StartForeground(1, notification, ForegroundService.TypeConnectedDevice);
            else
                StartForeground(1, notification);
            foreground = true;
            var power = (PowerManager)GetSystemService(PowerService)!;
            wakeLock = power.NewWakeLock(WakeLockFlags.Partial, "ErgTrainer:Workout");
            wakeLock!.Acquire();
            starting?.TrySetResult(true);
        }
        catch (Exception ex)
        {
            starting?.TrySetException(ex);
            StopSelf();
        }
        return StartCommandResult.NotSticky;
    }

    public override void OnDestroy()
    {
        _ = FinishAsync();
        base.OnDestroy();
    }

    private async Task FinishAsync()
    {
        try
        {
            if (foreground && (WorkoutRuntime.Instance.sessionClock.IsActive || WorkoutRuntime.Instance.sessionStarting))
                await WorkoutRuntime.Instance.StopSessionAsync("Workout service stopped. Ride saved.");
        }
        catch (Exception ex) { global::Android.Util.Log.Error("ErgTrainer", $"Service cleanup failed: {ex}"); }
        finally
        {
            if (wakeLock?.IsHeld == true) wakeLock.Release();
            wakeLock?.Dispose();
            wakeLock = null;
        }
    }
}
