using System;
using System.Collections.Generic;
using System.Linq;
using MagicznyMiecz.Gameplay;

internal static class ComponentChecks
{
    public static void Run()
    {
        CheckEffectSequence();
        CheckNavigation();
        Console.WriteLine("MATCH_COMPONENT_CHECKS_OK");
    }

    private static void CheckEffectSequence()
    {
        var sequence = new EffectSequence();
        var target = new EffectTarget(new CardView("item", "Test item", ""), 1);
        var first = new ChangeStatEffect("gold", 1);
        var second = new ChangeStatEffect("gold", 2);
        var tail = new ChangeStatEffect("gold", 3);
        var choice = new ChooseEffect(new[]
        {
            new EffectOption(new[] { first }, Id: "unavailable"),
            new EffectOption(new[] { first, second }, Id: "apply")
        }, Optional: true);
        var observed = new List<EffectFrame>();
        var completion = new FinishFieldEntry("test_field");
        var completions = new List<(bool, EffectCompletion?)>();

        sequence.Begin(new[] { tail }, completion);
        sequence.Push(choice, target);
        sequence.Run(Execute, Finish);
        Require(completions.Count == 0 && observed.Count == 0, "decision must suspend the pending tail");
        Require(sequence.Options(Available).Single().Index == 1, "available option must retain its original index");

        sequence.Choose(1, Available);
        sequence.Run(Execute, Finish);
        Require(observed.SequenceEqual(new[] { new EffectFrame(first, target), new EffectFrame(second, target), new EffectFrame(tail, default) }),
            "selected player and card must survive the decision and stay local to its children");
        Require(completions.SequenceEqual(new (bool, EffectCompletion?)[] { (false, completion) }), "normal completion must run once");

        observed.Clear();
        sequence.Begin(new MatchEffect[] { new WinMatchEffect(), tail }, completion);
        sequence.Run(Execute, Finish);
        Require(observed.Count == 0 && completions.SequenceEqual(new (bool, EffectCompletion?)[] { (false, completion), (true, completion) }), "win must discard the pending tail");

        bool Available(EffectOption option, EffectTarget context) =>
            context == target && option.Id == "apply";

        EffectStep Execute(EffectFrame frame)
        {
            if (frame.Effect is ChooseEffect decision)
                return sequence.OfferAvailable(decision, frame.Target, Available);
            if (frame.Effect is WinMatchEffect)
                return EffectStep.Win;
            observed.Add(frame);
            return EffectStep.Continue;
        }

        void Finish(bool won, EffectCompletion? complete) => completions.Add((won, complete));
    }

    private static void CheckNavigation()
    {
        var first = new BoardSpace("start", "Start", new[]
        {
            new BoardLink("bend", "east", ContinueAs: "north",
                Requirements: new[] { new StatRequirement("power", 2) }, RequiredCards: new[] { "key" })
        });
        var bend = new BoardSpace("bend", "Bend", new[]
        {
            new BoardLink("end", "north", Requirements: Array.Empty<StatRequirement>(), RequiredCards: Array.Empty<string>())
        });
        var end = new BoardSpace("end", "End", Array.Empty<BoardLink>());
        var navigation = new BoardNavigation(new[] { first, bend, end }.ToDictionary(space => space.Id));
        var player = new PlayerState("A", first.Id, 0, new Dictionary<string, int> { ["power"] = 2 },
            Array.Empty<CardView>(), null);

        Require(navigation.FindDestinations(player, 2).Count == 0, "a route requires its declared item");
        player = player with { Inventory = new[] { new CardView("key", "Test key", "") } };
        Require(navigation.FindDestinations(player, 2).SetEquals(new[] { end.Id }), "the next step must follow the declared turn");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
