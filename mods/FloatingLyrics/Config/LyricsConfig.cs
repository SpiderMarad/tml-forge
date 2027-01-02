using System.ComponentModel;
using Microsoft.Xna.Framework;
using Terraria.ModLoader.Config;

namespace FloatingLyrics.Config;

public enum LyricsDisplayMode
{
    Both,
    WorldParticles,
    ScreenOverlay
}

public enum LyricsPlacement
{
    TopCenter,
    BottomCenter,
    TopLeft,
    TopRight,
    Center,
    Custom
}

public enum LyricsTheme
{
    Glass,
    Midnight,
    Aurora,
    Sunset,
    Sakura,
    Emerald,
    Neon,
    Minimal,
    Custom
}

public enum LyricsLayoutStyle
{
    List,
    Focus,
    Subtitle
}

public enum ProgressStyle
{
    GlowBar,
    Line,
    Segmented,
    Wave,
    None
}

public enum LyricsAnim
{
    SlideUp,
    Pop,
    Fade,
    Typewriter,
    KaraokeGlow
}

public enum WorldLyricsStyle
{
    Wave,
    Rise,
    Bounce,
    Pop,
    RainbowWave,
    StaticGlow
}

public enum WorldLyricsExit
{
    DriftUp,
    Explode,
    Fall,
    Shrink
}

public enum LanguageDisplayMode
{
    Auto,
    Romanized,
    Translated,
    RomanizedAndTranslated
}

public class LyricsConfig : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ClientSide;

    [Header("Display")]
    [DefaultValue(true)]
    public bool Enabled { get; set; } = true;

    [DefaultValue(LyricsDisplayMode.Both)]
    public LyricsDisplayMode DisplayMode { get; set; } = LyricsDisplayMode.Both;

    [DefaultValue(LyricsPlacement.TopCenter)]
    public LyricsPlacement Placement { get; set; } = LyricsPlacement.TopCenter;

    [Range(0f, 100f)]
    [Slider]
    [DefaultValue(50f)]
    public float ScreenXPercent { get; set; } = 50f;

    [Range(0f, 100f)]
    [Slider]
    [DefaultValue(14f)]
    public float ScreenYPercent { get; set; } = 14f;

    [Range(260f, 1100f)]
    [Increment(20f)]
    [Slider]
    [DefaultValue(640f)]
    public float MaxBoxWidth { get; set; } = 640f;

    [Range(0.55f, 2.2f)]
    [Increment(0.05f)]
    [Slider]
    [DefaultValue(1.0f)]
    public float TextScale { get; set; } = 1.0f;

    [DefaultValue(LyricsLayoutStyle.List)]
    public LyricsLayoutStyle LayoutStyle { get; set; } = LyricsLayoutStyle.List;

    [DefaultValue(true)]
    public bool ShowTrackHeader { get; set; } = true;

    [DefaultValue(true)]
    public bool ShowEqualizer { get; set; } = true;

    [DefaultValue(true)]
    public bool ShowTimestamps { get; set; } = true;

    [DefaultValue(true)]
    public bool ShowInstrumentalDots { get; set; } = true;

    [DefaultValue(true)]
    public bool HideWhenPaused { get; set; } = true;

    [DefaultValue(true)]
    public bool ShowConfigPill { get; set; } = true;

    [Range(2f, 98f)]
    [Slider]
    [DefaultValue(91f)]
    public float ConfigPillXPercent { get; set; } = 91f;

    [Range(4f, 96f)]
    [Slider]
    [DefaultValue(42f)]
    public float ConfigPillYPercent { get; set; } = 42f;

    [Header("WorldParticles")]
    [DefaultValue(WorldLyricsStyle.Wave)]
    public WorldLyricsStyle WorldStyle { get; set; } = WorldLyricsStyle.Wave;

    [DefaultValue(WorldLyricsExit.DriftUp)]
    public WorldLyricsExit WorldExit { get; set; } = WorldLyricsExit.DriftUp;

    [DefaultValue(true)]
    public bool WorldFollowPlayer { get; set; } = true;

    [Range(40f, 260f)]
    [Increment(8f)]
    [Slider]
    [DefaultValue(96f)]
    public float WorldHeightOffset { get; set; } = 96f;

    [Range(0.35f, 1.5f)]
    [Increment(0.05f)]
    [Slider]
    [DefaultValue(0.68f)]
    public float WorldLetterScale { get; set; } = 0.68f;

    [Range(0.7f, 1.8f)]
    [Increment(0.05f)]
    [Slider]
    [DefaultValue(1.05f)]
    public float WorldLetterSpacing { get; set; } = 1.05f;

    [Range(16, 64)]
    [Increment(2)]
    [Slider]
    [DefaultValue(36)]
    public int WorldMaxLineChars { get; set; } = 36;

    [DefaultValue(true)]
    public bool WorldEmitLight { get; set; } = true;

    [Header("Appearance")]
    [DefaultValue(LyricsTheme.Glass)]
    public LyricsTheme Theme { get; set; } = LyricsTheme.Glass;

    [DefaultValue(ProgressStyle.GlowBar)]
    public ProgressStyle ProgressStyle { get; set; } = ProgressStyle.GlowBar;

    [DefaultValue(LyricsAnim.SlideUp)]
    public LyricsAnim Animation { get; set; } = LyricsAnim.SlideUp;

    [Range(0.08f, 1.2f)]
    [Increment(0.04f)]
    [Slider]
    [DefaultValue(0.32f)]
    public float AnimationDurationSec { get; set; } = 0.32f;

    [Range(0f, 1f)]
    [Increment(0.05f)]
    [Slider]
    [DefaultValue(0.72f)]
    public float BackdropOpacity { get; set; } = 0.72f;

    [DefaultValue(typeof(Color), "255, 255, 255, 255")]
    public Color ActiveLineColor { get; set; } = Color.White;

    [DefaultValue(typeof(Color), "185, 202, 226, 255")]
    public Color NextLineColor { get; set; } = new Color(185, 202, 226);

    [DefaultValue(typeof(Color), "142, 212, 255, 255")]
    public Color TrackHeaderColor { get; set; } = new Color(142, 212, 255);

    [DefaultValue(typeof(Color), "95, 200, 255, 255")]
    public Color AccentColor { get; set; } = new Color(95, 200, 255);

    [Header("Language")]
    [DefaultValue(LanguageDisplayMode.Auto)]
    public LanguageDisplayMode LanguageMode { get; set; } = LanguageDisplayMode.Auto;

    [DefaultValue(true)]
    public bool EnableOnlineRomanizeAndTranslate { get; set; } = true;

    [DefaultValue("en")]
    public string TranslationLanguage { get; set; } = "en";

    [Header("SyncAndBridge")]
    [Range(-5000, 5000)]
    [Increment(50)]
    [Slider]
    [DefaultValue(0)]
    public int SyncOffsetMs { get; set; } = 0;

    [DefaultValue("http:\u002F\u002F127.0.0.1:41234/now-playing")]
    public string BridgeUrl { get; set; } = "http:\u002F\u002F127.0.0.1:41234/now-playing";

    [Range(150, 2000)]
    [Increment(50)]
    [Slider]
    [DefaultValue(250)]
    public int PollIntervalMs { get; set; } = 250;

    [DefaultValue(true)]
    public bool EnableLocalLrcLookup { get; set; } = true;

    [DefaultValue(true)]
    public bool EnableLrclibLookup { get; set; } = true;

    [DefaultValue(true)]
    public bool EnableNetEaseFallback { get; set; } = true;

    [DefaultValue(true)]
    public bool AllowAutoPacedPlainLyrics { get; set; } = true;
}
