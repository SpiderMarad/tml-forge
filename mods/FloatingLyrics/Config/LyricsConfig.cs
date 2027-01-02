using System.ComponentModel;
using Microsoft.Xna.Framework;
using Terraria.ModLoader.Config;

namespace FloatingLyrics.Config;

public enum LyricsDisplayMode
{
    ScreenOverlay,
    AbovePlayer
}

public enum LyricsPlacement
{
    TopCenter,
    BottomCenter,
    TopLeft,
    TopRight,
    Custom
}

public enum CardStyle
{
    FrostedGlass,
    Pill,
    Minimal,
    Bordered
}

public enum ProgressStyle
{
    None,
    Bar,
    Segmented
}

public enum LyricsAnim
{
    Fade,
    SlideUp,
    Typewriter
}

public class LyricsConfig : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ClientSide;

    [Header("Display")]
    [DefaultValue(true)]
    public bool Enabled { get; set; } = true;

    [DefaultValue(LyricsDisplayMode.ScreenOverlay)]
    public LyricsDisplayMode DisplayMode { get; set; } = LyricsDisplayMode.ScreenOverlay;

    [DefaultValue(LyricsPlacement.TopCenter)]
    public LyricsPlacement Placement { get; set; } = LyricsPlacement.TopCenter;

    [Range(0f, 100f)]
    [Slider]
    [DefaultValue(50f)]
    public float ScreenXPercent { get; set; } = 50f;

    [Range(0f, 100f)]
    [Slider]
    [DefaultValue(16f)]
    public float ScreenYPercent { get; set; } = 16f;

    [Range(240f, 1200f)]
    [Increment(20f)]
    [Slider]
    [DefaultValue(680f)]
    public float MaxBoxWidth { get; set; } = 680f;

    [Range(0.5f, 2.5f)]
    [Increment(0.05f)]
    [Slider]
    [DefaultValue(1.05f)]
    public float TextScale { get; set; } = 1.05f;

    [DefaultValue(true)]
    public bool ShowNextLine { get; set; } = true;

    [DefaultValue(true)]
    public bool ShowTrackHeader { get; set; } = true;

    [DefaultValue(true)]
    public bool HideWhenPaused { get; set; } = true;

    [Header("Appearance")]
    [DefaultValue(CardStyle.FrostedGlass)]
    public CardStyle CardStyle { get; set; } = CardStyle.FrostedGlass;

    [DefaultValue(ProgressStyle.Bar)]
    public ProgressStyle ProgressStyle { get; set; } = ProgressStyle.Bar;

    [DefaultValue(LyricsAnim.SlideUp)]
    public LyricsAnim Animation { get; set; } = LyricsAnim.SlideUp;

    [Range(0.05f, 1.5f)]
    [Increment(0.05f)]
    [Slider]
    [DefaultValue(0.35f)]
    public float AnimationDurationSec { get; set; } = 0.35f;

    [DefaultValue(true)]
    public bool ShowBackdrop { get; set; } = true;

    [Range(0f, 1f)]
    [Increment(0.05f)]
    [Slider]
    [DefaultValue(0.55f)]
    public float BackdropOpacity { get; set; } = 0.55f;

    [DefaultValue(typeof(Color), "255, 255, 255, 255")]
    public Color ActiveLineColor { get; set; } = Color.White;

    [DefaultValue(typeof(Color), "190, 205, 225, 255")]
    public Color NextLineColor { get; set; } = new Color(190, 205, 225);

    [DefaultValue(typeof(Color), "140, 210, 255, 255")]
    public Color TrackHeaderColor { get; set; } = new Color(140, 210, 255);

    [DefaultValue(typeof(Color), "95, 195, 255, 255")]
    public Color AccentColor { get; set; } = new Color(95, 195, 255);

    [Header("SyncAndBridge")]
    [Range(-5000, 5000)]
    [Increment(50)]
    [Slider]
    [DefaultValue(0)]
    public int SyncOffsetMs { get; set; } = 0;

    [DefaultValue("http:\u002F\u002F127.0.0.1:41234/now-playing")]
    public string BridgeUrl { get; set; } = "http:\u002F\u002F127.0.0.1:41234/now-playing";

    [Range(250, 3000)]
    [Increment(50)]
    [Slider]
    [DefaultValue(500)]
    public int PollIntervalMs { get; set; } = 500;

    [DefaultValue(true)]
    public bool EnableLocalLrcLookup { get; set; } = true;

    [DefaultValue(true)]
    public bool EnableLrclibLookup { get; set; } = true;
}
