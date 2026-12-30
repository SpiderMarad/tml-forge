using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using UniversalKbmBridge.Config;
using UniversalKbmBridge.Core;

namespace UniversalKbmBridge.UI
{
    public static class LauncherSkinLoader
    {
        private static readonly Dictionary<string, Texture2D> _cache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> _missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static string _fargoRoot;
        private static string _svgRoot;
        private static bool _rootsChecked;

        // Authentic procedural Fargo fallback textures (used if running on 0.2.1 or Desktop PC without TML_FARGO_CONTROL_ART)
        private static Texture2D _fargoFallbackBtnIdle;
        private static Texture2D _fargoFallbackBtnPressed;
        private static Texture2D _fargoFallbackStickBase;
        private static Texture2D _fargoFallbackStickKnob;
        private static bool _fallbacksBuilt;

        // Fargo palette (matches MobileJoystick.FargoPalette & fargo-art.mjs)
        public static readonly Color FargoInk = new Color(13, 12, 41);
        public static readonly Color FargoPanel = new Color(22, 20, 59);
        public static readonly Color FargoTrim = new Color(85, 184, 255);
        public static readonly Color FargoHighlight = new Color(255, 230, 119);
        public static readonly Color FargoAccent = new Color(75, 255, 209);
        public static readonly Color FargoMuted = new Color(218, 194, 255);

        // Default SVG palette (matches 默认布局.zip dark disc + crisp white SVG strokes)
        public static readonly Color SvgPanel = new Color(14, 18, 28);
        public static readonly Color SvgBorder = new Color(226, 232, 240);
        public static readonly Color SvgHighlight = new Color(255, 228, 100);

        public static bool HasNativeFargoArt
        {
            get { EnsureRoots(); return !string.IsNullOrEmpty(_fargoRoot); }
        }

        public static bool HasNativeSvgArt
        {
            get { EnsureRoots(); return !string.IsNullOrEmpty(_svgRoot); }
        }

        public static string GetStyleShortName(BridgeVisualStyle style)
        {
            return style switch
            {
                BridgeVisualStyle.Fargo => "FARGO",
                BridgeVisualStyle.DefaultSvg => "SVG",
                _ => "GLASS"
            };
        }

        public static string GetStyleDisplayName(BridgeVisualStyle style)
        {
            return style switch
            {
                BridgeVisualStyle.Fargo => HasNativeFargoArt ? "Fargo (Native Art)" : "Fargo (Prism)",
                BridgeVisualStyle.DefaultSvg => HasNativeSvgArt ? "Default SVG (Native Art)" : "Default SVG",
                _ => "Frosted Glass"
            };
        }

        private static void EnsureRoots()
        {
            if (_rootsChecked)
                return;

            _rootsChecked = true;
            try
            {
                string f = Environment.GetEnvironmentVariable("TML_FARGO_CONTROL_ART");
                if (!string.IsNullOrEmpty(f) && Directory.Exists(f))
                    _fargoRoot = f;

                string p = Environment.GetEnvironmentVariable("TML_DRAWN_CONTROL_ART");
                if (!string.IsNullOrEmpty(p) && Directory.Exists(p))
                    _svgRoot = p;
            }
            catch
            {
                _fargoRoot = null;
                _svgRoot = null;
            }
        }

        public static void Unload()
        {
            var toDispose = new List<Texture2D>(_cache.Values);
            if (_fargoFallbackBtnIdle != null) toDispose.Add(_fargoFallbackBtnIdle);
            if (_fargoFallbackBtnPressed != null) toDispose.Add(_fargoFallbackBtnPressed);
            if (_fargoFallbackStickBase != null) toDispose.Add(_fargoFallbackStickBase);
            if (_fargoFallbackStickKnob != null) toDispose.Add(_fargoFallbackStickKnob);

            _cache.Clear();
            _missing.Clear();
            _fargoFallbackBtnIdle = null;
            _fargoFallbackBtnPressed = null;
            _fargoFallbackStickBase = null;
            _fargoFallbackStickKnob = null;
            _fallbacksBuilt = false;
            _rootsChecked = false;
            _fargoRoot = null;
            _svgRoot = null;

            if (toDispose.Count > 0)
            {
                Main.QueueMainThreadAction(() =>
                {
                    for (int i = 0; i < toDispose.Count; i++)
                    {
                        try { toDispose[i]?.Dispose(); } catch { }
                    }
                });
            }
        }

        public static Texture2D GetNativeTexture(BridgeVisualStyle style, string relativeAssetPath)
        {
            if (style == BridgeVisualStyle.Glass || string.IsNullOrEmpty(relativeAssetPath))
                return null;

            EnsureRoots();
            string root = style == BridgeVisualStyle.Fargo ? _fargoRoot : _svgRoot;
            if (string.IsNullOrEmpty(root))
                return null;

            string key = $"{(int)style}:{relativeAssetPath}";
            if (_cache.TryGetValue(key, out Texture2D cached))
                return cached;
            if (_missing.Contains(key))
                return null;

            try
            {
                string fullPath = Path.Combine(root, relativeAssetPath + ".rawimg");
                if (!File.Exists(fullPath))
                {
                    _missing.Add(key);
                    return null;
                }

                Texture2D loaded = LoadRawImgTexture(fullPath);
                if (loaded != null)
                {
                    _cache[key] = loaded;
                    return loaded;
                }
            }
            catch
            {
                // Fall back cleanly if file cannot be decoded
            }

            _missing.Add(key);
            return null;
        }

        private static Texture2D LoadRawImgTexture(string filePath)
        {
            GraphicsDevice gd = Main.instance?.GraphicsDevice;
            if (gd == null)
                return null;

            byte[] bytes = File.ReadAllBytes(filePath);
            if (bytes.Length < 12)
                return null;

            int version = BitConverter.ToInt32(bytes, 0);
            int width = BitConverter.ToInt32(bytes, 4);
            int height = BitConverter.ToInt32(bytes, 8);
            if (version != 1 || width <= 0 || height <= 0 || width > 2048 || height > 2048)
                return null;

            int expected = 12 + width * height * 4;
            if (bytes.Length < expected)
                return null;

            var pixels = new Color[width * height];
            int src = 12;
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color(bytes[src], bytes[src + 1], bytes[src + 2], bytes[src + 3]);
                src += 4;
            }

            var tex = new Texture2D(gd, width, height);
            tex.SetData(pixels);
            return tex;
        }

        public static Texture2D GetButtonBaseTexture(BridgeVisualStyle style, bool pressedOrLatched, int colorIndex)
        {
            if (style == BridgeVisualStyle.Glass)
                return null;

            if (pressedOrLatched)
            {
                Texture2D pressed = GetNativeTexture(style, "MobileControls/PhonePressedCircle");
                if (pressed != null)
                    return pressed;
            }

            // On Default SVG, vary circle tint naturally using the launcher's built-in circle variants
            if (style == BridgeVisualStyle.DefaultSvg)
            {
                string circleName = (colorIndex % 8) switch
                {
                    0 or 3 => "MobileControls/PhoneTealCircle",
                    2 or 5 => "MobileControls/PhoneGreenCircle",
                    _ => "MobileControls/ItemButtonFrame"
                };
                Texture2D variant = GetNativeTexture(style, circleName) ?? GetNativeTexture(style, "MobileControls/ItemButtonFrame");
                if (variant != null)
                    return variant;
            }
            else if (style == BridgeVisualStyle.Fargo)
            {
                Texture2D plate = GetNativeTexture(style, "MobileControls/ItemButtonFrame");
                if (plate != null)
                    return plate;
                EnsureFargoFallbacks();
                return pressedOrLatched ? _fargoFallbackBtnPressed : _fargoFallbackBtnIdle;
            }

            return null;
        }

        public static Texture2D GetJoystickBaseTexture(BridgeVisualStyle style)
        {
            if (style == BridgeVisualStyle.Glass)
                return null;

            Texture2D native = GetNativeTexture(style, "MobileControls/JoystickBase")
                ?? GetNativeTexture(style, "MobileControls/JoystickPad");
            if (native != null)
                return native;

            if (style == BridgeVisualStyle.Fargo)
            {
                EnsureFargoFallbacks();
                return _fargoFallbackStickBase;
            }
            return null;
        }

        public static Texture2D GetJoystickKnobTexture(BridgeVisualStyle style)
        {
            if (style == BridgeVisualStyle.Glass)
                return null;

            Texture2D native = GetNativeTexture(style, "MobileControls/JoystickKnob");
            if (native != null)
                return native;

            if (style == BridgeVisualStyle.Fargo)
            {
                EnsureFargoFallbacks();
                return _fargoFallbackStickKnob;
            }
            return null;
        }

        public static Texture2D GetRadialDialTexture(BridgeVisualStyle style)
        {
            if (style == BridgeVisualStyle.Glass)
                return null;

            return GetNativeTexture(style, "Radial/Dial")
                ?? GetNativeTexture(style, "MobileControls/PhoneRadialRing")
                ?? GetJoystickBaseTexture(style);
        }

        public static Texture2D GetRadialHubTexture(BridgeVisualStyle style)
        {
            if (style == BridgeVisualStyle.Glass)
                return null;

            return GetNativeTexture(style, "Radial/Hub")
                ?? GetNativeTexture(style, "MobileControls/PhoneRadialGlyph")
                ?? GetJoystickKnobTexture(style);
        }

        public static Texture2D GetNativeActionGlyph(BridgeVisualStyle style, SpecialBindingKind kind, string binding, string explicitIcon)
        {
            if (style == BridgeVisualStyle.Glass)
                return null;

            // If user explicitly chose TEXT ("None"), honor text label instead of forcing an icon
            if (!string.IsNullOrEmpty(explicitIcon) && explicitIcon.Equals("None", StringComparison.OrdinalIgnoreCase))
                return null;

            // If user explicitly chose one of our custom icons that isn't a default auto-binding, let OverlayIcons draw it
            if (!string.IsNullOrEmpty(explicitIcon))
            {
                string mappedByIcon = explicitIcon.ToLowerInvariant() switch
                {
                    "sword" => "MobileControls/PhoneUseGlyph",
                    "hand" => "MobileControls/PhoneInteractGlyph",
                    "jump" => "MobileControls/PhoneJumpGlyph",
                    "backpack" => "MobileControls/PhoneInventoryGlyph",
                    "gear" => "MobileControls/PhoneMenuGlyph",
                    "keyboard" => "MobileControls/KeyboardGlyph",
                    "hook" => "MobileControls/PhoneGrappleGlyph",
                    "wings" => "MobileControls/PhoneMountGlyph",
                    "sprint" => "MobileControls/DashGlyph",
                    "radial" => "MobileControls/PhoneRadialGlyph",
                    "scrollup" => "MobileControls/MouseWheelUpGlyph",
                    "scrolldown" => "MobileControls/MouseWheelDownGlyph",
                    "crosshair" => "MobileControls/PhoneTargetGlyph",
                    "torch" => "MobileControls/PhoneAutoSelectGlyph",
                    _ => null
                };
                if (mappedByIcon != null)
                {
                    Texture2D icTex = GetNativeTexture(style, mappedByIcon);
                    if (icTex != null)
                        return icTex;
                }
                return null;
            }

            string asset = kind switch
            {
                SpecialBindingKind.MouseLeft => "MobileControls/PhoneUseGlyph",
                SpecialBindingKind.MouseRight => "MobileControls/PhoneInteractGlyph",
                SpecialBindingKind.MouseMiddle => "MobileControls/MouseMiddleGlyph",
                SpecialBindingKind.WheelUp => "MobileControls/MouseWheelUpGlyph",
                SpecialBindingKind.WheelDown => "MobileControls/MouseWheelDownGlyph",
                SpecialBindingKind.Jump => "MobileControls/PhoneJumpGlyph",
                SpecialBindingKind.Inventory => "MobileControls/PhoneInventoryGlyph",
                SpecialBindingKind.OpenSettings => "MobileControls/PhoneMenuGlyph",
                SpecialBindingKind.ShowKeyboard => "MobileControls/KeyboardGlyph",
                SpecialBindingKind.Grapple => "MobileControls/PhoneGrappleGlyph",
                SpecialBindingKind.QuickMount => "MobileControls/PhoneMountGlyph",
                SpecialBindingKind.QuickHeal => "MobileControls/Heal",
                SpecialBindingKind.QuickMana => "MobileControls/Mana",
                SpecialBindingKind.QuickBuff => "MobileControls/Buff",
                SpecialBindingKind.SmartCursor => "MobileControls/PhoneSmartCursorGlyph",
                SpecialBindingKind.RadialWheel => "MobileControls/PhoneRadialGlyph",
                _ => null
            };

            if (asset == null && !string.IsNullOrWhiteSpace(binding))
            {
                string u = binding.Trim().ToUpperInvariant();
                if (u == "LEFTSHIFT" || u == "RIGHTSHIFT" || u == "SHIFT")
                    asset = "MobileControls/DashGlyph";
            }

            if (asset == null)
                return null;

            return GetNativeTexture(style, asset);
        }

        private static Color FargoSpectrumColor(float angleRad, bool bright)
        {
            // 8-facet prismatic enamel matching fargo-art.mjs (violet / orchid / blue / amber / mint)
            int sector = ((int)MathF.Round(angleRad * 4f / MathF.PI) % 8 + 8) % 8;
            return sector switch
            {
                0 => bright ? new Color(195, 144, 255) : new Color(144, 85, 228), // violet
                1 or 3 => bright ? new Color(255, 154, 247) : new Color(244, 65, 202), // orchid
                2 or 7 => bright ? new Color(148, 250, 255) : new Color(35, 207, 255), // blue
                4 or 5 => bright ? new Color(255, 230, 119) : new Color(255, 158, 20), // amber
                _ => bright ? new Color(138, 255, 234) : new Color(0, 201, 170) // mint
            };
        }

        private static void EnsureFargoFallbacks()
        {
            if (_fallbacksBuilt)
                return;

            _fallbacksBuilt = true;
            try
            {
                GraphicsDevice gd = Main.instance?.GraphicsDevice;
                if (gd == null)
                    return;

                _fargoFallbackBtnIdle = BuildFargoPlate(gd, pressed: false);
                _fargoFallbackBtnPressed = BuildFargoPlate(gd, pressed: true);
                _fargoFallbackStickBase = BuildFargoDisc(gd, size: 128, withSoulCrest: false);
                _fargoFallbackStickKnob = BuildFargoDisc(gd, size: 96, withSoulCrest: true);
            }
            catch
            {
                _fargoFallbackBtnIdle = null;
            }
        }

        private static Texture2D BuildFargoPlate(GraphicsDevice gd, bool pressed)
        {
            const int s = 96;
            float half = (s - 1) * 0.5f;
            float boxHalf = half - 4f;
            const float corner = 16f;
            var data = new Color[s * s];

            for (int y = 0; y < s; y++)
            {
                float dy = y - half;
                for (int x = 0; x < s; x++)
                {
                    float dx = x - half;
                    float qx = MathF.Abs(dx) - (boxHalf - corner);
                    float qy = MathF.Abs(dy) - (boxHalf - corner);
                    float sd = MathF.Sqrt(MathF.Max(qx, 0f) * MathF.Max(qx, 0f) + MathF.Max(qy, 0f) * MathF.Max(qy, 0f))
                        + MathF.Min(MathF.Max(qx, qy), 0f) - corner;

                    float a = Math.Clamp(-sd + 0.8f, 0f, 1f);
                    if (a <= 0.002f) continue;

                    float ang = MathF.Atan2(dy, dx);
                    Color enamel = FargoSpectrumColor(ang, pressed);
                    Color col;
                    if (sd > -3.0f) col = FargoInk;
                    else if (sd > -7.2f) col = enamel;
                    else if (sd > -10.5f) col = pressed ? new Color(19, 89, 187) : new Color(49, 38, 105);
                    else col = pressed ? new Color(21, 57, 131) : new Color(22, 20, 59);

                    data[y * s + x] = col * a;
                }
            }

            var tex = new Texture2D(gd, s, s);
            tex.SetData(data);
            return tex;
        }

        private static Texture2D BuildFargoDisc(GraphicsDevice gd, int size, bool withSoulCrest)
        {
            float half = (size - 1) * 0.5f;
            float rOuter = half - 3f;
            var data = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float dy = y - half;
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half;
                    float d = MathF.Sqrt(dx * dx + dy * dy);
                    float a = Math.Clamp(rOuter - d + 0.8f, 0f, 1f);
                    if (a <= 0.002f) continue;

                    float ang = MathF.Atan2(dy, dx);
                    Color enamel = FargoSpectrumColor(ang, withSoulCrest);
                    float fromEdge = rOuter - d;
                    Color col;
                    if (fromEdge < 2.6f) col = FargoInk;
                    else if (fromEdge < 6.4f) col = enamel;
                    else if (fromEdge < 9.5f) col = new Color(49, 38, 105);
                    else col = withSoulCrest ? new Color(22, 20, 59) : new Color(13, 12, 41) * 0.78f;

                    if (withSoulCrest)
                    {
                        float starD = MathF.Abs(dx) + MathF.Abs(dy);
                        if (starD < size * 0.16f)
                            col = Color.Lerp(FargoAccent, Color.White, 0.55f);
                        else if (starD < size * 0.21f)
                            col = FargoHighlight;
                    }

                    data[y * size + x] = col * a;
                }
            }

            var tex = new Texture2D(gd, size, size);
            tex.SetData(data);
            return tex;
        }
    }
}
