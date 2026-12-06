using Android.Content;
using Android.Graphics;
using Android.Views;
using ErgTrainer.Sessions;

namespace ErgTrainer.AndroidApp;

// A compact overview: horizontal distance represents time and height represents power.
public sealed class WorkoutProfileView : View
{
    private TrainingSession? workout;
    private SessionPosition? position;
    private readonly bool dark;

    public WorkoutProfileView(Context context, bool dark = false) : base(context) { this.dark = dark; }

    public void SetWorkout(TrainingSession plan, SessionPosition? current)
    {
        workout = plan;
        position = current;
        Invalidate();
    }

    protected override void OnDraw(Canvas canvas)
    {
        base.OnDraw(canvas);
        float density = Resources?.DisplayMetrics?.Density ?? 1;
        canvas.Save();
        canvas.Scale(density, density);
        float width = Width / density;
        float left = 25, right = Math.Max(left + 1, width - 25);
        const float top = 72, bottom = 170;
        using var paint = new Paint(PaintFlags.AntiAlias);
        canvas.DrawColor(dark ? Color.Rgb(23, 58, 61) : Color.Rgb(238, 243, 242));
        if (workout?.Blocks is not { Count: > 0 } blocks || workout.TotalSeconds <= 0)
        {
            paint.Color = dark ? Color.Rgb(183, 213, 203) : Color.Rgb(84, 123, 121);
            paint.TextSize = 14;
            canvas.DrawText("Add blocks to preview the workout", left, 105, paint);
            canvas.Restore();
            return;
        }

        int maxWatts = 1;
        foreach (var block in blocks) maxWatts = Math.Max(maxWatts, block.TargetWatts ?? 0);
        float x = left;
        float markerX = left;
        for (int i = 0; i < blocks.Count; i++)
        {
            var block = blocks[i];
            float blockWidth = (right - left) * block.DurationSeconds / workout.TotalSeconds;
            float blockTop = bottom - (bottom - top) * Math.Max(0, block.TargetWatts ?? 0) / maxWatts;
            paint.Color = position.HasValue && i < position.Value.BlockIndex
                ? Color.Rgb(112, 142, 137) : Color.Rgb(231, 128, 85);
            canvas.DrawRect(x, blockTop, x + blockWidth, bottom, paint);
            if (position.HasValue && i == position.Value.BlockIndex && !position.Value.Finished)
            {
                paint.Color = dark ? Color.White : Color.Rgb(24, 54, 56);
                paint.SetStyle(Paint.Style.Stroke);
                paint.StrokeWidth = 2;
                canvas.DrawRect(x, blockTop, x + blockWidth, bottom, paint);
                paint.SetStyle(Paint.Style.Fill);
                markerX = x + blockWidth * (float)Math.Clamp(position.Value.BlockElapsedSeconds / block.DurationSeconds, 0, 1);
            }
            x += blockWidth;
        }
        paint.Color = dark ? Color.Rgb(183, 213, 203) : Color.Rgb(84, 123, 121);
        paint.TextSize = 12;
        canvas.DrawText("0", left, 190, paint);
        string duration = $"{TimeSpan.FromSeconds(workout.TotalSeconds):hh\\:mm\\:ss}";
        canvas.DrawText(duration, right - paint.MeasureText(duration), 190, paint);
        if (position.HasValue && position.Value.BlockIndex >= 0 && !position.Value.Finished)
        {
            paint.Color = dark ? Color.White : Color.Rgb(24, 54, 56);
            paint.StrokeWidth = 2;
            canvas.DrawLine(markerX, top, markerX, bottom, paint);
            DrawCyclist(canvas, paint, markerX, top - 4, dark);
        }
        canvas.Restore();
    }

    // The rider's wheels sit above the progress line, leaving the profile unobscured.
    private static void DrawCyclist(Canvas canvas, Paint paint, float x, float y, bool dark)
    {
        paint.SetStyle(Paint.Style.Stroke);
        paint.StrokeWidth = 2;
        paint.Color = dark ? Color.White : Color.Rgb(24, 54, 56);
        canvas.DrawCircle(x - 13, y - 6, 6, paint);
        canvas.DrawCircle(x + 13, y - 6, 6, paint);
        canvas.DrawLine(x - 13, y - 6, x - 3, y - 17, paint);
        canvas.DrawLine(x - 3, y - 17, x + 13, y - 6, paint);
        canvas.DrawLine(x + 13, y - 6, x - 13, y - 6, paint);
        paint.StrokeWidth = 5;
        paint.Color = Color.Black;
        canvas.DrawLine(x - 6, y - 23, x + 2, y - 14, paint);
        paint.Color = Color.Rgb(207, 42, 48);
        paint.StrokeWidth = 2;
        canvas.DrawLine(x + 1, y - 15, x + 2, y - 14, paint);
        paint.StrokeWidth = 7;
        canvas.DrawLine(x - 4, y - 22, x + 5, y - 29, paint);
        paint.Color = Color.Rgb(34, 91, 157);
        paint.StrokeWidth = 3;
        canvas.DrawLine(x - 3, y - 22, x + 2, y - 26, paint);
        paint.Color = Color.White;
        paint.StrokeWidth = 5;
        canvas.DrawLine(x + 1, y - 27, x + 7, y - 30, paint);
        paint.SetStyle(Paint.Style.Fill);
        paint.Color = Color.Rgb(218, 172, 137);
        canvas.DrawCircle(x + 9, y - 34, 4, paint);
    }
}
