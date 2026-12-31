using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;

namespace UniversalKbmBridge.UI
{
    public static class OverlayTheme
    {
        private const int BtnTexSize = 128;
        private const int PanelTexSize = 64;
        private const int PanelCorner = 16;

        private static Texture2D _circleShadow;
        private static Texture2D _circleGlass;
        private static Texture2D _circleRim;
        private static Texture2D _circleInnerRim;
        private static Texture2D _circleGlow;

        private static Texture2D _squircleShadow;
        private static Texture2D _squircleGlass;
        private static Texture2D _squircleRim;
        private static Texture2D _squircleInnerRim;

        private static Texture2D _panelFill;
        private static Texture2D _panelBorder;
        private static Texture2D _panelShadow;
        private static Texture2D _stickDome;
        private static Texture2D _stickGuide;
        private static Texture2D _gamepadNeonGlow;
        private static Texture2D _gamepadNeonBody;
        private static Texture2D _f5EyeIcon;

        private static bool _initialized;

        public static Texture2D F5EyeIcon => _f5EyeIcon;

        public static bool IsReady => _circleGlass != null && _panelFill != null;

        public static void EnsureLoaded()
        {
            if (_initialized)
                return;

            _initialized = true;
            try
            {
                GraphicsDevice gd = Main.instance?.GraphicsDevice;
                if (gd == null)
                    return;

                BuildCircleTextures(gd);
                BuildSquircleTextures(gd);
                BuildPanelTextures(gd);
                BuildJoystickTextures(gd);
                BuildNeonGamepadTextures(gd);
                _f5EyeIcon = BuildF5EyeIcon(gd);
            }
            catch
            {
                _circleGlass = null;
                _panelFill = null;
            }
        }

        public static void Unload()
        {
            Texture2D[] all = new[]
            {
                _circleShadow, _circleGlass, _circleRim, _circleInnerRim, _circleGlow,
                _squircleShadow, _squircleGlass, _squircleRim, _squircleInnerRim,
                _panelFill, _panelBorder, _panelShadow, _stickDome, _stickGuide,
                _gamepadNeonGlow, _gamepadNeonBody, _f5EyeIcon
            };

            _circleShadow = _circleGlass = _circleRim = _circleInnerRim = _circleGlow = null;
            _squircleShadow = _squircleGlass = _squircleRim = _squircleInnerRim = null;
            _panelFill = _panelBorder = _panelShadow = _stickDome = _stickGuide = null;
            _gamepadNeonGlow = _gamepadNeonBody = _f5EyeIcon = null;
            _initialized = false;

            Main.QueueMainThreadAction(() =>
            {
                for (int i = 0; i < all.Length; i++)
                {
                    try { all[i]?.Dispose(); } catch { }
                }
            });
        }

        private static float SdfRoundedBox(float px, float py, float halfW, float halfH, float radius)
        {
            float qx = MathF.Abs(px) - (halfW - radius);
            float qy = MathF.Abs(py) - (halfH - radius);
            float ox = MathF.Max(qx, 0f);
            float oy = MathF.Max(qy, 0f);
            return MathF.Sqrt(ox * ox + oy * oy) + MathF.Min(MathF.Max(qx, qy), 0f) - radius;
        }

        private static void BuildCircleTextures(GraphicsDevice gd)
        {
            const int s = BtnTexSize;
            float half = (s - 1) * 0.5f;
            float rOuter = half - 8f;
            float rRimIn = rOuter - 3.6f;
            float rInnerIn = rRimIn - 2.2f;

            var shadow = new Color[s * s];
            var glass = new Color[s * s];
            var rim = new Color[s * s];
            var inner = new Color[s * s];
            var glow = new Color[s * s];

            for (int y = 0; y < s; y++)
            {
                float dy = y - half;
                float ny = dy / rOuter;
                for (int x = 0; x < s; x++)
                {
                    float dx = x - half;
                    float d = MathF.Sqrt(dx * dx + dy * dy);
                    int idx = y * s + x;

                    // Soft drop shadow (slightly lower)
                    float dSh = MathF.Sqrt(dx * dx + (dy - 2.5f) * (dy - 2.5f));
                    float shA = Math.Clamp((rOuter + 7.5f - dSh) / 10.5f, 0f, 1f);
                    shA = shA * shA * 0.52f;
                    shadow[idx] = shA > 0.002f ? new Color(0f, 0f, 0f, shA) : Color.Transparent;

                    // Frosted glass body with subtle top-left specular crescent
                    float fillA = Math.Clamp(rOuter - d + 0.85f, 0f, 1f);
                    if (fillA > 0f)
                    {
                        float topSheen = Math.Clamp((-ny + 0.45f) * 0.55f, 0f, 1f);
                        float edgeShade = Math.Clamp(1f - (d / rOuter) * 0.18f, 0.78f, 1f);
                        float lum = Math.Clamp(0.84f * edgeShade + topSheen * 0.22f, 0f, 1f);
                        glass[idx] = new Color(lum, lum, lum, 1f) * fillA;
                    }

                    // Crisp outer bevel ring
                    float rimA = Math.Clamp(Math.Min(rOuter - d + 0.8f, d - rRimIn + 0.8f), 0f, 1f);
                    rim[idx] = rimA > 0f ? Color.White * rimA : Color.Transparent;

                    // Delicate top inner glass highlight arc
                    float inA = Math.Clamp(Math.Min(rRimIn - d + 0.7f, d - rInnerIn + 0.7f), 0f, 1f);
                    float topArc = Math.Clamp(-ny * 0.9f + 0.35f, 0.12f, 1f);
                    inner[idx] = inA > 0f ? Color.White * (inA * topArc * 0.42f) : Color.Transparent;

                    // Soft radial inner glow for active/latched state
                    float gA = Math.Clamp(1f - d / (rOuter + 4f), 0f, 1f);
                    gA = MathF.Pow(gA, 1.45f);
                    glow[idx] = gA > 0.002f ? Color.White * gA : Color.Transparent;
                }
            }

            _circleShadow = new Texture2D(gd, s, s); _circleShadow.SetData(shadow);
            _circleGlass = new Texture2D(gd, s, s); _circleGlass.SetData(glass);
            _circleRim = new Texture2D(gd, s, s); _circleRim.SetData(rim);
            _circleInnerRim = new Texture2D(gd, s, s); _circleInnerRim.SetData(inner);
            _circleGlow = new Texture2D(gd, s, s); _circleGlow.SetData(glow);
        }

        private static void BuildSquircleTextures(GraphicsDevice gd)
        {
            const int s = BtnTexSize;
            float half = (s - 1) * 0.5f;
            float boxHalf = half - 8f;
            const float rad = 26f;

            var shadow = new Color[s * s];
            var glass = new Color[s * s];
            var rim = new Color[s * s];
            var inner = new Color[s * s];

            for (int y = 0; y < s; y++)
            {
                float dy = y - half;
                float ny = dy / boxHalf;
                for (int x = 0; x < s; x++)
                {
                    float dx = x - half;
                    float sd = SdfRoundedBox(dx, dy, boxHalf, boxHalf, rad);
                    int idx = y * s + x;

                    float sdSh = SdfRoundedBox(dx, dy - 2.5f, boxHalf + 1.5f, boxHalf + 1.5f, rad + 1.5f);
                    float shA = Math.Clamp((7.0f - sdSh) / 10.0f, 0f, 1f);
                    shA = shA * shA * 0.52f;
                    shadow[idx] = shA > 0.002f ? new Color(0f, 0f, 0f, shA) : Color.Transparent;

                    float fillA = Math.Clamp(-sd + 0.85f, 0f, 1f);
                    if (fillA > 0f)
                    {
                        float topSheen = Math.Clamp((-ny + 0.42f) * 0.52f, 0f, 1f);
                        float lum = Math.Clamp(0.82f + topSheen * 0.24f, 0f, 1f);
                        glass[idx] = new Color(lum, lum, lum, 1f) * fillA;
                    }

                    float rimA = Math.Clamp(Math.Min(-sd + 0.8f, sd + 3.6f + 0.8f), 0f, 1f);
                    rim[idx] = rimA > 0f ? Color.White * rimA : Color.Transparent;

                    float inA = Math.Clamp(Math.Min(-(sd + 3.6f) + 0.7f, (sd + 5.8f) + 0.7f), 0f, 1f);
                    float topArc = Math.Clamp(-ny * 0.85f + 0.35f, 0.12f, 1f);
                    inner[idx] = inA > 0f ? Color.White * (inA * topArc * 0.40f) : Color.Transparent;
                }
            }

            _squircleShadow = new Texture2D(gd, s, s); _squircleShadow.SetData(shadow);
            _squircleGlass = new Texture2D(gd, s, s); _squircleGlass.SetData(glass);
            _squircleRim = new Texture2D(gd, s, s); _squircleRim.SetData(rim);
            _squircleInnerRim = new Texture2D(gd, s, s); _squircleInnerRim.SetData(inner);
        }

        private static void BuildPanelTextures(GraphicsDevice gd)
        {
            const int s = PanelTexSize;
            float half = (s - 1) * 0.5f;
            float boxHalf = half - 1.5f;
            const float rad = 13.5f;

            var fill = new Color[s * s];
            var border = new Color[s * s];
            var shadow = new Color[s * s];

            for (int y = 0; y < s; y++)
            {
                float dy = y - half;
                float ny = dy / boxHalf;
                for (int x = 0; x < s; x++)
                {
                    float dx = x - half;
                    float sd = SdfRoundedBox(dx, dy, boxHalf, boxHalf, rad);
                    int idx = y * s + x;

                    float fA = Math.Clamp(-sd + 0.75f, 0f, 1f);
                    if (fA > 0f)
                    {
                        float sheen = Math.Clamp((-ny + 0.5f) * 0.20f, 0f, 0.20f);
                        float lum = Math.Clamp(0.86f + sheen, 0f, 1f);
                        fill[idx] = new Color(lum, lum, lum, 1f) * fA;
                    }

                    float bA = Math.Clamp(Math.Min(-sd + 0.75f, sd + 2.2f + 0.75f), 0f, 1f);
                    border[idx] = bA > 0f ? Color.White * bA : Color.Transparent;

                    float shSd = SdfRoundedBox(dx, dy, half - 4f, half - 4f, rad);
                    float sA = Math.Clamp((4.5f - shSd) / 6.5f, 0f, 1f);
                    shadow[idx] = sA > 0.002f ? new Color(0f, 0f, 0f, sA * sA * 0.48f) : Color.Transparent;
                }
            }

            _panelFill = new Texture2D(gd, s, s); _panelFill.SetData(fill);
            _panelBorder = new Texture2D(gd, s, s); _panelBorder.SetData(border);
            _panelShadow = new Texture2D(gd, s, s); _panelShadow.SetData(shadow);
        }

        private static void BuildJoystickTextures(GraphicsDevice gd)
        {
            const int s = BtnTexSize;
            float half = (s - 1) * 0.5f;
            float rOuter = half - 6f;

            var dome = new Color[s * s];
            var guide = new Color[s * s];

            for (int y = 0; y < s; y++)
            {
                float dy = y - half;
                for (int x = 0; x < s; x++)
                {
                    float dx = x - half;
                    float d = MathF.Sqrt(dx * dx + dy * dy);
                    int idx = y * s + x;

                    // 3D shaded glass thumbstick dome
                    float fillA = Math.Clamp(rOuter - d + 0.85f, 0f, 1f);
                    if (fillA > 0f)
                    {
                        float specD = MathF.Sqrt((dx + rOuter * 0.25f) * (dx + rOuter * 0.25f) + (dy + rOuter * 0.28f) * (dy + rOuter * 0.28f));
                        float spec = Math.Clamp(1f - specD / (rOuter * 0.78f), 0f, 1f);
                        float edge = Math.Clamp(1f - (d / rOuter) * 0.35f, 0.58f, 1f);
                        float lum = Math.Clamp(edge * 0.76f + spec * spec * 0.42f, 0f, 1f);
                        dome[idx] = new Color(lum, lum, lum, 1f) * fillA;
                    }

                    // Subtle concentric inner guide ring + cardinal micro-ticks
                    float gRingR = rOuter * 0.54f;
                    float gA = Math.Clamp(1.3f - MathF.Abs(d - gRingR), 0f, 1f) * 0.35f;
                    if (d > rOuter * 0.78f && d < rOuter * 0.90f)
                    {
                        if (MathF.Abs(dx) < 1.8f || MathF.Abs(dy) < 1.8f)
                            gA = Math.Max(gA, 0.45f);
                    }
                    guide[idx] = gA > 0.002f ? Color.White * gA : Color.Transparent;
                }
            }

            _stickDome = new Texture2D(gd, s, s); _stickDome.SetData(dome);
            _stickGuide = new Texture2D(gd, s, s); _stickGuide.SetData(guide);
        }

        public static void DrawNineSlice(SpriteBatch sb, Texture2D tex, Rectangle dest, Color color, int maxCorner = 14)
        {
            if (tex == null || dest.Width <= 0 || dest.Height <= 0)
                return;

            int srcC = PanelCorner;
            int srcMid = PanelTexSize - srcC * 2;
            int dstC = Math.Min(maxCorner, Math.Min(dest.Width / 2, dest.Height / 2));
            int dstMidW = Math.Max(0, dest.Width - dstC * 2);
            int dstMidH = Math.Max(0, dest.Height - dstC * 2);

            int x0 = dest.X, x1 = dest.X + dstC, x2 = dest.Right - dstC;
            int y0 = dest.Y, y1 = dest.Y + dstC, y2 = dest.Bottom - dstC;

            // Corners
            sb.Draw(tex, new Rectangle(x0, y0, dstC, dstC), new Rectangle(0, 0, srcC, srcC), color);
            sb.Draw(tex, new Rectangle(x2, y0, dstC, dstC), new Rectangle(PanelTexSize - srcC, 0, srcC, srcC), color);
            sb.Draw(tex, new Rectangle(x0, y2, dstC, dstC), new Rectangle(0, PanelTexSize - srcC, srcC, srcC), color);
            sb.Draw(tex, new Rectangle(x2, y2, dstC, dstC), new Rectangle(PanelTexSize - srcC, PanelTexSize - srcC, srcC, srcC), color);

            // Edges
            if (dstMidW > 0)
            {
                sb.Draw(tex, new Rectangle(x1, y0, dstMidW, dstC), new Rectangle(srcC, 0, srcMid, srcC), color);
                sb.Draw(tex, new Rectangle(x1, y2, dstMidW, dstC), new Rectangle(srcC, PanelTexSize - srcC, srcMid, srcC), color);
            }
            if (dstMidH > 0)
            {
                sb.Draw(tex, new Rectangle(x0, y1, dstC, dstMidH), new Rectangle(0, srcC, srcC, srcMid), color);
                sb.Draw(tex, new Rectangle(x2, y1, dstC, dstMidH), new Rectangle(PanelTexSize - srcC, srcC, srcC, srcMid), color);
            }

            // Center
            if (dstMidW > 0 && dstMidH > 0)
                sb.Draw(tex, new Rectangle(x1, y1, dstMidW, dstMidH), new Rectangle(srcC, srcC, srcMid, srcMid), color);
        }

        public static void DrawGlassPanel(SpriteBatch sb, Texture2D pixel, Rectangle rect, Color fill, Color border, int corner = 14)
        {
            if (_panelFill != null && _panelBorder != null && _panelShadow != null)
            {
                var shRect = new Rectangle(rect.X - 4, rect.Y - 1, rect.Width + 8, rect.Height + 9);
                DrawNineSlice(sb, _panelShadow, shRect, Color.White, corner + 3);
                DrawNineSlice(sb, _panelFill, rect, fill, corner);
                DrawNineSlice(sb, _panelBorder, rect, border, corner);
            }
            else
            {
                sb.Draw(pixel, rect, fill);
                sb.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, 2), border);
                sb.Draw(pixel, new Rectangle(rect.X, rect.Bottom - 2, rect.Width, 2), border);
                sb.Draw(pixel, new Rectangle(rect.X, rect.Y, 2, rect.Height), border);
                sb.Draw(pixel, new Rectangle(rect.Right - 2, rect.Y, 2, rect.Height), border);
            }
        }

        public static void DrawStatusDot(SpriteBatch sb, Texture2D pixel, int x, int y, int size, Color color, bool glow)
        {
            if (_circleGlass != null)
            {
                if (glow && _circleGlow != null)
                    sb.Draw(_circleGlow, new Rectangle(x - 4, y - 4, size + 8, size + 8), color * 0.78f);
                sb.Draw(_circleGlass, new Rectangle(x, y, size, size), color);
            }
            else
            {
                sb.Draw(pixel, new Rectangle(x, y, size, size), color);
            }
        }

        public static void DrawCapsulePill(
            SpriteBatch sb,
            Texture2D pixel,
            DynamicSpriteFont font,
            Rectangle rect,
            string label,
            bool active,
            Color accent,
            float opacity,
            float textScale,
            bool showStatusDot = false)
        {
            Color fill = active
                ? Color.Lerp(new Color(14, 24, 44), accent, 0.36f) * Math.Min(0.96f, opacity + 0.14f)
                : new Color(11, 18, 34) * opacity;

            Color border = active
                ? Color.Lerp(accent, Color.White, 0.45f)
                : accent * 0.72f;

            int corner = Math.Max(8, Math.Min(16, rect.Height / 2));
            DrawGlassPanel(sb, pixel, rect, fill, border, corner);

            int dotOffset = 0;
            if (showStatusDot)
            {
                int dotSize = Math.Max(7, Math.Min(11, rect.Height / 4));
                int dotX = rect.X + Math.Max(8, rect.Height / 3);
                int dotY = rect.Y + (rect.Height - dotSize) / 2;
                Color dotCol = active ? accent : new Color(71, 85, 105);
                DrawStatusDot(sb, pixel, dotX, dotY, dotSize, dotCol, active);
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

            Color textCol = active ? Color.White : Color.Lerp(accent, Color.White, 0.25f);
            Utils.DrawBorderStringFourWay(
                sb,
                font,
                label,
                rect.X + dotOffset + (rect.Width - dotOffset - tsz.X) * 0.5f,
                rect.Y + (rect.Height - tsz.Y) * 0.5f + 2f,
                textCol,
                Color.Black * 0.85f,
                Vector2.Zero,
                textScale);
        }

        public static void DrawButtonShell(
            SpriteBatch sb,
            Texture2D pixel,
            int cx,
            int cy,
            int radiusPx,
            bool circular,
            bool active,
            bool latched,
            bool selected,
            bool editMode,
            Color accent,
            float opacity)
        {
            // Tactile 93% press-shrink while actively pressed (outside Edit mode)
            int effR = (active && !editMode) ? Math.Max(16, (int)(radiusPx * 0.93f)) : radiusPx;
            int pad = Math.Max(4, (int)(effR * 0.14f));
            var texRect = new Rectangle(cx - effR - pad, cy - effR - pad, (effR + pad) * 2, (effR + pad) * 2);

            Color fill = active
                ? Color.Lerp(new Color(14, 24, 44), accent, 0.52f) * Math.Min(0.95f, opacity + 0.24f)
                : (latched
                    ? Color.Lerp(new Color(14, 24, 44), accent, 0.30f) * Math.Min(0.92f, opacity + 0.16f)
                    : new Color(11, 18, 34) * (opacity * 0.84f));

            Color border = selected
                ? Color.White
                : (editMode
                    ? new Color(250, 204, 21)
                    : (active || latched ? Color.Lerp(accent, Color.White, 0.45f) : accent * Math.Min(1f, opacity + 0.24f)));

            Texture2D shTex = circular ? _circleShadow : _squircleShadow;
            Texture2D glTex = circular ? _circleGlass : _squircleGlass;
            Texture2D rmTex = circular ? _circleRim : _squircleRim;
            Texture2D inTex = circular ? _circleInnerRim : _squircleInnerRim;

            if (glTex != null && rmTex != null)
            {
                if (shTex != null)
                    sb.Draw(shTex, texRect, Color.White * Math.Min(1f, opacity + 0.15f));

                sb.Draw(glTex, texRect, fill);

                if ((active || latched) && _circleGlow != null)
                    sb.Draw(_circleGlow, texRect, accent * (active ? 0.48f : 0.30f));

                if (inTex != null)
                    sb.Draw(inTex, texRect, Color.White * (active ? 0.90f : 0.55f));

                sb.Draw(rmTex, texRect, border);

                if (selected)
                {
                    var haloRect = new Rectangle(texRect.X - 5, texRect.Y - 5, texRect.Width + 10, texRect.Height + 10);
                    sb.Draw(rmTex, haloRect, new Color(56, 189, 248));
                }
            }
            else
            {
                var rect = new Rectangle(cx - effR, cy - effR, effR * 2, effR * 2);
                DrawGlassPanel(sb, pixel, rect, fill, border, circular ? effR : 10);
            }

            // Sleek luminous pill indicator on top-right when toggle-latched
            if (latched && _circleGlass != null)
            {
                int dot = Math.Max(8, effR / 5);
                float off = circular ? effR * 0.54f : effR * 0.64f;
                int dx = cx + (int)off - dot / 2;
                int dy = cy - (int)off - dot / 2;
                if (_circleGlow != null)
                    sb.Draw(_circleGlow, new Rectangle(dx - 4, dy - 4, dot + 8, dot + 8), accent * 0.85f);
                sb.Draw(_circleGlass, new Rectangle(dx, dy, dot, dot), Color.White);
            }
        }

        public static void DrawJoystickShell(
            SpriteBatch sb,
            Texture2D pixel,
            int cx,
            int cy,
            int radiusPx,
            int kx,
            int ky,
            int knobRadiusPx,
            bool active,
            bool selected,
            bool editMode,
            bool hiddenStick,
            Color stickColor,
            float opacity)
        {
            float effOp = hiddenStick ? 0.34f : opacity;
            int pad = Math.Max(6, (int)(radiusPx * 0.13f));
            var baseRect = new Rectangle(cx - radiusPx - pad, cy - radiusPx - pad, (radiusPx + pad) * 2, (radiusPx + pad) * 2);

            Color ringColor = selected
                ? Color.White
                : (editMode
                    ? (hiddenStick ? new Color(248, 113, 113) : new Color(250, 204, 21))
                    : (active ? Color.Lerp(stickColor, Color.White, 0.25f) : stickColor * 0.78f));

            if (_circleGlass != null && _circleRim != null)
            {
                if (_circleShadow != null)
                    sb.Draw(_circleShadow, baseRect, Color.White * effOp);

                sb.Draw(_circleGlass, baseRect, new Color(10, 17, 32) * (effOp * 0.68f));

                if (active && _circleGlow != null)
                    sb.Draw(_circleGlow, baseRect, stickColor * 0.26f);

                if (_stickGuide != null)
                    sb.Draw(_stickGuide, baseRect, stickColor * (active ? 0.70f : 0.40f));

                if (_circleInnerRim != null)
                    sb.Draw(_circleInnerRim, baseRect, Color.White * (effOp * 0.45f));

                sb.Draw(_circleRim, baseRect, ringColor * Math.Min(1f, effOp + 0.15f));

                if (selected)
                {
                    var halo = new Rectangle(baseRect.X - 5, baseRect.Y - 5, baseRect.Width + 10, baseRect.Height + 10);
                    sb.Draw(_circleRim, halo, new Color(56, 189, 248));
                }
            }
            else
            {
                DrawGlassPanel(sb, pixel, new Rectangle(cx - radiusPx, cy - radiusPx, radiusPx * 2, radiusPx * 2), new Color(10, 17, 32) * effOp, ringColor, radiusPx);
            }

            // 3D Glass Thumbstick Dome
            int kPad = Math.Max(4, (int)(knobRadiusPx * 0.14f));
            var knobRect = new Rectangle(kx - knobRadiusPx - kPad, ky - knobRadiusPx - kPad, (knobRadiusPx + kPad) * 2, (knobRadiusPx + kPad) * 2);

            if (_stickDome != null && _circleRim != null)
            {
                if (_circleShadow != null)
                    sb.Draw(_circleShadow, knobRect, Color.White * Math.Min(1f, effOp + 0.15f));

                Color domeTint = active
                    ? Color.Lerp(stickColor, Color.White, 0.22f) * Math.Min(0.95f, effOp + 0.22f)
                    : Color.Lerp(new Color(28, 42, 68), stickColor, 0.22f) * Math.Min(0.92f, effOp + 0.15f);
                sb.Draw(_stickDome, knobRect, domeTint);

                if (active && _circleGlow != null)
                    sb.Draw(_circleGlow, knobRect, Color.White * 0.32f);

                Color knobRim = selected
                    ? stickColor
                    : (editMode ? new Color(250, 204, 21) : (active ? Color.White : stickColor * Math.Min(1f, effOp + 0.15f)));
                sb.Draw(_circleRim, knobRect, knobRim);
            }
            else
            {
                sb.Draw(pixel, new Rectangle(kx - knobRadiusPx, ky - knobRadiusPx, knobRadiusPx * 2, knobRadiusPx * 2), stickColor * effOp);
            }
        }

        private static float SdfCapsule(float px, float py, float ax, float ay, float bx, float by, float r)
        {
            float pax = px - ax, pay = py - ay;
            float bax = bx - ax, bay = by - ay;
            float denom = MathF.Max(0.0001f, bax * bax + bay * bay);
            float h = Math.Clamp((pax * bax + pay * bay) / denom, 0f, 1f);
            float dx = pax - bax * h;
            float dy = pay - bay * h;
            return MathF.Sqrt(dx * dx + dy * dy) - r;
        }

        private static float SmoothMin(float a, float b, float k)
        {
            float h = MathF.Max(k - MathF.Abs(a - b), 0f) / k;
            return MathF.Min(a, b) - h * h * k * 0.25f;
        }

        private static void BuildNeonGamepadTextures(GraphicsDevice gd)
        {
            const int w = 160;
            const int h = 104;
            float cx = (w - 1) * 0.5f;
            float cy = (h - 1) * 0.5f;

            var glow = new Color[w * h];
            var body = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                float py = y - cy;
                for (int x = 0; x < w; x++)
                {
                    float px = x - cx;
                    float ax = MathF.Abs(px);
                    int idx = y * w + x;

                    // Ergonomic dual-stick controller silhouette via smooth SDF union
                    float grip = SdfCapsule(ax, py, 33f, 2f, 46f, 26f, 15.5f);
                    float face = MathF.Sqrt((ax - 32f) * (ax - 32f) + (py + 4f) * (py + 4f)) - 21f;
                    float bridge = SdfRoundedBox(ax, py + 7f, 34f, 15f, 8f);
                    float bumper = SdfRoundedBox(ax - 32f, py + 25f, 13f, 3.8f, 3.2f);
                    float sd = SmoothMin(grip, face, 8f);
                    sd = SmoothMin(sd, bridge, 6f);
                    sd = SmoothMin(sd, bumper, 2.5f);

                    // Soft multi-layer neon bloom halo outside and just inside the contour
                    float distOutline = MathF.Abs(sd);
                    float outerBloom = sd >= 0f
                        ? Math.Clamp(1f - sd / 19f, 0f, 1f)
                        : Math.Clamp(1f - (-sd) / 13f, 0f, 1f) * 0.68f;
                    float haloA = outerBloom * outerBloom * 0.92f;
                    glow[idx] = haloA > 0.002f ? Color.White * haloA : Color.Transparent;

                    // Bold, crisp glowing neon silhouette outline + internal details so downscaling stays super legible
                    float lineA = Math.Clamp(3.8f - distOutline, 0f, 1f);

                    // Left D-pad cross at (-32, -5)
                    float dpadV = SdfRoundedBox(px + 32f, py + 5f, 3.0f, 8.8f, 1.1f);
                    float dpadH = SdfRoundedBox(px + 32f, py + 5f, 8.8f, 3.0f, 1.1f);
                    float dpadA = Math.Clamp(1.2f - MathF.Min(dpadV, dpadH), 0f, 1f);

                    // Right ABXY diamond at (+32, -5)
                    float dTop = MathF.Sqrt((px - 32f) * (px - 32f) + (py + 12.0f) * (py + 12.0f)) - 3.2f;
                    float dBot = MathF.Sqrt((px - 32f) * (px - 32f) + (py - 2.0f) * (py - 2.0f)) - 3.2f;
                    float dLft = MathF.Sqrt((px - 25.0f) * (px - 25.0f) + (py + 5f) * (py + 5f)) - 3.2f;
                    float dRgt = MathF.Sqrt((px - 39.0f) * (px - 39.0f) + (py + 5f) * (py + 5f)) - 3.2f;
                    float abxyA = Math.Clamp(1.1f - MathF.Min(MathF.Min(dTop, dBot), MathF.Min(dLft, dRgt)), 0f, 1f);

                    // Dual analog stick rings neatly inside lower bridge at (-14.5, +4.5) and (+14.5, +4.5)
                    float stickL = MathF.Abs(MathF.Sqrt((px + 14.5f) * (px + 14.5f) + (py - 4.5f) * (py - 4.5f)) - 5.4f) - 1.8f;
                    float stickR = MathF.Abs(MathF.Sqrt((px - 14.5f) * (px - 14.5f) + (py - 4.5f) * (py - 4.5f)) - 5.4f) - 1.8f;
                    float stickA = Math.Clamp(1.1f - MathF.Min(stickL, stickR), 0f, 1f);

                    // Center Guide / Home LED at (0, -7)
                    float guideD = MathF.Sqrt(px * px + (py + 7f) * (py + 7f)) - 2.8f;
                    float guideA = Math.Clamp(1.1f - guideD, 0f, 1f);

                    float detailA = MathF.Max(MathF.Max(dpadA, abxyA), MathF.Max(stickA, guideA));
                    float rimAndDetail = MathF.Max(lineA, detailA * 0.96f);
                    float interiorA = sd < 0f ? Math.Clamp(-sd * 0.40f, 0f, 0.36f) : 0f;

                    float finalA = MathF.Max(rimAndDetail, interiorA);
                    if (finalA > 0.002f)
                    {
                        float lum = rimAndDetail > 0.12f ? Math.Clamp(0.86f + rimAndDetail * 0.14f, 0f, 1f) : 0.28f;
                        body[idx] = new Color(lum, lum, lum, 1f) * finalA;
                    }
                }
            }

            _gamepadNeonGlow = new Texture2D(gd, w, h);
            _gamepadNeonGlow.SetData(glow);
            _gamepadNeonBody = new Texture2D(gd, w, h);
            _gamepadNeonBody.SetData(body);
        }

        public static void DrawNeonGamepadBadge(SpriteBatch sb, Texture2D pixel, Rectangle pillRect, bool expanded, Color neonColor)
        {
            // Subtle breathing neon pulse with translucent dark glass backing so it reads cleanly against bright sky/foliage
            float pulse = 0.5f + 0.5f * MathF.Sin((float)(Main.GlobalTimeWrappedHourly * 2.4));
            float baseAlpha = expanded ? 0.96f : (0.62f + pulse * 0.20f);
            float glowAlpha = expanded ? 0.82f : (0.42f + pulse * 0.24f);

            int iconH = Math.Max(42, (int)(pillRect.Height * 1.24f));
            int iconW = (int)(iconH * (160f / 104f));
            int cx = pillRect.X + pillRect.Width / 2;
            int cy = pillRect.Y + pillRect.Height / 2;
            var iconRect = new Rectangle(cx - iconW / 2, cy - iconH / 2, iconW, iconH);
            var backPill = new Rectangle(iconRect.X - 8, iconRect.Y - 3, iconRect.Width + 16, iconRect.Height + 6);

            DrawGlassPanel(sb, pixel, backPill, new Color(6, 12, 24) * (expanded ? 0.72f : 0.44f), neonColor * (expanded ? 0.70f : 0.30f), backPill.Height / 2);

            if (_gamepadNeonGlow != null && _gamepadNeonBody != null)
            {
                var outerGlowRect = new Rectangle(iconRect.X - 7, iconRect.Y - 5, iconRect.Width + 14, iconRect.Height + 10);
                sb.Draw(_gamepadNeonGlow, outerGlowRect, neonColor * (glowAlpha * 0.72f));
                sb.Draw(_gamepadNeonGlow, iconRect, Color.Lerp(neonColor, Color.White, 0.28f) * glowAlpha);
                sb.Draw(_gamepadNeonBody, iconRect, Color.Lerp(neonColor, Color.White, 0.48f) * baseAlpha);
            }
            else
            {
                DrawGlassPanel(sb, pixel, pillRect, new Color(8, 16, 30) * (baseAlpha * 0.6f), neonColor * baseAlpha, pillRect.Height / 2);
            }
        }

        private static Texture2D BuildF5EyeIcon(GraphicsDevice gd)
        {
            const int s = 64;
            float half = (s - 1) * 0.5f;
            float inv = 1f / (half * 0.84f);
            float aa = inv * 1.15f;
            var data = new Color[s * s];

            for (int y = 0; y < s; y++)
            {
                float ny = (y - half) * inv;
                for (int x = 0; x < s; x++)
                {
                    float nx = (x - half) * inv;
                    float top = MathF.Sqrt(nx * nx + (ny - 0.62f) * (ny - 0.62f)) - 0.98f;
                    float bot = MathF.Sqrt(nx * nx + (ny + 0.62f) * (ny + 0.62f)) - 0.98f;
                    float ring = MathF.Abs(MathF.Max(top, bot)) - 0.095f;
                    float d = MathF.Sqrt(nx * nx + ny * ny);
                    float sd = MathF.Min(ring, MathF.Max(d - 0.28f, 0.11f - d));

                    float a = Math.Clamp((aa - sd) / (aa * 2f), 0f, 1f);
                    if (a > 0.002f)
                        data[y * s + x] = Color.White * a;
                }
            }

            var tex = new Texture2D(gd, s, s);
            tex.SetData(data);
            return tex;
        }
    }
}
