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
        private static bool _readMouseHooked;

        internal static bool IsLocked3D;
        internal static bool TouchUseHeld;
        internal static bool TouchInteractHeld;
        internal static int JumpLatchFrames;

        private static bool _hasPrev;
        private static int _prevX;
        private static int _prevY;
        private static bool _prevRawLeft;
        private static bool _prevRawRight;
        private static bool _prevUsingGamepad;
        private static int _graceFrames;
        private static int _screenTouchCooldown;
        private static long _lastMoveTimestamp;
        private static long _lastFrameTimestamp;

        public override void Load()
        {
            // NOTE: Intentionally do NOT hook Mouse.GetState() globally so tML Pocket Launcher's
            // Mobile HUD / Touch mode detection stays untouched.
            try
            {
                MethodInfo kbGetState0 = typeof(Keyboard).GetMethod(
                    nameof(Keyboard.GetState),
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    Type.EmptyTypes,
                    null);

                if (kbGetState0 != null)
                    MonoModHooks.Add(kbGetState0, new Func<Func<KeyboardState>, KeyboardState>(Hook_KeyboardGetState0));
            }
            catch (Exception ex)
            {
                Logger.Warn($"TerraVoxelTouchFix v0.5.0: Failed to hook Keyboard.GetState(): {ex}");
            }

            try
            {
                MethodInfo kbGetState1 = typeof(Keyboard).GetMethod(
                    nameof(Keyboard.GetState),
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    new[] { typeof(PlayerIndex) },
                    null);

                if (kbGetState1 != null)
                    MonoModHooks.Add(kbGetState1, new Func<Func<PlayerIndex, KeyboardState>, PlayerIndex, KeyboardState>(Hook_KeyboardGetState1));
            }
            catch (Exception ex)
            {
                Logger.Warn($"TerraVoxelTouchFix v0.5.0: Failed to hook Keyboard.GetState(PlayerIndex): {ex}");
            }
        }

        public override void PostSetupContent()
        {
            if (_readMouseHooked)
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
                _readMouseHooked = true;
                Logger.Info("TerraVoxelTouchFix v0.5.0: Hooked TerraVoxel.Core.VoxelGame.ReadMouse + Jump bridge.");
            }
            catch (Exception ex)
            {
                Logger.Error($"TerraVoxelTouchFix: Failed to hook VoxelGame.ReadMouse: {ex}");
            }
        }

        public override void Unload()
        {
            _readMouseHooked = false;
            _cursorLockedField = null;
            _waitForReleaseField = null;
            ResetAll();
        }

        internal static void ResetAll()
        {
            IsLocked3D = false;
            TouchUseHeld = false;
            TouchInteractHeld = false;
            JumpLatchFrames = 0;
            ResetTracking();
        }

        private static void ResetTracking()
        {
            _hasPrev = false;
            _prevRawLeft = false;
            _prevRawRight = false;
            _graceFrames = 0;
            _screenTouchCooldown = 0;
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

        internal static KeyboardState InjectSpaceIfJumping(KeyboardState raw)
        {
            var cfg = ModContent.GetInstance<TouchCameraConfig>();
            if (!IsLocked3D || cfg == null || !cfg.EnableTouchCameraFix || !cfg.BridgeJumpToSpaceKey || IsUiOpen())
                return raw;

            bool jumpActive = JumpLatchFrames > 0
                || PlayerInput.Triggers.Current.Jump
                || PlayerInput.Triggers.JustPressed.Jump
                || (Main.LocalPlayer != null && Main.LocalPlayer.controlJump)
                || IsGamepadJumpPressed();

            if (!jumpActive || raw.IsKeyDown(Keys.Space))
                return raw;

            Keys[] pressed = raw.GetPressedKeys();
            Keys[] combined = new Keys[pressed.Length + 1];
            Array.Copy(pressed, combined, pressed.Length);
            combined[pressed.Length] = Keys.Space;
            return new KeyboardState(combined);
        }

        private static KeyboardState Hook_KeyboardGetState0(Func<KeyboardState> orig)
        {
            return InjectSpaceIfJumping(orig());
        }

        private static KeyboardState Hook_KeyboardGetState1(Func<PlayerIndex, KeyboardState> orig, PlayerIndex index)
        {
            return InjectSpaceIfJumping(orig(index));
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

        private static bool IsGamepadUsePressed()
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

        private static bool IsGamepadInteractPressed()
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

            MouseState state = Mouse.GetState();
            bool rawScreenTouch = state.LeftButton == ButtonState.Pressed;
            bool rawRight = state.RightButton == ButtonState.Pressed;

            if (rawScreenTouch)
                _screenTouchCooldown = 4;
            else if (_screenTouchCooldown > 0)
                _screenTouchCooldown--;

            if (cfg.BlockScreenTouchAttack)
            {
                // Empty-screen drags set rawScreenTouch=true AND mirror into MouseLeft.
                // Dedicated overlay button-UseItem sets MouseLeft/controlUseItem WITHOUT rawScreenTouch.
                bool allowOverlayAttack = !rawScreenTouch && _screenTouchCooldown == 0;
                leftDown = allowOverlayAttack && (
                    TouchUseHeld
                    || PlayerInput.Triggers.Current.MouseLeft
                    || (Main.LocalPlayer != null && Main.LocalPlayer.controlUseItem)
                    || IsGamepadUsePressed());

                rightDown = rawRight
                    || TouchInteractHeld
                    || PlayerInput.Triggers.Current.MouseRight
                    || (Main.LocalPlayer != null && Main.LocalPlayer.controlUseTile)
                    || IsGamepadInteractPressed();
            }
            else
            {
                leftDown = rawScreenTouch || TouchUseHeld || PlayerInput.Triggers.Current.MouseLeft;
                rightDown = rawRight || TouchInteractHeld || PlayerInput.Triggers.Current.MouseRight;
            }

            bool wasLocked = _cursorLockedField != null && (bool)(_cursorLockedField.GetValue(self) ?? false);
            long now = Stopwatch.GetTimestamp();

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
                TerraVoxelTouchFix.TouchUseHeld = false;
                TerraVoxelTouchFix.TouchInteractHeld = false;
                TerraVoxelTouchFix.JumpLatchFrames = 0;
                return;
            }

            TerraVoxelTouchFix.TouchUseHeld = PlayerInput.Triggers.Current.MouseLeft
                || (Main.LocalPlayer != null && Main.LocalPlayer.controlUseItem);

            TerraVoxelTouchFix.TouchInteractHeld = PlayerInput.Triggers.Current.MouseRight
                || (Main.LocalPlayer != null && Main.LocalPlayer.controlUseTile);

            bool jumpSignal = PlayerInput.Triggers.Current.Jump
                || PlayerInput.Triggers.JustPressed.Jump
                || (Main.LocalPlayer != null && Main.LocalPlayer.controlJump)
                || TerraVoxelTouchFix.IsGamepadJumpPressed();

            if (jumpSignal)
                TerraVoxelTouchFix.JumpLatchFrames = 4;
            else if (TerraVoxelTouchFix.JumpLatchFrames > 0)
                TerraVoxelTouchFix.JumpLatchFrames--;

            if (TerraVoxelTouchFix.JumpLatchFrames > 0 && TerraVoxelTouchFix.IsLocked3D)
            {
                PlayerInput.Triggers.Current.Jump = true;
                Main.keyState = TerraVoxelTouchFix.InjectSpaceIfJumping(Main.keyState);
            }
        }

        public override void OnWorldUnload()
        {
            TerraVoxelTouchFix.ResetAll();
        }
    }

    public class TouchJumpBridgePlayer : ModPlayer
    {
        public override void SetControls()
        {
            if (Player.whoAmI != Main.myPlayer || TerraVoxelTouchFix.IsUiOpen())
                return;

            if (Player.controlJump || PlayerInput.Triggers.Current.Jump)
                TerraVoxelTouchFix.JumpLatchFrames = 4;
        }

        public override void PreUpdateMovement()
        {
            if (Player.whoAmI != Main.myPlayer || TerraVoxelTouchFix.IsUiOpen())
                return;

            if (Player.controlJump)
            {
                TerraVoxelTouchFix.JumpLatchFrames = 4;
                PlayerInput.Triggers.Current.Jump = true;
                Main.keyState = TerraVoxelTouchFix.InjectSpaceIfJumping(Main.keyState);
            }
        }
    }
}
