#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal readonly record struct EffectTarget(CardView? Card, int? Player);
internal readonly record struct EffectFrame(MatchEffect Effect, EffectTarget Target);
internal enum EffectStep { Continue, Suspend, Win }

internal sealed class EffectSequence
{
    private readonly Stack<EffectFrame> _pending = new();
    private Action<bool>? _complete;
    private (ChooseEffect Choice, EffectTarget Target)? _decision;

    public static EffectOption Option(string label, MatchEffect effect) =>
        new(label, new[] { effect }, Array.Empty<StatRequirement>());

    public ChooseEffect? Choice => _decision?.Choice;

    public void Begin(IReadOnlyList<MatchEffect> effects, Action<bool>? complete)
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

    public void Offer(ChooseEffect choice, EffectTarget target = default) => _decision = (choice, target);

    public EffectStep OfferAvailable(ChooseEffect choice, EffectTarget target, Func<EffectOption, EffectTarget, bool> available)
    {
        if (!choice.Options.Any(option => available(option, target)))
            return EffectStep.Continue;
        Offer(choice, target);
        return EffectStep.Suspend;
    }

    public IEnumerable<ChoiceOption> Options(Func<EffectOption, EffectTarget, bool> available)
    {
        if (_decision is not { } decision)
            return Array.Empty<ChoiceOption>();
        return decision.Choice.Options.Select((option, index) => (Option: option, Index: index))
            .Where(entry => available(entry.Option, decision.Target))
            .Select(entry => new ChoiceOption(entry.Index, entry.Option.Label));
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
        if (Choice is not { Optional: true })
            throw new InvalidOperationException("The choice cannot be skipped.");
        _decision = null;
    }

    public void Run(Func<EffectFrame, EffectStep> execute, Action<bool, Action<bool>?> finish)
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
