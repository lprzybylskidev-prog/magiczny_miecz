#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal sealed class MatchCombat(MatchPlayers _participants, IReadOnlyDictionary<string, CardSetup> _cards,
    IReadOnlyList<LocalPlayer> _playerDefinitions, MatchDice _dice, PlayerContestSetup? _playerContest)
{
    private IReadOnlyList<PlayerState> _players => _participants.States;
    private bool? _combatLossCancelled;
    public ChallengeResult? LastResult { get; set; }

    public EffectStep Execute(EffectFrame frame, EffectSequence effects, int active, int other, string space, bool canDisplace)
    {
        var target = frame.Target;
        switch (frame.Effect)
        {
            case ChallengeEffect challenge:
                if (OfferCombatChoices(effects, target, active, other, challenge))
                    return EffectStep.Suspend;
                if (challenge.PlayerOpponent && OfferCombatChoices(effects, target, active, other, challenge, forOpponent: true))
                    return EffectStep.Suspend;
                ResolveChallenge(effects, target, active, other, space, challenge);
                if (effects.Choice is not null)
                    return EffectStep.Suspend;
                break;
            case CombatLossReactionEffect reaction:
                _combatLossCancelled = false;
                effects.Push(new FinishCombatLossEffect(reaction.Loss), target);
                foreach (var rule in reaction.Rules.Reverse())
                {
                    if (rule.Optional)
                        effects.Push(new ChooseEffect($"{_players[reaction.Player].Name} · zastosować reakcję?", new[]
                        {
                            new EffectOption("Zastosuj", rule.Effects, Array.Empty<StatRequirement>()),
                            new EffectOption("Pomiń", Array.Empty<MatchEffect>(), Array.Empty<StatRequirement>())
                        }), new EffectTarget(null, reaction.Player));
                    else
                        foreach (var child in rule.Effects.Reverse())
                            effects.Push(child, new EffectTarget(null, reaction.Player));
                }
                break;
            case CancelCombatLossEffect:
                if (!_combatLossCancelled.HasValue)
                    throw new InvalidOperationException("Combat loss cancellation requires a pending combat loss.");
                _combatLossCancelled = true;
                break;
            case FinishCombatLossEffect finish:
                if (_combatLossCancelled == false)
                    effects.Push(finish.Loss, target);
                _combatLossCancelled = null;
                break;
            case ResolveCombatRollEffect combat:
                FinishChallengeRoll(effects, target, active, other, combat.Challenge, combat.Roll);
                if (effects.Choice is not null)
                    return EffectStep.Suspend;
                break;
            case ResolveOpposedRollEffect opposed:
                ResolveChallengeTotals(effects, target, active, opposed.Challenge, opposed.Roll, opposed.OpposingRoll);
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
        options.Add(Option("Odbierz 1 Życie", "health"));
        if (reward is not null && reward.Stat == effect.Stat)
            options.Add(Option(reward.Transfer ? "Odbierz i przejmij Życie" : $"Odbierz {reward.Amount} Życia",
                "health", amount: reward.Amount, transfer: reward.Transfer));
        if (_players[loser].Stats["gold"] > 0)
            options.Add(Option("Zabierz 1 złoto", "gold"));
        for (var index = 0; index < _players[loser].Inventory.Count; index++)
        {
            var card = _players[loser].Inventory[index];
            if (_cards[card.Id].CanSell && !(_cards[card.Id].IsCompanion && _participants.Restricted(winner, "own_companions")))
                options.Add(Option($"Zabierz: {card.Name}", "item", index));
        }
        options.Add(Option("Zakończ bez zdobyczy", "none"));
        effects.Offer(new ChooseEffect($"{_players[winner].Name} · wybierz skutek walki", options), target);

        EffectOption Option(string label, string kind, int index = 0, int amount = 1, bool transfer = false) =>
            new(label, new MatchEffect[] { new TakeSpoilsEffect(winner, loser, kind, index, effect.MayRepeat, effect.Stat,
                    amount, transfer) },
                Array.Empty<StatRequirement>());
    }

    private void ResolveSpoils(EffectSequence effects, EffectTarget target, int other, bool canDisplace, TakeSpoilsEffect effect)
    {
        if (effect.Kind != "none" && _playerDefinitions[effect.Winner].DisplaceDefeated is { } trial &&
            canDisplace)
            effects.Push(new[] { new ChooseEffect($"{_players[effect.Winner].Name} · przepędzić pokonaną postać?",
                new[] { EffectSequence.Option("Przepędź", new DisplacePlayerEffect(effect.Loser, trial)) }, Optional: true) }, target);
        switch (effect.Kind)
        {
            case "health":
                var loss = new[] { new TakePlayerHealthEffect(effect.Winner, effect.Loser, effect.Amount, effect.Transfer) };
                effects.Push(CombatLossEffects(effect.Loser, effect.Stat, loss), target);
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
            effects.Push(new[] { new ChooseEffect("Zaatakować drugi raz?", new[] {
                new EffectOption("Zaatakuj ponownie", new[] { CreatePlayerChallenge(other, mayRepeat: false) },
                    Array.Empty<StatRequirement>())
            }, Optional: true) }, target);
        }
    }

    private void ResolveChallenge(EffectSequence effects, EffectTarget target, int active, int other, string space, ChallengeEffect challenge)
    {
        var rolls = Enumerable.Range(0, challenge.RollCount).Select(_ => _dice.RollDie()).ToArray();
        if (challenge.RollChoice == "chosen" && rolls.Length > 1)
        {
            effects.Offer(new ChooseEffect($"{_players[active].Name} · wybierz wynik rzutu", rolls.Distinct()
                .Select(value => EffectSequence.Option($"{value}", new ResolveCombatRollEffect(challenge, value))).ToArray()), target);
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
            ResolveChallengeTotals(effects, target, active, challenge, roll, null);
            return;
        }
        var opposed = Enumerable.Range(0, challenge.OpponentRollCount).Select(_ => _dice.RollDie()).ToArray();
        if (challenge.OpponentRollChoice == "chosen" && opposed.Length > 1)
        {
            effects.Offer(new ChooseEffect($"{_players[other].Name} · wybierz wynik rzutu", opposed.Distinct()
                .Select(value => EffectSequence.Option($"{value}", new ResolveOpposedRollEffect(challenge, roll, value))).ToArray()), target);
            return;
        }
        ResolveChallengeTotals(effects, target, active, challenge, roll, challenge.OpponentRollChoice == "lowest" ? opposed.Min() : opposed.Max());
    }

    private void ResolveChallengeTotals(EffectSequence effects, EffectTarget target, int active, ChallengeEffect challenge, int roll, int? opponentRoll)
    {
        var total = (long)_players[active].Stats[challenge.Stat] + challenge.WeaponBonus + roll;
        var threshold = (long)challenge.Target + challenge.OpponentWeaponBonus + (opponentRoll ?? 0);
        var outcome = total < threshold ? ChallengeOutcome.Failure : ChallengeOutcome.Success;
        if (opponentRoll is not null && total == threshold)
            outcome = ChallengeOutcome.Tie;

        LastResult = new ChallengeResult(challenge.Stat, roll, total, opponentRoll, threshold, outcome);
        effects.Push(outcome switch
        {
            ChallengeOutcome.Success => challenge.OnSuccess!,
            ChallengeOutcome.Failure => challenge.IsCombat &&
                challenge.OnFailure is [ChangeStatEffect { Stat: "health", Amount: -1, OtherPlayer: false }]
                ? CombatLossEffects(active, challenge.Stat, challenge.OnFailure) : challenge.OnFailure!,
            _ => challenge.OnTie!
        }, target);
    }

    private bool OfferCombatChoices(EffectSequence effects, EffectTarget target, int active, int other, ChallengeEffect challenge, bool forOpponent = false)
    {
        if (!challenge.IsCombat || (forOpponent ? challenge.OpponentChoiceMade : challenge.CombatChoiceMade))
            return false;
        var playerIndex = forOpponent ? other : active;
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
        effects.Offer(new ChooseEffect($"{player.Name} · wybierz sposób walki", options), target);
        return true;

        void AddOptions(string label, int bonus)
        {
            var oneRoll = forOpponent
                ? challenge with { OpponentChoiceMade = true, OpponentWeaponBonus = bonus }
                : challenge with { CombatChoiceMade = true, WeaponBonus = bonus };
            if (rule is null || rule.Optional)
                options.Add(EffectSequence.Option($"{label} · Rzuć raz", oneRoll));
            if (rule is not null)
            {
                var choice = rule.Choice switch { "lowest" => "najniższy", "chosen" => "wybrany", _ => "najwyższy" };
                options.Add(EffectSequence.Option($"{label} · Rzuty: {rule.Count}, zachowaj {choice} wynik",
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

    public void TakePlayerHealth(TakePlayerHealthEffect effect)
    {
        var initial = _players[effect.Loser].Stats["health"];
        _participants.ChangeStat(effect.Loser, "health", -effect.Amount);
        if (effect.Transfer)
            _participants.ChangeStat(effect.Winner, "health", initial - _players[effect.Loser].Stats["health"]);
    }
}
