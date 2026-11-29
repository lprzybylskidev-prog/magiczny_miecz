#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using MagicznyMiecz.Gameplay;

namespace MagicznyMiecz.Presentation;

internal sealed class MatchHistory(long budget)
{
    // Covers collection entries, the record and array header, and allocator alignment.
    private const int EntryOverhead = 160;
    private sealed record Entry(int Position, byte[] Data, TimeSpan Duration, int Viewer)
    {
        public long Cost => (long)Data.Length + EntryOverhead;
    }

    private readonly SortedDictionary<int, Entry> _entries = [];
    public long RetainedBytes { get; private set; }

    public bool Contains(int position) => position >= 0 && _entries.ContainsKey(position);

    public void Add(int position, MatchSnapshot snapshot, TimeSpan duration, int viewer)
    {
        using var buffer = new MemoryStream();
        using (var compressor = new BrotliStream(buffer, CompressionLevel.Fastest, leaveOpen: true))
            compressor.Write(snapshot.Write());
        var entry = new Entry(position, buffer.ToArray(), duration, viewer);
        if (entry.Cost > budget)
            return;

        Remove(position);
        while (_entries.Count > 0 && RetainedBytes + entry.Cost > budget)
            Remove(_entries.First().Key);
        _entries.Add(position, entry);
        RetainedBytes += entry.Cost;
    }

    public (MatchSnapshot Snapshot, TimeSpan Duration, int Viewer) Read(int position)
    {
        var entry = _entries[position];
        using var input = new MemoryStream(entry.Data, writable: false);
        using var decompressor = new BrotliStream(input, CompressionMode.Decompress);
        using var buffer = new MemoryStream();
        decompressor.CopyTo(buffer);
        return (MatchSnapshot.Read(buffer.GetBuffer().AsSpan(0, checked((int)buffer.Length))), entry.Duration, entry.Viewer);
    }

    public void Truncate(int after)
    {
        foreach (var position in _entries.Keys.Where(position => position > after).ToArray())
            Remove(position);
    }

    public void Clear()
    {
        _entries.Clear();
        RetainedBytes = 0;
    }

    private void Remove(int position)
    {
        if (_entries.Remove(position, out var removed))
            RetainedBytes -= removed.Cost;
    }
}
