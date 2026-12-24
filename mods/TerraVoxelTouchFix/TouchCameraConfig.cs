using System.ComponentModel;
using Terraria.ModLoader.Config;

namespace TerraVoxelTouchFix
{
    public class TouchCameraConfig : ModConfig
    {
        public override ConfigScope Mode => ConfigScope.ClientSide;

        [DefaultValue(true)]
        public bool EnableTouchCameraFix;

        [Range(0.02f, 1.5f)]
        [Increment(0.02f)]
        [DefaultValue(0.18f)]
        public float TouchSensitivity;

        [Range(25, 400)]
        [Increment(5)]
        [DefaultValue(90)]
        public int IgnoreJumpThresholdPixels;

        [Range(5, 100)]
        [Increment(1)]
        [DefaultValue(24)]
        public int MaxTurnPixelsPerFrame;

        [DefaultValue(false)]
        public bool ForceRelativeMode;

        [DefaultValue(false)]
        public bool InvertY;
    }
}
