#nullable enable

using System;
using System.Linq;
using Godot;
using MagicznyMiecz.Presentation;

namespace MagicznyMiecz;

internal sealed partial class SavedGamesScreen : Control
{
    private MatchSaveStore _store = null!;
    private string? _publication;
    private ConfirmationModal _confirm = null!;
    private MatchSaveDialog _rename = null!;
    private Guid _selected;
    private Action? _confirmed;

    public event Action? BackRequested;
    public event Action<Guid>? LoadRequested;

    public void Initialize(MatchSaveStore store, string? publication)
    {
        _store = store;
        _publication = publication;
    }

    public override void _Ready()
    {
        GetNode<Button>("%Back").Pressed += () => BackRequested?.Invoke();
        _confirm = GetNode<ConfirmationModal>("%Confirm");
        _confirm.Canceled += () =>
        {
            _confirmed = null;
            _confirm.Dismiss();
        };
        _confirm.Confirmed += () =>
        {
            var action = _confirmed;
            _confirmed = null;
            _confirm.Dismiss();
            action?.Invoke();
        };
        _rename = GetNode<MatchSaveDialog>("%Rename");
        _rename.SaveRequested += (_, name) => Change(() =>
        {
            _store.Rename(_selected, name);
            _rename.Close();
        });
        Refresh();
        GetNode<Button>("%Back").GrabFocus();
    }

    private void Refresh()
    {
        var rows = GetNode<VBoxContainer>("%Rows");
        MatchControls.Clear(rows);
        try
        {
            var saves = _store.List();
            foreach (var group in saves.GroupBy(entry => entry.Info?.MatchId))
            {
                MatchControls.Text(rows, group.First().Info?.MatchName ?? "Zapisy z błędem odczytu", "SectionTitle");
                foreach (var listing in group)
                    AddSave(rows, listing);
            }
            if (saves.Count == 0)
                MatchControls.Text(rows, "Brak zapisanych rozgrywek.", "MutedText");
        }
        catch (Exception error) when (MatchSaveStore.IsStorageError(error))
        {
            ShowError(error.Message);
        }
    }

    private void AddSave(Node rows, MatchSaveListing listing)
    {
        var panel = new PanelContainer { ThemeTypeVariation = "RaisedPanel" };
        rows.AddChild(panel);
        var row = new HBoxContainer();
        panel.AddChild(row);
        var content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        if (listing.Info is { BoardImage: { } image })
            MatchControls.Preview(row, image, 88, 72);
        row.AddChild(content);
        var info = listing.Info;
        MatchControls.Text(content, info?.Name ?? listing.Id.ToString("D"), "SectionTitle");
        var compatible = info is not null && info.Publication == _publication;
        if (info is not null)
        {
            var kind = info.Kind switch
            {
                SaveKind.Quick => "Szybki", SaveKind.Automatic => "Automatyczny",
                SaveKind.Historical => "Historyczny", _ => "Ręczny"
            };
            MatchControls.Text(content,
                $"{info.SavedAt.ToLocalTime():g} · Runda {info.Round} · {info.Duration:hh\\:mm\\:ss} · {kind}{(info.UsedDevelopment ? " · TRYB DEV" : "")}");
            MatchControls.Text(content, string.Join(" · ", info.Players.Zip(info.Characters)
                .Select(pair => $"{pair.First.Name} ({pair.Second})")));
            if (info.AddOns.Length > 0)
                MatchControls.Text(content, string.Join(", ", info.AddOns));
        }
        MatchControls.Text(content, listing.Error ?? (compatible ? "Zgodna publikacja" : "Niezgodna publikacja"), "MutedText");

        var actions = new HFlowContainer();
        content.AddChild(actions);
        MatchControls.Button(actions, "Wczytaj", () => LoadRequested?.Invoke(listing.Id)).Disabled = !compatible;
        MatchControls.Button(actions, "Zmień nazwę", () =>
        {
            _selected = listing.Id;
            _rename.Present([], info!.Name);
        }).Disabled = info is null;
        MatchControls.Button(actions, "Usuń", () =>
        {
            _confirmed = () => Change(() => _store.Delete(listing.Id));
            _confirm.Present("Usunąć zapis?", "Usunięcie wybranego zapisu jest trwałe.", "Usuń", "Anuluj");
        });
    }

    private void Change(Action action)
    {
        try
        {
            action();
            ShowError("");
            Refresh();
            GetNode<Button>("%Back").GrabFocus();
        }
        catch (Exception error) when (MatchSaveStore.IsStorageError(error))
        {
            if (_rename.Visible)
                _rename.Report(error.Message);
            else
                ShowError(error.Message);
        }
    }

    public void ShowError(string message) => GetNode<Label>("%Error").Text = message;
}
