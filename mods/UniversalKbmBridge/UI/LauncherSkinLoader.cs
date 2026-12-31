using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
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
        private static string _calamityRoot;
        private static string _svgRoot;
        private static Dictionary<string, string> _peFiles;
        private static bool _rootsChecked;

        // Procedural fallback textures for 0.2.1 / PC when native art roots are absent
        private static Texture2D _fargoFallbackBtnIdle;
        private static Texture2D _fargoFallbackBtnPressed;
        private static Texture2D _fargoFallbackStickBase;
        private static Texture2D _fargoFallbackStickKnob;

        private static Texture2D _calamityFallbackBtnIdle;
        private static Texture2D _calamityFallbackBtnPressed;
        private static Texture2D _calamityFallbackStickBase;
        private static Texture2D _calamityFallbackStickKnob;
        private static bool _fallbacksBuilt;

        // Fargo palette (matches MobileJoystick.FargoPalette & fargo-art.mjs)
        public static readonly Color FargoInk = new Color(13, 12, 41);
        public static readonly Color FargoPanel = new Color(22, 20, 59);
        public static readonly Color FargoTrim = new Color(85, 184, 255);
        public static readonly Color FargoHighlight = new Color(255, 230, 119);
        public static readonly Color FargoAccent = new Color(75, 255, 209);
        public static readonly Color FargoMuted = new Color(218, 194, 255);

        // Calamity palette (matches MobileLauncher Calamity theme & calamity-art.mjs)
        public static readonly Color CalamityInk = new Color(28, 13, 32);
        public static readonly Color CalamityPanel = new Color(41, 16, 30);
        public static readonly Color CalamityGarnet = new Color(128, 21, 41);
        public static readonly Color CalamityTrim = new Color(215, 126, 64);
        public static readonly Color CalamityHighlight = new Color(255, 220, 149);
        public static readonly Color CalamityAccent = new Color(255, 166, 97);
        public static readonly Color CalamityMuted = new Color(225, 188, 184);

        // Default SVG palette (matches dark translucent disc + crisp white SVG strokes)
        public static readonly Color SvgPanel = new Color(16, 22, 34);
        public static readonly Color SvgBorder = new Color(214, 226, 240);
        public static readonly Color SvgHighlight = new Color(255, 228, 100);
        public static readonly Color SvgAccent = new Color(99, 227, 207);

        // Classic PE palette (matches Mobile Terraria teal/gold controls)
        public static readonly Color PePanel = new Color(18, 34, 52);
        public static readonly Color PeTrim = new Color(84, 186, 198);
        public static readonly Color PeHighlight = new Color(255, 232, 118);

        public static bool HasNativeFargoArt
        {
            get { EnsureRoots(); return !string.IsNullOrEmpty(_fargoRoot); }
        }

        public static bool HasNativeCalamityArt
        {
            get { EnsureRoots(); return !string.IsNullOrEmpty(_calamityRoot); }
        }

        public static bool HasNativeSvgArt
        {
            get { EnsureRoots(); return !string.IsNullOrEmpty(_svgRoot); }
        }

        public static bool HasNativePeArt
        {
            get { EnsureRoots(); return _peFiles != null && _peFiles.Count > 0; }
        }

        public static BridgeVisualStyle NextStyle(BridgeVisualStyle current)
        {
            return current switch
            {
                BridgeVisualStyle.Fargo => BridgeVisualStyle.Calamity,
                BridgeVisualStyle.Calamity => BridgeVisualStyle.DefaultSvg,
                BridgeVisualStyle.DefaultSvg => BridgeVisualStyle.ClassicPe,
                BridgeVisualStyle.ClassicPe => BridgeVisualStyle.Glass,
                _ => BridgeVisualStyle.Fargo
            };
        }

        public static string GetStyleShortName(BridgeVisualStyle style)
        {
            return style switch
            {
                BridgeVisualStyle.Fargo => "FARGO",
                BridgeVisualStyle.Calamity => "CALAM",
                BridgeVisualStyle.DefaultSvg => "SVG",
                BridgeVisualStyle.ClassicPe => "PE",
                _ => "GLASS"
            };
        }

        public static string GetStyleDisplayName(BridgeVisualStyle style)
        {
            return style switch
            {
                BridgeVisualStyle.Fargo => HasNativeFargoArt ? "Fargo (Native Art)" : "Fargo (Prism)",
                BridgeVisualStyle.Calamity => HasNativeCalamityArt ? "Calamity (Native Art)" : "Calamity (Garnet)",
                BridgeVisualStyle.DefaultSvg => HasNativeSvgArt ? "Default SVG (Native Art)" : "Default SVG",
                BridgeVisualStyle.ClassicPe => HasNativePeArt ? "Classic PE (Native Art)" : "Classic PE (Teal)",
                _ => "Frosted Glass"
            };
        }

        public static Color GetStylePrimaryAccent(BridgeVisualStyle style)
        {
            return style switch
            {
                BridgeVisualStyle.Fargo => FargoAccent,
                BridgeVisualStyle.Calamity => CalamityHighlight,
                BridgeVisualStyle.DefaultSvg => SvgAccent,
                BridgeVisualStyle.ClassicPe => PeHighlight,
                _ => new Color(56, 189, 248)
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

                string c = Environment.GetEnvironmentVariable("TML_CALAMITY_CONTROL_ART");
                if (!string.IsNullOrEmpty(c) && Directory.Exists(c))
                    _calamityRoot = c;

                string p = Environment.GetEnvironmentVariable("TML_DRAWN_CONTROL_ART");
                if (!string.IsNullOrEmpty(p) && Directory.Exists(p))
                    _svgRoot = p;

                string peJson = Environment.GetEnvironmentVariable("TML_PE_UI_ART");
                if (!string.IsNullOrEmpty(peJson))
                {
                    var parsed = JsonConvert.DeserializeObject<Dictionary<string, string>>(peJson);
                    if (parsed != null && parsed.Count > 0)
                        _peFiles = new Dictionary<string, string>(parsed, StringComparer.OrdinalIgnoreCase);
                }
            }
            catch
            {
                _fargoRoot = null;
                _calamityRoot = null;
                _svgRoot = null;
                _peFiles = null;
            }
        }

        public static void Unload()
        {
            var toDispose = new List<Texture2D>(_cache.Values);
            if (_fargoFallbackBtnIdle != null) toDispose.Add(_fargoFallbackBtnIdle);
            if (_fargoFallbackBtnPressed != null) toDispose.Add(_fargoFallbackBtnPressed);
            if (_fargoFallbackStickBase != null) toDispose.Add(_fargoFallbackStickBase);
            if (_fargoFallbackStickKnob != null) toDispose.Add(_fargoFallbackStickKnob);
            if (_calamityFallbackBtnIdle != null) toDispose.Add(_calamityFallbackBtnIdle);
            if (_calamityFallbackBtnPressed != null) toDispose.Add(_calamityFallbackBtnPressed);
            if (_calamityFallbackStickBase != null) toDispose.Add(_calamityFallbackStickBase);
            if (_calamityFallbackStickKnob != null) toDispose.Add(_calamityFallbackStickKnob);

            _cache.Clear();
            _missing.Clear();
            _fargoFallbackBtnIdle = _fargoFallbackBtnPressed = _fargoFallbackStickBase = _fargoFallbackStickKnob = null;
            _calamityFallbackBtnIdle = _calamityFallbackBtnPressed = _calamityFallbackStickBase = _calamityFallbackStickKnob = null;
            _fallbacksBuilt = false;
            _rootsChecked = false;
            _fargoRoot = _calamityRoot = _svgRoot = null;
            _peFiles = null;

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
            string key = $"{(int)style}:{relativeAssetPath}";
            if (_cache.TryGetValue(key, out Texture2D cached))
                return cached;
            if (_missing.Contains(key))
                return null;

            string fullPath = null;
            if (style == BridgeVisualStyle.ClassicPe)
            {
                if (_peFiles == null || _peFiles.Count == 0)
                    return null;
                string peKey = relativeAssetPath.StartsWith("MenuChrome/", StringComparison.Ordinal)
                    ? "MobileMenu/" + relativeAssetPath.Substring("MenuChrome/".Length)
                    : relativeAssetPath;
                if (!_peFiles.TryGetValue(peKey, out fullPath) && !_peFiles.TryGetValue(relativeAssetPath, out fullPath))
                {
                    _missing.Add(key);
                    return null;
                }
            }
            else
            {
                string root = style switch
                {
                    BridgeVisualStyle.Fargo => _fargoRoot,
                    BridgeVisualStyle.Calamity => _calamityRoot,
                    BridgeVisualStyle.DefaultSvg => _svgRoot,
                    _ => null
                };
                if (string.IsNullOrEmpty(root))
                    return null;
                fullPath = Path.Combine(root, relativeAssetPath + ".rawimg");
            }

            try
            {
                if (string.IsNullOrEmpty(fullPath) || !File.Exists(fullPath))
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

        public static void DrawNativeNineSlice(SpriteBatch sb, Texture2D tex, Rectangle dest, Color tint, int maxCorner = 12)
        {
            if (tex == null || dest.Width <= 0 || dest.Height <= 0)
                return;

            int srcC = Math.Max(2, Math.Min(tex.Width / 4, tex.Height / 4));
            int dstC = Math.Min(maxCorner, Math.Min(dest.Width / 2, dest.Height / 2));
            int srcMidW = Math.Max(1, tex.Width - srcC * 2);
            int srcMidH = Math.Max(1, tex.Height - srcC * 2);
            int dstMidW = Math.Max(0, dest.Width - dstC * 2);
            int dstMidH = Math.Max(0, dest.Height - dstC * 2);

            int x0 = dest.X, x1 = dest.X + dstC, x2 = dest.Right - dstC;
            int y0 = dest.Y, y1 = dest.Y + dstC, y2 = dest.Bottom - dstC;

            // Corners
            sb.Draw(tex, new Rectangle(x0, y0, dstC, dstC), new Rectangle(0, 0, srcC, srcC), tint);
            sb.Draw(tex, new Rectangle(x2, y0, dstC, dstC), new Rectangle(tex.Width - srcC, 0, srcC, srcC), tint);
            sb.Draw(tex, new Rectangle(x0, y2, dstC, dstC), new Rectangle(0, tex.Height - srcC, srcC, srcC), tint);
            sb.Draw(tex, new Rectangle(x2, y2, dstC, dstC), new Rectangle(tex.Width - srcC, tex.Height - srcC, srcC, srcC), tint);

            // Edges
            if (dstMidW > 0)
            {
                sb.Draw(tex, new Rectangle(x1, y0, dstMidW, dstC), new Rectangle(srcC, 0, srcMidW, srcC), tint);
                sb.Draw(tex, new Rectangle(x1, y2, dstMidW, dstC), new Rectangle(srcC, tex.Height - srcC, srcMidW, srcC), tint);
            }
            if (dstMidH > 0)
            {
                sb.Draw(tex, new Rectangle(x0, y1, dstC, dstMidH), new Rectangle(0, srcC, srcC, srcMidH), tint);
                sb.Draw(tex, new Rectangle(x2, y1, dstC, dstMidH), new Rectangle(tex.Width - srcC, srcC, srcC, srcMidH), tint);
            }

            // Center
            if (dstMidW > 0 && dstMidH > 0)
                sb.Draw(tex, new Rectangle(x1, y1, dstMidW, dstMidH), new Rectangle(srcC, srcC, srcMidW, srcMidH), tint);
        }

        public static void DrawStyledPanel(SpriteBatch sb, Texture2D pixel, BridgeVisualStyle style, Rectangle rect, Color glassFill, Color glassBorder, int corner = 14)
        {
            if (style != BridgeVisualStyle.Glass)
            {
                Texture2D nativePanel = GetNativeTexture(style, "MenuChrome/Panel")
                    ?? GetNativeTexture(style, "MenuChrome/CreationPopup")
                    ?? GetNativeTexture(style, "MenuChrome/MultiplayerPanel");

                if (nativePanel != null)
                {
                    DrawNativeNineSlice(sb, nativePanel, rect, Color.White * 0.96f, Math.Min(16, corner));
                    return;
                }

                // Styled fallback matching active theme palette
                if (style == BridgeVisualStyle.Fargo)
                {
                    OverlayTheme.DrawGlassPanel(sb, pixel, rect, FargoPanel * 0.95f, FargoTrim * 0.92f, 12);
                    return;
                }
                if (style == BridgeVisualStyle.Calamity)
                {
                    OverlayTheme.DrawGlassPanel(sb, pixel, rect, CalamityPanel * 0.95f, CalamityTrim * 0.94f, 10);
                    return;
                }
                if (style == BridgeVisualStyle.DefaultSvg)
                {
                    OverlayTheme.DrawGlassPanel(sb, pixel, rect, SvgPanel * 0.94f, SvgBorder * 0.86f, 12);
                    return;
                }
                if (style == BridgeVisualStyle.ClassicPe)
                {
                    OverlayTheme.DrawGlassPanel(sb, pixel, rect, PePanel * 0.94f, PeTrim * 0.92f, 10);
                    return;
                }
            }

            OverlayTheme.DrawGlassPanel(sb, pixel, rect, glassFill, glassBorder, corner);
        }

        public static void DrawStyledPill(
            SpriteBatch sb,
            Texture2D pixel,
            DynamicSpriteFont font,
            BridgeVisualStyle style,
            Rectangle rect,
            string label,
            bool active,
            Color accent,
            float opacity,
            float textScale,
            bool showStatusDot = false)
        {
            if (style == BridgeVisualStyle.Glass)
            {
                OverlayTheme.DrawCapsulePill(sb, pixel, font, rect, label, active, accent, opacity, textScale, showStatusDot);
                return;
            }

            Texture2D nativeBtn = active
                ? (GetNativeTexture(style, "MenuChrome/SelectionSelected")
                    ?? GetNativeTexture(style, "MenuChrome/EditorSelected")
                    ?? GetNativeTexture(style, "MenuChrome/PreviewSelected")
                    ?? GetNativeTexture(style, "MenuChrome/Button"))
                : (GetNativeTexture(style, "MenuChrome/Button")
                    ?? GetNativeTexture(style, "MenuChrome/EditorButton")
                    ?? GetNativeTexture(style, "MenuChrome/Row"));

            if (nativeBtn != null)
            {
                Color tint = active
                    ? Color.White * Math.Min(0.98f, opacity + 0.14f)
                    : Color.White * Math.Clamp(opacity, 0.45f, 0.94f);
                DrawNativeNineSlice(sb, nativeBtn, rect, tint, Math.Min(12, rect.Height / 3));
            }
            else
            {
                Color fill;
                Color border;
                if (style == BridgeVisualStyle.Fargo)
                {
                    fill = active ? Color.Lerp(FargoPanel, FargoTrim, 0.34f) * Math.Min(0.96f, opacity + 0.12f) : FargoPanel * opacity;
                    border = active ? FargoHighlight : FargoTrim * 0.82f;
                }
                else if (style == BridgeVisualStyle.Calamity)
                {
                    fill = active ? Color.Lerp(CalamityPanel, CalamityGarnet, 0.65f) * Math.Min(0.96f, opacity + 0.12f) : CalamityPanel * opacity;
                    border = active ? CalamityHighlight : CalamityTrim * 0.88f;
                }
                else
                {
                    fill = active ? Color.Lerp(SvgPanel, accent, 0.30f) * Math.Min(0.95f, opacity + 0.12f) : SvgPanel * opacity;
                    border = active ? SvgHighlight : SvgBorder * 0.78f;
                }
                OverlayTheme.DrawGlassPanel(sb, pixel, rect, fill, border, style == BridgeVisualStyle.Calamity ? 8 : 11);
            }

            // Status LED dot (styled to active theme)
            int dotOffset = 0;
            if (showStatusDot)
            {
                int dotSize = Math.Max(7, Math.Min(10, rect.Height / 4));
                int dotX = rect.X + Math.Max(8, rect.Height / 3);
                int dotY = rect.Y + (rect.Height - dotSize) / 2;
                Color dotCol = active
                    ? (style == BridgeVisualStyle.Fargo ? FargoAccent : (style == BridgeVisualStyle.Calamity ? CalamityHighlight : accent))
                    : (style == BridgeVisualStyle.Calamity ? new Color(110, 62, 68) : new Color(75, 88, 112));
                OverlayTheme.DrawStatusDot(sb, pixel, dotX, dotY, dotSize, dotCol, active);
                dotOffset = dotSize / 2 + 4;
            }

            if (string.IsNullOrEmpty(label))
                return;

            Vector2 tsz = font.MeasureString(label) * textScale;
            float availW = Math.Max(14f, rect.Width - 12f - dotOffset * 2f);
            if (tsz.X > availW)
            {
                textScale *= availW / Math.Max(1f, tsz.X);
                tsz = font.MeasureString(label) * textScale;
            }

            Color textCol = style switch
            {
                BridgeVisualStyle.Fargo => active ? FargoHighlight : FargoMuted,
                BridgeVisualStyle.Calamity => active ? CalamityHighlight : CalamityMuted,
                BridgeVisualStyle.DefaultSvg => active ? SvgHighlight : Color.White,
                _ => active ? Color.White : accent
            };

            if (opacity < 0.55f)
                textCol *= 0.62f;

            Utils.DrawBorderStringFourWay(
                sb,
                font,
                label,
                rect.X + dotOffset + (rect.Width - dotOffset - tsz.X) * 0.5f,
                rect.Y + (rect.Height - tsz.Y) * 0.5f + 2f,
                textCol,
                Color.Black * 0.90f,
                Vector2.Zero,
                textScale);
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

            if (style == BridgeVisualStyle.DefaultSvg || style == BridgeVisualStyle.ClassicPe)
            {
                string circleName = (colorIndex % 8) switch
                {
                    0 or 3 => "MobileControls/PhoneTealCircle",
                    2 or 5 => "MobileControls/PhoneGreenCircle",
                    _ => "MobileControls/ItemButtonFrame"
                };
                return GetNativeTexture(style, circleName) ?? GetNativeTexture(style, "MobileControls/ItemButtonFrame");
            }

            if (style == BridgeVisualStyle.Fargo)
            {
                Texture2D plate = GetNativeTexture(style, "MobileControls/ItemButtonFrame");
                if (plate != null)
                    return plate;
                EnsureFallbacks();
                return pressedOrLatched ? _fargoFallbackBtnPressed : _fargoFallbackBtnIdle;
            }

            if (style == BridgeVisualStyle.Calamity)
            {
                Texture2D plate = GetNativeTexture(style, "MobileControls/ItemButtonFrame");
                if (plate != null)
                    return plate;
                EnsureFallbacks();
                return pressedOrLatched ? _calamityFallbackBtnPressed : _calamityFallbackBtnIdle;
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

            EnsureFallbacks();
            if (style == BridgeVisualStyle.Fargo) return _fargoFallbackStickBase;
            if (style == BridgeVisualStyle.Calamity) return _calamityFallbackStickBase;
            return null;
        }

        public static Texture2D GetJoystickKnobTexture(BridgeVisualStyle style)
        {
            if (style == BridgeVisualStyle.Glass)
                return null;

            Texture2D native = GetNativeTexture(style, "MobileControls/JoystickKnob");
            if (native != null)
                return native;

            EnsureFallbacks();
            if (style == BridgeVisualStyle.Fargo) return _fargoFallbackStickKnob;
            if (style == BridgeVisualStyle.Calamity) return _calamityFallbackStickKnob;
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

        public static Texture2D GetNativeActionGlyph(BridgeVisualStyle style, SpecialBindingKind kind, string binding, string label)
        {
            if (style == BridgeVisualStyle.Glass)
                return null;

            // If user gave the button a custom renamed label (different from its default binding label), show their text instead of forcing an icon
            string trimmed = (label ?? string.Empty).Trim();
            string defaultShort = ProfileManager.ShortLabelForBinding(binding);
            bool isDefaultName = string.IsNullOrEmpty(trimmed)
                || trimmed.Equals(defaultShort, StringComparison.OrdinalIgnoreCase)
                || trimmed.Equals(binding ?? "", StringComparison.OrdinalIgnoreCase)
                || (kind == SpecialBindingKind.Jump && trimmed.Equals("JMP", StringComparison.OrdinalIgnoreCase))
                || (kind == SpecialBindingKind.OpenSettings && (trimmed.Equals("SET", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("SETTINGS", StringComparison.OrdinalIgnoreCase)))
                || (kind == SpecialBindingKind.ShowKeyboard && (trimmed.Equals("KB", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("KEYB", StringComparison.OrdinalIgnoreCase)))
                || (kind == SpecialBindingKind.RadialWheel && (trimmed.Equals("RAD", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("RADIAL", StringComparison.OrdinalIgnoreCase)));

            if (!isDefaultName)
                return null;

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
                SpecialBindingKind.Dash => "MobileControls/DashGlyph",
                _ => null
            };

            if (asset == null && !string.IsNullOrWhiteSpace(binding))
            {
                string u = binding.Trim().ToUpperInvariant();
                if (u == "LEFTSHIFT" || u == "RIGHTSHIFT" || u == "SHIFT")
                    asset = "MobileControls/DashGlyph";
                else if (u == "M")
                    asset = "MobileControls/Map";
            }

            return asset != null ? GetNativeTexture(style, asset) : null;
        }

        private static Color FargoSpectrumColor(float angleRad, bool bright)
        {
            int sector = ((int)MathF.Round(angleRad * 4f / MathF.PI) % 8 + 8) % 8;
            return sector switch
            {
                0 => bright ? new Color(195, 144, 255) : new Color(144, 85, 228),
                1 or 3 => bright ? new Color(255, 154, 247) : new Color(244, 65, 202),
                2 or 7 => bright ? new Color(148, 250, 255) : new Color(35, 207, 255),
                4 or 5 => bright ? new Color(255, 230, 119) : new Color(255, 158, 20),
                _ => bright ? new Color(138, 255, 234) : new Color(0, 201, 170)
            };
        }

        private static void EnsureFallbacks()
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

                _calamityFallbackBtnIdle = BuildCalamityPlate(gd, pressed: false);
                _calamityFallbackBtnPressed = BuildCalamityPlate(gd, pressed: true);
                _calamityFallbackStickBase = BuildCalamityDisc(gd, size: 128, isKnob: false);
                _calamityFallbackStickKnob = BuildCalamityDisc(gd, size: 96, isKnob: true);
            }
            catch
            {
                _fargoFallbackBtnIdle = null;
                _calamityFallbackBtnIdle = null;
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

        private static Texture2D BuildCalamityPlate(GraphicsDevice gd, bool pressed)
        {
            const int s = 96;
            float half = (s - 1) * 0.5f;
            float boxHalf = half - 4f;
            const float corner = 12f;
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

                    bool lit = (dx + dy) < 0f;
                    Color col;
                    if (sd > -3.0f) col = CalamityInk;
                    else if (sd > -7.5f) col = pressed ? CalamityHighlight : (lit ? new Color(245, 203, 84) : CalamityTrim);
                    else if (sd > -10.5f) col = new Color(79, 26, 38);
                    else col = pressed ? new Color(165, 32, 48) : new Color(65, 15, 34);

                    // Top/bottom gold clasp & ruby jewel matching calamity-art.mjs
                    float gemD = MathF.Abs(dx) + MathF.Abs(dy - (boxHalf - 6f));
                    if (gemD < 6.5f)
                        col = gemD < 3.5f ? (pressed ? CalamityHighlight : new Color(229, 84, 76)) : CalamityTrim;

                    data[y * s + x] = col * a;
                }
            }

            var tex = new Texture2D(gd, s, s);
            tex.SetData(data);
            return tex;
        }

        private static Texture2D BuildCalamityDisc(GraphicsDevice gd, int size, bool isKnob)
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

                    bool lit = (dx + dy) < -rOuter * 0.25f;
                    float fromEdge = rOuter - d;
                    Color col;
                    if (fromEdge < 2.6f) col = CalamityInk;
                    else if (fromEdge < 6.5f) col = lit ? CalamityHighlight : CalamityTrim;
                    else if (fromEdge < 9.5f) col = new Color(98, 17, 37);
                    else col = isKnob ? new Color(128, 21, 41) : new Color(38, 14, 32) * 0.80f;

                    if (isKnob)
                    {
                        float gemD = MathF.Abs(dx) + MathF.Abs(dy);
                        if (gemD < size * 0.14f)
                            col = CalamityHighlight;
                        else if (gemD < size * 0.20f)
                            col = new Color(229, 84, 76);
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
