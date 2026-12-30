using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using UniversalKbmBridge.Core;

namespace UniversalKbmBridge.UI
{
    public static class OverlayIcons
    {
        // Exact 30 items (6 cols x 5 rows)
        public static readonly string[] PickerOrder = new[]
        {
            "None", "Pickaxe", "Axe", "Sword", "Bow", "Shield",
            "Backpack", "Jump", "Crouch", "Sprint", "Hand", "Eye",
            "Crosshair", "Fire", "Torch", "Heart", "Potion", "Star",
            "Hook", "Wings", "Map", "Chest", "Camera", "Home",
            "ScrollUp", "ScrollDown", "Lock", "Radial", "Gear", "Keyboard"
        };

        private static readonly Dictionary<string, Texture2D> _icons = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private static bool _built;

        // Android / Unicode emoji -> crisp built-in vector icon mapping
        private static readonly (string Emoji, string IconId)[] EmojiMap = new[]
        {
            ("\u26CF", "Pickaxe"),        // Pickaxe
            ("\uD83D\uDD28", "Pickaxe"),  // Hammer
            ("\uD83E\uDE93", "Axe"),      // Axe
            ("\u2694", "Sword"),          // Crossed Swords
            ("\uD83D\uDDE1", "Sword"),    // Dagger
            ("\uD83D\uDD2A", "Sword"),    // Knife
            ("\u270A", "Sword"),          // Fist
            ("\uD83D\uDC4A", "Sword"),    // Punch
            ("\uD83D\uDCA5", "Sword"),    // Collision
            ("\uD83C\uDFF9", "Bow"),      // Bow and Arrow
            ("\uD83D\uDEE1", "Shield"),   // Shield
            ("\uD83E\uDDF1", "Shield"),   // Brick
            ("\uD83C\uDF92", "Backpack"), // Backpack
            ("\uD83D\uDCBC", "Backpack"), // Briefcase
            ("\uD83D\uDCE6", "Chest"),    // Package / Chest
            ("\uD83E\uDDF0", "Chest"),    // Toolbox / Chest
            ("\u2B06", "Jump"),           // Up Arrow
            ("\u23EB", "ScrollUp"),       // Double Up
            ("\uD83D\uDD3C", "ScrollUp"), // Up Triangle
            ("\uD83D\uDE80", "Jump"),     // Rocket
            ("\uD83E\uDEB6", "Wings"),    // Feather
            ("\uD83E\uDEBD", "Wings"),    // Wing
            ("\u2B07", "Crouch"),         // Down Arrow
            ("\u23EC", "ScrollDown"),     // Double Down
            ("\uD83D\uDD3D", "ScrollDown"), // Down Triangle
            ("\u26A1", "Sprint"),         // Lightning
            ("\uD83C\uDFC3", "Sprint"),   // Runner
            ("\uD83D\uDC5F", "Sprint"),   // Shoe
            ("\uD83D\uDCA8", "Sprint"),   // Dash Wind
            ("\uD83D\uDC46", "Hand"),     // Point Up
            ("\uD83D\uDD90", "Hand"),     // Raised Hand
            ("\u270B", "Hand"),           // Open Hand
            ("\uD83D\uDC4B", "Hand"),     // Wave
            ("\uD83D\uDC41", "Eye"),      // Eye
            ("\uD83D\uDC40", "Eye"),      // Eyes
            ("\uD83D\uDCF7", "Camera"),   // Camera
            ("\uD83D\uDCF8", "Camera"),   // Camera Flash
            ("\uD83C\uDFA5", "Camera"),   // Movie Camera
            ("\uD83C\uDFAF", "Crosshair"),// Bullseye
            ("\uD83D\uDD0D", "Crosshair"),// Magnifier
            ("\uD83D\uDD25", "Fire"),     // Fire
            ("\uD83D\uDD26", "Torch"),    // Flashlight / Torch
            ("\uD83D\uDCA1", "Torch"),    // Bulb / Torch
            ("\uD83D\uDD6F", "Torch"),    // Candle / Torch
            ("\u2764", "Heart"),          // Heart
            ("\uD83D\uDC96", "Heart"),    // Sparkling Heart
            ("\uD83E\uDDEA", "Potion"),   // Potion / Test Tube
            ("\u2697", "Potion"),         // Alembic / Potion
            ("\u2B50", "Star"),           // Star
            ("\uD83C\uDF1F", "Star"),     // Glowing Star
            ("\u2728", "Star"),           // Sparkles
            ("\uD83D\uDC8E", "Star"),     // Gem
            ("\uD83E\uDE9D", "Hook"),     // Hook
            ("\u2693", "Hook"),           // Anchor
            ("\uD83D\uDD17", "Hook"),     // Link
            ("\uD83D\uDDFA", "Map"),      // World Map
            ("\uD83E\uDDED", "Map"),      // Compass
            ("\uD83C\uDFE0", "Home"),     // House / Recall
            ("\uD83D\uDD12", "Lock"),     // Lock
            ("\uD83D\uDD13", "Lock"),     // Unlock
            ("\u2638", "Radial"),         // Wheel of Dharma / Radial
            ("\uD83C\uDFA1", "Radial"),   // Ferris Wheel / Radial
            ("\u2699", "Gear"),           // Gear
            ("\uD83D\uDD27", "Gear"),     // Wrench
            ("\uD83D\uDEE0", "Gear"),     // Hammer and Wrench
            ("\u2328", "Keyboard"),       // Keyboard
            ("\uD83D\uDCAC", "Keyboard"), // Speech Bubble
            ("\uD83D\uDCDD", "Keyboard")  // Memo
        };

        public static bool TryMatchEmoji(string text, out string iconId)
        {
            iconId = null;
            if (string.IsNullOrEmpty(text))
                return false;

            for (int i = 0; i < EmojiMap.Length; i++)
            {
                if (text.Contains(EmojiMap[i].Emoji, StringComparison.Ordinal))
                {
                    iconId = EmojiMap[i].IconId;
                    return true;
                }
            }
            return false;
        }

        public static bool ContainsUnrenderableEmoji(string text)
        {
            if (string.IsNullOrEmpty(text))
                return false;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsSurrogate(c) || c == '\uFE0F' || c == '\u200D' || (c >= '\u2300' && c <= '\u2BFF'))
                    return true;
            }
            return false;
        }

        public static string StripUnrenderableChars(string text, int maxLen = 8)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            var chars = new char[Math.Min(maxLen, text.Length)];
            int n = 0;
            for (int i = 0; i < text.Length && n < maxLen; i++)
            {
                char c = text[i];
                if (c < 32 || c == 127 || char.IsSurrogate(c) || c == '\uFE0F' || c == '\u200D' || (c >= '\u2300' && c <= '\u2BFF'))
                    continue;
                chars[n++] = c;
            }
            return new string(chars, 0, n);
        }

        public static string ShortPickerName(string iconId)
        {
            return iconId switch
            {
                "None" => "TEXT",
                "Backpack" => "BAG",
                "Crosshair" => "AIM",
                "Keyboard" => "KB",
                "Pickaxe" => "PICK",
                "Crouch" => "DUCK",
                "Shield" => "SHLD",
                "Sprint" => "RUN",
                "Potion" => "POT",
                "Camera" => "CAM",
                "ScrollUp" => "WHL+",
                "ScrollDown" => "WHL-",
                "Radial" => "RAD",
                _ => iconId.ToUpperInvariant()
            };
        }

        public static Texture2D GetIcon(string iconId)
        {
            if (string.IsNullOrEmpty(iconId) || iconId.Equals("None", StringComparison.OrdinalIgnoreCase))
                return null;
            EnsureLoaded();
            return _icons.TryGetValue(iconId, out Texture2D tex) ? tex : null;
        }

        public static Texture2D ResolveForButton(string iconId, string label, SpecialBindingKind kind)
        {
            EnsureLoaded();

            if (!string.IsNullOrEmpty(iconId))
            {
                if (iconId.Equals("None", StringComparison.OrdinalIgnoreCase))
                    return null;
                if (_icons.TryGetValue(iconId, out Texture2D explicitTex))
                    return explicitTex;
            }

            if (TryMatchEmoji(label, out string mappedId) && _icons.TryGetValue(mappedId, out Texture2D emojiTex))
                return emojiTex;

            string trimmed = (label ?? string.Empty).Trim();
            if (kind == SpecialBindingKind.OpenSettings)
            {
                if (string.IsNullOrEmpty(trimmed) || trimmed.Equals("SET", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("SETTINGS", StringComparison.OrdinalIgnoreCase))
                    return GetIcon("Gear");
            }
            else if (kind == SpecialBindingKind.ShowKeyboard)
            {
                if (string.IsNullOrEmpty(trimmed) || trimmed.Equals("KB", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("KEYB", StringComparison.OrdinalIgnoreCase))
                    return GetIcon("Keyboard");
            }
            else if (kind == SpecialBindingKind.RadialWheel)
            {
                if (string.IsNullOrEmpty(trimmed) || trimmed.Equals("RAD", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("RADIAL", StringComparison.OrdinalIgnoreCase))
                    return GetIcon("Radial");
            }

            return null;
        }

        public static void EnsureLoaded()
        {
            if (_built)
                return;

            _built = true;
            try
            {
                GraphicsDevice gd = Main.instance?.GraphicsDevice;
                if (gd == null)
                    return;

                _icons["Gear"] = BuildGear(gd);
                _icons["Keyboard"] = BuildKeyboard(gd);
                _icons["Pickaxe"] = BuildPickaxe(gd);
                _icons["Axe"] = BuildAxe(gd);
                _icons["Sword"] = BuildSword(gd);
                _icons["Bow"] = BuildBow(gd);
                _icons["Shield"] = BuildShield(gd);
                _icons["Backpack"] = BuildBackpack(gd);
                _icons["Jump"] = BuildJump(gd);
                _icons["Crouch"] = BuildCrouch(gd);
                _icons["Sprint"] = BuildSprint(gd);
                _icons["Hand"] = BuildHand(gd);
                _icons["Eye"] = BuildEye(gd);
                _icons["Crosshair"] = BuildCrosshair(gd);
                _icons["Fire"] = BuildFire(gd);
                _icons["Heart"] = BuildHeart(gd);
                _icons["Star"] = BuildStar(gd);
                _icons["Hook"] = BuildHook(gd);
                _icons["Torch"] = BuildTorch(gd);
                _icons["Map"] = BuildMap(gd);
                _icons["Potion"] = BuildPotion(gd);
                _icons["Wings"] = BuildWings(gd);
                _icons["Chest"] = BuildChest(gd);
                _icons["Camera"] = BuildCamera(gd);
                _icons["ScrollUp"] = BuildScrollUp(gd);
                _icons["ScrollDown"] = BuildScrollDown(gd);
                _icons["Lock"] = BuildLock(gd);
                _icons["Radial"] = BuildRadial(gd);
                _icons["Home"] = BuildHome(gd);
            }
            catch
            {
                // Keep gameplay safe if graphics device is resetting
            }
        }

        public static void Unload()
        {
            var copy = new List<Texture2D>(_icons.Values);
            _icons.Clear();
            _built = false;

            if (copy.Count > 0)
            {
                Main.QueueMainThreadAction(() =>
                {
                    for (int i = 0; i < copy.Count; i++)
                    {
                        try { copy[i]?.Dispose(); } catch { }
                    }
                });
            }
        }

        // --- Shared SDF Geometry Helpers (normalized [-1..1] canvas) ---
        private static float SdSeg(float px, float py, float ax, float ay, float bx, float by)
        {
            float pax = px - ax, pay = py - ay;
            float bax = bx - ax, bay = by - ay;
            float denom = bax * bax + bay * bay;
            float h = denom > 1e-6f ? Math.Clamp((pax * bax + pay * bay) / denom, 0f, 1f) : 0f;
            float dx = pax - bax * h;
            float dy = pay - bay * h;
            return MathF.Sqrt(dx * dx + dy * dy);
        }

        private static float SdBox(float px, float py, float bx, float by, float r = 0f)
        {
            float qx = MathF.Abs(px) - (bx - r);
            float qy = MathF.Abs(py) - (by - r);
            return MathF.Sqrt(MathF.Max(qx, 0f) * MathF.Max(qx, 0f) + MathF.Max(qy, 0f) * MathF.Max(qy, 0f))
                + MathF.Min(MathF.Max(qx, qy), 0f) - r;
        }

        private static Texture2D BakeSdf(GraphicsDevice gd, Func<float, float, float> sdfFn, int size = 96)
        {
            var data = new Color[size * size];
            float inv = 2f / (size - 1);
            const float aa = 0.036f;

            for (int y = 0; y < size; y++)
            {
                float ny = y * inv - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = x * inv - 1f;
                    float d = sdfFn(nx, ny);
                    float a = Math.Clamp(0.5f - d / aa, 0f, 1f);
                    data[y * size + x] = a > 0.002f ? Color.White * a : Color.Transparent;
                }
            }

            var tex = new Texture2D(gd, size, size);
            tex.SetData(data);
            return tex;
        }

        private static Texture2D BuildGear(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float d = MathF.Sqrt(x * x + y * y);
            float theta = MathF.Atan2(y, x);
            float tooth = Math.Clamp((MathF.Cos(theta * 8f) + 0.14f) / 0.34f, 0f, 1f);
            return MathF.Max(d - (0.59f + tooth * 0.25f), 0.25f - d);
        });

        private static Texture2D BuildKeyboard(GraphicsDevice gd)
        {
            const int kw = 96, kh = 64;
            var data = new Color[kw * kh];
            for (int y = 0; y < kh; y++)
            {
                for (int x = 0; x < kw; x++)
                {
                    bool inOuter = x >= 4 && x < kw - 4 && y >= 8 && y < kh - 8;
                    bool inInner = x >= 9 && x < kw - 9 && y >= 13 && y < kh - 13;
                    bool isBorder = inOuter && !inInner;
                    if ((x <= 5 || x >= kw - 6) && (y <= 9 || y >= kh - 10))
                        isBorder = false;

                    bool isKey = false;
                    if (y >= 17 && y <= 24 && x >= 14 && x < 82 && ((x - 14) % 10) < 7) isKey = true;
                    else if (y >= 28 && y <= 35 && x >= 18 && x < 78 && ((x - 18) % 10) < 7) isKey = true;
                    else if (y >= 39 && y <= 46 && ((x >= 14 && x <= 23) || (x >= 28 && x <= 68) || (x >= 73 && x <= 82))) isKey = true;

                    if (isBorder || isKey)
                        data[y * kw + x] = Color.White;
                }
            }
            var tex = new Texture2D(gd, kw, kh);
            tex.SetData(data);
            return tex;
        }

        private static Texture2D BuildPickaxe(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float handle = SdSeg(x, y, -0.68f, 0.68f, 0.44f, -0.44f) - 0.095f;
            float cx = x + 0.14f, cy = y - 0.14f;
            float r = MathF.Sqrt(cx * cx + cy * cy);
            float ang = MathF.Atan2(cy, cx);
            float diff = MathF.Abs(ang + 0.7854f);
            if (diff > MathF.PI) diff = 2f * MathF.PI - diff;
            float thickness = MathF.Max(0.02f, 0.125f * (1f - Math.Clamp((diff - 0.55f) / 0.48f, 0f, 1f)));
            float head = MathF.Max(MathF.Abs(r - 0.76f) - thickness, (diff - 0.98f) * 0.65f);
            return MathF.Min(handle, head);
        });

        private static Texture2D BuildAxe(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float handle = SdSeg(x, y, -0.66f, 0.68f, 0.46f, -0.46f) - 0.095f;
            float bladeCore = SdSeg(x, y, 0.10f, -0.58f, 0.58f, -0.10f) - 0.16f;
            float bladeEdge = MathF.Sqrt((x - 0.28f) * (x - 0.28f) + (y + 0.28f) * (y + 0.28f)) - 0.48f;
            float blade = MathF.Max(MathF.Min(bladeCore, bladeEdge), -(x - y - 0.18f));
            return MathF.Min(handle, blade);
        });

        private static Texture2D BuildSword(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float blade = SdSeg(x, y, -0.22f, 0.22f, 0.66f, -0.66f) - 0.115f;
            float guard = SdSeg(x, y, -0.50f, -0.02f, 0.02f, 0.50f) - 0.085f;
            float grip = SdSeg(x, y, -0.26f, 0.26f, -0.62f, 0.62f) - 0.075f;
            float pommel = MathF.Sqrt((x + 0.66f) * (x + 0.66f) + (y - 0.66f) * (y - 0.66f)) - 0.125f;
            return MathF.Min(MathF.Min(blade, guard), MathF.Min(grip, pommel));
        });

        private static Texture2D BuildBow(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float r = MathF.Sqrt((x + 0.32f) * (x + 0.32f) + y * y);
            float arc = MathF.Max(MathF.Abs(r - 0.72f) - 0.08f, -(x + 0.12f));
            float strng = SdSeg(x, y, -0.10f, -0.68f, -0.10f, 0.68f) - 0.045f;
            float shaft = SdSeg(x, y, -0.58f, 0f, 0.68f, 0f) - 0.055f;
            float tip1 = SdSeg(x, y, 0.44f, -0.20f, 0.72f, 0f) - 0.055f;
            float tip2 = SdSeg(x, y, 0.44f, 0.20f, 0.72f, 0f) - 0.055f;
            return MathF.Min(MathF.Min(arc, strng), MathF.Min(shaft, MathF.Min(tip1, tip2)));
        });

        private static Texture2D BuildShield(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float w = 0.68f * (1f - Math.Clamp((y - 0.05f) * 0.85f, 0f, 0.92f));
            float body = MathF.Max(MathF.Abs(x) - w, MathF.Max(-y - 0.72f, y - 0.78f));
            float inner = MathF.Max(MathF.Abs(x) - (w - 0.14f), MathF.Max(-y - 0.56f, y - 0.58f));
            float crossV = SdSeg(x, y, 0f, -0.45f, 0f, 0.42f) - 0.075f;
            float crossH = SdSeg(x, y, -0.34f, -0.08f, 0.34f, -0.08f) - 0.075f;
            return MathF.Min(MathF.Max(body, -inner), MathF.Min(crossV, crossH));
        });

        private static Texture2D BuildBackpack(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float mainBox = SdBox(x, y - 0.08f, 0.62f, 0.64f, 0.18f);
            float handle = MathF.Max(MathF.Abs(MathF.Sqrt(x * x + (y + 0.52f) * (y + 0.52f)) - 0.26f) - 0.065f, y + 0.52f);
            float flapCut = SdBox(x, y + 0.12f, 0.48f, 0.045f, 0.02f);
            float buckle = SdBox(x, y - 0.18f, 0.14f, 0.12f, 0.04f);
            float pocketCut = SdBox(x, y - 0.40f, 0.40f, 0.04f, 0.02f);
            float d = MathF.Min(mainBox, handle);
            d = MathF.Max(d, -flapCut);
            d = MathF.Max(d, -pocketCut);
            return MathF.Min(d, buckle);
        });

        private static Texture2D BuildJump(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float left = SdSeg(x, y, 0f, -0.68f, -0.56f, -0.06f) - 0.115f;
            float right = SdSeg(x, y, 0f, -0.68f, 0.56f, -0.06f) - 0.115f;
            float stem = SdSeg(x, y, 0f, -0.52f, 0f, 0.70f) - 0.125f;
            return MathF.Min(stem, MathF.Min(left, right));
        });

        private static Texture2D BuildCrouch(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float left = SdSeg(x, y, 0f, 0.50f, -0.54f, -0.08f) - 0.11f;
            float right = SdSeg(x, y, 0f, 0.50f, 0.54f, -0.08f) - 0.11f;
            float stem = SdSeg(x, y, 0f, -0.66f, 0f, 0.36f) - 0.12f;
            float floor = SdSeg(x, y, -0.58f, 0.74f, 0.58f, 0.74f) - 0.075f;
            return MathF.Min(MathF.Min(stem, floor), MathF.Min(left, right));
        });

        private static Texture2D BuildSprint(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float s1 = SdSeg(x, y, 0.18f, -0.76f, -0.34f, 0.06f) - 0.125f;
            float s2 = SdSeg(x, y, -0.34f, 0.06f, 0.28f, -0.04f) - 0.115f;
            float s3 = SdSeg(x, y, 0.28f, -0.04f, -0.18f, 0.76f) - 0.125f;
            return MathF.Min(s1, MathF.Min(s2, s3));
        });

        private static Texture2D BuildHand(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float palm = SdBox(x, y - 0.24f, 0.38f, 0.34f, 0.16f);
            float f1 = SdSeg(x, y, -0.30f, -0.05f, -0.30f, -0.46f) - 0.085f;
            float f2 = SdSeg(x, y, -0.10f, -0.08f, -0.10f, -0.66f) - 0.085f;
            float f3 = SdSeg(x, y, 0.10f, -0.08f, 0.10f, -0.62f) - 0.085f;
            float f4 = SdSeg(x, y, 0.30f, -0.02f, 0.30f, -0.44f) - 0.085f;
            float thumb = SdSeg(x, y, -0.34f, 0.24f, -0.58f, 0.00f) - 0.085f;
            return MathF.Min(palm, MathF.Min(MathF.Min(f1, f2), MathF.Min(MathF.Min(f3, f4), thumb)));
        });

        private static Texture2D BuildEye(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float top = MathF.Sqrt(x * x + (y - 0.62f) * (y - 0.62f)) - 0.98f;
            float bot = MathF.Sqrt(x * x + (y + 0.62f) * (y + 0.62f)) - 0.98f;
            float ring = MathF.Abs(MathF.Max(top, bot)) - 0.095f;
            float d = MathF.Sqrt(x * x + y * y);
            return MathF.Min(ring, MathF.Max(d - 0.28f, 0.11f - d));
        });

        private static Texture2D BuildCrosshair(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float d = MathF.Sqrt(x * x + y * y);
            float ring = MathF.Abs(d - 0.56f) - 0.08f;
            float dot = d - 0.13f;
            float t = SdSeg(x, y, 0f, -0.82f, 0f, -0.34f) - 0.07f;
            float b = SdSeg(x, y, 0f, 0.34f, 0f, 0.82f) - 0.07f;
            float l = SdSeg(x, y, -0.82f, 0f, -0.34f, 0f) - 0.07f;
            float r = SdSeg(x, y, 0.34f, 0f, 0.82f, 0f) - 0.07f;
            return MathF.Min(MathF.Min(ring, dot), MathF.Min(MathF.Min(t, b), MathF.Min(l, r)));
        });

        private static Texture2D BuildFire(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float baseC = MathF.Sqrt(x * x + (y - 0.22f) * (y - 0.22f)) - 0.48f;
            float tip = SdSeg(x, y, 0f, -0.74f, 0f, 0.22f) - (0.44f * Math.Clamp((y + 0.78f) / 1.05f, 0.06f, 1f));
            float tongue = SdSeg(x, y, 0.24f, -0.34f, 0.16f, 0.20f) - 0.18f;
            float flame = MathF.Min(MathF.Min(baseC, tip), tongue);
            float inner = MathF.Sqrt(x * x + (y - 0.34f) * (y - 0.34f)) - 0.20f;
            return MathF.Max(flame, -inner);
        });

        private static Texture2D BuildHeart(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float ax = MathF.Abs(x);
            float ny = y + 0.10f;
            float lobe = MathF.Sqrt((ax - 0.34f) * (ax - 0.34f) + (ny + 0.24f) * (ny + 0.24f)) - 0.38f;
            float bottom = SdSeg(ax, ny, 0.56f, -0.02f, 0f, 0.68f) - 0.16f;
            float fillTri = MathF.Max(ax + ny - 0.66f, MathF.Max(-ny - 0.24f, ny - 0.68f));
            return MathF.Min(lobe, MathF.Min(bottom, fillTri));
        });

        private static Texture2D BuildStar(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float r = MathF.Sqrt(x * x + y * y);
            float ang = MathF.Atan2(y, x) + MathF.PI * 0.5f;
            float sector = (2f * MathF.PI) / 5f;
            float a = ((ang % sector) + sector) % sector - sector * 0.5f;
            float rad = 0.38f + 0.44f * MathF.Pow(MathF.Max(0f, MathF.Cos(a * 2.5f)), 1.6f);
            return r - rad;
        });

        private static Texture2D BuildHook(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float ring = MathF.Abs(MathF.Sqrt((x - 0.18f) * (x - 0.18f) + (y + 0.58f) * (y + 0.58f)) - 0.18f) - 0.075f;
            float shaft = SdSeg(x, y, 0.18f, -0.38f, 0.18f, 0.26f) - 0.085f;
            float jArc = MathF.Max(MathF.Abs(MathF.Sqrt((x + 0.12f) * (x + 0.12f) + (y - 0.26f) * (y - 0.26f)) - 0.30f) - 0.085f, -(y - 0.26f));
            float barb = SdSeg(x, y, -0.42f, 0.24f, -0.22f, 0.02f) - 0.075f;
            return MathF.Min(MathF.Min(ring, shaft), MathF.Min(jArc, barb));
        });

        // --- 11 New v0.7.0 Vector Icons ---
        private static Texture2D BuildTorch(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float stick = SdSeg(x, y, -0.14f, 0.74f, 0.06f, -0.02f) - 0.11f;
            float collar = SdBox(x - 0.06f, y + 0.04f, 0.20f, 0.08f, 0.03f);
            float flame = MathF.Min(
                MathF.Sqrt((x - 0.08f) * (x - 0.08f) + (y + 0.34f) * (y + 0.34f)) - 0.26f,
                SdSeg(x, y, 0.08f, -0.78f, 0.08f, -0.34f) - (0.24f * Math.Clamp((y + 0.80f) / 0.52f, 0.05f, 1f)));
            return MathF.Min(MathF.Min(stick, collar), flame);
        });

        private static Texture2D BuildMap(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            // Folded 3-panel map with pin marker
            float p1 = SdBox(x + 0.46f, y - 0.04f, 0.20f, 0.56f, 0.04f);
            float p2 = SdBox(x, y + 0.04f, 0.20f, 0.56f, 0.04f);
            float p3 = SdBox(x - 0.46f, y - 0.04f, 0.20f, 0.56f, 0.04f);
            float folds = MathF.Min(p1, MathF.Min(p2, p3));
            float cut1 = SdSeg(x, y, -0.23f, -0.7f, -0.23f, 0.7f) - 0.035f;
            float cut2 = SdSeg(x, y, 0.23f, -0.7f, 0.23f, 0.7f) - 0.035f;
            float pinHole = MathF.Sqrt(x * x + (y + 0.10f) * (y + 0.10f)) - 0.14f;
            return MathF.Max(MathF.Max(folds, -MathF.Min(cut1, cut2)), -pinHole);
        });

        private static Texture2D BuildPotion(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float bulb = MathF.Sqrt(x * x + (y - 0.24f) * (y - 0.24f)) - 0.50f;
            float neck = SdBox(x, y + 0.34f, 0.18f, 0.26f, 0.04f);
            float rim = SdBox(x, y + 0.62f, 0.28f, 0.09f, 0.04f);
            float bottle = MathF.Min(bulb, MathF.Min(neck, rim));
            float liquidCut = MathF.Max(MathF.Sqrt(x * x + (y - 0.24f) * (y - 0.24f)) - 0.36f, y - 0.22f);
            return MathF.Max(bottle, -liquidCut);
        });

        private static Texture2D BuildWings(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float ax = MathF.Abs(x);
            float f1 = SdSeg(ax, y, 0.08f, 0.26f, 0.80f, -0.52f) - 0.14f;
            float f2 = SdSeg(ax, y, 0.10f, 0.36f, 0.72f, -0.08f) - 0.12f;
            float f3 = SdSeg(ax, y, 0.10f, 0.44f, 0.54f, 0.32f) - 0.10f;
            return MathF.Min(f1, MathF.Min(f2, f3));
        });

        private static Texture2D BuildChest(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float box = SdBox(x, y - 0.04f, 0.70f, 0.54f, 0.12f);
            float seam = SdBox(x, y + 0.08f, 0.72f, 0.045f, 0.01f);
            float latch = SdBox(x, y - 0.06f, 0.16f, 0.18f, 0.04f);
            return MathF.Min(MathF.Max(box, -seam), latch);
        });

        private static Texture2D BuildCamera(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float body = SdBox(x, y - 0.08f, 0.72f, 0.48f, 0.14f);
            float hump = SdBox(x, y + 0.44f, 0.30f, 0.16f, 0.08f);
            float shell = MathF.Min(body, hump);
            float dLens = MathF.Sqrt(x * x + (y - 0.08f) * (y - 0.08f));
            float lensCut = dLens - 0.30f;
            float lensDot = dLens - 0.16f;
            return MathF.Min(MathF.Max(shell, -lensCut), lensDot);
        });

        private static Texture2D BuildScrollUp(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float top = MathF.Min(SdSeg(x, y, 0f, -0.58f, -0.56f, -0.06f), SdSeg(x, y, 0f, -0.58f, 0.56f, -0.06f)) - 0.11f;
            float bot = MathF.Min(SdSeg(x, y, 0f, 0.04f, -0.56f, 0.56f), SdSeg(x, y, 0f, 0.04f, 0.56f, 0.56f)) - 0.11f;
            return MathF.Min(top, bot);
        });

        private static Texture2D BuildScrollDown(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float top = MathF.Min(SdSeg(x, y, 0f, -0.04f, -0.56f, -0.56f), SdSeg(x, y, 0f, -0.04f, 0.56f, -0.56f)) - 0.11f;
            float bot = MathF.Min(SdSeg(x, y, 0f, 0.58f, -0.56f, 0.06f), SdSeg(x, y, 0f, 0.58f, 0.56f, 0.06f)) - 0.11f;
            return MathF.Min(top, bot);
        });

        private static Texture2D BuildLock(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float body = SdBox(x, y - 0.24f, 0.56f, 0.44f, 0.12f);
            float shackle = MathF.Max(MathF.Abs(MathF.Sqrt(x * x + (y + 0.22f) * (y + 0.22f)) - 0.34f) - 0.09f, y + 0.22f);
            float legs = MathF.Min(SdSeg(x, y, -0.34f, -0.22f, -0.34f, -0.04f), SdSeg(x, y, 0.34f, -0.22f, 0.34f, -0.04f)) - 0.09f;
            float keyhole = MathF.Min(MathF.Sqrt(x * x + (y - 0.16f) * (y - 0.16f)) - 0.11f, SdSeg(x, y, 0f, 0.18f, 0f, 0.40f) - 0.06f);
            return MathF.Max(MathF.Min(body, MathF.Min(shackle, legs)), -keyhole);
        });

        private static Texture2D BuildRadial(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float d = MathF.Sqrt(x * x + y * y);
            float outerRing = MathF.Abs(d - 0.68f) - 0.085f;
            float hub = MathF.Abs(d - 0.22f) - 0.075f;
            float s1 = SdSeg(x, y, 0f, -0.68f, 0f, -0.24f) - 0.065f;
            float s2 = SdSeg(x, y, 0f, 0.24f, 0f, 0.68f) - 0.065f;
            float s3 = SdSeg(x, y, -0.59f, -0.34f, -0.20f, -0.12f) - 0.065f;
            float s4 = SdSeg(x, y, 0.20f, 0.12f, 0.59f, 0.34f) - 0.065f;
            float s5 = SdSeg(x, y, 0.59f, -0.34f, 0.20f, -0.12f) - 0.065f;
            float s6 = SdSeg(x, y, -0.20f, 0.12f, -0.59f, 0.34f) - 0.065f;
            float spokes = MathF.Min(MathF.Min(s1, s2), MathF.Min(MathF.Min(s3, s4), MathF.Min(s5, s6)));
            return MathF.Min(MathF.Min(outerRing, hub), spokes);
        });

        private static Texture2D BuildHome(GraphicsDevice gd) => BakeSdf(gd, (x, y) =>
        {
            float roofL = SdSeg(x, y, 0f, -0.70f, -0.74f, -0.02f) - 0.11f;
            float roofR = SdSeg(x, y, 0f, -0.70f, 0.74f, -0.02f) - 0.11f;
            float wall = SdBox(x, y - 0.24f, 0.52f, 0.44f, 0.06f);
            float door = SdBox(x, y - 0.42f, 0.18f, 0.28f, 0.04f);
            return MathF.Min(MathF.Min(roofL, roofR), MathF.Max(wall, -door));
        });
    }
}
