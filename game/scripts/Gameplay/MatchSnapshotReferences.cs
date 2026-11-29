#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MagicznyMiecz.Gameplay;

internal sealed record DrawnCardState(long Id, string Definition, string? Deck, int Stock, bool Recruited, bool Revealed);

internal sealed class MatchSnapshotReferences(IReadOnlyDictionary<string, CardSetup> cards,
    IReadOnlyDictionary<string, MatchDeck> decks)
{
    private readonly Dictionary<long, DrawnCard> _drawn = [];
    private readonly Dictionary<long, CardView> _inventory = [];
    public long LastInstance => Math.Max(_drawn.Keys.DefaultIfEmpty().Max(), _inventory.Keys.DefaultIfEmpty().Max());

    public void Clear()
    {
        _drawn.Clear();
        _inventory.Clear();
    }

    public DrawnCardState[] Capture() => _drawn.Values.OrderBy(card => card.Instance).Select(card =>
        new DrawnCardState(card.Instance, card.Card.Id, card.Deck?.Id, card.Stock, card.Recruited, card.Revealed)).ToArray();

    public void Restore(IReadOnlyList<DrawnCardState> states)
    {
        foreach (var state in states)
        {
            var definition = cards[state.Definition];
            var deck = state.Deck is { } id ? decks[id] : null;
            if (state.Id <= 0 || state.Stock < 0 || state.Stock > definition.Stock || deck?.Contains(definition.Id) == false)
                throw new JsonException("Nieprawidłowa instancja dobranej karty.");
            _drawn.Add(state.Id, new DrawnCard(state.Id, deck, definition)
                { Stock = state.Stock, Recruited = state.Recruited, Revealed = state.Revealed });
        }
    }

    public sealed class DrawnCardConverter(MatchSnapshotReferences references) : JsonConverter<DrawnCard>
    {
        public override DrawnCard Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            references._drawn[reader.GetInt64()];

        public override void Write(Utf8JsonWriter writer, DrawnCard card, JsonSerializerOptions options)
        {
            references._drawn.TryAdd(card.Instance, card);
            writer.WriteNumberValue(card.Instance);
        }
    }

    public sealed class DeckConverter(MatchSnapshotReferences references) : JsonConverter<MatchDeck>
    {
        public override MatchDeck Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            references.GetDeck(reader.GetString()!);

        public override void Write(Utf8JsonWriter writer, MatchDeck deck, JsonSerializerOptions options) =>
            writer.WriteStringValue(deck.Id);
    }

    private MatchDeck GetDeck(string id) => decks[id];

    private CardView InventoryCard(string definition, long? instance, string? sourceDeck)
    {
        if (sourceDeck is { } deck && !decks[deck].Contains(definition))
            throw new JsonException("Nieprawidłowe źródło instancji wyposażenia.");
        var view = MatchPlayers.ToCardView(cards[definition]) with { Instance = instance, SourceDeck = sourceDeck };
        if (instance is not { } id)
            return view;
        if (id <= 0 || _drawn.TryGetValue(id, out var drawn) && drawn.Card.Id != definition)
            throw new JsonException("Nieprawidłowa instancja wyposażenia.");
        if (_inventory.TryGetValue(id, out var existing))
            return existing == view ? existing : throw new JsonException("Sprzeczne definicje instancji wyposażenia.");
        _inventory.Add(id, view);
        return view;
    }

    public sealed class CardViewConverter(MatchSnapshotReferences references) : JsonConverter<CardView>
    {
        private sealed record CardReference(string Definition, long? Instance, string? SourceDeck);

        public override CardView Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            var card = JsonSerializer.Deserialize<CardReference>(ref reader, options)!;
            return references.InventoryCard(card.Definition, card.Instance, card.SourceDeck);
        }

        public override void Write(Utf8JsonWriter writer, CardView card, JsonSerializerOptions options) =>
            JsonSerializer.Serialize(writer, new CardReference(card.Id, card.Instance, card.SourceDeck), options);
    }

    public sealed class CardFaceConverter(MatchSnapshotReferences references) : JsonConverter<MatchCardFace>
    {
        private sealed record FaceReference(string? Definition, long? Instance, string? Image = null, string? Category = null);

        public override MatchCardFace Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            var card = JsonSerializer.Deserialize<FaceReference>(ref reader, options)!;
            return card.Definition is { } definition ? references.CardFront(definition, card.Instance) :
                MatchCardFace.Back(card.Image, card.Category);
        }

        public override void Write(Utf8JsonWriter writer, MatchCardFace card, JsonSerializerOptions options) =>
            JsonSerializer.Serialize(writer, card.Id is { } definition ? new FaceReference(definition, card.Instance) :
                new FaceReference(null, null, card.Image, card.Category), options);
    }

    private MatchCardFace CardFront(string id, long? instance) => MatchCardFace.Front(cards[id]) with { Instance = instance };
}
