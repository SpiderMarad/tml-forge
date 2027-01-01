using System;
using System.Collections.Generic;
using System.Reflection;
using log4net;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameInput;
using Terraria.ModLoader;
using Terraria.UI;
using UniversalKbmBridge.Config;

namespace UniversalKbmBridge.Core
{
    public static class LauncherOverlaySuppressor
    {
        private sealed class BoolToggleTarget
        {
            public MemberInfo Member;
            public bool HideValue;
            public bool HasOriginal;
            public bool OriginalValue;
        }

        [ThreadStatic]
        private static bool _bypassTouchHook;

        [ThreadStatic]
        private static bool _bypassUseNativeHook;

        [ThreadStatic]
        private static bool _forceMobileUiScale;

        private static bool _initialized;
        private static bool _suppressingNow;
        private static bool _lockPcHudNow;
        private static bool _forceKbmNow;
        private static bool _allowLauncherHotbarNow;
        private static bool _mobileHotbarLayerActive;
        private static bool _vanillaHotbarLayerActive = true;

        // Cached reflection handles for Pocket Launcher MobileJoystickLayout.CreateHotbarLayout / GetSlot
        private static MethodInfo _mjlCreateHotbarMethod;
        private static MethodInfo _mhlGetSlotMethod;
        private static bool _touchPanelHooked;
        private static bool _directLauncherKbmHooked;
        private static int _hookedDrawMethods;
        private static int _hookedBoolQueries;
        private static int _suppressedLayersCount;

        private static readonly List<string> _launcherAssemblies = new List<string>(4);
        private static readonly List<string> _launcherTypes = new List<string>(64);
        private static readonly List<string> _thirdPartyAssemblies = new List<string>(16);
        private static readonly List<string> _hookedTargets = new List<string>(32);
        private static readonly List<string> _matchedLayers = new List<string>(8);
        private static readonly List<string> _allNonVanillaLayers = new List<string>(16);
        private static readonly List<BoolToggleTarget> _boolToggles = new List<BoolToggleTarget>(16);

        // Direct handles into MobileLauncher.Gameplay (namespace MobileJoystick)
        private static FieldInfo _mtiUsingTouchField;
        private static FieldInfo _mtiUsingKbmField;
        private static FieldInfo _mtiFallbackKbmField;
        private static PropertyInfo _mtiUsingTouchProp;
        private static PropertyInfo _mtiUsingKbmProp;
        private static MethodInfo _mtiSetKbmActiveMethod;
        private static PropertyInfo _mmsDrawingEditorHudProp;
        private static MethodInfo _mtisShowKeyboardMethod;
        private static MethodInfo _mtisStopKeyboardMethod;

        // Live MobileJoystickConfig.Instance handles (immune to JIT inlining)
        private static PropertyInfo _mjcInstanceProp;
        private static PropertyInfo _mjcUseMobileInvProp;
        private static PropertyInfo _mjcUseMobileMapProp;
        private static PropertyInfo _mjcHideControlsProp;
        private static bool _mjcSavedOriginals;
        private static bool _mjcOrigUseMobileInv;
        private static bool _mjcOrigUseMobileMap;
        private static bool _mjcOrigHideControls;

        // Safe reflection handle to nudge PlayerInput into Keyboard mode when ForceKbmInputMode is active
        private static PropertyInfo _currentInputModeProp;
        private static FieldInfo _currentInputModeField;

        public static bool IsSuppressingNow => _suppressingNow;
        public static bool IsTouchPanelHooked => _touchPanelHooked;
        public static bool IsDirectLauncherKbmHooked => _directLauncherKbmHooked;
        public static bool CanShowNativeKeyboard => _mtisShowKeyboardMethod != null;
        public static bool IsLauncherHotbarControlling =>
            _mobileHotbarLayerActive
            || (_allowLauncherHotbarNow && _mjlCreateHotbarMethod != null && _mhlGetSlotMethod != null && _mjcInstanceProp != null);
        public static bool IsVanillaHotbarVisible => _vanillaHotbarLayerActive && !_mobileHotbarLayerActive;
        public static int HookedDrawCount => _hookedDrawMethods;
        public static int SuppressedLayerCount => _suppressedLayersCount;
        public static IReadOnlyList<string> LauncherAssemblies => _launcherAssemblies;
        public static IReadOnlyList<string> HookedTargets => _hookedTargets;
        public static IReadOnlyList<string> MatchedLayers => _matchedLayers;
        public static IReadOnlyList<string> NonVanillaLayers => _allNonVanillaLayers;

        public static string StatusSummary
        {
            get
            {
                Keys ka = VirtualKbmEmitter.ActiveKeepAliveKey;
                if (!_suppressingNow && !_lockPcHudNow && ka == Keys.None)
                    return "off";
                int ml = _directLauncherKbmHooked ? 1 : 0;
                int cf = (_mjcInstanceProp != null && _mjcSavedOriginals) ? 1 : 0;
                int tp = (_touchPanelHooked && _lockPcHudNow) ? 1 : 0;
                if (_directLauncherKbmHooked || cf == 1)
                    return $"ON (ML:{ml} CF:{cf} TP:{tp} L:{_suppressedLayersCount})";
                string kaTag = ka != Keys.None ? ka.ToString() : "off";
                return $"ON (ML:0 KA:{kaTag} TP:{tp} L:{_suppressedLayersCount})";
            }
        }

        public static void BeginTouchReadBypass()
        {
            _bypassTouchHook = true;
        }

        public static void EndTouchReadBypass()
        {
            _bypassTouchHook = false;
        }

        private static void EnsureNativeKeyboardMethods()
        {
            if (_mtisShowKeyboardMethod != null)
                return;

            try
            {
                const BindingFlags anyStatic = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
                Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < loaded.Length; i++)
                {
                    string asmName = loaded[i].GetName().Name ?? string.Empty;
                    if (!IsLauncherAssembly(asmName))
                        continue;
                    Type mtisType = loaded[i].GetType("MobileJoystick.MobileTextInputSystem");
                    if (mtisType != null)
                    {
                        _mtisShowKeyboardMethod = mtisType.GetMethod("ShowKeyboard", anyStatic, null, Type.EmptyTypes, null);
                        _mtisStopKeyboardMethod = mtisType.GetMethod("Stop", anyStatic, null, Type.EmptyTypes, null);
                        if (_mtisShowKeyboardMethod != null)
                            break;
                    }
                }
            }
            catch
            {
                // Ignore late probe error
            }
        }

        public static bool TryShowNativeKeyboard(bool openChatFallback = true)
        {
            EnsureNativeKeyboardMethods();

            if (_mtisShowKeyboardMethod != null)
            {
                try
                {
                    _mtisShowKeyboardMethod.Invoke(null, null);
                    return true;
                }
                catch
                {
                    return false;
                }
            }

            if (openChatFallback)
            {
                try
                {
                    if (!Main.gameMenu && !Main.ingameOptionsWindow && !Main.drawingPlayerChat)
                    {
                        Main.OpenPlayerChat();
                        return true;
                    }
                }
                catch
                {
                    // Ignore fallback failure
                }
            }

            return false;
        }

        public static void TryHideNativeKeyboard()
        {
            EnsureNativeKeyboardMethods();
            if (_mtisStopKeyboardMethod != null)
            {
                try
                {
                    _mtisStopKeyboardMethod.Invoke(null, null);
                }
                catch
                {
                    // Ignore runtime hide error
                }
            }
        }

        public static void OpenSettingsPauseMenu()
        {
            bool prevBypass = _bypassUseNativeHook;
            _bypassUseNativeHook = true;
            try
            {
                // Release 3D lock & suppression immediately so MobileMenuSystem.Open shows the Pocket Launcher Pause Menu
                VirtualKbmEmitter.ForceUnlock();
                _suppressingNow = false;
                _lockPcHudNow = false;
                EnforceMobileConfigOverrides(false);

                // Reset MobileTouchInput.UsingKeyboardMouse so 0.2.2+ MobileMenuSystem does not auto-close the Pause session
                try
                {
                    if (_mtiUsingKbmField != null)
                        _mtiUsingKbmField.SetValue(null, false);
                    else if (_mtiUsingKbmProp != null && _mtiUsingKbmProp.CanWrite)
                        _mtiUsingKbmProp.SetValue(null, false);
                }
                catch
                {
                    // Safe fallback
                }

                IngameOptions.Open();
            }
            catch
            {
                Main.ingameOptionsWindow = true;
            }
            finally
            {
                _bypassUseNativeHook = prevBypass;
            }
        }

        public static void Load(ILog logger)
        {
            if (_initialized)
                return;

            _initialized = true;
            _launcherAssemblies.Clear();
            _launcherTypes.Clear();
            _thirdPartyAssemblies.Clear();
            _hookedTargets.Clear();
            _boolToggles.Clear();
            _hookedDrawMethods = 0;
            _hookedBoolQueries = 0;
            _touchPanelHooked = false;
            _directLauncherKbmHooked = false;

            _mtiUsingTouchField = null;
            _mtiUsingKbmField = null;
            _mtiFallbackKbmField = null;
            _mtiUsingTouchProp = null;
            _mtiUsingKbmProp = null;
            _mtiSetKbmActiveMethod = null;
            _mmsDrawingEditorHudProp = null;
            _mtisShowKeyboardMethod = null;
            _mtisStopKeyboardMethod = null;
            _mjcInstanceProp = null;
            _mjcUseMobileInvProp = null;
            _mjcUseMobileMapProp = null;
            _mjcHideControlsProp = null;
            _mjcSavedOriginals = false;
            _mjlCreateHotbarMethod = null;
            _mhlGetSlotMethod = null;
            _allowLauncherHotbarNow = false;
            _mobileHotbarLayerActive = false;
            _vanillaHotbarLayerActive = true;

            CachePlayerInputModeSetter();

            // 1. Hook TouchPanel.GetState() so external mobile HUD listeners do not read our touches
            _touchPanelHooked = TryInstallTouchPanelHook(logger);

            // 2. Scan loaded assemblies for MobileLauncher.Gameplay and install exact KB/M lock hooks
            try
            {
                Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < loaded.Length; i++)
                {
                    Assembly asm = loaded[i];
                    string asmName = asm.GetName().Name ?? string.Empty;
                    if (string.IsNullOrEmpty(asmName))
                        continue;

                    if (IsLauncherAssembly(asmName))
                    {
                        _launcherAssemblies.Add(asmName);
                        TryHookMobileLauncherGameplay(asm, logger);
                        InspectAndHookAssembly(asm, logger);
                    }
                    else if (IsInterestingThirdPartyAssembly(asmName) && _thirdPartyAssemblies.Count < 16)
                    {
                        _thirdPartyAssemblies.Add(asmName);
                    }
                }

                logger?.Info($"UniversalKbmBridge v0.8.6: LauncherOverlaySuppressor DirectML={_directLauncherKbmHooked}, TouchPanelHook={_touchPanelHooked}, scanned {_launcherAssemblies.Count} launcher asm(s), hooked {_hookedTargets.Count} target(s).");
            }
            catch (Exception ex)
            {
                logger?.Warn($"UniversalKbmBridge v0.8.6: LauncherOverlaySuppressor load warning: {ex.Message}");
            }
        }

        public static void Unload()
        {
            EnforceMobileConfigOverrides(false);
            RestoreBoolToggles();
            _suppressingNow = false;
            _lockPcHudNow = false;
            _forceKbmNow = false;
            _initialized = false;
            _suppressedLayersCount = 0;
            _mobileHotbarLayerActive = false;
            _vanillaHotbarLayerActive = true;
            _matchedLayers.Clear();
            _allNonVanillaLayers.Clear();
        }

        public static void UpdateSuppressionState(BridgeConfig cfg, RawInputSnapshot snap, VirtualKbmState vState)
        {
            bool inWorldNotMenu = cfg != null
                && cfg.EnableBridge
                && snap != null
                && !Main.gameMenu
                && !Main.ingameOptionsWindow
                && !Main.inFancyUI;

            bool in3DSession = (vState != null && vState.Mode == BridgeMode.RelativeLock)
                || (Main.playerInventory && (ProfileManager.Detected3DMod || VirtualKbmEmitter.WasLockedBeforeUi));

            bool modeAllowed = cfg != null
                && (!cfg.AutoHideOnlyInLockMode
                    || InputRouter.LayoutEditMode
                    || in3DSession);

            bool hasGamepad = snap != null && snap.GamePadConnected;
            bool gamepadSuppress = hasGamepad && cfg.AutoHideTouchOnGamepad;

            // CRITICAL FIX (v0.8.6): Keep Pocket Launcher overlay suppression LOCKED ON while a physical controller
            // is connected so virtual KB/M look/keys never cause Pocket Launcher to glitch/flash its touch HUD back on screen!
            bool wantLockPcHud = inWorldNotMenu && (cfg.LockPcHudOnTouch || gamepadSuppress) && modeAllowed;
            bool wantSuppress = inWorldNotMenu && (cfg.AutoHideLauncherOverlay || cfg.LockPcHudOnTouch || gamepadSuppress) && modeAllowed;
            bool wantForceKbm = inWorldNotMenu && cfg.ForceKbmInputMode && !hasGamepad && RawInputCollector.IsSafeForPcKeepAlive();

            _lockPcHudNow = wantLockPcHud;
            _forceKbmNow = wantForceKbm;
            _allowLauncherHotbarNow = cfg != null && cfg.UseLauncherHotbarLayout && inWorldNotMenu && !gamepadSuppress;

            if (wantSuppress != _suppressingNow)
            {
                _suppressingNow = wantSuppress;
                ApplyBoolToggles(wantSuppress);
            }
            else if (wantSuppress && _boolToggles.Count > 0)
            {
                ApplyBoolToggles(true);
            }

            bool enforceNow = wantLockPcHud && !IsLauncherHudEditorOpen();
            EnforceMobileConfigOverrides(enforceNow);
            if (enforceNow)
                EnforceMobileTouchKbmState();

            if (wantForceKbm)
                TryForceKeyboardInputMode();
        }

        public static void SuppressInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            _allNonVanillaLayers.Clear();
            _matchedLayers.Clear();
            _suppressedLayersCount = 0;

            // Re-assert PC keyboard mode, live MobileJoystickConfig overrides & MobileTouchInput flags right before interface drawing
            bool enforceNow = _lockPcHudNow && !IsLauncherHudEditorOpen();
            EnforceMobileConfigOverrides(enforceNow);
            if (enforceNow)
                EnforceMobileTouchKbmState();
            if (_suppressingNow && _boolToggles.Count > 0)
                ApplyBoolToggles(true);
            if (_forceKbmNow && RawInputCollector.IsSafeForPcKeepAlive())
                TryForceKeyboardInputMode();

            if (layers == null)
                return;

            bool sawVanillaHotbar = false;
            bool vanillaHotbarActive = false;
            bool mobileHotbarActive = false;

            for (int i = 0; i < layers.Count; i++)
            {
                GameInterfaceLayer layer = layers[i];
                if (layer == null || string.IsNullOrEmpty(layer.Name))
                    continue;

                string name = layer.Name;
                if (name.Equals("Vanilla: Hotbar", StringComparison.OrdinalIgnoreCase))
                {
                    sawVanillaHotbar = true;
                    vanillaHotbarActive = layer.Active;
                    continue;
                }

                if (name.StartsWith("Vanilla:", StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith("UniversalKbmBridge:", StringComparison.OrdinalIgnoreCase))
                    continue;

                _allNonVanillaLayers.Add(name);

                if (IsLauncherOverlayLayerName(name))
                {
                    _matchedLayers.Add(name);
                    if (_suppressingNow && !IsLauncherHudEditorOpen())
                    {
                        layer.Active = false;
                        _suppressedLayersCount++;
                    }
                }

                if (name.Contains("Mobile Hotbar", StringComparison.OrdinalIgnoreCase) && layer.Active)
                    mobileHotbarActive = true;
            }

            _mobileHotbarLayerActive = mobileHotbarActive;
            _vanillaHotbarLayerActive = sawVanillaHotbar ? vanillaHotbarActive : !mobileHotbarActive;
        }

        public static void PrintProbeReport(bool verbose = false)
        {
            Main.NewText($"[KBM Probe v0.8.6] Suppress={StatusSummary} | NativeKB={(CanShowNativeKeyboard ? "OK" : "n/a")}", new Color(56, 189, 248));
            Main.NewText($"  Launcher Asms ({_launcherAssemblies.Count}): {(_launcherAssemblies.Count > 0 ? string.Join(", ", _launcherAssemblies) : "none matched")}", new Color(203, 213, 225));
            Main.NewText($"  Matched Layers ({_matchedLayers.Count}): {(_matchedLayers.Count > 0 ? string.Join(", ", _matchedLayers) : "none")}", new Color(110, 231, 183));
            Main.NewText($"  Hooked Targets ({_hookedTargets.Count}): {(_hookedTargets.Count > 0 ? string.Join(", ", _hookedTargets) : "none")}", new Color(250, 204, 21));

            if (_allNonVanillaLayers.Count > 0)
                Main.NewText($"  Other Layers ({_allNonVanillaLayers.Count}): {string.Join(", ", _allNonVanillaLayers)}", new Color(148, 163, 184));

            if (_launcherAssemblies.Count == 0 && _thirdPartyAssemblies.Count > 0)
                Main.NewText($"  Other Asms ({_thirdPartyAssemblies.Count}): {string.Join(", ", _thirdPartyAssemblies)}", new Color(148, 163, 184));

            if (verbose)
            {
                if (_launcherTypes.Count > 0)
                {
                    int show = Math.Min(20, _launcherTypes.Count);
                    Main.NewText($"  Launcher Types ({show}/{_launcherTypes.Count}): {string.Join(", ", _launcherTypes.GetRange(0, show))}", new Color(163, 230, 53));
                }
                else
                {
                    var hinted = CollectMobileHintedTypesInLoadedAsms(16);
                    if (hinted.Count > 0)
                        Main.NewText($"  Mobile-Hint Types ({hinted.Count}): {string.Join(", ", hinted)}", new Color(163, 230, 53));
                }
            }
        }

        private static bool IsLauncherHudEditorOpen()
        {
            if (_mmsDrawingEditorHudProp == null)
                return false;

            try
            {
                return (bool)(_mmsDrawingEditorHudProp.GetValue(null) ?? false);
            }
            catch
            {
                return false;
            }
        }

        private static void CacheMobileConfigMembers(Assembly asm)
        {
            const BindingFlags anyStatic = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            const BindingFlags anyInst = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

            Type mjcType = asm.GetType("MobileJoystick.MobileJoystickConfig");
            if (mjcType == null)
                return;

            _mjcInstanceProp = mjcType.GetProperty("Instance", anyStatic);
            _mjcUseMobileInvProp = mjcType.GetProperty("UseMobileInventory", anyInst);
            _mjcUseMobileMapProp = mjcType.GetProperty("UseMobileMinimap", anyInst);
            _mjcHideControlsProp = mjcType.GetProperty("HideGameControls", anyInst);

            if (_mjcInstanceProp != null)
                _hookedTargets.Add("MobileJoystickConfig.Instance");
        }

        private static void EnforceMobileConfigOverrides(bool suppress)
        {
            if (_mjcInstanceProp == null)
                return;

            try
            {
                object cfgObj = _mjcInstanceProp.GetValue(null);
                if (cfgObj == null)
                    return;

                if (suppress)
                {
                    if (!_mjcSavedOriginals)
                    {
                        _mjcOrigUseMobileInv = (bool)(_mjcUseMobileInvProp?.GetValue(cfgObj) ?? true);
                        _mjcOrigUseMobileMap = (bool)(_mjcUseMobileMapProp?.GetValue(cfgObj) ?? true);
                        _mjcOrigHideControls = (bool)(_mjcHideControlsProp?.GetValue(cfgObj) ?? false);
                        _mjcSavedOriginals = true;
                    }

                    if (_mjcUseMobileInvProp?.CanWrite == true && (bool)(_mjcUseMobileInvProp.GetValue(cfgObj) ?? true))
                        _mjcUseMobileInvProp.SetValue(cfgObj, false);

                    if (_mjcUseMobileMapProp?.CanWrite == true && (bool)(_mjcUseMobileMapProp.GetValue(cfgObj) ?? true))
                        _mjcUseMobileMapProp.SetValue(cfgObj, false);

                    if (_mjcHideControlsProp?.CanWrite == true && !(bool)(_mjcHideControlsProp.GetValue(cfgObj) ?? false))
                        _mjcHideControlsProp.SetValue(cfgObj, true);
                }
                else if (_mjcSavedOriginals)
                {
                    if (_mjcUseMobileInvProp?.CanWrite == true)
                        _mjcUseMobileInvProp.SetValue(cfgObj, _mjcOrigUseMobileInv);
                    if (_mjcUseMobileMapProp?.CanWrite == true)
                        _mjcUseMobileMapProp.SetValue(cfgObj, _mjcOrigUseMobileMap);
                    if (_mjcHideControlsProp?.CanWrite == true)
                        _mjcHideControlsProp.SetValue(cfgObj, _mjcOrigHideControls);
                    _mjcSavedOriginals = false;
                }
            }
            catch
            {
                // Keep gameplay safe if config instance is unavailable
            }
        }

        private static void EnforceMobileTouchKbmState()
        {
            try
            {
                if (_mtiFallbackKbmField != null)
                    _mtiFallbackKbmField.SetValue(null, true);

                if (_mtiUsingTouchField != null)
                    _mtiUsingTouchField.SetValue(null, false);
                else if (_mtiUsingTouchProp != null && _mtiUsingTouchProp.CanWrite)
                    _mtiUsingTouchProp.SetValue(null, false);

                bool curKbm = false;
                if (_mtiUsingKbmField != null)
                    curKbm = (bool)(_mtiUsingKbmField.GetValue(null) ?? false);
                else if (_mtiUsingKbmProp != null && _mtiUsingKbmProp.CanRead)
                    curKbm = (bool)(_mtiUsingKbmProp.GetValue(null) ?? false);

                if (!curKbm)
                {
                    if (_mtiSetKbmActiveMethod != null)
                    {
                        _mtiSetKbmActiveMethod.Invoke(null, new object[] { true });
                    }
                    else if (_mtiUsingKbmField != null)
                    {
                        _mtiUsingKbmField.SetValue(null, true);
                    }
                    else if (_mtiUsingKbmProp != null && _mtiUsingKbmProp.CanWrite)
                    {
                        _mtiUsingKbmProp.SetValue(null, true);
                    }
                }

                if (_lockPcHudNow && !Main.gameMenu)
                    AppContext.SetSwitch("MobileLauncher.ShowMouseCursor", RawInputCollector.IsUiOpen() || !VirtualKbmEmitter.IsLockLatched);
            }
            catch
            {
                // Keep gameplay safe if runtime restricts field write
            }
        }

        private static void TryHookMobileLauncherGameplay(Assembly asm, ILog logger)
        {
            const BindingFlags anyStatic = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

            try
            {
                // 0. Optional check for MobileMenuSystem.DrawingEditorHud so launcher's own HUD editor stays usable
                Type mmsType = asm.GetType("MobileJoystick.MobileMenuSystem");
                if (mmsType != null)
                    _mmsDrawingEditorHudProp = mmsType.GetProperty("DrawingEditorHud", anyStatic);

                // 0b. Cache MobileTextInputSystem.ShowKeyboard() for dedicated native/floating keyboard button
                Type mtisType = asm.GetType("MobileJoystick.MobileTextInputSystem");
                if (mtisType != null)
                {
                    _mtisShowKeyboardMethod = mtisType.GetMethod("ShowKeyboard", anyStatic, null, Type.EmptyTypes, null);
                    _mtisStopKeyboardMethod = mtisType.GetMethod("Stop", anyStatic, null, Type.EmptyTypes, null);
                }

                // 0c. Cache live MobileJoystickConfig.Instance properties (100% immune to JIT inlining)
                CacheMobileConfigMembers(asm);

                // 1. Hook MobileJoystick.MobileTouchInput — root cause of the single-frame mobile HUD flash on tap!
                //    Because OnTouch records raw contacts into scratchPresses, HasRawContacts becomes true on every tap,
                //    making ReadFallbackKeyboardMouse() return false for 1 frame inside FinalizeNormalizedContacts().
                Type mtiType = asm.GetType("MobileJoystick.MobileTouchInput");
                if (mtiType != null)
                {
                    _mtiUsingTouchProp = mtiType.GetProperty("UsingTouch", anyStatic);
                    _mtiUsingKbmProp = mtiType.GetProperty("UsingKeyboardMouse", anyStatic);
                    _mtiUsingTouchField = mtiType.GetField("<UsingTouch>k__BackingField", anyStatic);
                    _mtiUsingKbmField = mtiType.GetField("<UsingKeyboardMouse>k__BackingField", anyStatic);
                    _mtiFallbackKbmField = mtiType.GetField("fallbackKeyboardMouse", anyStatic);
                    _mtiSetKbmActiveMethod = mtiType.GetMethod("SetKeyboardMouseActive", anyStatic, null, new[] { typeof(bool) }, null);

                    MethodInfo readFallback = mtiType.GetMethod("ReadFallbackKeyboardMouse", anyStatic, null, Type.EmptyTypes, null);
                    if (readFallback != null && readFallback.ReturnType == typeof(bool))
                    {
                        try
                        {
                            MonoModHooks.Add(readFallback, new Func<Func<bool>, bool>(orig =>
                            {
                                if (_lockPcHudNow && !IsLauncherHudEditorOpen())
                                    return true;
                                return orig();
                            }));
                            _directLauncherKbmHooked = true;
                            _hookedBoolQueries++;
                            _hookedTargets.Add("MobileTouchInput.ReadFallbackKeyboardMouse");
                        }
                        catch (Exception ex)
                        {
                            logger?.Debug($"UniversalKbmBridge: ReadFallbackKeyboardMouse hook skipped: {ex.Message}");
                        }
                    }

                    // Also post-hook FinalizeNormalizedContacts() in case RyuJIT inlined ReadFallbackKeyboardMouse()
                    MethodInfo finalize = mtiType.GetMethod("FinalizeNormalizedContacts", anyStatic, null, Type.EmptyTypes, null);
                    if (finalize != null)
                    {
                        try
                        {
                            MethodInfo genericReg = typeof(LauncherOverlaySuppressor).GetMethod(
                                nameof(RegisterFinalizeNormalizedDetour),
                                BindingFlags.NonPublic | BindingFlags.Static);
                            if (genericReg != null)
                            {
                                MethodInfo bound = genericReg.MakeGenericMethod(finalize.ReturnType);
                                bool ok = (bool)(bound.Invoke(null, new object[] { finalize }) ?? false);
                                if (ok)
                                {
                                    _directLauncherKbmHooked = true;
                                    _hookedTargets.Add("MobileTouchInput.FinalizeNormalizedContacts");
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            logger?.Debug($"UniversalKbmBridge: FinalizeNormalizedContacts hook skipped: {ex.Message}");
                        }
                    }

                    // Prevent SetKeyboardMouseActive(false) from flipping UsingKeyboardMouse off during gameplay
                    if (_mtiSetKbmActiveMethod != null)
                    {
                        try
                        {
                            MonoModHooks.Add(_mtiSetKbmActiveMethod, new Action<Action<bool>, bool>((orig, active) =>
                            {
                                if (_lockPcHudNow && !active && !IsLauncherHudEditorOpen())
                                    active = true;
                                orig(active);
                            }));
                            _directLauncherKbmHooked = true;
                            _hookedTargets.Add("MobileTouchInput.SetKeyboardMouseActive");
                        }
                        catch (Exception ex)
                        {
                            logger?.Debug($"UniversalKbmBridge: SetKeyboardMouseActive hook skipped: {ex.Message}");
                        }
                    }
                }

                // 2. Hook MobileJoystick.MobileJoystickInput (0.2.1 & 0.2.2+):
                //    AutoHiddenForKeyboardMouse, UseNativeInterface, PreferNativeInterface, and ShouldUseControls
                //    so MobileMinimapSystem, MobileInventorySystem, MobileJoystickSystem, and MobileResourceLayoutSystem
                //    stay in PC mode cleanly without blocking MobileTouchInput.SampleTouch().
                Type mjiType = asm.GetType("MobileJoystick.MobileJoystickInput");
                if (mjiType != null)
                {
                    PropertyInfo autoHideProp = mjiType.GetProperty("AutoHiddenForKeyboardMouse", anyStatic);
                    MethodInfo autoHideGet = autoHideProp?.GetGetMethod(true);
                    if (autoHideGet != null && autoHideGet.ReturnType == typeof(bool))
                    {
                        try
                        {
                            MonoModHooks.Add(autoHideGet, new Func<Func<bool>, bool>(orig =>
                            {
                                if (_suppressingNow && !IsLauncherHudEditorOpen())
                                    return true;
                                return orig();
                            }));
                            _directLauncherKbmHooked = true;
                            _hookedBoolQueries++;
                            _hookedTargets.Add("MobileJoystickInput.AutoHiddenForKeyboardMouse");
                        }
                        catch (Exception ex)
                        {
                            logger?.Debug($"UniversalKbmBridge: AutoHiddenForKeyboardMouse hook skipped: {ex.Message}");
                        }
                    }

                    // tML Pocket Launcher 0.2.2+: primary gate for all mobile HUD, inventory, minimap, and overlay systems
                    PropertyInfo useNativeProp = mjiType.GetProperty("UseNativeInterface", anyStatic);
                    MethodInfo useNativeGet = useNativeProp?.GetGetMethod(true);
                    if (useNativeGet != null && useNativeGet.ReturnType == typeof(bool))
                    {
                        try
                        {
                            MonoModHooks.Add(useNativeGet, new Func<Func<bool>, bool>(orig =>
                            {
                                // Always keep Pocket Launcher mobile UI scale even when a physical controller sets UsingGamepad=true
                                if (_forceMobileUiScale)
                                    return false;
                                if (_bypassUseNativeHook || Main.ingameOptionsWindow || Main.inFancyUI)
                                    return PlayerInput.UsingGamepad;
                                if (_suppressingNow && !IsLauncherHudEditorOpen())
                                    return true;
                                return orig();
                            }));
                            _directLauncherKbmHooked = true;
                            _hookedBoolQueries++;
                            _hookedTargets.Add("MobileJoystickInput.UseNativeInterface");
                        }
                        catch (Exception ex)
                        {
                            logger?.Debug($"UniversalKbmBridge: UseNativeInterface hook skipped: {ex.Message}");
                        }
                    }

                    // Also hook PreferNativeInterface(bool, bool, bool) in case RyuJIT inlines UseNativeInterface
                    MethodInfo preferNative = mjiType.GetMethod(
                        "PreferNativeInterface",
                        anyStatic,
                        null,
                        new[] { typeof(bool), typeof(bool), typeof(bool) },
                        null);
                    if (preferNative != null && preferNative.ReturnType == typeof(bool))
                    {
                        try
                        {
                            MonoModHooks.Add(preferNative, new Func<Func<bool, bool, bool, bool>, bool, bool, bool, bool>((orig, gp, kbm, autoHide) =>
                            {
                                if (_forceMobileUiScale)
                                    return false;
                                if (_bypassUseNativeHook || Main.ingameOptionsWindow || Main.inFancyUI)
                                    return gp;
                                if (_suppressingNow && !IsLauncherHudEditorOpen())
                                    return true;
                                return orig(gp, kbm, autoHide);
                            }));
                            _directLauncherKbmHooked = true;
                            _hookedBoolQueries++;
                            _hookedTargets.Add("MobileJoystickInput.PreferNativeInterface");
                        }
                        catch (Exception ex)
                        {
                            logger?.Debug($"UniversalKbmBridge: PreferNativeInterface hook skipped: {ex.Message}");
                        }
                    }

                    MethodInfo shouldUse = mjiType.GetMethod("ShouldUseControls", anyStatic);
                    if (shouldUse != null && shouldUse.ReturnType == typeof(bool) && shouldUse.GetParameters().Length == 1)
                    {
                        try
                        {
                            MonoModHooks.Add(shouldUse, new Func<Func<object, bool>, object, bool>((orig, config) =>
                            {
                                if (_suppressingNow && !IsLauncherHudEditorOpen())
                                    return false;
                                return orig(config);
                            }));
                            _directLauncherKbmHooked = true;
                            _hookedBoolQueries++;
                            _hookedTargets.Add("MobileJoystickInput.ShouldUseControls");
                        }
                        catch (Exception ex)
                        {
                            logger?.Debug($"UniversalKbmBridge: ShouldUseControls hook skipped: {ex.Message}");
                        }
                    }
                }

                // 3. Preserve MobileUiScale.SetZoomUI & GameplayLayerScale on tML Pocket Launcher 0.2.2+
                //    Because 0.2.2 clamps Main.UIScaleWanted to [0.5..1.0] and skips ScreenMaxScale() whenever
                //    UseNativeInterface is true, bypassing our override inside MobileUiScale keeps the PC UI
                //    (hotbar, Blue PC Inventory, hearts, minimap) at full comfortable mobile size.
                Type musType = asm.GetType("MobileJoystick.MobileUiScale");
                if (musType != null)
                {
                    MethodInfo setZoomUi = musType.GetMethod("SetZoomUI", anyStatic);
                    if (setZoomUi != null && setZoomUi.GetParameters().Length == 1)
                    {
                        try
                        {
                            MethodInfo genericReg = typeof(LauncherOverlaySuppressor).GetMethod(
                                nameof(RegisterSetZoomUiBypassDetour),
                                BindingFlags.NonPublic | BindingFlags.Static);
                            if (genericReg != null)
                            {
                                Type origParamType = setZoomUi.GetParameters()[0].ParameterType;
                                MethodInfo bound = genericReg.MakeGenericMethod(origParamType);
                                bool ok = (bool)(bound.Invoke(null, new object[] { setZoomUi }) ?? false);
                                if (ok)
                                    _hookedTargets.Add("MobileUiScale.SetZoomUI");
                            }
                        }
                        catch (Exception ex)
                        {
                            logger?.Debug($"UniversalKbmBridge: MobileUiScale.SetZoomUI hook skipped: {ex.Message}");
                        }
                    }

                    PropertyInfo gameplayScaleProp = musType.GetProperty("GameplayLayerScale", anyStatic);
                    MethodInfo gameplayScaleGet = gameplayScaleProp?.GetGetMethod(true);
                    if (gameplayScaleGet != null && gameplayScaleGet.ReturnType == typeof(float))
                    {
                        try
                        {
                            MonoModHooks.Add(gameplayScaleGet, new Func<Func<float>, float>(orig =>
                            {
                                bool prev = _forceMobileUiScale;
                                _forceMobileUiScale = true;
                                try
                                {
                                    return orig();
                                }
                                finally
                                {
                                    _forceMobileUiScale = prev;
                                }
                            }));
                            _hookedTargets.Add("MobileUiScale.GameplayLayerScale");
                        }
                        catch (Exception ex)
                        {
                            logger?.Debug($"UniversalKbmBridge: MobileUiScale.GameplayLayerScale hook skipped: {ex.Message}");
                        }
                    }
                }

                // 4. Allow Pocket Launcher's themed Mobile Hotbar (Vertical 2-col or Horizontal 1-row) to follow
                //    Settings -> Interface -> Hotbar orientation EVEN WHILE KBM -> HIDE is ON,
                //    and sync MobileJoystickSystem.HideNativeCursor cleanly.
                Type mjlType = asm.GetType("MobileJoystick.MobileJoystickLayout");
                Type mjcTypeForHotbar = asm.GetType("MobileJoystick.MobileJoystickConfig");
                if (mjlType != null && mjcTypeForHotbar != null)
                {
                    _mjlCreateHotbarMethod = mjlType.GetMethod("CreateHotbarLayout", anyStatic, null, new[] { mjcTypeForHotbar }, null);
                    if (_mjlCreateHotbarMethod != null)
                        _mhlGetSlotMethod = _mjlCreateHotbarMethod.ReturnType.GetMethod("GetSlot", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(int) }, null);
                }

                Type mjsType = asm.GetType("MobileJoystick.MobileJoystickSystem");
                if (mjsType != null)
                {
                    // Hook ModifyInterfaceLayers so MobileJoystick: Mobile Hotbar is installed using the user's chosen
                    // HotbarOrientation (Vertical or Horizontal), while MobileJoystick: Controls remains suppressed!
                    MethodInfo modLayers = mjsType.GetMethod("ModifyInterfaceLayers", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(List<GameInterfaceLayer>) }, null);
                    if (modLayers != null)
                    {
                        try
                        {
                            MonoModHooks.Add(modLayers, new Action<Action<object, List<GameInterfaceLayer>>, object, List<GameInterfaceLayer>>((orig, self, layers) =>
                            {
                                if (_allowLauncherHotbarNow && _suppressingNow && !Main.gameMenu && !Main.playerInventory)
                                {
                                    bool prev = _bypassUseNativeHook;
                                    _bypassUseNativeHook = true;
                                    try
                                    {
                                        orig(self, layers);
                                    }
                                    finally
                                    {
                                        _bypassUseNativeHook = prev;
                                    }
                                    return;
                                }
                                orig(self, layers);
                            }));
                            _hookedTargets.Add("MobileJoystickSystem.ModifyInterfaceLayers");
                        }
                        catch (Exception ex)
                        {
                            logger?.Debug($"UniversalKbmBridge: MobileJoystickSystem.ModifyInterfaceLayers hook skipped: {ex.Message}");
                        }
                    }
                    PropertyInfo hideCursorProp = mjsType.GetProperty("HideNativeCursor", anyStatic);
                    MethodInfo hideCursorGet = hideCursorProp?.GetGetMethod(true);
                    if (hideCursorGet != null && hideCursorGet.ReturnType == typeof(bool))
                    {
                        try
                        {
                            MonoModHooks.Add(hideCursorGet, new Func<Func<bool>, bool>(orig =>
                            {
                                if (_lockPcHudNow && !Main.gameMenu && !IsLauncherHudEditorOpen())
                                {
                                    bool uiOpen = RawInputCollector.IsUiOpen();
                                    if (VirtualKbmEmitter.IsLockLatched && !uiOpen && !InputRouter.LayoutEditMode)
                                        return true;
                                    if (uiOpen)
                                        return false;
                                }
                                return orig();
                            }));
                            _hookedTargets.Add("MobileJoystickSystem.HideNativeCursor");
                        }
                        catch (Exception ex)
                        {
                            logger?.Debug($"UniversalKbmBridge: MobileJoystickSystem.HideNativeCursor hook skipped: {ex.Message}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                logger?.Warn($"UniversalKbmBridge v0.8.6: MobileLauncher.Gameplay targeted hook warning: {ex.Message}");
            }
        }

        private static bool RegisterSetZoomUiBypassDetour<TOrig>(MethodInfo setZoomUiMethod)
        {
            MonoModHooks.Add(setZoomUiMethod, new Action<Action<TOrig>, TOrig>((orig, inner) =>
            {
                bool prev = _forceMobileUiScale;
                _forceMobileUiScale = true;
                try
                {
                    orig(inner);
                }
                finally
                {
                    _forceMobileUiScale = prev;
                }
            }));
            return true;
        }

        private static bool RegisterFinalizeNormalizedDetour<TTouchCollection>(MethodInfo finalizeMethod)
        {
            MonoModHooks.Add(finalizeMethod, new Func<Func<TTouchCollection>, TTouchCollection>(orig =>
            {
                TTouchCollection result = orig();
                if (_lockPcHudNow && !IsLauncherHudEditorOpen())
                    EnforceMobileTouchKbmState();
                return result;
            }));
            return true;
        }

        private static List<string> CollectMobileHintedTypesInLoadedAsms(int maxCount)
        {
            var found = new List<string>(maxCount);
            try
            {
                Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < loaded.Length && found.Count < maxCount; i++)
                {
                    string n = loaded[i].GetName().Name ?? string.Empty;
                    if (n.StartsWith("System", StringComparison.OrdinalIgnoreCase)
                        || n.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase)
                        || n.StartsWith("UniversalKbmBridge", StringComparison.OrdinalIgnoreCase))
                        continue;

                    Type[] ts;
                    try { ts = loaded[i].GetTypes(); }
                    catch (ReflectionTypeLoadException ex) { ts = ex.Types; }
                    catch { continue; }

                    if (ts == null) continue;
                    for (int t = 0; t < ts.Length && found.Count < maxCount; t++)
                    {
                        Type ty = ts[t];
                        if (ty == null || ty.Name.StartsWith("<", StringComparison.Ordinal))
                            continue;
                        string fn = ty.FullName ?? ty.Name;
                        if (fn.Contains("Mobile", StringComparison.OrdinalIgnoreCase)
                            || fn.Contains("Pocket", StringComparison.OrdinalIgnoreCase)
                            || fn.Contains("TouchOverlay", StringComparison.OrdinalIgnoreCase)
                            || fn.Contains("TouchControl", StringComparison.OrdinalIgnoreCase)
                            || fn.Contains("VirtualStick", StringComparison.OrdinalIgnoreCase))
                        {
                            found.Add($"{n}:{ty.Name}");
                        }
                    }
                }
            }
            catch
            {
                // Diagnostic only
            }
            return found;
        }

        private static bool TryInstallTouchPanelHook(ILog logger)
        {
            try
            {
                Assembly xnaAsm = typeof(Mouse).Assembly;
                Type tpType = xnaAsm.GetType("Microsoft.Xna.Framework.Input.Touch.TouchPanel");
                if (tpType == null)
                    return false;

                MethodInfo getState = tpType.GetMethod("GetState", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                if (getState == null)
                    return false;

                Type collType = getState.ReturnType;
                Type locType = xnaAsm.GetType("Microsoft.Xna.Framework.Input.Touch.TouchLocation");
                object emptyColl = null;

                if (locType != null)
                {
                    try
                    {
                        Array emptyArr = Array.CreateInstance(locType, 0);
                        emptyColl = Activator.CreateInstance(collType, new object[] { emptyArr });
                    }
                    catch
                    {
                        emptyColl = null;
                    }
                }

                if (emptyColl == null)
                    emptyColl = Activator.CreateInstance(collType);

                MethodInfo genericReg = typeof(LauncherOverlaySuppressor).GetMethod(
                    nameof(RegisterTouchGetStateDetour),
                    BindingFlags.NonPublic | BindingFlags.Static);

                if (genericReg == null)
                    return false;

                MethodInfo bound = genericReg.MakeGenericMethod(collType);
                bool ok = (bool)(bound.Invoke(null, new object[] { getState, emptyColl }) ?? false);
                if (ok)
                    _hookedTargets.Add("TouchPanel.GetState");
                return ok;
            }
            catch (Exception ex)
            {
                logger?.Warn($"UniversalKbmBridge v0.8.6: TouchPanel.GetState hook skipped: {ex.Message}");
                return false;
            }
        }

        private static bool RegisterTouchGetStateDetour<TTouchCollection>(MethodInfo getStateMethod, TTouchCollection emptyCollection)
        {
            MonoModHooks.Add(getStateMethod, new Func<Func<TTouchCollection>, TTouchCollection>(orig =>
            {
                if (_bypassTouchHook || !_lockPcHudNow || RawInputCollector.IsUiOpen())
                    return orig();

                return emptyCollection;
            }));
            return true;
        }

        private static bool IsLauncherAssembly(string asmName)
        {
            if (string.IsNullOrEmpty(asmName))
                return false;
            if (IsIgnoredCoreAssembly(asmName))
                return false;

            return asmName.Contains("MobileLauncher", StringComparison.OrdinalIgnoreCase)
                || asmName.Contains("PocketLauncher", StringComparison.OrdinalIgnoreCase)
                || asmName.Contains("MobileJoystick", StringComparison.OrdinalIgnoreCase)
                || asmName.Contains("MobileTouch", StringComparison.OrdinalIgnoreCase)
                || asmName.Contains("MobileGameplay", StringComparison.OrdinalIgnoreCase)
                || asmName.Contains("PocketGameplay", StringComparison.OrdinalIgnoreCase)
                || asmName.Contains("TouchControls", StringComparison.OrdinalIgnoreCase)
                || asmName.Contains("TouchHud", StringComparison.OrdinalIgnoreCase)
                || asmName.Contains("AndroidLauncher", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsInterestingThirdPartyAssembly(string asmName)
        {
            if (IsIgnoredCoreAssembly(asmName))
                return false;
            return !asmName.StartsWith("Mono", StringComparison.OrdinalIgnoreCase)
                && !asmName.StartsWith("Newtonsoft", StringComparison.OrdinalIgnoreCase)
                && !asmName.StartsWith("ReLogic", StringComparison.OrdinalIgnoreCase)
                && !asmName.StartsWith("Steamworks", StringComparison.OrdinalIgnoreCase)
                && !asmName.StartsWith("SteelSeries", StringComparison.OrdinalIgnoreCase)
                && !asmName.StartsWith("Ionic", StringComparison.OrdinalIgnoreCase)
                && !asmName.StartsWith("log4net", StringComparison.OrdinalIgnoreCase)
                && !asmName.StartsWith("MP3Sharp", StringComparison.OrdinalIgnoreCase)
                && !asmName.StartsWith("NVorbis", StringComparison.OrdinalIgnoreCase)
                && !asmName.StartsWith("RailSDK", StringComparison.OrdinalIgnoreCase)
                && !asmName.StartsWith("CsvHelper", StringComparison.OrdinalIgnoreCase)
                && !asmName.StartsWith("Stb", StringComparison.OrdinalIgnoreCase)
                && !asmName.StartsWith("ICSharpCode", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsIgnoredCoreAssembly(string asmName)
        {
            return asmName.StartsWith("UniversalKbmBridge", StringComparison.OrdinalIgnoreCase)
                || asmName.StartsWith("Terraria", StringComparison.OrdinalIgnoreCase)
                || asmName.StartsWith("tModLoader", StringComparison.OrdinalIgnoreCase)
                || asmName.StartsWith("FNA", StringComparison.OrdinalIgnoreCase)
                || asmName.StartsWith("System", StringComparison.OrdinalIgnoreCase)
                || asmName.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase)
                || asmName.StartsWith("mscorlib", StringComparison.OrdinalIgnoreCase)
                || asmName.StartsWith("netstandard", StringComparison.OrdinalIgnoreCase)
                || asmName.StartsWith("TerraVoxel", StringComparison.OrdinalIgnoreCase);
        }

        public static bool TryHitTestLauncherHotbar(float nx, float ny, RawInputSnapshot snap, out int slot)
        {
            slot = -1;
            if (!_allowLauncherHotbarNow || _mjlCreateHotbarMethod == null || _mhlGetSlotMethod == null || _mjcInstanceProp == null || snap == null)
                return false;

            try
            {
                object cfgObj = _mjcInstanceProp.GetValue(null);
                if (cfgObj == null)
                    return false;

                object layout = _mjlCreateHotbarMethod.Invoke(null, new[] { cfgObj });
                if (layout == null)
                    return false;

                int refW = Math.Max(1, snap.RealScreenW > 0 ? snap.RealScreenW : snap.BackBufferW);
                int refH = Math.Max(1, snap.RealScreenH > 0 ? snap.RealScreenH : snap.BackBufferH);
                int px = (int)(nx * refW);
                int py = (int)(ny * refH);

                for (int i = 0; i < 10; i++)
                {
                    Rectangle r = (Rectangle)_mhlGetSlotMethod.Invoke(layout, new object[] { i });
                    r.Inflate(4, 4);
                    if (r.Contains(px, py))
                    {
                        slot = i;
                        return true;
                    }
                }
            }
            catch
            {
                return false;
            }

            return false;
        }

        private static bool IsLauncherOverlayLayerName(string name)
        {
            if (_allowLauncherHotbarNow && name.Contains("Mobile Hotbar", StringComparison.OrdinalIgnoreCase))
                return false;

            return name.Contains("MobileJoystick", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Mobile Touch", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Mobile Hotbar", StringComparison.OrdinalIgnoreCase)
                || name.Contains("TouchOverlay", StringComparison.OrdinalIgnoreCase)
                || name.Contains("VirtualControl", StringComparison.OrdinalIgnoreCase)
                || name.Contains("ControlOverlay", StringComparison.OrdinalIgnoreCase)
                || name.Contains("GamepadOverlay", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Magnifier", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsOverlayRendererType(Type t)
        {
            string full = t.FullName ?? t.Name;

            if (full.Contains("TouchPanel", StringComparison.OrdinalIgnoreCase)
                || full.Contains("FnaTouch", StringComparison.OrdinalIgnoreCase)
                || full.Contains("MobileTouchInput", StringComparison.OrdinalIgnoreCase)
                || full.Contains("MobileTextInput", StringComparison.OrdinalIgnoreCase)
                || full.Contains("Performance", StringComparison.OrdinalIgnoreCase)
                || full.Contains("ParallelAndLock", StringComparison.OrdinalIgnoreCase)
                || full.Contains("Audio", StringComparison.OrdinalIgnoreCase)
                || full.Contains("Network", StringComparison.OrdinalIgnoreCase)
                || full.Contains("Memory", StringComparison.OrdinalIgnoreCase)
                || full.Contains("Gc", StringComparison.OrdinalIgnoreCase))
                return false;

            return full.Contains("TouchOverlay", StringComparison.OrdinalIgnoreCase)
                || full.Contains("ControlOverlay", StringComparison.OrdinalIgnoreCase)
                || full.Contains("MobilePrecisionMagnifier", StringComparison.OrdinalIgnoreCase)
                || full.Contains("MobileControls", StringComparison.OrdinalIgnoreCase)
                || full.Contains("TouchControls", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsSafeDrawMethodName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return false;
            if (name.Contains("Poll", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Update", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Input", StringComparison.OrdinalIgnoreCase))
                return false;

            return name.Equals("Draw", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("DrawOverlay", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("DrawControls", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("DrawMagnifier", StringComparison.OrdinalIgnoreCase);
        }

        private static void InspectAndHookAssembly(Assembly asm, ILog logger)
        {
            Type[] types;
            try
            {
                types = asm.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types;
            }
            catch
            {
                return;
            }

            if (types == null)
                return;

            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

            for (int i = 0; i < types.Length; i++)
            {
                Type t = types[i];
                if (t == null || t.IsInterface || t.IsGenericTypeDefinition)
                    continue;

                if (_launcherTypes.Count < 64 && !t.Name.StartsWith("<", StringComparison.Ordinal))
                    _launcherTypes.Add(t.Name);

                CollectStaticVisibilityToggles(t);

                if (!IsOverlayRendererType(t))
                    continue;

                MethodInfo[] methods = t.GetMethods(flags);
                for (int m = 0; m < methods.Length; m++)
                {
                    MethodInfo mi = methods[m];
                    if (mi.IsAbstract || mi.IsGenericMethod || !IsSafeDrawMethodName(mi.Name))
                        continue;

                    if (TryHookDrawMethod(mi, logger))
                    {
                        _hookedDrawMethods++;
                        _hookedTargets.Add($"{t.Name}.{mi.Name}");
                    }
                }
            }
        }

        private static void CollectStaticVisibilityToggles(Type t)
        {
            const BindingFlags staticFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly;

            PropertyInfo[] props = t.GetProperties(staticFlags);
            for (int i = 0; i < props.Length; i++)
            {
                PropertyInfo p = props[i];
                if (p.PropertyType != typeof(bool) || !p.CanRead || !p.CanWrite)
                    continue;

                if (ClassifyVisibilityMember(p.Name, out bool hideVal))
                    _boolToggles.Add(new BoolToggleTarget { Member = p, HideValue = hideVal });
            }

            FieldInfo[] fields = t.GetFields(staticFlags);
            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo f = fields[i];
                if (f.FieldType != typeof(bool) || f.IsInitOnly || f.IsLiteral)
                    continue;

                if (ClassifyVisibilityMember(f.Name, out bool hideVal))
                    _boolToggles.Add(new BoolToggleTarget { Member = f, HideValue = hideVal });
            }
        }

        private static bool ClassifyVisibilityMember(string name, out bool hideValue)
        {
            hideValue = false;
            if (name.Equals("OverlayVisible", StringComparison.OrdinalIgnoreCase)
                || name.Equals("ControlsVisible", StringComparison.OrdinalIgnoreCase)
                || name.Equals("TouchControlsVisible", StringComparison.OrdinalIgnoreCase)
                || name.Equals("ShowTouchOverlay", StringComparison.OrdinalIgnoreCase)
                || name.Equals("ShowTouchControls", StringComparison.OrdinalIgnoreCase))
            {
                hideValue = false;
                return true;
            }

            if (name.Equals("HideOverlay", StringComparison.OrdinalIgnoreCase)
                || name.Equals("HideTouchOverlay", StringComparison.OrdinalIgnoreCase)
                || name.Equals("HideTouchControls", StringComparison.OrdinalIgnoreCase)
                || name.Equals("SuppressOverlay", StringComparison.OrdinalIgnoreCase))
            {
                hideValue = true;
                return true;
            }

            return false;
        }

        private static bool TryHookDrawMethod(MethodInfo mi, ILog logger)
        {
            try
            {
                ParameterInfo[] ps = mi.GetParameters();
                if (mi.IsStatic)
                {
                    if (mi.ReturnType == typeof(void))
                    {
                        if (ps.Length == 0)
                        {
                            MonoModHooks.Add(mi, new Action<Action>(orig => { if (!_suppressingNow || IsLauncherHudEditorOpen()) orig(); }));
                            return true;
                        }
                        if (ps.Length == 1 && ps[0].ParameterType == typeof(SpriteBatch))
                        {
                            MonoModHooks.Add(mi, new Action<Action<SpriteBatch>, SpriteBatch>((orig, sb) => { if (!_suppressingNow || IsLauncherHudEditorOpen()) orig(sb); }));
                            return true;
                        }
                        if (ps.Length == 1 && ps[0].ParameterType == typeof(GameTime))
                        {
                            MonoModHooks.Add(mi, new Action<Action<GameTime>, GameTime>((orig, gt) => { if (!_suppressingNow || IsLauncherHudEditorOpen()) orig(gt); }));
                            return true;
                        }
                        if (ps.Length == 2 && ps[0].ParameterType == typeof(SpriteBatch) && ps[1].ParameterType == typeof(GameTime))
                        {
                            MonoModHooks.Add(mi, new Action<Action<SpriteBatch, GameTime>, SpriteBatch, GameTime>((orig, sb, gt) => { if (!_suppressingNow || IsLauncherHudEditorOpen()) orig(sb, gt); }));
                            return true;
                        }
                    }
                    else if (mi.ReturnType == typeof(bool) && ps.Length == 0)
                    {
                        MonoModHooks.Add(mi, new Func<Func<bool>, bool>(orig => (_suppressingNow && !IsLauncherHudEditorOpen()) ? true : orig()));
                        return true;
                    }
                }
                else if (mi.DeclaringType != null && !mi.DeclaringType.IsValueType)
                {
                    if (mi.ReturnType == typeof(void))
                    {
                        if (ps.Length == 0)
                        {
                            MonoModHooks.Add(mi, new Action<Action<object>, object>((orig, self) => { if (!_suppressingNow || IsLauncherHudEditorOpen()) orig(self); }));
                            return true;
                        }
                        if (ps.Length == 1 && ps[0].ParameterType == typeof(SpriteBatch))
                        {
                            MonoModHooks.Add(mi, new Action<Action<object, SpriteBatch>, object, SpriteBatch>((orig, self, sb) => { if (!_suppressingNow || IsLauncherHudEditorOpen()) orig(self, sb); }));
                            return true;
                        }
                        if (ps.Length == 1 && ps[0].ParameterType == typeof(GameTime))
                        {
                            MonoModHooks.Add(mi, new Action<Action<object, GameTime>, object, GameTime>((orig, self, gt) => { if (!_suppressingNow || IsLauncherHudEditorOpen()) orig(self, gt); }));
                            return true;
                        }
                    }
                    else if (mi.ReturnType == typeof(bool) && ps.Length == 0)
                    {
                        MonoModHooks.Add(mi, new Func<Func<object, bool>, object, bool>((orig, self) => (_suppressingNow && !IsLauncherHudEditorOpen()) ? true : orig(self)));
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                logger?.Debug($"UniversalKbmBridge: Skipped draw hook {mi.DeclaringType?.Name}.{mi.Name}: {ex.Message}");
            }

            return false;
        }

        private static void ApplyBoolToggles(bool suppress)
        {
            for (int i = 0; i < _boolToggles.Count; i++)
            {
                BoolToggleTarget t = _boolToggles[i];
                try
                {
                    if (t.Member is PropertyInfo p)
                    {
                        if (suppress)
                        {
                            if (!t.HasOriginal)
                            {
                                t.OriginalValue = (bool)(p.GetValue(null) ?? !t.HideValue);
                                t.HasOriginal = true;
                            }
                            p.SetValue(null, t.HideValue);
                        }
                        else if (t.HasOriginal)
                        {
                            p.SetValue(null, t.OriginalValue);
                            t.HasOriginal = false;
                        }
                    }
                    else if (t.Member is FieldInfo f)
                    {
                        if (suppress)
                        {
                            if (!t.HasOriginal)
                            {
                                t.OriginalValue = (bool)(f.GetValue(null) ?? !t.HideValue);
                                t.HasOriginal = true;
                            }
                            f.SetValue(null, t.HideValue);
                        }
                        else if (t.HasOriginal)
                        {
                            f.SetValue(null, t.OriginalValue);
                            t.HasOriginal = false;
                        }
                    }
                }
                catch
                {
                    // Ignore inaccessible runtime member
                }
            }
        }

        private static void RestoreBoolToggles()
        {
            ApplyBoolToggles(false);
        }

        private static void CachePlayerInputModeSetter()
        {
            try
            {
                Type piType = typeof(PlayerInput);
                _currentInputModeProp = piType.GetProperty("CurrentInputMode", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (_currentInputModeProp == null || _currentInputModeProp.GetSetMethod(true) == null)
                    _currentInputModeProp = null;

                _currentInputModeField = piType.GetField("<CurrentInputMode>k__BackingField", BindingFlags.NonPublic | BindingFlags.Static)
                    ?? piType.GetField("_currentInputMode", BindingFlags.NonPublic | BindingFlags.Static);
            }
            catch
            {
                _currentInputModeProp = null;
                _currentInputModeField = null;
            }
        }

        public static void ForceKeyboardModeNow()
        {
            TryForceKeyboardInputMode();
        }

        private static void TryForceKeyboardInputMode()
        {
            try
            {
                if (!PlayerInput.UsingGamepad && !PlayerInput.UsingGamepadUI)
                    return;

                if (_currentInputModeProp != null)
                    _currentInputModeProp.SetValue(null, InputMode.Keyboard);
                else if (_currentInputModeField != null)
                    _currentInputModeField.SetValue(null, InputMode.Keyboard);
            }
            catch
            {
                // Ignore if protected by runtime
            }
        }
    }
}
