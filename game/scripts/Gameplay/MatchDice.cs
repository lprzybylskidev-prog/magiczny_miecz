#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal sealed class MatchDice(MatchRandom random,
    IReadOnlyDictionary<string, CardSetup> _cards)
{
    public event Action<int>? TableResolved;
    private int? _lastTableRoll;
    private int[]? _supplied;
    public bool Intercept { get; set; }
    public DiceRequest? Pending { get; private set; }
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

    public DiceState Capture() => new(_lastTableRoll, Pending);

    public void Restore(DiceState state, int players, bool hasContinuation)
    {
        if (state.Pending is { } request && (!Enum.IsDefined(request.Operation) || request.Player < 0 ||
            request.Player >= players || request.Count is < 1 or > 100 || request.Sides is < 2 or > 1000 ||
            request.Operation != DiceOperation.SpellDefense && !hasContinuation))
            throw new ArgumentException("The saved random operation is invalid.");
        _lastTableRoll = state.LastRoll;
        Pending = state.Pending;
    }

    public void Supply(IReadOnlyList<int>? rolls)
    {
        var request = Pending ?? throw new InvalidOperationException("There is no pending roll.");
        if (rolls is not null && (rolls.Count != request.Count || rolls.Any(roll => roll < 1 || roll > request.Sides)))
            throw new ArgumentException("The selected dice values are unavailable.", nameof(rolls));
        _supplied = rolls?.ToArray() ?? StandardRoll(request);
    }

    public bool TryRoll(DiceRequest request, out int[] rolls)
    {
        if (Pending is { } pending && pending != request)
            throw new InvalidOperationException("The pending roll belongs to another operation.");
        if (Pending is not null && _supplied is { } supplied)
        {
            Pending = null;
            _supplied = null;
            rolls = supplied;
            return true;
        }
        if (Intercept)
        {
            Pending = request;
            rolls = [];
            return false;
        }
        Pending = null;
        rolls = StandardRoll(request);
        return true;
    }

    public bool TryRoll(DiceRequest request, EffectSequence effects, EffectFrame frame, out int[] rolls)
    {
        if (TryRoll(request, out rolls))
            return true;
        effects.Push(frame.Effect, frame.Target);
        return false;
    }

    private int[] StandardRoll(DiceRequest request) =>
        Enumerable.Range(0, request.Count).Select(_ => RollDie(request.Sides)).ToArray();

    public static DiceRequest DescribeTableRoll(RollTableEffect table, EffectTarget target, string space, int player) =>
        new(DiceOperation.Table, player, target.Card?.Id ?? space, table.Count, table.Sides);

    public EffectStep Execute(EffectFrame frame, EffectSequence effects, PlayerState active, PlayerState subject,
        LocalPlayer definition, string space, bool inventoryLossPending, int player)
    {
        var target = frame.Target;
        switch (frame.Effect)
        {
            case RollWithStatBonusEffect trial:
                if (!Roll(trial.Table, out var bonusRoll))
                    return EffectStep.Suspend;
                ApplyRollResult(effects, target, subject, trial.Table, bonusRoll, trial.Bonus);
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
                if (!Roll(trial, out var checkRoll))
                    return EffectStep.Suspend;
                ApplyRollResult(effects, target, subject, trial, checkRoll);
                break;
            case RollTableEffect table:
                if (!Roll(table, out var roll))
                    return EffectStep.Suspend;
                if (target.Player is null && OfferTableRetry(effects, target, definition, table, roll))
                    return EffectStep.Suspend;
                if (target.Player is null && !inventoryLossPending && OfferRollBonus(effects, target, active, space, result => new ApplyRollResultEffect(table, result), roll))
                    return EffectStep.Suspend;
                ApplyRollResult(effects, target, subject, table, roll);
                break;
            case RetryTableEffect retry:
                if (!Roll(retry.Table, out var rerolled))
                    return EffectStep.Suspend;
                if (retry.Remaining > 0 && OfferTableRetry(effects, target, definition, retry.Table, rerolled, retry.Remaining))
                    return EffectStep.Suspend;
                ApplyRollResult(effects, target, subject, retry.Table, rerolled);
                break;
            case ApplyRollResultEffect rolled:
                ApplyRollResult(effects, target, subject, rolled.Table, rolled.Result);
                break;
        }
        return EffectStep.Continue;

        bool Roll(RollTableEffect table, out int result)
        {
            result = 0;
            if (!TryRoll(DescribeTableRoll(table, target, space, player),
                effects, frame, out var rolls))
                return false;
            result = rolls.Sum();
            return true;
        }
    }

    private int RollDie(int sides = 6)
    {
        var roll = random.Roll(sides);
        if (roll < 1 || roll > sides)
            throw new InvalidOperationException($"The die must return a value between 1 and {sides}.");

        return roll;
    }
    public bool Succeeds(DiceTrial trial, int result, Func<DiceRange, bool>? eligible = null)
    {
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
        LastTableRoll = table.Context == "stat_check" ? (int)Math.Clamp(adjustedRoll, 0, int.MaxValue) : roll;
        var range = table.Ranges.FirstOrDefault(range => tableRoll >= range.Minimum && tableRoll <= range.Maximum);
        if (range is not null)
            effects.Push(range.Effects, target);
    }
}
