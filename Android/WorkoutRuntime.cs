using System.Globalization;
using System.Text;
using Android.Content;
using Android.OS;
using ErgTrainer.Sensors;
using ErgTrainer.Sessions;
using InTheHand.Bluetooth;

namespace ErgTrainer.AndroidApp;

// Lives for the process lifetime; the foreground service keeps the process alive during a ride.
internal sealed class WorkoutRuntime
{
    public static WorkoutRuntime Instance { get; } = new();
    public readonly BleTacxTrainer trainer = new();
    public readonly BleHeartRateSensor heartRate = new();
    public readonly SessionClock sessionClock = new();
    public BluetoothDevice? connectedTrainer, connectedHeartRate;
    public TrainerData? latestTrainerData;
    public int? latestHeartRate;
    public TrainingSession? runningWorkout;
    public bool sessionStarting, sessionCommandPending, sessionStopping, serviceStarting;
    public string Status = "Select or create a workout, then connect your trainer.";
    public string DeviceStatus = "Scan for your trainer and heart-rate monitor.";
    public StreamWriter? recording;
    private readonly SemaphoreSlim recordingGate = new(1, 1);
    private CancellationTokenSource? sessionCancellation;
    private int sessionGeneration, lastBlock = -1;
    private string workoutSnapshotFile = "";
    private readonly Handler handler = new(Looper.MainLooper!);
    public event Action? Changed;
    private string WorkoutDirectory => Path.Combine(global::Android.App.Application.Context.FilesDir!.AbsolutePath, "Workouts");
    private string RecordingDirectory => Path.Combine(global::Android.App.Application.Context.FilesDir!.AbsolutePath, "Rides");
    private void Notify() => Changed?.Invoke();

    private WorkoutRuntime()
    {
        trainer.DataUpdated += (_, data) => handler.Post(() => { latestTrainerData = data; Notify(); });
        heartRate.HeartRateReceived += (_, bpm) => handler.Post(() => { latestHeartRate = bpm; Notify(); });
        trainer.ControlDiagnostic += message => global::Android.Util.Log.Info("ErgTrainer", message);
    }

    public void TrainerDisconnected(object? sender, EventArgs e) => handler.Post(async () =>
    {
        if (!ReferenceEquals(sender, connectedTrainer)) return;
        connectedTrainer!.GattServerDisconnected -= TrainerDisconnected;
        connectedTrainer = null;
        latestTrainerData = null;
        DeviceStatus = "Trainer disconnected. Reconnect it on the Connect page.";
        Notify();
        if (sessionClock.IsActive || sessionStarting)
        {
            try { await StopSessionAsync("Trainer disconnected. Ride saved; reconnect before starting again."); }
            catch (Exception ex) { global::Android.Util.Log.Error("ErgTrainer", $"Could not stop after disconnect: {ex}"); }
        }
    });

    public void HeartRateDisconnected(object? sender, EventArgs e) => handler.Post(() =>
    {
        if (!ReferenceEquals(sender, connectedHeartRate)) return;
        connectedHeartRate!.GattServerDisconnected -= HeartRateDisconnected;
        connectedHeartRate = null;
        latestHeartRate = null;
        DeviceStatus = "Heart-rate monitor disconnected. Reconnect it on the Connect page.";
        Notify();
    });

    public async Task DisconnectDevicesAsync()
    {
        if (sessionClock.IsActive || sessionStarting || sessionStopping) return;
        if (connectedTrainer != null) connectedTrainer.GattServerDisconnected -= TrainerDisconnected;
        if (connectedHeartRate != null) connectedHeartRate.GattServerDisconnected -= HeartRateDisconnected;
        connectedTrainer = null;
        connectedHeartRate = null;
        latestTrainerData = null;
        latestHeartRate = null;
        try { await trainer.DisconnectAsync(); }
        catch (Exception ex) { global::Android.Util.Log.Warn("ErgTrainer", $"Trainer disconnect failed: {ex}"); }
        try { await heartRate.DisconnectAsync(); }
        catch (Exception ex) { global::Android.Util.Log.Warn("ErgTrainer", $"Heart-rate disconnect failed: {ex}"); }
        DeviceStatus = "Devices disconnected. Scan to reconnect.";
        Notify();
    }

    public async Task StartSessionAsync(TrainingSession plan)
    {
        if (sessionStarting || sessionClock.IsActive || sessionCommandPending || sessionStopping) return;
        var errors = plan.Validate();
        if (errors.Count > 0) { Status = string.Join("\n", errors); return; }
        if (plan.Mode != "erg") { Status = "Simulation workouts cannot be started yet."; return; }
        if (connectedTrainer == null || trainer.ControlMethod != "Tacx FE-C over BLE")
        { Status = "Connect a trainer with Tacx FE-C over BLE control first."; return; }
        sessionStarting = true;
        int generation = ++sessionGeneration;
        sessionCancellation = new CancellationTokenSource();
        var token = sessionCancellation.Token;
        Notify();
        Status = "Starting: saving the workout and setting the first target…";
        try
        {
            // Save a snapshot for every ride, even when the workout was never explicitly saved.
            Directory.CreateDirectory(WorkoutDirectory);
            var snapshotPath = Path.Combine(WorkoutDirectory, Guid.NewGuid().ToString("N") + ".ergsession.json");
            await TrainingSessionFiles.SaveAsync(snapshotPath, plan, token);
            workoutSnapshotFile = Path.GetFileName(snapshotPath);
            token.ThrowIfCancellationRequested();
            Directory.CreateDirectory(RecordingDirectory);
            string path = Path.Combine(RecordingDirectory, $"ride-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.csv");
            await recordingGate.WaitAsync(token);
            try
            {
                token.ThrowIfCancellationRequested();
                recording = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read,
                    4096, useAsync: true), new UTF8Encoding(false));
                await recording.WriteLineAsync("timestamp_utc,elapsed_seconds,block,power_w,cadence_rpm,speed_kph,heart_rate_bpm,event,workout_file");
                await recording.FlushAsync();
            }
            finally { recordingGate.Release(); }
            token.ThrowIfCancellationRequested();
            var result = await trainer.SetTargetPowerWithResultAsync(plan.Blocks[0].TargetWatts!.Value, token);
            if (generation != sessionGeneration) return;
            if (!result.Accepted) { await StopSessionAsync($"First target was not confirmed: {result.Message}"); return; }
            runningWorkout = plan;
            lastBlock = 0;
            sessionClock.Start(plan);
            sessionStarting = false;
            await RecordAsync("started", token);
            Status = "Session running.";
            Notify();
            _ = RunSessionAsync(generation, token);
        }
        catch (System.OperationCanceledException) { }
        catch (Exception ex)
        {
            if (generation == sessionGeneration)
                await StopSessionAsync($"Could not start session: {ex.Message}");
        }
    }

    private async Task RunSessionAsync(int generation, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested && generation == sessionGeneration)
            {
                await Task.Delay(1000, token);
                if (!sessionClock.IsRunning || sessionCommandPending) continue;
                var position = sessionClock.Position;
                if (position.Finished)
                {
                    await StopSessionAsync("Session complete. The trainer retains its last target.");
                    return;
                }
                if (position.BlockIndex != lastBlock)
                {
                    // Pause while sending a new target so the block does not advance during I/O.
                    sessionCommandPending = true;
                    sessionClock.Pause();
                    Notify();
                    var result = await trainer.SetTargetPowerWithResultAsync(
                        runningWorkout!.Blocks[position.BlockIndex].TargetWatts!.Value, token);
                    if (generation != sessionGeneration) return;
                    sessionCommandPending = false;
                    if (!result.Accepted)
                    {
                        await StopSessionAsync($"Block target was not confirmed: {result.Message}");
                        return;
                    }
                    lastBlock = position.BlockIndex;
                    sessionClock.Resume();
                    await RecordAsync("block", token);
                }
                else await RecordAsync("", token);
                Notify();
            }
        }
        catch (System.OperationCanceledException) { }
        catch (Exception ex)
        {
            if (generation == sessionGeneration)
                await StopSessionAsync($"Session stopped: {ex.Message}");
        }
    }

    public async Task NextBlockAsync()
    {
        if (sessionCommandPending || runningWorkout == null || !sessionClock.NextBlock()) return;
        int generation = sessionGeneration;
        var token = sessionCancellation?.Token ?? default;
        sessionCommandPending = true;
        sessionClock.Pause();
        Notify();
        try
        {
            int index = sessionClock.Position.BlockIndex;
            var result = await trainer.SetTargetPowerWithResultAsync(runningWorkout.Blocks[index].TargetWatts!.Value, token);
            if (generation != sessionGeneration) return;
            if (!result.Accepted)
            {
                await StopSessionAsync($"Block target was not confirmed: {result.Message}");
                return;
            }
            lastBlock = index;
            await RecordAsync("block", token);
            if (generation != sessionGeneration) return;
            sessionClock.Resume();
            sessionCommandPending = false;
            Status = "Started the next block.";
            Notify();
        }
        catch (System.OperationCanceledException) { }
        catch (Exception ex)
        {
            if (generation == sessionGeneration)
                await StopSessionAsync($"Session stopped: {ex.Message}");
        }
    }

    public async Task PauseOrResumeAsync()
    {
        try
        {
            if (!sessionClock.IsActive || sessionStarting || sessionCommandPending) return;
            if (sessionClock.IsRunning)
            {
                sessionClock.Pause();
                Status = "Paused. The trainer retains its current target.";
                await RecordAsync("paused", sessionCancellation?.Token ?? default);
            }
            else
            {
                if (connectedTrainer == null) { Status = "Reconnect the trainer first."; return; }
                sessionClock.Resume();
                Status = "Session running.";
                await RecordAsync("resumed", sessionCancellation?.Token ?? default);
            }
            Notify();
        }
        catch (System.OperationCanceledException) { }
        catch (Exception ex) { await StopSessionAsync($"Recording failed: {ex.Message}"); }
    }

    private async Task RecordAsync(string eventName, CancellationToken token)
    {
        await recordingGate.WaitAsync(token);
        try
        {
            if (recording == null) return;
            var d = latestTrainerData;
            string Number(double? value) => value?.ToString("0.###", CultureInfo.InvariantCulture) ?? "";
            string line = string.Join(",", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                Number(sessionClock.Elapsed.TotalSeconds), lastBlock + 1,
                Number(d?.PowerWatts), Number(d?.CadenceRpm), Number(d?.SpeedKph),
                latestHeartRate?.ToString(CultureInfo.InvariantCulture) ?? "", eventName, workoutSnapshotFile);
            await recording.WriteLineAsync(line);
            await recording.FlushAsync(token);
        }
        finally { recordingGate.Release(); }
    }

    public async Task StopSessionAsync(string message)
    {
        if (sessionStopping) return;
        sessionStopping = true;
        sessionCommandPending = true;
        Notify();
        ++sessionGeneration;
        sessionClock.Pause();
        sessionCancellation?.Cancel();
        bool hadRecording = recording != null;
        try { await RecordAsync("stopped", CancellationToken.None); }
        catch (Exception ex) { message += $" Recording error: {ex.Message}"; }
        sessionCancellation?.Dispose();
        sessionCancellation = null;
        await recordingGate.WaitAsync();
        try
        {
            if (recording != null) await recording.DisposeAsync();
            recording = null;
        }
        catch (Exception ex) { message += $" Recording could not be closed: {ex.Message}"; }
        finally { recordingGate.Release(); }
        sessionClock.Stop();
        runningWorkout = null;
        sessionStarting = false;
        sessionCommandPending = false;
        lastBlock = -1;
        sessionStopping = false;
        Status = message + (hadRecording ? " Ride saved on this phone." : "");
        Notify();
        WorkoutService.Stop(global::Android.App.Application.Context);
        if (Changed == null) await DisconnectDevicesAsync();
    }

}
