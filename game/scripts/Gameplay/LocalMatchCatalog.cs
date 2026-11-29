#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Nodes;

namespace MagicznyMiecz.Gameplay;

public sealed record MatchCatalogDiagnostic(string Record, string Assignment, string Message, bool Blocking)
{
    public override string ToString() => $"{Record} · {Assignment} · {Message}";
}

public sealed class LocalMatchCatalog
{
    private sealed record DefinitionUuids(Dictionary<string, Guid> Mechanics, Dictionary<string, Guid> Conditions,
        Dictionary<string, Guid> OpponentGroups);

    private sealed record Package(
        [property: JsonRequired] int FormatVersion,
        [property: JsonRequired] int CatalogVersion,
        [property: JsonRequired] int Revision,
        [property: JsonRequired] MatchSetup Setup,
        [property: JsonRequired] IReadOnlyList<MatchCatalogDiagnostic> Diagnostics,
        DefinitionUuids? DefinitionUuids = null);

    private readonly MatchSetup _setup;
    private readonly string _publication;
    private readonly Dictionary<string, LocalPlayer> _characters;

    private LocalMatchCatalog(Package package, string publication)
    {
        if (package.FormatVersion != 2 || package.CatalogVersion < 1 || package.Revision < 0 ||
            package.Setup is not { Players.Count: 0, CharacterPool: not null, Spaces: not null, Cards: not null, Decks: not null } ||
            package.Diagnostics is null || package.Diagnostics.Any(diagnostic => diagnostic is null))
            throw new JsonException("Nieprawidłowa paczka danych partii.");

        _publication = publication;
        CatalogVersion = package.CatalogVersion;
        Revision = package.Revision;
        Diagnostics = Array.AsReadOnly(package.Diagnostics.ToArray());
        _setup = package.Setup;
        ValidateIdentities(package.DefinitionUuids);
        var pool = _setup.CharacterPool!;
        if (pool.Any(character => character is null || string.IsNullOrWhiteSpace(character.CharacterCard)) ||
            pool.Select(character => character.CharacterCard).Distinct(StringComparer.Ordinal).Count() != pool.Count)
            throw new JsonException("Pula postaci ma brakujące lub powtórzone identyfikatory.");

        var cardIds = _setup.Cards!.Select(card => card?.Id).ToHashSet(StringComparer.Ordinal);
        var spaces = _setup.Spaces.Select(space => space?.Id).ToHashSet(StringComparer.Ordinal);
        if (pool.FirstOrDefault(character => !cardIds.Contains(character.CharacterCard) ||
                !spaces.Contains(character.StartSpace) || character.Alignment is not ("good" or "neutral" or "evil"))
            is { } invalid)
            throw new JsonException($"Niespójne dane postaci {invalid.CharacterCard} · MGR {invalid.StartSpace}.");
        try
        {
            if (Diagnostics.Any(diagnostic => diagnostic.Blocking))
                _ = new OpponentGroups(_setup.OpponentGroups, _setup.Cards);
            else
                MatchInitialization.ValidateCatalog(_setup);
        }
        catch (ArgumentException error)
        {
            throw new JsonException($"Niespójna paczka katalogu {CatalogVersion}/{Revision}. {error.Message}", error);
        }

        _characters = pool.ToDictionary(character => character.CharacterCard!, StringComparer.Ordinal);
        CharacterIds = Array.AsReadOnly(_characters.Keys.ToArray());
    }

    private void ValidateIdentities(DefinitionUuids? metadata)
    {
        var claimed = new Dictionary<Guid, string>();

        void Claim(Guid? uuid, string kind, string id)
        {
            if (uuid is not { } value)
                return;
            var key = kind + "/" + id;
            if (value == Guid.Empty || claimed.TryGetValue(value, out var existing) && existing != key)
                throw new JsonException($"Nieprawidłowy lub powtórzony UUID definicji {id}.");
            claimed[value] = key;
        }

        foreach (var card in _setup.Cards!.OfType<CardSetup>())
        {
            Claim(card.Uuid, "card", card.Id);
            Claim(card.BackUuid, "cardBack", card.BackImage ?? card.Id);
            Claim(card.PawnUuid, "pawn", card.PawnImage ?? card.Id);
            Claim(card.PawnBackUuid, "pawnBack", card.PawnBackImage ?? card.Id);
        }
        foreach (var board in (_setup.Boards ?? []).OfType<BoardSetup>())
            Claim(board.Uuid, "board", board.Id);
        foreach (var field in _setup.Spaces.OfType<BoardSpace>())
            Claim(field.Uuid, "field", field.Id);
        if (metadata is { Mechanics: not null, Conditions: not null, OpponentGroups: not null })
        {
            foreach (var (id, uuid) in metadata.Mechanics)
                Claim(uuid, "mechanic", id);
            foreach (var (id, uuid) in metadata.Conditions)
                Claim(uuid, "condition", id);
            foreach (var (id, uuid) in metadata.OpponentGroups)
                Claim(uuid, "group", id);
        }
        else if (metadata is not null)
            throw new JsonException("Niekompletne UUID definicji katalogu.");
    }

    internal string Publication => _publication;
    public int CatalogVersion { get; }
    public int Revision { get; }
    public IReadOnlyList<MatchCatalogDiagnostic> Diagnostics { get; }
    public IReadOnlyList<string> CharacterIds { get; }

    public static LocalMatchCatalog Read(string json)
    {
        if (JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { MaxDepth = MatchSetupJson.MaxCatalogDepth })
            is not JsonObject package)
            throw new JsonException("Nieprawidłowa paczka danych partii.");
        var publication = PublicationDigest(package);
        package.Remove("choiceCaptions");
        return new(package.Deserialize<Package>(MatchSetupJson.Options)!, publication);
    }

    internal NewGameDraft CreateDraft()
    {
        RequirePlayable();
        return new NewGameDraft(_setup);
    }

    public LocalMatch CreateMatch(IReadOnlyList<string> characterIds) =>
        CreateMatch(characterIds, MatchRandom.Create());

    internal LocalMatch CreateMatch(IReadOnlyList<string> characterIds, Random random, Func<int, int> roll) =>
        CreateMatch(characterIds, new MatchRandom(random, roll));

    internal LocalMatch CreateMatch(IReadOnlyList<string> characterIds, MatchRandom random)
    {
        RequirePlayable();
        ArgumentNullException.ThrowIfNull(characterIds);
        if (characterIds.Count is < LocalMatch.MinimumPlayers or > LocalMatch.MaximumPlayers)
            throw new ArgumentException("Partia wymaga od dwóch do sześciu graczy.", nameof(characterIds));
        if (characterIds.Distinct(StringComparer.Ordinal).Count() != characterIds.Count)
            throw new ArgumentException("Każdy gracz musi wybrać inną postać.", nameof(characterIds));

        var players = characterIds.Select(id => id is not null && _characters.TryGetValue(id, out var player)
            ? player : throw new ArgumentException($"Niedostępna postać: {id}.", nameof(characterIds))).ToArray();
        return CreateMatch(_setup with { Players = players }, random);
    }

    internal LocalMatch CreateMatch(NewGameDraft draft) => CreateMatch(draft, deferStarting: false);

    internal LocalMatch CreateMatch(NewGameDraft draft, bool deferStarting)
    {
        if (!ReferenceEquals(draft.Setup, _setup))
            throw new ArgumentException("Skład pochodzi z innej paczki katalogu.", nameof(draft));

        return CreateMatch(draft.CreateSetup(), MatchRandom.Create(), deferStarting);
    }

    private LocalMatch CreateMatch(MatchSetup setup, MatchRandom random, bool deferStarting = false)
    {
        setup = setup with { FirstPlayer = deferStarting ? 0 : random.Next(setup.Players.Count) };
        try
        {
            return new LocalMatch(setup, random, publication: _publication, deferStarting: deferStarting);
        }
        catch (ArgumentException error)
        {
            throw new ArgumentException($"Niespójna paczka katalogu {CatalogVersion}/{Revision}. {error.Message}", error);
        }
    }

    internal LocalMatch Restore(MatchSnapshot snapshot)
    {
        RequirePlayable();
        if (snapshot.Publication != _publication)
            throw new JsonException("Zapis pochodzi z innej publikacji katalogu.");
        try
        {
            var players = snapshot.Players.Select(player => _characters[player.Character] with { Name = player.Name }).ToArray();
            if (players.Select(player => player.CharacterCard).Distinct(StringComparer.Ordinal).Count() != players.Length)
                throw new ArgumentException("Each player must have a different character.");
            var setup = _setup with { Players = players, FirstPlayer = snapshot.FirstPlayer };
            var match = new LocalMatch(setup, new MatchRandom(snapshot.RandomState), restoring: true, publication: _publication);
            match.Restore(snapshot);
            return match;
        }
        catch (Exception error) when (error is ArgumentException or KeyNotFoundException or IndexOutOfRangeException
            or InvalidOperationException or NullReferenceException or JsonException or FormatException or OverflowException)
        {
            throw new JsonException("Zapis rozgrywki ma nieprawidłowy lub niekompletny stan.", error);
        }
    }

    private static string PublicationDigest(JsonObject package)
    {
        var content = new JsonObject
        {
            ["formatVersion"] = package["formatVersion"]?.DeepClone(),
            ["setup"] = Sorted(package["setup"]),
            ["choiceCaptions"] = Sorted(package["choiceCaptions"]),
            ["definitionUuids"] = Sorted(package["definitionUuids"])
        };
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content.ToJsonString(MatchSetupJson.Options))));

        static JsonNode? Sorted(JsonNode? node) => node switch
        {
            JsonObject values => new JsonObject(values.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => KeyValuePair.Create(pair.Key, Sorted(pair.Value)))),
            JsonArray values => new JsonArray(values.Select(Sorted).ToArray()),
            _ => node?.DeepClone()
        };
    }

    private void RequirePlayable()
    {
        var blocking = Diagnostics.Where(diagnostic => diagnostic.Blocking).ToArray();
        if (blocking.Length > 0)
            throw new ArgumentException(string.Join(Environment.NewLine, blocking.AsEnumerable()));
        if (_characters.Count < LocalMatch.MinimumPlayers || _setup.Spaces.Count == 0)
            throw new ArgumentException("Paczka wymaga co najmniej dwóch dostępnych postaci i planszy.");
    }
}
