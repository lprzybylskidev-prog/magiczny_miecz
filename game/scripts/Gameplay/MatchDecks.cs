#nullable enable

using System;
using System.Collections.Generic;

namespace MagicznyMiecz.Gameplay;

public sealed record DeckStatus(string Id, int Remaining, int Discarded);
public sealed record CardView(string Id, string Name, string Description);
public sealed record HandCardView(string Name, string Description, bool CanPlay);

internal sealed class DrawnCard(MatchDeck? deck, CardSetup card)
{
    public MatchDeck? Deck { get; } = deck;
    public CardSetup Card { get; } = card;
    public int HealthStock { get; set; } = card.HealthStock;
    public bool Recruited { get; set; }
}

internal sealed class MatchDeck
{
    private readonly Queue<CardSetup> _available;
    private readonly List<CardSetup> _discarded = new();
    private readonly HashSet<string> _cardIds;

    public MatchDeck(DeckSetup setup, CardSetup[] cards, Random random)
    {
        Id = setup.Id;
        IsPrivate = setup.IsPrivate;
        if (setup.Shuffle)
            random.Shuffle(cards);
        _available = new Queue<CardSetup>(cards);
        _cardIds = new HashSet<string>(setup.Cards, StringComparer.Ordinal);
    }

    public string Id { get; }
    public bool IsPrivate { get; }
    public DeckStatus Status => new(Id, _available.Count, _discarded.Count);
    public bool Contains(string cardId) => _cardIds.Contains(cardId);

    public void DrawInto(List<DrawnCard> destination, int count)
    {
        while (count > 0 && _available.TryDequeue(out var card))
        {
            destination.Add(new DrawnCard(this, card));
            count--;
        }
    }

    public void Discard(CardSetup card) => _discarded.Add(card);

    public void ReturnToTop(CardSetup card)
    {
        var remaining = _available.ToArray();
        _available.Clear();
        _available.Enqueue(card);
        foreach (var next in remaining)
            _available.Enqueue(next);
    }
}
