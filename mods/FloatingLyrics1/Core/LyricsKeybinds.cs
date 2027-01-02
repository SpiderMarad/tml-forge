#nullable enable
using Terraria;
using Terraria.ModLoader;

namespace FloatingLyrics.Core;

public class LyricsKeybinds : ModSystem
{
    public static ModKeybind? ToggleOverlayKey { get; private set; }
    public static ModKeybind? ToggleQuickConfigKey { get; private set; }
    public static ModKeybind? OffsetEarlierKey { get; private set; }
    public static ModKeybind? OffsetLaterKey { get; private set; }

    public override void Load()
    {
        if (Main.dedServ)
            return;

        ToggleOverlayKey = KeybindLoader.RegisterKeybind(Mod, "ToggleLyricsOverlay", "L");
        ToggleQuickConfigKey = KeybindLoader.RegisterKeybind(Mod, "ToggleQuickConfig", "OemSemicolon");
        OffsetEarlierKey = KeybindLoader.RegisterKeybind(Mod, "OffsetEarlier", "OemCloseBrackets");
        OffsetLaterKey = KeybindLoader.RegisterKeybind(Mod, "OffsetLater", "OemOpenBrackets");
    }

    public override void Unload()
    {
        ToggleOverlayKey = null;
        ToggleQuickConfigKey = null;
        OffsetEarlierKey = null;
        OffsetLaterKey = null;
    }
}
