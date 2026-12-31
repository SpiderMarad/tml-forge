using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using System.Collections.Generic;
using Terraria.GameInput;
using Terraria.Localization;
using Terraria.ModLoader;
using UniversalKbmBridge.Config;

namespace UniversalKbmBridge.Core
{
    public enum SpecialBindingKind
    {
        None,
        Key,
        MouseLeft,
        MouseRight,
        MouseMiddle,
        WheelUp,
        WheelDown,
        Jump,
        Inventory,
        Grapple,
        QuickMount,
        QuickHeal,
        QuickMana,
        QuickBuff,
        SmartCursor,
        ShowKeyboard,
        OpenSettings,
        RadialWheel,
        Dash,
        ModKeybind
    }

    public static class ProfileManager
    {
        public static string ActiveProfileName { get; private set; } = "Auto (Universal)";
        public static bool Detected3DMod { get; private set; }
        public static string DetectedModLabel { get; private set; } = "None";

        public static readonly Color[] ButtonPalette = new[]
        {
            new Color(34, 211, 238),   // 0: Cyan
            new Color(244, 114, 182),  // 1: Pink
            new Color(163, 230, 53),   // 2: Lime
            new Color(251, 146, 60),   // 3: Orange
            new Color(168, 85, 247),   // 4: Purple
            new Color(52, 211, 153),   // 5: Emerald
            new Color(250, 204, 21),   // 6: Amber
            new Color(248, 113, 113),  // 7: Rose
        };

        public static readonly string[] KeyPickerChoices = new[]
        {
            "E", "R", "F", "Q", "G", "C", "V", "X", "Z", "T",
            "B", "H", "J", "M", "K", "I", "O", "P", "U", "N",
            "Tab", "LeftShift", "LeftControl", "LeftAlt", "Space", "Enter", "Esc", "F1", "F2", "F3",
            "1", "2", "3", "4", "5", "6", "7", "8", "9", "0",
            "F4", "F5", "F6", "LMB", "RMB", "MMB", "WheelUp", "WheelDown", "Jump", "Inventory",
            "Hook", "Mount", "Heal", "Mana", "Buff", "Smart", "Dash", "Settings", "Keyboard", "Radial"
        };

        private static readonly List<string> _cachedModKeybinds = new List<string>(32);
        private static int _cachedKeyStatusCount = -1;

        public static IReadOnlyList<string> GetRegisteredModKeybinds()
        {
            try
            {
                var status = PlayerInput.Triggers?.Current?.KeyStatus;
                if (status == null)
                    return _cachedModKeybinds;

                if (status.Count == _cachedKeyStatusCount && _cachedModKeybinds.Count > 0)
                    return _cachedModKeybinds;

                _cachedKeyStatusCount = status.Count;
                _cachedModKeybinds.Clear();

                foreach (string k in status.Keys)
                {
                    if (string.IsNullOrEmpty(k) || !k.Contains('/'))
                        continue;
                    if (k.StartsWith("UniversalKbmBridge/", StringComparison.OrdinalIgnoreCase))
                        continue;
                    _cachedModKeybinds.Add(k);
                }

                _cachedModKeybinds.Sort(StringComparer.OrdinalIgnoreCase);
            }
            catch
            {
                // Keep UI safe if triggers are initializing
            }

            return _cachedModKeybinds;
        }

        public static string GetModKeybindDisplayName(string fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName))
                return "Mod";

            int slash = fullName.IndexOf('/');
            if (slash <= 0 || slash >= fullName.Length - 1)
                return fullName;

            string mod = fullName.Substring(0, slash);
            string key = fullName.Substring(slash + 1);
            string locKey = $"Mods.{mod}.Keybinds.{key}.DisplayName";
            try
            {
                if (Language.Exists(locKey))
                {
                    string val = Language.GetTextValue(locKey);
                    if (!string.IsNullOrWhiteSpace(val))
                        return val.Trim();
                }
            }
            catch
            {
                // Fallback to raw key name
            }
            return key.Replace('_', ' ');
        }

        public static Color GetAccentColor(int colorIndex)
        {
            int idx = ((colorIndex % ButtonPalette.Length) + ButtonPalette.Length) % ButtonPalette.Length;
            return ButtonPalette[idx];
        }

        public static void Refresh(BridgeConfig cfg = null)
        {
            Detected3DMod = false;
            DetectedModLabel = "None";

            try
            {
                if (ModLoader.HasMod("TerraVoxel"))
                {
                    Detected3DMod = true;
                    DetectedModLabel = "TerraVoxel";
                }
            }
            catch
            {
                // Safe during early load
            }

            BridgeProfileMode mode = cfg != null ? cfg.ProfileMode : BridgeProfileMode.Auto;
            ActiveProfileName = mode switch
            {
                BridgeProfileMode.ThreeDFpsLock => "3D/FPS Lock",
                BridgeProfileMode.TwoDUniversal => "2D/Universal",
                _ => Detected3DMod ? $"Auto ({DetectedModLabel})" : "Auto (Universal)"
            };
        }

        public static bool IsHybridLauncherMode(BridgeConfig cfg)
        {
            return cfg != null
                && !cfg.AutoHideLauncherOverlay
                && !cfg.LockPcHudOnTouch
                && cfg.AutoHideBridgeWhenLauncherVisible;
        }

        public static bool ShouldShowCoreButtons(BridgeConfig cfg, BridgeMode mode, bool editMode)
        {
            if (cfg == null || !cfg.ShowVirtualButtons)
                return false;
            if (editMode)
                return true;
            if (IsHybridLauncherMode(cfg))
                return false;
            if (cfg.ProfileMode == BridgeProfileMode.ThreeDFpsLock)
                return true;
            if (cfg.AutoHideLauncherOverlay && !cfg.AutoHideOnlyInLockMode)
                return true;
            if (cfg.ProfileMode == BridgeProfileMode.TwoDUniversal)
                return !cfg.VirtualButtonsOnlyInLockMode;
            return !cfg.VirtualButtonsOnlyInLockMode || mode == BridgeMode.RelativeLock;
        }

        public static bool ShouldShowCustomButtons(BridgeConfig cfg, BridgeMode mode, bool editMode)
        {
            if (cfg == null || !cfg.ShowVirtualButtons)
                return false;
            if (editMode)
                return true;
            if (IsHybridLauncherMode(cfg))
                return false;
            if (cfg.ShowCustomButtonsOutsideLock)
                return true;
            return ShouldShowCoreButtons(cfg, mode, false);
        }

        public static bool ShouldShowJoystick(BridgeConfig cfg, BridgeMode mode, bool editMode)
        {
            if (cfg == null || !cfg.EnableTouchBridge || !cfg.EnableVirtualJoystick)
                return false;
            if (editMode)
                return true;
            if (IsHybridLauncherMode(cfg))
                return false;
            if (cfg.AutoHideLauncherOverlay && !cfg.AutoHideOnlyInLockMode)
                return true;
            return !cfg.VirtualButtonsOnlyInLockMode || mode == BridgeMode.RelativeLock;
        }

        public static string ShortLabelForBinding(string binding)
        {
            if (string.IsNullOrWhiteSpace(binding))
                return "BTN";

            string trimmed = binding.Trim();
            if (trimmed.Contains('/'))
            {
                string disp = GetModKeybindDisplayName(trimmed);
                if (disp.Contains("Rage", StringComparison.OrdinalIgnoreCase)) return "RAGE";
                if (disp.Contains("Adrenaline", StringComparison.OrdinalIgnoreCase)) return "ADREN";
                if (disp.Contains("Normality", StringComparison.OrdinalIgnoreCase)) return "RELOC";
                if (disp.Contains("Harmony", StringComparison.OrdinalIgnoreCase)) return "ROH";
                if (disp.Contains("Dash", StringComparison.OrdinalIgnoreCase)) return "DASH";
                string compact = disp.Replace(" ", "");
                return compact.Length > 6 ? compact.Substring(0, 6).ToUpperInvariant() : compact.ToUpperInvariant();
            }

            string u = trimmed.ToUpperInvariant();
            return u switch
            {
                "LEFTSHIFT" or "SHIFT" or "LSHIFT" => "SHFT",
                "RIGHTSHIFT" or "RSHIFT" => "RSHF",
                "LEFTCONTROL" or "CTRL" or "LCTRL" or "CONTROL" => "CTRL",
                "RIGHTCONTROL" or "RCTRL" => "RCTR",
                "LEFTALT" or "ALT" or "LALT" => "ALT",
                "RIGHTALT" or "RALT" => "RALT",
                "ESCAPE" or "ESC" => "ESC",
                "SPACE" or "SPACEBAR" => "SPC",
                "WHEELUP" => "WHL+",
                "WHEELDOWN" => "WHL-",
                "INVENTORY" or "INV" => "INV",
                "GRAPPLE" or "HOOK" => "HOOK",
                "QUICKMOUNT" or "MOUNT" => "MNT",
                "QUICKHEAL" or "HEAL" => "HEAL",
                "QUICKMANA" or "MANA" => "MANA",
                "QUICKBUFF" or "BUFF" => "BUFF",
                "SMARTCURSOR" or "SMART" => "SMRT",
                "KEYBOARD" or "SHOWKEYBOARD" or "KB" => "KB",
                "SETTINGS" or "PAUSE" or "MENU" => "SET",
                "RADIAL" or "WHEEL" or "RADIALWHEEL" => "RAD",
                "DASH" => "DASH",
                _ => u.Length > 6 ? u.Substring(0, 6) : u
            };
        }

        public static bool TryParseBinding(string binding, out SpecialBindingKind kind, out Keys key)
        {
            kind = SpecialBindingKind.None;
            key = Keys.None;
            if (string.IsNullOrWhiteSpace(binding))
                return false;

            string trimmed = binding.Trim();
            string upper = trimmed.ToUpperInvariant();

            switch (upper)
            {
                case "LMB":
                case "MOUSELEFT":
                case "LEFTCLICK":
                    kind = SpecialBindingKind.MouseLeft;
                    return true;
                case "RMB":
                case "MOUSERIGHT":
                case "RIGHTCLICK":
                    kind = SpecialBindingKind.MouseRight;
                    return true;
                case "MMB":
                case "MOUSEMIDDLE":
                case "MIDDLECLICK":
                    kind = SpecialBindingKind.MouseMiddle;
                    return true;
                case "WHEELUP":
                case "SCROLLUP":
                    kind = SpecialBindingKind.WheelUp;
                    return true;
                case "WHEELDOWN":
                case "SCROLLDOWN":
                    kind = SpecialBindingKind.WheelDown;
                    return true;
                case "JUMP":
                    kind = SpecialBindingKind.Jump;
                    return true;
                case "INV":
                case "INVENTORY":
                    kind = SpecialBindingKind.Inventory;
                    return true;
                case "HOOK":
                case "GRAPPLE":
                    kind = SpecialBindingKind.Grapple;
                    return true;
                case "MOUNT":
                case "QUICKMOUNT":
                    kind = SpecialBindingKind.QuickMount;
                    return true;
                case "HEAL":
                case "QUICKHEAL":
                    kind = SpecialBindingKind.QuickHeal;
                    return true;
                case "MANA":
                case "QUICKMANA":
                    kind = SpecialBindingKind.QuickMana;
                    return true;
                case "BUFF":
                case "QUICKBUFF":
                    kind = SpecialBindingKind.QuickBuff;
                    return true;
                case "SMART":
                case "SMARTCURSOR":
                    kind = SpecialBindingKind.SmartCursor;
                    return true;
                case "KB":
                case "KEYBOARD":
                case "SHOWKEYBOARD":
                    kind = SpecialBindingKind.ShowKeyboard;
                    return true;
                case "SET":
                case "SETTINGS":
                case "PAUSE":
                case "MENU":
                    kind = SpecialBindingKind.OpenSettings;
                    return true;
                case "RAD":
                case "RADIAL":
                case "WHEEL":
                case "RADIALWHEEL":
                    kind = SpecialBindingKind.RadialWheel;
                    return true;
                case "DASH":
                    kind = SpecialBindingKind.Dash;
                    return true;
            }

            if (trimmed.Contains('/') && trimmed.IndexOf('/') > 0 && trimmed.IndexOf('/') < trimmed.Length - 1)
            {
                kind = SpecialBindingKind.ModKeybind;
                return true;
            }

            if (TryParseKey(trimmed, out key))
            {
                kind = SpecialBindingKind.Key;
                return true;
            }

            return false;
        }

        public static bool TryParseKey(string keyName, out Keys key)
        {
            key = Keys.None;
            if (string.IsNullOrWhiteSpace(keyName))
                return false;

            string trimmed = keyName.Trim();
            string upper = trimmed.ToUpperInvariant();

            switch (upper)
            {
                case "SHIFT":
                case "LSHIFT":
                    key = Keys.LeftShift;
                    return true;
                case "RSHIFT":
                    key = Keys.RightShift;
                    return true;
                case "CTRL":
                case "LCTRL":
                case "CONTROL":
                    key = Keys.LeftControl;
                    return true;
                case "RCTRL":
                    key = Keys.RightControl;
                    return true;
                case "ALT":
                case "LALT":
                    key = Keys.LeftAlt;
                    return true;
                case "RALT":
                    key = Keys.RightAlt;
                    return true;
                case "ESC":
                    key = Keys.Escape;
                    return true;
                case "SPACEBAR":
                    key = Keys.Space;
                    return true;
                case "0": key = Keys.D0; return true;
                case "1": key = Keys.D1; return true;
                case "2": key = Keys.D2; return true;
                case "3": key = Keys.D3; return true;
                case "4": key = Keys.D4; return true;
                case "5": key = Keys.D5; return true;
                case "6": key = Keys.D6; return true;
                case "7": key = Keys.D7; return true;
                case "8": key = Keys.D8; return true;
                case "9": key = Keys.D9; return true;
            }

            return Enum.TryParse(trimmed, true, out key) && key != Keys.None;
        }
    }
}
