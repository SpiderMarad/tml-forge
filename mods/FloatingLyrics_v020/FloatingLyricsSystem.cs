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

        SpriteBatch sb = Main.spriteBatch;
        DynamicSpriteFont font = FontAssets.MouseText.Value;

        float mainScale = Math.Clamp(config.TextScale, 0.5f, 2.5f);
        float headerScale = mainScale * 0.72f;
        float nextScale = mainScale * 0.85f;

        float maxBoxWidth = Math.Clamp(config.MaxBoxWidth, 240f, Math.Max(320f, Main.screenWidth * 0.85f));
        float maxTextWidth = Math.Max(180f, maxBoxWidth - 36f);

        string headerText = WrapText(font, state.HeaderText, headerScale, maxTextWidth);
        string currentText = WrapText(font, state.CurrentLine, mainScale, maxTextWidth);
        string nextText = WrapText(font, state.NextLine, nextScale, maxTextWidth);

        Vector2 headerSize = string.IsNullOrWhiteSpace(headerText) ? Vector2.Zero : font.MeasureString(headerText) * headerScale;
        Vector2 currentSize = string.IsNullOrWhiteSpace(currentText) ? Vector2.Zero : font.MeasureString(currentText) * mainScale;
        Vector2 nextSize = string.IsNullOrWhiteSpace(nextText) ? Vector2.Zero : font.MeasureString(nextText) * nextScale;

        float spacing = 5f * mainScale;
        float totalHeight = 0f;
        if (headerSize.Y > 0f) totalHeight += headerSize.Y + spacing;
        if (currentSize.Y > 0f) totalHeight += currentSize.Y + (nextSize.Y > 0f ? spacing : 0f);
        if (nextSize.Y > 0f) totalHeight += nextSize.Y;

        float maxWidth = Math.Max(headerSize.X, Math.Max(currentSize.X, nextSize.X));
        if (maxWidth <= 0f || totalHeight <= 0f)
            return;

        const float padX = 18f;
        const float padY = 10f;
        float boxW = Math.Min(maxBoxWidth, maxWidth + (padX * 2f));
        float boxH = totalHeight + (padY * 2f);

        Vector2 anchor = GetAnchorPosition(config);
        float centerX = Math.Clamp(anchor.X, (boxW * 0.5f) + 12f, Math.Max((boxW * 0.5f) + 12f, Main.screenWidth - (boxW * 0.5f) - 12f));
        float topY = Math.Clamp(anchor.Y - (boxH * 0.5f), 12f, Math.Max(12f, Main.screenHeight - boxH - 12f));

        if (config.ShowBackdrop && config.BackdropOpacity > 0.01f)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            float op = Math.Clamp(config.BackdropOpacity, 0f, 1f);
            var rect = new Rectangle((int)(centerX - (boxW * 0.5f)), (int)topY, (int)boxW, (int)boxH);

            // Frosted-glass dark pill + subtle border
            sb.Draw(pixel, rect, new Color(12, 17, 28) * op);
            Color border = new Color(130, 195, 255) * (op * 0.45f);
            sb.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, 1), border);
            sb.Draw(pixel, new Rectangle(rect.X, rect.Bottom - 1, rect.Width, 1), border);
            sb.Draw(pixel, new Rectangle(rect.X, rect.Y, 1, rect.Height), border);
            sb.Draw(pixel, new Rectangle(rect.Right - 1, rect.Y, 1, rect.Height), border);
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
            float alpha = Math.Clamp(state.FadeAlpha, 0.25f, 1f);
            Vector2 pos = new(centerX - (currentSize.X * 0.5f), cursorY);
            Utils.DrawBorderStringFourWay(
                sb, font, currentText,
                pos.X, pos.Y,
                config.ActiveLineColor * alpha,
                Color.Black * alpha,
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
        }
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

    private static Vector2 GetAnchorPosition(LyricsConfig config)
    {
        if (config.DisplayMode == LyricsDisplayMode.AbovePlayer && Main.LocalPlayer != null && Main.LocalPlayer.active)
        {
            Vector2 worldPos = Main.LocalPlayer.Top - new Vector2(0f, 56f);
            Vector2 screenPos = (worldPos - Main.screenPosition) * Main.GameViewMatrix.Zoom;
            return screenPos / Main.UIScale;
        }

        return new Vector2(
            Main.screenWidth * (config.ScreenXPercent / 100f),
            Main.screenHeight * (config.ScreenYPercent / 100f)
        );
    }
}
