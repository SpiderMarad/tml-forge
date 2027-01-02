using System;
using System.IO;
using System.Text.RegularExpressions;

namespace FloatingLyrics.Core;

public static class TitleCleaner
{
    private static readonly Regex NoiseTagRegex = new(
        @"\s*[\(\[](official\s*(music\s*)?(video|audio|lyric\s*video|visualizer)|lyrics?|hd|4k|hq|remastered(\s*\d{4})?|audio|mv|music\s*video|explicit|clean|slowed(\s*\+\s*reverb)?|sped\s*up|from\s+\x22[^\x22]+\x22|from\s+'[^']+')[\)\]]",
        RegexOptions.IgnoreCase | RegexOptions.Compiled
    );

    private static readonly Regex FeatRegex = new(
        @"\s*[\(\[](feat\.?|ft\.?|featuring)\s+[^\)\]]+[\)\]]",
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

        if (string.IsNullOrWhiteSpace(artist))
        {
            int splitIdx = title.IndexOf(" - ", StringComparison.Ordinal);
            if (splitIdx > 0 && splitIdx < title.Length - 3)
            {
                artist = title[..splitIdx].Trim();
                title = title[(splitIdx + 3)..].Trim();
            }
        }

        if (artist.EndsWith(" - Topic", StringComparison.OrdinalIgnoreCase))
            artist = artist[..^" - Topic".Length].Trim();

        artist = MultiSpaceRegex.Replace(artist, " ").Trim();
        title = MultiSpaceRegex.Replace(title, " ").Trim();

        return (artist, title);
    }

    public static string ExtractPrimaryArtist(string artist)
    {
        if (string.IsNullOrWhiteSpace(artist))
            return string.Empty;

        string[] separators = { ",", "&", " feat.", " ft.", " featuring ", " x ", " X ", ";", "/" };
        string result = artist;
        foreach (string sep in separators)
        {
            int idx = result.IndexOf(sep, StringComparison.OrdinalIgnoreCase);
            if (idx > 0)
                result = result[..idx];
        }

        return result.Trim();
    }

    public static string StripFeaturesAndParens(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
            return string.Empty;

        string s = FeatRegex.Replace(title, string.Empty);
        int paren = s.IndexOf('\u0028');
        if (paren > 2)
            s = s[..paren];
        int bracket = s.IndexOf('\u005B');
        if (bracket > 2)
            s = s[..bracket];

        return MultiSpaceRegex.Replace(s, " ").Trim();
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
