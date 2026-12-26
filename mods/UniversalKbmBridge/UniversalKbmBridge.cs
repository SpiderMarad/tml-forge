using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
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
            LauncherOverlaySuppressor.Load(Logger);
        }

        public override void PostSetupContent()
        {
            ProfileManager.Refresh(ModContent.GetInstance<BridgeConfig>());
        }

        public override void Unload()
        {
            LauncherOverlaySuppressor.Unload();
            VirtualTouchOverlay.Unload();
            InputRouter.Reset();
            RawInputCollector.Unload();
            VirtualKbmEmitter.Unload();
            ToggleHudKey = null;
            ToggleEditKey = null;
        }
    }

    public class BridgeRuntimeSystem : ModSystem
    {
        public override void OnWorldLoad()
        {
            ProfileManager.Refresh(ModContent.GetInstance<BridgeConfig>());
        }

        public override void PostUpdateInput()
        {
            if (UniversalKbmBridge.ToggleHudKey?.JustPressed == true)
                LiveInputHud.Visible = !LiveInputHud.Visible;

            if (UniversalKbmBridge.ToggleEditKey?.JustPressed == true)
                InputRouter.LayoutEditMode = !InputRouter.LayoutEditMode;

            // Always run full 1-way pipeline on every game update tick
            VirtualKbmEmitter.PumpPipeline(force: true);
        }

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            // Suppress launcher mobile touch layers when AutoHideLauncherOverlay is active
            LauncherOverlaySuppressor.SuppressInterfaceLayers(layers);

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
        public override string Usage => "/kbm [on|off|edit|reset|unlock|hud|dock|hide|probe|clear|key <1-4> <Key|off>|profile <auto|3d|2d>]";
        public override string Description => "Control Universal KB/M Bridge v0.4.0 (joystick, launcher auto-hide, extra keys, profiles, HUD).";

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
                    VirtualKbmEmitter.ForceUnlock();
                    Main.NewText("Universal KB/M Bridge: DISABLED", new Color(248, 113, 113));
                    break;

                case "edit":
                    InputRouter.LayoutEditMode = !InputRouter.LayoutEditMode;
                    if (!InputRouter.LayoutEditMode && cfg != null)
                        InputRouter.SaveConfigNow(cfg);
                    Main.NewText($"Universal KB/M Bridge Layout Edit: {(InputRouter.LayoutEditMode ? "ON (drag stick & buttons)" : "OFF (saved)")}", new Color(250, 204, 21));
                    break;

                case "reset":
                    InputRouter.ResetButtonPositions(cfg);
                    Main.NewText("Universal KB/M Bridge: Joystick & touch buttons reset to defaults.", new Color(56, 189, 248));
                    break;

                case "unlock":
                    VirtualKbmEmitter.ForceUnlock();
                    Main.NewText("Universal KB/M Bridge: Cursor lock released.", new Color(251, 146, 60));
                    break;

                case "hud":
                    LiveInputHud.Visible = !LiveInputHud.Visible;
                    Main.NewText($"Universal KB/M Bridge HUD: {(LiveInputHud.Visible ? "ON" : "OFF")}", new Color(56, 189, 248));
                    break;

                case "dock":
                    if (cfg != null)
                    {
                        cfg.ShowQuickDock = !cfg.ShowQuickDock;
                        InputRouter.SaveConfigNow(cfg);
                        Main.NewText($"Universal KB/M Bridge Quick Dock: {(cfg.ShowQuickDock ? "ON" : "OFF")}", new Color(56, 189, 248));
                    }
                    break;

                case "hide":
                    if (cfg != null)
                    {
                        if (args.Length >= 2 && args[1].Equals("on", System.StringComparison.OrdinalIgnoreCase))
                            cfg.AutoHideLauncherOverlay = true;
                        else if (args.Length >= 2 && args[1].Equals("off", System.StringComparison.OrdinalIgnoreCase))
                            cfg.AutoHideLauncherOverlay = false;
                        else
                            cfg.AutoHideLauncherOverlay = !cfg.AutoHideLauncherOverlay;

                        InputRouter.SaveConfigNow(cfg);
                        Main.NewText($"Launcher Touch Auto-Hide: {(cfg.AutoHideLauncherOverlay ? "ON" : "OFF")}", new Color(110, 231, 183));
                    }
                    break;

                case "probe":
                case "layers":
                    LauncherOverlaySuppressor.PrintProbeReport();
                    break;

                case "clear":
                    RawInputCollector.ClearEventLog();
                    Main.NewText("Universal KB/M Bridge: Event log cleared.", new Color(56, 189, 248));
                    break;

                case "profile":
                    HandleProfileCommand(cfg, args);
                    break;

                case "key":
                    HandleExtraKeyCommand(cfg, args);
                    break;

                default:
                    Main.NewText($"Universal KB/M Bridge v0.4.0 | Mode={VirtualKbmEmitter.State.Mode} | Hide={LauncherOverlaySuppressor.StatusSummary} | Profile={ProfileManager.ActiveProfileName}", new Color(56, 189, 248));
                    Main.NewText("Commands: /kbm [edit|hud|dock|hide|probe|unlock|reset|key <1-4> <Key|off>|profile <auto|3d|2d>]", new Color(148, 163, 184));
                    break;
            }
        }

        private static void HandleProfileCommand(BridgeConfig cfg, string[] args)
        {
            if (cfg == null || args.Length < 2)
            {
                Main.NewText($"Active Profile: {ProfileManager.ActiveProfileName} — Use /kbm profile [auto|3d|2d]", new Color(56, 189, 248));
                return;
            }

            string p = args[1].Trim().ToLowerInvariant();
            cfg.ProfileMode = p switch
            {
                "3d" or "fps" => BridgeProfileMode.ThreeDFpsLock,
                "2d" or "universal" => BridgeProfileMode.TwoDUniversal,
                _ => BridgeProfileMode.Auto
            };
            ProfileManager.Refresh(cfg);
            InputRouter.SaveConfigNow(cfg);
            Main.NewText($"Universal KB/M Bridge Profile -> {ProfileManager.ActiveProfileName}", new Color(110, 231, 183));
        }

        private static void HandleExtraKeyCommand(BridgeConfig cfg, string[] args)
        {
            if (cfg == null || args.Length < 3 || !int.TryParse(args[1], out int slot) || slot < 1 || slot > 4)
            {
                Main.NewText("Usage: /kbm key <1-4> <KeyName|off> [toggle|hold] (e.g. /kbm key 3 R)", new Color(250, 204, 21));
                return;
            }

            string keyArg = args[2].Trim();
            bool disable = keyArg.Equals("off", System.StringComparison.OrdinalIgnoreCase);

            if (!disable && !ProfileManager.TryParseKey(keyArg, out Keys parsed))
            {
                Main.NewText($"Unknown key '{keyArg}'. Try: E, R, F, Q, G, Tab, Shift, Ctrl, Alt, 1-9, F1-F12.", new Color(248, 113, 113));
                return;
            }

            bool? toggleOpt = null;
            if (args.Length >= 4)
            {
                string modeArg = args[3].Trim().ToLowerInvariant();
                if (modeArg == "toggle") toggleOpt = true;
                else if (modeArg == "hold") toggleOpt = false;
            }

            string label = keyArg.Length > 4 ? keyArg.Substring(0, 4).ToUpperInvariant() : keyArg.ToUpperInvariant();
            switch (slot)
            {
                case 1:
                    cfg.Extra1Enabled = !disable;
                    if (!disable) { cfg.Extra1Key = keyArg; cfg.Extra1Label = label; }
                    if (toggleOpt.HasValue) cfg.Extra1Toggle = toggleOpt.Value;
                    break;
                case 2:
                    cfg.Extra2Enabled = !disable;
                    if (!disable) { cfg.Extra2Key = keyArg; cfg.Extra2Label = label; }
                    if (toggleOpt.HasValue) cfg.Extra2Toggle = toggleOpt.Value;
                    break;
                case 3:
                    cfg.Extra3Enabled = !disable;
                    if (!disable) { cfg.Extra3Key = keyArg; cfg.Extra3Label = label; }
                    if (toggleOpt.HasValue) cfg.Extra3Toggle = toggleOpt.Value;
                    break;
                case 4:
                    cfg.Extra4Enabled = !disable;
                    if (!disable) { cfg.Extra4Key = keyArg; cfg.Extra4Label = label; }
                    if (toggleOpt.HasValue) cfg.Extra4Toggle = toggleOpt.Value;
                    break;
            }

            InputRouter.SaveConfigNow(cfg);
            Main.NewText(disable
                ? $"Universal KB/M Bridge: Extra button #{slot} disabled."
                : $"Universal KB/M Bridge: Extra button #{slot} bound to '{keyArg}' ({(toggleOpt == true ? "toggle" : "hold/current")}).",
                new Color(110, 231, 183));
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
