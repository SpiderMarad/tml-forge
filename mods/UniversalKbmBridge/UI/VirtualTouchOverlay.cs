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
        public static void Unload()
        {
            LauncherSkinLoader.Unload();
            OverlayTheme.Unload();
            OverlayIcons.Unload();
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
            OverlayIcons.EnsureLoaded();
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
                                Texture2D iconTex = ResolveStyleButtonIcon(cfg.VisualStyle, b, kind, out bool isNativeGlyph);
                                DrawTouchButton(sb, pixel, font, cfg.VisualStyle, b.ColorIndex, b.X, b.Y, r, lbl, "CLOSE", true, false, false, false, new Color(56, 189, 248), uiOp, roundUi, iconTex, isNativeGlyph);
                            }
                            else if (kind == SpecialBindingKind.OpenSettings && inInv)
                            {
                                int r = ScaledRadius(uiBaseR * 0.88f, b.Scale);
                                string lbl = SafeLabel(b.Label, b.Binding, "SET");
                                Color acc = ProfileManager.GetAccentColor(b.ColorIndex);
                                Texture2D iconTex = ResolveStyleButtonIcon(cfg.VisualStyle, b, kind, out bool isNativeGlyph);
                                DrawTouchButton(sb, pixel, font, cfg.VisualStyle, b.ColorIndex, b.X, b.Y, r, lbl, null, st.IsCustomActive(i) || st.BtnSettingsActive, false, false, false, acc, uiOp, roundUi, iconTex, isNativeGlyph);
                            }
                            else if (kind == SpecialBindingKind.ShowKeyboard && (inInv || inText))
                            {
                                int r = ScaledRadius(uiBaseR * 0.88f, b.Scale);
                                string lbl = SafeLabel(b.Label, b.Binding, "KB");
                                Color acc = ProfileManager.GetAccentColor(b.ColorIndex);
                                Texture2D iconTex = ResolveStyleButtonIcon(cfg.VisualStyle, b, kind, out bool isNativeGlyph);
                                DrawTouchButton(sb, pixel, font, cfg.VisualStyle, b.ColorIndex, b.X, b.Y, r, lbl, null, st.IsCustomActive(i) || st.BtnKeyboardActive, false, false, false, acc, uiOp, roundUi, iconTex, isNativeGlyph);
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

            // 2. Draw sleek frosted-glass Quick Dock capsule (hidden while Rename bar is open at top)
            if (cfg.EnableTouchBridge && cfg.ShowQuickDock && !(edit && InputRouter.RenameModalOpen))
                DrawQuickDock(sb, pixel, font, cfg, edit && InputRouter.SelectedEditTarget == 10);

            // 3. Draw Editable Move Joystick + All Unified Touch Buttons
            if (!cfg.EnableTouchBridge)
                return true;

            bool showJoystick = edit || ProfileManager.ShouldShowJoystick(cfg, st.Mode, false);
            bool showButtons = edit || ProfileManager.ShouldShowCoreButtons(cfg, st.Mode, false) || ProfileManager.ShouldShowCustomButtons(cfg, st.Mode, false);
            bool round = cfg.UseCircularButtons;

            if ((showJoystick || showButtons) && cfg.VirtualButtonOpacity > 0.01f)
            {
                float opacity = edit ? Math.Max(0.90f, cfg.VirtualButtonOpacity) : cfg.VirtualButtonOpacity;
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
                        Texture2D iconTex = ResolveStyleButtonIcon(cfg.VisualStyle, b, kind, out bool isNativeGlyph);
                        string sub = edit
                            ? ProfileManager.ShortLabelForBinding(b.Binding)
                            : ((iconTex != null && cfg.ShowMiniLabelWithIcon) ? lbl : null);

                        DrawTouchButton(sb, pixel, font, cfg.VisualStyle, b.ColorIndex, b.X, b.Y, r, lbl, sub, active, latched, selected, edit, accent, opacity, round, iconTex, isNativeGlyph);
                    }
                }
            }

            // 3b. Draw Live Sensitivity Mini-Panel (from Quick Dock -> SENS)
            if (!edit && InputRouter.SensPanelOpen)
                DrawSensMiniPanel(sb, pixel, font, cfg);

            // 3c. Draw Hold-and-Swipe Radial Wheel Overlay
            if (!edit && InputRouter.RadialOpen)
                DrawRadialWheel(sb, pixel, font, cfg);

            // 4. Draw Edit Studio Frosted-Glass Toolbar & Modals
            if (edit)
            {
                if (!InputRouter.RenameModalOpen)
                    DrawEditToolbar(sb, pixel, font, cfg);

                if (InputRouter.KeyPickerOpen)
                    DrawKeyPickerModal(sb, pixel, font, cfg);
                else if (InputRouter.IconPickerOpen)
                    DrawIconPickerModal(sb, pixel, font, cfg);
                else if (InputRouter.RenameModalOpen)
                    DrawRenameBar(sb, pixel, font);
            }

            return true;
        }

        private static Texture2D ResolveStyleButtonIcon(BridgeVisualStyle style, CustomTouchButton b, SpecialBindingKind kind, out bool isNativeGlyph)
        {
            isNativeGlyph = false;
            if (b == null)
                return null;

            if (style != BridgeVisualStyle.Glass)
            {
                Texture2D native = LauncherSkinLoader.GetNativeActionGlyph(style, kind, b.Binding, b.Icon);
                if (native != null)
                {
                    isNativeGlyph = true;
                    return native;
                }
            }

            return OverlayIcons.ResolveForButton(b.Icon, b.Label, kind);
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

            OverlayTheme.DrawGlassPanel(sb, pixel, panel, new Color(9, 15, 29) * 0.94f, new Color(250, 204, 21) * 0.85f, 16);

            // Top-right 6 utility pills: STYLE (FARGO/SVG/GLASS) | P1..P3 | SNAP | COPY | PASTE | RST
            Rectangle firstHdr = EditStudioLayout.GetHeaderPillRect(0).ToScreenRect(sw, sh);
            for (int h = 0; h < EditStudioLayout.HeaderPillCount; h++)
            {
                string hid = EditStudioLayout.HeaderPillIds[h];
                Rectangle hr = EditStudioLayout.GetHeaderPillRect(h).ToScreenRect(sw, sh);
                string hLabel = hid switch
                {
                    "STYLE" => LauncherSkinLoader.GetStyleShortName(cfg.VisualStyle),
                    "SLOT" => LayoutShareCodec.GetSlotShortTag(cfg.ActiveLayoutSlot),
                    "SNAP" => cfg.SnapToGrid ? "SNAP" : "FREE",
                    _ => hid
                };
                Color hAcc = hid switch
                {
                    "STYLE" => cfg.VisualStyle == BridgeVisualStyle.Fargo ? LauncherSkinLoader.FargoAccent : (cfg.VisualStyle == BridgeVisualStyle.DefaultSvg ? LauncherSkinLoader.SvgHighlight : new Color(56, 189, 248)),
                    "SLOT" => new Color(56, 189, 248),
                    "SNAP" => cfg.SnapToGrid ? new Color(52, 211, 153) : new Color(148, 163, 184),
                    "COPY" => new Color(250, 204, 21),
                    "PASTE" => new Color(168, 85, 247),
                    _ => new Color(251, 146, 60)
                };
                bool hActive = (hid == "STYLE") || (hid == "SLOT") || (hid == "SNAP" && cfg.SnapToGrid);
                OverlayTheme.DrawCapsulePill(sb, pixel, font, hr, hLabel, hActive, hAcc, 0.92f, 0.64f);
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
            Utils.DrawBorderStringFourWay(
                sb,
                font,
                info,
                panel.X + 16f,
                panel.Y + 12f,
                new Color(253, 224, 71),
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
                    "SHP" => cfg.UseCircularButtons ? "ROUND" : "SQRCLE",
                    "LBL" => cfg.ShowMiniLabelWithIcon ? "LBL:ON" : "LBL",
                    "OP-" => $"OP- {(int)(cfg.VirtualButtonOpacity * 100f)}%",
                    "OP+" => "OP+",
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
                    "ADD" or "SHP" or "LBL" or "OP-" or "OP+" or "DONE" => true,
                    "SZ-" or "SZ+" => canResize,
                    "KEY" or "MODE" or "CLR" or "DEL" => isCustom || isStick,
                    "NAME" or "ICON" => isCustom,
                    _ => true
                };

                Color accent = id switch
                {
                    "ADD" => new Color(52, 211, 153),
                    "DONE" => new Color(56, 189, 248),
                    "DEL" => new Color(248, 113, 113),
                    "SHP" or "LBL" => new Color(56, 189, 248),
                    "KEY" or "NAME" or "ICON" => new Color(250, 204, 21),
                    _ => new Color(160, 174, 192)
                };

                if (!enabled)
                    accent = new Color(71, 85, 105);

                bool highlight = (id == "KEY" && InputRouter.KeyPickerOpen)
                    || (id == "ICON" && InputRouter.IconPickerOpen)
                    || (id == "NAME" && InputRouter.RenameModalOpen)
                    || (id == "SHP" && cfg.UseCircularButtons)
                    || (id == "LBL" && cfg.ShowMiniLabelWithIcon)
                    || id == "DONE";
                OverlayTheme.DrawCapsulePill(sb, pixel, font, r, label, highlight, accent, enabled ? 0.92f : 0.45f, 0.72f);
            }
        }

        private static void DrawSensMiniPanel(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, BridgeConfig cfg)
        {
            int sw = Main.screenWidth;
            int sh = Main.screenHeight;
            NormRect panelN = EditStudioLayout.GetSensPanelRect(cfg.QuickDockX, cfg.QuickDockY);
            Rectangle panel = panelN.ToScreenRect(sw, sh);

            OverlayTheme.DrawGlassPanel(sb, pixel, panel, new Color(8, 14, 28) * 0.94f, new Color(56, 189, 248) * 0.90f, 16);
            Utils.DrawBorderStringFourWay(sb, font, "CAMERA & SENSITIVITY", panel.X + 16f, panel.Y + 12f, new Color(56, 189, 248), Color.Black, Vector2.Zero, 0.80f);
            OverlayTheme.DrawCapsulePill(sb, pixel, font, EditStudioLayout.GetSensCloseRect(panelN).ToScreenRect(sw, sh), "X", false, new Color(248, 113, 113), 0.92f, 0.72f);

            string[] rowNames = new[] { "Look Speed", "Vertical Y", "Turn Cap" };
            string[] rowVals = new[]
            {
                $"{cfg.TouchLookSensitivity:0.00}x",
                $"{cfg.VerticalSensitivityMultiplier:0.00}x",
                $"{cfg.MaxTurnPixelsPerFrame}px"
            };

            for (int r = 0; r < 3; r++)
            {
                Rectangle minusR = EditStudioLayout.GetSensRowMinusRect(panelN, r).ToScreenRect(sw, sh);
                Rectangle plusR = EditStudioLayout.GetSensRowPlusRect(panelN, r).ToScreenRect(sw, sh);

                float rowCy = minusR.Y + minusR.Height * 0.5f;
                Vector2 nsz = font.MeasureString(rowNames[r]) * 0.76f;
                Utils.DrawBorderStringFourWay(sb, font, rowNames[r], panel.X + 16f, rowCy - nsz.Y * 0.5f + 2f, Color.White, Color.Black, Vector2.Zero, 0.76f);

                OverlayTheme.DrawCapsulePill(sb, pixel, font, minusR, "-", false, new Color(56, 189, 248), 0.92f, 0.92f);

                float midX = (minusR.Right + plusR.X) * 0.5f;
                Vector2 vsz = font.MeasureString(rowVals[r]) * 0.78f;
                Utils.DrawBorderStringFourWay(sb, font, rowVals[r], midX - vsz.X * 0.5f, rowCy - vsz.Y * 0.5f + 2f, new Color(110, 231, 183), Color.Black, Vector2.Zero, 0.78f);

                OverlayTheme.DrawCapsulePill(sb, pixel, font, plusR, "+", false, new Color(52, 211, 153), 0.92f, 0.92f);
            }

            OverlayTheme.DrawCapsulePill(sb, pixel, font, EditStudioLayout.GetSensAccelRect(panelN).ToScreenRect(sw, sh),
                cfg.EnableLookAcceleration ? "ACCEL: ON" : "ACCEL: OFF", cfg.EnableLookAcceleration, new Color(52, 211, 153), 0.92f, 0.70f, showStatusDot: true);

            OverlayTheme.DrawCapsulePill(sb, pixel, font, EditStudioLayout.GetSensInvertYRect(panelN).ToScreenRect(sw, sh),
                cfg.InvertY ? "INV-Y: ON" : "INV-Y: OFF", cfg.InvertY, new Color(250, 204, 21), 0.92f, 0.70f, showStatusDot: true);

            Color styleAcc = cfg.VisualStyle == BridgeVisualStyle.Fargo
                ? LauncherSkinLoader.FargoAccent
                : (cfg.VisualStyle == BridgeVisualStyle.DefaultSvg ? LauncherSkinLoader.SvgHighlight : new Color(56, 189, 248));
            OverlayTheme.DrawCapsulePill(sb, pixel, font, EditStudioLayout.GetSensStyleRect(panelN).ToScreenRect(sw, sh),
                $"STYLE: {LauncherSkinLoader.GetStyleDisplayName(cfg.VisualStyle)}", true, styleAcc, 0.94f, 0.70f, showStatusDot: true);
        }

        private static void DrawRadialWheel(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, BridgeConfig cfg)
        {
            if (cfg?.RadialSlices == null || cfg.RadialSlices.Count == 0)
                return;

            int sw = Main.screenWidth;
            int sh = Main.screenHeight;
            int cx = (int)(InputRouter.RadialOriginNormX * sw);
            int cy = (int)(InputRouter.RadialOriginNormY * sh);
            int outerR = Math.Max(110, (int)(sh * 0.195f));
            int hubR = Math.Max(36, (int)(outerR * 0.34f));
            int itemR = Math.Max(26, (int)(outerR * 0.25f));
            float orbitR = outerR * 0.68f;

            // Outer wheel ring backdrop (native Fargo / SVG Dial if active, otherwise Glass)
            Texture2D dialTex = LauncherSkinLoader.GetRadialDialTexture(cfg.VisualStyle);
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
                OverlayTheme.DrawButtonShell(sb, pixel, sx, sy, rDraw, true, isHov, false, isHov, false, acc, isHov ? 0.96f : 0.82f);

                ProfileManager.TryParseBinding(slice.Binding, out SpecialBindingKind kind, out _);
                Texture2D iconTex = OverlayIcons.ResolveForButton(slice.Icon, slice.Label, kind);
                string lbl = SafeLabel(slice.Label, slice.Binding, $"S{i + 1}");

                if (iconTex != null)
                {
                    float maxIcon = rDraw * 1.05f;
                    float aspect = iconTex.Width / (float)Math.Max(1, iconTex.Height);
                    int iw = aspect >= 1f ? (int)maxIcon : (int)(maxIcon * aspect);
                    int ih = aspect >= 1f ? (int)(maxIcon / aspect) : (int)maxIcon;
                    int iy = sy - ih / 2 - (int)(rDraw * 0.14f);
                    sb.Draw(iconTex, new Rectangle(sx - iw / 2 + 1, iy + 1, iw, ih), Color.Black * 0.65f);
                    sb.Draw(iconTex, new Rectangle(sx - iw / 2, iy, iw, ih), isHov ? Color.White : Color.Lerp(acc, Color.White, 0.25f));

                    float subScale = Math.Clamp(rDraw / 64f, 0.48f, 0.72f);
                    Vector2 ssz = font.MeasureString(lbl) * subScale;
                    Utils.DrawBorderStringFourWay(sb, font, lbl, sx - ssz.X * 0.5f, sy + rDraw - ssz.Y - 4f, Color.White, Color.Black, Vector2.Zero, subScale);
                }
                else
                {
                    float tScale = Math.Clamp(rDraw / 44f, 0.56f, 0.92f);
                    Vector2 tsz = font.MeasureString(lbl) * tScale;
                    Utils.DrawBorderStringFourWay(sb, font, lbl, sx - tsz.X * 0.5f, sy - tsz.Y * 0.5f + 2f, isHov ? Color.White : acc, Color.Black, Vector2.Zero, tScale);
                }
            }

            // Center hub showing hovered slice or CANCEL
            string hubText = (hovered >= 0 && hovered < count && cfg.RadialSlices[hovered] != null)
                ? SafeLabel(cfg.RadialSlices[hovered].Label, cfg.RadialSlices[hovered].Binding, "GO")
                : "CANCEL";
            Color hubAcc = hovered >= 0 ? new Color(52, 211, 153) : new Color(148, 163, 184);
            Texture2D hubTex = LauncherSkinLoader.GetRadialHubTexture(cfg.VisualStyle);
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
            Rectangle panel = EditStudioLayout.GetKeyPickerPanelRect().ToScreenRect(sw, sh);
            OverlayTheme.DrawGlassPanel(sb, pixel, panel, new Color(8, 13, 26) * 0.96f, new Color(56, 189, 248) * 0.90f, 16);

            int cIdx = InputRouter.SelectedCustomIndex;
            string currentBind = (cIdx >= 0 && cfg.CustomButtons != null && cIdx < cfg.CustomButtons.Count)
                ? cfg.CustomButtons[cIdx].Binding
                : "";

            string title = $"PICK KEY / ACTION BINDING  (Current: {currentBind})";
            Utils.DrawBorderStringFourWay(sb, font, title, panel.X + 18f, panel.Y + 13f, new Color(56, 189, 248), Color.Black, Vector2.Zero, 0.82f);

            Rectangle closeR = EditStudioLayout.GetKeyPickerCloseRect().ToScreenRect(sw, sh);
            OverlayTheme.DrawCapsulePill(sb, pixel, font, closeR, "CLOSE", false, new Color(248, 113, 113), 0.92f, 0.68f);

            string[] choices = ProfileManager.KeyPickerChoices;
            for (int i = 0; i < choices.Length; i++)
            {
                Rectangle cell = EditStudioLayout.GetKeyPickerCellRect(i).ToScreenRect(sw, sh);
                string choice = choices[i];
                bool isCur = choice.Equals(currentBind, StringComparison.OrdinalIgnoreCase);
                string shortLbl = ProfileManager.ShortLabelForBinding(choice);
                Color acc = i >= 36 ? new Color(52, 211, 153) : new Color(56, 189, 248);
                OverlayTheme.DrawCapsulePill(sb, pixel, font, cell, shortLbl, isCur, acc, 0.88f, 0.68f);
            }
        }

        private static void DrawIconPickerModal(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, BridgeConfig cfg)
        {
            int sw = Main.screenWidth;
            int sh = Main.screenHeight;
            Rectangle panel = EditStudioLayout.GetIconPickerPanelRect().ToScreenRect(sw, sh);
            OverlayTheme.DrawGlassPanel(sb, pixel, panel, new Color(8, 13, 26) * 0.96f, new Color(250, 204, 21) * 0.90f, 16);

            int cIdx = InputRouter.SelectedCustomIndex;
            CustomTouchButton btn = (cIdx >= 0 && cfg.CustomButtons != null && cIdx < cfg.CustomButtons.Count)
                ? cfg.CustomButtons[cIdx]
                : null;
            string curIcon = btn?.Icon ?? "";
            Color btnAccent = btn != null ? ProfileManager.GetAccentColor(btn.ColorIndex) : new Color(56, 189, 248);

            string title = "CHOOSE BUTTON ICON  (29 Crisp Vector Icons — Zero Font ** Fallbacks)";
            Utils.DrawBorderStringFourWay(sb, font, title, panel.X + 18f, panel.Y + 13f, new Color(253, 224, 71), Color.Black, Vector2.Zero, 0.80f);

            Rectangle closeR = EditStudioLayout.GetIconPickerCloseRect().ToScreenRect(sw, sh);
            OverlayTheme.DrawCapsulePill(sb, pixel, font, closeR, "CLOSE", false, new Color(248, 113, 113), 0.92f, 0.68f);

            string[] choices = OverlayIcons.PickerOrder;
            for (int i = 0; i < choices.Length; i++)
            {
                Rectangle cell = EditStudioLayout.GetIconPickerCellRect(i).ToScreenRect(sw, sh);
                string iconId = choices[i];
                bool isCur = iconId.Equals(curIcon, StringComparison.OrdinalIgnoreCase)
                    || (iconId == "None" && string.IsNullOrEmpty(curIcon));

                Color acc = iconId == "None" ? new Color(148, 163, 184) : btnAccent;
                OverlayTheme.DrawCapsulePill(sb, pixel, font, cell, "", isCur, acc, 0.88f, 0.66f);

                Texture2D iconTex = OverlayIcons.GetIcon(iconId);
                string shortName = OverlayIcons.ShortPickerName(iconId);

                if (iconTex != null)
                {
                    float maxIcon = Math.Min(cell.Width * 0.42f, cell.Height * 0.50f);
                    float aspect = iconTex.Width / (float)Math.Max(1, iconTex.Height);
                    int iw = aspect >= 1f ? (int)maxIcon : (int)(maxIcon * aspect);
                    int ih = aspect >= 1f ? (int)(maxIcon / aspect) : (int)maxIcon;
                    int ix = cell.X + (cell.Width - iw) / 2;
                    int iy = cell.Y + Math.Max(4, (int)(cell.Height * 0.14f));
                    sb.Draw(iconTex, new Rectangle(ix + 1, iy + 1, iw, ih), Color.Black * 0.65f);
                    sb.Draw(iconTex, new Rectangle(ix, iy, iw, ih), isCur ? Color.White : acc);

                    float lblScale = 0.58f;
                    Vector2 lsz = font.MeasureString(shortName) * lblScale;
                    Utils.DrawBorderStringFourWay(sb, font, shortName, cell.X + (cell.Width - lsz.X) * 0.5f, cell.Bottom - lsz.Y - 3f, Color.White * 0.90f, Color.Black, Vector2.Zero, lblScale);
                }
                else
                {
                    float lblScale = 0.78f;
                    Vector2 lsz = font.MeasureString("TEXT") * lblScale;
                    Utils.DrawBorderStringFourWay(sb, font, "TEXT", cell.X + (cell.Width - lsz.X) * 0.5f, cell.Y + (cell.Height - lsz.Y) * 0.5f + 2f, isCur ? Color.White : acc, Color.Black, Vector2.Zero, lblScale);
                }
            }
        }

        private static void DrawRenameBar(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font)
        {
            int sw = Main.screenWidth;
            int sh = Main.screenHeight;
            Rectangle panel = EditStudioLayout.GetRenamePanelRect().ToScreenRect(sw, sh);
            OverlayTheme.DrawGlassPanel(sb, pixel, panel, new Color(8, 13, 26) * 0.96f, new Color(56, 189, 248) * 0.92f, 16);

            string header = string.IsNullOrEmpty(InputRouter.RenameNotice)
                ? "RENAME BUTTON — Type on Android Keyboard & press Enter (or tap ICONS)"
                : InputRouter.RenameNotice;
            Color hdrCol = string.IsNullOrEmpty(InputRouter.RenameNotice) ? new Color(253, 224, 71) : new Color(56, 189, 248);
            Utils.DrawBorderStringFourWay(sb, font, header, panel.X + 18f, panel.Y + 10f, hdrCol, Color.Black, Vector2.Zero, 0.74f);

            // Live input field (tap anytime to re-open Android keyboard)
            Rectangle previewRect = EditStudioLayout.GetRenamePreviewRect().ToScreenRect(sw, sh);
            OverlayTheme.DrawGlassPanel(sb, pixel, previewRect, new Color(15, 24, 44) * 0.96f, new Color(56, 189, 248), 12);

            Texture2D mappedIcon = OverlayIcons.GetIcon(InputRouter.RenameDraftIcon);
            if (mappedIcon != null)
            {
                int ih = Math.Max(22, (int)(previewRect.Height * 0.68f));
                float aspect = mappedIcon.Width / (float)Math.Max(1, mappedIcon.Height);
                int iw = (int)(ih * aspect);
                int ix = previewRect.X + 16;
                int iy = previewRect.Y + (previewRect.Height - ih) / 2;
                sb.Draw(mappedIcon, new Rectangle(ix, iy, iw, ih), new Color(52, 211, 153));

                string iconLabel = $"[{InputRouter.RenameDraftIcon} Icon]  {InputRouter.RenameDraft}";
                float pScale = Math.Clamp(previewRect.Height / 46f, 0.80f, 1.25f);
                Utils.DrawBorderStringFourWay(sb, font, iconLabel, ix + iw + 12f, previewRect.Y + (previewRect.Height - font.LineSpacing * pScale) * 0.5f + 2f, new Color(110, 231, 183), Color.Black, Vector2.Zero, pScale);
            }
            else
            {
                string draftText = InputRouter.RenameDraft + "_";
                float pScale = Math.Clamp(previewRect.Height / 44f, 0.85f, 1.35f);
                Utils.DrawBorderStringFourWay(sb, font, draftText, previewRect.X + 16f, previewRect.Y + (previewRect.Height - font.LineSpacing * pScale) * 0.5f + 2f, Color.White, Color.Black, Vector2.Zero, pScale);
            }

            // Compact 4-button action row directly below preview — ZERO built-in keyboard grid!
            OverlayTheme.DrawCapsulePill(sb, pixel, font, EditStudioLayout.GetRenameCancelRect().ToScreenRect(sw, sh), "CANCEL", false, new Color(248, 113, 113), 0.94f, 0.74f);
            OverlayTheme.DrawCapsulePill(sb, pixel, font, EditStudioLayout.GetRenameClearRect().ToScreenRect(sw, sh), "CLEAR", false, new Color(148, 163, 184), 0.94f, 0.74f);
            OverlayTheme.DrawCapsulePill(sb, pixel, font, EditStudioLayout.GetRenameIconRect().ToScreenRect(sw, sh), "ICONS", false, new Color(250, 204, 21), 0.94f, 0.74f);
            OverlayTheme.DrawCapsulePill(sb, pixel, font, EditStudioLayout.GetRenameOkRect().ToScreenRect(sw, sh), "SAVE", true, new Color(52, 211, 153), 0.96f, 0.76f);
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
            DrawDirLabel(sb, font, useWasdLabels ? "W" : "^", cx, cy - hintOff, st.KeyW, stickColor, hintScale, effOpacity);
            DrawDirLabel(sb, font, useWasdLabels ? "S" : "v", cx, cy + hintOff, st.KeyS, stickColor, hintScale, effOpacity);
            DrawDirLabel(sb, font, useWasdLabels ? "A" : "<", cx - hintOff, cy, st.KeyA, stickColor, hintScale, effOpacity);
            DrawDirLabel(sb, font, useWasdLabels ? "D" : ">", cx + hintOff, cy, st.KeyD, stickColor, hintScale, effOpacity);

            if (hiddenStick && InputRouter.LayoutEditMode)
                DrawDirLabel(sb, font, "HIDDEN", cx, cy, false, new Color(248, 113, 113), 0.74f, 0.95f);
        }

        private static void DrawDirLabel(SpriteBatch sb, DynamicSpriteFont font, string text, float cx, float cy, bool active, Color accent, float scale, float opacity)
        {
            Vector2 sz = font.MeasureString(text) * scale;
            Color col = active ? Color.White : Color.Lerp(new Color(148, 163, 184), accent, 0.35f) * Math.Min(1f, opacity + 0.12f);
            Utils.DrawBorderStringFourWay(sb, font, text, cx - sz.X * 0.5f, cy - sz.Y * 0.5f + 1f, col, Color.Black * 0.75f, Vector2.Zero, scale);
        }

        private static string SafeLabel(string label, string binding, string fallback)
        {
            string cleaned = OverlayIcons.StripUnrenderableChars(label, 8).Trim();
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
                Color guideCol = new Color(34, 211, 238) * 0.88f;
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
            int pillW = Math.Max(82, (int)(Main.screenWidth * 0.056f));
            int pillH = Math.Max(36, (int)(Main.screenHeight * 0.038f));

            var pillRect = new Rectangle(cx - pillW / 2, topY, pillW, pillH);
            bool activeDock = InputRouter.QuickDockExpanded || InputRouter.LayoutEditMode;
            Color dockAccent = InputRouter.LayoutEditMode ? new Color(250, 204, 21) : new Color(56, 189, 248);
            OverlayTheme.DrawCapsulePill(sb, pixel, font, pillRect, "KBM", activeDock, dockAccent, 0.82f, 0.76f, showStatusDot: true);

            if (selected)
            {
                var halo = new Rectangle(pillRect.X - 4, pillRect.Y - 4, pillRect.Width + 8, pillRect.Height + 8);
                OverlayTheme.DrawGlassPanel(sb, pixel, halo, Color.Transparent, new Color(56, 189, 248), pillH / 2 + 2);
            }

            if (!InputRouter.QuickDockExpanded)
                return;

            int subW = Math.Max(78, (int)(Main.screenWidth * 0.056f));
            int subH = Math.Max(36, (int)(Main.screenHeight * 0.038f));
            float rowNormY = cfg.QuickDockY > 0.78f ? (cfg.QuickDockY - 0.052f) : (cfg.QuickDockY + 0.072f);
            int rowY = (int)(rowNormY * Main.screenHeight) - subH / 2;
            float baseCx = Math.Clamp(cfg.QuickDockX, 0.16f, 0.84f);

            int x1 = (int)((baseCx - 0.124f) * Main.screenWidth) - subW / 2;
            int x2 = (int)((baseCx - 0.062f) * Main.screenWidth) - subW / 2;
            int x3 = (int)(baseCx * Main.screenWidth) - subW / 2;
            int x4 = (int)((baseCx + 0.062f) * Main.screenWidth) - subW / 2;
            int x5 = (int)((baseCx + 0.124f) * Main.screenWidth) - subW / 2;

            OverlayTheme.DrawCapsulePill(sb, pixel, font, new Rectangle(x1, rowY, subW, subH), "EDIT", InputRouter.LayoutEditMode, new Color(250, 204, 21), 0.88f, 0.74f, showStatusDot: true);
            OverlayTheme.DrawCapsulePill(sb, pixel, font, new Rectangle(x2, rowY, subW, subH), "SENS", InputRouter.SensPanelOpen, new Color(168, 85, 247), 0.88f, 0.74f, showStatusDot: true);
            OverlayTheme.DrawCapsulePill(sb, pixel, font, new Rectangle(x3, rowY, subW, subH), "HUD", LiveInputHud.Visible, new Color(56, 189, 248), 0.88f, 0.74f, showStatusDot: true);
            OverlayTheme.DrawCapsulePill(sb, pixel, font, new Rectangle(x4, rowY, subW, subH), "LOCK", VirtualKbmEmitter.IsLockLatched, new Color(251, 146, 60), 0.88f, 0.74f, showStatusDot: true);
            OverlayTheme.DrawCapsulePill(sb, pixel, font, new Rectangle(x5, rowY, subW, subH), "HIDE", cfg.AutoHideLauncherOverlay || cfg.LockPcHudOnTouch, new Color(16, 185, 129), 0.88f, 0.74f, showStatusDot: true);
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
            Texture2D iconTex,
            bool isNativeGlyph)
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

                if (selected)
                {
                    var halo = new Rectangle(plateRect.X - 4, plateRect.Y - 4, plateRect.Width + 8, plateRect.Height + 8);
                    OverlayTheme.DrawGlassPanel(sb, pixel, halo, Color.Transparent, new Color(56, 189, 248), style == BridgeVisualStyle.Fargo ? 12 : effR);
                }
                else if (editMode)
                {
                    var outline = new Rectangle(plateRect.X - 2, plateRect.Y - 2, plateRect.Width + 4, plateRect.Height + 4);
                    OverlayTheme.DrawGlassPanel(sb, pixel, outline, Color.Transparent, new Color(250, 204, 21) * 0.72f, style == BridgeVisualStyle.Fargo ? 12 : effR);
                }
            }
            else if (style == BridgeVisualStyle.DefaultSvg)
            {
                // Crisp dark translucent disc + clean white border fallback matching 默认布局.zip SVG style
                OverlayTheme.DrawButtonShell(sb, pixel, cx, cy, radiusPx, true, active, latchedToggle, selected, editMode,
                    active || latchedToggle ? LauncherSkinLoader.SvgHighlight : LauncherSkinLoader.SvgBorder, opacity);
            }
            else
            {
                OverlayTheme.DrawButtonShell(sb, pixel, cx, cy, radiusPx, circular, active, latchedToggle, selected, editMode, accent, opacity);
            }

            if (iconTex != null)
            {
                float maxIcon = size * (string.IsNullOrEmpty(subCaption) ? (isNativeGlyph ? 0.64f : 0.58f) : 0.48f);
                float iconAspect = iconTex.Width / (float)Math.Max(1, iconTex.Height);
                int iw = iconAspect >= 1f ? (int)maxIcon : (int)(maxIcon * iconAspect);
                int ih = iconAspect >= 1f ? (int)(maxIcon / iconAspect) : (int)maxIcon;
                int iyOff = string.IsNullOrEmpty(subCaption) ? 0 : -(int)(effR * 0.16f);

                if (isNativeGlyph)
                {
                    // Native Fargo & Default SVG glyphs already carry full multi-tone artwork/outlines — draw untinted!
                    Color gTint = Color.White * Math.Min(1f, opacity + (active ? 0.25f : 0.16f));
                    sb.Draw(iconTex, new Rectangle(cx - iw / 2, cy - ih / 2 + iyOff, iw, ih), gTint);
                }
                else
                {
                    sb.Draw(iconTex, new Rectangle(cx - iw / 2 + 2, cy - ih / 2 + iyOff + 2, iw, ih), Color.Black * 0.65f);
                    Color iconTint = active
                        ? Color.White
                        : (style == BridgeVisualStyle.Fargo ? LauncherSkinLoader.FargoHighlight
                            : (style == BridgeVisualStyle.DefaultSvg ? Color.White : Color.Lerp(accent, Color.White, 0.22f)));
                    sb.Draw(iconTex, new Rectangle(cx - iw / 2, cy - ih / 2 + iyOff, iw, ih), iconTint);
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
                Color textCol = active ? Color.White : Color.Lerp(accent, Color.White, 0.28f);
                Utils.DrawBorderStringFourWay(
                    sb,
                    font,
                    label,
                    cx - tsz.X * 0.5f,
                    cy - tsz.Y * 0.5f + labelOffsetY,
                    textCol,
                    Color.Black * 0.85f,
                    Vector2.Zero,
                    textScale);
            }

            if (!string.IsNullOrEmpty(subCaption))
            {
                float subScale = Math.Clamp(effR / 92f, 0.44f, 0.72f);
                Vector2 ssz = font.MeasureString(subCaption) * subScale;
                Utils.DrawBorderStringFourWay(
                    sb,
                    font,
                    subCaption,
                    cx - ssz.X * 0.5f,
                    cy + effR - ssz.Y - 6f,
                    new Color(226, 232, 240),
                    Color.Black * 0.85f,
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
