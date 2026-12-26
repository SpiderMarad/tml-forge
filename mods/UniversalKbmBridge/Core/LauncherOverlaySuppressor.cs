using System;
using System.Collections.Generic;
using System.Reflection;
using log4net;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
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

        private static bool _initialized;
        private static bool _suppressingNow;
        private static int _hookedDrawMethods;
        private static int _suppressedLayersCount;

        private static readonly List<string> _launcherAssemblies = new List<string>(4);
        private static readonly List<string> _hookedTargets = new List<string>(16);
        private static readonly List<string> _matchedLayers = new List<string>(8);
        private static readonly List<string> _allNonVanillaLayers = new List<string>(16);
        private static readonly List<BoolToggleTarget> _boolToggles = new List<BoolToggleTarget>(8);

        // Safe reflection handle to nudge PlayerInput into Keyboard mode when ForceKbmInputMode is active
        private static PropertyInfo _currentInputModeProp;
        private static FieldInfo _currentInputModeField;

        public static bool IsSuppressingNow => _suppressingNow;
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
                if (!_suppressingNow)
                    return "off";
                return $"ON (L:{_suppressedLayersCount} H:{_hookedDrawMethods} T:{_boolToggles.Count})";
            }
        }

        public static void Load(ILog logger)
        {
            if (_initialized)
                return;

            _initialized = true;
            _launcherAssemblies.Clear();
            _hookedTargets.Clear();
            _boolToggles.Clear();
            _hookedDrawMethods = 0;

            CachePlayerInputModeSetter();

            try
            {
                Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < loaded.Length; i++)
                {
                    Assembly asm = loaded[i];
                    string asmName = asm.GetName().Name ?? string.Empty;
                    if (!IsLauncherAssembly(asmName))
                        continue;

                    _launcherAssemblies.Add(asmName);
                    InspectAndHookAssembly(asm, logger);
                }

                logger?.Info($"UniversalKbmBridge v0.4.0: LauncherOverlaySuppressor scanned {_launcherAssemblies.Count} launcher asm(s), hooked {_hookedDrawMethods} draw method(s), found {_boolToggles.Count} visibility toggle(s).");
            }
            catch (Exception ex)
            {
                logger?.Warn($"UniversalKbmBridge v0.4.0: LauncherOverlaySuppressor load warning: {ex.Message}");
            }
        }

        public static void Unload()
        {
            RestoreBoolToggles();
            _suppressingNow = false;
            _initialized = false;
            _suppressedLayersCount = 0;
            _matchedLayers.Clear();
            _allNonVanillaLayers.Clear();
        }

        public static void UpdateSuppressionState(BridgeConfig cfg, RawInputSnapshot snap, VirtualKbmState vState)
        {
            bool wantSuppress = cfg != null
                && cfg.EnableBridge
                && cfg.AutoHideLauncherOverlay
                && snap != null
                && !snap.UiOpen
                && (!cfg.AutoHideOnlyInLockMode || InputRouter.LayoutEditMode || (vState != null && vState.Mode == BridgeMode.RelativeLock));

            if (wantSuppress != _suppressingNow)
            {
                _suppressingNow = wantSuppress;
                ApplyBoolToggles(wantSuppress);
            }
            else if (wantSuppress && _boolToggles.Count > 0)
            {
                ApplyBoolToggles(true);
            }

            // Gently nudge Terraria into PC Keyboard mode so launcher KB/M auto-hide also activates
            if (cfg != null && cfg.EnableBridge && cfg.ForceKbmInputMode && snap != null && !snap.UiOpen && !snap.GamePadConnected)
            {
                TryForceKeyboardInputMode();
            }
        }

        public static void SuppressInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            _allNonVanillaLayers.Clear();
            _matchedLayers.Clear();
            _suppressedLayersCount = 0;

            if (layers == null)
                return;

            for (int i = 0; i < layers.Count; i++)
            {
                GameInterfaceLayer layer = layers[i];
                if (layer == null || string.IsNullOrEmpty(layer.Name))
                    continue;

                string name = layer.Name;
                if (name.StartsWith("Vanilla:", StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith("UniversalKbmBridge:", StringComparison.OrdinalIgnoreCase))
                    continue;

                _allNonVanillaLayers.Add(name);

                if (IsLauncherOverlayLayerName(name))
                {
                    _matchedLayers.Add(name);
                    if (_suppressingNow)
                    {
                        layer.Active = false;
                        _suppressedLayersCount++;
                    }
                }
            }
        }

        public static void PrintProbeReport()
        {
            Main.NewText($"[KBM Probe v0.4.0] Suppress={StatusSummary}", new Color(56, 189, 248));
            Main.NewText($"  Launcher Asms ({_launcherAssemblies.Count}): {(_launcherAssemblies.Count > 0 ? string.Join(", ", _launcherAssemblies) : "none detected")}", new Color(203, 213, 225));
            Main.NewText($"  Matched Layers ({_matchedLayers.Count}): {(_matchedLayers.Count > 0 ? string.Join(", ", _matchedLayers) : "none")}", new Color(110, 231, 183));
            Main.NewText($"  Hooked Draws ({_hookedTargets.Count}): {(_hookedTargets.Count > 0 ? string.Join(", ", _hookedTargets) : "none")}", new Color(250, 204, 21));
            if (_allNonVanillaLayers.Count > 0)
                Main.NewText($"  Other Layers ({_allNonVanillaLayers.Count}): {string.Join(", ", _allNonVanillaLayers)}", new Color(148, 163, 184));
        }

        private static bool IsLauncherAssembly(string asmName)
        {
            if (string.IsNullOrEmpty(asmName))
                return false;
            if (asmName.StartsWith("UniversalKbmBridge", StringComparison.OrdinalIgnoreCase)
                || asmName.StartsWith("Terraria", StringComparison.OrdinalIgnoreCase)
                || asmName.StartsWith("tModLoader", StringComparison.OrdinalIgnoreCase)
                || asmName.StartsWith("FNA", StringComparison.OrdinalIgnoreCase)
                || asmName.StartsWith("System", StringComparison.OrdinalIgnoreCase)
                || asmName.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase)
                || asmName.StartsWith("TerraVoxel", StringComparison.OrdinalIgnoreCase))
                return false;

            return asmName.Contains("MobileLauncher", StringComparison.OrdinalIgnoreCase)
                || asmName.Contains("PocketLauncher", StringComparison.OrdinalIgnoreCase)
                || asmName.Contains("MobileJoystick", StringComparison.OrdinalIgnoreCase)
                || asmName.Contains("MobileTouch", StringComparison.OrdinalIgnoreCase)
                || asmName.Contains("TouchControls", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsLauncherOverlayLayerName(string name)
        {
            return name.Contains("Mobile", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Touch", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Joystick", StringComparison.OrdinalIgnoreCase)
                || name.Contains("VirtualControl", StringComparison.OrdinalIgnoreCase)
                || name.Contains("ControlOverlay", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Pocket", StringComparison.OrdinalIgnoreCase)
                || name.Contains("GamepadOverlay", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsOverlayRendererType(Type t)
        {
            string full = t.FullName ?? t.Name;

            // STRICT SAFETY: Never hook TouchPanel, FNA touch bridges, input pollers, or performance patches
            if (full.Contains("TouchPanel", StringComparison.OrdinalIgnoreCase)
                || full.Contains("FnaTouch", StringComparison.OrdinalIgnoreCase)
                || full.Contains("Performance", StringComparison.OrdinalIgnoreCase)
                || full.Contains("ParallelAndLock", StringComparison.OrdinalIgnoreCase)
                || full.Contains("Audio", StringComparison.OrdinalIgnoreCase)
                || full.Contains("Network", StringComparison.OrdinalIgnoreCase)
                || full.Contains("Memory", StringComparison.OrdinalIgnoreCase)
                || full.Contains("Gc", StringComparison.OrdinalIgnoreCase))
                return false;

            return full.Contains("Joystick", StringComparison.OrdinalIgnoreCase)
                || full.Contains("TouchOverlay", StringComparison.OrdinalIgnoreCase)
                || full.Contains("ControlOverlay", StringComparison.OrdinalIgnoreCase)
                || full.Contains("MobileControls", StringComparison.OrdinalIgnoreCase)
                || full.Contains("TouchControls", StringComparison.OrdinalIgnoreCase)
                || full.Contains("VirtualButton", StringComparison.OrdinalIgnoreCase)
                || full.Contains("VirtualStick", StringComparison.OrdinalIgnoreCase)
                || full.Contains("TouchHud", StringComparison.OrdinalIgnoreCase)
                || full.Contains("TouchUi", StringComparison.OrdinalIgnoreCase)
                || full.Contains("TouchUI", StringComparison.OrdinalIgnoreCase)
                || full.Contains("Overlay", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsSafeDrawMethodName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return false;
            if (name.Contains("Poll", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Update", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Input", StringComparison.OrdinalIgnoreCase)
                || (name.Contains("Touch", StringComparison.OrdinalIgnoreCase)
                    && !name.StartsWith("Draw", StringComparison.OrdinalIgnoreCase)
                    && !name.StartsWith("Render", StringComparison.OrdinalIgnoreCase)))
                return false;

            return name.Equals("Draw", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("DrawOverlay", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("DrawControls", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("DrawTouch", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("DrawJoystick", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("DrawButtons", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("DrawHud", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("RenderOverlay", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("RenderControls", StringComparison.OrdinalIgnoreCase)
                || name.Equals("Render", StringComparison.OrdinalIgnoreCase);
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
                if (t == null || t.IsInterface || t.IsGenericTypeDefinition || !IsOverlayRendererType(t))
                    continue;

                // 1. Discover any explicit static visibility bool fields/properties
                CollectStaticVisibilityToggles(t);

                // 2. Hook safe Draw/Render methods only (never Update/Poll/TouchPanel)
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
                || name.Equals("ShowTouchControls", StringComparison.OrdinalIgnoreCase)
                || name.Equals("ShowControls", StringComparison.OrdinalIgnoreCase)
                || name.Equals("IsOverlayVisible", StringComparison.OrdinalIgnoreCase))
            {
                hideValue = false;
                return true;
            }

            if (name.Equals("HideOverlay", StringComparison.OrdinalIgnoreCase)
                || name.Equals("HideTouchOverlay", StringComparison.OrdinalIgnoreCase)
                || name.Equals("HideTouchControls", StringComparison.OrdinalIgnoreCase)
                || name.Equals("SuppressOverlay", StringComparison.OrdinalIgnoreCase)
                || name.Equals("IsOverlayHidden", StringComparison.OrdinalIgnoreCase))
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
                            MonoModHooks.Add(mi, new Action<Action>(orig => { if (!_suppressingNow) orig(); }));
                            return true;
                        }
                        if (ps.Length == 1 && ps[0].ParameterType == typeof(SpriteBatch))
                        {
                            MonoModHooks.Add(mi, new Action<Action<SpriteBatch>, SpriteBatch>((orig, sb) => { if (!_suppressingNow) orig(sb); }));
                            return true;
                        }
                        if (ps.Length == 1 && ps[0].ParameterType == typeof(GameTime))
                        {
                            MonoModHooks.Add(mi, new Action<Action<GameTime>, GameTime>((orig, gt) => { if (!_suppressingNow) orig(gt); }));
                            return true;
                        }
                        if (ps.Length == 2 && ps[0].ParameterType == typeof(SpriteBatch) && ps[1].ParameterType == typeof(GameTime))
                        {
                            MonoModHooks.Add(mi, new Action<Action<SpriteBatch, GameTime>, SpriteBatch, GameTime>((orig, sb, gt) => { if (!_suppressingNow) orig(sb, gt); }));
                            return true;
                        }
                    }
                    else if (mi.ReturnType == typeof(bool) && ps.Length == 0)
                    {
                        MonoModHooks.Add(mi, new Func<Func<bool>, bool>(orig => _suppressingNow ? true : orig()));
                        return true;
                    }
                }
                else if (mi.DeclaringType != null && !mi.DeclaringType.IsValueType)
                {
                    if (mi.ReturnType == typeof(void))
                    {
                        if (ps.Length == 0)
                        {
                            MonoModHooks.Add(mi, new Action<Action<object>, object>((orig, self) => { if (!_suppressingNow) orig(self); }));
                            return true;
                        }
                        if (ps.Length == 1 && ps[0].ParameterType == typeof(SpriteBatch))
                        {
                            MonoModHooks.Add(mi, new Action<Action<object, SpriteBatch>, object, SpriteBatch>((orig, self, sb) => { if (!_suppressingNow) orig(self, sb); }));
                            return true;
                        }
                        if (ps.Length == 1 && ps[0].ParameterType == typeof(GameTime))
                        {
                            MonoModHooks.Add(mi, new Action<Action<object, GameTime>, object, GameTime>((orig, self, gt) => { if (!_suppressingNow) orig(self, gt); }));
                            return true;
                        }
                    }
                    else if (mi.ReturnType == typeof(bool) && ps.Length == 0)
                    {
                        MonoModHooks.Add(mi, new Func<Func<object, bool>, object, bool>((orig, self) => _suppressingNow ? true : orig(self)));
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
