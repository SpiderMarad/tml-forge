using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ReLogic.OS;
using UniversalKbmBridge.Config;

namespace UniversalKbmBridge.Core
{
    public static class LayoutShareCodec
    {
        public const string Prefix = "UKBM1:";

        public static string GetSlotDisplayName(int slot)
        {
            return slot switch
            {
                1 => "P2: 2D Mod",
                2 => "P3: Minimal",
                _ => "P1: 3D/Voxel"
            };
        }

        public static string GetSlotShortTag(int slot)
        {
            return slot switch
            {
                1 => "P2",
                2 => "P3",
                _ => "P1"
            };
        }

        public static string ExportCode(BridgeConfig cfg)
        {
            if (cfg == null)
                return string.Empty;

            cfg.EnsureCustomButtonsSeeded();
            var sb = new StringBuilder(512);
            static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
            static string Esc(string s) => (s ?? string.Empty).Replace("|", "").Replace(";", "").Replace(",", "").Replace("\n", "").Replace("\r", "").Trim();

            // Header: H|round|snap|miniLbl|opacity|btnR|dockX|dockY|joyEn|joyFloat|joyX|joyY|joyR|joyOut|joyClr
            sb.Append("H|")
              .Append(cfg.UseCircularButtons ? '1' : '0').Append('|')
              .Append(cfg.SnapToGrid ? '1' : '0').Append('|')
              .Append(cfg.ShowMiniLabelWithIcon ? '1' : '0').Append('|')
              .Append(F(cfg.VirtualButtonOpacity)).Append('|')
              .Append(F(cfg.ButtonRadiusScale)).Append('|')
              .Append(F(cfg.QuickDockX)).Append('|')
              .Append(F(cfg.QuickDockY)).Append('|')
              .Append(cfg.EnableVirtualJoystick ? '1' : '0').Append('|')
              .Append(cfg.FloatingJoystick ? '1' : '0').Append('|')
              .Append(F(cfg.JoystickX)).Append('|')
              .Append(F(cfg.JoystickY)).Append('|')
              .Append(F(cfg.JoystickRadiusScale)).Append('|')
              .Append(cfg.JoystickOutputMode).Append('|')
              .Append(cfg.JoystickColorIndex).Append('|')
              .Append((int)cfg.VisualStyle);

            // Buttons: B|label|binding|icon|toggle|x|y|scale|color
            if (cfg.CustomButtons != null)
            {
                for (int i = 0; i < cfg.CustomButtons.Count; i++)
                {
                    CustomTouchButton b = cfg.CustomButtons[i];
                    if (b == null) continue;
                    sb.Append(";B|")
                      .Append(Esc(b.Label)).Append('|')
                      .Append(Esc(b.Binding)).Append('|')
                      .Append(Esc(b.Icon)).Append('|')
                      .Append(b.IsToggle ? '1' : '0').Append('|')
                      .Append(F(b.X)).Append('|')
                      .Append(F(b.Y)).Append('|')
                      .Append(F(b.Scale)).Append('|')
                      .Append(b.ColorIndex);
                }
            }

            // Radial slices: R|label|binding|icon|color
            if (cfg.RadialSlices != null)
            {
                for (int i = 0; i < cfg.RadialSlices.Count; i++)
                {
                    RadialSlice r = cfg.RadialSlices[i];
                    if (r == null) continue;
                    sb.Append(";R|")
                      .Append(Esc(r.Label)).Append('|')
                      .Append(Esc(r.Binding)).Append('|')
                      .Append(Esc(r.Icon)).Append('|')
                      .Append(r.ColorIndex);
                }
            }

            byte[] utf8 = Encoding.UTF8.GetBytes(sb.ToString());
            return Prefix + Convert.ToBase64String(utf8);
        }

        public static bool TryImportCode(BridgeConfig cfg, string rawCode, out string summary)
        {
            summary = "Invalid layout code.";
            if (cfg == null || string.IsNullOrWhiteSpace(rawCode))
            {
                summary = "Clipboard or input is empty.";
                return false;
            }

            string trimmed = rawCode.Trim();
            int idx = trimmed.IndexOf(Prefix, StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
            {
                summary = "Missing 'UKBM1:' prefix. Copy a Universal KB/M Bridge layout code first.";
                return false;
            }

            string b64 = trimmed.Substring(idx + Prefix.Length).Trim();
            // Stop at whitespace if user pasted extra text around the code
            int ws = b64.IndexOfAny(new[] { ' ', '\t', '\r', '\n' });
            if (ws > 0)
                b64 = b64.Substring(0, ws);

            string decoded;
            try
            {
                byte[] bytes = Convert.FromBase64String(b64);
                decoded = Encoding.UTF8.GetString(bytes);
            }
            catch
            {
                summary = "Corrupted Base64 layout code.";
                return false;
            }

            string[] records = decoded.Split(';', StringSplitOptions.RemoveEmptyEntries);
            if (records.Length == 0 || !records[0].StartsWith("H|", StringComparison.Ordinal))
            {
                summary = "Unrecognized layout header.";
                return false;
            }

            static float PF(string s, float def, float min, float max)
            {
                return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v)
                    ? Math.Clamp(v, min, max)
                    : def;
            }

            static int PI(string s, int def, int min, int max)
            {
                return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)
                    ? Math.Clamp(v, min, max)
                    : def;
            }

            string[] h = records[0].Split('|');
            if (h.Length < 15)
            {
                summary = "Incomplete layout header.";
                return false;
            }

            var newButtons = new List<CustomTouchButton>(16);
            var newSlices = new List<RadialSlice>(8);

            for (int i = 1; i < records.Length; i++)
            {
                string[] p = records[i].Split('|');
                if (p.Length >= 9 && p[0] == "B" && newButtons.Count < 24)
                {
                    string lbl = string.IsNullOrWhiteSpace(p[1]) ? "BTN" : p[1].Trim();
                    if (lbl.Length > 8) lbl = lbl.Substring(0, 8);
                    string bind = string.IsNullOrWhiteSpace(p[2]) ? "E" : p[2].Trim();
                    if (!ProfileManager.TryParseBinding(bind, out _, out _))
                        continue;

                    newButtons.Add(new CustomTouchButton(
                        lbl,
                        bind,
                        p[4] == "1",
                        PF(p[5], 0.5f, 0.04f, 0.96f),
                        PF(p[6], 0.5f, 0.08f, 0.94f),
                        PF(p[7], 1.0f, 0.50f, 2.20f),
                        PI(p[8], 0, 0, 7),
                        p[3] ?? ""));
                }
                else if (p.Length >= 5 && p[0] == "R" && newSlices.Count < 8)
                {
                    string lbl = string.IsNullOrWhiteSpace(p[1]) ? "ACT" : p[1].Trim();
                    if (lbl.Length > 8) lbl = lbl.Substring(0, 8);
                    string bind = string.IsNullOrWhiteSpace(p[2]) ? "F5" : p[2].Trim();
                    if (!ProfileManager.TryParseBinding(bind, out _, out _))
                        continue;

                    newSlices.Add(new RadialSlice(lbl, bind, p[3] ?? "", PI(p[4], 0, 0, 7)));
                }
            }

            // Commit parsed layout atomically
            cfg.UseCircularButtons = h[1] == "1";
            cfg.SnapToGrid = h[2] == "1";
            cfg.ShowMiniLabelWithIcon = h[3] == "1";
            cfg.VirtualButtonOpacity = PF(h[4], 0.70f, 0.15f, 1.0f);
            cfg.ButtonRadiusScale = PF(h[5], 0.068f, 0.040f, 0.12f);
            cfg.QuickDockX = PF(h[6], 0.50f, 0.12f, 0.88f);
            cfg.QuickDockY = PF(h[7], 0.025f, 0.012f, 0.88f);
            cfg.EnableVirtualJoystick = h[8] == "1";
            cfg.FloatingJoystick = h[9] == "1";
            cfg.JoystickX = PF(h[10], 0.175f, 0.06f, 0.94f);
            cfg.JoystickY = PF(h[11], 0.765f, 0.14f, 0.92f);
            cfg.JoystickRadiusScale = PF(h[12], 0.130f, 0.07f, 0.24f);
            cfg.JoystickOutputMode = PI(h[13], 0, 0, 2);
            cfg.JoystickColorIndex = PI(h[14], 0, 0, 7);
            if (h.Length >= 16)
                cfg.VisualStyle = (BridgeVisualStyle)PI(h[15], 0, 0, 2);

            cfg.CustomButtons = newButtons;
            cfg.CustomButtonsSeeded = true;
            cfg.CoreButtonsMigrated = true;

            if (newSlices.Count > 0)
            {
                cfg.RadialSlices = newSlices;
                cfg.RadialSlicesSeeded = true;
            }

            SaveActiveToSlot(cfg);
            summary = $"Imported {newButtons.Count} buttons & {cfg.RadialSlices.Count} radial slices!";
            return true;
        }

        public static void SaveActiveToSlot(BridgeConfig cfg)
        {
            if (cfg == null)
                return;
            string code = ExportCode(cfg);
            switch (Math.Clamp(cfg.ActiveLayoutSlot, 0, 2))
            {
                case 1: cfg.SavedSlot1 = code; break;
                case 2: cfg.SavedSlot2 = code; break;
                default: cfg.SavedSlot0 = code; break;
            }
        }

        public static string SwitchSlot(BridgeConfig cfg, int nextSlot)
        {
            if (cfg == null)
                return "P1";

            int clamped = ((nextSlot % 3) + 3) % 3;
            SaveActiveToSlot(cfg);
            cfg.ActiveLayoutSlot = clamped;

            string stored = clamped switch
            {
                1 => cfg.SavedSlot1,
                2 => cfg.SavedSlot2,
                _ => cfg.SavedSlot0
            };

            if (!string.IsNullOrWhiteSpace(stored) && TryImportCode(cfg, stored, out _))
                return GetSlotDisplayName(clamped);

            ApplyBuiltInSlotPreset(cfg, clamped);
            SaveActiveToSlot(cfg);
            return GetSlotDisplayName(clamped);
        }

        public static void ApplyBuiltInSlotPreset(BridgeConfig cfg, int slot)
        {
            if (cfg == null)
                return;

            cfg.EnableVirtualJoystick = true;
            cfg.FloatingJoystick = true;
            cfg.JoystickX = 0.175f;
            cfg.JoystickY = 0.765f;
            cfg.JoystickRadiusScale = 0.130f;
            cfg.JoystickColorIndex = 0;
            cfg.QuickDockX = 0.50f;
            cfg.QuickDockY = 0.025f;

            cfg.RadialSlices = new List<RadialSlice>
            {
                new RadialSlice("F5", "F5", "Camera", 0),
                new RadialSlice("HOOK", "Hook", "Hook", 5),
                new RadialSlice("MNT", "Mount", "Wings", 3),
                new RadialSlice("HEAL", "Heal", "Potion", 7),
                new RadialSlice("MAP", "M", "Map", 6),
                new RadialSlice("BUFF", "Buff", "Star", 4)
            };
            cfg.RadialSlicesSeeded = true;

            if (slot == 1)
            {
                // P2: 2D Modded (clean triggers-only stick + key combat/utility buttons + Radial)
                cfg.JoystickOutputMode = 2;
                cfg.CustomButtons = new List<CustomTouchButton>
                {
                    new CustomTouchButton("LMB", "LMB", false, 0.905f, 0.775f, 1.0f, 5, "Sword"),
                    new CustomTouchButton("RMB", "RMB", false, 0.795f, 0.895f, 1.0f, 3, "Shield"),
                    new CustomTouchButton("JMP", "Jump", false, 0.935f, 0.565f, 1.0f, 0, "Jump"),
                    new CustomTouchButton("HOOK", "Hook", false, 0.795f, 0.695f, 0.95f, 5, "Hook"),
                    new CustomTouchButton("RAD", "Radial", false, 0.685f, 0.795f, 0.95f, 4, "Radial"),
                    new CustomTouchButton("INV", "Inventory", false, 0.085f, 0.545f, 0.95f, 0, "Backpack"),
                    new CustomTouchButton("SET", "Settings", false, 0.068f, 0.335f, 0.85f, 6, "Gear"),
                    new CustomTouchButton("KB", "Keyboard", false, 0.155f, 0.335f, 0.85f, 0, "Keyboard")
                };
            }
            else if (slot == 2)
            {
                // P3: Minimal (ultra-clean screen with Radial bundling extras)
                cfg.JoystickOutputMode = 0;
                cfg.CustomButtons = new List<CustomTouchButton>
                {
                    new CustomTouchButton("LMB", "LMB", false, 0.905f, 0.785f, 1.0f, 5, "Pickaxe"),
                    new CustomTouchButton("RMB", "RMB", false, 0.795f, 0.895f, 0.95f, 3),
                    new CustomTouchButton("JMP", "Jump", false, 0.935f, 0.585f, 0.95f, 0, "Jump"),
                    new CustomTouchButton("RAD", "Radial", false, 0.795f, 0.695f, 0.95f, 4, "Radial"),
                    new CustomTouchButton("INV", "Inventory", false, 0.085f, 0.545f, 0.90f, 0, "Backpack"),
                    new CustomTouchButton("SET", "Settings", false, 0.068f, 0.335f, 0.80f, 6, "Gear")
                };
            }
            else
            {
                // P1: 3D / TerraVoxel default
                cfg.JoystickOutputMode = 0;
                cfg.CustomButtons = new List<CustomTouchButton>
                {
                    new CustomTouchButton("LMB", "LMB", false, 0.905f, 0.775f, 1.0f, 5),
                    new CustomTouchButton("RMB", "RMB", false, 0.795f, 0.895f, 1.0f, 3),
                    new CustomTouchButton("JMP", "Jump", false, 0.935f, 0.565f, 1.0f, 0),
                    new CustomTouchButton("CTRL", "LeftControl", cfg.ToggleCrouch, 0.685f, 0.915f, 1.0f, 4),
                    new CustomTouchButton("INV", "Inventory", false, 0.085f, 0.545f, 1.0f, 0),
                    new CustomTouchButton("SET", "Settings", false, 0.068f, 0.335f, 0.85f, 6, "Gear"),
                    new CustomTouchButton("KB", "Keyboard", false, 0.155f, 0.335f, 0.85f, 0, "Keyboard"),
                    new CustomTouchButton("E", "E", false, 0.795f, 0.720f, 1.0f, 0),
                    new CustomTouchButton("SHFT", "LeftShift", true, 0.685f, 0.755f, 1.0f, 1),
                    new CustomTouchButton("RAD", "Radial", false, 0.685f, 0.595f, 0.90f, 0, "Radial")
                };
            }

            cfg.CustomButtonsSeeded = true;
            cfg.CoreButtonsMigrated = true;
        }

        public static bool TrySetClipboard(string text)
        {
            try
            {
                IClipboard cb = Platform.Get<IClipboard>();
                if (cb != null)
                {
                    cb.Value = text ?? string.Empty;
                    return true;
                }
            }
            catch
            {
                // Ignore platform clipboard errors
            }
            return false;
        }

        public static string TryGetClipboard()
        {
            try
            {
                IClipboard cb = Platform.Get<IClipboard>();
                return cb?.Value ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
