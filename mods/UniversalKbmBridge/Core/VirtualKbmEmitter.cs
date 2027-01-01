using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using log4net;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameInput;
using Terraria.ModLoader;
using UniversalKbmBridge.Config;

namespace UniversalKbmBridge.Core
{
    public static class VirtualKbmEmitter
    {
        [ThreadStatic]
        private static bool _bypassHooks;

        [ThreadStatic]
        private static bool _inPump;

        private static bool _hooksRegistered;
        private static VirtualKbmState _state = new VirtualKbmState();

        // Latched software mouse-lock state (NEVER times out while idle in 3D!)
        private static bool _lockLatched;
        private static bool _wasLockedBeforeUi;
        private static bool _manualUnlockRequested;
        private static long _lastSetPosTicks;

        // Optional reflection cache for TerraVoxel 3D cursor-lock & fullscreen map state (zero hard dependency)
        private static bool _tvProbed;
        private static PropertyInfo _tvActiveProp;
        private static PropertyInfo _tvGameProp;
        private static PropertyInfo _tvCursorLockedProp;
        private static MemberInfo _tvMapOwnerMember;
        private static MemberInfo _tvMapOpenMember;
        private static int _lockCenterX = 640;
        private static int _lockCenterY = 360;
        private static long _setPosWindowStartTicks;
        private static int _setPosWindowCount;
        private static int _setPosPerSec;

        // Sub-pixel relative look accumulators + persistent virtual lock cursor
        // Supports BOTH classic per-frame Mouse.SetPosition mods AND TerraVoxel v0.1.137+ 48px-box MouseLook
        private static float _pendingLookX;
        private static float _pendingLookY;
        private static int _virtualLockCursorX = 640;
        private static int _virtualLockCursorY = 360;
        private static bool _virtualLockCursorInitialized;
        private static long _lastLookInputTicks;
        private static int _virtualScrollOffset;

        // One-way trigger assertion tracking (so releasing clears cleanly without breaking native keys)
        private static bool _weAssertedJump;
        private static bool _weAssertedW;
        private static bool _weAssertedS;
        private static bool _weAssertedA;
        private static bool _weAssertedD;
        private static bool _weAssertedMouseLeft;
        private static bool _weAssertedMouseRight;
        private static bool _weAssertedGrapple;
        private static bool _weAssertedMount;
        private static bool _weAssertedHeal;
        private static bool _weAssertedMana;
        private static bool _weAssertedBuff;
        private static bool _weAssertedSmart;
        private static readonly HashSet<string> _weAssertedModKeys = new HashSet<string>(StringComparer.Ordinal);
        private static readonly List<string> _modKeysToRelease = new List<string>(8);

        // 120Hz pump throttle (ensures TouchPanel is polled once per draw/update frame)
        private static long _lastPumpTicks;

        // Safe non-printing PC KB/M Keep-Alive pulse (F23 <-> F24 every game tick) so launcher stays in PC HUD mode with zero 220ms flash
        private static bool _keepAliveFlip;
        private static uint _lastKeepAliveGameTick;
        private static int _prevTouchCountForKeepAlive;
        private static bool _prevGamepadConnected;
        private static Keys _activeKeepAliveKey = Keys.None;

        public static VirtualKbmState State => _state;
        public static Keys ActiveKeepAliveKey => _activeKeepAliveKey;
        public static bool IsLockLatched => _lockLatched;
        public static bool WasLockedBeforeUi => _wasLockedBeforeUi;
        public static int LockCenterX => _lockCenterX;
        public static int LockCenterY => _lockCenterY;
        public static int VirtualLockOffsetX => _virtualLockCursorInitialized ? (_virtualLockCursorX - _lockCenterX) : 0;
        public static int VirtualLockOffsetY => _virtualLockCursorInitialized ? (_virtualLockCursorY - _lockCenterY) : 0;

        public static int SetPosCallsPerSec
        {
            get
            {
                if (_lastSetPosTicks <= 0)
                    return 0;
                double ageMs = (Stopwatch.GetTimestamp() - _lastSetPosTicks) * 1000.0 / Stopwatch.Frequency;
                return ageMs < 1500.0 ? Math.Max(_setPosPerSec, _setPosWindowCount) : 0;
            }
        }

        public static void ForceUnlock()
        {
            _lockLatched = false;
            _pendingLookX = 0f;
            _pendingLookY = 0f;
            _virtualLockCursorInitialized = false;
        }

        public static void ToggleManualLock()
        {
            if (_lockLatched)
            {
                _manualUnlockRequested = true;
                ForceUnlock();
                return;
            }

            _manualUnlockRequested = false;
            int backW = Main.instance?.GraphicsDevice?.PresentationParameters?.BackBufferWidth ?? Main.screenWidth;
            int backH = Main.instance?.GraphicsDevice?.PresentationParameters?.BackBufferHeight ?? Main.screenHeight;
            _lockCenterX = Math.Max(1, backW / 2);
            _lockCenterY = Math.Max(1, backH / 2);
            _virtualLockCursorX = _lockCenterX;
            _virtualLockCursorY = _lockCenterY;
            _virtualLockCursorInitialized = true;
            _lockLatched = true;
            _lastSetPosTicks = Stopwatch.GetTimestamp();
        }

        public static MouseState ReadRawMouse()
        {
            _bypassHooks = true;
            try
            {
                return Mouse.GetState();
            }
            finally
            {
                _bypassHooks = false;
            }
        }

        public static KeyboardState ReadRawKeyboard()
        {
            _bypassHooks = true;
            try
            {
                return Keyboard.GetState();
            }
            finally
            {
                _bypassHooks = false;
            }
        }

        public static void Load(ILog logger)
        {
            if (_hooksRegistered)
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
                    MonoModHooks.Add(setPosMethod, new Action<Action<int, int>, int, int>(Hook_MouseSetPosition));

                MethodInfo mouseGetState = typeof(Mouse).GetMethod(
                    nameof(Mouse.GetState),
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    Type.EmptyTypes,
                    null);

                if (mouseGetState != null)
                    MonoModHooks.Add(mouseGetState, new Func<Func<MouseState>, MouseState>(Hook_MouseGetState));

                MethodInfo kbGetState0 = typeof(Keyboard).GetMethod(
                    nameof(Keyboard.GetState),
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    Type.EmptyTypes,
                    null);

                if (kbGetState0 != null)
                    MonoModHooks.Add(kbGetState0, new Func<Func<KeyboardState>, KeyboardState>(Hook_KeyboardGetState0));

                MethodInfo kbGetState1 = typeof(Keyboard).GetMethod(
                    nameof(Keyboard.GetState),
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    new[] { typeof(PlayerIndex) },
                    null);

                if (kbGetState1 != null)
                    MonoModHooks.Add(kbGetState1, new Func<Func<PlayerIndex, KeyboardState>, PlayerIndex, KeyboardState>(Hook_KeyboardGetState1));

                _hooksRegistered = true;
                logger?.Info("UniversalKbmBridge v0.8.6: Registered latched Mouse & Keyboard virtual emitter hooks.");
            }
            catch (Exception ex)
            {
                logger?.Error($"UniversalKbmBridge v0.8.6: Failed to register emitter hooks: {ex}");
            }
        }

        public static void Unload()
        {
            AndroidGyroProvider.Stop();
            _hooksRegistered = false;
            _tvProbed = false;
            _tvActiveProp = null;
            _tvGameProp = null;
            _tvCursorLockedProp = null;
            _tvMapOwnerMember = null;
            _tvMapOpenMember = null;
            Reset();
        }

        public static void Reset()
        {
            _state = new VirtualKbmState();
            _lockLatched = false;
            _wasLockedBeforeUi = false;
            _manualUnlockRequested = false;
            _lastSetPosTicks = 0;
            _setPosWindowStartTicks = 0;
            _setPosWindowCount = 0;
            _setPosPerSec = 0;
            _pendingLookX = 0f;
            _pendingLookY = 0f;
            _virtualLockCursorX = 640;
            _virtualLockCursorY = 360;
            _virtualLockCursorInitialized = false;
            _lastLookInputTicks = 0;
            _virtualScrollOffset = 0;
            _weAssertedJump = _weAssertedW = _weAssertedS = _weAssertedA = _weAssertedD = false;
            _weAssertedMouseLeft = _weAssertedMouseRight = false;
            _weAssertedGrapple = _weAssertedMount = _weAssertedHeal = _weAssertedMana = _weAssertedBuff = _weAssertedSmart = false;
            _weAssertedModKeys.Clear();
            _modKeysToRelease.Clear();
            _lastPumpTicks = 0;
            _keepAliveFlip = false;
            _lastKeepAliveGameTick = 0;
            _prevTouchCountForKeepAlive = 0;
            _prevGamepadConnected = false;
            _activeKeepAliveKey = Keys.None;
        }

        public static void PumpPipeline(bool force)
        {
            if (_inPump)
                return;

            long now = Stopwatch.GetTimestamp();
            if (!force && _lastPumpTicks > 0)
            {
                double elapsedMs = (now - _lastPumpTicks) * 1000.0 / Stopwatch.Frequency;
                if (elapsedMs < 4.0)
                    return;
            }

            _inPump = true;
            try
            {
                _lastPumpTicks = now;

                // Release cursor-lock latch cleanly whenever any game UI / menu opens;
                // immediately re-latch when UI closes if an external 3D mod (e.g. TerraVoxel) has CursorLocked active.
                bool uiOpen = RawInputCollector.IsUiOpen();
                if (uiOpen)
                {
                    if (_lockLatched)
                        _wasLockedBeforeUi = true;
                    _lockLatched = false;
                    _virtualLockCursorInitialized = false;
                    _manualUnlockRequested = false;
                }
                else if (!_lockLatched && !_manualUnlockRequested && IsExternal3DCursorLocked())
                {
                    int backW = Main.instance?.GraphicsDevice?.PresentationParameters?.BackBufferWidth ?? Main.screenWidth;
                    int backH = Main.instance?.GraphicsDevice?.PresentationParameters?.BackBufferHeight ?? Main.screenHeight;
                    _lockCenterX = Math.Max(1, backW / 2);
                    _lockCenterY = Math.Max(1, backH / 2);
                    _virtualLockCursorX = _lockCenterX;
                    _virtualLockCursorY = _lockCenterY;
                    _virtualLockCursorInitialized = true;
                    _lockLatched = true;
                    _lastSetPosTicks = now;
                }

                // 1. Capture strictly unhooked raw hardware inputs
                RawInputSnapshot snapshot = RawInputCollector.CaptureFrame();

                // 1b. On physical controller connect/disconnect transition: immediately zero residual look deltas,
                //     recenter virtual lock cursor, clear tracked touch fingers, and restore PC Keyboard input mode.
                if (snapshot.GamePadConnected != _prevGamepadConnected)
                {
                    _prevGamepadConnected = snapshot.GamePadConnected;
                    _pendingLookX = 0f;
                    _pendingLookY = 0f;
                    if (_lockLatched)
                    {
                        _virtualLockCursorX = _lockCenterX;
                        _virtualLockCursorY = _lockCenterY;
                        _virtualLockCursorInitialized = true;
                    }
                    InputRouter.OnGamepadConnectionChanged(snapshot.GamePadConnected);
                    if (!snapshot.GamePadConnected)
                        LauncherOverlaySuppressor.ForceKeyboardModeNow();
                }

                // 2. Route TouchPanel + GamePad into clean virtual KB/M state
                var cfg = ModContent.GetInstance<BridgeConfig>();
                cfg?.EnsureCustomButtonsSeeded();
                VirtualKbmState virtualState = InputRouter.Route(snapshot);

                // 3. Update PC KB/M keep-alive pulse (active in gameplay, EDIT mode, and Inventory; off in Settings/Chat/Menus)
                UpdatePcKeepAliveKey(cfg, snapshot, now);

                // 4. Publish virtual KB/M state & update launcher overlay auto-hide
                UpdateState(virtualState, cfg);
                ApplyTerrariaTriggers();
                LauncherOverlaySuppressor.UpdateSuppressionState(cfg, snapshot, virtualState);

                // 5. Keep launcher mouse cursor visible in Inventory/menus and hidden while 3D cursor lock is latched
                if (cfg != null && cfg.EnableBridge && cfg.LockPcHudOnTouch && !Main.gameMenu)
                    AppContext.SetSwitch("MobileLauncher.ShowMouseCursor", uiOpen || !_lockLatched);
            }
            catch
            {
                // Keep game loop safe
            }
            finally
            {
                _inPump = false;
            }
        }

        private static void EnsureTerraVoxelProbed()
        {
            if (_tvProbed)
                return;

            _tvProbed = true;
            try
            {
                if (ModLoader.TryGetMod("TerraVoxel", out Mod tvMod))
                {
                    Type vsType = tvMod.Code?.GetType("TerraVoxel.Core.VoxelSystem");
                    Type vgType = tvMod.Code?.GetType("TerraVoxel.Core.VoxelGame");
                    const BindingFlags st = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
                    const BindingFlags inst = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                    _tvActiveProp = vsType?.GetProperty("Active", st);
                    _tvGameProp = vsType?.GetProperty("Game", st);
                    _tvCursorLockedProp = vgType?.GetProperty("CursorLocked", inst);

                    if (vgType != null)
                        ProbeTerraVoxelMapMember(vgType);
                }
            }
            catch
            {
                // Zero hard dependency if TerraVoxel is not installed
            }
        }

        private static void ProbeTerraVoxelMapMember(Type vgType)
        {
            const BindingFlags inst = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

            static bool IsDirectMapFlagName(string name)
            {
                if (string.IsNullOrEmpty(name)) return false;
                return name.Equals("MapOpen", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("FullMapOpen", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("IsMapOpen", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("WorldMapOpen", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("ShowFullMap", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("FullscreenMap", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("MapFullscreen", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("_mapOpen", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("_fullMapOpen", StringComparison.OrdinalIgnoreCase);
            }

            foreach (PropertyInfo p in vgType.GetProperties(inst))
            {
                if (p.PropertyType == typeof(bool) && p.CanRead && IsDirectMapFlagName(p.Name))
                {
                    _tvMapOwnerMember = null;
                    _tvMapOpenMember = p;
                    return;
                }
            }

            foreach (FieldInfo f in vgType.GetFields(inst))
            {
                if (f.FieldType == typeof(bool) && IsDirectMapFlagName(f.Name))
                {
                    _tvMapOwnerMember = null;
                    _tvMapOpenMember = f;
                    return;
                }
            }

            // Also inspect immediate *Map* sub-objects (e.g. WorldMap / FullMap / VoxelMap -> IsOpen / Open / Fullscreen)
            static bool IsSubMapOpenName(string name)
            {
                return name.Equals("IsOpen", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("Open", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("Fullscreen", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("IsFullscreen", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("FullMapOpen", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("_isOpen", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("_open", StringComparison.OrdinalIgnoreCase);
            }

            foreach (MemberInfo m in vgType.GetMembers(inst))
            {
                Type mt = m is PropertyInfo mp ? mp.PropertyType : (m is FieldInfo mf ? mf.FieldType : null);
                if (mt == null || mt.IsPrimitive || mt == typeof(string))
                    continue;
                if (!m.Name.Contains("Map", StringComparison.OrdinalIgnoreCase)
                    && !mt.Name.Contains("Map", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (m.Name.Contains("Mini", StringComparison.OrdinalIgnoreCase)
                    && !mt.Name.Contains("Full", StringComparison.OrdinalIgnoreCase))
                    continue;

                foreach (PropertyInfo sp in mt.GetProperties(inst))
                {
                    if (sp.PropertyType == typeof(bool) && sp.CanRead && IsSubMapOpenName(sp.Name))
                    {
                        _tvMapOwnerMember = m;
                        _tvMapOpenMember = sp;
                        return;
                    }
                }
                foreach (FieldInfo sf in mt.GetFields(inst))
                {
                    if (sf.FieldType == typeof(bool) && IsSubMapOpenName(sf.Name))
                    {
                        _tvMapOwnerMember = m;
                        _tvMapOpenMember = sf;
                        return;
                    }
                }
            }
        }

        private static bool IsExternal3DCursorLocked()
        {
            EnsureTerraVoxelProbed();
            if (_tvActiveProp == null || _tvGameProp == null || _tvCursorLockedProp == null)
                return false;

            try
            {
                if (!(bool)(_tvActiveProp.GetValue(null) ?? false))
                    return false;
                object game = _tvGameProp.GetValue(null);
                return game != null && (bool)(_tvCursorLockedProp.GetValue(game) ?? false);
            }
            catch
            {
                return false;
            }
        }

        public static bool IsExternal3DMapOpen()
        {
            EnsureTerraVoxelProbed();
            if (_tvActiveProp == null || _tvGameProp == null || _tvMapOpenMember == null)
                return false;

            try
            {
                if (!(bool)(_tvActiveProp.GetValue(null) ?? false))
                    return false;
                object target = _tvGameProp.GetValue(null);
                if (target == null)
                    return false;
                if (_tvMapOwnerMember is PropertyInfo op)
                    target = op.GetValue(target);
                else if (_tvMapOwnerMember is FieldInfo of)
                    target = of.GetValue(target);
                if (target == null)
                    return false;

                if (_tvMapOpenMember is PropertyInfo bp)
                    return (bool)(bp.GetValue(target) ?? false);
                if (_tvMapOpenMember is FieldInfo bf)
                    return (bool)(bf.GetValue(target) ?? false);
            }
            catch
            {
                return false;
            }
            return false;
        }

        public static bool TryCloseExternal3DMap()
        {
            EnsureTerraVoxelProbed();
            if (_tvActiveProp == null || _tvGameProp == null || _tvMapOpenMember == null)
                return false;

            try
            {
                if (!(bool)(_tvActiveProp.GetValue(null) ?? false))
                    return false;
                object target = _tvGameProp.GetValue(null);
                if (target == null)
                    return false;
                if (_tvMapOwnerMember is PropertyInfo op)
                    target = op.GetValue(target);
                else if (_tvMapOwnerMember is FieldInfo of)
                    target = of.GetValue(target);
                if (target == null)
                    return false;

                if (_tvMapOpenMember is PropertyInfo bp && bp.CanWrite)
                {
                    bp.SetValue(target, false);
                    return true;
                }
                if (_tvMapOpenMember is FieldInfo bf && !bf.IsInitOnly)
                {
                    bf.SetValue(target, false);
                    return true;
                }
            }
            catch
            {
                return false;
            }
            return false;
        }

        public static void UpdateState(VirtualKbmState nextState, BridgeConfig cfg)
        {
            _state = nextState ?? new VirtualKbmState();
            long now = Stopwatch.GetTimestamp();

            if (_state.ScrollDeltaStep != 0)
                _virtualScrollOffset += _state.ScrollDeltaStep * 120;

            if (_state.EditModeFreeze || _state.Mode != BridgeMode.RelativeLock || cfg == null || !cfg.EnableBridge)
            {
                _pendingLookX = 0f;
                _pendingLookY = 0f;
                return;
            }

            // Clamp per-step delta safely, while allowing full accumulation into persistent virtual cursor
            float maxStep = Math.Max(8f, cfg.MaxTurnPixelsPerFrame * 2.5f);
            if (_state.LookDeltaX != 0f || _state.LookDeltaY != 0f)
            {
                _pendingLookX = Math.Clamp(_pendingLookX + _state.LookDeltaX, -maxStep, maxStep);
                _pendingLookY = Math.Clamp(_pendingLookY + _state.LookDeltaY, -maxStep, maxStep);
                _lastLookInputTicks = now;
            }
            else if (_lastLookInputTicks > 0)
            {
                // Clear only tiny sub-pixel remainder (<1px) after idle; NEVER snap _virtualLockCursor back to center
                double idleMs = (now - _lastLookInputTicks) * 1000.0 / Stopwatch.Frequency;
                if (idleMs > 180.0)
                {
                    _pendingLookX = 0f;
                    _pendingLookY = 0f;
                }
            }
        }

        public static void ApplyTerrariaTriggers()
        {
            var cfg = ModContent.GetInstance<BridgeConfig>();
            if (cfg == null || !cfg.EnableBridge || _state == null || _state.EditModeFreeze || _state.Mode == BridgeMode.MenuUi)
            {
                ClearAssertedTriggers();
                return;
            }

            TriggersSet cur = PlayerInput.Triggers.Current;
            SyncTrigger(ref _weAssertedJump, _state.KeySpace, v => cur.Jump = v);
            SyncTrigger(ref _weAssertedW, _state.KeyW, v => cur.Up = v);
            SyncTrigger(ref _weAssertedS, _state.KeyS, v => cur.Down = v);
            SyncTrigger(ref _weAssertedA, _state.KeyA, v => cur.Left = v);
            SyncTrigger(ref _weAssertedD, _state.KeyD, v => cur.Right = v);

            SyncTrigger(ref _weAssertedGrapple, _state.TriggerGrapple, v => cur.Grapple = v);
            SyncTrigger(ref _weAssertedMount, _state.TriggerMount, v => cur.QuickMount = v);
            SyncTrigger(ref _weAssertedHeal, _state.TriggerHeal, v => cur.QuickHeal = v);
            SyncTrigger(ref _weAssertedMana, _state.TriggerMana, v => cur.QuickMana = v);
            SyncTrigger(ref _weAssertedBuff, _state.TriggerBuff, v => cur.QuickBuff = v);
            SyncTrigger(ref _weAssertedSmart, _state.TriggerSmartCursor, v => cur.SmartCursor = v);

            // In 2D standalone mode, also assert LMB/RMB virtual buttons onto Terraria Triggers cleanly
            bool assert2DClicks = _state.Mode != BridgeMode.RelativeLock;
            SyncTrigger(ref _weAssertedMouseLeft, assert2DClicks && _state.MouseLeft, v => cur.MouseLeft = v);
            SyncTrigger(ref _weAssertedMouseRight, assert2DClicks && _state.MouseRight, v => cur.MouseRight = v);

            // Apply auto-discovered ModKeybinds directly to PlayerInput.Triggers (Current / JustPressed / JustReleased)
            SyncModKeybinds(_state.ExtraModKeybinds);
        }

        private static void SyncModKeybinds(List<string> desired)
        {
            TriggersPack pack = PlayerInput.Triggers;
            if (pack == null)
                return;

            _modKeysToRelease.Clear();
            foreach (string held in _weAssertedModKeys)
            {
                if (desired == null || !desired.Contains(held))
                    _modKeysToRelease.Add(held);
            }

            for (int i = 0; i < _modKeysToRelease.Count; i++)
            {
                string key = _modKeysToRelease[i];
                _weAssertedModKeys.Remove(key);
                if (pack.Current.KeyStatus.ContainsKey(key))
                {
                    bool wasDown = pack.Old.KeyStatus.TryGetValue(key, out bool o) && o;
                    pack.Current.KeyStatus[key] = false;
                    pack.JustPressed.KeyStatus[key] = false;
                    pack.JustReleased.KeyStatus[key] = wasDown;
                }
            }

            if (desired == null || desired.Count == 0)
                return;

            for (int i = 0; i < desired.Count; i++)
            {
                string key = desired[i];
                if (string.IsNullOrEmpty(key) || !pack.Current.KeyStatus.ContainsKey(key))
                    continue;

                bool wasDown = pack.Old.KeyStatus.TryGetValue(key, out bool o) && o;
                pack.Current.KeyStatus[key] = true;
                pack.JustPressed.KeyStatus[key] = !wasDown;
                pack.JustReleased.KeyStatus[key] = false;
                _weAssertedModKeys.Add(key);
            }
        }

        private static void SyncTrigger(ref bool weAsserted, bool desired, Action<bool> setter)
        {
            if (desired)
            {
                setter(true);
                weAsserted = true;
            }
            else if (weAsserted)
            {
                setter(false);
                weAsserted = false;
            }
        }

        private static void ClearAssertedTriggers()
        {
            TriggersSet cur = PlayerInput.Triggers.Current;
            if (_weAssertedJump) { cur.Jump = false; _weAssertedJump = false; }
            if (_weAssertedW) { cur.Up = false; _weAssertedW = false; }
            if (_weAssertedS) { cur.Down = false; _weAssertedS = false; }
            if (_weAssertedA) { cur.Left = false; _weAssertedA = false; }
            if (_weAssertedD) { cur.Right = false; _weAssertedD = false; }
            if (_weAssertedMouseLeft) { cur.MouseLeft = false; _weAssertedMouseLeft = false; }
            if (_weAssertedMouseRight) { cur.MouseRight = false; _weAssertedMouseRight = false; }
            if (_weAssertedGrapple) { cur.Grapple = false; _weAssertedGrapple = false; }
            if (_weAssertedMount) { cur.QuickMount = false; _weAssertedMount = false; }
            if (_weAssertedHeal) { cur.QuickHeal = false; _weAssertedHeal = false; }
            if (_weAssertedMana) { cur.QuickMana = false; _weAssertedMana = false; }
            if (_weAssertedBuff) { cur.QuickBuff = false; _weAssertedBuff = false; }
            if (_weAssertedSmart) { cur.SmartCursor = false; _weAssertedSmart = false; }
            if (_weAssertedModKeys.Count > 0)
                SyncModKeybinds(null);
        }

        private static void Hook_MouseSetPosition(Action<int, int> orig, int x, int y)
        {
            try
            {
                var cfg = ModContent.GetInstance<BridgeConfig>();
                long now = Stopwatch.GetTimestamp();

                int backW = Main.instance?.GraphicsDevice?.PresentationParameters?.BackBufferWidth ?? Main.screenWidth;
                int backH = Main.instance?.GraphicsDevice?.PresentationParameters?.BackBufferHeight ?? Main.screenHeight;
                int vpW = Main.instance?.GraphicsDevice?.Viewport.Width ?? Main.screenWidth;
                int vpH = Main.instance?.GraphicsDevice?.Viewport.Height ?? Main.screenHeight;

                bool nearBack = Math.Abs(x - backW / 2) <= 28 && Math.Abs(y - backH / 2) <= 28;
                bool nearScreen = Math.Abs(x - Main.screenWidth / 2) <= 28 && Math.Abs(y - Main.screenHeight / 2) <= 28;
                bool nearVp = Math.Abs(x - vpW / 2) <= 28 && Math.Abs(y - vpH / 2) <= 28;
                bool nearPrevLock = _lockLatched && Math.Abs(x - _lockCenterX) <= 64 && Math.Abs(y - _lockCenterY) <= 64;
                bool nearCenter = nearBack || nearScreen || nearVp || nearPrevLock;

                if (nearCenter && !RawInputCollector.IsUiOpen())
                {
                    bool newlyLatched = !_lockLatched;
                    _manualUnlockRequested = false;
                    _lockLatched = true;
                    _lockCenterX = x;
                    _lockCenterY = y;
                    // Sync persistent virtual lock cursor to the exact recenter coordinates requested by the mod
                    _virtualLockCursorX = x;
                    _virtualLockCursorY = y;
                    _virtualLockCursorInitialized = true;

                    if (newlyLatched && (cfg == null || cfg.ObserveMouseLockCalls))
                        RawInputCollector.PushExternalEvent(now, $"Lock LATCHED ({x},{y})", new Color(251, 146, 60));
                }

                _lastSetPosTicks = now;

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
            catch
            {
                // Always allow underlying Mouse.SetPosition to run
            }

            orig(x, y);
        }

        private static MouseState Hook_MouseGetState(Func<MouseState> orig)
        {
            MouseState raw = orig();
            if (_bypassHooks)
                return raw;

            try
            {
                var cfg = ModContent.GetInstance<BridgeConfig>();
                if (cfg == null || !cfg.EnableBridge)
                    return raw;

                // Keep touch, keep-alive, & trigger routing synced at full draw rate during gameplay, Edit mode, or PC HUD lock
                if ((_lockLatched || InputRouter.LayoutEditMode || cfg.LockPcHudOnTouch) && !Main.gameMenu)
                    PumpPipeline(force: false);

                if (_state == null)
                    return raw;

                // CRITICAL FIX: While in EDIT mode, hold cursor frozen at its current virtual position with all clicks Released
                // so dragging/resizing buttons NEVER spins the 3D camera, swings items, or causes a jump on exit!
                if (_state.EditModeFreeze)
                {
                    int fx = _lockLatched ? (_virtualLockCursorInitialized ? _virtualLockCursorX : _lockCenterX) : raw.X;
                    int fy = _lockLatched ? (_virtualLockCursorInitialized ? _virtualLockCursorY : _lockCenterY) : raw.Y;
                    return new MouseState(
                        fx,
                        fy,
                        raw.ScrollWheelValue + _virtualScrollOffset,
                        ButtonState.Released,
                        ButtonState.Released,
                        ButtonState.Released,
                        ButtonState.Released,
                        ButtonState.Released);
                }

                if (_state.Mode == BridgeMode.RelativeLock)
                {
                    if (!_virtualLockCursorInitialized)
                    {
                        _virtualLockCursorX = _lockCenterX;
                        _virtualLockCursorY = _lockCenterY;
                        _virtualLockCursorInitialized = true;
                    }

                    // Consume integer look delta into persistent virtual cursor so both:
                    //  (a) TerraVoxel v0.1.137+ MouseLook (recenter only when |pos - center| > 48px)
                    //  (b) Classic 3D mods (recenter every frame via Mouse.SetPosition)
                    // read exact relative deltas with zero snap-back and infinite 360-degree turn!
                    int maxEmit = Math.Max(4, cfg.MaxTurnPixelsPerFrame);
                    int dx = Math.Clamp((int)MathF.Round(_pendingLookX), -maxEmit, maxEmit);
                    int dy = Math.Clamp((int)MathF.Round(_pendingLookY), -maxEmit, maxEmit);

                    if (dx != 0 || dy != 0)
                    {
                        _pendingLookX -= dx;
                        _pendingLookY -= dy;

                        int backW = Math.Max(64, Main.instance?.GraphicsDevice?.PresentationParameters?.BackBufferWidth ?? Main.screenWidth);
                        int backH = Math.Max(64, Main.instance?.GraphicsDevice?.PresentationParameters?.BackBufferHeight ?? Main.screenHeight);
                        int maxW = Math.Max(backW, Main.screenWidth);
                        int maxH = Math.Max(backH, Main.screenHeight);
                        _virtualLockCursorX = Math.Clamp(_virtualLockCursorX + dx, 4, maxW - 5);
                        _virtualLockCursorY = Math.Clamp(_virtualLockCursorY + dy, 4, maxH - 5);
                    }

                    // Block BOTH raw LeftButton and raw RightButton from mobile touch adapter in 3D lock mode
                    bool blockRawButtons = cfg.BlockRawTouchButtonsInLockMode;
                    bool leftPressed = _state.MouseLeft || (!blockRawButtons && raw.LeftButton == ButtonState.Pressed);
                    bool rightPressed = _state.MouseRight || (!blockRawButtons && raw.RightButton == ButtonState.Pressed);
                    bool midPressed = _state.MouseMiddle || raw.MiddleButton == ButtonState.Pressed;

                    return new MouseState(
                        _virtualLockCursorX,
                        _virtualLockCursorY,
                        raw.ScrollWheelValue + _virtualScrollOffset,
                        leftPressed ? ButtonState.Pressed : ButtonState.Released,
                        midPressed ? ButtonState.Pressed : ButtonState.Released,
                        rightPressed ? ButtonState.Pressed : ButtonState.Released,
                        raw.XButton1,
                        raw.XButton2);
                }

                if (_state.VirtualCursorActive && (_state.Mode == BridgeMode.AbsoluteCursor || _state.Mode == BridgeMode.MenuUi))
                {
                    bool leftPressed = _state.MouseLeft || raw.LeftButton == ButtonState.Pressed;
                    bool rightPressed = _state.MouseRight || raw.RightButton == ButtonState.Pressed;
                    bool midPressed = _state.MouseMiddle || raw.MiddleButton == ButtonState.Pressed;

                    return new MouseState(
                        (int)MathF.Round(_state.VirtualCursorX),
                        (int)MathF.Round(_state.VirtualCursorY),
                        raw.ScrollWheelValue + _virtualScrollOffset,
                        leftPressed ? ButtonState.Pressed : ButtonState.Released,
                        midPressed ? ButtonState.Pressed : ButtonState.Released,
                        rightPressed ? ButtonState.Pressed : ButtonState.Released,
                        raw.XButton1,
                        raw.XButton2);
                }

                // In MenuUi or 2D Passthrough mode: suppress accidental raw mouse click when touching INV, Settings, KB, Map/Inv helpers, joystick, or buttons
                if ((_state.Mode == BridgeMode.MenuUi && (_state.BtnInvActive || _state.BtnSettingsActive || _state.BtnKeyboardActive || _state.BtnMapCloseActive || _state.BtnMapZoomActive || _state.BtnInvHelperActive))
                    || (_state.Mode == BridgeMode.Passthrough
                        && (_state.JoystickActive || _state.BtnInvActive || _state.BtnSettingsActive || _state.BtnKeyboardActive || _state.BtnMapCloseActive || _state.BtnMapZoomActive || _state.BtnInvHelperActive || _state.ActiveCustomButtonIndices.Count > 0)
                        && !_state.MouseLeft))
                {
                    return new MouseState(
                        raw.X,
                        raw.Y,
                        raw.ScrollWheelValue + _virtualScrollOffset,
                        ButtonState.Released,
                        _state.MouseMiddle ? ButtonState.Pressed : raw.MiddleButton,
                        _state.MouseRight ? ButtonState.Pressed : raw.RightButton,
                        raw.XButton1,
                        raw.XButton2);
                }

                // Always keep accumulated virtual scroll wheel offset consistent (prevents map zoom / wheel snap-back)
                if (_virtualScrollOffset != 0)
                {
                    return new MouseState(
                        raw.X,
                        raw.Y,
                        raw.ScrollWheelValue + _virtualScrollOffset,
                        raw.LeftButton,
                        raw.MiddleButton,
                        raw.RightButton,
                        raw.XButton1,
                        raw.XButton2);
                }
            }
            catch
            {
                // Fall back to raw state safely
            }

            return raw;
        }

        private static KeyboardState Hook_KeyboardGetState0(Func<KeyboardState> orig)
        {
            KeyboardState raw = orig();
            if (_bypassHooks)
                return raw;
            return AugmentKeyboardState(raw);
        }

        private static KeyboardState Hook_KeyboardGetState1(Func<PlayerIndex, KeyboardState> orig, PlayerIndex index)
        {
            KeyboardState raw = orig(index);
            if (_bypassHooks)
                return raw;
            return AugmentKeyboardState(raw);
        }

        private static void UpdatePcKeepAliveKey(BridgeConfig cfg, RawInputSnapshot snapshot, long now)
        {
            // When MobileLauncher.Gameplay direct KB/M hooks are active, zero synthetic keep-alive keys are needed
            bool enableKeepAlive = cfg != null
                && cfg.EnableBridge
                && (cfg.LockPcHudOnTouch || (snapshot != null && snapshot.GamePadConnected && cfg.AutoHideTouchOnGamepad))
                && !LauncherOverlaySuppressor.IsDirectLauncherKbmHooked
                && snapshot != null
                && RawInputCollector.IsSafeForPcKeepAlive();

            if (!enableKeepAlive)
            {
                _activeKeepAliveKey = Keys.None;
                if (snapshot != null)
                    _prevTouchCountForKeepAlive = snapshot.TouchCount;
                return;
            }

            // Flip between F23 and F24 on EVERY single game tick AND on every touch change
            // so edge-triggered and level-triggered launcher KB/M checks stay locked in PC mode with zero 220ms flash
            uint tick = snapshot.GameTick;
            bool touchEdge = snapshot.TouchCount != _prevTouchCountForKeepAlive;
            if (tick != _lastKeepAliveGameTick || touchEdge)
            {
                _keepAliveFlip = !_keepAliveFlip;
                _lastKeepAliveGameTick = tick;
            }

            _prevTouchCountForKeepAlive = snapshot.TouchCount;
            _activeKeepAliveKey = _keepAliveFlip ? Keys.F23 : Keys.F24;
        }

        private static KeyboardState AugmentKeyboardState(KeyboardState raw)
        {
            try
            {
                var cfg = ModContent.GetInstance<BridgeConfig>();
                if (cfg == null || !cfg.EnableBridge || _state == null)
                    return raw;

                bool injectKeepAlive = cfg.LockPcHudOnTouch
                    && _activeKeepAliveKey != Keys.None
                    && RawInputCollector.IsSafeForPcKeepAlive();

                bool injectGameplayKeys = !_state.EditModeFreeze && _state.Mode != BridgeMode.MenuUi;
                bool injectUiPulse = !_state.EditModeFreeze && _state.UiPulseKey != Keys.None;
                bool injectInvMods = !_state.EditModeFreeze && Main.playerInventory && (_state.InvShiftHeld || _state.InvAltHeld);

                bool needGameplay = injectGameplayKeys && (
                    _state.KeyW || _state.KeyA || _state.KeyS || _state.KeyD
                    || _state.KeySpace || _state.KeyCrouch || _state.KeyInteract
                    || _state.ExtraKeys.Count > 0);

                if (!needGameplay && !injectKeepAlive && !injectUiPulse && !injectInvMods)
                    return raw;

                var keys = new List<Keys>(raw.GetPressedKeys());
                void AddKey(bool cond, Keys key)
                {
                    if (cond && key != Keys.None && !keys.Contains(key))
                        keys.Add(key);
                }

                if (injectGameplayKeys)
                {
                    int stickMode = _state.JoystickActive ? cfg.JoystickOutputMode : 0;
                    if (stickMode == 0)
                    {
                        AddKey(_state.KeyW, Keys.W);
                        AddKey(_state.KeyA, Keys.A);
                        AddKey(_state.KeyS, Keys.S);
                        AddKey(_state.KeyD, Keys.D);
                    }
                    else if (stickMode == 1)
                    {
                        AddKey(_state.KeyW, Keys.Up);
                        AddKey(_state.KeyA, Keys.Left);
                        AddKey(_state.KeyS, Keys.Down);
                        AddKey(_state.KeyD, Keys.Right);
                    }
                    // stickMode == 2: Terraria Triggers only (no raw keyboard WASD/Arrow keys injected)

                    AddKey(_state.KeySpace, Keys.Space);
                    AddKey(_state.KeyCrouch, Keys.LeftControl);
                    AddKey(_state.KeyInteract, Keys.E);

                    for (int i = 0; i < _state.ExtraKeys.Count; i++)
                        AddKey(true, _state.ExtraKeys[i]);
                }

                if (injectInvMods)
                {
                    AddKey(_state.InvShiftHeld, Keys.LeftShift);
                    AddKey(_state.InvAltHeld, Keys.LeftAlt);
                }

                if (injectUiPulse)
                    AddKey(true, _state.UiPulseKey);

                if (injectKeepAlive)
                    AddKey(true, _activeKeepAliveKey);

                return new KeyboardState(keys.ToArray());
            }
            catch
            {
                return raw;
            }
        }
    }
}
