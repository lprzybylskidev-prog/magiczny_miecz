#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal sealed class MatchDice(Func<int> rollDie, Func<int, int> rollCustomDie,
    IReadOnlyDictionary<string, CardSetup> _cards)
{
    public event Action<int>? TableResolved;
    private int? _lastTableRoll;
    public int? LastTableRoll
    {
        get => _lastTableRoll;
        set
        {
            _lastTableRoll = value;
            if (value is { } result)
                TableResolved?.Invoke(result);
        }
    }

    public EffectStep Execute(EffectFrame frame, EffectSequence effects, PlayerState active, PlayerState subject,
        LocalPlayer definition, string space, bool inventoryLossPending)
    {
        var target = frame.Target;
        switch (frame.Effect)
        {
            case RollWithStatBonusEffect trial:
                ApplyRollResult(effects, target, subject, trial.Table, SumDice(trial.Table.Count, trial.Table.Sides), trial.Bonus);
                break;
            case RollTableEffect { Context: "stat_check" } trial:
                var bonus = FieldBonusFor(active, space, trial.AdjustmentStat);
                if (bonus != 0)
                {
                    effects.Offer(new ChooseEffect(new[]
                    {
                        EffectSequence.Option(new RollWithStatBonusEffect(trial, 0), "keep", value: 0),
                        EffectSequence.Option(new RollWithStatBonusEffect(trial, bonus), "apply", value: bonus)
                    }, Kind: DecisionKind.StatBonus, Source: space), target);
                    return EffectStep.Suspend;
                }
                ApplyRollResult(effects, target, subject, trial, SumDice(trial.Count, trial.Sides));
                break;
            case RollTableEffect table:
                var roll = SumDice(table.Count, table.Sides);
                if (target.Player is null && OfferTableRetry(effects, target, definition, table, roll))
                    return EffectStep.Suspend;
                if (target.Player is null && !inventoryLossPending && OfferRollBonus(effects, target, active, space, result => new ApplyRollResultEffect(table, result), roll))
                    return EffectStep.Suspend;
                ApplyRollResult(effects, target, subject, table, roll);
                break;
            case RetryTableEffect retry:
                var rerolled = SumDice(retry.Table.Count, retry.Table.Sides);
                if (retry.Remaining > 0 && OfferTableRetry(effects, target, definition, retry.Table, rerolled, retry.Remaining))
                    return EffectStep.Suspend;
                ApplyRollResult(effects, target, subject, retry.Table, rerolled);
                break;
            case ApplyRollResultEffect rolled:
                ApplyRollResult(effects, target, subject, rolled.Table, rolled.Result);
                break;
        }
        return EffectStep.Continue;
    }

    public int RollDie(int sides = 6)
    {
        var roll = sides == 6 ? rollDie() : rollCustomDie(sides);
        if (roll < 1 || roll > sides)
            throw new InvalidOperationException($"The die must return a value between 1 and {sides}.");

        return roll;
    }
    public int SumDice(int count, int sides) => Enumerable.Range(0, count).Sum(_ => RollDie(sides));

    public bool Succeeds(DiceTrial trial, Func<DiceRange, bool>? eligible = null)
    {
        var result = SumDice(trial.Count, trial.Sides);
        LastTableRoll = result;
        return trial.Success!.Any(range => result >= range.Minimum && result <= range.Maximum &&
            (eligible is null || eligible(range)));
    }

    private int FieldBonusFor(PlayerState player, string space, string? stat) => player.Inventory.SelectMany(card =>
        _cards[card.Id].FieldBonuses ?? Array.Empty<FieldBonus>())
        .Where(bonus => bonus.Field == space && bonus.Stat == stat)
        .Select(bonus => bonus.Amount).DefaultIfEmpty().Max();

    public bool OfferRollBonus(EffectSequence effects, EffectTarget target, PlayerState player, string space, Func<int, MatchEffect> effect, int roll)
    {
        var bonus = FieldBonusFor(player, space, null);
        if (bonus == 0)
            return false;
        var adjusted = (int)Math.Clamp((long)roll + bonus, int.MinValue, int.MaxValue);
        effects.Offer(new ChooseEffect(new[]
        {
            EffectSequence.Option(effect(roll), "keep", value: roll),
            EffectSequence.Option(effect(adjusted), "apply", value: adjusted)
        }, Kind: DecisionKind.RollBonus, Source: space, Value: roll), target);
        return true;
    }

    private bool OfferTableRetry(EffectSequence effects, EffectTarget target, LocalPlayer definition, RollTableEffect table, int roll, int? remaining = null)
    {
        if (table.Context is null || definition.FieldRollRetry is not { } retry ||
            retry.Context != table.Context)
            return false;
        effects.Offer(new ChooseEffect(new[]
        {
            EffectSequence.Option(new ApplyRollResultEffect(table, roll), "keep", value: roll),
            EffectSequence.Option(new RetryTableEffect(table, (remaining ?? retry.Attempts) - 1), "retry")
        }, Kind: DecisionKind.RollRetry, Source: definition.CharacterCard, Value: roll), target);
        return true;
    }

    private void ApplyRollResult(EffectSequence effects, EffectTarget target, PlayerState subject, RollTableEffect table, int roll, int bonus = 0)
    {
        LastTableRoll = roll;
        long tableRoll = roll;
        if (table.AdjustmentStat is { } stat)
        {
            var adjustment = (long)subject.Stats[stat] + bonus;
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
            effects.Push(range.Effects, target);
    }
}
