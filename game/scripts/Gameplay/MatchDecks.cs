#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

public sealed record DeckStatus(string Id, int Remaining, int Discarded);
public sealed record CardView(string Id, string Name, string Description)
{
    internal long? Instance { get; init; }
}
public sealed record HandCardView(string Id, string Name, string Description, bool CanPlay);

internal sealed class DrawnCard(MatchDeck? deck, CardSetup card)
{
    private static long _nextInstance;
    public long Instance { get; } = System.Threading.Interlocked.Increment(ref _nextInstance);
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
    private readonly Random _random;
    private readonly bool _recycleDiscarded;

    public MatchDeck(DeckSetup setup, CardSetup[] cards, Random random)
    {
        Id = setup.Id;
        BackImage = setup.BackImage;
        Category = setup.Category;
        IsPrivate = setup.IsPrivate;
        _returnDiscarded = setup.ReturnDiscarded;
        _recycleDiscarded = setup.RecycleDiscarded;
        _random = random;
        if (setup.Shuffle)
            random.Shuffle(cards);
        _available = new Queue<CardSetup>(cards);
        _cardIds = new HashSet<string>(setup.Cards, StringComparer.Ordinal);
    }

    public string Id { get; }
    public bool IsPrivate { get; }
    public string? BackImage { get; }
    public string? Category { get; }
    public IReadOnlyList<MatchCardFace> DiscardFaces => _discarded.Select(card => IsPrivate
        ? MatchCardFace.Back(card.BackImage ?? BackImage, Category) : MatchCardFace.Front(card)).ToArray();
    public bool IsEquipmentStock => _returnDiscarded;
    public DeckStatus Status => new(Id, _available.Count, _discarded.Count);
    public static MatchDeck? SourceOf(IEnumerable<MatchDeck> decks, CardSetup card) =>
        decks.FirstOrDefault(deck => deck.Contains(card.Id));

    public bool Contains(string cardId) => _cardIds.Contains(cardId);

    public void DrawInto(List<DrawnCard> destination, int count, bool revealed = true)
    {
        while (count > 0)
        {
            if (_available.Count == 0 && _recycleDiscarded && _discarded.Count > 0)
            {
                var cards = _discarded.ToArray();
                _discarded.Clear();
                _random.Shuffle(cards);
                foreach (var recycled in cards)
                    _available.Enqueue(recycled);
            }
            if (!_available.TryDequeue(out var card))
                break;
            destination.Add(new DrawnCard(this, card) { Revealed = revealed });
            count--;
        }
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
