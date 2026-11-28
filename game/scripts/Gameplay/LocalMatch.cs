#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

public enum TurnPhase { Handoff, Roll, Move, Resolve, Encounter, End, Finished, SpellReaction }

public sealed record PlayerState(
    string Name, string SpaceId, int Progress, IReadOnlyDictionary<string, int> Stats, IReadOnlyList<CardView> Inventory,
    string? Alignment, string? StatusCardId = null)
{
    public string? Status { get; init; }
}
public enum ChallengeOutcome { Success, Failure, Tie }

public sealed record ChallengeResult(
    string Stat, int Roll, long Total, int? OpponentRoll, long Target, ChallengeOutcome Outcome)
{
    public bool Automatic { get; init; }
    public int? OpponentPlayer { get; init; }
    public IReadOnlyList<string>? OpponentCards { get; init; }
    public long Bonus { get; init; }
    public long OpponentBonus { get; init; }
}
public sealed record CardOption(int Index, string CardId);
public enum CardSide { Front, Reverse }
public sealed record AlignmentMarkerState(string CardId, string Alignment, CardSide Side);

public sealed class LocalMatch
{
    public const int MinimumPlayers = MatchSetup.MinimumPlayers;
    public const int MaximumPlayers = MatchSetup.MaximumPlayers;

    private readonly IReadOnlyDictionary<string, BoardSpace> _spaces;
    private readonly IReadOnlyDictionary<string, CardSetup> _cards;
    private readonly MatchPlayers _participants;
    private IReadOnlyList<PlayerState> _players => _participants.States;
    private readonly LocalPlayer[] _playerDefinitions;
    private readonly MatchSpells _spells;
    private readonly bool[] _started;
    private readonly long[] _skippedTurns;
    private int? _encounteredPlayer;
    private readonly IReadOnlyDictionary<string, MatchDeck> _decks;
    private readonly FieldEncounters _encounters;
    private readonly MatchRules _rules;
    private readonly bool _cardsBeforeFieldEffects;
    private readonly PlayerContestSetup? _playerContest;
    private readonly CardSetup? _alignmentMarker;
    private readonly MatchDice _dice;
    private readonly BoardNavigation _navigation;
    private readonly EffectSequence _effects = new();
    private ChooseEffect? Choice => _effects.Choice;
    private bool _endCurrentTurn;
    private bool _ignoreField;
    private bool _preventFieldHealthLoss;
    private readonly MatchCombat _combat;
    private readonly OpponentGroups _opponents;
    private readonly MatchInventory _inventory;
    private TurnPhase _spellReturnPhase;
    private Dictionary<string, IReadOnlyList<string>> _destinations = new(StringComparer.Ordinal);
    private readonly HashSet<string> _relocationTrail = new(StringComparer.Ordinal);
    private RelocateToEffect? _arrival;
    private BoardSpace? _arrivalOrigin;
    private Action? _afterFieldCards;
    private long _extraMoves;
    internal MatchEvents Events { get; } = new();
    private readonly MatchPlans _plans;
    private long _turnNumber;
    private bool _openingPlans;
    private readonly int _firstPlayer;
    private readonly IReadOnlyList<BoardSetup> _boardDefinitions;
    private readonly IReadOnlyList<DeckSetup> _deckDefinitions;
    internal int Round { get; private set; } = 1;
    internal int Controller => Phase == TurnPhase.SpellReaction ? _spells.ReactionPlayer :
        MustDiscard ? ActivePlayerIndex : Choice is not null ? ChoosingPlayer : ActivePlayerIndex;
    internal IReadOnlyList<BoardSetup> BoardDefinitions => _boardDefinitions;
    internal IEnumerable<MatchFieldView> Fields => _spaces.Values.Select(space => new MatchFieldView(
        space.Id, space.Name, space.Description, space.Area, space.AreaName, space.Board ?? "",
        space.Pawn, space.Polygon ?? Array.Empty<BoardPoint>(), space.PreviewRotation));

    public LocalMatch(MatchSetup setup, Func<int> rollDie, Random? deckRandom = null, Func<int, int>? rollCustomDie = null)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(rollDie);
        var random = deckRandom ?? Random.Shared;
        var prepared = MatchInitialization.Prepare(setup, random);
        _plans = new MatchPlans(Events);
        _rules = prepared.Rules;
        _spaces = prepared.Spaces;
        _navigation = new BoardNavigation(_spaces);
        _cards = prepared.Cards;
        _decks = prepared.Decks;
        _playerDefinitions = prepared.Players;
        _playerContest = prepared.PlayerContest;
        _alignmentMarker = prepared.AlignmentMarker;
        _cardsBeforeFieldEffects = setup.CardsBeforeFieldEffects;
        _dice = new MatchDice(rollDie, rollCustomDie ?? (sides => Random.Shared.Next(1, sides + 1)), _cards);
        _skippedTurns = new long[_playerDefinitions.Length];
        _participants = new MatchPlayers(_playerDefinitions, prepared.InitialStats, _cards, _rules, Events);
        _opponents = prepared.Opponents;
        _combat = new MatchCombat(_participants, _cards, _playerDefinitions, _dice, _playerContest, prepared.Opponents,
            _plans.UseEncounterAbility);
        _combat.Resolved += result => Events.Add(new(MatchEventKind.Challenge, ActivePlayerIndex,
            CurrentSpace.Id, Challenge: result, Cards: result.OpponentCards?.Where(_cards.ContainsKey)
                .Select(id => MatchCardFace.Front(_cards[id])).ToArray()));
        _inventory = new MatchInventory(_participants, _cards, _decks, _playerDefinitions);
        _encounters = new FieldEncounters(_spaces.Keys, _cards, _decks, _participants, prepared.Opponents, Events, () => ActivePlayerIndex);
        _spells = new MatchSpells(_participants, _playerDefinitions, _rules, _cards, _decks, _dice, random, Events);
        _dice.TableResolved += result => Events.Add(new(MatchEventKind.TrialResolved,
            Phase == TurnPhase.SpellReaction ? _spells.ReactionPlayer : ActivePlayerIndex, Value: result));
        prepared.InitializeCharacters(setup.SpellDeck, _spells);
        _started = new bool[_players.Count];
        ProgressGoal = setup.ProgressGoal;
        ActivePlayerIndex = _firstPlayer = setup.FirstPlayer;
        _boardDefinitions = prepared.Boards;
        _deckDefinitions = _rules.Decks.ToArray();
    }

    public IReadOnlyList<PlayerState> Players => _players;
    public int ProgressGoal { get; }
    public int ActivePlayerIndex { get; private set; }
    public PlayerState ActivePlayer => _players[ActivePlayerIndex];
    public BoardSpace CurrentSpace => _spaces[ActivePlayer.SpaceId];
    public TurnPhase Phase { get; private set; } = TurnPhase.Handoff;
    public int? LastRoll { get; private set; }
    public bool HasMoved { get; private set; }
    public IEnumerable<int> EncounterPlayers =>
        Phase == TurnPhase.Resolve && Choice is null && !MustDiscard && _playerContest is not null &&
        !_participants.Restricted(ActivePlayerIndex, "player_encounter")
            ? Enumerable.Range(0, _players.Count).Where(index => index != ActivePlayerIndex &&
                !_participants.Restricted(index, "player_encounter") && _players[index].SpaceId == ActivePlayer.SpaceId)
            : Enumerable.Empty<int>();
    public bool CanMeetOtherPlayer => EncounterPlayers.Any();
    public bool CanStealSpell => EncounterPlayers.Any(CanStealSpellFrom);
    public bool CanStealSpellFrom(int index) => EncounterPlayers.Contains(index) &&
        _playerDefinitions[ActivePlayerIndex].SpellTheftCount > 0 && _spells.Count(index) > 0 && _spells.HasSpace(ActivePlayerIndex);
    public int? ReactionPlayer => Phase == TurnPhase.SpellReaction ? _spells.ReactionPlayer : null;
    public bool HasAcceptedReaction => _spells.HasAcceptedReaction;
    public bool MayCounter => Phase == TurnPhase.SpellReaction && _spells.MayCounter;
    public bool MayResistSpell => Phase == TurnPhase.SpellReaction && _spells.MayResist;
    public int? SpellDefenseRoll => _spells.SpellDefenseRoll;
    public PlayerState? Winner => Phase == TurnPhase.Finished ? ActivePlayer : null;
    public ChallengeResult? LastChallenge => _combat.LastResult;
    public int? LastTableRoll => _dice.LastTableRoll;
    private int ChoosingPlayer => Choice?.Player ?? _effects.ChoiceTarget.Player ?? ActivePlayerIndex;
    public MatchDecision? Decision => Choice is { } choice ? new MatchDecision(choice.Kind,
        choice.Source ?? _effects.ChoiceTarget.Card?.Id ?? CurrentSpace.Id,
        ChoosingPlayer, _effects.ChoiceTarget.Card?.Id, choice.Optional,
        Array.AsReadOnly(_effects.Options(IsAvailable).Select(entry =>
            MatchDecisionOption.From(entry.Index, entry.Option)).ToArray()), choice.Value) : null;
    public int? HandCapacity => IsTurnVisible ? _rules.HandCapacity(ActivePlayer.Stats) : null;
    public bool MustDiscard => HandCapacity is int capacity && _spells.Count(ActivePlayerIndex) > capacity;
    public IEnumerable<CardOption> SaleOptions => TradeOptions("item", "gold");

    public IEnumerable<InventoryTradeEffect> AvailableInventoryTrades =>
        Choice is null && !MustDiscard && Phase is TurnPhase.Roll or TurnPhase.Resolve or TurnPhase.End
            ? _inventory.AvailableTrades(ActivePlayerIndex, includeEquipment: Phase != TurnPhase.Resolve)
            : Array.Empty<InventoryTradeEffect>();

    private IEnumerable<CardOption> TradeOptions(string resource, string stat) =>
        AvailableInventoryTrades.Where(trade => trade.Resource == resource && trade.Stat == stat)
            .SelectMany(trade => _inventory.TradeOptions(ActivePlayerIndex, trade)).Distinct();

    public IEnumerable<DeckStatus> Decks => _decks.Values.Select(deck => deck.Status);
    public IReadOnlyList<HandCardView> VisibleHand => IsTurnVisible
        ? _spells.View(ActivePlayerIndex, card => !MustDiscard && CanPlay(card))
        : Array.Empty<HandCardView>();
    public CardView? NextEncounter => Phase == TurnPhase.Encounter && _encounters.Count > 0
        ? MatchPlayers.ToCardView(_encounters.Next.Card)
        : null;
    public int EncounterCount => Phase == TurnPhase.Encounter ? _encounters.Count : 0;
    public IEnumerable<CardView> OtherEncounterCards => Phase == TurnPhase.Encounter
        ? _encounters.OtherCards
        : Array.Empty<CardView>();

    private bool IsTurnVisible => Phase is not (TurnPhase.Handoff or TurnPhase.Finished or TurnPhase.SpellReaction);
    private int OtherPlayerIndex => _encounteredPlayer ?? NextPlayer(ActivePlayerIndex);
    private int NextPlayer(int index) => (index + 1) % _players.Count;

    public string StatName(string id) => _rules.StatName(id);
    public string SpaceName(string id) => _spaces[id].Name;
    public string RecordName(string id) => _cards.TryGetValue(id, out var card) ? card.Name :
        _spaces.TryGetValue(id, out var space) ? space.Name : id;
    public AlignmentMarkerState? AlignmentMarker(int index)
    {
        var alignment = _players[index].Alignment;
        if (_alignmentMarker is not { } marker || alignment == _playerDefinitions[index].Alignment ||
            alignment is not ("good" or "evil"))
            return null;
        var frontIsGood = marker.GoodAlignmentSide == "front";
        var side = (alignment == "good") == frontIsGood ? CardSide.Front : CardSide.Reverse;
        return new AlignmentMarkerState(marker.Id, alignment, side);
    }

    public IEnumerable<BoardSpace> Destinations =>
        _destinations.Keys.Select(id => _spaces[id]).OrderBy(space => space.Id, StringComparer.Ordinal);

    public void AcceptTurn()
    {
        RequirePhase(TurnPhase.Handoff);
        var player = _playerDefinitions[ActivePlayerIndex];
        var effects = _started[ActivePlayerIndex]
            ? player.TurnStartEffects!
            : player.SetupEffects!.Concat(player.TurnStartEffects!).ToArray();
        _started[ActivePlayerIndex] = true;
        _turnNumber++;
        _openingPlans = true;
        Events.Add(new(MatchEventKind.TurnStarted, ActivePlayerIndex, ActivePlayer.SpaceId));
        if (_participants.Restricted(ActivePlayerIndex, "take_turn"))
        {
            Phase = TurnPhase.End;
            RunPlans();
            return;
        }
        Phase = TurnPhase.Roll;
        BeginEffects(effects);
        RunPlans();
    }

    public void RollForMovement()
    {
        RequirePhase(TurnPhase.Roll);
        var roll = CurrentSpace.FixedMovement ?? _dice.RollDie();

        _destinations = _navigation.FindRoutes(ActivePlayer, roll);
        LastRoll = roll;
        Events.Add(new(MatchEventKind.Rolled, ActivePlayerIndex, Value: roll));
        Phase = _destinations.Count > 0 ? TurnPhase.Move : TurnPhase.End;
    }

    public void MoveTo(string destination)
    {
        RequirePhase(TurnPhase.Move);
        if (!_destinations.TryGetValue(destination, out var path))
            throw new ArgumentException("The destination is outside the available routes.", nameof(destination));

        PlacePlayer(ActivePlayerIndex, destination, path);
        _relocationTrail.Clear();
        _relocationTrail.Add(destination);
        _destinations.Clear();
        HasMoved = true;
        Phase = TurnPhase.Resolve;
    }

    private void PlacePlayer(int player, string destination, IReadOnlyList<string>? path = null)
    {
        if (!_spaces.ContainsKey(destination))
            throw new InvalidOperationException($"The destination '{destination}' is unavailable.");
        _participants.Place(player, destination, path);
    }

    public void ResolveSpace()
    {
        RequirePhase(TurnPhase.Resolve);
        var space = CurrentSpace;
        var progress = (int)Math.Min(ProgressGoal, (long)ActivePlayer.Progress + space.ProgressReward);
        _participants.SetProgress(ActivePlayerIndex, progress);
        _ignoreField = false;
        BeginEffects(EntryRules().SelectMany(rule => rule.Effects).ToArray(), preempted =>
        {
            if (preempted || _endCurrentTurn)
                return;
            if (_cardsBeforeFieldEffects && space.Draw is null && _encounters.HasCards(space.Id))
            {
                _afterFieldCards = ResolveInstructions;
                OpenFieldEncounter(space);
            }
            else
                ResolveInstructions();
        });

        IEnumerable<FieldEntryRule> EntryRules() => ActivePlayer.Inventory
            .SelectMany(card => _cards[card.Id].FieldEntryRules!)
            .Concat(_playerDefinitions[ActivePlayerIndex].FieldEntryRules!)
            .Where(rule => rule.Fields.Contains(space.Id) && ActivePlayer.Inventory.Count >= rule.MinimumInventory &&
                (rule.Alignment is null || rule.Alignment == ActivePlayer.Alignment));

        void ResolveInstructions()
        {
            Phase = TurnPhase.Resolve;
            _preventFieldHealthLoss = EntryRules().Any(rule => rule.PreventHealthLoss);
            BeginEffects(_ignoreField ? Array.Empty<MatchEffect>() : space.Effects!, FinishField);
        }

        void FinishField(bool won)
        {
            _preventFieldHealthLoss = false;
            if (won || _endCurrentTurn || _arrival is not null)
                return;
            if (_cardsBeforeFieldEffects && space.Draw is null)
                CompleteEncounter();
            else
                OpenFieldEncounter(space);
        }
    }

    public void MeetOtherPlayer() => MeetOtherPlayer(EncounterPlayers.FirstOrDefault(-1));

    public void MeetOtherPlayer(int index)
    {
        RequirePhase(TurnPhase.Resolve);
        if (!EncounterPlayers.Contains(index) || _playerContest is null)
            throw new InvalidOperationException("The other player cannot be encountered here.");

        _encounteredPlayer = index;
        var challenge = _combat.CreatePlayerChallenge(OtherPlayerIndex, mayRepeat: _playerDefinitions[ActivePlayerIndex].RepeatAttackExceptSpoils is not null);
        BeginEffects(new[] { challenge }, _ => Phase = TurnPhase.End);
    }

    public void StealSpell() => StealSpell(EncounterPlayers.FirstOrDefault(CanStealSpellFrom, -1));

    public void StealSpell(int index)
    {
        if (!CanStealSpellFrom(index))
            throw new InvalidOperationException("A spell cannot be stolen now.");
        _spells.Steal(ActivePlayerIndex, index);
        Phase = TurnPhase.End;
    }

    private void OpenFieldEncounter(BoardSpace space)
    {
        if (_encounters.Open(space))
            Phase = TurnPhase.Encounter;
        else
            CompleteEncounter();
    }

    private void ResolveOrdinaryEncounter()
    {
        var (effects, group) = _encounters.OrdinaryEncounter();
        BeginEffects(effects, won => FinishCard(group, won));
    }

    private void FinishCard(IReadOnlyList<DrawnCard> group, bool won, bool bypassCombat = false, bool ignored = false)
    {
        if (!_encounters.FinishCard(group, ActivePlayerIndex, CurrentSpace.Id, LastChallenge, bypassCombat, ignored))
        {
            Phase = TurnPhase.End;
            return;
        }
        if (_endCurrentTurn && !won)
        {
            _endCurrentTurn = false;
            Phase = TurnPhase.End;
            return;
        }
        if (!won && ((!ignored && group[0].Card.EndsEncounter) || _encounters.Count == 0))
            CompleteEncounter();
    }

    public bool CanSkipFieldFaceDown => Phase == TurnPhase.Resolve && Choice is null && !MustDiscard &&
        _playerDefinitions[ActivePlayerIndex].SkipFieldFaceDown;

    public void SkipFieldFaceDown()
    {
        RequirePhase(TurnPhase.Resolve);
        if (!CanSkipFieldFaceDown)
            throw new InvalidOperationException("This player must explore the field normally.");
        _encounters.FillFieldSlots(CurrentSpace, revealed: false);
        CompleteEncounter();
    }

    private bool OfferEncounterAbility(DrawnCard drawn, int index)
    {
        var ability = _encounters.AbilitiesFor(drawn, _playerDefinitions[ActivePlayerIndex]).ElementAtOrDefault(index);
        if (ability is null)
            return false;

        if (!ability.Optional || _plans.UseEncounterAbility(ActivePlayerIndex, ability))
            UseEncounterAbility(drawn, ability);
        else
        {
            _effects.Offer(new ChooseEffect(new[]
            {
                EffectSequence.Option(new ResolveEncounterAbilityEffect(drawn, ability, true), "apply")
            }, Optional: true, Kind: DecisionKind.EncounterAbility, Source: _playerDefinitions[ActivePlayerIndex].CharacterCard),
                new EffectTarget(MatchPlayers.ToCardView(drawn.Card), ActivePlayerIndex),
                new ResolveEncounterAbilityEffect(drawn, ability, false, index + 1));
        }
        return true;
    }

    private void ResolveEncounterAbility(ResolveEncounterAbilityEffect effect)
    {
        if (effect.Use)
            UseEncounterAbility(effect.Drawn, effect.Ability);
        else if (!OfferEncounterAbility(effect.Drawn, effect.Next))
            ResolveOrdinaryEncounter();
    }

    private void UseEncounterAbility(DrawnCard drawn, EncounterAbility ability)
    {
        if (ability.VictoryRoll is not { } trial)
            FinishCard(new[] { drawn }, won: false, bypassCombat: true, ignored: true);
        else if (_dice.Succeeds(trial, range => _encounters.MatchesTrialRange(drawn, range)))
            FinishCard(new[] { drawn }, won: false, bypassCombat: true);
        else
            ResolveOrdinaryEncounter();
    }

    public void ResolveEncounter()
    {
        RequirePhase(TurnPhase.Encounter);
        if (_encounters.ResolveAutomaticVictories(ActivePlayer, CurrentSpace.Id))
        {
            if (_encounters.Count == 0)
                CompleteEncounter();
        }
        else if (_encounters.OptionalVictoryOptions(ActivePlayer) is { Count: > 0 } options)
            _effects.Offer(new ChooseEffect(options, Optional: true, Kind: DecisionKind.AutomaticVictory),
                new EffectTarget(MatchPlayers.ToCardView(_encounters.Next.Card), ActivePlayerIndex),
                new ResolveFieldVictoryEffect(null));
        else
            ResolveEncounterWithoutVictory();
    }

    private void ResolveEncounterWithoutVictory()
    {
        if (!OfferEncounterAbility(_encounters.Next, 0))
            ResolveOrdinaryEncounter();
    }

    public void PlayHandCard(int index)
    {
        var drawn = GetHandCard(index);
        if (MustDiscard || !CanPlay(drawn.Card))
            throw new InvalidOperationException("The card is unavailable at this time.");

        var cast = _spells.PrepareCast(drawn, _encounters, EventDestinations,
            () => _navigation.RelocationDestinations(CurrentSpace, "same_ring", _relocationTrail), Phase == TurnPhase.Resolve);
        if (cast is not null)
        {
            BeginEffects(new[] { cast });
            return;
        }
        Events.Add(new(MatchEventKind.Played, ActivePlayerIndex, Cards: [MatchCardFace.Front(drawn.Card)]));
        _spells.DiscardAndRefill(ActivePlayerIndex, index, drawn);
        BeginEffects(drawn.Card.Effects!);
    }

    public void AcceptSpellReaction()
    {
        RequirePhase(TurnPhase.SpellReaction);
        _spells.AcceptReaction();
        if (_spells.MustResist)
            ResolveSpellReaction(counter: false, resist: true);
        RunPlans();
    }

    public void ResolveSpellReaction(bool counter) => ResolveSpellReaction(counter, resist: false);

    public void TryResistSpell() => ResolveSpellReaction(counter: false, resist: true);

    private void ResolveSpellReaction(bool counter, bool resist, DrawnCard? selectedCounter = null)
    {
        RequirePhase(TurnPhase.SpellReaction);
        if (!_spells.ResolveReaction(ActivePlayerIndex, counter, resist, out var outcome, selectedCounter))
            return;
        Phase = _spellReturnPhase;
        if (outcome is not null)
            BeginEffects(new[] { outcome });
    }

    private DrawnCard GetHandCard(int index)
    {
        if (!IsTurnVisible)
            throw new InvalidOperationException("The hand is hidden.");
        return _spells.GetCard(ActivePlayerIndex, index);
    }

    public void ChooseOption(string id)
    {
        if (MustDiscard)
            throw new InvalidOperationException("The option is unavailable.");
        _effects.Choose(_effects.IndexOf(id, IsAvailable), IsAvailable);
        ContinueEffects();
    }

    public void SkipChoice()
    {
        if (MustDiscard)
            throw new InvalidOperationException("The choice cannot be skipped.");
        _effects.Skip();
        ContinueEffects();
    }

    public void DiscardExcessCard(int index)
    {
        var drawn = GetHandCard(index);
        if (!MustDiscard)
            throw new InvalidOperationException("The hand does not exceed its capacity.");

        _spells.DiscardAndRefill(ActivePlayerIndex, index, drawn);
    }

    public IEnumerable<CardOption> CompanionLifeOptions => TradeOptions("companion", "health");

    public void ExchangeCompanionForLife(int index) => ExchangeAvailableCard(index, "companion", "health");

    public IEnumerable<CardOption> EquipmentRecoveryOptions =>
        Phase == TurnPhase.Resolve && Choice is null && !MustDiscard
            ? _inventory.RecoveryOptions(ActivePlayerIndex, CurrentSpace.Id)
            : Enumerable.Empty<CardOption>();

    public void RecoverEquipment(int index)
    {
        if (!EquipmentRecoveryOptions.Any(option => option.Index == index))
            throw new InvalidOperationException("The equipment cannot be recovered here.");
        _inventory.Recover(ActivePlayerIndex, index);
    }

    public void SellItem(int index) => ExchangeAvailableCard(index, "item", "gold");

    private void ExchangeAvailableCard(int index, string resource, string stat)
    {
        var trade = AvailableInventoryTrades.Where(entry => entry.Resource == resource && entry.Stat == stat &&
                _inventory.TradeOptions(ActivePlayerIndex, entry).Any(card => card.Index == index))
            .MaxBy(entry => entry.Amount) ?? throw new InvalidOperationException("No matching inventory trade.");
        ExchangeInventory(index, trade);
    }

    public void ExchangeInventory(int index, InventoryTradeEffect trade)
    {
        if (!AvailableInventoryTrades.Contains(trade) || !_inventory.TradeOptions(ActivePlayerIndex, trade).Any(card => card.Index == index))
            throw new InvalidOperationException("This inventory trade is unavailable.");
        _inventory.ApplyInventoryTrade(ActivePlayerIndex, index, trade);
    }

    public void EndTurn()
    {
        RequirePhase(TurnPhase.End);
        Events.Add(new(MatchEventKind.TurnEnded, ActivePlayerIndex));
        _participants.TickStatuses(ActivePlayerIndex);
        _participants.EndStatusActivationWindow();
        do
        {
            ActivePlayerIndex = NextPlayer(ActivePlayerIndex);
            if (ActivePlayerIndex == _firstPlayer)
                Round++;
            if (_skippedTurns[ActivePlayerIndex] == 0)
                break;
            _skippedTurns[ActivePlayerIndex]--;
            _plans.ExpireOpening(ActivePlayerIndex, _turnNumber + 1);
            _participants.TickStatuses(ActivePlayerIndex);
        } while (true);
        _encounteredPlayer = null;
        LastRoll = null;
        _combat.LastResult = null;
        _dice.LastTableRoll = null;
        HasMoved = false;
        _extraMoves = 0;
        _afterFieldCards = null;
        _relocationTrail.Clear();
        Phase = TurnPhase.Handoff;
    }

    internal string CharacterName(int player) => _playerDefinitions[player].CharacterCard is { } card
        ? _cards[card].Name : _players[player].Name;

    internal MatchPerspective ViewFor(int viewer)
    {
        if (viewer < 0 || viewer >= _players.Count)
            throw new ArgumentOutOfRangeException(nameof(viewer));

        var playing = Phase is not (TurnPhase.Handoff or TurnPhase.Finished) &&
            (Phase != TurnPhase.SpellReaction || HasAcceptedReaction);
        var ownHand = playing && viewer == Controller;
        var players = _players.Select((state, player) => new MatchPlayerView(state,
            _playerDefinitions[player].CharacterCard is { } character ? MatchCardFace.Front(_cards[character]) : null,
            state.Inventory.Select(_participants.InventoryFace).ToArray(),
            _spells.Faces(player, ownHand && player == viewer))).ToArray();
        var decks = _deckDefinitions.Select(deck => new MatchDeckView(_decks[deck.Id].Status, deck.Name ?? deck.Id,
            deck.BackImage, !deck.ReturnDiscarded, _decks[deck.Id].DiscardFaces)).ToArray();
        return new MatchPerspective(viewer, ActivePlayerIndex, Controller, Round, Phase, players, decks,
            _encounters.VisibleStacks(), playing && viewer == Controller && !MustDiscard ? Decision : null,
            playing && viewer == Controller ? AvailableActions() : Array.Empty<MatchAction>(),
            NextEncounter is { } encounter ? MatchCardFace.Front(_cards[encounter.Id]) : null,
            LastChallenge, LastRoll, Winner is null ? null : ActivePlayerIndex,
            ownHand ? PlanOffers(viewer).Select(entry => entry.Offer).ToArray() : [],
            ownHand ? _plans.For(viewer).Select(plan => (plan.Id, plan.Offer)).ToArray() : []);
    }

    private IEnumerable<(PlanOffer Offer, object Source, InventoryTradeEffect? Trade)> PlanOffers(int owner)
    {
        var definition = _playerDefinitions[owner];
        if (definition is { CharacterCard: { } character, EncounterAbilities: { } abilities })
            for (var index = 0; index < abilities.Count; index++)
            {
                var ability = abilities[index];
                if (ability.Optional)
                    yield return (new(PlanOperation.EncounterAbility, PlanWindow.Encounter, MatchCardFace.Front(_cards[character]),
                        new(), index, Ability: ability), ability, null);
            }
        for (var slot = 0; slot < _spells.Count(owner); slot++)
        {
            var drawn = _spells.GetCard(owner, slot);
            var source = MatchCardFace.Front(drawn.Card);
            switch (drawn.Card.HandTiming)
            {
                case HandTiming.BeforeRoll or HandTiming.OpeningSpell:
                    yield return (new(PlanOperation.PlaySpell, PlanWindow.TurnOpening, source, new(), slot), drawn, null);
                    break;
                case HandTiming.RestorePlayer:
                    foreach (var player in Enumerable.Range(0, _players.Count).Where(player =>
                        !_participants.Restricted(player, "targeted_spell")))
                        yield return (new(PlanOperation.PlaySpell, PlanWindow.TurnOpening, source, new(Player: player), slot), drawn, null);
                    break;
                case HandTiming.CounterSpell:
                    foreach (var player in Enumerable.Range(0, _players.Count).Where(player => player != owner))
                        yield return (new(PlanOperation.Counter, PlanWindow.CounterSpell, source, new(Player: player), slot), drawn, null);
                    break;
            }
        }
        foreach (var trade in _inventory.AvailableTrades(owner, includeEquipment: true))
            foreach (var option in _inventory.TradeOptions(owner, trade))
                yield return (new(PlanOperation.Trade, PlanWindow.TurnOpening, MatchCardFace.Front(_cards[option.CardId]),
                    new(), option.Index, trade.Stat, trade.Amount), _players[owner].Inventory[option.Index], trade);
    }

    internal bool AddPlan(int owner, PlanOffer offer)
    {
        if (owner != Controller || Phase is TurnPhase.Handoff or TurnPhase.Finished ||
            Phase == TurnPhase.SpellReaction && !HasAcceptedReaction)
            return false;
        foreach (var candidate in PlanOffers(owner))
            if (candidate.Offer == offer)
                return _plans.Add(owner, offer, candidate.Source, offer.Window == PlanWindow.TurnOpening ? _turnNumber + 1 : _turnNumber,
                    candidate.Trade);
        return false;
    }

    internal void CancelPlan(int viewer, long id)
    {
        if (viewer == Controller && Phase is not (TurnPhase.Handoff or TurnPhase.Finished))
            _plans.Cancel(viewer, id);
    }

    internal void Execute(MatchAction action)
    {
        action.Execute();
        RunPlans();
        AdvanceAutomatic();
    }

    internal void AdvanceAutomatic()
    {
        while (Choice is null && !MustDiscard && Phase is TurnPhase.Resolve or TurnPhase.Encounter)
        {
            var actions = AvailableActions();
            if (actions is not [{ Kind: MatchIntent.Explore or MatchIntent.Encounter } only])
                return;
            only.Execute();
            RunPlans();
        }
    }

    private void RunPlans()
    {
        if (Phase == TurnPhase.SpellReaction && HasAcceptedReaction && !_spells.MustResist)
        {
            var owner = _spells.ReactionPlayer;
            _plans.Run(owner, _turnNumber, PlanWindow.CounterSpell,
                plan => plan.Offer.Target.Player == ActivePlayerIndex,
                plan => _spells.MayCounter && _spells.IndexOf(owner, (DrawnCard)plan.Source) >= 0,
                plan => ResolveSpellReaction(counter: true, resist: false, (DrawnCard)plan.Source),
                () => Phase == TurnPhase.SpellReaction && HasAcceptedReaction && _spells.ReactionPlayer == owner);
        }
        if (!_openingPlans || Choice is not null || MustDiscard || Phase == TurnPhase.SpellReaction)
            return;
        _openingPlans = false;
        var player = ActivePlayerIndex;
        _plans.Run(player, _turnNumber, PlanWindow.TurnOpening, _ => true, Available, Apply,
            () => Phase == TurnPhase.Roll && Choice is null && !MustDiscard);

        int ItemSlot(PlannedAction plan) => Enumerable.Range(0, ActivePlayer.Inventory.Count)
            .FirstOrDefault(index => ReferenceEquals(ActivePlayer.Inventory[index], plan.Source), -1);
        bool Available(PlannedAction plan) => plan.Trade is { } trade
            ? AvailableInventoryTrades.Contains(trade) && _inventory.TradeOptions(player, trade).Any(card => card.Index == ItemSlot(plan))
            : _spells.IndexOf(player, (DrawnCard)plan.Source) >= 0 && CanPlay(((DrawnCard)plan.Source).Card) &&
                (plan.Offer.Target.Player is not { } target || !_participants.Restricted(target, "targeted_spell"));
        void Apply(PlannedAction plan)
        {
            if (plan.Trade is { } trade)
                ExchangeInventory(ItemSlot(plan), trade);
            else
            {
                PlayHandCard(_spells.IndexOf(player, (DrawnCard)plan.Source));
                if (plan.Offer.Target.Player is { } target && Decision is { } choice &&
                    choice.Options.SingleOrDefault(option => option.Target?.Player == target) is { } option)
                    ChooseOption(option.Id);
            }
        }
    }

    private IReadOnlyList<MatchAction> AvailableActions()
    {
        var actions = new List<MatchAction>();
        void Add(MatchIntent kind, Action execute, DecisionTarget? target = null, string? option = null,
            string? stat = null, int? amount = null) => actions.Add(new(kind, execute, target, option, stat, amount));

        if (MustDiscard)
        {
            foreach (var (card, index) in VisibleHand.Select((card, index) => (card, index)))
                Add(MatchIntent.Discard, () => DiscardExcessCard(index), new(Card: card.Id, Slot: index));
            return actions;
        }
        if (Decision is { } decision)
        {
            foreach (var option in decision.Options)
                Add(MatchIntent.Choose, () => ChooseOption(option.Id), option.Target, option.Id);
            if (decision.Optional)
                Add(MatchIntent.Skip, SkipChoice);
            return actions;
        }

        switch (Phase)
        {
            case TurnPhase.Roll:
                Add(MatchIntent.Roll, RollForMovement);
                break;
            case TurnPhase.Move:
                foreach (var destination in Destinations)
                    Add(MatchIntent.Move, () => MoveTo(destination.Id), new(Field: destination.Id));
                break;
            case TurnPhase.Resolve:
                Add(MatchIntent.Explore, ResolveSpace);
                foreach (var player in EncounterPlayers)
                {
                    Add(MatchIntent.Meet, () => MeetOtherPlayer(player), new(Player: player));
                    if (CanStealSpellFrom(player))
                        Add(MatchIntent.Steal, () => StealSpell(player), new(Player: player));
                }
                if (CanSkipFieldFaceDown)
                    Add(MatchIntent.Choose, SkipFieldFaceDown, option: null);
                break;
            case TurnPhase.Encounter:
                Add(MatchIntent.Encounter, ResolveEncounter);
                break;
            case TurnPhase.End:
                Add(MatchIntent.End, EndTurn);
                break;
            case TurnPhase.SpellReaction:
                if (MayCounter)
                    Add(MatchIntent.Counter, () => ResolveSpellReaction(true));
                if (MayResistSpell)
                    Add(MatchIntent.Resist, TryResistSpell);
                Add(MatchIntent.PassReaction, () => ResolveSpellReaction(false));
                break;
        }

        foreach (var (card, index) in VisibleHand.Select((card, index) => (card, index)))
            if (card.CanPlay)
                Add(MatchIntent.Play, () => PlayHandCard(index), new(Card: card.Id, Slot: index));
        foreach (var trade in AvailableInventoryTrades)
            foreach (var card in _inventory.TradeOptions(ActivePlayerIndex, trade))
                Add(MatchIntent.Trade, () => ExchangeInventory(card.Index, trade),
                    new(Card: card.CardId, Slot: card.Index), stat: trade.Stat, amount: trade.Amount);
        foreach (var card in EquipmentRecoveryOptions)
            Add(MatchIntent.Recover, () => RecoverEquipment(card.Index), new(Card: card.CardId, Slot: card.Index));
        return actions;
    }

    private void RequirePhase(TurnPhase expected)
    {
        if (Phase != expected)
            throw new InvalidOperationException($"Expected {expected} phase, current phase is {Phase}.");
        if (MustDiscard)
            throw new InvalidOperationException("Discard excess cards before continuing.");
        if (Choice is not null)
            throw new InvalidOperationException("Resolve the pending choice before continuing.");
    }

    private IEnumerable<BoardSpace> EventDestinations(string source) =>
        _navigation.EventDestinations(source, _players.Where((_, index) => index != ActivePlayerIndex));

    private bool CanUseFieldSpell(CardSetup card) =>
        (Phase == TurnPhase.Roll && !HasMoved && card.SpellTriggers?.Contains("turn_start") == true ||
            Phase == TurnPhase.Resolve && card.SpellTriggers?.Contains("after_movement") == true) &&
        _encounters.HasSpellTargets(card.HandTiming, EventDestinations);

    private bool CanPlay(CardSetup card) =>
        Choice is null && !_participants.Restricted(ActivePlayerIndex, "use_spells") &&
        MeetsRequirements(card.Requirements!) && (card.HandTiming switch
        {
            HandTiming.BeforeRoll => Phase == TurnPhase.Roll,
            HandTiming.OpeningSpell => Phase == TurnPhase.Roll && !HasMoved,
            HandTiming.AfterEncounter => Phase == TurnPhase.End,
            HandTiming.MoveEvent or HandTiming.RemoveEvent => CanUseFieldSpell(card),
            HandTiming.RestorePlayer => (Phase is TurnPhase.Roll or TurnPhase.Move or TurnPhase.Resolve or TurnPhase.Encounter or TurnPhase.End) &&
                Enumerable.Range(0, _players.Count).Any(index => !_participants.Restricted(index, "targeted_spell")),
            HandTiming.ReplaceMovement => Phase == TurnPhase.Roll && CurrentSpace.FixedMovement is null &&
                _navigation.RelocationDestinations(CurrentSpace, "same_ring", _relocationTrail).Any(),
            _ => false
        });

    private bool MeetsRequirements(IReadOnlyList<StatRequirement> requirements, int? player = null) =>
        requirements.All(requirement => _players[player ?? ActivePlayerIndex].Stats[requirement.Stat] >= requirement.Minimum);

    private bool IsAvailable(EffectOption option, EffectTarget target)
    {
        if (option.Requirements is not null && !MeetsRequirements(option.Requirements, target.Player))
            return false;

        var subject = target.Player ?? ActivePlayerIndex;
        return option.Effects switch
        {
            [InventoryTradeEffect trade] => _inventory.TradeOptions(subject, trade).Any(),
            [InventoryLossEffect loss] => _inventory.CanLoseInventory(subject, loss, target.Card),
            [RecruitSourceEffect recruit] => _encounters.CanRecruit(subject, recruit),
            [RelocateEffect relocation] => _navigation.RelocationDestinations(CurrentSpace, relocation.Destination, _relocationTrail).Any(),
            [TradeEffect { Repeat: true, OnUnavailable.Count: 0 } trade] => _participants.TradeStats(subject, trade) is not null,
            _ => _inventory.CanApplySequence(subject, option.Effects, _preventFieldHealthLoss,
                (condition, stats) => MeetsCondition(condition, target, stats))
        };
    }

    private bool MeetsCondition(EffectPredicate condition, EffectTarget target, IReadOnlyDictionary<string, int> stats)
    {
        var subject = target.Player ?? ActivePlayerIndex;
        var player = _players[subject];
        return EffectComposition.Matches(condition, stats, player.Alignment, player.SpaceId, player.Inventory.Count,
            resource => resource == "spell" ? _spells.Count(subject) : _participants.CountInventory(subject, resource),
            target, _spaces, _opponents,
            _arrivalOrigin is { } origin && (origin.Board != CurrentSpace.Board || origin.Area != CurrentSpace.Area),
            _encounters.HasCards);
    }

    private bool HasRequiredCards(IReadOnlyList<string> required) =>
        required.All(id => ActivePlayer.Inventory.Any(card => card.Id == id));

    private void CompleteEncounter()
    {
        if (_arrival is not null)
            return;
        if (_afterFieldCards is { } instructions)
        {
            _afterFieldCards = null;
            instructions();
            return;
        }
        if (CurrentSpace.IsFinish && ActivePlayer.Progress >= ProgressGoal &&
            MeetsRequirements(CurrentSpace.FinishRequirements!) && HasRequiredCards(CurrentSpace.FinishCards!))
            Phase = TurnPhase.Finished;
        else if (_extraMoves > 0)
        {
            _extraMoves--;
            Phase = TurnPhase.Roll;
        }
        else
            Phase = TurnPhase.End;
    }

    private void BeginEffects(IReadOnlyList<MatchEffect> effects, Action<bool>? complete = null)
    {
        _effects.Begin(effects, complete);
        ContinueEffects();
    }

    private void ContinueEffects() => _effects.Run(ExecuteEffect, FinishEffects);

    private EffectStep ExecuteEffect(EffectFrame frame)
    {
        var target = frame.Target;
        var subject = target.Player ?? ActivePlayerIndex;
        switch (frame.Effect)
        {
            case ChangeStatEffect change:
                var index = change.OtherPlayer ? OtherPlayerIndex : subject;
                if (change is { Stat: "health", Amount: < 0 } &&
                    _combat.OfferHealthLossReaction(_effects, target, index, change))
                    break;
                if (!_preventFieldHealthLoss || index != ActivePlayerIndex || change is not { Stat: "health", Amount: < 0, OtherPlayer: false })
                    _participants.ChangeStat(index, change.Stat, change.Amount);
                break;
            case DrawHandEffect or OfferSpellEffect or DrawSpellChoiceEffect or KeepSpellEffect:
                return _spells.Execute(frame, _effects, subject);
            case ChallengeEffect or ResolveCombatVictoryEffect or TryCombatVictoryEffect or ApplyCombatBonusesEffect
                or CombatLossReactionEffect or CancelCombatLossEffect or FinishCombatLossEffect
                or ResolveCombatRollEffect or ResolveOpposedRollEffect or PlayerSpoilsEffect or TakeSpoilsEffect
                or TakePlayerHealthEffect:
                return _combat.Execute(frame, _effects, ActivePlayerIndex, OtherPlayerIndex,
                    CurrentSpace.Id, CurrentSpace.FixedMovement is null, MeetsCondition);
            case TradeEffect or ExecuteTradeEffect or ShopEffect or InventoryTradeEffect or ExchangeInventoryEffect
                or InventoryLossEffect or ContinueInventoryLossEffect or CancelInventoryLossEffect or LeaveInventoryEffect
                or MoveInventoryEffect or DropStatEffect:
                return _inventory.Execute(frame, _effects, subject, _players[subject].SpaceId,
                    _arrivalOrigin?.Id ?? CurrentSpace.Id, _encounters);
            case RollWithStatBonusEffect or RollTableEffect or RetryTableEffect or ApplyRollResultEffect:
                return _dice.Execute(frame, _effects, ActivePlayer, _players[subject],
                    _playerDefinitions[ActivePlayerIndex], CurrentSpace.Id, _inventory.LossPending);
            case ChooseEffect choice:
                return _effects.OfferAvailable(choice, target, IsAvailable);
            case ConditionalEffect or ConditionSetEffect or GroupEffect or PlayerTargetsEffect or ApplyPlayerTargetEffect:
                return EffectComposition.Execute(frame, _effects, ActivePlayerIndex, _players, _spaces, _cards, MeetsCondition);
            case ExtraMoveEffect movement:
                _extraMoves += movement.Count;
                break;
            case RelocateEffect relocation:
                if (OfferRelocation(target, relocation))
                    return EffectStep.Suspend;
                break;
            case RelocateToEffect arrival:
                _relocationTrail.Add(CurrentSpace.Id);
                HasMoved = true;
                _arrival = arrival;
                _effects.Clear();
                break;
            case SkipTurnsEffect skip:
                if (skip.Target == "one")
                {
                    _effects.Offer(new ChooseEffect(_players.Select((_, index) =>
                        EffectSequence.Option(new SkipPlayerTurnsEffect(index, skip), target: new DecisionTarget(Player: index)))
                        .ToArray(), Kind: DecisionKind.SkipTurnsTarget, Player: subject), target);
                    return EffectStep.Suspend;
                }
                SkipTurns(skip, subject);
                break;
            case SkipPlayerTurnsEffect skipPlayer:
                ApplySkippedTurns(skipPlayer.Player, skipPlayer.Skip);
                break;
            case HealEffect heal:
                _participants.HealPlayer(subject, heal.Amount);
                break;
            case TakeStockEffect takeStock:
                _encounters.TakeStock(ActivePlayerIndex, takeStock);
                break;
            case RecruitSourceEffect recruit:
                _encounters.Recruit(ActivePlayerIndex, recruit);
                break;
            case TimedStatusEffect status:
                _participants.ActivateStatus(subject, status);
                break;
            case SetAlignmentEffect nature:
                _participants.SetAlignment(subject, nature.Alignment);
                break;
            case IgnoreFieldEffect:
                _ignoreField = true;
                _effects.Clear();
                break;
            case CastSpellEffect spell:
                _spells.BeginReaction(ActivePlayerIndex, spell);
                _spellReturnPhase = Phase;
                Phase = TurnPhase.SpellReaction;
                return EffectStep.Suspend;
            case FieldCardSpellEffect fieldSpell:
                _encounters.ApplySpell(fieldSpell);
                break;
            case HealPlayerEffect treatment:
                _participants.HealPlayer(treatment.Player, int.MaxValue);
                break;
            case SpellEffects spellEffects:
                _effects.Push(spellEffects.Effects, target);
                break;
            case ResolveEncounterAbilityEffect encounterAbility:
                ResolveEncounterAbility(encounterAbility);
                return EffectStep.Suspend;
            case ResolveFieldVictoryEffect victory:
                if (victory.Opponent is null)
                    ResolveEncounterWithoutVictory();
                else
                {
                    _encounters.RemoveDefeated(new[] { victory.Opponent }, CurrentSpace.Id);
                    if (_encounters.Count == 0)
                        CompleteEncounter();
                }
                return EffectStep.Suspend;
            case DisplacePlayerEffect displacement:
                if (OfferDisplacement(target, displacement))
                    return EffectStep.Suspend;
                break;
            case RelocatePlayerEffect movement:
                PlacePlayer(movement.Player, movement.Destination);
                break;
            case WinMatchEffect:
                return EffectStep.Win;
        }
        return EffectStep.Continue;
    }

    private void FinishEffects(bool won, Action<bool>? complete)
    {
        complete?.Invoke(won);
        if (_arrival is { } arrival)
        {
            _arrival = null;
            _encounters.Clear();
            _afterFieldCards = null;
            var origin = CurrentSpace;
            PlacePlayer(ActivePlayerIndex, arrival.Destination);
            _relocationTrail.Add(arrival.Destination);
            Phase = arrival.ExploreOnArrival ? TurnPhase.Resolve : TurnPhase.End;
            if (arrival.OnArrival is { Count: > 0 } effects)
            {
                _arrivalOrigin = origin;
                BeginEffects(effects, _ => _arrivalOrigin = null);
            }
        }
        else if (won)
            Phase = TurnPhase.Finished;
        else if (_endCurrentTurn)
        {
            _endCurrentTurn = false;
            Phase = TurnPhase.End;
        }
    }

    private bool OfferDisplacement(EffectTarget target, DisplacePlayerEffect effect)
    {
        var roll = _dice.SumDice(effect.Trial.Count, effect.Trial.Sides);
        _dice.LastTableRoll = roll;
        var options = _navigation.FindDestinations(_players[effect.Player], roll)
            .Where(id => id != _players[effect.Player].SpaceId)
            .OrderBy(id => id, StringComparer.Ordinal)
            .Select(id => EffectSequence.Option(new RelocatePlayerEffect(effect.Player, id), id,
                new DecisionTarget(Field: id, Player: effect.Player)))
            .ToArray();
        if (options.Length == 0)
            return false;
        _effects.Offer(new ChooseEffect(options, Kind: DecisionKind.Displacement, Value: roll), target);
        return true;
    }

    private bool OfferRelocation(EffectTarget target, RelocateEffect relocation)
    {
        var targets = _navigation.RelocationDestinations(CurrentSpace, relocation.Destination, _relocationTrail)
            .Select(space => EffectSequence.Option(new RelocateToEffect(space.Id, relocation.ExploreOnArrival, relocation.OnArrival),
                space.Id, new DecisionTarget(Field: space.Id)))
            .ToArray();
        if (targets.Length == 0)
            return false;
        if (relocation.Destination != "same_ring" && !relocation.Optional)
        {
            _effects.Push(targets[0].Effects, target);
            return false;
        }
        _effects.Offer(new ChooseEffect(targets, relocation.Optional, Kind: DecisionKind.Relocation), target);
        return true;
    }

    private void SkipTurns(SkipTurnsEffect skip, int subject)
    {
        var origin = _spaces[_players[subject].SpaceId];
        for (var index = 0; index < _players.Count; index++)
        {
            var space = _spaces[_players[index].SpaceId];
            if (skip.Target == "self" && index != subject ||
                skip.Target is "ring" or "area" && space.Area != origin.Area ||
                skip.Target == "area" && space.Board != origin.Board)
                continue;
            ApplySkippedTurns(index, skip);
        }
    }

    private void ApplySkippedTurns(int player, SkipTurnsEffect skip)
    {
        var current = skip.IncludesCurrent && player == ActivePlayerIndex;
        if (current)
            _endCurrentTurn = true;
        _skippedTurns[player] += skip.Turns - (current ? 1L : 0L);
    }
}
