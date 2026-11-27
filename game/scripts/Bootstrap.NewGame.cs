#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MagicznyMiecz.Gameplay;

namespace MagicznyMiecz;

public partial class Bootstrap
{
    private sealed class NewGameDraft(MatchSetup setup)
    {
        public MatchSetup Setup { get; } = setup;
        public IReadOnlyList<LocalPlayer> Characters => Setup.CharacterPool ?? Setup.Players;
        public List<LocalPlayer?> Slots { get; } = Enumerable.Repeat<LocalPlayer?>(null, LocalMatch.MinimumPlayers).ToList();
        public int Capacity => Math.Min(LocalMatch.MaximumPlayers, Characters.Count);
        public bool Ready => Slots.All(character => character is not null);
        public bool IsAvailable(int slot, LocalPlayer candidate) =>
            !Slots.Where((_, index) => index != slot).Contains(candidate);

        public MatchSetup CreateSetup() => Setup with
        {
            Players = Slots.Select(character => character ?? throw new InvalidOperationException()).ToArray()
        };
    }

    private void ShowNewGame(NewGameDraft draft, int? focusSlot = null)
    {
        ClearScreen();
        _board.Hide();

        var header = new HBoxContainer();
        _panel.AddChild(header);
        var title = AddLine(header, "Nowa gra");
        title.AddThemeFontSizeOverride("font_size", 28);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(new Label { Text = $"Gracze  {draft.Slots.Count} / {draft.Capacity}" });

        var slots = new GridContainer { Columns = 3, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        slots.AddThemeConstantOverride("h_separation", 12);
        slots.AddThemeConstantOverride("v_separation", 12);
        _panel.AddChild(slots);
        void FitSlots() => slots.Columns = _panel.Size.X >= 780 ? 3 : _panel.Size.X >= 500 ? 2 : 1;
        FitSlots();
        _panel.Resized += FitSlots;
        slots.TreeExiting += () => _panel.Resized -= FitSlots;

        Button? focused = null;
        for (var index = 0; index < draft.Slots.Count; index++)
        {
            var slot = index;
            var character = draft.Slots[index];
            var content = AddSetupPanel(slots);
            var row = new HBoxContainer();
            content.AddChild(row);
            var name = new Label { Text = $"Gracz {slot + 1}", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            row.AddChild(name);
            var remove = AddButton("Usuń", () =>
            {
                draft.Slots.RemoveAt(slot);
                ShowNewGame(draft, Math.Min(slot, draft.Slots.Count - 1));
            }, row);
            remove.TooltipText = $"Usuń gracza {slot + 1}";
            remove.Disabled = draft.Slots.Count <= LocalMatch.MinimumPlayers;

            var info = new HBoxContainer { CustomMinimumSize = new Vector2(0, 58) };
            info.AddThemeConstantOverride("separation", 8);
            content.AddChild(info);
            if (LoadAssetTexture(CharacterCard(draft.Setup, character)?.Image) is { } image)
            {
                var portrait = CardImage(image, 58);
                portrait.CustomMinimumSize = new Vector2(46, 58);
                info.AddChild(portrait);
            }
            var summary = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            info.AddChild(summary);
            var type = new OptionButton();
            type.AddItem("Człowiek");
            type.AddItem("Komputer");
            type.SetItemDisabled(1, true);
            type.Select(0);
            summary.AddChild(type);
            AddLine(summary, character?.Name ?? "Nie wybrano postaci");

            var pick = AddButton(character is null ? "Wybierz postać" : "Zmień postać",
                () => ShowCharacterPicker(draft, slot), content);
            if (focused is null || index == focusSlot)
                focused = pick;
        }

        if (draft.Slots.Count < draft.Capacity)
        {
            var addPanel = AddSetupPanel(slots);
            var add = AddButton("+ Dodaj gracza", () =>
            {
                draft.Slots.Add(null);
                ShowNewGame(draft, draft.Slots.Count - 1);
            }, addPanel);
            add.SizeFlagsVertical = SizeFlags.ExpandFill;
        }

        AddButton("Wróć", () => ShowStart(), _setupActions);
        var status = AddLine(_setupActions, draft.Ready ? "" : "Wybierz postać dla każdego gracza.");
        status.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var start = AddButton("Rozpocznij grę", () =>
        {
            var matchSetup = draft.CreateSetup();
            try
            {
                Render(CreateMatch(matchSetup), matchSetup);
            }
            catch (ArgumentException error)
            {
                status.Text = error.Message;
                GD.PrintErr(error.Message);
            }
        }, _setupActions);
        start.Disabled = !draft.Ready;
        _setupActions.Show();
        focused?.GrabFocus();
    }

    private void ShowCharacterPicker(NewGameDraft draft, int slot)
    {
        ClearScreen();
        Heading($"Wybór postaci · Gracz {slot + 1}");
        var columns = new BoxContainer();
        columns.AddThemeConstantOverride("separation", 16);
        _panel.AddChild(columns);
        void FitPicker() => columns.Vertical = _panel.Size.X < 610;
        FitPicker();
        _panel.Resized += FitPicker;
        columns.TreeExiting += () => _panel.Resized -= FitPicker;

        var list = new VBoxContainer { CustomMinimumSize = new Vector2(185, 0) };
        list.AddThemeConstantOverride("separation", 5);
        columns.AddChild(list);
        var preview = AddSetupPanel(columns);

        LocalPlayer? highlighted = draft.Slots[slot];
        var group = new ButtonGroup();
        var buttons = new Dictionary<LocalPlayer, Button>();
        var select = AddButton("Zatwierdź postać", () =>
        {
            if (highlighted is null || !draft.IsAvailable(slot, highlighted))
                return;
            draft.Slots[slot] = highlighted;
            ShowNewGame(draft, slot);
        }, _setupActions);
        select.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var back = AddButton("Anuluj", () => ShowNewGame(draft, slot), _setupActions);
        _setupActions.MoveChild(back, 0);
        _setupActions.Show();

        foreach (var character in draft.Characters)
        {
            var assigned = draft.Slots.IndexOf(character);
            var caption = assigned >= 0 && assigned != slot
                ? $"{character.Name} · Gracz {assigned + 1}" : character.Name;
            var button = AddButton(caption, () => Preview(character), list);
            button.ToggleMode = true;
            button.ButtonGroup = group;
            button.Alignment = HorizontalAlignment.Left;
            button.ButtonPressed = character == highlighted;
            buttons.Add(character, button);
        }

        Preview(highlighted);
        (highlighted is not null ? buttons[highlighted] : buttons.Values.First()).GrabFocus();

        void Preview(LocalPlayer? character)
        {
            highlighted = character;
            if (character is not null)
                buttons[character].SetPressedNoSignal(true);
            ClearChildren(preview);
            select.Disabled = character is null || !draft.IsAvailable(slot, character);
            if (character is null)
            {
                AddLine(preview, "Kliknij postać, aby zobaczyć jej kartę i zdolności.");
                return;
            }

            var card = CharacterCard(draft.Setup, character);
            var detail = new BoxContainer { Vertical = _panel.Size.X < 610 };
            detail.AddThemeConstantOverride("separation", 16);
            preview.AddChild(detail);
            void FitDetail() => detail.Vertical = preview.Size.X < 415;
            FitDetail();
            preview.Resized += FitDetail;
            detail.TreeExiting += () => preview.Resized -= FitDetail;
            if (LoadAssetTexture(card?.Image) is { } image)
            {
                var artwork = CardImage(image, 220);
                artwork.CustomMinimumSize = new Vector2(176, 220);
                artwork.SizeFlagsVertical = SizeFlags.ShrinkBegin;
                detail.AddChild(artwork);
            }

            var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            detail.AddChild(text);
            var heading = AddLine(text, character.Name);
            heading.AddThemeFontSizeOverride("font_size", 24);
            var stats = draft.Setup.Stats?.Select(stat =>
                $"{stat.Name} {character.InitialStats?.GetValueOrDefault(stat.Id, stat.Initial) ?? stat.Initial}");
            if (stats is not null)
                AddLine(text, string.Join("   ·   ", stats));
            AddLine(text, $"Pole startowe: {draft.Setup.Spaces.First(space => space.Id == character.StartSpace).Name}");
            var alignment = character.Alignment switch { "good" => "dobra", "evil" => "zła", _ => "chaotyczna" };
            AddLine(text, $"Natura: {alignment}");
            if (character.StartingSpells > 0)
                AddLine(text, $"Zaklęcia na start: {character.StartingSpells}");
            if (character.InitialCards is { Count: > 0 } items)
                AddLine(text, $"Wyposażenie: {string.Join(", ", items.Select(id => draft.Setup.Cards?.First(card => card.Id == id).Name ?? id))}");
            if (!string.IsNullOrWhiteSpace(card?.Description))
                AddLine(text, card.Description);
        }
    }

    private static CardSetup? CharacterCard(MatchSetup setup, LocalPlayer? character) =>
        setup.Cards?.FirstOrDefault(card => card.Id == character?.CharacterCard);

    private static VBoxContainer AddSetupPanel(Container parent)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var surface = new StyleBoxFlat
        {
            BgColor = new Color("#262c34"),
            BorderColor = new Color("#515b67"),
            BorderWidthBottom = 1,
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            BorderWidthTop = 1,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            ContentMarginLeft = 12,
            ContentMarginRight = 12,
            ContentMarginTop = 10,
            ContentMarginBottom = 10
        };
        panel.AddThemeStyleboxOverride("panel", surface);
        parent.AddChild(panel);
        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 6);
        panel.AddChild(content);
        return content;
    }
}
