#nullable enable
using System;
using System.Collections.Generic;
using FloatingLyrics.Config;
using FloatingLyrics.Content.Dusts;
using FloatingLyrics.UI;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace FloatingLyrics.Core;

public static class WorldLyricsManager
{
    public static int CurrentGeneration { get; private set; }
    private static string _lastSpawnedLine = string.Empty;
    private static int _demoIndex;

    private static readonly string[] DemoLines =
    {
        "~ Floating World Lyrics Active ~",
        "Per-letter ModDust glyph physics!",
        "Try Wave, Bounce, Pop, or RainbowWave",
        "Change Exit to Explode, Fall, or DriftUp"
    };

    public static void Reset()
    {
        CurrentGeneration++;
        _lastSpawnedLine = string.Empty;
    }

    public static void ClearActiveLine()
    {
        if (!string.IsNullOrEmpty(_lastSpawnedLine))
        {
            CurrentGeneration++;
            _lastSpawnedLine = string.Empty;
        }
    }

    public static void SpawnDemoLine(LyricsConfig config)
    {
        string line = DemoLines[_demoIndex % DemoLines.Length];
        _demoIndex++;
        SpawnLine(line, config, force: true);
    }

    public static void Tick(LyricsManager? manager, LyricsConfig config)
    {
        if (Main.dedServ || Main.gameMenu || manager == null)
            return;

        bool worldEnabled = config.Enabled &&
                            !manager.RuntimeHidden &&
                            (config.DisplayMode == LyricsDisplayMode.WorldParticles || config.DisplayMode == LyricsDisplayMode.Both);

        if (!worldEnabled)
        {
            ClearActiveLine();
            return;
        }

        LyricsRenderState state = manager.CurrentRenderState;
        if (!state.Visible)
        {
            ClearActiveLine();
            return;
        }

        string line = state.CurrentLine;
        if (string.IsNullOrWhiteSpace(line))
        {
            ClearActiveLine();
            return;
        }

        if (!string.Equals(line, _lastSpawnedLine, StringComparison.Ordinal))
        {
            SpawnLine(line, config, force: false);
        }
    }

    public static void SpawnLine(string rawLine, LyricsConfig config, bool force)
    {
        if (Main.dedServ || Main.LocalPlayer is not { active: true } player)
            return;

        // Sanitize & transliterate any script cleanly into ASCII glyphs covered by our ModDust atlas
        string clean = FontGlyphHelper.SanitizeForFont(null, rawLine).Trim();
        if (string.IsNullOrWhiteSpace(clean))
        {
            ClearActiveLine();
            return;
        }

        if (!force && string.Equals(rawLine, _lastSpawnedLine, StringComparison.Ordinal))
            return;

        _lastSpawnedLine = rawLine;
        CurrentGeneration++;
        int gen = CurrentGeneration;

        List<string> rows = WrapToRows(clean, Math.Clamp(config.WorldMaxLineChars, 16, 64), maxRows: 2);
        if (rows.Count == 0)
            return;

        float scale = Math.Clamp(config.WorldLetterScale, 0.35f, 1.5f);
        float spacing = Math.Clamp(config.WorldLetterSpacing, 0.7f, 1.8f);
        float heightOffset = Math.Clamp(config.WorldHeightOffset, 40f, 260f);
        float rowHeight = 26f * scale;

        Vector2 anchorWorld = player.Center - new Vector2(0f, heightOffset);
        ThemePalette theme = UiGraphics.ResolveTheme(config, Main.GlobalTimeWrappedHourly);
        int dustType = ModContent.DustType<LyricGlyphDust>();

        // Count total non-space characters across rows for smooth stagger indices
        int totalVisibleChars = 0;
        foreach (string row in rows)
        {
            foreach (char c in row)
            {
                if (!char.IsWhiteSpace(c))
                    totalVisibleChars++;
            }
        }

        int charIdx = 0;
        float topRowY = -((rows.Count - 1) * rowHeight * 0.5f);

        for (int r = 0; r < rows.Count; r++)
        {
            string row = rows[r];
            float rowWidth = MeasureRowWidth(row, scale, spacing);
            float cursorX = -(rowWidth * 0.5f);
            float rowY = topRowY + (r * rowHeight);

            for (int i = 0; i < row.Length; i++)
            {
                char ch = row[i];
                float adv = LyricGlyphDust.GetGlyphAdvance(ch) * scale * spacing;

                if (char.IsWhiteSpace(ch))
                {
                    cursorX += adv;
                    continue;
                }

                float centerX = cursorX + (adv * 0.5f);
                Vector2 layoutOffset = new(centerX, rowY);

                Color baseCol = theme.ActiveText;
                Color accCol = theme.AccentSecondary;

                Dust d = Dust.NewDustPerfect(
                    anchorWorld + layoutOffset,
                    dustType,
                    Vector2.Zero,
                    Alpha: 255,
                    newColor: baseCol,
                    Scale: scale
                );

                d.frame = LyricGlyphDust.GetGlyphFrame(LyricGlyphDust.GetGlyphIndex(ch));
                d.customData = new LyricGlyphData
                {
                    LineGeneration = gen,
                    CharIndex = charIdx,
                    LineLength = Math.Max(1, totalVisibleChars),
                    AnchorWorldPos = anchorWorld,
                    LayoutOffset = layoutOffset,
                    TargetScale = scale,
                    FollowPlayer = config.WorldFollowPlayer,
                    EmitLight = config.WorldEmitLight,
                    HeightOffset = heightOffset,
                    Style = config.WorldStyle,
                    ExitStyle = config.WorldExit,
                    BaseColor = baseCol,
                    AccentColor = accCol
                };

                charIdx++;
                cursorX += adv;
            }
        }
    }

    private static float MeasureRowWidth(string row, float scale, float spacing)
    {
        float w = 0f;
        for (int i = 0; i < row.Length; i++)
            w += LyricGlyphDust.GetGlyphAdvance(row[i]) * scale * spacing;
        return w;
    }

    private static List<string> WrapToRows(string text, int maxCharsPerRow, int maxRows)
    {
        var rows = new List<string>(maxRows);
        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
            return rows;

        string current = words[0];
        for (int i = 1; i < words.Length; i++)
        {
            string w = words[i];
            if (current.Length + 1 + w.Length <= maxCharsPerRow)
            {
                current += " " + w;
            }
            else if (rows.Count + 1 < maxRows)
            {
                rows.Add(current);
                current = w;
            }
            else
            {
                // Fit into last row cleanly with ellipsis if overflowing
                if (current.Length + 1 + w.Length <= maxCharsPerRow + 6)
                    current += " " + w;
                else
                {
                    if (!current.EndsWith("...", StringComparison.Ordinal))
                        current = current.TrimEnd() + "...";
                    break;
                }
            }
        }

        rows.Add(current);
        return rows;
    }
}
