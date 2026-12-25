using System.ComponentModel;
using Terraria.ModLoader.Config;

namespace TerraVoxelTouchFix
{
    public class TouchCameraConfig : ModConfig
    {
        public override ConfigScope Mode => ConfigScope.ClientSide;

        [DefaultValue(true)]
        public bool EnableTouchCameraFix;

        [DefaultValue(true)]
        public bool BlockScreenTouchAttack;

        [DefaultValue(false)]
        public bool OnlyBlockAttackWhileDragging;

        [Range(50, 600)]
        [Increment(20)]
        [DefaultValue(220)]
        public int DragAttackSuppressMs;

        [DefaultValue(true)]
        public bool BridgeJumpButton;

        [Range(0.05f, 2.0f)]
        [Increment(0.05f)]
        [DefaultValue(0.30f)]
        public float TouchSensitivity;

        [Range(0.2f, 1.5f)]
        [Increment(0.05f)]
        [DefaultValue(0.55f)]
        public float VerticalSensitivityMultiplier;

        [Range(15, 250)]
        [Increment(5)]
        [DefaultValue(55)]
        public int IgnoreJumpThresholdPixels;

        [Range(4, 60)]
        [Increment(1)]
        [DefaultValue(12)]
        public int MaxTurnPixelsPerFrame;

        [Range(40, 400)]
        [Increment(10)]
        [DefaultValue(110)]
        public int TouchResetIdleMs;

        [Range(0.0f, 0.6f)]
        [Increment(0.05f)]
        [DefaultValue(0.42f)]
        public float LeftDeadZoneRatio;

        [DefaultValue(true)]
        public bool EnableRightStickLook;

        [Range(1.0f, 30.0f)]
        [Increment(0.5f)]
        [DefaultValue(9.0f)]
        public float RightStickSensitivity;

        [DefaultValue(false)]
        public bool InvertY;
    }
}
