#nullable enable
using System;
using FloatingLyrics.Config;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ModLoader;

namespace FloatingLyrics.UI;

public static class LyricsConfigPanel
{
    public static bool IsExpanded { get; set; }

    private static bool _wasMouseDown;
    private static Rectangle _pillRect;
    private static Rectangle _panelRect;

    public static void DrawAndHandle(SpriteBatch sb, LyricsConfig config)
    {
        if (Main.gameMenu)
            return;

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Texture2D pixel = TextureAssets.MagicPixel.Value;

        // Compact frosted-glass pill at top-right (below minimap / clear of hotbar)
        const int pillW = 148;
        const int pillH = 28;
        int pillX = Math.Max(12, Main.screenWidth - pillW - 18);
        int pillY = Math.Min(Math.Max(18, Main.mapStyle == 1 ? 268 : 74), Math.Max(18, Main.screenHeight - 160));
        _pillRect = new Rectangle(pillX, pillY, pillW, pillH);

        Point mouse = new(Main.mouseX, Main.mouseY);
        bool hoverPill = _pillRect.Contains(mouse);
        bool mouseDown = Main.mouseLeft || Main.mouseLeftRelease;
        bool clicked = Main.mouseLeftRelease && hoverPill;

        // Draw pill
        Color pillFill = IsExpanded ? new Color(24, 42, 74) * 0.92f : new Color(12, 18, 30) * 0.86f;
        Color pillBorder = hoverPill || IsExpanded ? config.AccentColor : config.AccentColor * 0.55f;

        sb.Draw(pixel, _pillRect, pillFill);
        DrawRectBorder(sb, pixel, _pillRect, pillBorder, 1);
        sb.Draw(pixel, new Rectangle(_pillRect.X, _pillRect.Y, 4, _pillRect.Height), config.AccentColor);

        string pillLabel = IsExpanded ? "Lyrics Config  ▲" : "Lyrics Config  ▼";
        Vector2 labelSize = font.MeasureString(pillLabel) * 0.78f;
        Utils.DrawBorderStringFourWay(
            sb, font, pillLabel,
            _pillRect.X + 14f,
            _pillRect.Y + (_pillH - labelSize.Y) * 0.5f,
            Color.White, Color.Black, Vector2.Zero, 0.78f
        );

        if (clicked)
        {
            IsExpanded = !IsExpanded;
            Main.LocalPlayer.mouseInterface = true;
        }

        if (!IsExpanded)
        {
            _wasMouseDown = mouseDown;
            return;
        }

        // Expandable quick-config drawer directly under the pill
        const int rowH = 30;
        const int rows = 8;
        const int panelW = 276;
        int panelH = (rows * rowH) + 18;
        int panelX = Math.Clamp(pillX + pillW - panelW, 12, Math.Max(12, Main.screenWidth - panelW - 12));
        int panelY = Math.Min(pillY + pillH + 6, Math.Max(12, Main.screenHeight - panelH - 12));
        _panelRect = new Rectangle(panelX, panelY, panelW, panelH);

        if (_panelRect.Contains(mouse) || hoverPill)
        {
            Main.LocalPlayer.mouseInterface = true;
            PlayerInput.LockVanillaMousebinds();
        }

        sb.Draw(pixel, _panelRect, new Color(10, 15, 26) * 0.94f);
        DrawRectBorder(sb, pixel, _panelRect, config.AccentColor * 0.8f, 1);

        int y = panelY + 9;
        bool justClicked = Main.mouseLeftRelease && !_wasMouseDown;

        // Row 1: Enable toggle
        if (DrawRowButton(sb, pixel, font, config, panelX + 10, y, panelW - 20, rowH - 4,
            $"Overlay: {(config.Enabled ? "ON" : "OFF")}", justClicked, mouse))
        {
            config.Enabled = !config.Enabled;
            config.SaveChanges();
        }
        y += rowH;

        // Row 2: Card Style cycle
        if (DrawRowButton(sb, pixel, font, config, panelX + 10, y, panelW - 20, rowH - 4,
            $"Style: {config.CardStyle}", justClicked, mouse))
        {
            config.CardStyle = NextEnum(config.CardStyle);
            config.SaveChanges();
        }
        y += rowH;

        // Row 3: Placement preset cycle
        if (DrawRowButton(sb, pixel, font, config, panelX + 10, y, panelW - 20, rowH - 4,
            $"Placement: {config.Placement}", justClicked, mouse))
        {
            config.Placement = NextEnum(config.Placement);
            config.SaveChanges();
        }
        y += rowH;

        // Row 4: Progress style cycle
        if (DrawRowButton(sb, pixel, font, config, panelX + 10, y, panelW - 20, rowH - 4,
            $"Progress: {config.ProgressStyle}", justClicked, mouse))
        {
            config.ProgressStyle = NextEnum(config.ProgressStyle);
            config.SaveChanges();
        }
        y += rowH;

        // Row 5: Animation cycle
        if (DrawRowButton(sb, pixel, font, config, panelX + 10, y, panelW - 20, rowH - 4,
            $"Anim: {config.Animation}", justClicked, mouse))
        {
            config.Animation = NextEnum(config.Animation);
            config.SaveChanges();
        }
        y += rowH;

        // Row 6: Drag HUD toggle
        if (DrawRowButton(sb, pixel, font, config, panelX + 10, y, panelW - 20, rowH - 4,
            $"Drag HUD: {(FloatingLyricsSystem.DragEditMode ? "UNLOCKED" : "LOCKED")}", justClicked, mouse))
        {
            FloatingLyricsSystem.DragEditMode = !FloatingLyricsSystem.DragEditMode;
        }
        y += rowH;

        // Row 7: Offset -250ms / +250ms
        int halfW = (panelW - 26) / 2;
        if (DrawRowButton(sb, pixel, font, config, panelX + 10, y, halfW, rowH - 4,
            "Offset -250ms", justClicked, mouse))
        {
            config.SyncOffsetMs = Math.Clamp(config.SyncOffsetMs - 250, -5000, 5000);
            config.SaveChanges();
        }
        if (DrawRowButton(sb, pixel, font, config, panelX + 16 + halfW, y, halfW, rowH - 4,
            "Offset +250ms", justClicked, mouse))
        {
            config.SyncOffsetMs = Math.Clamp(config.SyncOffsetMs + 250, -5000, 5000);
            config.SaveChanges();
        }
        y += rowH;

        // Row 8: Scale - / + + current offset readout
        int qW = (panelW - 32) / 3;
        if (DrawRowButton(sb, pixel, font, config, panelX + 10, y, qW, rowH - 4,
            "Scale -", justClicked, mouse))
        {
            config.TextScale = Math.Clamp(config.TextScale - 0.1f, 0.5f, 2.5f);
            config.SaveChanges();
        }
        if (DrawRowButton(sb, pixel, font, config, panelX + 16 + qW, y, qW, rowH - 4,
            "Scale +", justClicked, mouse))
        {
            config.TextScale = Math.Clamp(config.TextScale + 0.1f, 0.5f, 2.5f);
            config.SaveChanges();
        }
        string offText = config.SyncOffsetMs >= 0 ? $"+{config.SyncOffsetMs}ms" : $"{config.SyncOffsetMs}ms";
        Vector2 offSize = font.MeasureString(offText) * 0.72f;
        Utils.DrawBorderStringFourWay(
            sb, font, offText,
            panelX + 22 + (qW * 2) + ((qW - offSize.X) * 0.5f),
            y + ((rowH - 4 - offSize.Y) * 0.5f),
            config.TrackHeaderColor, Color.Black, Vector2.Zero, 0.72f
        );

        _wasMouseDown = mouseDown;
    }

    private static bool DrawRowButton(
        SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, LyricsConfig config,
        int x, int y, int w, int h, string label, bool justClicked, Point mouse)
    {
        var rect = new Rectangle(x, y, w, h);
        bool hover = rect.Contains(mouse);
        Color fill = hover ? new Color(34, 56, 94) * 0.95f : new Color(20, 29, 46) * 0.9f;
        sb.Draw(pixel, rect, fill);
        DrawRectBorder(sb, pixel, rect, hover ? config.AccentColor : Color.White * 0.18f, 1);

        Vector2 size = font.MeasureString(label) * 0.74f;
        Utils.DrawBorderStringFourWay(
            sb, font, label,
            x + 10f,
            y + ((h - size.Y) * 0.5f),
            Color.White, Color.Black, Vector2.Zero, 0.74f
        );

        return justClicked && hover;
    }

    private static void DrawRectBorder(SpriteBatch sb, Texture2D pixel, Rectangle rect, Color color, int thickness)
    {
        sb.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, thickness), color);
        sb.Draw(pixel, new Rectangle(rect.X, rect.Bottom - thickness, rect.Width, thickness), color);
        sb.Draw(pixel, new Rectangle(rect.X, rect.Y, thickness, rect.Height), color);
        sb.Draw(pixel, new Rectangle(rect.Right - thickness, rect.Y, thickness, rect.Height), color);
    }

    private static T NextEnum<T>(T current) where T : struct, Enum
    {
        T[] values = Enum.GetValues<T>();
        int idx = Array.IndexOf(values, current);
        return values[(idx + 1) % values.Length];
    }
}
