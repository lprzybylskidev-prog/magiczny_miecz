#nullable enable

using System;
using System.Buffers.Binary;
using System.Security.Cryptography;

namespace MagicznyMiecz.Gameplay;

internal sealed class MatchRandom
{
    private readonly Random? _testRandom;
    private readonly Func<int, int>? _testRoll;
    private ulong _state;

    public MatchRandom(ulong state) => _state = state;

    public MatchRandom(Random random, Func<int, int>? roll = null)
    {
        _testRandom = random;
        _testRoll = roll;
    }

    public static MatchRandom Create()
    {
        Span<byte> seed = stackalloc byte[sizeof(ulong)];
        RandomNumberGenerator.Fill(seed);
        return new MatchRandom(BinaryPrimitives.ReadUInt64LittleEndian(seed));
    }

    public ulong CaptureState() => _testRandom is null
        ? _state
        : throw new InvalidOperationException("The injected test random source does not expose its state.");

    public int Roll(int sides) => _testRoll?.Invoke(sides) ?? Next(sides) + 1;

    public int Next(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        if (_testRandom is not null)
            return _testRandom.Next(count);

        // Reject the incomplete interval before reducing to the requested range.
        var bound = (ulong)count;
        var threshold = unchecked(0UL - bound) % bound;
        ulong value;
        do
        {
            value = NextUInt64();
        } while (value < threshold);
        return (int)(value % bound);
    }

    public void Shuffle<T>(T[] items)
    {
        if (_testRandom is not null)
        {
            _testRandom.Shuffle(items);
            return;
        }

        for (var index = items.Length - 1; index > 0; index--)
        {
            var other = Next(index + 1);
            (items[index], items[other]) = (items[other], items[index]);
        }
    }

    private ulong NextUInt64()
    {
        // SplitMix64 uses a single 64-bit state, including the valid seed zero.
        unchecked
        {
            _state += 0x9E3779B97F4A7C15UL;
            var value = _state;
            value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
            value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
            return value ^ (value >> 31);
        }
    }
}
