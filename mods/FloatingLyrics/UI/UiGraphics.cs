#nullable enable
using System;
using FloatingLyrics.Config;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace FloatingLyrics.UI;

public readonly record struct ThemePalette(
    Color FillTop,
    Color FillBottom,
    Color Border,
    Color Accent,
    Color AccentSecondary,
    Color HeaderText,
    Color ActiveText,
    Color SubText,
    Color NextText,
    Color Shadow,
    bool IsMinimal
);

public static class UiGraphics
{
    private const int CornerTexSize = 48;
    private const int CornerRadius = 14;

    private static Texture2D? _roundedFillTex;
    private static Texture2D? _roundedBorderTex;
    private static Texture2D? _softGlowTex;

    public static void EnsureTextures()
    {
        if (_roundedFillTex != null && !_roundedFillTex.IsDisposed)
            return;

        GraphicsDevice? gd = Main.graphics?.GraphicsDevice;
        if (gd == null)
            return;

        _roundedFillTex = BuildRoundedTexture(gd, CornerTexSize, CornerRadius, borderOnly: false);
        _roundedBorderTex = BuildRoundedTexture(gd, CornerTexSize, CornerRadius, borderOnly: true);
        _softGlowTex = BuildSoftCircleTexture(gd, 32);
    }

    public static void DisposeTextures()
    {
        Texture2D? t1 = _roundedFillTex;
        Texture2D? t2 = _roundedBorderTex;
        Texture2D? t3 = _softGlowTex;
        _roundedFillTex = null;
        _roundedBorderTex = null;
        _softGlowTex = null;

        Main.QueueMainThreadAction(() =>
        {
            t1?.Dispose();
            t2?.Dispose();
            t3?.Dispose();
        });
    }

    public static ThemePalette ResolveTheme(LyricsConfig config, double timeSec)
    {
        float wave = 0.5f + (0.5f * MathF.Sin((float)timeSec * 0.9f));

        return config.Theme switch
        {
            LyricsTheme.Midnight => new ThemePalette(
                new Color(11, 14, 30), new Color(18, 20, 44),
                new Color(138, 126, 255), new Color(128, 118, 255), new Color(90, 210, 255),
                new Color(180, 175, 255), Color.White, new Color(175, 220, 255), new Color(172, 180, 218),
                new Color(5, 6, 16), false),

            LyricsTheme.Aurora => new ThemePalette(
                new Color(10, 22, 30), new Color(16, 16, 34),
                Color.Lerp(new Color(62, 232, 198), new Color(164, 112, 255), wave),
                Color.Lerp(new Color(52, 228, 192), new Color(148, 118, 255), wave),
                Color.Lerp(new Color(148, 118, 255), new Color(75, 198, 255), wave),
                Color.Lerp(new Color(140, 245, 225), new Color(195, 175, 255), wave),
                Color.White, new Color(185, 240, 235), new Color(175, 210, 215),
                new Color(4, 10, 16), false),

            LyricsTheme.Sunset => new ThemePalette(
                new Color(30, 14, 24), new Color(22, 12, 26),
                new Color(255, 146, 112), new Color(255, 118, 134), new Color(255, 196, 104),
                new Color(255, 195, 152), Color.White, new Color(255, 214, 182), new Color(222, 186, 192),
                new Color(14, 5, 10), false),

            LyricsTheme.Sakura => new ThemePalette(
                new Color(30, 16, 28), new Color(22, 14, 24),
                new Color(255, 168, 206), new Color(255, 142, 194), new Color(255, 204, 226),
                new Color(255, 196, 224), Color.White, new Color(255, 218, 236), new Color(226, 192, 210),
                new Color(16, 6, 14), false),

            LyricsTheme.Emerald => new ThemePalette(
                new Color(10, 24, 22), new Color(9, 18, 20),
                new Color(88, 236, 170), new Color(68, 228, 156), new Color(128, 248, 214),
                new Color(152, 246, 202), Color.White, new Color(186, 244, 216), new Color(170, 214, 196),
                new Color(4, 12, 10), false),

            LyricsTheme.Neon => new ThemePalette(
                new Color(8, 10, 20), new Color(12, 8, 24),
                new Color(62, 236, 255), new Color(56, 228, 255), new Color(255, 76, 198),
                new Color(112, 244, 255), new Color(248, 254, 255), new Color(255, 168, 232), new Color(172, 202, 228),
                new Color(2, 4, 12), false),

            LyricsTheme.Minimal => new ThemePalette(
                Color.Transparent, Color.Transparent,
                Color.Transparent, new Color(110, 210, 255), new Color(160, 225, 255),
                new Color(165, 225, 255), Color.White, new Color(190, 226, 255), new Color(205, 216, 232),
                new Color(0, 0, 0), true),

            LyricsTheme.Custom => new ThemePalette(
                new Color(12, 17, 28), new Color(9, 13, 22),
                config.AccentColor, config.AccentColor, config.TrackHeaderColor,
                config.TrackHeaderColor, config.ActiveLineColor, config.TrackHeaderColor, config.NextLineColor,
                new Color(4, 7, 14), false),

            _ => new ThemePalette( // Glass (default)
                new Color(14, 21, 36), new Color(10, 15, 28),
                new Color(128, 204, 255), new Color(96, 202, 255), new Color(146, 164, 255),
                new Color(156, 218, 255), Color.White, new Color(188, 228, 255), new Color(182, 200, 226),
                new Color(4, 8, 16), false)
        };
    }

    public static void DrawRoundedCard(SpriteBatch sb, Rectangle rect, Color fillColor, Color borderColor, float opacity, bool drawShadow = true, bool drawSheen = true)
    {
        EnsureTextures();
        if (_roundedFillTex == null || _roundedBorderTex == null)
        {
            Texture2D px = TextureAssets.MagicPixel.Value;
            sb.Draw(px, rect, fillColor * opacity);
            return;
        }

        if (drawShadow)
        {
            Rectangle shadowRect = new(rect.X - 3, rect.Y + 4, rect.Width + 6, rect.Height + 4);
            DrawNineSlice(sb, _roundedFillTex, shadowRect, Color.Black * (opacity * 0.42f), 12);
        }

        DrawNineSlice(sb, _roundedFillTex, rect, fillColor * opacity, 12);

        if (drawSheen && rect.Height >= 22)
        {
            // Subtle frosted top specular highlight
            Rectangle sheenRect = new(rect.X + 4, rect.Y + 1, Math.Max(4, rect.Width - 8), Math.Max(4, rect.Height / 3));
            DrawNineSlice(sb, _roundedFillTex, sheenRect, Color.White * (opacity * 0.06f), 8);
        }

        if (borderColor.A > 0)
        {
            DrawNineSlice(sb, _roundedBorderTex, rect, borderColor * Math.Min(1f, opacity * 0.72f + 0.18f), 12);
        }
    }

    public static void DrawPill(SpriteBatch sb, Rectangle rect, Color fillColor, Color borderColor)
    {
        EnsureTextures();
        int corner = Math.Min(10, Math.Min(rect.Width, rect.Height) / 2);
        if (_roundedFillTex == null || _roundedBorderTex == null)
        {
            Texture2D px = TextureAssets.MagicPixel.Value;
            sb.Draw(px, rect, fillColor);
            return;
        }

        DrawNineSlice(sb, _roundedFillTex, rect, fillColor, corner);
        if (borderColor.A > 0)
            DrawNineSlice(sb, _roundedBorderTex, rect, borderColor, corner);
    }

    public static void DrawGlowDot(SpriteBatch sb, Vector2 center, float diameter, Color color)
    {
        EnsureTextures();
        if (_softGlowTex == null)
            return;

        int d = Math.Max(2, (int)diameter);
        sb.Draw(_softGlowTex, new Rectangle((int)(center.X - d * 0.5f), (int)(center.Y - d * 0.5f), d, d), color);
    }

    public static void DrawEqualizerIcon(SpriteBatch sb, int x, int y, int height, bool playing, Color accent, Color accent2, double timeSec)
    {
        Texture2D px = TextureAssets.MagicPixel.Value;
        const int bars = 4;
        const int barW = 2;
        const int gap = 2;

        if (!playing)
        {
            // Clean pause bars
            int ph = Math.Max(6, height - 4);
            sb.Draw(px, new Rectangle(x + 2, y + 2, 3, ph), accent * 0.85f);
            sb.Draw(px, new Rectangle(x + 8, y + 2, 3, ph), accent * 0.85f);
            return;
        }

        for (int i = 0; i < bars; i++)
        {
            float phase = (float)(timeSec * (5.2 + i * 1.45) + i * 1.7);
            float level = 0.28f + 0.72f * (0.5f + 0.5f * MathF.Sin(phase));
            int bh = Math.Max(3, (int)(height * level));
            int bx = x + (i * (barW + gap));
            int by = y + (height - bh);
            Color c = Color.Lerp(accent, accent2, i / (float)(bars - 1));
            sb.Draw(px, new Rectangle(bx, by, barW, bh), c);
        }
    }

    public static void DrawMusicNoteIcon(SpriteBatch sb, int x, int y, Color color)
    {
        Texture2D px = TextureAssets.MagicPixel.Value;
        // Stem
        sb.Draw(px, new Rectangle(x + 5, y + 1, 2, 9), color);
        // Flag
        sb.Draw(px, new Rectangle(x + 7, y + 1, 4, 2), color);
        sb.Draw(px, new Rectangle(x + 9, y + 3, 2, 2), color);
        // Note head
        sb.Draw(px, new Rectangle(x + 1, y + 8, 5, 4), color);
    }

    public static void DrawChevron(SpriteBatch sb, int cx, int cy, bool up, Color color)
    {
        Texture2D px = TextureAssets.MagicPixel.Value;
        for (int i = 0; i < 4; i++)
        {
            int dy = up ? i : (3 - i);
            sb.Draw(px, new Rectangle(cx - i, cy + dy, 2, 2), color);
            sb.Draw(px, new Rectangle(cx + i, cy + dy, 2, 2), color);
        }
    }

    private static void DrawNineSlice(SpriteBatch sb, Texture2D tex, Rectangle dest, Color color, int border)
    {
        int b = Math.Min(border, Math.Min(dest.Width / 2, dest.Height / 2));
        if (b <= 0)
        {
            sb.Draw(tex, dest, color);
            return;
        }

        int sw = tex.Width;
        int sh = tex.Height;
        int sbord = Math.Min(CornerRadius + 1, sw / 3);

        int[] sx = { 0, sbord, sw - sbord, sw };
        int[] sy = { 0, sbord, sh - sbord, sh };
        int[] dx = { dest.X, dest.X + b, dest.Right - b, dest.Right };
        int[] dy = { dest.Y, dest.Y + b, dest.Bottom - b, dest.Bottom };

        for (int row = 0; row < 3; row++)
        {
            int dh = dy[row + 1] - dy[row];
            if (dh <= 0) continue;
            int shSeg = sy[row + 1] - sy[row];

            for (int col = 0; col < 3; col++)
            {
                int dw = dx[col + 1] - dx[col];
                if (dw <= 0) continue;
                int swSeg = sx[col + 1] - sx[col];

                sb.Draw(
                    tex,
                    new Rectangle(dx[col], dy[row], dw, dh),
                    new Rectangle(sx[col], sy[row], swSeg, shSeg),
                    color
                );
            }
        }
    }

    private static Texture2D BuildRoundedTexture(GraphicsDevice gd, int size, int radius, bool borderOnly)
    {
        var tex = new Texture2D(gd, size, size);
        var data = new Color[size * size];

        float half = size * 0.5f;
        float innerHalf = half - radius - 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = MathF.Abs((x + 0.5f) - half) - innerHalf;
                float py = MathF.Abs((y + 0.5f) - half) - innerHalf;
                float dist = MathF.Sqrt(MathF.Max(px, 0f) * MathF.Max(px, 0f) + MathF.Max(py, 0f) * MathF.Max(py, 0f))
                             + MathF.Min(MathF.Max(px, py), 0f) - radius;

                float alpha;
                if (borderOnly)
                {
                    float ring = MathF.Abs(dist + 0.8f);
                    alpha = Math.Clamp(1.1f - ring, 0f, 1f);
                }
                else
                {
                    alpha = Math.Clamp(0.5f - dist, 0f, 1f);
                }

                byte a = (byte)(alpha * 255f);
                data[(y * size) + x] = new Color(a, a, a, a); // Premultiplied white
            }
        }

        tex.SetData(data);
        return tex;
    }

    private static Texture2D BuildSoftCircleTexture(GraphicsDevice gd, int size)
    {
        var tex = new Texture2D(gd, size, size);
        var data = new Color[size * size];
        float half = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) - half;
                float dy = (y + 0.5f) - half;
                float norm = MathF.Sqrt(dx * dx + dy * dy) / half;
                float alpha = MathF.Pow(Math.Clamp(1f - norm, 0f, 1f), 1.8f);
                byte a = (byte)(alpha * 255f);
                data[(y * size) + x] = new Color(a, a, a, a);
            }
        }

        tex.SetData(data);
        return tex;
    }
}
