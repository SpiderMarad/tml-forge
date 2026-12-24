using System;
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
            ResetState();
        }

        internal static void ResetState()
        {
            HasPrevRaw = false;
            RecenterActiveTicks = 0;
            GraceTicksRemaining = 0;
            PendingDx = 0f;
            PendingDy = 0f;
            LastSampledTick = uint.MaxValue;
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

                // TerraVoxel just read the mouse delta and asked to recenter:
                // consume pending delta so extra reads in the same tick see (0, 0).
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

            int centerX = RecenterX > 0 ? RecenterX : Main.screenWidth / 2;
            int centerY = RecenterY > 0 ? RecenterY : Main.screenHeight / 2;

            // Only sample raw mouse delta once per game tick to prevent 90/120Hz frame multiplication
            if (Main.GameUpdateCount != LastSampledTick)
            {
                LastSampledTick = Main.GameUpdateCount;

                // If SetPosition wasn't called last tick (e.g., ForceRelativeMode), clear stale delta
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

                if (!HasPrevRaw || modeFlipped || buttonFlipped)
                {
                    PrevRawX = raw.X;
                    PrevRawY = raw.Y;
                    HasPrevRaw = true;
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

                    if (GraceTicksRemaining > 0)
                    {
                        GraceTicksRemaining--;
                        rawDx = 0;
                        rawDy = 0;
                    }

                    // Ignore touches/teleports from the left-side movement stick & hotbar zone
                    if (cfg.RightSideDragOnly && raw.X < (int)(Main.screenWidth * 0.45f))
                    {
                        rawDx = 0;
                        rawDy = 0;
                    }

                    // Drop single-frame cursor teleports (lifting/placing finger or tapping HUD)
                    if (Math.Abs(rawDx) > cfg.IgnoreJumpThresholdPixels || Math.Abs(rawDy) > cfg.IgnoreJumpThresholdPixels)
                    {
                        rawDx = 0;
                        rawDy = 0;
                        GraceTicksRemaining = Math.Max(GraceTicksRemaining, 2);
                    }

                    if (cfg.InvertY)
                        rawDy = -rawDy;

                    float addX = rawDx * cfg.TouchSensitivity;
                    float addY = rawDy * cfg.TouchSensitivity;

                    // Optional smooth GamePad right-stick camera look when not dragging mouse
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
                                float sy = -stick.Y * cfg.RightStickSensitivity;
                                addY += cfg.InvertY ? -sy : sy;
                            }
                        }
                        catch
                        {
                            // Ignore if Android runtime has no active GamePad slot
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

            // Keep 2D cursor locked to center so off-center touch/gamepad cursors cannot drift 3D pitch
            if (cfg.Lock2DCursorToCenter)
            {
                int cx = TerraVoxelTouchFix.RecenterX > 0 ? TerraVoxelTouchFix.RecenterX : Main.screenWidth / 2;
                int cy = TerraVoxelTouchFix.RecenterY > 0 ? TerraVoxelTouchFix.RecenterY : Main.screenHeight / 2;
                Main.mouseX = cx;
                Main.mouseY = cy;
                Main.lastMouseX = cx;
                Main.lastMouseY = cy;
                PlayerInput.MouseX = cx;
                PlayerInput.MouseY = cy;
            }
        }
    }
}
