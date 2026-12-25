using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;
using UniversalKbmBridge.Core;
using UniversalKbmBridge.UI;

namespace UniversalKbmBridge
{
    public class UniversalKbmBridge : Mod
    {
        public static ModKeybind ToggleHudKey { get; private set; }

        public override void Load()
        {
            ToggleHudKey = KeybindLoader.RegisterKeybind(this, "Toggle Live Input HUD", "F8");
            RawInputCollector.Load(Logger);
        }

        public override void Unload()
        {
            RawInputCollector.Unload();
            ToggleHudKey = null;
        }
    }

    public class BridgeTelemetrySystem : ModSystem
    {
        public override void PostUpdateInput()
        {
            if (UniversalKbmBridge.ToggleHudKey?.JustPressed == true)
                LiveInputHud.Visible = !LiveInputHud.Visible;

            RawInputCollector.CaptureFrame();
        }

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            int idx = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
            int insertAt = idx >= 0 ? idx + 1 : layers.Count;

            layers.Insert(insertAt, new LegacyGameInterfaceLayer(
                "UniversalKbmBridge: Live Input HUD",
                LiveInputHud.Draw,
                InterfaceScaleType.UI));
        }

        public override void OnWorldUnload()
        {
            RawInputCollector.Reset();
        }
    }

    public class BridgePlayerProbe : ModPlayer
    {
        public override void SetControls()
        {
            if (Player.whoAmI == Main.myPlayer)
                RawInputCollector.RecordPlayerControls(Player);
        }
    }

    public class HudToggleCommand : ModCommand
    {
        public override CommandType Type => CommandType.Chat;
        public override string Command => "kbmhud";
        public override string Usage => "/kbmhud [on|off|clear]";
        public override string Description => "Toggle or clear the Universal KB/M Bridge live input HUD.";

        public override void Action(CommandCaller caller, string input, string[] args)
        {
            string arg = args.Length > 0 ? args[0].Trim().ToLowerInvariant() : "toggle";

            if (arg == "clear")
            {
                RawInputCollector.ClearEventLog();
                Main.NewText("Universal KB/M Bridge: Event log cleared.", new Color(56, 189, 248));
                return;
            }

            if (arg == "on")
                LiveInputHud.Visible = true;
            else if (arg == "off")
                LiveInputHud.Visible = false;
            else
                LiveInputHud.Visible = !LiveInputHud.Visible;

            Main.NewText($"Universal KB/M Bridge HUD: {(LiveInputHud.Visible ? "ON" : "OFF")}", new Color(56, 189, 248));
        }
    }
}
