#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using MagicznyMiecz.Gameplay;

internal static class SnapshotMatrixChecks
{
    public static void Run(string path, HashSet<string> coverage)
    {
        var text = File.ReadAllText(path);
        var catalog = LocalMatchCatalog.Read(text);
        VerifyPublishedFrames(text, catalog);
        var comparisons = 0;
        var alternatives = 0;
        var equivalentRandomResults = 0;
        var journalChecks = 0;
        const int runs = 12;
        for (var run = 0; run < runs; run++)
        {
            var seats = catalog.CharacterIds.Skip(run % catalog.CharacterIds.Count)
                .Concat(catalog.CharacterIds).Distinct().Take(run % 2 == 0 ? 2 : 6).ToArray();
            var seed = (ulong)(8107 + run);
            var live = Start(catalog, seats, seed);
            var choices = new Random(500 + run);
            var history = new List<Action<LocalMatch>>();
            var checkpoints = new Dictionary<int, byte[]>();
            live.JournalCheckpoint += (position, resume) =>
                checkpoints.Add(position, live.Capture(withJournal: false, resumeEffects: resume).Write());
            for (var step = 0; step < 220 && live.Phase != TurnPhase.Finished; step++)
            {
                var operation = Next(live, choices, coverage, step);
                var snapshot = live.Capture().Write();
                var restored = Restore(catalog, snapshot, run, step, live);
                restored.ConfigureRandom(true);
                Equal(snapshot, restored, run, step, "restore");
                if (live.PendingRoll is not null || live.PendingDraw is not null)
                {
                    CompareRandomResult(live, snapshot, catalog, $"run {run}, step {step}");
                    equivalentRandomResults++;
                }
                if (live.Decision is not null || live.Phase == TurnPhase.SpellReaction && live.HasAcceptedReaction)
                    alternatives += CompareResponses(live, snapshot, catalog, seats, seed, history, run, step);
                var journalStart = live.Events.Count;
                operation(live);
                operation(restored);
                Equal(live.Capture().Write(), restored, run, step, "resume");
                foreach (var entry in live.Events.Capture()[journalStart..])
                {
                    if (!checkpoints.Remove(entry.Position, out var checkpoint))
                        throw new InvalidOperationException($"Missing checkpoint for {entry.Kind} in {path}, run {run}, step {step}.");
                    var rewound = Restore(catalog, checkpoint, run, step, live);
                    rewound.ConfigureRandom(true);
                    rewound.Events.Restore(live.Events.Prefix(entry.Position + 1));
                    rewound.ResumeCheckpoint();
                    rewound.AdvanceAutomatic();
                    Equal(live.Capture().Write(), rewound, run, step, $"rewind {entry.Kind}/{entry.Position}");
                    journalChecks++;
                }
                if (checkpoints.Count != 0)
                    throw new InvalidOperationException("Checkpoint outside the current operation.");
                history.Add(operation);
                comparisons++;
            }
        }
        Console.WriteLine($"MATCH_DEV_RANDOM_EQUIVALENCE_OK comparisons={equivalentRandomResults}");
        Console.WriteLine($"MATCH_JOURNAL_MATRIX_OK checkpoints={journalChecks}");
        Console.WriteLine($"MATCH_SNAPSHOT_MATRIX_OK comparisons={comparisons} responses={alternatives} {string.Join(", ", coverage.Order())}");
    }

    internal static void CompareRandomResult(LocalMatch live, byte[] snapshot, LocalMatchCatalog catalog, string context)
    {
        var saved = MatchSnapshot.Read(snapshot);
        var random = new MatchRandom(saved.RandomState);
        var ordinary = catalog.Restore(saved);
        var selected = catalog.Restore(saved);
        ordinary.ConfigureRandom(true);
        selected.ConfigureRandom(true);
        if (live.PendingRoll is { } roll)
        {
            var dice = Enumerable.Range(0, roll.Count).Select(_ => random.Roll(roll.Sides)).ToArray();
            ordinary.ResolveRoll(null);
            selected.ResolveRoll(dice);
        }
        else if (live.PendingDraw is { } draw)
        {
            var options = live.DrawOptions;
            var result = draw.Operation switch
            {
                CardSelectionOperation.Deck => DeckOrder(options).Take(draw.Count).ToArray(),
                CardSelectionOperation.FirstPlayer => [random.Next(options.Count)],
                CardSelectionOperation.OpponentHand => StealOrder(options, draw.Count),
                _ => throw new InvalidOperationException("Unexpected in-match draw.")
            };
            ordinary.ResolveDraw(null);
            selected.ResolveDraw(result);
        }

        var expected = JsonNode.Parse(ordinary.Capture().Write())!.AsObject();
        var actual = JsonNode.Parse(selected.Capture().Write())!.AsObject();
        // Selecting a result can leave the generator unadvanced.
        actual["randomState"] = expected["randomState"]!.DeepClone();
        if (!JsonNode.DeepEquals(expected, actual))
            throw new InvalidOperationException($"Manual and natural results differ in {context}, " +
                $"roll {live.PendingRoll}, draw {live.PendingDraw}.");

        IEnumerable<int> DeckOrder(IReadOnlyList<CardDrawOption> options)
        {
            var recycled = options.Where(option => option.Recycled).Select(option => option.Id).ToArray();
            random.Shuffle(recycled);
            return options.Where(option => !option.Recycled).Select(option => option.Id).Concat(recycled);
        }

        int[] StealOrder(IReadOnlyList<CardDrawOption> options, int count)
        {
            var remaining = options.Select(option => option.Id).ToList();
            var result = new int[count];
            for (var index = 0; index < result.Length; index++)
            {
                var slot = random.Next(remaining.Count);
                result[index] = remaining[slot];
                remaining.RemoveAt(slot);
            }
            return result;
        }
    }

    private static LocalMatch Start(LocalMatchCatalog catalog, string[] seats, ulong seed)
    {
        var match = catalog.CreateMatch(seats, new MatchRandom(seed));
        match.ConfigureRandom(true);
        return match;
    }

    private static int CompareResponses(LocalMatch live, byte[] snapshot, LocalMatchCatalog catalog, string[] seats,
        ulong seed, IReadOnlyList<Action<LocalMatch>> history, int run, int step)
    {
        var replies = live.ViewFor(live.Controller).Actions;
        if (replies.Count < 2)
            return 0;

        for (var index = 0; index < replies.Count; index++)
        {
            var baseline = Start(catalog, seats, seed);
            foreach (var previous in history)
                previous(baseline);
            var restored = Restore(catalog, snapshot, run, step, live);
            restored.ConfigureRandom(true);
            Equal(snapshot, baseline, run, step, "uninterrupted replay");
            var action = ExecuteAt(index, replies[index]);
            action(baseline);
            action(restored);
            Equal(baseline.Capture().Write(), restored, run, step, $"response {replies[index].Kind}/{replies[index].Option}");
        }
        return replies.Count;
    }

    private static void VerifyPublishedFrames(string source, LocalMatchCatalog catalog)
    {
        var types = typeof(MatchEffect).GetCustomAttributes<JsonDerivedTypeAttribute>()
            .Select(attribute => attribute.TypeDiscriminator).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var definitions = Effects(JsonNode.Parse(source, documentOptions: new JsonDocumentOptions
        {
            MaxDepth = MatchSetupJson.MaxCatalogDepth
        })!["setup"]).ToArray();
        var match = catalog.CreateMatch(catalog.CharacterIds.Take(2).ToArray(), new MatchRandom(20UL));
        var document = JsonNode.Parse(match.Capture().Write())!;
        document["state"]!["effects"]!["pending"] = new JsonArray(definitions
            .Select(effect => JsonSerializer.SerializeToNode(new { effect, target = default(EffectTarget) }, MatchSetupJson.Options))
            .ToArray());
        var restored = catalog.Restore(MatchSnapshot.Read(JsonSerializer.SerializeToUtf8Bytes(document)));
        var result = restored.Capture().Write();
        var frames = JsonNode.Parse(result)!["state"]!["effects"]!["pending"]!.AsArray();
        if (frames.Count != definitions.Length)
            throw new InvalidOperationException("The snapshot codec changed the number of published effects.");
        foreach (var (original, frame) in definitions.Zip(frames))
            if (!Includes(original, frame?["effect"]))
                throw new InvalidOperationException($"Published effect changed from {original.ToJsonString()} to {frame?["effect"]?.ToJsonString()}.");
        Equal(result, catalog.Restore(MatchSnapshot.Read(result)), 0, 0, "published frames");
        Console.WriteLine($"MATCH_SNAPSHOT_PUBLISHED_FRAMES_OK effects={definitions.Length}");

        IEnumerable<JsonObject> Effects(JsonNode? node)
        {
            if (node is JsonObject item)
            {
                if (item["type"] is JsonValue name && name.TryGetValue<string>(out var kind) && types.Contains(kind))
                    yield return item;
                foreach (var property in item)
                    foreach (var effect in Effects(property.Value))
                        yield return effect;
            }
            else if (node is JsonArray list)
                foreach (var child in list)
                    foreach (var effect in Effects(child))
                        yield return effect;
        }

        static bool Includes(JsonNode? expected, JsonNode? actual) => expected switch
        {
            JsonObject item => actual is JsonObject result && item.All(pair =>
                result.TryGetPropertyValue(pair.Key, out var value) && (Includes(pair.Value, value) ||
                    pair.Key == "kind" && pair.Value is JsonValue before && value is JsonValue after &&
                    before.TryGetValue<string>(out var left) && after.TryGetValue<string>(out var right) &&
                    Enum.TryParse<DecisionKind>(left, ignoreCase: true, out var kind) && right == kind.ToString())),
            JsonArray list => actual is JsonArray result && result.Count == list.Count &&
                list.Zip(result).All(pair => Includes(pair.First, pair.Second)),
            _ => JsonNode.DeepEquals(expected, actual)
        };
    }

    public static void RequireAllContinuations(HashSet<string> coverage)
    {
        var expected = Enum.GetValues<DecisionKind>().Select(value => $"decision/{value}")
            .Concat(Enum.GetValues<DiceOperation>().Select(value => $"dice/{value}"))
            .Concat(Enum.GetValues<CardSelectionOperation>().Where(value => value != CardSelectionOperation.Character)
                .Select(value => $"draw/{value}"));
        var missing = expected.Except(coverage).ToArray();
        if (missing.Length > 0)
            throw new InvalidOperationException("Missing runtime continuations: " + string.Join(", ", missing));
        Console.WriteLine("MATCH_SNAPSHOT_CONTINUATIONS_OK");
    }

    private static LocalMatch Restore(LocalMatchCatalog catalog, byte[] bytes, int run, int step, LocalMatch live)
    {
        try
        {
            return catalog.Restore(MatchSnapshot.Read(bytes));
        }
        catch (Exception error)
        {
            var details = $"Snapshot restore failed in run {run}, step {step}, phase {live.Phase}, " +
                $"field {live.CurrentSpace.Id}, decision {live.Decision?.Kind}, roll {live.PendingRoll}, draw {live.PendingDraw}.";
            throw new InvalidOperationException(details, error);
        }
    }

    private static Action<LocalMatch> Next(LocalMatch match, Random choices, HashSet<string> coverage, int step)
    {
        if (match.PendingRoll is { } roll)
        {
            coverage.Add($"dice/{roll.Operation}");
            var selected = step % 3 == 0 ? null :
                Enumerable.Range(0, roll.Count).Select(_ => choices.Next(1, roll.Sides + 1)).ToArray();
            return current => current.ResolveRoll(selected);
        }
        if (match.PendingDraw is { } draw)
        {
            coverage.Add($"draw/{draw.Operation}");
            var selected = step % 3 == 0 ? null : match.DrawOptions
                .OrderBy(option => option.Recycled).ThenBy(_ => choices.Next()).Take(draw.Count)
                .Select(option => option.Id).ToArray();
            return current => current.ResolveDraw(selected);
        }
        if (match.Phase == TurnPhase.Handoff)
            return current =>
            {
                current.AcceptTurn();
                current.AdvanceAutomatic();
            };
        if (match.Phase == TurnPhase.SpellReaction && !match.HasAcceptedReaction)
            return current => current.AcceptSpellReaction();

        var actions = match.ViewFor(match.Controller).Actions;
        if (match.Decision is { } decision)
            coverage.Add($"decision/{decision.Kind}");
        var position = choices.Next(actions.Count);
        var chosen = actions[position];
        coverage.Add($"intent/{chosen.Kind}");
        return ExecuteAt(position, chosen);
    }

    private static Action<LocalMatch> ExecuteAt(int position, MatchAction chosen) => current =>
        {
            var actual = current.ViewFor(current.Controller).Actions[position];
            if (actual with { Execute = chosen.Execute } != chosen)
                throw new InvalidOperationException($"Restored action differs: {chosen.Kind}, {chosen.Option}.");
            current.Execute(actual);
        };

    private static void Equal(byte[] expected, LocalMatch actual, int run, int step, string phase)
    {
        if (!expected.SequenceEqual(actual.Capture().Write()))
            throw new InvalidOperationException(
                $"Snapshot {phase} differs in run {run}, step {step}, phase {actual.Phase}, decision {actual.Decision?.Kind}.");
    }
}
