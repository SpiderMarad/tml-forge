using System.ComponentModel;
using Terraria.ModLoader.Config;
using UniversalKbmBridge.UI;

namespace UniversalKbmBridge.Config
{
    public class BridgeConfig : ModConfig
    {
        public override ConfigScope Mode => ConfigScope.ClientSide;

        [DefaultValue(true)]
        public bool EnableBridge;

        [DefaultValue(true)]
        public bool EnableTouchBridge;

        [DefaultValue(true)]
        public bool EnableGamepadBridge;

        [DefaultValue(true)]
        public bool BlockRawTouchButtonsInLockMode;

        [DefaultValue(true)]
        public bool EnableGamepadVirtualCursor;

        [DefaultValue(false)]
        public bool MirrorTouchLeftZoneToWASD;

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

        [Range(2.0f, 30.0f)]
        [Increment(0.5f)]
        [DefaultValue(11.0f)]
        public float GamepadLookSensitivity;

        [Range(300f, 2200f)]
        [Increment(50f)]
        [DefaultValue(950f)]
        public float GamepadCursorSpeed;

        [Range(0.05f, 0.45f)]
        [Increment(0.01f)]
        [DefaultValue(0.16f)]
        public float GamepadDeadzone;

        [DefaultValue(true)]
        public bool ShowVirtualButtons;

        [DefaultValue(true)]
        public bool VirtualButtonsOnlyInLockMode;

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

        [DefaultValue(true)]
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
        }
    }
}
