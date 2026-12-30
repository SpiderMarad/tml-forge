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
        private static Texture2D _gearIcon;
        private static Texture2D _keyboardIcon;
        private static bool _texturesTried;

        public static void Unload()
        {
            Texture2D disc = _circleDisc;
            Texture2D ring = _circleRing;
            Texture2D gear = _gearIcon;
            Texture2D kb = _keyboardIcon;
            _circleDisc = null;
            _circleRing = null;
            _gearIcon = null;
            _keyboardIcon = null;
            _texturesTried = false;

            if (disc != null || ring != null || gear != null || kb != null)
            {
                Main.QueueMainThreadAction(() =>
                {
                    try { disc?.Dispose(); } catch { }
                    try { ring?.Dispose(); } catch { }
                    try { gear?.Dispose(); } catch { }
                    try { kb?.Dispose(); } catch { }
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

                // Procedural 8-tooth anti-aliased Gear Icon (96x96)
                var gearData = new Color[size * size];
                const float rHole = 12.0f;
                const float rBody = 28.5f;
                const float rTooth = 41.0f;
                for (int y = 0; y < size; y++)
                {
                    float dy = y - half;
                    for (int x = 0; x < size; x++)
                    {
                        float dx = x - half;
                        float d = MathF.Sqrt(dx * dx + dy * dy);
                        float theta = MathF.Atan2(dy, dx);
                        float toothWave = MathF.Cos(theta * 8f);
                        float tooth = Math.Clamp((toothWave + 0.12f) / 0.34f, 0f, 1f);
                        float rOuter = rBody + tooth * (rTooth - rBody);

                        float outerA = Math.Clamp(rOuter - d + 0.85f, 0f, 1f);
                        float holeA = Math.Clamp(d - rHole + 0.85f, 0f, 1f);
                        float a = outerA * holeA;
                        gearData[y * size + x] = a > 0f ? Color.White * a : Color.Transparent;
                    }
                }
                _gearIcon = new Texture2D(gd, size, size);
                _gearIcon.SetData(gearData);

                // Procedural crisp Keyboard Icon (96x64)
                const int kw = 96;
                const int kh = 64;
                var kbData = new Color[kw * kh];
                for (int y = 0; y < kh; y++)
                {
                    for (int x = 0; x < kw; x++)
                    {
                        bool inOuter = x >= 4 && x < kw - 4 && y >= 8 && y < kh - 8;
                        bool inInner = x >= 9 && x < kw - 9 && y >= 13 && y < kh - 13;
                        bool isBorder = inOuter && !inInner;

                        // Cut 4 corner pixels for clean rounded feel
                        if ((x <= 5 || x >= kw - 6) && (y <= 9 || y >= kh - 10))
                            isBorder = false;

                        bool isKey = false;
                        // Row 1: 7 keys
                        if (y >= 17 && y <= 24 && x >= 14 && x < 82)
                        {
                            int rx = (x - 14) % 10;
                            if (rx < 7) isKey = true;
                        }
                        // Row 2: 6 keys (centered)
                        else if (y >= 28 && y <= 35 && x >= 18 && x < 78)
                        {
                            int rx = (x - 18) % 10;
                            if (rx < 7) isKey = true;
                        }
                        // Row 3: side keys + wide spacebar
                        else if (y >= 39 && y <= 46)
                        {
                            if ((x >= 14 && x <= 23) || (x >= 28 && x <= 68) || (x >= 73 && x <= 82))
                                isKey = true;
                        }

                        if (isBorder || isKey)
                            kbData[y * kw + x] = Color.White;
                    }
                }
                _keyboardIcon = new Texture2D(gd, kw, kh);
                _keyboardIcon.SetData(kbData);
            }
            catch
            {
                _circleDisc = null;
                _circleRing = null;
                _gearIcon = null;
                _keyboardIcon = null;
            }
        }

        public static bool Draw()
        {
            if (Main.gameMenu)
                return true;

            var cfg = ModContent.GetInstance<BridgeConfig>();
            if (cfg == null || !cfg.EnableBridge)
                return true;

            cfg.EnsureCustomButtonsSeeded();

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
            {
                if (!Main.ingameOptionsWindow && !Main.inFancyUI
                    && cfg.EnableTouchBridge && cfg.ShowVirtualButtons
                    && cfg.VirtualButtonOpacity > 0.01f
                    && cfg.CustomButtons != null)
                {
                    bool inInv = Main.playerInventory;
                    bool inText = Main.drawingPlayerChat || Main.editSign || Main.editChest;
                    if (inInv || inText)
                    {
                        float uiBaseR = Math.Max(26f, Main.screenHeight * cfg.ButtonRadiusScale);
                        float uiOp = Math.Max(0.75f, cfg.VirtualButtonOpacity);
                        bool roundUi = cfg.UseCircularButtons;

                        for (int i = 0; i < cfg.CustomButtons.Count; i++)
                        {
                            CustomTouchButton b = cfg.CustomButtons[i];
                            if (b == null || !ProfileManager.TryParseBinding(b.Binding, out SpecialBindingKind kind, out _))
                                continue;

                            if (kind == SpecialBindingKind.Inventory && inInv)
                            {
                                int r = ScaledRadius(uiBaseR * 0.88f, b.Scale);
                                string lbl = SafeLabel(b.Label, b.Binding, "INV");
                                DrawTouchButton(sb, pixel, font, b.X, b.Y, r, lbl, "CLOSE", true, false, false, new Color(56, 189, 248), uiOp, roundUi, null);
                            }
                            else if (kind == SpecialBindingKind.OpenSettings && inInv)
                            {
                                int r = ScaledRadius(uiBaseR * 0.88f, b.Scale);
                                string lbl = SafeLabel(b.Label, b.Binding, "SET");
                                Color acc = ProfileManager.GetAccentColor(b.ColorIndex);
                                DrawTouchButton(sb, pixel, font, b.X, b.Y, r, lbl, null, st.IsCustomActive(i) || st.BtnSettingsActive, false, false, acc, uiOp, roundUi, ResolveButtonIcon(b.Label, kind));
                            }
                            else if (kind == SpecialBindingKind.ShowKeyboard && (inInv || inText))
                            {
                                int r = ScaledRadius(uiBaseR * 0.88f, b.Scale);
                                string lbl = SafeLabel(b.Label, b.Binding, "KB");
                                Color acc = ProfileManager.GetAccentColor(b.ColorIndex);
                                DrawTouchButton(sb, pixel, font, b.X, b.Y, r, lbl, null, st.IsCustomActive(i) || st.BtnKeyboardActive, false, false, acc, uiOp, roundUi, ResolveButtonIcon(b.Label, kind));
                            }
                        }
                    }
                }
                return true;
            }

            bool edit = InputRouter.LayoutEditMode;

            // 1b. Draw subtle alignment grid & live cyan snap guides while in EDIT mode
            if (edit && cfg.EnableTouchBridge)
                DrawEditGridAndGuides(sb, pixel, cfg);

            // 2. Draw compact Quick Dock pill (KBM -> EDIT | HUD | LOCK | HIDE; draggable in EDIT mode)
            if (cfg.EnableTouchBridge && cfg.ShowQuickDock)
                DrawQuickDock(sb, pixel, font, cfg, edit && InputRouter.SelectedEditTarget == 10);

            // 3. Draw Editable Move Joystick + All Unified Touch Buttons
            if (!cfg.EnableTouchBridge)
                return true;

            bool showJoystick = edit || ProfileManager.ShouldShowJoystick(cfg, st.Mode, false);
            bool showButtons = edit || ProfileManager.ShouldShowCoreButtons(cfg, st.Mode, false) || ProfileManager.ShouldShowCustomButtons(cfg, st.Mode, false);
            bool round = cfg.UseCircularButtons;

            if ((showJoystick || showButtons) && cfg.VirtualButtonOpacity > 0.01f)
            {
                float opacity = edit ? Math.Max(0.88f, cfg.VirtualButtonOpacity) : cfg.VirtualButtonOpacity;
                float baseRadius = Math.Max(26f, Main.screenHeight * cfg.ButtonRadiusScale);

                if (showJoystick)
                    DrawVirtualJoystick(sb, pixel, font, cfg, st, opacity, edit && InputRouter.SelectedEditTarget == 9);

                if (showButtons && cfg.CustomButtons != null)
                {
                    for (int i = 0; i < cfg.CustomButtons.Count; i++)
                    {
                        CustomTouchButton b = cfg.CustomButtons[i];
                        if (b == null) continue;

                        int r = ScaledRadius(baseRadius * 0.88f, b.Scale);
                        string lbl = SafeLabel(b.Label, b.Binding, $"B{i + 1}");
                        string sub = edit ? b.Binding : null;
                        bool active = st.IsCustomActive(i);
                        bool latched = b.IsToggle && InputRouter.IsCustomToggleLatched(i);
                        bool selected = edit && InputRouter.SelectedEditTarget == (InputRouter.CustomTargetBase + i);
                        Color accent = ProfileManager.GetAccentColor(b.ColorIndex);
                        Texture2D iconTex = null;
                        if (ProfileManager.TryParseBinding(b.Binding, out SpecialBindingKind kind, out _))
                            iconTex = ResolveButtonIcon(b.Label, kind);

                        DrawTouchButton(sb, pixel, font, b.X, b.Y, r, lbl, sub, active, latched, selected, accent, opacity, round, iconTex);
                    }
                }
            }

            // 4. Draw Edit Studio Toolbar (hidden while top-anchored Rename modal is active) & Modals
            if (edit)
            {
                if (!InputRouter.RenameModalOpen)
                    DrawEditToolbar(sb, pixel, font, cfg);

                if (InputRouter.KeyPickerOpen)
                    DrawKeyPickerModal(sb, pixel, font, cfg);
                else if (InputRouter.RenameModalOpen)
                    DrawRenameModal(sb, pixel, font);
            }

            return true;
        }

        private static Texture2D ResolveButtonIcon(string label, SpecialBindingKind kind)
        {
            string trimmed = (label ?? string.Empty).Trim();
            if (kind == SpecialBindingKind.OpenSettings)
            {
                if (string.IsNullOrEmpty(trimmed)
                    || trimmed.Equals("SET", StringComparison.OrdinalIgnoreCase)
                    || trimmed.Equals("SETTINGS", StringComparison.OrdinalIgnoreCase))
                    return _gearIcon;
            }
            else if (kind == SpecialBindingKind.ShowKeyboard)
            {
                if (string.IsNullOrEmpty(trimmed)
                    || trimmed.Equals("KB", StringComparison.OrdinalIgnoreCase)
                    || trimmed.Equals("KEYB", StringComparison.OrdinalIgnoreCase))
                    return _keyboardIcon;
            }
            return null;
        }

        private static int ScaledRadius(float baseRadius, float scale)
        {
            return Math.Max(18, (int)(baseRadius * Math.Clamp(scale, 0.50f, 2.20f)));
        }

        private static void DrawEditToolbar(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, BridgeConfig cfg)
        {
            int sw = Main.screenWidth;
            int sh = Main.screenHeight;
            Rectangle panel = EditStudioLayout.GetToolbarPanelRect().ToScreenRect(sw, sh);

            DrawBox(sb, pixel, panel, new Color(10, 15, 28) * 0.92f, new Color(250, 204, 21), 2);

            string info = InputRouter.GetSelectedTargetSummary(cfg);
            float infoScale = 0.78f;
            Vector2 isz = font.MeasureString(info) * infoScale;
            Utils.DrawBorderStringFourWay(
                sb,
                font,
                info,
                panel.X + (panel.Width - isz.X) * 0.5f,
                panel.Y + 8f,
                new Color(250, 204, 21),
                Color.Black,
                Vector2.Zero,
                infoScale);

            bool isStick = InputRouter.SelectedEditTarget == 9;
            bool isCustom = InputRouter.IsCustomTargetSelected;
            bool canResize = isCustom || isStick;

            for (int i = 0; i < EditStudioLayout.ToolbarSlotCount; i++)
            {
                string id = EditStudioLayout.ToolbarActionIds[i];
                Rectangle r = EditStudioLayout.GetToolbarButtonRect(i).ToScreenRect(sw, sh);

                string label = id switch
                {
                    "ADD" => "+ ADD",
                    "SHP" => cfg.UseCircularButtons ? "ROUND" : "SQR",
                    "SNAP" => cfg.SnapToGrid ? "SNAP:ON" : "SNAP",
                    "KEY" => isStick
                        ? (cfg.JoystickOutputMode == 1 ? "ARROWS" : (cfg.JoystickOutputMode == 2 ? "TRIGS" : "WASD"))
                        : "KEY",
                    "MODE" => isCustom && InputRouter.SelectedCustomIndex < cfg.CustomButtons.Count
                        ? (cfg.CustomButtons[InputRouter.SelectedCustomIndex].IsToggle ? "TOGGLE" : "HOLD")
                        : (isStick ? (cfg.FloatingJoystick ? "FLOAT" : "FIXED") : "MODE"),
                    "DEL" => isStick ? (cfg.EnableVirtualJoystick ? "HIDE" : "SHOW") : "DEL",
                    _ => id
                };

                bool enabled = id switch
                {
                    "ADD" or "SHP" or "SNAP" or "RST" or "DONE" => true,
                    "SZ-" or "SZ+" => canResize,
                    "KEY" or "MODE" or "CLR" or "DEL" => isCustom || isStick,
                    "NAME" => isCustom,
                    _ => true
                };

                Color accent = id switch
                {
                    "ADD" => new Color(52, 211, 153),
                    "DONE" => new Color(56, 189, 248),
                    "DEL" => new Color(248, 113, 113),
                    "RST" => new Color(251, 146, 60),
                    "SHP" or "SNAP" => new Color(56, 189, 248),
                    "KEY" or "NAME" => new Color(250, 204, 21),
                    _ => new Color(148, 163, 184)
                };

                if (!enabled)
                    accent = new Color(71, 85, 105);

                bool highlight = (id == "KEY" && InputRouter.KeyPickerOpen)
                    || (id == "NAME" && InputRouter.RenameModalOpen)
                    || (id == "SHP" && cfg.UseCircularButtons)
                    || (id == "SNAP" && cfg.SnapToGrid);
                DrawPill(sb, pixel, font, r, label, highlight, accent, enabled ? 0.90f : 0.45f, 0.72f);
            }
        }

        private static void DrawKeyPickerModal(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, BridgeConfig cfg)
        {
            int sw = Main.screenWidth;
            int sh = Main.screenHeight;
            Rectangle panel = EditStudioLayout.GetKeyPickerPanelRect().ToScreenRect(sw, sh);
            DrawBox(sb, pixel, panel, new Color(8, 13, 24) * 0.96f, new Color(56, 189, 248), 2);

            int cIdx = InputRouter.SelectedCustomIndex;
            string currentBind = (cIdx >= 0 && cfg.CustomButtons != null && cIdx < cfg.CustomButtons.Count)
                ? cfg.CustomButtons[cIdx].Binding
                : "";

            string title = $"PICK KEY / ACTION BINDING  (Current: {currentBind})";
            Utils.DrawBorderStringFourWay(sb, font, title, panel.X + 16f, panel.Y + 12f, new Color(56, 189, 248), Color.Black, Vector2.Zero, 0.80f);

            Rectangle closeR = EditStudioLayout.GetKeyPickerCloseRect().ToScreenRect(sw, sh);
            DrawPill(sb, pixel, font, closeR, "CLOSE", false, new Color(248, 113, 113), 0.90f, 0.68f);

            string[] choices = ProfileManager.KeyPickerChoices;
            for (int i = 0; i < choices.Length; i++)
            {
                Rectangle cell = EditStudioLayout.GetKeyPickerCellRect(i).ToScreenRect(sw, sh);
                string choice = choices[i];
                bool isCur = choice.Equals(currentBind, StringComparison.OrdinalIgnoreCase);
                string shortLbl = ProfileManager.ShortLabelForBinding(choice);
                Color acc = i >= 36 ? new Color(52, 211, 153) : new Color(56, 189, 248);
                DrawPill(sb, pixel, font, cell, shortLbl, isCur, acc, 0.86f, 0.66f);
            }
        }

        private static void DrawRenameModal(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font)
        {
            int sw = Main.screenWidth;
            int sh = Main.screenHeight;
            Rectangle panel = EditStudioLayout.GetRenamePanelRect().ToScreenRect(sw, sh);
            DrawBox(sb, pixel, panel, new Color(8, 13, 24) * 0.96f, new Color(250, 204, 21), 2);

            string header = "RENAME BUTTON (Type on Android KB + Enter, or tap keys below — Max 8 chars)";
            Utils.DrawBorderStringFourWay(sb, font, header, panel.X + 18f, panel.Y + 10f, new Color(250, 204, 21), Color.Black, Vector2.Zero, 0.74f);

            // Live text preview box (stays cleanly above Android soft keyboard; tap to re-open Android KB)
            Rectangle previewRect = EditStudioLayout.GetRenamePreviewRect().ToScreenRect(sw, sh);
            DrawBox(sb, pixel, previewRect, new Color(15, 23, 42), new Color(56, 189, 248), 2);
            string draftText = InputRouter.RenameDraft + "_";
            float previewScale = Math.Clamp(previewRect.Height / 44f, 0.85f, 1.35f);
            Utils.DrawBorderStringFourWay(sb, font, draftText, previewRect.X + 16f, previewRect.Y + (previewRect.Height - font.LineSpacing * previewScale) * 0.5f + 2f, Color.White, Color.Black, Vector2.Zero, previewScale);

            // Primary action bar directly below preview (stays above Android soft keyboard!)
            DrawPill(sb, pixel, font, EditStudioLayout.GetRenameCancelRect().ToScreenRect(sw, sh), "CANCEL", false, new Color(248, 113, 113), 0.92f, 0.74f);
            DrawPill(sb, pixel, font, EditStudioLayout.GetRenameNativeKbRect().ToScreenRect(sw, sh), "ANDROID KB", true, new Color(56, 189, 248), 0.92f, 0.74f);
            DrawPill(sb, pixel, font, EditStudioLayout.GetRenameSpaceRect().ToScreenRect(sw, sh), "SPACE", false, new Color(148, 163, 184), 0.92f, 0.74f);
            DrawPill(sb, pixel, font, EditStudioLayout.GetRenameOkRect().ToScreenRect(sw, sh), "SAVE NAME", true, new Color(52, 211, 153), 0.96f, 0.74f);

            // Built-in 4x10 touch keyboard backup directly below
            for (int r = 0; r < 4; r++)
            {
                for (int c = 0; c < 10; c++)
                {
                    Rectangle kr = EditStudioLayout.GetRenameKeyRect(r, c).ToScreenRect(sw, sh);
                    string lbl = EditStudioLayout.GetRenameKeyLabel(r, c);
                    Color acc = (lbl == "BKSP" || lbl == "CLR") ? new Color(248, 113, 113) : new Color(56, 189, 248);
                    DrawPill(sb, pixel, font, kr, lbl, false, acc, 0.88f, 0.70f);
                }
            }
        }

        private static void DrawVirtualJoystick(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, BridgeConfig cfg, VirtualKbmState st, float opacity, bool selected)
        {
            float originNormX = (st.JoystickActive && !InputRouter.LayoutEditMode) ? st.JoystickOriginNormX : cfg.JoystickX;
            float originNormY = (st.JoystickActive && !InputRouter.LayoutEditMode) ? st.JoystickOriginNormY : cfg.JoystickY;

            int cx = (int)(originNormX * Main.screenWidth);
            int cy = (int)(originNormY * Main.screenHeight);
            int radiusPx = Math.Max(42, (int)(Main.screenHeight * cfg.JoystickRadiusScale));
            int knobRadiusPx = Math.Max(20, (int)(radiusPx * 0.42f));

            bool hiddenStick = !cfg.EnableVirtualJoystick;
            float effOpacity = hiddenStick ? 0.32f : opacity;
            Color stickColor = ProfileManager.GetAccentColor(cfg.JoystickColorIndex);

            Color accent = selected
                ? Color.White
                : (InputRouter.LayoutEditMode
                    ? (hiddenStick ? new Color(248, 113, 113) : new Color(250, 204, 21))
                    : (st.JoystickActive ? stickColor : stickColor * 0.72f));

            var baseRect = new Rectangle(cx - radiusPx, cy - radiusPx, radiusPx * 2, radiusPx * 2);
            if (_circleDisc != null && _circleRing != null)
            {
                sb.Draw(_circleDisc, baseRect, new Color(10, 16, 30) * (effOpacity * 0.55f));
                sb.Draw(_circleRing, baseRect, accent * Math.Min(1f, effOpacity + 0.15f));
                if (selected)
                {
                    var halo = new Rectangle(baseRect.X - 5, baseRect.Y - 5, baseRect.Width + 10, baseRect.Height + 10);
                    sb.Draw(_circleRing, halo, new Color(56, 189, 248));
                }
            }
            else
            {
                DrawBox(sb, pixel, baseRect, new Color(10, 16, 30) * (effOpacity * 0.55f), accent, selected ? 3 : 2);
            }

            float hintScale = Math.Clamp(radiusPx / 160f, 0.54f, 0.82f);
            float hintOff = radiusPx * 0.68f;
            bool useWasdLabels = cfg.JoystickOutputMode == 0;
            DrawDirLabel(sb, font, useWasdLabels ? "W" : "^", cx, cy - hintOff, st.KeyW, hintScale, effOpacity);
            DrawDirLabel(sb, font, useWasdLabels ? "S" : "v", cx, cy + hintOff, st.KeyS, hintScale, effOpacity);
            DrawDirLabel(sb, font, useWasdLabels ? "A" : "<", cx - hintOff, cy, st.KeyA, hintScale, effOpacity);
            DrawDirLabel(sb, font, useWasdLabels ? "D" : ">", cx + hintOff, cy, st.KeyD, hintScale, effOpacity);

            float maxTravel = radiusPx - knobRadiusPx * 0.55f;
            int kx = cx + (st.JoystickActive && !InputRouter.LayoutEditMode ? (int)(st.JoystickKnobX * maxTravel) : 0);
            int ky = cy + (st.JoystickActive && !InputRouter.LayoutEditMode ? (int)(st.JoystickKnobY * maxTravel) : 0);
            var knobRect = new Rectangle(kx - knobRadiusPx, ky - knobRadiusPx, knobRadiusPx * 2, knobRadiusPx * 2);

            Color knobFill = st.JoystickActive
                ? stickColor * Math.Min(0.88f, effOpacity + 0.20f)
                : new Color(30, 41, 59) * (effOpacity * 0.85f);
            Color knobBorder = selected
                ? stickColor
                : (InputRouter.LayoutEditMode ? new Color(250, 204, 21) : (st.JoystickActive ? Color.White : stickColor * effOpacity));

            if (_circleDisc != null && _circleRing != null)
            {
                sb.Draw(_circleDisc, knobRect, knobFill);
                sb.Draw(_circleRing, knobRect, knobBorder);
            }
            else
            {
                sb.Draw(pixel, knobRect, knobFill);
            }

            if (hiddenStick && InputRouter.LayoutEditMode)
                DrawDirLabel(sb, font, "HIDDEN", cx, cy, false, 0.72f, 0.95f);
        }

        private static void DrawDirLabel(SpriteBatch sb, DynamicSpriteFont font, string text, float cx, float cy, bool active, float scale, float opacity)
        {
            Vector2 sz = font.MeasureString(text) * scale;
            Color col = active ? new Color(110, 231, 183) : new Color(148, 163, 184) * Math.Min(1f, opacity + 0.1f);
            Utils.DrawBorderStringFourWay(sb, font, text, cx - sz.X * 0.5f, cy - sz.Y * 0.5f + 1f, col, Color.Black * 0.7f, Vector2.Zero, scale);
        }

        private static string SafeLabel(string label, string binding, string fallback)
        {
            string s = !string.IsNullOrWhiteSpace(label) ? label.Trim() : (!string.IsNullOrWhiteSpace(binding) ? ProfileManager.ShortLabelForBinding(binding) : fallback);
            return s.Length > 8 ? s.Substring(0, 8) : s;
        }

        private static void DrawEditGridAndGuides(SpriteBatch sb, Texture2D pixel, BridgeConfig cfg)
        {
            int sw = Main.screenWidth;
            int sh = Main.screenHeight;

            if (cfg.SnapToGrid)
            {
                Color gridCol = new Color(56, 189, 248) * 0.11f;
                for (int i = 1; i < 20; i++)
                {
                    int gx = (int)(sw * (i * 0.05f));
                    sb.Draw(pixel, new Rectangle(gx, 0, 1, sh), gridCol);
                }
                for (int j = 1; j < 20; j++)
                {
                    int gy = (int)(sh * (j * 0.05f));
                    sb.Draw(pixel, new Rectangle(0, gy, sw, 1), gridCol);
                }
            }

            if (InputRouter.IsDraggingInEdit)
            {
                Color guideCol = new Color(34, 211, 238) * 0.85f;
                if (InputRouter.ActiveSnapGuideX >= 0f)
                {
                    int sx = (int)(InputRouter.ActiveSnapGuideX * sw);
                    sb.Draw(pixel, new Rectangle(sx - 1, 0, 2, sh), guideCol);
                }
                if (InputRouter.ActiveSnapGuideY >= 0f)
                {
                    int sy = (int)(InputRouter.ActiveSnapGuideY * sh);
                    sb.Draw(pixel, new Rectangle(0, sy - 1, sw, 2), guideCol);
                }
            }
        }

        private static void DrawQuickDock(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, BridgeConfig cfg, bool selected)
        {
            int cx = (int)(cfg.QuickDockX * Main.screenWidth);
            int topY = (int)(cfg.QuickDockY * Main.screenHeight);
            int pillW = Math.Max(76, (int)(Main.screenWidth * 0.052f));
            int pillH = Math.Max(34, (int)(Main.screenHeight * 0.036f));

            var pillRect = new Rectangle(cx - pillW / 2, topY, pillW, pillH);
            bool activeDock = InputRouter.QuickDockExpanded || InputRouter.LayoutEditMode;
            Color dockAccent = InputRouter.LayoutEditMode ? new Color(250, 204, 21) : new Color(56, 189, 248);
            DrawPill(sb, pixel, font, pillRect, "KBM", activeDock, dockAccent, 0.72f, 0.72f);
            if (selected)
            {
                var halo = new Rectangle(pillRect.X - 4, pillRect.Y - 4, pillRect.Width + 8, pillRect.Height + 8);
                DrawBox(sb, pixel, halo, Color.Transparent, new Color(56, 189, 248), 2);
            }

            if (!InputRouter.QuickDockExpanded)
                return;

            int subW = Math.Max(70, (int)(Main.screenWidth * 0.052f));
            int subH = Math.Max(34, (int)(Main.screenHeight * 0.036f));
            float rowNormY = cfg.QuickDockY > 0.78f ? (cfg.QuickDockY - 0.052f) : (cfg.QuickDockY + 0.072f);
            int rowY = (int)(rowNormY * Main.screenHeight) - subH / 2;

            int x1 = (int)((cfg.QuickDockX - 0.093f) * Main.screenWidth) - subW / 2;
            int x2 = (int)((cfg.QuickDockX - 0.031f) * Main.screenWidth) - subW / 2;
            int x3 = (int)((cfg.QuickDockX + 0.031f) * Main.screenWidth) - subW / 2;
            int x4 = (int)((cfg.QuickDockX + 0.093f) * Main.screenWidth) - subW / 2;

            DrawPill(sb, pixel, font, new Rectangle(x1, rowY, subW, subH), "EDIT", InputRouter.LayoutEditMode, new Color(250, 204, 21), 0.84f, 0.72f);
            DrawPill(sb, pixel, font, new Rectangle(x2, rowY, subW, subH), "HUD", LiveInputHud.Visible, new Color(56, 189, 248), 0.84f, 0.72f);
            DrawPill(sb, pixel, font, new Rectangle(x3, rowY, subW, subH), "LOCK", VirtualKbmEmitter.IsLockLatched, new Color(251, 146, 60), 0.84f, 0.72f);
            DrawPill(sb, pixel, font, new Rectangle(x4, rowY, subW, subH), "HIDE", cfg.AutoHideLauncherOverlay || cfg.LockPcHudOnTouch, new Color(16, 185, 129), 0.84f, 0.72f);
        }

        private static void DrawBox(SpriteBatch sb, Texture2D pixel, Rectangle rect, Color fill, Color border, int bw)
        {
            sb.Draw(pixel, rect, fill);
            sb.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, bw), border);
            sb.Draw(pixel, new Rectangle(rect.X, rect.Bottom - bw, rect.Width, bw), border);
            sb.Draw(pixel, new Rectangle(rect.X, rect.Y, bw, rect.Height), border);
            sb.Draw(pixel, new Rectangle(rect.Right - bw, rect.Y, bw, rect.Height), border);
        }

        private static void DrawPill(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, Rectangle rect, string label, bool active, Color accent, float opacity, float scale)
        {
            Color fill = active ? accent * 0.42f : new Color(10, 15, 28) * opacity;
            Color border = active ? Color.White : accent * 0.70f;
            DrawBox(sb, pixel, rect, fill, border, 2);

            Vector2 tsz = font.MeasureString(label) * scale;
            if (tsz.X > rect.Width - 6)
            {
                scale *= (rect.Width - 6) / Math.Max(1f, tsz.X);
                tsz = font.MeasureString(label) * scale;
            }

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
            string subCaption,
            bool active,
            bool latchedToggle,
            bool selected,
            Color accent,
            float opacity,
            bool circular,
            Texture2D iconTex)
        {
            int cx = (int)(normX * Main.screenWidth);
            int cy = (int)(normY * Main.screenHeight);
            int size = radiusPx * 2;
            var rect = new Rectangle(cx - radiusPx, cy - radiusPx, size, size);

            Color fill = active
                ? accent * Math.Min(0.88f, opacity + 0.25f)
                : new Color(10, 16, 30) * (opacity * 0.72f);

            Color border = selected
                ? Color.White
                : (InputRouter.LayoutEditMode
                    ? new Color(250, 204, 21)
                    : (active ? Color.White : accent * Math.Min(1f, opacity + 0.25f)));

            int bw = (selected || active || InputRouter.LayoutEditMode) ? 3 : 2;

            if (circular && _circleDisc != null && _circleRing != null)
            {
                sb.Draw(_circleDisc, rect, fill);
                sb.Draw(_circleRing, rect, border);
                if (selected)
                {
                    var halo = new Rectangle(rect.X - 5, rect.Y - 5, rect.Width + 10, rect.Height + 10);
                    sb.Draw(_circleRing, halo, new Color(56, 189, 248));
                }
            }
            else
            {
                DrawBox(sb, pixel, rect, fill, border, bw);
                sb.Draw(pixel, new Rectangle(rect.X + bw, rect.Y + bw, Math.Max(1, rect.Width - bw * 2), 3), Color.White * (active ? 0.28f : 0.08f));
                if (selected)
                {
                    var halo = new Rectangle(rect.X - 4, rect.Y - 4, rect.Width + 8, rect.Height + 8);
                    DrawBox(sb, pixel, halo, Color.Transparent, new Color(56, 189, 248), 2);
                }
            }

            if (latchedToggle)
            {
                int dot = Math.Max(7, radiusPx / 6);
                int dotX = circular ? (cx + (int)(radiusPx * 0.48f) - dot / 2) : (rect.Right - dot - 6);
                int dotY = circular ? (cy - (int)(radiusPx * 0.48f) - dot / 2) : (rect.Y + 6);
                sb.Draw(pixel, new Rectangle(dotX, dotY, dot, dot), Color.White);
            }

            if (iconTex != null)
            {
                float maxIcon = size * (string.IsNullOrEmpty(subCaption) ? 0.60f : 0.48f);
                float iconAspect = iconTex.Width / (float)Math.Max(1, iconTex.Height);
                int iw = iconAspect >= 1f ? (int)maxIcon : (int)(maxIcon * iconAspect);
                int ih = iconAspect >= 1f ? (int)(maxIcon / iconAspect) : (int)maxIcon;
                int iyOff = string.IsNullOrEmpty(subCaption) ? 0 : -(int)(radiusPx * 0.16f);

                // Subtle dark shadow behind icon for crisp readability over bright 3D terrain
                sb.Draw(iconTex, new Rectangle(cx - iw / 2 + 2, cy - ih / 2 + iyOff + 2, iw, ih), Color.Black * 0.65f);
                sb.Draw(iconTex, new Rectangle(cx - iw / 2, cy - ih / 2 + iyOff, iw, ih), active ? Color.White : accent);
            }
            else
            {
                float textScale = Math.Clamp(radiusPx / 54f, 0.55f, 1.20f);
                Vector2 tsz = font.MeasureString(label) * textScale;
                float maxTextW = Math.Max(16f, size - 10f);
                if (tsz.X > maxTextW)
                {
                    textScale *= maxTextW / tsz.X;
                    tsz = font.MeasureString(label) * textScale;
                }

                float labelOffsetY = string.IsNullOrEmpty(subCaption) ? 2f : -tsz.Y * 0.18f;
                Utils.DrawBorderStringFourWay(
                    sb,
                    font,
                    label,
                    cx - tsz.X * 0.5f,
                    cy - tsz.Y * 0.5f + labelOffsetY,
                    active ? Color.White : accent,
                    Color.Black,
                    Vector2.Zero,
                    textScale);
            }

            if (!string.IsNullOrEmpty(subCaption))
            {
                string shortSub = ProfileManager.ShortLabelForBinding(subCaption);
                float subScale = Math.Clamp(radiusPx / 95f, 0.44f, 0.72f);
                Vector2 ssz = font.MeasureString(shortSub) * subScale;
                Utils.DrawBorderStringFourWay(
                    sb,
                    font,
                    shortSub,
                    cx - ssz.X * 0.5f,
                    rect.Bottom - ssz.Y - 4f,
                    new Color(203, 213, 225),
                    Color.Black,
                    Vector2.Zero,
                    subScale);
            }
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
