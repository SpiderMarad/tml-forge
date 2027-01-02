<#
.SYNOPSIS
    Zero-dependency Windows SMTC Media Bridge for Floating Lyrics (tModLoader).
    Reads ANY Windows background music app (Spotify, Chrome/Edge YouTube, VLC, foobar2000, Apple Music, local players)
    and serves JSON at http://127.0.0.1:41234/now-playing
#>

param(
    [int]$Port = 41234
)

$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.Runtime.WindowsRuntime
$null = [Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager, Windows.Media.Control, ContentType=WindowsRuntime]
$null = [Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus, Windows.Media.Control, ContentType=WindowsRuntime]

$asTaskGeneric = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {
    $_.Name -eq 'AsTask' -and
    $_.GetParameters().Count -eq 1 -and
    $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1'
})[0]

function Await-WinRT($WinRtTask, $ResultType) {
    $netTask = $asTaskGeneric.MakeGenericMethod($ResultType).Invoke($null, @($WinRtTask))
    $netTask.Wait(-1) | Out-Null
    return $netTask.Result
}

$manager = Await-WinRT ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager]::RequestAsync()) ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager])

function Get-NowPlayingObject {
    $session = $manager.GetCurrentSession()
    if ($null -eq $session) {
        return @{
            title = ""
            artist = ""
            album = ""
            sourceApp = ""
            durationSec = 0
            positionSec = 0
            isPlaying = $false
            playbackRate = 1.0
            positionUpdatedUnixMs = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()
        }
    }

    $props = Await-WinRT ($session.TryGetMediaPropertiesAsync()) ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties])
    $timeline = $session.GetTimelineProperties()
    $playback = $session.GetPlaybackInfo()

    $isPlaying = ($playback.PlaybackStatus -eq [Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus]::Playing)
    $rate = if ($null -ne $playback.PlaybackRate) { [double]$playback.PlaybackRate } else { 1.0 }

    $updatedUtc = if ($timeline.LastUpdatedTime.Year -gt 2000) {
        $timeline.LastUpdatedTime.ToUniversalTime().ToUnixTimeMilliseconds()
    } else {
        [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()
    }

    return @{
        title = if ($props.Title) { [string]$props.Title } else { "" }
        artist = if ($props.Artist) { [string]$props.Artist } else { "" }
        album = if ($props.AlbumTitle) { [string]$props.AlbumTitle } else { "" }
        sourceApp = [string]$session.SourceAppUserModelId
        durationSec = [math]::Max(0.0, $timeline.EndTime.TotalSeconds)
        positionSec = [math]::Max(0.0, $timeline.Position.TotalSeconds)
        isPlaying = $isPlaying
        playbackRate = $rate
        positionUpdatedUnixMs = $updatedUtc
    }
}

$listener = New-Object System.Net.HttpListener
$prefix = "http://127.0.0.1:$Port/"
$listener.Prefixes.Add($prefix)
$listener.Start()

Write-Host "Floating Lyrics Windows Bridge running at ${prefix}now-playing" -ForegroundColor Cyan
Write-Host "Supports Spotify, YouTube (Browser), VLC, foobar2000, MusicBee, Apple Music, and local players." -ForegroundColor Gray
Write-Host "Keep this window open while playing Terraria. Press Ctrl+C to stop." -ForegroundColor Yellow

try {
    while ($listener.IsListening) {
        $context = $listener.GetContext()
        try {
            $payload = Get-NowPlayingObject | ConvertTo-Json -Compress
        } catch {
            $payload = '{"title":"","artist":"","album":"","sourceApp":"","durationSec":0,"positionSec":0,"isPlaying":false,"playbackRate":1.0,"positionUpdatedUnixMs":0}'
        }

        $bytes = [System.Text.Encoding]::UTF8.GetBytes($payload)
        $response = $context.Response
        $response.ContentType = "application/json; charset=utf-8"
        $response.StatusCode = 200
        $response.ContentLength64 = $bytes.Length
        $response.OutputStream.Write($bytes, 0, $bytes.Length)
        $response.OutputStream.Close()
    }
} finally {
    $listener.Stop()
}
