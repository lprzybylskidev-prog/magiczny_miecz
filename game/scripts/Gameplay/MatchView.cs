#nullable enable

using System;
using System.Collections.Generic;

namespace MagicznyMiecz.Gameplay;

internal enum MatchIntent
{
    Roll, Move, Explore, Encounter, End, Meet, Steal, Play, Discard, Trade, Recover,
    Counter, Resist, PassReaction, Choose, Skip
}

internal sealed record MatchAction(MatchIntent Kind, Action Execute, DecisionTarget? Target = null,
    string? Option = null, string? Stat = null, int? Amount = null);

internal sealed record MatchCardFace(string? Id, string Name, string Description, string? Image, string? Category, long? Instance = null, Guid? Uuid = null, Guid? PawnUuid = null)
{
    public static MatchCardFace Front(CardSetup card) =>
        new(card.Id, card.Name, card.Description, card.Image, card.Subtype ?? card.Category,
            Uuid: card.Uuid, PawnUuid: card.PawnUuid);

    public static MatchCardFace Face(DrawnCard drawn, bool reveal = false) => drawn.Revealed || reveal
        ? Front(drawn.Card) with { Instance = drawn.Instance }
        : Back(drawn.Card.BackImage ?? drawn.Deck?.BackImage, drawn.Deck?.Category);

    public static MatchCardFace Back(string? image, string? category) =>
        new(null, "", "", image, category);
}

internal sealed record MatchPlayerView(PlayerState State, MatchCardFace? Character,
    IReadOnlyList<MatchCardFace> Inventory, IReadOnlyList<MatchCardFace> Hand);
internal sealed record MatchDeckView(DeckStatus Status, string Name, string? BackImage, bool HasDiscard,
    IReadOnlyList<MatchCardFace> Discard);
internal sealed record MatchFieldView(string Id, string Name, string Description, string? Area, string? AreaName,
    string Board, BoardPoint? Pawn, IReadOnlyList<BoardPoint> Polygon, float PreviewRotation, Guid? Uuid);
internal sealed record MatchPerspective(int Viewer, int Active, int Controller, int Round, TurnPhase Phase,
    IReadOnlyList<MatchPlayerView> Players, IReadOnlyList<MatchDeckView> Decks,
    IReadOnlyDictionary<string, IReadOnlyList<MatchCardFace>> Stacks, MatchDecision? Decision,
    IReadOnlyList<MatchAction> Actions, MatchCardFace? Encounter, ChallengeResult? Challenge, int? Roll, int? Winner,
    IReadOnlyList<PlanOffer> PlanOffers, IReadOnlyList<(long Id, PlanOffer Offer)> Plans);
