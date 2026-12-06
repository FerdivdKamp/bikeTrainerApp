using ErgTrainer.Sessions;

namespace ErgTrainer.AndroidApp;

public partial class MainActivity
{
    private void RefreshSessionDisplay()
    {
        if (sessionDisplay == null) return;
        var plan = runningWorkout ?? SnapshotWorkout();
        var position = sessionClock.Position;
        sessionProfile?.SetWorkout(plan, sessionClock.IsActive ? position : null);
        sessionDisplay.Text = plan.Name;
        if (sessionClock.IsActive && position.BlockIndex >= 0 && position.BlockIndex < plan.Blocks.Count)
        {
            var block = plan.Blocks[position.BlockIndex];
            sessionDetail.Text = $"Block {position.BlockIndex + 1} of {plan.Blocks.Count} · {block.Name}";
            sessionTarget.Text = $"{block.TargetWatts} W target";
            var remaining = TimeSpan.FromSeconds(Math.Max(0, block.DurationSeconds - position.BlockElapsedSeconds));
            sessionTiming.Text = $"{remaining:hh\\:mm\\:ss} remaining" +
                (string.IsNullOrWhiteSpace(block.Instruction) ? "" : $"\n{block.Instruction}");
        }
        else
        {
            sessionDetail.Text = plan.Blocks.Count == 0 ? "No blocks yet." :
                $"{plan.Blocks.Count} blocks · {TimeSpan.FromSeconds(plan.TotalSeconds):hh\\:mm\\:ss}";
            sessionTarget.Text = "";
            sessionTiming.Text = "";
        }
        sessionMetrics.Text = trainerReading + "\n" + heartReading;
        startButton.Enabled = !sessionClock.IsActive && !sessionStarting && !runtime.sessionStopping && !runtime.serviceStarting;
        pauseButton.Enabled = sessionClock.IsActive && !sessionStarting && !sessionCommandPending;
        pauseButton.Text = sessionClock.IsRunning ? "Pause" : "Resume";
        stopButton.Enabled = sessionClock.IsActive || sessionStarting;
        nextBlockButton.Enabled = sessionClock.IsRunning && !sessionCommandPending && runningWorkout != null &&
            !position.Finished && position.BlockIndex + 1 < runningWorkout.Blocks.Count;
    }

    private async Task StartSessionAsync()
    {
        if (runtime.serviceStarting || sessionStarting || sessionClock.IsActive || sessionCommandPending || runtime.sessionStopping) return;
        var plan = SnapshotWorkout();
        var errors = plan.Validate();
        if (errors.Count > 0) { sessionStatus.Text = string.Join("\n", errors); return; }
        if (plan.Mode != "erg" || connectedTrainer == null || trainer.ControlMethod != "Tacx FE-C over BLE")
        { sessionStatus.Text = "Connect a trainer with Tacx FE-C over BLE control and select an ERG workout."; return; }
        runtime.serviceStarting = true;
        startButton.Enabled = false;
        try
        {
            await WorkoutService.StartAsync(global::Android.App.Application.Context);
            await runtime.StartSessionAsync(plan);
            if (!sessionClock.IsActive && !sessionStarting) WorkoutService.Stop(global::Android.App.Application.Context);
        }
        catch (Exception ex)
        {
            if (!destroyed) sessionStatus.Text = $"Could not start background workout: {ex.Message}";
            WorkoutService.Stop(global::Android.App.Application.Context);
        }
        finally
        {
            runtime.serviceStarting = false;
            if (!destroyed) RefreshSessionDisplay();
        }
    }
    private async Task NextBlockAsync() => await runtime.NextBlockAsync();
    private async void PauseOrResume() => await runtime.PauseOrResumeAsync();
    private async Task StopSessionAsync(string message) => await runtime.StopSessionAsync(message);
}
