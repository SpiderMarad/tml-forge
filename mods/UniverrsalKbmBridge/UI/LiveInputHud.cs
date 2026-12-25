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
        public static bool Visible = true;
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
            float scale = cfg != null ? cfg.HudScale : 0.75f;
            float opacity = cfg != null ? cfg.HudOpacity : 0.78f;
            float posXRatio = cfg != null ? cfg.HudPositionX : 0.22f;
            float posYRatio = cfg != null ? cfg.HudPositionY : 0.02f;
            bool showLog = cfg == null || cfg.ShowEventLog;

            DynamicSpriteFont font = FontAssets.MouseText.Value;
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            if (font == null || pixel == null)
                return true;

            RawInputSnapshot s = RawInputCollector.Current;
            var lines = new List<(string Text, Color Color)>(18)
            {
                ($"[Universal KB/M Bridge v0.1]  Mode: {(s.UsingGamepad ? "GAMEPAD/TOUCH" : "PC MOUSE")}  UI:{(s.UsingGamepadUI ? "GP" : "M")}", new Color(56, 189, 248)),
                ($"Screen: {s.ScreenW}x{s.ScreenH} | Real: {s.RealScreenW}x{s.RealScreenH} | BackBuf: {s.BackBufferW}x{s.BackBufferH}", new Color(148, 163, 184)),
                ($"Mouse : ({s.MouseX},{s.MouseY}) d=({s.MouseDx:+0;-0;0},{s.MouseDy:+0;-0;0}) L:{(s.MouseLeft ? 1 : 0)} R:{(s.MouseRight ? 1 : 0)} M:{(s.MouseMiddle ? 1 : 0)}",
                    (s.MouseLeft || s.MouseRight) ? new Color(110, 231, 183) : Color.White),
                ($"Lock  : {(s.LockActiveRecently ? $"ACTIVE ({s.LastSetPosX},{s.LastSetPosY}) {s.SetPosCallsPerSec}/s" : "idle")}",
                    s.LockActiveRecently ? new Color(251, 146, 60) : new Color(148, 163, 184)),
                ($"Keys  : {s.PressedKeysSummary}", s.PressedKeysSummary != "none" ? new Color(253, 224, 71) : new Color(203, 213, 225)),
                (s.GamePadConnected
                    ? $"GP[{s.ActiveGamePadSlot}] : LS({s.LeftStick.X:0.00},{s.LeftStick.Y:0.00}) RS({s.RightStick.X:0.00},{s.RightStick.Y:0.00}) LT:{s.LeftTrigger:0.0} RT:{s.RightTrigger:0.0} [{s.GamePadButtonsSummary}]"
                    : "GP    : disconnected",
                    s.GamePadConnected ? new Color(253, 224, 71) : new Color(148, 163, 184)),
                ($"Touch : {(s.TouchApiAvailable ? $"conn={(s.TouchConnected ? 1 : 0)} n={s.TouchCount} [{s.TouchSummary}]" : "FNA TouchPanel unavailable")}",
                    s.TouchCount > 0 ? new Color(244, 114, 182) : new Color(148, 163, 184)),
                ($"Trigs : {s.TriggersSummary}", s.TriggersSummary != "none" ? new Color(125, 211, 252) : new Color(203, 213, 225)),
                ($"Ctrls : {s.PlayerControlsSummary}", s.PlayerControlsSummary != "none" ? new Color(216, 180, 254) : new Color(203, 213, 225)),
            };

            if (showLog)
            {
                lines.Add(("--- Recent Input Events (/kbmhud clear) ---", new Color(100, 116, 139)));
                long now = Stopwatch.GetTimestamp();
                IReadOnlyList<InputEventEntry> log = RawInputCollector.EventLog;
                if (log.Count == 0)
                {
                    lines.Add(("  (waiting for touch / button / stick input...)", new Color(148, 163, 184)));
                }
                else
                {
                    for (int i = 0; i < log.Count; i++)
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
