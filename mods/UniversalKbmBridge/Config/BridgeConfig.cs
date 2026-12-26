using System.ComponentModel;
using Terraria.ModLoader.Config;
using UniversalKbmBridge.Core;
using UniversalKbmBridge.UI;

namespace UniversalKbmBridge.Config
{
    public enum GamepadPreset
    {
        Standard,
        BumperAttack,
        Southpaw
    }

    public enum BridgeProfileMode
    {
        Auto,
        ThreeDFpsLock,
        TwoDUniversal
    }

    public class BridgeConfig : ModConfig
    {
        public override ConfigScope Mode => ConfigScope.ClientSide;

        // --- Core Bridge & Standalone Auto-Hide ---
        [DefaultValue(true)]
        public bool EnableBridge;

        [DefaultValue(true)]
        public bool AutoHideLauncherOverlay;

        [DefaultValue(false)]
        public bool AutoHideOnlyInLockMode;

        [DefaultValue(true)]
        public bool ForceKbmInputMode;

        [DefaultValue(BridgeProfileMode.Auto)]
        public BridgeProfileMode ProfileMode;

        [DefaultValue(true)]
        public bool EnableTouchBridge;

        [DefaultValue(true)]
        public bool EnableGamepadBridge;

        [DefaultValue(true)]
        public bool BlockRawTouchButtonsInLockMode;

        [DefaultValue(true)]
        public bool EnableGamepadVirtualCursor;

        [DefaultValue(false)]
        public bool ToggleCrouch;

        // --- Built-In Left WASD Touch Joystick & INV Button ---
        [DefaultValue(true)]
        public bool EnableVirtualJoystick;

        [DefaultValue(true)]
        public bool FloatingJoystick;

        [Range(0.06f, 0.42f)]
        [Increment(0.01f)]
        [DefaultValue(0.175f)]
        public float JoystickX;

        [Range(0.45f, 0.92f)]
        [Increment(0.01f)]
        [DefaultValue(0.765f)]
        public float JoystickY;

        [Range(0.08f, 0.22f)]
        [Increment(0.005f)]
        [DefaultValue(0.130f)]
        public float JoystickRadiusScale;

        [Range(0.08f, 0.45f)]
        [Increment(0.02f)]
        [DefaultValue(0.18f)]
        public float JoystickDeadzone;

        [DefaultValue(true)]
        public bool EnableInventoryButton;

        [Range(0.03f, 0.96f)]
        [Increment(0.01f)]
        [DefaultValue(0.085f)]
        public float InventoryX;

        [Range(0.08f, 0.94f)]
        [Increment(0.01f)]
        [DefaultValue(0.545f)]
        public float InventoryY;

        // --- Touch Look & Deadzones ---
        [Range(0.05f, 2.0f)]
        [Increment(0.05f)]
        [DefaultValue(0.45f)]
        public float TouchLookSensitivity;

        [Range(0.20f, 1.50f)]
        [Increment(0.05f)]
        [DefaultValue(0.65f)]
        public float VerticalSensitivityMultiplier;

        [DefaultValue(false)]
        public bool InvertY;

        [Range(20, 260)]
        [Increment(5)]
        [DefaultValue(85)]
        public int IgnoreJumpThresholdPixels;

        [Range(6, 60)]
        [Increment(1)]
        [DefaultValue(20)]
        public int MaxTurnPixelsPerFrame;

        [Range(0.0f, 0.55f)]
        [Increment(0.02f)]
        [DefaultValue(0.38f)]
        public float LeftDeadZoneRatio;

        [Range(60, 500)]
        [Increment(20)]
        [DefaultValue(260)]
        public int TouchButtonHoldMs;

        // --- Physical Controller ---
        [DefaultValue(GamepadPreset.Standard)]
        public GamepadPreset ControllerPreset;

        [Range(2.0f, 30.0f)]
        [Increment(0.5f)]
        [DefaultValue(11.0f)]
        public float GamepadLookSensitivity;

        [Range(1.0f, 3.0f)]
        [Increment(0.1f)]
        [DefaultValue(1.6f)]
        public float GamepadResponseCurve;

        [Range(300f, 2200f)]
        [Increment(50f)]
        [DefaultValue(950f)]
        public float GamepadCursorSpeed;

        [Range(0.05f, 0.45f)]
        [Increment(0.01f)]
        [DefaultValue(0.16f)]
        public float GamepadDeadzone;

        // --- Core Virtual Touch Buttons ---
        [DefaultValue(true)]
        public bool ShowVirtualButtons;

        [DefaultValue(false)]
        public bool VirtualButtonsOnlyInLockMode;

        [DefaultValue(true)]
        public bool ShowExtraButtonsOutsideLock;

        [Range(0.0f, 1.0f)]
        [Increment(0.05f)]
        [DefaultValue(0.70f)]
        public float VirtualButtonOpacity;

        [Range(0.040f, 0.12f)]
        [Increment(0.005f)]
        [DefaultValue(0.068f)]
        public float ButtonRadiusScale;

        [Range(0.05f, 0.96f)]
        [Increment(0.01f)]
        [DefaultValue(0.905f)]
        public float LeftClickX;

        [Range(0.08f, 0.94f)]
        [Increment(0.01f)]
        [DefaultValue(0.775f)]
        public float LeftClickY;

        [Range(0.05f, 0.96f)]
        [Increment(0.01f)]
        [DefaultValue(0.795f)]
        public float RightClickX;

        [Range(0.08f, 0.94f)]
        [Increment(0.01f)]
        [DefaultValue(0.895f)]
        public float RightClickY;

        [Range(0.05f, 0.96f)]
        [Increment(0.01f)]
        [DefaultValue(0.935f)]
        public float JumpX;

        [Range(0.08f, 0.94f)]
        [Increment(0.01f)]
        [DefaultValue(0.565f)]
        public float JumpY;

        [DefaultValue(true)]
        public bool EnableCrouchButton;

        [Range(0.05f, 0.96f)]
        [Increment(0.01f)]
        [DefaultValue(0.685f)]
        public float CrouchX;

        [Range(0.08f, 0.94f)]
        [Increment(0.01f)]
        [DefaultValue(0.915f)]
        public float CrouchY;

        // --- Custom Extra Touch Buttons (Slots 1..4) ---
        [DefaultValue(true)]
        public bool Extra1Enabled;

        [DefaultValue("E")]
        public string Extra1Label;

        [DefaultValue("E")]
        public string Extra1Key;

        [DefaultValue(false)]
        public bool Extra1Toggle;

        [Range(0.05f, 0.96f)]
        [Increment(0.01f)]
        [DefaultValue(0.795f)]
        public float Extra1X;

        [Range(0.08f, 0.94f)]
        [Increment(0.01f)]
        [DefaultValue(0.720f)]
        public float Extra1Y;

        [DefaultValue(true)]
        public bool Extra2Enabled;

        [DefaultValue("SHFT")]
        public string Extra2Label;

        [DefaultValue("LeftShift")]
        public string Extra2Key;

        [DefaultValue(true)]
        public bool Extra2Toggle;

        [Range(0.05f, 0.96f)]
        [Increment(0.01f)]
        [DefaultValue(0.685f)]
        public float Extra2X;

        [Range(0.08f, 0.94f)]
        [Increment(0.01f)]
        [DefaultValue(0.755f)]
        public float Extra2Y;

        [DefaultValue(false)]
        public bool Extra3Enabled;

        [DefaultValue("R")]
        public string Extra3Label;

        [DefaultValue("R")]
        public string Extra3Key;

        [DefaultValue(false)]
        public bool Extra3Toggle;

        [Range(0.05f, 0.96f)]
        [Increment(0.01f)]
        [DefaultValue(0.585f)]
        public float Extra3X;

        [Range(0.08f, 0.94f)]
        [Increment(0.01f)]
        [DefaultValue(0.915f)]
        public float Extra3Y;

        [DefaultValue(false)]
        public bool Extra4Enabled;

        [DefaultValue("F")]
        public string Extra4Label;

        [DefaultValue("F")]
        public string Extra4Key;

        [DefaultValue(false)]
        public bool Extra4Toggle;

        [Range(0.05f, 0.96f)]
        [Increment(0.01f)]
        [DefaultValue(0.585f)]
        public float Extra4X;

        [Range(0.08f, 0.94f)]
        [Increment(0.01f)]
        [DefaultValue(0.755f)]
        public float Extra4Y;

        // --- On-Screen Quick Dock ---
        [DefaultValue(true)]
        public bool ShowQuickDock;

        [Range(0.10f, 0.90f)]
        [Increment(0.02f)]
        [DefaultValue(0.50f)]
        public float QuickDockX;

        [Range(0.01f, 0.25f)]
        [Increment(0.01f)]
        [DefaultValue(0.025f)]
        public float QuickDockY;

        // --- Live Input HUD ---
        [DefaultValue(false)]
        public bool ShowLiveHud;

        [DefaultValue(true)]
        public bool ShowEventLog;

        [DefaultValue(true)]
        public bool ObserveMouseLockCalls;

        [Range(0.55f, 1.35f)]
        [Increment(0.05f)]
        [DefaultValue(0.72f)]
        public float HudScale;

        [Range(0.25f, 0.95f)]
        [Increment(0.05f)]
        [DefaultValue(0.78f)]
        public float HudOpacity;

        [Range(0.01f, 0.65f)]
        [Increment(0.02f)]
        [DefaultValue(0.20f)]
        public float HudPositionX;

        [Range(0.01f, 0.65f)]
        [Increment(0.02f)]
        [DefaultValue(0.02f)]
        public float HudPositionY;

        public override void OnChanged()
        {
            LiveInputHud.Visible = ShowLiveHud;
            ProfileManager.Refresh(this);
        }
    }
}
