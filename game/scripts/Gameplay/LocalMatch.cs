#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using MagicznyMiecz.Presentation;

namespace MagicznyMiecz.Gameplay;

public enum TurnPhase { Handoff, Roll, Move, Resolve, Encounter, End, Finished, SpellReaction }

public sealed record PlayerState(
    string Name, string SpaceId, int Progress, IReadOnlyDictionary<string, int> Stats, IReadOnlyList<CardView> Inventory,
    string? Alignment, string? Marker = null);
public enum ChallengeOutcome { Success, Failure, Tie }

public sealed record ChallengeResult(
    string Stat, int Roll, long Total, int? OpponentRoll, long Target, ChallengeOutcome Outcome)
{
    public bool Automatic { get; init; }
}
public sealed record ChoiceOption(int Index, string Label);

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
    private readonly int[] _skippedTurns;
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
    private readonly DecisionText _decisionText;
    private ChooseEffect? Choice => _effects.Choice;
    private bool _endCurrentTurn;
    private bool _ignoreField;
    private bool _preventFieldHealthLoss;
    private readonly MatchCombat _combat;
    private readonly MatchInventory _inventory;
    private TurnPhase _spellReturnPhase;
    private HashSet<string> _destinations = new(StringComparer.Ordinal);
    private readonly HashSet<string> _relocationTrail = new(StringComparer.Ordinal);
    private RelocateToEffect? _arrival;
    private BoardSpace? _arrivalOrigin;
    private Action? _afterFieldCards;
    private int _extraMoves;

    public LocalMatch(MatchSetup setup, Func<int> rollDie, Random? deckRandom = null, Func<int, int>? rollCustomDie = null)
        : this(setup, rollDie, deckRandom, rollCustomDie, null)
    { }

    internal LocalMatch(MatchSetup setup, Func<int> rollDie, Random? deckRandom, Func<int, int>? rollCustomDie,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? choiceCaptions)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(rollDie);
        var random = deckRandom ?? Random.Shared;
        var prepared = MatchInitialization.Prepare(setup, random);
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
        _skippedTurns = new int[_playerDefinitions.Length];
        _participants = new MatchPlayers(_playerDefinitions, prepared.InitialStats, _cards, _rules);
        _decisionText = new DecisionText(choiceCaptions,
            id => _cards.TryGetValue(id, out var card) ? card.Name : SpaceName(id),
            _rules.StatName, index => _players[index].Name);
        _combat = new MatchCombat(_participants, _cards, _playerDefinitions, _dice, _playerContest, prepared.Opponents);
        _inventory = new MatchInventory(_participants, _cards, _decks, _playerDefinitions);
        _encounters = new FieldEncounters(_spaces.Keys, _cards, _decks, _participants, prepared.Opponents);
        _spells = new MatchSpells(_participants, _playerDefinitions, _rules, _cards, _decks, _dice, random);
        prepared.InitializeCharacters(setup.SpellDeck, _spells);
        _started = new bool[_players.Count];
        ProgressGoal = setup.ProgressGoal;
        ActivePlayerIndex = setup.FirstPlayer;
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
    public string ReactionPlayer => _players[_spells.ReactionPlayer].Name;
    public bool HasAcceptedReaction => _spells.HasAcceptedReaction;
    public bool MayCounter => Phase == TurnPhase.SpellReaction && _spells.MayCounter;
    public bool MayResistSpell => Phase == TurnPhase.SpellReaction && _spells.MayResist;
    public int? SpellDefenseRoll => _spells.SpellDefenseRoll;
    public PlayerState? Winner => Phase == TurnPhase.Finished ? ActivePlayer : null;
    public ChallengeResult? LastChallenge => _combat.LastResult;
    public int? LastTableRoll => _dice.LastTableRoll;
    private int ChoosingPlayer => Choice?.Player ?? _effects.ChoiceTarget.Player ?? ActivePlayerIndex;
    public string? ChoicePrompt => Choice is { } choice
        ? _decisionText.Prompt(choice, ChoosingPlayer, _effects.ChoiceTarget.Card?.Id) : null;
    public bool CanSkipChoice => Choice is { Optional: true };
    public IEnumerable<ChoiceOption> ChoiceOptions => Choice is { } choice
        ? _effects.Options(IsAvailable).Select(entry =>
            new ChoiceOption(entry.Index, _decisionText.Label(choice,
                MatchDecisionOption.From(entry.Index, entry.Option), entry.Option.Label)))
        : Array.Empty<ChoiceOption>();
    public MatchDecision? Decision => Choice is { } choice ? new MatchDecision(choice.Kind,
        choice.Source ?? _effects.ChoiceTarget.Card?.Id ?? CurrentSpace.Id,
        ChoosingPlayer, _effects.ChoiceTarget.Card?.Id, choice.Optional,
        Array.AsReadOnly(_effects.Options(IsAvailable).Select(entry =>
            MatchDecisionOption.From(entry.Index, entry.Option)).ToArray()), choice.Value) : null;
    public int? HandCapacity => IsTurnVisible ? _rules.HandCapacity(ActivePlayer.Stats) : null;
    public bool MustDiscard => HandCapacity is int capacity && _spells.Count(ActivePlayerIndex) > capacity;
    public IEnumerable<ChoiceOption> SaleOptions => TradeOptions("item", "gold");

    public IEnumerable<InventoryTradeEffect> AvailableInventoryTrades =>
        Choice is null && !MustDiscard && Phase is TurnPhase.Roll or TurnPhase.Resolve or TurnPhase.End
            ? _inventory.AvailableTrades(ActivePlayerIndex, includeEquipment: Phase != TurnPhase.Resolve)
            : Array.Empty<InventoryTradeEffect>();

    private IEnumerable<ChoiceOption> TradeOptions(string resource, string stat) =>
        AvailableInventoryTrades.Any(trade => trade.Resource == resource && trade.Stat == stat)
            ? _participants.EligibleCards(ActivePlayerIndex, resource) : Array.Empty<ChoiceOption>();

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
    public string? AlignmentMarker(int index)
    {
        var alignment = _players[index].Alignment;
        if (_alignmentMarker is not { } marker || alignment == _playerDefinitions[index].Alignment ||
            alignment is not ("good" or "evil"))
            return null;
        var frontIsGood = marker.GoodAlignmentSide == "front";
        var side = (alignment == "good") == frontIsGood ? "awers" : "rewers";
        return $"{marker.Name} · {(alignment == "good" ? "Dobry" : "Zły")} · {side}";
    }

    public IEnumerable<BoardSpace> Destinations =>
        _destinations.Select(id => _spaces[id]).OrderBy(space => space.Id, StringComparer.Ordinal);

    public void AcceptTurn()
    {
        RequirePhase(TurnPhase.Handoff);
        var player = _playerDefinitions[ActivePlayerIndex];
        var effects = _started[ActivePlayerIndex]
            ? player.TurnStartEffects!
            : player.SetupEffects!.Concat(player.TurnStartEffects!).ToArray();
        _started[ActivePlayerIndex] = true;
        if (_participants.Restricted(ActivePlayerIndex, "take_turn"))
        {
            Phase = TurnPhase.End;
            return;
        }
        Phase = TurnPhase.Roll;
        BeginEffects(effects);
    }

    public void RollForMovement()
    {
        RequirePhase(TurnPhase.Roll);
        var roll = CurrentSpace.FixedMovement ?? _dice.RollDie();

        _destinations = _navigation.FindDestinations(ActivePlayer, roll);
        LastRoll = roll;
        Phase = _destinations.Count > 0 ? TurnPhase.Move : TurnPhase.End;
    }

    public void MoveTo(string destination)
    {
        RequirePhase(TurnPhase.Move);
        if (!_destinations.Contains(destination))
            throw new ArgumentException("The destination is outside the available routes.", nameof(destination));

        PlacePlayer(ActivePlayerIndex, destination);
        _relocationTrail.Clear();
        _relocationTrail.Add(destination);
        _destinations.Clear();
        HasMoved = true;
        Phase = TurnPhase.Resolve;
    }

    private void PlacePlayer(int player, string destination)
    {
        if (!_spaces.ContainsKey(destination))
            throw new InvalidOperationException($"The destination '{destination}' is unavailable.");
        _participants.Place(player, destination);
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

    private bool OfferEncounterAbility(DrawnCard drawn)
    {
        var ability = _encounters.AbilityFor(drawn, _playerDefinitions[ActivePlayerIndex]);
        if (ability is null)
            return false;

        if (!ability.Optional)
            UseEncounterAbility(drawn, ability);
        else
        {
            _effects.Offer(new ChooseEffect(null, new[]
            {
                EffectSequence.Option(new ResolveEncounterAbilityEffect(drawn, ability, true), "apply"),
                EffectSequence.Option(new ResolveEncounterAbilityEffect(drawn, ability, false), "continue")
            }, Kind: DecisionKind.EncounterAbility, Source: _playerDefinitions[ActivePlayerIndex].CharacterCard),
                new EffectTarget(MatchPlayers.ToCardView(drawn.Card), ActivePlayerIndex));
        }
        return true;
    }

    private void ResolveEncounterAbility(ResolveEncounterAbilityEffect effect)
    {
        if (effect.Use)
            UseEncounterAbility(effect.Drawn, effect.Ability);
        else
            ResolveOrdinaryEncounter();
    }

    private void UseEncounterAbility(DrawnCard drawn, EncounterAbility ability)
    {
        if (ability.VictoryRoll is not { } trial)
            FinishCard(new[] { drawn }, won: false, bypassCombat: true, ignored: true);
        else if (_dice.Succeeds(trial))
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
        else if (!OfferEncounterAbility(_encounters.Next))
            ResolveOrdinaryEncounter();
    }

    public void PlayHandCard(int index)
    {
        var drawn = GetHandCard(index);
        if (MustDiscard || !CanPlay(drawn.Card))
            throw new InvalidOperationException("The card is unavailable at this time.");

        var cast = _spells.PrepareCast(drawn, _encounters, EventDestinations,
            () => _navigation.RelocationDestinations(CurrentSpace, "same_ring", _relocationTrail));
        if (cast is not null)
        {
            BeginEffects(new[] { cast });
            return;
        }
        _spells.DiscardAndRefill(ActivePlayerIndex, index, drawn);
        BeginEffects(drawn.Card.Effects!);
    }

    public void AcceptSpellReaction()
    {
        RequirePhase(TurnPhase.SpellReaction);
        _spells.AcceptReaction();
    }

    public void ResolveSpellReaction(bool counter) => ResolveSpellReaction(counter, resist: false);

    public void TryResistSpell() => ResolveSpellReaction(counter: false, resist: true);

    private void ResolveSpellReaction(bool counter, bool resist)
    {
        RequirePhase(TurnPhase.SpellReaction);
        if (!_spells.ResolveReaction(ActivePlayerIndex, counter, resist, out var outcome))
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

    public void ChooseOption(int index)
    {
        if (MustDiscard)
            throw new InvalidOperationException("The option is unavailable.");
        _effects.Choose(index, IsAvailable);
        ContinueEffects();
    }

    public void ChooseOption(string id) => ChooseOption(_effects.IndexOf(id, IsAvailable));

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

    public IEnumerable<ChoiceOption> CompanionLifeOptions => TradeOptions("companion", "health");

    public void ExchangeCompanionForLife(int index) => ExchangeAvailableCard(index, "companion", "health");

    public IEnumerable<ChoiceOption> EquipmentRecoveryOptions =>
        Phase == TurnPhase.Resolve && Choice is null && !MustDiscard
            ? _inventory.RecoveryOptions(ActivePlayerIndex, CurrentSpace.Id)
            : Enumerable.Empty<ChoiceOption>();

    public void RecoverEquipment(int index)
    {
        if (!EquipmentRecoveryOptions.Any(option => option.Index == index))
            throw new InvalidOperationException("The equipment cannot be recovered here.");
        _inventory.Recover(ActivePlayerIndex, index);
    }

    public void SellItem(int index) => ExchangeAvailableCard(index, "item", "gold");

    private void ExchangeAvailableCard(int index, string resource, string stat)
    {
        var trade = AvailableInventoryTrades.Where(entry => entry.Resource == resource && entry.Stat == stat)
            .MaxBy(entry => entry.Amount) ?? throw new InvalidOperationException("No matching inventory trade.");
        ExchangeInventory(index, trade);
    }

    public void ExchangeInventory(int index, InventoryTradeEffect trade)
    {
        if (!AvailableInventoryTrades.Contains(trade) || !_participants.EligibleCards(ActivePlayerIndex, trade.Resource).Any(card => card.Index == index))
            throw new InvalidOperationException("This inventory trade is unavailable.");
        _inventory.ApplyInventoryTrade(ActivePlayerIndex, index, trade);
    }

    public void EndTurn()
    {
        RequirePhase(TurnPhase.End);
        _participants.TickStatuses(ActivePlayerIndex);
        _participants.EndStatusActivationWindow();
        do
        {
            ActivePlayerIndex = (ActivePlayerIndex + 1) % _players.Count;
            if (_skippedTurns[ActivePlayerIndex] == 0)
                break;
            _skippedTurns[ActivePlayerIndex]--;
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

    private bool IsAvailable(EffectOption option, EffectTarget target) =>
        (option.Requirements is null || MeetsRequirements(option.Requirements, target.Player)) &&
        (option.Effects is not [ShopEffect shop] || _inventory.CanBuy(ActivePlayerIndex, shop));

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
                if (!_preventFieldHealthLoss || change is not { Stat: "health", Amount: < 0, OtherPlayer: false })
                    _participants.ChangeStat(index, change.Stat, change.Amount);
                break;
            case DrawHandEffect or OfferSpellEffect or DrawSpellChoiceEffect or KeepSpellEffect:
                return _spells.Execute(frame, _effects, ActivePlayerIndex);
            case ChallengeEffect or CombatLossReactionEffect or CancelCombatLossEffect or FinishCombatLossEffect
                or ResolveCombatRollEffect or ResolveOpposedRollEffect or PlayerSpoilsEffect or TakeSpoilsEffect
                or TakePlayerHealthEffect:
                return _combat.Execute(frame, _effects, ActivePlayerIndex, OtherPlayerIndex,
                    CurrentSpace.Id, CurrentSpace.FixedMovement is null);
            case TradeEffect or ExecuteTradeEffect or ShopEffect or InventoryTradeEffect or ExchangeInventoryEffect
                or InventoryLossEffect or ContinueInventoryLossEffect or CancelInventoryLossEffect or LeaveInventoryEffect
                or MoveInventoryEffect or DropStatEffect:
                return _inventory.Execute(frame, _effects, ActivePlayerIndex, CurrentSpace.Id,
                    _arrivalOrigin?.Id ?? CurrentSpace.Id, _encounters);
            case RollWithStatBonusEffect or RollTableEffect or RetryTableEffect or ApplyRollResultEffect:
                return _dice.Execute(frame, _effects, ActivePlayer, _players[subject],
                    _playerDefinitions[ActivePlayerIndex], CurrentSpace.Id, _inventory.LossPending);
            case ChooseEffect choice:
                return _effects.OfferAvailable(choice, target, IsAvailable);
            case ConditionalEffect or GroupEffect:
                return EffectComposition.Execute(frame, _effects, ActivePlayerIndex, _players, _spaces, _cards,
                    _arrivalOrigin is { } origin && (origin.Board != CurrentSpace.Board || origin.Area != CurrentSpace.Area),
                    _encounters.HasCards);
            case ExtraMoveEffect movement:
                _extraMoves = checked(_extraMoves + movement.Count);
                break;
            case RelocateEffect relocation:
                if (OfferRelocation(target, relocation))
                    return EffectStep.Suspend;
                break;
            case RelocateToEffect arrival:
                HasMoved = true;
                _arrival = arrival;
                _effects.Clear();
                break;
            case SkipTurnsEffect skip:
                SkipTurns(skip);
                break;
            case HealEffect heal:
                _participants.HealPlayer(ActivePlayerIndex, heal.Amount);
                break;
            case TakeStockEffect takeStock:
                _encounters.TakeStock(ActivePlayerIndex, takeStock);
                break;
            case RecruitSourceEffect recruit:
                _encounters.Recruit(ActivePlayerIndex, recruit);
                break;
            case TimedStatusEffect status:
                _participants.ActivateStatus(ActivePlayerIndex, status);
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
            .OrderBy(SpaceName, StringComparer.CurrentCulture)
            .Select(id => EffectSequence.Option(new RelocatePlayerEffect(effect.Player, id), id,
                new DecisionTarget(Field: id, Player: effect.Player)))
            .ToArray();
        if (options.Length == 0)
            return false;
        _effects.Offer(new ChooseEffect(null, options, Kind: DecisionKind.Displacement, Value: roll), target);
        return true;
    }

    private bool OfferRelocation(EffectTarget target, RelocateEffect relocation)
    {
        _relocationTrail.Add(CurrentSpace.Id);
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
        _effects.Offer(new ChooseEffect(null, targets, relocation.Optional, Kind: DecisionKind.Relocation), target);
        return true;
    }

    private void SkipTurns(SkipTurnsEffect skip)
    {
        for (var index = 0; index < _players.Count; index++)
        {
            if ((skip.Target == "self" && index != ActivePlayerIndex) ||
                (skip.Target == "ring" && _spaces[_players[index].SpaceId].Area != CurrentSpace.Area))
                continue;
            var current = skip.IncludesCurrent && index == ActivePlayerIndex;
            if (current)
                _endCurrentTurn = true;
            _skippedTurns[index] = checked(_skippedTurns[index] + skip.Turns - (current ? 1 : 0));
        }
    }
}
