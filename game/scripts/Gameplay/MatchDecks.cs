#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

public sealed record DeckStatus(string Id, int Remaining, int Discarded);
public sealed record CardView(string Id, string Name, string Description)
{
    internal long? Instance { get; init; }
    internal string? SourceDeck { get; init; }
}
public sealed record HandCardView(string Id, string Name, string Description, bool CanPlay);

internal sealed class DrawnCard(long instance, MatchDeck? deck, CardSetup card)
{
    public long Instance { get; } = instance;
    public MatchDeck? Deck { get; } = deck;
    public CardSetup Card { get; } = card;
    public int Stock { get; set; } = card.Stock;
    public bool Recruited { get; set; }
    public bool Revealed { get; set; } = true;
}

internal sealed class MatchDeck
{
    private readonly Queue<CardSetup> _available;
    private readonly List<CardSetup> _discarded = new();
    private readonly HashSet<string> _cardIds;
    private readonly bool _returnDiscarded;
    private readonly MatchRandom _random;
    private readonly MatchCardInstances _instances;
    private readonly bool _recycleDiscarded;

    public MatchDeck(DeckSetup setup, CardSetup[] cards, MatchRandom random, MatchCardInstances instances, bool restoring)
    {
        Id = setup.Id;
        BackImage = setup.BackImage;
        Category = setup.Category;
        IsPrivate = setup.IsPrivate;
        _returnDiscarded = setup.ReturnDiscarded;
        _recycleDiscarded = setup.RecycleDiscarded;
        _random = random;
        _instances = instances;
        if (setup.Shuffle && !restoring)
            random.Shuffle(cards);
        _available = new Queue<CardSetup>(cards);
        _cardIds = new HashSet<string>(setup.Cards, StringComparer.Ordinal);
    }

    public string Id { get; }
    public bool IsPrivate { get; }
    public string? BackImage { get; }
    public string? Category { get; }
    public IReadOnlyList<MatchCardFace> DiscardFaces(bool reveal) => _discarded.Select(card => IsPrivate && !reveal
        ? MatchCardFace.Back(card.BackImage ?? BackImage, Category) : MatchCardFace.Front(card)).ToArray();
    public bool IsEquipmentStock => _returnDiscarded;
    public DeckStatus Status => new(Id, _available.Count, _discarded.Count);
    public static MatchDeck? SourceOf(IEnumerable<MatchDeck> decks, CardSetup card) =>
        decks.FirstOrDefault(deck => deck.Contains(card.Id));

    public DeckState Capture() => new(Id, _available.Select(card => card.Id).ToArray(),
        _discarded.Select(card => card.Id).ToArray());

    public void Restore(DeckState state, IReadOnlyDictionary<string, CardSetup> cards)
    {
        if (state.Available.Concat(state.Discarded).Any(card => !Contains(card)))
            throw new ArgumentException("The saved deck contains an unavailable card.");
        _available.Clear();
        _discarded.Clear();
        foreach (var card in state.Available)
            _available.Enqueue(cards[card]);
        _discarded.AddRange(state.Discarded.Select(id => cards[id]));
    }

    public bool Contains(string cardId) => _cardIds.Contains(cardId);

    public int DrawCount(int count) => Math.Clamp(count, 0, _available.Count + (_recycleDiscarded ? _discarded.Count : 0));

    public IReadOnlyList<CardDrawOption> DrawOptions(int count) => _available
        .Concat(_recycleDiscarded && count > _available.Count ? _discarded : Enumerable.Empty<CardSetup>())
        .Select((card, index) => new CardDrawOption(index, MatchCardFace.Front(card), index >= _available.Count))
        .ToArray();

    public void DrawInto(List<DrawnCard> destination, int count, bool revealed = true, int[]? selected = null)
    {
        var currentCount = _available.Count;
        var recycledOrder = selected?.Skip(currentCount).Select(index => _discarded[index - currentCount]).ToArray();
        if (selected is not null)
            Prioritize(_available.ToArray(), selected.Take(currentCount).ToArray());

        while (count > 0)
        {
            if (_available.Count == 0 && _recycleDiscarded && _discarded.Count > 0)
            {
                var cards = _discarded.ToArray();
                _discarded.Clear();
                _random.Shuffle(cards);
                if (recycledOrder is { Length: > 0 })
                {
                    var remaining = cards.ToList();
                    foreach (var card in recycledOrder)
                    {
                        remaining.Remove(card);
                        _available.Enqueue(card);
                    }
                    foreach (var card in remaining)
                        _available.Enqueue(card);
                }
                else
                    foreach (var recycled in cards)
                        _available.Enqueue(recycled);
            }
            if (!_available.TryDequeue(out var nextCard))
                break;
            var drawn = _instances.Draw(this, nextCard);
            drawn.Revealed = revealed;
            destination.Add(drawn);
            count--;
        }
    }

    private void Prioritize(CardSetup[] deck, int[] selected)
    {
        _available.Clear();
        var taken = selected.ToHashSet();
        foreach (var index in selected)
            _available.Enqueue(deck[index]);
        for (var index = 0; index < deck.Length; index++)
            if (!taken.Contains(index))
                _available.Enqueue(deck[index]);
    }

    public bool HasAvailable(string id) => _available.Any(card => card.Id == id);
    public int AvailableCount(string id) => _available.Count(card => card.Id == id);

    public bool Take(string id)
    {
        var taken = false;
        for (var index = _available.Count; index > 0; index--)
        {
            var card = _available.Dequeue();
            if (!taken && card.Id == id)
                taken = true;
            else
                _available.Enqueue(card);
        }
        return taken;
    }

    public void Discard(CardSetup card)
    {
        if (_returnDiscarded)
            _available.Enqueue(card);
        else
            _discarded.Add(card);
    }

    public void ReturnToTop(CardSetup card)
    {
        var remaining = _available.ToArray();
        _available.Clear();
        _available.Enqueue(card);
        foreach (var next in remaining)
            _available.Enqueue(next);
    }
}
