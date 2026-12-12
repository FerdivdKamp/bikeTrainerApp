using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace ErgTrainer.AndroidApp;

// Converts the app's own ride CSV format without changing the original recording.
internal static class RideTcxExporter
{
    private static readonly XNamespace Tcx = "http://www.garmin.com/xmlschemas/TrainingCenterDatabase/v2";
    private static readonly XNamespace Activity = "http://www.garmin.com/xmlschemas/ActivityExtension/v2";
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public static async Task ExportAsync(Stream input, Stream output, CancellationToken cancellationToken = default)
    {
        using var reader = new StreamReader(input, leaveOpen: true);
        string? header = await reader.ReadLineAsync(cancellationToken);
        if (header != "timestamp_utc,elapsed_seconds,block,power_w,cadence_rpm,speed_kph,heart_rate_bpm,event,workout_file")
            throw new InvalidDataException("Unrecognized ride CSV format.");

        var points = new List<XElement>();
        DateTimeOffset? start = null, previousTime = null;
        double previousElapsed = 0, firstElapsed = 0, distance = 0, maxSpeed = 0;
        double? previousSpeed = null;
        string? line;
        while ((line = await reader.ReadLineAsync(cancellationToken)) != null)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string[] fields = line.Split(',');
            if (fields.Length != 9 || !DateTimeOffset.TryParse(fields[0], Invariant, DateTimeStyles.None, out var time) ||
                !double.TryParse(fields[1], NumberStyles.Float, Invariant, out double elapsed) || !double.IsFinite(elapsed) || elapsed < 0)
                throw new InvalidDataException("The ride contains an invalid row.");
            if (previousTime.HasValue && (time < previousTime || elapsed < previousElapsed))
                throw new InvalidDataException("The ride's timestamps are out of order.");
            double? power = Number(fields[3]), cadence = Number(fields[4]), speed = Number(fields[5]), heartRate = Number(fields[6]);
            if (start == null) { start = time; firstElapsed = elapsed; }
            if (previousTime.HasValue && speed.HasValue && previousSpeed.HasValue)
                distance += (elapsed - previousElapsed) * (speed.Value + previousSpeed.Value) / 7.2;
            if (speed.HasValue) maxSpeed = Math.Max(maxSpeed, speed.Value / 3.6);
            var point = new XElement(Tcx + "Trackpoint", new XElement(Tcx + "Time", FormatTime(time)),
                new XElement(Tcx + "DistanceMeters", Format(distance)));
            if (heartRate is >= 1 and <= 255) point.Add(new XElement(Tcx + "HeartRateBpm", new XElement(Tcx + "Value", (int)Math.Round(heartRate.Value))));
            if (cadence is >= 0 and <= 255) point.Add(new XElement(Tcx + "Cadence", (int)Math.Round(cadence.Value)));
            var extension = new XElement(Activity + "TPX");
            if (speed.HasValue) extension.Add(new XElement(Activity + "Speed", Format(speed.Value / 3.6)));
            if (power is >= 0 and <= 65535) extension.Add(new XElement(Activity + "Watts", (int)Math.Round(power.Value)));
            if (extension.HasElements) point.Add(new XElement(Tcx + "Extensions", extension));
            points.Add(point);
            previousTime = time; previousElapsed = elapsed; previousSpeed = speed;
        }
        if (start == null) throw new InvalidDataException("The ride has no recorded samples.");
        var lap = new XElement(Tcx + "Lap", new XAttribute("StartTime", FormatTime(start.Value)),
            new XElement(Tcx + "TotalTimeSeconds", Format(previousElapsed - firstElapsed)),
            new XElement(Tcx + "DistanceMeters", Format(distance)),
            new XElement(Tcx + "MaximumSpeed", Format(maxSpeed)),
            new XElement(Tcx + "Calories", 0), new XElement(Tcx + "Intensity", "Active"),
            new XElement(Tcx + "TriggerMethod", "Manual"), new XElement(Tcx + "Track", points));
        var document = new XDocument(new XElement(Tcx + "TrainingCenterDatabase",
            new XAttribute(XNamespace.Xmlns + "ae", Activity),
            new XElement(Tcx + "Activities", new XElement(Tcx + "Activity", new XAttribute("Sport", "Biking"),
                new XElement(Tcx + "Id", FormatTime(start.Value)), lap))));
        using var writer = XmlWriter.Create(output, new XmlWriterSettings { Async = true, Encoding = new System.Text.UTF8Encoding(false), CloseOutput = false });
        await document.SaveAsync(writer, cancellationToken);
        await writer.FlushAsync();
    }

    private static double? Number(string value)
    {
        if (value.Length == 0) return null;
        if (!double.TryParse(value, NumberStyles.Float, Invariant, out double number) || !double.IsFinite(number) || number < 0)
            throw new InvalidDataException("The ride contains an invalid measurement.");
        return number;
    }

    private static string Format(double value) => value.ToString("0.###", Invariant);
    private static string FormatTime(DateTimeOffset value) => value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", Invariant);
}
