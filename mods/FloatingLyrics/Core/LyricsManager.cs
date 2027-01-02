#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;
using FloatingLyrics.Config;

namespace FloatingLyrics.Core;

public sealed record LyricsRenderState(
    bool Visible,
    string HeaderText,
    string CurrentLine,
    string NextLine,
    float FadeAlpha
);

public sealed class LyricsManager : IDisposable
{
    private readonly MediaPoller _poller = new();
    private readonly LrclibClient _lrclib = new();

    private readonly object _lock = new();
    private string _activeTrackKey = string.Empty;
    private ParsedLyrics? _activeLyrics;
    private CancellationTokenSource? _fetchCts;
    private bool _isFetching;

    private bool _testMode;
    private DateTime _testStartUtc;
    private readonly ParsedLyrics _demoLyrics = LrcParser.CreateDemoLyrics();

    public LyricsRenderState CurrentRenderState { get; private set; } = new(false, string.Empty, string.Empty, string.Empty, 0f);
    public TrackSnapshot? LatestTrack => _poller.LatestTrack;
    public bool RuntimeHidden { get; set; }

    public void Start(Func<LyricsConfig> getConfig)
    {
        _poller.Start(
            () => getConfig()?.BridgeUrl ?? "http:\u002F\u002F127.0.0.1:41234/now-playing",
            () => getConfig()?.PollIntervalMs ?? 500
        );
    }

    public void StartTestMode()
    {
        _testMode = true;
        _testStartUtc = DateTime.UtcNow;
    }

    public void StopTestMode()
    {
        _testMode = false;
    }

    public void ForceReloadCurrentTrack()
    {
        lock (_lock)
        {
            if (!string.IsNullOrEmpty(_activeTrackKey))
            {
                _lrclib.ClearCacheFor(_activeTrackKey);
                _activeTrackKey = string.Empty;
                _activeLyrics = null;
            }
        }
    }

    public string GetStatusSummary(LyricsConfig config)
    {
        if (_testMode)
            return "Test Mode active (/lyrics stop to exit).";

        TrackSnapshot? track = _poller.LatestTrack;
        if (track == null)
            return $"{_poller.LastStatusMessage} | URL: {config.BridgeUrl}";

        double pos = track.GetInterpolatedPositionSec(DateTime.UtcNow, config.SyncOffsetMs);
        string lyricInfo;
        lock (_lock)
        {
            lyricInfo = _isFetching
                ? "Fetching lyrics..."
                : _activeLyrics != null
                    ? $"{_activeLyrics.SourceName} ({_activeLyrics.Lines.Count} lines)"
                    : "No synced lyrics found";
        }

        return $"{track.Artist} - {track.Title} [{TimeSpan.FromSeconds(pos):mm\\:ss}] ({(track.IsPlaying ? "Playing" : "Paused")}) | {lyricInfo}";
    }

    public void Update(LyricsConfig config)
    {
        if (config == null || !config.Enabled || RuntimeHidden)
        {
            CurrentRenderState = new LyricsRenderState(false, string.Empty, string.Empty, string.Empty, 0f);
            return;
        }

        DateTime now = DateTime.UtcNow;

        if (_testMode)
        {
            double demoElapsed = (now - _testStartUtc).TotalSeconds % 22.0;
            var (cur, next, lineElapsed) = _demoLyrics.GetLinesAt(demoElapsed);
            float alpha = (float)Math.Clamp(lineElapsed / 0.20, 0.0, 1.0);
            CurrentRenderState = new LyricsRenderState(
                true,
                "Floating Lyrics - Demo Track",
                cur,
                config.ShowNextLine ? next : string.Empty,
                alpha
            );
            return;
        }

        TrackSnapshot? track = _poller.LatestTrack;
        if (track == null || (!track.IsPlaying && config.HideWhenPaused))
        {
            CurrentRenderState = new LyricsRenderState(false, string.Empty, string.Empty, string.Empty, 0f);
            return;
        }

        EnsureLyricsLoaded(track, config);

        ParsedLyrics? lyrics;
        bool fetching;
        lock (_lock)
        {
            lyrics = _activeLyrics;
            fetching = _isFetching;
        }

        var (cleanArtist, cleanTitle) = TitleCleaner.Clean(track.Artist, track.Title);
        string header = string.IsNullOrWhiteSpace(cleanArtist) ? cleanTitle : $"{cleanArtist} - {cleanTitle}";

        if (lyrics == null)
        {
            if (fetching && config.ShowTrackHeader)
            {
                CurrentRenderState = new LyricsRenderState(true, header, "~ Fetching lyrics... ~", string.Empty, 0.7f);
            }
            else if (config.ShowTrackHeader)
            {
                CurrentRenderState = new LyricsRenderState(true, header, string.Empty, string.Empty, 0.85f);
            }
            else
            {
                CurrentRenderState = new LyricsRenderState(false, string.Empty, string.Empty, string.Empty, 0f);
            }
            return;
        }

        double posSec = track.GetInterpolatedPositionSec(now, config.SyncOffsetMs);
        var (currentLine, nextLine, elapsedOnLine) = lyrics.GetLinesAt(posSec);
        float fade = (float)Math.Clamp(elapsedOnLine / 0.18, 0.0, 1.0);

        bool hasAnything = !string.IsNullOrWhiteSpace(currentLine) || !string.IsNullOrWhiteSpace(nextLine) || config.ShowTrackHeader;
        CurrentRenderState = new LyricsRenderState(
            hasAnything,
            config.ShowTrackHeader ? header : string.Empty,
            currentLine,
            config.ShowNextLine ? nextLine : string.Empty,
            fade
        );
    }

    private void EnsureLyricsLoaded(TrackSnapshot track, LyricsConfig config)
    {
        CancellationToken token;
        lock (_lock)
        {
            if (_activeTrackKey == track.TrackKey)
                return;

            _activeTrackKey = track.TrackKey;
            _activeLyrics = null;
            _isFetching = true;

            _fetchCts?.Cancel();
            _fetchCts?.Dispose();
            _fetchCts = new CancellationTokenSource();
            token = _fetchCts.Token;
        }

        bool allowLocal = config.EnableLocalLrcLookup;
        bool allowWeb = config.EnableLrclibLookup;

        _ = Task.Run(async () =>
        {
            try
            {
                ParsedLyrics? fetched = await _lrclib.FetchLyricsAsync(track, allowLocal, allowWeb, token);
                if (token.IsCancellationRequested)
                    return;

                lock (_lock)
                {
                    if (_activeTrackKey == track.TrackKey)
                    {
                        _activeLyrics = fetched;
                        _isFetching = false;
                    }
                }
            }
            catch
            {
                lock (_lock)
                {
                    if (_activeTrackKey == track.TrackKey)
                        _isFetching = false;
                }
            }
        }, token);
    }

    public void Dispose()
    {
        _fetchCts?.Cancel();
        _fetchCts?.Dispose();
        _poller.Dispose();
        _lrclib.Dispose();
    }
}
