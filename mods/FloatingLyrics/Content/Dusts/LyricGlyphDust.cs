#nullable enable
using System;
using FloatingLyrics.Config;
using FloatingLyrics.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace FloatingLyrics.Content.Dusts;

public sealed class LyricGlyphData
{
    public int LineGeneration;
    public int CharIndex;
    public int LineLength;
    public Vector2 AnchorWorldPos;
    public Vector2 LayoutOffset;
    public Vector2 ExitPosOffset;
    public Vector2 ExitVelocity;
    public float ExitAngularVel;
    public float TargetScale;
    public float AgeSec;
    public float ExitAgeSec;
    public bool Exiting;
    public bool FollowPlayer;
    public bool EmitLight;
    public float HeightOffset;
    public WorldLyricsStyle Style;
    public WorldLyricsExit ExitStyle;
    public Color BaseColor;
    public Color AccentColor;
}

public class LyricGlyphDust : ModDust
{
    public const int CellSize = 32;
    public const int AtlasCols = 16;
    public const int MusicNoteGlyphIndex = 95;
    private const float VanillaOrigin = 4f;
    private const float CenterDelta = (CellSize * 0.5f) - VanillaOrigin; // 12f

    public static readonly float[] GlyphAdvances =
    {
        10.0f, 11.8f, 13.1f, 19.8f, 16.8f, 23.2f, 20.5f, 8.6f, 11.8f, 11.8f, 13.2f, 19.8f,
        10.2f, 10.9f, 10.2f, 9.9f, 16.8f, 16.8f, 16.8f, 16.8f, 16.8f, 16.8f, 16.8f, 16.8f,
        16.8f, 16.8f, 10.6f, 10.6f, 19.8f, 19.8f, 19.8f, 14.4f, 23.2f, 18.5f, 18.2f, 17.6f,
        19.6f, 16.5f, 16.5f, 19.4f, 19.8f, 10.0f, 10.0f, 18.5f, 15.6f, 23.1f, 19.8f, 20.1f,
        17.6f, 20.1f, 18.4f, 17.3f, 16.5f, 19.3f, 18.5f, 25.4f, 18.4f, 17.4f, 17.4f, 11.8f,
        9.9f, 11.8f, 19.8f, 12.7f, 12.7f, 16.4f, 17.2f, 14.6f, 17.2f, 16.4f, 11.3f, 17.2f,
        17.1f, 9.4f, 9.4f, 16.2f, 9.4f, 24.1f, 17.1f, 16.6f, 17.2f, 17.2f, 12.6f, 14.7f,
        12.2f, 17.1f, 15.9f, 21.6f, 15.7f, 15.9f, 14.4f, 17.1f, 9.9f, 17.1f, 19.8f, 22.0f
    };

    public static int GetGlyphIndex(char c)
    {
        if (c == '~')
            return MusicNoteGlyphIndex;
        if (c >= 32 && c <= 126)
            return c - 32;
        return 0;
    }

    public static Rectangle GetGlyphFrame(int glyphIndex)
    {
        int idx = Math.Clamp(glyphIndex, 0, 95);
        int col = idx % AtlasCols;
        int row = idx / AtlasCols;
        return new Rectangle(col * CellSize, row * CellSize, CellSize, CellSize);
    }

    public static float GetGlyphAdvance(char c)
    {
        return GlyphAdvances[GetGlyphIndex(c)];
    }

    public override void OnSpawn(Dust dust)
    {
        dust.noGravity = true;
        dust.noLight = true;
        dust.velocity = Vector2.Zero;
        dust.rotation = 0f;
        dust.alpha = 255;
    }

    public override Color? GetAlpha(Dust dust, Color lightColor)
    {
        float opacity = Math.Clamp(1f - (dust.alpha / 255f), 0f, 1f);
        return dust.color * opacity;
    }

    public override bool Update(Dust dust)
    {
        if (dust.customData is not LyricGlyphData data)
        {
            dust.active = false;
            return false;
        }

        const float dt = 1f / 60f;
        data.AgeSec += dt;

        // Trigger exit if a newer line has taken over or lifetime exceeded
        int activeGen = WorldLyricsManager.CurrentGeneration;
        if (!data.Exiting && (data.LineGeneration != activeGen || data.AgeSec > 16f))
        {
            BeginExit(data);
        }

        // Force-clean glyphs older than 2 generations to keep dust count tiny
        if (activeGen - data.LineGeneration >= 2 && data.ExitAgeSec > 0.35f)
        {
            dust.active = false;
            return false;
        }

        // Smoothly follow player if FollowPlayer is enabled and not exiting
        if (data.FollowPlayer && !data.Exiting && Main.LocalPlayer is { active: true, dead: false } player)
        {
            Vector2 desiredAnchor = player.Center - new Vector2(0f, data.HeightOffset);
            data.AnchorWorldPos = Vector2.Lerp(data.AnchorWorldPos, desiredAnchor, 0.14f);
        }

        float staggerDelay = data.CharIndex * 0.022f;
        float enterT = Math.Clamp((data.AgeSec - staggerDelay) / 0.28f, 0f, 1f);
        float easedEnter = 1f - MathF.Pow(1f - enterT, 3f);

        float alpha = easedEnter;
        float scale = data.TargetScale;
        float rot = 0f;
        Vector2 animOffset = Vector2.Zero;

        // Style-specific enter & ambient float motion
        switch (data.Style)
        {
            case WorldLyricsStyle.Wave:
            {
                animOffset.Y = (1f - easedEnter) * 16f + MathF.Sin((data.AgeSec * 4.2f) - (data.CharIndex * 0.42f)) * 4.5f;
                rot = MathF.Cos((data.AgeSec * 4.2f) - (data.CharIndex * 0.42f)) * 0.05f;
                break;
            }

            case WorldLyricsStyle.Rise:
            {
                animOffset.Y = (1f - easedEnter) * 28f - (data.AgeSec * 1.4f);
                break;
            }

            case WorldLyricsStyle.Bounce:
            {
                float bounce = enterT < 1f
                    ? MathF.Sin(enterT * MathF.PI * 1.45f) * (1f - enterT) * 14f
                    : MathF.Abs(MathF.Sin((data.AgeSec * 3.4f) - (data.CharIndex * 0.35f))) * -4.5f;
                animOffset.Y = (1f - easedEnter) * 18f + bounce;
                scale = data.TargetScale * (0.65f + 0.35f * easedEnter);
                break;
            }

            case WorldLyricsStyle.Pop:
            {
                float overshoot = enterT < 1f
                    ? 1f + MathF.Sin(enterT * MathF.PI) * 0.32f
                    : 1f;
                scale = data.TargetScale * Math.Max(0.05f, easedEnter * overshoot);
                animOffset.Y = MathF.Sin((data.AgeSec * 2.8f) - (data.CharIndex * 0.25f)) * 2.0f;
                break;
            }

            case WorldLyricsStyle.RainbowWave:
            {
                animOffset.Y = (1f - easedEnter) * 16f + MathF.Sin((data.AgeSec * 4.8f) - (data.CharIndex * 0.48f)) * 5.5f;
                rot = MathF.Cos((data.AgeSec * 4.8f) - (data.CharIndex * 0.48f)) * 0.07f;
                float hue = ((data.AgeSec * 0.22f) + (data.CharIndex * 0.035f)) % 1f;
                dust.color = Main.hslToRgb(hue, 0.88f, 0.74f);
                break;
            }

            default: // StaticGlow
            {
                animOffset.Y = (1f - easedEnter) * 6f;
                break;
            }
        }

        // Non-rainbow subtle theme shimmer
        if (data.Style != WorldLyricsStyle.RainbowWave)
        {
            float shimmer = 0.5f + 0.5f * MathF.Sin((data.AgeSec * 3.0f) - (data.CharIndex * 0.22f));
            dust.color = Color.Lerp(data.BaseColor, data.AccentColor, shimmer * 0.24f);
        }

        // Exit animation
        if (data.Exiting)
        {
            data.ExitAgeSec += dt;
            const float exitDuration = 0.58f;
            float exitT = Math.Clamp(data.ExitAgeSec / exitDuration, 0f, 1f);

            switch (data.ExitStyle)
            {
                case WorldLyricsExit.Explode:
                    data.ExitVelocity *= 0.96f;
                    data.ExitPosOffset += data.ExitVelocity;
                    rot += data.ExitAngularVel * data.ExitAgeSec;
                    scale *= 1f - (exitT * 0.35f);
                    break;

                case WorldLyricsExit.Fall:
                    data.ExitVelocity.Y += 0.22f;
                    data.ExitPosOffset += data.ExitVelocity;
                    rot += data.ExitAngularVel * data.ExitAgeSec;
                    break;

                case WorldLyricsExit.Shrink:
                    scale *= Math.Max(0.02f, 1f - (exitT * exitT));
                    break;

                default: // DriftUp
                    data.ExitPosOffset += data.ExitVelocity;
                    data.ExitPosOffset.Y -= 0.75f;
                    break;
            }

            alpha *= 1f - (exitT * exitT);
            if (exitT >= 1f || alpha <= 0.01f)
            {
                dust.active = false;
                return false;
            }
        }

        dust.scale = Math.Max(0.05f, scale);
        dust.rotation = rot;
        dust.alpha = (int)Math.Clamp((1f - alpha) * 255f, 0f, 255f);

        // Compensate Terraria's hardcoded (4, 4) dust draw origin so the glyph's visual center is exact
        Vector2 targetCenter = data.AnchorWorldPos + data.LayoutOffset + animOffset + data.ExitPosOffset;
        Vector2 pivotOffset = new Vector2(CenterDelta, CenterDelta) * dust.scale;
        if (MathF.Abs(rot) > 0.0001f)
        {
            float cos = MathF.Cos(rot);
            float sin = MathF.Sin(rot);
            pivotOffset = new Vector2(
                (pivotOffset.X * cos) - (pivotOffset.Y * sin),
                (pivotOffset.X * sin) + (pivotOffset.Y * cos)
            );
        }
        dust.position = targetCenter - pivotOffset;

        // Subtle themed world glow (only sample every 2nd char to stay light on mobile lighting passes)
        if (data.EmitLight && alpha > 0.2f && (data.CharIndex % 2 == 0))
        {
            float lightStr = 0.28f * alpha;
            Lighting.AddLight(targetCenter, (dust.color.R / 255f) * lightStr, (dust.color.G / 255f) * lightStr, (dust.color.B / 255f) * lightStr);
        }

        return false;
    }

    private static void BeginExit(LyricGlyphData data)
    {
        data.Exiting = true;
        data.ExitAgeSec = 0f;

        switch (data.ExitStyle)
        {
            case WorldLyricsExit.Explode:
            {
                float spread = (data.CharIndex - (data.LineLength * 0.5f)) * 0.14f;
                float randX = Main.rand.NextFloat(-1.4f, 1.4f);
                float randY = Main.rand.NextFloat(-2.6f, -0.4f);
                data.ExitVelocity = new Vector2(spread + randX, randY);
                data.ExitAngularVel = Main.rand.NextFloat(-3.2f, 3.2f);
                break;
            }

            case WorldLyricsExit.Fall:
            {
                data.ExitVelocity = new Vector2(Main.rand.NextFloat(-0.6f, 0.6f), Main.rand.NextFloat(-1.2f, -0.2f));
                data.ExitAngularVel = Main.rand.NextFloat(-2.2f, 2.2f);
                break;
            }

            default: // DriftUp / Shrink
            {
                data.ExitVelocity = new Vector2(Main.rand.NextFloat(-0.22f, 0.22f), Main.rand.NextFloat(-0.45f, -0.15f));
                data.ExitAngularVel = 0f;
                break;
            }
        }
    }
}
