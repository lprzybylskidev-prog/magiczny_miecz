#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal sealed record ApplyCombatBonusesEffect(ChallengeEffect Challenge, IReadOnlyList<WeaponBonus> Bonuses,
    string Card, int Player, bool ForOpponent, int Index = 0, long Total = 0) : MatchEffect;

internal sealed class MatchCombat(MatchPlayers _participants, IReadOnlyDictionary<string, CardSetup> _cards,
    IReadOnlyList<LocalPlayer> _playerDefinitions, MatchDice _dice, PlayerContestSetup? _playerContest,
    OpponentGroups _opponents, Func<int, EncounterAbility, bool> usePlannedAbility)
{
    private IReadOnlyList<PlayerState> _players => _participants.States;
    private bool? _combatLossCancelled;
    public event Action<ChallengeResult>? Resolved;
    private ChallengeResult? _lastResult;
    public ChallengeResult? LastResult
    {
        get => _lastResult;
        set
        {
            _lastResult = value;
            if (value is not null)
                Resolved?.Invoke(value);
        }
    }

    public CombatState Capture() => new(_lastResult, _combatLossCancelled);

    public static DiceRequest? DescribeRoll(EffectFrame frame, int active, int other, string space) => frame.Effect switch
    {
        RollCombatDiceEffect roll => new(DiceOperation.Combat, active, frame.Target.Card?.Id ?? roll.Challenge.Opponent ?? space,
            roll.Challenge.RollCount, 6),
        RollOpposingDiceEffect roll => new(DiceOperation.Opponent, roll.Challenge.PlayerOpponent ? other : active,
            roll.Challenge.Opponent ?? frame.Target.Card?.Id ?? space, roll.Challenge.OpponentRollCount, 6),
        TryCombatVictoryEffect attempt => new(DiceOperation.Victory, active, frame.Target.Card?.Id ?? attempt.Challenge.Opponent,
            attempt.Trial.Count, attempt.Trial.Sides),
        _ => null
    };

    public void Restore(CombatState state)
    {
        _lastResult = state.LastResult;
        _combatLossCancelled = state.LossCancelled;
    }

    public EffectStep Execute(EffectFrame frame, EffectSequence effects, int active, int other, string space, bool canDisplace,
        Func<EffectPredicate, EffectTarget, IReadOnlyDictionary<string, int>, bool> matches)
    {
        var target = frame.Target;
        switch (frame.Effect)
        {
            case ChallengeEffect challenge:
                if (challenge.IsCombat && !challenge.PlayerOpponent && !challenge.VictoryChoiceResolved)
                {
                    var equipment = _players[active].Inventory.Select(item => _cards[item.Id]).ToArray();
                    if (equipment.Any(item => item.AutomaticVictories?.Any(selector => _opponents.MatchesChallenge(selector, challenge)) == true))
                    {
                        AwardVictory(effects, target, active, challenge);
                        break;
                    }
                    var optional = challenge.EquipmentVictoryDeclined ? null : equipment.FirstOrDefault(item =>
                        item.OptionalVictories?.Any(selector => _opponents.MatchesChallenge(selector, challenge)) == true);
                    if (optional is not null)
                    {
                        var option = EffectSequence.Option(new ResolveCombatVictoryEffect(challenge), "apply",
                            new DecisionTarget(Card: challenge.Opponent));
                        effects.Offer(new ChooseEffect(new[] { option }, Optional: true, Kind: DecisionKind.AutomaticVictory,
                            Source: optional.Id, Player: active), target, challenge with { EquipmentVictoryDeclined = true });
                        return EffectStep.Suspend;
                    }
                    if (StartVictoryTrial(effects, target, active, challenge))
                        return effects.Choice is null ? EffectStep.Continue : EffectStep.Suspend;
                }
                if (OfferCombatChoices(effects, target, active, other, challenge, matches))
                    return EffectStep.Suspend;
                if (challenge.PlayerOpponent && OfferCombatChoices(effects, target, active, other, challenge, matches, forOpponent: true))
                    return EffectStep.Suspend;
                effects.Push(new RollCombatDiceEffect(challenge), target);
                break;
            case RollCombatDiceEffect roll:
                if (!_dice.TryRoll(DescribeRoll(frame, active, other, space)!, effects, frame, out var dice))
                    return EffectStep.Suspend;
                ResolveChallenge(effects, target, active, other, space, roll.Challenge, dice);
                if (effects.Choice is not null)
                    return EffectStep.Suspend;
                break;
            case RollOpposingDiceEffect roll:
                if (!_dice.TryRoll(DescribeRoll(frame, active, other, space)!,
                    effects, frame, out var opposition))
                    return EffectStep.Suspend;
                ResolveOpposition(effects, target, active, other, roll.Challenge, roll.Roll, opposition);
                if (effects.Choice is not null)
                    return EffectStep.Suspend;
                break;
            case ResolveCombatVictoryEffect victory:
                AwardVictory(effects, target, active, victory.Challenge);
                break;
            case TryCombatVictoryEffect attempt:
                if (!_dice.TryRoll(DescribeRoll(frame, active, other, space)!, effects, frame, out var trialRoll))
                    return EffectStep.Suspend;
                var succeeded = _dice.Succeeds(attempt.Trial, trialRoll.Sum(),
                    range => _opponents.MatchesChallenge(range.Opponent, attempt.Challenge));
                effects.Push(new ApplyCombatVictoryTrialEffect(attempt.Challenge, succeeded), target);
                break;
            case ApplyCombatVictoryTrialEffect result:
                if (result.Succeeded)
                    AwardVictory(effects, target, active, result.Challenge);
                else
                    effects.Push(result.Challenge with { VictoryChoiceResolved = true }, target);
                break;
            case ApplyCombatBonusesEffect bonuses:
                return ApplyCombatBonuses(effects, target, bonuses);
            case CombatLossReactionEffect reaction:
                _combatLossCancelled = false;
                effects.Push(new FinishCombatLossEffect(reaction.Loss), target);
                var subject = target with { Card = null, Player = reaction.Player, CombatLossHandled = true };
                foreach (var rule in reaction.Rules.Reverse())
                {
                    if (rule.Optional)
                        effects.Push(new ChooseEffect(new[]
                        {
                            new EffectOption(rule.Effects, Id: "apply")
                        }, Optional: true, Kind: DecisionKind.CombatReaction), subject);
                    else
                        foreach (var child in rule.Effects.Reverse())
                            effects.Push(child, subject);
                }
                break;
            case CancelCombatLossEffect:
                if (!_combatLossCancelled.HasValue)
                    throw new InvalidOperationException("Combat loss cancellation requires a pending combat loss.");
                _combatLossCancelled = true;
                break;
            case FinishCombatLossEffect finish:
                if (_combatLossCancelled == false)
                    effects.Push(finish.Loss, target with { CombatLossHandled = true });
                _combatLossCancelled = null;
                break;
            case ResolveCombatRollEffect combat:
                FinishChallengeRoll(effects, target, active, other, combat.Challenge, combat.Roll);
                if (effects.Choice is not null)
                    return EffectStep.Suspend;
                break;
            case ResolveOpposedRollEffect opposed:
                ResolveChallengeTotals(effects, target, active, other, opposed.Challenge, opposed.Roll, opposed.OpposingRoll);
                break;
            case PlayerSpoilsEffect spoils:
                OfferPlayerSpoils(effects, target, active, other, spoils);
                return EffectStep.Suspend;
            case TakeSpoilsEffect take:
                ResolveSpoils(effects, target, other, canDisplace, take);
                break;
            case TakePlayerHealthEffect spoilsHealth:
                TakePlayerHealth(spoilsHealth);
                break;
        }
        return EffectStep.Continue;
    }

    private void AwardVictory(EffectSequence effects, EffectTarget target, int active, ChallengeEffect challenge)
    {
        LastResult = new ChallengeResult(challenge.Stat, 0, _players[active].Stats[challenge.Stat],
            null, challenge.Target, ChallengeOutcome.Success) { Automatic = true };
        effects.Push(challenge.OnSuccess!, target);
    }

    private bool StartVictoryTrial(EffectSequence effects, EffectTarget target, int player, ChallengeEffect challenge)
    {
        var definition = _playerDefinitions[player];
        var ability = definition.EncounterAbilities?.Where(rule => rule.VictoryRoll is { } trial && !rule.NewlyDrawn &&
            _opponents.MatchesChallenge(rule.Subject, challenge) && _opponents.MatchesChallenge(rule.Opponent, challenge) &&
            trial.Success!.Any(range => _opponents.MatchesChallenge(range.Opponent, challenge)))
            .ElementAtOrDefault(challenge.NextVictoryTrial);
        if (ability is null)
            return false;
        var attempt = new TryCombatVictoryEffect(challenge, ability.VictoryRoll!);
        if (!ability.Optional || usePlannedAbility(player, ability))
        {
            effects.Push(attempt, target);
            return true;
        }
        var option = EffectSequence.Option(attempt, "apply", target: new DecisionTarget(Card: challenge.Opponent));
        effects.Offer(new ChooseEffect(new[] { option }, Optional: true, Kind: DecisionKind.EncounterAbility,
            Source: definition.CharacterCard, Player: player), target,
            challenge with { EquipmentVictoryDeclined = true, NextVictoryTrial = challenge.NextVictoryTrial + 1 });
        return true;
    }

    public ChallengeEffect CreatePlayerChallenge(int other, bool mayRepeat)
    {
        var contest = _playerContest!;
        var success = contest.ChooseSpoils ? new MatchEffect[] { new PlayerSpoilsEffect(true, mayRepeat, contest.Stat) } : contest.OnSuccess;
        var failure = contest.ChooseSpoils ? new MatchEffect[] { new PlayerSpoilsEffect(false, false, contest.Stat) } : contest.OnFailure;
        return new ChallengeEffect(contest.Stat, _players[other].Stats[contest.Stat],
            success, failure, RollAgainst: true, OnTie: contest.OnTie, IsCombat: contest.ChooseSpoils,
            PlayerOpponent: contest.ChooseSpoils);
    }

    private void OfferPlayerSpoils(EffectSequence effects, EffectTarget target, int active, int other, PlayerSpoilsEffect effect)
    {
        var winner = effect.WinnerIsActive ? active : other;
        var loser = effect.WinnerIsActive ? other : active;
        var options = new List<EffectOption>();
        var reward = _playerDefinitions[winner].CombatLifeReward;
        options.Add(Option("health"));
        if (reward is not null && reward.Stat == effect.Stat)
            options.Add(Option("health", amount: reward.Amount, transfer: reward.Transfer, ability: true));
        if (_players[loser].Stats["gold"] > 0)
            options.Add(Option("gold"));
        for (var index = 0; index < _players[loser].Inventory.Count; index++)
        {
            var card = _players[loser].Inventory[index];
            if (_cards[card.Id].CanSell && !(_cards[card.Id].IsCompanion && _participants.Restricted(winner, "own_companions")))
                options.Add(Option("item", index, cardId: card.Id));
        }
        options.Add(Option("none"));
        effects.Offer(new ChooseEffect(options, Kind: DecisionKind.CombatSpoils, Player: winner), target);

        EffectOption Option(string kind, int index = 0, int amount = 1, bool transfer = false,
            bool ability = false, string? cardId = null) =>
            EffectSequence.Option(new TakeSpoilsEffect(winner, loser, kind, index, effect.MayRepeat, effect.Stat, amount, transfer),
                cardId is not null ? $"{kind}/{index}" : ability ? $"{kind}/ability" : kind,
                new DecisionTarget(Card: cardId, Player: loser, Slot: cardId is null ? null : index), amount);
    }

    private void ResolveSpoils(EffectSequence effects, EffectTarget target, int other, bool canDisplace, TakeSpoilsEffect effect)
    {
        if (effect.Kind != "none" && _playerDefinitions[effect.Winner].DisplaceDefeated is { } trial &&
            canDisplace)
            effects.Push(new ChooseEffect(
                new[] { EffectSequence.Option(new DisplacePlayerEffect(effect.Loser, trial), "displace",
                    new DecisionTarget(Player: effect.Loser)) }, Optional: true,
                Kind: DecisionKind.CombatDisplace, Player: effect.Winner), target);
        using var transaction = _participants.BeginTransaction();
        switch (effect.Kind)
        {
            case "health":
                var loss = new[] { new TakePlayerHealthEffect(effect.Winner, effect.Loser, effect.Amount, effect.Transfer) };
                effects.Push(CombatLossEffects(effect.Loser, effect.Stat, loss, target.Combat), target);
                break;
            case "gold":
                _participants.ChangeStat(effect.Loser, "gold", -1);
                _participants.ChangeStat(effect.Winner, "gold", 1);
                break;
            case "item":
                var card = _participants.RemoveInventory(effect.Loser, effect.Item);
                _participants.Collect(effect.Winner, card);
                break;
        }
        var excluded = _playerDefinitions[effect.Winner].RepeatAttackExceptSpoils;
        if (effect.MayRepeat && effect.Kind != excluded && (excluded != "any_reward" || effect.Kind == "none") &&
            _playerContest is not null)
        {
            effects.Push(new ChooseEffect(new[] {
                EffectSequence.Option(CreatePlayerChallenge(other, mayRepeat: false), "repeat", new DecisionTarget(Player: other))
            }, Optional: true, Kind: DecisionKind.CombatRepeat), target);
        }
    }

    private void ResolveChallenge(EffectSequence effects, EffectTarget target, int active, int other, string space, ChallengeEffect challenge, int[] rolls)
    {
        if (challenge.RollChoice == "chosen" && rolls.Length > 1)
        {
            effects.Offer(new ChooseEffect(rolls.Distinct()
                .Select(value => EffectSequence.Option(new ResolveCombatRollEffect(challenge, value), value: value)).ToArray(),
                Kind: DecisionKind.CombatRoll, Player: active), target);
            return;
        }
        var roll = challenge.RollChoice == "lowest" ? rolls.Min() : rolls.Max();
        if (!_dice.OfferRollBonus(effects, target, _players[active], space, result => new ResolveCombatRollEffect(challenge, result), roll))
            FinishChallengeRoll(effects, target, active, other, challenge, roll);
    }

    private void FinishChallengeRoll(EffectSequence effects, EffectTarget target, int active, int other, ChallengeEffect challenge, int roll)
    {
        if (!challenge.RollAgainst)
        {
            ResolveChallengeTotals(effects, target, active, other, challenge, roll, null);
            return;
        }
        effects.Push(new RollOpposingDiceEffect(challenge, roll), target);
    }

    private void ResolveOpposition(EffectSequence effects, EffectTarget target, int active, int other,
        ChallengeEffect challenge, int roll, int[] opposed)
    {
        if (challenge.OpponentRollChoice == "chosen" && opposed.Length > 1)
        {
            effects.Offer(new ChooseEffect(opposed.Distinct()
                .Select(value => EffectSequence.Option(new ResolveOpposedRollEffect(challenge, roll, value), value: value)).ToArray(),
                Kind: DecisionKind.CombatRoll, Player: other), target);
            return;
        }
        ResolveChallengeTotals(effects, target, active, other, challenge, roll, challenge.OpponentRollChoice == "lowest" ? opposed.Min() : opposed.Max());
    }

    private void ResolveChallengeTotals(EffectSequence effects, EffectTarget target, int active, int other, ChallengeEffect challenge, int roll, int? opponentRoll)
    {
        var total = (long)_players[active].Stats[challenge.Stat] + challenge.WeaponBonus + roll;
        var threshold = (challenge.CombinedTarget ?? challenge.Target) + challenge.OpponentWeaponBonus + (opponentRoll ?? 0);
        var outcome = total < threshold ? ChallengeOutcome.Failure : ChallengeOutcome.Success;
        if (opponentRoll is not null && total == threshold)
            outcome = ChallengeOutcome.Tie;

        LastResult = new ChallengeResult(challenge.Stat, roll, total, opponentRoll, threshold, outcome)
        {
            OpponentPlayer = challenge.PlayerOpponent ? other : null,
            OpponentCards = new[] { target.Card?.Id ?? challenge.Opponent }.OfType<string>()
                .Concat(challenge.AdditionalOpponents ?? Array.Empty<string>()).ToArray(),
            Bonus = challenge.WeaponBonus,
            OpponentBonus = challenge.OpponentWeaponBonus
        };
        var effectsTarget = challenge.IsCombat && (outcome == ChallengeOutcome.Failure || challenge.PlayerOpponent)
            ? target with { Combat = challenge, CombatLossHandled = challenge.PlayerOpponent }
            : target;
        effects.Push(outcome switch
        {
            ChallengeOutcome.Success => challenge.OnSuccess!,
            ChallengeOutcome.Failure => challenge.OnFailure!,
            _ => challenge.OnTie!
        }, effectsTarget);
    }

    public bool OfferHealthLossReaction(EffectSequence effects, EffectTarget target, int player, ChangeStatEffect change)
    {
        if (target is not { Combat: { } challenge, CombatLossHandled: false })
            return false;
        var rules = LossRules(player, challenge.Stat, challenge);
        if (rules.Length == 0)
            return false;
        effects.Push(new CombatLossReactionEffect(player, rules, new[] { change }), target);
        return true;
    }

    private bool OfferCombatChoices(EffectSequence effects, EffectTarget target, int active, int other,
        ChallengeEffect challenge, Func<EffectPredicate, EffectTarget, IReadOnlyDictionary<string, int>, bool> matches,
        bool forOpponent = false)
    {
        if (!challenge.IsCombat || (forOpponent ? challenge.OpponentChoiceMade : challenge.CombatChoiceMade))
            return false;
        var playerIndex = forOpponent ? other : active;
        var player = _players[playerIndex];
        var combatTarget = target with { Player = playerIndex, Combat = challenge };
        var rule = _playerDefinitions[playerIndex].CombatRollRule;
        if (rule is not null && ((rule.Stat is { } stat && stat != challenge.Stat) ||
                !_opponents.MatchesChallenge(rule.Opponent, challenge)))
            rule = null;
        var modes = player.Inventory.Select(card => _cards[card.Id]).Distinct()
            .SelectMany(card => (card.CombatOptions ?? Array.Empty<CombatOption>())
                .Select(mode => (Card: card.Id, Mode: mode)))
            .Where(entry => entry.Mode.Stat == challenge.Stat &&
                Matches(entry.Mode.Opponent, entry.Mode.Conditions))
            .Select(entry => (entry.Card, entry.Mode.Id, Bonuses: entry.Mode.Bonuses
                .Where(bonus => Matches(bonus.Opponent, bonus.Conditions)).ToArray()))
            .Where(entry => entry.Bonuses.Length > 0).ToArray();
        if (rule is null && modes.Length == 0)
            return false;
        var options = new List<EffectOption>();
        AddOptions(null, null, Array.Empty<WeaponBonus>());
        foreach (var (card, mode, bonuses) in modes)
            AddOptions(card, mode, bonuses);
        effects.Offer(new ChooseEffect(options, Kind: DecisionKind.CombatMode, Player: playerIndex), target);
        return true;

        bool Matches(string? opponent, CombatConditions? conditions)
        {
            if (!_opponents.MatchesChallenge(opponent, challenge))
                return false;
            if (conditions is null)
                return true;
            return conditions.Any ? conditions.Tests.Any(Test) : conditions.Tests.All(Test);
        }

        bool Test(EffectPredicate predicate) => matches(predicate, combatTarget, player.Stats);

        void AddOptions(string? card, string? mode, IReadOnlyList<WeaponBonus> bonuses)
        {
            var oneRoll = forOpponent
                ? challenge with { OpponentChoiceMade = true }
                : challenge with { CombatChoiceMade = true };
            if (rule is null || rule.Optional)
                AddOption(oneRoll, 1, "highest", "single");
            if (rule is not null)
            {
                AddOption(
                    forOpponent
                        ? oneRoll with { OpponentRollCount = rule.Count, OpponentRollChoice = rule.Choice }
                        : oneRoll with { RollCount = rule.Count, RollChoice = rule.Choice }, rule.Count, rule.Choice, "ability");
            }
            void AddOption(ChallengeEffect continuation, int rolls, string keep, string method)
            {
                var prefix = card is null ? "unarmed" : $"{card}/{mode}";
                MatchEffect next = card is not null && bonuses.Count > 0
                    ? new ApplyCombatBonusesEffect(continuation, bonuses, card, playerIndex, forOpponent)
                    : continuation;
                options.Add(new EffectOption(new[] { next }, Id: $"{prefix}/{method}",
                    CombatMode: new CombatDecisionMode(card, mode, rolls, keep, method == "ability")));
            }
        }
    }

    private static EffectStep ApplyCombatBonuses(EffectSequence effects, EffectTarget target, ApplyCombatBonusesEffect selection)
    {
        var total = selection.Total;
        for (var index = selection.Index; index < selection.Bonuses.Count; index++)
        {
            var bonus = selection.Bonuses[index];
            if (!bonus.Optional)
            {
                total += bonus.Amount;
                continue;
            }

            var next = selection with { Index = index + 1, Total = total };
            var apply = next with { Total = total + bonus.Amount };
            effects.Offer(new ChooseEffect(new[] { EffectSequence.Option(apply, "apply", value: bonus.Amount) },
                Optional: true, Kind: DecisionKind.CombatBonus, Source: selection.Card, Player: selection.Player), target, next);
            return EffectStep.Suspend;
        }

        var challenge = selection.ForOpponent
            ? selection.Challenge with { OpponentWeaponBonus = total }
            : selection.Challenge with { WeaponBonus = total };
        effects.Push(challenge, target);
        return EffectStep.Continue;
    }

    private CombatLossRule[] LossRules(int player, string stat, ChallengeEffect? challenge) =>
        _players[player].Inventory.SelectMany(card => _cards[card.Id].CombatLossRules ?? Array.Empty<CombatLossRule>())
            .Where(rule => (rule.Stat == null || rule.Stat == stat) &&
                (rule.Opponent is null || challenge is not null && _opponents.MatchesChallenge(rule.Opponent, challenge))).ToArray();

    private IReadOnlyList<MatchEffect> CombatLossEffects(int player, string stat, IReadOnlyList<MatchEffect> loss, ChallengeEffect? challenge)
    {
        var rules = LossRules(player, stat, challenge);
        return rules.Length == 0 ? loss : new[] { new CombatLossReactionEffect(player, rules, loss) };
    }

    public void TakePlayerHealth(TakePlayerHealthEffect effect)
    {
        using var transaction = _participants.BeginTransaction();
        var initial = _players[effect.Loser].Stats["health"];
        _participants.ChangeStat(effect.Loser, "health", -effect.Amount);
        if (effect.Transfer)
            _participants.ChangeStat(effect.Winner, "health", initial - _players[effect.Loser].Stats["health"]);
    }
}
