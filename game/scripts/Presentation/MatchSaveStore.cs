#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MagicznyMiecz.Gameplay;

namespace MagicznyMiecz.Presentation;

internal enum SaveKind { Manual, Automatic, Quick, Historical }

internal sealed record MatchSaveInfo(Guid Id, Guid MatchId, string Name, string MatchName, DateTimeOffset SavedAt,
    TimeSpan Duration, int Round, SnapshotPlayer[] Players, string[] Characters, string[] AddOns, SaveKind Kind, bool UsedDevelopment,
    string? BoardImage, string Publication, int StateVersion, int[] Colours, int Viewer, string Digest);

internal sealed record MatchSave(MatchSaveInfo Info, MatchSnapshot Snapshot);
internal sealed record MatchSaveListing(Guid Id, MatchSaveInfo? Info, string? Error);

internal sealed class MatchSaveStore(string directory)
{
    private const int Format = 1;
    private const int Magic = 0x4D4D5347;
    private const int HeaderLimit = 262144;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow
    };
    private readonly object _gate = new();

    public IReadOnlyList<MatchSaveListing> List()
    {
        if (!Directory.Exists(directory))
            return [];

        var saves = new List<MatchSaveListing>();
        foreach (var path in Directory.EnumerateFiles(directory, "*.mmsave"))
        {
            if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "N", out var id))
                continue;
            try
            {
                using var input = Open(path);
                saves.Add(new(id, ReadInfo(input, id), null));
            }
            catch (Exception error) when (IsStorageError(error))
            {
                saves.Add(new(id, null, error is InvalidDataException ? error.Message : "Nie można odczytać metadanych zapisu."));
            }
        }
        return saves.OrderByDescending(save => save.Info?.SavedAt ?? DateTimeOffset.MinValue).ToArray();
    }

    public MatchSave Read(Guid id)
    {
        using var input = Open(PathFor(id));
        var info = ReadInfo(input, id);
        var length = input.BaseStream.Length - input.BaseStream.Position;
        if (length is <= 0 or > int.MaxValue)
            throw new InvalidDataException("Zapis jest niekompletny.");
        var payload = input.ReadBytes((int)length);
        if (payload.LongLength != length || Digest(payload) != info.Digest)
            throw new InvalidDataException("Zawartość zapisu jest uszkodzona.");
        var snapshot = MatchSnapshot.Read(payload);
        if (snapshot.Publication != info.Publication || !snapshot.Players.SequenceEqual(info.Players))
            throw new InvalidDataException("Metadane zapisu są niespójne.");
        return new(info, snapshot);
    }

    public void Write(MatchSave save, int? automaticRetention = null)
    {
        lock (_gate)
        {
            var payload = save.Snapshot.Write();
            var info = save.Info with
            {
                Digest = Digest(payload), StateVersion = MatchSnapshot.Format, Publication = save.Snapshot.Publication
            };
            Validate(info, info.Id);
            WriteAtomic(info, output => output.Write(payload));

            if (info.Kind == SaveKind.Automatic && automaticRetention is { } retain)
                foreach (var old in List().Select(item => item.Info).OfType<MatchSaveInfo>()
                    .Where(item => item.MatchId == info.MatchId && item.Kind == SaveKind.Automatic)
                    .Skip(Math.Max(1, retain)))
                    Delete(old.Id);
        }
    }

    public void Rename(Guid id, string name)
    {
        lock (_gate)
        {
            using var input = Open(PathFor(id));
            var info = ReadInfo(input, id) with { Name = name };
            Validate(info, id);
            WriteAtomic(info, output => input.BaseStream.CopyTo(output.BaseStream));
        }
    }

    public void Delete(Guid id)
    {
        lock (_gate)
            File.Delete(PathFor(id));
    }

    private void WriteAtomic(MatchSaveInfo info, Action<BinaryWriter> write)
    {
        Directory.CreateDirectory(directory);
        var target = PathFor(info.Id);
        var temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, System.IO.FileAccess.Write, FileShare.None))
            using (var output = new BinaryWriter(stream, Encoding.UTF8))
            {
                var header = JsonSerializer.SerializeToUtf8Bytes(info, Json);
                if (header.Length > HeaderLimit)
                    throw new InvalidDataException("Metadane zapisu są za duże.");
                output.Write(Magic);
                output.Write(Format);
                output.Write(header.Length);
                output.Write(header);
                write(output);
                output.Flush();
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, target, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    private static BinaryReader Open(string path) =>
        new(new FileStream(path, FileMode.Open, System.IO.FileAccess.Read, FileShare.Read | FileShare.Delete), Encoding.UTF8);

    private static MatchSaveInfo ReadInfo(BinaryReader input, Guid id)
    {
        if (input.BaseStream.Length < 12 || input.ReadInt32() != Magic)
            throw new InvalidDataException("Nieprawidłowy plik zapisu.");
        if (input.ReadInt32() != Format)
            throw new InvalidDataException("Nieobsługiwana wersja pliku zapisu.");
        var length = input.ReadInt32();
        if (length is <= 0 or > HeaderLimit || input.BaseStream.Length <= 12 + length)
            throw new InvalidDataException("Zapis jest niekompletny.");
        var info = JsonSerializer.Deserialize<MatchSaveInfo>(input.ReadBytes(length), Json) ??
            throw new InvalidDataException("Brak metadanych zapisu.");
        Validate(info, id);
        return info;
    }

    private static void Validate(MatchSaveInfo info, Guid id)
    {
        if (id == Guid.Empty || id != info.Id || info.MatchId == Guid.Empty || !ValidName(info.Name) ||
            !ValidName(info.MatchName) || info.Duration < TimeSpan.Zero || info.Round < 1 || !Enum.IsDefined(info.Kind) ||
            info.Players is not { Length: >= 2 and <= 6 } || info.Players.Any(player =>
                player is null || string.IsNullOrWhiteSpace(player.Character) || string.IsNullOrWhiteSpace(player.Name)) ||
            info.Colours is null || info.Colours.Length != info.Players.Length ||
            info.Colours.Any(colour => colour is < 0 or >= 6) || info.Colours.Distinct().Count() != info.Colours.Length ||
            info.Viewer < -1 || info.Viewer >= info.Players.Length || info.AddOns is null ||
            info.Characters is null || info.Characters.Length != info.Players.Length ||
            info.Publication is not { Length: 64 } || info.Digest is not { Length: 64 })
            throw new InvalidDataException("Metadane zapisu są nieprawidłowe.");
        if (info.StateVersion != MatchSnapshot.Format)
            throw new InvalidDataException("Nieobsługiwana wersja stanu rozgrywki.");
    }

    public static bool ValidName(string? name) => !string.IsNullOrWhiteSpace(name) && name.Length <= 120 &&
        name.All(character => !char.IsControl(character));

    public static bool IsStorageError(Exception error) =>
        error is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidOperationException;

    private string PathFor(Guid id) => Path.Combine(directory, id.ToString("N") + ".mmsave");
    private static string Digest(byte[] payload) => Convert.ToHexString(SHA256.HashData(payload));
}
