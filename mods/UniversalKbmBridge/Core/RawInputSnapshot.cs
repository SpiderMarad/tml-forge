using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace UniversalKbmBridge.Core
{
    public enum BridgeMode
    {
        Passthrough,
        MenuUi,
        RelativeLock,
        AbsoluteCursor
    }

    public enum FingerRole
    {
        Ignored,
        QuickDock,
        SensPanel,
        RadialWheel,
        CameraLook,
        LeftMoveZone,
        HotbarSlot,
        ButtonInventory,
        ButtonSettings,
        ButtonKeyboard,
        ButtonLeftClick,
        ButtonRightClick,
        ButtonJump,
        ButtonCrouch,
        CustomButton
    }

    public readonly struct TouchFinger
    {
        public readonly int Id;
        public readonly float X;
        public readonly float Y;
        public readonly float NormX;
        public readonly float NormY;
        public readonly string State;

        public TouchFinger(int id, float x, float y, float normX, float normY, string state)
        {
            Id = id;
            X = x;
            Y = y;
            NormX = normX;
            NormY = normY;
            State = state ?? string.Empty;
        }

        public bool IsReleased =>
            State.StartsWith("R", System.StringComparison.OrdinalIgnoreCase)
            || State.StartsWith("I", System.StringComparison.OrdinalIgnoreCase);

        public bool IsPressed =>
            State.StartsWith("P", System.StringComparison.OrdinalIgnoreCase);
    }

    public readonly struct InputEventEntry
    {
        public readonly long TimestampTicks;
        public readonly string Message;
        public readonly Color Color;

        public InputEventEntry(long timestampTicks, string message, Color color)
        {
            TimestampTicks = timestampTicks;
            Message = message;
            Color = color;
        }
    }

    public readonly struct NormRect
    {
        public readonly float X;
        public readonly float Y;
        public readonly float W;
        public readonly float H;

        public NormRect(float x, float y, float w, float h)
        {
            X = x;
            Y = y;
            W = w;
            H = h;
        }

        public bool Contains(float nx, float ny)
        {
            return nx >= X && nx <= X + W && ny >= Y && ny <= Y + H;
        }

        public Rectangle ToScreenRect(int screenW, int screenH)
        {
            return new Rectangle(
                (int)(X * screenW),
                (int)(Y * screenH),
                System.Math.Max(1, (int)(W * screenW)),
                System.Math.Max(1, (int)(H * screenH)));
        }
    }

    public sealed class VirtualKbmState
    {
        public BridgeMode Mode = BridgeMode.Passthrough;

        // Freezes camera and clicks completely during EDIT mode so dragging buttons never spins 3D camera
        public bool EditModeFreeze;

        // Emitted mouse buttons
        public bool MouseLeft;
        public bool MouseRight;
        public bool MouseMiddle;
        public int ScrollDeltaStep;

        // Emitted relative look (this poll)
        public float LookDeltaX;
        public float LookDeltaY;

        // Emitted absolute virtual cursor (when physical controller drives menus/2D)
        public bool VirtualCursorActive;
        public float VirtualCursorX;
        public float VirtualCursorY;

        // Emitted keyboard/trigger signals
        public bool KeyW;
        public bool KeyA;
        public bool KeyS;
        public bool KeyD;
        public bool KeySpace;
        public bool KeyCrouch;
        public bool KeyInteract;

        // Extra Terraria action triggers (bound via custom buttons)
        public bool TriggerGrapple;
        public bool TriggerMount;
        public bool TriggerHeal;
        public bool TriggerMana;
        public bool TriggerBuff;
        public bool TriggerSmartCursor;

        // Built-in Virtual WASD Joystick visual telemetry (normalized screen space)
        public bool JoystickActive;
        public float JoystickOriginNormX;
        public float JoystickOriginNormY;
        public float JoystickKnobX; // [-1..1]
        public float JoystickKnobY; // [-1..1]

        // Dynamic custom keys & auto-discovered ModKeybinds emitted from CustomButtons
        public readonly List<Keys> ExtraKeys = new List<Keys>(8);
        public readonly List<string> ExtraModKeybinds = new List<string>(4);
        public readonly List<int> ActiveCustomButtonIndices = new List<int>(8);
        public bool AutoMineLatched;

        // Visual feedback for virtual touch overlay
        public bool BtnInvActive;
        public bool BtnSettingsActive;
        public bool BtnKeyboardActive;
        public bool BtnMapCloseActive;
        public bool BtnMapZoomActive;
        public bool BtnInvHelperActive;
        public bool InvShiftHeld;
        public bool InvAltHeld;
        public Keys UiPulseKey = Keys.None;
        public bool BtnLeftActive;
        public bool BtnRightActive;
        public bool BtnJumpActive;
        public bool BtnCrouchActive;

        // Telemetry summary
        public string ActiveRolesSummary = "none";
        public bool TouchRecentlyActive;

        public void AddExtraKey(Keys key)
        {
            if (key != Keys.None && !ExtraKeys.Contains(key))
                ExtraKeys.Add(key);
        }

        public void AddModKeybind(string fullName)
        {
            if (!string.IsNullOrEmpty(fullName) && !ExtraModKeybinds.Contains(fullName))
                ExtraModKeybinds.Add(fullName);
        }

        public void MarkCustomActive(int idx)
        {
            if (idx >= 0 && !ActiveCustomButtonIndices.Contains(idx))
                ActiveCustomButtonIndices.Add(idx);
        }

        public bool IsCustomActive(int idx)
        {
            return ActiveCustomButtonIndices.Contains(idx);
        }

        public string BuildOutputSummary()
        {
            if (EditModeFreeze)
                return "EDIT-FREEZE (Camera Locked Safe)";

            char w = KeyW ? 'W' : '-';
            char a = KeyA ? 'A' : '-';
            char s = KeyS ? 'S' : '-';
            char d = KeyD ? 'D' : '-';
            string extra = ExtraKeys.Count > 0 ? $" +{string.Join(',', ExtraKeys)}" : "";
            return $"L:{(MouseLeft ? 1 : 0)} R:{(MouseRight ? 1 : 0)} M:{(MouseMiddle ? 1 : 0)} JMP:{(KeySpace ? 1 : 0)} CRCH:{(KeyCrouch ? 1 : 0)} {w}{a}{s}{d}{extra} d=({LookDeltaX:+0.0;-0.0;0.0},{LookDeltaY:+0.0;-0.0;0.0})";
        }
    }

    public sealed class RawInputSnapshot
    {
        public long TimestampTicks;
        public uint GameTick;
        public bool UiOpen;

        // Unhooked raw mouse & screen dimensions
        public int MouseX;
        public int MouseY;
        public int MouseDx;
        public int MouseDy;
        public int ScrollWheel;
        public bool MouseLeft;
        public bool MouseRight;
        public bool MouseMiddle;
        public int ScreenW;
        public int ScreenH;
        public int RealScreenW;
        public int RealScreenH;
        public int BackBufferW;
        public int BackBufferH;

        // Unhooked raw keyboard & Terraria mode
        public bool UsingGamepad;
        public bool UsingGamepadUI;
        public string PressedKeysSummary = "none";

        // Physical / virtual GamePad (slots 0..3)
        public bool GamePadConnected;
        public int ActiveGamePadSlot = -1;
        public Vector2 LeftStick;
        public Vector2 RightStick;
        public float LeftTrigger;
        public float RightTrigger;
        public bool GpA;
        public bool GpB;
        public bool GpX;
        public bool GpY;
        public bool GpLB;
        public bool GpRB;
        public bool GpDUp;
        public bool GpDDown;
        public bool GpDLeft;
        public bool GpDRight;
        public string GamePadButtonsSummary = "none";

        // TouchPanel (probed via reflection)
        public bool TouchApiAvailable;
        public bool TouchConnected;
        public int TouchMaxPoints;
        public int TouchCount;
        public string TouchSource = "FNA";
        public string TouchSummary = "none";
        public readonly List<TouchFinger> Touches = new List<TouchFinger>(6);

        // Terraria PlayerInput & ModPlayer control flags
        public string TriggersSummary = "none";
        public string PlayerControlsSummary = "none";

        // Latched Mouse.SetPosition lock status (managed by VirtualKbmEmitter)
        public bool LockLatched;
        public int LockCenterX;
        public int LockCenterY;
        public int SetPosCallsPerSec;
    }
}
