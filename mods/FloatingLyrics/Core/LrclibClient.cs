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
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("FloatingLyrics-tModLoader/1.0.0");

        string baseDir = Path.Combine(Main.SavePath, "FloatingLyrics");
        _localFolder = Path.Combine(baseDir, "Local");
        _cacheFolder = Path.Combine(baseDir, "Cache");

        try
        {
            Directory.CreateDirectory(_localFolder);
            Directory.CreateDirectory(_cacheFolder);
        }
        catch { }
    }

    public void ClearCacheFor(string trackKey)
    {
        _memoryCache.TryRemove(trackKey, out _);
    }

    public void DeleteDiskCacheFor(TrackSnapshot track)
    {
        try
        {
            var (artist, title) = TitleCleaner.Clean(track.Artist, track.Title);
            string cacheFile = Path.Combine(_cacheFolder, $"{TitleCleaner.SanitizeFileName(artist)} - {TitleCleaner.SanitizeFileName(title)}.lrc");
            if (File.Exists(cacheFile))
                File.Delete(cacheFile);
        }
        catch { }
    }

    public async Task<ParsedLyrics?> FetchLyricsAsync(
        TrackSnapshot track,
        bool allowLocalLrc,
        bool allowLrclib,
        bool allowNetEase,
        bool allowPlainFallback,
        CancellationToken ct)
    {
        if (_memoryCache.TryGetValue(track.TrackKey, out ParsedLyrics? cached))
            return cached;

        var (artist, title) = TitleCleaner.Clean(track.Artist, track.Title);
        if (string.IsNullOrWhiteSpace(title))
            return null;

        string primaryArtist = TitleCleaner.ExtractPrimaryArtist(artist);
        string baseTitle = TitleCleaner.StripFeaturesAndParens(title);

        // 1. Local .lrc folder (highest priority — offline & custom timing)
        if (allowLocalLrc)
        {
            ParsedLyrics? local = TryReadLocalLrc(artist, title) ?? TryReadLocalLrc(primaryArtist, baseTitle);
            if (local != null)
            {
                _memoryCache[track.TrackKey] = local;
                return local;
            }
        }

        // 2. Disk cache from previous synced lookups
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
            catch { }
        }

        ParsedLyrics? plainFallback = null;

        // 3. LRCLIB Exact + Multi-strategy Search
        if (allowLrclib)
        {
            var (exactSynced, exactPlain) = await QueryLrclibExactAsync(artist, title, track.Album, track.DurationSec, ct);
            if (exactSynced != null)
            {
                _memoryCache[track.TrackKey] = exactSynced;
                return exactSynced;
            }
            plainFallback ??= exactPlain;

            if (!string.Equals(primaryArtist, artist, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(baseTitle, title, StringComparison.OrdinalIgnoreCase))
            {
                var (cleanSynced, cleanPlain) = await QueryLrclibExactAsync(primaryArtist, baseTitle, string.Empty, track.DurationSec, ct);
                if (cleanSynced != null)
                {
                    _memoryCache[track.TrackKey] = cleanSynced;
                    return cleanSynced;
                }
                plainFallback ??= cleanPlain;
            }

            string[] queries =
            {
                string.IsNullOrWhiteSpace(artist) ? title : $"{artist} {title}",
                string.IsNullOrWhiteSpace(primaryArtist) ? baseTitle : $"{primaryArtist} {baseTitle}",
                baseTitle
            };

            string? lastQuery = null;
            foreach (string q in queries)
            {
                if (string.IsNullOrWhiteSpace(q) || string.Equals(q, lastQuery, StringComparison.OrdinalIgnoreCase))
                    continue;
                lastQuery = q;

                var (searchSynced, searchPlain) = await QueryLrclibSearchAsync(q, artist, title, track.DurationSec, ct);
                if (searchSynced != null)
                {
                    _memoryCache[track.TrackKey] = searchSynced;
                    return searchSynced;
                }
                plainFallback ??= searchPlain;
            }
        }

        // 4. NetEase Cloud Music synced fallback (great for J-Pop, K-Pop, C-Pop, Bollywood, regional tracks)
        if (allowNetEase)
        {
            ParsedLyrics? netEase = await QueryNetEaseAsync(primaryArtist, baseTitle, artist, title, track.DurationSec, ct);
            if (netEase != null)
            {
                _memoryCache[track.TrackKey] = netEase;
                return netEase;
            }
        }

        // 5. Auto-paced plain lyrics fallback (if synced lyrics aren't available anywhere)
        if (allowPlainFallback && plainFallback != null)
        {
            _memoryCache[track.TrackKey] = plainFallback;
            return plainFallback;
        }

        _memoryCache[track.TrackKey] = null;
        return null;
    }

    private ParsedLyrics? TryReadLocalLrc(string artist, string title)
    {
        if (string.IsNullOrWhiteSpace(title))
            return null;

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
            catch { }
        }

        return null;
    }

    private async Task<(ParsedLyrics? Synced, ParsedLyrics? Plain)> QueryLrclibExactAsync(
        string artist,
        string title,
        string album,
        double durationSec,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(artist) || string.IsNullOrWhiteSpace(title))
            return (null, null);

        try
        {
            string url = $"https:\u002F\u002Flrclib.net/api/get?artist_name={Uri.EscapeDataString(artist)}&track_name={Uri.EscapeDataString(title)}";
            if (!string.IsNullOrWhiteSpace(album))
                url += $"&album_name={Uri.EscapeDataString(album)}";
            if (durationSec > 1.0)
                url += $"&duration={(int)Math.Round(durationSec)}";

            using HttpResponseMessage resp = await _http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode)
                return (null, null);

            string json = await resp.Content.ReadAsStringAsync(ct);
            return ParseLrclibObject(json, artist, title, durationSec, "LRCLIB Exact");
        }
        catch
        {
            return (null, null);
        }
    }

    private async Task<(ParsedLyrics? Synced, ParsedLyrics? Plain)> QueryLrclibSearchAsync(
        string query,
        string cacheArtist,
        string cacheTitle,
        double durationSec,
        CancellationToken ct)
    {
        try
        {
            string url = $"https:\u002F\u002Flrclib.net/api/search?q={Uri.EscapeDataString(query)}";
            using HttpResponseMessage resp = await _http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode)
                return (null, null);

            string json = await resp.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return (null, null);

            JsonElement? bestSynced = null;
            double bestSyncedScore = double.MaxValue;
            JsonElement? bestPlain = null;
            double bestPlainScore = double.MaxValue;
            JsonElement? firstInstrumental = null;

            foreach (JsonElement item in doc.RootElement.EnumerateArray())
            {
                bool instrumental = item.TryGetProperty("instrumental", out JsonElement instProp) && instProp.ValueKind == JsonValueKind.True;
                if (instrumental)
                {
                    firstInstrumental ??= item;
                    continue;
                }

                double itemDuration = item.TryGetProperty("duration", out JsonElement durProp) && durProp.ValueKind == JsonValueKind.Number
                    ? durProp.GetDouble()
                    : 0.0;

                double delta = durationSec > 1.0 && itemDuration > 1.0
                    ? Math.Abs(itemDuration - durationSec)
                    : 15.0;

                // Slight bonus if artist name overlaps
                string itemArtist = item.TryGetProperty("artistName", out JsonElement artProp) && artProp.ValueKind == JsonValueKind.String
                    ? artProp.GetString() ?? string.Empty
                    : string.Empty;
                if (!string.IsNullOrWhiteSpace(cacheArtist) &&
                    !string.IsNullOrWhiteSpace(itemArtist) &&
                    (itemArtist.Contains(TitleCleaner.ExtractPrimaryArtist(cacheArtist), StringComparison.OrdinalIgnoreCase) ||
                     cacheArtist.Contains(itemArtist, StringComparison.OrdinalIgnoreCase)))
                {
                    delta -= 12.0;
                }

                if (item.TryGetProperty("syncedLyrics", out JsonElement syncedProp) &&
                    syncedProp.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrWhiteSpace(syncedProp.GetString()))
                {
                    if (delta < bestSyncedScore)
                    {
                        bestSyncedScore = delta;
                        bestSynced = item;
                    }
                }
                else if (item.TryGetProperty("plainLyrics", out JsonElement plainProp) &&
                         plainProp.ValueKind == JsonValueKind.String &&
                         !string.IsNullOrWhiteSpace(plainProp.GetString()))
                {
                    if (delta < bestPlainScore)
                    {
                        bestPlainScore = delta;
                        bestPlain = item;
                    }
                }
            }

            if (bestSynced.HasValue)
            {
                string synced = bestSynced.Value.GetProperty("syncedLyrics").GetString() ?? string.Empty;
                TrySaveDiskCache(cacheArtist, cacheTitle, synced);
                return (LrcParser.Parse(synced, "LRCLIB"), null);
            }

            ParsedLyrics? plain = null;
            if (bestPlain.HasValue)
            {
                string plainText = bestPlain.Value.GetProperty("plainLyrics").GetString() ?? string.Empty;
                plain = LrcParser.CreateAutoPaced(plainText, durationSec, "LRCLIB (Auto-Paced)");
            }

            if (firstInstrumental.HasValue && plain == null)
                return (new ParsedLyrics(Array.Empty<LyricLine>(), true, true, "LRCLIB Instrumental"), null);

            return (null, plain);
        }
        catch
        {
            return (null, null);
        }
    }

    private async Task<ParsedLyrics?> QueryNetEaseAsync(
        string primaryArtist,
        string baseTitle,
        string cacheArtist,
        string cacheTitle,
        double durationSec,
        CancellationToken ct)
    {
        try
        {
            string query = string.IsNullOrWhiteSpace(primaryArtist) ? baseTitle : $"{primaryArtist} {baseTitle}";
            string searchUrl = $"https:\u002F\u002Fmusic.163.com/api/search/get/web?s={Uri.EscapeDataString(query)}&type=1&limit=6";

            using HttpRequestMessage req = new(HttpMethod.Get, searchUrl);
            req.Headers.TryAddWithoutValidation("Referer", "https:\u002F\u002Fmusic.163.com/");

            using HttpResponseMessage resp = await _http.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode)
                return null;

            string json = await resp.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("result", out JsonElement result) ||
                !result.TryGetProperty("songs", out JsonElement songs) ||
                songs.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            long bestId = -1;
            double bestDelta = double.MaxValue;

            foreach (JsonElement song in songs.EnumerateArray())
            {
                if (!song.TryGetProperty("id", out JsonElement idProp) || idProp.ValueKind != JsonValueKind.Number)
                    continue;

                long id = idProp.GetInt64();
                double songDurSec = song.TryGetProperty("duration", out JsonElement durProp) && durProp.ValueKind == JsonValueKind.Number
                    ? durProp.GetDouble() / 1000.0
                    : 0.0;

                double delta = durationSec > 1.0 && songDurSec > 1.0
                    ? Math.Abs(songDurSec - durationSec)
                    : 10.0;

                if (delta < bestDelta)
                {
                    bestDelta = delta;
                    bestId = id;
                }
            }

            if (bestId <= 0)
                return null;

            string lyricUrl = $"https:\u002F\u002Fmusic.163.com/api/song/lyric?os=pc&id={bestId}&lv=-1&tv=-1";
            using HttpRequestMessage lReq = new(HttpMethod.Get, lyricUrl);
            lReq.Headers.TryAddWithoutValidation("Referer", "https:\u002F\u002Fmusic.163.com/");

            using HttpResponseMessage lResp = await _http.SendAsync(lReq, ct);
            if (!lResp.IsSuccessStatusCode)
                return null;

            string lJson = await lResp.Content.ReadAsStringAsync(ct);
            using JsonDocument lDoc = JsonDocument.Parse(lJson);

            if (lDoc.RootElement.TryGetProperty("lrc", out JsonElement lrcObj) &&
                lrcObj.TryGetProperty("lyric", out JsonElement lyricProp) &&
                lyricProp.ValueKind == JsonValueKind.String)
            {
                string? lrc = lyricProp.GetString();
                if (!string.IsNullOrWhiteSpace(lrc))
                {
                    ParsedLyrics parsed = LrcParser.Parse(lrc, "NetEase Sync");
                    if (parsed.Lines.Count > 0)
                    {
                        TrySaveDiskCache(cacheArtist, cacheTitle, lrc);
                        return parsed;
                    }
                }
            }
        }
        catch { }

        return null;
    }

    private (ParsedLyrics? Synced, ParsedLyrics? Plain) ParseLrclibObject(
        string json,
        string artist,
        string title,
        double durationSec,
        string sourceName)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        if (root.TryGetProperty("instrumental", out JsonElement instProp) && instProp.ValueKind == JsonValueKind.True)
            return (new ParsedLyrics(Array.Empty<LyricLine>(), true, true, "LRCLIB Instrumental"), null);

        if (root.TryGetProperty("syncedLyrics", out JsonElement syncedProp) &&
            syncedProp.ValueKind == JsonValueKind.String)
        {
            string? synced = syncedProp.GetString();
            if (!string.IsNullOrWhiteSpace(synced))
            {
                TrySaveDiskCache(artist, title, synced);
                return (LrcParser.Parse(synced, sourceName), null);
            }
        }

        if (root.TryGetProperty("plainLyrics", out JsonElement plainProp) &&
            plainProp.ValueKind == JsonValueKind.String)
        {
            string? plain = plainProp.GetString();
            if (!string.IsNullOrWhiteSpace(plain))
            {
                return (null, LrcParser.CreateAutoPaced(plain, durationSec, "LRCLIB (Auto-Paced)"));
            }
        }

        return (null, null);
    }

    private void TrySaveDiskCache(string artist, string title, string lrcContent)
    {
        try
        {
            string path = Path.Combine(_cacheFolder, $"{TitleCleaner.SanitizeFileName(artist)} - {TitleCleaner.SanitizeFileName(title)}.lrc");
            File.WriteAllText(path, lrcContent);
        }
        catch { }
    }

    public void Dispose()
    {
        _http.Dispose();
    }
}
