using System;

namespace FloatingLyrics.Core;

public sealed record TrackSnapshot(
    string Title,
    string Artist,
    string Album,
    string SourceApp,
    double DurationSec,
    double PositionSec,
    DateTime LastPositionUpdateUtc,
    bool IsPlaying,
    double PlaybackRate = 1.0
)
{
    public string TrackKey => $"{Artist.Trim().ToLowerInvariant()}|{Title.Trim().ToLowerInvariant()}|{(int)Math.Round(DurationSec)}";

    public double GetInterpolatedPositionSec(DateTime utcNow, int totalOffsetMs)
    {
        double pos = PositionSec;
        if (IsPlaying)
        {
            double elapsed = Math.Max(0.0, (utcNow - LastPositionUpdateUtc).TotalSeconds);
            pos += elapsed * (PlaybackRate > 0.05 ? PlaybackRate : 1.0);
        }

        pos += totalOffsetMs / 1000.0;
        if (DurationSec > 0.0 && pos > DurationSec)
            pos = DurationSec;

        return Math.Max(0.0, pos);
    }
}
