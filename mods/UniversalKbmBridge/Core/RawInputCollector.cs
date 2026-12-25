using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using log4net;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameInput;
using Terraria.ModLoader;
using UniversalKbmBridge.Config;

namespace UniversalKbmBridge.Core
{
    public static class RawInputCollector
    {
        private const int MaxLogEntries = 7;

        public static RawInputSnapshot Current { get; private set; } = new RawInputSnapshot();
        public static IReadOnlyList<InputEventEntry> EventLog => _eventLog;

        private static readonly List<InputEventEntry> _eventLog = new List<InputEventEntry>(MaxLogEntries + 1);

        // Passive Mouse.SetPosition telemetry
        private static bool _setPosHooked;
        private static long _lastSetPosTicks;
        private static int _lastSetPosX;
        private static int _lastSetPosY;
        private static long _setPosWindowStartTicks;
        private static int _setPosWindowCount;
        private static int _setPosPerSec;

        // Previous-frame edge tracking
        private static bool _hasPrev;
        private static int _prevMouseX;
        private static int _prevMouseY;
        private static bool _prevMouseL;
        private static bool _prevMouseR;
        private static bool _prevUsingGamepad;
        private static bool _prevTrigJump;
        private static bool _prevTrigUse;
        private static bool _prevTrigInteract;
        private static bool _prevCtrlJump;
        private static bool _prevCtrlUse;
        private static int _prevTouchCount;
        private static string _prevGpButtons = "none";

        // Captured from ModPlayer.SetControls (read-only)
        private static bool _ctrlUp;
        private static bool _ctrlDown;
        private static bool _ctrlLeft;
        private static bool _ctrlRight;
        private static bool _ctrlJump;
        private static bool _ctrlUseItem;
        private static bool _ctrlUseTile;
        private static bool _ctrlHook;
        private static bool _ctrlMount;

        // Reflection cache for optional FNA TouchPanel
        private static bool _touchProbed;
        private static bool _touchAvailable;
        private static MethodInfo _touchGetState;
        private static MethodInfo _touchGetCaps;
        private static PropertyInfo _capsConnectedProp;
        private static PropertyInfo _capsMaxCountProp;
        private static PropertyInfo _locIdProp;
        private static PropertyInfo _locPosProp;
        private static PropertyInfo _locStateProp;

        public static void Load(ILog logger)
        {
            ProbeTouchPanel(logger);

            if (_setPosHooked)
                return;

            try
            {
                MethodInfo setPosMethod = typeof(Mouse).GetMethod(
                    nameof(Mouse.SetPosition),
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    new[] { typeof(int), typeof(int) },
                    null);

                if (setPosMethod != null)
                {
                    MonoModHooks.Add(setPosMethod, new Action<Action<int, int>, int, int>(Observe_MouseSetPosition));
                    _setPosHooked = true;
                    logger?.Info("UniversalKbmBridge: Passive Mouse.SetPosition observer registered.");
                }
            }
            catch (Exception ex)
            {
                logger?.Warn($"UniversalKbmBridge: Could not attach Mouse.SetPosition observer: {ex.Message}");
            }
        }

        public static void Unload()
        {
            _setPosHooked = false;
            Reset();
        }

        public static void Reset()
        {
            _hasPrev = false;
            _lastSetPosTicks = 0;
            _setPosWindowStartTicks = 0;
            _setPosWindowCount = 0;
            _setPosPerSec = 0;
            _prevGpButtons = "none";
            _ctrlUp = _ctrlDown = _ctrlLeft = _ctrlRight = _ctrlJump = _ctrlUseItem = _ctrlUseTile = _ctrlHook = _ctrlMount = false;
            _eventLog.Clear();
            Current = new RawInputSnapshot();
        }

        public static void ClearEventLog()
        {
            _eventLog.Clear();
        }

        public static void RecordPlayerControls(Player player)
        {
            if (player == null)
                return;

            _ctrlUp = player.controlUp;
            _ctrlDown = player.controlDown;
            _ctrlLeft = player.controlLeft;
            _ctrlRight = player.controlRight;
            _ctrlJump = player.controlJump;
            _ctrlUseItem = player.controlUseItem;
            _ctrlUseTile = player.controlUseTile;
            _ctrlHook = player.controlHook;
            _ctrlMount = player.controlMount;
        }

        private static void Observe_MouseSetPosition(Action<int, int> orig, int x, int y)
        {
            try
            {
                var cfg = ModContent.GetInstance<BridgeConfig>();
                if (cfg == null || cfg.ObserveMouseLockCalls)
                {
                    long now = Stopwatch.GetTimestamp();
                    double sinceLastMs = _lastSetPosTicks > 0
                        ? (now - _lastSetPosTicks) * 1000.0 / Stopwatch.Frequency
                        : 9999.0;

                    if (sinceLastMs > 600.0)
                        PushEvent(now, $"Lock: Mouse.SetPos({x},{y})", new Color(251, 146, 60));

                    _lastSetPosTicks = now;
                    _lastSetPosX = x;
                    _lastSetPosY = y;

                    if (_setPosWindowStartTicks == 0)
                        _setPosWindowStartTicks = now;

                    _setPosWindowCount++;
                    double windowMs = (now - _setPosWindowStartTicks) * 1000.0 / Stopwatch.Frequency;
                    if (windowMs >= 1000.0)
                    {
                        _setPosPerSec = _setPosWindowCount;
                        _setPosWindowCount = 0;
                        _setPosWindowStartTicks = now;
                    }
                }
            }
            catch
            {
                // Never interfere with the underlying Mouse.SetPosition call
            }

            orig(x, y);
        }

        public static void CaptureFrame()
        {
            long now = Stopwatch.GetTimestamp();
            var snap = new RawInputSnapshot
            {
                TimestampTicks = now,
                GameTick = Main.GameUpdateCount,
                ScreenW = Main.screenWidth,
                ScreenH = Main.screenHeight,
                RealScreenW = PlayerInput.RealScreenWidth,
                RealScreenH = PlayerInput.RealScreenHeight,
                BackBufferW = Main.instance?.GraphicsDevice?.PresentationParameters?.BackBufferWidth ?? Main.screenWidth,
                BackBufferH = Main.instance?.GraphicsDevice?.PresentationParameters?.BackBufferHeight ?? Main.screenHeight,
                UsingGamepad = PlayerInput.UsingGamepad,
                UsingGamepadUI = PlayerInput.UsingGamepadUI,
            };

            // 1. Raw Mouse
            MouseState ms = Mouse.GetState();
            snap.MouseX = ms.X;
            snap.MouseY = ms.Y;
            snap.ScrollWheel = ms.ScrollWheelValue;
            snap.MouseLeft = ms.LeftButton == ButtonState.Pressed;
            snap.MouseRight = ms.RightButton == ButtonState.Pressed;
            snap.MouseMiddle = ms.MiddleButton == ButtonState.Pressed;

            if (_hasPrev)
            {
                snap.MouseDx = ms.X - _prevMouseX;
                snap.MouseDy = ms.Y - _prevMouseY;
            }

            // 2. Raw Keyboard
            Keys[] keys = Keyboard.GetState().GetPressedKeys();
            snap.PressedKeysSummary = FormatKeys(keys);

            // 3. Physical / Virtual GamePad (scan slots 0..3)
            CaptureGamePad(snap);

            // 4. TouchPanel (optional via reflection)
            CaptureTouchPanel(snap);

            // 5. Terraria Triggers & ModPlayer controls
            TriggersSet cur = PlayerInput.Triggers.Current;
            snap.TriggersSummary = BuildTriggersSummary(cur);
            snap.PlayerControlsSummary = BuildPlayerControlsSummary();

            // 6. Passive Mouse.SetPosition lock status
            double lockAgeMs = _lastSetPosTicks > 0
                ? (now - _lastSetPosTicks) * 1000.0 / Stopwatch.Frequency
                : 9999.0;

            snap.LockActiveRecently = lockAgeMs < 500.0;
            snap.LastSetPosX = _lastSetPosX;
            snap.LastSetPosY = _lastSetPosY;
            snap.SetPosCallsPerSec = snap.LockActiveRecently ? Math.Max(_setPosPerSec, _setPosWindowCount) : 0;

            // 7. Edge-triggered event feed
            if (_hasPrev)
            {
                int halfW = Math.Max(1, snap.BackBufferW / 2);
                string side = snap.MouseX < halfW ? "L" : "R";

                if (snap.MouseLeft != _prevMouseL)
                    PushEvent(now, $"MouseL {(snap.MouseLeft ? "DOWN" : "UP")} ({snap.MouseX},{snap.MouseY}) [{side}]",
                        snap.MouseLeft ? new Color(110, 231, 183) : new Color(148, 163, 184));

                if (snap.MouseRight != _prevMouseR)
                    PushEvent(now, $"MouseR {(snap.MouseRight ? "DOWN" : "UP")} ({snap.MouseX},{snap.MouseY}) [{side}]",
                        snap.MouseRight ? new Color(110, 231, 183) : new Color(148, 163, 184));

                if (snap.UsingGamepad != _prevUsingGamepad)
                    PushEvent(now, $"Mode -> {(snap.UsingGamepad ? "Gamepad/Touch" : "PC Mouse")}", new Color(250, 204, 21));

                if (cur.Jump != _prevTrigJump)
                    PushEvent(now, $"Trig:Jump {(cur.Jump ? "DOWN" : "UP")}", new Color(56, 189, 248));

                if (cur.MouseLeft != _prevTrigUse)
                    PushEvent(now, $"Trig:MouseLeft {(cur.MouseLeft ? "DOWN" : "UP")}", new Color(56, 189, 248));

                if (cur.MouseRight != _prevTrigInteract)
                    PushEvent(now, $"Trig:MouseRight {(cur.MouseRight ? "DOWN" : "UP")}", new Color(56, 189, 248));

                if (_ctrlJump != _prevCtrlJump)
                    PushEvent(now, $"Ctrl:Jump {(_ctrlJump ? "DOWN" : "UP")}", new Color(192, 132, 252));

                if (_ctrlUseItem != _prevCtrlUse)
                    PushEvent(now, $"Ctrl:UseItem {(_ctrlUseItem ? "DOWN" : "UP")}", new Color(192, 132, 252));

                if (snap.TouchCount != _prevTouchCount)
                    PushEvent(now, $"Touch: {snap.TouchCount} finger(s) {snap.TouchSummary}", new Color(244, 114, 182));

                if (snap.GamePadButtonsSummary != _prevGpButtons && snap.GamePadButtonsSummary != "none")
                    PushEvent(now, $"GP[{snap.ActiveGamePadSlot}]: {snap.GamePadButtonsSummary}", new Color(253, 224, 71));
            }

            _hasPrev = true;
            _prevMouseX = snap.MouseX;
            _prevMouseY = snap.MouseY;
            _prevMouseL = snap.MouseLeft;
            _prevMouseR = snap.MouseRight;
            _prevUsingGamepad = snap.UsingGamepad;
            _prevTrigJump = cur.Jump;
            _prevTrigUse = cur.MouseLeft;
            _prevTrigInteract = cur.MouseRight;
            _prevCtrlJump = _ctrlJump;
            _prevCtrlUse = _ctrlUseItem;
            _prevTouchCount = snap.TouchCount;
            _prevGpButtons = snap.GamePadButtonsSummary;

            Current = snap;
        }

        private static void CaptureGamePad(RawInputSnapshot snap)
        {
            for (int i = 0; i < 4; i++)
            {
                try
                {
                    GamePadState gp = GamePad.GetState((PlayerIndex)i);
                    if (!gp.IsConnected)
                        continue;

                    snap.GamePadConnected = true;
                    snap.ActiveGamePadSlot = i;
                    snap.LeftStick = gp.ThumbSticks.Left;
                    snap.RightStick = gp.ThumbSticks.Right;
                    snap.LeftTrigger = gp.Triggers.Left;
                    snap.RightTrigger = gp.Triggers.Right;

                    var sb = new StringBuilder();
                    void Add(bool cond, string label)
                    {
                        if (!cond) return;
                        if (sb.Length > 0) sb.Append(',');
                        sb.Append(label);
                    }

                    Add(gp.Buttons.A == ButtonState.Pressed, "A");
                    Add(gp.Buttons.B == ButtonState.Pressed, "B");
                    Add(gp.Buttons.X == ButtonState.Pressed, "X");
                    Add(gp.Buttons.Y == ButtonState.Pressed, "Y");
                    Add(gp.Buttons.LeftShoulder == ButtonState.Pressed, "LB");
                    Add(gp.Buttons.RightShoulder == ButtonState.Pressed, "RB");
                    Add(gp.Buttons.LeftStick == ButtonState.Pressed, "L3");
                    Add(gp.Buttons.RightStick == ButtonState.Pressed, "R3");
                    Add(gp.Buttons.Start == ButtonState.Pressed, "Start");
                    Add(gp.Buttons.Back == ButtonState.Pressed, "Back");
                    Add(gp.DPad.Up == ButtonState.Pressed, "DUp");
                    Add(gp.DPad.Down == ButtonState.Pressed, "DDown");
                    Add(gp.DPad.Left == ButtonState.Pressed, "DLeft");
                    Add(gp.DPad.Right == ButtonState.Pressed, "DRight");

                    snap.GamePadButtonsSummary = sb.Length > 0 ? sb.ToString() : "none";
                    return;
                }
                catch
                {
                    // Slot unavailable on this runtime
                }
            }
        }

        private static void ProbeTouchPanel(ILog logger)
        {
            if (_touchProbed)
                return;

            _touchProbed = true;
            try
            {
                Type tpType = typeof(Mouse).Assembly.GetType("Microsoft.Xna.Framework.Input.Touch.TouchPanel");
                if (tpType == null)
                    return;

                _touchGetState = tpType.GetMethod("GetState", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                _touchGetCaps = tpType.GetMethod("GetCapabilities", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);

                Type capsType = typeof(Mouse).Assembly.GetType("Microsoft.Xna.Framework.Input.Touch.TouchPanelCapabilities");
                if (capsType != null)
                {
                    _capsConnectedProp = capsType.GetProperty("IsConnected");
                    _capsMaxCountProp = capsType.GetProperty("MaximumTouchCount");
                }

                Type locType = typeof(Mouse).Assembly.GetType("Microsoft.Xna.Framework.Input.Touch.TouchLocation");
                if (locType != null)
                {
                    _locIdProp = locType.GetProperty("Id");
                    _locPosProp = locType.GetProperty("Position");
                    _locStateProp = locType.GetProperty("State");
                }

                _touchAvailable = _touchGetState != null && _locPosProp != null;
                logger?.Info($"UniversalKbmBridge: FNA TouchPanel available = {_touchAvailable}");
            }
            catch
            {
                _touchAvailable = false;
            }
        }

        private static void CaptureTouchPanel(RawInputSnapshot snap)
        {
            snap.TouchApiAvailable = _touchAvailable;
            if (!_touchAvailable)
            {
                snap.TouchSummary = "API n/a";
                return;
            }

            try
            {
                if (_touchGetCaps != null)
                {
                    object caps = _touchGetCaps.Invoke(null, null);
                    if (caps != null)
                    {
                        snap.TouchConnected = _capsConnectedProp != null && (bool)(_capsConnectedProp.GetValue(caps) ?? false);
                        snap.TouchMaxPoints = _capsMaxCountProp != null ? (int)(_capsMaxCountProp.GetValue(caps) ?? 0) : 0;
                    }
                }

                if (_touchGetState.Invoke(null, null) is IEnumerable touches)
                {
                    var sb = new StringBuilder();
                    int count = 0;
                    foreach (object loc in touches)
                    {
                        if (loc == null) continue;
                        count++;
                        if (count <= 3)
                        {
                            int id = _locIdProp != null ? (int)(_locIdProp.GetValue(loc) ?? 0) : count;
                            Vector2 pos = _locPosProp != null ? (Vector2)(_locPosProp.GetValue(loc) ?? Vector2.Zero) : Vector2.Zero;
                            string st = _locStateProp?.GetValue(loc)?.ToString() ?? "?";
                            if (sb.Length > 0) sb.Append(' ');
                            char stChar = st.Length > 0 ? st[0] : '?';
                            sb.Append($"#{id}:{stChar}({(int)pos.X},{(int)pos.Y})");
                        }
                    }

                    snap.TouchCount = count;
                    snap.TouchSummary = count > 0 ? sb.ToString() : "none";
                }
            }
            catch
            {
                snap.TouchSummary = "read err";
            }
        }

        private static string FormatKeys(Keys[] keys)
        {
            if (keys == null || keys.Length == 0)
                return "none";

            var sb = new StringBuilder();
            int limit = Math.Min(keys.Length, 6);
            for (int i = 0; i < limit; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(keys[i]);
            }
            if (keys.Length > limit)
                sb.Append($"+{keys.Length - limit}");
            return sb.ToString();
        }

        private static string BuildTriggersSummary(TriggersSet cur)
        {
            var sb = new StringBuilder();
            void Add(bool cond, string label)
            {
                if (!cond) return;
                if (sb.Length > 0) sb.Append(',');
                sb.Append(label);
            }

            Add(cur.Up, "Up");
            Add(cur.Down, "Dn");
            Add(cur.Left, "Lt");
            Add(cur.Right, "Rt");
            Add(cur.Jump, "Jump");
            Add(cur.MouseLeft, "ML");
            Add(cur.MouseRight, "MR");
            Add(cur.Grapple, "Hook");
            Add(cur.QuickMount, "Mount");
            Add(cur.SmartCursor, "Smart");
            Add(cur.SmartSelect, "AutoSel");
            return sb.Length > 0 ? sb.ToString() : "none";
        }

        private static string BuildPlayerControlsSummary()
        {
            var sb = new StringBuilder();
            void Add(bool cond, string label)
            {
                if (!cond) return;
                if (sb.Length > 0) sb.Append(',');
                sb.Append(label);
            }

            Add(_ctrlUp, "Up");
            Add(_ctrlDown, "Dn");
            Add(_ctrlLeft, "Lt");
            Add(_ctrlRight, "Rt");
            Add(_ctrlJump, "Jump");
            Add(_ctrlUseItem, "Use");
            Add(_ctrlUseTile, "Tile");
            Add(_ctrlHook, "Hook");
            Add(_ctrlMount, "Mount");
            return sb.Length > 0 ? sb.ToString() : "none";
        }

        private static void PushEvent(long timestamp, string message, Color color)
        {
            _eventLog.Insert(0, new InputEventEntry(timestamp, message, color));
            if (_eventLog.Count > MaxLogEntries)
                _eventLog.RemoveAt(_eventLog.Count - 1);
        }
    }
}
