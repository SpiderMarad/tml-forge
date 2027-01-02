#nullable enable
using System;
using FloatingLyrics.Config;
using FloatingLyrics.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;

namespace FloatingLyrics.UI;

public static class LyricsConfigPanel
{
    private enum ConfigTab { Look, World, Layout, SyncLang }

    public static bool IsExpanded { get; set; }

    private static ConfigTab _activeTab = ConfigTab.Look;
    private static bool _wasMouseDown;
    private static bool _pillPointerDown;
    private static bool _pillDragged;
    private static Point _pillPressStart;
    private static Vector2 _pillDragOffset;

    private static Rectangle _pillRect;
    private static Rectangle _panelRect;

    public static bool IsPointOverPanel(Point p)
    {
        if (_pillRect.Width > 0 && _pillRect.Contains(p))
            return true;
        if (IsExpanded && _panelRect.Width > 0 && _panelRect.Contains(p))
            return true;
        return false;
    }

    public static void DrawAndHandle(SpriteBatch sb, LyricsConfig config)
    {
        if (Main.gameMenu)
            return;

        if (!config.ShowConfigPill && !IsExpanded)
        {
            _pillRect = Rectangle.Empty;
            _panelRect = Rectangle.Empty;
            _wasMouseDown = Main.mouseLeft;
            return;
        }

        double nowSec = Main.GlobalTimeWrappedHourly;
        ThemePalette theme = UiGraphics.ResolveTheme(config, nowSec);
        DynamicSpriteFont font = FontAssets.MouseText.Value;

        Point mouse = new(Main.mouseX, Main.mouseY);
        bool isPressed = Main.mouseLeft;
        bool justPressed = isPressed && !_wasMouseDown;
        bool justReleased = !isPressed && _wasMouseDown;

        // Draggable frosted pill
        const int pillW = 132;
        const int pillH = 28;
        int pillCenterX = (int)Math.Clamp(Main.screenWidth * (config.ConfigPillXPercent / 100f), (pillW * 0.5f) + 8f, Math.Max((pillW * 0.5f) + 8f, Main.screenWidth - (pillW * 0.5f) - 8f));
        int pillCenterY = (int)Math.Clamp(Main.screenHeight * (config.ConfigPillYPercent / 100f), (pillH * 0.5f) + 8f, Math.Max((pillH * 0.5f) + 8f, Main.screenHeight - (pillH * 0.5f) - 8f));
        _pillRect = new Rectangle(pillCenterX - (pillW / 2), pillCenterY - (pillH / 2), pillW, pillH);

        bool hoverPill = _pillRect.Contains(mouse);

        if (justPressed && hoverPill)
        {
            _pillPointerDown = true;
            _pillDragged = false;
            _pillPressStart = mouse;
            _pillDragOffset = new Vector2(mouse.X - _pillRect.Center.X, mouse.Y - _pillRect.Center.Y);
        }
        else if (isPressed && _pillPointerDown)
        {
            int moveDist = Math.Abs(mouse.X - _pillPressStart.X) + Math.Abs(mouse.Y - _pillPressStart.Y);
            if (moveDist > 8)
            {
                _pillDragged = true;
                float nx = mouse.X - _pillDragOffset.X;
                float ny = mouse.Y - _pillDragOffset.Y;
                config.ConfigPillXPercent = Math.Clamp((nx / Math.Max(1f, Main.screenWidth)) * 100f, 3f, 97f);
                config.ConfigPillYPercent = Math.Clamp((ny / Math.Max(1f, Main.screenHeight)) * 100f, 3f, 97f);
            }
        }
        else if (justReleased && _pillPointerDown)
        {
            _pillPointerDown = false;
            if (_pillDragged)
            {
                config.SaveChanges();
            }
            else if (hoverPill)
            {
                IsExpanded = !IsExpanded;
            }
            _pillDragged = false;
        }

        pillCenterX = (int)Math.Clamp(Main.screenWidth * (config.ConfigPillXPercent / 100f), (pillW * 0.5f) + 8f, Math.Max((pillW * 0.5f) + 8f, Main.screenWidth - (pillW * 0.5f) - 8f));
        pillCenterY = (int)Math.Clamp(Main.screenHeight * (config.ConfigPillYPercent / 100f), (pillH * 0.5f) + 8f, Math.Max((pillH * 0.5f) + 8f, Main.screenHeight - (pillH * 0.5f) - 8f));
        _pillRect = new Rectangle(pillCenterX - (pillW / 2), pillCenterY - (pillH / 2), pillW, pillH);

        if (hoverPill || _pillPointerDown)
            Main.LocalPlayer.mouseInterface = true;

        Color pillFill = IsExpanded ? new Color(22, 34, 58) * 0.94f : new Color(12, 18, 32) * 0.88f;
        Color pillBorder = (hoverPill || IsExpanded) ? theme.Accent : theme.Accent * 0.55f;
        UiGraphics.DrawPill(sb, _pillRect, pillFill, pillBorder);

        UiGraphics.DrawMusicNoteIcon(sb, _pillRect.X + 10, _pillRect.Y + 8, theme.Accent);
        const string pillText = "Lyrics";
        Vector2 pSize = font.MeasureString(pillText) * 0.80f;
        Utils.DrawBorderStringFourWay(
            sb, font, pillText,
            _pillRect.X + 28f,
            _pillRect.Y + ((pillH - pSize.Y) * 0.5f) + 1f,
            Color.White, Color.Black, Vector2.Zero, 0.80f
        );
        UiGraphics.DrawChevron(sb, _pillRect.Right - 16, _pillRect.Y + 11, IsExpanded, theme.HeaderText);

        if (!IsExpanded)
        {
            _panelRect = Rectangle.Empty;
            _wasMouseDown = isPressed;
            return;
        }

        const int panelW = 296;
        const int rowH = 30;
        const int tabH = 26;
        const int rows = 7;
        int panelH = tabH + (rows * rowH) + 26;

        int panelX = Math.Clamp(_pillRect.Right - panelW, 12, Math.Max(12, Main.screenWidth - panelW - 12));
        int panelY = _pillRect.Bottom + 6;
        if (panelY + panelH > Main.screenHeight - 12)
            panelY = Math.Max(12, _pillRect.Y - panelH - 6);

        _panelRect = new Rectangle(panelX, panelY, panelW, panelH);

        if (_panelRect.Contains(mouse))
            Main.LocalPlayer.mouseInterface = true;

        UiGraphics.DrawRoundedCard(sb, _panelRect, new Color(10, 15, 26), theme.Accent, 0.94f, drawShadow: true, drawSheen: true);

        // 4-tab bar: Look | World | Layout | Sync
        int tabX = panelX + 10;
        int tabY = panelY + 9;
        int tabGap = 4;
        int tabW = (panelW - 20 - (tabGap * 3)) / 4;
        DrawTabButton(sb, font, theme, tabX, tabY, tabW, tabH, "Look", _activeTab == ConfigTab.Look, justPressed, mouse, () => _activeTab = ConfigTab.Look);
        DrawTabButton(sb, font, theme, tabX + (tabW + tabGap), tabY, tabW, tabH, "World", _activeTab == ConfigTab.World, justPressed, mouse, () => _activeTab = ConfigTab.World);
        DrawTabButton(sb, font, theme, tabX + ((tabW + tabGap) * 2), tabY, tabW, tabH, "Layout", _activeTab == ConfigTab.Layout, justPressed, mouse, () => _activeTab = ConfigTab.Layout);
        DrawTabButton(sb, font, theme, tabX + ((tabW + tabGap) * 3), tabY, tabW, tabH, "Sync", _activeTab == ConfigTab.SyncLang, justPressed, mouse, () => _activeTab = ConfigTab.SyncLang);

        int x = panelX + 10;
        int fullW = panelW - 20;
        int y = tabY + tabH + 8;

        switch (_activeTab)
        {
            case ConfigTab.Look:
                DrawLookTab(sb, font, config, theme, x, y, fullW, rowH, justPressed, mouse);
                break;
            case ConfigTab.World:
                DrawWorldTab(sb, font, config, theme, x, y, fullW, rowH, justPressed, mouse);
                break;
            case ConfigTab.Layout:
                DrawLayoutTab(sb, font, config, theme, x, y, fullW, rowH, justPressed, mouse);
                break;
            case ConfigTab.SyncLang:
                DrawSyncLangTab(sb, font, config, theme, x, y, fullW, rowH, justPressed, mouse);
                break;
        }

        _wasMouseDown = isPressed;
    }

    private static void DrawLookTab(
        SpriteBatch sb, DynamicSpriteFont font, LyricsConfig config, ThemePalette theme,
        int x, int y, int w, int rowH, bool justPressed, Point mouse)
    {
        int bh = rowH - 4;
        int halfW = (w - 6) / 2;
        int thirdW = (w - 12) / 3;

        if (DrawButton(sb, font, theme, x, y, halfW, bh, $"Mod: {(config.Enabled ? "ON" : "OFF")}", config.Enabled, justPressed, mouse))
        {
            config.Enabled = !config.Enabled;
            config.SaveChanges();
        }
        if (DrawButton(sb, font, theme, x + halfW + 6, y, halfW, bh, $"Theme: {config.Theme}", true, justPressed, mouse))
        {
            config.Theme = NextEnum(config.Theme);
            config.SaveChanges();
        }
        y += rowH;

        if (DrawButton(sb, font, theme, x, y, w, bh, $"Mode: {FormatDisplayMode(config.DisplayMode)}", true, justPressed, mouse))
        {
            config.DisplayMode = NextEnum(config.DisplayMode);
            config.SaveChanges();
        }
        y += rowH;

        if (DrawButton(sb, font, theme, x, y, halfW, bh, $"Lines: {config.LayoutStyle}", false, justPressed, mouse))
        {
            config.LayoutStyle = NextEnum(config.LayoutStyle);
            config.SaveChanges();
        }
        if (DrawButton(sb, font, theme, x + halfW + 6, y, halfW, bh, $"Anim: {config.Animation}", false, justPressed, mouse))
        {
            config.Animation = NextEnum(config.Animation);
            config.SaveChanges();
        }
        y += rowH;

        if (DrawButton(sb, font, theme, x, y, w, bh, $"Progress Bar: {config.ProgressStyle}", false, justPressed, mouse))
        {
            config.ProgressStyle = NextEnum(config.ProgressStyle);
            config.SaveChanges();
        }
        y += rowH;

        if (DrawButton(sb, font, theme, x, y, halfW, bh, $"Header: {(config.ShowTrackHeader ? "ON" : "OFF")}", config.ShowTrackHeader, justPressed, mouse))
        {
            config.ShowTrackHeader = !config.ShowTrackHeader;
            config.SaveChanges();
        }
        if (DrawButton(sb, font, theme, x + halfW + 6, y, halfW, bh, $"EQ Bars: {(config.ShowEqualizer ? "ON" : "OFF")}", config.ShowEqualizer, justPressed, mouse))
        {
            config.ShowEqualizer = !config.ShowEqualizer;
            config.SaveChanges();
        }
        y += rowH;

        if (DrawButton(sb, font, theme, x, y, thirdW, bh, "Scale -", false, justPressed, mouse))
        {
            config.TextScale = MathF.Round(Math.Clamp(config.TextScale - 0.05f, 0.55f, 2.2f), 2);
            config.SaveChanges();
        }
        DrawReadout(sb, font, theme, x + thirdW + 6, y, thirdW, bh, $"{config.TextScale:0.00}x");
        if (DrawButton(sb, font, theme, x + ((thirdW + 6) * 2), y, thirdW, bh, "Scale +", false, justPressed, mouse))
        {
            config.TextScale = MathF.Round(Math.Clamp(config.TextScale + 0.05f, 0.55f, 2.2f), 2);
            config.SaveChanges();
        }
        y += rowH;

        if (DrawButton(sb, font, theme, x, y, thirdW, bh, "Glass -", false, justPressed, mouse))
        {
            config.BackdropOpacity = MathF.Round(Math.Clamp(config.BackdropOpacity - 0.1f, 0f, 1f), 2);
            config.SaveChanges();
        }
        DrawReadout(sb, font, theme, x + thirdW + 6, y, thirdW, bh, $"{(int)(config.BackdropOpacity * 100)}%");
        if (DrawButton(sb, font, theme, x + ((thirdW + 6) * 2), y, thirdW, bh, "Glass +", false, justPressed, mouse))
        {
            config.BackdropOpacity = MathF.Round(Math.Clamp(config.BackdropOpacity + 0.1f, 0f, 1f), 2);
            config.SaveChanges();
        }
    }

    private static void DrawWorldTab(
        SpriteBatch sb, DynamicSpriteFont font, LyricsConfig config, ThemePalette theme,
        int x, int y, int w, int rowH, bool justPressed, Point mouse)
    {
        int bh = rowH - 4;
        int halfW = (w - 6) / 2;
        int thirdW = (w - 12) / 3;

        // Row 1: DisplayMode (Both / WorldParticles / ScreenOverlay)
        if (DrawButton(sb, font, theme, x, y, w, bh, $"Mode: {FormatDisplayMode(config.DisplayMode)}", config.DisplayMode != LyricsDisplayMode.ScreenOverlay, justPressed, mouse))
        {
            config.DisplayMode = NextEnum(config.DisplayMode);
            config.SaveChanges();
        }
        y += rowH;

        // Row 2: Particle Float Style
        if (DrawButton(sb, font, theme, x, y, w, bh, $"Float Style: {config.WorldStyle}", true, justPressed, mouse))
        {
            config.WorldStyle = NextEnum(config.WorldStyle);
            config.SaveChanges();
        }
        y += rowH;

        // Row 3: Particle Exit Physics
        if (DrawButton(sb, font, theme, x, y, w, bh, $"Exit Physics: {config.WorldExit}", false, justPressed, mouse))
        {
            config.WorldExit = NextEnum(config.WorldExit);
            config.SaveChanges();
        }
        y += rowH;

        // Row 4: Anchor Mode (Follow Player vs Pin In World) + Glow Light
        if (DrawButton(sb, font, theme, x, y, halfW, bh, config.WorldFollowPlayer ? "Anchor: Follow" : "Anchor: Pin", config.WorldFollowPlayer, justPressed, mouse))
        {
            config.WorldFollowPlayer = !config.WorldFollowPlayer;
            config.SaveChanges();
        }
        if (DrawButton(sb, font, theme, x + halfW + 6, y, halfW, bh, $"Glow: {(config.WorldEmitLight ? "ON" : "OFF")}", config.WorldEmitLight, justPressed, mouse))
        {
            config.WorldEmitLight = !config.WorldEmitLight;
            config.SaveChanges();
        }
        y += rowH;

        // Row 5: Float Height - / +
        if (DrawButton(sb, font, theme, x, y, thirdW, bh, "Height -", false, justPressed, mouse))
        {
            config.WorldHeightOffset = Math.Clamp(config.WorldHeightOffset - 16f, 40f, 260f);
            config.SaveChanges();
        }
        DrawReadout(sb, font, theme, x + thirdW + 6, y, thirdW, bh, $"{config.WorldHeightOffset:0}px");
        if (DrawButton(sb, font, theme, x + ((thirdW + 6) * 2), y, thirdW, bh, "Height +", false, justPressed, mouse))
        {
            config.WorldHeightOffset = Math.Clamp(config.WorldHeightOffset + 16f, 40f, 260f);
            config.SaveChanges();
        }
        y += rowH;

        // Row 6: Particle Letter Scale - / +
        if (DrawButton(sb, font, theme, x, y, thirdW, bh, "Size -", false, justPressed, mouse))
        {
            config.WorldLetterScale = MathF.Round(Math.Clamp(config.WorldLetterScale - 0.06f, 0.35f, 1.5f), 2);
            config.SaveChanges();
        }
        DrawReadout(sb, font, theme, x + thirdW + 6, y, thirdW, bh, $"{config.WorldLetterScale:0.00}x");
        if (DrawButton(sb, font, theme, x + ((thirdW + 6) * 2), y, thirdW, bh, "Size +", false, justPressed, mouse))
        {
            config.WorldLetterScale = MathF.Round(Math.Clamp(config.WorldLetterScale + 0.06f, 0.35f, 1.5f), 2);
            config.SaveChanges();
        }
        y += rowH;

        // Row 7: Instant Spawn Demo Line + Clear
        if (DrawButton(sb, font, theme, x, y, halfW, bh, "Spawn Test Line", true, justPressed, mouse))
        {
            WorldLyricsManager.SpawnDemoLine(config);
        }
        if (DrawButton(sb, font, theme, x + halfW + 6, y, halfW, bh, "Clear Particles", false, justPressed, mouse))
        {
            WorldLyricsManager.ClearActiveLine();
        }
    }

    private static void DrawLayoutTab(
        SpriteBatch sb, DynamicSpriteFont font, LyricsConfig config, ThemePalette theme,
        int x, int y, int w, int rowH, bool justPressed, Point mouse)
    {
        int bh = rowH - 4;
        int halfW = (w - 6) / 2;
        int thirdW = (w - 12) / 3;

        if (DrawButton(sb, font, theme, x, y, w, bh, $"HUD Placement: {config.Placement}", true, justPressed, mouse))
        {
            config.Placement = NextEnum(config.Placement);
            config.SaveChanges();
        }
        y += rowH;

        if (DrawButton(sb, font, theme, x, y, w, bh, $"Drag HUD: {(FloatingLyricsSystem.DragEditMode ? "UNLOCKED (Drag Card)" : "LOCKED")}", FloatingLyricsSystem.DragEditMode, justPressed, mouse))
        {
            if (config.DisplayMode == LyricsDisplayMode.WorldParticles)
                config.DisplayMode = LyricsDisplayMode.Both;
            FloatingLyricsSystem.DragEditMode = !FloatingLyricsSystem.DragEditMode;
            config.SaveChanges();
        }
        y += rowH;

        if (DrawButton(sb, font, theme, x, y, thirdW, bh, "Left", false, justPressed, mouse))
            NudgePosition(config, -4f, 0f);
        if (DrawButton(sb, font, theme, x + thirdW + 6, y, thirdW, bh, "Up", false, justPressed, mouse))
            NudgePosition(config, 0f, -4f);
        if (DrawButton(sb, font, theme, x + ((thirdW + 6) * 2), y, thirdW, bh, "Right", false, justPressed, mouse))
            NudgePosition(config, 4f, 0f);
        y += rowH;

        DrawReadout(sb, font, theme, x, y, thirdW, bh, $"{config.ScreenXPercent:0}%,{config.ScreenYPercent:0}%");
        if (DrawButton(sb, font, theme, x + thirdW + 6, y, thirdW, bh, "Down", false, justPressed, mouse))
            NudgePosition(config, 0f, 4f);
        if (DrawButton(sb, font, theme, x + ((thirdW + 6) * 2), y, thirdW, bh, "Center", false, justPressed, mouse))
        {
            config.Placement = LyricsPlacement.TopCenter;
            config.ScreenXPercent = 50f;
            config.ScreenYPercent = 14f;
            config.SaveChanges();
        }
        y += rowH;

        if (DrawButton(sb, font, theme, x, y, thirdW, bh, "Width -", false, justPressed, mouse))
        {
            config.MaxBoxWidth = Math.Clamp(config.MaxBoxWidth - 40f, 260f, 1100f);
            config.SaveChanges();
        }
        DrawReadout(sb, font, theme, x + thirdW + 6, y, thirdW, bh, $"{config.MaxBoxWidth:0}px");
        if (DrawButton(sb, font, theme, x + ((thirdW + 6) * 2), y, thirdW, bh, "Width +", false, justPressed, mouse))
        {
            config.MaxBoxWidth = Math.Clamp(config.MaxBoxWidth + 40f, 260f, 1100f);
            config.SaveChanges();
        }
        y += rowH;

        if (DrawButton(sb, font, theme, x, y, halfW, bh, $"AutoHide: {(config.HideWhenPaused ? "ON" : "OFF")}", config.HideWhenPaused, justPressed, mouse))
        {
            config.HideWhenPaused = !config.HideWhenPaused;
            config.SaveChanges();
        }
        if (DrawButton(sb, font, theme, x + halfW + 6, y, halfW, bh, $"Timestamps: {(config.ShowTimestamps ? "ON" : "OFF")}", config.ShowTimestamps, justPressed, mouse))
        {
            config.ShowTimestamps = !config.ShowTimestamps;
            config.SaveChanges();
        }
        y += rowH;

        if (DrawButton(sb, font, theme, x, y, w, bh, "Close Menu", false, justPressed, mouse))
        {
            IsExpanded = false;
        }
    }

    private static void DrawSyncLangTab(
        SpriteBatch sb, DynamicSpriteFont font, LyricsConfig config, ThemePalette theme,
        int x, int y, int w, int rowH, bool justPressed, Point mouse)
    {
        int bh = rowH - 4;
        int halfW = (w - 6) / 2;
        int thirdW = (w - 12) / 3;
        LyricsManager? mgr = FloatingLyricsSystem.Manager;

        if (DrawButton(sb, font, theme, x, y, w, bh, $"Language: {FormatLangMode(config.LanguageMode)}", true, justPressed, mouse))
        {
            config.LanguageMode = NextEnum(config.LanguageMode);
            config.SaveChanges();
        }
        y += rowH;

        if (DrawButton(sb, font, theme, x, y, w, bh, $"Smart Romanize/Tr: {(config.EnableOnlineRomanizeAndTranslate ? "ON" : "OFF")}", config.EnableOnlineRomanizeAndTranslate, justPressed, mouse))
        {
            config.EnableOnlineRomanizeAndTranslate = !config.EnableOnlineRomanizeAndTranslate;
            config.SaveChanges();
        }
        y += rowH;

        int songOff = mgr?.GetCurrentSongOffsetMs() ?? 0;
        if (DrawButton(sb, font, theme, x, y, thirdW, bh, "Later -100", false, justPressed, mouse))
            mgr?.SetCurrentSongOffsetMs(songOff - 100);
        if (DrawButton(sb, font, theme, x + thirdW + 6, y, thirdW, bh, $"Song {(songOff >= 0 ? "+" : "")}{songOff}", false, justPressed, mouse))
            mgr?.SetCurrentSongOffsetMs(0);
        if (DrawButton(sb, font, theme, x + ((thirdW + 6) * 2), y, thirdW, bh, "Early +100", false, justPressed, mouse))
            mgr?.SetCurrentSongOffsetMs(songOff + 100);
        y += rowH;

        if (DrawButton(sb, font, theme, x, y, halfW, bh, "Song -500ms", false, justPressed, mouse))
            mgr?.SetCurrentSongOffsetMs(songOff - 500);
        if (DrawButton(sb, font, theme, x + halfW + 6, y, halfW, bh, "Song +500ms", false, justPressed, mouse))
            mgr?.SetCurrentSongOffsetMs(songOff + 500);
        y += rowH;

        if (DrawButton(sb, font, theme, x, y, thirdW, bh, "All -100", false, justPressed, mouse))
        {
            config.SyncOffsetMs = Math.Clamp(config.SyncOffsetMs - 100, -5000, 5000);
            config.SaveChanges();
        }
        DrawReadout(sb, font, theme, x + thirdW + 6, y, thirdW, bh, $"All {(config.SyncOffsetMs >= 0 ? "+" : "")}{config.SyncOffsetMs}");
        if (DrawButton(sb, font, theme, x + ((thirdW + 6) * 2), y, thirdW, bh, "All +100", false, justPressed, mouse))
        {
            config.SyncOffsetMs = Math.Clamp(config.SyncOffsetMs + 100, -5000, 5000);
            config.SaveChanges();
        }
        y += rowH;

        if (DrawButton(sb, font, theme, x, y, halfW, bh, "Reload Track", false, justPressed, mouse))
        {
            mgr?.ForceReloadCurrentTrack();
        }
        bool testing = mgr?.IsTestMode == true;
        if (DrawButton(sb, font, theme, x + halfW + 6, y, halfW, bh, testing ? "Stop Preview" : "Test Preview", testing, justPressed, mouse))
        {
            if (testing) mgr?.StopTestMode();
            else mgr?.StartTestMode();
        }
        y += rowH;

        string src = mgr?.CurrentRenderState.SourceTag ?? string.Empty;
        DrawReadout(sb, font, theme, x, y, w, bh, string.IsNullOrWhiteSpace(src) ? "Tip: Drag the Lyrics pill to move it" : $"Source: {src}");
    }

    private static void NudgePosition(LyricsConfig config, float dx, float dy)
    {
        config.Placement = LyricsPlacement.Custom;
        config.ScreenXPercent = Math.Clamp(config.ScreenXPercent + dx, 2f, 98f);
        config.ScreenYPercent = Math.Clamp(config.ScreenYPercent + dy, 2f, 98f);
        config.SaveChanges();
    }

    private static string FormatDisplayMode(LyricsDisplayMode mode) => mode switch
    {
        LyricsDisplayMode.WorldParticles => "World Particles Only",
        LyricsDisplayMode.ScreenOverlay => "HUD Card Only",
        _ => "HUD + World Particles"
    };

    private static string FormatLangMode(LanguageDisplayMode mode) => mode switch
    {
        LanguageDisplayMode.Romanized => "Romanized",
        LanguageDisplayMode.Translated => "Translated",
        LanguageDisplayMode.RomanizedAndTranslated => "Rom + Trans",
        _ => "Auto (Smart)"
    };

    private static void DrawTabButton(
        SpriteBatch sb, DynamicSpriteFont font, ThemePalette theme,
        int x, int y, int w, int h, string label, bool active, bool justPressed, Point mouse, Action onClick)
    {
        var rect = new Rectangle(x, y, w, h);
        bool hover = rect.Contains(mouse);
        Color fill = active ? theme.Accent * 0.30f : (hover ? Color.White * 0.10f : Color.White * 0.04f);
        Color border = active ? theme.Accent * 0.90f : Color.White * 0.14f;
        UiGraphics.DrawPill(sb, rect, fill, border);

        Vector2 size = font.MeasureString(label) * 0.70f;
        Utils.DrawBorderStringFourWay(
            sb, font, label,
            x + ((w - size.X) * 0.5f),
            y + ((h - size.Y) * 0.5f) + 1f,
            active ? Color.White : theme.NextText,
            Color.Black, Vector2.Zero, 0.70f
        );

        if (justPressed && hover)
            onClick();
    }

    private static bool DrawButton(
        SpriteBatch sb, DynamicSpriteFont font, ThemePalette theme,
        int x, int y, int w, int h, string label, bool highlighted, bool justPressed, Point mouse)
    {
        var rect = new Rectangle(x, y, w, h);
        bool hover = rect.Contains(mouse);
        Color fill = hover
            ? theme.Accent * 0.32f
            : highlighted ? theme.Accent * 0.18f : new Color(22, 31, 50) * 0.88f;
        Color border = hover
            ? theme.Accent
            : highlighted ? theme.Accent * 0.60f : Color.White * 0.16f;

        UiGraphics.DrawPill(sb, rect, fill, border);

        Vector2 size = font.MeasureString(label) * 0.72f;
        Utils.DrawBorderStringFourWay(
            sb, font, label,
            x + ((w - size.X) * 0.5f),
            y + ((h - size.Y) * 0.5f) + 1f,
            Color.White, Color.Black, Vector2.Zero, 0.72f
        );

        return justPressed && hover;
    }

    private static void DrawReadout(SpriteBatch sb, DynamicSpriteFont font, ThemePalette theme, int x, int y, int w, int h, string text)
    {
        var rect = new Rectangle(x, y, w, h);
        UiGraphics.DrawPill(sb, rect, new Color(8, 12, 22) * 0.75f, Color.White * 0.08f);
        Vector2 size = font.MeasureString(text) * 0.70f;
        Utils.DrawBorderStringFourWay(
            sb, font, text,
            x + ((w - size.X) * 0.5f),
            y + ((h - size.Y) * 0.5f) + 1f,
            theme.HeaderText, Color.Black, Vector2.Zero, 0.70f
        );
    }

    private static T NextEnum<T>(T current) where T : struct, Enum
    {
        T[] values = Enum.GetValues<T>();
        int idx = Array.IndexOf(values, current);
        return values[(idx + 1) % values.Length];
    }
}
