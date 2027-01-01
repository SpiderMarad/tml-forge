using System;
using System.Collections.Generic;
using System.Reflection;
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
        private static bool _cursorHookInstalled;
        private static bool _mapCloseDrawnForCursorPass;

        public static void Load()
        {
            if (_cursorHookInstalled)
                return;

            try
            {
                MethodInfo drawCursor = typeof(Main).GetMethod(
                    "DrawCursor",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                    null,
                    new[] { typeof(Vector2), typeof(bool) },
                    null);

                if (drawCursor != null)
                {
                    MonoModHooks.Add(drawCursor, new Action<Action<Vector2, bool>, Vector2, bool>(Hook_DrawCursor));
                    _cursorHookInstalled = true;
                }
            }
            catch
            {
                // PostDrawFullscreenMap and ModifyInterfaceLayers still render the close button cleanly
            }
        }

        public static void Unload()
        {
            _cursorHookInstalled = false;
            _mapCloseDrawnForCursorPass = false;
            LauncherSkinLoader.Unload();
            OverlayTheme.Unload();
        }

        private static void Hook_DrawCursor(Action<Vector2, bool> orig, Vector2 bonus, bool smart)
        {
            try
            {
                if (_mapCloseDrawnForCursorPass)
                {
                    _mapCloseDrawnForCursorPass = false;
                }
                else if (RawInputCollector.IsFullscreenMapOpen())
                {
                    DrawFullscreenMapCloseButton(markDrawnForCursorPass: false);
                }
            }
            catch
            {
                // Never interfere with cursor rendering
            }

            orig(bonus, smart);
        }

        public static void DrawFullscreenMapCloseButton(bool markDrawnForCursorPass)
        {
            if (!RawInputCollector.IsFullscreenMapOpen())
            {
                _mapCloseDrawnForCursorPass = false;
                return;
            }

            var cfg = ModContent.GetInstance<BridgeConfig>();
            if (cfg == null || !cfg.EnableBridge || !cfg.EnableTouchBridge)
                return;

            DynamicSpriteFont font = FontAssets.MouseText.Value;
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            SpriteBatch sb = Main.spriteBatch;
            if (font == null || pixel == null || sb == null)
                return;

            OverlayTheme.EnsureLoaded();
            Rectangle rect = EditStudioLayout.GetMapCloseButtonRect().ToScreenRect(Main.screenWidth, Main.screenHeight);
            if (rect.Width < 104) rect.Width = 104;
            if (rect.Height < 42) rect.Height = 42;

            bool active = VirtualKbmEmitter.State != null && VirtualKbmEmitter.State.BtnMapCloseActive;
            LauncherSkinLoader.DrawStyledPill(
                sb,
                pixel,
                font,
                cfg.VisualStyle,
                rect,
                "X  CLOSE",
                active,
                new Color(248, 113, 113),
                0.92f,
                0.78f);

            if (cfg.EnableMapZoomHelpers)
            {
                Rectangle zoomOutR = EditStudioLayout.GetMapZoomOutRect().ToScreenRect(Main.screenWidth, Main.screenHeight);
                Rectangle zoomInR = EditStudioLayout.GetMapZoomInRect().ToScreenRect(Main.screenWidth, Main.screenHeight);
                if (zoomOutR.Width < 46) zoomOutR.Width = 46;
                if (zoomOutR.Height < 42) zoomOutR.Height = 42;
                if (zoomInR.Width < 46) zoomInR.Width = 46;
                if (zoomInR.Height < 42) zoomInR.Height = 42;
                if (zoomOutR.X < rect.Right + 8) zoomOutR.X = rect.Right + 8;
                if (zoomInR.X < zoomOutR.Right + 6) zoomInR.X = zoomOutR.Right + 6;

                LauncherSkinLoader.DrawStyledPill(
                    sb, pixel, font, cfg.VisualStyle, zoomOutR, "-",
                    InputRouter.ActiveMapZoomDir < 0, new Color(56, 189, 248), 0.90f, 0.95f);

                LauncherSkinLoader.DrawStyledPill(
                    sb, pixel, font, cfg.VisualStyle, zoomInR, "+",
                    InputRouter.ActiveMapZoomDir > 0, new Color(52, 211, 153), 0.90f, 0.95f);
            }

            if (markDrawnForCursorPass)
                _mapCloseDrawnForCursorPass = true;
        }

        private static void DrawInventoryHelperBar(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, BridgeConfig cfg)
        {
            if (cfg == null || !cfg.EnableInventoryHelpers || !Main.playerInventory)
                return;

            int sw = Main.screenWidth;
            int sh = Main.screenHeight;
            BridgeVisualStyle style = cfg.VisualStyle;
            bool chestOpen = Main.LocalPlayer != null && Main.LocalPlayer.chest != -1;
            int count = chestOpen ? 5 : 2;

            Rectangle firstR = EditStudioLayout.GetInvHelperPillRect(0, chestOpen).ToScreenRect(sw, sh);
            Rectangle lastR = EditStudioLayout.GetInvHelperPillRect(count - 1, chestOpen).ToScreenRect(sw, sh);
            var trayRect = new Rectangle(firstR.X - 8, firstR.Y - 6, (lastR.Right - firstR.X) + 16, firstR.Height + 12);
            Color dockAccent = LauncherSkinLoader.GetStylePrimaryAccent(style);
            LauncherSkinLoader.DrawStyledPanel(sb, pixel, style, trayRect, new Color(7, 12, 24) * 0.80f, dockAccent * 0.58f, 12);

            string[] labels = chestOpen
                ? new[] { "SHIFT", "ALT", "LOOT", "DEP", "STACK" }
                : new[] { "SHIFT", "ALT" };
            Color[] accents = chestOpen
                ? new[] { new Color(250, 204, 21), new Color(56, 189, 248), new Color(52, 211, 153), new Color(251, 146, 60), new Color(168, 85, 247) }
                : new[] { new Color(250, 204, 21), new Color(56, 189, 248) };

            for (int i = 0; i < count; i++)
            {
                Rectangle r = EditStudioLayout.GetInvHelperPillRect(i, chestOpen).ToScreenRect(sw, sh);
                bool active = i == 0 ? InputRouter.InvShiftLatched
                    : (i == 1 ? InputRouter.InvAltLatched : InputRouter.ActiveInvHelperIndex == i);
                bool dot = i == 0 || i == 1;
                LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, r, labels[i], active, accents[i], 0.92f, 0.72f, showStatusDot: dot);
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

            OverlayTheme.EnsureLoaded();
            SpriteBatch sb = Main.spriteBatch;
            RawInputSnapshot rawSnap = RawInputCollector.Current;
            bool physicalGamepad = rawSnap != null && rawSnap.GamePadConnected;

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
                if (RawInputCollector.IsFullscreenMapOpen())
                {
                    DrawFullscreenMapCloseButton(markDrawnForCursorPass: true);
                    return true;
                }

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
                        float uiOp = Math.Max(0.78f, cfg.VirtualButtonOpacity);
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
                                Texture2D glyph = LauncherSkinLoader.GetNativeActionGlyph(cfg.VisualStyle, kind, b.Binding, b.Label);
                                DrawTouchButton(sb, pixel, font, cfg.VisualStyle, b.ColorIndex, b.X, b.Y, r, lbl, "CLOSE", true, false, false, false, new Color(56, 189, 248), uiOp, roundUi, glyph);
                            }
                            else if (kind == SpecialBindingKind.OpenSettings && inInv)
                            {
                                int r = ScaledRadius(uiBaseR * 0.88f, b.Scale);
                                string lbl = SafeLabel(b.Label, b.Binding, "SET");
                                Color acc = ProfileManager.GetAccentColor(b.ColorIndex);
                                Texture2D glyph = LauncherSkinLoader.GetNativeActionGlyph(cfg.VisualStyle, kind, b.Binding, b.Label);
                                DrawTouchButton(sb, pixel, font, cfg.VisualStyle, b.ColorIndex, b.X, b.Y, r, lbl, null, st.IsCustomActive(i) || st.BtnSettingsActive, false, false, false, acc, uiOp, roundUi, glyph);
                            }
                            else if (kind == SpecialBindingKind.ShowKeyboard && (inInv || inText))
                            {
                                int r = ScaledRadius(uiBaseR * 0.88f, b.Scale);
                                string lbl = SafeLabel(b.Label, b.Binding, "KB");
                                Color acc = ProfileManager.GetAccentColor(b.ColorIndex);
                                Texture2D glyph = LauncherSkinLoader.GetNativeActionGlyph(cfg.VisualStyle, kind, b.Binding, b.Label);
                                DrawTouchButton(sb, pixel, font, cfg.VisualStyle, b.ColorIndex, b.X, b.Y, r, lbl, null, st.IsCustomActive(i) || st.BtnKeyboardActive, false, false, false, acc, uiOp, roundUi, glyph);
                            }
                        }
                    }

                    if (inInv && cfg.EnableInventoryHelpers)
                        DrawInventoryHelperBar(sb, pixel, font, cfg);
                }
                return true;
            }

            bool edit = InputRouter.LayoutEditMode;

            // 1b. Draw subtle alignment grid & live snap guides while in EDIT mode
            if (edit && cfg.EnableTouchBridge)
                DrawEditGridAndGuides(sb, pixel, cfg);

            // 2. Draw styled Quick Dock — or Faint Neon Glowing Controller when a physical wired/wireless controller is connected!
            if ((cfg.EnableTouchBridge || physicalGamepad) && cfg.ShowQuickDock && !(edit && InputRouter.RenameModalOpen))
                DrawQuickDock(sb, pixel, font, cfg, edit && InputRouter.SelectedEditTarget == 10, physicalGamepad);

            // Clean Screenshot Mode or Physical Controller Auto-Hide hides virtual touch controls cleanly
            if (!edit && (InputRouter.CleanScreenshotMode || (cfg.AutoHideTouchOnGamepad && physicalGamepad)))
                return true;

            // 3. Draw Editable Move Joystick + All Unified Touch Buttons
            if (!cfg.EnableTouchBridge)
                return true;

            bool showJoystick = edit || ProfileManager.ShouldShowJoystick(cfg, st.Mode, false);
            bool showButtons = edit || ProfileManager.ShouldShowCoreButtons(cfg, st.Mode, false) || ProfileManager.ShouldShowCustomButtons(cfg, st.Mode, false);
            bool round = cfg.UseCircularButtons;

            if ((showJoystick || showButtons) && cfg.VirtualButtonOpacity > 0.01f)
            {
                float fadeFactor = edit ? 1.0f : InputRouter.GetCurrentIdleFadeFactor(cfg);
                float opacity = edit ? Math.Max(0.90f, cfg.VirtualButtonOpacity) : (cfg.VirtualButtonOpacity * fadeFactor);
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
                        bool active = st.IsCustomActive(i);
                        bool latched = b.IsToggle && InputRouter.IsCustomToggleLatched(i);
                        bool selected = edit && InputRouter.SelectedEditTarget == (InputRouter.CustomTargetBase + i);
                        Color accent = ProfileManager.GetAccentColor(b.ColorIndex);

                        ProfileManager.TryParseBinding(b.Binding, out SpecialBindingKind kind, out _);
                        bool isAutoMine = !edit && kind == SpecialBindingKind.MouseLeft && st.AutoMineLatched;
                        if (isAutoMine) latched = true;

                        ResolveButtonVisual(cfg, b.Icon, b.Binding, b.Label, kind, out Item liveItem, out Texture2D glyph, out bool tintVectorIcon);
                        bool hasVisual = liveItem != null || glyph != null;
                        string sub = edit
                            ? ProfileManager.ShortLabelForBinding(b.Binding)
                            : (isAutoMine ? "AUTO" : ((hasVisual && cfg.ShowMiniLabelWithIcon) ? lbl : null));
                        int stackBadge = (!edit && cfg.ShowItemStackCounts && liveItem != null && liveItem.stack > 1
                            && (kind == SpecialBindingKind.MouseLeft || kind == SpecialBindingKind.QuickHeal || kind == SpecialBindingKind.QuickMana))
                            ? liveItem.stack
                            : 0;

                        DrawTouchButton(sb, pixel, font, cfg.VisualStyle, b.ColorIndex, b.X, b.Y, r, lbl, sub, active, latched, selected, edit, accent, opacity, round, glyph, liveItem, stackBadge, tintVectorIcon);
                    }
                }
            }

            // 3b. Draw Live Sensitivity & Style Mini-Panel (from Quick Dock -> SENS)
            if (!edit && InputRouter.SensPanelOpen)
                DrawSensMiniPanel(sb, pixel, font, cfg);

            // 3c. Draw Hold-and-Swipe Radial Wheel Overlay
            if (!edit && InputRouter.RadialOpen)
                DrawRadialWheel(sb, pixel, font, cfg);

            // 4. Draw Edit Studio Styled Toolbar & Modals
            if (edit)
            {
                if (!InputRouter.RenameModalOpen)
                    DrawEditToolbar(sb, pixel, font, cfg);

                if (InputRouter.KeyPickerOpen)
                    DrawKeyPickerModal(sb, pixel, font, cfg);
                else if (InputRouter.RadialEditorOpen)
                    DrawRadialEditorModal(sb, pixel, font, cfg);
                else if (InputRouter.RenameModalOpen)
                    DrawRenameBar(sb, pixel, font, cfg);
            }

            return true;
        }

        private static int ScaledRadius(float baseRadius, float scale)
        {
            return Math.Max(18, (int)(baseRadius * Math.Clamp(scale, 0.50f, 2.20f)));
        }

        private static void DrawEditToolbar(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, BridgeConfig cfg)
        {
            int sw = Main.screenWidth;
            int sh = Main.screenHeight;
            BridgeVisualStyle style = cfg.VisualStyle;
            Rectangle panel = EditStudioLayout.GetToolbarPanelRect().ToScreenRect(sw, sh);

            LauncherSkinLoader.DrawStyledPanel(sb, pixel, style, panel, new Color(9, 15, 29) * 0.94f, new Color(250, 204, 21) * 0.85f, 16);

            // Top-right 6 utility pills: STYLE | P1..P3 | SNAP | COPY | PASTE | RST
            Rectangle firstHdr = EditStudioLayout.GetHeaderPillRect(0).ToScreenRect(sw, sh);
            for (int h = 0; h < EditStudioLayout.HeaderPillCount; h++)
            {
                string hid = EditStudioLayout.HeaderPillIds[h];
                Rectangle hr = EditStudioLayout.GetHeaderPillRect(h).ToScreenRect(sw, sh);
                string hLabel = hid switch
                {
                    "STYLE" => LauncherSkinLoader.GetStyleShortName(style),
                    "SLOT" => LayoutShareCodec.GetSlotShortTag(cfg.ActiveLayoutSlot),
                    "SNAP" => cfg.SnapToGrid ? "SNAP" : "FREE",
                    _ => hid
                };
                Color hAcc = hid switch
                {
                    "STYLE" => LauncherSkinLoader.GetStylePrimaryAccent(style),
                    "SLOT" => new Color(56, 189, 248),
                    "SNAP" => cfg.SnapToGrid ? new Color(52, 211, 153) : new Color(148, 163, 184),
                    "COPY" => new Color(250, 204, 21),
                    "PASTE" => new Color(168, 85, 247),
                    _ => new Color(251, 146, 60)
                };
                bool hActive = (hid == "STYLE") || (hid == "SLOT") || (hid == "SNAP" && cfg.SnapToGrid);
                LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, hr, hLabel, hActive, hAcc, 0.92f, 0.64f);
            }

            string info = InputRouter.GetSelectedTargetSummary(cfg);
            float infoScale = 0.80f;
            Vector2 isz = font.MeasureString(info) * infoScale;
            float maxInfoW = Math.Max(80f, firstHdr.X - panel.X - 24f);
            if (isz.X > maxInfoW)
            {
                infoScale *= maxInfoW / Math.Max(1f, isz.X);
                isz = font.MeasureString(info) * infoScale;
            }
            Color hdrTextCol = style == BridgeVisualStyle.Calamity ? LauncherSkinLoader.CalamityHighlight
                : (style == BridgeVisualStyle.Fargo ? LauncherSkinLoader.FargoHighlight : new Color(253, 224, 71));
            Utils.DrawBorderStringFourWay(sb, font, info, panel.X + 16f, panel.Y + 12f, hdrTextCol, Color.Black, Vector2.Zero, infoScale);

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
                    "SHP" => cfg.UseCircularButtons ? "ROUND" : "SQRCLE",
                    "LBL" => cfg.ShowMiniLabelWithIcon ? "LBL:ON" : "LBL",
                    "OP" => $"OP {(int)(cfg.VirtualButtonOpacity * 100f)}%",
                    "KEY" => isStick
                        ? (cfg.JoystickOutputMode == 1 ? "ARROWS" : (cfg.JoystickOutputMode == 2 ? "TRIGS" : "WASD"))
                        : "KEY",
                    "MODE" => InputRouter.IsSelectedButtonRadial(cfg)
                        ? "SLICES"
                        : (isCustom && InputRouter.SelectedCustomIndex < cfg.CustomButtons.Count
                            ? (cfg.CustomButtons[InputRouter.SelectedCustomIndex].IsToggle ? "TOGGLE" : "HOLD")
                            : (isStick ? (cfg.FloatingJoystick ? "FLOAT" : "FIXED") : "MODE")),
                    "DEL" => isStick ? (cfg.EnableVirtualJoystick ? "HIDE" : "SHOW") : "DEL",
                    _ => id
                };

                bool enabled = id switch
                {
                    "ADD" or "SHP" or "LBL" or "OP" or "DONE" => true,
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
                    "SHP" or "LBL" => new Color(56, 189, 248),
                    "KEY" or "NAME" => new Color(250, 204, 21),
                    _ => new Color(160, 174, 192)
                };

                if (!enabled)
                    accent = new Color(71, 85, 105);

                bool highlight = (id == "KEY" && InputRouter.KeyPickerOpen)
                    || (id == "MODE" && InputRouter.RadialEditorOpen)
                    || (id == "NAME" && InputRouter.RenameModalOpen)
                    || (id == "SHP" && cfg.UseCircularButtons)
                    || (id == "LBL" && cfg.ShowMiniLabelWithIcon)
                    || id == "DONE";
                LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, r, label, highlight, accent, enabled ? 0.92f : 0.45f, 0.72f);
            }
        }

        private static void DrawSensMiniPanel(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, BridgeConfig cfg)
        {
            int sw = Main.screenWidth;
            int sh = Main.screenHeight;
            BridgeVisualStyle style = cfg.VisualStyle;
            NormRect panelN = EditStudioLayout.GetSensPanelRect(cfg.QuickDockX, cfg.QuickDockY);
            Rectangle panel = panelN.ToScreenRect(sw, sh);

            LauncherSkinLoader.DrawStyledPanel(sb, pixel, style, panel, new Color(8, 14, 28) * 0.94f, new Color(56, 189, 248) * 0.90f, 16);
            Color titleCol = LauncherSkinLoader.GetStylePrimaryAccent(style);
            Utils.DrawBorderStringFourWay(sb, font, "CAMERA & STYLE", panel.X + 16f, panel.Y + 12f, titleCol, Color.Black, Vector2.Zero, 0.80f);
            LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, EditStudioLayout.GetSensCloseRect(panelN).ToScreenRect(sw, sh), "X", false, new Color(248, 113, 113), 0.92f, 0.72f);

            string[] rowNames = new[] { "Look Speed", "Vertical Y", "Turn Cap", "Gyro Sens" };
            string[] rowVals = new[]
            {
                $"{cfg.TouchLookSensitivity:0.00}x",
                $"{cfg.VerticalSensitivityMultiplier:0.00}x",
                $"{cfg.MaxTurnPixelsPerFrame}px",
                $"{cfg.GyroSensitivity:0.00}x"
            };

            Color valCol = style == BridgeVisualStyle.Calamity ? LauncherSkinLoader.CalamityHighlight
                : (style == BridgeVisualStyle.Fargo ? LauncherSkinLoader.FargoAccent : new Color(110, 231, 183));

            for (int r = 0; r < 4; r++)
            {
                Rectangle minusR = EditStudioLayout.GetSensRowMinusRect(panelN, r).ToScreenRect(sw, sh);
                Rectangle plusR = EditStudioLayout.GetSensRowPlusRect(panelN, r).ToScreenRect(sw, sh);

                float rowCy = minusR.Y + minusR.Height * 0.5f;
                Vector2 nsz = font.MeasureString(rowNames[r]) * 0.74f;
                Utils.DrawBorderStringFourWay(sb, font, rowNames[r], panel.X + 16f, rowCy - nsz.Y * 0.5f + 2f, Color.White, Color.Black, Vector2.Zero, 0.74f);

                LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, minusR, "-", false, new Color(56, 189, 248), 0.92f, 0.90f);

                float midX = (minusR.Right + plusR.X) * 0.5f;
                Vector2 vsz = font.MeasureString(rowVals[r]) * 0.76f;
                Utils.DrawBorderStringFourWay(sb, font, rowVals[r], midX - vsz.X * 0.5f, rowCy - vsz.Y * 0.5f + 2f, valCol, Color.Black, Vector2.Zero, 0.76f);

                LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, plusR, "+", false, new Color(52, 211, 153), 0.92f, 0.90f);
            }

            LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, EditStudioLayout.GetSensToggleRect(panelN, 0).ToScreenRect(sw, sh),
                cfg.EnableLookAcceleration ? "ACCEL" : "NO ACC", cfg.EnableLookAcceleration, new Color(52, 211, 153), 0.92f, 0.66f, showStatusDot: true);

            LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, EditStudioLayout.GetSensToggleRect(panelN, 1).ToScreenRect(sw, sh),
                cfg.InvertY ? "INV-Y" : "NORM-Y", cfg.InvertY, new Color(250, 204, 21), 0.92f, 0.66f, showStatusDot: true);

            LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, EditStudioLayout.GetSensToggleRect(panelN, 2).ToScreenRect(sw, sh),
                cfg.EnableGyroLook ? "GYRO" : "GYRO", cfg.EnableGyroLook, new Color(56, 189, 248), 0.92f, 0.66f, showStatusDot: true);

            LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, EditStudioLayout.GetSensLmbGestureRect(panelN, 0).ToScreenRect(sw, sh),
                cfg.EnableLmbAutoMineLock ? "AUTO-ATK" : "NO AUTO", cfg.EnableLmbAutoMineLock, new Color(250, 204, 21), 0.92f, 0.64f, showStatusDot: true);

            LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, EditStudioLayout.GetSensLmbGestureRect(panelN, 1).ToScreenRect(sw, sh),
                cfg.EnableLmbSwipeHotbar ? "SWP-ITEM" : "NO SWP", cfg.EnableLmbSwipeHotbar, new Color(56, 189, 248), 0.92f, 0.64f, showStatusDot: true);

            LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, EditStudioLayout.GetSensStyleRect(panelN).ToScreenRect(sw, sh),
                $"STYLE: {LauncherSkinLoader.GetStyleDisplayName(style)}", true, titleCol, 0.94f, 0.70f, showStatusDot: true);
        }

        private static void DrawRadialWheel(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, BridgeConfig cfg)
        {
            if (cfg?.RadialSlices == null || cfg.RadialSlices.Count == 0)
                return;

            int sw = Main.screenWidth;
            int sh = Main.screenHeight;
            BridgeVisualStyle style = cfg.VisualStyle;
            int cx = (int)(InputRouter.RadialOriginNormX * sw);
            int cy = (int)(InputRouter.RadialOriginNormY * sh);
            int outerR = Math.Max(110, (int)(sh * 0.195f));
            int hubR = Math.Max(36, (int)(outerR * 0.34f));
            int itemR = Math.Max(26, (int)(outerR * 0.25f));
            float orbitR = outerR * 0.68f;

            // Outer wheel ring backdrop (native Fargo / Calamity / SVG Dial if active, otherwise Glass)
            Texture2D dialTex = LauncherSkinLoader.GetRadialDialTexture(style);
            if (dialTex != null)
                sb.Draw(dialTex, new Rectangle(cx - outerR, cy - outerR, outerR * 2, outerR * 2), Color.White * 0.90f);
            else
                OverlayTheme.DrawButtonShell(sb, pixel, cx, cy, outerR, true, false, false, false, false, new Color(56, 189, 248), 0.84f);

            int count = Math.Clamp(cfg.RadialSlices.Count, 1, 8);
            float sector = (2f * MathF.PI) / count;
            int hovered = InputRouter.RadialHoveredIndex;

            for (int i = 0; i < count; i++)
            {
                RadialSlice slice = cfg.RadialSlices[i];
                if (slice == null) continue;

                float ang = -MathF.PI * 0.5f + i * sector;
                int sx = cx + (int)(MathF.Cos(ang) * orbitR);
                int sy = cy + (int)(MathF.Sin(ang) * orbitR);
                bool isHov = i == hovered;
                Color acc = ProfileManager.GetAccentColor(slice.ColorIndex);

                int rDraw = isHov ? (int)(itemR * 1.16f) : itemR;
                Texture2D slicePlate = LauncherSkinLoader.GetButtonBaseTexture(style, isHov, slice.ColorIndex);
                if (slicePlate != null)
                    sb.Draw(slicePlate, new Rectangle(sx - rDraw, sy - rDraw, rDraw * 2, rDraw * 2), Color.White * (isHov ? 0.98f : 0.88f));
                else
                    OverlayTheme.DrawButtonShell(sb, pixel, sx, sy, rDraw, true, isHov, false, isHov, false, acc, isHov ? 0.96f : 0.82f);

                ProfileManager.TryParseBinding(slice.Binding, out SpecialBindingKind kind, out _);
                ResolveButtonVisual(cfg, slice.Icon, slice.Binding, slice.Label, kind, out Item sliceItem, out Texture2D glyph, out bool sliceTint);
                string lbl = SafeLabel(slice.Label, slice.Binding, $"S{i + 1}");

                if (sliceItem != null && TryDrawDynamicItemSprite(sb, sliceItem, sx, sy - (int)(rDraw * 0.14f), rDraw * 1.10f, isHov ? 1f : 0.92f))
                {
                    float subScale = Math.Clamp(rDraw / 64f, 0.48f, 0.72f);
                    Vector2 ssz = font.MeasureString(lbl) * subScale;
                    Utils.DrawBorderStringFourWay(sb, font, lbl, sx - ssz.X * 0.5f, sy + rDraw - ssz.Y - 4f, Color.White, Color.Black, Vector2.Zero, subScale);
                }
                else if (glyph != null)
                {
                    float maxIcon = rDraw * 1.10f;
                    float aspect = glyph.Width / (float)Math.Max(1, glyph.Height);
                    int iw = aspect >= 1f ? (int)maxIcon : (int)(maxIcon * aspect);
                    int ih = aspect >= 1f ? (int)(maxIcon / aspect) : (int)maxIcon;
                    int iy = sy - ih / 2 - (int)(rDraw * 0.14f);
                    if (sliceTint)
                        sb.Draw(glyph, new Rectangle(sx - iw / 2 + 1, iy + 1, iw, ih), Color.Black * 0.60f);
                    Color sliceCol = sliceTint ? (isHov ? Color.White : Color.Lerp(acc, Color.White, 0.35f)) : Color.White;
                    sb.Draw(glyph, new Rectangle(sx - iw / 2, iy, iw, ih), sliceCol * (isHov ? 1f : 0.92f));

                    float subScale = Math.Clamp(rDraw / 64f, 0.48f, 0.72f);
                    Vector2 ssz = font.MeasureString(lbl) * subScale;
                    Utils.DrawBorderStringFourWay(sb, font, lbl, sx - ssz.X * 0.5f, sy + rDraw - ssz.Y - 4f, Color.White, Color.Black, Vector2.Zero, subScale);
                }
                else
                {
                    float tScale = Math.Clamp(rDraw / 44f, 0.56f, 0.92f);
                    Vector2 tsz = font.MeasureString(lbl) * tScale;
                    Color txtCol = isHov ? Color.White : (style == BridgeVisualStyle.Calamity ? LauncherSkinLoader.CalamityHighlight : (style == BridgeVisualStyle.Fargo ? LauncherSkinLoader.FargoHighlight : acc));
                    Utils.DrawBorderStringFourWay(sb, font, lbl, sx - tsz.X * 0.5f, sy - tsz.Y * 0.5f + 2f, txtCol, Color.Black, Vector2.Zero, tScale);
                }
            }

            // Center hub showing hovered slice or CANCEL
            string hubText = (hovered >= 0 && hovered < count && cfg.RadialSlices[hovered] != null)
                ? SafeLabel(cfg.RadialSlices[hovered].Label, cfg.RadialSlices[hovered].Binding, "GO")
                : "CANCEL";
            Color hubAcc = hovered >= 0 ? new Color(52, 211, 153) : new Color(148, 163, 184);
            Texture2D hubTex = LauncherSkinLoader.GetRadialHubTexture(style);
            if (hubTex != null)
                sb.Draw(hubTex, new Rectangle(cx - hubR, cy - hubR, hubR * 2, hubR * 2), (hovered >= 0 ? Color.White : Color.White * 0.88f));
            else
                OverlayTheme.DrawButtonShell(sb, pixel, cx, cy, hubR, true, hovered >= 0, false, false, false, hubAcc, 0.92f);

            float hScale = Math.Clamp(hubR / 62f, 0.54f, 0.84f);
            Vector2 hsz = font.MeasureString(hubText) * hScale;
            Utils.DrawBorderStringFourWay(sb, font, hubText, cx - hsz.X * 0.5f, cy - hsz.Y * 0.5f + 2f, hovered >= 0 ? Color.White : hubAcc, Color.Black, Vector2.Zero, hScale);
        }

        private static void DrawKeyPickerModal(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, BridgeConfig cfg)
        {
            int sw = Main.screenWidth;
            int sh = Main.screenHeight;
            BridgeVisualStyle style = cfg.VisualStyle;
            Rectangle panel = EditStudioLayout.GetKeyPickerPanelRect().ToScreenRect(sw, sh);
            LauncherSkinLoader.DrawStyledPanel(sb, pixel, style, panel, new Color(8, 13, 26) * 0.96f, new Color(56, 189, 248) * 0.90f, 16);

            string currentBind = "";
            if (InputRouter.EditingRadialSlice && cfg.RadialSlices != null && InputRouter.SelectedRadialSlice >= 0 && InputRouter.SelectedRadialSlice < cfg.RadialSlices.Count)
                currentBind = cfg.RadialSlices[InputRouter.SelectedRadialSlice].Binding;
            else if (InputRouter.SelectedCustomIndex >= 0 && cfg.CustomButtons != null && InputRouter.SelectedCustomIndex < cfg.CustomButtons.Count)
                currentBind = cfg.CustomButtons[InputRouter.SelectedCustomIndex].Binding;

            IReadOnlyList<string> modBinds = ProfileManager.GetRegisteredModKeybinds();
            string title = InputRouter.KeyPickerModsTab
                ? $"MOD KEYBINDS ({modBinds.Count} found)  |  Pg {InputRouter.ModKeybindPage + 1}"
                : $"PICK KEY / ACTION  (Now: {ProfileManager.ShortLabelForBinding(currentBind)})";
            Utils.DrawBorderStringFourWay(sb, font, title, panel.X + 18f, panel.Y + 13f, LauncherSkinLoader.GetStylePrimaryAccent(style), Color.Black, Vector2.Zero, 0.78f);

            LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, EditStudioLayout.GetKeyPickerKeysTabRect().ToScreenRect(sw, sh), "KEYS", !InputRouter.KeyPickerModsTab, new Color(56, 189, 248), 0.92f, 0.66f);
            LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, EditStudioLayout.GetKeyPickerModsTabRect().ToScreenRect(sw, sh), $"MODS ({modBinds.Count})", InputRouter.KeyPickerModsTab, new Color(168, 85, 247), 0.92f, 0.64f);
            if (InputRouter.KeyPickerModsTab)
            {
                LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, EditStudioLayout.GetKeyPickerPrevPageRect().ToScreenRect(sw, sh), "<", false, new Color(250, 204, 21), 0.92f, 0.72f);
                LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, EditStudioLayout.GetKeyPickerNextPageRect().ToScreenRect(sw, sh), ">", false, new Color(250, 204, 21), 0.92f, 0.72f);
            }
            LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, EditStudioLayout.GetKeyPickerCloseRect().ToScreenRect(sw, sh), "CLOSE", false, new Color(248, 113, 113), 0.92f, 0.66f);

            if (InputRouter.KeyPickerModsTab)
            {
                if (modBinds.Count == 0)
                {
                    Utils.DrawBorderStringFourWay(sb, font, "No other mod keybinds detected in this world.", panel.X + 26f, panel.Y + 90f, new Color(148, 163, 184), Color.Black, Vector2.Zero, 0.85f);
                    return;
                }

                int start = InputRouter.ModKeybindPage * EditStudioLayout.ModPickerPageSize;
                for (int i = 0; i < EditStudioLayout.ModPickerPageSize; i++)
                {
                    int idx = start + i;
                    if (idx >= modBinds.Count)
                        break;

                    string full = modBinds[idx];
                    int slash = full.IndexOf('/');
                    string modShort = slash > 0 ? full.Substring(0, Math.Min(slash, 9)) : "Mod";
                    string disp = ProfileManager.GetModKeybindDisplayName(full);
                    string cellText = $"{modShort}: {disp}";
                    bool isCur = full.Equals(currentBind, StringComparison.OrdinalIgnoreCase);

                    Rectangle cell = EditStudioLayout.GetModPickerCellRect(i).ToScreenRect(sw, sh);
                    LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, cell, cellText, isCur, new Color(168, 85, 247), 0.90f, 0.62f);
                }
                return;
            }

            string[] choices = ProfileManager.KeyPickerChoices;
            for (int i = 0; i < choices.Length; i++)
            {
                Rectangle cell = EditStudioLayout.GetKeyPickerCellRect(i).ToScreenRect(sw, sh);
                string choice = choices[i];
                bool isCur = choice.Equals(currentBind, StringComparison.OrdinalIgnoreCase);
                string shortLbl = ProfileManager.ShortLabelForBinding(choice);
                Color acc = i >= 43 ? new Color(52, 211, 153) : new Color(56, 189, 248);
                LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, cell, shortLbl, isCur, acc, 0.88f, 0.68f);
            }
        }

        private static void DrawRadialEditorModal(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, BridgeConfig cfg)
        {
            int sw = Main.screenWidth;
            int sh = Main.screenHeight;
            BridgeVisualStyle style = cfg.VisualStyle;
            Rectangle panel = EditStudioLayout.GetRadialEditorPanelRect().ToScreenRect(sw, sh);
            LauncherSkinLoader.DrawStyledPanel(sb, pixel, style, panel, new Color(8, 13, 26) * 0.96f, new Color(250, 204, 21) * 0.90f, 16);

            int count = cfg.RadialSlices?.Count ?? 0;
            Utils.DrawBorderStringFourWay(sb, font, $"RADIAL WHEEL SLICES ({count}/8) — Tap a slice to edit", panel.X + 18f, panel.Y + 13f, LauncherSkinLoader.GetStylePrimaryAccent(style), Color.Black, Vector2.Zero, 0.80f);
            LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, EditStudioLayout.GetRadialEditorCloseRect().ToScreenRect(sw, sh), "DONE", true, new Color(56, 189, 248), 0.92f, 0.66f);

            for (int i = 0; i < count && i < 8; i++)
            {
                RadialSlice s = cfg.RadialSlices[i];
                if (s == null) continue;
                bool sel = i == InputRouter.SelectedRadialSlice;
                Color acc = ProfileManager.GetAccentColor(s.ColorIndex);
                string text = $"#{i + 1}  {SafeLabel(s.Label, s.Binding, "ACT")}  ->  {ProfileManager.ShortLabelForBinding(s.Binding)}";
                Rectangle cell = EditStudioLayout.GetRadialEditorSliceRect(i).ToScreenRect(sw, sh);
                LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, cell, text, sel, acc, 0.92f, 0.72f, showStatusDot: true);
            }

            string[] acts = new[] { "+ ADD", "KEY / MOD", "RENAME", "COLOR", "DELETE" };
            Color[] accs = new[] { new Color(52, 211, 153), new Color(250, 204, 21), new Color(56, 189, 248), new Color(168, 85, 247), new Color(248, 113, 113) };
            for (int a = 0; a < 5; a++)
            {
                Rectangle r = EditStudioLayout.GetRadialEditorActionRect(a).ToScreenRect(sw, sh);
                LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, r, acts[a], a == 0, accs[a], 0.92f, 0.70f);
            }
        }

        private static void DrawRenameBar(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, BridgeConfig cfg)
        {
            int sw = Main.screenWidth;
            int sh = Main.screenHeight;
            BridgeVisualStyle style = cfg.VisualStyle;
            Rectangle panel = EditStudioLayout.GetRenamePanelRect().ToScreenRect(sw, sh);
            LauncherSkinLoader.DrawStyledPanel(sb, pixel, style, panel, new Color(8, 13, 26) * 0.96f, new Color(56, 189, 248) * 0.92f, 16);

            string header = string.IsNullOrEmpty(InputRouter.RenameNotice)
                ? "RENAME BUTTON — Type on Android Keyboard & press Enter (Max 8 chars)"
                : InputRouter.RenameNotice;
            Color hdrCol = string.IsNullOrEmpty(InputRouter.RenameNotice) ? LauncherSkinLoader.GetStylePrimaryAccent(style) : new Color(250, 204, 21);
            Utils.DrawBorderStringFourWay(sb, font, header, panel.X + 18f, panel.Y + 10f, hdrCol, Color.Black, Vector2.Zero, 0.74f);

            // Live input field (tap anytime to re-open Android keyboard)
            Rectangle previewRect = EditStudioLayout.GetRenamePreviewRect().ToScreenRect(sw, sh);
            LauncherSkinLoader.DrawStyledPanel(sb, pixel, style, previewRect, new Color(15, 24, 44) * 0.96f, new Color(56, 189, 248), 12);

            string draftText = InputRouter.RenameDraft + "_";
            float pScale = Math.Clamp(previewRect.Height / 44f, 0.85f, 1.35f);
            Utils.DrawBorderStringFourWay(sb, font, draftText, previewRect.X + 16f, previewRect.Y + (previewRect.Height - font.LineSpacing * pScale) * 0.5f + 2f, Color.White, Color.Black, Vector2.Zero, pScale);

            // Clean 3-button action row: CANCEL | CLEAR | SAVE
            LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, EditStudioLayout.GetRenameCancelRect().ToScreenRect(sw, sh), "CANCEL", false, new Color(248, 113, 113), 0.94f, 0.74f);
            LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, EditStudioLayout.GetRenameClearRect().ToScreenRect(sw, sh), "CLEAR", false, new Color(148, 163, 184), 0.94f, 0.74f);
            LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, EditStudioLayout.GetRenameOkRect().ToScreenRect(sw, sh), "SAVE", true, new Color(52, 211, 153), 0.96f, 0.76f);
        }

        private static void DrawVirtualJoystick(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, BridgeConfig cfg, VirtualKbmState st, float opacity, bool selected)
        {
            float originNormX = (st.JoystickActive && !InputRouter.LayoutEditMode) ? st.JoystickOriginNormX : cfg.JoystickX;
            float originNormY = (st.JoystickActive && !InputRouter.LayoutEditMode) ? st.JoystickOriginNormY : cfg.JoystickY;

            int cx = (int)(originNormX * Main.screenWidth);
            int cy = (int)(originNormY * Main.screenHeight);
            int radiusPx = Math.Max(42, (int)(Main.screenHeight * cfg.JoystickRadiusScale));
            int knobRadiusPx = Math.Max(20, (int)(radiusPx * 0.40f));

            bool hiddenStick = !cfg.EnableVirtualJoystick;
            float effOpacity = hiddenStick ? 0.34f : opacity;
            Color stickColor = ProfileManager.GetAccentColor(cfg.JoystickColorIndex);

            float maxTravel = radiusPx - knobRadiusPx * 0.52f;
            int kx = cx + (st.JoystickActive && !InputRouter.LayoutEditMode ? (int)(st.JoystickKnobX * maxTravel) : 0);
            int ky = cy + (st.JoystickActive && !InputRouter.LayoutEditMode ? (int)(st.JoystickKnobY * maxTravel) : 0);

            Texture2D nativeStickBase = LauncherSkinLoader.GetJoystickBaseTexture(cfg.VisualStyle);
            Texture2D nativeStickKnob = LauncherSkinLoader.GetJoystickKnobTexture(cfg.VisualStyle);
            if (nativeStickBase != null && nativeStickKnob != null)
            {
                Color baseTint = (selected ? Color.White : (InputRouter.LayoutEditMode && hiddenStick ? new Color(248, 113, 113) : Color.White)) * Math.Min(1f, effOpacity + 0.12f);
                sb.Draw(nativeStickBase, new Rectangle(cx - radiusPx, cy - radiusPx, radiusPx * 2, radiusPx * 2), baseTint);
                if (selected)
                    OverlayTheme.DrawGlassPanel(sb, pixel, new Rectangle(cx - radiusPx - 4, cy - radiusPx - 4, radiusPx * 2 + 8, radiusPx * 2 + 8), Color.Transparent, new Color(56, 189, 248), radiusPx);

                Color knobTint = (st.JoystickActive ? Color.White : Color.White * 0.92f) * Math.Min(1f, effOpacity + 0.18f);
                sb.Draw(nativeStickKnob, new Rectangle(kx - knobRadiusPx, ky - knobRadiusPx, knobRadiusPx * 2, knobRadiusPx * 2), knobTint);
            }
            else
            {
                OverlayTheme.DrawJoystickShell(sb, pixel, cx, cy, radiusPx, kx, ky, knobRadiusPx, st.JoystickActive, selected, InputRouter.LayoutEditMode, hiddenStick, stickColor, opacity);
            }

            float hintScale = Math.Clamp(radiusPx / 155f, 0.56f, 0.84f);
            float hintOff = radiusPx * 0.70f;
            bool useWasdLabels = cfg.JoystickOutputMode == 0;
            Color dirAccent = cfg.VisualStyle == BridgeVisualStyle.Calamity ? LauncherSkinLoader.CalamityHighlight
                : (cfg.VisualStyle == BridgeVisualStyle.Fargo ? LauncherSkinLoader.FargoAccent : stickColor);
            DrawDirLabel(sb, font, useWasdLabels ? "W" : "^", cx, cy - hintOff, st.KeyW, dirAccent, hintScale, effOpacity);
            DrawDirLabel(sb, font, useWasdLabels ? "S" : "v", cx, cy + hintOff, st.KeyS, dirAccent, hintScale, effOpacity);
            DrawDirLabel(sb, font, useWasdLabels ? "A" : "<", cx - hintOff, cy, st.KeyA, dirAccent, hintScale, effOpacity);
            DrawDirLabel(sb, font, useWasdLabels ? "D" : ">", cx + hintOff, cy, st.KeyD, dirAccent, hintScale, effOpacity);

            if (hiddenStick && InputRouter.LayoutEditMode)
                DrawDirLabel(sb, font, "HIDDEN", cx, cy, false, new Color(248, 113, 113), 0.74f, 0.95f);
        }

        private static void DrawDirLabel(SpriteBatch sb, DynamicSpriteFont font, string text, float cx, float cy, bool active, Color accent, float scale, float opacity)
        {
            Vector2 sz = font.MeasureString(text) * scale;
            Color col = active ? Color.White : Color.Lerp(new Color(148, 163, 184), accent, 0.45f) * Math.Min(1f, opacity + 0.14f);
            Utils.DrawBorderStringFourWay(sb, font, text, cx - sz.X * 0.5f, cy - sz.Y * 0.5f + 1f, col, Color.Black * 0.82f, Vector2.Zero, scale);
        }

        private static string SafeLabel(string label, string binding, string fallback)
        {
            string cleaned = InputRouter.StripUnrenderableChars(label, 8).Trim();
            if (!string.IsNullOrEmpty(cleaned))
                return cleaned;
            string s = !string.IsNullOrWhiteSpace(binding) ? ProfileManager.ShortLabelForBinding(binding) : fallback;
            return s.Length > 8 ? s.Substring(0, 8) : s;
        }

        private static void DrawEditGridAndGuides(SpriteBatch sb, Texture2D pixel, BridgeConfig cfg)
        {
            int sw = Main.screenWidth;
            int sh = Main.screenHeight;

            if (cfg.SnapToGrid)
            {
                Color gridCol = LauncherSkinLoader.GetStylePrimaryAccent(cfg.VisualStyle) * 0.11f;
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
                Color guideCol = LauncherSkinLoader.GetStylePrimaryAccent(cfg.VisualStyle) * 0.90f;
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

        private static void DrawQuickDock(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, BridgeConfig cfg, bool selected, bool physicalGamepad)
        {
            BridgeVisualStyle style = cfg.VisualStyle;
            int cx = (int)(cfg.QuickDockX * Main.screenWidth);
            int topY = (int)(cfg.QuickDockY * Main.screenHeight);
            int pillW = Math.Max(82, (int)(Main.screenWidth * 0.056f));
            int pillH = Math.Max(36, (int)(Main.screenHeight * 0.038f));

            var pillRect = new Rectangle(cx - pillW / 2, topY, pillW, pillH);
            bool activeDock = InputRouter.QuickDockExpanded || InputRouter.LayoutEditMode;
            Color dockAccent = InputRouter.LayoutEditMode ? new Color(250, 204, 21) : LauncherSkinLoader.GetStylePrimaryAccent(style);

            if (cfg.ShowNeonGamepadIndicator && physicalGamepad && !InputRouter.LayoutEditMode)
            {
                Color neonColor = style switch
                {
                    BridgeVisualStyle.Fargo => new Color(75, 255, 224),
                    BridgeVisualStyle.Calamity => new Color(255, 198, 108),
                    _ => new Color(56, 232, 255)
                };
                OverlayTheme.DrawNeonGamepadBadge(sb, pixel, pillRect, InputRouter.QuickDockExpanded, neonColor);
            }
            else
            {
                float kbmOp = (InputRouter.CleanScreenshotMode && !InputRouter.QuickDockExpanded) ? 0.30f : 0.86f;
                LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, pillRect, InputRouter.CleanScreenshotMode ? "CLN" : "KBM", activeDock, dockAccent, kbmOp, 0.74f, showStatusDot: !InputRouter.CleanScreenshotMode);
            }

            if (selected)
            {
                var halo = new Rectangle(pillRect.X - 4, pillRect.Y - 4, pillRect.Width + 8, pillRect.Height + 8);
                OverlayTheme.DrawGlassPanel(sb, pixel, halo, Color.Transparent, new Color(56, 189, 248), pillH / 2 + 2);
            }

            if (!InputRouter.QuickDockExpanded)
                return;

            int subW = Math.Max(74, (int)(Main.screenWidth * 0.054f));
            int subH = Math.Max(36, (int)(Main.screenHeight * 0.038f));
            float rowNormY = cfg.QuickDockY > 0.78f ? (cfg.QuickDockY - 0.052f) : (cfg.QuickDockY + 0.072f);
            int rowY = (int)(rowNormY * Main.screenHeight) - subH / 2;
            float baseCx = Math.Clamp(cfg.QuickDockX, 0.19f, 0.81f);
            const float step = 0.060f;
            float x0 = baseCx - step * 2.5f;

            int x1 = (int)((x0 + step * 0f) * Main.screenWidth) - subW / 2;
            int x2 = (int)((x0 + step * 1f) * Main.screenWidth) - subW / 2;
            int x3 = (int)((x0 + step * 2f) * Main.screenWidth) - subW / 2;
            int x4 = (int)((x0 + step * 3f) * Main.screenWidth) - subW / 2;
            int x5 = (int)((x0 + step * 4f) * Main.screenWidth) - subW / 2;
            int x6 = (int)((x0 + step * 5f) * Main.screenWidth) - subW / 2;

            // Subtle styled dock tray framing the 6 expanded sub-pills
            var trayRect = new Rectangle(x1 - 7, rowY - 5, (x6 + subW) - x1 + 14, subH + 10);
            LauncherSkinLoader.DrawStyledPanel(sb, pixel, style, trayRect, new Color(7, 12, 24) * 0.78f, dockAccent * 0.55f, 12);

            LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, new Rectangle(x1, rowY, subW, subH), "EDIT", InputRouter.LayoutEditMode, new Color(250, 204, 21), 0.90f, 0.72f, showStatusDot: true);
            LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, new Rectangle(x2, rowY, subW, subH), "SENS", InputRouter.SensPanelOpen, new Color(168, 85, 247), 0.90f, 0.72f, showStatusDot: true);
            LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, new Rectangle(x3, rowY, subW, subH), "HUD", LiveInputHud.Visible, new Color(56, 189, 248), 0.90f, 0.72f, showStatusDot: true);
            LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, new Rectangle(x4, rowY, subW, subH), "LOCK", VirtualKbmEmitter.IsLockLatched, new Color(251, 146, 60), 0.90f, 0.72f, showStatusDot: true);
            LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, new Rectangle(x5, rowY, subW, subH), "HIDE", cfg.AutoHideLauncherOverlay || cfg.LockPcHudOnTouch, new Color(16, 185, 129), 0.90f, 0.72f, showStatusDot: true);
            LauncherSkinLoader.DrawStyledPill(sb, pixel, font, style, new Rectangle(x6, rowY, subW, subH), "CLN", InputRouter.CleanScreenshotMode, new Color(244, 114, 182), 0.90f, 0.72f, showStatusDot: true);
        }

        private static void DrawTouchButton(
            SpriteBatch sb,
            Texture2D pixel,
            DynamicSpriteFont font,
            BridgeVisualStyle style,
            int colorIndex,
            float normX,
            float normY,
            int radiusPx,
            string label,
            string subCaption,
            bool active,
            bool latchedToggle,
            bool selected,
            bool editMode,
            Color accent,
            float opacity,
            bool circular,
            Texture2D nativeGlyph,
            Item dynamicItem = null,
            int stackCount = 0,
            bool tintVectorIcon = false)
        {
            int cx = (int)(normX * Main.screenWidth);
            int cy = (int)(normY * Main.screenHeight);
            int effR = (active && !editMode) ? Math.Max(16, (int)(radiusPx * 0.93f)) : radiusPx;
            int size = effR * 2;

            Texture2D nativePlate = LauncherSkinLoader.GetButtonBaseTexture(style, active || latchedToggle, colorIndex);
            if (nativePlate != null)
            {
                var plateRect = new Rectangle(cx - effR, cy - effR, size, size);
                Color plateTint = Color.White * Math.Min(1f, opacity + (active || latchedToggle ? 0.22f : 0.10f));
                sb.Draw(nativePlate, plateRect, plateTint);

                bool ornateSquare = style == BridgeVisualStyle.Fargo || style == BridgeVisualStyle.Calamity;
                if (selected)
                {
                    var halo = new Rectangle(plateRect.X - 4, plateRect.Y - 4, plateRect.Width + 8, plateRect.Height + 8);
                    OverlayTheme.DrawGlassPanel(sb, pixel, halo, Color.Transparent, new Color(56, 189, 248), ornateSquare ? 12 : effR);
                }
                else if (editMode)
                {
                    var outline = new Rectangle(plateRect.X - 2, plateRect.Y - 2, plateRect.Width + 4, plateRect.Height + 4);
                    OverlayTheme.DrawGlassPanel(sb, pixel, outline, Color.Transparent, new Color(250, 204, 21) * 0.72f, ornateSquare ? 12 : effR);
                }
            }
            else if (style == BridgeVisualStyle.DefaultSvg || style == BridgeVisualStyle.ClassicPe)
            {
                Color discCol = style == BridgeVisualStyle.ClassicPe
                    ? (active || latchedToggle ? LauncherSkinLoader.PeHighlight : LauncherSkinLoader.PeTrim)
                    : (active || latchedToggle ? LauncherSkinLoader.SvgHighlight : LauncherSkinLoader.SvgBorder);
                OverlayTheme.DrawButtonShell(sb, pixel, cx, cy, radiusPx, true, active, latchedToggle, selected, editMode, discCol, opacity);
            }
            else
            {
                OverlayTheme.DrawButtonShell(sb, pixel, cx, cy, radiusPx, circular, active, latchedToggle, selected, editMode, accent, opacity);
            }

            float maxItemOrGlyph = size * (string.IsNullOrEmpty(subCaption) ? 0.60f : 0.46f);
            int iconYOff = string.IsNullOrEmpty(subCaption) ? 0 : -(int)(effR * 0.16f);
            float itemAlpha = Math.Min(1f, opacity + (active ? 0.28f : 0.20f));

            if (dynamicItem != null && TryDrawDynamicItemSprite(sb, dynamicItem, cx, cy + iconYOff, maxItemOrGlyph, itemAlpha))
            {
                // Drawn live held/action item sprite centered inside the button
            }
            else if (nativeGlyph != null)
            {
                float maxIcon = size * (string.IsNullOrEmpty(subCaption) ? (tintVectorIcon ? 0.56f : 0.64f) : 0.48f);
                float iconAspect = nativeGlyph.Width / (float)Math.Max(1, nativeGlyph.Height);
                int iw = iconAspect >= 1f ? (int)maxIcon : (int)(maxIcon * iconAspect);
                int ih = iconAspect >= 1f ? (int)(maxIcon / iconAspect) : (int)maxIcon;
                int ix = cx - iw / 2;
                int iy = cy - ih / 2 + iconYOff;

                if (tintVectorIcon)
                {
                    sb.Draw(nativeGlyph, new Rectangle(ix + 2, iy + 2, iw, ih), Color.Black * (0.58f * Math.Min(1f, opacity + 0.16f)));
                    Color vecTint = active
                        ? Color.White
                        : (style == BridgeVisualStyle.Calamity ? LauncherSkinLoader.CalamityHighlight
                            : (style == BridgeVisualStyle.Fargo ? LauncherSkinLoader.FargoHighlight
                                : Color.Lerp(accent, Color.White, 0.35f)));
                    sb.Draw(nativeGlyph, new Rectangle(ix, iy, iw, ih), vecTint * Math.Min(1f, opacity + (active ? 0.25f : 0.18f)));
                }
                else
                {
                    Color gTint = Color.White * Math.Min(1f, opacity + (active ? 0.25f : 0.16f));
                    sb.Draw(nativeGlyph, new Rectangle(ix, iy, iw, ih), gTint);
                }
            }
            else
            {
                float textScale = Math.Clamp(effR / 50f, 0.58f, 1.24f);
                Vector2 tsz = font.MeasureString(label) * textScale;
                float maxTextW = Math.Max(16f, size - 14f);
                if (tsz.X > maxTextW)
                {
                    textScale *= maxTextW / tsz.X;
                    tsz = font.MeasureString(label) * textScale;
                }

                float labelOffsetY = string.IsNullOrEmpty(subCaption) ? 2f : -tsz.Y * 0.18f;
                Color textCol = active
                    ? Color.White
                    : (style == BridgeVisualStyle.Calamity ? LauncherSkinLoader.CalamityHighlight
                        : (style == BridgeVisualStyle.Fargo ? LauncherSkinLoader.FargoHighlight
                            : (style == BridgeVisualStyle.DefaultSvg ? Color.White : Color.Lerp(accent, Color.White, 0.28f))));

                Utils.DrawBorderStringFourWay(
                    sb,
                    font,
                    label,
                    cx - tsz.X * 0.5f,
                    cy - tsz.Y * 0.5f + labelOffsetY,
                    textCol,
                    Color.Black * 0.88f,
                    Vector2.Zero,
                    textScale);
            }

            if (stackCount > 1)
            {
                string stText = stackCount > 999 ? "999+" : stackCount.ToString();
                float stScale = Math.Clamp(effR / 78f, 0.52f, 0.82f);
                Vector2 stSz = font.MeasureString(stText) * stScale;
                Utils.DrawBorderStringFourWay(
                    sb,
                    font,
                    stText,
                    cx + effR - stSz.X - 7f,
                    cy + effR - stSz.Y - 5f,
                    Color.White * Math.Min(1f, opacity + 0.25f),
                    Color.Black * 0.92f,
                    Vector2.Zero,
                    stScale);
            }

            if (!string.IsNullOrEmpty(subCaption))
            {
                float subScale = Math.Clamp(effR / 92f, 0.44f, 0.72f);
                Vector2 ssz = font.MeasureString(subCaption) * subScale;
                Color subCol = subCaption == "AUTO" ? new Color(250, 204, 21) : new Color(226, 232, 240);
                Utils.DrawBorderStringFourWay(
                    sb,
                    font,
                    subCaption,
                    cx - ssz.X * 0.5f,
                    cy + effR - ssz.Y - 6f,
                    subCol,
                    Color.Black * 0.88f,
                    Vector2.Zero,
                    subScale);
            }
        }

        private static void ResolveButtonVisual(
            BridgeConfig cfg,
            string iconId,
            string binding,
            string label,
            SpecialBindingKind kind,
            out Item liveItem,
            out Texture2D glyph,
            out bool tintVectorIcon)
        {
            liveItem = null;
            glyph = null;
            tintVectorIcon = false;

            // 1. F5 button (3D Camera / Perspective Toggle) -> crisp Eye icon by default whenever F5 is added or selected!
            if (!string.IsNullOrWhiteSpace(binding) && binding.Trim().Equals("F5", StringComparison.OrdinalIgnoreCase))
            {
                Texture2D eye = OverlayTheme.F5EyeIcon;
                if (eye != null)
                {
                    glyph = eye;
                    tintVectorIcon = true;
                    return;
                }
            }

            // 2. Dynamic live item sprite (HeldItem on LMB, hovered interactable on RMB, Hook/Mount/Heal/Mana)
            liveItem = ResolveDynamicButtonItem(cfg, kind);
            if (liveItem != null)
                return;

            // 3. Native launcher pack glyph (Fargo / Calamity / Default SVG / Classic PE)
            glyph = LauncherSkinLoader.GetNativeActionGlyph(cfg.VisualStyle, kind, binding, label);
        }

        private static Item ResolveDynamicButtonItem(BridgeConfig cfg, SpecialBindingKind kind)
        {
            if (cfg == null || !cfg.ShowHeldItemOnLmb || Main.gameMenu)
                return null;

            try
            {
                if (Main.myPlayer < 0 || Main.myPlayer >= Main.maxPlayers)
                    return null;

                Player player = Main.LocalPlayer;
                if (player == null || !player.active)
                    return null;

                Item item = null;
                if (kind == SpecialBindingKind.MouseLeft)
                {
                    item = player.HeldItem;
                }
                else if (kind == SpecialBindingKind.MouseRight)
                {
                    if (player.cursorItemIconEnabled && player.cursorItemIconID > 0
                        && Terraria.ID.ContentSamples.ItemsByType.TryGetValue(player.cursorItemIconID, out Item ctxItem)
                        && ctxItem != null && !ctxItem.IsAir)
                    {
                        item = ctxItem;
                    }
                }
                else if (kind == SpecialBindingKind.Grapple)
                {
                    item = player.QuickGrapple_GetItemToUse();
                }
                else if (kind == SpecialBindingKind.QuickMount)
                {
                    item = (player.miscEquips != null && player.miscEquips.Length > 3) ? player.miscEquips[3] : null;
                }
                else if (kind == SpecialBindingKind.QuickHeal)
                {
                    item = player.QuickHeal_GetItemToUse();
                }
                else if (kind == SpecialBindingKind.QuickMana)
                {
                    item = player.QuickMana_GetItemToUse();
                }

                return (item != null && !item.IsAir && item.type > 0 && item.type < TextureAssets.Item.Length)
                    ? item
                    : null;
            }
            catch
            {
                return null;
            }
        }

        private static bool TryDrawDynamicItemSprite(SpriteBatch sb, Item item, int cx, int cy, float maxSize, float alpha)
        {
            if (item == null || item.IsAir || item.type <= 0 || item.type >= TextureAssets.Item.Length || maxSize <= 4f)
                return false;

            try
            {
                Main.instance?.LoadItem(item.type);
                Texture2D tex = TextureAssets.Item[item.type]?.Value;
                if (tex == null || tex.Width <= 0 || tex.Height <= 0)
                    return false;

                Rectangle frame = Main.itemAnimations != null
                    && item.type < Main.itemAnimations.Length
                    && Main.itemAnimations[item.type] != null
                    ? Main.itemAnimations[item.type].GetFrame(tex)
                    : tex.Frame();

                if (frame.Width <= 0 || frame.Height <= 0)
                    return false;

                float scale = maxSize / Math.Max(frame.Width, frame.Height);
                Vector2 origin = new Vector2(frame.Width * 0.5f, frame.Height * 0.5f);
                Vector2 pos = new Vector2(cx, cy);

                // Subtle drop shadow so light items (stars, torches, tools) pop cleanly on any plate
                sb.Draw(tex, pos + new Vector2(2f, 2f), frame, Color.Black * (0.58f * alpha), 0f, origin, scale, SpriteEffects.None, 0f);

                Color drawCol = item.GetAlpha(Color.White);
                if (drawCol.A == 0)
                    drawCol = Color.White;
                if (item.color != default(Color))
                {
                    Color tinted = item.GetColor(Color.White);
                    drawCol = new Color(
                        (byte)((drawCol.R * tinted.R) / 255),
                        (byte)((drawCol.G * tinted.G) / 255),
                        (byte)((drawCol.B * tinted.B) / 255),
                        drawCol.A);
                }

                sb.Draw(tex, pos, frame, drawCol * alpha, 0f, origin, scale, SpriteEffects.None, 0f);
                return true;
            }
            catch
            {
                return false;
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
