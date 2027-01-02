using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace FloatingLyrics.Core;

public sealed record LyricLine(double TimeSec, string Text);

public sealed class ParsedLyrics
{
    public IReadOnlyList<LyricLine> Lines { get; }
    public bool IsSynced { get; }
    public bool IsInstrumental { get; }
    public string SourceName { get; }

    public ParsedLyrics(IReadOnlyList<LyricLine> lines, bool isSynced, bool isInstrumental, string sourceName)
    {
        Lines = lines;
        IsSynced = isSynced;
        IsInstrumental = isInstrumental;
        SourceName = sourceName;
    }

    public (string Current, string Next, double LineElapsedSec) GetLinesAt(double positionSec)
    {
        if (IsInstrumental)
            return ("~ Instrumental ~", string.Empty, 1.0);

        if (Lines.Count == 0)
            return (string.Empty, string.Empty, 1.0);

        if (!IsSynced)
            return (Lines[0].Text, Lines.Count > 1 ? Lines[1].Text : string.Empty, 1.0);

        int lo = 0;
        int hi = Lines.Count - 1;
        int best = -1;

        while (lo <= hi)
        {
            int mid = lo + ((hi - lo) / 2);
            if (Lines[mid].TimeSec <= positionSec)
            {
                best = mid;
                lo = mid + 1;
            }
            else
            {
                hi = mid - 1;
            }
        }

        if (best < 0)
            return (string.Empty, Lines[0].Text, 1.0);

        string current = Lines[best].Text;
        string next = best + 1 < Lines.Count ? Lines[best + 1].Text : string.Empty;
        double elapsed = Math.Max(0.0, positionSec - Lines[best].TimeSec);
        return (current, next, elapsed);
    }
}

public static class LrcParser
{
    private static readonly Regex TimestampRegex = new(
        @"\[(\d{1,3}):(\d{2})(?:[\.:](\d{1,3}))?\]",
        RegexOptions.Compiled
    );

    private static readonly Regex OffsetTagRegex = new(
        @"^\[offset:\s*([+-]?\d+)\s*\]$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled
    );

    public static ParsedLyrics Parse(string lrcContent, string sourceName)
    {
        var result = new List<LyricLine>();
        if (string.IsNullOrWhiteSpace(lrcContent))
            return new ParsedLyrics(result, false, false, sourceName);

        double lrcOffsetSec = 0.0;
        string[] rawLines = lrcContent.Replace("\r\n", "\n").Split('\n');

        foreach (string rawLine in rawLines)
        {
            string trimmed = rawLine.Trim();
            if (string.IsNullOrEmpty(trimmed))
                continue;

            Match offsetMatch = OffsetTagRegex.Match(trimmed);
            if (offsetMatch.Success && int.TryParse(offsetMatch.Groups[1].Value, out int offsetMs))
            {
                lrcOffsetSec = offsetMs / 1000.0;
                continue;
            }

            MatchCollection matches = TimestampRegex.Matches(trimmed);
            if (matches.Count == 0)
                continue;

            string text = TimestampRegex.Replace(trimmed, string.Empty).Trim();

            foreach (Match m in matches)
            {
                int minutes = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                int seconds = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                double frac = 0.0;

                if (m.Groups[3].Success)
                {
                    string f = m.Groups[3].Value;
                    frac = f.Length switch
                    {
                        1 => int.Parse(f, CultureInfo.InvariantCulture) / 10.0,
                        2 => int.Parse(f, CultureInfo.InvariantCulture) / 100.0,
                        _ => int.Parse(f[..3], CultureInfo.InvariantCulture) / 1000.0
                    };
                }

                double timeSec = Math.Max(0.0, (minutes * 60.0) + seconds + frac - lrcOffsetSec);
                result.Add(new LyricLine(timeSec, text));
            }
        }

        result.Sort((a, b) => a.TimeSec.CompareTo(b.TimeSec));
        return new ParsedLyrics(result, result.Count > 0, false, sourceName);
    }

    public static ParsedLyrics CreateDemoLyrics()
    {
        string demoLrc = string.Join("\n", new[]
        {
            "[00:00.00] ~ Floating Lyrics Test Mode ~",
            "[00:03.00] Synced lyrics are working on your device!",
            "[00:06.50] Works on PC and Mobile (tML-Pocket-Launcher)",
            "[00:10.00] Open ModConfig to adjust position, scale, and colors",
            "[00:14.00] Use /lyrics offset <ms> to fine-tune song sync",
            "[00:18.00] Use /lyrics stop to exit test mode"
        });
        return Parse(demoLrc, "Built-in Test");
    }
}
