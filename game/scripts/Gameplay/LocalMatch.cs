#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

public enum TurnPhase { Handoff, Roll, Move, Resolve, Encounter, End, Finished, SpellReaction }

public sealed record PlayerState(
    string Name, string SpaceId, int Progress, IReadOnlyDictionary<string, int> Stats, IReadOnlyList<CardView> Inventory,
    string? Alignment, string? Marker = null);
public enum ChallengeOutcome { Success, Failure, Tie }

public sealed record ChallengeResult(
    string Stat, int Roll, long Total, int? OpponentRoll, long Target, ChallengeOutcome Outcome);
public sealed record ChoiceOption(int Index, string Label);

public sealed partial class LocalMatch
{
    public const int MinimumPlayers = 2;
    public const int MaximumPlayers = 6;

    private readonly Dictionary<string, BoardSpace> _spaces;
    private readonly Dictionary<string, CardSetup> _cards;
    private readonly PlayerState[] _players;
    private readonly LocalPlayer[] _playerDefinitions;
    private readonly IReadOnlyDictionary<string, int>[] _initialStats;
    private readonly List<DrawnCard>[] _hands;
    private readonly bool[] _started;
    private readonly int[] _skippedTurns;
    private readonly Dictionary<string, TimedStatusEffect>[] _statuses;
    private readonly HashSet<string> _activatedThisTurn = new();
    private int? _encounteredPlayer;
    private int _reactionPlayer;
    private readonly Dictionary<string, MatchDeck> _decks;
    private readonly Dictionary<string, List<DrawnCard>> _fieldCards = new(StringComparer.Ordinal);
    private readonly Queue<DrawnCard> _encounter = new();
    private readonly MatchRules _rules;
    private readonly bool _cardsBeforeFieldEffects;
    private readonly PlayerContestSetup? _playerContest;
    private readonly CardSetup? _alignmentMarker;
    private readonly Func<int> _rollDie;
    private readonly Func<int, int> _rollCustomDie;
    private readonly Random _random;
    private CardView? _selectedCard;
    private int? _selectedPlayer;
    private readonly Stack<(MatchEffect Effect, CardView? Selected, int? Player)> _pendingEffects = new();
    private Action<bool>? _completeEffects;
    private ChooseEffect? _choice;
    private bool _endCurrentTurn;
    private bool _ignoreField;
    private bool _preventFieldHealthLoss;
    private bool? _combatLossCancelled;
    private bool _inventoryLossPending;
    private bool _inventoryLossCancelled;
    private CastSpellEffect? _pendingSpell;
    private TurnPhase _spellReturnPhase;
    private HashSet<string> _destinations = new(StringComparer.Ordinal);
    private readonly HashSet<string> _relocationTrail = new(StringComparer.Ordinal);
    private RelocateToEffect? _arrival;
    private BoardSpace? _arrivalOrigin;
    private Action? _afterFieldCards;
    private int _extraMoves;

    public LocalMatch(MatchSetup setup, Func<int> rollDie, Random? deckRandom = null, Func<int, int>? rollCustomDie = null)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(rollDie);
        if (setup.Players is not { Count: >= MinimumPlayers and <= MaximumPlayers } || setup.Spaces is not { Count: > 0 } ||
            setup.FirstPlayer < 0 || setup.FirstPlayer >= setup.Players.Count || setup.ProgressGoal < 1)
            throw new ArgumentException("Expected two to six players, a valid first player and a positive goal.", nameof(setup));

        _skippedTurns = new int[setup.Players.Count];
        _statuses = setup.Players.Select(_ => new Dictionary<string, TimedStatusEffect>()).ToArray();
        _rules = new MatchRules(setup);
        _cardsBeforeFieldEffects = setup.CardsBeforeFieldEffects;
        _playerContest = _rules.FreezePlayerContest(setup.PlayerContest);
        var cards = new Dictionary<string, CardSetup>(StringComparer.Ordinal);
        foreach (var card in setup.Cards ?? Array.Empty<CardSetup>())
        {
            if (card is null || string.IsNullOrWhiteSpace(card.Id) || string.IsNullOrWhiteSpace(card.Name) ||
                !Enum.IsDefined(card.HandTiming) || card.ResolutionOrder is < 0 or > 6 ||
                (card.Collect && (card.RemainOnField || card.RemainUnlessWon)) ||
                (card.RemainUnlessWon && card.Effects is not [ChallengeEffect { IsCombat: true }]) ||
                card.Stock < 0 || (card.Stock > 0 && !card.RemainOnField) ||
                card.AutomaticVictories?.Any(string.IsNullOrWhiteSpace) == true)
                throw new ArgumentException("Each card needs an ID, a name and supported timing.", nameof(setup));

            if (card.Stock > 0)
                _rules.RequireStat(card.StockStat);
            cards.Add(card.Id, card with
            {
                OwnedBonuses = (card.OwnedBonuses ?? new Dictionary<string, int>()).ToDictionary(
                    pair => _rules.RequireStat(pair.Key).Id, pair => pair.Value),
                CombatOptions = card.CombatOptions?.Select(option => option with
                {
                    Stat = _rules.RequireStat(option.Stat).Id,
                    Bonuses = Array.AsReadOnly(option.Bonuses.ToArray())
                }).ToArray(),
                InventoryTrades = _rules.FreezeTrades(card.InventoryTrades),
                Effects = _rules.FreezeEffects(card.Effects),
                CombatLossRules = card.CombatLossRules?.Select(rule =>
                {
                    if (rule.Stat != null)
                        _rules.RequireStat(rule.Stat);
                    if (!rule.Effects.All(MatchRules.SupportsPlayerTarget))
                        throw new ArgumentException("Unsupported action in a combat loss reaction.");
                    return rule with { Effects = _rules.FreezeEffects(rule.Effects, combatLoss: true) };
                }).ToArray(),
                Requirements = _rules.FreezeRequirements(card.Requirements),
                FieldEntryRules = FreezeFieldRules(card.FieldEntryRules),
                CardLossRules = FreezeFieldRules(card.CardLossRules, allowAnyField: true),
                AutomaticVictories = card.AutomaticVictories?.ToArray()
            });
        }

        var random = deckRandom ?? Random.Shared;
        _random = random;
        _rollCustomDie = rollCustomDie ?? (sides => Random.Shared.Next(1, sides + 1));
        _cards = cards;
        if (setup.AlignmentMarker is { } alignmentMarker)
            _alignmentMarker = cards.TryGetValue(alignmentMarker, out var marker) &&
                marker.GoodAlignmentSide is "front" or "reverse"
                ? marker : throw new ArgumentException("An alignment marker needs a supported good side.", nameof(setup));
        _decks = _rules.Decks.ToDictionary(
            deck => deck.Id,
            deck => new MatchDeck(deck, deck.Cards.Select(id => GetDeckCard(cards, deck, id))
                .ToArray(), random),
            StringComparer.Ordinal);

        _spaces = new Dictionary<string, BoardSpace>(StringComparer.Ordinal);
        foreach (var space in setup.Spaces)
        {
            if (space is null || string.IsNullOrWhiteSpace(space.Id) ||
                string.IsNullOrWhiteSpace(space.Name) || space.ProgressReward < 0 || space.Links is null)
                throw new ArgumentException("Each space needs an ID, a name, links and a nonnegative reward.", nameof(setup));

            if (space.Draw is { } draw)
                _rules.ValidateDraw(draw.Deck, draw.Slots, isPrivate: false);
            _fieldCards.Add(space.Id, new List<DrawnCard>());

            _spaces.Add(space.Id, space with
            {
                Links = Array.AsReadOnly(space.Links.Select(link =>
                {
                    if (link is null)
                        throw new ArgumentException("A board link cannot be empty.", nameof(setup));

                    return link with
                    {
                        Requirements = _rules.FreezeRequirements(link.Requirements),
                        RequiredCards = FreezeRequiredCards(link.RequiredCards, cards)
                    };
                }).ToArray()),
                Effects = _rules.FreezeEffects(space.Effects),
                FinishRequirements = _rules.FreezeRequirements(space.FinishRequirements),
                FinishCards = FreezeRequiredCards(space.FinishCards, cards)
            });
        }

        if (_spaces.Values.SelectMany(space => space.Links).Any(link => link is null ||
            string.IsNullOrWhiteSpace(link.Direction) || string.IsNullOrWhiteSpace(link.Destination) ||
            (link.ContinueAs is not null && string.IsNullOrWhiteSpace(link.ContinueAs)) ||
            link.Roll is < 1 or > 4 || link.Kind is not ("path" or "wrap") ||
            (link.Kind == "wrap" && link.Roll is null) || !_spaces.ContainsKey(link.Destination)))
            throw new ArgumentException("Every link needs a direction and an existing destination.", nameof(setup));

        if (setup.Players.Any(player => player is null || string.IsNullOrWhiteSpace(player.Name) ||
            string.IsNullOrWhiteSpace(player.StartSpace) || !_spaces.ContainsKey(player.StartSpace)))
            throw new ArgumentException("Each player needs a name and a valid starting space.", nameof(setup));

        _playerDefinitions = setup.Players.Select(player => player with
        {
            InventoryTrades = _rules.FreezeTrades(player.InventoryTrades),
            SetupEffects = _rules.FreezeEffects(player.SetupEffects),
            TurnStartEffects = _rules.FreezeEffects(player.TurnStartEffects),
            InitialCards = FreezeRequiredCards(player.InitialCards, cards),
            FieldEntryRules = FreezeFieldRules(player.FieldEntryRules),
            CardLossRules = FreezeFieldRules(player.CardLossRules, allowAnyField: true)
        }).ToArray();
        _initialStats = _playerDefinitions.Select(player => _rules.GetInitialStats(player.InitialStats)).ToArray();
        if (_playerDefinitions.Any(player => player.CombatRollRule is { } rule && (rule.Count is < 1 or > 20 ||
            rule.Choice is not ("highest" or "lowest" or "chosen") ||
            (rule.Stat is not null && !_initialStats[0].ContainsKey(rule.Stat)))))
            throw new ArgumentException("A combat roll ability must reference an existing stat.", nameof(setup));
        if (cards.Values.SelectMany(card => card.FieldEntryRules!.Concat(card.CardLossRules!)).Concat(
                _playerDefinitions.SelectMany(player => player.FieldEntryRules!.Concat(player.CardLossRules!)))
            .SelectMany(rule => rule.Fields).Any(field => !_spaces.ContainsKey(field)))
            throw new ArgumentException("A field rule must reference known fields.", nameof(setup));
        _players = _playerDefinitions.Select((player, index) =>
            new PlayerState(player.Name, player.StartSpace, 0, _initialStats[index],
                Array.AsReadOnly(player.InitialCards!.Select(id => ToCardView(cards[id])).ToArray()),
                player.Alignment)).ToArray();
        for (var player = 0; player < _players.Length; player++)
            foreach (var card in _players[player].Inventory)
                ApplyOwnedBonuses(player, _cards[card.Id], 1);
        _hands = _players.Select(_ => new List<DrawnCard>()).ToArray();
        _started = new bool[_players.Length];
        InitializeCharacterRules(setup.SpellDeck);
        Players = Array.AsReadOnly(_players);
        _rollDie = rollDie;
        ProgressGoal = setup.ProgressGoal;
        ActivePlayerIndex = setup.FirstPlayer;
    }

    public IReadOnlyList<PlayerState> Players { get; }
    public int ProgressGoal { get; }
    public int ActivePlayerIndex { get; private set; }
    public PlayerState ActivePlayer => _players[ActivePlayerIndex];
    public BoardSpace CurrentSpace => _spaces[ActivePlayer.SpaceId];
    public TurnPhase Phase { get; private set; } = TurnPhase.Handoff;
    public int? LastRoll { get; private set; }
    public bool HasMoved { get; private set; }
    public IEnumerable<int> EncounterPlayers =>
        Phase == TurnPhase.Resolve && _choice is null && !MustDiscard && _playerContest is not null &&
        !Restricted(ActivePlayerIndex, "player_encounter")
            ? Enumerable.Range(0, _players.Length).Where(index => index != ActivePlayerIndex &&
                !Restricted(index, "player_encounter") && _players[index].SpaceId == ActivePlayer.SpaceId)
            : Enumerable.Empty<int>();
    public bool CanMeetOtherPlayer => EncounterPlayers.Any();
    public bool CanStealSpell => EncounterPlayers.Any(CanStealSpellFrom);
    public bool CanStealSpellFrom(int index) => EncounterPlayers.Contains(index) &&
        _playerDefinitions[ActivePlayerIndex].SpellTheftCount > 0 && _hands[index].Count > 0 && HasSpellSpace();
    public string ReactionPlayer => _players[_reactionPlayer].Name;
    public bool HasAcceptedReaction { get; private set; }
    public bool MayCounter => Phase == TurnPhase.SpellReaction && HasAcceptedReaction &&
        !Restricted(_reactionPlayer, "use_spells") &&
        _hands[_reactionPlayer].Any(card => card.Card.HandTiming == HandTiming.CounterSpell);
    public bool MayResistSpell => Phase == TurnPhase.SpellReaction && HasAcceptedReaction &&
        !_triedSpellDefense && _pendingSpell?.Target == _reactionPlayer &&
        _playerDefinitions[_reactionPlayer].SpellDefense is not null;
    public int? SpellDefenseRoll => _triedSpellDefense ? LastTableRoll : null;
    private bool _triedSpellDefense;
    public PlayerState? Winner => Phase == TurnPhase.Finished ? ActivePlayer : null;
    public ChallengeResult? LastChallenge { get; private set; }
    public int? LastTableRoll { get; private set; }
    public string? ChoicePrompt => _choice?.Prompt;
    public bool CanSkipChoice => _choice is { Optional: true };
    public IEnumerable<ChoiceOption> ChoiceOptions => _choice is { } choice
        ? choice.Options.Select((option, index) => (Option: option, Index: index))
            .Where(entry => IsAvailable(entry.Option))
            .Select(entry => new ChoiceOption(entry.Index, entry.Option.Label))
        : Array.Empty<ChoiceOption>();
    public int? HandCapacity => IsTurnVisible ? _rules.HandCapacity(ActivePlayer.Stats) : null;
    public bool MustDiscard => HandCapacity is int capacity && ActiveHand.Count > capacity;
    public IEnumerable<ChoiceOption> SaleOptions => TradeOptions("item", "gold");

    public IEnumerable<InventoryTradeEffect> AvailableInventoryTrades
    {
        get
        {
            if (_choice is not null || MustDiscard || Phase is not (TurnPhase.Roll or TurnPhase.Resolve or TurnPhase.End))
                return Array.Empty<InventoryTradeEffect>();
            var trades = _playerDefinitions[ActivePlayerIndex].InventoryTrades!;
            return (Phase == TurnPhase.Resolve ? trades : trades.Concat(
                ActivePlayer.Inventory.SelectMany(card => _cards[card.Id].InventoryTrades!)))
                .Distinct().Where(trade => EligibleCards(trade.Resource).Any());
        }
    }

    private IEnumerable<ChoiceOption> EligibleCards(string resource) =>
        ActivePlayer.Inventory.Select((card, index) => (Card: _cards[card.Id], Index: index))
            .Where(entry => resource == "companion" ? entry.Card.IsCompanion : entry.Card.CanSell)
            .Select(entry => new ChoiceOption(entry.Index, entry.Card.Name));

    private IEnumerable<ChoiceOption> TradeOptions(string resource, string stat) =>
        AvailableInventoryTrades.Any(trade => trade.Resource == resource && trade.Stat == stat)
            ? EligibleCards(resource) : Array.Empty<ChoiceOption>();

    public IEnumerable<DeckStatus> Decks => _decks.Values.Select(deck => deck.Status);
    public IReadOnlyList<HandCardView> VisibleHand => IsTurnVisible
        ? ActiveHand.Select(drawn => new HandCardView(
            drawn.Card.Name, drawn.Card.Description, !MustDiscard && CanPlay(drawn.Card))).ToArray()
        : Array.Empty<HandCardView>();
    public CardView? NextEncounter => Phase == TurnPhase.Encounter && _encounter.TryPeek(out var next)
        ? ToCardView(next.Card)
        : null;
    public int EncounterCount => Phase == TurnPhase.Encounter ? _encounter.Count : 0;
    public IEnumerable<CardView> OtherEncounterCards => Phase == TurnPhase.Encounter
        ? _encounter.Skip(1).Select(drawn => ToCardView(drawn.Card))
        : Array.Empty<CardView>();

    private bool IsTurnVisible => Phase is not (TurnPhase.Handoff or TurnPhase.Finished or TurnPhase.SpellReaction);
    private int OtherPlayerIndex => _encounteredPlayer ?? NextPlayer(ActivePlayerIndex);
    private int NextPlayer(int index) => (index + 1) % _players.Length;
    private List<DrawnCard> ActiveHand => _hands[ActivePlayerIndex];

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

    private static CardView ToCardView(CardSetup card) => new(card.Id, card.Name, card.Description);

    private static IReadOnlyList<string> FreezeRequiredCards(
        IReadOnlyList<string>? required, Dictionary<string, CardSetup> cards)
    {
        var copy = required?.ToArray() ?? Array.Empty<string>();
        if (copy.Any(id => id is null || !cards.TryGetValue(id, out var card) || !card.Collect))
            throw new ArgumentException("Card requirements must reference collectible cards.");

        return Array.AsReadOnly(copy);
    }

    private static CardSetup GetDeckCard(Dictionary<string, CardSetup> cards, DeckSetup deck, string id)
    {
        if (id is null || !cards.TryGetValue(id, out var card))
            throw new ArgumentException($"Unknown card '{id}' in deck '{deck.Id}'.");
        if (deck.IsPrivate && card.Collect)
            throw new ArgumentException($"Card '{id}' cannot be collected from a private deck.");

        return card;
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
        if (Restricted(ActivePlayerIndex, "take_turn"))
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
        var roll = CurrentSpace.FixedMovement ?? RollDie();

        _destinations = FindDestinations(ActivePlayerIndex, roll);
        LastRoll = roll;
        Phase = _destinations.Count > 0 ? TurnPhase.Move : TurnPhase.End;
    }

    private HashSet<string> FindDestinations(int player, int roll)
    {
        var origin = _spaces[_players[player].SpaceId];
        if (origin.Links.Any(link => link.Roll.HasValue))
        {
            if (roll == 5)
                return new HashSet<string>(StringComparer.Ordinal) { origin.Id };
            return AvailableLinks(origin, player)
                .Where(link => link.Roll == roll || roll == 6 && link.Roll.HasValue)
                .Select(link => link.Destination).ToHashSet(StringComparer.Ordinal);
        }

        var steps = AvailableLinks(origin, player).Where(link => !link.Roll.HasValue)
            .Select(link => (link.Destination, Direction: link.ContinueAs ?? link.Direction))
            .ToHashSet();
        for (var step = 1; step < roll && steps.Count > 0; step++)
        {
            steps = steps
                .SelectMany(previous => AvailableLinks(_spaces[previous.Destination], player)
                    .Where(link => link.Roll is null && link.Direction == previous.Direction))
                .Select(link => (link.Destination, Direction: link.ContinueAs ?? link.Direction))
                .ToHashSet();
        }

        return steps.Select(step => step.Destination).ToHashSet(StringComparer.Ordinal);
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
        _players[player] = _players[player] with { SpaceId = destination };
    }

    public void ResolveSpace()
    {
        RequirePhase(TurnPhase.Resolve);
        var space = CurrentSpace;
        var progress = (int)Math.Min(ProgressGoal, (long)ActivePlayer.Progress + space.ProgressReward);
        _players[ActivePlayerIndex] = ActivePlayer with { Progress = progress };
        _ignoreField = false;
        BeginEffects(EntryRules().SelectMany(rule => rule.Effects).ToArray(), preempted =>
        {
            if (preempted || _endCurrentTurn)
                return;
            if (_cardsBeforeFieldEffects && space.Draw is null && _fieldCards[space.Id].Count > 0)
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
        if (!EncounterPlayers.Contains(index) || _playerContest is not { } contest)
            throw new InvalidOperationException("The other player cannot be encountered here.");

        _encounteredPlayer = index;
        var challenge = CreatePlayerChallenge(contest, mayRepeat: _playerDefinitions[ActivePlayerIndex].RepeatAttackExceptSpoils is not null);
        BeginEffects(new[] { challenge }, _ => Phase = TurnPhase.End);
    }

    private ChallengeEffect CreatePlayerChallenge(PlayerContestSetup contest, bool mayRepeat)
    {
        var success = contest.ChooseSpoils ? new MatchEffect[] { new PlayerSpoilsEffect(true, mayRepeat, contest.Stat) } : contest.OnSuccess;
        var failure = contest.ChooseSpoils ? new MatchEffect[] { new PlayerSpoilsEffect(false, false, contest.Stat) } : contest.OnFailure;
        return new ChallengeEffect(contest.Stat, _players[OtherPlayerIndex].Stats[contest.Stat],
            success, failure, RollAgainst: true, OnTie: contest.OnTie, IsCombat: contest.ChooseSpoils,
            PlayerOpponent: contest.ChooseSpoils);
    }

    public void StealSpell() => StealSpell(EncounterPlayers.FirstOrDefault(CanStealSpellFrom, -1));

    public void StealSpell(int index)
    {
        if (!CanStealSpellFrom(index))
            throw new InvalidOperationException("A spell cannot be stolen now.");
        var otherHand = _hands[index];
        var amount = _playerDefinitions[ActivePlayerIndex].SpellTheftCount;
        while (amount-- > 0 && otherHand.Count > 0 && HasSpellSpace())
        {
            var cardIndex = _random.Next(otherHand.Count);
            ActiveHand.Add(otherHand[cardIndex]);
            otherHand.RemoveAt(cardIndex);
        }
        RefillSpellReserve(index);
        Phase = TurnPhase.End;
    }

    private void OpenFieldEncounter(BoardSpace space)
    {
        _encounter.Clear();
        var fieldCards = _fieldCards[space.Id];
        FillFieldSlots(space);
        if (fieldCards.Count > 0)
        {
            foreach (var drawn in fieldCards.OrderBy(drawn => drawn.Card.ResolutionOrder))
            {
                drawn.Revealed = true;
                _encounter.Enqueue(drawn);
            }
            Phase = TurnPhase.Encounter;
            return;
        }

        CompleteEncounter();
    }

    public void ResolveEncounter()
    {
        RequirePhase(TurnPhase.Encounter);
        if (!ResolveAutomaticVictories() && !OfferEncounterAbility(_encounter.Peek()))
            ResolveOrdinaryEncounter();
    }

    private void ResolveOrdinaryEncounter()
    {
        var drawn = _encounter.Peek();
        var effects = drawn.Card.Effects!;
        var group = new[] { drawn };
        if (drawn.Card.RemainUnlessWon && effects is [ChallengeEffect first])
        {
            group = _encounter.TakeWhile(card => card.Card.ResolutionOrder == drawn.Card.ResolutionOrder &&
                card.Card.RemainUnlessWon && card.Card.Effects is [ChallengeEffect next] && next.Stat == first.Stat)
                .ToArray();
            if (group.Length > 1)
            {
                var others = group.Skip(1).Select(card => (ChallengeEffect)card.Card.Effects![0]).ToArray();
                effects = new[] { first with
                {
                    Target = first.Target + others.Sum(challenge => challenge.Target),
                    AdditionalOpponents = others.Select(challenge => challenge.Opponent!).ToArray()
                }};
            }
        }
        BeginEffects(effects, won => FinishCard(group, won));
    }

    private void FinishCard(IReadOnlyList<DrawnCard> group, bool won, bool bypassCombat = false, bool ignored = false)
    {
        var drawn = group[0];
        foreach (var _ in group)
            _encounter.Dequeue();
        if (!bypassCombat && drawn.Card.RemainUnlessWon && LastChallenge?.Outcome != ChallengeOutcome.Success)
        {
            Phase = TurnPhase.End;
            return;
        }
        if (!(drawn.Card.IsCompanion && Restricted(ActivePlayerIndex, "own_companions")) &&
            ((!drawn.Card.RemainOnField || drawn.Recruited ||
            (drawn.Card.Stock > 0 && drawn.Stock == 0)) && !(ignored && drawn.Card.RemainUnlessWon)))
        {
            foreach (var resolved in group)
                _fieldCards[CurrentSpace.Id].Remove(resolved);
            if (drawn.Card.Collect || drawn.Recruited)
            {
                var view = ToCardView(drawn.Card);
                _players[ActivePlayerIndex] = ActivePlayer with
                {
                    Inventory = Array.AsReadOnly(ActivePlayer.Inventory.Append(view).ToArray())
                };
                ApplyOwnedBonuses(ActivePlayerIndex, drawn.Card, 1);
            }
            else
            {
                foreach (var resolved in group)
                    resolved.Deck?.Discard(resolved.Card);
            }
        }
        if (_endCurrentTurn && !won)
        {
            _endCurrentTurn = false;
            Phase = TurnPhase.End;
            return;
        }
        if (!won && ((!ignored && drawn.Card.EndsEncounter) || _encounter.Count == 0))
            CompleteEncounter();
    }

    public void PlayHandCard(int index)
    {
        var drawn = GetHandCard(index);
        if (MustDiscard || !CanPlay(drawn.Card))
            throw new InvalidOperationException("The card is unavailable at this time.");

        if (OfferSpellTargets(drawn))
            return;
        DiscardHandCardAt(index, drawn);
        RefillSpellReserve(ActivePlayerIndex);
        BeginEffects(drawn.Card.Effects!);
    }

    public void AcceptSpellReaction()
    {
        RequirePhase(TurnPhase.SpellReaction);
        HasAcceptedReaction = true;
    }

    public void ResolveSpellReaction(bool counter) => ResolveSpellReaction(counter, resist: false);

    public void TryResistSpell() => ResolveSpellReaction(counter: false, resist: true);

    private void ResolveSpellReaction(bool counter, bool resist)
    {
        RequirePhase(TurnPhase.SpellReaction);
        if (!HasAcceptedReaction || _pendingSpell is not { } spell || counter && !MayCounter || resist && !MayResistSpell)
            throw new InvalidOperationException("The spell reaction is unavailable.");
        var resisted = false;
        if (resist)
        {
            _triedSpellDefense = true;
            resisted = Succeeds(_playerDefinitions[_reactionPlayer].SpellDefense!);
            if (!resisted)
                return;
        }
        int? counterPlayer = null;
        if (counter)
        {
            counterPlayer = _reactionPlayer;
            var hand = _hands[_reactionPlayer];
            var reaction = hand.First(card => card.Card.HandTiming == HandTiming.CounterSpell);
            reaction.Deck!.Discard(reaction.Card);
            hand.Remove(reaction);
        }
        else if (!resisted && NextPlayer(_reactionPlayer) != ActivePlayerIndex)
        {
            _reactionPlayer = NextPlayer(_reactionPlayer);
            HasAcceptedReaction = false;
            return;
        }

        _pendingSpell = null;
        HasAcceptedReaction = false;
        Phase = _spellReturnPhase;
        spell.Spell.Deck!.Discard(spell.Spell.Card);
        RefillSpellReserve(ActivePlayerIndex);
        if (counterPlayer is int player)
            RefillSpellReserve(player);
        else if (!resisted)
            BeginEffects(new[] { spell.Outcome });
    }

    public void ChooseOption(int index)
    {
        if (_choice is not { } choice || MustDiscard || index < 0 || index >= choice.Options.Count ||
            !IsAvailable(choice.Options[index]))
            throw new InvalidOperationException("The option is unavailable.");

        _choice = null;
        if (choice.Repeat)
            _pendingEffects.Push((choice, _selectedCard, _selectedPlayer));
        PushEffects(choice.Options[index].Effects);
        ContinueEffects();
    }

    public void SkipChoice()
    {
        if (!CanSkipChoice || MustDiscard)
            throw new InvalidOperationException("The choice cannot be skipped.");

        _choice = null;
        ContinueEffects();
    }

    public void DiscardExcessCard(int index)
    {
        var drawn = GetHandCard(index);
        if (!MustDiscard)
            throw new InvalidOperationException("The hand does not exceed its capacity.");

        DiscardHandCardAt(index, drawn);
        RefillSpellReserve(ActivePlayerIndex);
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
        if (!AvailableInventoryTrades.Contains(trade) || !EligibleCards(trade.Resource).Any(card => card.Index == index))
            throw new InvalidOperationException("This inventory trade is unavailable.");
        ApplyInventoryTrade(index, trade);
    }

    private void ApplyInventoryTrade(int index, InventoryTradeEffect trade)
    {
        DiscardInventory(RemoveInventory(ActivePlayerIndex, index));
        ChangeStat(ActivePlayerIndex, trade.Stat, trade.Amount);
    }

    public void EndTurn()
    {
        RequirePhase(TurnPhase.End);
        TickStatuses(ActivePlayerIndex);
        _activatedThisTurn.Clear();
        do
        {
            ActivePlayerIndex = (ActivePlayerIndex + 1) % _players.Length;
            if (_skippedTurns[ActivePlayerIndex] == 0)
                break;
            _skippedTurns[ActivePlayerIndex]--;
            TickStatuses(ActivePlayerIndex);
        } while (true);
        _encounteredPlayer = null;
        LastRoll = null;
        LastChallenge = null;
        LastTableRoll = null;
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
        if (_choice is not null)
            throw new InvalidOperationException("Resolve the pending choice before continuing.");
    }

    private bool CanPlay(CardSetup card) =>
        _choice is null && !Restricted(ActivePlayerIndex, "use_spells") &&
        MeetsRequirements(card.Requirements!) && (card.HandTiming switch
        {
            HandTiming.BeforeRoll => Phase == TurnPhase.Roll,
            HandTiming.OpeningSpell => Phase == TurnPhase.Roll && !HasMoved,
            HandTiming.AfterEncounter => Phase == TurnPhase.End,
            HandTiming.MoveEvent or HandTiming.RemoveEvent => CanUseFieldSpell(card),
            HandTiming.RestorePlayer => (Phase is TurnPhase.Roll or TurnPhase.Move or TurnPhase.Resolve or TurnPhase.Encounter or TurnPhase.End) &&
                Enumerable.Range(0, _players.Length).Any(index => !Restricted(index, "targeted_spell")),
            HandTiming.ReplaceMovement => Phase == TurnPhase.Roll && CurrentSpace.FixedMovement is null &&
                RelocationDestinations("same_ring").Any(),
            _ => false
        });

    private int SpellSpace() => Math.Max(0, (_rules.HandCapacity(ActivePlayer.Stats) ?? int.MaxValue) - ActiveHand.Count);
    private bool HasSpellSpace() => SpellSpace() > 0;

    private static bool IsEventCard(DrawnCard card) => card.Revealed && card.Card.ResolutionOrder > 0;

    private IReadOnlyList<FieldEntryRule> FreezeFieldRules(IReadOnlyList<FieldEntryRule>? rules, bool allowAnyField = false) =>
        (rules ?? Array.Empty<FieldEntryRule>()).Select(rule =>
        {
            if (rule.Fields is null || (!allowAnyField && rule.Fields.Count == 0) || rule.MinimumInventory < 0 ||
                rule.LossResource is { } resource && (!allowAnyField || !MatchRules.IsLossResource(resource)) ||
                rule.Alignment is not null && (allowAnyField || rule.Alignment is not ("good" or "evil" or "neutral")) ||
                rule.PreventHealthLoss && allowAnyField)
                throw new ArgumentException("A field rule needs supported conditions.");
            return rule with { Fields = rule.Fields.ToArray(), Effects = _rules.FreezeEffects(rule.Effects, inventoryLoss: allowAnyField) };
        }).ToArray();

    private IEnumerable<BoardSpace> EventDestinations(string source) => _spaces.Values.Where(space =>
        space.Id != source && !_players.Where((_, index) => index != ActivePlayerIndex).Any(player => player.SpaceId == space.Id) &&
        space.Area == _spaces[source].Area);

    private bool MeetsRequirements(IReadOnlyList<StatRequirement> requirements) =>
        requirements.All(requirement => _players[_selectedPlayer ?? ActivePlayerIndex].Stats[requirement.Stat] >= requirement.Minimum);

    private bool CanBuy(ShopEffect shop) =>
        ActivePlayer.Stats["gold"] >= shop.Price && _decks[shop.Deck].HasAvailable(shop.Card);

    private bool IsAvailable(EffectOption option) => MeetsRequirements(option.Requirements!) &&
        (option.Effects is not [ShopEffect shop] || CanBuy(shop));

    private bool HasRequiredCards(IReadOnlyList<string> required) =>
        required.All(id => ActivePlayer.Inventory.Any(card => card.Id == id));

    private IEnumerable<BoardLink> AvailableLinks(BoardSpace space, int player) =>
        space.Links.Where(link => link.Requirements!.All(requirement => _players[player].Stats[requirement.Stat] >= requirement.Minimum) &&
            link.RequiredCards!.All(id => _players[player].Inventory.Any(card => card.Id == id)));

    private DrawnCard GetHandCard(int index)
    {
        if (!IsTurnVisible)
            throw new InvalidOperationException("The hand is hidden.");
        if (index < 0 || index >= ActiveHand.Count)
            throw new ArgumentOutOfRangeException(nameof(index));

        return ActiveHand[index];
    }

    private void DiscardHandCardAt(int index, DrawnCard drawn)
    {
        ActiveHand.RemoveAt(index);
        drawn.Deck!.Discard(drawn.Card);
    }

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
        _selectedCard = null;
        _selectedPlayer = null;
        _completeEffects = complete;
        PushEffects(effects);
        ContinueEffects();
    }

    private void PushEffects(IReadOnlyList<MatchEffect> effects)
    {
        for (var index = effects.Count - 1; index >= 0; index--)
            _pendingEffects.Push((effects[index], _selectedCard, _selectedPlayer));
    }

    private void ContinueEffects()
    {
        while (_pendingEffects.TryPop(out var frame))
        {
            var (effect, selectedCard, player) = frame;
            _selectedPlayer = player;
            var subject = player ?? ActivePlayerIndex;
            _selectedCard = selectedCard;
            switch (effect)
            {
                case ChangeStatEffect change:
                    var index = change.OtherPlayer ? OtherPlayerIndex : subject;
                    if (!_preventFieldHealthLoss || change is not { Stat: "health", Amount: < 0, OtherPlayer: false })
                        ChangeStat(index, change.Stat, change.Amount);
                    break;
                case DrawHandEffect draw:
                    var capacity = _rules.HandCapacity(ActivePlayer.Stats);
                    var count = capacity is int limit ? Math.Min(draw.Count, limit - ActiveHand.Count) : draw.Count;
                    DrawSpells(_decks[draw.Deck], count);
                    if (_choice is not null)
                        return;
                    break;
                case ChallengeEffect challenge:
                    if (OfferCombatChoices(challenge))
                        return;
                    if (challenge.PlayerOpponent && OfferCombatChoices(challenge, forOpponent: true))
                        return;
                    ResolveChallenge(challenge);
                    if (_choice is not null)
                        return;
                    break;
                case ChooseEffect choice:
                    if (choice.Options.Any(IsAvailable))
                    {
                        _choice = choice;
                        return;
                    }
                    break;
                case TradeEffect trade:
                    if (TradeStats(trade) is not { } stats)
                        PushEffects(trade.OnUnavailable!);
                    else if (trade.Repeat)
                    {
                        _choice = new ChooseEffect("Wymiana", new[] { EffectOptionFor(
                            $"{StatName(trade.Give)} −{trade.GiveAmount} · {StatName(trade.Receive)} +{trade.ReceiveAmount}",
                            new ExecuteTradeEffect(trade)) }, Optional: true);
                        return;
                    }
                    else
                        _players[ActivePlayerIndex] = ActivePlayer with { Stats = stats };
                    break;
                case ExecuteTradeEffect purchase:
                    _players[ActivePlayerIndex] = ActivePlayer with { Stats = TradeStats(purchase.Trade)! };
                    _pendingEffects.Push((purchase.Trade, _selectedCard, _selectedPlayer));
                    break;
                case ShopEffect shop:
                    if (CanBuy(shop) && _decks[shop.Deck].Take(shop.Card))
                    {
                        ChangeStat(ActivePlayerIndex, "gold", -shop.Price);
                        CollectEquipment(_cards[shop.Card]);
                    }
                    break;
                case InventoryTradeEffect sale:
                    var saleOptions = EligibleCards(sale.Resource).Select(card =>
                        EffectOptionFor($"{card.Label} · +{sale.Amount} {StatName(sale.Stat)}",
                            new ExchangeInventoryEffect(card.Index, sale))).ToArray();
                    if (saleOptions.Length > 0)
                    {
                        _choice = new ChooseEffect("Wybierz kartę do wymiany", saleOptions, Optional: true);
                        return;
                    }
                    break;
                case ExchangeInventoryEffect item:
                    ApplyInventoryTrade(item.Index, item.Sale);
                    if (item.Sale.Repeat)
                        _pendingEffects.Push((item.Sale, _selectedCard, _selectedPlayer));
                    break;
                case RollWithStatBonusEffect trial:
                    ApplyRollResult(trial.Table, SumDice(trial.Table.Count, trial.Table.Sides), trial.Bonus);
                    break;
                case RollTableEffect { Context: "stat_check" } trial:
                    var bonus = FieldBonusFor(trial.AdjustmentStat);
                    if (bonus != 0)
                    {
                        _choice = new ChooseEffect("Premia do próby", new[]
                        {
                            EffectOptionFor("Bez premii", new RollWithStatBonusEffect(trial, 0)),
                            EffectOptionFor($"Premia do parametru: {bonus:+0;-0}", new RollWithStatBonusEffect(trial, bonus))
                        });
                        return;
                    }
                    ApplyRollResult(trial, SumDice(trial.Count, trial.Sides));
                    break;
                case RollTableEffect table:
                    var roll = SumDice(table.Count, table.Sides);
                    if (_selectedPlayer is null && OfferTableRetry(table, roll))
                        return;
                    if (_selectedPlayer is null && !_inventoryLossPending && OfferRollBonus(result => new ApplyRollResultEffect(table, result), roll))
                        return;
                    ApplyRollResult(table, roll);
                    break;
                case RetryTableEffect retry:
                    var rerolled = SumDice(retry.Table.Count, retry.Table.Sides);
                    if (retry.Remaining > 0 && OfferTableRetry(retry.Table, rerolled, retry.Remaining))
                        return;
                    ApplyRollResult(retry.Table, rerolled);
                    break;
                case ApplyRollResultEffect rolled:
                    ApplyRollResult(rolled.Table, rolled.Result);
                    break;
                case ConditionalEffect condition:
                    var matches = condition.Requirements.All(req => _players[subject].Stats[req.Stat] >= req.Minimum) &&
                        (!condition.AreaChanged || _arrivalOrigin is { } origin && (origin.Board != CurrentSpace.Board ||
                            origin.Area != CurrentSpace.Area)) &&
                        (condition.Alignments is not { Count: > 0 } || condition.Alignments.Contains(_players[subject].Alignment));
                    PushEffects(matches ? condition.OnMatch : condition.Otherwise!);
                    break;
                case ExtraMoveEffect movement:
                    _extraMoves = checked(_extraMoves + movement.Count);
                    break;
                case RelocateEffect relocation:
                    if (OfferRelocation(relocation))
                        return;
                    break;
                case RelocateToEffect arrival:
                    HasMoved = true;
                    _arrival = arrival;
                    _pendingEffects.Clear();
                    break;
                case SkipTurnsEffect skip:
                    SkipTurns(skip);
                    break;
                case HealEffect heal:
                    Heal(heal.Amount);
                    break;
                case TakeStockEffect takeStock:
                    if (_encounter.TryPeek(out var source) && source.Stock > 0)
                    {
                        var stat = source.Card.StockStat;
                        var before = ActivePlayer.Stats[stat];
                        var available = Math.Min(takeStock.Amount, source.Stock);
                        if (takeStock.LimitToInitial)
                            available = Math.Min(available, Math.Max(0, _initialStats[ActivePlayerIndex][stat] - before));
                        ChangeStat(ActivePlayerIndex, stat, available);
                        source.Stock -= ActivePlayer.Stats[stat] - before;
                    }
                    break;
                case RecruitSourceEffect recruit:
                    if (!Restricted(ActivePlayerIndex, "own_companions") && _encounter.TryPeek(out var candidate) && ActivePlayer.Stats["health"] >= recruit.HealthCost)
                    {
                        ChangeStat(ActivePlayerIndex, "health", -recruit.HealthCost);
                        candidate.Recruited = true;
                    }
                    break;
                case OfferSpellEffect offer:
                    if ((offer.Alignment == "any" || ActivePlayer.Alignment == offer.Alignment) &&
                        HasSpellSpace())
                        DrawSpells(_decks[offer.Deck], Math.Min(offer.Count, SpellSpace()));
                    if (_choice is not null)
                        return;
                    break;
                case GroupEffect group:
                    if (group.Scope is "players" or "alignment" or "ring")
                    {
                        for (var participant = _players.Length - 1; participant >= 0; participant--)
                        {
                            if (group.Scope == "alignment" && _players[participant].Alignment != group.Alignment ||
                                group.Scope == "ring" && _spaces[_players[participant].SpaceId].Area != group.Ring)
                                continue;
                            foreach (var child in group.Effects.Reverse())
                                _pendingEffects.Push((child, null, participant));
                        }
                    }
                    else if (group.Scope == "once")
                        PushEffects(group.Effects);
                    else
                        foreach (var card in ActivePlayer.Inventory.Where(card => group.Scope == "inventory" ||
                            _cards[card.Id].IsCompanion == (group.Scope == "companion")))
                            foreach (var child in group.Effects.Reverse())
                                _pendingEffects.Push((child, card, player));
                    break;
                case TimedStatusEffect status:
                    _statuses[ActivePlayerIndex][status.Marker] = status;
                    _activatedThisTurn.Add(status.Marker);
                    _players[ActivePlayerIndex] = ActivePlayer with { Marker = _cards[status.Marker].Name };
                    break;
                case MoveInventoryEffect move:
                    MoveInventory(move);
                    break;
                case DropStatEffect drop:
                    var amount = ActivePlayer.Stats[drop.Stat];
                    ChangeStat(ActivePlayerIndex, drop.Stat, -amount);
                    for (var unit = 0; unit < amount; unit++)
                        _fieldCards[CurrentSpace.Id].Add(new DrawnCard(null, _cards[drop.Card]));
                    break;
                case SetAlignmentEffect nature:
                    _players[subject] = _players[subject] with { Alignment = nature.Alignment };
                    break;
                case InventoryLossEffect { Resource: "selected" }:
                    if (_selectedCard is null)
                        throw new InvalidOperationException("Selected card loss requires an inventory iteration.");
                    for (var slot = 0; slot < ActivePlayer.Inventory.Count; slot++)
                        if (ReferenceEquals(ActivePlayer.Inventory[slot], _selectedCard))
                        {
                            var resource = _cards[_selectedCard.Id].IsCompanion ? "companion" : "item";
                            StartInventoryLoss(new InventoryLossEffect(resource), slot);
                            break;
                        }
                    break;
                case CombatLossReactionEffect reaction:
                    _combatLossCancelled = false;
                    _pendingEffects.Push((new FinishCombatLossEffect(reaction.Loss), _selectedCard, _selectedPlayer));
                    foreach (var rule in reaction.Rules.Reverse())
                    {
                        if (rule.Optional)
                            _pendingEffects.Push((new ChooseEffect($"{_players[reaction.Player].Name} · zastosować reakcję?", new[]
                            {
                                new EffectOption("Zastosuj", rule.Effects, Array.Empty<StatRequirement>()),
                                new EffectOption("Pomiń", Array.Empty<MatchEffect>(), Array.Empty<StatRequirement>())
                            }), null, reaction.Player));
                        else
                            foreach (var child in rule.Effects.Reverse())
                                _pendingEffects.Push((child, null, reaction.Player));
                    }
                    break;
                case CancelCombatLossEffect:
                    if (!_combatLossCancelled.HasValue)
                        throw new InvalidOperationException("Combat loss cancellation requires a pending combat loss.");
                    _combatLossCancelled = true;
                    break;
                case FinishCombatLossEffect finish:
                    if (_combatLossCancelled == false)
                        PushEffects(finish.Loss);
                    _combatLossCancelled = null;
                    break;
                case InventoryLossEffect loss:
                    StartInventoryLoss(loss);
                    break;
                case ContinueInventoryLossEffect nextLoss:
                    if (ContinueInventoryLoss(nextLoss))
                        return;
                    break;
                case CancelInventoryLossEffect:
                    if (!_inventoryLossPending)
                        throw new InvalidOperationException("There is no pending inventory loss to cancel.");
                    _inventoryLossCancelled = true;
                    break;
                case ResolveCombatRollEffect combat:
                    FinishChallengeRoll(combat.Challenge, combat.Roll);
                    if (_choice is not null)
                        return;
                    break;
                case ResolveOpposedRollEffect opposed:
                    ResolveChallengeTotals(opposed.Challenge, opposed.Roll, opposed.OpposingRoll);
                    break;
                case LeaveInventoryEffect leave:
                    DiscardInventory(RemoveInventory(leave.Player, leave.Index));
                    break;
                case PlayerSpoilsEffect spoils:
                    OfferPlayerSpoils(spoils);
                    return;
                case TakeSpoilsEffect take:
                    ResolveSpoils(take);
                    break;
                case DrawSpellChoiceEffect drawChoice:
                    DrawSpellCandidates(drawChoice.Deck, drawChoice.Count);
                    if (_choice is not null)
                        return;
                    break;
                case KeepSpellEffect keep:
                    ActiveHand.Add(keep.Chosen);
                    foreach (var unchosen in keep.Unchosen.Reverse())
                        unchosen.Deck!.ReturnToTop(unchosen.Card);
                    break;
                case IgnoreFieldEffect:
                    _ignoreField = true;
                    _pendingEffects.Clear();
                    break;
                case CastSpellEffect spell:
                    ActiveHand.Remove(spell.Spell);
                    _pendingSpell = spell;
                    _triedSpellDefense = false;
                    _reactionPlayer = NextPlayer(ActivePlayerIndex);
                    _spellReturnPhase = Phase;
                    Phase = TurnPhase.SpellReaction;
                    return;
                case FieldCardSpellEffect fieldSpell:
                    _fieldCards[fieldSpell.Source].Remove(fieldSpell.Event);
                    if (fieldSpell.Destination is { } destination)
                        _fieldCards[destination].Add(fieldSpell.Event);
                    else
                        fieldSpell.Event.Deck?.Discard(fieldSpell.Event.Card);
                    break;
                case HealPlayerEffect treatment:
                    HealPlayer(treatment.Player, int.MaxValue);
                    break;
                case SpellEffects spellEffects:
                    PushEffects(spellEffects.Effects);
                    break;
                case ResolveEncounterAbilityEffect encounterAbility:
                    ResolveEncounterAbility(encounterAbility.Use);
                    return;
                case TakePlayerHealthEffect spoilsHealth:
                    TakePlayerHealth(spoilsHealth);
                    break;
                case DisplacePlayerEffect displacement:
                    if (OfferDisplacement(displacement))
                        return;
                    break;
                case RelocatePlayerEffect movement:
                    PlacePlayer(movement.Player, movement.Destination);
                    break;
                case WinMatchEffect:
                    _pendingEffects.Clear();
                    FinishEffects(won: true);
                    return;
            }
        }
        FinishEffects(won: false);
    }

    private void FinishEffects(bool won)
    {
        _selectedCard = null;
        _selectedPlayer = null;
        var complete = _completeEffects;
        _completeEffects = null;
        complete?.Invoke(won);
        if (_arrival is { } arrival)
        {
            _arrival = null;
            _encounter.Clear();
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

    private bool OfferRelocation(RelocateEffect relocation)
    {
        _relocationTrail.Add(CurrentSpace.Id);
        var targets = RelocationDestinations(relocation.Destination)
            .Select(space => EffectOptionFor(space.Name, new RelocateToEffect(space.Id, relocation.ExploreOnArrival, relocation.OnArrival)))
            .ToArray();
        if (targets.Length == 0)
            return false;
        if (relocation.Destination != "same_ring" && !relocation.Optional)
        {
            PushEffects(targets[0].Effects);
            return false;
        }
        _choice = new ChooseEffect("Wybierz pole przeniesienia", targets, relocation.Optional);
        return true;
    }

    private IReadOnlyDictionary<string, int>? TradeStats(TradeEffect trade) =>
        _rules.Trade(ActivePlayer.Stats, _initialStats[ActivePlayerIndex], trade);

    private void ChangeStat(int player, string stat, int amount)
    {
        if (stat == "health" && amount < 0 && Restricted(player, "owner_health_loss"))
            return;
        _players[player] = _players[player] with
        {
            Stats = _rules.ChangeStat(_players[player].Stats, _initialStats[player], new ChangeStatEffect(stat, amount))
        };
    }

    private int Heal(int amount) => HealPlayer(ActivePlayerIndex, amount);

    private int HealPlayer(int player, int amount)
    {
        var missing = _initialStats[player]["health"] - _players[player].Stats["health"];
        var restored = Math.Max(0, Math.Min(amount, missing));
        ChangeStat(player, "health", restored);
        return restored;
    }

    private void SkipTurns(SkipTurnsEffect skip)
    {
        for (var index = 0; index < _players.Length; index++)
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

    private void DrawSpells(MatchDeck deck, int count)
    {
        var selection = ActivePlayer.Inventory.Select(card => _cards[card.Id])
            .Where(card => card.SpellChoiceCount > 1)
            .OrderByDescending(card => card.SpellChoiceCount)
            .FirstOrDefault();
        if (count != 1 || selection is null)
        {
            deck.DrawInto(ActiveHand, count);
            return;
        }

        if (selection.OptionalSpellSelection)
        {
            _choice = new ChooseEffect($"{selection.Name} · jak dobrać zaklęcie?", new[]
            {
                EffectOptionFor("Dobierz jedno zaklęcie", new DrawSpellChoiceEffect(deck, 1)),
                EffectOptionFor("Wybierz spośród dobranych zaklęć", new DrawSpellChoiceEffect(deck, selection.SpellChoiceCount))
            });
        }
        else
            DrawSpellCandidates(deck, selection.SpellChoiceCount);
    }

    private void DrawSpellCandidates(MatchDeck deck, int count)
    {
        var candidates = new List<DrawnCard>();
        deck.DrawInto(candidates, count);
        if (candidates.Count > 1)
        {
            _choice = new ChooseEffect("Wybierz jedno zaklęcie", candidates.Select(card =>
                EffectOptionFor(card.Card.Name, new KeepSpellEffect(card, candidates.Where(other => other != card).ToArray()))).ToArray());
        }
        else
            ActiveHand.AddRange(candidates);
    }

    private void ApplyOwnedBonuses(int player, CardSetup card, int sign)
    {
        foreach (var (stat, bonus) in card.OwnedBonuses!)
            ChangeStat(player, stat, checked(sign * bonus));
    }

    private CardSetup RemoveInventory(int playerIndex, int index)
    {
        var player = _players[playerIndex];
        var item = _cards[player.Inventory[index].Id];
        _players[playerIndex] = player with
        {
            Inventory = Array.AsReadOnly(player.Inventory.Where((_, slot) => slot != index).ToArray())
        };
        ApplyOwnedBonuses(playerIndex, item, -1);
        return item;
    }

    private MatchDeck? SourceDeck(CardSetup card) => _decks.Values.FirstOrDefault(deck => deck.Contains(card.Id));
    private void DiscardInventory(CardSetup card) => SourceDeck(card)?.Discard(card);

    private bool Restricted(int player, string restriction) =>
        _statuses[player].Values.Any(status => status.Restrictions.Contains(restriction));

    private void TickStatuses(int player)
    {
        var statuses = _statuses[player];
        foreach (var status in statuses.Values.ToArray())
        {
            if (_activatedThisTurn.Contains(status.Marker))
                continue;
            if (status.Turns == 1)
                statuses.Remove(status.Marker);
            else
                statuses[status.Marker] = status with { Turns = status.Turns - 1 };
        }
        _players[player] = _players[player] with { Marker = statuses.Keys.LastOrDefault() is { } marker ? _cards[marker].Name : null };
    }

    private void MoveInventory(MoveInventoryEffect move)
    {
        for (var slot = ActivePlayer.Inventory.Count - 1; slot >= 0; slot--)
        {
            if (_cards[ActivePlayer.Inventory[slot].Id].IsCompanion != (move.Resource == "companion"))
                continue;
            var card = RemoveInventory(ActivePlayerIndex, slot);
            if (move.Drop)
                _fieldCards[CurrentSpace.Id].Add(new DrawnCard(SourceDeck(card), card));
            else
                DiscardInventory(card);
        }
    }

    private IEnumerable<ChoiceOption> LossCandidates(InventoryLossEffect loss) => ActivePlayer.Inventory
        .Select((card, index) => new ChoiceOption(index, card.Name))
        .Where(option => loss.Resource == "item_or_companion" ||
            _cards[ActivePlayer.Inventory[option.Index].Id].IsCompanion == (loss.Resource == "companion"));

    private void StartInventoryLoss(InventoryLossEffect loss, int? selected = null)
    {
        if (_inventoryLossPending)
            throw new InvalidOperationException("An inventory loss reaction cannot start another inventory loss.");
        if (!LossCandidates(loss).Any())
            return;
        var ownedRules = ActivePlayer.Inventory.SelectMany(card => _cards[card.Id].CardLossRules!);
        var rules = ownedRules.Concat(_playerDefinitions[ActivePlayerIndex].CardLossRules!)
            .Where(rule => (rule.Fields.Count == 0 || rule.Fields.Contains(_arrivalOrigin?.Id ?? CurrentSpace.Id)) &&
                ActivePlayer.Inventory.Count >= rule.MinimumInventory &&
                (rule.LossResource is null || rule.LossResource == loss.Resource)).ToArray();
        _inventoryLossPending = true;
        _inventoryLossCancelled = false;
        PushEffects(new[] { new ContinueInventoryLossEffect(loss, rules, 0, selected) });
    }

    private bool ContinueInventoryLoss(ContinueInventoryLossEffect next)
    {
        if (!_inventoryLossCancelled && next.NextRule < next.Rules.Count)
        {
            PushEffects(new[] { next with { NextRule = next.NextRule + 1 } });
            PushEffects(next.Rules[next.NextRule].Effects);
            return false;
        }
        _inventoryLossPending = false;
        if (_inventoryLossCancelled)
            return false;
        if (next.Selected is int index)
        {
            DiscardInventory(RemoveInventory(ActivePlayerIndex, index));
            return false;
        }
        _choice = new ChooseEffect("Wybierz kartę do odłożenia", LossCandidates(next.Loss)
            .Select(card => EffectOptionFor(card.Label, new LeaveInventoryEffect(ActivePlayerIndex, card.Index))).ToArray());
        return true;
    }

    private void OfferPlayerSpoils(PlayerSpoilsEffect effect)
    {
        var winner = effect.WinnerIsActive ? ActivePlayerIndex : OtherPlayerIndex;
        var loser = effect.WinnerIsActive ? OtherPlayerIndex : ActivePlayerIndex;
        var options = new List<EffectOption>();
        var reward = _playerDefinitions[winner].CombatLifeReward;
        options.Add(Option("Odbierz 1 Życie", "health"));
        if (reward is not null && reward.Stat == effect.Stat)
            options.Add(Option(reward.Transfer ? "Odbierz i przejmij Życie" : $"Odbierz {reward.Amount} Życia",
                "health", amount: reward.Amount, transfer: reward.Transfer));
        if (_players[loser].Stats["gold"] > 0)
            options.Add(Option("Zabierz 1 złoto", "gold"));
        for (var index = 0; index < _players[loser].Inventory.Count; index++)
        {
            var card = _players[loser].Inventory[index];
            if (_cards[card.Id].CanSell && !(_cards[card.Id].IsCompanion && Restricted(winner, "own_companions")))
                options.Add(Option($"Zabierz: {card.Name}", "item", index));
        }
        options.Add(Option("Zakończ bez zdobyczy", "none"));
        _choice = new ChooseEffect($"{_players[winner].Name} · wybierz skutek walki", options);

        EffectOption Option(string label, string kind, int index = 0, int amount = 1, bool transfer = false) =>
            new(label, new MatchEffect[] { new TakeSpoilsEffect(winner, loser, kind, index, effect.MayRepeat, effect.Stat,
                    amount, transfer) },
                Array.Empty<StatRequirement>());
    }

    private void ResolveSpoils(TakeSpoilsEffect effect)
    {
        if (effect.Kind != "none" && _playerDefinitions[effect.Winner].DisplaceDefeated is { } trial &&
            CurrentSpace.FixedMovement is null)
            PushEffects(new[] { new ChooseEffect($"{_players[effect.Winner].Name} · przepędzić pokonaną postać?",
                new[] { EffectOptionFor("Przepędź", new DisplacePlayerEffect(effect.Loser, trial)) }, Optional: true) });
        switch (effect.Kind)
        {
            case "health":
                var loss = new[] { new TakePlayerHealthEffect(effect.Winner, effect.Loser, effect.Amount, effect.Transfer) };
                PushEffects(CombatLossEffects(effect.Loser, effect.Stat, loss));
                break;
            case "gold":
                ChangeStat(effect.Loser, "gold", -1);
                ChangeStat(effect.Winner, "gold", 1);
                break;
            case "item":
                var card = RemoveInventory(effect.Loser, effect.Item);
                var winner = _players[effect.Winner];
                _players[effect.Winner] = winner with
                {
                    Inventory = Array.AsReadOnly(winner.Inventory.Append(ToCardView(card)).ToArray())
                };
                ApplyOwnedBonuses(effect.Winner, card, 1);
                break;
        }
        var excluded = _playerDefinitions[effect.Winner].RepeatAttackExceptSpoils;
        if (effect.MayRepeat && effect.Kind != excluded && (excluded != "any_reward" || effect.Kind == "none") &&
            _playerContest is { } contest)
        {
            PushEffects(new[] { new ChooseEffect("Zaatakować drugi raz?", new[] {
                new EffectOption("Zaatakuj ponownie", new[] { CreatePlayerChallenge(contest, mayRepeat: false) },
                    Array.Empty<StatRequirement>())
            }, Optional: true) });
        }
    }

    private void ResolveChallenge(ChallengeEffect challenge)
    {
        var rolls = Enumerable.Range(0, challenge.RollCount).Select(_ => RollDie()).ToArray();
        if (challenge.RollChoice == "chosen" && rolls.Length > 1)
        {
            _choice = new ChooseEffect($"{ActivePlayer.Name} · wybierz wynik rzutu", rolls.Distinct()
                .Select(value => EffectOptionFor($"{value}", new ResolveCombatRollEffect(challenge, value))).ToArray());
            return;
        }
        var roll = challenge.RollChoice == "lowest" ? rolls.Min() : rolls.Max();
        if (!OfferRollBonus(result => new ResolveCombatRollEffect(challenge, result), roll))
            FinishChallengeRoll(challenge, roll);
    }

    private void FinishChallengeRoll(ChallengeEffect challenge, int roll)
    {
        if (!challenge.RollAgainst)
        {
            ResolveChallengeTotals(challenge, roll, null);
            return;
        }
        var opposed = Enumerable.Range(0, challenge.OpponentRollCount).Select(_ => RollDie()).ToArray();
        if (challenge.OpponentRollChoice == "chosen" && opposed.Length > 1)
        {
            _choice = new ChooseEffect($"{_players[OtherPlayerIndex].Name} · wybierz wynik rzutu", opposed.Distinct()
                .Select(value => EffectOptionFor($"{value}", new ResolveOpposedRollEffect(challenge, roll, value))).ToArray());
            return;
        }
        ResolveChallengeTotals(challenge, roll, challenge.OpponentRollChoice == "lowest" ? opposed.Min() : opposed.Max());
    }

    private void ResolveChallengeTotals(ChallengeEffect challenge, int roll, int? opponentRoll)
    {
        var total = (long)ActivePlayer.Stats[challenge.Stat] + challenge.WeaponBonus + roll;
        var target = (long)challenge.Target + challenge.OpponentWeaponBonus + (opponentRoll ?? 0);
        var outcome = total < target ? ChallengeOutcome.Failure : ChallengeOutcome.Success;
        if (opponentRoll is not null && total == target)
            outcome = ChallengeOutcome.Tie;

        LastChallenge = new ChallengeResult(challenge.Stat, roll, total, opponentRoll, target, outcome);
        PushEffects(outcome switch
        {
            ChallengeOutcome.Success => challenge.OnSuccess!,
            ChallengeOutcome.Failure => challenge.IsCombat &&
                challenge.OnFailure is [ChangeStatEffect { Stat: "health", Amount: -1, OtherPlayer: false }]
                ? CombatLossEffects(ActivePlayerIndex, challenge.Stat, challenge.OnFailure) : challenge.OnFailure!,
            _ => challenge.OnTie!
        });
    }

    private int FieldBonusFor(string? stat) => ActivePlayer.Inventory.SelectMany(card =>
        _cards[card.Id].FieldBonuses ?? Array.Empty<FieldBonus>())
        .Where(bonus => bonus.Field == CurrentSpace.Id && bonus.Stat == stat)
        .Select(bonus => bonus.Amount).DefaultIfEmpty().Max();

    private bool OfferRollBonus(Func<int, MatchEffect> effect, int roll)
    {
        var bonus = FieldBonusFor(null);
        if (bonus == 0)
            return false;
        _choice = new ChooseEffect($"Premia do rzutu · wypadło {roll}", new[]
        {
            EffectOptionFor($"Zachowaj {roll}", effect(roll)),
            EffectOptionFor($"Zmień wynik na {roll + bonus}", effect(roll + bonus))
        });
        return true;
    }

    private static EffectOption EffectOptionFor(string label, MatchEffect effect) =>
        new(label, new[] { effect }, Array.Empty<StatRequirement>());

    private void ApplyRollResult(RollTableEffect table, int roll, int bonus = 0)
    {
        LastTableRoll = roll;
        long tableRoll = roll;
        if (table.AdjustmentStat is { } stat)
        {
            var adjustment = (long)_players[_selectedPlayer ?? ActivePlayerIndex].Stats[stat] + bonus;
            tableRoll += table.SubtractStat ? -(long)adjustment : adjustment;
        }
        else
        {
            tableRoll = Math.Min(table.Count * table.Sides, roll);
        }
        var adjustedRoll = tableRoll;
        if (table.ClampToRanges)
            tableRoll = Math.Clamp(tableRoll, table.Ranges[0].Minimum, table.Ranges[^1].Maximum);
        if (table.Context == "stat_check")
            LastTableRoll = (int)Math.Clamp(adjustedRoll, 0, int.MaxValue);
        var range = table.Ranges.FirstOrDefault(range => tableRoll >= range.Minimum && tableRoll <= range.Maximum);
        if (range is not null)
            PushEffects(range.Effects);
    }

    private bool OfferCombatChoices(ChallengeEffect challenge, bool forOpponent = false)
    {
        if (!challenge.IsCombat || (forOpponent ? challenge.OpponentChoiceMade : challenge.CombatChoiceMade))
            return false;
        var playerIndex = forOpponent ? OtherPlayerIndex : ActivePlayerIndex;
        var player = _players[playerIndex];
        var rule = _playerDefinitions[playerIndex].CombatRollRule;
        if (rule?.Stat is { } stat && stat != challenge.Stat)
            rule = null;
        var modes = player.Inventory.Select(card => _cards[card.Id]).Distinct()
            .SelectMany(card => card.CombatOptions ?? Array.Empty<CombatOption>())
            .Where(option => option.Stat == challenge.Stat).ToArray();
        if (rule is null && modes.Length == 0)
            return false;
        var options = new List<EffectOption>();
        AddOptions("Bez broni", 0);
        foreach (var mode in modes)
        {
            var bonus = mode.Bonuses.Where(bonus => bonus.Opponent is null ||
                bonus.Opponent == challenge.Opponent || challenge.AdditionalOpponents?.Contains(bonus.Opponent) == true)
                .Sum(bonus => bonus.Amount);
            AddOptions(mode.Label, bonus);
        }
        _choice = new ChooseEffect($"{player.Name} · wybierz sposób walki", options);
        return true;

        void AddOptions(string label, int bonus)
        {
            var oneRoll = forOpponent
                ? challenge with { OpponentChoiceMade = true, OpponentWeaponBonus = bonus }
                : challenge with { CombatChoiceMade = true, WeaponBonus = bonus };
            if (rule is null || rule.Optional)
                options.Add(EffectOptionFor($"{label} · Rzuć raz", oneRoll));
            if (rule is not null)
            {
                var choice = rule.Choice switch { "lowest" => "najniższy", "chosen" => "wybrany", _ => "najwyższy" };
                options.Add(EffectOptionFor($"{label} · Rzuty: {rule.Count}, zachowaj {choice} wynik",
                    forOpponent
                        ? oneRoll with { OpponentRollCount = rule.Count, OpponentRollChoice = rule.Choice }
                        : oneRoll with { RollCount = rule.Count, RollChoice = rule.Choice }));
            }
        }
    }

    private IReadOnlyList<MatchEffect> CombatLossEffects(int player, string stat, IReadOnlyList<MatchEffect> loss)
    {
        var rules = _players[player].Inventory.SelectMany(card =>
            _cards[card.Id].CombatLossRules ?? Array.Empty<CombatLossRule>())
            .Where(rule => rule.Stat == null || rule.Stat == stat).ToArray();
        return rules.Length == 0 ? loss : new[] { new CombatLossReactionEffect(player, rules, loss) };
    }

    private int RollDie(int sides = 6)
    {
        var roll = sides == 6 ? _rollDie() : _rollCustomDie(sides);
        if (roll < 1 || roll > sides)
            throw new InvalidOperationException($"The die must return a value between 1 and {sides}.");

        return roll;
    }
}
