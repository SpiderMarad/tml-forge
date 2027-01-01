using System;
using System.Collections.Generic;
using System.Globalization;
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
            VirtualTouchOverlay.Load();
        }

        public override void PostSetupContent()
        {
            var cfg = ModContent.GetInstance<BridgeConfig>();
            cfg?.EnsureCustomButtonsSeeded();
            ProfileManager.Refresh(cfg);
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
            var cfg = ModContent.GetInstance<BridgeConfig>();
            cfg?.EnsureCustomButtonsSeeded();
            ProfileManager.Refresh(cfg);
        }

        public override void PostUpdateInput()
        {
            var cfg = ModContent.GetInstance<BridgeConfig>();
            if (UniversalKbmBridge.ToggleHudKey?.JustPressed == true)
                LiveInputHud.Visible = !LiveInputHud.Visible;

            if (UniversalKbmBridge.ToggleEditKey?.JustPressed == true)
                InputRouter.SetEditMode(!InputRouter.LayoutEditMode, cfg);

            // Poll Android/native keyboard characters when Edit Studio Rename modal is open
            InputRouter.PollRenameNativeKeyboard(cfg);

            // Always run full 1-way pipeline on every game update tick
            VirtualKbmEmitter.PumpPipeline(force: true);
        }

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            LauncherOverlaySuppressor.SuppressInterfaceLayers(layers);

            int cursorIdx = layers.FindIndex(l => l.Name == "Vanilla: Cursor");
            int insertAt = cursorIdx >= 0 ? cursorIdx : layers.Count;

            layers.Insert(insertAt, new LegacyGameInterfaceLayer(
                "UniversalKbmBridge: Virtual Touch Overlay",
                VirtualTouchOverlay.Draw,
                InterfaceScaleType.None));

            layers.Insert(insertAt + 1, new LegacyGameInterfaceLayer(
                "UniversalKbmBridge: Live Input HUD",
                LiveInputHud.Draw,
                InterfaceScaleType.UI));
        }

        public override void PostDrawFullscreenMap(ref string mouseText)
        {
            VirtualTouchOverlay.DrawFullscreenMapCloseButton(markDrawnForCursorPass: true);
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
        public override string Usage => "/kbm [edit|add|rename|resize|bind|del|list|hud|hide|probe|reset]";
        public override string Description => "Control Universal KB/M Bridge v0.8.5 (add/rename/resize/bind custom touch buttons, edit studio, auto-hide).";

        public override void Action(CommandCaller caller, string input, string[] args)
        {
            var cfg = ModContent.GetInstance<BridgeConfig>();
            cfg?.EnsureCustomButtonsSeeded();
            string arg = args.Length > 0 ? args[0].Trim().ToLowerInvariant() : "status";

            switch (arg)
            {
                case "on":
                    if (cfg != null) cfg.EnableBridge = true;
                    Main.NewText("Universal KB/M Bridge: ENABLED", new Color(110, 231, 183));
                    break;

                case "off":
                    if (cfg != null) cfg.EnableBridge = false;
                    InputRouter.SetEditMode(false, cfg);
                    VirtualKbmEmitter.ForceUnlock();
                    Main.NewText("Universal KB/M Bridge: DISABLED", new Color(248, 113, 113));
                    break;

                case "edit":
                    InputRouter.SetEditMode(!InputRouter.LayoutEditMode, cfg);
                    Main.NewText($"Universal KB/M Bridge Studio: {(InputRouter.LayoutEditMode ? "ON (camera frozen — tap buttons to drag/resize/rename/bind)" : "OFF (saved)")}", new Color(250, 204, 21));
                    break;

                case "add":
                    HandleAddCommand(cfg, args);
                    break;

                case "rename":
                    HandleRenameCommand(cfg, args);
                    break;

                case "resize":
                case "size":
                    HandleResizeCommand(cfg, args);
                    break;

                case "bind":
                case "key":
                    HandleBindCommand(cfg, args);
                    break;

                case "del":
                case "remove":
                    HandleDeleteCommand(cfg, args);
                    break;

                case "list":
                    HandleListCommand(cfg);
                    break;

                case "reset":
                    InputRouter.ResetButtonPositions(cfg);
                    Main.NewText("Universal KB/M Bridge: Joystick, core buttons, and custom buttons reset to defaults.", new Color(56, 189, 248));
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
                        bool nextHide;
                        if (args.Length >= 2 && args[1].Equals("on", StringComparison.OrdinalIgnoreCase))
                            nextHide = true;
                        else if (args.Length >= 2 && args[1].Equals("off", StringComparison.OrdinalIgnoreCase))
                            nextHide = false;
                        else
                            nextHide = !(cfg.AutoHideLauncherOverlay || cfg.LockPcHudOnTouch);

                        cfg.UserDisabledAutoHide = !nextHide;
                        cfg.AutoHideLauncherOverlay = nextHide;
                        cfg.LockPcHudOnTouch = nextHide;
                        if (nextHide)
                            cfg.AutoHideOnlyInLockMode = false;
                        InputRouter.SaveConfigNow(cfg);
                        Main.NewText($"PC HUD Lock & Launcher Auto-Hide: {(nextHide ? "ON" : "OFF")}", new Color(110, 231, 183));
                    }
                    break;

                case "hudlock":
                    if (cfg != null)
                    {
                        if (args.Length >= 2 && args[1].Equals("on", StringComparison.OrdinalIgnoreCase))
                            cfg.LockPcHudOnTouch = true;
                        else if (args.Length >= 2 && args[1].Equals("off", StringComparison.OrdinalIgnoreCase))
                            cfg.LockPcHudOnTouch = false;
                        else
                            cfg.LockPcHudOnTouch = !cfg.LockPcHudOnTouch;

                        InputRouter.SaveConfigNow(cfg);
                        Main.NewText($"PC HUD Touch Lock: {(cfg.LockPcHudOnTouch ? "ON" : "OFF")}", new Color(110, 231, 183));
                    }
                    break;

                case "kb":
                case "keyboard":
                    if (!LauncherOverlaySuppressor.TryShowNativeKeyboard())
                        Main.NewText("Native launcher keyboard not detected on this platform.", new Color(248, 113, 113));
                    break;

                case "settings":
                case "pause":
                    LauncherOverlaySuppressor.OpenSettingsPauseMenu();
                    break;

                case "style":
                    if (cfg != null)
                    {
                        if (args.Length >= 2)
                        {
                            string s = args[1].Trim().ToLowerInvariant();
                            if (s == "fargo") cfg.VisualStyle = BridgeVisualStyle.Fargo;
                            else if (s == "calamity" || s == "calam" || s == "cal") cfg.VisualStyle = BridgeVisualStyle.Calamity;
                            else if (s == "svg" || s == "default" || s == "defaultsvg") cfg.VisualStyle = BridgeVisualStyle.DefaultSvg;
                            else if (s == "pe" || s == "classic" || s == "classicpe") cfg.VisualStyle = BridgeVisualStyle.ClassicPe;
                            else if (s == "glass" || s == "frosted") cfg.VisualStyle = BridgeVisualStyle.Glass;
                            else cfg.VisualStyle = LauncherSkinLoader.NextStyle(cfg.VisualStyle);
                            InputRouter.SaveConfigNow(cfg);
                            Main.NewText($"Control Style -> {LauncherSkinLoader.GetStyleDisplayName(cfg.VisualStyle)}", new Color(56, 189, 248));
                        }
                        else
                        {
                            InputRouter.CycleVisualStyle(cfg);
                        }
                    }
                    break;

                case "padui":
                case "controller":
                    if (cfg != null)
                    {
                        cfg.ShowNeonGamepadIndicator = !cfg.ShowNeonGamepadIndicator;
                        cfg.AutoHideTouchOnGamepad = cfg.ShowNeonGamepadIndicator;
                        InputRouter.SaveConfigNow(cfg);
                        Main.NewText($"Neon GamePad Indicator & Touch Auto-Hide: {(cfg.ShowNeonGamepadIndicator ? "ON" : "OFF")}", new Color(56, 232, 255));
                    }
                    break;

                case "auto":
                case "automine":
                    if (cfg != null)
                    {
                        bool next = args.Length >= 2 && args[1].Equals("on", StringComparison.OrdinalIgnoreCase)
                            ? true
                            : (args.Length >= 2 && args[1].Equals("off", StringComparison.OrdinalIgnoreCase) ? false : !cfg.EnableLmbAutoMineLock);
                        cfg.EnableLmbAutoMineLock = next;
                        if (!next) InputRouter.AutoMineLatched = false;
                        InputRouter.SaveConfigNow(cfg);
                        Main.NewText($"LMB Upward-Swipe Auto-Attack: {(next ? "ON" : "OFF")}", new Color(250, 204, 21));
                    }
                    break;

                case "swipe":
                case "swipeslot":
                    if (cfg != null)
                    {
                        bool next = args.Length >= 2 && args[1].Equals("on", StringComparison.OrdinalIgnoreCase)
                            ? true
                            : (args.Length >= 2 && args[1].Equals("off", StringComparison.OrdinalIgnoreCase) ? false : !cfg.EnableLmbSwipeHotbar);
                        cfg.EnableLmbSwipeHotbar = next;
                        InputRouter.SaveConfigNow(cfg);
                        Main.NewText($"LMB Left/Right Swipe Item Switch: {(next ? "ON" : "OFF")}", new Color(56, 189, 248));
                    }
                    break;

                case "invhelp":
                case "invhelpers":
                    if (cfg != null)
                    {
                        cfg.EnableInventoryHelpers = !cfg.EnableInventoryHelpers;
                        InputRouter.SaveConfigNow(cfg);
                        Main.NewText($"PC Inventory Touch Helpers (SHIFT/ALT/Chest): {(cfg.EnableInventoryHelpers ? "ON" : "OFF")}", new Color(110, 231, 183));
                    }
                    break;

                case "mapzoom":
                    if (cfg != null)
                    {
                        cfg.EnableMapZoomHelpers = !cfg.EnableMapZoomHelpers;
                        InputRouter.SaveConfigNow(cfg);
                        Main.NewText($"Fullscreen Map +/- Zoom Buttons: {(cfg.EnableMapZoomHelpers ? "ON" : "OFF")}", new Color(110, 231, 183));
                    }
                    break;

                case "itemicon":
                case "held":
                    if (cfg != null)
                    {
                        cfg.ShowHeldItemOnLmb = !cfg.ShowHeldItemOnLmb;
                        InputRouter.SaveConfigNow(cfg);
                        Main.NewText($"Dynamic Held Item on LMB/Actions: {(cfg.ShowHeldItemOnLmb ? "ON" : "OFF")}", new Color(56, 189, 248));
                    }
                    break;

                case "gyro":
                    HandleGyroCommand(cfg, args);
                    break;

                case "clean":
                case "cln":
                    InputRouter.CleanScreenshotMode = !InputRouter.CleanScreenshotMode;
                    Main.NewText($"Clean Screenshot Mode: {(InputRouter.CleanScreenshotMode ? "ON (tap faint CLN pill to restore)" : "OFF")}", new Color(56, 189, 248));
                    break;

                case "fade":
                    if (cfg != null)
                    {
                        cfg.EnableIdleAutoFade = !cfg.EnableIdleAutoFade;
                        InputRouter.SaveConfigNow(cfg);
                        Main.NewText($"Idle Auto-Fade: {(cfg.EnableIdleAutoFade ? $"ON ({cfg.IdleFadeSeconds:0.0}s -> {(int)(cfg.IdleFadeOpacity * 100f)}%)" : "OFF")}", new Color(56, 189, 248));
                    }
                    break;

                case "hotbar":
                    if (cfg != null)
                    {
                        cfg.UseLauncherHotbarLayout = !cfg.UseLauncherHotbarLayout;
                        InputRouter.SaveConfigNow(cfg);
                        Main.NewText($"Pocket Launcher Hotbar Layout (Vertical/Horizontal): {(cfg.UseLauncherHotbarLayout ? "FOLLOW LAUNCHER SETTINGS" : "VANILLA PC HORIZONTAL")}", new Color(110, 231, 183));
                    }
                    break;

                case "shape":
                    if (cfg != null)
                    {
                        cfg.UseCircularButtons = !cfg.UseCircularButtons;
                        InputRouter.SaveConfigNow(cfg);
                        Main.NewText($"Button Shape: {(cfg.UseCircularButtons ? "ROUND (Glass Circle)" : "SQUIRCLE (Rounded)")}", new Color(56, 189, 248));
                    }
                    break;

                case "snap":
                    if (cfg != null)
                    {
                        cfg.SnapToGrid = !cfg.SnapToGrid;
                        InputRouter.SaveConfigNow(cfg);
                        Main.NewText($"Edit Studio Alignment Snap: {(cfg.SnapToGrid ? "ON" : "OFF")}", new Color(56, 189, 248));
                    }
                    break;

                case "stick":
                    if (cfg != null)
                    {
                        cfg.EnableVirtualJoystick = !cfg.EnableVirtualJoystick;
                        InputRouter.SaveConfigNow(cfg);
                        Main.NewText($"Move Joystick: {(cfg.EnableVirtualJoystick ? "ON" : "OFF")}", new Color(56, 189, 248));
                    }
                    break;

                case "sens":
                    if (cfg != null)
                    {
                        if (args.Length >= 2 && float.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float spd))
                        {
                            cfg.TouchLookSensitivity = Math.Clamp(spd, 0.05f, 2.0f);
                            if (args.Length >= 3 && float.TryParse(args[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float ysc))
                                cfg.VerticalSensitivityMultiplier = Math.Clamp(ysc, 0.20f, 1.50f);
                            if (args.Length >= 4 && int.TryParse(args[3], out int cap))
                                cfg.MaxTurnPixelsPerFrame = Math.Clamp(cap, 6, 60);
                            InputRouter.SaveConfigNow(cfg);
                            Main.NewText($"Camera Sens -> Speed:{cfg.TouchLookSensitivity:0.00}x Y:{cfg.VerticalSensitivityMultiplier:0.00}x Cap:{cfg.MaxTurnPixelsPerFrame}px Accel:{(cfg.EnableLookAcceleration ? "ON" : "OFF")}", new Color(110, 231, 183));
                        }
                        else
                        {
                            InputRouter.SensPanelOpen = !InputRouter.SensPanelOpen;
                            Main.NewText($"Sensitivity Mini-Panel: {(InputRouter.SensPanelOpen ? "OPEN" : "CLOSED")} (or /kbm sens <speed> [yScale] [cap])", new Color(56, 189, 248));
                        }
                    }
                    break;

                case "accel":
                    if (cfg != null)
                    {
                        cfg.EnableLookAcceleration = !cfg.EnableLookAcceleration;
                        InputRouter.SaveConfigNow(cfg);
                        Main.NewText($"Touch Look Acceleration: {(cfg.EnableLookAcceleration ? "ON" : "OFF")}", new Color(56, 189, 248));
                    }
                    break;

                case "opacity":
                    if (cfg != null && args.Length >= 2 && float.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float op))
                    {
                        cfg.VirtualButtonOpacity = Math.Clamp(op > 1.0f ? op / 100f : op, 0.15f, 1.0f);
                        InputRouter.SaveConfigNow(cfg);
                        Main.NewText($"Button Opacity -> {(int)(cfg.VirtualButtonOpacity * 100f)}%", new Color(110, 231, 183));
                    }
                    else
                    {
                        Main.NewText("Usage: /kbm opacity <0.15..1.0 or 15..100>", new Color(250, 204, 21));
                    }
                    break;

                case "slot":
                    if (cfg != null)
                    {
                        int nextSlot = (args.Length >= 2 && int.TryParse(args[1], out int sNum) && sNum >= 1 && sNum <= 3)
                            ? sNum - 1
                            : (cfg.ActiveLayoutSlot + 1) % 3;
                        string slotName = LayoutShareCodec.SwitchSlot(cfg, nextSlot);
                        InputRouter.SaveConfigNow(cfg);
                        Main.NewText($"Active Layout Profile -> {slotName}", new Color(56, 189, 248));
                    }
                    break;

                case "export":
                    if (cfg != null)
                    {
                        string code = LayoutShareCodec.ExportCode(cfg);
                        if (LayoutShareCodec.TrySetClipboard(code))
                            Main.NewText($"Copied layout code ({code.Length} chars) to clipboard!", new Color(110, 231, 183));
                        else
                            Main.NewText($"Layout Code: {code}", new Color(56, 189, 248));
                    }
                    break;

                case "import":
                    if (cfg != null)
                    {
                        string rawCode = args.Length >= 2 ? string.Join(" ", args, 1, args.Length - 1) : LayoutShareCodec.TryGetClipboard();
                        if (LayoutShareCodec.TryImportCode(cfg, rawCode, out string msg))
                        {
                            InputRouter.SaveConfigNow(cfg);
                            Main.NewText($"Layout Import OK: {msg}", new Color(110, 231, 183));
                        }
                        else
                        {
                            Main.NewText($"Layout Import Failed: {msg}", new Color(248, 113, 113));
                        }
                    }
                    break;

                case "radial":
                    HandleRadialCommand(cfg, args);
                    break;

                case "probe":
                case "layers":
                    bool verbose = args.Length >= 2 && args[1].Equals("full", StringComparison.OrdinalIgnoreCase);
                    LauncherOverlaySuppressor.PrintProbeReport(verbose);
                    break;

                case "clear":
                    RawInputCollector.ClearEventLog();
                    Main.NewText("Universal KB/M Bridge: Event log cleared.", new Color(56, 189, 248));
                    break;

                case "profile":
                    HandleProfileCommand(cfg, args);
                    break;

                default:
                    int btnCount = cfg?.CustomButtons?.Count ?? 0;
                    Main.NewText($"Universal KB/M Bridge v0.8.5 | Mode={VirtualKbmEmitter.State.Mode} | CustomBtns={btnCount} | Hide={LauncherOverlaySuppressor.StatusSummary}", new Color(56, 189, 248));
                    Main.NewText("Commands: /kbm [edit|add <Name> <Key> [size] [toggle]|rename <#> <Name>|resize <#|lmb|stick> <0.5-2.2>|bind <#> <Key>|del <#>|list]", new Color(148, 163, 184));
                    break;
            }
        }

        private static void HandleAddCommand(BridgeConfig cfg, string[] args)
        {
            if (cfg == null || args.Length < 3)
            {
                Main.NewText("Usage: /kbm add <Name> <KeyOrAction> [size 0.5-2.2] [hold|toggle]  (e.g. /kbm add DASH LeftShift 1.2)", new Color(250, 204, 21));
                return;
            }

            string label = args[1].Trim();
            string binding = args[2].Trim();
            if (!ProfileManager.TryParseBinding(binding, out _, out _))
            {
                Main.NewText($"Unknown binding '{binding}'. Try: E, R, F, Q, Tab, Shift, Ctrl, 1-9, F1-F5, LMB, RMB, MMB, WheelUp, Hook, Mount, Heal.", new Color(248, 113, 113));
                return;
            }

            float scale = 1.0f;
            bool isToggle = false;
            for (int i = 3; i < args.Length; i++)
            {
                string tok = args[i].Trim();
                if (tok.Equals("toggle", StringComparison.OrdinalIgnoreCase)) isToggle = true;
                else if (tok.Equals("hold", StringComparison.OrdinalIgnoreCase)) isToggle = false;
                else if (float.TryParse(tok, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedScale))
                    scale = Math.Clamp(parsedScale, 0.50f, 2.20f);
            }

            var created = InputRouter.AddCustomButton(cfg, label, binding, scale, isToggle);
            if (created != null)
                Main.NewText($"Added button #{cfg.CustomButtons.Count}: '{created.Label}' -> {created.Binding} ({created.Scale:0.00}x, {(created.IsToggle ? "toggle" : "hold")})", new Color(110, 231, 183));
        }

        private static void HandleRenameCommand(BridgeConfig cfg, string[] args)
        {
            if (cfg == null || args.Length < 3)
            {
                Main.NewText("Usage: /kbm rename <1..N|sel> <NewName>", new Color(250, 204, 21));
                return;
            }

            int idx = ResolveCustomIndex(cfg, args[1]);
            if (idx < 0)
            {
                Main.NewText("Invalid custom button number. Run /kbm list to see IDs.", new Color(248, 113, 113));
                return;
            }

            cfg.CustomButtons[idx].Label = InputRouter.SanitizeLabel(args[2]);
            InputRouter.SaveConfigNow(cfg);
            Main.NewText($"Renamed custom button #{idx + 1} to '{cfg.CustomButtons[idx].Label}'.", new Color(110, 231, 183));
        }

        private static void HandleResizeCommand(BridgeConfig cfg, string[] args)
        {
            if (cfg == null || args.Length < 3 || !float.TryParse(args[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float scale))
            {
                Main.NewText("Usage: /kbm resize <1..N|sel|lmb|rmb|jmp|ctrl|inv|stick> <0.5..2.2>", new Color(250, 204, 21));
                return;
            }

            string target = args[1].Trim().ToLowerInvariant();
            float clamped = Math.Clamp(scale, 0.50f, 2.20f);

            if (target == "stick" || target == "wasd")
            {
                cfg.JoystickRadiusScale = Math.Clamp(0.130f * clamped, 0.07f, 0.24f);
                InputRouter.SaveConfigNow(cfg);
                Main.NewText($"Resized Move Joystick -> {(int)(cfg.JoystickRadiusScale * 100f)}%", new Color(110, 231, 183));
                return;
            }

            int idx = ResolveCustomIndex(cfg, target);
            if (idx < 0)
            {
                Main.NewText("Invalid target. Use 1..N, sel, lmb, rmb, jmp, ctrl, inv, or stick.", new Color(248, 113, 113));
                return;
            }

            cfg.CustomButtons[idx].Scale = clamped;
            InputRouter.SaveConfigNow(cfg);
            Main.NewText($"Resized custom button #{idx + 1} ('{cfg.CustomButtons[idx].Label}') -> {clamped:0.00}x", new Color(110, 231, 183));
        }

        private static void HandleBindCommand(BridgeConfig cfg, string[] args)
        {
            if (cfg == null || args.Length < 3)
            {
                Main.NewText("Usage: /kbm bind <1..N|sel> <KeyOrAction> [hold|toggle]", new Color(250, 204, 21));
                return;
            }

            int idx = ResolveCustomIndex(cfg, args[1]);
            if (idx < 0)
            {
                Main.NewText("Invalid custom button number. Run /kbm list to see IDs.", new Color(248, 113, 113));
                return;
            }

            string binding = args[2].Trim();
            if (!ProfileManager.TryParseBinding(binding, out _, out _))
            {
                Main.NewText($"Unknown key/action '{binding}'. Try: E, R, F, Tab, Shift, Ctrl, 1-9, LMB, RMB, WheelUp, Hook, Mount, Heal.", new Color(248, 113, 113));
                return;
            }

            CustomTouchButton btn = cfg.CustomButtons[idx];
            btn.Binding = binding;

            if (args.Length >= 4)
            {
                string mode = args[3].Trim().ToLowerInvariant();
                if (mode == "toggle") btn.IsToggle = true;
                else if (mode == "hold") btn.IsToggle = false;
            }

            InputRouter.SaveConfigNow(cfg);
            Main.NewText($"Bound button #{idx + 1} ('{btn.Label}') -> {btn.Binding} ({(btn.IsToggle ? "toggle" : "hold")})", new Color(110, 231, 183));
        }

        private static void HandleDeleteCommand(BridgeConfig cfg, string[] args)
        {
            if (cfg == null || args.Length < 2)
            {
                Main.NewText("Usage: /kbm del <1..N|sel>", new Color(250, 204, 21));
                return;
            }

            int idx = ResolveCustomIndex(cfg, args[1]);
            if (idx < 0 || !InputRouter.DeleteCustomButton(cfg, idx))
            {
                Main.NewText("Invalid custom button number. Run /kbm list to see IDs.", new Color(248, 113, 113));
                return;
            }

            Main.NewText($"Deleted custom button #{idx + 1}.", new Color(248, 113, 113));
        }

        private static void HandleListCommand(BridgeConfig cfg)
        {
            if (cfg == null || cfg.CustomButtons == null || cfg.CustomButtons.Count == 0)
            {
                Main.NewText("No custom buttons yet. Tap KBM -> EDIT -> + ADD (or /kbm add <Name> <Key>).", new Color(250, 204, 21));
                return;
            }

            Main.NewText($"Custom Buttons ({cfg.CustomButtons.Count}):", new Color(56, 189, 248));
            for (int i = 0; i < cfg.CustomButtons.Count; i++)
            {
                CustomTouchButton b = cfg.CustomButtons[i];
                Main.NewText($"  #{i + 1}: '{b.Label}' -> {b.Binding} | Size {b.Scale:0.00}x | {(b.IsToggle ? "Toggle" : "Hold")}", new Color(203, 213, 225));
            }
        }

        private static int ResolveCustomIndex(BridgeConfig cfg, string token)
        {
            if (cfg == null || cfg.CustomButtons == null || cfg.CustomButtons.Count == 0)
                return -1;

            if (token.Equals("sel", StringComparison.OrdinalIgnoreCase) || token.Equals("selected", StringComparison.OrdinalIgnoreCase))
            {
                int sel = InputRouter.SelectedCustomIndex;
                return (sel >= 0 && sel < cfg.CustomButtons.Count) ? sel : -1;
            }

            if (int.TryParse(token, out int oneBased) && oneBased >= 1 && oneBased <= cfg.CustomButtons.Count)
                return oneBased - 1;

            for (int i = 0; i < cfg.CustomButtons.Count; i++)
            {
                CustomTouchButton b = cfg.CustomButtons[i];
                if (b == null) continue;
                if (token.Equals(b.Label, StringComparison.OrdinalIgnoreCase)
                    || token.Equals(b.Binding, StringComparison.OrdinalIgnoreCase))
                    return i;
            }

            return -1;
        }

        private static void HandleGyroCommand(BridgeConfig cfg, string[] args)
        {
            if (cfg == null)
                return;

            string sub = args.Length >= 2 ? args[1].Trim().ToLowerInvariant() : "toggle";
            switch (sub)
            {
                case "on":
                    cfg.EnableGyroLook = true;
                    break;
                case "off":
                    cfg.EnableGyroLook = false;
                    break;
                case "swap":
                    cfg.GyroSwapAxes = !cfg.GyroSwapAxes;
                    InputRouter.SaveConfigNow(cfg);
                    Main.NewText($"Gyro Swap Axes (Phone/Tablet): {(cfg.GyroSwapAxes ? "SWAPPED" : "STANDARD")}", new Color(56, 189, 248));
                    return;
                case "invertx":
                    cfg.GyroInvertX = !cfg.GyroInvertX;
                    InputRouter.SaveConfigNow(cfg);
                    Main.NewText($"Gyro Invert X: {(cfg.GyroInvertX ? "ON" : "OFF")}", new Color(56, 189, 248));
                    return;
                case "inverty":
                    cfg.GyroInvertY = !cfg.GyroInvertY;
                    InputRouter.SaveConfigNow(cfg);
                    Main.NewText($"Gyro Invert Y: {(cfg.GyroInvertY ? "ON" : "OFF")}", new Color(56, 189, 248));
                    return;
                case "sens":
                    if (args.Length >= 3 && float.TryParse(args[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float gs))
                    {
                        cfg.GyroSensitivity = Math.Clamp(gs, 0.10f, 4.00f);
                        InputRouter.SaveConfigNow(cfg);
                        Main.NewText($"Gyro Sensitivity -> {cfg.GyroSensitivity:0.00}x", new Color(110, 231, 183));
                    }
                    else
                    {
                        Main.NewText("Usage: /kbm gyro sens <0.1..4.0>", new Color(250, 204, 21));
                    }
                    return;
                case "status":
                    Main.NewText($"Gyro: {(cfg.EnableGyroLook ? "ON" : "OFF")} | HW={AndroidGyroProvider.StatusSummary} | Sens={cfg.GyroSensitivity:0.00}x | Swap={cfg.GyroSwapAxes}", new Color(56, 189, 248));
                    return;
                default:
                    cfg.EnableGyroLook = !cfg.EnableGyroLook;
                    break;
            }

            AndroidGyroProvider.EnsureRunning(cfg.EnableGyroLook && cfg.EnableBridge);
            InputRouter.SaveConfigNow(cfg);
            Main.NewText($"Android Gyroscope 3D Aim: {(cfg.EnableGyroLook ? $"ON ({AndroidGyroProvider.StatusSummary})" : "OFF")}", new Color(56, 189, 248));
        }

        private static void HandleRadialCommand(BridgeConfig cfg, string[] args)
        {
            if (cfg == null)
                return;

            cfg.EnsureCustomButtonsSeeded();
            string sub = args.Length >= 2 ? args[1].Trim().ToLowerInvariant() : "list";

            if (sub == "add" && args.Length >= 4)
            {
                if (cfg.RadialSlices.Count >= 8)
                {
                    Main.NewText("Radial Wheel already has the maximum of 8 slices.", new Color(248, 113, 113));
                    return;
                }
                string lbl = InputRouter.SanitizeLabel(args[2]);
                string bind = args[3].Trim();
                if (!ProfileManager.TryParseBinding(bind, out _, out _))
                {
                    Main.NewText($"Unknown binding '{bind}'.", new Color(248, 113, 113));
                    return;
                }
                string icon = args.Length >= 5 ? args[4].Trim() : "";
                cfg.RadialSlices.Add(new RadialSlice(lbl, bind, icon, cfg.RadialSlices.Count % ProfileManager.ButtonPalette.Length));
                InputRouter.SaveConfigNow(cfg);
                Main.NewText($"Added Radial Slice #{cfg.RadialSlices.Count}: '{lbl}' -> {bind}", new Color(110, 231, 183));
                return;
            }

            if (sub == "set" && args.Length >= 5 && int.TryParse(args[2], out int idx1) && idx1 >= 1 && idx1 <= cfg.RadialSlices.Count)
            {
                string lbl = InputRouter.SanitizeLabel(args[3]);
                string bind = args[4].Trim();
                if (!ProfileManager.TryParseBinding(bind, out _, out _))
                {
                    Main.NewText($"Unknown binding '{bind}'.", new Color(248, 113, 113));
                    return;
                }
                string icon = args.Length >= 6 ? args[5].Trim() : cfg.RadialSlices[idx1 - 1].Icon;
                cfg.RadialSlices[idx1 - 1].Label = lbl;
                cfg.RadialSlices[idx1 - 1].Binding = bind;
                cfg.RadialSlices[idx1 - 1].Icon = icon;
                InputRouter.SaveConfigNow(cfg);
                Main.NewText($"Updated Radial Slice #{idx1}: '{lbl}' -> {bind}", new Color(110, 231, 183));
                return;
            }

            if ((sub == "del" || sub == "remove") && args.Length >= 3 && int.TryParse(args[2], out int del1) && del1 >= 1 && del1 <= cfg.RadialSlices.Count)
            {
                if (cfg.RadialSlices.Count <= 2)
                {
                    Main.NewText("Keep at least 2 radial slices.", new Color(250, 204, 21));
                    return;
                }
                cfg.RadialSlices.RemoveAt(del1 - 1);
                InputRouter.SaveConfigNow(cfg);
                Main.NewText($"Removed Radial Slice #{del1}.", new Color(248, 113, 113));
                return;
            }

            Main.NewText($"Radial Wheel Slices ({cfg.RadialSlices.Count}/8) — /kbm radial [add|set <#> <Name> <Key> [Icon]|del <#>]:", new Color(56, 189, 248));
            for (int i = 0; i < cfg.RadialSlices.Count; i++)
            {
                RadialSlice s = cfg.RadialSlices[i];
                Main.NewText($"  #{i + 1}: '{s.Label}' -> {s.Binding} [{s.Icon}]", new Color(203, 213, 225));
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
