#nullable enable
using System;
using System.Globalization;
using System.Reflection;
using System.Text;
using ReLogic.Graphics;

namespace FloatingLyrics.Core;

public static class FontGlyphHelper
{
    private static readonly MethodInfo? IsCharSupportedMethod =
        typeof(DynamicSpriteFont).GetMethod("IsCharacterSupported", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(char) }, null);

    public static bool IsSupported(DynamicSpriteFont? font, char c)
    {
        if (c == '\n' || c == '\r' || c == '\t' || c == ' ')
            return true;

        if (char.IsControl(c))
            return false;

        if (font != null && IsCharSupportedMethod != null)
        {
            try
            {
                object? res = IsCharSupportedMethod.Invoke(font, new object[] { c });
                if (res is bool b)
                    return b;
            }
            catch
            {
                // Fallback below
            }
        }

        return c >= 0x20 && c <= 0x7E;
    }

    public static bool HasUnsupportedCharacters(DynamicSpriteFont? font, string? text)
    {
        if (string.IsNullOrEmpty(text))
            return false;

        foreach (char c in text)
        {
            if (c == '\n' || c == '\r' || c == '\t' || c == ' ')
                continue;
            if (!IsSupported(font, c))
                return true;
        }

        return false;
    }

    public static bool ContainsNonLatinScript(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return false;

        foreach (char c in text)
        {
            if (c >= 0x0370 && c <= 0x03FF) return true; // Greek
            if (c >= 0x0400 && c <= 0x052F) return true; // Cyrillic
            if (c >= 0x0590 && c <= 0x06FF) return true; // Hebrew / Arabic
            if (c >= 0x0900 && c <= 0x0D7F) return true; // Indic (Devanagari, Bengali/Assamese, Gurmukhi, Gujarati, Tamil, Telugu, Kannada, Malayalam)
            if (c >= 0x0E00 && c <= 0x0E7F) return true; // Thai
            if (c >= 0x3040 && c <= 0x30FF) return true; // Hiragana / Katakana
            if (c >= 0x3400 && c <= 0x9FFF) return true; // CJK / Kanji / Hanzi
            if (c >= 0xAC00 && c <= 0xD7AF) return true; // Korean Hangul
            if (c >= 0x1100 && c <= 0x11FF) return true; // Hangul Jamo
        }

        return false;
    }

    public static bool ContainsLogographicScript(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return false;

        foreach (char c in text)
        {
            if (c >= 0x3400 && c <= 0x9FFF) return true; // CJK Unified Ideographs (Chinese / Japanese Kanji)
            if (c >= 0xF900 && c <= 0xFAFF) return true;
        }

        return false;
    }

    public static string SanitizeForFont(DynamicSpriteFont? font, string? text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        string normalized = NormalizePunctuation(text);

        if (!HasUnsupportedCharacters(font, normalized))
            return normalized;

        // First transliterate non-Latin scripts offline into readable Latin
        string transliterated = TextTransliterator.Transliterate(normalized);
        if (!HasUnsupportedCharacters(font, transliterated))
            return transliterated;

        // Fold any remaining accented Latin letters (e.g., ā -> a, é -> e) and drop unsupported glyphs cleanly
        var sb = new StringBuilder(transliterated.Length);
        foreach (char c in transliterated)
        {
            if (c == '\n' || c == '\r' || c == ' ')
            {
                sb.Append(c);
                continue;
            }

            if (IsSupported(font, c))
            {
                sb.Append(c);
                continue;
            }

            string decomposed = c.ToString().Normalize(NormalizationForm.FormD);
            foreach (char dc in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(dc) == UnicodeCategory.NonSpacingMark)
                    continue;
                if (IsSupported(font, dc))
                    sb.Append(dc);
            }
        }

        return sb.ToString();
    }

    public static string NormalizePunctuation(string text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var sb = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            switch (c)
            {
                case '\u2018':
                case '\u2019':
                case '\u02BC':
                case '\uFF07':
                    sb.Append('\'');
                    break;
                case '\u201C':
                case '\u201D':
                case '\u300C':
                case '\u300D':
                case '\u300E':
                case '\u300F':
                    sb.Append('"');
                    break;
                case '\u2013':
                case '\u2014':
                case '\u2015':
                case '\u2212':
                    sb.Append('-');
                    break;
                case '\u2026':
                    sb.Append("...");
                    break;
                case '\u2022':
                case '\u00B7':
                case '\u30FB':
                    sb.Append(" - ");
                    break;
                case '\u3000':
                case '\u00A0':
                    sb.Append(' ');
                    break;
                case '\u3001':
                case '\uFF0C':
                    sb.Append(", ");
                    break;
                case '\u3002':
                case '\u0964':
                case '\u0965':
                    sb.Append(". ");
                    break;
                case '\uFF01':
                    sb.Append('!');
                    break;
                case '\uFF1F':
                    sb.Append('?');
                    break;
                case '\uFF08':
                    sb.Append('(');
                    break;
                case '\uFF09':
                    sb.Append(')');
                    break;
                case '\u266A':
                case '\u266B':
                case '\u266C':
                    sb.Append('~');
                    break;
                default:
                    sb.Append(c);
                    break;
            }
        }

        return sb.ToString();
    }
}
