#nullable enable

using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using MagicznyMiecz.Gameplay;

namespace MagicznyMiecz;

public partial class Bootstrap : Control
{
    private const string TestScenario = "res://assets/scenarios/stage5_base.json";
    [Signal] public delegate void MovementRolledEventHandler(int result);
    [Signal] public delegate void PlayerMovedEventHandler(string destination);
    [Signal] public delegate void CardsDrawnEventHandler(long count);
    [Signal] public delegate void TurnPassedEventHandler(int nextPlayer);
    [Signal] public delegate void MatchFinishedEventHandler(int winner);

    private static readonly JsonSerializerOptions ScenarioJson = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowOutOfOrderMetadataProperties = true
    };

    private VBoxContainer _panel = null!;
    private MatchBoard _board = null!;
    private FileDialog _scenarioDialog = null!;

    public override void _Ready()
    {
        GetNode<Label>("Title").Hide();
        BuildScreen();
        var args = OS.GetCmdlineUserArgs();
        var optionIndex = Array.IndexOf(args, "--local-match");

        if (optionIndex < 0)
            ShowStart();
        else if (optionIndex + 1 == args.Length)
            ShowStart("Po --local-match podaj ścieżkę do pliku JSON.");
        else
            LoadScenario(args[optionIndex + 1]);

        GD.Print("BOOTSTRAP_READY");
    }

    private void BuildScreen()
    {
        var margin = new MarginContainer();
        AddChild(margin);
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "top", "right", "bottom" })
            margin.AddThemeConstantOverride($"margin_{side}", 24);

        var layout = new HBoxContainer();
        layout.AddThemeConstantOverride("separation", 24);
        margin.AddChild(layout);
        _board = new MatchBoard { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.8f };
        layout.AddChild(_board);

        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            FollowFocus = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        layout.AddChild(scroll);
        _panel = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _panel.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(_panel);
        _scenarioDialog = new FileDialog
        {
            Title = "Wybierz scenariusz",
            Access = FileDialog.AccessEnum.Filesystem,
            FileMode = FileDialog.FileModeEnum.OpenFile,
            Filters = new[] { "*.json ; Scenariusze JSON" }
        };
        _scenarioDialog.FileSelected += LoadScenario;
        AddChild(_scenarioDialog);
    }

    private MatchSetup ReadScenario(string path)
    {
        var json = path == TestScenario ? Godot.FileAccess.GetFileAsString(path) : File.ReadAllText(path);
        return JsonSerializer.Deserialize<MatchSetup>(json, ScenarioJson)
            ?? throw new JsonException("Plik scenariusza jest pusty.");
    }

    private void LoadScenario(string path) => LoadScenario(path, null);

    private void LoadScenario(string path, MatchTestPreset? preset)
    {
        try
        {
            var setup = ReadScenario(path);
            if (preset is not null)
            {
                if (preset.Starts.Count != setup.Players.Count || !setup.Spaces.Any(space => space.Id == preset.Finish))
                    throw new ArgumentException("Wariant testowy wymaga pól startowych i końcowego.");
                setup = setup with
                {
                    Players = setup.Players.Select((player, index) =>
                    {
                        var inventory = preset.SwapEquipment ? setup.Players[1 - index].InitialCards : player.InitialCards;
                        return player with
                        {
                            StartSpace = preset.Starts[index],
                            InitialCards = index == setup.FirstPlayer && preset.ExtraItem is { } item
                                ? (inventory ?? Array.Empty<string>()).Append(item).ToArray()
                                : inventory
                        };
                    }).ToArray(),
                    Spaces = setup.Spaces.Select(space => space with { IsFinish = space.Id == preset.Finish }).ToArray(),
                    Description = $"Cel testowy: zdobądź {setup.ProgressGoal} pkt postępu i zakończ turę na polu " +
                        $"{setup.Spaces.First(space => space.Id == preset.Finish).Name}."
                };
            }
            var match = new LocalMatch(setup, () => Random.Shared.Next(1, 7));
            Render(match, setup);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or ArgumentException or JsonException)
        {
            ShowStart(error.Message);
            GD.PrintErr(error.Message);
        }
    }

    private void ShowStart(string? error = null)
    {
        ClearScreen();
        _board.Hide();
        Heading("Magiczny Miecz");
        Line("Gra lokalna dla dwóch osób przy jednym komputerze.");
        if (error is not null)
        {
            Line("Nie udało się wczytać scenariusza.");
            Line(error);
        }
        if (Godot.FileAccess.FileExists(TestScenario))
        {
            AddButton("Partia testowa · Dolny Krąg", () => LoadScenario(TestScenario));
            try
            {
                foreach (var preset in ReadScenario(TestScenario).TestPresets ?? Array.Empty<MatchTestPreset>())
                    AddButton($"Partia testowa · {preset.Name}", () => LoadScenario(TestScenario, preset));
            }
            catch (JsonException)
            {
                Line("Nie udało się odczytać wariantów testowych z katalogu.");
            }
        }
        AddButton("Wybierz scenariusz", OpenScenarioDialog);
        _panel.GetChildren().OfType<Button>().First().GrabFocus();
    }

    private void OpenScenarioDialog() => _scenarioDialog.PopupCenteredRatio(0.8f);

    private void ClearScreen()
    {
        foreach (var child in _panel.GetChildren())
        {
            _panel.RemoveChild(child);
            child.QueueFree();
        }
    }

    private void Render(LocalMatch match, MatchSetup setup)
    {
        ClearScreen();
        _board.SetMatch(match, setup);

        Heading(match.Phase == TurnPhase.Finished
            ? $"Zwycięzca: {match.Winner!.Name}"
            : $"Tura: {match.ActivePlayer.Name}");
        if (match.Phase == TurnPhase.SpellReaction)
        {
            Line($"Rzucono zaklęcie. Reakcja: {match.ReactionPlayer}.");
            if (!match.HasAcceptedReaction)
                AddAction(match, setup, "Przejmij reakcję", match.AcceptSpellReaction);
            else
            {
                if (match.MayCounter)
                    AddAction(match, setup, "Anuluj zaklęcie", () => match.ResolveSpellReaction(true));
                AddAction(match, setup, "Przepuść zaklęcie", () => match.ResolveSpellReaction(false));
            }
            _panel.GetChildren().OfType<Button>().First().GrabFocus();
            return;
        }
        if (match.Phase == TurnPhase.Handoff && !string.IsNullOrWhiteSpace(setup.Description))
            Line(setup.Description);

        if (match.Phase != TurnPhase.Handoff)
        {
            for (var index = 0; index < match.Players.Count; index++)
            {
                var player = match.Players[index];
                Line($"{index + 1}. {player.Name} · {match.SpaceName(player.SpaceId)} · Postęp: {player.Progress}/{match.ProgressGoal}");
                if (player.Marker is { } marker)
                    Line(marker);
                if (match.AlignmentMarker(index) is { } alignmentMarker)
                    Line(alignmentMarker);
                if (player.Stats.Count > 0)
                    Line(string.Join(" · ", player.Stats.Select(stat => $"{match.StatName(stat.Key)}: {stat.Value}")));
                if (player.Inventory.Count > 0)
                    Line($"Ekwipunek: {string.Join(", ", player.Inventory.Select(card => card.Name))}");
            }

            Line(match.CurrentSpace.Name);
            if (!string.IsNullOrWhiteSpace(match.CurrentSpace.Description))
                Line(match.CurrentSpace.Description);
            if (match.CurrentSpace.IsFinish && match.Phase != TurnPhase.Finished)
                Line("Pole końcowe");

            if (match.LastRoll is int roll)
                Line($"Rzut: {roll}");
            if (match.LastTableRoll is int tableRoll)
                Line($"Rzut dla zdarzenia: {tableRoll}");

            if (match.LastChallenge is { } challenge)
            {
                var result = challenge.Outcome switch
                {
                    ChallengeOutcome.Success => "Sukces",
                    ChallengeOutcome.Failure => "Niepowodzenie",
                    _ => "Remis"
                };
                var threshold = challenge.OpponentRoll is int opposingRoll
                    ? $"rzut przeciwnika {opposingRoll}, wynik przeciwnika {challenge.Target}"
                    : $"próg {challenge.Target}";
                Line($"Próba ({match.StatName(challenge.Stat)}): rzut {challenge.Roll}, wynik {challenge.Total}, " +
                    $"{threshold}. {result}.");
            }

            if (match.NextEncounter is { } encounter)
            {
                Heading($"Karta na polu ({match.EncounterCount})");
                if (LoadAssetTexture(setup.Cards?.FirstOrDefault(card => card.Id == encounter.Id)?.Image) is { } image)
                {
                    _panel.AddChild(new TextureRect
                    {
                        Texture = image,
                        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                        CustomMinimumSize = new Vector2(0, 140),
                        MouseFilter = MouseFilterEnum.Ignore
                    });
                }
                Line(encounter.Name);
                if (!string.IsNullOrWhiteSpace(encounter.Description))
                    Line(encounter.Description);
                foreach (var card in match.OtherEncounterCards)
                {
                    Line($"Na polu: {card.Name}");
                    if (!string.IsNullOrWhiteSpace(card.Description))
                        Line(card.Description);
                }
            }
        }

        if (match.Phase == TurnPhase.Finished)
        {
            AddButton("Zagraj ponownie", () => Render(new LocalMatch(setup, () => Random.Shared.Next(1, 7)), setup));
            AddButton("Wybierz inny scenariusz", () => ShowStart());
        }
        else
        {
            if (!match.MustDiscard)
                ShowTurnAction(match, setup);
            ShowHand(match, setup);
        }
        _panel.GetChildren().OfType<Button>().FirstOrDefault()?.GrabFocus();
    }

    private void ShowTurnAction(LocalMatch match, MatchSetup setup)
    {
        if (match.ChoicePrompt is { } prompt)
        {
            Heading(prompt);
            foreach (var option in match.ChoiceOptions)
                AddAction(match, setup, option.Label, () => match.ChooseOption(option.Index));
            if (match.CanSkipChoice)
                AddAction(match, setup, "Pomiń", match.SkipChoice);
            return;
        }

        foreach (var sale in match.SaleOptions)
            AddAction(match, setup, $"Zamień na złoto: {sale.Label}", () => match.SellItem(sale.Index));

        switch (match.Phase)
        {
            case TurnPhase.Handoff:
                AddAction(match, setup, "Przejmij turę", match.AcceptTurn);
                break;
            case TurnPhase.Roll:
                AddAction(match, setup, "Rzuć kością", () =>
                {
                    match.RollForMovement();
                    EmitSignal(SignalName.MovementRolled, match.LastRoll!.Value);
                });
                break;
            case TurnPhase.Move:
                Line("Wybierz pole docelowe");
                foreach (var space in match.Destinations)
                    AddAction(match, setup, space.Name, () =>
                    {
                        match.MoveTo(space.Id);
                        EmitSignal(SignalName.PlayerMoved, space.Id);
                    });
                break;
            case TurnPhase.Resolve:
                AddAction(match, setup, "Rozpatrz pole", match.ResolveSpace);
                if (match.CanMeetOtherPlayer)
                    AddAction(match, setup, "Spotkaj drugiego gracza", match.MeetOtherPlayer);
                if (match.CanStealSpell)
                    AddAction(match, setup, "Zabierz losowe zaklęcie zamiast ataku", match.StealSpell);
                break;
            case TurnPhase.Encounter:
                AddAction(match, setup, "Rozpatrz kartę", match.ResolveEncounter);
                break;
            case TurnPhase.End:
                if (match.ActivePlayer.Marker is { } marker)
                    Line($"{marker} · tura bez ruchu");
                if (match.LastRoll.HasValue && !match.HasMoved)
                    Line("Brak dostępnej trasy.");
                AddAction(match, setup, "Oddaj turę", match.EndTurn);
                break;
        }
    }

    private void ShowHand(LocalMatch match, MatchSetup setup)
    {
        var hand = match.VisibleHand;
        if (hand.Count == 0 && match.HandCapacity is null)
            return;

        var capacity = match.HandCapacity;
        Heading(capacity is int limit ? $"Twoja ręka · {hand.Count}/{limit}" : "Twoja ręka");
        if (match.MustDiscard)
            Line("Wybierz kartę do odrzucenia, aby kontynuować.");

        for (var index = 0; index < hand.Count; index++)
        {
            var card = hand[index];
            var cardIndex = index;
            Line(card.Name);
            if (!string.IsNullOrWhiteSpace(card.Description))
                Line(card.Description);
            if (match.MustDiscard)
                AddAction(match, setup, $"Odrzuć: {card.Name}", () => match.DiscardExcessCard(cardIndex));
            else if (card.CanPlay)
                AddAction(match, setup, $"Zagraj: {card.Name}", () => match.PlayHandCard(cardIndex));
        }
    }

    private void Heading(string text)
    {
        var label = Line(text);
        label.AddThemeFontSizeOverride("font_size", 28);
    }

    private Label Line(string text)
    {
        var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _panel.AddChild(label);
        return label;
    }

    internal static Texture2D? LoadAssetTexture(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Split('/').Any(part => part is "" or "." or "..")
            || !System.IO.Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase)
            && !System.IO.Path.GetExtension(path).Equals(".jpg", StringComparison.OrdinalIgnoreCase))
            return null;

        var resource = $"res://assets/{path}";
        return ResourceLoader.Exists(resource, "Texture2D") ? GD.Load<Texture2D>(resource) : null;
    }

    private Button AddButton(string text, Action pressed)
    {
        var button = new Button { Text = text };
        button.Pressed += pressed;
        _panel.AddChild(button);
        return button;
    }

    private void AddAction(LocalMatch match, MatchSetup setup, string text, Action action)
    {
        AddButton(text, () =>
        {
            var previousPhase = match.Phase;
            var remaining = match.Decks.Sum(deck => (long)deck.Remaining);
            action();
            Render(match, setup);
            var drawnCount = remaining - match.Decks.Sum(deck => (long)deck.Remaining);
            if (drawnCount > 0)
                EmitSignal(SignalName.CardsDrawn, drawnCount);
            if (match.Phase == TurnPhase.Handoff && previousPhase != TurnPhase.Handoff)
                EmitSignal(SignalName.TurnPassed, match.ActivePlayerIndex);
            if (match.Phase == TurnPhase.Finished && previousPhase != TurnPhase.Finished)
                EmitSignal(SignalName.MatchFinished, match.ActivePlayerIndex);
        });
    }
}
