using System;
using FloatingLyrics.Config;
using FloatingLyrics.UI;
using Microsoft.Xna.Framework;
using Terraria.ModLoader;

namespace FloatingLyrics.Commands;

public class LyricsCommand : ModCommand
{
    public override CommandType Type => CommandType.Chat;
    public override string Command => "lyrics";
    public override string Usage => "/lyrics <test|stop|toggle|status|reload|offset <ms>>";
    public override string Description => "Control Floating Lyrics overlay, sync offset, and test mode.";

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
                caller.Reply("Floating Lyrics test mode started. Use /lyrics stop to exit.", Color.LightGreen);
                break;

            case "stop":
                manager.StopTestMode();
                caller.Reply("Floating Lyrics test mode stopped.", Color.Yellow);
                break;

            case "toggle":
                manager.RuntimeHidden = !manager.RuntimeHidden;
                caller.Reply(manager.RuntimeHidden ? "Floating Lyrics hidden." : "Floating Lyrics visible.", Color.SkyBlue);
                break;

            case "reload":
                manager.ForceReloadCurrentTrack();
                caller.Reply("Reloading lyrics for the current track...", Color.SkyBlue);
                break;

            case "status":
                caller.Reply(manager.GetStatusSummary(config), Color.LightCyan);
                break;

            case "drag":
                FloatingLyrics.UI.FloatingLyricsSystem.DragEditMode = !FloatingLyrics.UI.FloatingLyricsSystem.DragEditMode;
                Main.NewText($"[FloatingLyrics] Drag mode: {(FloatingLyrics.UI.FloatingLyricsSystem.DragEditMode ? "ON (drag card, run /lyrics drag to save)" : "OFF")}");
                return;

            case "pos":
                if (args.Length >= 3 && float.TryParse(args[1], out float px) && float.TryParse(args[2], out float py))
                {
                    var c = ModContent.GetInstance<LyricsConfig>();
                    c.Placement = LyricsPlacement.Custom;
                    c.ScreenXPercent = Math.Clamp(px, 0f, 100f);
                    c.ScreenYPercent = Math.Clamp(py, 0f, 100f);
                    c.SaveChanges();
                    Main.NewText($"[FloatingLyrics] Position set to ({c.ScreenXPercent:0.#}%, {c.ScreenYPercent:0.#}%).");
                }
                else
                {
                    Main.NewText("Usage: /lyrics pos <xPercent> <yPercent>");
                }
                return;

            case "offset":
                if (args.Length < 2 || !int.TryParse(args[1], out int ms))
                {
                    caller.Reply($"Current offset: {config.SyncOffsetMs} ms. Usage: /lyrics offset <ms>", Color.Yellow);
                    return;
                }
                config.SyncOffsetMs = System.Math.Clamp(ms, -5000, 5000);
                caller.Reply($"Floating Lyrics sync offset set to {config.SyncOffsetMs} ms.", Color.LightGreen);
                break;

            default:
                caller.Reply($"Unknown subcommand. Usage: {Usage}", Color.OrangeRed);
                break;
        }
    }
}
