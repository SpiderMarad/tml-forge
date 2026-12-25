using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace UniversalKbmBridge.Core
{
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

    public sealed class RawInputSnapshot
    {
        public long TimestampTicks;
        public uint GameTick;

        // Mouse & Screen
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

        // Mode & Keyboard
        public bool UsingGamepad;
        public bool UsingGamepadUI;
        public string PressedKeysSummary = "none";

        // Physical / Virtual GamePad
        public bool GamePadConnected;
        public int ActiveGamePadSlot = -1;
        public Vector2 LeftStick;
        public Vector2 RightStick;
        public float LeftTrigger;
        public float RightTrigger;
        public string GamePadButtonsSummary = "none";

        // TouchPanel (probed safely via reflection)
        public bool TouchApiAvailable;
        public bool TouchConnected;
        public int TouchMaxPoints;
        public int TouchCount;
        public string TouchSummary = "none";

        // Terraria PlayerInput & ModPlayer control flags
        public string TriggersSummary = "none";
        public string PlayerControlsSummary = "none";

        // Passive Mouse.SetPosition lock detection
        public bool LockActiveRecently;
        public int LastSetPosX;
        public int LastSetPosY;
        public int SetPosCallsPerSec;
    }
}
