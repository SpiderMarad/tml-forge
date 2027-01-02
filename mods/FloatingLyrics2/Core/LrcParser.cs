#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace FloatingLyrics.Core;

public sealed record LyricLine(double TimeSec, string Text);

public sealed record LyricFrame(
    int ActiveIndex,
    string Previous,
    string Current,
    string Next,
    double LineElapsedSec,
    double LineDurationSec,
    double CountdownToNextSec
);

public sealed class ParsedLyrics
{
    public IReadOnlyList<LyricLine> Lines { get; }
    public bool IsSynced { get; }
    public bool IsInstrumental { get; }
    public string SourceName { get; }
    public ProcessedLanguagePack? LanguagePack { get; set; }

    public ParsedLyrics(IReadOnlyList<LyricLine> lines, bool isSynced, bool isInstrumental, string sourceName)
    {
        Lines = lines;
        IsSynced = isSynced;
        IsInstrumental = isInstrumental;
        SourceName = sourceName;
    }

    public LyricFrame GetFrameAt(double positionSec)
    {
        if (IsInstrumental)
            return new LyricFrame(-1, string.Empty, "~ Instrumental ~", string.Empty, 1.0, 5.0, 0.0);

        if (Lines.Count == 0)
            return new LyricFrame(-1, string.Empty, string.Empty, string.Empty, 1.0, 1.0, 0.0);

        if (!IsSynced)
        {
            string cur = Lines[0].Text;
            string nxt = Lines.Count > 1 ? Lines[1].Text : string.Empty;
            return new LyricFrame(0, string.Empty, cur, nxt, 1.0, 4.0, 0.0);
        }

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
        {
            double untilFirst = Math.Max(0.0, Lines[0].TimeSec - positionSec);
            return new LyricFrame(-1, string.Empty, string.Empty, Lines[0].Text, 0.0, Math.Max(1.0, Lines[0].TimeSec), untilFirst);
        }

        string prev = best > 0 ? Lines[best - 1].Text : string.Empty;
        string current = Lines[best].Text;
        string next = best + 1 < Lines.Count ? Lines[best + 1].Text : string.Empty;

        double elapsed = Math.Max(0.0, positionSec - Lines[best].TimeSec);
        double duration = best + 1 < Lines.Count
            ? Math.Max(0.5, Lines[best + 1].TimeSec - Lines[best].TimeSec)
            : 4.5;

        double countdown = 0.0;
        if (string.IsNullOrWhiteSpace(current) && best + 1 < Lines.Count)
            countdown = Math.Max(0.0, Lines[best + 1].TimeSec - positionSec);

        return new LyricFrame(best, prev, current, next, elapsed, duration, countdown);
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

    private static readonly Regex CreditLineRegex = new(
        @"^(作词|作曲|编曲|制作人|演唱|词|曲|Lyrics\s*by|Composed\s*by|Produced\s*by|Arranged\s*by)\s*[:：]",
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
            if (CreditLineRegex.IsMatch(text))
                continue;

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

    public static ParsedLyrics CreateAutoPaced(string plainLyrics, double durationSec, string sourceName)
    {
        var lines = new List<string>();
        foreach (string raw in plainLyrics.Replace("\r\n", "\n").Split('\n'))
        {
            string t = raw.Trim();
            if (!string.IsNullOrEmpty(t) && !CreditLineRegex.IsMatch(t))
                lines.Add(t);
        }

        var timed = new List<LyricLine>(lines.Count);
        if (lines.Count == 0)
            return new ParsedLyrics(timed, false, false, sourceName);

        double totalDur = durationSec > 15.0 ? durationSec : lines.Count * 3.8;
        double startPad = Math.Min(10.0, totalDur * 0.06);
        double usable = Math.Max(10.0, totalDur - startPad - Math.Min(8.0, totalDur * 0.05));
        double step = usable / Math.Max(1, lines.Count);

        for (int i = 0; i < lines.Count; i++)
        {
            timed.Add(new LyricLine(startPad + (i * step), lines[i]));
        }

        return new ParsedLyrics(timed, true, false, sourceName);
    }

    public static ParsedLyrics CreateDemoLyrics()
    {
        string demoLrc = string.Join("\n", new[]
        {
            "[00:00.00] Floating Lyrics v1.0 - Ready for Release",
            "[00:03.20] Tap the Lyrics Config pill to switch themes & layouts",
            "[00:06.60] Drag the HUD anywhere or use Layout nudge arrows",
            "[00:10.00] Multi-language lyrics auto-romanize & translate cleanly",
            "[00:13.50] Per-song timing offsets save automatically",
            "[00:17.00] Works seamlessly on PC and Mobile (tML Pocket Launcher)",
            "[00:20.50] Run /lyrics stop anytime to exit preview mode"
        });
        return Parse(demoLrc, "Built-in Preview");
    }
}
