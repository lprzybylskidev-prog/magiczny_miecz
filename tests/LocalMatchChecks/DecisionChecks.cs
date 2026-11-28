using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MagicznyMiecz.Gameplay;

internal static class DecisionChecks
{
    public static void Run(string path)
    {
        var catalog = LocalMatchCatalog.Read(File.ReadAllText(path));
        var setup = catalog.CreateDraft().Setup;
        const string destination = "podstawka.grod";
        const string unavailable = "00000000000000000000000000000001";
        const string nested = "00000000000000000000000000000002";
        var origin = setup.Spaces.First(space => space.Links.Any(link => link.Destination == destination));
        var match = Create(setup);
        match.AcceptTurn();
        match.RollForMovement();
        match.MoveTo(destination);
        match.ResolveSpace();
        var initial = match.ActivePlayer.Stats["gold"];
        var decision = match.Decision!;
        Check(decision.Kind == DecisionKind.Action && decision.Source == destination && decision.Player == 0 &&
            decision.Optional && decision.Options.Select(option => option.Index).SequenceEqual(new[] { 1, 2 }),
            "unaffordable options must be filtered without renumbering");
        Check(match.ChoiceOptions.Select(option => option.Label).SequenceEqual(new[] { "Wróżbita", "Złoto +1" }),
            "the renderer must preserve migrated captions and describe options without captions");
        Reject<InvalidOperationException>(() => match.ChooseOption(unavailable),
            "an unavailable stable option ID must be rejected");
        var first = decision.Options[0].Id;
        match.ChooseOption(first);
        Check(match.Decision is { Optional: false, Kind: DecisionKind.Action, Source: destination } inside &&
              inside.Options is [{ Id: nested, Effects: [ChangeStatEffect { Stat: "gold", Amount: 4 }] }],
            "the nested decision must expose its own ID and consequences before applying them");
        Check(match.ActivePlayer.Stats["gold"] == initial, "offering an option must leave the reward pending");
        match.ChooseOption(nested);
        Check(match.ActivePlayer.Stats["gold"] == initial + 4 && match.Decision is { Optional: true } resumed &&
            resumed.Options.Select(option => option.Id).SequenceEqual(decision.Options.Select(option => option.Id)),
            "selection must resume the original repeatable decision with the same IDs");
        match.SkipChoice();
        Check(match.Decision is null && match.Phase == TurnPhase.End, "skipping concludes the resumed decision");

        var field = setup.Spaces.Single(space => space.Id == destination);
        var effect = (ChooseEffect)field.Effects!.Single();
        Reject<ArgumentException>(() => WithChoice(effect with { Options = new[] { effect.Options[0], effect.Options[0] } }),
            "loaded choices with duplicate IDs must be rejected");
        Reject<ArgumentException>(() => WithChoice(effect with { Options = new[] { effect.Options[0] with { Id = "invalid" } } }),
            "loaded choices with malformed IDs must be rejected");
        Reject<ArgumentException>(() => WithChoice(effect with { Source = "missing_source" }),
            "loaded choices with missing sources must be rejected");
        Console.WriteLine("MATCH_DECISIONS_OK");

        LocalMatch Create(MatchSetup input) => new(input with
        {
            Players = new[] { new LocalPlayer("A", origin.Id), new LocalPlayer("B", origin.Id) }
        }, () => 1, new Random(7), null, catalog.ChoiceCaptions);

        void WithChoice(ChooseEffect changed) => Create(setup with
        {
            Spaces = setup.Spaces.Select(space => space == field ? space with { Effects = new[] { changed } } : space).ToArray()
        });
    }

    private static void Reject<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException(message);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
