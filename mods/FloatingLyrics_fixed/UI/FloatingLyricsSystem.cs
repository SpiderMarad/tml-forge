#nullable enable
using System;
using System.Collections.Generic;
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

        Vector2 anchor = GetAnchorPosition(config);

        Vector2 headerSize = string.IsNullOrWhiteSpace(state.HeaderText)
            ? Vector2.Zero
            : font.MeasureString(state.HeaderText) * headerScale;

        Vector2 currentSize = string.IsNullOrWhiteSpace(state.CurrentLine)
            ? Vector2.Zero
            : font.MeasureString(state.CurrentLine) * mainScale;

        Vector2 nextSize = string.IsNullOrWhiteSpace(state.NextLine)
            ? Vector2.Zero
            : font.MeasureString(state.NextLine) * nextScale;

        float spacing = 4f * mainScale;
        float totalHeight = 0f;
        if (headerSize.Y > 0f) totalHeight += headerSize.Y + spacing;
        if (currentSize.Y > 0f) totalHeight += currentSize.Y + spacing;
        if (nextSize.Y > 0f) totalHeight += nextSize.Y;

        float maxWidth = Math.Max(headerSize.X, Math.Max(currentSize.X, nextSize.X));
        if (maxWidth <= 0f || totalHeight <= 0f)
            return;

        float topY = anchor.Y - (totalHeight * 0.5f);

        if (config.ShowBackdrop && config.BackdropOpacity > 0.01f)
        {
            const float padX = 16f;
            const float padY = 8f;
            var rect = new Rectangle(
                (int)(anchor.X - (maxWidth * 0.5f) - padX),
                (int)(topY - padY),
                (int)(maxWidth + (padX * 2f)),
                (int)(totalHeight + (padY * 2f))
            );
            sb.Draw(TextureAssets.MagicPixel.Value, rect, Color.Black * config.BackdropOpacity);
        }

        float cursorY = topY;

        if (headerSize.Y > 0f)
        {
            Vector2 pos = new(anchor.X - (headerSize.X * 0.5f), cursorY);
            Utils.DrawBorderStringFourWay(
                sb, font, state.HeaderText,
                pos.X, pos.Y,
                config.TrackHeaderColor * 0.9f,
                Color.Black * 0.85f,
                Vector2.Zero,
                headerScale
            );
            cursorY += headerSize.Y + spacing;
        }

        if (currentSize.Y > 0f)
        {
            float alpha = Math.Clamp(state.FadeAlpha, 0.25f, 1f);
            Vector2 pos = new(anchor.X - (currentSize.X * 0.5f), cursorY);
            Utils.DrawBorderStringFourWay(
                sb, font, state.CurrentLine,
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
            Vector2 pos = new(anchor.X - (nextSize.X * 0.5f), cursorY);
            Utils.DrawBorderStringFourWay(
                sb, font, state.NextLine,
                pos.X, pos.Y,
                config.NextLineColor * 0.55f,
                Color.Black * 0.55f,
                Vector2.Zero,
                nextScale
            );
        }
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
