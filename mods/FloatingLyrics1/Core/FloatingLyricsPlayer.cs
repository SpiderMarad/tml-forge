#nullable enable
using System;
using FloatingLyrics.UI;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.ModLoader;

namespace FloatingLyrics.Core;

public class FloatingLyricsPlayer : ModPlayer
{
    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer)
            return;

        var manager = FloatingLyricsSystem.Manager;
        if (manager == null)
            return;

        if (LyricsKeybinds.ToggleOverlayKey?.JustPressed == true)
        {
            manager.RuntimeHidden = !manager.RuntimeHidden;
            Main.NewText(manager.RuntimeHidden ? "[FloatingLyrics] Overlay hidden." : "[FloatingLyrics] Overlay shown.", Color.SkyBlue);
        }

        if (LyricsKeybinds.ToggleQuickConfigKey?.JustPressed == true)
        {
            LyricsConfigPanel.IsExpanded = !LyricsConfigPanel.IsExpanded;
        }

        if (LyricsKeybinds.OffsetEarlierKey?.JustPressed == true)
        {
            int next = Math.Clamp(manager.GetCurrentSongOffsetMs() + 100, -10000, 10000);
            manager.SetCurrentSongOffsetMs(next);
            Main.NewText($"[FloatingLyrics] Song offset: {(next >= 0 ? "+" : "")}{next} ms", Color.LightGreen);
        }

        if (LyricsKeybinds.OffsetLaterKey?.JustPressed == true)
        {
            int next = Math.Clamp(manager.GetCurrentSongOffsetMs() - 100, -10000, 10000);
            manager.SetCurrentSongOffsetMs(next);
            Main.NewText($"[FloatingLyrics] Song offset: {(next >= 0 ? "+" : "")}{next} ms", Color.LightGreen);
        }
    }
}
