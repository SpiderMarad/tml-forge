#nullable enable
using System;
using System.Collections.Generic;
using System.Text;
using FloatingLyrics.Config;
using FloatingLyrics.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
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
    private static float _lastProgressRatio;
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
                DrawLyricsOverlay();
                return true;
            },
            InterfaceScaleType.UI
        ));
    }

    private static void DrawLyricsOverlay()
    {
        if (Manager == null || Main.gameMenu)
            return;

        LyricsConfig config = ModContent.GetInstance<LyricsConfig>();
        LyricsConfigPanel.DrawAndHandle(Main.spriteBatch, config);
        LyricsRenderState state = Manager.CurrentRenderState;
        if (!state.Visible && !DragEditMode)
            return;

        string headerRaw = DragEditMode && string.IsNullOrWhiteSpace(state.HeaderText)
            ? "LyricsPlus HUD • Drag to reposition"
            : state.HeaderText;
        string currentRaw = DragEditMode && string.IsNullOrWhiteSpace(state.CurrentLine)
            ? "Drag this card anywhere on screen"
            : state.CurrentLine;
        string nextRaw = DragEditMode && string.IsNullOrWhiteSpace(state.NextLine)
            ? "Run /lyrics drag again to lock"
            : state.NextLine;

        double nowSec = Main.GlobalTimeWrappedHourly;
        if (!string.Equals(currentRaw, _lastLine, StringComparison.Ordinal))
        {
            _lastLine = currentRaw;
            _lineChangedAtSec = nowSec;
        }

        float animDuration = Math.Max(0.05f, config.AnimationDurationSec);
        float animT = Math.Clamp((float)((nowSec - _lineChangedAtSec) / animDuration), 0f, 1f);
        float easedT = 1f - MathF.Pow(1f - animT, 3f);

        float progressRatio = ComputeProgressRatio(Manager);
        _lastProgressRatio = MathHelper.Lerp(_lastProgressRatio, progressRatio, 0.25f);

        SpriteBatch sb = Main.spriteBatch;
        DynamicSpriteFont font = FontAssets.MouseText.Value;

        float mainScale = Math.Clamp(config.TextScale, 0.5f, 2.5f);
        float headerScale = mainScale * 0.70f;
        float nextScale = mainScale * 0.82f;

        float maxBoxWidth = Math.Clamp(config.MaxBoxWidth, 240f, Math.Max(320f, Main.screenWidth * 0.82f));
        float maxTextWidth = Math.Max(180f, maxBoxWidth - 44f);

        string displayCurrentLine = currentRaw;
        if (!DragEditMode && config.Animation == LyricsAnim.Typewriter && !string.IsNullOrEmpty(displayCurrentLine))
        {
            int visibleChars = Math.Clamp((int)(displayCurrentLine.Length * easedT), 1, displayCurrentLine.Length);
            displayCurrentLine = displayCurrentLine[..visibleChars];
        }

        string headerText = config.ShowTrackHeader || DragEditMode ? WrapText(font, headerRaw, headerScale, maxTextWidth) : string.Empty;
        string currentText = WrapText(font, displayCurrentLine, mainScale, maxTextWidth);
        string nextText = config.ShowNextLine || DragEditMode ? WrapText(font, nextRaw, nextScale, maxTextWidth) : string.Empty;

        Vector2 headerSize = string.IsNullOrWhiteSpace(headerText) ? Vector2.Zero : font.MeasureString(headerText) * headerScale;
        Vector2 currentSize = string.IsNullOrWhiteSpace(currentText) ? Vector2.Zero : font.MeasureString(currentText) * mainScale;
        Vector2 nextSize = string.IsNullOrWhiteSpace(nextText) ? Vector2.Zero : font.MeasureString(nextText) * nextScale;

        float spacing = 5f * mainScale;
        float progressHeight = config.ProgressStyle == ProgressStyle.None ? 0f : 5f;

        float totalHeight = 0f;
        if (headerSize.Y > 0f) totalHeight += headerSize.Y + spacing;
        if (currentSize.Y > 0f) totalHeight += currentSize.Y + (nextSize.Y > 0f ? spacing : 0f);
        if (nextSize.Y > 0f) totalHeight += nextSize.Y;
        if (progressHeight > 0f) totalHeight += spacing + progressHeight;

        float maxWidth = Math.Max(headerSize.X, Math.Max(currentSize.X, nextSize.X));
        if (maxWidth <= 0f || totalHeight <= 0f)
            return;

        const float padX = 20f;
        const float padY = 12f;
        float boxW = Math.Clamp(Math.Max(maxWidth + (padX * 2f), 260f), 220f, maxBoxWidth);
        float boxH = totalHeight + (padY * 2f);

        Vector2 anchor = GetAnchorPosition(config, boxW, boxH);
        float centerX = Math.Clamp(anchor.X, (boxW * 0.5f) + 12f, Math.Max((boxW * 0.5f) + 12f, Main.screenWidth - (boxW * 0.5f) - 12f));
        float topY = Math.Clamp(anchor.Y - (boxH * 0.5f), 12f, Math.Max(12f, Main.screenHeight - boxH - 12f));

        var rect = new Rectangle((int)(centerX - (boxW * 0.5f)), (int)topY, (int)boxW, (int)boxH);

        if (DragEditMode)
        {
            HandleDrag(config, rect);
            centerX = Math.Clamp(config.ScreenXPercent / 100f * Main.screenWidth, (boxW * 0.5f) + 12f, Math.Max((boxW * 0.5f) + 12f, Main.screenWidth - (boxW * 0.5f) - 12f));
            topY = Math.Clamp((config.ScreenYPercent / 100f * Main.screenHeight) - (boxH * 0.5f), 12f, Math.Max(12f, Main.screenHeight - boxH - 12f));
            rect = new Rectangle((int)(centerX - (boxW * 0.5f)), (int)topY, (int)boxW, (int)boxH);
        }

        if (DragEditMode || (config.ShowBackdrop && config.BackdropOpacity > 0.01f && config.CardStyle != CardStyle.Minimal))
        {
            DrawCard(sb, rect, config, DragEditMode);
        }

        float cursorY = topY + padY;

        if (headerSize.Y > 0f)
        {
            // LyricsPlus-style compact pill badge + track title
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            int badgeW = 10;
            int badgeH = Math.Max(8, (int)headerSize.Y - 2);
            sb.Draw(pixel, new Rectangle(rect.X + 14, (int)cursorY + 2, badgeW, badgeH), config.AccentColor);

            Vector2 pos = new(rect.X + 30f, cursorY);
            Utils.DrawBorderStringFourWay(
                sb, font, headerText,
                pos.X, pos.Y,
                config.TrackHeaderColor * 0.95f,
                Color.Black * 0.92f,
                Vector2.Zero,
                headerScale
            );
            cursorY += headerSize.Y + spacing;
        }

        if (currentSize.Y > 0f)
        {
            float baseAlpha = Math.Clamp(state.FadeAlpha, 0.35f, 1f);
            float animAlpha = config.Animation == LyricsAnim.Fade ? MathHelper.Lerp(0.45f, 1f, easedT) : 1f;
            float slideOffsetY = config.Animation == LyricsAnim.SlideUp ? (1f - easedT) * 8f * mainScale : 0f;

            Vector2 pos = new(centerX - (currentSize.X * 0.5f), cursorY + slideOffsetY);
            Utils.DrawBorderStringFourWay(
                sb, font, currentText,
                pos.X, pos.Y,
                config.ActiveLineColor * (baseAlpha * animAlpha),
                Color.Black * (baseAlpha * animAlpha),
                Vector2.Zero,
                mainScale
            );
            cursorY += currentSize.Y + spacing;
        }

        if (nextSize.Y > 0f)
        {
            Vector2 pos = new(centerX - (nextSize.X * 0.5f), cursorY);
            Utils.DrawBorderStringFourWay(
                sb, font, nextText,
                pos.X, pos.Y,
                config.NextLineColor * 0.58f,
                Color.Black * 0.58f,
                Vector2.Zero,
                nextScale
            );
            cursorY += nextSize.Y + spacing;
        }

        if (progressHeight > 0f)
        {
            DrawProgress(sb, rect, cursorY, progressHeight, config, _lastProgressRatio);
        }
    }

    private static void HandleDrag(LyricsConfig config, Rectangle rect)
    {
        MouseState ms = Mouse.GetState();
        Point mouse = new(Main.mouseX, Main.mouseY);
        bool pressed = ms.LeftButton == ButtonState.Pressed || Main.mouseLeft;

        if (pressed && !_dragging && rect.Contains(mouse))
        {
            _dragging = true;
            _dragOffset = new Vector2(mouse.X - rect.Center.X, mouse.Y - rect.Center.Y);
            config.Placement = LyricsPlacement.Custom;
        }
        else if (pressed && _dragging)
        {
            float newCenterX = mouse.X - _dragOffset.X;
            float newCenterY = mouse.Y - _dragOffset.Y;
            config.ScreenXPercent = Math.Clamp((newCenterX / Math.Max(1f, Main.screenWidth)) * 100f, 0f, 100f);
            config.ScreenYPercent = Math.Clamp((newCenterY / Math.Max(1f, Main.screenHeight)) * 100f, 0f, 100f);
        }
        else if (!pressed && _dragging)
        {
            _dragging = false;
            config.SaveChanges();
        }
    }

    private static void DrawCard(SpriteBatch sb, Rectangle rect, LyricsConfig config, bool editHighlight)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        float op = editHighlight ? Math.Max(0.78f, config.BackdropOpacity) : Math.Clamp(config.BackdropOpacity, 0f, 1f);

        Color fill = config.CardStyle switch
        {
            CardStyle.Pill => new Color(16, 22, 36) * (op * 0.94f),
            CardStyle.Bordered => new Color(8, 12, 22) * (op * 0.88f),
            _ => new Color(10, 15, 26) * op
        };

        sb.Draw(pixel, rect, fill);

        // Left accent bar (LyricsPlus card aesthetic)
        sb.Draw(pixel, new Rectangle(rect.X, rect.Y, 4, rect.Height), config.AccentColor * 0.92f);

        Color border = editHighlight ? Color.Gold : config.CardStyle switch
        {
            CardStyle.Bordered => config.AccentColor * Math.Min(1f, op * 1.1f),
            CardStyle.Pill => config.AccentColor * (op * 0.35f),
            _ => config.AccentColor * (op * 0.45f)
        };

        int thickness = editHighlight || config.CardStyle == CardStyle.Bordered ? 2 : 1;
        sb.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, thickness), border);
        sb.Draw(pixel, new Rectangle(rect.X, rect.Bottom - thickness, rect.Width, thickness), border);
        sb.Draw(pixel, new Rectangle(rect.X, rect.Y, thickness, rect.Height), border);
        sb.Draw(pixel, new Rectangle(rect.Right - thickness, rect.Y, thickness, rect.Height), border);
    }

    private static void DrawProgress(SpriteBatch sb, Rectangle cardRect, float y, float height, LyricsConfig config, float ratio)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        int trackX = cardRect.X + 16;
        int trackW = Math.Max(40, cardRect.Width - 32);
        int trackY = (int)y;
        int trackH = (int)height;

        sb.Draw(pixel, new Rectangle(trackX, trackY, trackW, trackH), Color.White * 0.16f);

        float clamped = Math.Clamp(ratio, 0f, 1f);
        if (config.ProgressStyle == ProgressStyle.Segmented)
        {
            int segments = 20;
            int gap = 2;
            int segW = Math.Max(2, (trackW - (gap * (segments - 1))) / segments);
            int lit = (int)MathF.Round(clamped * segments);
            for (int i = 0; i < segments; i++)
            {
                Color c = i < lit ? config.AccentColor * 0.95f : Color.White * 0.12f;
                sb.Draw(pixel, new Rectangle(trackX + (i * (segW + gap)), trackY, segW, trackH), c);
            }
        }
        else
        {
            int fillW = (int)(trackW * clamped);
            if (fillW > 0)
            {
                sb.Draw(pixel, new Rectangle(trackX, trackY, fillW, trackH), config.AccentColor * 0.95f);
            }
        }
    }

    private static float ComputeProgressRatio(LyricsManager manager)
    {
        TrackSnapshot? snap = manager.LatestTrack;
        if (snap == null || snap.DurationSec <= 0.1)
            return 0f;

        LyricsConfig config = ModContent.GetInstance<LyricsConfig>();
        double pos = snap.GetInterpolatedPositionSec(DateTime.UtcNow, config.SyncOffsetMs);
        return Math.Clamp((float)(pos / snap.DurationSec), 0f, 1f);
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

    private static Vector2 GetAnchorPosition(LyricsConfig config, float boxW, float boxH)
    {
        if (config.DisplayMode == LyricsDisplayMode.AbovePlayer && Main.LocalPlayer != null && Main.LocalPlayer.active)
        {
            Vector2 worldPos = Main.LocalPlayer.Top - new Vector2(0f, 56f);
            Vector2 screenPos = (worldPos - Main.screenPosition) * Main.GameViewMatrix.Zoom;
            return screenPos / Main.UIScale;
        }

        return config.Placement switch
        {
            LyricsPlacement.TopCenter => new Vector2(Main.screenWidth * 0.5f, (boxH * 0.5f) + 18f),
            LyricsPlacement.BottomCenter => new Vector2(Main.screenWidth * 0.5f, Main.screenHeight - (boxH * 0.5f) - 72f),
            LyricsPlacement.TopLeft => new Vector2((boxW * 0.5f) + 24f, (boxH * 0.5f) + 18f),
            LyricsPlacement.TopRight => new Vector2(Main.screenWidth - (boxW * 0.5f) - 24f, (boxH * 0.5f) + 18f),
            _ => new Vector2(
                Main.screenWidth * (config.ScreenXPercent / 100f),
                Main.screenHeight * (config.ScreenYPercent / 100f)
            )
        };
    }
}
