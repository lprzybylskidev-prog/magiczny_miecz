#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal readonly record struct EffectTarget(CardView? Card, int? Player,
    ChallengeEffect? Combat = null, bool CombatLossHandled = false);
internal readonly record struct EffectFrame(MatchEffect Effect, EffectTarget Target);
internal enum EffectStep { Continue, Suspend, Win }

internal sealed class EffectSequence
{
    private readonly Stack<EffectFrame> _pending = new();
    private EffectCompletion? _complete;
    private PendingEffectDecision? _decision;

    public static EffectOption Option(MatchEffect effect, string? id = null, DecisionTarget? target = null, int? value = null) =>
        new(Array.AsReadOnly(new[] { effect }), Id: id, Target: target, Value: value);

    public ChooseEffect? Choice => _decision?.Choice;
    public EffectTarget ChoiceTarget => _decision?.Target ?? default;

    public EffectSequenceState Capture() => new(_pending.ToArray(), _complete, _decision);

    public void Restore(EffectSequenceState state)
    {
        _pending.Clear();
        for (var index = state.Pending.Length - 1; index >= 0; index--)
            _pending.Push(state.Pending[index]);
        _complete = state.Completion;
        _decision = state.Decision;
    }

    public void Begin(IReadOnlyList<MatchEffect> effects, EffectCompletion? complete)
    {
        _complete = complete;
        Push(effects);
    }

    public void Push(MatchEffect effect, EffectTarget target = default) => _pending.Push(new(effect, target));

    public void Push(IReadOnlyList<MatchEffect> effects, EffectTarget target = default)
    {
        for (var index = effects.Count - 1; index >= 0; index--)
            Push(effects[index], target);
    }

    public void Clear() => _pending.Clear();

    public void Offer(ChooseEffect choice, EffectTarget target = default, MatchEffect? onDecline = null) =>
        _decision = new(choice, target, onDecline);

    public EffectStep OfferAvailable(ChooseEffect choice, EffectTarget target, Func<EffectOption, EffectTarget, bool> available)
    {
        if (!choice.Options.Any(option => available(option, target)))
            return EffectStep.Continue;
        Offer(choice, target);
        return EffectStep.Suspend;
    }

    public static string OptionId(EffectOption option, int index) =>
        option.Id ?? index.ToString(CultureInfo.InvariantCulture);

    public IEnumerable<(int Index, EffectOption Option)> Options(Func<EffectOption, EffectTarget, bool> available)
    {
        if (_decision is not { } decision)
            return Array.Empty<(int, EffectOption)>();
        return decision.Choice.Options.Select((option, index) => (Option: option, Index: index))
            .Where(entry => available(entry.Option, decision.Target))
            .Select(entry => (entry.Index, entry.Option));
    }

    public int IndexOf(string id, Func<EffectOption, EffectTarget, bool> available)
    {
        foreach (var (index, option) in Options(available))
            if (OptionId(option, index) == id)
                return index;
        throw new InvalidOperationException("The option is unavailable.");
    }

    public void Choose(int index, Func<EffectOption, EffectTarget, bool> available)
    {
        if (_decision is not { } decision || index < 0 || index >= decision.Choice.Options.Count ||
            !available(decision.Choice.Options[index], decision.Target))
            throw new InvalidOperationException("The option is unavailable.");

        _decision = null;
        if (decision.Choice.Repeat)
            Push(decision.Choice, decision.Target);
        Push(decision.Choice.Options[index].Effects, decision.Target);
    }

    public void Skip()
    {
        if (_decision is not { Choice.Optional: true } decision)
            throw new InvalidOperationException("The choice cannot be skipped.");
        _decision = null;
        if (decision.OnDecline is { } continuation)
            Push(continuation, decision.Target);
    }

    public void Run(Func<EffectFrame, EffectStep> execute, Action<bool, EffectCompletion?> finish)
    {
        while (_pending.TryPop(out var frame))
        {
            switch (execute(frame))
            {
                case EffectStep.Suspend:
                    return;
                case EffectStep.Win:
                    Clear();
                    Finish(won: true);
                    return;
            }
        }
        Finish(won: false);

        void Finish(bool won)
        {
            var complete = _complete;
            _complete = null;
            finish(won, complete);
        }
    }
}
