#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using MagicznyMiecz.Gameplay;

namespace MagicznyMiecz;

internal sealed class DraftCharacterDraw
{
    private readonly MatchCardDrawDialog _dialog;
    private readonly NewGameDraft _draft;
    private readonly MatchPreferences _settings = new();
    private Action<IReadOnlyList<int>?>? _confirm;

    public DraftCharacterDraw(MatchCardDrawDialog dialog, NewGameDraft draft)
    {
        _dialog = dialog;
        _draft = draft;
        _dialog.Result += selected =>
        {
            var complete = _confirm;
            _confirm = null;
            complete?.Invoke(selected);
        };
    }

    public void Choose(int slot, LocalPlayer? current, Action<LocalPlayer> receive)
    {
        void ChooseNormally()
        {
            if (_draft.DrawCharacter(slot, current) is { } chosen)
                receive(chosen);
        }

        if (!_settings.Development || !_settings.Intercept)
        {
            ChooseNormally();
            return;
        }

        var candidates = _draft.CharacterDrawCandidates(slot, current);
        if (candidates.Count == 0)
            return;

        _confirm = selection =>
        {
            if (selection is [var index])
                receive(candidates[index]);
            else
                ChooseNormally();
        };
        var options = candidates.Select((candidate, index) =>
        {
            var card = CharacterPicker.FindCard(_draft.Setup, candidate);
            var face = card is null ? new MatchCardFace(candidate.CharacterCard, candidate.Name, "", null, null) :
                MatchCardFace.Front(card);
            return new CardDrawOption(index, face, false);
        }).ToArray();
        _dialog.Present(new("", slot, null, 1, Operation: CardSelectionOperation.Character), options,
            _draft.Slot(slot).Name, "", canSave: false);
    }
}
