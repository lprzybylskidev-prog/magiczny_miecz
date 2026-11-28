#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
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
    private sealed record Package(
        [property: JsonRequired] int FormatVersion,
        [property: JsonRequired] int CatalogVersion,
        [property: JsonRequired] int Revision,
        [property: JsonRequired] MatchSetup Setup,
        [property: JsonRequired] IReadOnlyList<MatchCatalogDiagnostic> Diagnostics);

    private readonly MatchSetup _setup;
    private readonly Dictionary<string, LocalPlayer> _characters;

    private LocalMatchCatalog(Package package)
    {
        if (package.FormatVersion != 2 || package.CatalogVersion < 1 || package.Revision < 0 ||
            package.Setup is not { Players.Count: 0, CharacterPool: not null, Spaces: not null, Cards: not null, Decks: not null } ||
            package.Diagnostics is null || package.Diagnostics.Any(diagnostic => diagnostic is null))
            throw new JsonException("Nieprawidłowa paczka danych partii.");

        CatalogVersion = package.CatalogVersion;
        Revision = package.Revision;
        Diagnostics = Array.AsReadOnly(package.Diagnostics.ToArray());
        _setup = package.Setup;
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

    public int CatalogVersion { get; }
    public int Revision { get; }
    public IReadOnlyList<MatchCatalogDiagnostic> Diagnostics { get; }
    public IReadOnlyList<string> CharacterIds { get; }

    public static LocalMatchCatalog Read(string json)
    {
        if (JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { MaxDepth = MatchSetupJson.MaxCatalogDepth })
            is not JsonObject package)
            throw new JsonException("Nieprawidłowa paczka danych partii.");
        package.Remove("choiceCaptions");
        return new(package.Deserialize<Package>(MatchSetupJson.Options)!);
    }

    internal NewGameDraft CreateDraft()
    {
        RequirePlayable();
        return new NewGameDraft(_setup);
    }

    public LocalMatch CreateMatch(IReadOnlyList<string> characterIds) =>
        CreateMatch(characterIds, Random.Shared, sides => Random.Shared.Next(1, sides + 1));

    internal LocalMatch CreateMatch(IReadOnlyList<string> characterIds, Random random, Func<int, int> roll)
    {
        RequirePlayable();
        ArgumentNullException.ThrowIfNull(characterIds);
        if (characterIds.Count is < LocalMatch.MinimumPlayers or > LocalMatch.MaximumPlayers)
            throw new ArgumentException("Partia wymaga od dwóch do sześciu graczy.", nameof(characterIds));
        if (characterIds.Distinct(StringComparer.Ordinal).Count() != characterIds.Count)
            throw new ArgumentException("Każdy gracz musi wybrać inną postać.", nameof(characterIds));

        var players = characterIds.Select(id => id is not null && _characters.TryGetValue(id, out var player)
            ? player : throw new ArgumentException($"Niedostępna postać: {id}.", nameof(characterIds))).ToArray();
        return CreateMatch(_setup with { Players = players }, random, roll);
    }

    internal LocalMatch CreateMatch(NewGameDraft draft)
    {
        if (!ReferenceEquals(draft.Setup, _setup))
            throw new ArgumentException("Skład pochodzi z innej paczki katalogu.", nameof(draft));

        return CreateMatch(draft.CreateSetup(), Random.Shared, sides => Random.Shared.Next(1, sides + 1));
    }

    private LocalMatch CreateMatch(MatchSetup setup, Random random, Func<int, int> roll)
    {
        setup = setup with { FirstPlayer = random.Next(setup.Players.Count) };
        try
        {
            return new LocalMatch(setup, () => roll(6), random, roll);
        }
        catch (ArgumentException error)
        {
            throw new ArgumentException($"Niespójna paczka katalogu {CatalogVersion}/{Revision}. {error.Message}", error);
        }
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
