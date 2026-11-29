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
    private readonly MatchDrawChoice _drawChoice;
    private readonly MatchRandom _random;
    private readonly string? _publication;
    private MatchSnapshot.Codec? _snapshotCodec;
    private MatchSnapshot.Codec SnapshotCodec => _snapshotCodec ??= new(_cards, _decks);
    private readonly MatchCardInstances _instances = new();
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
    private string? _fieldInstructionsAfterCards;
    private long _extraMoves;
    internal MatchEvents Events { get; } = new();
    private readonly MatchPlans _plans;
    private long _turnNumber;
    private bool _openingPlans;
    private bool _runningOpeningPlans;
    private bool _resumeEffects;
    private SuspendedDevelopmentTurn? _suspendedDevelopmentTurn;
    internal event Action<int, bool>? JournalCheckpoint;
    private int _firstPlayer;
    internal bool Starting { get; private set; }
    private readonly IReadOnlyList<BoardSetup> _boardDefinitions;
    private readonly IReadOnlyList<DeckSetup> _deckDefinitions;
    internal int Round { get; private set; } = 1;
    internal bool UsedDevelopment { get; private set; }
    internal void MarkDevelopmentUsed() => UsedDevelopment = true;
    internal int Controller => Phase == TurnPhase.SpellReaction ? _spells.ReactionPlayer :
        MustDiscard ? ActivePlayerIndex : Choice is not null ? ChoosingPlayer : ActivePlayerIndex;
    internal IReadOnlyList<BoardSetup> BoardDefinitions => _boardDefinitions;
    internal IEnumerable<MatchFieldView> Fields => _spaces.Values.Select(space => new MatchFieldView(
        space.Id, space.Name, space.Description, space.Area, space.AreaName, space.Board ?? "",
        space.Pawn, space.Polygon ?? Array.Empty<BoardPoint>(), space.PreviewRotation, space.Uuid));

    public LocalMatch(MatchSetup setup, Func<int> rollDie, Random? deckRandom = null, Func<int, int>? rollCustomDie = null)
        : this(setup, TestRandom(rollDie, deckRandom, rollCustomDie)) {}

    internal LocalMatch(MatchSetup setup, MatchRandom random, bool restoring = false, string? publication = null, bool deferStarting = false)
    {
        ArgumentNullException.ThrowIfNull(setup);
        _random = random;
        _publication = publication;
        var prepared = MatchInitialization.Prepare(setup, random, _instances, restoring);
        _plans = new MatchPlans(Events);
        _rules = prepared.Rules;
        _spaces = prepared.Spaces;
        _navigation = new BoardNavigation(_spaces);
        _cards = prepared.Cards;
        _decks = prepared.Decks;
        _drawChoice = new MatchDrawChoice(_decks);
        _playerDefinitions = prepared.Players;
        _playerContest = prepared.PlayerContest;
        _alignmentMarker = prepared.AlignmentMarker;
        _cardsBeforeFieldEffects = setup.CardsBeforeFieldEffects;
        _dice = new MatchDice(random, _cards);
        _skippedTurns = new long[_playerDefinitions.Length];
        _participants = new MatchPlayers(_playerDefinitions, prepared.InitialStats, _cards, _rules, _instances, prepared.Statuses, Events);
        _opponents = prepared.Opponents;
        _combat = new MatchCombat(_participants, _cards, _playerDefinitions, _dice, _playerContest, prepared.Opponents,
            _plans.UseEncounterAbility);
        _combat.Resolved += result => Events.Add(new(MatchEventKind.Challenge, ActivePlayerIndex,
            CurrentSpace.Id, Challenge: result, Cards: result.OpponentCards?.Where(_cards.ContainsKey)
                .Select(id => MatchCardFace.Front(_cards[id])).ToArray()));
        _inventory = new MatchInventory(_participants, _cards, _decks, _playerDefinitions, _instances);
        _encounters = new FieldEncounters(_spaces.Keys, _cards, _decks, _participants, prepared.Opponents, Events, () => ActivePlayerIndex);
        _spells = new MatchSpells(_participants, _playerDefinitions, _rules, _cards, _decks, _dice, random, _drawChoice, Events);
        _dice.TableResolved += result => Events.Add(new(MatchEventKind.TrialResolved,
            Phase == TurnPhase.SpellReaction ? _spells.ReactionPlayer : ActivePlayerIndex, Value: result));
        Starting = deferStarting;
        _spells.PrepareStartingDeck(setup.SpellDeck);
        if (!restoring)
            prepared.InitializeCharacters(_spells, deferStarting);
        _started = new bool[_players.Count];
        ProgressGoal = setup.ProgressGoal;
        ActivePlayerIndex = _firstPlayer = setup.FirstPlayer;
        _boardDefinitions = prepared.Boards;
        _deckDefinitions = _rules.Decks.ToArray();
    }

    private static MatchRandom TestRandom(Func<int> rollDie, Random? deckRandom, Func<int, int>? rollCustomDie)
    {
        ArgumentNullException.ThrowIfNull(rollDie);
        return new MatchRandom(deckRandom ?? Random.Shared, sides => sides == 6 ? rollDie() :
            rollCustomDie?.Invoke(sides) ?? Random.Shared.Next(1, sides + 1));
    }

    internal MatchSnapshot Capture(bool withJournal = true, bool resumeEffects = false)
    {
        var publication = _publication ?? throw new InvalidOperationException("The match has no published catalog.");
        var turn = new CoordinatorState(Phase, ActivePlayerIndex, Round, LastRoll, HasMoved, _started, _skippedTurns,
            _encounteredPlayer, _endCurrentTurn, _ignoreField, _preventFieldHealthLoss, _spellReturnPhase,
            _destinations, _relocationTrail.Order(StringComparer.Ordinal).ToArray(), _arrival, _arrivalOrigin?.Id,
            _fieldInstructionsAfterCards, _extraMoves, _turnNumber, _openingPlans, resumeEffects || _resumeEffects,
            _suspendedDevelopmentTurn, Starting, _runningOpeningPlans);
        var state = new MatchState(turn, _instances.Last, _participants.Capture(), _encounters.Capture(),
            _decks.Values.Select(deck => deck.Capture()).ToArray(), _inventory.Capture(), _spells.Capture(),
            _combat.Capture(), _dice.Capture(), _effects.Capture(), _plans.Capture(), withJournal ? Events.Capture() : [], UsedDevelopment, PendingDraw);
        var players = _playerDefinitions.Select(player => new SnapshotPlayer(player.CharacterCard!, player.Name)).ToArray();
        return SnapshotCodec.Encode(publication, players, _firstPlayer, _random.CaptureState(), state);
    }

    internal void Restore(MatchSnapshot snapshot)
    {
        var state = SnapshotCodec.Decode(snapshot);
        var turn = state.Turn;
        if (turn.Started.Length != _players.Count || turn.SkippedTurns.Length != _players.Count ||
            turn.SkippedTurns.Any(count => count < 0) || turn.ActivePlayer < 0 || turn.ActivePlayer >= _players.Count ||
            turn.EncounteredPlayer is int opponent && (opponent < 0 || opponent >= _players.Count) ||
            !Enum.IsDefined(turn.Phase) || !Enum.IsDefined(turn.SpellReturnPhase) || turn.Round < 1 ||
            turn.TurnNumber < 0 || turn.ExtraMoves < 0 || state.LastInstance < 0 ||
            turn.RunningOpeningPlans && !turn.OpeningPlans ||
            turn.Phase == TurnPhase.SpellReaction != (state.Spells.Pending is not null))
            throw new ArgumentException("The saved turn is invalid.");

        if (state.Decks.Length != _decks.Count ||
            state.Decks.Select(deck => deck.Id).Distinct(StringComparer.Ordinal).Count() != _decks.Count)
            throw new ArgumentException("The saved decks are incomplete.");

        bool PlayerExists(int player) => player >= 0 && player < _players.Count;
        bool ValidPlayer(int? player) => player is null || PlayerExists(player.Value);
        bool ValidField(string? field) => field is null || _spaces.ContainsKey(field);
        bool ValidEvent(MatchEvent entry) => Enum.IsDefined(entry.Kind) && PlayerExists(entry.Player) &&
            (entry.PrivateTo is not int owner || PlayerExists(owner)) &&
            ValidField(entry.Field) && ValidField(entry.PreviousField) &&
            (entry.Route is null || entry.Route.All(ValidField)) &&
            (entry.Kind != MatchEventKind.Moved || entry.Field is not null) &&
            (entry.Kind != MatchEventKind.StatChanged || entry.Stat is { } stat && _rules.ContainsStat(stat)) &&
            (entry.Kind != MatchEventKind.Challenge || entry.Challenge is not null) &&
            (entry.Kind != MatchEventKind.DrewCards || entry.Cards is { Count: > 0 }) &&
            (entry.Kind == MatchEventKind.Transaction
                ? entry.Steps is { Count: >= 2 } steps && steps.All(step => step.Kind != MatchEventKind.Transaction &&
                    step.PrivateTo == entry.PrivateTo && ValidEvent(step))
                : entry.Steps is null);
        if (state.Journal.Any(entry => !ValidEvent(entry)) ||
            state.Effects.Pending.Any(frame => frame.Effect is null || !ValidPlayer(frame.Target.Player)) ||
            state.Effects.Decision is { } decision && (!Enum.IsDefined(decision.Choice.Kind) ||
                !ValidPlayer(decision.Choice.Player) || !ValidPlayer(decision.Target.Player) ||
                decision.Choice.Options.Any(option => option.Target is { } target &&
                    (!ValidPlayer(target.Player) || !ValidField(target.Field) || target.Slot is < 0))))
            throw new ArgumentException("The saved perspective is invalid.");

        _participants.Restore(state.Participants, _spaces);
        var encounterActive = turn.Phase == TurnPhase.Encounter ||
            turn.Phase == TurnPhase.SpellReaction && turn.SpellReturnPhase == TurnPhase.Encounter;
        _encounters.Restore(state.Encounters, encounterActive ? _players[turn.ActivePlayer].SpaceId : null);
        foreach (var deck in state.Decks)
            _decks[deck.Id].Restore(deck, _cards);
        _inventory.Restore(state.Inventory);
        _spells.Restore(state.Spells);
        if (state.Spells.Pending is { } cast &&
            (!ValidPlayer(cast.Target) || !_spells.HasValidPendingReaction(turn.ActivePlayer) ||
                cast.Outcome is FieldCardSpellEffect fieldSpell && !_encounters.CanRestoreSpellTarget(fieldSpell)))
            throw new ArgumentException("The saved reaction references an invalid spell or target.");
        _combat.Restore(state.Combat);
        _dice.Restore(state.Dice, _players.Count, state.Effects.Pending.Length > 0);
        _drawChoice.Restore(state.PendingDraw, _players.Count);
        _effects.Restore(state.Effects);
        _plans.Restore(state.Plans, _playerDefinitions);
        _instances.Restore(state.LastInstance);

        Phase = turn.Phase;
        ActivePlayerIndex = turn.ActivePlayer;
        Round = turn.Round;
        LastRoll = turn.LastRoll;
        HasMoved = turn.HasMoved;
        turn.Started.CopyTo(_started, 0);
        turn.SkippedTurns.CopyTo(_skippedTurns, 0);
        _encounteredPlayer = turn.EncounteredPlayer;
        _endCurrentTurn = turn.EndCurrentTurn;
        _ignoreField = turn.IgnoreField;
        _preventFieldHealthLoss = turn.PreventFieldHealthLoss;
        _spellReturnPhase = turn.SpellReturnPhase;
        _destinations = turn.Destinations.ToDictionary(route => _spaces[route.Key].Id,
            route => (IReadOnlyList<string>)Array.AsReadOnly(route.Value.Select(field => _spaces[field].Id).ToArray()),
            StringComparer.Ordinal);
        _relocationTrail.Clear();
        _relocationTrail.UnionWith(turn.RelocationTrail.Select(field => _spaces[field].Id));
        if (turn.Arrival is { } arrival && !_spaces.ContainsKey(arrival.Destination))
            throw new ArgumentException("The saved relocation destination is invalid.");
        _arrival = turn.Arrival;
        _arrivalOrigin = turn.ArrivalOrigin is { } origin ? _spaces[origin] : null;
        _fieldInstructionsAfterCards = turn.FieldInstructionsAfterCards is { } field ? _spaces[field].Id : null;
        _extraMoves = turn.ExtraMoves;
        _turnNumber = turn.TurnNumber;
        _openingPlans = turn.OpeningPlans;
        _runningOpeningPlans = turn.RunningOpeningPlans;
        Events.Restore(state.Journal);
        _resumeEffects = turn.ResumeEffects;
        if (turn.SuspendedDevelopmentTurn is { } suspended &&
            (!PlayerExists(suspended.Player) || suspended.Player == ActivePlayerIndex ||
            suspended.Phase is not (TurnPhase.Roll or TurnPhase.Move or TurnPhase.Resolve or TurnPhase.End) ||
            suspended.Destinations.Any(route => !_spaces.ContainsKey(route.Key) ||
                route.Value.Any(field => !_spaces.ContainsKey(field))) ||
            suspended.RelocationTrail.Any(field => !_spaces.ContainsKey(field))))
            throw new ArgumentException("The suspended development turn is invalid.");
        _suspendedDevelopmentTurn = turn.SuspendedDevelopmentTurn;
        Starting = turn.Starting;
        if (Starting && Phase != TurnPhase.Handoff || PendingDraw?.Operation == CardSelectionOperation.FirstPlayer && !Starting)
            throw new ArgumentException("The saved starting sequence is invalid.");
        ValidateSavedRequests(state.Effects.Pending.FirstOrDefault());
        UsedDevelopment = state.UsedDevelopment;
    }

    private void ValidateSavedRequests(EffectFrame next)
    {
        if (WaitingForRandom && Choice is not null || PendingDraw is not null && PendingRoll is not null)
            throw new ArgumentException("The saved decision cannot overlap a random operation.");
        if (PendingRoll is { } roll && roll != DescribeRoll(next))
            throw new ArgumentException("The saved roll does not match its continuation.");
        if (PendingDraw is { } draw && draw != DescribeDraw(next))
            throw new ArgumentException("The saved draw does not match its continuation.");
    }

    private DiceRequest? DescribeRoll(EffectFrame frame)
    {
        if (Phase == TurnPhase.SpellReaction)
            return _spells.MayResist && _playerDefinitions[_spells.ReactionPlayer].SpellDefense is { } defense
                ? DescribeSpellDefense(defense) : null;

        var table = frame.Effect switch
        {
            RollTableEffect effect => effect,
            RollWithStatBonusEffect bonus => bonus.Table,
            RetryTableEffect retry => retry.Table,
            _ => null
        };
        if (table is not null)
            return MatchDice.DescribeTableRoll(table, frame.Target, CurrentSpace.Id, frame.Target.Player ?? ActivePlayerIndex);
        return frame.Effect switch
        {
            RollMovementEffect => DescribeMovementRoll(),
            TryEncounterVictoryEffect attempt => DescribeEncounterTrial(attempt),
            DisplacePlayerEffect displacement => DescribeDisplacement(displacement),
            _ => MatchCombat.DescribeRoll(frame, ActivePlayerIndex, OtherPlayerIndex, CurrentSpace.Id)
        };
    }

    private CardDrawRequest? DescribeDraw(EffectFrame frame) => frame.Effect switch
    {
        SelectStartingPlayerEffect => DescribeFirstPlayer(),
        StealSpellEffect theft when theft.OtherPlayer >= 0 && theft.OtherPlayer < _players.Count => DescribeTheft(theft),
        DrawFieldCardsEffect field when _spaces[field.Field].Draw is { } source =>
            MatchDrawChoice.DescribeDeckDraw(_decks[source.Deck], _encounters.MissingFieldCards(_spaces[field.Field]),
                ActivePlayerIndex, field.Field),
        _ => MatchSpells.DescribeDraw(frame, frame.Target.Player ?? ActivePlayerIndex)
    };

    private DiceRequest DescribeMovementRoll() => new(DiceOperation.Movement, ActivePlayerIndex, CurrentSpace.Id, 1, 6);
    private DiceRequest DescribeEncounterTrial(TryEncounterVictoryEffect attempt) =>
        new(DiceOperation.Victory, ActivePlayerIndex, attempt.Drawn.Card.Id, attempt.Trial.Count, attempt.Trial.Sides);
    private DiceRequest DescribeDisplacement(DisplacePlayerEffect displacement) =>
        new(DiceOperation.Displacement, displacement.Player, CurrentSpace.Id, displacement.Trial.Count, displacement.Trial.Sides);
    private DiceRequest DescribeSpellDefense(DiceTrial defense) =>
        new(DiceOperation.SpellDefense, _spells.ReactionPlayer, _playerDefinitions[_spells.ReactionPlayer].CharacterCard,
            defense.Count, defense.Sides);
    private CardDrawRequest DescribeFirstPlayer() => new("", ActivePlayerIndex, null, 1, Operation: CardSelectionOperation.FirstPlayer);
    private CardDrawRequest DescribeTheft(StealSpellEffect theft) =>
        new("", ActivePlayerIndex, _playerDefinitions[theft.OtherPlayer].CharacterCard,
            _spells.StealCount(ActivePlayerIndex, theft.OtherPlayer), theft.OtherPlayer, CardSelectionOperation.OpponentHand);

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
    public bool CanStealSpellFrom(int index) => !WaitingForRandom && EncounterPlayers.Contains(index) &&
        _playerDefinitions[ActivePlayerIndex].SpellTheftCount > 0 && _spells.Count(index) > 0 && _spells.HasSpace(ActivePlayerIndex);
    public int? ReactionPlayer => Phase == TurnPhase.SpellReaction ? _spells.ReactionPlayer : null;
    public bool HasAcceptedReaction => _spells.HasAcceptedReaction;
    public bool MayCounter => Phase == TurnPhase.SpellReaction && _spells.MayCounter;
    public bool MayResistSpell => Phase == TurnPhase.SpellReaction && _spells.MayResist;
    public int? SpellDefenseRoll => _spells.SpellDefenseRoll;
    public PlayerState? Winner => Phase == TurnPhase.Finished ? ActivePlayer : null;
    public ChallengeResult? LastChallenge => _combat.LastResult;
    public int? LastTableRoll => _dice.LastTableRoll;
    internal DiceRequest? PendingRoll => _dice.Pending;
    internal CardDrawRequest? PendingDraw => _drawChoice.Pending;
    internal IReadOnlyList<CardDrawOption> DrawOptions => PendingDraw?.Operation switch
    {
        CardSelectionOperation.OpponentHand when PendingDraw.OtherPlayer is { } other => _spells.StealOptions(other),
        CardSelectionOperation.FirstPlayer => _playerDefinitions.Select((player, index) =>
        {
            var face = MatchCardFace.Front(_cards[player.CharacterCard!]) with { Name = player.Name };
            return new CardDrawOption(index, face, false);
        }).ToArray(),
        _ => _drawChoice.DeckOptions
    };
    private bool WaitingForRandom => PendingRoll is not null || PendingDraw is not null;

    internal IEnumerable<(StatSetup Definition, int Value, int Minimum)> DevelopmentStats(int player) =>
        _rules.Statistics.Select(stat => (stat, _players[player].Stats[stat.Id],
            stat.UseInitialAsMinimum ? _participants.InitialStats(player)[stat.Id] : stat.Minimum));

    internal IEnumerable<(string Marker, string Name, int Turns, bool Active)> DevelopmentStatuses(int player) =>
        _participants.DevelopmentStatuses(player);

    internal bool CanEditDevelopmentPlayer(int player) =>
        player >= 0 && player < _players.Count && !WaitingForRandom &&
        Phase is not (TurnPhase.Handoff or TurnPhase.Finished);

    internal bool EditDevelopmentPlayer(int player, IReadOnlyDictionary<string, int> stats, string? alignment,
        IReadOnlyDictionary<string, int>? statuses = null)
    {
        if (!CanEditDevelopmentPlayer(player))
            return false;

        var before = Events.Count;
        var changed = _participants.EditForDevelopment(player, stats, alignment, statuses,
            () => Choice is null || Choice.Optional || _effects.Options(IsAvailable).Any());
        if (changed)
            FinishDevelopmentEdit(before);
        return changed;
    }

    internal bool CanDevelopmentMove(int player, string destination, bool explore)
    {
        if (!_spaces.ContainsKey(destination) || player < 0 || player >= _players.Count ||
            _suspendedDevelopmentTurn?.Player == player || WaitingForRandom ||
            Phase is TurnPhase.Handoff or TurnPhase.Finished)
            return false;
        if (Phase == TurnPhase.SpellReaction)
            return !explore && player != ActivePlayerIndex && !_spells.UsesPlayer(player);
        if (explore)
            return _suspendedDevelopmentTurn is null && Choice is null &&
                Phase is TurnPhase.Roll or TurnPhase.Move or TurnPhase.Resolve or TurnPhase.End &&
                (_rules.HandCapacity(_players[player].Stats) is not int capacity || _spells.Count(player) <= capacity);
        if (player == ActivePlayerIndex)
            return Choice is null && Phase is TurnPhase.Roll or TurnPhase.Move or TurnPhase.Resolve or TurnPhase.End;
        return player != _encounteredPlayer && (Choice is null || player != ChoosingPlayer);
    }

    internal bool DevelopmentMove(int player, string destination, bool explore)
    {
        if (!CanDevelopmentMove(player, destination, explore))
            return false;

        if (explore && player != ActivePlayerIndex)
            SuspendTurnForDevelopment(player);

        var before = Events.Count;
        PlacePlayer(player, destination);
        if (player == ActivePlayerIndex)
        {
            _relocationTrail.Clear();
            _relocationTrail.Add(destination);
            if (explore)
            {
                _destinations.Clear();
                HasMoved = true;
                Phase = TurnPhase.Resolve;
            }
            else
                RefreshMovementRoutes();
        }
        if (explore)
        {
            _effects.Begin([new ExploreDevelopmentFieldEffect()], null);
            SaveSingleJournalStep(before, resumeEffects: true);
            ContinueEffects();
            AdvanceAutomatic();
        }
        else
            SaveSingleJournalStep(before, resumeEffects: false);
        return true;
    }

    private void SuspendTurnForDevelopment(int player)
    {
        _suspendedDevelopmentTurn = new(ActivePlayerIndex, Phase, LastRoll, HasMoved, _encounteredPlayer, _ignoreField,
            _spellReturnPhase, _destinations, _relocationTrail.Order(StringComparer.Ordinal).ToArray(), _extraMoves,
            _openingPlans, _combat.Capture(), _dice.LastTableRoll);
        ActivePlayerIndex = player;
        _encounteredPlayer = null;
        LastRoll = null;
        _destinations = new(StringComparer.Ordinal);
        _extraMoves = 0;
        _openingPlans = false;
        _combat.LastResult = null;
        _dice.LastTableRoll = null;
    }

    private void FinishDevelopmentExploration()
    {
        if (_suspendedDevelopmentTurn is not { } previous || WaitingForRandom || Choice is not null ||
            Phase is not (TurnPhase.End or TurnPhase.Roll or TurnPhase.Finished))
            return;
        _suspendedDevelopmentTurn = null;
        if (Phase == TurnPhase.Finished)
            return;

        ActivePlayerIndex = previous.Player;
        Phase = previous.Phase;
        LastRoll = previous.LastRoll;
        HasMoved = previous.HasMoved;
        _encounteredPlayer = previous.EncounteredPlayer;
        _ignoreField = previous.IgnoreField;
        _spellReturnPhase = previous.SpellReturnPhase;
        _destinations = previous.Destinations;
        _relocationTrail.Clear();
        _relocationTrail.UnionWith(previous.RelocationTrail);
        _extraMoves = previous.ExtraMoves;
        _openingPlans = previous.OpeningPlans;
        _combat.Restore(previous.Combat);
        _dice.Restore(new(previous.LastTableRoll, null), _players.Count, false);
        RefreshMovementRoutes();
    }

    internal bool CanEditCards(DevelopmentCardTarget target)
    {
        if (WaitingForRandom || Phase is TurnPhase.Handoff or TurnPhase.Finished)
            return false;
        if (target.Player is { } player)
            return player >= 0 && player < _players.Count &&
                (Phase != TurnPhase.SpellReaction || player != ActivePlayerIndex && !_spells.UsesPlayer(player)) &&
                (Choice is null || player != ActivePlayerIndex && player != Controller && player != _encounteredPlayer);
        return target.Field is { } field && _spaces.ContainsKey(field) &&
            (Phase != TurnPhase.SpellReaction || !_spells.UsesField(field)) &&
            (Choice is null || Choice.Kind is not (DecisionKind.SpellEvent or DecisionKind.SpellEventDestination)) &&
            (field != CurrentSpace.Id || Phase != TurnPhase.Encounter && Choice is null);
    }

    internal IReadOnlyList<MatchCardFace> DevelopmentCards(DevelopmentCardTarget target, bool copy)
    {
        if (!CanEditCards(target))
            return [];
        return _cards.Values.Where(card =>
        {
            var deck = MatchDeck.SourceOf(_decks.Values, card);
            if (deck is null || !copy && !deck.HasAvailable(card.Id))
                return false;
            return target.Player is { } player
                ? deck.IsPrivate ? _spells.HasSpace(player) : _inventory.CanGive(player, card)
                : !deck.IsPrivate;
        }).Select(MatchCardFace.Front).OrderBy(face => face.Name, StringComparer.CurrentCulture).ToArray();
    }

    internal bool AddDevelopmentCard(DevelopmentCardTarget target, string id, bool copy)
    {
        if (!DevelopmentCards(target, copy).Any(candidate => candidate.Id == id))
            return false;
        var card = _cards[id];
        var deck = MatchDeck.SourceOf(_decks.Values, card)!;
        if (!copy && !deck.Take(id))
            return false;

        var before = Events.Count;
        if (target.Player is { } player)
        {
            if (deck.IsPrivate)
                _spells.Give(player, _instances.Draw(deck, card));
            else
                _inventory.Give(player, card, deck);
        }
        else if (target.Field is { } field)
        {
            var drawn = _instances.Draw(deck, card);
            _encounters.Drop(field, drawn);
            Events.Add(new(MatchEventKind.DevelopmentPlaced, ActivePlayerIndex, field, Cards: [MatchCardFace.Face(drawn)]));
        }
        FinishDevelopmentEdit(before);
        return true;
    }

    internal bool RemoveDevelopmentCard(DevelopmentCardTarget target, long instance, bool isSpell)
    {
        if (!CanEditCards(target))
            return false;
        var before = Events.Count;
        if (target.Player is { } player)
        {
            if (!(isSpell ? _spells.Remove(player, instance) : _inventory.Remove(player, instance)))
                return false;
        }
        else if (target.Field is { } field && _encounters.Remove(field, instance) is { } removed)
            Events.Add(new(MatchEventKind.DevelopmentRemoved, ActivePlayerIndex, field, Cards: [MatchCardFace.Face(removed)]));
        else
            return false;
        FinishDevelopmentEdit(before);
        return true;
    }

    private void FinishDevelopmentEdit(int before)
    {
        RefreshMovementRoutes();
        SaveSingleJournalStep(before, resumeEffects: false);
    }

    private void RefreshMovementRoutes()
    {
        if (Phase == TurnPhase.Move && LastRoll is int movement)
        {
            _destinations = _navigation.FindRoutes(ActivePlayer, movement);
            if (_destinations.Count == 0)
                Phase = TurnPhase.End;
        }
    }

    internal void StartInitialization()
    {
        if (Starting && !WaitingForRandom && !_resumeEffects)
            BeginEffects([new SelectStartingPlayerEffect()]);
    }

    internal void ConfigureRandom(bool intercept) => _dice.Intercept = _drawChoice.Intercept = intercept;

    internal void ResolveDraw(IReadOnlyList<int>? selected)
    {
        _drawChoice.Supply(selected, DrawOptions);
        ContinueEffects();
        RunPlans();
        AdvanceAutomatic();
    }

    internal void ResumeCheckpoint()
    {
        var resumeEffects = _resumeEffects;
        if (!resumeEffects && !_runningOpeningPlans)
            return;
        _resumeEffects = false;
        if (resumeEffects && !WaitingForRandom && Choice is null && Phase != TurnPhase.SpellReaction)
            ContinueEffects();
        RunPlans();
        AdvanceAutomatic();
    }

    internal void ResolveRoll(IReadOnlyList<int>? rolls)
    {
        var request = _dice.Pending ?? throw new InvalidOperationException("There is no pending roll.");
        _dice.Supply(rolls);
        if (request.Operation == DiceOperation.SpellDefense)
            CompleteSpellReaction(counter: false, resist: true);
        else
            ContinueEffects();
        RunPlans();
        AdvanceAutomatic();
    }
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
        var restricted = _participants.Restricted(ActivePlayerIndex, "take_turn");
        Phase = restricted ? TurnPhase.End : TurnPhase.Roll;
        if (!restricted)
            _effects.Begin(effects, null);
        Events.Add(new(MatchEventKind.TurnStarted, ActivePlayerIndex, ActivePlayer.SpaceId));
        JournalCheckpoint?.Invoke(Events.Count - 1, true);
        if (!restricted)
            ContinueEffects();
        RunPlans();
    }

    public void RollForMovement()
    {
        RequirePhase(TurnPhase.Roll);
        if (CurrentSpace.FixedMovement is int fixedMovement)
            ApplyMovementRoll(fixedMovement);
        else
            BeginEffects([new RollMovementEffect()]);
    }

    private void ApplyMovementRoll(int roll)
    {
        _destinations = _navigation.FindRoutes(ActivePlayer, roll);
        LastRoll = roll;
        Phase = _destinations.Count > 0 ? TurnPhase.Move : TurnPhase.End;
        Events.Add(new(MatchEventKind.Rolled, ActivePlayerIndex, Value: roll));
        JournalCheckpoint?.Invoke(Events.Count - 1, false);
    }

    public void MoveTo(string destination)
    {
        RequirePhase(TurnPhase.Move);
        if (!_destinations.TryGetValue(destination, out var path))
            throw new ArgumentException("The destination is outside the available routes.", nameof(destination));

        var beforeMove = Events.Count;
        PlacePlayer(ActivePlayerIndex, destination, path);
        _relocationTrail.Clear();
        _relocationTrail.Add(destination);
        _destinations.Clear();
        HasMoved = true;
        Phase = TurnPhase.Resolve;
        SaveSingleJournalStep(beforeMove, resumeEffects: false);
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
        BeginEffects(FieldEntryRules(space.Id).SelectMany(rule => rule.Effects).ToArray(),
            new FinishFieldEntry(space.Id));
    }

    private IEnumerable<FieldEntryRule> FieldEntryRules(string field) => ActivePlayer.Inventory
        .SelectMany(card => _cards[card.Id].FieldEntryRules!)
        .Concat(_playerDefinitions[ActivePlayerIndex].FieldEntryRules!)
        .Where(rule => rule.Fields.Contains(field) && ActivePlayer.Inventory.Count >= rule.MinimumInventory &&
            (rule.Alignment is null || rule.Alignment == ActivePlayer.Alignment));

    private void CompleteFieldEntry(BoardSpace space, bool won)
    {
        if (won || _endCurrentTurn)
            return;
        if (_cardsBeforeFieldEffects && space.Draw is null && _encounters.HasCards(space.Id))
        {
            _fieldInstructionsAfterCards = space.Id;
            OpenFieldEncounter(space);
        }
        else
            ResolveFieldInstructions(space);
    }

    private void ResolveFieldInstructions(BoardSpace space)
    {
        Phase = TurnPhase.Resolve;
        _preventFieldHealthLoss = FieldEntryRules(space.Id).Any(rule => rule.PreventHealthLoss);
        BeginEffects(_ignoreField ? Array.Empty<MatchEffect>() : space.Effects!, new FinishFieldInstructions(space.Id));
    }

    private void CompleteFieldInstructions(BoardSpace space, bool won)
    {
        _preventFieldHealthLoss = false;
        if (won || _endCurrentTurn || _arrival is not null)
            return;
        if (_cardsBeforeFieldEffects && space.Draw is null)
            CompleteEncounter();
        else
            OpenFieldEncounter(space);
    }

    public void MeetOtherPlayer() => MeetOtherPlayer(EncounterPlayers.FirstOrDefault(-1));

    public void MeetOtherPlayer(int index)
    {
        RequirePhase(TurnPhase.Resolve);
        if (!EncounterPlayers.Contains(index) || _playerContest is null)
            throw new InvalidOperationException("The other player cannot be encountered here.");

        _encounteredPlayer = index;
        var challenge = _combat.CreatePlayerChallenge(OtherPlayerIndex, mayRepeat: _playerDefinitions[ActivePlayerIndex].RepeatAttackExceptSpoils is not null);
        BeginEffects(new[] { challenge }, new FinishPlayerEncounter());
    }

    public void StealSpell() => StealSpell(EncounterPlayers.FirstOrDefault(CanStealSpellFrom, -1));

    public void StealSpell(int index)
    {
        if (!CanStealSpellFrom(index))
            throw new InvalidOperationException("A spell cannot be stolen now.");
        BeginEffects([new StealSpellEffect(index)]);
    }

    private void OpenFieldEncounter(BoardSpace space) =>
        BeginEffects([new DrawFieldCardsEffect(space.Id, Explore: true)]);

    private EffectStep DrawFieldCards(EffectFrame frame, DrawFieldCardsEffect draw)
    {
        var space = _spaces[draw.Field];
        int[]? selected = null;
        if (space.Draw is { } source && !_drawChoice.TryDraw(_decks[source.Deck], _encounters.MissingFieldCards(space),
            ActivePlayerIndex, space.Id, _effects, frame, out selected))
            return EffectStep.Suspend;

        var beforeDraw = Events.Count;
        if (draw.Explore)
        {
            if (_encounters.Open(space, selected))
                Phase = TurnPhase.Encounter;
            else
                CompleteEncounter();
        }
        else
        {
            _encounters.FillFieldSlots(space, revealed: false, selected);
            CompleteEncounter();
        }
        SaveSingleJournalStep(beforeDraw, resumeEffects: false);
        return EffectStep.Continue;
    }

    private void ResolveOrdinaryEncounter()
    {
        var (effects, group) = _encounters.OrdinaryEncounter();
        BeginEffects(effects, new FinishCardEncounter(group));
    }

    private void FinishCard(IReadOnlyList<DrawnCard> group, bool won, bool bypassCombat = false, bool ignored = false)
    {
        var before = Events.Count;
        if (!_encounters.FinishCard(group, ActivePlayerIndex, CurrentSpace.Id, LastChallenge, bypassCombat, ignored))
        {
            Phase = TurnPhase.End;
            return;
        }
        if (_endCurrentTurn && !won)
        {
            _endCurrentTurn = false;
            Phase = TurnPhase.End;
        }
        else if (!won && ((!ignored && group[0].Card.EndsEncounter) || _encounters.Count == 0))
        {
            if (Events.Count != before && _arrival is null)
            {
                _effects.Begin([new CompleteFieldEncounterEffect()], null);
                SaveSingleJournalStep(before, resumeEffects: true);
                ContinueEffects();
                return;
            }
            CompleteEncounter();
        }
        if (!won && _arrival is null)
            SaveSingleJournalStep(before, resumeEffects: false);
    }

    public bool CanSkipFieldFaceDown => !WaitingForRandom && Phase == TurnPhase.Resolve && Choice is null && !MustDiscard &&
        _playerDefinitions[ActivePlayerIndex].SkipFieldFaceDown;

    public void SkipFieldFaceDown()
    {
        RequirePhase(TurnPhase.Resolve);
        if (!CanSkipFieldFaceDown)
            throw new InvalidOperationException("This player must explore the field normally.");
        BeginEffects([new DrawFieldCardsEffect(CurrentSpace.Id, Explore: false)]);
    }

    private bool OfferEncounterAbility(DrawnCard drawn, int index)
    {
        var ability = _encounters.AbilitiesFor(drawn, _playerDefinitions[ActivePlayerIndex]).ElementAtOrDefault(index);
        if (ability is null)
            return false;

        if (!ability.Optional)
            UseEncounterAbility(drawn, ability);
        else if (_plans.UseEncounterAbility(ActivePlayerIndex, ability))
        {
            _effects.Push(new ResolveEncounterAbilityEffect(drawn, ability, true));
            JournalCheckpoint?.Invoke(Events.Count - 1, true);
            ContinueEffects();
        }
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
        else
            BeginEffects([new TryEncounterVictoryEffect(drawn, trial)]);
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
        _spells.Discard(ActivePlayerIndex, index, drawn);
        _effects.Begin([new RefillSpellReserveEffect(ActivePlayerIndex), .. drawn.Card.Effects!], null);
        Events.Add(new(MatchEventKind.Played, ActivePlayerIndex,
            Cards: [MatchCardFace.Front(drawn.Card) with { Instance = drawn.Instance }]));
        JournalCheckpoint?.Invoke(Events.Count - 1, true);
        ContinueEffects();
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
        CompleteSpellReaction(counter, resist, selectedCounter);
    }

    private void CompleteSpellReaction(bool counter, bool resist, DrawnCard? selectedCounter = null)
    {
        int? defenseRoll = null;
        if (resist)
        {
            if (!_spells.MayResist || _playerDefinitions[_spells.ReactionPlayer].SpellDefense is not { } trial)
                throw new InvalidOperationException("Spell defense is unavailable.");
            if (!_dice.TryRoll(DescribeSpellDefense(trial), out var rolls))
                return;
            defenseRoll = rolls.Sum();
        }
        var before = Events.Count;
        if (!_spells.ResolveReaction(ActivePlayerIndex, counter, defenseRoll, out var outcome, out var counterPlayer, selectedCounter))
        {
            SaveSingleJournalStep(before, resumeEffects: false);
            return;
        }
        Phase = _spellReturnPhase;
        RefreshMovementRoutes();
        var continuation = new List<MatchEffect>();
        if (_spells.MissingReserve(ActivePlayerIndex) > 0)
            continuation.Add(new RefillSpellReserveEffect(ActivePlayerIndex));
        if (counterPlayer is { } other && _spells.MissingReserve(other) > 0)
            continuation.Add(new RefillSpellReserveEffect(other));
        if (outcome is not null)
            continuation.Add(outcome);
        if (continuation.Count > 0)
            _effects.Begin(continuation, null);
        SaveSingleJournalStep(before, resumeEffects: continuation.Count > 0);
        if (continuation.Count > 0)
            ContinueEffects();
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
        if (WaitingForRandom)
            throw new InvalidOperationException("Resolve the pending random operation first.");
        var drawn = GetHandCard(index);
        if (!MustDiscard)
            throw new InvalidOperationException("The hand does not exceed its capacity.");

        _spells.Discard(ActivePlayerIndex, index, drawn);
    }

    public IEnumerable<CardOption> CompanionLifeOptions => TradeOptions("companion", "health");

    public void ExchangeCompanionForLife(int index) => ExchangeAvailableCard(index, "companion", "health");

    public IEnumerable<CardOption> EquipmentRecoveryOptions =>
        Phase == TurnPhase.Resolve && Choice is null && !MustDiscard
            ? _inventory.RecoveryOptions(ActivePlayerIndex, CurrentSpace.Id)
            : Enumerable.Empty<CardOption>();

    public void RecoverEquipment(int index)
    {
        if (WaitingForRandom || !EquipmentRecoveryOptions.Any(option => option.Index == index))
            throw new InvalidOperationException("The equipment cannot be recovered here.");
        var before = Events.Count;
        _inventory.Recover(ActivePlayerIndex, index);
        SaveSingleJournalStep(before, resumeEffects: false);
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
        if (WaitingForRandom || !AvailableInventoryTrades.Contains(trade) || !_inventory.TradeOptions(ActivePlayerIndex, trade).Any(card => card.Index == index))
            throw new InvalidOperationException("This inventory trade is unavailable.");
        var before = Events.Count;
        _inventory.ApplyInventoryTrade(ActivePlayerIndex, index, trade);
        SaveSingleJournalStep(before, resumeEffects: false);
    }

    public void EndTurn()
    {
        RequirePhase(TurnPhase.End);
        _participants.TickStatuses(ActivePlayerIndex);
        _participants.EndStatusActivationWindow();
        _effects.Begin([new AdvanceTurnEffect()], null);
        Events.Add(new(MatchEventKind.TurnEnded, ActivePlayerIndex));
        JournalCheckpoint?.Invoke(Events.Count - 1, true);
        ContinueEffects();
    }

    private void AdvanceTurn()
    {
        ActivePlayerIndex = NextPlayer(ActivePlayerIndex);
        if (ActivePlayerIndex == _firstPlayer)
            Round++;
        if (_skippedTurns[ActivePlayerIndex] > 0)
        {
            _skippedTurns[ActivePlayerIndex]--;
            _effects.Push(new ExpireSkippedTurnEffect());
            return;
        }

        _encounteredPlayer = null;
        LastRoll = null;
        _combat.LastResult = null;
        _dice.LastTableRoll = null;
        HasMoved = false;
        _extraMoves = 0;
        _fieldInstructionsAfterCards = null;
        _relocationTrail.Clear();
        Phase = TurnPhase.Handoff;

    }

    internal string CharacterName(int player) => _playerDefinitions[player].CharacterCard is { } card
        ? _cards[card].Name : _players[player].Name;

    internal MatchPerspective ViewFor(int viewer, bool reveal = false)
    {
        if (viewer < 0 || viewer >= _players.Count)
            throw new ArgumentOutOfRangeException(nameof(viewer));

        var playing = Phase is not (TurnPhase.Handoff or TurnPhase.Finished) &&
            (Phase != TurnPhase.SpellReaction || HasAcceptedReaction);
        var ownHand = playing && viewer == Controller;
        var players = _players.Select((state, player) => new MatchPlayerView(state,
            _playerDefinitions[player].CharacterCard is { } character ? MatchCardFace.Front(_cards[character]) : null,
            state.Inventory.Select(_participants.InventoryFace).ToArray(),
            _spells.Faces(player, reveal || ownHand && player == viewer))).ToArray();
        var decks = _deckDefinitions.Select(deck => new MatchDeckView(_decks[deck.Id].Status, deck.Name ?? deck.Id,
            deck.BackImage, !deck.ReturnDiscarded, _decks[deck.Id].DiscardFaces(reveal))).ToArray();
        return new MatchPerspective(viewer, ActivePlayerIndex, Controller, Round, Phase, players, decks,
            _encounters.VisibleStacks(reveal), playing && viewer == Controller && !MustDiscard ? Decision : null,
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
        if (WaitingForRandom || owner != Controller || Phase is TurnPhase.Handoff or TurnPhase.Finished ||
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
        if (viewer != Controller || Phase is TurnPhase.Handoff or TurnPhase.Finished)
            return;
        var before = Events.Count;
        _plans.Cancel(viewer, id);
        SaveSingleJournalStep(before, resumeEffects: false);
    }

    internal void Execute(MatchAction action)
    {
        action.Execute();
        RunPlans();
        AdvanceAutomatic();
    }

    internal void AdvanceAutomatic()
    {
        FinishDevelopmentExploration();
        while (!WaitingForRandom && Choice is null && !MustDiscard && Phase is TurnPhase.Resolve or TurnPhase.Encounter)
        {
            var actions = AvailableActions();
            if (actions is not [{ Kind: MatchIntent.Explore or MatchIntent.Encounter } only])
                return;
            only.Execute();
            FinishDevelopmentExploration();
            RunPlans();
        }
    }

    private void RunPlans()
    {
        Action? checkpoint = JournalCheckpoint is null ? null :
            () => JournalCheckpoint?.Invoke(Events.Count - 1, true);
        if (_runningOpeningPlans)
        {
            RunOpeningPlans(checkpoint);
            return;
        }
        if (WaitingForRandom)
            return;
        if (Phase == TurnPhase.SpellReaction && HasAcceptedReaction && !_spells.MustResist)
        {
            var owner = _spells.ReactionPlayer;
            _plans.Run(owner, _turnNumber, PlanWindow.CounterSpell,
                plan => plan.Offer.Target.Player == ActivePlayerIndex,
                plan => _spells.MayCounter && _spells.IndexOf(owner, (DrawnCard)plan.Source) >= 0,
                plan => ResolveSpellReaction(counter: true, resist: false, (DrawnCard)plan.Source),
                () => Phase == TurnPhase.SpellReaction && HasAcceptedReaction && _spells.ReactionPlayer == owner,
                checkpoint);
        }
        if (!_openingPlans || Choice is not null || MustDiscard || Phase == TurnPhase.SpellReaction)
            return;
        RunOpeningPlans(checkpoint);
    }

    private void RunOpeningPlans(Action? checkpoint)
    {
        var player = ActivePlayerIndex;
        _runningOpeningPlans = true;
        _plans.Run(player, _turnNumber, PlanWindow.TurnOpening, _ => true, Available, Apply,
            () => Phase == TurnPhase.Roll && Choice is null && !MustDiscard && !WaitingForRandom, checkpoint);
        _runningOpeningPlans = false;
        _openingPlans = false;

        int ItemSlot(PlannedAction plan) => Enumerable.Range(0, ActivePlayer.Inventory.Count)
            .FirstOrDefault(index => plan.Source is CardView source &&
                ActivePlayer.Inventory[index].Instance == source.Instance, -1);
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
        if (WaitingForRandom)
            return Array.Empty<MatchAction>();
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
        if (Starting || Phase != expected)
            throw new InvalidOperationException($"Expected {expected} phase, current phase is {Phase}.");
        if (MustDiscard)
            throw new InvalidOperationException("Discard excess cards before continuing.");
        if (Choice is not null || WaitingForRandom)
            throw new InvalidOperationException("Resolve the pending choice before continuing.");
    }

    private IEnumerable<BoardSpace> EventDestinations(string source) =>
        _navigation.EventDestinations(source, _players.Where((_, index) => index != ActivePlayerIndex));

    private bool CanUseFieldSpell(CardSetup card) =>
        (Phase == TurnPhase.Roll && !HasMoved && card.SpellTriggers?.Contains("turn_start") == true ||
            Phase == TurnPhase.Resolve && card.SpellTriggers?.Contains("after_movement") == true) &&
        _encounters.HasSpellTargets(card.HandTiming, EventDestinations);

    private bool CanPlay(CardSetup card) =>
        !WaitingForRandom && Choice is null && !_participants.Restricted(ActivePlayerIndex, "use_spells") &&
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
            [ExchangeInventoryEffect exchange] => _inventory.TradeOptions(subject, exchange.Sale)
                .Any(card => card.Index == exchange.Index),
            [ExecuteTradeEffect exchange] => _participants.TradeStats(subject, exchange.Trade) is not null,
            [CastSpellEffect { Target: int recipient }] => !_participants.Restricted(recipient, "targeted_spell"),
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
        if (_fieldInstructionsAfterCards is { } field)
        {
            _fieldInstructionsAfterCards = null;
            ResolveFieldInstructions(_spaces[field]);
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

    private void BeginEffects(IReadOnlyList<MatchEffect> effects, EffectCompletion? complete = null)
    {
        _effects.Begin(effects, complete);
        ContinueEffects();
    }

    private void ContinueEffects() => _effects.Run(JournalCheckpoint is null ? ExecuteEffect : ExecuteRecordedEffect, FinishEffects);

    private EffectStep ExecuteRecordedEffect(EffectFrame frame)
    {
        var before = Events.Count;
        var result = ExecuteEffect(frame);
        if (result == EffectStep.Continue && frame.Effect is ChangeStatEffect or HealEffect or TakeStockEffect or
            ApplyRollResultEffect or RollWithStatBonusEffect or RetryTableEffect or RollTableEffect or
            RollCombatDiceEffect or RollOpposingDiceEffect or ResolveOpposedRollEffect or ResolveCombatRollEffect or
            ShopEffect or LeaveInventoryEffect or ExchangeInventoryEffect or DropStatEffect or MoveInventoryEffect or
            DrawToHandEffect or DrawSpellChoiceEffect or HealPlayerEffect or RecruitSourceEffect or RelocatePlayerEffect or
            ResolveCombatVictoryEffect or TryCombatVictoryEffect or TradeEffect or ExecuteTradeEffect or DisplacePlayerEffect or
            StealSpellEffect or ExpireSkippedTurnEffect or ContinueInventoryLossEffect or TakeSpoilsEffect or TakePlayerHealthEffect or
            ChallengeEffect or TryEncounterVictoryEffect or ApplyCombatVictoryTrialEffect)
            SaveSingleJournalStep(before, resumeEffects: true);
        if (result == EffectStep.Suspend &&
            (frame.Effect is CastSpellEffect && Phase == TurnPhase.SpellReaction ||
            frame.Effect is DrawSpellChoiceEffect or DisplacePlayerEffect && Choice is not null))
            SaveSingleJournalStep(before, resumeEffects: false);
        return result;
    }

    private void SaveSingleJournalStep(int before, bool resumeEffects)
    {
        if (Events.Count == before + 1)
            JournalCheckpoint?.Invoke(before, resumeEffects);
    }

    private EffectStep ExecuteEffect(EffectFrame frame)
    {
        var target = frame.Target;
        var subject = target.Player ?? ActivePlayerIndex;
        switch (frame.Effect)
        {
            case SelectStartingPlayerEffect:
                if (!_drawChoice.TrySelect(DescribeFirstPlayer(),
                    _effects, frame, out var firstPlayer))
                    return EffectStep.Suspend;
                ActivePlayerIndex = _firstPlayer = firstPlayer is [var seat] ? seat : _random.Next(_players.Count);
                var seats = Enumerable.Range(0, _players.Count).ToArray();
                _effects.Push([.. seats.Select(player => new DealStartingSpellsEffect(player)),
                    .. seats.Select(player => new RefillSpellReserveEffect(player)), new FinishStartupEffect()]);
                break;
            case DealStartingSpellsEffect deal:
                if (_spells.StartingSpellDraw(deal.Player) is { } startingDraw)
                    _effects.Push(startingDraw, target with { Player = deal.Player });
                break;
            case FinishStartupEffect:
                Starting = false;
                break;
            case ExploreDevelopmentFieldEffect:
                ResolveSpace();
                return EffectStep.Suspend;
            case AdvanceTurnEffect:
                AdvanceTurn();
                break;
            case ExpireSkippedTurnEffect:
                if (_plans.ExpireNextOpening(ActivePlayerIndex, _turnNumber + 1))
                    _effects.Push(frame.Effect);
                else
                {
                    _participants.TickStatuses(ActivePlayerIndex);
                    _effects.Push(new AdvanceTurnEffect());
                }
                break;
            case ChangeStatEffect change:
                var index = change.OtherPlayer ? OtherPlayerIndex : subject;
                if (change is { Stat: "health", Amount: < 0 } &&
                    _combat.OfferHealthLossReaction(_effects, target, index, change))
                    break;
                if (!_preventFieldHealthLoss || index != ActivePlayerIndex || change is not { Stat: "health", Amount: < 0, OtherPlayer: false })
                    _participants.ChangeStat(index, change.Stat, change.Amount);
                break;
            case DrawFieldCardsEffect drawField:
                return DrawFieldCards(frame, drawField);
            case StealSpellEffect theft:
                if (!_drawChoice.TrySelect(DescribeTheft(theft),
                    _effects, frame, out var stolen))
                    return EffectStep.Suspend;
                _spells.Steal(ActivePlayerIndex, theft.OtherPlayer, stolen);
                Phase = TurnPhase.End;
                _effects.Push(new RefillSpellReserveEffect(theft.OtherPlayer), target);
                break;
            case DrawHandEffect or OfferSpellEffect or DrawSpellChoiceEffect or DrawToHandEffect or RefillSpellReserveEffect or KeepSpellEffect:
                return _spells.Execute(frame, _effects, subject);
            case ChallengeEffect or ResolveCombatVictoryEffect or TryCombatVictoryEffect or ApplyCombatBonusesEffect
                or ApplyCombatVictoryTrialEffect
                or CombatLossReactionEffect or CancelCombatLossEffect or FinishCombatLossEffect
                or ResolveCombatRollEffect or ResolveOpposedRollEffect or PlayerSpoilsEffect or TakeSpoilsEffect
                or RollCombatDiceEffect or RollOpposingDiceEffect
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
                    _playerDefinitions[ActivePlayerIndex], CurrentSpace.Id, _inventory.LossPending, subject);
            case RollMovementEffect:
                if (!_dice.TryRoll(DescribeMovementRoll(),
                    _effects, frame, out var movementDice))
                    return EffectStep.Suspend;
                ApplyMovementRoll(movementDice[0]);
                break;
            case TryEncounterVictoryEffect attempt:
                if (!_dice.TryRoll(DescribeEncounterTrial(attempt), _effects, frame, out var victoryDice))
                    return EffectStep.Suspend;
                var succeeded = _dice.Succeeds(attempt.Trial, victoryDice.Sum(),
                    range => _encounters.MatchesTrialRange(attempt.Drawn, range));
                _effects.Push(new ApplyEncounterVictoryEffect(attempt.Drawn, succeeded), target);
                break;
            case ApplyEncounterVictoryEffect outcome:
                if (outcome.Succeeded)
                    FinishCard([outcome.Drawn], won: false, bypassCombat: true);
                else
                    ResolveOrdinaryEncounter();
                return EffectStep.Suspend;
            case CompleteFieldEncounterEffect:
                CompleteEncounter();
                return EffectStep.Suspend;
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
                if (!_dice.TryRoll(DescribeDisplacement(displacement), _effects, frame, out var displacementDice) ||
                    OfferDisplacement(target, displacement, displacementDice.Sum()))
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

    private void FinishEffects(bool won, EffectCompletion? complete)
    {
        var before = Events.Count;
        switch (complete)
        {
            case FinishFieldEntry entry:
                CompleteFieldEntry(_spaces[entry.Field], won);
                break;
            case FinishFieldInstructions instructions:
                CompleteFieldInstructions(_spaces[instructions.Field], won);
                break;
            case FinishCardEncounter card:
                FinishCard(card.Group, won);
                break;
            case FinishPlayerEncounter:
                Phase = TurnPhase.End;
                break;
            case ClearArrivalOrigin:
                _arrivalOrigin = null;
                break;
            case null:
                break;
            default:
                throw new InvalidOperationException("Unknown effect completion.");
        }
        if (_arrival is { } arrival)
        {
            // The card may be collected before the move. The pending arrival
            // lets the restored effect sequence finish the move independently.
            if (complete is FinishCardEncounter)
                SaveSingleJournalStep(before, resumeEffects: true);
            _arrival = null;
            _encounters.Clear();
            _fieldInstructionsAfterCards = null;
            var origin = CurrentSpace;
            var beforeArrival = Events.Count;
            PlacePlayer(ActivePlayerIndex, arrival.Destination);
            _relocationTrail.Add(arrival.Destination);
            Phase = arrival.ExploreOnArrival ? TurnPhase.Resolve : TurnPhase.End;
            if (arrival.OnArrival is { Count: > 0 } effects)
            {
                _arrivalOrigin = origin;
                _effects.Begin(effects, new ClearArrivalOrigin());
                SaveSingleJournalStep(beforeArrival, resumeEffects: true);
                ContinueEffects();
            }
            else
                SaveSingleJournalStep(beforeArrival, resumeEffects: false);
        }
        else if (won)
        {
            Phase = TurnPhase.Finished;
            SaveSingleJournalStep(before, resumeEffects: false);
        }
        else if (_endCurrentTurn)
        {
            _endCurrentTurn = false;
            Phase = TurnPhase.End;
        }
    }

    private bool OfferDisplacement(EffectTarget target, DisplacePlayerEffect effect, int roll)
    {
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
