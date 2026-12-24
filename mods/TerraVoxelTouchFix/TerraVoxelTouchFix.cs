using System;
using System.Diagnostics;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameInput;
using Terraria.ModLoader;

namespace TerraVoxelTouchFix
{
    public class TerraVoxelTouchFix : Mod
    {
        internal static bool HasPrevRaw;
        internal static int PrevRawX;
        internal static int PrevRawY;
        internal static ButtonState PrevLeft;
        internal static ButtonState PrevRight;
        internal static bool PrevUsingGamepad;
        internal static long LastRawMoveTimestamp;

        internal static int RecenterX;
        internal static int RecenterY;
        internal static int RecenterActiveTicks;
        internal static int GraceTicksRemaining;

        internal static float PendingDx;
        internal static float PendingDy;
        internal static uint LastSampledTick = uint.MaxValue;

        public override void Load()
        {
            try
            {
                MethodInfo setPosMethod = typeof(Mouse).GetMethod(
                    nameof(Mouse.SetPosition),
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    new[] { typeof(int), typeof(int) },
                    null
                );

                MethodInfo getStateMethod = typeof(Mouse).GetMethod(
                    nameof(Mouse.GetState),
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    Type.EmptyTypes,
                    null
                );

                if (setPosMethod != null)
                    MonoModHooks.Add(setPosMethod, Hook_MouseSetPosition);

                if (getStateMethod != null)
                    MonoModHooks.Add(getStateMethod, Hook_MouseGetState);

                Logger.Info("TerraVoxelTouchFix v0.2.0 hooks registered.");
            }
            catch (Exception ex)
            {
                Logger.Warn($"TerraVoxelTouchFix failed to hook Mouse methods: {ex}");
            }
        }

        public override void Unload()
        {
            HasPrevRaw = false;
            RecenterActiveTicks = 0;
            GraceTicksRemaining = 0;
            PendingDx = 0f;
            PendingDy = 0f;
            LastSampledTick = uint.MaxValue;
            LastRawMoveTimestamp = 0;
        }

        internal static int GetRealWidth()
        {
            return PlayerInput.RealScreenWidth > 0 ? PlayerInput.RealScreenWidth : Main.screenWidth;
        }

        internal static int GetRealHeight()
        {
            return PlayerInput.RealScreenHeight > 0 ? PlayerInput.RealScreenHeight : Main.screenHeight;
        }

        internal static bool IsUiOpen()
        {
            return Main.gameMenu
                || Main.playerInventory
                || Main.ingameOptionsWindow
                || Main.InGameUI?.IsVisible == true
                || Main.drawingPlayerChat;
        }

        internal static bool ShouldFilterCamera(out TouchCameraConfig cfg)
        {
            cfg = ModContent.GetInstance<TouchCameraConfig>();
            if (cfg == null || !cfg.EnableTouchCameraFix)
                return false;

            if (IsUiOpen())
            {
                HasPrevRaw = false;
                PendingDx = 0f;
                PendingDy = 0f;
                return false;
            }

            return RecenterActiveTicks > 0 || cfg.ForceRelativeMode;
        }

        private static void Hook_MouseSetPosition(Action<int, int> orig, int x, int y)
        {
            var cfg = ModContent.GetInstance<TouchCameraConfig>();
            if (cfg != null && cfg.EnableTouchCameraFix && !IsUiOpen())
            {
                RecenterX = x;
                RecenterY = y;
                RecenterActiveTicks = 15;

                // TerraVoxel just consumed the mouse delta and requested recenter:
                // zero pending deltas immediately so extra calls in the same tick see (0, 0).
                PendingDx = 0f;
                PendingDy = 0f;
                return;
            }

            orig(x, y);
        }

        private static MouseState Hook_MouseGetState(Func<MouseState> orig)
        {
            MouseState raw = orig();

            if (!ShouldFilterCamera(out TouchCameraConfig cfg))
            {
                PrevRawX = raw.X;
                PrevRawY = raw.Y;
                PrevLeft = raw.LeftButton;
                PrevRight = raw.RightButton;
                HasPrevRaw = true;
                return raw;
            }

            int realW = GetRealWidth();
            int realH = GetRealHeight();
            int centerX = RecenterX > 0 ? RecenterX : realW / 2;
            int centerY = RecenterY > 0 ? RecenterY : realH / 2;

            // Sample physical input once per game tick to prevent 90/120Hz delta multiplication
            if (Main.GameUpdateCount != LastSampledTick)
            {
                LastSampledTick = Main.GameUpdateCount;

                if (RecenterActiveTicks == 0)
                {
                    PendingDx = 0f;
                    PendingDy = 0f;
                }

                if (RecenterActiveTicks > 0)
                    RecenterActiveTicks--;

                bool gamepadMode = PlayerInput.UsingGamepad;
                bool modeFlipped = gamepadMode != PrevUsingGamepad;
                bool buttonFlipped = raw.LeftButton != PrevLeft || raw.RightButton != PrevRight;

                PrevUsingGamepad = gamepadMode;
                PrevLeft = raw.LeftButton;
                PrevRight = raw.RightButton;

                long nowTicks = Stopwatch.GetTimestamp();

                if (!HasPrevRaw || modeFlipped || buttonFlipped)
                {
                    PrevRawX = raw.X;
                    PrevRawY = raw.Y;
                    HasPrevRaw = true;
                    LastRawMoveTimestamp = nowTicks;
                    GraceTicksRemaining = Math.Max(GraceTicksRemaining, cfg.TransitionGraceTicks);
                    PendingDx = 0f;
                    PendingDy = 0f;
                }
                else
                {
                    int rawDx = raw.X - PrevRawX;
                    int rawDy = raw.Y - PrevRawY;
                    PrevRawX = raw.X;
                    PrevRawY = raw.Y;

                    bool moved = rawDx != 0 || rawDy != 0;
                    if (moved)
                    {
                        double idleMs = LastRawMoveTimestamp > 0
                            ? (nowTicks - LastRawMoveTimestamp) * 1000.0 / Stopwatch.Frequency
                            : 0.0;
                        LastRawMoveTimestamp = nowTicks;

                        // First frame after lifting finger for > TouchResetIdleMs is a new touch-down: drop jump
                        if (idleMs > cfg.TouchResetIdleMs)
                        {
                            rawDx = 0;
                            rawDy = 0;
                        }
                    }

                    if (GraceTicksRemaining > 0)
                    {
                        GraceTicksRemaining--;
                        rawDx = 0;
                        rawDy = 0;
                    }

                    // Ignore multi-touch events from the left-side movement stick & hotbar zone
                    if (cfg.RightSideDragOnly && raw.X < (int)(realW * 0.45f))
                    {
                        rawDx = 0;
                        rawDy = 0;
                    }

                    // Drop single-frame teleports when touching a new screen spot or HUD button
                    if (Math.Abs(rawDx) > cfg.IgnoreJumpThresholdPixels || Math.Abs(rawDy) > cfg.IgnoreJumpThresholdPixels)
                    {
                        rawDx = 0;
                        rawDy = 0;
                        GraceTicksRemaining = Math.Max(GraceTicksRemaining, 2);
                    }

                    // Filter 1px micro-jitter on touchscreens
                    if (Math.Abs(rawDx) <= 1) rawDx = 0;
                    if (Math.Abs(rawDy) <= 1) rawDy = 0;

                    if (cfg.InvertY)
                        rawDy = -rawDy;

                    float addX = rawDx * cfg.TouchSensitivity;
                    float addY = rawDy * cfg.TouchSensitivity * cfg.VerticalSensitivityMultiplier;

                    // Map Android virtual right stick into smooth 3D camera look when not dragging
                    if (cfg.EnableRightStickLook && rawDx == 0 && rawDy == 0)
                    {
                        try
                        {
                            GamePadState gp = GamePad.GetState(PlayerIndex.One);
                            Vector2 stick = gp.ThumbSticks.Right;
                            const float deadzone = 0.16f;
                            if (Math.Abs(stick.X) > deadzone)
                                addX += stick.X * cfg.RightStickSensitivity;
                            if (Math.Abs(stick.Y) > deadzone)
                            {
                                float sy = -stick.Y * cfg.RightStickSensitivity * cfg.VerticalSensitivityMultiplier;
                                addY += cfg.InvertY ? -sy : sy;
                            }
                        }
                        catch
                        {
                            // Ignore if no active GamePad slot on this device
                        }
                    }

                    PendingDx = Math.Clamp(PendingDx + addX, -cfg.MaxTurnPixelsPerFrame, cfg.MaxTurnPixelsPerFrame);
                    PendingDy = Math.Clamp(PendingDy + addY, -cfg.MaxTurnPixelsPerFrame, cfg.MaxTurnPixelsPerFrame);
                }
            }

            int outX = centerX + (int)Math.Round(PendingDx);
            int outY = centerY + (int)Math.Round(PendingDy);

            return new MouseState(
                outX,
                outY,
                raw.ScrollWheelValue,
                raw.LeftButton,
                raw.MiddleButton,
                raw.RightButton,
                raw.XButton1,
                raw.XButton2
            );
        }
    }

    public class TouchCameraSystem : ModSystem
    {
        public override void PostUpdateInput()
        {
            if (!TerraVoxelTouchFix.ShouldFilterCamera(out TouchCameraConfig cfg))
                return;

            if (cfg.Lock2DCursorToCenter)
            {
                int cx = Main.screenWidth / 2;
                int cy = Main.screenHeight / 2;
                Main.mouseX = cx;
                Main.mouseY = cy;
                Main.lastMouseX = cx;
                Main.lastMouseY = cy;
                PlayerInput.MouseX = TerraVoxelTouchFix.RecenterX > 0 ? TerraVoxelTouchFix.RecenterX : TerraVoxelTouchFix.GetRealWidth() / 2;
                PlayerInput.MouseY = TerraVoxelTouchFix.RecenterY > 0 ? TerraVoxelTouchFix.RecenterY : TerraVoxelTouchFix.GetRealHeight() / 2;
            }
        }
    }
}
