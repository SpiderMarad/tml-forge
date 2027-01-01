using System.Collections.Generic;
using System.ComponentModel;
using Terraria.ModLoader.Config;
using UniversalKbmBridge.Core;
using UniversalKbmBridge.UI;

namespace UniversalKbmBridge.Config
{
    public enum GamepadPreset
    {
        Standard,
        BumperAttack,
        Southpaw
    }

    public enum BridgeProfileMode
    {
        Auto,
        ThreeDFpsLock,
        TwoDUniversal
    }

    public enum BridgeVisualStyle
    {
        Fargo,
        DefaultSvg,
        Glass,
        Calamity,
        ClassicPe
    }

    public class BridgeConfig : ModConfig
    {
        public override ConfigScope Mode => ConfigScope.ClientSide;

        // --- Core Bridge & Standalone Auto-Hide ---
        [DefaultValue(true)]
        public bool EnableBridge = true;

        [DefaultValue(true)]
        public bool AutoHideLauncherOverlay = true;

        [DefaultValue(true)]
        public bool LockPcHudOnTouch = true;

        [DefaultValue(false)]
        public bool UserDisabledAutoHide = false;

        [DefaultValue(false)]
        public bool AutoHideOnlyInLockMode = false;

        [DefaultValue(true)]
        public bool AutoHideBridgeWhenLauncherVisible;

        [DefaultValue(true)]
        public bool KeepCameraSwipeInHybridMode;

        [DefaultValue(true)]
        public bool UseLauncherHotbarLayout;

        [DefaultValue(true)]
        public bool ForceKbmInputMode;

        [DefaultValue(BridgeProfileMode.Auto)]
        public BridgeProfileMode ProfileMode;

        [DefaultValue(true)]
        public bool EnableTouchBridge;

        [DefaultValue(true)]
        public bool EnableGamepadBridge;

        [DefaultValue(true)]
        public bool BlockRawTouchButtonsInLockMode;

        [DefaultValue(true)]
        public bool EnableGamepadVirtualCursor;

        [DefaultValue(true)]
        public bool ShowNeonGamepadIndicator = true;

        [DefaultValue(true)]
        public bool AutoHideTouchOnGamepad = true;

        [DefaultValue(false)]
        public bool ToggleCrouch;

        // --- Unified Editable Buttons (All controls: LMB, RMB, JMP, CTRL, INV, SET, KB, E, SHFT + custom) ---
        [DefaultValue(false)]
        public bool CustomButtonsSeeded;

        [DefaultValue(false)]
        public bool CoreButtonsMigrated;

        [DefaultValue(false)]
        public bool RadialSlicesSeeded;

        public List<CustomTouchButton> CustomButtons = new List<CustomTouchButton>();

        // --- Customizable Radial Wheel Slices (4-8 hold-and-swipe actions) ---
        public List<RadialSlice> RadialSlices = new List<RadialSlice>();

        // --- Switchable Layout Profile Slots (P1 / P2 / P3) ---
        [Range(0, 2)]
        [DefaultValue(0)]
        public int ActiveLayoutSlot;

        [DefaultValue("")]
        public string SavedSlot0;

        [DefaultValue("")]
        public string SavedSlot1;

        [DefaultValue("")]
        public string SavedSlot2;

        // --- Built-In Left WASD Touch Joystick & INV Button ---
        [DefaultValue(true)]
        public bool EnableVirtualJoystick;

        [DefaultValue(true)]
        public bool FloatingJoystick;

        [Range(0.06f, 0.94f)]
        [Increment(0.01f)]
        [DefaultValue(0.175f)]
        public float JoystickX;

        [Range(0.14f, 0.92f)]
        [Increment(0.01f)]
        [DefaultValue(0.765f)]
        public float JoystickY;

        [Range(0.07f, 0.24f)]
        [Increment(0.005f)]
        [DefaultValue(0.130f)]
        public float JoystickRadiusScale;

        [Range(0.08f, 0.45f)]
        [Increment(0.02f)]
        [DefaultValue(0.18f)]
        public float JoystickDeadzone;

        // 0 = WASD + Triggers, 1 = Arrow Keys + Triggers, 2 = Terraria Triggers Only
        [Range(0, 2)]
        [DefaultValue(0)]
        public int JoystickOutputMode;

        [Range(0, 7)]
        [DefaultValue(0)]
        public int JoystickColorIndex;

        [DefaultValue(true)]
        public bool EnableTouchHotbar;

        [DefaultValue(true)]
        public bool EnableInventoryButton;

        [Range(0.03f, 0.96f)]
        [Increment(0.01f)]
        [DefaultValue(0.085f)]
        public float InventoryX;

        [Range(0.08f, 0.94f)]
        [Increment(0.01f)]
        [DefaultValue(0.545f)]
        public float InventoryY;

        [Range(0.50f, 2.20f)]
        [Increment(0.05f)]
        [DefaultValue(1.0f)]
        public float InventoryScale;

        // --- Dedicated Settings (Gear) & Floating Keyboard (KB) Buttons ---
        [DefaultValue(true)]
        public bool EnableSettingsButton;

        [Range(0.03f, 0.96f)]
        [Increment(0.01f)]
        [DefaultValue(0.068f)]
        public float SettingsX;

        [Range(0.08f, 0.94f)]
        [Increment(0.01f)]
        [DefaultValue(0.335f)]
        public float SettingsY;

        [Range(0.50f, 2.20f)]
        [Increment(0.05f)]
        [DefaultValue(0.85f)]
        public float SettingsScale;

        [DefaultValue(true)]
        public bool EnableKeyboardButton;

        [Range(0.03f, 0.96f)]
        [Increment(0.01f)]
        [DefaultValue(0.155f)]
        public float KeyboardX;

        [Range(0.08f, 0.94f)]
        [Increment(0.01f)]
        [DefaultValue(0.335f)]
        public float KeyboardY;

        [Range(0.50f, 2.20f)]
        [Increment(0.05f)]
        [DefaultValue(0.85f)]
        public float KeyboardScale;

        // --- Touch Look & Deadzones ---
        [Range(0.05f, 2.0f)]
        [Increment(0.05f)]
        [DefaultValue(0.55f)]
        public float TouchLookSensitivity;

        [Range(0.20f, 1.50f)]
        [Increment(0.05f)]
        [DefaultValue(0.70f)]
        public float VerticalSensitivityMultiplier;

        [DefaultValue(true)]
        public bool EnableLookAcceleration;

        [DefaultValue(false)]
        public bool InvertY;

        // --- Native Android Gyroscope 3D Aim (libandroid.so ASensorManager) ---
        [DefaultValue(false)]
        public bool EnableGyroLook;

        [Range(0.10f, 4.00f)]
        [Increment(0.10f)]
        [DefaultValue(1.00f)]
        public float GyroSensitivity;

        [Range(0.00f, 0.25f)]
        [Increment(0.005f)]
        [DefaultValue(0.025f)]
        public float GyroDeadzone;

        [DefaultValue(false)]
        public bool GyroSwapAxes;

        [DefaultValue(false)]
        public bool GyroInvertX;

        [DefaultValue(false)]
        public bool GyroInvertY;

        [Range(20, 260)]
        [Increment(5)]
        [DefaultValue(85)]
        public int IgnoreJumpThresholdPixels;

        [Range(6, 60)]
        [Increment(1)]
        [DefaultValue(26)]
        public int MaxTurnPixelsPerFrame;

        [Range(0.0f, 0.55f)]
        [Increment(0.02f)]
        [DefaultValue(0.38f)]
        public float LeftDeadZoneRatio;

        [Range(60, 500)]
        [Increment(20)]
        [DefaultValue(260)]
        public int TouchButtonHoldMs;

        // --- Physical Controller ---
        [DefaultValue(GamepadPreset.Standard)]
        public GamepadPreset ControllerPreset;

        [Range(2.0f, 30.0f)]
        [Increment(0.5f)]
        [DefaultValue(11.0f)]
        public float GamepadLookSensitivity;

        [Range(1.0f, 3.0f)]
        [Increment(0.1f)]
        [DefaultValue(1.6f)]
        public float GamepadResponseCurve;

        [Range(300f, 2200f)]
        [Increment(50f)]
        [DefaultValue(950f)]
        public float GamepadCursorSpeed;

        [Range(0.05f, 0.45f)]
        [Increment(0.01f)]
        [DefaultValue(0.16f)]
        public float GamepadDeadzone;

        // --- Core Virtual Touch Buttons (with Individual Resize Scales) ---
        [DefaultValue(true)]
        public bool ShowVirtualButtons;

        [DefaultValue(false)]
        public bool VirtualButtonsOnlyInLockMode;

        [DefaultValue(true)]
        public bool ShowCustomButtonsOutsideLock;

        [DefaultValue(BridgeVisualStyle.Fargo)]
        public BridgeVisualStyle VisualStyle;

        [DefaultValue(false)]
        public bool UseCircularButtons;

        [DefaultValue(true)]
        public bool SnapToGrid;

        [DefaultValue(true)]
        public bool ShowHeldItemOnLmb;

        [DefaultValue(true)]
        public bool ShowItemStackCounts;

        [DefaultValue(true)]
        public bool EnableLmbAutoMineLock = true;

        [DefaultValue(true)]
        public bool EnableLmbSwipeHotbar = true;

        [DefaultValue(true)]
        public bool EnableInventoryHelpers = true;

        [DefaultValue(true)]
        public bool EnableMapZoomHelpers = true;

        [DefaultValue(false)]
        public bool EnableIdleAutoFade;

        [Range(1.5f, 15.0f)]
        [Increment(0.5f)]
        [DefaultValue(4.0f)]
        public float IdleFadeSeconds;

        [Range(0.08f, 0.60f)]
        [Increment(0.02f)]
        [DefaultValue(0.22f)]
        public float IdleFadeOpacity;

        [DefaultValue(false)]
        public bool ShowMiniLabelWithIcon;

        [Range(0.0f, 1.0f)]
        [Increment(0.05f)]
        [DefaultValue(0.70f)]
        public float VirtualButtonOpacity;

        [Range(0.040f, 0.12f)]
        [Increment(0.005f)]
        [DefaultValue(0.068f)]
        public float ButtonRadiusScale;

        [Range(0.05f, 0.96f)]
        [Increment(0.01f)]
        [DefaultValue(0.905f)]
        public float LeftClickX;

        [Range(0.08f, 0.94f)]
        [Increment(0.01f)]
        [DefaultValue(0.775f)]
        public float LeftClickY;

        [Range(0.50f, 2.20f)]
        [Increment(0.05f)]
        [DefaultValue(1.0f)]
        public float LeftClickScale;

        [Range(0.05f, 0.96f)]
        [Increment(0.01f)]
        [DefaultValue(0.795f)]
        public float RightClickX;

        [Range(0.08f, 0.94f)]
        [Increment(0.01f)]
        [DefaultValue(0.895f)]
        public float RightClickY;

        [Range(0.50f, 2.20f)]
        [Increment(0.05f)]
        [DefaultValue(1.0f)]
        public float RightClickScale;

        [Range(0.05f, 0.96f)]
        [Increment(0.01f)]
        [DefaultValue(0.935f)]
        public float JumpX;

        [Range(0.08f, 0.94f)]
        [Increment(0.01f)]
        [DefaultValue(0.565f)]
        public float JumpY;

        [Range(0.50f, 2.20f)]
        [Increment(0.05f)]
        [DefaultValue(1.0f)]
        public float JumpScale;

        [DefaultValue(true)]
        public bool EnableCrouchButton;

        [Range(0.05f, 0.96f)]
        [Increment(0.01f)]
        [DefaultValue(0.685f)]
        public float CrouchX;

        [Range(0.08f, 0.94f)]
        [Increment(0.01f)]
        [DefaultValue(0.915f)]
        public float CrouchY;

        [Range(0.50f, 2.20f)]
        [Increment(0.05f)]
        [DefaultValue(1.0f)]
        public float CrouchScale;

        // --- On-Screen Quick Dock ---
        [DefaultValue(true)]
        public bool ShowQuickDock;

        [Range(0.10f, 0.90f)]
        [Increment(0.02f)]
        [DefaultValue(0.50f)]
        public float QuickDockX;

        [Range(0.01f, 0.90f)]
        [Increment(0.01f)]
        [DefaultValue(0.025f)]
        public float QuickDockY;

        // --- Live Input HUD ---
        [DefaultValue(false)]
        public bool ShowLiveHud;

        [DefaultValue(true)]
        public bool ShowEventLog;

        [DefaultValue(true)]
        public bool ObserveMouseLockCalls;

        [Range(0.55f, 1.35f)]
        [Increment(0.05f)]
        [DefaultValue(0.72f)]
        public float HudScale;

        [Range(0.25f, 0.95f)]
        [Increment(0.05f)]
        [DefaultValue(0.78f)]
        public float HudOpacity;

        [Range(0.01f, 0.65f)]
        [Increment(0.02f)]
        [DefaultValue(0.20f)]
        public float HudPositionX;

        [Range(0.01f, 0.65f)]
        [Increment(0.02f)]
        [DefaultValue(0.02f)]
        public float HudPositionY;

        public void EnsureCustomButtonsSeeded()
        {
            // Keep KBM -> HIDE locked ON by default unless the user explicitly clicked HIDE to turn it OFF
            if (!UserDisabledAutoHide)
            {
                AutoHideLauncherOverlay = true;
                LockPcHudOnTouch = true;
                AutoHideOnlyInLockMode = false;
            }

            if (CustomButtons == null)
                CustomButtons = new List<CustomTouchButton>();

            if (!CoreButtonsMigrated)
            {
                static float SafePos(float v, float fallback) => (v >= 0.03f && v <= 0.97f) ? v : fallback;
                static float SafeScale(float v, float fallback) => (v >= 0.45f && v <= 2.25f) ? v : fallback;

                var migrated = new List<CustomTouchButton>(12)
                {
                    new CustomTouchButton("LMB", "LMB", false, SafePos(LeftClickX, 0.905f), SafePos(LeftClickY, 0.775f), SafeScale(LeftClickScale, 1.0f), 5),
                    new CustomTouchButton("RMB", "RMB", false, SafePos(RightClickX, 0.795f), SafePos(RightClickY, 0.895f), SafeScale(RightClickScale, 1.0f), 3),
                    new CustomTouchButton("JMP", "Jump", false, SafePos(JumpX, 0.935f), SafePos(JumpY, 0.565f), SafeScale(JumpScale, 1.0f), 0)
                };

                if (EnableCrouchButton)
                    migrated.Add(new CustomTouchButton("CTRL", "LeftControl", ToggleCrouch, SafePos(CrouchX, 0.685f), SafePos(CrouchY, 0.915f), SafeScale(CrouchScale, 1.0f), 4));

                if (EnableInventoryButton)
                    migrated.Add(new CustomTouchButton("INV", "Inventory", false, SafePos(InventoryX, 0.085f), SafePos(InventoryY, 0.545f), SafeScale(InventoryScale, 1.0f), 0));

                if (EnableSettingsButton)
                    migrated.Add(new CustomTouchButton("SET", "Settings", false, SafePos(SettingsX, 0.068f), SafePos(SettingsY, 0.335f), SafeScale(SettingsScale, 0.85f), 6));

                if (EnableKeyboardButton)
                    migrated.Add(new CustomTouchButton("KB", "Keyboard", false, SafePos(KeyboardX, 0.155f), SafePos(KeyboardY, 0.335f), SafeScale(KeyboardScale, 0.85f), 0));

                if (!CustomButtonsSeeded && CustomButtons.Count == 0)
                {
                    migrated.Add(new CustomTouchButton("E", "E", false, 0.795f, 0.720f, 1.0f, 0));
                    migrated.Add(new CustomTouchButton("SHFT", "LeftShift", true, 0.685f, 0.755f, 1.0f, 1));
                }
                else
                {
                    for (int i = 0; i < CustomButtons.Count; i++)
                    {
                        if (CustomButtons[i] != null)
                            migrated.Add(CustomButtons[i]);
                    }
                }

                CustomButtons = migrated;
                CustomButtonsSeeded = true;
                CoreButtonsMigrated = true;
            }
            else if (!CustomButtonsSeeded)
            {
                CustomButtonsSeeded = true;
            }

            if (RadialSlices == null)
                RadialSlices = new List<RadialSlice>();

            if (!RadialSlicesSeeded)
            {
                if (RadialSlices.Count == 0)
                {
                    RadialSlices.Add(new RadialSlice("F5", "F5", "Camera", 0));
                    RadialSlices.Add(new RadialSlice("HOOK", "Hook", "Hook", 5));
                    RadialSlices.Add(new RadialSlice("MNT", "Mount", "Wings", 3));
                    RadialSlices.Add(new RadialSlice("HEAL", "Heal", "Potion", 7));
                    RadialSlices.Add(new RadialSlice("MAP", "M", "Map", 6));
                    RadialSlices.Add(new RadialSlice("BUFF", "Buff", "Star", 4));
                }
                RadialSlicesSeeded = true;
            }
        }

        public override void OnChanged()
        {
            if (!AutoHideLauncherOverlay && !LockPcHudOnTouch)
                UserDisabledAutoHide = true;
            else if (AutoHideLauncherOverlay || LockPcHudOnTouch)
                UserDisabledAutoHide = false;

            if (!EnableLmbAutoMineLock)
                InputRouter.AutoMineLatched = false;

            EnsureCustomButtonsSeeded();
            LiveInputHud.Visible = ShowLiveHud;
            ProfileManager.Refresh(this);
        }
    }
}
