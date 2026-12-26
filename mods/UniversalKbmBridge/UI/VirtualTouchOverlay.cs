using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using UniversalKbmBridge.Config;
using UniversalKbmBridge.Core;

namespace UniversalKbmBridge.UI
{
    public static class VirtualTouchOverlay
    {
        public static bool Draw()
        {
            if (Main.gameMenu)
                return true;

            var cfg = ModContent.GetInstance<BridgeConfig>();
            if (cfg == null || !cfg.EnableBridge)
                return true;

            VirtualKbmState st = VirtualKbmEmitter.State;
            DynamicSpriteFont font = FontAssets.MouseText.Value;
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            if (font == null || pixel == null || st == null)
                return true;

            SpriteBatch sb = Main.spriteBatch;

            // 1. Draw virtual cursor indicator if physical GamePad is steering menus/2D
            if (st.VirtualCursorActive && cfg.EnableGamepadVirtualCursor)
            {
                RawInputSnapshot raw = RawInputCollector.Current;
                float vx = st.VirtualCursorX / Math.Max(1f, raw.BackBufferW) * Main.screenWidth;
                float vy = st.VirtualCursorY / Math.Max(1f, raw.BackBufferH) * Main.screenHeight;
                DrawVirtualCursor(sb, pixel, (int)vx, (int)vy, st.MouseLeft || st.MouseRight);
            }

            // 2. Draw virtual KB/M touch buttons when visible & not in menus
            if (!cfg.EnableTouchBridge || !cfg.ShowVirtualButtons || RawInputCollector.IsUiOpen())
                return true;

            bool shouldShowButtons = InputRouter.LayoutEditMode
                || !cfg.VirtualButtonsOnlyInLockMode
                || st.Mode == BridgeMode.RelativeLock;

            if (!shouldShowButtons || cfg.VirtualButtonOpacity <= 0.01f)
                return true;

            float opacity = InputRouter.LayoutEditMode ? Math.Max(0.88f, cfg.VirtualButtonOpacity) : cfg.VirtualButtonOpacity;
            int radiusPx = Math.Max(26, (int)(Main.screenHeight * cfg.ButtonRadiusScale));

            DrawTouchButton(sb, pixel, font, cfg.LeftClickX, cfg.LeftClickY, radiusPx, "LMB", st.BtnLeftActive, new Color(16, 185, 129), opacity);
            DrawTouchButton(sb, pixel, font, cfg.RightClickX, cfg.RightClickY, radiusPx, "RMB", st.BtnRightActive, new Color(245, 158, 11), opacity);
            DrawTouchButton(sb, pixel, font, cfg.JumpX, cfg.JumpY, radiusPx, "JMP", st.BtnJumpActive, new Color(56, 189, 248), opacity);

            if (cfg.EnableCrouchButton)
                DrawTouchButton(sb, pixel, font, cfg.CrouchX, cfg.CrouchY, (int)(radiusPx * 0.92f), "CTRL", st.BtnCrouchActive, new Color(168, 85, 247), opacity);

            if (InputRouter.LayoutEditMode)
            {
                const string banner = "EDIT MODE: Drag LMB / RMB / JMP / CTRL buttons to align — type /kbm edit to save & exit";
                Vector2 bsz = font.MeasureString(banner) * 0.85f;
                float bx = (Main.screenWidth - bsz.X) * 0.5f;
                float by = Main.screenHeight * 0.14f;
                sb.Draw(pixel, new Rectangle((int)bx - 12, (int)by - 6, (int)bsz.X + 24, (int)bsz.Y + 12), new Color(15, 23, 42) * 0.90f);
                Utils.DrawBorderStringFourWay(sb, font, banner, bx, by, new Color(250, 204, 21), Color.Black, Vector2.Zero, 0.85f);
            }

            return true;
        }

        private static void DrawTouchButton(
            SpriteBatch sb,
            Texture2D pixel,
            DynamicSpriteFont font,
            float normX,
            float normY,
            int radiusPx,
            string label,
            bool active,
            Color accent,
            float opacity)
        {
            int cx = (int)(normX * Main.screenWidth);
            int cy = (int)(normY * Main.screenHeight);
            int size = radiusPx * 2;
            var rect = new Rectangle(cx - radiusPx, cy - radiusPx, size, size);

            Color fill = active
                ? accent * Math.Min(0.88f, opacity + 0.25f)
                : new Color(12, 18, 32) * (opacity * 0.72f);

            Color border = InputRouter.LayoutEditMode
                ? new Color(250, 204, 21)
                : (active ? Color.White : accent * Math.Min(1f, opacity + 0.25f));

            int bw = active || InputRouter.LayoutEditMode ? 3 : 2;

            sb.Draw(pixel, rect, fill);
            sb.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, bw), border);
            sb.Draw(pixel, new Rectangle(rect.X, rect.Bottom - bw, rect.Width, bw), border);
            sb.Draw(pixel, new Rectangle(rect.X, rect.Y, bw, rect.Height), border);
            sb.Draw(pixel, new Rectangle(rect.Right - bw, rect.Y, bw, rect.Height), border);

            float textScale = Math.Clamp(radiusPx / 54f, 0.70f, 1.15f);
            Vector2 tsz = font.MeasureString(label) * textScale;
            Utils.DrawBorderStringFourWay(
                sb,
                font,
                label,
                cx - tsz.X * 0.5f,
                cy - tsz.Y * 0.5f + 2f,
                active ? Color.White : accent,
                Color.Black,
                Vector2.Zero,
                textScale);
        }

        private static void DrawVirtualCursor(SpriteBatch sb, Texture2D pixel, int x, int y, bool clicked)
        {
            Color col = clicked ? new Color(110, 231, 183) : new Color(56, 189, 248);
            sb.Draw(pixel, new Rectangle(x - 10, y - 2, 20, 4), Color.Black * 0.8f);
            sb.Draw(pixel, new Rectangle(x - 2, y - 10, 4, 20), Color.Black * 0.8f);
            sb.Draw(pixel, new Rectangle(x - 8, y - 1, 16, 2), col);
            sb.Draw(pixel, new Rectangle(x - 1, y - 8, 2, 16), col);
        }
    }
}
