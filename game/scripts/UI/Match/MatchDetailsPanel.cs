#nullable enable

using System;
using System.Linq;
using Godot;
using MagicznyMiecz.Gameplay;
using MagicznyMiecz.Presentation;

namespace MagicznyMiecz;

internal sealed class MatchDetailsPanel(HBoxContainer root, LocalMatchSession session, MatchBoard board,
    Action<string> centerField, Action<DevelopmentCardTarget, bool> addCard, Action<MatchSelection> removeCard, Action<string> movePlayer)
{
    public void Render(MatchPerspective view, MatchSelection? selection, MatchCardFace? card)
    {
        MatchControls.Clear(root);
        if (selection is null)
        {
            if (card is not null)
                ShowCard(root, card);
            return;
        }
        if (selection.Kind == SelectedKind.Field && selection.Id is { } id)
        {
            var field = session.Fields[id];
            var column = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            var image = FieldImage(field);
            if (image is not null)
                MatchControls.Preview(root, null, 92, 88, image, -Mathf.DegToRad(field.PreviewRotation));
            root.AddChild(column);
            MatchControls.Text(column, field.Name, "SectionTitle");
            if (field.AreaName is { } area)
                MatchControls.Text(column, area, "MutedText");
            ShowUuid(column, field.Uuid);
            MatchControls.Text(column, field.Description);
            MatchControls.Button(column, "Przybliż pole", () => centerField(id));
            if (Enumerable.Range(0, view.Players.Count).Any(player => session.CanDevelopmentMove(player, id, false)))
                MatchControls.Button(column, "Przenieś postać", () => movePlayer(id));
            var target = new DevelopmentCardTarget(Field: id);
            if (session.CanEditCards(target))
            {
                var actions = new HFlowContainer();
                column.AddChild(actions);
                MatchControls.Button(actions, "Dodaj kartę z talii", () => addCard(target, false));
                MatchControls.Button(actions, "Dodaj kopię karty", () => addCard(target, true));
            }
            return;
        }
        if (selection.Kind == SelectedKind.Player)
        {
            var player = view.Players[selection.Player];
            if (player.Character is { } character)
                MatchControls.Preview(root, character.Image, 74, 88);
            var column = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            root.AddChild(column);
            MatchControls.Text(column, $"{player.State.Name} · {player.Character?.Name}", "SectionTitle");
            MatchControls.Text(column, string.Join(" · ", player.State.Stats.Select(stat => $"{session.StatName(stat.Key)} {stat.Value}")));
            if (player.State.Alignment is { } alignment)
                MatchControls.Text(column, MatchSidePanels.Alignment(alignment));
            if (player.Character is { } portrait)
            {
                ShowUuid(column, portrait.Uuid);
                ShowUuid(column, portrait.PawnUuid, "UUID pionka");
                MatchControls.Text(column, portrait.Description);
            }
            return;
        }
        if (selection.Kind is SelectedKind.Deck or SelectedKind.Discard)
        {
            var deck = view.Decks.First(entry => entry.Status.Id == selection.Id);
            MatchControls.Preview(root, deck.BackImage, 64, 88);
            var column = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            root.AddChild(column);
            MatchControls.Text(column, deck.Name, "SectionTitle");
            MatchControls.Text(column, $"W talii {deck.Status.Remaining} · odrzucone {deck.Status.Discarded}");
            if (selection.Kind == SelectedKind.Discard)
                foreach (var discarded in deck.Discard)
                    MatchControls.Text(column, discarded.Id is null ? "Zakryta karta" : discarded.Name);
            return;
        }
        if (card is not null)
            ShowCard(root, card, selection);
    }

    private void ShowCard(Node root, MatchCardFace card, MatchSelection? selection = null)
    {
        MatchControls.Preview(root, card.Image, 70, 88);
        var column = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        root.AddChild(column);
        MatchControls.Text(column, card.Id is null ? "Zakryta karta" : card.Name, "SectionTitle");
        ShowUuid(column, card.Uuid);
        if (card.Id is not null)
            MatchControls.Text(column, card.Description);
        if (selection is { Instance: not null } selected &&
            session.CanEditCards(selected.Kind == SelectedKind.StackCard
                ? new(Field: selected.Id) : new(Player: selected.Player)))
            MatchControls.Button(column, "Usuń kartę", () => removeCard(selected));
    }

    private void ShowUuid(Node parent, Guid? uuid, string label = "UUID")
    {
        if (!session.Development || uuid is not { } value)
            return;
        var text = value.ToString("D");
        var row = new HFlowContainer();
        parent.AddChild(row);
        MatchControls.Text(row, $"{label} {text}", "MutedText");
        MatchControls.Button(row, "Kopiuj", () => DisplayServer.ClipboardSet(text), $"Kopiuj {label}");
    }

    public Texture2D? FieldImage(MatchFieldView field) =>
        session.Boards.FirstOrDefault(board => board.Id == field.Board) is { } definition ? board.FieldPreview(field, definition) : null;
}
