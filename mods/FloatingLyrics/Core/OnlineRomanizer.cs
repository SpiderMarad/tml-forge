#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Terraria;

namespace FloatingLyrics.Core;

public sealed record ProcessedLanguagePack(
    string TargetLanguage,
    IReadOnlyList<string> RomanizedLines,
    IReadOnlyList<string> TranslatedLines
);

/// <summary>
/// Lightweight async online romanizer + translator (cached to disk per track).
/// Upgrades Kanji/Chinese/Indic/Korean/Arabic/Cyrillic lines to studio-accurate romanization
/// and optional translated subtitles without ever blocking playback.
/// </summary>
public sealed class OnlineRomanizer : IDisposable
{
    private readonly HttpClient _http;
    private readonly string _cacheDir;

    public OnlineRomanizer()
    {
        _http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(8)
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0");

        _cacheDir = Path.Combine(Main.SavePath, "FloatingLyrics", "LangCache");
        try { Directory.CreateDirectory(_cacheDir); } catch { }
    }

    public async Task<ProcessedLanguagePack?> ProcessLyricsAsync(
        string trackKey,
        IReadOnlyList<LyricLine> lines,
        string targetLang,
        CancellationToken ct)
    {
        if (lines.Count == 0)
            return null;

        string lang = string.IsNullOrWhiteSpace(targetLang) ? "en" : targetLang.Trim().ToLowerInvariant();
        string cacheFile = Path.Combine(_cacheDir, $"{ComputeHash(trackKey + "|" + lang + "|" + lines.Count)}.json");

        // 1. Check disk cache
        if (File.Exists(cacheFile))
        {
            try
            {
                string raw = await File.ReadAllTextAsync(cacheFile, ct);
                using JsonDocument doc = JsonDocument.Parse(raw);
                var rom = ReadStringArray(doc.RootElement, "rom");
                var tr = ReadStringArray(doc.RootElement, "tr");
                if (rom.Count == lines.Count && tr.Count == lines.Count)
                    return new ProcessedLanguagePack(lang, rom, tr);
            }
            catch
            {
                // Re-fetch on corrupt cache
            }
        }

        // 2. Batch lines in chunks (~900 chars) to keep requests fast & reliable
        string[] romanized = new string[lines.Count];
        string[] translated = new string[lines.Count];

        int idx = 0;
        while (idx < lines.Count && !ct.IsCancellationRequested)
        {
            var chunkIndices = new List<int>();
            var chunkBuilder = new StringBuilder();

            while (idx < lines.Count)
            {
                string lineText = (lines[idx].Text ?? string.Empty).Replace("\r", " ").Replace("\n", " ").Trim();
                if (string.IsNullOrEmpty(lineText))
                {
                    romanized[idx] = string.Empty;
                    translated[idx] = string.Empty;
                    idx++;
                    continue;
                }

                if (chunkIndices.Count > 0 && chunkBuilder.Length + lineText.Length + 1 > 900)
                    break;

                if (chunkIndices.Count > 0)
                    chunkBuilder.Append('\n');

                chunkBuilder.Append(lineText);
                chunkIndices.Add(idx);
                idx++;
            }

            if (chunkIndices.Count == 0)
                continue;

            var (chunkRom, chunkTr) = await QueryGoogleGtxAsync(chunkBuilder.ToString(), lang, chunkIndices.Count, ct);
            for (int k = 0; k < chunkIndices.Count; k++)
            {
                int lineIdx = chunkIndices[k];
                string orig = lines[lineIdx].Text ?? string.Empty;
                romanized[lineIdx] = k < chunkRom.Count && !string.IsNullOrWhiteSpace(chunkRom[k])
                    ? chunkRom[k]
                    : TextTransliterator.Transliterate(orig);
                translated[lineIdx] = k < chunkTr.Count && !string.IsNullOrWhiteSpace(chunkTr[k])
                    ? chunkTr[k]
                    : orig;
            }
        }

        if (ct.IsCancellationRequested)
            return null;

        // 3. Save disk cache
        try
        {
            string payload = JsonSerializer.Serialize(new { rom = romanized, tr = translated });
            await File.WriteAllTextAsync(cacheFile, payload, ct);
        }
        catch { }

        return new ProcessedLanguagePack(lang, romanized, translated);
    }

    private async Task<(List<string> Rom, List<string> Tr)> QueryGoogleGtxAsync(
        string joinedLines,
        string targetLang,
        int expectedCount,
        CancellationToken ct)
    {
        var romOut = new List<string>(expectedCount);
        var trOut = new List<string>(expectedCount);

        try
        {
            string url = $"https:\u002F\u002Ftranslate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl={Uri.EscapeDataString(targetLang)}&dt=t&dt=rm&q={Uri.EscapeDataString(joinedLines)}";
            using HttpResponseMessage resp = await _http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode)
                return (romOut, trOut);

            string json = await resp.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array || doc.RootElement.GetArrayLength() == 0)
                return (romOut, trOut);

            JsonElement segments = doc.RootElement[0];
            if (segments.ValueKind != JsonValueKind.Array)
                return (romOut, trOut);

            var fullTr = new StringBuilder();
            var fullRom = new StringBuilder();

            foreach (JsonElement seg in segments.EnumerateArray())
            {
                if (seg.ValueKind != JsonValueKind.Array)
                    continue;

                if (seg.GetArrayLength() >= 1 && seg[0].ValueKind == JsonValueKind.String)
                {
                    fullTr.Append(seg[0].GetString());
                }

                // In Google gtx dt=rm responses, source romanization appears at index 3 (or 2 for target translit)
                if (seg.GetArrayLength() >= 4 && seg[3].ValueKind == JsonValueKind.String)
                {
                    string? r = seg[3].GetString();
                    if (!string.IsNullOrWhiteSpace(r))
                        fullRom.Append(r);
                }
            }

            if (fullRom.Length > 0)
            {
                string[] parts = fullRom.ToString().Replace("\r\n", "\n").Split('\n');
                foreach (string p in parts)
                    romOut.Add(p.Trim());
            }

            if (fullTr.Length > 0)
            {
                string[] parts = fullTr.ToString().Replace("\r\n", "\n").Split('\n');
                foreach (string p in parts)
                    trOut.Add(p.Trim());
            }
        }
        catch
        {
            // Offline or throttled; caller falls back to instant offline TextTransliterator
        }

        return (romOut, trOut);
    }

    private static List<string> ReadStringArray(JsonElement root, string prop)
    {
        var list = new List<string>();
        if (root.TryGetProperty(prop, out JsonElement arr) && arr.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement el in arr.EnumerateArray())
                list.Add(el.ValueKind == JsonValueKind.String ? el.GetString() ?? string.Empty : string.Empty);
        }
        return list;
    }

    private static string ComputeHash(string input)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(hash)[..16].ToLowerInvariant();
    }

    public void Dispose()
    {
        _http.Dispose();
    }
}
