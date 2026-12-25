using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;
using UniversalKbmBridge.Config;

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
            public float LastX;
            public float LastY;
            public float LastNormX;
            public float LastNormY;
            public long LastEventTicks;
        }

        public static bool LayoutEditMode;
        private static int _draggingButtonIndex = -1;
        private static int _draggingFingerId = -1;

        private static readonly Dictionary<int, TrackedFinger> _fingers = new Dictionary<int, TrackedFinger>(8);
        private static readonly List<int> _expiredIds = new List<int>(8);

        private static long _lastTouchActivityTicks;
        private static long _lastFrameTicks;
        private static bool _prevGpLB;
        private static bool _prevGpRB;

        // Persistent virtual cursor position for physical controller menu/2D navigation
        private static bool _virtualCursorInit;
        private static float _virtualCursorX;
        private static float _virtualCursorY;
        private static long _lastGamepadCursorTicks;

        public static void Reset()
        {
            LayoutEditMode = false;
            _draggingButtonIndex = -1;
            _draggingFingerId = -1;
            _fingers.Clear();
            _expiredIds.Clear();
            _lastTouchActivityTicks = 0;
            _lastFrameTicks = 0;
            _prevGpLB = false;
            _prevGpRB = false;
            _virtualCursorInit = false;
            _lastGamepadCursorTicks = 0;
        }

        public static void ResetButtonPositions(BridgeConfig cfg)
        {
            if (cfg == null)
                return;

            cfg.LeftClickX = 0.905f;
            cfg.LeftClickY = 0.775f;
            cfg.RightClickX = 0.795f;
            cfg.RightClickY = 0.895f;
            cfg.JumpX = 0.935f;
            cfg.JumpY = 0.565f;
            cfg.CrouchX = 0.685f;
            cfg.CrouchY = 0.915f;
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

            // Layout Edit Mode: let user drag virtual buttons directly on screen
            if (LayoutEditMode && !snap.UiOpen)
            {
                HandleLayoutEditDrag(snap, cfg);
                output.Mode = BridgeMode.Passthrough;
                output.ActiveRolesSummary = "EDIT-LAYOUT";
                return output;
            }

            // Determine active BridgeMode automatically using latched lock detection
            if (snap.UiOpen)
                output.Mode = BridgeMode.MenuUi;
            else if (snap.LockLatched)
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
            }

            output.ActiveRolesSummary = BuildRolesSummary();
            return output;
        }

        private static void RouteTouchPanel(RawInputSnapshot snap, BridgeConfig cfg, VirtualKbmState output, long now)
        {
            float aspect = snap.BackBufferW / (float)Math.Max(1, snap.BackBufferH);
            bool buttonsActive = cfg.ShowVirtualButtons && (!cfg.VirtualButtonsOnlyInLockMode || output.Mode == BridgeMode.RelativeLock);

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
                    FingerRole role = ClassifyFingerDown(tf.NormX, tf.NormY, aspect, cfg, buttonsActive, output.Mode);
                    tracked = new TrackedFinger
                    {
                        Id = tf.Id,
                        Role = role,
                        StartX = tf.X,
                        StartY = tf.Y,
                        LastX = tf.X,
                        LastY = tf.Y,
                        LastNormX = tf.NormX,
                        LastNormY = tf.NormY,
                        LastEventTicks = now,
                    };
                    _fingers[tf.Id] = tracked;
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
            bool rawAnyBtn = snap.MouseLeft || snap.MouseRight;
            bool rawMouseValid = snap.MouseX >= 0 && snap.MouseY >= 0;
            float rawMouseNormX = snap.MouseX / (float)Math.Max(1, snap.BackBufferW);
            float rawMouseNormY = snap.MouseY / (float)Math.Max(1, snap.BackBufferH);

            _expiredIds.Clear();
            foreach (KeyValuePair<int, TrackedFinger> kvp in _fingers)
            {
                TrackedFinger f = kvp.Value;
                double ageMs = (now - f.LastEventTicks) * 1000.0 / Stopwatch.Frequency;

                bool isButtonRole = f.Role == FingerRole.ButtonLeftClick
                    || f.Role == FingerRole.ButtonRightClick
                    || f.Role == FingerRole.ButtonJump
                    || f.Role == FingerRole.ButtonCrouch;

                if (isButtonRole)
                {
                    bool stationaryHoldAlive = rawAnyBtn && rawMouseValid
                        && IsNearPoint(rawMouseNormX, rawMouseNormY, f.LastNormX, f.LastNormY, aspect, cfg.ButtonRadiusScale * 1.5f);

                    if (!stationaryHoldAlive && ageMs > buttonHoldTimeoutMs)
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

            // 3. Emit active virtual button & optional left-zone WASD states from surviving fingers
            foreach (TrackedFinger f in _fingers.Values)
            {
                switch (f.Role)
                {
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
                        output.KeyCrouch = true;
                        output.BtnCrouchActive = true;
                        break;

                    case FingerRole.LeftMoveZone:
                        if (cfg.MirrorTouchLeftZoneToWASD)
                        {
                            float dx = f.LastX - f.StartX;
                            float dy = f.LastY - f.StartY;
                            const float stickThresholdPx = 22f;
                            if (dx < -stickThresholdPx) output.KeyA = true;
                            if (dx > stickThresholdPx) output.KeyD = true;
                            if (dy < -stickThresholdPx) output.KeyW = true;
                            if (dy > stickThresholdPx) output.KeyS = true;
                        }
                        break;
                }
            }
        }

        private static void RouteGamePad(RawInputSnapshot snap, BridgeConfig cfg, VirtualKbmState output, long now, float dtSec, float dtScale)
        {
            float dz = Math.Clamp(cfg.GamepadDeadzone, 0.05f, 0.45f);

            // Left Stick -> WASD (when not in MenuUi)
            if (output.Mode != BridgeMode.MenuUi)
            {
                if (snap.LeftStick.Y > dz || snap.GpDUp) output.KeyW = true;
                if (snap.LeftStick.Y < -dz || snap.GpDDown) output.KeyS = true;
                if (snap.LeftStick.X < -dz || snap.GpDLeft) output.KeyA = true;
                if (snap.LeftStick.X > dz || snap.GpDRight) output.KeyD = true;

                // Face buttons & triggers
                if (snap.GpA) output.KeySpace = true;
                if (snap.GpX) output.KeyCrouch = true;
                if (snap.GpB) output.KeyInteract = true;

                if (snap.RightTrigger > 0.35f) output.MouseLeft = true;
                if (snap.LeftTrigger > 0.35f || snap.GpB) output.MouseRight = true;

                // LB / RB -> edge-triggered mouse wheel steps for hotbar cycling
                if (snap.GpLB && !_prevGpLB) output.ScrollDeltaStep -= 1;
                if (snap.GpRB && !_prevGpRB) output.ScrollDeltaStep += 1;
            }
            else
            {
                if (snap.RightTrigger > 0.35f || snap.GpA) output.MouseLeft = true;
                if (snap.LeftTrigger > 0.35f || snap.GpB) output.MouseRight = true;
            }

            _prevGpLB = snap.GpLB;
            _prevGpRB = snap.GpRB;

            // Right Stick (or Left Stick in menus) -> Relative Look OR Virtual Cursor
            if (output.Mode == BridgeMode.RelativeLock)
            {
                if (MathF.Abs(snap.RightStick.X) > dz)
                    output.LookDeltaX += snap.RightStick.X * cfg.GamepadLookSensitivity * dtScale;

                if (MathF.Abs(snap.RightStick.Y) > dz)
                {
                    float sy = -snap.RightStick.Y * cfg.GamepadLookSensitivity * cfg.VerticalSensitivityMultiplier * dtScale;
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

                Vector2 cursorStick = output.Mode == BridgeMode.MenuUi && snap.RightStick.LengthSquared() < dz * dz
                    ? snap.LeftStick
                    : snap.RightStick;

                bool stickActive = MathF.Abs(cursorStick.X) > dz || MathF.Abs(cursorStick.Y) > dz;
                if (stickActive)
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

        private static FingerRole ClassifyFingerDown(float nx, float ny, float aspect, BridgeConfig cfg, bool buttonsActive, BridgeMode mode)
        {
            // 1. Check virtual KB/M touch buttons FIRST (highest priority)
            if (buttonsActive)
            {
                float r = cfg.ButtonRadiusScale;
                if (IsNearPoint(nx, ny, cfg.LeftClickX, cfg.LeftClickY, aspect, r))
                    return FingerRole.ButtonLeftClick;
                if (IsNearPoint(nx, ny, cfg.RightClickX, cfg.RightClickY, aspect, r))
                    return FingerRole.ButtonRightClick;
                if (IsNearPoint(nx, ny, cfg.JumpX, cfg.JumpY, aspect, r))
                    return FingerRole.ButtonJump;
                if (cfg.EnableCrouchButton && IsNearPoint(nx, ny, cfg.CrouchX, cfg.CrouchY, aspect, r * 0.92f))
                    return FingerRole.ButtonCrouch;
            }

            // 2. Left deadzone (left movement stick, hotbar, quick potions, settings)
            if (nx < cfg.LeftDeadZoneRatio)
                return cfg.MirrorTouchLeftZoneToWASD && ny > 0.45f ? FingerRole.LeftMoveZone : FingerRole.Ignored;

            // 3. Top-right HUD / minimap exclusion zone (hearts, chat, map buttons, 3D minimap)
            if (nx > 0.72f && ny < 0.38f)
                return FingerRole.Ignored;

            // 4. Empty right-side screen space -> pure Camera Look (never attacks or right-clicks!)
            return mode == BridgeMode.RelativeLock ? FingerRole.CameraLook : FingerRole.Ignored;
        }

        private static void HandleLayoutEditDrag(RawInputSnapshot snap, BridgeConfig cfg)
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
                    _draggingButtonIndex = HitTestButtonIndex(tf.NormX, tf.NormY, aspect, cfg);
                    _draggingFingerId = tf.Id;
                }

                if (_draggingButtonIndex >= 0 && tf.Id == _draggingFingerId)
                    MoveButtonByIndex(cfg, _draggingButtonIndex, tf.NormX, tf.NormY);
            }
            else if (snap.MouseLeft && snap.MouseX >= 0 && snap.MouseY >= 0)
            {
                float nx = Math.Clamp(snap.MouseX / (float)Math.Max(1, snap.BackBufferW), 0.05f, 0.96f);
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
            return -1;
        }

        private static void MoveButtonByIndex(BridgeConfig cfg, int idx, float nx, float ny)
        {
            nx = Math.Clamp(nx, 0.05f, 0.96f);
            ny = Math.Clamp(ny, 0.08f, 0.94f);
            switch (idx)
            {
                case 0: cfg.LeftClickX = nx; cfg.LeftClickY = ny; break;
                case 1: cfg.RightClickX = nx; cfg.RightClickY = ny; break;
                case 2: cfg.JumpX = nx; cfg.JumpY = ny; break;
                case 3: cfg.CrouchX = nx; cfg.CrouchY = ny; break;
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
                    FingerRole.CameraLook => "LOOK",
                    FingerRole.ButtonLeftClick => "LMB",
                    FingerRole.ButtonRightClick => "RMB",
                    FingerRole.ButtonJump => "JMP",
                    FingerRole.ButtonCrouch => "CRCH",
                    FingerRole.LeftMoveZone => "WASD",
                    _ => "IGN"
                };
                sb.Append($"#{f.Id}:{tag}");
            }
            return sb.ToString();
        }
    }
}
