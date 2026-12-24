using System;
using System.Diagnostics;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.ModLoader;

namespace TerraVoxelTouchFix
{
    public class TerraVoxelTouchFix : Mod
    {
        private delegate void OrigReadMouse(
            object self,
            GraphicsDevice device,
            bool wantLock,
            out float lookX,
            out float lookY,
            out bool leftDown,
            out bool rightDown);

        private delegate void HookReadMouseDelegate(
            OrigReadMouse orig,
            object self,
            GraphicsDevice device,
            bool wantLock,
            out float lookX,
            out float lookY,
            out bool leftDown,
            out bool rightDown);

        private static FieldInfo _cursorLockedField;
        private static FieldInfo _waitForReleaseField;
        private static bool _hookRegistered;

        private static bool _hasPrev;
        private static int _prevX;
        private static int _prevY;
        private static bool _prevLeft;
        private static bool _prevRight;
        private static int _graceFrames;
        private static long _lastMoveTimestamp;
        private static long _lastFrameTimestamp;

        public override void PostSetupContent()
        {
            if (_hookRegistered)
                return;

            if (!ModLoader.TryGetMod("TerraVoxel", out Mod terraVoxel) || terraVoxel?.Code == null)
            {
                Logger.Info("TerraVoxelTouchFix: TerraVoxel not loaded; skipping ReadMouse hook.");
                return;
            }

            try
            {
                Type voxelGameType = terraVoxel.Code.GetType("TerraVoxel.Core.VoxelGame");
                if (voxelGameType == null)
                {
                    Logger.Warn("TerraVoxelTouchFix: Could not find TerraVoxel.Core.VoxelGame.");
                    return;
                }

                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                MethodInfo readMouseMethod = voxelGameType.GetMethod("ReadMouse", flags);
                _cursorLockedField = voxelGameType.GetField("_cursorLocked", flags);
                _waitForReleaseField = voxelGameType.GetField("_waitForRelease", flags);

                if (readMouseMethod == null)
                {
                    Logger.Warn("TerraVoxelTouchFix: Could not find VoxelGame.ReadMouse.");
                    return;
                }

                MonoModHooks.Add(readMouseMethod, new HookReadMouseDelegate(Hook_ReadMouse));
                _hookRegistered = true;
                Logger.Info("TerraVoxelTouchFix v0.3.0: Directly hooked TerraVoxel.Core.VoxelGame.ReadMouse.");
            }
            catch (Exception ex)
            {
                Logger.Error($"TerraVoxelTouchFix: Failed to hook VoxelGame.ReadMouse: {ex}");
            }
        }

        public override void Unload()
        {
            _hookRegistered = false;
            _cursorLockedField = null;
            _waitForReleaseField = null;
            ResetTracking();
        }

        private static void ResetTracking()
        {
            _hasPrev = false;
            _graceFrames = 0;
            _lastMoveTimestamp = 0;
            _lastFrameTimestamp = 0;
        }

        private static void Hook_ReadMouse(
            OrigReadMouse orig,
            object self,
            GraphicsDevice device,
            bool wantLock,
            out float lookX,
            out float lookY,
            out bool leftDown,
            out bool rightDown)
        {
            var cfg = ModContent.GetInstance<TouchCameraConfig>();

            // Pass through untouched when disabled or in menus / free-cursor mode
            if (cfg == null || !cfg.EnableTouchCameraFix || !wantLock)
            {
                ResetTracking();
                orig(self, device, wantLock, out lookX, out lookY, out leftDown, out rightDown);
                return;
            }

            lookX = 0f;
            lookY = 0f;

            MouseState state = Mouse.GetState();
            leftDown = state.LeftButton == ButtonState.Pressed;
            rightDown = state.RightButton == ButtonState.Pressed;

            bool wasLocked = _cursorLockedField != null && (bool)(_cursorLockedField.GetValue(self) ?? false);
            long now = Stopwatch.GetTimestamp();

            if (!wasLocked)
            {
                _cursorLockedField?.SetValue(self, true);
                _waitForReleaseField?.SetValue(self, true);
                _prevX = state.X;
                _prevY = state.Y;
                _prevLeft = leftDown;
                _prevRight = rightDown;
                _hasPrev = true;
                _graceFrames = 4;
                _lastMoveTimestamp = now;
                _lastFrameTimestamp = now;
            }
            else
            {
                float dtScale = 1f;
                if (_lastFrameTimestamp > 0)
                {
                    double dtMs = (now - _lastFrameTimestamp) * 1000.0 / Stopwatch.Frequency;
                    dtScale = (float)Math.Clamp(dtMs / 16.6667, 0.25, 2.5);
                }
                _lastFrameTimestamp = now;

                bool buttonChanged = leftDown != _prevLeft || rightDown != _prevRight;
                _prevLeft = leftDown;
                _prevRight = rightDown;

                int rawDx = 0;
                int rawDy = 0;

                if (!_hasPrev || buttonChanged)
                {
                    _prevX = state.X;
                    _prevY = state.Y;
                    _hasPrev = true;
                    _lastMoveTimestamp = now;
                    _graceFrames = Math.Max(_graceFrames, 3);
                }
                else
                {
                    rawDx = state.X - _prevX;
                    rawDy = state.Y - _prevY;
                    _prevX = state.X;
                    _prevY = state.Y;

                    if (rawDx != 0 || rawDy != 0)
                    {
                        double idleMs = _lastMoveTimestamp > 0
                            ? (now - _lastMoveTimestamp) * 1000.0 / Stopwatch.Frequency
                            : 0.0;
                        _lastMoveTimestamp = now;

                        // Drop the jump when a finger lifts and touches down somewhere new
                        if (idleMs > cfg.TouchResetIdleMs)
                        {
                            rawDx = 0;
                            rawDy = 0;
                        }
                    }

                    if (_graceFrames > 0)
                    {
                        _graceFrames--;
                        rawDx = 0;
                        rawDy = 0;
                    }

                    int backW = device?.PresentationParameters?.BackBufferWidth ?? Main.screenWidth;
                    if (cfg.LeftDeadZoneRatio > 0f && state.X < (int)(backW * cfg.LeftDeadZoneRatio))
                    {
                        rawDx = 0;
                        rawDy = 0;
                    }

                    if (Math.Abs(rawDx) > cfg.IgnoreJumpThresholdPixels || Math.Abs(rawDy) > cfg.IgnoreJumpThresholdPixels)
                    {
                        rawDx = 0;
                        rawDy = 0;
                        _graceFrames = Math.Max(_graceFrames, 2);
                    }

                    if (Math.Abs(rawDx) <= 1) rawDx = 0;
                    if (Math.Abs(rawDy) <= 1) rawDy = 0;
                }

                float finalX = rawDx * cfg.TouchSensitivity;
                float finalY = rawDy * cfg.TouchSensitivity * cfg.VerticalSensitivityMultiplier;
                if (cfg.InvertY)
                    finalY = -finalY;

                // Optional smooth right-stick 3D camera rotation when not dragging
                if (cfg.EnableRightStickLook && rawDx == 0 && rawDy == 0)
                {
                    try
                    {
                        Vector2 stick = GamePad.GetState(PlayerIndex.One).ThumbSticks.Right;
                        const float deadzone = 0.16f;
                        if (Math.Abs(stick.X) > deadzone)
                            finalX += stick.X * cfg.RightStickSensitivity * dtScale;
                        if (Math.Abs(stick.Y) > deadzone)
                        {
                            float sy = -stick.Y * cfg.RightStickSensitivity * cfg.VerticalSensitivityMultiplier * dtScale;
                            finalY += cfg.InvertY ? -sy : sy;
                        }
                    }
                    catch
                    {
                        // Ignore if no gamepad state is present
                    }
                }

                lookX = Math.Clamp(finalX, -cfg.MaxTurnPixelsPerFrame, cfg.MaxTurnPixelsPerFrame);
                lookY = Math.Clamp(finalY, -cfg.MaxTurnPixelsPerFrame, cfg.MaxTurnPixelsPerFrame);
            }

            // Preserve TerraVoxel's release guard when entering locked 3D view
            bool waitForRelease = _waitForReleaseField != null && (bool)(_waitForReleaseField.GetValue(self) ?? false);
            if (waitForRelease)
            {
                if (!leftDown && !rightDown)
                    _waitForReleaseField?.SetValue(self, false);
                leftDown = false;
                rightDown = false;
            }
        }
    }
}
