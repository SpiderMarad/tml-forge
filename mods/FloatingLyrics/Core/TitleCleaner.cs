using System;
using System.IO;
using System.Text.RegularExpressions;

namespace FloatingLyrics.Core;

public static class TitleCleaner
{
    private static readonly Regex NoiseTagRegex = new(
        @"\s*[\(\[](official\s*(music\s*)?(video|audio|lyric\s*video|visualizer)|lyrics?|hd|4k|hq|remastered(\s*\d{4})?|audio|mv|music\s*video|explicit|clean)[\)\]]",
        RegexOptions.IgnoreCase | RegexOptions.Compiled
    );

    private static readonly Regex AudioExtensionRegex = new(
        @"\.(mp3|flac|wav|ogg|m4a|opus|aac|wma)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled
    );

    private static readonly Regex MultiSpaceRegex = new(@"\s{2,}", RegexOptions.Compiled);

    public static (string Artist, string Title) Clean(string rawArtist, string rawTitle)
    {
        string artist = (rawArtist ?? string.Empty).Trim();
        string title = (rawTitle ?? string.Empty).Trim();

        title = AudioExtensionRegex.Replace(title, string.Empty).Trim();
        title = NoiseTagRegex.Replace(title, string.Empty).Trim();

        // Handle "Artist - Title" when browser/local player puts everything in Title
        if (string.IsNullOrWhiteSpace(artist))
        {
            int splitIdx = title.IndexOf(" - ", StringComparison.Ordinal);
            if (splitIdx > 0 && splitIdx < title.Length - 3)
            {
                artist = title[..splitIdx].Trim();
                title = title[(splitIdx + 3)..].Trim();
            }
        }

        // Remove common YouTube auto-generated " - Topic" suffix on artist
        if (artist.EndsWith(" - Topic", StringComparison.OrdinalIgnoreCase))
            artist = artist[..^" - Topic".Length].Trim();

        artist = MultiSpaceRegex.Replace(artist, " ").Trim();
        title = MultiSpaceRegex.Replace(title, " ").Trim();

        return (artist, title);
    }

    public static string SanitizeFileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "unknown";

        char[] invalid = Path.GetInvalidFileNameChars();
        char[] chars = name.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            if (Array.IndexOf(invalid, chars[i]) >= 0)
                chars[i] = '_';
        }

        return new string(chars).Trim();
    }
}
