#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MagicznyMiecz.Gameplay;
using MagicznyMiecz.Presentation;

namespace MagicznyMiecz;

internal sealed class MatchSidePanels(Control root, LocalMatchSession session)
{
    private readonly Dictionary<string, Texture2D> _statIcons = new(StringComparer.Ordinal)
    {
        ["power"] = GD.Load<Texture2D>("res://assets/ui/stats/power.svg"),
        ["magic"] = GD.Load<Texture2D>("res://assets/ui/stats/magic.svg"),
        ["health"] = GD.Load<Texture2D>("res://assets/ui/stats/health.svg"),
        ["gold"] = GD.Load<Texture2D>("res://assets/ui/stats/gold.svg")
    };
    private int _historyLimit = 100;
    private readonly List<Button> _playerButtons = [];
    private readonly Dictionary<MatchSelection, Button> _inventoryButtons = [];
    private Button? _inventoryClose;
    private TabBar? _inventoryTabs;
    private Control? _focusAfterRender;
    private int? _renderedInventory;
    private string? _renderedCategory;
    private bool _renderedDocked;
    private Button? _confirmationButton;
    public event Action<MatchSelection, bool>? Select;
    public event Action<MatchAction>? Choose;
    public event Action<MatchAction>? Confirm;
    public event Action<PlanOffer>? Plan;
    public event Action<long>? CancelPlan;
    public event Action<int>? ToggleInventory;
    public event Action<int>? EditPlayer;
    public event Action<DevelopmentCardTarget, bool>? AddCard;
    public event Action<MatchCardFace?>? Preview;
    public event Action<string>? CategorySelected;

    public void Players(MatchPerspective match, int? inventory, string? category, MatchSelection? selected,
        IReadOnlyList<MatchEvent> events, float animationSpeed, bool docked, bool refresh)
    {
        if (!refresh && inventory == _renderedInventory && docked == _renderedDocked &&
            (category is null || category == _renderedCategory))
        {
            for (var player = 0; player < _playerButtons.Count; player++)
                _playerButtons[player].SetPressedNoSignal(selected == MatchSelection.Character(player));
            foreach (var (selection, card) in _inventoryButtons)
                card.SetPressedNoSignal(selection == selected);
            return;
        }

        _renderedInventory = inventory;
        _renderedCategory = null;
        _renderedDocked = docked;
        var focus = root.GetViewport().GuiGetFocusOwner();
        var playerFocus = focus is Button buttonWithFocus ? _playerButtons.IndexOf(buttonWithFocus) : -1;
        var inventoryFocus = _inventoryButtons.FirstOrDefault(pair => pair.Value == focus).Key;
        var closeFocused = focus is not null && focus == _inventoryClose;
        var tabsFocused = focus is not null && focus == _inventoryTabs;
        _playerButtons.Clear();
        _inventoryButtons.Clear();
        _inventoryClose = null;
        _inventoryTabs = null;
        var list = Reset("Players");
        var dock = Reset("Inventory");
        foreach (var (entry, player) in match.Players.Select((entry, index) => (entry, index)))
        {
            var section = new VBoxContainer();
            list.AddChild(section);
            var header = new HBoxContainer();
            section.AddChild(header);
            var preview = MatchControls.Preview(header, entry.Character?.Image, 37, 48);
            preview.MouseFilter = Control.MouseFilterEnum.Pass;
            preview.Modulate = PlayerColours.At(session.Colours[player]).Lightened(0.6f);
            var target = MatchSelection.Character(player);
            if (entry.Character is { } character)
                HoverPreview(preview, character);
            preview.GuiInput += input =>
            {
                if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } button)
                    Select?.Invoke(target, button.DoubleClick);
            };
            var captions = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            header.AddChild(captions);
            var name = entry.State.Name;
            var button = MatchControls.Button(captions, name, () => Select?.Invoke(target, false),
                $"{name} · {entry.Character?.Name}" + (player == match.Active ? " · aktywna tura" : ""));
            _playerButtons.Add(button);
            button.ToggleMode = true;
            button.SetPressedNoSignal(selected == target);
            if (player == match.Active)
                button.ThemeTypeVariation = "PrimaryButton";
            var targetable = match.Actions.Any(action => action.Target?.Player == player);
            button.AddThemeColorOverride("font_color", targetable ? new Color("86d9c8") : PlayerColours.At(session.Colours[player]));
            button.GuiInput += input =>
            {
                if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true, DoubleClick: true })
                    Select?.Invoke(target, true);
            };
            if (entry.Character is { } characterFace && characterFace.Name != name)
            {
                var title = MatchControls.Text(captions, characterFace.Name, "MutedText");
                title.AutowrapMode = TextServer.AutowrapMode.Off;
                title.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                title.TooltipText = characterFace.Name;
                title.MouseFilter = Control.MouseFilterEnum.Pass;
            }
            var stats = new GridContainer { Columns = 2 };
            section.AddChild(stats);
            foreach (var (stat, value) in entry.State.Stats)
            {
                var tooltip = $"{session.StatName(stat)} · {value}";
                var row = new HBoxContainer { TooltipText = tooltip, MouseFilter = Control.MouseFilterEnum.Pass };
                stats.AddChild(row);
                var hasIcon = _statIcons.TryGetValue(stat, out var icon);
                if (hasIcon)
                    row.AddChild(new TextureRect
                    {
                        Texture = icon,
                        CustomMinimumSize = new Vector2(16, 16),
                        SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                        MouseFilter = Control.MouseFilterEnum.Ignore
                    });
                var label = MatchControls.Text(row, hasIcon ? $"{value}" : $"{stat} {value}", "MutedText");
                label.AutowrapMode = TextServer.AutowrapMode.Off;
                label.TooltipText = tooltip;
                label.MouseFilter = Control.MouseFilterEnum.Pass;
                var change = events.SelectMany(item => item.Steps ?? [item]).Where(item => item.Kind == MatchEventKind.StatChanged && item.Player == player && item.Stat == stat)
                    .Sum(item => item.Value);
                if (change != 0 && animationSpeed > 0)
                {
                    label.Modulate = change > 0 ? new Color("a7ed93") : new Color("ff8f9d");
                    label.CreateTween().TweenProperty(label, "modulate", Colors.White, 0.8f / animationSpeed);
                }
            }
            if (entry.State.Alignment is { } alignment)
                MatchControls.Text(section, Alignment(alignment), "MutedText");
            if (session.CanEditDevelopmentPlayer(player))
                MatchControls.Button(section, "Edytuj postać", () => EditPlayer?.Invoke(player));
            if (inventory == player)
            {
                if (docked)
                    MatchControls.Text(dock, entry.State.Name, "SectionTitle");
                Inventory(docked ? dock : section, entry, player, category, selected);
            }
        }

        _focusAfterRender = null;
        if (inventoryFocus is not null || tabsFocused)
            _focusAfterRender = (Control?)_inventoryButtons.FirstOrDefault(entry => inventoryFocus?.SameCard(entry.Key) == true).Value
                ?? (Control?)_inventoryTabs ?? _inventoryClose;
        else if (closeFocused)
            _focusAfterRender = _inventoryClose;
        else if (playerFocus >= 0)
            _focusAfterRender = _playerButtons[playerFocus];
    }

    public void RestorePlayerPanelFocus()
    {
        FocusAndScroll(_focusAfterRender);
        _focusAfterRender = null;
    }

    public void FocusPlayer(int player) => FocusAndScroll(_playerButtons[player]);
    public void FocusInventory() => FocusAndScroll(_inventoryClose);

    private static async void FocusAndScroll(Control? control)
    {
        if (control is null || !control.IsVisibleInTree())
            return;
        control.GrabFocus();
        for (var parent = control.GetParent(); parent is not null; parent = parent.GetParent())
            if (parent is ScrollContainer scroll)
            {
                // Containers finish laying out freshly rebuilt rows before the next frame.
                var tree = scroll.GetTree();
                await scroll.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                if (GodotObject.IsInstanceValid(scroll) && GodotObject.IsInstanceValid(control) &&
                    control.HasFocus() && scroll.IsAncestorOf(control))
                    scroll.EnsureControlVisible(control);
                break;
            }
    }

    private void Inventory(Node parent, MatchPlayerView player, int index, string? category, MatchSelection? selected)
    {
        _inventoryClose = MatchControls.Button(parent, "Zamknij ekwipunek", () => ToggleInventory?.Invoke(index));
        var target = new DevelopmentCardTarget(Player: index);
        if (session.CanEditCards(target))
        {
            MatchControls.Button(parent, "Dodaj kartę z talii", () => AddCard?.Invoke(target, false));
            MatchControls.Button(parent, "Dodaj kopię karty", () => AddCard?.Invoke(target, true));
        }
        var cards = player.Inventory.Select((card, slot) => (card, selection: MatchSelection.OwnedCard(SelectedKind.Inventory, card, slot, index)))
            .Concat(player.Hand.Select((card, slot) => (card, selection: MatchSelection.OwnedCard(SelectedKind.Hand, card, slot, index))))
            .GroupBy(entry => entry.card.Category ?? "Karty").ToArray();
        if (cards.Length == 0)
        {
            MatchControls.Text(parent, "Brak kart", "MutedText");
            return;
        }

        var tabs = new TabBar { ClipTabs = true, FocusMode = Control.FocusModeEnum.All };
        _inventoryTabs = tabs;
        parent.AddChild(tabs);
        var list = new VBoxContainer();
        parent.AddChild(list);
        var start = Array.FindIndex(cards, group => group.Key == category);
        foreach (var group in cards)
            tabs.AddTab(Category(group.Key));
        tabs.CurrentTab = Math.Max(0, start);
        tabs.TabChanged += entry =>
        {
            Show((int)entry);
            CategorySelected?.Invoke(cards[(int)entry].Key);
        };
        Show(tabs.CurrentTab);

        void Show(int tab)
        {
            MatchControls.Clear(list);
            _inventoryButtons.Clear();
            _renderedCategory = cards[tab].Key;
            foreach (var (card, selection) in cards[tab])
                _inventoryButtons.Add(selection, Card(list, card, selection, selected));
        }
    }

    public Button Card(Node parent, MatchCardFace card, MatchSelection selection, MatchSelection? selected)
    {
        var button = MatchControls.Button(parent, card.Id is null ? "Zakryta karta" : card.Name,
            () => Select?.Invoke(selection, false));
        button.Icon = CardPreview.LoadImage(card.Image);
        button.ExpandIcon = true;
        button.AddThemeConstantOverride("icon_max_width", 27);
        button.ToggleMode = true;
        button.SetPressedNoSignal(selection == selected);
        HoverPreview(button, card);
        return button;
    }

    public void HoverPreview(Control control, MatchCardFace card)
    {
        var active = false;
        control.MouseEntered += async () =>
        {
            active = true;
            await control.ToSignal(control.GetTree().CreateTimer(0.42), SceneTreeTimer.SignalName.Timeout);
            if (GodotObject.IsInstanceValid(control) && control.IsVisibleInTree() && active)
                Preview?.Invoke(card);
        };
        control.MouseExited += () =>
        {
            active = false;
            Preview?.Invoke(null);
        };
    }

    public void Actions(MatchPerspective match, MatchSelection? selected, MatchAction? pending)
    {
        var list = Reset("Actions");
        _confirmationButton = null;
        if (match.Decision is { } decision)
            MatchControls.Text(list, session.DecisionText.Prompt(decision), "SectionTitle");
        else
            MatchControls.Text(list, "Dostępne", "SectionTitle");

        if (pending is not null)
            _confirmationButton = MatchControls.Button(list, $"Potwierdź · {ActionLabel(match, pending)}",
                () => Confirm?.Invoke(pending));

        var ordered = match.Actions.GroupBy(action => action.Target is { } target && selected?.Matches(target) == true)
            .OrderBy(group => group.Key);
        foreach (var group in ordered)
        {
            if (group.Key)
                MatchControls.Text(list, "Zaznaczenie", "SectionTitle");
            foreach (var action in group)
            {
                var button = MatchControls.Button(list, ActionLabel(match, action), () => Choose?.Invoke(action));
                if (ReferenceEquals(action, pending))
                {
                    button.ToggleMode = true;
                    button.SetPressedNoSignal(true);
                }
            }
        }
    }

    public bool ActionHasFocus() => PanelHasFocus("%Actions");
    public bool PlanHasFocus() => PanelHasFocus("%Plans");

    private bool PanelHasFocus(string path) => root.GetViewport().GuiGetFocusOwner() is { } focus &&
        root.GetNode<VBoxContainer>(path).IsAncestorOf(focus);

    public bool FocusLastPlan()
    {
        var button = root.GetNode<VBoxContainer>("%Plans").GetChildren().OfType<Button>().LastOrDefault();
        if (button is null || !button.IsVisibleInTree())
            return false;
        FocusAndScroll(button);
        return true;
    }

    public bool FocusFirstAction()
    {
        var button = _confirmationButton ??
            root.GetNode<VBoxContainer>("%Actions").GetChildren().OfType<Button>().FirstOrDefault();
        if (button is null || !button.IsVisibleInTree())
            return false;
        FocusAndScroll(button);
        return true;
    }

    public void Plans(MatchPerspective match, MatchSelection? selected)
    {
        var queue = Reset("Plans");
        foreach (var (id, offer) in match.Plans)
        {
            var text = PlanText(match, offer);
            var label = MatchControls.Text(queue, offer.Ability is { } ability ? AbilityAction(ability) : text);
            if (offer.Ability is not null)
            {
                label.TooltipText = text;
                label.MouseFilter = Control.MouseFilterEnum.Pass;
            }
            MatchControls.Button(queue, "Anuluj plan", () => CancelPlan?.Invoke(id));
        }

        if (selected is null || selected.Player != match.Viewer)
            return;
        var offers = match.PlanOffers.Where(offer => selected.Kind switch
        {
            SelectedKind.Player => offer.Operation == PlanOperation.EncounterAbility,
            SelectedKind.Inventory => offer.Operation == PlanOperation.Trade && MatchesCard(offer),
            SelectedKind.Hand => offer.Operation is PlanOperation.PlaySpell or PlanOperation.Counter && MatchesCard(offer),
            _ => false
        }).ToArray();
        if (offers.Length == 0)
            return;
        var actions = root.GetNode<VBoxContainer>("%Actions");
        MatchControls.Text(actions, "Zaplanuj", "SectionTitle");
        foreach (var offer in offers)
        {
            var text = PlanText(match, offer);
            MatchControls.Button(actions, offer.Ability is { } ability ? $"{AbilityAction(ability)} · {EncounterName(ability.Subject)}" : text,
                () => Plan?.Invoke(offer), text);
        }

        bool MatchesCard(PlanOffer offer) => offer.Source.Id == selected.Id && offer.Slot == selected.Index;
    }

    private string PlanText(MatchPerspective match, PlanOffer offer)
    {
        if (offer.Ability is { } ability)
        {
            var subject = EncounterName(ability.Subject);
            var opponent = ability.Opponent is { } selector && selector != ability.Subject
                ? $" / {EncounterName(selector)}" : "";
            var timing = ability.NewlyDrawn ? "po dobraniu karty" : "przy następnym pasującym spotkaniu";
            return $"{offer.Source.Name} · {AbilityAction(ability)} · {subject}{opponent} · {timing}";
        }
        var operation = offer.Operation switch
        {
            PlanOperation.PlaySpell => "Zagraj",
            PlanOperation.Counter => "Skontruj",
            PlanOperation.Trade => $"Wymień na {offer.Amount} · {session.StatName(offer.Stat!)}",
            _ => ""
        };
        var target = offer.Target.Player is { } index ? $" · {match.Players[index].State.Name}" : "";
        var time = offer.Window == PlanWindow.TurnOpening ? "początek własnej tury" : "reakcja na zaklęcie";
        return $"{offer.Source.Name} · {operation}{target} · {time}";
    }

    private static string AbilityAction(EncounterAbility ability) =>
        ability.VictoryRoll is null ? "Pomiń spotkanie" : "Rzuć na zwycięstwo";

    private string EncounterName(string selector) => selector switch
    {
        "any_enemy" => "dowolny wróg",
        "non_demon" => "wróg spoza demonów",
        "power_enemy" => "wróg na Miecz",
        "magic_enemy" => "wróg na Magię",
        "demons" => "demony",
        "meetings" => "spotkania",
        "strangers" => "nieznajomi",
        _ => session.RecordName(selector)
    };

    public void Decks(MatchPerspective match)
    {
        var list = Reset("Decks");
        foreach (var deck in match.Decks)
        {
            var button = MatchControls.Button(list, $"{deck.Name} · {deck.Status.Remaining}",
                () => Select?.Invoke(new(SelectedKind.Deck, deck.Status.Id), false));
            button.Icon = CardPreview.LoadImage(deck.BackImage);
            button.ExpandIcon = true;
            button.AddThemeConstantOverride("icon_max_width", 25);
            if (deck.HasDiscard)
                MatchControls.Button(list, $"Odrzucone · {deck.Status.Discarded}",
                    () => Select?.Invoke(new(SelectedKind.Discard, deck.Status.Id), false));
        }
    }

    public event Action<MatchEvent, Vector2>? HistoryContext;

    public void History(IReadOnlyList<MatchEvent> events, MatchPerspective match)
    {
        var list = Reset("History");
        AddHistoryRows(list, events.Reverse().Take(_historyLimit), match);
        AddHistoryPager(list, events, match);
    }

    private void AddHistoryRows(Node list, IEnumerable<MatchEvent> events, MatchPerspective match)
    {
        foreach (var entry in events)
        {
            var text = EventText(entry, match);
            var tint = PlayerColours.At(session.Colours[entry.Player]);
            var target = HistoryTarget(entry, match);
            if (session.HasCheckpoint(entry))
            {
                var button = MatchControls.Button(list, "↶ " + text, () =>
                {
                    if (target is { } selected)
                        Select?.Invoke(selected, selected.Kind == SelectedKind.Field);
                }, $"{text}\nPrawy przycisk myszy lub Shift+F10 otwiera akcje migawki");
                button.AddThemeColorOverride("font_color", tint);
                button.GuiInput += input =>
                {
                    if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } mouse)
                    {
                        button.AcceptEvent();
                        button.GrabFocus();
                        HistoryContext?.Invoke(entry, button.GetGlobalTransform() * mouse.Position);
                    }
                    else if (input is InputEventKey { Pressed: true, Echo: false } key && MatchInput.OpensContextMenu(key))
                    {
                        button.AcceptEvent();
                        HistoryContext?.Invoke(entry, button.GetGlobalRect().GetCenter());
                    }
                };
            }
            else if (target is { } selected)
                MatchControls.Button(list, text, () => Select?.Invoke(selected, selected.Kind == SelectedKind.Field))
                    .AddThemeColorOverride("font_color", tint);
            else
                MatchControls.Text(list, text).AddThemeColorOverride("font_color", tint);
        }
    }

    private void AddHistoryPager(Node list, IReadOnlyList<MatchEvent> events, MatchPerspective match)
    {
        if (events.Count <= _historyLimit)
            return;
        var firstOlder = list.GetChildCount();
        MatchControls.Button(list, "Starsze zdarzenia", ShowOlder);

        void ShowOlder()
        {
            var more = list.GetChild(firstOlder);
            list.RemoveChild(more);
            more.QueueFree();
            AddHistoryRows(list, events.Reverse().Skip(_historyLimit).Take(100), match);
            _historyLimit += 100;
            AddHistoryPager(list, events, match);
            var focus = list.GetChildren().Skip(firstOlder).OfType<Button>().FirstOrDefault();
            focus?.GrabFocus();
            var scroll = root.GetNode<ScrollContainer>("%HistoryScroll");
            scroll.CallDeferred(ScrollContainer.MethodName.EnsureControlVisible, focus ?? list.GetChild<Control>(firstOlder));
        }
    }

    private MatchSelection? HistoryTarget(MatchEvent entry, MatchPerspective match)
    {
        if (entry.Steps is { } steps)
            return steps.Select(step => HistoryTarget(step, match)).FirstOrDefault(target => target is not null);
        if (entry.Field is { } field && session.Fields.ContainsKey(field))
            return MatchSelection.Field(field);
        if (entry.Kind is MatchEventKind.TurnEnded or MatchEventKind.StatChanged or MatchEventKind.SpellPassed)
            return MatchSelection.Character(entry.Player);
        if (entry.Cards?.FirstOrDefault() is not { Id: not null } card)
            return null;
        var player = match.Players[entry.Player];
        for (var index = 0; index < player.Inventory.Count; index++)
            if (MatchesCard(player.Inventory[index]))
                return MatchSelection.OwnedCard(SelectedKind.Inventory, player.Inventory[index], index, entry.Player);
        if (entry.Player == match.Viewer)
            for (var index = 0; index < player.Hand.Count; index++)
                if (MatchesCard(player.Hand[index]))
                    return MatchSelection.OwnedCard(SelectedKind.Hand, player.Hand[index], index, entry.Player);
        return null;

        bool MatchesCard(MatchCardFace candidate) => candidate.Id == card.Id &&
            (card.Instance is null || candidate.Instance == card.Instance);
    }

    public string EventText(MatchEvent entry, MatchPerspective match)
    {
        if (entry.Steps is { } steps)
            return string.Join(" · ", steps.Select(step => EventText(step, match)));
        var text = entry.Kind switch
        {
            MatchEventKind.TurnStarted => "rozpoczyna turę",
            MatchEventKind.TurnEnded => "kończy turę",
            MatchEventKind.Moved => $"przechodzi na pole {session.Fields[entry.Field!].Name}",
            MatchEventKind.Rolled => $"wynik ruchu {entry.Value}",
            MatchEventKind.TrialResolved => $"wynik próby {entry.Value}",
            MatchEventKind.StatChanged => $"{session.StatName(entry.Stat!)} {entry.Value:+0;-0}",
            MatchEventKind.DrewCards => "dobiera " + string.Join(", ", entry.Cards!.Select(card => card.Id is null ? "zakrytą kartę" : card.Name)),
            MatchEventKind.Collected => $"otrzymuje {entry.Cards?[0].Name}",
            MatchEventKind.Played => $"zagrywa {entry.Cards?[0].Name}",
            MatchEventKind.SpellPassed => "przepuszcza zaklęcie",
            MatchEventKind.Lost => $"traci {entry.Cards?[0].Name}",
            MatchEventKind.PlanExecuted => $"wykonuje plan · {entry.Cards?[0].Name}",
            MatchEventKind.PlanCancelled => $"anulowano plan · {entry.Cards?[0].Name} · " +
                ((PlanCancellation)entry.Value switch
                {
                    PlanCancellation.Requested => "na żądanie gracza",
                    PlanCancellation.WindowPassed => "moment wykonania minął",
                    _ => "akcja lub cel niedostępne"
                }),
            MatchEventKind.DevelopmentAlignment => $"DEV · charakter: {(entry.Stat is { } alignment ? Alignment(alignment) : "brak")}",
            MatchEventKind.DevelopmentStatus => entry.Value == 0 ? $"DEV · usuwa stan {entry.Cards?[0].Name}"
                : $"DEV · {entry.Cards?[0].Name} · tury {entry.Value}",
            MatchEventKind.DevelopmentPlaced => $"DEV · dodaje {entry.Cards?[0].Name}",
            MatchEventKind.DevelopmentRemoved => $"DEV · usuwa {entry.Cards?[0].Name}",
            MatchEventKind.Challenge => $"starcie · {Outcome(entry.Challenge!)}",
            _ => ""
        };
        return $"{match.Players[entry.Player].State.Name} · {text}";
    }

    private string ActionLabel(MatchPerspective match, MatchAction action)
    {
        if (action.Option is { } option && match.Decision is { } decision)
            return session.DecisionText.Label(decision, decision.Options.First(entry => entry.Id == option));

        string TargetPlayer() => match.Players[action.Target!.Player!.Value].State.Name;
        string CardName() => match.Players[match.Viewer].Inventory.Concat(match.Players[match.Viewer].Hand)
            .FirstOrDefault(card => card.Id == action.Target?.Card)?.Name ?? "";

        return action.Kind switch
        {
            MatchIntent.Roll => "Rzuć na ruch",
            MatchIntent.Move => $"Idź · {session.Fields[action.Target!.Field!].Name}",
            MatchIntent.Explore => "Zbadaj pole",
            MatchIntent.Encounter => match.Encounter?.Name ?? "Rozpatrz spotkanie",
            MatchIntent.End => "Zakończ turę",
            MatchIntent.Meet => $"Zmierz się · {TargetPlayer()}",
            MatchIntent.Steal => $"Zabierz zaklęcie · {TargetPlayer()}",
            MatchIntent.Play => $"Zagraj · {CardName()}",
            MatchIntent.Discard => $"Odrzuć · {CardName()}",
            MatchIntent.Trade => $"Wymień {CardName()} · {session.StatName(action.Stat!)} +{action.Amount}",
            MatchIntent.Recover => $"Odzyskaj · {CardName()}",
            MatchIntent.Counter => "Skontruj zaklęcie",
            MatchIntent.Resist => "Spróbuj się obronić",
            MatchIntent.PassReaction => "Przepuść zaklęcie",
            MatchIntent.Skip => "Pomiń",
            MatchIntent.Choose => "Pozostaw karty zakryte",
            _ => action.Kind.ToString()
        };
    }

    public static string Outcome(ChallengeResult result) => result.Outcome switch
    {
        ChallengeOutcome.Success => "Wygrana",
        ChallengeOutcome.Failure => "Przegrana",
        _ => "Remis"
    };

    public static string Alignment(string alignment) => alignment switch
    {
        "good" => "Dobra",
        "evil" => "Zła",
        "neutral" => "Chaotyczna",
        _ => alignment
    };

    private static string Category(string value) => value switch
    {
        "zaklecie" => "Zaklęcia",
        "wyposazenie" => "Wyposażenie",
        "zdarzenie" => "Zdarzenia",
        "przyjaciel" => "Przyjaciele",
        "przedmiot" => "Przedmioty",
        "przedmiot_magiczny" => "Magiczne przedmioty",
        "miejsce" => "Miejsca",
        "nieznajomy" => "Nieznajomi",
        _ => value,
    };

    private VBoxContainer Reset(string name)
    {
        var node = root.GetNode<VBoxContainer>($"%{name}");
        MatchControls.Clear(node);
        return node;
    }
}
