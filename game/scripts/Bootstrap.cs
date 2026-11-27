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
    private const string NewGameScenario = "res://assets/scenarios/dolny_krag.json";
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
    private BoxContainer _setupActions = null!;
    private MatchBoard _board = null!;
    private VBoxContainer _controls = null!;
    private DisplaySettingsService _display = null!;
    private Control _layout = null!;
    private Control _gameScreen = null!;
    private OptionsScreen _options = null!;
    private Control? _focusBeforeOptions;
    private Button _gameOptionsButton = null!;

    public override void _Ready()
    {
        GetNode<Label>("Title").Hide();
        _display = GetNode<DisplaySettingsService>("/root/DisplaySettings");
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
        _gameScreen = new Control { Name = "GameScreen" };
        AddChild(_gameScreen);
        _gameScreen.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _board = new MatchBoard { Name = "MatchBoard", MouseFilter = MouseFilterEnum.Ignore };
        _gameScreen.AddChild(_board);

        var margin = new MarginContainer();
        _gameScreen.AddChild(margin);
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "top", "right", "bottom" })
            margin.AddThemeConstantOverride($"margin_{side}", 24);

        _layout = new Control();
        margin.AddChild(_layout);

        _controls = new VBoxContainer();
        _layout.AddChild(_controls);
        _layout.Resized += LayoutScreen;
        _board.VisibilityChanged += LayoutScreen;
        _gameOptionsButton = AddButton("Opcje", OpenOptions, _controls);
        _gameOptionsButton.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            FollowFocus = true,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        _controls.AddChild(scroll);
        _panel = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _panel.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(_panel);
        _setupActions = new BoxContainer();
        _setupActions.AddThemeConstantOverride("separation", 12);
        _controls.AddChild(_setupActions);
        LayoutScreen();

        _options = GD.Load<PackedScene>("res://scenes/options.tscn").Instantiate<OptionsScreen>();
        _options.Hide();
        _options.BackRequested += CloseOptions;
        AddChild(_options);
    }

    private void OpenOptions()
    {
        _focusBeforeOptions = GetViewport().GuiGetFocusOwner();
        _gameScreen.Hide();
        _options.Open();
    }

    private void CloseOptions()
    {
        _options.Hide();
        _gameScreen.Show();
        if (_focusBeforeOptions is { } previousFocus && IsInstanceValid(previousFocus) && previousFocus.IsVisibleInTree())
            previousFocus.GrabFocus();
        _focusBeforeOptions = null;
    }

    private void LayoutScreen()
    {
        _controls.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _board.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var boardMargin = 24 / _display.EffectiveScale;
        _board.OffsetLeft = boardMargin;
        _board.OffsetTop = boardMargin;
        _board.OffsetRight = -boardMargin;
        _board.OffsetBottom = -boardMargin;
        if (_board.Visible && _layout.Size.X > 0 && _layout.Size.Y > 0)
        {
            var viewport = GetViewport().GetVisibleRect().Size;
            if (viewport.Aspect() < 1.2f)
            {
                _board.AnchorBottom = 0.44f;
                _board.OffsetBottom = -12 / _display.EffectiveScale;
                _controls.AnchorTop = 0.44f;
                _controls.OffsetTop = 12;
            }
            else
            {
                // Use the actual window geometry so changing HUD scale leaves the board's fit intact.
                var windowWidth = GetWindow().Size.X;
                var boardShare = Mathf.Lerp(0.51f, 0.66f, Mathf.Clamp((windowWidth - 1024f) / 896f, 0, 1));
                _board.AnchorRight = boardShare;
                _controls.AnchorLeft = boardShare;
                _controls.OffsetLeft = 16;
            }
        }
        else if (_layout.Size.X > 1200)
        {
            _controls.AnchorLeft = 0.5f;
            _controls.AnchorRight = 0.5f;
            _controls.OffsetLeft = -600;
            _controls.OffsetRight = 600;
        }
        _setupActions.Vertical = _layout.Size.X < 620;
    }

    private static MatchSetup ReadScenario(string path)
    {
        var json = path.StartsWith("res://", StringComparison.Ordinal)
            ? Godot.FileAccess.GetFileAsString(path) : File.ReadAllText(path);
        return JsonSerializer.Deserialize<MatchSetup>(json, ScenarioJson)
            ?? throw new JsonException("Plik scenariusza jest pusty.");
    }

    private static LocalMatch CreateMatch(MatchSetup setup) => new(setup, () => Random.Shared.Next(1, 7));

    private void LoadScenario(string path)
    {
        try
        {
            var setup = ReadScenario(path);
            Render(CreateMatch(setup), setup);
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
        _gameOptionsButton.Hide();
        Heading("Magiczny Miecz");
        if (error is not null)
            Line(error);
        AddButton("Nowa gra", OpenNewGame).GrabFocus();
        AddButton("Opcje", OpenOptions);
        AddButton("Wyjdź z gry", QuitGame);
    }

    private void QuitGame()
    {
        _display.StoreWindowGeometry();
        GetTree().Quit();
    }

    private void OpenNewGame()
    {
        try
        {
            var setup = ReadScenario(NewGameScenario);
            _ = CreateMatch(setup);
            var draft = new NewGameDraft(setup);
            if (draft.Characters.Count < LocalMatch.MinimumPlayers ||
                draft.Characters.Any(character => character.CharacterCard is null) ||
                draft.Characters.Select(character => character.CharacterCard).Distinct().Count() != draft.Characters.Count)
                throw new ArgumentException("Katalog nowej gry wymaga unikatowych kart postaci.");
            ShowNewGame(draft);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or ArgumentException or JsonException)
        {
            ShowStart(error.Message);
            GD.PrintErr(error.Message);
        }
    }

    private void ClearScreen()
    {
        ClearChildren(_panel);
        ClearChildren(_setupActions);
        _setupActions.Hide();
        _gameOptionsButton.Show();
    }

    private static void ClearChildren(Control parent)
    {
        foreach (var child in parent.GetChildren())
        {
            parent.RemoveChild(child);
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
                if (match.MayResistSpell)
                    AddAction(match, setup, "Spróbuj zignorować zaklęcie", match.TryResistSpell);
                else if (match.SpellDefenseRoll is int resistanceRoll)
                    Line($"Ostatni rzut zdolności: {resistanceRoll}");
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
                var progress = setup.Spaces.Any(space => space.IsFinish)
                    ? $" · Postęp: {player.Progress}/{match.ProgressGoal}" : "";
                Line($"{index + 1}. {player.Name} · {match.SpaceName(player.SpaceId)}{progress}");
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
                    _panel.AddChild(CardImage(image, 140));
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
            AddButton("Zagraj ponownie", () => Render(CreateMatch(setup), setup));
            AddButton("Menu główne", () => ShowStart());
        }
        else
        {
            if (!match.MustDiscard)
                ShowTurnAction(match, setup);
            if (match.ChoicePrompt is null || match.MustDiscard)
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

        foreach (var companion in match.CompanionLifeOptions)
            AddAction(match, setup, $"Wymień przyjaciela na Życie: {companion.Label}", () => match.ExchangeCompanionForLife(companion.Index));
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
                if (match.CanSkipFieldFaceDown)
                    AddAction(match, setup, "Pomiń badanie pola", match.SkipFieldFaceDown);
                foreach (var equipment in match.EquipmentRecoveryOptions)
                    AddAction(match, setup, $"Odzyskaj: {equipment.Label}", () => match.RecoverEquipment(equipment.Index));
                foreach (var target in match.EncounterPlayers)
                {
                    var name = match.Players[target].Name;
                    AddAction(match, setup, $"Zaatakuj: {name}", () => match.MeetOtherPlayer(target));
                    if (match.CanStealSpellFrom(target))
                        AddAction(match, setup, $"Zabierz losowe zaklęcie: {name}", () => match.StealSpell(target));
                }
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

    private Label Line(string text) => AddLine(_panel, text);

    private static Label AddLine(Control parent, string text)
    {
        var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        parent.AddChild(label);
        return label;
    }

    private static TextureRect CardImage(Texture2D image, int height) => new()
    {
        Texture = image,
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        CustomMinimumSize = new Vector2(0, height),
        MouseFilter = MouseFilterEnum.Ignore
    };

    internal static Texture2D? LoadAssetTexture(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Split('/').Any(part => part is "" or "." or "..")
            || !System.IO.Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase)
            && !System.IO.Path.GetExtension(path).Equals(".jpg", StringComparison.OrdinalIgnoreCase))
            return null;

        var resource = $"res://assets/{path}";
        return ResourceLoader.Exists(resource, "Texture2D") ? GD.Load<Texture2D>(resource) : null;
    }

    private Button AddButton(string text, Action pressed, Control? parent = null)
    {
        var button = new Button
        {
            Text = text,
            TextOverrunBehavior = parent == _setupActions
                ? TextServer.OverrunBehavior.NoTrimming : TextServer.OverrunBehavior.TrimEllipsis,
            CustomMinimumSize = new Vector2(100, 0),
            TooltipText = text
        };
        button.Pressed += pressed;
        (parent ?? _panel).AddChild(button);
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
