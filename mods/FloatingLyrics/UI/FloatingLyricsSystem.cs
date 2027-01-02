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
    private static string _lastLine = string.Empty;
    private static double _lineChangedAtSec;
    private static float _lastProgressRatio;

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
        LyricsRenderState state = Manager.CurrentRenderState;
        if (!state.Visible)
            return;

        double nowSec = Main.GlobalTimeWrappedHourly;
        if (!string.Equals(state.CurrentLine, _lastLine, StringComparison.Ordinal))
        {
            _lastLine = state.CurrentLine;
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
        float headerScale = mainScale * 0.72f;
        float nextScale = mainScale * 0.85f;

        float maxBoxWidth = Math.Clamp(config.MaxBoxWidth, 240f, Math.Max(320f, Main.screenWidth * 0.85f));
        float maxTextWidth = Math.Max(180f, maxBoxWidth - 36f);

        string displayCurrentLine = state.CurrentLine;
        if (config.Animation == LyricsAnim.Typewriter && !string.IsNullOrEmpty(displayCurrentLine))
        {
            int visibleChars = Math.Clamp((int)(displayCurrentLine.Length * easedT), 1, displayCurrentLine.Length);
            displayCurrentLine = displayCurrentLine[..visibleChars];
        }

        string headerText = WrapText(font, state.HeaderText, headerScale, maxTextWidth);
        string currentText = WrapText(font, displayCurrentLine, mainScale, maxTextWidth);
        string nextText = WrapText(font, state.NextLine, nextScale, maxTextWidth);

        Vector2 headerSize = string.IsNullOrWhiteSpace(headerText) ? Vector2.Zero : font.MeasureString(headerText) * headerScale;
        Vector2 currentSize = string.IsNullOrWhiteSpace(currentText) ? Vector2.Zero : font.MeasureString(currentText) * mainScale;
        Vector2 nextSize = string.IsNullOrWhiteSpace(nextText) ? Vector2.Zero : font.MeasureString(nextText) * nextScale;

        float spacing = 5f * mainScale;
        float progressHeight = config.ProgressStyle == ProgressStyle.None ? 0f : 6f;

        float totalHeight = 0f;
        if (headerSize.Y > 0f) totalHeight += headerSize.Y + spacing;
        if (currentSize.Y > 0f) totalHeight += currentSize.Y + (nextSize.Y > 0f ? spacing : 0f);
        if (nextSize.Y > 0f) totalHeight += nextSize.Y;
        if (progressHeight > 0f) totalHeight += spacing + progressHeight;

        float maxWidth = Math.Max(headerSize.X, Math.Max(currentSize.X, nextSize.X));
        if (maxWidth <= 0f || totalHeight <= 0f)
            return;

        const float padX = 18f;
        const float padY = 10f;
        float boxW = Math.Min(maxBoxWidth, maxWidth + (padX * 2f));
        float boxH = totalHeight + (padY * 2f);

        Vector2 anchor = GetAnchorPosition(config, boxW, boxH);
        float centerX = Math.Clamp(anchor.X, (boxW * 0.5f) + 12f, Math.Max((boxW * 0.5f) + 12f, Main.screenWidth - (boxW * 0.5f) - 12f));
        float topY = Math.Clamp(anchor.Y - (boxH * 0.5f), 12f, Math.Max(12f, Main.screenHeight - boxH - 12f));

        var rect = new Rectangle((int)(centerX - (boxW * 0.5f)), (int)topY, (int)boxW, (int)boxH);

        if (config.ShowBackdrop && config.BackdropOpacity > 0.01f && config.CardStyle != CardStyle.Minimal)
        {
            DrawCard(sb, rect, config);
        }

        float cursorY = topY + padY;

        if (headerSize.Y > 0f)
        {
            Vector2 pos = new(centerX - (headerSize.X * 0.5f), cursorY);
            Utils.DrawBorderStringFourWay(
                sb, font, headerText,
                pos.X, pos.Y,
                config.TrackHeaderColor * 0.95f,
                Color.Black * 0.9f,
                Vector2.Zero,
                headerScale
            );
            cursorY += headerSize.Y + spacing;
        }

        if (currentSize.Y > 0f)
        {
            float baseAlpha = Math.Clamp(state.FadeAlpha, 0.25f, 1f);
            float animAlpha = config.Animation == LyricsAnim.Fade ? MathHelper.Lerp(0.35f, 1f, easedT) : 1f;
            float slideOffsetY = config.Animation == LyricsAnim.SlideUp ? (1f - easedT) * 10f * mainScale : 0f;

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
                config.NextLineColor * 0.62f,
                Color.Black * 0.62f,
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

    private static void DrawCard(SpriteBatch sb, Rectangle rect, LyricsConfig config)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        float op = Math.Clamp(config.BackdropOpacity, 0f, 1f);

        Color fill = config.CardStyle switch
        {
            CardStyle.Pill => new Color(18, 24, 38) * (op * 0.92f),
            CardStyle.Bordered => new Color(10, 14, 24) * (op * 0.85f),
            _ => new Color(12, 17, 28) * op
        };

        sb.Draw(pixel, rect, fill);

        Color border = config.CardStyle switch
        {
            CardStyle.Bordered => config.AccentColor * Math.Min(1f, op * 1.1f),
            CardStyle.Pill => config.AccentColor * (op * 0.35f),
            _ => config.AccentColor * (op * 0.45f)
        };

        int thickness = config.CardStyle == CardStyle.Bordered ? 2 : 1;
        sb.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, thickness), border);
        sb.Draw(pixel, new Rectangle(rect.X, rect.Bottom - thickness, rect.Width, thickness), border);
        sb.Draw(pixel, new Rectangle(rect.X, rect.Y, thickness, rect.Height), border);
        sb.Draw(pixel, new Rectangle(rect.Right - thickness, rect.Y, thickness, rect.Height), border);
    }

    private static void DrawProgress(SpriteBatch sb, Rectangle cardRect, float y, float height, LyricsConfig config, float ratio)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        int trackX = cardRect.X + 18;
        int trackW = Math.Max(40, cardRect.Width - 36);
        int trackY = (int)y;
        int trackH = (int)height;

        sb.Draw(pixel, new Rectangle(trackX, trackY, trackW, trackH), Color.White * 0.16f);

        float clamped = Math.Clamp(ratio, 0f, 1f);
        if (config.ProgressStyle == ProgressStyle.Segmented)
        {
            int segments = 16;
            int gap = 3;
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
