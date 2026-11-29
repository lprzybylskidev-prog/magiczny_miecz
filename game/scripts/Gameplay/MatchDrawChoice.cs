#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal enum CardSelectionOperation { Deck, OpponentHand, FirstPlayer, Character }
internal sealed record CardDrawRequest(string Deck, int Player, string? Source, int Count,
    int? OtherPlayer = null, CardSelectionOperation Operation = CardSelectionOperation.Deck);
internal sealed record CardDrawOption(int Id, MatchCardFace Face, bool Recycled);

internal sealed class MatchDrawChoice(IReadOnlyDictionary<string, MatchDeck> decks)
{
    private int[]? _supplied;
    private bool _answered;
    public bool Intercept { get; set; }
    public CardDrawRequest? Pending { get; private set; }
    public IReadOnlyList<CardDrawOption> DeckOptions => Pending is { Operation: CardSelectionOperation.Deck } request
        ? decks[request.Deck].DrawOptions(request.Count) : [];

    public void Restore(CardDrawRequest? pending, int players)
    {
        if (pending is not null && (pending.Count < 1 || pending.Player < 0 || pending.Player >= players || !Valid(pending)))
            throw new ArgumentException("The saved card selection is invalid.");
        Pending = pending;

        bool Valid(CardDrawRequest request) => request.Operation switch
        {
            CardSelectionOperation.Deck => request.OtherPlayer is null && decks.TryGetValue(request.Deck, out var deck) &&
                request.Count == deck.DrawCount(request.Count),
            CardSelectionOperation.OpponentHand => request.OtherPlayer is int other && other >= 0 && other < players &&
                request.Player != other,
            CardSelectionOperation.FirstPlayer => request.OtherPlayer is null && request.Count == 1,
            _ => false
        };
    }

    public bool TryDraw(MatchDeck deck, int count, int player, string? source, EffectSequence effects, EffectFrame frame,
        out int[]? selected)
    {
        return TrySelect(DescribeDeckDraw(deck, count, player, source), effects, frame, out selected);
    }

    public static CardDrawRequest DescribeDeckDraw(MatchDeck deck, int count, int player, string? source) =>
        new(deck.Id, player, source, deck.DrawCount(count));

    public bool TrySelect(CardDrawRequest request, EffectSequence effects, EffectFrame frame, out int[]? selected)
    {
        selected = null;
        if (request.Count == 0)
            return true;
        if (Pending is { } pending && pending != request)
            throw new InvalidOperationException("The pending draw belongs to another operation.");
        if (_answered)
        {
            selected = _supplied;
            _answered = false;
            _supplied = null;
            Pending = null;
            return true;
        }
        if (!Intercept)
            return true;

        Pending = request;
        effects.Push(frame.Effect, frame.Target);
        return false;
    }

    public void Supply(IReadOnlyList<int>? selected, IReadOnlyList<CardDrawOption> options)
    {
        var request = Pending ?? throw new InvalidOperationException("There is no pending card selection.");
        if (selected is not null)
        {
            var available = options.Count(option => !option.Recycled);
            if (selected.Count != request.Count || selected.Distinct().Count() != selected.Count ||
                selected.Any(index => index < 0 || index >= options.Count) ||
                selected.Where((index, order) => options[index].Recycled != (order >= available)).Any())
                throw new ArgumentException("The selected cards are unavailable.", nameof(selected));
        }
        _supplied = selected?.ToArray();
        _answered = true;
    }
}
