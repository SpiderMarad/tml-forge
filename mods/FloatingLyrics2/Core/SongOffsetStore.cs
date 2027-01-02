#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Terraria;

namespace FloatingLyrics.Core;

public sealed class SongOffsetStore
{
    private readonly string _filePath;
    private readonly ConcurrentDictionary<string, int> _offsets = new(StringComparer.OrdinalIgnoreCase);

    public SongOffsetStore()
    {
        string dir = Path.Combine(Main.SavePath, "FloatingLyrics");
        _filePath = Path.Combine(dir, "song_offsets.json");
        try
        {
            Directory.CreateDirectory(dir);
            if (File.Exists(_filePath))
            {
                string raw = File.ReadAllText(_filePath);
                var parsed = JsonSerializer.Deserialize<Dictionary<string, int>>(raw);
                if (parsed != null)
                {
                    foreach (var kv in parsed)
                        _offsets[kv.Key] = Math.Clamp(kv.Value, -10000, 10000);
                }
            }
        }
        catch { }
    }

    public int GetOffsetMs(string? trackKey)
    {
        if (string.IsNullOrWhiteSpace(trackKey))
            return 0;
        return _offsets.TryGetValue(trackKey, out int val) ? val : 0;
    }

    public void SetOffsetMs(string? trackKey, int offsetMs)
    {
        if (string.IsNullOrWhiteSpace(trackKey))
            return;

        int clamped = Math.Clamp(offsetMs, -10000, 10000);
        if (clamped == 0)
            _offsets.TryRemove(trackKey, out _);
        else
            _offsets[trackKey] = clamped;

        Save();
    }

    private void Save()
    {
        try
        {
            string json = JsonSerializer.Serialize(_offsets, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_filePath, json);
        }
        catch { }
    }
}
