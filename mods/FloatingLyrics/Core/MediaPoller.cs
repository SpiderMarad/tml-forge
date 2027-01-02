#nullable enable
using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace FloatingLyrics.Core;

public sealed class MediaPoller : IDisposable
{
    private readonly HttpClient _http;
    private CancellationTokenSource? _cts;
    private Task? _loopTask;

    private volatile TrackSnapshot? _latestTrack;
    private volatile bool _bridgeConnected;
    private volatile string _lastStatusMessage = "Waiting for media bridge...";

    private Func<string> _getUrl = () => "http:\u002F\u002F127.0.0.1:41234/now-playing";
    private Func<int> _getIntervalMs = () => 250;

    public TrackSnapshot? LatestTrack => _latestTrack;
    public bool BridgeConnected => _bridgeConnected;
    public string LastStatusMessage => _lastStatusMessage;

    public MediaPoller()
    {
        _http = new HttpClient
        {
            Timeout = TimeSpan.FromMilliseconds(1500)
        };
    }

    public void Start(Func<string> getUrl, Func<int> getIntervalMs)
    {
        Stop();
        _getUrl = getUrl;
        _getIntervalMs = getIntervalMs;
        _cts = new CancellationTokenSource();
        _loopTask = Task.Run(() => PollLoopAsync(_cts.Token));
    }

    public void Stop()
    {
        try { _cts?.Cancel(); } catch { }
        _cts?.Dispose();
        _cts = null;
        _loopTask = null;
    }

    private async Task PollLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            int delayMs = Math.Clamp(_getIntervalMs(), 150, 2000);
            string url = _getUrl();

            if (!string.IsNullOrWhiteSpace(url))
                await PollOnceAsync(url, ct);

            try { await Task.Delay(delayMs, ct); }
            catch (TaskCanceledException) { break; }
        }
    }

    private async Task PollOnceAsync(string url, CancellationToken ct)
    {
        try
        {
            using HttpResponseMessage resp = await _http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode)
            {
                _bridgeConnected = false;
                _lastStatusMessage = $"Bridge returned HTTP {(int)resp.StatusCode}";
                return;
            }

            string body = await resp.Content.ReadAsStringAsync(ct);
            using JsonDocument doc = JsonDocument.Parse(body);
            JsonElement root = doc.RootElement;

            _bridgeConnected = true;

            string title = GetString(root, "title");
            if (string.IsNullOrWhiteSpace(title))
            {
                _latestTrack = null;
                _lastStatusMessage = "Bridge connected (no active track)";
                return;
            }

            string artist = GetString(root, "artist");
            string album = GetString(root, "album");
            string sourceApp = GetString(root, "sourceApp");
            double durationSec = GetDouble(root, "durationSec", 0.0);
            double positionSec = GetDouble(root, "positionSec", 0.0);
            bool isPlaying = GetBool(root, "isPlaying", false);
            double rate = GetDouble(root, "playbackRate", 1.0);

            DateTime nowUtc = DateTime.UtcNow;
            DateTime updatedUtc = nowUtc;
            long tsMs = GetLong(root, "positionUpdatedUnixMs", 0L);
            if (tsMs > 1_000_000_000_000L)
            {
                DateTime parsedUtc = DateTimeOffset.FromUnixTimeMilliseconds(tsMs).UtcDateTime;
                if (Math.Abs((nowUtc - parsedUtc).TotalSeconds) < 3.0)
                    updatedUtc = parsedUtc;
            }

            // Smooth tiny bridge jitter (<180ms) on the same playing track so lines don't stutter
            TrackSnapshot? prev = _latestTrack;
            var candidate = new TrackSnapshot(title, artist, album, sourceApp, durationSec, positionSec, updatedUtc, isPlaying, rate);
            if (prev != null && prev.TrackKey == candidate.TrackKey && prev.IsPlaying && isPlaying)
            {
                double predictedPos = prev.GetInterpolatedPositionSec(nowUtc, 0);
                double reportedPos = candidate.GetInterpolatedPositionSec(nowUtc, 0);
                if (Math.Abs(reportedPos - predictedPos) < 0.18)
                {
                    candidate = prev with { DurationSec = durationSec, PlaybackRate = rate, SourceApp = sourceApp };
                }
            }

            _latestTrack = candidate;
            _lastStatusMessage = $"Connected ({(string.IsNullOrWhiteSpace(sourceApp) ? "Media Bridge" : sourceApp)})";
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch
        {
            _bridgeConnected = false;
            _latestTrack = null;
            _lastStatusMessage = "Bridge offline (run PC/Android bridge or /lyrics test)";
        }
    }

    private static string GetString(JsonElement el, string prop)
        => el.TryGetProperty(prop, out JsonElement val) && val.ValueKind == JsonValueKind.String
            ? val.GetString() ?? string.Empty
            : string.Empty;

    private static double GetDouble(JsonElement el, string prop, double fallback)
        => el.TryGetProperty(prop, out JsonElement val) && val.ValueKind == JsonValueKind.Number
            ? val.GetDouble()
            : fallback;

    private static long GetLong(JsonElement el, string prop, long fallback)
        => el.TryGetProperty(prop, out JsonElement val) && val.ValueKind == JsonValueKind.Number
            ? val.GetInt64()
            : fallback;

    private static bool GetBool(JsonElement el, string prop, bool fallback)
        => el.TryGetProperty(prop, out JsonElement val) && (val.ValueKind == JsonValueKind.True || val.ValueKind == JsonValueKind.False)
            ? val.GetBoolean()
            : fallback;

    public void Dispose()
    {
        Stop();
        _http.Dispose();
    }
}
