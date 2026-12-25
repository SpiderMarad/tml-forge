using System;
using System.Diagnostics;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameInput;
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
        private static bool _hooksRegistered;

        internal static bool IsLocked3D;
        internal static bool RealUseHeld;
        internal static bool RealInteractHeld;
        internal static bool RealJumpHeld;

        private static bool _hasPrev;
        private static int _prevX;
        private static int _prevY;
        private static bool _prevRawLeft;
        private static bool _prevRawRight;
        private static bool _prevUsingGamepad;
        private static int _graceFrames;
        private static bool _suppressAttackUntilRelease;
        private static long _lastCursorMoveTimestamp;
        private static long _lastMoveTimestamp;
        private static long _lastFrameTimestamp;

        public override void PostSetupContent()
        {
            if (_hooksRegistered)
                return;

            if (!ModLoader.TryGetMod("TerraVoxel", out Mod terraVoxel) || terraVoxel?.Code == null)
            {
                Logger.Info("TerraVoxelTouchFix: TerraVoxel not loaded; skipping hooks.");
                return;
            }

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

            try
            {
                Type voxelGameType = terraVoxel.Code.GetType("TerraVoxel.Core.VoxelGame");
                if (voxelGameType == null)
                {
                    Logger.Warn("TerraVoxelTouchFix: Could not find TerraVoxel.Core.VoxelGame.");
                    return;
                }

                MethodInfo readMouseMethod = voxelGameType.GetMethod("ReadMouse", flags);
                _cursorLockedField = voxelGameType.GetField("_cursorLocked", flags);
                _waitForReleaseField = voxelGameType.GetField("_waitForRelease", flags);

                if (readMouseMethod == null)
                {
                    Logger.Warn("TerraVoxelTouchFix: Could not find VoxelGame.ReadMouse.");
                    return;
                }

                MonoModHooks.Add(readMouseMethod, new HookReadMouseDelegate(Hook_ReadMouse));
                _hooksRegistered = true;
                Logger.Info("TerraVoxelTouchFix v0.6.0: Hooked TerraVoxel.Core.VoxelGame.ReadMouse.");
            }
            catch (Exception ex)
            {
                Logger.Error($"TerraVoxelTouchFix: Failed to hook VoxelGame.ReadMouse: {ex}");
            }

            // Capture Player.controlJump right before TerraVoxel.Core.VoxelPlayer.SetControls clears it
            try
            {
                Type voxelPlayerType = terraVoxel.Code.GetType("TerraVoxel.Core.VoxelPlayer");
                MethodInfo setControlsMethod = voxelPlayerType?.GetMethod("SetControls", flags, null, Type.EmptyTypes, null);
                if (setControlsMethod != null)
                {
                    MonoModHooks.Add(setControlsMethod, new Action<Action<ModPlayer>, ModPlayer>(Hook_VoxelPlayerSetControls));
                    Logger.Info("TerraVoxelTouchFix v0.6.0: Hooked TerraVoxel.Core.VoxelPlayer.SetControls for clean Jump capture.");
                }
            }
            catch (Exception ex)
            {
                Logger.Warn($"TerraVoxelTouchFix: Optional VoxelPlayer.SetControls hook skipped: {ex}");
            }
        }

        public override void Unload()
        {
            _hooksRegistered = false;
            _cursorLockedField = null;
            _waitForReleaseField = null;
            ResetAll();
        }

        internal static void ResetAll()
        {
            IsLocked3D = false;
            RealUseHeld = false;
            RealInteractHeld = false;
            RealJumpHeld = false;
            ResetTracking();
        }

        private static void ResetTracking()
        {
            _hasPrev = false;
            _prevRawLeft = false;
            _prevRawRight = false;
            _graceFrames = 0;
            _suppressAttackUntilRelease = false;
            _lastCursorMoveTimestamp = 0;
            _lastMoveTimestamp = 0;
            _lastFrameTimestamp = 0;
        }

        internal static bool IsUiOpen()
        {
            return Main.gameMenu
                || Main.playerInventory
                || Main.ingameOptionsWindow
                || Main.InGameUI?.IsVisible == true
                || Main.drawingPlayerChat
                || PlayerInput.WritingText;
        }

        internal static bool IsGamepadJumpPressed()
        {
            try
            {
                GamePadState gp = GamePad.GetState(PlayerIndex.One);
                return gp.Buttons.A == ButtonState.Pressed || gp.Triggers.Left > 0.4f;
            }
            catch
            {
                return false;
            }
        }

        internal static bool IsGamepadUsePressed()
        {
            try
            {
                return GamePad.GetState(PlayerIndex.One).Triggers.Right > 0.35f;
            }
            catch
            {
                return false;
            }
        }

        internal static bool IsGamepadInteractPressed()
        {
            try
            {
                return GamePad.GetState(PlayerIndex.One).Buttons.B == ButtonState.Pressed;
            }
            catch
            {
                return false;
            }
        }

        private static void Hook_VoxelPlayerSetControls(Action<ModPlayer> orig, ModPlayer self)
        {
            // Read controlJump set by tML Pocket Launcher's touch Jump button BEFORE VoxelPlayer zeroes it
            if (self?.Player != null && self.Player.whoAmI == Main.myPlayer && !IsUiOpen())
            {
                if (self.Player.controlJump)
                    RealJumpHeld = true;
            }

            orig(self);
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
            bool uiOpen = IsUiOpen();

            if (cfg == null || !cfg.EnableTouchCameraFix || !wantLock || uiOpen)
            {
                IsLocked3D = false;
                ResetTracking();
                orig(self, device, wantLock, out lookX, out lookY, out leftDown, out rightDown);
                return;
            }

            IsLocked3D = true;
            lookX = 0f;
            lookY = 0f;

            // Deliver clean, loop-free Jump state right before VoxelGame.Frame reads Triggers.Current.Jump
            if (cfg.BridgeJumpButton)
                PlayerInput.Triggers.Current.Jump = RealJumpHeld;

            MouseState state = Mouse.GetState();
            bool rawScreenTouch = state.LeftButton == ButtonState.Pressed;
            bool rawRight = state.RightButton == ButtonState.Pressed;

            bool wasLocked = _cursorLockedField != null && (bool)(_cursorLockedField.GetValue(self) ?? false);
            long now = Stopwatch.GetTimestamp();
            bool cursorMoved = false;

            if (!wasLocked)
            {
                _cursorLockedField?.SetValue(self, true);
                _waitForReleaseField?.SetValue(self, true);
                _prevX = state.X;
                _prevY = state.Y;
                _prevRawLeft = rawScreenTouch;
                _prevRawRight = rawRight;
                _prevUsingGamepad = PlayerInput.UsingGamepad;
                _hasPrev = true;
                _graceFrames = 5;
                _suppressAttackUntilRelease = true;
                _lastCursorMoveTimestamp = now;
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

                bool gamepadNow = PlayerInput.UsingGamepad;
                bool modeFlipped = gamepadNow != _prevUsingGamepad;
                bool touchEdgeChanged = rawScreenTouch != _prevRawLeft || rawRight != _prevRawRight;
                _prevUsingGamepad = gamepadNow;
                _prevRawLeft = rawScreenTouch;
                _prevRawRight = rawRight;

                int rawDx = 0;
                int rawDy = 0;

                if (!_hasPrev || modeFlipped || touchEdgeChanged)
                {
                    if (_hasPrev && (state.X != _prevX || state.Y != _prevY))
                        cursorMoved = true;

                    _prevX = state.X;
                    _prevY = state.Y;
                    _hasPrev = true;
                    _lastMoveTimestamp = now;
                    _graceFrames = Math.Max(_graceFrames, modeFlipped ? 6 : 3);
                }
                else
                {
                    rawDx = state.X - _prevX;
                    rawDy = state.Y - _prevY;
                    _prevX = state.X;
                    _prevY = state.Y;

                    if (rawDx != 0 || rawDy != 0)
                    {
                        cursorMoved = true;

                        double idleMs = _lastMoveTimestamp > 0
                            ? (now - _lastMoveTimestamp) * 1000.0 / Stopwatch.Frequency
                            : 0.0;
                        _lastMoveTimestamp = now;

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
                        // Ignore if no gamepad slot is active
                    }
                }

                lookX = Math.Clamp(finalX, -cfg.MaxTurnPixelsPerFrame, cfg.MaxTurnPixelsPerFrame);
                lookY = Math.Clamp(finalY, -cfg.MaxTurnPixelsPerFrame, cfg.MaxTurnPixelsPerFrame);
            }

            if (cursorMoved)
                _lastCursorMoveTimestamp = now;

            double msSinceCursorMove = _lastCursorMoveTimestamp > 0
                ? (now - _lastCursorMoveTimestamp) * 1000.0 / Stopwatch.Frequency
                : 9999.0;
            bool recentlyDragged = msSinceCursorMove < cfg.DragAttackSuppressMs;

            // Any empty-screen touch or drag locks out attacking until finger lifts completely
            bool anyLeftSignal = rawScreenTouch || RealUseHeld || PlayerInput.Triggers.Current.MouseLeft;
            if (cursorMoved || (!cfg.OnlyBlockAttackWhileDragging && rawScreenTouch))
                _suppressAttackUntilRelease = true;
            else if (!anyLeftSignal)
                _suppressAttackUntilRelease = false;

            if (cfg.BlockScreenTouchAttack)
            {
                bool blockedByScreenDrag = _suppressAttackUntilRelease
                    || recentlyDragged
                    || (!cfg.OnlyBlockAttackWhileDragging && rawScreenTouch);

                bool overlayUseDown = RealUseHeld || IsGamepadUsePressed();
                leftDown = !blockedByScreenDrag && overlayUseDown;

                rightDown = rawRight
                    || RealInteractHeld
                    || IsGamepadInteractPressed();
            }
            else
            {
                leftDown = rawScreenTouch || RealUseHeld || IsGamepadUsePressed();
                rightDown = rawRight || RealInteractHeld || IsGamepadInteractPressed();
            }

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

    public class TouchInputBridgeSystem : ModSystem
    {
        public override void PostUpdateInput()
        {
            if (TerraVoxelTouchFix.IsUiOpen())
            {
                TerraVoxelTouchFix.IsLocked3D = false;
                TerraVoxelTouchFix.RealUseHeld = false;
                TerraVoxelTouchFix.RealInteractHeld = false;
                TerraVoxelTouchFix.RealJumpHeld = false;
                return;
            }

            // Read ONLY fresh PlayerInput/GamePad state — NEVER read LocalPlayer.controlUseItem back
            TerraVoxelTouchFix.RealUseHeld = PlayerInput.Triggers.Current.MouseLeft;
            TerraVoxelTouchFix.RealInteractHeld = PlayerInput.Triggers.Current.MouseRight;

            // Fresh Jump state for THIS tick only (no Keys.Space injection = zero infinite jump loop)
            TerraVoxelTouchFix.RealJumpHeld = PlayerInput.Triggers.Current.Jump
                || PlayerInput.Triggers.JustPressed.Jump
                || TerraVoxelTouchFix.IsGamepadJumpPressed();
        }

        public override void OnWorldUnload()
        {
            TerraVoxelTouchFix.ResetAll();
        }
    }
}
