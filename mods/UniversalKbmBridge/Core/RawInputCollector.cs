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

        // Previous-frame edge tracking
        private static bool _hasPrev;
        private static int _prevMouseX;
        private static int _prevMouseY;
        private static bool _prevMouseL;
        private static bool _prevMouseR;
        private static bool _prevUsingGamepad;
        private static bool _prevTrigJump;
        private static bool _prevTrigUse;
        private static int _prevTouchCount;
        private static bool _prevGpConnected;
        private static bool _rawGpWasConnected;
        private static int _gpLastPacketNumber;
        private static long _gpLastActivityTicks;
        private static Vector2 _gpLastLeftStick;
        private static Vector2 _gpLastRightStick;
        private static bool _gpDismissedByTouch;
        private static int _gpDismissedPacketNumber;
        private static string _prevGpButtons = "none";

        // Read-only probe from ModPlayer.SetControls
        private static bool _ctrlUp;
        private static bool _ctrlDown;
        private static bool _ctrlLeft;
        private static bool _ctrlRight;
        private static bool _ctrlJump;
        private static bool _ctrlUseItem;
        private static bool _ctrlUseTile;
        private static bool _ctrlHook;
        private static bool _ctrlMount;

        // Reflection cache for tML Pocket Launcher 0.2.2+ MobileTouchInput.GetState() (List<MobileTouchContact>)
        private static bool _mlTouchAvailable;
        private static long _lastMlProbeTicks;
        private static MethodInfo _mlTouchGetState;
        private static PropertyInfo _mlContactIdProp;
        private static PropertyInfo _mlContactPosProp;
        private static PropertyInfo _mlContactStateProp;

        // Reflection cache for optional FNA TouchPanel (0.2.1 & generic launchers)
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
        }

        public static void Unload()
        {
            _mlTouchAvailable = false;
            _mlTouchGetState = null;
            _mlContactIdProp = null;
            _mlContactPosProp = null;
            _mlContactStateProp = null;
            _lastMlProbeTicks = 0;
            _touchProbed = false;
            Reset();
        }

        public static void Reset()
        {
            _hasPrev = false;
            _prevGpConnected = false;
            _rawGpWasConnected = false;
            _gpLastPacketNumber = 0;
            _gpLastActivityTicks = 0;
            _gpLastLeftStick = Vector2.Zero;
            _gpLastRightStick = Vector2.Zero;
            _gpDismissedByTouch = false;
            _gpDismissedPacketNumber = 0;
            _prevGpButtons = "none";
            _ctrlUp = _ctrlDown = _ctrlLeft = _ctrlRight = _ctrlJump = _ctrlUseItem = _ctrlUseTile = _ctrlHook = _ctrlMount = false;
            _eventLog.Clear();
            Current = new RawInputSnapshot();
        }

        public static void ClearEventLog()
        {
            _eventLog.Clear();
        }

        public static void PushExternalEvent(long timestamp, string message, Color color)
        {
            PushEvent(timestamp, message, color);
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

        public static bool IsFullscreenMapOpen()
        {
            return !Main.gameMenu
                && !Main.ingameOptionsWindow
                && (Main.mapFullscreen || VirtualKbmEmitter.IsExternal3DMapOpen());
        }

        public static bool IsUiOpen()
        {
            return Main.gameMenu
                || Main.playerInventory
                || Main.ingameOptionsWindow
                || Main.inFancyUI
                || Main.drawingPlayerChat
                || Main.editSign
                || Main.editChest
                || Main.mapFullscreen
                || VirtualKbmEmitter.IsExternal3DMapOpen()
                || (PlayerInput.WritingText && !(InputRouter.LayoutEditMode && InputRouter.RenameModalOpen));
        }

        // True during gameplay, EDIT Studio, and Inventory; strictly false in Settings/Controls/Chat/Menus
        public static bool IsSafeForPcKeepAlive()
        {
            return !Main.gameMenu
                && !Main.ingameOptionsWindow
                && !Main.inFancyUI
                && !Main.drawingPlayerChat
                && !Main.editSign
                && !Main.editChest
                && !PlayerInput.WritingText
                && string.IsNullOrEmpty(PlayerInput.ListeningTrigger);
        }

        public static RawInputSnapshot CaptureFrame()
        {
            long now = Stopwatch.GetTimestamp();
            int backW = Math.Max(1, Main.instance?.GraphicsDevice?.PresentationParameters?.BackBufferWidth ?? Main.screenWidth);
            int backH = Math.Max(1, Main.instance?.GraphicsDevice?.PresentationParameters?.BackBufferHeight ?? Main.screenHeight);

            var snap = new RawInputSnapshot
            {
                TimestampTicks = now,
                GameTick = Main.GameUpdateCount,
                UiOpen = IsUiOpen(),
                ScreenW = Main.screenWidth,
                ScreenH = Main.screenHeight,
                RealScreenW = PlayerInput.RealScreenWidth,
                RealScreenH = PlayerInput.RealScreenHeight,
                BackBufferW = backW,
                BackBufferH = backH,
                UsingGamepad = PlayerInput.UsingGamepad,
                UsingGamepadUI = PlayerInput.UsingGamepadUI,
                LockLatched = VirtualKbmEmitter.IsLockLatched,
                LockCenterX = VirtualKbmEmitter.LockCenterX,
                LockCenterY = VirtualKbmEmitter.LockCenterY,
                SetPosCallsPerSec = VirtualKbmEmitter.SetPosCallsPerSec,
            };

            // 1. Strictly unhooked raw Mouse
            MouseState ms = VirtualKbmEmitter.ReadRawMouse();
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

            // 2. Strictly unhooked raw Keyboard
            Keys[] keys = VirtualKbmEmitter.ReadRawKeyboard().GetPressedKeys();
            snap.PressedKeysSummary = FormatKeys(keys);

            // 3. Physical / virtual GamePad (slots 0..3)
            CaptureGamePad(snap);

            // 4. Native multi-touch via reflection TouchPanel
            CaptureTouchPanel(snap, backW, backH);

            // 4b. Android/SDL3 ghost-controller guard: if a controller stops sending packets (e.g. unplugged
            //     while Android keeps the slot flagged connected) and the user touches gameplay controls,
            //     reclaim touch & KBM immediately and zero any frozen stick delta.
            ApplyStaleGamepadTouchReclaim(snap);

            // 5. Terraria Triggers & ModPlayer controls (telemetry only, never fed back into router)
            TriggersSet cur = PlayerInput.Triggers.Current;
            snap.TriggersSummary = BuildTriggersSummary(cur);
            snap.PlayerControlsSummary = BuildPlayerControlsSummary();

            // 6. Rolling edge-triggered event log
            if (_hasPrev)
            {
                int halfW = Math.Max(1, backW / 2);
                string side = snap.MouseX < halfW ? "L" : "R";

                if (snap.MouseLeft != _prevMouseL)
                    PushEvent(now, $"RawMouseL {(snap.MouseLeft ? "DN" : "UP")} ({snap.MouseX},{snap.MouseY}) [{side}]",
                        snap.MouseLeft ? new Color(110, 231, 183) : new Color(148, 163, 184));

                if (snap.MouseRight != _prevMouseR)
                    PushEvent(now, $"RawMouseR {(snap.MouseRight ? "DN" : "UP")} ({snap.MouseX},{snap.MouseY}) [{side}]",
                        snap.MouseRight ? new Color(110, 231, 183) : new Color(148, 163, 184));

                if (snap.UsingGamepad != _prevUsingGamepad)
                    PushEvent(now, $"Mode -> {(snap.UsingGamepad ? "Gamepad/Touch" : "PC Mouse")}", new Color(250, 204, 21));

                if (cur.Jump != _prevTrigJump)
                    PushEvent(now, $"Trig:Jump {(cur.Jump ? "DN" : "UP")}", new Color(56, 189, 248));

                if (cur.MouseLeft != _prevTrigUse)
                    PushEvent(now, $"Trig:ML {(cur.MouseLeft ? "DN" : "UP")}", new Color(56, 189, 248));

                if (snap.TouchCount != _prevTouchCount && snap.TouchCount > 0)
                    PushEvent(now, $"Touch({snap.TouchCount}): {snap.TouchSummary}", new Color(244, 114, 182));

                if (snap.GamePadConnected != _prevGpConnected)
                    PushEvent(now, snap.GamePadConnected ? $"Controller CONNECTED (Slot {snap.ActiveGamePadSlot + 1})" : "Controller DISCONNECTED",
                        snap.GamePadConnected ? new Color(56, 232, 255) : new Color(148, 163, 184));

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
            _prevTouchCount = snap.TouchCount;
            _prevGpConnected = snap.GamePadConnected;
            _prevGpButtons = snap.GamePadButtonsSummary;

            Current = snap;
            return snap;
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

                    int pkt = gp.PacketNumber;
                    Vector2 lStick = gp.ThumbSticks.Left;
                    Vector2 rStick = gp.ThumbSticks.Right;
                    float lt = gp.Triggers.Left;
                    float rt = gp.Triggers.Right;

                    bool anyBtn = gp.Buttons.A == ButtonState.Pressed
                        || gp.Buttons.B == ButtonState.Pressed
                        || gp.Buttons.X == ButtonState.Pressed
                        || gp.Buttons.Y == ButtonState.Pressed
                        || gp.Buttons.LeftShoulder == ButtonState.Pressed
                        || gp.Buttons.RightShoulder == ButtonState.Pressed
                        || gp.Buttons.LeftStick == ButtonState.Pressed
                        || gp.Buttons.RightStick == ButtonState.Pressed
                        || gp.Buttons.Start == ButtonState.Pressed
                        || gp.Buttons.Back == ButtonState.Pressed
                        || gp.DPad.Up == ButtonState.Pressed
                        || gp.DPad.Down == ButtonState.Pressed
                        || gp.DPad.Left == ButtonState.Pressed
                        || gp.DPad.Right == ButtonState.Pressed;

                    bool stickMoved = Vector2.DistanceSquared(lStick, _gpLastLeftStick) > 0.0012f
                        || Vector2.DistanceSquared(rStick, _gpLastRightStick) > 0.0012f;
                    bool packetChanged = !_rawGpWasConnected || pkt != _gpLastPacketNumber;

                    if (_gpDismissedByTouch)
                    {
                        bool wokeUp = (pkt != _gpDismissedPacketNumber && pkt != 0)
                            || anyBtn
                            || lt > 0.20f
                            || rt > 0.20f
                            || stickMoved;
                        if (!wokeUp)
                        {
                            _rawGpWasConnected = true;
                            _gpLastLeftStick = lStick;
                            _gpLastRightStick = rStick;
                            return;
                        }
                        _gpDismissedByTouch = false;
                    }

                    if (packetChanged || anyBtn || lt > 0.15f || rt > 0.15f || stickMoved)
                    {
                        _gpLastPacketNumber = pkt;
                        _gpLastActivityTicks = snap.TimestampTicks;
                    }

                    _rawGpWasConnected = true;
                    _gpLastLeftStick = lStick;
                    _gpLastRightStick = rStick;

                    snap.GamePadConnected = true;
                    snap.ActiveGamePadSlot = i;
                    snap.LeftStick = lStick;
                    snap.RightStick = rStick;
                    snap.LeftTrigger = lt;
                    snap.RightTrigger = rt;

                    snap.GpA = gp.Buttons.A == ButtonState.Pressed;
                    snap.GpB = gp.Buttons.B == ButtonState.Pressed;
                    snap.GpX = gp.Buttons.X == ButtonState.Pressed;
                    snap.GpY = gp.Buttons.Y == ButtonState.Pressed;
                    snap.GpLB = gp.Buttons.LeftShoulder == ButtonState.Pressed;
                    snap.GpRB = gp.Buttons.RightShoulder == ButtonState.Pressed;
                    snap.GpDUp = gp.DPad.Up == ButtonState.Pressed;
                    snap.GpDDown = gp.DPad.Down == ButtonState.Pressed;
                    snap.GpDLeft = gp.DPad.Left == ButtonState.Pressed;
                    snap.GpDRight = gp.DPad.Right == ButtonState.Pressed;

                    var sb = new StringBuilder();
                    void Add(bool cond, string label)
                    {
                        if (!cond) return;
                        if (sb.Length > 0) sb.Append(',');
                        sb.Append(label);
                    }

                    Add(snap.GpA, "A");
                    Add(snap.GpB, "B");
                    Add(snap.GpX, "X");
                    Add(snap.GpY, "Y");
                    Add(snap.GpLB, "LB");
                    Add(snap.GpRB, "RB");
                    Add(gp.Buttons.LeftStick == ButtonState.Pressed, "L3");
                    Add(gp.Buttons.RightStick == ButtonState.Pressed, "R3");
                    Add(gp.Buttons.Start == ButtonState.Pressed, "Start");
                    Add(gp.Buttons.Back == ButtonState.Pressed, "Back");
                    Add(snap.GpDUp, "DUp");
                    Add(snap.GpDDown, "DDown");
                    Add(snap.GpDLeft, "DLeft");
                    Add(snap.GpDRight, "DRight");

                    snap.GamePadButtonsSummary = sb.Length > 0 ? sb.ToString() : "none";
                    return;
                }
                catch
                {
                    // Ignore unavailable controller slot
                }
            }

            // Controller cleanly disconnected: clear immediately so KBM & touch controls return on the very next frame
            _rawGpWasConnected = false;
            _gpDismissedByTouch = false;
            _gpLastLeftStick = Vector2.Zero;
            _gpLastRightStick = Vector2.Zero;
        }

        private static void ApplyStaleGamepadTouchReclaim(RawInputSnapshot snap)
        {
            if (snap == null || !snap.GamePadConnected || snap.TouchCount <= 0)
                return;

            double idleMs = _gpLastActivityTicks > 0
                ? (snap.TimestampTicks - _gpLastActivityTicks) * 1000.0 / Stopwatch.Frequency
                : 9999.0;

            if (idleMs < 350.0)
                return;

            var cfg = ModContent.GetInstance<BridgeConfig>();
            float dockX = cfg != null ? cfg.QuickDockX : 0.50f;
            float dockY = cfg != null ? cfg.QuickDockY : 0.025f;

            // Allow tapping the faint neon controller icon / Quick Dock without dismissing controller mode
            bool touchedOutsideDock = false;
            for (int i = 0; i < snap.Touches.Count; i++)
            {
                TouchFinger tf = snap.Touches[i];
                if (tf.IsReleased)
                    continue;
                bool nearDock = MathF.Abs(tf.NormX - dockX) <= 0.14f && MathF.Abs(tf.NormY - (dockY + 0.03f)) <= 0.10f;
                if (!nearDock)
                {
                    touchedOutsideDock = true;
                    break;
                }
            }

            if (!touchedOutsideDock)
                return;

            _gpDismissedByTouch = true;
            _gpDismissedPacketNumber = _gpLastPacketNumber;

            snap.GamePadConnected = false;
            snap.ActiveGamePadSlot = -1;
            snap.LeftStick = Vector2.Zero;
            snap.RightStick = Vector2.Zero;
            snap.LeftTrigger = 0f;
            snap.RightTrigger = 0f;
            snap.GpA = snap.GpB = snap.GpX = snap.GpY = false;
            snap.GpLB = snap.GpRB = false;
            snap.GpDUp = snap.GpDDown = snap.GpDLeft = snap.GpDRight = false;
            snap.GamePadButtonsSummary = "none";
        }

        private static void ProbeMobileLauncherTouch(ILog logger)
        {
            if (_mlTouchAvailable)
                return;

            _lastMlProbeTicks = Stopwatch.GetTimestamp();
            try
            {
                const BindingFlags anyStatic = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
                Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < loaded.Length; i++)
                {
                    string asmName = loaded[i].GetName().Name ?? string.Empty;
                    if (!asmName.Contains("MobileLauncher", StringComparison.OrdinalIgnoreCase)
                        && !asmName.Contains("MobileJoystick", StringComparison.OrdinalIgnoreCase)
                        && !asmName.Contains("PocketLauncher", StringComparison.OrdinalIgnoreCase))
                        continue;

                    Type mti = loaded[i].GetType("MobileJoystick.MobileTouchInput");
                    Type mtc = loaded[i].GetType("MobileJoystick.MobileTouchContact");
                    if (mti == null || mtc == null)
                        continue;

                    MethodInfo getState = mti.GetMethod("GetState", anyStatic, null, Type.EmptyTypes, null);
                    // Only bind on Pocket Launcher 0.2.2+ where GetState() returns List<MobileTouchContact>
                    // (On 0.2.1 GetState() returns FNA TouchCollection, which must keep using the FNA TouchPanel path.)
                    if (getState == null || !getState.ReturnType.IsGenericType)
                        continue;

                    Type[] genArgs = getState.ReturnType.GetGenericArguments();
                    if (genArgs.Length != 1 || genArgs[0] != mtc)
                        continue;

                    PropertyInfo idProp = mtc.GetProperty("Id");
                    PropertyInfo posProp = mtc.GetProperty("Position");
                    PropertyInfo stateProp = mtc.GetProperty("State");

                    if (idProp != null && posProp != null && stateProp != null)
                    {
                        _mlTouchGetState = getState;
                        _mlContactIdProp = idProp;
                        _mlContactPosProp = posProp;
                        _mlContactStateProp = stateProp;
                        _mlTouchAvailable = true;
                        logger?.Info("UniversalKbmBridge v0.8.4: Bound tML Pocket Launcher 0.2.2+ MobileTouchInput.GetState().");
                        return;
                    }
                }
            }
            catch
            {
                _mlTouchAvailable = false;
            }
        }

        private static void ProbeTouchPanel(ILog logger)
        {
            ProbeMobileLauncherTouch(logger);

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

        private static void CaptureTouchPanel(RawInputSnapshot snap, int backW, int backH)
        {
            // Lazy retry in case MobileLauncher.Gameplay loaded after Mod.Load()
            if (!_mlTouchAvailable && (_lastMlProbeTicks == 0
                || ((snap.TimestampTicks - _lastMlProbeTicks) * 1000.0 / Stopwatch.Frequency) > 2000.0))
            {
                ProbeMobileLauncherTouch(null);
            }

            // Prefer tML Pocket Launcher 0.2.2+ native SDL3 touch snapshot (non-destructive shared list)
            if (_mlTouchAvailable && _mlTouchGetState != null)
            {
                snap.TouchApiAvailable = true;
                snap.TouchConnected = true;
                snap.TouchMaxPoints = 10;
                snap.TouchSource = "ML0.2.2";

                try
                {
                    int refW = Math.Max(1, snap.RealScreenW > 0 ? snap.RealScreenW : backW);
                    int refH = Math.Max(1, snap.RealScreenH > 0 ? snap.RealScreenH : backH);
                    object listObj = _mlTouchGetState.Invoke(null, null);

                    if (listObj is IEnumerable contacts)
                    {
                        var sb = new StringBuilder();
                        int count = 0;
                        foreach (object c in contacts)
                        {
                            if (c == null) continue;
                            Vector2 pos = (Vector2)(_mlContactPosProp.GetValue(c) ?? Vector2.Zero);
                            if (pos.X < -50f || pos.Y < -50f)
                                continue;

                            count++;
                            int id = (int)(_mlContactIdProp.GetValue(c) ?? count);
                            string st = _mlContactStateProp.GetValue(c)?.ToString() ?? "?";
                            float nx = Math.Clamp(pos.X / refW, 0f, 1f);
                            float ny = Math.Clamp(pos.Y / refH, 0f, 1f);
                            // Project into BackBuffer pixel coordinates so joystick & look deltas stay resolution-invariant
                            float bx = nx * backW;
                            float by = ny * backH;

                            snap.Touches.Add(new TouchFinger(id, bx, by, nx, ny, st));

                            if (count <= 3)
                            {
                                char stChar = st.Length > 0 ? st[0] : '?';
                                if (sb.Length > 0) sb.Append(' ');
                                sb.Append($"#{id}:{stChar}({(int)bx},{(int)by})");
                            }
                        }

                        snap.TouchCount = count;
                        snap.TouchSummary = count > 0 ? sb.ToString() : "none";
                        return;
                    }
                }
                catch
                {
                    snap.TouchSummary = "ml read err";
                    return;
                }
            }

            snap.TouchSource = "FNA";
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

                object rawTouchObj;
                LauncherOverlaySuppressor.BeginTouchReadBypass();
                try
                {
                    rawTouchObj = _touchGetState.Invoke(null, null);
                }
                finally
                {
                    LauncherOverlaySuppressor.EndTouchReadBypass();
                }

                if (rawTouchObj is IEnumerable touches)
                {
                    var sb = new StringBuilder();
                    int count = 0;
                    foreach (object loc in touches)
                    {
                        if (loc == null) continue;
                        Vector2 pos = _locPosProp != null ? (Vector2)(_locPosProp.GetValue(loc) ?? Vector2.Zero) : Vector2.Zero;
                        if (pos.X < -50f || pos.Y < -50f)
                            continue;

                        count++;
                        int id = _locIdProp != null ? (int)(_locIdProp.GetValue(loc) ?? 0) : count;
                        string st = _locStateProp?.GetValue(loc)?.ToString() ?? "?";
                        float nx = Math.Clamp(pos.X / backW, 0f, 1f);
                        float ny = Math.Clamp(pos.Y / backH, 0f, 1f);

                        snap.Touches.Add(new TouchFinger(id, pos.X, pos.Y, nx, ny, st));

                        if (count <= 3)
                        {
                            char stChar = st.Length > 0 ? st[0] : '?';
                            if (sb.Length > 0) sb.Append(' ');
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
