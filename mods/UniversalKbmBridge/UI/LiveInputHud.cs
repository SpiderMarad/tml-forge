using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using UniversalKbmBridge.Config;
using UniversalKbmBridge.Core;

namespace UniversalKbmBridge.UI
{
    public static class LiveInputHud
    {
        public static bool Visible;
        private static bool _initializedFromConfig;

        public static void SyncFromConfig()
        {
            if (_initializedFromConfig)
                return;

            var cfg = ModContent.GetInstance<BridgeConfig>();
            if (cfg != null)
            {
                Visible = cfg.ShowLiveHud;
                _initializedFromConfig = true;
            }
        }

        public static bool Draw()
        {
            SyncFromConfig();
            if (!Visible || Main.gameMenu)
                return true;

            var cfg = ModContent.GetInstance<BridgeConfig>();
            float scale = cfg != null ? cfg.HudScale : 0.72f;
            float opacity = cfg != null ? cfg.HudOpacity : 0.78f;
            float posXRatio = cfg != null ? cfg.HudPositionX : 0.20f;
            float posYRatio = cfg != null ? cfg.HudPositionY : 0.02f;
            bool showLog = cfg == null || cfg.ShowEventLog;

            DynamicSpriteFont font = FontAssets.MouseText.Value;
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            if (font == null || pixel == null)
                return true;

            RawInputSnapshot s = RawInputCollector.Current;
            VirtualKbmState v = VirtualKbmEmitter.State;

            string modeTag = v.Mode switch
            {
                BridgeMode.RelativeLock => "REL-LOCK (3D/FPS)",
                BridgeMode.AbsoluteCursor => "ABS-CURSOR (GP)",
                BridgeMode.MenuUi => "MENU-UI (PASS)",
                _ => "PASSTHROUGH"
            };

            string lockText = s.LockLatched
                ? $"LATCHED ({s.LockCenterX},{s.LockCenterY}) v=({VirtualKbmEmitter.VirtualLockOffsetX:+0;-0;0},{VirtualKbmEmitter.VirtualLockOffsetY:+0;-0;0}) {s.SetPosCallsPerSec}/s"
                : "idle";

            string presetTag = cfg != null ? cfg.ControllerPreset.ToString() : "Standard";

            var lines = new List<(string Text, Color Color)>(20)
            {
                ($"[Universal KB/M Bridge v0.8.0]  {modeTag}  |  Hide: {LauncherOverlaySuppressor.StatusSummary}", new Color(56, 189, 248)),
                ($"Out   : {v.BuildOutputSummary()}", (v.MouseLeft || v.MouseRight || v.KeySpace || v.JoystickActive || v.ExtraKeys.Count > 0) ? new Color(110, 231, 183) : new Color(226, 232, 240)),
                ($"Roles : {v.ActiveRolesSummary}  |  Lock: {lockText}",
                    s.LockLatched ? new Color(251, 146, 60) : new Color(148, 163, 184)),
                ($"RawMs : ({s.MouseX},{s.MouseY}) L:{(s.MouseLeft ? 1 : 0)} R:{(s.MouseRight ? 1 : 0)}  |  Profile: {ProfileManager.ActiveProfileName}", Color.White),
                ($"Keys  : {s.PressedKeysSummary}  |  Trigs: {s.TriggersSummary}", new Color(203, 213, 225)),
                (s.GamePadConnected
                    ? $"GP[{s.ActiveGamePadSlot}:{presetTag}] : LS({s.LeftStick.X:0.00},{s.LeftStick.Y:0.00}) RS({s.RightStick.X:0.00},{s.RightStick.Y:0.00}) LT:{s.LeftTrigger:0.0} RT:{s.RightTrigger:0.0} [{s.GamePadButtonsSummary}]"
                    : $"GP    : disconnected (Preset: {presetTag})",
                    s.GamePadConnected ? new Color(253, 224, 71) : new Color(148, 163, 184)),
                ($"Touch : {(s.TouchApiAvailable ? $"[{s.TouchSource}] conn={(s.TouchConnected ? 1 : 0)} n={s.TouchCount} [{s.TouchSummary}]" : "Touch API unavailable")} | Gyro: {AndroidGyroProvider.StatusSummary}",
                    s.TouchCount > 0 ? new Color(244, 114, 182) : new Color(148, 163, 184)),
            };

            if (showLog)
            {
                lines.Add(("--- Recent Events (/kbm probe | /kbm hide | /kbm edit) ---", new Color(100, 116, 139)));
                long now = Stopwatch.GetTimestamp();
                IReadOnlyList<InputEventEntry> log = RawInputCollector.EventLog;
                if (log.Count == 0)
                {
                    lines.Add(("  (waiting for touch / joystick / controller input...)", new Color(148, 163, 184)));
                }
                else
                {
                    int maxShow = Math.Min(log.Count, 5);
                    for (int i = 0; i < maxShow; i++)
                    {
                        double ageSec = (now - log[i].TimestampTicks) / (double)Stopwatch.Frequency;
                        lines.Add(($"  [{ageSec,4:0.0}s] {log[i].Message}", log[i].Color));
                    }
                }
            }

            float lineHeight = font.LineSpacing * scale;
            float maxW = 0f;
            for (int i = 0; i < lines.Count; i++)
            {
                Vector2 sz = font.MeasureString(lines[i].Text) * scale;
                if (sz.X > maxW)
                    maxW = sz.X;
            }

            const float pad = 10f;
            float boxW = maxW + pad * 2f;
            float boxH = lines.Count * lineHeight + pad * 2f;
            float x = Math.Clamp(Main.screenWidth * posXRatio, 6f, Math.Max(6f, Main.screenWidth - boxW - 6f));
            float y = Math.Clamp(Main.screenHeight * posYRatio, 6f, Math.Max(6f, Main.screenHeight - boxH - 6f));

            var rect = new Rectangle((int)x, (int)y, (int)boxW, (int)boxH);
            Color bg = new Color(10, 15, 28) * opacity;
            Color border = new Color(56, 189, 248) * Math.Min(1f, opacity + 0.15f);

            SpriteBatch sb = Main.spriteBatch;
            sb.Draw(pixel, rect, bg);
            sb.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, 2), border);
            sb.Draw(pixel, new Rectangle(rect.X, rect.Bottom - 2, rect.Width, 2), border);
            sb.Draw(pixel, new Rectangle(rect.X, rect.Y, 2, rect.Height), border);
            sb.Draw(pixel, new Rectangle(rect.Right - 2, rect.Y, 2, rect.Height), border);

            float drawY = y + pad;
            for (int i = 0; i < lines.Count; i++)
            {
                Utils.DrawBorderStringFourWay(
                    sb,
                    font,
                    lines[i].Text,
                    x + pad,
                    drawY,
                    lines[i].Color,
                    Color.Black,
                    Vector2.Zero,
                    scale);
                drawY += lineHeight;
            }

            return true;
        }
    }
}
