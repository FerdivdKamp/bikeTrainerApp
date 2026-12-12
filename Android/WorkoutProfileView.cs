using Android.Content;
using Android.Graphics;
using Android.Views;
using ErgTrainer.Sessions;
using Resource = ErgTrainer.Android.Resource;

namespace ErgTrainer.AndroidApp;

// A compact overview: horizontal distance represents time and height represents power.
public sealed class WorkoutProfileView : View
{
    private TrainingSession? workout;
    private SessionPosition? position;
    private readonly bool dark;
    private readonly Bitmap? riderBitmap;

    public WorkoutProfileView(Context context, bool dark = false) : base(context)
    {
        this.dark = dark;
        if (dark) riderBitmap = BitmapFactory.DecodeResource(Resources, Resource.Drawable.rider_aero_team_kit);
    }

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
        float left = dark ? Math.Min(30, width / 4) : 25;
        float right = Math.Max(left + 1, width - left);
        float top = dark ? 16 : 72;
        float bottom = top + 98;
        using var paint = new Paint(PaintFlags.AntiAlias | PaintFlags.FilterBitmap);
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
            }
            x += blockWidth;
        }
        paint.Color = dark ? Color.Rgb(183, 213, 203) : Color.Rgb(84, 123, 121);
        paint.TextSize = 12;
        canvas.DrawText("0", left, 190, paint);
        string duration = $"{TimeSpan.FromSeconds(workout.TotalSeconds):hh\\:mm\\:ss}";
        canvas.DrawText(duration, right - paint.MeasureText(duration), 190, paint);
        if (riderBitmap != null && position is { BlockIndex: >= 0, Finished: false } current)
        {
            float markerX = left + (right - left) * (float)Math.Clamp(current.TotalElapsedSeconds / workout.TotalSeconds, 0, 1);
            float riderWidth = 2 * left;
            float riderHeight = riderWidth * riderBitmap.Height / riderBitmap.Width;
            float riderTop = bottom + 6;
            using var bounds = new RectF(markerX - riderWidth / 2, riderTop,
                markerX + riderWidth / 2, riderTop + riderHeight);
            canvas.DrawBitmap(riderBitmap, null, bounds, paint);
        }
        canvas.Restore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) riderBitmap?.Dispose();
        base.Dispose(disposing);
    }
}
