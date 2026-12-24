using System;
using System.Reflection;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.ModLoader;

namespace TerraVoxelTouchFix
{
    public class TerraVoxelTouchFix : Mod
    {
        private static bool _hasPrevRaw;
        private static int _prevRawX;
        private static int _prevRawY;
        private static int _recenterX;
        private static int _recenterY;
        private static int _recenterActiveTicks;
        private static uint _lastProcessedUpdateCount = uint.MaxValue;
        private static MouseState _cachedSyntheticState;

        public override void Load()
        {
            try
            {
                MethodInfo setPos = typeof(Mouse).GetMethod(nameof(Mouse.SetPosition), BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(int), typeof(int) }, null);
                MethodInfo getSt = typeof(Mouse).GetMethod(nameof(Mouse.GetState), BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                if (setPos != null) MonoModHooks.Add(setPos, Hook_MouseSetPosition);
                if (getSt != null) MonoModHooks.Add(getSt, Hook_MouseGetState);
                Logger.Info("TerraVoxelTouchFix hooks registered.");
            }
            catch (Exception ex) { Logger.Warn($"Hook error: {ex}"); }
        }

        public override void Unload() { _hasPrevRaw = false; _recenterActiveTicks = 0; _lastProcessedUpdateCount = uint.MaxValue; }

        private static bool ShouldFilterCamera()
        {
            var cfg = ModContent.GetInstance<TouchCameraConfig>();
            if (cfg == null || !cfg.EnableTouchCameraFix) return false;
            if (Main.gameMenu || Main.playerInventory || Main.ingameOptionsWindow || Main.InGameUI?.IsVisible == true) { _hasPrevRaw = false; return false; }
            return _recenterActiveTicks > 0 || cfg.ForceRelativeMode;
        }

        private static void Hook_MouseSetPosition(Action<int, int> orig, int x, int y)
        {
            var cfg = ModContent.GetInstance<TouchCameraConfig>();
            if (cfg != null && cfg.EnableTouchCameraFix && !Main.gameMenu && !Main.playerInventory) { _recenterX = x; _recenterY = y; _recenterActiveTicks = 12; return; }
            orig(x, y);
        }

        private static MouseState Hook_MouseGetState(Func<MouseState> orig)
        {
            MouseState raw = orig();
            if (!ShouldFilterCamera()) { _prevRawX = raw.X; _prevRawY = raw.Y; _hasPrevRaw = true; return raw; }
            if (Main.GameUpdateCount == _lastProcessedUpdateCount) return _cachedSyntheticState;
            _lastProcessedUpdateCount = Main.GameUpdateCount;
            if (_recenterActiveTicks > 0) _recenterActiveTicks--;
            var cfg = ModContent.GetInstance<TouchCameraConfig>();
            int cx = _recenterX > 0 ? _recenterX : Main.screenWidth / 2;
            int cy = _recenterY > 0 ? _recenterY : Main.screenHeight / 2;
            if (!_hasPrevRaw) { _prevRawX = raw.X; _prevRawY = raw.Y; _hasPrevRaw = true; return _cachedSyntheticState = new MouseState(cx, cy, raw.ScrollWheelValue, raw.LeftButton, raw.MiddleButton, raw.RightButton, raw.XButton1, raw.XButton2); }
            int dx = raw.X - _prevRawX, dy = raw.Y - _prevRawY; _prevRawX = raw.X; _prevRawY = raw.Y;
            if (Math.Abs(dx) > cfg.IgnoreJumpThresholdPixels || Math.Abs(dy) > cfg.IgnoreJumpThresholdPixels) { dx = 0; dy = 0; }
            if (cfg.InvertY) dy = -dy;
            dx = Math.Clamp((int)Math.Round(dx * cfg.TouchSensitivity), -cfg.MaxTurnPixelsPerFrame, cfg.MaxTurnPixelsPerFrame);
            dy = Math.Clamp((int)Math.Round(dy * cfg.TouchSensitivity), -cfg.MaxTurnPixelsPerFrame, cfg.MaxTurnPixelsPerFrame);
            return _cachedSyntheticState = new MouseState(cx + dx, cy + dy, raw.ScrollWheelValue, raw.LeftButton, raw.MiddleButton, raw.RightButton, raw.XButton1, raw.XButton2);
        }
    }
}
