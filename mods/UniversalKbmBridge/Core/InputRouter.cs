using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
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

        public static bool LayoutEditMode;
        public static bool QuickDockExpanded;

        // Toggle latch states (flipped on button-down edge, cleared on Reset)
        public static bool CrouchToggleLatched;
        public static bool Extra1Latched;
        public static bool Extra2Latched;
        public static bool Extra3Latched;
        public static bool Extra4Latched;

        private static int _draggingButtonIndex = -1;
        private static int _draggingFingerId = -1;

        private static readonly Dictionary<int, TrackedFinger> _fingers = new Dictionary<int, TrackedFinger>(8);
        private static readonly List<int> _expiredIds = new List<int>(8);

        private static long _lastTouchActivityTicks;
        private static long _lastFrameTicks;
        private static long _lastDockTapTicks;
        private static long _lastInvTapTicks;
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

        public static void Reset()
        {
            LayoutEditMode = false;
            QuickDockExpanded = false;
            CrouchToggleLatched = false;
            Extra1Latched = false;
            Extra2Latched = false;
            Extra3Latched = false;
            Extra4Latched = false;
            _draggingButtonIndex = -1;
            _draggingFingerId = -1;
            _fingers.Clear();
            _expiredIds.Clear();
            _lastTouchActivityTicks = 0;
            _lastFrameTicks = 0;
            _lastDockTapTicks = 0;
            _lastInvTapTicks = 0;
            _prevGpLB = false;
            _prevGpRB = false;
            _prevGpLT = false;
            _prevGpRT = false;
            _prevGpX = false;
            _virtualCursorInit = false;
            _lastGamepadCursorTicks = 0;
        }

        public static void ResetButtonPositions(BridgeConfig cfg)
        {
            if (cfg == null)
                return;

            cfg.JoystickX = 0.175f;
            cfg.JoystickY = 0.765f;
            cfg.InventoryX = 0.085f;
            cfg.InventoryY = 0.545f;

            cfg.LeftClickX = 0.905f;
            cfg.LeftClickY = 0.775f;
            cfg.RightClickX = 0.795f;
            cfg.RightClickY = 0.895f;
            cfg.JumpX = 0.935f;
            cfg.JumpY = 0.565f;
            cfg.CrouchX = 0.685f;
            cfg.CrouchY = 0.915f;

            cfg.Extra1X = 0.795f;
            cfg.Extra1Y = 0.720f;
            cfg.Extra2X = 0.685f;
            cfg.Extra2Y = 0.755f;
            cfg.Extra3X = 0.585f;
            cfg.Extra3Y = 0.915f;
            cfg.Extra4X = 0.585f;
            cfg.Extra4Y = 0.755f;

            TrySaveConfig(cfg);
        }

        public static void SaveConfigNow(BridgeConfig cfg)
        {
            TrySaveConfig(cfg);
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

            // Layout Edit Mode: let user drag ANY virtual button or joystick directly on screen
            if (LayoutEditMode && !snap.UiOpen)
            {
                HandleLayoutEditDrag(snap, cfg, now);
                output.Mode = BridgeMode.Passthrough;
                output.ActiveRolesSummary = "EDIT-LAYOUT";
                return output;
            }

            // Determine active BridgeMode automatically using latched lock detection + ProfileMode
            if (snap.UiOpen)
                output.Mode = BridgeMode.MenuUi;
            else if (cfg.ProfileMode != BridgeProfileMode.TwoDUniversal && snap.LockLatched)
                output.Mode = BridgeMode.RelativeLock;
            else if (snap.GamePadConnected && cfg.EnableGamepadBridge && cfg.EnableGamepadVirtualCursor)
                output.Mode = BridgeMode.AbsoluteCursor;
            else
                output.Mode = BridgeMode.Passthrough;

            // Clear touch tracking when menus open so buttons never stick across UI transitions
            if (output.Mode == BridgeMode.MenuUi)
            {
                _fingers.Clear();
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

            // Apply active toggle-latched buttons when not in menus
            if (output.Mode != BridgeMode.MenuUi)
            {
                if (cfg.ToggleCrouch && CrouchToggleLatched)
                {
                    output.KeyCrouch = true;
                    output.BtnCrouchActive = true;
                }

                ApplyExtraToggleLatch(cfg.Extra1Enabled, cfg.Extra1Toggle, Extra1Latched, cfg.Extra1Key, output, ref output.BtnExtra1Active);
                ApplyExtraToggleLatch(cfg.Extra2Enabled, cfg.Extra2Toggle, Extra2Latched, cfg.Extra2Key, output, ref output.BtnExtra2Active);
                ApplyExtraToggleLatch(cfg.Extra3Enabled, cfg.Extra3Toggle, Extra3Latched, cfg.Extra3Key, output, ref output.BtnExtra3Active);
                ApplyExtraToggleLatch(cfg.Extra4Enabled, cfg.Extra4Toggle, Extra4Latched, cfg.Extra4Key, output, ref output.BtnExtra4Active);
            }

            output.ActiveRolesSummary = BuildRolesSummary();
            return output;
        }

        private static void ApplyExtraToggleLatch(bool enabled, bool isToggle, bool latched, string keyName, VirtualKbmState output, ref bool visualActive)
        {
            if (!enabled || !isToggle || !latched)
                return;

            visualActive = true;
            if (ProfileManager.TryParseKey(keyName, out Keys k))
                output.AddExtraKey(k);
        }

        private static void RouteTouchPanel(RawInputSnapshot snap, BridgeConfig cfg, VirtualKbmState output, long now)
        {
            float aspect = snap.BackBufferW / (float)Math.Max(1, snap.BackBufferH);
            bool coreButtonsActive = ProfileManager.ShouldShowCoreButtons(cfg, output.Mode, false);
            bool extraButtonsActive = ProfileManager.ShouldShowExtraButtons(cfg, output.Mode, false);
            bool joystickActive = ProfileManager.ShouldShowJoystick(cfg, output.Mode, false);

            // 1. Ingest all current TouchPanel contacts
            for (int i = 0; i < snap.Touches.Count; i++)
            {
                TouchFinger tf = snap.Touches[i];

                if (tf.IsReleased)
                {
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

                    FingerRole role = ClassifyFingerDown(tf.NormX, tf.NormY, aspect, cfg, coreButtonsActive, extraButtonsActive, joystickActive, output.Mode);
                    tracked = new TrackedFinger
                    {
                        Id = tf.Id,
                        Role = role,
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

                    // Handle edge-triggered Inventory & toggle buttons cleanly on finger-down
                    if (role == FingerRole.ButtonInventory)
                        TriggerInventoryToggle(now);
                    else if (role == FingerRole.ButtonCrouch && cfg.ToggleCrouch)
                        CrouchToggleLatched = !CrouchToggleLatched;
                    else if (role == FingerRole.ButtonExtra1 && cfg.Extra1Toggle)
                        Extra1Latched = !Extra1Latched;
                    else if (role == FingerRole.ButtonExtra2 && cfg.Extra2Toggle)
                        Extra2Latched = !Extra2Latched;
                    else if (role == FingerRole.ButtonExtra3 && cfg.Extra3Toggle)
                        Extra3Latched = !Extra3Latched;
                    else if (role == FingerRole.ButtonExtra4 && cfg.Extra4Toggle)
                        Extra4Latched = !Extra4Latched;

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

                if (tracked.Role == FingerRole.CameraLook && output.Mode == BridgeMode.RelativeLock)
                {
                    if (MathF.Abs(rawDx) <= cfg.IgnoreJumpThresholdPixels && MathF.Abs(rawDy) <= cfg.IgnoreJumpThresholdPixels)
                    {
                        float lx = rawDx * cfg.TouchLookSensitivity;
                        float ly = rawDy * cfg.TouchLookSensitivity * cfg.VerticalSensitivityMultiplier;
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
                    bool stationaryHoldAlive = rawAnyBtn && rawMouseValid
                        && IsNearPoint(rawMouseNormX, rawMouseNormY, f.LastNormX, f.LastNormY, aspect, cfg.ButtonRadiusScale * 1.5f);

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
                _fingers.Remove(_expiredIds[i]);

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

                    case FingerRole.ButtonExtra1:
                        if (!cfg.Extra1Toggle)
                        {
                            output.BtnExtra1Active = true;
                            if (ProfileManager.TryParseKey(cfg.Extra1Key, out Keys k1))
                                output.AddExtraKey(k1);
                        }
                        break;

                    case FingerRole.ButtonExtra2:
                        if (!cfg.Extra2Toggle)
                        {
                            output.BtnExtra2Active = true;
                            if (ProfileManager.TryParseKey(cfg.Extra2Key, out Keys k2))
                                output.AddExtraKey(k2);
                        }
                        break;

                    case FingerRole.ButtonExtra3:
                        if (!cfg.Extra3Toggle)
                        {
                            output.BtnExtra3Active = true;
                            if (ProfileManager.TryParseKey(cfg.Extra3Key, out Keys k3))
                                output.AddExtraKey(k3);
                        }
                        break;

                    case FingerRole.ButtonExtra4:
                        if (!cfg.Extra4Toggle)
                        {
                            output.BtnExtra4Active = true;
                            if (ProfileManager.TryParseKey(cfg.Extra4Key, out Keys k4))
                                output.AddExtraKey(k4);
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
            // Debounce dock taps cleanly (180ms)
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

            // Expanded sub-buttons directly below KBM pill: EDIT | HUD | LOCK | HIDE
            float rowY = cy + 0.072f;
            if (MathF.Abs(ny - rowY) > 0.030f)
                return false;

            if (MathF.Abs(nx - (cx - 0.093f)) <= 0.028f)
            {
                LayoutEditMode = !LayoutEditMode;
                if (!LayoutEditMode)
                    TrySaveConfig(cfg);
                _lastDockTapTicks = now;
                Main.NewText($"Universal KB/M Bridge Layout Edit: {(LayoutEditMode ? "ON (drag stick & buttons)" : "OFF (saved)")}", new Color(250, 204, 21));
                return true;
            }

            if (MathF.Abs(nx - (cx - 0.031f)) <= 0.028f)
            {
                LiveInputHud.Visible = !LiveInputHud.Visible;
                _lastDockTapTicks = now;
                return true;
            }

            if (MathF.Abs(nx - (cx + 0.031f)) <= 0.028f)
            {
                VirtualKbmEmitter.ToggleManualLock();
                _lastDockTapTicks = now;
                Main.NewText($"Universal KB/M Bridge Cursor Lock: {(VirtualKbmEmitter.IsLockLatched ? "LATCHED" : "UNLOCKED")}", new Color(251, 146, 60));
                return true;
            }

            if (MathF.Abs(nx - (cx + 0.093f)) <= 0.028f)
            {
                cfg.AutoHideLauncherOverlay = !cfg.AutoHideLauncherOverlay;
                TrySaveConfig(cfg);
                _lastDockTapTicks = now;
                Main.NewText($"Launcher Touch Auto-Hide: {(cfg.AutoHideLauncherOverlay ? "ON" : "OFF")}", new Color(110, 231, 183));
                return true;
            }

            return false;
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

            // Movement & Actions (when not in MenuUi)
            if (output.Mode != BridgeMode.MenuUi)
            {
                if (moveStick.Y > dz || snap.GpDUp) output.KeyW = true;
                if (moveStick.Y < -dz || snap.GpDDown) output.KeyS = true;
                if (moveStick.X < -dz || snap.GpDLeft) output.KeyA = true;
                if (moveStick.X > dz || snap.GpDRight) output.KeyD = true;

                // Jump
                if (snap.GpA) output.KeySpace = true;

                // Crouch (supports ToggleCrouch cleanly on rising edge)
                if (cfg.ToggleCrouch)
                {
                    if (snap.GpX && !_prevGpX)
                        CrouchToggleLatched = !CrouchToggleLatched;
                }
                else if (snap.GpX)
                {
                    output.KeyCrouch = true;
                }

                // Interact & Extra1 (Y button fires Extra1 key when configured)
                if (snap.GpB) output.KeyInteract = true;
                if (snap.GpY && cfg.Extra1Enabled && ProfileManager.TryParseKey(cfg.Extra1Key, out Keys gpExtraKey))
                    output.AddExtraKey(gpExtraKey);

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

            // Look Stick -> Relative Look (with response curve) OR Virtual Cursor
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
                || role == FingerRole.ButtonLeftClick
                || role == FingerRole.ButtonRightClick
                || role == FingerRole.ButtonJump
                || role == FingerRole.ButtonCrouch
                || role == FingerRole.ButtonExtra1
                || role == FingerRole.ButtonExtra2
                || role == FingerRole.ButtonExtra3
                || role == FingerRole.ButtonExtra4;
        }

        private static FingerRole ClassifyFingerDown(
            float nx,
            float ny,
            float aspect,
            BridgeConfig cfg,
            bool coreButtonsActive,
            bool extraButtonsActive,
            bool joystickActive,
            BridgeMode mode)
        {
            float r = cfg.ButtonRadiusScale;

            // 1. Check INV button FIRST on left side so it never activates the floating joystick
            if (coreButtonsActive && cfg.EnableInventoryButton && IsNearPoint(nx, ny, cfg.InventoryX, cfg.InventoryY, aspect, r * 0.85f))
                return FingerRole.ButtonInventory;

            // 2. Check core virtual KB/M touch buttons
            if (coreButtonsActive)
            {
                if (IsNearPoint(nx, ny, cfg.LeftClickX, cfg.LeftClickY, aspect, r))
                    return FingerRole.ButtonLeftClick;
                if (IsNearPoint(nx, ny, cfg.RightClickX, cfg.RightClickY, aspect, r))
                    return FingerRole.ButtonRightClick;
                if (IsNearPoint(nx, ny, cfg.JumpX, cfg.JumpY, aspect, r))
                    return FingerRole.ButtonJump;
                if (cfg.EnableCrouchButton && IsNearPoint(nx, ny, cfg.CrouchX, cfg.CrouchY, aspect, r * 0.92f))
                    return FingerRole.ButtonCrouch;
            }

            // 3. Check custom Extra 1..4 touch key buttons
            if (extraButtonsActive)
            {
                float er = r * 0.88f;
                if (cfg.Extra1Enabled && IsNearPoint(nx, ny, cfg.Extra1X, cfg.Extra1Y, aspect, er))
                    return FingerRole.ButtonExtra1;
                if (cfg.Extra2Enabled && IsNearPoint(nx, ny, cfg.Extra2X, cfg.Extra2Y, aspect, er))
                    return FingerRole.ButtonExtra2;
                if (cfg.Extra3Enabled && IsNearPoint(nx, ny, cfg.Extra3X, cfg.Extra3Y, aspect, er))
                    return FingerRole.ButtonExtra3;
                if (cfg.Extra4Enabled && IsNearPoint(nx, ny, cfg.Extra4X, cfg.Extra4Y, aspect, er))
                    return FingerRole.ButtonExtra4;
            }

            // 4. Built-in Left WASD Virtual Joystick (avoids top-left hotbar slots)
            if (joystickActive)
            {
                if (IsNearPoint(nx, ny, cfg.JoystickX, cfg.JoystickY, aspect, cfg.JoystickRadiusScale * 1.15f))
                    return FingerRole.LeftMoveZone;

                if (cfg.FloatingJoystick && nx < cfg.LeftDeadZoneRatio && ny > 0.46f)
                    return FingerRole.LeftMoveZone;
            }

            // 5. Left deadzone (hotbar, quick potions, settings)
            if (nx < cfg.LeftDeadZoneRatio)
                return FingerRole.Ignored;

            // 6. Top-right HUD / minimap exclusion zone (hearts, chat, map buttons, 3D minimap)
            if (nx > 0.72f && ny < 0.38f)
                return FingerRole.Ignored;

            // 7. Empty right-side screen space -> pure Camera Look (never attacks or right-clicks!)
            return mode == BridgeMode.RelativeLock ? FingerRole.CameraLook : FingerRole.Ignored;
        }

        private static void HandleLayoutEditDrag(RawInputSnapshot snap, BridgeConfig cfg, long now)
        {
            float aspect = snap.BackBufferW / (float)Math.Max(1, snap.BackBufferH);

            if (snap.Touches.Count > 0)
            {
                TouchFinger tf = snap.Touches[0];
                if (tf.IsReleased)
                {
                    if (_draggingButtonIndex >= 0)
                        TrySaveConfig(cfg);
                    _draggingButtonIndex = -1;
                    _draggingFingerId = -1;
                    return;
                }

                if (_draggingButtonIndex < 0)
                {
                    if (tf.IsPressed && cfg.ShowQuickDock && TryHandleQuickDockTap(tf.NormX, tf.NormY, cfg, now))
                        return;

                    _draggingButtonIndex = HitTestButtonIndex(tf.NormX, tf.NormY, aspect, cfg);
                    _draggingFingerId = tf.Id;
                }

                if (_draggingButtonIndex >= 0 && tf.Id == _draggingFingerId)
                    MoveButtonByIndex(cfg, _draggingButtonIndex, tf.NormX, tf.NormY);
            }
            else if (snap.MouseLeft && snap.MouseX >= 0 && snap.MouseY >= 0)
            {
                float nx = Math.Clamp(snap.MouseX / (float)Math.Max(1, snap.BackBufferW), 0.03f, 0.96f);
                float ny = Math.Clamp(snap.MouseY / (float)Math.Max(1, snap.BackBufferH), 0.08f, 0.94f);
                if (_draggingButtonIndex < 0)
                    _draggingButtonIndex = HitTestButtonIndex(nx, ny, aspect, cfg);
                if (_draggingButtonIndex >= 0)
                    MoveButtonByIndex(cfg, _draggingButtonIndex, nx, ny);
            }
            else if (_draggingButtonIndex >= 0)
            {
                TrySaveConfig(cfg);
                _draggingButtonIndex = -1;
                _draggingFingerId = -1;
            }
        }

        private static int HitTestButtonIndex(float nx, float ny, float aspect, BridgeConfig cfg)
        {
            float r = cfg.ButtonRadiusScale * 1.15f;
            if (IsNearPoint(nx, ny, cfg.LeftClickX, cfg.LeftClickY, aspect, r)) return 0;
            if (IsNearPoint(nx, ny, cfg.RightClickX, cfg.RightClickY, aspect, r)) return 1;
            if (IsNearPoint(nx, ny, cfg.JumpX, cfg.JumpY, aspect, r)) return 2;
            if (cfg.EnableCrouchButton && IsNearPoint(nx, ny, cfg.CrouchX, cfg.CrouchY, aspect, r)) return 3;
            if (cfg.Extra1Enabled && IsNearPoint(nx, ny, cfg.Extra1X, cfg.Extra1Y, aspect, r)) return 4;
            if (cfg.Extra2Enabled && IsNearPoint(nx, ny, cfg.Extra2X, cfg.Extra2Y, aspect, r)) return 5;
            if (cfg.Extra3Enabled && IsNearPoint(nx, ny, cfg.Extra3X, cfg.Extra3Y, aspect, r)) return 6;
            if (cfg.Extra4Enabled && IsNearPoint(nx, ny, cfg.Extra4X, cfg.Extra4Y, aspect, r)) return 7;
            if (cfg.EnableInventoryButton && IsNearPoint(nx, ny, cfg.InventoryX, cfg.InventoryY, aspect, r)) return 8;
            if (cfg.EnableVirtualJoystick && IsNearPoint(nx, ny, cfg.JoystickX, cfg.JoystickY, aspect, cfg.JoystickRadiusScale * 1.15f)) return 9;
            return -1;
        }

        private static void MoveButtonByIndex(BridgeConfig cfg, int idx, float nx, float ny)
        {
            float bx = Math.Clamp(nx, 0.04f, 0.96f);
            float by = Math.Clamp(ny, 0.08f, 0.94f);
            switch (idx)
            {
                case 0: cfg.LeftClickX = bx; cfg.LeftClickY = by; break;
                case 1: cfg.RightClickX = bx; cfg.RightClickY = by; break;
                case 2: cfg.JumpX = bx; cfg.JumpY = by; break;
                case 3: cfg.CrouchX = bx; cfg.CrouchY = by; break;
                case 4: cfg.Extra1X = bx; cfg.Extra1Y = by; break;
                case 5: cfg.Extra2X = bx; cfg.Extra2Y = by; break;
                case 6: cfg.Extra3X = bx; cfg.Extra3Y = by; break;
                case 7: cfg.Extra4X = bx; cfg.Extra4Y = by; break;
                case 8: cfg.InventoryX = bx; cfg.InventoryY = by; break;
                case 9:
                    cfg.JoystickX = Math.Clamp(nx, 0.06f, 0.42f);
                    cfg.JoystickY = Math.Clamp(ny, 0.45f, 0.92f);
                    break;
            }
        }

        private static void TrySaveConfig(BridgeConfig cfg)
        {
            try
            {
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
                    FingerRole.CameraLook => "LOOK",
                    FingerRole.ButtonInventory => "INV",
                    FingerRole.ButtonLeftClick => "LMB",
                    FingerRole.ButtonRightClick => "RMB",
                    FingerRole.ButtonJump => "JMP",
                    FingerRole.ButtonCrouch => "CRCH",
                    FingerRole.ButtonExtra1 => "EX1",
                    FingerRole.ButtonExtra2 => "EX2",
                    FingerRole.ButtonExtra3 => "EX3",
                    FingerRole.ButtonExtra4 => "EX4",
                    FingerRole.LeftMoveZone => "WASD",
                    _ => "IGN"
                };
                sb.Append($"#{f.Id}:{tag}");
            }
            return sb.ToString();
        }
    }
}
