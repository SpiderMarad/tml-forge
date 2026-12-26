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
        private static Texture2D _circleDisc;
        private static Texture2D _circleRing;
        private static bool _texturesTried;

        public static void Unload()
        {
            Texture2D disc = _circleDisc;
            Texture2D ring = _circleRing;
            _circleDisc = null;
            _circleRing = null;
            _texturesTried = false;

            if (disc != null || ring != null)
            {
                Main.QueueMainThreadAction(() =>
                {
                    try { disc?.Dispose(); } catch { }
                    try { ring?.Dispose(); } catch { }
                });
            }
        }

        private static void EnsureCircleTextures()
        {
            if (_texturesTried)
                return;

            _texturesTried = true;
            try
            {
                GraphicsDevice gd = Main.instance?.GraphicsDevice;
                if (gd == null)
                    return;

                const int size = 96;
                float half = (size - 1) * 0.5f;
                float outerR = half - 1f;
                float innerR = outerR - 4.5f;

                var discData = new Color[size * size];
                var ringData = new Color[size * size];

                for (int y = 0; y < size; y++)
                {
                    float dy = y - half;
                    for (int x = 0; x < size; x++)
                    {
                        float dx = x - half;
                        float d = MathF.Sqrt(dx * dx + dy * dy);
                        int idx = y * size + x;

                        float discAlpha = Math.Clamp(outerR - d + 0.75f, 0f, 1f);
                        discData[idx] = discAlpha > 0f ? Color.White * discAlpha : Color.Transparent;

                        float ringAlpha = 0f;
                        if (d <= outerR + 0.75f && d >= innerR - 0.75f)
                            ringAlpha = Math.Clamp(Math.Min(outerR + 0.75f - d, d - (innerR - 0.75f)), 0f, 1f);
                        ringData[idx] = ringAlpha > 0f ? Color.White * ringAlpha : Color.Transparent;
                    }
                }

                _circleDisc = new Texture2D(gd, size, size);
                _circleDisc.SetData(discData);
                _circleRing = new Texture2D(gd, size, size);
                _circleRing.SetData(ringData);
            }
            catch
            {
                _circleDisc = null;
                _circleRing = null;
            }
        }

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

            EnsureCircleTextures();
            SpriteBatch sb = Main.spriteBatch;

            // 1. Draw virtual cursor indicator if physical GamePad is steering menus/2D
            if (st.VirtualCursorActive && cfg.EnableGamepadVirtualCursor)
            {
                RawInputSnapshot raw = RawInputCollector.Current;
                float vx = st.VirtualCursorX / Math.Max(1f, raw.BackBufferW) * Main.screenWidth;
                float vy = st.VirtualCursorY / Math.Max(1f, raw.BackBufferH) * Main.screenHeight;
                DrawVirtualCursor(sb, pixel, (int)vx, (int)vy, st.MouseLeft || st.MouseRight);
            }

            if (RawInputCollector.IsUiOpen())
                return true;

            // 2. Draw compact Quick Dock pill (KBM -> EDIT | HUD | LOCK | HIDE)
            if (cfg.EnableTouchBridge && cfg.ShowQuickDock)
                DrawQuickDock(sb, pixel, font, cfg);

            // 3. Draw built-in Left WASD Joystick + virtual KB/M touch buttons
            if (!cfg.EnableTouchBridge)
                return true;

            bool showJoystick = ProfileManager.ShouldShowJoystick(cfg, st.Mode, InputRouter.LayoutEditMode);
            bool showCore = ProfileManager.ShouldShowCoreButtons(cfg, st.Mode, InputRouter.LayoutEditMode);
            bool showExtra = ProfileManager.ShouldShowExtraButtons(cfg, st.Mode, InputRouter.LayoutEditMode);

            if ((!showJoystick && !showCore && !showExtra) || cfg.VirtualButtonOpacity <= 0.01f)
                return true;

            float opacity = InputRouter.LayoutEditMode ? Math.Max(0.88f, cfg.VirtualButtonOpacity) : cfg.VirtualButtonOpacity;
            int radiusPx = Math.Max(26, (int)(Main.screenHeight * cfg.ButtonRadiusScale));
            int extraRadiusPx = Math.Max(22, (int)(radiusPx * 0.86f));

            if (showJoystick)
                DrawVirtualJoystick(sb, pixel, font, cfg, st, opacity);

            if (showCore)
            {
                if (cfg.EnableInventoryButton)
                    DrawTouchButton(sb, pixel, font, cfg.InventoryX, cfg.InventoryY, (int)(radiusPx * 0.84f), "INV", st.BtnInvActive, false, new Color(148, 163, 184), opacity);

                DrawTouchButton(sb, pixel, font, cfg.LeftClickX, cfg.LeftClickY, radiusPx, "LMB", st.BtnLeftActive, false, new Color(16, 185, 129), opacity);
                DrawTouchButton(sb, pixel, font, cfg.RightClickX, cfg.RightClickY, radiusPx, "RMB", st.BtnRightActive, false, new Color(245, 158, 11), opacity);
                DrawTouchButton(sb, pixel, font, cfg.JumpX, cfg.JumpY, radiusPx, "JMP", st.BtnJumpActive, false, new Color(56, 189, 248), opacity);

                if (cfg.EnableCrouchButton)
                    DrawTouchButton(sb, pixel, font, cfg.CrouchX, cfg.CrouchY, (int)(radiusPx * 0.92f), "CTRL", st.BtnCrouchActive, cfg.ToggleCrouch && InputRouter.CrouchToggleLatched, new Color(168, 85, 247), opacity);
            }

            if (showExtra)
            {
                if (cfg.Extra1Enabled)
                    DrawTouchButton(sb, pixel, font, cfg.Extra1X, cfg.Extra1Y, extraRadiusPx, SafeLabel(cfg.Extra1Label, cfg.Extra1Key, "E1"), st.BtnExtra1Active, cfg.Extra1Toggle && InputRouter.Extra1Latched, new Color(34, 211, 238), opacity);
                if (cfg.Extra2Enabled)
                    DrawTouchButton(sb, pixel, font, cfg.Extra2X, cfg.Extra2Y, extraRadiusPx, SafeLabel(cfg.Extra2Label, cfg.Extra2Key, "E2"), st.BtnExtra2Active, cfg.Extra2Toggle && InputRouter.Extra2Latched, new Color(244, 114, 182), opacity);
                if (cfg.Extra3Enabled)
                    DrawTouchButton(sb, pixel, font, cfg.Extra3X, cfg.Extra3Y, extraRadiusPx, SafeLabel(cfg.Extra3Label, cfg.Extra3Key, "E3"), st.BtnExtra3Active, cfg.Extra3Toggle && InputRouter.Extra3Latched, new Color(163, 230, 53), opacity);
                if (cfg.Extra4Enabled)
                    DrawTouchButton(sb, pixel, font, cfg.Extra4X, cfg.Extra4Y, extraRadiusPx, SafeLabel(cfg.Extra4Label, cfg.Extra4Key, "E4"), st.BtnExtra4Active, cfg.Extra4Toggle && InputRouter.Extra4Latched, new Color(251, 146, 60), opacity);
            }

            if (InputRouter.LayoutEditMode)
            {
                const string banner = "EDIT MODE: Drag WASD joystick or any button — tap EDIT in Quick Dock (or /kbm edit) to save";
                Vector2 bsz = font.MeasureString(banner) * 0.80f;
                float bx = (Main.screenWidth - bsz.X) * 0.5f;
                float by = Main.screenHeight * 0.145f;
                sb.Draw(pixel, new Rectangle((int)bx - 12, (int)by - 6, (int)bsz.X + 24, (int)bsz.Y + 12), new Color(15, 23, 42) * 0.90f);
                Utils.DrawBorderStringFourWay(sb, font, banner, bx, by, new Color(250, 204, 21), Color.Black, Vector2.Zero, 0.80f);
            }

            return true;
        }

        private static void DrawVirtualJoystick(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, BridgeConfig cfg, VirtualKbmState st, float opacity)
        {
            float originNormX = (st.JoystickActive && !InputRouter.LayoutEditMode) ? st.JoystickOriginNormX : cfg.JoystickX;
            float originNormY = (st.JoystickActive && !InputRouter.LayoutEditMode) ? st.JoystickOriginNormY : cfg.JoystickY;

            int cx = (int)(originNormX * Main.screenWidth);
            int cy = (int)(originNormY * Main.screenHeight);
            int radiusPx = Math.Max(48, (int)(Main.screenHeight * cfg.JoystickRadiusScale));
            int knobRadiusPx = Math.Max(22, (int)(radiusPx * 0.42f));

            Color accent = InputRouter.LayoutEditMode
                ? new Color(250, 204, 21)
                : (st.JoystickActive ? new Color(56, 189, 248) : new Color(148, 163, 184));

            var baseRect = new Rectangle(cx - radiusPx, cy - radiusPx, radiusPx * 2, radiusPx * 2);
            if (_circleDisc != null && _circleRing != null)
            {
                sb.Draw(_circleDisc, baseRect, new Color(10, 16, 30) * (opacity * 0.55f));
                sb.Draw(_circleRing, baseRect, accent * Math.Min(1f, opacity + 0.15f));
            }
            else
            {
                sb.Draw(pixel, baseRect, new Color(10, 16, 30) * (opacity * 0.55f));
                sb.Draw(pixel, new Rectangle(baseRect.X, baseRect.Y, baseRect.Width, 2), accent);
                sb.Draw(pixel, new Rectangle(baseRect.X, baseRect.Bottom - 2, baseRect.Width, 2), accent);
                sb.Draw(pixel, new Rectangle(baseRect.X, baseRect.Y, 2, baseRect.Height), accent);
                sb.Draw(pixel, new Rectangle(baseRect.Right - 2, baseRect.Y, 2, baseRect.Height), accent);
            }

            // Directional W / A / S / D hints inside the ring
            float hintScale = Math.Clamp(radiusPx / 160f, 0.58f, 0.82f);
            float hintOff = radiusPx * 0.68f;
            DrawDirLabel(sb, font, "W", cx, cy - hintOff, st.KeyW, hintScale, opacity);
            DrawDirLabel(sb, font, "S", cx, cy + hintOff, st.KeyS, hintScale, opacity);
            DrawDirLabel(sb, font, "A", cx - hintOff, cy, st.KeyA, hintScale, opacity);
            DrawDirLabel(sb, font, "D", cx + hintOff, cy, st.KeyD, hintScale, opacity);

            // Moving thumb knob
            float maxTravel = radiusPx - knobRadiusPx * 0.55f;
            int kx = cx + (st.JoystickActive && !InputRouter.LayoutEditMode ? (int)(st.JoystickKnobX * maxTravel) : 0);
            int ky = cy + (st.JoystickActive && !InputRouter.LayoutEditMode ? (int)(st.JoystickKnobY * maxTravel) : 0);
            var knobRect = new Rectangle(kx - knobRadiusPx, ky - knobRadiusPx, knobRadiusPx * 2, knobRadiusPx * 2);

            Color knobFill = st.JoystickActive
                ? new Color(56, 189, 248) * Math.Min(0.88f, opacity + 0.20f)
                : new Color(30, 41, 59) * (opacity * 0.85f);
            Color knobBorder = InputRouter.LayoutEditMode
                ? new Color(250, 204, 21)
                : (st.JoystickActive ? Color.White : new Color(56, 189, 248) * opacity);

            if (_circleDisc != null && _circleRing != null)
            {
                sb.Draw(_circleDisc, knobRect, knobFill);
                sb.Draw(_circleRing, knobRect, knobBorder);
            }
            else
            {
                sb.Draw(pixel, knobRect, knobFill);
            }
        }

        private static void DrawDirLabel(SpriteBatch sb, DynamicSpriteFont font, string text, float cx, float cy, bool active, float scale, float opacity)
        {
            Vector2 sz = font.MeasureString(text) * scale;
            Color col = active ? new Color(110, 231, 183) : new Color(148, 163, 184) * Math.Min(1f, opacity + 0.1f);
            Utils.DrawBorderStringFourWay(sb, font, text, cx - sz.X * 0.5f, cy - sz.Y * 0.5f + 1f, col, Color.Black * 0.7f, Vector2.Zero, scale);
        }

        private static string SafeLabel(string label, string key, string fallback)
        {
            string s = !string.IsNullOrWhiteSpace(label) ? label.Trim() : (!string.IsNullOrWhiteSpace(key) ? key.Trim() : fallback);
            return s.Length > 5 ? s.Substring(0, 5).ToUpperInvariant() : s.ToUpperInvariant();
        }

        private static void DrawQuickDock(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, BridgeConfig cfg)
        {
            int cx = (int)(cfg.QuickDockX * Main.screenWidth);
            int topY = (int)(cfg.QuickDockY * Main.screenHeight);
            int pillW = Math.Max(76, (int)(Main.screenWidth * 0.052f));
            int pillH = Math.Max(34, (int)(Main.screenHeight * 0.036f));

            bool activeDock = InputRouter.QuickDockExpanded || InputRouter.LayoutEditMode;
            Color dockAccent = InputRouter.LayoutEditMode ? new Color(250, 204, 21) : new Color(56, 189, 248);
            DrawPill(sb, pixel, font, new Rectangle(cx - pillW / 2, topY, pillW, pillH), "KBM", activeDock, dockAccent, 0.72f);

            if (!InputRouter.QuickDockExpanded)
                return;

            int subW = Math.Max(70, (int)(Main.screenWidth * 0.052f));
            int subH = Math.Max(34, (int)(Main.screenHeight * 0.036f));
            int rowY = (int)((cfg.QuickDockY + 0.072f) * Main.screenHeight) - subH / 2;

            int x1 = (int)((cfg.QuickDockX - 0.093f) * Main.screenWidth) - subW / 2;
            int x2 = (int)((cfg.QuickDockX - 0.031f) * Main.screenWidth) - subW / 2;
            int x3 = (int)((cfg.QuickDockX + 0.031f) * Main.screenWidth) - subW / 2;
            int x4 = (int)((cfg.QuickDockX + 0.093f) * Main.screenWidth) - subW / 2;

            DrawPill(sb, pixel, font, new Rectangle(x1, rowY, subW, subH), "EDIT", InputRouter.LayoutEditMode, new Color(250, 204, 21), 0.84f);
            DrawPill(sb, pixel, font, new Rectangle(x2, rowY, subW, subH), "HUD", LiveInputHud.Visible, new Color(56, 189, 248), 0.84f);
            DrawPill(sb, pixel, font, new Rectangle(x3, rowY, subW, subH), "LOCK", VirtualKbmEmitter.IsLockLatched, new Color(251, 146, 60), 0.84f);
            DrawPill(sb, pixel, font, new Rectangle(x4, rowY, subW, subH), "HIDE", cfg.AutoHideLauncherOverlay, new Color(16, 185, 129), 0.84f);
        }

        private static void DrawPill(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, Rectangle rect, string label, bool active, Color accent, float opacity)
        {
            Color fill = active ? accent * 0.42f : new Color(10, 15, 28) * opacity;
            Color border = active ? accent : accent * 0.55f;
            sb.Draw(pixel, rect, fill);
            sb.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, 2), border);
            sb.Draw(pixel, new Rectangle(rect.X, rect.Bottom - 2, rect.Width, 2), border);
            sb.Draw(pixel, new Rectangle(rect.X, rect.Y, 2, rect.Height), border);
            sb.Draw(pixel, new Rectangle(rect.Right - 2, rect.Y, 2, rect.Height), border);

            float scale = 0.72f;
            Vector2 tsz = font.MeasureString(label) * scale;
            Utils.DrawBorderStringFourWay(
                sb,
                font,
                label,
                rect.X + (rect.Width - tsz.X) * 0.5f,
                rect.Y + (rect.Height - tsz.Y) * 0.5f + 2f,
                active ? Color.White : accent,
                Color.Black,
                Vector2.Zero,
                scale);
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
            bool latchedToggle,
            Color accent,
            float opacity)
        {
            int cx = (int)(normX * Main.screenWidth);
            int cy = (int)(normY * Main.screenHeight);
            int size = radiusPx * 2;
            var rect = new Rectangle(cx - radiusPx, cy - radiusPx, size, size);

            Color fill = active
                ? accent * Math.Min(0.88f, opacity + 0.25f)
                : new Color(10, 16, 30) * (opacity * 0.72f);

            Color border = InputRouter.LayoutEditMode
                ? new Color(250, 204, 21)
                : (active ? Color.White : accent * Math.Min(1f, opacity + 0.25f));

            int bw = active || InputRouter.LayoutEditMode ? 3 : 2;

            // Main body + subtle top highlight strip
            sb.Draw(pixel, rect, fill);
            sb.Draw(pixel, new Rectangle(rect.X + bw, rect.Y + bw, rect.Width - bw * 2, 3), Color.White * (active ? 0.28f : 0.08f));

            // Crisp border
            sb.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, bw), border);
            sb.Draw(pixel, new Rectangle(rect.X, rect.Bottom - bw, rect.Width, bw), border);
            sb.Draw(pixel, new Rectangle(rect.X, rect.Y, bw, rect.Height), border);
            sb.Draw(pixel, new Rectangle(rect.Right - bw, rect.Y, bw, rect.Height), border);

            // Toggle-latched indicator dot in top-right corner
            if (latchedToggle)
            {
                int dot = Math.Max(7, radiusPx / 6);
                sb.Draw(pixel, new Rectangle(rect.Right - dot - 6, rect.Y + 6, dot, dot), Color.White);
            }

            float textScale = Math.Clamp(radiusPx / 54f, 0.66f, 1.10f);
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
