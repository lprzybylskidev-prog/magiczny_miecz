#nullable enable

using MagicznyMiecz.Gameplay;

namespace MagicznyMiecz;

internal enum SelectedKind { Field, Player, Inventory, Hand, StackCard, Deck, Discard }

internal sealed record MatchSelection(SelectedKind Kind, string? Id = null, int Index = -1, int Player = -1, string? Card = null, long? Instance = null)
{
    public static MatchSelection Field(string id) => new(SelectedKind.Field, id);
    public static MatchSelection Character(int player) => new(SelectedKind.Player, Player: player);
    public static MatchSelection OwnedCard(SelectedKind kind, MatchCardFace card, int slot, int player) =>
        new(kind, card.Id, slot, player, Instance: card.Instance);

    public bool SameCard(MatchSelection other) => Instance is { } instance
        ? Kind == other.Kind && Player == other.Player && instance == other.Instance
        : this == other;

    public bool Matches(DecisionTarget target) => Kind switch
    {
        SelectedKind.Field => Id == target.Field,
        SelectedKind.Player => Player == target.Player,
        SelectedKind.Inventory or SelectedKind.Hand or SelectedKind.StackCard =>
            target.Card is not null && target.Card == (Card ?? Id) &&
            (target.Field is null || target.Field == Id) && (target.Slot is null || target.Slot == Index) &&
            (target.Player is null || Player < 0 || target.Player == Player),
        _ => false
    };
}
