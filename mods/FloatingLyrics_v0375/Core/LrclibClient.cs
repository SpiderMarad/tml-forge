#nullable enable
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Terraria;

namespace FloatingLyrics.Core;

public sealed class LrclibClient : IDisposable
{
    private readonly HttpClient _http;
    private readonly ConcurrentDictionary<string, ParsedLyrics?> _memoryCache = new();
    private readonly string _localFolder;
    private readonly string _cacheFolder;

    public LrclibClient()
    {
        _http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(10)
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("FloatingLyrics-tModLoader/0.1.0");

        string baseDir = Path.Combine(Main.SavePath, "FloatingLyrics");
        _localFolder = Path.Combine(baseDir, "Local");
        _cacheFolder = Path.Combine(baseDir, "Cache");

        try
        {
            Directory.CreateDirectory(_localFolder);
            Directory.CreateDirectory(_cacheFolder);
        }
        catch
        {
            // Ignore filesystem creation failures on restricted storage
        }
    }

    public void ClearCacheFor(string trackKey)
    {
        _memoryCache.TryRemove(trackKey, out _);
    }

    public async Task<ParsedLyrics?> FetchLyricsAsync(
        TrackSnapshot track,
        bool allowLocalLrc,
        bool allowWebLookup,
        CancellationToken ct)
    {
        if (_memoryCache.TryGetValue(track.TrackKey, out ParsedLyrics? cached))
            return cached;

        var (artist, title) = TitleCleaner.Clean(track.Artist, track.Title);
        if (string.IsNullOrWhiteSpace(title))
            return null;

        // 1. Check user's Local .lrc folder (offline support + custom timing)
        if (allowLocalLrc)
        {
            ParsedLyrics? local = TryReadLocalLrc(artist, title);
            if (local != null)
            {
                _memoryCache[track.TrackKey] = local;
                return local;
            }
        }

        // 2. Check disk cache from previous web lookups
        string cacheFile = Path.Combine(_cacheFolder, $"{TitleCleaner.SanitizeFileName(artist)} - {TitleCleaner.SanitizeFileName(title)}.lrc");
        if (File.Exists(cacheFile))
        {
            try
            {
                string cachedLrc = await File.ReadAllTextAsync(cacheFile, ct);
                if (!string.IsNullOrWhiteSpace(cachedLrc))
                {
                    ParsedLyrics parsed = LrcParser.Parse(cachedLrc, "Disk Cache");
                    if (parsed.Lines.Count > 0)
                    {
                        _memoryCache[track.TrackKey] = parsed;
                        return parsed;
                    }
                }
            }
            catch
            {
                // Ignore corrupt cache files
            }
        }

        // 3. Query LRCLIB online (exact get -> fuzzy search fallback)
        if (!allowWebLookup)
            return null;

        ParsedLyrics? online = await QueryLrclibExactAsync(artist, title, track.Album, track.DurationSec, ct);
        online ??= await QueryLrclibSearchAsync(artist, title, track.DurationSec, ct);

        if (online != null)
        {
            _memoryCache[track.TrackKey] = online;
            return online;
        }

        _memoryCache[track.TrackKey] = null;
        return null;
    }

    private ParsedLyrics? TryReadLocalLrc(string artist, string title)
    {
        string safeArtist = TitleCleaner.SanitizeFileName(artist);
        string safeTitle = TitleCleaner.SanitizeFileName(title);

        string[] candidates =
        {
            Path.Combine(_localFolder, $"{safeArtist} - {safeTitle}.lrc"),
            Path.Combine(_localFolder, $"{safeTitle}.lrc")
        };

        foreach (string path in candidates)
        {
            if (!File.Exists(path))
                continue;

            try
            {
                string content = File.ReadAllText(path);
                ParsedLyrics parsed = LrcParser.Parse(content, "Local .lrc");
                if (parsed.Lines.Count > 0)
                    return parsed;
            }
            catch
            {
                // Continue trying next candidate
            }
        }

        return null;
    }

    private async Task<ParsedLyrics?> QueryLrclibExactAsync(
        string artist,
        string title,
        string album,
        double durationSec,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(artist))
            return null;

        try
        {
            string url = $"https:\u002F\u002Flrclib.net/api/get?artist_name={Uri.EscapeDataString(artist)}&track_name={Uri.EscapeDataString(title)}";
            if (!string.IsNullOrWhiteSpace(album))
                url += $"&album_name={Uri.EscapeDataString(album)}";
            if (durationSec > 1.0)
                url += $"&duration={(int)Math.Round(durationSec)}";

            using HttpResponseMessage resp = await _http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode)
                return null;

            string json = await resp.Content.ReadAsStringAsync(ct);
            return ParseLrclibObject(json, artist, title, "LRCLIB Exact");
        }
        catch
        {
            return null;
        }
    }

    private async Task<ParsedLyrics?> QueryLrclibSearchAsync(
        string artist,
        string title,
        double durationSec,
        CancellationToken ct)
    {
        try
        {
            string query = string.IsNullOrWhiteSpace(artist) ? title : $"{artist} {title}";
            string url = $"https:\u002F\u002Flrclib.net/api/search?q={Uri.EscapeDataString(query)}";

            using HttpResponseMessage resp = await _http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode)
                return null;

            string json = await resp.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return null;

            JsonElement? bestSynced = null;
            double bestDelta = double.MaxValue;
            JsonElement? firstInstrumental = null;

            foreach (JsonElement item in doc.RootElement.EnumerateArray())
            {
                bool instrumental = item.TryGetProperty("instrumental", out JsonElement instProp) && instProp.ValueKind == JsonValueKind.True;
                if (instrumental)
                {
                    firstInstrumental ??= item;
                    continue;
                }

                if (!item.TryGetProperty("syncedLyrics", out JsonElement syncedProp) ||
                    syncedProp.ValueKind != JsonValueKind.String ||
                    string.IsNullOrWhiteSpace(syncedProp.GetString()))
                {
                    continue;
                }

                double itemDuration = item.TryGetProperty("duration", out JsonElement durProp) && durProp.ValueKind == JsonValueKind.Number
                    ? durProp.GetDouble()
                    : 0.0;

                double delta = durationSec > 1.0 && itemDuration > 1.0
                    ? Math.Abs(itemDuration - durationSec)
                    : 0.0;

                if (delta < bestDelta)
                {
                    bestDelta = delta;
                    bestSynced = item;
                }
            }

            if (bestSynced.HasValue)
            {
                string synced = bestSynced.Value.GetProperty("syncedLyrics").GetString() ?? string.Empty;
                TrySaveDiskCache(artist, title, synced);
                return LrcParser.Parse(synced, "LRCLIB Search");
            }

            if (firstInstrumental.HasValue)
                return new ParsedLyrics(Array.Empty<LyricLine>(), true, true, "LRCLIB Instrumental");

            return null;
        }
        catch
        {
            return null;
        }
    }

    private ParsedLyrics? ParseLrclibObject(string json, string artist, string title, string sourceName)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        if (root.TryGetProperty("instrumental", out JsonElement instProp) && instProp.ValueKind == JsonValueKind.True)
            return new ParsedLyrics(Array.Empty<LyricLine>(), true, true, "LRCLIB Instrumental");

        if (root.TryGetProperty("syncedLyrics", out JsonElement syncedProp) &&
            syncedProp.ValueKind == JsonValueKind.String)
        {
            string? synced = syncedProp.GetString();
            if (!string.IsNullOrWhiteSpace(synced))
            {
                TrySaveDiskCache(artist, title, synced);
                return LrcParser.Parse(synced, sourceName);
            }
        }

        return null;
    }

    private void TrySaveDiskCache(string artist, string title, string lrcContent)
    {
        try
        {
            string path = Path.Combine(_cacheFolder, $"{TitleCleaner.SanitizeFileName(artist)} - {TitleCleaner.SanitizeFileName(title)}.lrc");
            File.WriteAllText(path, lrcContent);
        }
        catch
        {
            // Ignore cache write errors
        }
    }

    public void Dispose()
    {
        _http.Dispose();
    }
}
