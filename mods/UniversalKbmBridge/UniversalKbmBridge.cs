using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;
using UniversalKbmBridge.Config;
using UniversalKbmBridge.Core;
using UniversalKbmBridge.UI;

namespace UniversalKbmBridge
{
    public class UniversalKbmBridge : Mod
    {
        public static ModKeybind ToggleHudKey { get; private set; }
        public static ModKeybind ToggleEditKey { get; private set; }

        public override void Load()
        {
            ToggleHudKey = KeybindLoader.RegisterKeybind(this, "Toggle Live Input HUD", "F8");
            ToggleEditKey = KeybindLoader.RegisterKeybind(this, "Toggle Touch Layout Edit Mode", "F9");
            VirtualKbmEmitter.Load(Logger);
            RawInputCollector.Load(Logger);
        }

        public override void Unload()
        {
            InputRouter.Reset();
            RawInputCollector.Unload();
            VirtualKbmEmitter.Unload();
            ToggleHudKey = null;
            ToggleEditKey = null;
        }
    }

    public class BridgeRuntimeSystem : ModSystem
    {
        public override void PostUpdateInput()
        {
            if (UniversalKbmBridge.ToggleHudKey?.JustPressed == true)
                LiveInputHud.Visible = !LiveInputHud.Visible;

            if (UniversalKbmBridge.ToggleEditKey?.JustPressed == true)
                InputRouter.LayoutEditMode = !InputRouter.LayoutEditMode;

            // Strict one-way pipeline:
            // 1. Capture unhooked raw hardware inputs
            RawInputSnapshot snapshot = RawInputCollector.CaptureFrame();

            // 2. Route TouchPanel + GamePad into clean virtual KB/M state
            var cfg = ModContent.GetInstance<BridgeConfig>();
            VirtualKbmState virtualState = InputRouter.Route(snapshot);

            // 3. Publish virtual KB/M state to Mouse/Keyboard hooks & Terraria triggers
            VirtualKbmEmitter.UpdateState(virtualState, cfg);
            VirtualKbmEmitter.ApplyTerrariaTriggers();
        }

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            int idx = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
            int insertAt = idx >= 0 ? idx + 1 : layers.Count;

            layers.Insert(insertAt, new LegacyGameInterfaceLayer(
                "UniversalKbmBridge: Virtual Touch Overlay",
                VirtualTouchOverlay.Draw,
                InterfaceScaleType.None));

            layers.Insert(insertAt + 1, new LegacyGameInterfaceLayer(
                "UniversalKbmBridge: Live Input HUD",
                LiveInputHud.Draw,
                InterfaceScaleType.UI));
        }

        public override void OnWorldUnload()
        {
            InputRouter.Reset();
            RawInputCollector.Reset();
            VirtualKbmEmitter.Reset();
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

    public class KbmBridgeCommand : ModCommand
    {
        public override CommandType Type => CommandType.Chat;
        public override string Command => "kbm";
        public override string Usage => "/kbm [on|off|edit|reset|hud|clear]";
        public override string Description => "Control Universal KB/M Bridge (toggle bridge, edit touch buttons, toggle HUD).";

        public override void Action(CommandCaller caller, string input, string[] args)
        {
            var cfg = ModContent.GetInstance<BridgeConfig>();
            string arg = args.Length > 0 ? args[0].Trim().ToLowerInvariant() : "status";

            switch (arg)
            {
                case "on":
                    if (cfg != null) cfg.EnableBridge = true;
                    Main.NewText("Universal KB/M Bridge: ENABLED", new Color(110, 231, 183));
                    break;

                case "off":
                    if (cfg != null) cfg.EnableBridge = false;
                    InputRouter.LayoutEditMode = false;
                    Main.NewText("Universal KB/M Bridge: DISABLED", new Color(248, 113, 113));
                    break;

                case "edit":
                    InputRouter.LayoutEditMode = !InputRouter.LayoutEditMode;
                    Main.NewText($"Universal KB/M Bridge Layout Edit: {(InputRouter.LayoutEditMode ? "ON (drag LMB/RMB/JMP/CTRL)" : "OFF (saved)")}", new Color(250, 204, 21));
                    break;

                case "reset":
                    InputRouter.ResetButtonPositions(cfg);
                    Main.NewText("Universal KB/M Bridge: Virtual touch buttons reset to defaults.", new Color(56, 189, 248));
                    break;

                case "hud":
                    LiveInputHud.Visible = !LiveInputHud.Visible;
                    Main.NewText($"Universal KB/M Bridge HUD: {(LiveInputHud.Visible ? "ON" : "OFF")}", new Color(56, 189, 248));
                    break;

                case "clear":
                    RawInputCollector.ClearEventLog();
                    Main.NewText("Universal KB/M Bridge: Event log cleared.", new Color(56, 189, 248));
                    break;

                default:
                    Main.NewText($"Universal KB/M Bridge v0.2 | Mode={VirtualKbmEmitter.State.Mode} | Edit={InputRouter.LayoutEditMode} | Use: /kbm [on|off|edit|reset|hud|clear]", new Color(56, 189, 248));
                    break;
            }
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
