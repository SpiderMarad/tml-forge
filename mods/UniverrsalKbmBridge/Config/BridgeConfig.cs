using System.ComponentModel;
using Terraria.ModLoader.Config;
using UniversalKbmBridge.UI;

namespace UniversalKbmBridge.Config
{
    public class BridgeConfig : ModConfig
    {
        public override ConfigScope Mode => ConfigScope.ClientSide;

        [DefaultValue(true)]
        public bool ShowLiveHud;

        [DefaultValue(true)]
        public bool ShowEventLog;

        [DefaultValue(true)]
        public bool ObserveMouseLockCalls;

        [Range(0.55f, 1.35f)]
        [Increment(0.05f)]
        [DefaultValue(0.75f)]
        public float HudScale;

        [Range(0.25f, 0.95f)]
        [Increment(0.05f)]
        [DefaultValue(0.78f)]
        public float HudOpacity;

        [Range(0.01f, 0.65f)]
        [Increment(0.02f)]
        [DefaultValue(0.22f)]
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
