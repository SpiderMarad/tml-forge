using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameInput;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;
using UniversalKbmBridge.Config;
using UniversalKbmBridge.UI;

namespace UniversalKbmBridge.Core
{
    public static class InputRouter
    {
        private sealed class TrackedFinger
        {
            public int Id;
            public FingerRole Role;
            public int CustomIndex = -1;
            public bool LmbSwipeConsumed;
            public float StartX;
            public float StartY;
            public float StartNormX;
            public float StartNormY;
            public float LastX;
            public float LastY;
            public float LastNormX;
            public float LastNormY;
            public long LastEventTicks;
        }

        // Edit target encoding:
        //   9 = Move Joystick (free drag, resize, Float/Fixed, WASD/Arrows/Triggers, color, hide/show)
        //   10 = KBM Quick Dock (free drag)
        //   100 + idx = CustomButtons[idx] (unified list of ALL buttons including LMB, RMB, JMP, CTRL, INV, SET, KB, E, SHFT, etc.)
        public const int CustomTargetBase = 100;

        public static bool LayoutEditMode;
        public static bool QuickDockExpanded;
        public static bool SensPanelOpen;
        public static bool CleanScreenshotMode;
        public static int SelectedEditTarget = -1;
        public static bool KeyPickerOpen;
        public static bool KeyPickerModsTab;
        public static int ModKeybindPage;
        public static bool RadialEditorOpen;
        public static int SelectedRadialSlice;
        public static bool EditingRadialSlice;
        public static bool RenameModalOpen;

        // Live Hold-and-Swipe Radial Wheel state
        public static bool RadialOpen;
        public static float RadialOriginNormX;
        public static float RadialOriginNormY;
        public static int RadialHoveredIndex = -1;
        private static int _radialFingerId = -1;
        private static string _radialPulseBinding = "";
        private static int _radialPulseFrames;

        // Smart Directional DASH pulse (3 frames ON -> 3 OFF -> 4 ON) & LMB Auto-Mine Lock
        private static int _dashFramesRemaining;
        private static int _dashDirection = 1; // -1 = Left (A), +1 = Right (D)
        private static int _lastMoveDir = 1;
        public static bool AutoMineLatched;

        public static string RenameDraft = "";
        public static string RenameNotice = "";

        // Active alignment snap guide lines while dragging in EDIT mode (-1 = none)
        public static float ActiveSnapGuideX = -1f;
        public static float ActiveSnapGuideY = -1f;
        public static bool IsDraggingInEdit => _draggingTarget >= 0;

        // Toggle latch states (flipped on button-down edge, cleared on Reset)
        public static bool CrouchToggleLatched;
        public static bool InvShiftLatched;
        public static bool InvAltLatched;
        public static int ActiveInvHelperIndex = -1;
        public static int ActiveMapZoomDir; // -1 = Zoom Out, +1 = Zoom In, 0 = Idle
        private static readonly HashSet<int> _toggledCustomIndices = new HashSet<int>();

        private static int _draggingTarget = -1;
        private static int _draggingFingerId = -1;
        private static float _dragStartNormX;
        private static float _dragStartNormY;
        private static bool _dragMovedSignificantly;
        private static bool _prevEditMouseLeft;
        private static long _lastResetConfirmTicks;

        private static readonly Dictionary<int, TrackedFinger> _fingers = new Dictionary<int, TrackedFinger>(8);
        private static readonly List<int> _expiredIds = new List<int>(8);

        private static long _lastTouchActivityTicks;
        private static long _lastFrameTicks;
        private static long _lastDockTapTicks;
        private static long _lastInvTapTicks;
        private static long _lastSettingsTapTicks;
        private static long _lastKeyboardTapTicks;
        private static long _lastMapCloseTapTicks;
        private static long _mapCloseVerifyTicks;
        private static bool _mapCloseVerifyPending;
        private static int _mapCloseKeyPulseFrames;
        private static bool _prevMapCloseMouseLeft;
        private static long _lastMapZoomTicks;
        private static long _lastInvHelperTapTicks;
        private static bool _prevInvHelperMouseLeft;
        private static bool _chestUiProbed;
        private static MethodInfo _chestLootAllMethod;
        private static MethodInfo _chestDepositAllMethod;
        private static MethodInfo _chestQuickStackMethod;
        private static MethodInfo _transferContextFromUnknown;
        private static long _lastEditUiTapTicks;
        private static int _pendingCustomWheelSteps;
        private static int _hotbarPulseSlot = -1;
        private static int _hotbarPulseFramesRemaining;
        private static long _lastHotbarTapTicks;
        private static bool _prevGpLB;
        private static bool _prevGpRB;
        private static bool _prevGpLT;
        private static bool _prevGpRT;
        private static bool _prevGpX;

        // Persistent virtual cursor position for physical controller menu/2D navigation
        private static bool _virtualCursorInit;
        private static float _virtualCursorX;
        private static float _virtualCursorY;
        private static long _lastGamepadCursorTicks;

        public static bool IsCustomToggleLatched(int index) => _toggledCustomIndices.Contains(index);
        public static bool IsCustomTargetSelected => SelectedEditTarget >= CustomTargetBase;
        public static int SelectedCustomIndex => SelectedEditTarget >= CustomTargetBase ? SelectedEditTarget - CustomTargetBase : -1;

        public static void CloseRenameModal()
        {
            bool wasOpen = RenameModalOpen;
            RenameModalOpen = false;
            RenameNotice = "";
            if (wasOpen)
            {
                PlayerInput.WritingText = false;
                Main.clrInput();
                LauncherOverlaySuppressor.TryHideNativeKeyboard();
            }
        }

        public static string StripUnrenderableChars(string text, int maxLen = 8)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            var chars = new char[Math.Min(maxLen, text.Length)];
            int n = 0;
            for (int i = 0; i < text.Length && n < maxLen; i++)
            {
                char c = text[i];
                if (c < 32 || c == 127 || char.IsSurrogate(c) || c == '\uFE0F' || c == '\u200D' || (c >= '\u2300' && c <= '\u2BFF'))
                    continue;
                chars[n++] = c;
            }
            return new string(chars, 0, n);
        }

        public static void OpenRenameModal(string initialLabel)
        {
            RenameDraft = StripUnrenderableChars(initialLabel ?? "", 8);
            RenameNotice = "";
            RenameModalOpen = true;
            KeyPickerOpen = false;
            Main.clrInput();
            PlayerInput.WritingText = true;
            LauncherOverlaySuppressor.TryShowNativeKeyboard(openChatFallback: false);
        }

        public static void PollRenameNativeKeyboard(BridgeConfig cfg)
        {
            if (!LayoutEditMode || !RenameModalOpen)
                return;

            try
            {
                PlayerInput.WritingText = true;
                Main.instance?.HandleIME();

                string current = RenameDraft ?? string.Empty;
                string updated = Main.GetInputText(current);
                if (updated != null && !string.Equals(updated, current, StringComparison.Ordinal))
                {
                    string cleaned = StripUnrenderableChars(updated, 8);
                    RenameNotice = (cleaned.Length < updated.Length && updated.Length <= 8)
                        ? "Unsupported symbols/emojis skipped (Terraria bitmap font)."
                        : "";
                    RenameDraft = cleaned;
                }

                if (Main.inputTextEnter)
                {
                    CommitRenameDraft(cfg);
                    return;
                }

                if (Main.inputTextEscape)
                {
                    CloseRenameModal();
                }
            }
            catch
            {
                // Keep rename modal safe if IME service is unavailable
            }
        }

        private static void CommitRenameDraft(BridgeConfig cfg)
        {
            if (cfg != null && EditingRadialSlice && cfg.RadialSlices != null && SelectedRadialSlice >= 0 && SelectedRadialSlice < cfg.RadialSlices.Count)
            {
                RadialSlice s = cfg.RadialSlices[SelectedRadialSlice];
                s.Label = SanitizeLabel(RenameDraft);
                s.Icon = "";
                TrySaveConfig(cfg);
                Main.NewText($"Renamed Radial Slice #{SelectedRadialSlice + 1} to '{s.Label}'", new Color(110, 231, 183));
            }
            else
            {
                int cIdx = SelectedCustomIndex;
                if (cfg != null && cIdx >= 0 && cfg.CustomButtons != null && cIdx < cfg.CustomButtons.Count)
                {
                    CustomTouchButton btn = cfg.CustomButtons[cIdx];
                    btn.Label = SanitizeLabel(RenameDraft);
                    btn.Icon = "";
                    TrySaveConfig(cfg);
                    Main.NewText($"Renamed button #{cIdx + 1} to '{btn.Label}'", new Color(110, 231, 183));
                }
            }
            CloseRenameModal();
        }

        public static void Reset()
        {
            CloseRenameModal();
            LayoutEditMode = false;
            QuickDockExpanded = false;
            SensPanelOpen = false;
            CleanScreenshotMode = false;
            RadialOpen = false;
            RadialHoveredIndex = -1;
            _radialFingerId = -1;
            _radialPulseBinding = "";
            _radialPulseFrames = 0;
            _dashFramesRemaining = 0;
            AutoMineLatched = false;
            SelectedEditTarget = -1;
            KeyPickerOpen = false;
            KeyPickerModsTab = false;
            ModKeybindPage = 0;
            RadialEditorOpen = false;
            SelectedRadialSlice = 0;
            EditingRadialSlice = false;
            RenameDraft = "";
            RenameNotice = "";
            CrouchToggleLatched = false;
            InvShiftLatched = false;
            InvAltLatched = false;
            ActiveInvHelperIndex = -1;
            ActiveMapZoomDir = 0;
            _toggledCustomIndices.Clear();
            ActiveSnapGuideX = -1f;
            ActiveSnapGuideY = -1f;
            _draggingTarget = -1;
            _draggingFingerId = -1;
            _dragMovedSignificantly = false;
            _prevEditMouseLeft = false;
            _lastResetConfirmTicks = 0;
            _fingers.Clear();
            _expiredIds.Clear();
            _lastTouchActivityTicks = 0;
            _lastFrameTicks = 0;
            _lastDockTapTicks = 0;
            _lastInvTapTicks = 0;
            _lastSettingsTapTicks = 0;
            _lastKeyboardTapTicks = 0;
            _lastMapCloseTapTicks = 0;
            _mapCloseVerifyTicks = 0;
            _mapCloseVerifyPending = false;
            _mapCloseKeyPulseFrames = 0;
            _prevMapCloseMouseLeft = false;
            _lastMapZoomTicks = 0;
            _lastInvHelperTapTicks = 0;
            _prevInvHelperMouseLeft = false;
            _lastEditUiTapTicks = 0;
            _pendingCustomWheelSteps = 0;
            _hotbarPulseSlot = -1;
            _hotbarPulseFramesRemaining = 0;
            _lastHotbarTapTicks = 0;
            _prevGpLB = false;
            _prevGpRB = false;
            _prevGpLT = false;
            _prevGpRT = false;
            _prevGpX = false;
            _virtualCursorInit = false;
            _lastGamepadCursorTicks = 0;
        }

        public static void OnGamepadConnectionChanged(bool connected)
        {
            _fingers.Clear();
            _expiredIds.Clear();
            RadialOpen = false;
            RadialHoveredIndex = -1;
            _radialFingerId = -1;
            AutoMineLatched = false;
            _dashFramesRemaining = 0;
            _prevGpLB = false;
            _prevGpRB = false;
            _prevGpLT = false;
            _prevGpRT = false;
            _prevGpX = false;
            _virtualCursorInit = false;
            _lastGamepadCursorTicks = 0;
            if (!connected)
                QuickDockExpanded = false;
        }

        public static void SetEditMode(bool enabled, BridgeConfig cfg)
        {
            CloseRenameModal();
            SensPanelOpen = false;
            CleanScreenshotMode = false;
            RadialOpen = false;
            RadialHoveredIndex = -1;
            _radialFingerId = -1;
            AutoMineLatched = false;
            LayoutEditMode = enabled;
            KeyPickerOpen = false;
            KeyPickerModsTab = false;
            ModKeybindPage = 0;
            RadialEditorOpen = false;
            EditingRadialSlice = false;
            ActiveSnapGuideX = -1f;
            ActiveSnapGuideY = -1f;
            _draggingTarget = -1;
            _draggingFingerId = -1;
            _dragMovedSignificantly = false;
            _lastResetConfirmTicks = 0;
            _fingers.Clear();

            if (enabled)
            {
                cfg?.EnsureCustomButtonsSeeded();
                if (SelectedEditTarget < 0 && cfg != null && cfg.CustomButtons.Count > 0)
                    SelectedEditTarget = CustomTargetBase;
            }
            else if (cfg != null)
            {
                TrySaveConfig(cfg);
            }
        }

        public static CustomTouchButton AddCustomButton(BridgeConfig cfg, string label, string binding, float scale = 1.0f, bool isToggle = false)
        {
            if (cfg == null)
                return null;

            cfg.EnsureCustomButtonsSeeded();
            if (cfg.CustomButtons.Count >= 24)
            {
                Main.NewText("Universal KB/M Bridge: Maximum of 24 buttons reached.", new Color(248, 113, 113));
                return null;
            }

            int idx = cfg.CustomButtons.Count;
            // Stagger new buttons cleanly in the center-right zone so they never pile on top of each other
            float x = Math.Clamp(0.62f - (idx % 3) * 0.095f, 0.36f, 0.85f);
            float y = Math.Clamp(0.66f + ((idx / 3) % 3) * 0.11f, 0.42f, 0.88f);
            string safeBinding = string.IsNullOrWhiteSpace(binding) ? "R" : binding.Trim();
            string safeLabel = string.IsNullOrWhiteSpace(label) ? ProfileManager.ShortLabelForBinding(safeBinding) : SanitizeLabel(label);

            var btn = new CustomTouchButton(
                safeLabel,
                safeBinding,
                isToggle,
                x,
                y,
                Math.Clamp(scale, 0.50f, 2.20f),
                idx % ProfileManager.ButtonPalette.Length);

            cfg.CustomButtons.Add(btn);
            SelectedEditTarget = CustomTargetBase + (cfg.CustomButtons.Count - 1);
            TrySaveConfig(cfg);
            return btn;
        }

        public static bool DeleteCustomButton(BridgeConfig cfg, int index)
        {
            if (cfg == null)
                return false;

            cfg.EnsureCustomButtonsSeeded();
            if (index < 0 || index >= cfg.CustomButtons.Count)
                return false;

            cfg.CustomButtons.RemoveAt(index);
            _toggledCustomIndices.Clear();
            KeyPickerOpen = false;
            CloseRenameModal();

            if (cfg.CustomButtons.Count == 0)
                SelectedEditTarget = -1;
            else
                SelectedEditTarget = CustomTargetBase + Math.Min(index, cfg.CustomButtons.Count - 1);

            TrySaveConfig(cfg);
            return true;
        }

        public static string GetSelectedTargetSummary(BridgeConfig cfg)
        {
            if (cfg == null || SelectedEditTarget < 0)
                return "Tap any button or stick to select, or tap + ADD";

            if (SelectedEditTarget >= CustomTargetBase)
            {
                int idx = SelectedEditTarget - CustomTargetBase;
                if (cfg.CustomButtons != null && idx >= 0 && idx < cfg.CustomButtons.Count)
                {
                    CustomTouchButton b = cfg.CustomButtons[idx];
                    return $"#{idx + 1} '{b.Label}'  |  Bind: {b.Binding}  |  Size: {b.Scale:0.00}x  |  {(b.IsToggle ? "TOGGLE" : "HOLD")}";
                }
                return "Tap any button to select";
            }

            if (SelectedEditTarget == 9)
            {
                string stickOut = cfg.JoystickOutputMode switch
                {
                    1 => "ARROWS",
                    2 => "TRIGS",
                    _ => "WASD"
                };
                string vis = cfg.EnableVirtualJoystick ? (cfg.FloatingJoystick ? "FLOAT" : "FIXED") : "HIDDEN";
                return $"Move Stick ({vis})  |  Out: {stickOut}  |  Radius: {(int)(cfg.JoystickRadiusScale * 100f)}%";
            }

            if (SelectedEditTarget == 10)
                return "KBM Quick Dock  |  Drag anywhere on screen";

            return "Tap any button or stick to select, or tap + ADD";
        }

        public static void AdjustSelectedSize(BridgeConfig cfg, float delta)
        {
            if (cfg == null || SelectedEditTarget < 0)
                return;

            if (SelectedEditTarget >= CustomTargetBase)
            {
                int idx = SelectedEditTarget - CustomTargetBase;
                if (cfg.CustomButtons != null && idx >= 0 && idx < cfg.CustomButtons.Count)
                {
                    cfg.CustomButtons[idx].Scale = Math.Clamp(cfg.CustomButtons[idx].Scale + delta, 0.50f, 2.20f);
                    TrySaveConfig(cfg);
                }
                return;
            }

            if (SelectedEditTarget == 9)
                cfg.JoystickRadiusScale = Math.Clamp(cfg.JoystickRadiusScale + (delta > 0f ? 0.01f : -0.01f), 0.07f, 0.24f);
            TrySaveConfig(cfg);
        }

        public static void ResetButtonPositions(BridgeConfig cfg)
        {
            if (cfg == null)
                return;

            LayoutShareCodec.ApplyBuiltInSlotPreset(cfg, Math.Clamp(cfg.ActiveLayoutSlot, 0, 2));
            LayoutShareCodec.SaveActiveToSlot(cfg);
            _toggledCustomIndices.Clear();
            SelectedEditTarget = cfg.CustomButtons.Count > 0 ? CustomTargetBase : -1;
            TrySaveConfig(cfg);
        }

        public static void SaveConfigNow(BridgeConfig cfg)
        {
            TrySaveConfig(cfg);
        }

        public static string SanitizeLabel(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return "BTN";
            string s = raw.Trim();
            return s.Length > 8 ? s.Substring(0, 8) : s;
        }

        public static float GetCurrentIdleFadeFactor(BridgeConfig cfg)
        {
            if (cfg == null || !cfg.EnableIdleAutoFade || LayoutEditMode || SensPanelOpen || RadialOpen || AutoMineLatched)
                return 1.0f;

            if (_fingers.Count > 0 || _lastTouchActivityTicks <= 0)
                return 1.0f;

            double idleSec = (Stopwatch.GetTimestamp() - _lastTouchActivityTicks) / (double)Stopwatch.Frequency;
            double delay = Math.Max(1.0, cfg.IdleFadeSeconds);
            if (idleSec <= delay)
                return 1.0f;

            float t = (float)Math.Clamp((idleSec - delay) / 0.85, 0.0, 1.0);
            float targetRatio = Math.Clamp(cfg.IdleFadeOpacity / Math.Max(0.15f, cfg.VirtualButtonOpacity), 0.12f, 1.0f);
            return 1.0f + (targetRatio - 1.0f) * t;
        }

        public static bool IsSelectedButtonRadial(BridgeConfig cfg)
        {
            int cIdx = SelectedCustomIndex;
            if (cfg?.CustomButtons == null || cIdx < 0 || cIdx >= cfg.CustomButtons.Count)
                return false;
            CustomTouchButton b = cfg.CustomButtons[cIdx];
            return b != null && ProfileManager.TryParseBinding(b.Binding, out SpecialBindingKind k, out _) && k == SpecialBindingKind.RadialWheel;
        }

        public static VirtualKbmState Route(RawInputSnapshot snap)
        {
            var cfg = ModContent.GetInstance<BridgeConfig>();
            var output = new VirtualKbmState();

            if (snap == null || cfg == null || !cfg.EnableBridge)
            {
                _fingers.Clear();
                output.Mode = BridgeMode.Passthrough;
                return output;
            }

            cfg.EnsureCustomButtonsSeeded();

            long now = snap.TimestampTicks;
            float dtSec = 1f / 60f;
            if (_lastFrameTicks > 0)
            {
                double dt = (now - _lastFrameTicks) / (double)Stopwatch.Frequency;
                dtSec = (float)Math.Clamp(dt, 0.002, 0.05);
            }
            _lastFrameTicks = now;
            float dtScale = dtSec * 60f;

            if (snap.TouchCount > 0)
                _lastTouchActivityTicks = now;

            bool touchRecentlyActive = _lastTouchActivityTicks > 0
                && ((now - _lastTouchActivityTicks) * 1000.0 / Stopwatch.Frequency) < 1000.0;
            output.TouchRecentlyActive = touchRecentlyActive;

            // Layout Edit Mode: freeze 3D camera completely & route touch exclusively to button studio
            if (LayoutEditMode && !snap.UiOpen)
            {
                HandleLayoutEditDrag(snap, cfg, now);
                output.Mode = snap.LockLatched ? BridgeMode.RelativeLock : BridgeMode.Passthrough;
                output.EditModeFreeze = true;
                output.ActiveRolesSummary = KeyPickerOpen ? "EDIT-KEYPICKER" : (RadialEditorOpen ? "EDIT-RADIAL" : (RenameModalOpen ? "EDIT-RENAME" : "EDIT-STUDIO"));
                return output;
            }

            _prevEditMouseLeft = false;

            // Determine active BridgeMode automatically using latched lock detection + ProfileMode
            if (snap.UiOpen)
                output.Mode = BridgeMode.MenuUi;
            else if (cfg.ProfileMode != BridgeProfileMode.TwoDUniversal && snap.LockLatched)
                output.Mode = BridgeMode.RelativeLock;
            else if (snap.GamePadConnected && cfg.EnableGamepadBridge && cfg.EnableGamepadVirtualCursor)
                output.Mode = BridgeMode.AbsoluteCursor;
            else
                output.Mode = BridgeMode.Passthrough;

            // Consume any edge-triggered wheel steps from custom buttons
            if (_pendingCustomWheelSteps != 0)
            {
                output.ScrollDeltaStep += _pendingCustomWheelSteps;
                _pendingCustomWheelSteps = 0;
            }

            // Emit short D1..D0 key pulse after a hotbar tap or WHL+/WHL- press
            if (_hotbarPulseFramesRemaining > 0 && _hotbarPulseSlot >= 0 && _hotbarPulseSlot <= 9 && output.Mode != BridgeMode.MenuUi)
            {
                output.AddExtraKey(HotbarSlotToKey(_hotbarPulseSlot));
                _hotbarPulseFramesRemaining--;
                if (_hotbarPulseFramesRemaining <= 0)
                    _hotbarPulseSlot = -1;
            }

            // Emit short pulse after releasing a Radial Wheel slice so keys/triggers register reliably
            if (_radialPulseFrames > 0 && !string.IsNullOrEmpty(_radialPulseBinding) && output.Mode != BridgeMode.MenuUi)
            {
                ApplyCustomBindingContinuous(_radialPulseBinding, output);
                _radialPulseFrames--;
                if (_radialPulseFrames <= 0)
                    _radialPulseBinding = "";
            }

            // Emit crisp 2-tap directional DASH pulse (frames 10..8 ON -> 7..5 OFF -> 4..1 ON)
            if (_dashFramesRemaining > 0 && output.Mode != BridgeMode.MenuUi)
            {
                bool pulseOn = _dashFramesRemaining >= 8 || _dashFramesRemaining <= 4;
                if (pulseOn)
                {
                    if (_dashDirection < 0) output.KeyA = true;
                    else output.KeyD = true;
                }
                _dashFramesRemaining--;
            }

            // Manage native Android Gyroscope 3D aiming cleanly
            bool wantGyro = cfg.EnableGyroLook && output.Mode == BridgeMode.RelativeLock && !LayoutEditMode;
            AndroidGyroProvider.EnsureRunning(cfg.EnableGyroLook && cfg.EnableBridge);
            if (wantGyro)
            {
                AndroidGyroProvider.ConsumeLookDelta(cfg, out float gdx, out float gdy);
                output.LookDeltaX += gdx;
                output.LookDeltaY += gdy;
            }

            // Process any active fullscreen-map close verification / M-key fallback pulse safely (never re-opens map)
            if (_mapCloseKeyPulseFrames > 0)
            {
                if (!RawInputCollector.IsFullscreenMapOpen())
                {
                    _mapCloseKeyPulseFrames = 0;
                    _mapCloseVerifyPending = false;
                }
                else
                {
                    output.UiPulseKey = Keys.M;
                    _mapCloseKeyPulseFrames--;
                }
            }
            else if (_mapCloseVerifyPending)
            {
                if (!RawInputCollector.IsFullscreenMapOpen())
                {
                    _mapCloseVerifyPending = false;
                }
                else if (((now - _mapCloseVerifyTicks) * 1000.0 / Stopwatch.Frequency) >= 45.0)
                {
                    // A mod restored Main.mapFullscreen from its own internal flag -> send a single clean M pulse
                    _mapCloseVerifyPending = false;
                    _mapCloseKeyPulseFrames = 3;
                    output.UiPulseKey = Keys.M;
                }
            }

            if (!Main.playerInventory)
            {
                InvShiftLatched = false;
                InvAltLatched = false;
                ActiveInvHelperIndex = -1;
            }
            if (!RawInputCollector.IsFullscreenMapOpen())
                ActiveMapZoomDir = 0;

            // Clear gameplay touch tracking when menus open, while keeping Map Close/Zoom & Inventory/Chest helpers tappable
            if (output.Mode == BridgeMode.MenuUi)
            {
                _fingers.Clear();
                SensPanelOpen = false;
                RadialOpen = false;
                RadialHoveredIndex = -1;
                _radialFingerId = -1;
                AutoMineLatched = false;
                _dashFramesRemaining = 0;
                if (!Main.gameMenu && !Main.ingameOptionsWindow && cfg.EnableTouchBridge)
                {
                    RouteUiUtilityButtons(snap, cfg, output, now);
                }
                if (Main.playerInventory && cfg.EnableInventoryHelpers)
                {
                    output.InvShiftHeld = InvShiftLatched;
                    output.InvAltHeld = InvAltLatched;
                }
            }
            else if (cfg.EnableTouchBridge && snap.TouchApiAvailable)
            {
                RouteTouchPanel(snap, cfg, output, now);
            }

            // Physical GamePad routing (works in RelativeLock, AbsoluteCursor, and MenuUi)
            if (cfg.EnableGamepadBridge && snap.GamePadConnected)
            {
                RouteGamePad(snap, cfg, output, now, dtSec, dtScale);
            }
            else
            {
                _prevGpLB = false;
                _prevGpRB = false;
                _prevGpLT = false;
                _prevGpRT = false;
                _prevGpX = false;
            }

            // Track last horizontal movement direction for smart directional DASH
            if (output.KeyA && !output.KeyD) _lastMoveDir = -1;
            else if (output.KeyD && !output.KeyA) _lastMoveDir = 1;
            else if (Main.LocalPlayer != null && Main.LocalPlayer.direction != 0) _lastMoveDir = Main.LocalPlayer.direction;

            // Apply active toggle-latched buttons & LMB Auto-Mine lock when not in menus
            if (output.Mode != BridgeMode.MenuUi)
            {
                if (AutoMineLatched && cfg.EnableLmbAutoMineLock)
                {
                    output.MouseLeft = true;
                    output.BtnLeftActive = true;
                    output.AutoMineLatched = true;
                }

                if (cfg.ToggleCrouch && CrouchToggleLatched)
                {
                    output.KeyCrouch = true;
                    output.BtnCrouchActive = true;
                }

                for (int i = 0; i < cfg.CustomButtons.Count; i++)
                {
                    CustomTouchButton b = cfg.CustomButtons[i];
                    if (b != null && b.IsToggle && _toggledCustomIndices.Contains(i))
                    {
                        output.MarkCustomActive(i);
                        ApplyCustomBindingContinuous(b.Binding, output);
                    }
                }
            }

            output.ActiveRolesSummary = BuildRolesSummary();
            return output;
        }

        private static void ApplyCustomBindingOnPress(string binding, long now)
        {
            if (!ProfileManager.TryParseBinding(binding, out SpecialBindingKind kind, out _))
                return;

            switch (kind)
            {
                case SpecialBindingKind.WheelUp:
                    _pendingCustomWheelSteps += 1;
                    StepHotbarSlot(+1, now);
                    break;
                case SpecialBindingKind.WheelDown:
                    _pendingCustomWheelSteps -= 1;
                    StepHotbarSlot(-1, now);
                    break;
                case SpecialBindingKind.Inventory:
                    TriggerInventoryToggle(now);
                    break;
                case SpecialBindingKind.ShowKeyboard:
                    TriggerKeyboardShow(now);
                    break;
                case SpecialBindingKind.OpenSettings:
                    TriggerSettingsMenu(now);
                    break;
                case SpecialBindingKind.Dash:
                    TriggerDirectionalDash();
                    break;
                case SpecialBindingKind.MouseLeft:
                    HandleLmbPressEdge(now);
                    break;
            }
        }

        private static void TriggerDirectionalDash()
        {
            _dashDirection = _lastMoveDir < 0 ? -1 : 1;
            _dashFramesRemaining = 10;
        }

        private static void HandleLmbPressEdge(long now)
        {
            // Auto-Mine ONLY latches via upward swipe on LMB (never double-tap).
            // Tapping LMB once while latched cancels Auto-Mine cleanly.
            if (AutoMineLatched)
                AutoMineLatched = false;
        }

        private static void ApplyCustomBindingContinuous(string binding, VirtualKbmState output)
        {
            if (!ProfileManager.TryParseBinding(binding, out SpecialBindingKind kind, out Keys key))
                return;

            switch (kind)
            {
                case SpecialBindingKind.Key:
                    output.AddExtraKey(key);
                    break;
                case SpecialBindingKind.MouseLeft:
                    output.MouseLeft = true;
                    break;
                case SpecialBindingKind.MouseRight:
                    output.MouseRight = true;
                    break;
                case SpecialBindingKind.MouseMiddle:
                    output.MouseMiddle = true;
                    break;
                case SpecialBindingKind.Jump:
                    output.KeySpace = true;
                    break;
                case SpecialBindingKind.Grapple:
                    output.TriggerGrapple = true;
                    break;
                case SpecialBindingKind.QuickMount:
                    output.TriggerMount = true;
                    break;
                case SpecialBindingKind.QuickHeal:
                    output.TriggerHeal = true;
                    break;
                case SpecialBindingKind.QuickMana:
                    output.TriggerMana = true;
                    break;
                case SpecialBindingKind.QuickBuff:
                    output.TriggerBuff = true;
                    break;
                case SpecialBindingKind.SmartCursor:
                    output.TriggerSmartCursor = true;
                    break;
                case SpecialBindingKind.ModKeybind:
                    output.AddModKeybind(binding);
                    break;
            }
        }

        private static void RouteTouchPanel(RawInputSnapshot snap, BridgeConfig cfg, VirtualKbmState output, long now)
        {
            float aspect = snap.BackBufferW / (float)Math.Max(1, snap.BackBufferH);
            bool coreButtonsActive = ProfileManager.ShouldShowCoreButtons(cfg, output.Mode, false);
            bool customButtonsActive = ProfileManager.ShouldShowCustomButtons(cfg, output.Mode, false);
            bool joystickActive = ProfileManager.ShouldShowJoystick(cfg, output.Mode, false);

            // 1. Ingest all current TouchPanel contacts
            for (int i = 0; i < snap.Touches.Count; i++)
            {
                TouchFinger tf = snap.Touches[i];

                if (tf.IsReleased)
                {
                    if (RadialOpen && tf.Id == _radialFingerId)
                        CompleteRadialRelease(cfg, now);
                    _fingers.Remove(tf.Id);
                    continue;
                }

                bool isNew = !_fingers.TryGetValue(tf.Id, out TrackedFinger tracked);

                // If Android reused finger ID #1 with a fresh Pressed event, re-classify cleanly
                if (!isNew && tf.IsPressed)
                {
                    float jumpDist = MathF.Abs(tf.X - tracked.LastX) + MathF.Abs(tf.Y - tracked.LastY);
                    double sinceLastMs = (now - tracked.LastEventTicks) * 1000.0 / Stopwatch.Frequency;
                    if (jumpDist > 40f || sinceLastMs > 120.0)
                    {
                        _fingers.Remove(tf.Id);
                        isNew = true;
                    }
                }

                if (isNew)
                {
                    // Check Live SENS mini-panel FIRST when open so tuning never leaks to camera/attack
                    if (SensPanelOpen && TryHandleSensPanelTap(tf.NormX, tf.NormY, cfg, now))
                    {
                        _fingers[tf.Id] = new TrackedFinger
                        {
                            Id = tf.Id,
                            Role = FingerRole.SensPanel,
                            StartX = tf.X,
                            StartY = tf.Y,
                            StartNormX = tf.NormX,
                            StartNormY = tf.NormY,
                            LastX = tf.X,
                            LastY = tf.Y,
                            LastNormX = tf.NormX,
                            LastNormY = tf.NormY,
                            LastEventTicks = now,
                        };
                        continue;
                    }

                    // Check Quick Dock tap FIRST so dock buttons never leak to camera/attack
                    if (cfg.ShowQuickDock && TryHandleQuickDockTap(tf.NormX, tf.NormY, cfg, now))
                    {
                        _fingers[tf.Id] = new TrackedFinger
                        {
                            Id = tf.Id,
                            Role = FingerRole.QuickDock,
                            StartX = tf.X,
                            StartY = tf.Y,
                            StartNormX = tf.NormX,
                            StartNormY = tf.NormY,
                            LastX = tf.X,
                            LastY = tf.Y,
                            LastNormX = tf.NormX,
                            LastNormY = tf.NormY,
                            LastEventTicks = now,
                        };
                        continue;
                    }

                    FingerRole role = ClassifyFingerDown(
                        tf.NormX,
                        tf.NormY,
                        aspect,
                        snap,
                        cfg,
                        coreButtonsActive,
                        customButtonsActive,
                        joystickActive,
                        output.Mode,
                        out int customIdx);

                    tracked = new TrackedFinger
                    {
                        Id = tf.Id,
                        Role = role,
                        CustomIndex = customIdx,
                        StartX = tf.X,
                        StartY = tf.Y,
                        StartNormX = tf.NormX,
                        StartNormY = tf.NormY,
                        LastX = tf.X,
                        LastY = tf.Y,
                        LastNormX = tf.NormX,
                        LastNormY = tf.NormY,
                        LastEventTicks = now,
                    };
                    _fingers[tf.Id] = tracked;

                    // Handle edge-triggered Hotbar, Inventory, Wheel, & Toggle buttons cleanly on finger-down
                    if (role == FingerRole.HotbarSlot && customIdx >= 0 && customIdx <= 9)
                    {
                        SelectHotbarSlot(customIdx, now);
                    }
                    else if (role == FingerRole.ButtonInventory)
                    {
                        TriggerInventoryToggle(now);
                    }
                    else if (role == FingerRole.ButtonSettings)
                    {
                        TriggerSettingsMenu(now);
                    }
                    else if (role == FingerRole.ButtonKeyboard)
                    {
                        TriggerKeyboardShow(now);
                    }
                    else if (role == FingerRole.ButtonCrouch && cfg.ToggleCrouch)
                    {
                        CrouchToggleLatched = !CrouchToggleLatched;
                    }
                    else if (role == FingerRole.RadialWheel && customIdx >= 0 && customIdx < cfg.CustomButtons.Count)
                    {
                        CustomTouchButton btn = cfg.CustomButtons[customIdx];
                        RadialOpen = true;
                        _radialFingerId = tf.Id;
                        RadialHoveredIndex = -1;
                        RadialOriginNormX = Math.Clamp(btn != null ? btn.X : tf.NormX, 0.16f, 0.84f);
                        RadialOriginNormY = Math.Clamp(btn != null ? btn.Y : tf.NormY, 0.24f, 0.76f);
                    }
                    else if (role == FingerRole.CustomButton && customIdx >= 0 && customIdx < cfg.CustomButtons.Count)
                    {
                        CustomTouchButton btn = cfg.CustomButtons[customIdx];
                        if (btn != null)
                        {
                            ApplyCustomBindingOnPress(btn.Binding, now);
                            if (btn.IsToggle)
                            {
                                if (!_toggledCustomIndices.Remove(customIdx))
                                    _toggledCustomIndices.Add(customIdx);
                            }
                        }
                    }

                    continue;
                }

                // Existing finger moved or repeated
                float rawDx = tf.X - tracked.LastX;
                float rawDy = tf.Y - tracked.LastY;
                tracked.LastX = tf.X;
                tracked.LastY = tf.Y;
                tracked.LastNormX = tf.NormX;
                tracked.LastNormY = tf.NormY;
                tracked.LastEventTicks = now;

                if (tracked.Role == FingerRole.RadialWheel && RadialOpen && tf.Id == _radialFingerId)
                {
                    UpdateRadialHover(tf.NormX, tf.NormY, aspect, cfg);
                }
                else if (tracked.Role == FingerRole.CustomButton && !tracked.LmbSwipeConsumed
                    && tracked.CustomIndex >= 0 && tracked.CustomIndex < cfg.CustomButtons.Count)
                {
                    CustomTouchButton mb = cfg.CustomButtons[tracked.CustomIndex];
                    if (mb != null && ProfileManager.TryParseBinding(mb.Binding, out SpecialBindingKind mk, out _) && mk == SpecialBindingKind.MouseLeft)
                    {
                        float totalDx = tf.X - tracked.StartX;
                        float totalDy = tf.Y - tracked.StartY;
                        if (cfg.EnableLmbSwipeHotbar && MathF.Abs(totalDx) > 46f && MathF.Abs(totalDy) < 34f)
                        {
                            StepHotbarSlot(totalDx > 0f ? +1 : -1, now);
                            tracked.LmbSwipeConsumed = true;
                            AutoMineLatched = false;
                        }
                        else if (cfg.EnableLmbAutoMineLock && totalDy < -56f && MathF.Abs(totalDx) < 40f)
                        {
                            AutoMineLatched = true;
                            tracked.LmbSwipeConsumed = true;
                        }
                    }
                }
                else if (tracked.Role == FingerRole.CameraLook && output.Mode == BridgeMode.RelativeLock)
                {
                    if (MathF.Abs(rawDx) <= cfg.IgnoreJumpThresholdPixels && MathF.Abs(rawDy) <= cfg.IgnoreJumpThresholdPixels)
                    {
                        float accelMult = 1.0f;
                        if (cfg.EnableLookAcceleration)
                        {
                            float speedPx = MathF.Sqrt(rawDx * rawDx + rawDy * rawDy);
                            // Gentle 1:1 precision below 4px/frame, smooth boost up to 1.85x on fast flicks
                            float boost = Math.Clamp((speedPx - 4f) / 28f, 0f, 1f);
                            accelMult = 1.0f + boost * 0.85f;
                        }

                        float lx = rawDx * cfg.TouchLookSensitivity * accelMult;
                        float ly = rawDy * cfg.TouchLookSensitivity * cfg.VerticalSensitivityMultiplier * accelMult;
                        if (cfg.InvertY)
                            ly = -ly;

                        output.LookDeltaX += lx;
                        output.LookDeltaY += ly;
                    }
                }
            }

            // 2. Expire stale fingers safely (fail-safe if a Released event is ever missed)
            double buttonHoldTimeoutMs = Math.Max(60, cfg.TouchButtonHoldMs);
            const double lookTimeoutMs = 240.0;
            double stickTimeoutMs = Math.Max(220.0, buttonHoldTimeoutMs + 80.0);
            bool rawAnyBtn = snap.MouseLeft || snap.MouseRight;
            bool rawMouseValid = snap.MouseX >= 0 && snap.MouseY >= 0;
            float rawMouseNormX = snap.MouseX / (float)Math.Max(1, snap.BackBufferW);
            float rawMouseNormY = snap.MouseY / (float)Math.Max(1, snap.BackBufferH);

            _expiredIds.Clear();
            foreach (KeyValuePair<int, TrackedFinger> kvp in _fingers)
            {
                TrackedFinger f = kvp.Value;
                double ageMs = (now - f.LastEventTicks) * 1000.0 / Stopwatch.Frequency;

                if (IsButtonRole(f.Role))
                {
                    float radiusScale = cfg.ButtonRadiusScale * 1.65f;
                    bool stationaryHoldAlive = rawAnyBtn && rawMouseValid
                        && IsNearPoint(rawMouseNormX, rawMouseNormY, f.LastNormX, f.LastNormY, aspect, radiusScale);

                    if (!stationaryHoldAlive && ageMs > buttonHoldTimeoutMs)
                        _expiredIds.Add(kvp.Key);
                }
                else if (f.Role == FingerRole.LeftMoveZone)
                {
                    bool stationaryStickAlive = rawAnyBtn && rawMouseValid
                        && IsNearPoint(rawMouseNormX, rawMouseNormY, f.LastNormX, f.LastNormY, aspect, cfg.JoystickRadiusScale * 1.35f);

                    if (!stationaryStickAlive && ageMs > stickTimeoutMs)
                        _expiredIds.Add(kvp.Key);
                }
                else
                {
                    if (ageMs > lookTimeoutMs)
                        _expiredIds.Add(kvp.Key);
                }
            }

            for (int i = 0; i < _expiredIds.Count; i++)
            {
                if (RadialOpen && _expiredIds[i] == _radialFingerId)
                    CompleteRadialRelease(cfg, now);
                _fingers.Remove(_expiredIds[i]);
            }

            // 3. Emit active virtual button & built-in WASD joystick states from surviving fingers
            float stickRadiusPx = Math.Max(42f, snap.BackBufferH * cfg.JoystickRadiusScale);
            float stickDz = Math.Clamp(cfg.JoystickDeadzone, 0.08f, 0.45f);

            foreach (TrackedFinger f in _fingers.Values)
            {
                switch (f.Role)
                {
                    case FingerRole.ButtonInventory:
                        output.BtnInvActive = true;
                        break;

                    case FingerRole.ButtonSettings:
                        output.BtnSettingsActive = true;
                        break;

                    case FingerRole.ButtonKeyboard:
                        output.BtnKeyboardActive = true;
                        break;

                    case FingerRole.ButtonLeftClick:
                        output.MouseLeft = true;
                        output.BtnLeftActive = true;
                        break;

                    case FingerRole.ButtonRightClick:
                        output.MouseRight = true;
                        output.BtnRightActive = true;
                        break;

                    case FingerRole.ButtonJump:
                        output.KeySpace = true;
                        output.BtnJumpActive = true;
                        break;

                    case FingerRole.ButtonCrouch:
                        if (!cfg.ToggleCrouch)
                        {
                            output.KeyCrouch = true;
                            output.BtnCrouchActive = true;
                        }
                        break;

                    case FingerRole.RadialWheel:
                        if (f.CustomIndex >= 0)
                            output.MarkCustomActive(f.CustomIndex);
                        break;

                    case FingerRole.CustomButton:
                        if (!f.LmbSwipeConsumed && f.CustomIndex >= 0 && f.CustomIndex < cfg.CustomButtons.Count)
                        {
                            CustomTouchButton b = cfg.CustomButtons[f.CustomIndex];
                            if (b != null && !b.IsToggle)
                            {
                                output.MarkCustomActive(f.CustomIndex);
                                ApplyCustomBindingContinuous(b.Binding, output);
                            }
                        }
                        break;

                    case FingerRole.LeftMoveZone:
                        if (cfg.EnableVirtualJoystick)
                        {
                            float originX = cfg.FloatingJoystick ? f.StartX : cfg.JoystickX * snap.BackBufferW;
                            float originY = cfg.FloatingJoystick ? f.StartY : cfg.JoystickY * snap.BackBufferH;
                            float dx = f.LastX - originX;
                            float dy = f.LastY - originY;
                            float dist = MathF.Sqrt(dx * dx + dy * dy);

                            float clampedX = dist > stickRadiusPx ? (dx / dist) * stickRadiusPx : dx;
                            float clampedY = dist > stickRadiusPx ? (dy / dist) * stickRadiusPx : dy;
                            float nx = clampedX / stickRadiusPx;
                            float ny = clampedY / stickRadiusPx;

                            output.JoystickActive = true;
                            output.JoystickOriginNormX = cfg.FloatingJoystick ? f.StartNormX : cfg.JoystickX;
                            output.JoystickOriginNormY = cfg.FloatingJoystick ? f.StartNormY : cfg.JoystickY;
                            output.JoystickKnobX = nx;
                            output.JoystickKnobY = ny;

                            if (nx < -stickDz) output.KeyA = true;
                            if (nx > stickDz) output.KeyD = true;
                            if (ny < -stickDz) output.KeyW = true;
                            if (ny > stickDz) output.KeyS = true;
                        }
                        break;
                }
            }
        }

        private static Keys HotbarSlotToKey(int slot)
        {
            return slot switch
            {
                0 => Keys.D1,
                1 => Keys.D2,
                2 => Keys.D3,
                3 => Keys.D4,
                4 => Keys.D5,
                5 => Keys.D6,
                6 => Keys.D7,
                7 => Keys.D8,
                8 => Keys.D9,
                9 => Keys.D0,
                _ => Keys.None
            };
        }

        private static bool TryHitTestHotbarSlot(float nx, float ny, RawInputSnapshot snap, out int slot)
        {
            slot = -1;
            if (snap == null || snap.BackBufferW <= 0 || snap.BackBufferH <= 0)
                return false;

            // 1. When Pocket Launcher's movable Mobile Hotbar is active, ONLY hit-test its real moved rectangles.
            //    Never fall through to the hardcoded top-left vanilla hitbox when the user moved the hotbar!
            if (LauncherOverlaySuppressor.IsLauncherHotbarControlling)
                return LauncherOverlaySuppressor.TryHitTestLauncherHotbar(nx, ny, snap, out slot);

            // 2. Vanilla top-left PC hotbar hit-test ONLY when Vanilla: Hotbar is actually visible
            if (!LauncherOverlaySuppressor.IsVanillaHotbarVisible)
                return false;

            float uiScale = Math.Max(0.5f, Main.UIScale);
            float uiX = (nx * snap.BackBufferW) / uiScale;
            float uiY = (ny * snap.BackBufferH) / uiScale;

            // Generous vertical touch band around vanilla top-left hotbar (drawn at y ~ 20..72 UI px)
            if (uiY < 6f || uiY > 92f || uiX < 10f || uiX > 520f)
                return false;

            float[] scales = Main.hotbarScale;
            int selected = Main.LocalPlayer != null ? Main.LocalPlayer.selectedItem : 0;
            float x = 20f;

            for (int i = 0; i < 10; i++)
            {
                float sc = (scales != null && scales.Length > i && scales[i] > 0.3f)
                    ? scales[i]
                    : (i == selected ? 1.0f : 0.75f);

                float w = 52f * sc;
                float left = (i == 0) ? x - 8f : x - 2f;
                float right = x + w + 2f;

                if (uiX >= left && uiX <= right)
                {
                    slot = i;
                    return true;
                }

                x += (int)w + 4;
            }

            return false;
        }

        private static void SelectHotbarSlot(int slot, long now)
        {
            if (slot < 0 || slot > 9)
                return;

            if (_lastHotbarTapTicks > 0 && ((now - _lastHotbarTapTicks) * 1000.0 / Stopwatch.Frequency) < 90.0)
                return;

            _lastHotbarTapTicks = now;
            _hotbarPulseSlot = slot;
            _hotbarPulseFramesRemaining = 4;

            try
            {
                Player p = Main.LocalPlayer;
                if (p != null && !p.dead && p.itemAnimation == 0)
                    p.selectedItem = slot;
            }
            catch
            {
                // Key pulse D1..D0 still handles selection safely
            }
        }

        private static void StepHotbarSlot(int delta, long now)
        {
            if (Main.playerInventory)
                return;

            int cur = 0;
            try
            {
                Player p = Main.LocalPlayer;
                if (p != null && p.selectedItem >= 0 && p.selectedItem <= 9)
                    cur = p.selectedItem;
            }
            catch
            {
                cur = 0;
            }

            int next = (cur + delta) % 10;
            if (next < 0)
                next += 10;

            SelectHotbarSlot(next, now);
        }

        private static void RouteUiUtilityButtons(RawInputSnapshot snap, BridgeConfig cfg, VirtualKbmState output, long now)
        {
            ActiveInvHelperIndex = -1;
            ActiveMapZoomDir = 0;

            // 1. Fullscreen Map Helpers: [X CLOSE] and [-]/[+] Zoom (works on Vanilla Terraria & TerraVoxel 3D Map)
            if (RawInputCollector.IsFullscreenMapOpen())
            {
                static NormRect Pad(NormRect r, float p) => new NormRect(Math.Max(0f, r.X - p), Math.Max(0f, r.Y - p), r.W + p * 2f, r.H + p * 2f);
                NormRect closeHit = Pad(EditStudioLayout.GetMapCloseButtonRect(), 0.012f);
                NormRect zoomOutHit = Pad(EditStudioLayout.GetMapZoomOutRect(), 0.008f);
                NormRect zoomInHit = Pad(EditStudioLayout.GetMapZoomInRect(), 0.008f);

                bool hitClose = false, pressClose = false;
                bool hitZoomOut = false, pressZoomOut = false;
                bool hitZoomIn = false, pressZoomIn = false;

                if (snap.TouchApiAvailable && snap.Touches.Count > 0)
                {
                    for (int i = 0; i < snap.Touches.Count; i++)
                    {
                        TouchFinger tf = snap.Touches[i];
                        if (tf.IsReleased)
                            continue;
                        if (closeHit.Contains(tf.NormX, tf.NormY))
                        {
                            hitClose = true;
                            if (tf.IsPressed) pressClose = true;
                            break;
                        }
                        if (cfg.EnableMapZoomHelpers && zoomOutHit.Contains(tf.NormX, tf.NormY))
                        {
                            hitZoomOut = true;
                            if (tf.IsPressed) pressZoomOut = true;
                            break;
                        }
                        if (cfg.EnableMapZoomHelpers && zoomInHit.Contains(tf.NormX, tf.NormY))
                        {
                            hitZoomIn = true;
                            if (tf.IsPressed) pressZoomIn = true;
                            break;
                        }
                    }
                }
                else if (snap.MouseLeft && snap.BackBufferW > 0 && snap.BackBufferH > 0)
                {
                    float mnx = snap.MouseX / (float)snap.BackBufferW;
                    float mny = snap.MouseY / (float)snap.BackBufferH;
                    if (closeHit.Contains(mnx, mny))
                    {
                        hitClose = true;
                        if (!_prevMapCloseMouseLeft) pressClose = true;
                    }
                    else if (cfg.EnableMapZoomHelpers && zoomOutHit.Contains(mnx, mny))
                    {
                        hitZoomOut = true;
                        if (!_prevMapCloseMouseLeft) pressZoomOut = true;
                    }
                    else if (cfg.EnableMapZoomHelpers && zoomInHit.Contains(mnx, mny))
                    {
                        hitZoomIn = true;
                        if (!_prevMapCloseMouseLeft) pressZoomIn = true;
                    }
                }

                _prevMapCloseMouseLeft = snap.MouseLeft;

                if (hitClose)
                {
                    output.BtnMapCloseActive = true;
                    if (pressClose)
                        TriggerMapClose(now);
                    return;
                }

                if (hitZoomOut || hitZoomIn)
                {
                    output.BtnMapZoomActive = true;
                    ActiveMapZoomDir = hitZoomIn ? +1 : -1;
                    bool pressedEdge = hitZoomIn ? pressZoomIn : pressZoomOut;
                    double sinceZoomMs = _lastMapZoomTicks > 0
                        ? (now - _lastMapZoomTicks) * 1000.0 / Stopwatch.Frequency
                        : 999.0;
                    if (pressedEdge || sinceZoomMs >= 85.0)
                    {
                        _lastMapZoomTicks = now;
                        ApplyFullscreenMapZoom(hitZoomIn, output);
                    }
                    return;
                }
            }
            else
            {
                _prevMapCloseMouseLeft = false;
            }

            if (Main.inFancyUI)
                return;

            bool inInventory = Main.playerInventory;
            bool inTextUi = Main.drawingPlayerChat || Main.editSign || Main.editChest;

            // 2. PC Inventory & Chest Touch Helper Bar (SHIFT / ALT + LOOT / DEP / STACK when chest open)
            if (inInventory && cfg.EnableInventoryHelpers)
            {
                bool chestOpen = Main.LocalPlayer != null && Main.LocalPlayer.chest != -1;
                int helperCount = chestOpen ? 5 : 2;
                int hitIdx = -1;
                bool pressedEdge = false;

                if (snap.TouchApiAvailable && snap.Touches.Count > 0)
                {
                    for (int i = 0; i < snap.Touches.Count && hitIdx < 0; i++)
                    {
                        TouchFinger tf = snap.Touches[i];
                        if (tf.IsReleased)
                            continue;
                        for (int h = 0; h < helperCount; h++)
                        {
                            NormRect hr = EditStudioLayout.GetInvHelperPillRect(h, chestOpen);
                            var pad = new NormRect(Math.Max(0f, hr.X - 0.005f), Math.Max(0f, hr.Y - 0.010f), hr.W + 0.010f, hr.H + 0.020f);
                            if (pad.Contains(tf.NormX, tf.NormY))
                            {
                                hitIdx = h;
                                if (tf.IsPressed) pressedEdge = true;
                                break;
                            }
                        }
                    }
                }
                else if (snap.MouseLeft && snap.BackBufferW > 0 && snap.BackBufferH > 0)
                {
                    float mnx = snap.MouseX / (float)snap.BackBufferW;
                    float mny = snap.MouseY / (float)snap.BackBufferH;
                    for (int h = 0; h < helperCount; h++)
                    {
                        NormRect hr = EditStudioLayout.GetInvHelperPillRect(h, chestOpen);
                        if (hr.Contains(mnx, mny))
                        {
                            hitIdx = h;
                            if (!_prevInvHelperMouseLeft) pressedEdge = true;
                            break;
                        }
                    }
                }

                _prevInvHelperMouseLeft = snap.MouseLeft;

                if (hitIdx >= 0)
                {
                    output.BtnInvHelperActive = true;
                    ActiveInvHelperIndex = hitIdx;
                    if (pressedEdge)
                        TriggerInvHelperAction(hitIdx, now);
                    return;
                }
            }
            else
            {
                _prevInvHelperMouseLeft = false;
            }

            if (!snap.TouchApiAvailable || cfg.CustomButtons == null || cfg.CustomButtons.Count == 0)
                return;

            float aspect = snap.BackBufferW / (float)Math.Max(1, snap.BackBufferH);
            if (!inInventory && !inTextUi)
                return;

            for (int i = 0; i < snap.Touches.Count; i++)
            {
                TouchFinger tf = snap.Touches[i];
                if (tf.IsReleased)
                    continue;

                for (int bIdx = cfg.CustomButtons.Count - 1; bIdx >= 0; bIdx--)
                {
                    CustomTouchButton b = cfg.CustomButtons[bIdx];
                    if (b == null || !ProfileManager.TryParseBinding(b.Binding, out SpecialBindingKind kind, out _))
                        continue;

                    bool allowed = kind switch
                    {
                        SpecialBindingKind.Inventory => inInventory,
                        SpecialBindingKind.OpenSettings => inInventory,
                        SpecialBindingKind.ShowKeyboard => inInventory || inTextUi,
                        _ => false
                    };
                    if (!allowed)
                        continue;

                    float r = cfg.ButtonRadiusScale * 0.90f * Math.Clamp(b.Scale, 0.50f, 2.20f);
                    if (!IsNearPoint(tf.NormX, tf.NormY, b.X, b.Y, aspect, r))
                        continue;

                    output.MarkCustomActive(bIdx);
                    if (kind == SpecialBindingKind.Inventory)
                    {
                        output.BtnInvActive = true;
                        if (tf.IsPressed) TriggerInventoryToggle(now);
                    }
                    else if (kind == SpecialBindingKind.OpenSettings)
                    {
                        output.BtnSettingsActive = true;
                        if (tf.IsPressed) TriggerSettingsMenu(now);
                    }
                    else if (kind == SpecialBindingKind.ShowKeyboard)
                    {
                        output.BtnKeyboardActive = true;
                        if (tf.IsPressed) TriggerKeyboardShow(now);
                    }
                    return;
                }
            }
        }

        private static void TriggerSettingsMenu(long now)
        {
            if (_lastSettingsTapTicks > 0 && ((now - _lastSettingsTapTicks) * 1000.0 / Stopwatch.Frequency) < 250.0)
                return;

            _lastSettingsTapTicks = now;
            LauncherOverlaySuppressor.OpenSettingsPauseMenu();
        }

        private static void TriggerKeyboardShow(long now)
        {
            if (_lastKeyboardTapTicks > 0 && ((now - _lastKeyboardTapTicks) * 1000.0 / Stopwatch.Frequency) < 250.0)
                return;

            _lastKeyboardTapTicks = now;
            LauncherOverlaySuppressor.TryShowNativeKeyboard();
        }

        private static void TriggerMapClose(long now)
        {
            if (_lastMapCloseTapTicks > 0 && ((now - _lastMapCloseTapTicks) * 1000.0 / Stopwatch.Frequency) < 260.0)
                return;

            _lastMapCloseTapTicks = now;

            bool hadVanillaMap = Main.mapFullscreen;
            if (Main.mapFullscreen)
                Main.mapFullscreen = false;

            VirtualKbmEmitter.TryCloseExternal3DMap();

            if (RawInputCollector.IsFullscreenMapOpen())
            {
                // Still open via a read-only external map flag -> immediately pulse M key
                _mapCloseKeyPulseFrames = 3;
                _mapCloseVerifyPending = false;
            }
            else if (hadVanillaMap)
            {
                // Verify on the next tick in case a mod mirrors its own private map flag back into Main.mapFullscreen
                _mapCloseVerifyPending = true;
                _mapCloseVerifyTicks = now;
            }
        }

        private static void ApplyFullscreenMapZoom(bool zoomIn, VirtualKbmState output)
        {
            // Adjust vanilla fullscreen map scale smoothly AND emit scroll delta for TerraVoxel 3D map
            if (Main.mapFullscreen)
            {
                float cur = Main.mapFullscreenScale > 0.1f ? Main.mapFullscreenScale : 2.5f;
                Main.mapFullscreenScale = Math.Clamp(cur * (zoomIn ? 1.18f : 0.85f), 1.0f, 16.0f);
            }
            output.ScrollDeltaStep += zoomIn ? +1 : -1;
        }

        private static void TriggerInvHelperAction(int helperIndex, long now)
        {
            if (_lastInvHelperTapTicks > 0 && ((now - _lastInvHelperTapTicks) * 1000.0 / Stopwatch.Frequency) < 180.0)
                return;

            _lastInvHelperTapTicks = now;

            switch (helperIndex)
            {
                case 0: // SHIFT (Quick Move / Quick Stack / Quick Trash)
                    InvShiftLatched = !InvShiftLatched;
                    if (InvShiftLatched) InvAltLatched = false;
                    break;
                case 1: // ALT (Favorite Item)
                    InvAltLatched = !InvAltLatched;
                    if (InvAltLatched) InvShiftLatched = false;
                    break;
                case 2: // LOOT ALL
                    InvokeChestUiAction(0);
                    break;
                case 3: // DEPOSIT ALL
                    InvokeChestUiAction(1);
                    break;
                case 4: // QUICK STACK
                    InvokeChestUiAction(2);
                    break;
            }
        }

        private static void InvokeChestUiAction(int actionId)
        {
            if (Main.LocalPlayer == null || Main.LocalPlayer.chest == -1)
                return;

            if (!_chestUiProbed)
            {
                _chestUiProbed = true;
                try
                {
                    Assembly terrAsm = typeof(Main).Assembly;
                    Type chestUi = terrAsm.GetType("Terraria.UI.ChestUI");
                    Type ctcType = terrAsm.GetType("Terraria.DataStructures.ContainerTransferContext");
                    const BindingFlags st = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
                    if (chestUi != null)
                    {
                        _chestLootAllMethod = chestUi.GetMethod("LootAll", st);
                        _chestDepositAllMethod = chestUi.GetMethod("DepositAll", st);
                        _chestQuickStackMethod = chestUi.GetMethod("QuickStack", st);
                    }
                    if (ctcType != null)
                    {
                        _transferContextFromUnknown = ctcType.GetMethod("FromUnknown", st, null, new[] { typeof(Player) }, null);
                    }
                }
                catch
                {
                    // Safe fallback if ChestUI metadata differs
                }
            }

            MethodInfo target = actionId switch
            {
                0 => _chestLootAllMethod,
                1 => _chestDepositAllMethod,
                2 => _chestQuickStackMethod,
                _ => null
            };
            if (target == null)
                return;

            try
            {
                ParameterInfo[] ps = target.GetParameters();
                if (ps.Length == 0)
                {
                    target.Invoke(null, null);
                    return;
                }

                object[] args = new object[ps.Length];
                for (int i = 0; i < ps.Length; i++)
                {
                    Type pt = ps[i].ParameterType;
                    if (pt.Name == "ContainerTransferContext")
                    {
                        args[i] = _transferContextFromUnknown != null
                            ? _transferContextFromUnknown.Invoke(null, new object[] { Main.LocalPlayer })
                            : Activator.CreateInstance(pt);
                    }
                    else if (ps[i].HasDefaultValue)
                    {
                        args[i] = ps[i].DefaultValue;
                    }
                    else if (pt == typeof(bool))
                    {
                        args[i] = false;
                    }
                    else
                    {
                        args[i] = pt.IsValueType ? Activator.CreateInstance(pt) : null;
                    }
                }
                target.Invoke(null, args);
            }
            catch
            {
                // Keep inventory UI safe on unexpected chest state
            }
        }

        private static void TriggerInventoryToggle(long now)
        {
            if (_lastInvTapTicks > 0 && ((now - _lastInvTapTicks) * 1000.0 / Stopwatch.Frequency) < 220.0)
                return;

            _lastInvTapTicks = now;
            Main.playerInventory = !Main.playerInventory;
            if (Main.playerInventory)
            {
                try
                {
                    Recipe.FindRecipes();
                }
                catch
                {
                    // Safe fallback
                }
            }
        }

        private static bool TryHandleQuickDockTap(float nx, float ny, BridgeConfig cfg, long now)
        {
            if (_lastDockTapTicks > 0 && ((now - _lastDockTapTicks) * 1000.0 / Stopwatch.Frequency) < 180.0)
                return false;

            float cx = cfg.QuickDockX;
            float cy = cfg.QuickDockY;

            // Main KBM toggle pill hitbox
            if (MathF.Abs(nx - cx) <= 0.042f && MathF.Abs(ny - (cy + 0.020f)) <= 0.028f)
            {
                QuickDockExpanded = !QuickDockExpanded;
                _lastDockTapTicks = now;
                return true;
            }

            if (!QuickDockExpanded)
                return false;

            // Expanded 6-pill sub-row: EDIT | SENS | HUD | LOCK | HIDE | CLN
            float rowY = cy > 0.78f ? (cy - 0.052f) : (cy + 0.072f);
            if (MathF.Abs(ny - rowY) > 0.030f)
                return false;

            float baseCx = Math.Clamp(cx, 0.19f, 0.81f);
            const float step = 0.060f;
            float x0 = baseCx - step * 2.5f;

            if (MathF.Abs(nx - (x0 + step * 0f)) <= 0.027f)
            {
                SetEditMode(!LayoutEditMode, cfg);
                _lastDockTapTicks = now;
                Main.NewText($"Universal KB/M Bridge Studio: {(LayoutEditMode ? "ON (camera frozen — edit all controls)" : "OFF (saved)")}", new Color(250, 204, 21));
                return true;
            }

            if (MathF.Abs(nx - (x0 + step * 1f)) <= 0.027f)
            {
                if (!LayoutEditMode)
                {
                    CleanScreenshotMode = false;
                    SensPanelOpen = !SensPanelOpen;
                }
                _lastDockTapTicks = now;
                return true;
            }

            if (MathF.Abs(nx - (x0 + step * 2f)) <= 0.027f)
            {
                LiveInputHud.Visible = !LiveInputHud.Visible;
                _lastDockTapTicks = now;
                return true;
            }

            if (MathF.Abs(nx - (x0 + step * 3f)) <= 0.027f)
            {
                VirtualKbmEmitter.ToggleManualLock();
                _lastDockTapTicks = now;
                Main.NewText($"Universal KB/M Bridge Cursor Lock: {(VirtualKbmEmitter.IsLockLatched ? "LATCHED" : "UNLOCKED")}", new Color(251, 146, 60));
                return true;
            }

            if (MathF.Abs(nx - (x0 + step * 4f)) <= 0.027f)
            {
                bool nextHide = !(cfg.AutoHideLauncherOverlay || cfg.LockPcHudOnTouch);
                cfg.UserDisabledAutoHide = !nextHide;
                cfg.AutoHideLauncherOverlay = nextHide;
                cfg.LockPcHudOnTouch = nextHide;
                if (nextHide)
                    cfg.AutoHideOnlyInLockMode = false;
                TrySaveConfig(cfg);
                _lastDockTapTicks = now;
                string modeMsg = nextHide
                    ? "PC HUD Lock & Launcher Auto-Hide: ON (Bridge Controls Active)"
                    : (cfg.AutoHideBridgeWhenLauncherVisible ? "Hybrid Mode: Launcher Controls Active (Bridge buttons hidden, 3D Look active)" : "Launcher Auto-Hide: OFF");
                Main.NewText(modeMsg, new Color(110, 231, 183));
                return true;
            }

            if (MathF.Abs(nx - (x0 + step * 5f)) <= 0.027f)
            {
                CleanScreenshotMode = !CleanScreenshotMode;
                if (CleanScreenshotMode)
                {
                    SensPanelOpen = false;
                    QuickDockExpanded = false;
                    LiveInputHud.Visible = false;
                }
                _lastDockTapTicks = now;
                return true;
            }

            return false;
        }

        private static bool TryHandleSensPanelTap(float nx, float ny, BridgeConfig cfg, long now)
        {
            NormRect panel = EditStudioLayout.GetSensPanelRect(cfg.QuickDockX, cfg.QuickDockY);
            if (!panel.Contains(nx, ny))
                return false;

            if (_lastEditUiTapTicks > 0 && ((now - _lastEditUiTapTicks) * 1000.0 / Stopwatch.Frequency) < 120.0)
                return true;

            _lastEditUiTapTicks = now;

            if (EditStudioLayout.GetSensCloseRect(panel).Contains(nx, ny))
            {
                SensPanelOpen = false;
                return true;
            }

            // Row 0: Look Speed
            if (EditStudioLayout.GetSensRowMinusRect(panel, 0).Contains(nx, ny))
            {
                cfg.TouchLookSensitivity = MathF.Round(Math.Clamp(cfg.TouchLookSensitivity - 0.05f, 0.05f, 2.00f) * 100f) / 100f;
                TrySaveConfig(cfg);
                return true;
            }
            if (EditStudioLayout.GetSensRowPlusRect(panel, 0).Contains(nx, ny))
            {
                cfg.TouchLookSensitivity = MathF.Round(Math.Clamp(cfg.TouchLookSensitivity + 0.05f, 0.05f, 2.00f) * 100f) / 100f;
                TrySaveConfig(cfg);
                return true;
            }

            // Row 1: Vertical Y Scale
            if (EditStudioLayout.GetSensRowMinusRect(panel, 1).Contains(nx, ny))
            {
                cfg.VerticalSensitivityMultiplier = MathF.Round(Math.Clamp(cfg.VerticalSensitivityMultiplier - 0.05f, 0.20f, 1.50f) * 100f) / 100f;
                TrySaveConfig(cfg);
                return true;
            }
            if (EditStudioLayout.GetSensRowPlusRect(panel, 1).Contains(nx, ny))
            {
                cfg.VerticalSensitivityMultiplier = MathF.Round(Math.Clamp(cfg.VerticalSensitivityMultiplier + 0.05f, 0.20f, 1.50f) * 100f) / 100f;
                TrySaveConfig(cfg);
                return true;
            }

            // Row 2: Max Turn Cap
            if (EditStudioLayout.GetSensRowMinusRect(panel, 2).Contains(nx, ny))
            {
                cfg.MaxTurnPixelsPerFrame = Math.Clamp(cfg.MaxTurnPixelsPerFrame - 2, 6, 60);
                TrySaveConfig(cfg);
                return true;
            }
            if (EditStudioLayout.GetSensRowPlusRect(panel, 2).Contains(nx, ny))
            {
                cfg.MaxTurnPixelsPerFrame = Math.Clamp(cfg.MaxTurnPixelsPerFrame + 2, 6, 60);
                TrySaveConfig(cfg);
                return true;
            }

            // Row 3: Gyro Sensitivity
            if (EditStudioLayout.GetSensRowMinusRect(panel, 3).Contains(nx, ny))
            {
                cfg.GyroSensitivity = MathF.Round(Math.Clamp(cfg.GyroSensitivity - 0.15f, 0.10f, 4.00f) * 100f) / 100f;
                TrySaveConfig(cfg);
                return true;
            }
            if (EditStudioLayout.GetSensRowPlusRect(panel, 3).Contains(nx, ny))
            {
                cfg.GyroSensitivity = MathF.Round(Math.Clamp(cfg.GyroSensitivity + 0.15f, 0.10f, 4.00f) * 100f) / 100f;
                TrySaveConfig(cfg);
                return true;
            }

            // Row 4: ACCEL | INV-Y | GYRO
            if (EditStudioLayout.GetSensToggleRect(panel, 0).Contains(nx, ny))
            {
                cfg.EnableLookAcceleration = !cfg.EnableLookAcceleration;
                TrySaveConfig(cfg);
                return true;
            }
            if (EditStudioLayout.GetSensToggleRect(panel, 1).Contains(nx, ny))
            {
                cfg.InvertY = !cfg.InvertY;
                TrySaveConfig(cfg);
                return true;
            }
            if (EditStudioLayout.GetSensToggleRect(panel, 2).Contains(nx, ny))
            {
                cfg.EnableGyroLook = !cfg.EnableGyroLook;
                AndroidGyroProvider.EnsureRunning(cfg.EnableGyroLook && cfg.EnableBridge);
                TrySaveConfig(cfg);
                Main.NewText($"Android Gyroscope 3D Aim: {(cfg.EnableGyroLook ? $"ON ({AndroidGyroProvider.StatusSummary})" : "OFF")}", new Color(56, 189, 248));
                return true;
            }

            // Row 5: LMB Gestures -> AUTO-ATK (upward swipe) | SWP-ITEM (left/right swipe)
            if (EditStudioLayout.GetSensLmbGestureRect(panel, 0).Contains(nx, ny))
            {
                cfg.EnableLmbAutoMineLock = !cfg.EnableLmbAutoMineLock;
                if (!cfg.EnableLmbAutoMineLock)
                    AutoMineLatched = false;
                TrySaveConfig(cfg);
                Main.NewText($"LMB Upward-Swipe Auto-Attack: {(cfg.EnableLmbAutoMineLock ? "ON" : "OFF")}", new Color(250, 204, 21));
                return true;
            }
            if (EditStudioLayout.GetSensLmbGestureRect(panel, 1).Contains(nx, ny))
            {
                cfg.EnableLmbSwipeHotbar = !cfg.EnableLmbSwipeHotbar;
                TrySaveConfig(cfg);
                Main.NewText($"LMB Left/Right Swipe Item Switch: {(cfg.EnableLmbSwipeHotbar ? "ON" : "OFF")}", new Color(56, 189, 248));
                return true;
            }

            // Row 6: 1-tap Visual Style Switcher (Fargo -> Calamity -> Default SVG -> Classic PE -> Glass)
            if (EditStudioLayout.GetSensStyleRect(panel).Contains(nx, ny))
            {
                CycleVisualStyle(cfg);
                return true;
            }

            return true;
        }

        public static void CycleVisualStyle(BridgeConfig cfg)
        {
            if (cfg == null)
                return;
            cfg.VisualStyle = LauncherSkinLoader.NextStyle(cfg.VisualStyle);
            TrySaveConfig(cfg);
            Main.NewText($"Control Style -> {LauncherSkinLoader.GetStyleDisplayName(cfg.VisualStyle)}", new Color(56, 189, 248));
        }

        private static void UpdateRadialHover(float nx, float ny, float aspect, BridgeConfig cfg)
        {
            if (cfg?.RadialSlices == null || cfg.RadialSlices.Count == 0)
            {
                RadialHoveredIndex = -1;
                return;
            }

            float dx = (nx - RadialOriginNormX) * aspect;
            float dy = ny - RadialOriginNormY;
            float dist = MathF.Sqrt(dx * dx + dy * dy);
            const float deadzoneR = 0.045f;
            if (dist < deadzoneR)
            {
                RadialHoveredIndex = -1;
                return;
            }

            int count = Math.Clamp(cfg.RadialSlices.Count, 1, 8);
            float sector = (2f * MathF.PI) / count;
            // Slice 0 sits directly at top (-pi/2)
            float ang = MathF.Atan2(dy, dx) + MathF.PI * 0.5f + sector * 0.5f;
            while (ang < 0f) ang += 2f * MathF.PI;
            int idx = (int)(ang / sector) % count;
            RadialHoveredIndex = Math.Clamp(idx, 0, count - 1);
        }

        private static void CompleteRadialRelease(BridgeConfig cfg, long now)
        {
            int hovered = RadialHoveredIndex;
            RadialOpen = false;
            RadialHoveredIndex = -1;
            _radialFingerId = -1;

            if (cfg?.RadialSlices == null || hovered < 0 || hovered >= cfg.RadialSlices.Count)
                return;

            RadialSlice slice = cfg.RadialSlices[hovered];
            if (slice == null || !ProfileManager.TryParseBinding(slice.Binding, out SpecialBindingKind kind, out _))
                return;

            if (kind == SpecialBindingKind.Inventory
                || kind == SpecialBindingKind.OpenSettings
                || kind == SpecialBindingKind.ShowKeyboard
                || kind == SpecialBindingKind.WheelUp
                || kind == SpecialBindingKind.WheelDown)
            {
                ApplyCustomBindingOnPress(slice.Binding, now);
            }
            else if (kind != SpecialBindingKind.RadialWheel)
            {
                _radialPulseBinding = slice.Binding;
                _radialPulseFrames = 6;
            }
        }

        private static Vector2 ApplyStickCurve(Vector2 stick, float deadzone, float curve)
        {
            float mag = stick.Length();
            if (mag <= deadzone)
                return Vector2.Zero;

            float norm = Math.Clamp((mag - deadzone) / Math.Max(0.05f, 1f - deadzone), 0f, 1f);
            float curved = MathF.Pow(norm, Math.Clamp(curve, 1f, 3f));
            return (stick / mag) * curved;
        }

        private static void RouteGamePad(RawInputSnapshot snap, BridgeConfig cfg, VirtualKbmState output, long now, float dtSec, float dtScale)
        {
            float dz = Math.Clamp(cfg.GamepadDeadzone, 0.05f, 0.45f);
            float curve = Math.Clamp(cfg.GamepadResponseCurve, 1.0f, 3.0f);

            bool southpaw = cfg.ControllerPreset == GamepadPreset.Southpaw;
            bool bumperAttack = cfg.ControllerPreset == GamepadPreset.BumperAttack;

            Vector2 moveStick = southpaw ? snap.RightStick : snap.LeftStick;
            Vector2 lookStick = southpaw ? snap.LeftStick : snap.RightStick;

            bool rtDown = snap.RightTrigger > 0.35f;
            bool ltDown = snap.LeftTrigger > 0.35f;

            if (output.Mode != BridgeMode.MenuUi)
            {
                if (moveStick.Y > dz || snap.GpDUp) output.KeyW = true;
                if (moveStick.Y < -dz || snap.GpDDown) output.KeyS = true;
                if (moveStick.X < -dz || snap.GpDLeft) output.KeyA = true;
                if (moveStick.X > dz || snap.GpDRight) output.KeyD = true;

                if (snap.GpA) output.KeySpace = true;

                if (cfg.ToggleCrouch)
                {
                    if (snap.GpX && !_prevGpX)
                        CrouchToggleLatched = !CrouchToggleLatched;
                }
                else if (snap.GpX)
                {
                    output.KeyCrouch = true;
                }

                if (snap.GpB) output.KeyInteract = true;
                if (snap.GpY && cfg.CustomButtons != null && cfg.CustomButtons.Count > 0)
                    ApplyCustomBindingContinuous(cfg.CustomButtons[0].Binding, output);

                if (bumperAttack)
                {
                    if (snap.GpRB) output.MouseLeft = true;
                    if (snap.GpLB || snap.GpB) output.MouseRight = true;
                    if (ltDown && !_prevGpLT) output.ScrollDeltaStep -= 1;
                    if (rtDown && !_prevGpRT) output.ScrollDeltaStep += 1;
                }
                else
                {
                    if (rtDown) output.MouseLeft = true;
                    if (ltDown || snap.GpB) output.MouseRight = true;
                    if (snap.GpLB && !_prevGpLB) output.ScrollDeltaStep -= 1;
                    if (snap.GpRB && !_prevGpRB) output.ScrollDeltaStep += 1;
                }
            }
            else
            {
                if (rtDown || snap.GpA) output.MouseLeft = true;
                if (ltDown || snap.GpB) output.MouseRight = true;
            }

            _prevGpLB = snap.GpLB;
            _prevGpRB = snap.GpRB;
            _prevGpLT = ltDown;
            _prevGpRT = rtDown;
            _prevGpX = snap.GpX;

            Vector2 curvedLook = ApplyStickCurve(lookStick, dz, curve);

            if (output.Mode == BridgeMode.RelativeLock)
            {
                if (curvedLook != Vector2.Zero)
                {
                    output.LookDeltaX += curvedLook.X * cfg.GamepadLookSensitivity * dtScale;
                    float sy = -curvedLook.Y * cfg.GamepadLookSensitivity * cfg.VerticalSensitivityMultiplier * dtScale;
                    output.LookDeltaY += cfg.InvertY ? -sy : sy;
                }
            }
            else if (cfg.EnableGamepadVirtualCursor)
            {
                if (!_virtualCursorInit)
                {
                    _virtualCursorX = snap.BackBufferW * 0.5f;
                    _virtualCursorY = snap.BackBufferH * 0.5f;
                    _virtualCursorInit = true;
                }

                Vector2 cursorStick = output.Mode == BridgeMode.MenuUi && lookStick.LengthSquared() < dz * dz
                    ? ApplyStickCurve(moveStick, dz, curve)
                    : curvedLook;

                if (cursorStick != Vector2.Zero)
                {
                    _virtualCursorX = Math.Clamp(_virtualCursorX + cursorStick.X * cfg.GamepadCursorSpeed * dtSec, 0f, snap.BackBufferW);
                    _virtualCursorY = Math.Clamp(_virtualCursorY - cursorStick.Y * cfg.GamepadCursorSpeed * dtSec, 0f, snap.BackBufferH);
                    _lastGamepadCursorTicks = now;
                }

                bool cursorRecent = _lastGamepadCursorTicks > 0
                    && ((now - _lastGamepadCursorTicks) * 1000.0 / Stopwatch.Frequency) < 1500.0;

                if (cursorRecent && !output.TouchRecentlyActive)
                {
                    output.VirtualCursorActive = true;
                    output.VirtualCursorX = _virtualCursorX;
                    output.VirtualCursorY = _virtualCursorY;
                }
            }
        }

        private static bool IsButtonRole(FingerRole role)
        {
            return role == FingerRole.ButtonInventory
                || role == FingerRole.ButtonSettings
                || role == FingerRole.ButtonKeyboard
                || role == FingerRole.ButtonLeftClick
                || role == FingerRole.ButtonRightClick
                || role == FingerRole.ButtonJump
                || role == FingerRole.ButtonCrouch
                || role == FingerRole.RadialWheel
                || role == FingerRole.CustomButton;
        }

        private static FingerRole ClassifyFingerDown(
            float nx,
            float ny,
            float aspect,
            RawInputSnapshot snap,
            BridgeConfig cfg,
            bool coreButtonsActive,
            bool customButtonsActive,
            bool joystickActive,
            BridgeMode mode,
            out int customIndex)
        {
            customIndex = -1;
            if (CleanScreenshotMode || (cfg.AutoHideTouchOnGamepad && snap.GamePadConnected))
                return mode == BridgeMode.RelativeLock ? FingerRole.CameraLook : FingerRole.Ignored;

            float baseR = cfg.ButtonRadiusScale;

            // 0. Direct touch-to-select on Terraria's top-left horizontal PC hotbar (works in both 3D lock & 2D)
            if (cfg.EnableTouchHotbar && !Main.playerInventory && TryHitTestHotbarSlot(nx, ny, snap, out int hotbarSlot))
            {
                customIndex = hotbarSlot;
                return FingerRole.HotbarSlot;
            }

            // 1. Check ALL Unified Touch Buttons (reverse order so top-drawn button wins overlap)
            if ((customButtonsActive || coreButtonsActive) && cfg.CustomButtons != null)
            {
                for (int i = cfg.CustomButtons.Count - 1; i >= 0; i--)
                {
                    CustomTouchButton b = cfg.CustomButtons[i];
                    if (b == null) continue;
                    float cr = baseR * 0.90f * Math.Clamp(b.Scale, 0.50f, 2.20f);
                    if (IsNearPoint(nx, ny, b.X, b.Y, aspect, cr))
                    {
                        customIndex = i;
                        if (ProfileManager.TryParseBinding(b.Binding, out SpecialBindingKind bKind, out _) && bKind == SpecialBindingKind.RadialWheel)
                            return FingerRole.RadialWheel;
                        return FingerRole.CustomButton;
                    }
                }
            }

            // 2. Editable Move Joystick (works anywhere on screen; floating zone avoids top-left hotbar)
            if (joystickActive)
            {
                if (IsNearPoint(nx, ny, cfg.JoystickX, cfg.JoystickY, aspect, cfg.JoystickRadiusScale * 1.18f))
                    return FingerRole.LeftMoveZone;

                if (cfg.FloatingJoystick)
                {
                    if (cfg.JoystickX <= 0.50f && nx < cfg.LeftDeadZoneRatio && ny > 0.44f)
                        return FingerRole.LeftMoveZone;
                    if (cfg.JoystickX > 0.50f && IsNearPoint(nx, ny, cfg.JoystickX, cfg.JoystickY, aspect, cfg.JoystickRadiusScale * 1.65f))
                        return FingerRole.LeftMoveZone;
                }
            }

            // 5. Left deadzone (hotbar, quick potions, settings)
            if (nx < cfg.LeftDeadZoneRatio)
                return FingerRole.Ignored;

            // 6. Top-right HUD / minimap exclusion zone
            if (nx > 0.72f && ny < 0.38f)
                return FingerRole.Ignored;

            // 7. Empty right-side screen space -> pure Camera Look (respects Hybrid Mode setting)
            if (mode == BridgeMode.RelativeLock)
            {
                if (ProfileManager.IsHybridLauncherMode(cfg) && !cfg.KeepCameraSwipeInHybridMode)
                    return FingerRole.Ignored;
                return FingerRole.CameraLook;
            }
            return FingerRole.Ignored;
        }

        private static void FinishEditDrag(BridgeConfig cfg, long now)
        {
            if (_draggingTarget == 10 && !_dragMovedSignificantly)
            {
                QuickDockExpanded = !QuickDockExpanded;
                _lastDockTapTicks = now;
            }
            else if (_draggingTarget >= 0)
            {
                TrySaveConfig(cfg);
            }

            ActiveSnapGuideX = -1f;
            ActiveSnapGuideY = -1f;
            _draggingTarget = -1;
            _draggingFingerId = -1;
            _dragMovedSignificantly = false;
        }

        private static void HandleLayoutEditDrag(RawInputSnapshot snap, BridgeConfig cfg, long now)
        {
            float aspect = snap.BackBufferW / (float)Math.Max(1, snap.BackBufferH);

            if (snap.Touches.Count > 0)
            {
                TouchFinger tf = snap.Touches[0];
                if (tf.IsReleased)
                {
                    FinishEditDrag(cfg, now);
                    return;
                }

                if (_draggingFingerId < 0)
                {
                    if (tf.IsPressed && HandleEditPress(tf.NormX, tf.NormY, aspect, cfg, now, tf.Id))
                        return;
                }
                else if (_draggingTarget >= 0 && tf.Id == _draggingFingerId && !KeyPickerOpen && !RadialEditorOpen && !RenameModalOpen)
                {
                    if (!_dragMovedSignificantly)
                    {
                        float dist = MathF.Abs(tf.NormX - _dragStartNormX) + MathF.Abs(tf.NormY - _dragStartNormY);
                        if (dist > 0.014f)
                            _dragMovedSignificantly = true;
                    }
                    if (_draggingTarget != 10 || _dragMovedSignificantly)
                        MoveTargetByIndex(cfg, _draggingTarget, tf.NormX, tf.NormY);
                }

                _prevEditMouseLeft = snap.MouseLeft;
                return;
            }

            // Desktop / simulated mouse fallback in EDIT mode
            if (snap.MouseLeft && snap.MouseX >= 0 && snap.MouseY >= 0)
            {
                float nx = Math.Clamp(snap.MouseX / (float)Math.Max(1, snap.BackBufferW), 0.02f, 0.98f);
                float ny = Math.Clamp(snap.MouseY / (float)Math.Max(1, snap.BackBufferH), 0.02f, 0.98f);

                if (!_prevEditMouseLeft)
                {
                    HandleEditPress(nx, ny, aspect, cfg, now, -99);
                }
                else if (_draggingTarget >= 0 && !KeyPickerOpen && !RadialEditorOpen && !RenameModalOpen)
                {
                    if (!_dragMovedSignificantly)
                    {
                        float dist = MathF.Abs(nx - _dragStartNormX) + MathF.Abs(ny - _dragStartNormY);
                        if (dist > 0.014f)
                            _dragMovedSignificantly = true;
                    }
                    if (_draggingTarget != 10 || _dragMovedSignificantly)
                        MoveTargetByIndex(cfg, _draggingTarget, nx, ny);
                }
            }
            else if (_draggingTarget >= 0 || _draggingFingerId >= 0)
            {
                FinishEditDrag(cfg, now);
            }

            _prevEditMouseLeft = snap.MouseLeft;
        }

        private static bool HandleEditPress(float nx, float ny, float aspect, BridgeConfig cfg, long now, int fingerId)
        {
            // 1. Compact Android Rename bar has top priority
            if (RenameModalOpen)
            {
                TryHandleRenameTap(nx, ny, cfg, now);
                return true;
            }

            // 2. Key & Mod Keybind Picker modal
            if (KeyPickerOpen)
            {
                TryHandleKeyPickerTap(nx, ny, cfg, now);
                return true;
            }

            // 2c. Visual Radial Wheel SLICES Editor modal
            if (RadialEditorOpen)
            {
                TryHandleRadialEditorTap(nx, ny, cfg, now);
                return true;
            }

            // 3. Expanded Quick Dock sub-buttons (EDIT | HUD | LOCK | HIDE) when expanded
            if (cfg.ShowQuickDock && QuickDockExpanded && TryHandleQuickDockSubRowTap(nx, ny, cfg, now))
                return true;

            // 4. Edit Studio 2-row Toolbar
            if (TryHandleEditToolbarTap(nx, ny, cfg, now))
                return true;

            // 5. KBM Quick Dock pill itself — tap toggles menu, drag relocates anywhere on screen
            if (cfg.ShowQuickDock && MathF.Abs(nx - cfg.QuickDockX) <= 0.045f && MathF.Abs(ny - (cfg.QuickDockY + 0.020f)) <= 0.030f)
            {
                SelectedEditTarget = 10;
                _draggingTarget = 10;
                _draggingFingerId = fingerId;
                _dragStartNormX = nx;
                _dragStartNormY = ny;
                _dragMovedSignificantly = false;
                return false;
            }

            // 6. Select & begin dragging any custom button, core button, Settings, KB, or WASD joystick
            int hit = HitTestEditTarget(nx, ny, aspect, cfg);
            if (hit >= 0)
            {
                SelectedEditTarget = hit;
                _draggingTarget = hit;
                _draggingFingerId = fingerId;
                _dragStartNormX = nx;
                _dragStartNormY = ny;
                _dragMovedSignificantly = false;
                return false;
            }

            return false;
        }

        private static bool TryHandleQuickDockSubRowTap(float nx, float ny, BridgeConfig cfg, long now)
        {
            if (_lastDockTapTicks > 0 && ((now - _lastDockTapTicks) * 1000.0 / Stopwatch.Frequency) < 180.0)
                return false;

            float cx = cfg.QuickDockX;
            float cy = cfg.QuickDockY;
            float rowY = cy > 0.78f ? (cy - 0.052f) : (cy + 0.072f);
            if (MathF.Abs(ny - rowY) > 0.030f)
                return false;

            float baseCx = Math.Clamp(cx, 0.19f, 0.81f);
            if (MathF.Abs(nx - baseCx) <= 0.185f)
            {
                return TryHandleQuickDockTap(nx, ny, cfg, now);
            }

            return false;
        }

        private static bool TryHandleEditToolbarTap(float nx, float ny, BridgeConfig cfg, long now)
        {
            if (!EditStudioLayout.GetToolbarPanelRect().Contains(nx, ny))
                return false;

            if (_lastEditUiTapTicks > 0 && ((now - _lastEditUiTapTicks) * 1000.0 / Stopwatch.Frequency) < 160.0)
                return true;

            for (int h = 0; h < EditStudioLayout.HeaderPillCount; h++)
            {
                if (!EditStudioLayout.GetHeaderPillRect(h).Contains(nx, ny))
                    continue;
                _lastEditUiTapTicks = now;
                ExecuteToolbarAction(EditStudioLayout.HeaderPillIds[h], cfg);
                return true;
            }

            for (int i = 0; i < EditStudioLayout.ToolbarSlotCount; i++)
            {
                if (!EditStudioLayout.GetToolbarButtonRect(i).Contains(nx, ny))
                    continue;

                _lastEditUiTapTicks = now;
                string action = EditStudioLayout.ToolbarActionIds[i];
                ExecuteToolbarAction(action, cfg);
                return true;
            }

            return true;
        }

        private static void ExecuteToolbarAction(string action, BridgeConfig cfg)
        {
            int cIdx = SelectedCustomIndex;
            CustomTouchButton selCustom = (cIdx >= 0 && cfg.CustomButtons != null && cIdx < cfg.CustomButtons.Count)
                ? cfg.CustomButtons[cIdx]
                : null;

            switch (action)
            {
                case "ADD":
                    var created = AddCustomButton(cfg, "R", "R", 1.0f, false);
                    if (created != null)
                        Main.NewText($"Added button #{cfg.CustomButtons.Count} ('{created.Label}' -> {created.Binding}). Drag it or tap KEY / NAME!", new Color(110, 231, 183));
                    break;

                case "SZ-":
                    AdjustSelectedSize(cfg, -0.10f);
                    break;

                case "SZ+":
                    AdjustSelectedSize(cfg, +0.10f);
                    break;

                case "KEY":
                    if (selCustom != null)
                    {
                        EditingRadialSlice = false;
                        KeyPickerOpen = true;
                                    RadialEditorOpen = false;
                        CloseRenameModal();
                    }
                    else if (SelectedEditTarget == 9)
                    {
                        cfg.JoystickOutputMode = (cfg.JoystickOutputMode + 1) % 3;
                        TrySaveConfig(cfg);
                        string modeName = cfg.JoystickOutputMode switch
                        {
                            1 => "Arrow Keys + Triggers",
                            2 => "Terraria Triggers Only (2D)",
                            _ => "WASD + Triggers"
                        };
                        Main.NewText($"Move Joystick Output -> {modeName}", new Color(56, 189, 248));
                    }
                    else
                    {
                        Main.NewText("Select any button or the Move Joystick to change its binding.", new Color(250, 204, 21));
                    }
                    break;

                case "NAME":
                    if (selCustom != null)
                    {
                        EditingRadialSlice = false;
                        OpenRenameModal(selCustom.Label ?? "");
                    }
                    else
                    {
                        Main.NewText("Select any button to rename it.", new Color(250, 204, 21));
                    }
                    break;

                case "MODE":
                    if (selCustom != null && IsSelectedButtonRadial(cfg))
                    {
                        RadialEditorOpen = !RadialEditorOpen;
                        KeyPickerOpen = false;
                                    CloseRenameModal();
                        SelectedRadialSlice = Math.Clamp(SelectedRadialSlice, 0, Math.Max(0, (cfg.RadialSlices?.Count ?? 1) - 1));
                    }
                    else if (selCustom != null)
                    {
                        selCustom.IsToggle = !selCustom.IsToggle;
                        _toggledCustomIndices.Remove(cIdx);
                        TrySaveConfig(cfg);
                    }
                    else if (SelectedEditTarget == 9)
                    {
                        cfg.FloatingJoystick = !cfg.FloatingJoystick;
                        TrySaveConfig(cfg);
                        Main.NewText($"Move Joystick Style -> {(cfg.FloatingJoystick ? "FLOATING (follows left thumb)" : "FIXED (anchored)")}", new Color(56, 189, 248));
                    }
                    break;

                case "CLR":
                    if (selCustom != null)
                    {
                        selCustom.ColorIndex = (selCustom.ColorIndex + 1) % ProfileManager.ButtonPalette.Length;
                        TrySaveConfig(cfg);
                    }
                    else if (SelectedEditTarget == 9)
                    {
                        cfg.JoystickColorIndex = (cfg.JoystickColorIndex + 1) % ProfileManager.ButtonPalette.Length;
                        TrySaveConfig(cfg);
                    }
                    break;

                case "SHP":
                    cfg.UseCircularButtons = !cfg.UseCircularButtons;
                    TrySaveConfig(cfg);
                    Main.NewText($"Button Shape: {(cfg.UseCircularButtons ? "ROUND (Circle)" : "SQUARE")}", new Color(56, 189, 248));
                    break;

                case "SNAP":
                    cfg.SnapToGrid = !cfg.SnapToGrid;
                    ActiveSnapGuideX = -1f;
                    ActiveSnapGuideY = -1f;
                    TrySaveConfig(cfg);
                    Main.NewText($"Edit Studio Alignment Snap: {(cfg.SnapToGrid ? "ON" : "OFF")}", new Color(56, 189, 248));
                    break;

                case "STYLE":
                    CycleVisualStyle(cfg);
                    break;

                case "SLOT":
                {
                    int next = (cfg.ActiveLayoutSlot + 1) % 3;
                    string slotName = LayoutShareCodec.SwitchSlot(cfg, next);
                    SelectedEditTarget = cfg.CustomButtons != null && cfg.CustomButtons.Count > 0 ? CustomTargetBase : 9;
                    TrySaveConfig(cfg);
                    Main.NewText($"Switched Layout Profile -> {slotName}", new Color(56, 189, 248));
                    break;
                }

                case "COPY":
                {
                    string code = LayoutShareCodec.ExportCode(cfg);
                    if (LayoutShareCodec.TrySetClipboard(code))
                        Main.NewText($"Copied layout code ({code.Length} chars) to clipboard! Share it on Discord.", new Color(110, 231, 183));
                    else
                        Main.NewText($"Layout Code: {code}", new Color(56, 189, 248));
                    break;
                }

                case "PASTE":
                {
                    string clip = LayoutShareCodec.TryGetClipboard();
                    if (LayoutShareCodec.TryImportCode(cfg, clip, out string msg))
                    {
                        SelectedEditTarget = cfg.CustomButtons != null && cfg.CustomButtons.Count > 0 ? CustomTargetBase : 9;
                        TrySaveConfig(cfg);
                        Main.NewText($"Layout Import OK: {msg}", new Color(110, 231, 183));
                    }
                    else
                    {
                        Main.NewText($"Layout Import Failed: {msg}", new Color(248, 113, 113));
                    }
                    break;
                }

                case "OP":
                {
                    float curOp = cfg.VirtualButtonOpacity;
                    cfg.VirtualButtonOpacity = curOp < 0.42f ? 0.50f
                        : (curOp < 0.62f ? 0.70f
                        : (curOp < 0.80f ? 0.85f
                        : (curOp < 0.96f ? 1.00f : 0.35f)));
                    TrySaveConfig(cfg);
                    Main.NewText($"Button Opacity -> {(int)(cfg.VirtualButtonOpacity * 100f)}%", new Color(56, 189, 248));
                    break;
                }

                case "LBL":
                    cfg.ShowMiniLabelWithIcon = !cfg.ShowMiniLabelWithIcon;
                    TrySaveConfig(cfg);
                    Main.NewText($"Icon + Mini-Label: {(cfg.ShowMiniLabelWithIcon ? "ON" : "OFF")}", new Color(56, 189, 248));
                    break;

                case "RST":
                {
                    long nowTicks = Stopwatch.GetTimestamp();
                    if (_lastResetConfirmTicks > 0 && ((nowTicks - _lastResetConfirmTicks) * 1000.0 / Stopwatch.Frequency) < 3500.0)
                    {
                        _lastResetConfirmTicks = 0;
                        ResetButtonPositions(cfg);
                        Main.NewText("Universal KB/M Bridge: Layout reset to v0.8.6 defaults.", new Color(110, 231, 183));
                    }
                    else
                    {
                        _lastResetConfirmTicks = nowTicks;
                        Main.NewText("Tap RST again within 3s to confirm resetting all controls to defaults.", new Color(250, 204, 21));
                    }
                    break;
                }

                case "DEL":
                    if (selCustom != null)
                    {
                        string removedName = selCustom.Label;
                        DeleteCustomButton(cfg, cIdx);
                        Main.NewText($"Deleted button '{removedName}'.", new Color(248, 113, 113));
                    }
                    else if (SelectedEditTarget == 9)
                    {
                        cfg.EnableVirtualJoystick = !cfg.EnableVirtualJoystick;
                        TrySaveConfig(cfg);
                        Main.NewText($"Move Joystick: {(cfg.EnableVirtualJoystick ? "SHOWN" : "HIDDEN (tap stick outline in EDIT to restore)")}", new Color(250, 204, 21));
                    }
                    else
                    {
                        Main.NewText("Select any button to delete it, or select the Move Joystick to hide/show it.", new Color(250, 204, 21));
                    }
                    break;

                case "DONE":
                    SetEditMode(false, cfg);
                    Main.NewText("Universal KB/M Bridge: Layout saved.", new Color(110, 231, 183));
                    break;
            }
        }

        private static void TryHandleKeyPickerTap(float nx, float ny, BridgeConfig cfg, long now)
        {
            if (_lastEditUiTapTicks > 0 && ((now - _lastEditUiTapTicks) * 1000.0 / Stopwatch.Frequency) < 140.0)
                return;

            _lastEditUiTapTicks = now;

            if (EditStudioLayout.GetKeyPickerCloseRect().Contains(nx, ny) || !EditStudioLayout.GetKeyPickerPanelRect().Contains(nx, ny))
            {
                KeyPickerOpen = false;
                return;
            }

            if (EditStudioLayout.GetKeyPickerKeysTabRect().Contains(nx, ny))
            {
                KeyPickerModsTab = false;
                return;
            }

            if (EditStudioLayout.GetKeyPickerModsTabRect().Contains(nx, ny))
            {
                KeyPickerModsTab = true;
                ModKeybindPage = 0;
                return;
            }

            if (KeyPickerModsTab)
            {
                IReadOnlyList<string> mods = ProfileManager.GetRegisteredModKeybinds();
                int totalPages = Math.Max(1, (mods.Count + EditStudioLayout.ModPickerPageSize - 1) / EditStudioLayout.ModPickerPageSize);

                if (EditStudioLayout.GetKeyPickerPrevPageRect().Contains(nx, ny))
                {
                    ModKeybindPage = (ModKeybindPage - 1 + totalPages) % totalPages;
                    return;
                }
                if (EditStudioLayout.GetKeyPickerNextPageRect().Contains(nx, ny))
                {
                    ModKeybindPage = (ModKeybindPage + 1) % totalPages;
                    return;
                }

                int start = ModKeybindPage * EditStudioLayout.ModPickerPageSize;
                for (int i = 0; i < EditStudioLayout.ModPickerPageSize; i++)
                {
                    int idx = start + i;
                    if (idx >= mods.Count)
                        break;
                    if (!EditStudioLayout.GetModPickerCellRect(i).Contains(nx, ny))
                        continue;

                    ApplyChosenBinding(cfg, mods[idx]);
                    return;
                }
                return;
            }

            int count = ProfileManager.KeyPickerChoices.Length;
            for (int i = 0; i < count; i++)
            {
                if (!EditStudioLayout.GetKeyPickerCellRect(i).Contains(nx, ny))
                    continue;

                ApplyChosenBinding(cfg, ProfileManager.KeyPickerChoices[i]);
                return;
            }
        }

        private static void ApplyChosenBinding(BridgeConfig cfg, string chosen)
        {
            if (cfg == null || string.IsNullOrWhiteSpace(chosen))
                return;

            if (EditingRadialSlice && cfg.RadialSlices != null && SelectedRadialSlice >= 0 && SelectedRadialSlice < cfg.RadialSlices.Count)
            {
                RadialSlice s = cfg.RadialSlices[SelectedRadialSlice];
                string oldDef = ProfileManager.ShortLabelForBinding(s.Binding);
                s.Binding = chosen;
                if (string.IsNullOrWhiteSpace(s.Label) || s.Label.Equals(oldDef, StringComparison.OrdinalIgnoreCase) || s.Label.Equals("ACT", StringComparison.OrdinalIgnoreCase))
                    s.Label = ProfileManager.ShortLabelForBinding(chosen);
                TrySaveConfig(cfg);
                KeyPickerOpen = false;
                Main.NewText($"Bound Radial Slice #{SelectedRadialSlice + 1} ('{s.Label}') -> {s.Binding}", new Color(110, 231, 183));
                return;
            }

            int cIdx = SelectedCustomIndex;
            if (cIdx < 0 || cfg.CustomButtons == null || cIdx >= cfg.CustomButtons.Count)
            {
                KeyPickerOpen = false;
                return;
            }

            CustomTouchButton btn = cfg.CustomButtons[cIdx];
            string oldDefaultLabel = ProfileManager.ShortLabelForBinding(btn.Binding);
            btn.Binding = chosen;
            if (string.IsNullOrWhiteSpace(btn.Label)
                || btn.Label.Equals(oldDefaultLabel, StringComparison.OrdinalIgnoreCase)
                || btn.Label.Equals("BTN", StringComparison.OrdinalIgnoreCase))
            {
                btn.Label = ProfileManager.ShortLabelForBinding(chosen);
            }

            TrySaveConfig(cfg);
            KeyPickerOpen = false;
            Main.NewText($"Bound button '{btn.Label}' -> {btn.Binding}", new Color(110, 231, 183));
        }

        private static void TryHandleRadialEditorTap(float nx, float ny, BridgeConfig cfg, long now)
        {
            if (_lastEditUiTapTicks > 0 && ((now - _lastEditUiTapTicks) * 1000.0 / Stopwatch.Frequency) < 140.0)
                return;

            _lastEditUiTapTicks = now;

            if (EditStudioLayout.GetRadialEditorCloseRect().Contains(nx, ny) || !EditStudioLayout.GetRadialEditorPanelRect().Contains(nx, ny))
            {
                RadialEditorOpen = false;
                EditingRadialSlice = false;
                return;
            }

            cfg.EnsureCustomButtonsSeeded();
            for (int i = 0; i < cfg.RadialSlices.Count && i < 8; i++)
            {
                if (EditStudioLayout.GetRadialEditorSliceRect(i).Contains(nx, ny))
                {
                    SelectedRadialSlice = i;
                    return;
                }
            }

            // Bottom 5 actions: 0=+ADD, 1=KEY/MOD, 2=RENAME, 3=CLR, 4=DEL
            if (EditStudioLayout.GetRadialEditorActionRect(0).Contains(nx, ny))
            {
                if (cfg.RadialSlices.Count >= 8)
                {
                    Main.NewText("Radial Wheel already has the maximum of 8 slices.", new Color(248, 113, 113));
                    return;
                }
                cfg.RadialSlices.Add(new RadialSlice("DASH", "Dash", "", cfg.RadialSlices.Count % ProfileManager.ButtonPalette.Length));
                SelectedRadialSlice = cfg.RadialSlices.Count - 1;
                TrySaveConfig(cfg);
                return;
            }

            if (SelectedRadialSlice < 0 || SelectedRadialSlice >= cfg.RadialSlices.Count)
                return;

            if (EditStudioLayout.GetRadialEditorActionRect(1).Contains(nx, ny))
            {
                EditingRadialSlice = true;
                KeyPickerOpen = true;
                return;
            }

            if (EditStudioLayout.GetRadialEditorActionRect(2).Contains(nx, ny))
            {
                EditingRadialSlice = true;
                OpenRenameModal(cfg.RadialSlices[SelectedRadialSlice].Label ?? "");
                return;
            }

            if (EditStudioLayout.GetRadialEditorActionRect(3).Contains(nx, ny))
            {
                RadialSlice s = cfg.RadialSlices[SelectedRadialSlice];
                s.ColorIndex = (s.ColorIndex + 1) % ProfileManager.ButtonPalette.Length;
                TrySaveConfig(cfg);
                return;
            }

            if (EditStudioLayout.GetRadialEditorActionRect(4).Contains(nx, ny))
            {
                if (cfg.RadialSlices.Count <= 2)
                {
                    Main.NewText("Keep at least 2 radial slices.", new Color(250, 204, 21));
                    return;
                }
                cfg.RadialSlices.RemoveAt(SelectedRadialSlice);
                SelectedRadialSlice = Math.Clamp(SelectedRadialSlice, 0, cfg.RadialSlices.Count - 1);
                TrySaveConfig(cfg);
                return;
            }
        }

        private static void TryHandleRenameTap(float nx, float ny, BridgeConfig cfg, long now)
        {
            if (_lastEditUiTapTicks > 0 && ((now - _lastEditUiTapTicks) * 1000.0 / Stopwatch.Frequency) < 130.0)
                return;

            _lastEditUiTapTicks = now;

            if (EditStudioLayout.GetRenameCancelRect().Contains(nx, ny))
            {
                CloseRenameModal();
                return;
            }

            if (EditStudioLayout.GetRenameOkRect().Contains(nx, ny))
            {
                CommitRenameDraft(cfg);
                return;
            }

            if (EditStudioLayout.GetRenameClearRect().Contains(nx, ny))
            {
                RenameDraft = "";
                RenameNotice = "";
                Main.clrInput();
                PlayerInput.WritingText = true;
                LauncherOverlaySuppressor.TryShowNativeKeyboard(openChatFallback: false);
                return;
            }

            if (EditStudioLayout.GetRenamePreviewRect().Contains(nx, ny))
            {
                PlayerInput.WritingText = true;
                LauncherOverlaySuppressor.TryShowNativeKeyboard(openChatFallback: false);
                return;
            }

            // Tapping outside the top rename bar while Android keyboard is open shouldn't accidentally dismiss
            // when typing on Android keyboard, so only close if user taps above/left/right edges of the bar
            if (ny < 0.45f && !EditStudioLayout.GetRenamePanelRect().Contains(nx, ny))
            {
                CloseRenameModal();
            }
        }

        private static int HitTestEditTarget(float nx, float ny, float aspect, BridgeConfig cfg)
        {
            float baseR = cfg.ButtonRadiusScale * 1.15f;

            // All unified buttons first (topmost drawn wins overlap)
            if (cfg.CustomButtons != null)
            {
                for (int i = cfg.CustomButtons.Count - 1; i >= 0; i--)
                {
                    CustomTouchButton b = cfg.CustomButtons[i];
                    if (b == null) continue;
                    float cr = baseR * 0.90f * Math.Clamp(b.Scale, 0.50f, 2.20f);
                    if (IsNearPoint(nx, ny, b.X, b.Y, aspect, cr))
                        return CustomTargetBase + i;
                }
            }

            // Joystick is always selectable in EDIT mode (even when hidden) so users can reposition or re-show it
            if (IsNearPoint(nx, ny, cfg.JoystickX, cfg.JoystickY, aspect, cfg.JoystickRadiusScale * 1.15f))
                return 9;

            return -1;
        }

        private static void ApplyEditSnap(BridgeConfig cfg, int target, ref float bx, ref float by)
        {
            ActiveSnapGuideX = -1f;
            ActiveSnapGuideY = -1f;

            if (!cfg.SnapToGrid)
                return;

            const float alignTol = 0.012f;
            float curX = bx;
            float curY = by;
            float bestDx = alignTol;
            float bestDy = alignTol;
            float snapX = -1f;
            float snapY = -1f;

            void Consider(int otherId, float ox, float oy)
            {
                if (otherId == target)
                    return;
                float dx = MathF.Abs(curX - ox);
                if (dx < bestDx) { bestDx = dx; snapX = ox; }
                float dy = MathF.Abs(curY - oy);
                if (dy < bestDy) { bestDy = dy; snapY = oy; }
            }

            Consider(9, cfg.JoystickX, cfg.JoystickY);
            if (cfg.ShowQuickDock) Consider(10, cfg.QuickDockX, cfg.QuickDockY);
            if (cfg.CustomButtons != null)
            {
                for (int i = 0; i < cfg.CustomButtons.Count; i++)
                {
                    CustomTouchButton b = cfg.CustomButtons[i];
                    if (b != null) Consider(CustomTargetBase + i, b.X, b.Y);
                }
            }

            // Also snap Quick Dock cleanly to horizontal screen center (0.50)
            if (target == 10 && MathF.Abs(curX - 0.50f) < alignTol)
                snapX = 0.50f;

            if (snapX >= 0f)
            {
                bx = snapX;
                ActiveSnapGuideX = snapX;
            }
            else
            {
                bx = MathF.Round(curX * 100f) / 100f;
            }

            if (snapY >= 0f)
            {
                by = snapY;
                ActiveSnapGuideY = snapY;
            }
            else
            {
                by = MathF.Round(curY * 100f) / 100f;
            }
        }

        private static void MoveTargetByIndex(BridgeConfig cfg, int target, float nx, float ny)
        {
            float bx = Math.Clamp(nx, 0.04f, 0.96f);
            float by = Math.Clamp(ny, 0.08f, 0.94f);
            if (target == 10)
            {
                bx = Math.Clamp(nx, 0.12f, 0.88f);
                by = Math.Clamp(ny - 0.018f, 0.012f, 0.88f);
            }
            else if (target == 9)
            {
                bx = Math.Clamp(nx, 0.06f, 0.94f);
                by = Math.Clamp(ny, 0.14f, 0.92f);
            }

            ApplyEditSnap(cfg, target, ref bx, ref by);

            if (target >= CustomTargetBase)
            {
                int idx = target - CustomTargetBase;
                if (cfg.CustomButtons != null && idx >= 0 && idx < cfg.CustomButtons.Count)
                {
                    cfg.CustomButtons[idx].X = bx;
                    cfg.CustomButtons[idx].Y = by;
                }
                return;
            }

            if (target == 9)
            {
                cfg.JoystickX = bx;
                cfg.JoystickY = by;
            }
            else if (target == 10)
            {
                cfg.QuickDockX = bx;
                cfg.QuickDockY = by;
            }
        }

        private static void TrySaveConfig(BridgeConfig cfg)
        {
            try
            {
                LayoutShareCodec.SaveActiveToSlot(cfg);
                MethodInfo saveMethod = typeof(ConfigManager).GetMethod(
                    "Save",
                    BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public,
                    null,
                    new[] { typeof(ModConfig) },
                    null);
                saveMethod?.Invoke(null, new object[] { cfg });
            }
            catch
            {
                // Changes remain active in-session even if disk save isn't exposed
            }
        }

        private static bool IsNearPoint(float nx, float ny, float cx, float cy, float aspect, float radius)
        {
            float dx = (nx - cx) * aspect;
            float dy = ny - cy;
            return (dx * dx + dy * dy) <= (radius * radius);
        }

        private static string BuildRolesSummary()
        {
            if (_fingers.Count == 0)
                return "none";

            var sb = new StringBuilder();
            foreach (TrackedFinger f in _fingers.Values)
            {
                if (sb.Length > 0) sb.Append(' ');
                string tag = f.Role switch
                {
                    FingerRole.QuickDock => "DOCK",
                    FingerRole.SensPanel => "SENS",
                    FingerRole.RadialWheel => "RAD",
                    FingerRole.CameraLook => "LOOK",
                    FingerRole.HotbarSlot => $"HB{f.CustomIndex + 1}",
                    FingerRole.ButtonInventory => "INV",
                    FingerRole.ButtonSettings => "SET",
                    FingerRole.ButtonKeyboard => "KB",
                    FingerRole.ButtonLeftClick => "LMB",
                    FingerRole.ButtonRightClick => "RMB",
                    FingerRole.ButtonJump => "JMP",
                    FingerRole.ButtonCrouch => "CRCH",
                    FingerRole.CustomButton => $"C{f.CustomIndex + 1}",
                    FingerRole.LeftMoveZone => "WASD",
                    _ => "IGN"
                };
                sb.Append($"#{f.Id}:{tag}");
            }
            return sb.ToString();
        }
    }
}
