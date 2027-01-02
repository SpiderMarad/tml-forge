#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;
using FloatingLyrics.Config;
using ReLogic.Graphics;
using Terraria.GameContent;

namespace FloatingLyrics.Core;

public sealed record LyricsRenderState(
    bool Visible,
    string HeaderText,
    string PreviousLine,
    string CurrentLine,
    string CurrentSubLine,
    string NextLine,
    double LineElapsedSec,
    double LineDurationSec,
    double PositionSec,
    double DurationSec,
    bool IsPlaying,
    bool IsInstrumental,
    double CountdownSec,
    float FadeAlpha,
    string SourceTag
);

public sealed class LyricsManager : IDisposable
{
    private readonly MediaPoller _poller = new();
    private readonly LrclibClient _lrclib = new();
    private readonly OnlineRomanizer _romanizer = new();
    private readonly SongOffsetStore _songOffsets = new();

    private readonly object _lock = new();
    private string _activeTrackKey = string.Empty;
    private ParsedLyrics? _activeLyrics;
    private CancellationTokenSource? _fetchCts;
    private CancellationTokenSource? _langCts;
    private bool _isFetching;
    private string _langRequestedKey = string.Empty;

    private bool _testMode;
    private DateTime _testStartUtc;
    private readonly ParsedLyrics _demoLyrics = LrcParser.CreateDemoLyrics();

    public LyricsRenderState CurrentRenderState { get; private set; } = EmptyState();
    public TrackSnapshot? LatestTrack => _poller.LatestTrack;
    public bool RuntimeHidden { get; set; }
    public bool IsTestMode => _testMode;

    private static LyricsRenderState EmptyState()
        => new(false, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, 0, 1, 0, 0, false, false, 0, 0f, string.Empty);

    public void Start(Func<LyricsConfig> getConfig)
    {
        _poller.Start(
            () => getConfig()?.BridgeUrl ?? "http:\u002F\u002F127.0.0.1:41234/now-playing",
            () => getConfig()?.PollIntervalMs ?? 250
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

    public int GetCurrentSongOffsetMs()
    {
        TrackSnapshot? t = _poller.LatestTrack;
        return t != null ? _songOffsets.GetOffsetMs(t.TrackKey) : 0;
    }

    public void SetCurrentSongOffsetMs(int offsetMs)
    {
        TrackSnapshot? t = _poller.LatestTrack;
        if (t != null)
            _songOffsets.SetOffsetMs(t.TrackKey, offsetMs);
    }

    public void ForceReloadCurrentTrack()
    {
        TrackSnapshot? t = _poller.LatestTrack;
        if (t != null)
            _lrclib.DeleteDiskCacheFor(t);

        lock (_lock)
        {
            if (!string.IsNullOrEmpty(_activeTrackKey))
            {
                _lrclib.ClearCacheFor(_activeTrackKey);
                _activeTrackKey = string.Empty;
                _activeLyrics = null;
                _langRequestedKey = string.Empty;
            }
        }
    }

    public string GetStatusSummary(LyricsConfig config)
    {
        if (_testMode)
            return "Preview Test Mode active (/lyrics stop to exit).";

        TrackSnapshot? track = _poller.LatestTrack;
        if (track == null)
            return $"{_poller.LastStatusMessage} | URL: {config.BridgeUrl}";

        int songOff = _songOffsets.GetOffsetMs(track.TrackKey);
        double pos = track.GetInterpolatedPositionSec(DateTime.UtcNow, config.SyncOffsetMs + songOff);
        string lyricInfo;
        lock (_lock)
        {
            lyricInfo = _isFetching
                ? "Fetching lyrics..."
                : _activeLyrics != null
                    ? $"{_activeLyrics.SourceName} ({_activeLyrics.Lines.Count} lines)"
                    : "No lyrics found";
        }

        return $"{track.Artist} - {track.Title} [{TimeSpan.FromSeconds(pos):mm\\:ss}] ({(track.IsPlaying ? "Playing" : "Paused")}) | {lyricInfo} | Offset: {config.SyncOffsetMs + songOff}ms (song {songOff}ms) | Lang: {config.LanguageMode}";
    }

    public void Update(LyricsConfig config)
    {
        if (config == null || !config.Enabled || RuntimeHidden)
        {
            CurrentRenderState = EmptyState();
            return;
        }

        DateTime now = DateTime.UtcNow;

        if (_testMode)
        {
            const double demoDur = 24.0;
            double demoElapsed = (now - _testStartUtc).TotalSeconds % demoDur;
            LyricFrame frame = _demoLyrics.GetFrameAt(demoElapsed);
            float alpha = (float)Math.Clamp(frame.LineElapsedSec / 0.22, 0.0, 1.0);
            CurrentRenderState = new LyricsRenderState(
                true,
                "Floating Lyrics - Demo Preview",
                config.LayoutStyle == LyricsLayoutStyle.List ? frame.Previous : string.Empty,
                frame.Current,
                string.Empty,
                config.LayoutStyle != LyricsLayoutStyle.Subtitle ? frame.Next : string.Empty,
                frame.LineElapsedSec,
                frame.LineDurationSec,
                demoElapsed,
                demoDur,
                true,
                false,
                frame.CountdownToNextSec,
                alpha,
                "Preview"
            );
            return;
        }

        TrackSnapshot? track = _poller.LatestTrack;
        if (track == null || (!track.IsPlaying && config.HideWhenPaused))
        {
            CurrentRenderState = EmptyState();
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

        int totalOffsetMs = config.SyncOffsetMs + _songOffsets.GetOffsetMs(track.TrackKey);
        double posSec = track.GetInterpolatedPositionSec(now, totalOffsetMs);

        var (cleanArtist, cleanTitle) = TitleCleaner.Clean(track.Artist, track.Title);
        string header = string.IsNullOrWhiteSpace(cleanArtist) ? cleanTitle : $"{cleanArtist} - {cleanTitle}";

        if (lyrics == null)
        {
            if (fetching && config.ShowTrackHeader)
            {
                CurrentRenderState = new LyricsRenderState(
                    true, header, string.Empty, "Searching for synced lyrics...", string.Empty, string.Empty,
                    1.0, 1.0, posSec, track.DurationSec, track.IsPlaying, false, 0.0, 0.75f, "Searching"
                );
            }
            else if (config.ShowTrackHeader)
            {
                CurrentRenderState = new LyricsRenderState(
                    true, header, string.Empty, string.Empty, string.Empty, string.Empty,
                    1.0, 1.0, posSec, track.DurationSec, track.IsPlaying, false, 0.0, 0.90f, string.Empty
                );
            }
            else
            {
                CurrentRenderState = EmptyState();
            }
            return;
        }

        EnsureLanguageProcessing(track.TrackKey, lyrics, config);

        LyricFrame f = lyrics.GetFrameAt(posSec);
        float fade = (float)Math.Clamp(f.LineElapsedSec / 0.18, 0.0, 1.0);

        DynamicSpriteFont? font = FontAssets.MouseText is { IsLoaded: true } ? FontAssets.MouseText.Value : null;
        string prevLine = config.LayoutStyle == LyricsLayoutStyle.List && f.ActiveIndex > 0
            ? FormatLine(lyrics, f.ActiveIndex - 1, f.Previous, config, font, out _)
            : string.Empty;

        string currentSub = string.Empty;
        string curLine = f.ActiveIndex >= 0
            ? FormatLine(lyrics, f.ActiveIndex, f.Current, config, font, out currentSub)
            : f.Current;

        string nextLine = config.LayoutStyle != LyricsLayoutStyle.Subtitle && f.ActiveIndex + 1 < lyrics.Lines.Count
            ? FormatLine(lyrics, f.ActiveIndex + 1, f.Next, config, font, out _)
            : string.Empty;

        bool hasAnything = !string.IsNullOrWhiteSpace(curLine) ||
                           !string.IsNullOrWhiteSpace(nextLine) ||
                           (config.ShowInstrumentalDots && f.CountdownToNextSec > 0.5) ||
                           config.ShowTrackHeader;

        CurrentRenderState = new LyricsRenderState(
            hasAnything,
            config.ShowTrackHeader ? header : string.Empty,
            prevLine,
            curLine,
            currentSub,
            nextLine,
            f.LineElapsedSec,
            f.LineDurationSec,
            posSec,
            track.DurationSec,
            track.IsPlaying,
            lyrics.IsInstrumental,
            f.CountdownToNextSec,
            fade,
            lyrics.SourceName
        );
    }

    private string FormatLine(
        ParsedLyrics lyrics,
        int index,
        string raw,
        LyricsConfig config,
        DynamicSpriteFont? font,
        out string subLine)
    {
        subLine = string.Empty;
        if (string.IsNullOrWhiteSpace(raw) || index < 0 || index >= lyrics.Lines.Count)
            return raw;

        ProcessedLanguagePack? pack = lyrics.LanguagePack;
        string? rom = pack != null && index < pack.RomanizedLines.Count ? pack.RomanizedLines[index] : null;
        string? tr = pack != null && index < pack.TranslatedLines.Count ? pack.TranslatedLines[index] : null;

        switch (config.LanguageMode)
        {
            case LanguageDisplayMode.Romanized:
                return !string.IsNullOrWhiteSpace(rom) ? rom : TextTransliterator.Transliterate(raw);

            case LanguageDisplayMode.Translated:
                return !string.IsNullOrWhiteSpace(tr) ? tr : (!string.IsNullOrWhiteSpace(rom) ? rom : TextTransliterator.Transliterate(raw));

            case LanguageDisplayMode.RomanizedAndTranslated:
            {
                string primary = !string.IsNullOrWhiteSpace(rom)
                    ? rom
                    : (FontGlyphHelper.HasUnsupportedCharacters(font, raw) ? TextTransliterator.Transliterate(raw) : raw);
                if (!string.IsNullOrWhiteSpace(tr) && !string.Equals(tr.Trim(), primary.Trim(), StringComparison.OrdinalIgnoreCase))
                    subLine = tr;
                return primary;
            }

            default: // Auto
                if (!FontGlyphHelper.HasUnsupportedCharacters(font, raw))
                    return raw;
                return !string.IsNullOrWhiteSpace(rom) ? rom : TextTransliterator.Transliterate(raw);
        }
    }

    private void EnsureLanguageProcessing(string trackKey, ParsedLyrics lyrics, LyricsConfig config)
    {
        if (!config.EnableOnlineRomanizeAndTranslate || lyrics.Lines.Count == 0 || lyrics.IsInstrumental)
            return;

        string targetLang = string.IsNullOrWhiteSpace(config.TranslationLanguage) ? "en" : config.TranslationLanguage.Trim().ToLowerInvariant();
        bool needsTranslation = config.LanguageMode == LanguageDisplayMode.Translated || config.LanguageMode == LanguageDisplayMode.RomanizedAndTranslated;
        bool hasNonLatin = false;

        if (!needsTranslation)
        {
            int sampleMax = Math.Min(12, lyrics.Lines.Count);
            for (int i = 0; i < sampleMax; i++)
            {
                if (FontGlyphHelper.ContainsNonLatinScript(lyrics.Lines[i].Text))
                {
                    hasNonLatin = true;
                    break;
                }
            }
        }

        if (!needsTranslation && !hasNonLatin)
            return;

        string requestId = $"{trackKey}|{targetLang}|{lyrics.Lines.Count}";
        CancellationToken token;

        lock (_lock)
        {
            if (_langRequestedKey == requestId)
                return;
            if (lyrics.LanguagePack != null && lyrics.LanguagePack.TargetLanguage == targetLang)
                return;

            _langRequestedKey = requestId;
            _langCts?.Cancel();
            _langCts?.Dispose();
            _langCts = new CancellationTokenSource();
            token = _langCts.Token;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                ProcessedLanguagePack? pack = await _romanizer.ProcessLyricsAsync(trackKey, lyrics.Lines, targetLang, token);
                if (!token.IsCancellationRequested && pack != null)
                {
                    lyrics.LanguagePack = pack;
                }
            }
            catch { }
        }, token);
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
            _langRequestedKey = string.Empty;
            _isFetching = true;

            _fetchCts?.Cancel();
            _fetchCts?.Dispose();
            _fetchCts = new CancellationTokenSource();
            token = _fetchCts.Token;
        }

        bool allowLocal = config.EnableLocalLrcLookup;
        bool allowLrclib = config.EnableLrclibLookup;
        bool allowNetEase = config.EnableNetEaseFallback;
        bool allowPlain = config.AllowAutoPacedPlainLyrics;

        _ = Task.Run(async () =>
        {
            try
            {
                ParsedLyrics? fetched = await _lrclib.FetchLyricsAsync(track, allowLocal, allowLrclib, allowNetEase, allowPlain, token);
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
        _langCts?.Cancel();
        _langCts?.Dispose();
        _poller.Dispose();
        _lrclib.Dispose();
        _romanizer.Dispose();
    }
}
