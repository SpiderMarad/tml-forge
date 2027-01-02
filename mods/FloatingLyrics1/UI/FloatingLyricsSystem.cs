#nullable enable
using System;
using System.Collections.Generic;
using System.Text;
using FloatingLyrics.Config;
using FloatingLyrics.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;

namespace FloatingLyrics.UI;

public class FloatingLyricsSystem : ModSystem
{
    internal static LyricsManager? Manager { get; private set; }
    internal static bool DragEditMode { get; set; }

    private static string _lastLine = string.Empty;
    private static double _lineChangedAtSec;
    private static float _smoothProgress;
    private static bool _dragging;
    private static Vector2 _dragOffset;

    public override void OnModLoad()
    {
        if (Main.dedServ)
            return;

        Manager = new LyricsManager();
        Manager.Start(() => ModContent.GetInstance<LyricsConfig>());
    }

    public override void OnModUnload()
    {
        Manager?.Dispose();
        Manager = null;
        DragEditMode = false;
        _dragging = false;
        UiGraphics.DisposeTextures();
    }

    public override void UpdateUI(GameTime gameTime)
    {
        if (Main.dedServ || Manager == null)
            return;

        LyricsConfig config = ModContent.GetInstance<LyricsConfig>();
        Manager.Update(config);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ || Manager == null)
            return;

        int mouseTextIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Mouse Text"));
        int insertIndex = mouseTextIndex >= 0 ? mouseTextIndex : layers.Count;

        layers.Insert(insertIndex, new LegacyGameInterfaceLayer(
            "FloatingLyrics: Overlay",
            () =>
            {
                DrawAll();
                return true;
            },
            InterfaceScaleType.UI
        ));
    }

    private static void DrawAll()
    {
        if (Manager == null || Main.gameMenu || FontAssets.MouseText is not { IsLoaded: true })
            return;

        LyricsConfig config = ModContent.GetInstance<LyricsConfig>();
        SpriteBatch sb = Main.spriteBatch;

        // 1. Draw the lyrics overlay FIRST
        DrawLyricsOverlay(sb, config);

        // 2. Draw the Quick Config Pill & Drawer ON TOP so lyrics NEVER cover config buttons
        LyricsConfigPanel.DrawAndHandle(sb, config);
    }

    private static void DrawLyricsOverlay(SpriteBatch sb, LyricsConfig config)
    {
        if (Manager == null)
            return;

        LyricsRenderState state = Manager.CurrentRenderState;
        if (!state.Visible && !DragEditMode)
            return;

        double nowSec = Main.GlobalTimeWrappedHourly;
        ThemePalette theme = UiGraphics.ResolveTheme(config, nowSec);
        DynamicSpriteFont font = FontAssets.MouseText.Value;

        string headerRaw = DragEditMode && string.IsNullOrWhiteSpace(state.HeaderText)
            ? "Floating Lyrics - Drag Mode"
            : state.HeaderText;
        string prevRaw = state.PreviousLine;
        string currentRaw = DragEditMode && string.IsNullOrWhiteSpace(state.CurrentLine)
            ? "Drag this card anywhere on screen"
            : state.CurrentLine;
        string subRaw = state.CurrentSubLine;
        string nextRaw = DragEditMode && string.IsNullOrWhiteSpace(state.NextLine)
            ? "Tap Drag HUD again to lock position"
            : state.NextLine;

        if (!string.Equals(currentRaw, _lastLine, StringComparison.Ordinal))
        {
            _lastLine = currentRaw;
            _lineChangedAtSec = nowSec;
        }

        float animDuration = Math.Max(0.08f, config.AnimationDurationSec);
        float animT = Math.Clamp((float)((nowSec - _lineChangedAtSec) / animDuration), 0f, 1f);
        float easedT = 1f - MathF.Pow(1f - animT, 3f);

        float targetRatio = state.DurationSec > 0.1
            ? Math.Clamp((float)(state.PositionSec / state.DurationSec), 0f, 1f)
            : 0f;
        _smoothProgress = MathHelper.Lerp(_smoothProgress, targetRatio, 0.22f);

        float mainScale = Math.Clamp(config.TextScale, 0.55f, 2.2f);
        float headerScale = mainScale * 0.72f;
        float prevScale = mainScale * 0.76f;
        float subScale = mainScale * 0.74f;
        float nextScale = mainScale * 0.80f;

        float maxBoxWidth = Math.Clamp(config.MaxBoxWidth, 260f, Math.Max(300f, Main.screenWidth * 0.84f));
        float maxTextWidth = Math.Max(180f, maxBoxWidth - 48f);

        // Sanitize all text for Terraria's active font (zero missing-glyph crashes or **** boxes!)
        string safeHeader = FontGlyphHelper.SanitizeForFont(font, headerRaw);
        string safePrev = FontGlyphHelper.SanitizeForFont(font, prevRaw);
        string safeCurFull = FontGlyphHelper.SanitizeForFont(font, currentRaw);
        string safeSub = FontGlyphHelper.SanitizeForFont(font, subRaw);
        string safeNext = FontGlyphHelper.SanitizeForFont(font, nextRaw);

        string displayCur = safeCurFull;
        if (!DragEditMode && config.Animation == LyricsAnim.Typewriter && !string.IsNullOrEmpty(displayCur))
        {
            int visibleChars = Math.Clamp((int)MathF.Ceiling(displayCur.Length * easedT), 1, displayCur.Length);
            displayCur = displayCur[..visibleChars];
        }

        string timeText = config.ShowTimestamps && state.DurationSec > 1.0
            ? $"{FormatTime(state.PositionSec)} / {FormatTime(state.DurationSec)}"
            : string.Empty;
        Vector2 timeSize = string.IsNullOrEmpty(timeText) ? Vector2.Zero : font.MeasureString(timeText) * (headerScale * 0.92f);

        float headerAvailW = Math.Max(120f, maxTextWidth - (config.ShowEqualizer ? 24f : 0f) - (timeSize.X > 0f ? timeSize.X + 16f : 0f));
        string headerText = (config.ShowTrackHeader || DragEditMode) && !string.IsNullOrWhiteSpace(safeHeader)
            ? Ellipsize(font, safeHeader, headerScale, headerAvailW)
            : string.Empty;

        string prevText = !string.IsNullOrWhiteSpace(safePrev) ? WrapText(font, safePrev, prevScale, maxTextWidth) : string.Empty;
        string curText = !string.IsNullOrWhiteSpace(displayCur) ? WrapText(font, displayCur, mainScale, maxTextWidth) : string.Empty;
        string subText = !string.IsNullOrWhiteSpace(safeSub) ? WrapText(font, safeSub, subScale, maxTextWidth) : string.Empty;
        string nextText = !string.IsNullOrWhiteSpace(safeNext) ? WrapText(font, safeNext, nextScale, maxTextWidth) : string.Empty;

        bool showCountdown = config.ShowInstrumentalDots && string.IsNullOrWhiteSpace(curText) && state.CountdownSec > 0.6 && !DragEditMode;

        Vector2 headerSize = string.IsNullOrWhiteSpace(headerText) ? Vector2.Zero : font.MeasureString(headerText) * headerScale;
        Vector2 prevSize = string.IsNullOrWhiteSpace(prevText) ? Vector2.Zero : font.MeasureString(prevText) * prevScale;
        Vector2 curSize = string.IsNullOrWhiteSpace(curText) ? Vector2.Zero : font.MeasureString(curText) * mainScale;
        Vector2 subSize = string.IsNullOrWhiteSpace(subText) ? Vector2.Zero : font.MeasureString(subText) * subScale;
        Vector2 nextSize = string.IsNullOrWhiteSpace(nextText) ? Vector2.Zero : font.MeasureString(nextText) * nextScale;

        float headerRowW = headerSize.X + (config.ShowEqualizer && headerSize.Y > 0f ? 22f : 0f) + (timeSize.X > 0f ? timeSize.X + 18f : 0f);
        float headerRowH = Math.Max(headerSize.Y, timeSize.Y);

        float spacing = 5f * mainScale;
        float progressH = config.ProgressStyle == ProgressStyle.None || theme.IsMinimal ? 0f : (config.ProgressStyle == ProgressStyle.Line ? 3f : 6f);

        float totalH = 0f;
        if (headerRowH > 0f) totalH += headerRowH + spacing + 2f;
        if (prevSize.Y > 0f) totalH += prevSize.Y + (spacing * 0.7f);
        if (curSize.Y > 0f) totalH += curSize.Y + (subSize.Y > 0f || nextSize.Y > 0f ? spacing : 0f);
        else if (showCountdown) totalH += 18f + (nextSize.Y > 0f ? spacing : 0f);
        if (subSize.Y > 0f) totalH += subSize.Y + (nextSize.Y > 0f ? spacing : 0f);
        if (nextSize.Y > 0f) totalH += nextSize.Y;
        if (progressH > 0f) totalH += spacing + progressH + 2f;

        float maxContentW = Math.Max(headerRowW, Math.Max(prevSize.X, Math.Max(curSize.X, Math.Max(subSize.X, nextSize.X))));
        if (maxContentW <= 0f || totalH <= 0f)
            return;

        const float padX = 22f;
        const float padY = 12f;
        float minBoxW = headerRowH > 0f ? 270f : 180f;
        float boxW = Math.Clamp(Math.Max(maxContentW + (padX * 2f), minBoxW), 180f, maxBoxWidth);
        float boxH = totalH + (padY * 2f);

        Vector2 anchor = GetAnchorPosition(config, boxW, boxH);
        float centerX = Math.Clamp(anchor.X, (boxW * 0.5f) + 12f, Math.Max((boxW * 0.5f) + 12f, Main.screenWidth - (boxW * 0.5f) - 12f));
        float topY = Math.Clamp(anchor.Y - (boxH * 0.5f), 12f, Math.Max(12f, Main.screenHeight - boxH - 12f));

        var rect = new Rectangle((int)(centerX - (boxW * 0.5f)), (int)topY, (int)boxW, (int)boxH);

        if (DragEditMode)
        {
            HandleDrag(config, rect);
            anchor = GetAnchorPosition(config, boxW, boxH);
            centerX = Math.Clamp(anchor.X, (boxW * 0.5f) + 12f, Math.Max((boxW * 0.5f) + 12f, Main.screenWidth - (boxW * 0.5f) - 12f));
            topY = Math.Clamp(anchor.Y - (boxH * 0.5f), 12f, Math.Max(12f, Main.screenHeight - boxH - 12f));
            rect = new Rectangle((int)(centerX - (boxW * 0.5f)), (int)topY, (int)boxW, (int)boxH);
        }

        // Draw rounded frosted-glass card
        if (DragEditMode || (!theme.IsMinimal && config.BackdropOpacity > 0.01f))
        {
            float op = DragEditMode ? Math.Max(0.80f, config.BackdropOpacity) : Math.Clamp(config.BackdropOpacity, 0f, 1f);
            Color borderCol = DragEditMode ? Color.Gold : theme.Border;
            UiGraphics.DrawRoundedCard(sb, rect, theme.FillTop, borderCol, op, drawShadow: true, drawSheen: true);

            // Sleek vertical accent capsule inside the left edge
            Rectangle accentBar = new(rect.X + 6, rect.Y + 10, 3, Math.Max(8, rect.Height - 20));
            UiGraphics.DrawPill(sb, accentBar, (DragEditMode ? Color.Gold : theme.Accent) * 0.92f, Color.Transparent);
        }

        float cursorY = topY + padY;

        // Track header row (equalizer + title + live timestamp)
        if (headerRowH > 0f)
        {
            float hx = rect.X + 18f;
            if (config.ShowEqualizer)
            {
                UiGraphics.DrawEqualizerIcon(sb, (int)hx, (int)cursorY + 1, Math.Max(10, (int)headerRowH - 3), state.IsPlaying || DragEditMode, theme.Accent, theme.AccentSecondary, nowSec);
                hx += 20f;
            }

            if (!string.IsNullOrWhiteSpace(headerText))
            {
                Utils.DrawBorderStringFourWay(
                    sb, font, headerText,
                    hx, cursorY,
                    theme.HeaderText * 0.95f,
                    Color.Black * 0.88f,
                    Vector2.Zero,
                    headerScale
                );
            }

            if (timeSize.X > 0f)
            {
                Utils.DrawBorderStringFourWay(
                    sb, font, timeText,
                    rect.Right - 16f - timeSize.X,
                    cursorY + 1f,
                    theme.NextText * 0.78f,
                    Color.Black * 0.85f,
                    Vector2.Zero,
                    headerScale * 0.92f
                );
            }

            cursorY += headerRowH + spacing + 2f;
        }

        // Previous line (dimmed context above active line)
        if (prevSize.Y > 0f)
        {
            Vector2 pos = new(centerX - (prevSize.X * 0.5f), cursorY);
            Utils.DrawBorderStringFourWay(
                sb, font, prevText,
                pos.X, pos.Y,
                theme.NextText * 0.42f,
                Color.Black * 0.45f,
                Vector2.Zero,
                prevScale
            );
            cursorY += prevSize.Y + (spacing * 0.7f);
        }

        // Active line (or instrumental countdown dots)
        if (curSize.Y > 0f)
        {
            float baseAlpha = Math.Clamp(state.FadeAlpha, 0.35f, 1f);
            float animAlpha = config.Animation == LyricsAnim.Fade ? MathHelper.Lerp(0.25f, 1f, easedT) : MathHelper.Lerp(0.60f, 1f, easedT);
            float slideOffsetY = config.Animation == LyricsAnim.SlideUp ? (1f - easedT) * 9f * mainScale : 0f;
            float popScale = config.Animation == LyricsAnim.Pop ? mainScale * MathHelper.Lerp(0.86f, 1.0f, easedT) : mainScale;
            Vector2 drawCurSize = config.Animation == LyricsAnim.Pop ? curSize * (popScale / mainScale) : curSize;

            Color activeCol = theme.ActiveText;
            if (config.Animation == LyricsAnim.KaraokeGlow)
            {
                float shimmer = 0.5f + 0.5f * MathF.Sin((float)nowSec * 3.5f);
                activeCol = Color.Lerp(theme.ActiveText, theme.AccentSecondary, shimmer * 0.32f);
            }

            Vector2 pos = new(centerX - (drawCurSize.X * 0.5f), cursorY + slideOffsetY);
            // Soft subtle drop shadow for legibility
            Utils.DrawBorderStringFourWay(
                sb, font, curText,
                pos.X, pos.Y,
                activeCol * (baseAlpha * animAlpha),
                Color.Black * (baseAlpha * animAlpha * 0.95f),
                Vector2.Zero,
                popScale
            );
            cursorY += curSize.Y + (subSize.Y > 0f || nextSize.Y > 0f ? spacing : 0f);
        }
        else if (showCountdown)
        {
            DrawInstrumentalDots(sb, centerX, cursorY + 8f, state.CountdownSec, theme, nowSec);
            cursorY += 18f + (nextSize.Y > 0f ? spacing : 0f);
        }

        // Optional translation sub-line
        if (subSize.Y > 0f)
        {
            Vector2 pos = new(centerX - (subSize.X * 0.5f), cursorY);
            Utils.DrawBorderStringFourWay(
                sb, font, subText,
                pos.X, pos.Y,
                theme.SubText * 0.86f,
                Color.Black * 0.82f,
                Vector2.Zero,
                subScale
            );
            cursorY += subSize.Y + (nextSize.Y > 0f ? spacing : 0f);
        }

        // Upcoming line
        if (nextSize.Y > 0f)
        {
            Vector2 pos = new(centerX - (nextSize.X * 0.5f), cursorY);
            Utils.DrawBorderStringFourWay(
                sb, font, nextText,
                pos.X, pos.Y,
                theme.NextText * 0.58f,
                Color.Black * 0.58f,
                Vector2.Zero,
                nextScale
            );
            cursorY += nextSize.Y;
        }

        // Rounded glowing progress bar
        if (progressH > 0f)
        {
            DrawProgress(sb, rect, cursorY + spacing, progressH, config, theme, _smoothProgress, nowSec);
        }
    }

    private static void DrawInstrumentalDots(SpriteBatch sb, float centerX, float cy, double countdownSec, ThemePalette theme, double nowSec)
    {
        for (int i = -1; i <= 1; i++)
        {
            float pulse = 0.55f + 0.45f * MathF.Sin((float)(nowSec * 4.0) - (i * 0.8f));
            float size = 8f + (4f * pulse);
            UiGraphics.DrawGlowDot(sb, new Vector2(centerX + (i * 18f), cy), size, theme.Accent * (0.45f + 0.55f * pulse));
        }
    }

    private static void HandleDrag(LyricsConfig config, Rectangle rect)
    {
        Point mouse = new(Main.mouseX, Main.mouseY);

        // Never start dragging the lyrics card if the user is interacting with the Config Pill or Drawer
        if (!_dragging && LyricsConfigPanel.IsPointOverPanel(mouse))
            return;

        if (rect.Contains(mouse) || _dragging)
            Main.LocalPlayer.mouseInterface = true;

        bool pressed = Main.mouseLeft;

        if (pressed && !_dragging && rect.Contains(mouse))
        {
            _dragging = true;
            _dragOffset = new Vector2(mouse.X - rect.Center.X, mouse.Y - rect.Center.Y);
            config.DisplayMode = LyricsDisplayMode.ScreenOverlay;
            config.Placement = LyricsPlacement.Custom;
        }
        else if (pressed && _dragging)
        {
            float newCenterX = mouse.X - _dragOffset.X;
            float newCenterY = mouse.Y - _dragOffset.Y;
            config.DisplayMode = LyricsDisplayMode.ScreenOverlay;
            config.Placement = LyricsPlacement.Custom;
            config.ScreenXPercent = Math.Clamp((newCenterX / Math.Max(1f, Main.screenWidth)) * 100f, 2f, 98f);
            config.ScreenYPercent = Math.Clamp((newCenterY / Math.Max(1f, Main.screenHeight)) * 100f, 2f, 98f);
        }
        else if (!pressed && _dragging)
        {
            _dragging = false;
            config.SaveChanges();
        }
    }

    private static void DrawProgress(
        SpriteBatch sb,
        Rectangle cardRect,
        float y,
        float height,
        LyricsConfig config,
        ThemePalette theme,
        float ratio,
        double nowSec)
    {
        Texture2D px = TextureAssets.MagicPixel.Value;
        int trackX = cardRect.X + 18;
        int trackW = Math.Max(48, cardRect.Width - 36);
        int trackY = (int)y;
        int trackH = Math.Max(2, (int)height);
        float clamped = Math.Clamp(ratio, 0f, 1f);

        if (config.ProgressStyle == ProgressStyle.Segmented)
        {
            const int segments = 22;
            const int gap = 3;
            int segW = Math.Max(2, (trackW - (gap * (segments - 1))) / segments);
            int lit = (int)MathF.Round(clamped * segments);
            for (int i = 0; i < segments; i++)
            {
                Color c = i < lit
                    ? Color.Lerp(theme.Accent, theme.AccentSecondary, i / (float)(segments - 1)) * 0.95f
                    : Color.White * 0.14f;
                UiGraphics.DrawPill(sb, new Rectangle(trackX + (i * (segW + gap)), trackY, segW, trackH), c, Color.Transparent);
            }
            return;
        }

        if (config.ProgressStyle == ProgressStyle.Wave)
        {
            const int cols = 28;
            const int gap = 2;
            int colW = Math.Max(2, (trackW - (gap * (cols - 1))) / cols);
            int lit = (int)MathF.Round(clamped * cols);
            for (int i = 0; i < cols; i++)
            {
                float wave = 0.45f + 0.55f * MathF.Sin((float)(nowSec * 6.0) + (i * 0.45f));
                int h = i < lit ? Math.Max(2, (int)(trackH * (0.6f + 0.7f * wave))) : 2;
                int cy = trackY + ((trackH - h) / 2);
                Color c = i < lit
                    ? Color.Lerp(theme.Accent, theme.AccentSecondary, i / (float)(cols - 1)) * 0.95f
                    : Color.White * 0.14f;
                sb.Draw(px, new Rectangle(trackX + (i * (colW + gap)), cy, colW, h), c);
            }
            return;
        }

        // GlowBar or slim Line
        UiGraphics.DrawPill(sb, new Rectangle(trackX, trackY, trackW, trackH), Color.White * 0.15f, Color.Transparent);
        int fillW = (int)(trackW * clamped);
        if (fillW > 2)
        {
            Color fillCol = Color.Lerp(theme.Accent, theme.AccentSecondary, 0.35f);
            UiGraphics.DrawPill(sb, new Rectangle(trackX, trackY, fillW, trackH), fillCol * 0.96f, Color.Transparent);
            if (config.ProgressStyle == ProgressStyle.GlowBar)
            {
                UiGraphics.DrawGlowDot(sb, new Vector2(trackX + fillW, trackY + (trackH * 0.5f)), trackH * 2.6f, theme.AccentSecondary * 0.85f);
            }
        }
    }

    private static string Ellipsize(DynamicSpriteFont font, string text, float scale, float maxWidth)
    {
        if (string.IsNullOrEmpty(text) || font.MeasureString(text).X * scale <= maxWidth)
            return text;

        const string dots = "...";
        int len = text.Length;
        while (len > 4 && font.MeasureString(text[..len] + dots).X * scale > maxWidth)
            len--;

        return text[..len].TrimEnd() + dots;
    }

    private static string WrapText(DynamicSpriteFont font, string text, float scale, float maxWidth)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
            return string.Empty;

        var sb = new StringBuilder();
        string currentLine = words[0];

        for (int i = 1; i < words.Length; i++)
        {
            string candidate = currentLine + " " + words[i];
            if (font.MeasureString(candidate).X * scale <= maxWidth)
            {
                currentLine = candidate;
            }
            else
            {
                sb.AppendLine(currentLine);
                currentLine = words[i];
            }
        }

        sb.Append(currentLine);
        return sb.ToString();
    }

    private static string FormatTime(double sec)
    {
        int total = Math.Max(0, (int)Math.Floor(sec));
        return $"{total / 60}:{total % 60:00}";
    }

    private static Vector2 GetAnchorPosition(LyricsConfig config, float boxW, float boxH)
    {
        if (config.DisplayMode == LyricsDisplayMode.AbovePlayer && Main.LocalPlayer != null && Main.LocalPlayer.active)
        {
            Vector2 worldPos = Main.LocalPlayer.Top - new Vector2(0f, 52f);
            Vector2 transformed = Vector2.Transform(worldPos - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
            return transformed / Math.Max(0.1f, Main.UIScale);
        }

        return config.Placement switch
        {
            LyricsPlacement.TopCenter => new Vector2(Main.screenWidth * 0.5f, (boxH * 0.5f) + 18f),
            LyricsPlacement.BottomCenter => new Vector2(Main.screenWidth * 0.5f, Main.screenHeight - (boxH * 0.5f) - 76f),
            LyricsPlacement.TopLeft => new Vector2((boxW * 0.5f) + 20f, (boxH * 0.5f) + 18f),
            LyricsPlacement.TopRight => new Vector2(Main.screenWidth - (boxW * 0.5f) - 20f, (boxH * 0.5f) + 18f),
            LyricsPlacement.Center => new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f),
            _ => new Vector2(
                Main.screenWidth * (config.ScreenXPercent / 100f),
                Main.screenHeight * (config.ScreenYPercent / 100f)
            )
        };
    }
}
