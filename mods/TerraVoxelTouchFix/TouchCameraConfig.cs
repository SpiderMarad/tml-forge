using System.ComponentModel;
using Terraria.ModLoader.Config;

namespace TerraVoxelTouchFix
{
    public class TouchCameraConfig : ModConfig
    {
        public override ConfigScope Mode => ConfigScope.ClientSide;

        [DefaultValue(true)]
        public bool EnableTouchCameraFix;

        [Range(0.02f, 1.0f)]
        [Increment(0.02f)]
        [DefaultValue(0.12f)]
        public float TouchSensitivity;

        [Range(15, 300)]
        [Increment(5)]
        [DefaultValue(50)]
        public int IgnoreJumpThresholdPixels;

        [Range(3, 60)]
        [Increment(1)]
        [DefaultValue(12)]
        public int MaxTurnPixelsPerFrame;

        [Range(0, 30)]
        [Increment(1)]
        [DefaultValue(6)]
        public int TransitionGraceTicks;

        [DefaultValue(true)]
        public bool RightSideDragOnly;

        [DefaultValue(true)]
        public bool Lock2DCursorToCenter;

        [DefaultValue(true)]
        public bool EnableRightStickLook;

        [Range(1.0f, 25.0f)]
        [Increment(0.5f)]
        [DefaultValue(8.0f)]
        public float RightStickSensitivity;

        [DefaultValue(false)]
        public bool ForceRelativeMode;

        [DefaultValue(false)]
        public bool InvertY;
    }
}
