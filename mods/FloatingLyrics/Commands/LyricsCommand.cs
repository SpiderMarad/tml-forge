using System;
using FloatingLyrics.Config;
using FloatingLyrics.Core;
using FloatingLyrics.UI;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace FloatingLyrics.Commands;

public class LyricsCommand : ModCommand
{
    public override CommandType Type => CommandType.Chat;
    public override string Command => "lyrics";
    public override string Usage => "/lyrics <test|stop|world|worldtest|worldstyle|worldexit|toggle|ui|config|drag|pos|offset|theme|lang|reload|status>";
    public override string Description => "Control Floating Lyrics overlay, themes, languages, layout, and timing.";

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        var manager = FloatingLyricsSystem.Manager;
        if (manager == null)
        {
            caller.Reply("Floating Lyrics manager is not active.", Color.OrangeRed);
            return;
        }

        var config = ModContent.GetInstance<LyricsConfig>();

        if (args.Length == 0)
        {
            caller.Reply($"Usage: {Usage}", Color.SkyBlue);
            return;
        }

        switch (args[0].ToLowerInvariant())
        {
            case "test":
                manager.RuntimeHidden = false;
                manager.StartTestMode();
                caller.Reply("Floating Lyrics preview started. Use /lyrics stop to exit.", Color.LightGreen);
                break;

            case "stop":
                manager.StopTestMode();
                caller.Reply("Floating Lyrics preview stopped.", Color.Yellow);
                break;

            case "toggle":
                manager.RuntimeHidden = !manager.RuntimeHidden;
                caller.Reply(manager.RuntimeHidden ? "Floating Lyrics hidden." : "Floating Lyrics visible.", Color.SkyBlue);
                break;

            case "ui":
                config.ShowConfigPill = !config.ShowConfigPill;
                if (!config.ShowConfigPill)
                    LyricsConfigPanel.IsExpanded = false;
                config.SaveChanges();
                caller.Reply(config.ShowConfigPill ? "On-screen Lyrics Config pill shown." : "On-screen Lyrics Config pill hidden (run /lyrics ui to bring it back).", Color.SkyBlue);
                break;

            case "config":
                LyricsConfigPanel.IsExpanded = !LyricsConfigPanel.IsExpanded;
                break;

            case "reload":
                manager.ForceReloadCurrentTrack();
                caller.Reply("Cleared cache and reloading lyrics for the current track...", Color.SkyBlue);
                break;

            case "status":
                caller.Reply(manager.GetStatusSummary(config), Color.LightCyan);
                break;

            case "drag":
                if (config.DisplayMode == LyricsDisplayMode.WorldParticles) config.DisplayMode = LyricsDisplayMode.Both;
                FloatingLyricsSystem.DragEditMode = !FloatingLyricsSystem.DragEditMode;
                config.SaveChanges();
                caller.Reply($"Drag mode: {(FloatingLyricsSystem.DragEditMode ? "ON (drag the card anywhere, run /lyrics drag to lock)" : "OFF (locked)")}", Color.Gold);
                break;

            case "pos":
                if (args.Length >= 3 && float.TryParse(args[1], out float px) && float.TryParse(args[2], out float py))
                {
                    if (config.DisplayMode == LyricsDisplayMode.WorldParticles) config.DisplayMode = LyricsDisplayMode.Both;
                    config.Placement = LyricsPlacement.Custom;
                    config.ScreenXPercent = Math.Clamp(px, 2f, 98f);
                    config.ScreenYPercent = Math.Clamp(py, 2f, 98f);
                    config.SaveChanges();
                    caller.Reply($"Position set to ({config.ScreenXPercent:0.#}%, {config.ScreenYPercent:0.#}%).", Color.LightGreen);
                }
                else
                {
                    caller.Reply("Usage: /lyrics pos <xPercent> <yPercent> (example: /lyrics pos 50 15)", Color.Yellow);
                }
                break;

            case "offset":
                if (args.Length < 2 || !int.TryParse(args[1], out int songMs))
                {
                    int cur = manager.GetCurrentSongOffsetMs();
                    caller.Reply($"Per-song offset: {cur} ms (Global: {config.SyncOffsetMs} ms). Usage: /lyrics offset <ms>", Color.Yellow);
                    return;
                }
                manager.SetCurrentSongOffsetMs(songMs);
                caller.Reply($"Saved per-song offset: {songMs} ms.", Color.LightGreen);
                break;

            case "globaloffset":
                if (args.Length < 2 || !int.TryParse(args[1], out int globalMs))
                {
                    caller.Reply($"Global offset: {config.SyncOffsetMs} ms. Usage: /lyrics globaloffset <ms>", Color.Yellow);
                    return;
                }
                config.SyncOffsetMs = Math.Clamp(globalMs, -5000, 5000);
                config.SaveChanges();
                caller.Reply($"Saved global offset: {config.SyncOffsetMs} ms.", Color.LightGreen);
                break;

            case "world":
                config.DisplayMode = config.DisplayMode switch
                {
                    LyricsDisplayMode.Both => LyricsDisplayMode.WorldParticles,
                    LyricsDisplayMode.WorldParticles => LyricsDisplayMode.ScreenOverlay,
                    _ => LyricsDisplayMode.Both
                };
                config.SaveChanges();
                caller.Reply($"Display mode switched to {config.DisplayMode}.", Color.LightGreen);
                break;

            case "worldstyle":
                if (args.Length >= 2 && Enum.TryParse(args[1], true, out WorldLyricsStyle ws))
                {
                    config.WorldStyle = ws;
                    config.SaveChanges();
                    caller.Reply($"World particle style set to {config.WorldStyle}.", Color.LightGreen);
                }
                else
                {
                    caller.Reply("World styles: Wave, Rise, Bounce, Pop, RainbowWave, StaticGlow", Color.Yellow);
                }
                break;

            case "worldexit":
                if (args.Length >= 2 && Enum.TryParse(args[1], true, out WorldLyricsExit we))
                {
                    config.WorldExit = we;
                    config.SaveChanges();
                    caller.Reply($"World exit physics set to {config.WorldExit}.", Color.LightGreen);
                }
                else
                {
                    caller.Reply("World exits: DriftUp, Explode, Fall, Shrink", Color.Yellow);
                }
                break;

            case "worldtest":
                WorldLyricsManager.SpawnDemoLine(config);
                caller.Reply("Spawned sample floating particle lyrics in world!", Color.LightGreen);
                break;

            case "theme":
            case "style":
                if (args.Length >= 2 && Enum.TryParse(args[1], true, out LyricsTheme parsedTheme))
                {
                    config.Theme = parsedTheme;
                    config.SaveChanges();
                    caller.Reply($"Theme switched to {config.Theme}.", Color.LightGreen);
                }
                else
                {
                    caller.Reply("Themes: Glass, Midnight, Aurora, Sunset, Sakura, Emerald, Neon, Minimal, Custom", Color.Yellow);
                }
                break;

            case "lang":
                if (args.Length >= 2)
                {
                    string modeArg = args[1].ToLowerInvariant();
                    config.LanguageMode = modeArg switch
                    {
                        "rom" or "romanized" => LanguageDisplayMode.Romanized,
                        "tr" or "trans" or "translated" => LanguageDisplayMode.Translated,
                        "both" or "romanizedandtranslated" => LanguageDisplayMode.RomanizedAndTranslated,
                        _ => LanguageDisplayMode.Auto
                    };
                    config.SaveChanges();
                    caller.Reply($"Language display mode set to {config.LanguageMode}.", Color.LightGreen);
                }
                else
                {
                    caller.Reply($"Current language mode: {config.LanguageMode}. Options: auto, romanized, translated, both", Color.Yellow);
                }
                break;

            default:
                caller.Reply($"Unknown subcommand. Usage: {Usage}", Color.OrangeRed);
                break;
        }
    }
}
