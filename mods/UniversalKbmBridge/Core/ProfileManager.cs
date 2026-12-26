using System;
using Microsoft.Xna.Framework.Input;
using Terraria.ModLoader;
using UniversalKbmBridge.Config;

namespace UniversalKbmBridge.Core
{
    public static class ProfileManager
    {
        public static string ActiveProfileName { get; private set; } = "Auto (Universal)";
        public static bool Detected3DMod { get; private set; }
        public static string DetectedModLabel { get; private set; } = "None";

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

        public static bool ShouldShowCoreButtons(BridgeConfig cfg, BridgeMode mode, bool editMode)
        {
            if (cfg == null || !cfg.ShowVirtualButtons)
                return false;
            if (editMode)
                return true;
            if (cfg.ProfileMode == BridgeProfileMode.ThreeDFpsLock)
                return true;
            if (cfg.AutoHideLauncherOverlay && !cfg.AutoHideOnlyInLockMode)
                return true;
            if (cfg.ProfileMode == BridgeProfileMode.TwoDUniversal)
                return !cfg.VirtualButtonsOnlyInLockMode;
            return !cfg.VirtualButtonsOnlyInLockMode || mode == BridgeMode.RelativeLock;
        }

        public static bool ShouldShowExtraButtons(BridgeConfig cfg, BridgeMode mode, bool editMode)
        {
            if (cfg == null || !cfg.ShowVirtualButtons)
                return false;
            if (editMode)
                return true;
            if (cfg.ShowExtraButtonsOutsideLock)
                return true;
            return ShouldShowCoreButtons(cfg, mode, false);
        }

        public static bool ShouldShowJoystick(BridgeConfig cfg, BridgeMode mode, bool editMode)
        {
            if (cfg == null || !cfg.EnableTouchBridge || !cfg.EnableVirtualJoystick)
                return false;
            if (editMode)
                return true;
            if (cfg.AutoHideLauncherOverlay && !cfg.AutoHideOnlyInLockMode)
                return true;
            return !cfg.VirtualButtonsOnlyInLockMode || mode == BridgeMode.RelativeLock;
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
