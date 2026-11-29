#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace MagicznyMiecz.Gameplay;

internal sealed record PlayerSlot(int Id, string Name, LocalPlayer? Character = null, int Colour = 0);

internal sealed class NewGameDraft
{
    internal const int MaximumNameLength = 24;
    private readonly List<PlayerSlot> _slots = [];
    private int _nextId = 1;

    public NewGameDraft(MatchSetup setup)
    {
        Setup = setup;
        if (Characters.Count < MatchSetup.MinimumPlayers ||
            Characters.Any(character => character.CharacterCard is null) ||
            Characters.Select(character => character.CharacterCard).Distinct().Count() != Characters.Count)
            throw new ArgumentException("Katalog nowej gry wymaga unikatowych kart postaci.");

        Slots = _slots.AsReadOnly();
        for (var index = 0; index < MatchSetup.MinimumPlayers; index++)
            AddSlot();
    }

    public MatchSetup Setup { get; }
    public IReadOnlyList<LocalPlayer> Characters => Setup.CharacterPool ?? Setup.Players;
    public IReadOnlyList<PlayerSlot> Slots { get; }
    public int Capacity => Math.Min(MatchSetup.MaximumPlayers, Characters.Count);
    public bool CanUseColour(int id, int colour) => colour >= 0 && colour < MatchSetup.MaximumPlayers &&
        !_slots.Exists(slot => slot.Id != id && slot.Colour == colour);

    public void SetColour(int id, int colour)
    {
        if (!CanUseColour(id, colour))
            throw new ArgumentException("Kolor jest zajęty.", nameof(colour));
        var index = SlotIndex(id);
        _slots[index] = _slots[index] with { Colour = colour };
    }

    public bool Ready => Slots.All(slot => slot.Character is not null);
    public bool CanAddSlot => Slots.Count < Capacity;
    public bool CanRemoveSlot => Slots.Count > MatchSetup.MinimumPlayers;

    public PlayerSlot Slot(int id) => _slots[SlotIndex(id)];

    public PlayerSlot? AssignedSlot(LocalPlayer character) =>
        _slots.FirstOrDefault(slot => slot.Character == character);

    public bool IsAvailable(int id, LocalPlayer candidate) =>
        _slots.Exists(slot => slot.Id == id) && Characters.Contains(candidate) &&
        !_slots.Exists(slot => slot.Id != id && slot.Character == candidate);

    public PlayerSlot AddSlot()
    {
        if (!CanAddSlot)
            throw new InvalidOperationException();

        var number = 1;
        while (NameInUse($"Gracz {number}"))
            number++;
        var slot = new PlayerSlot(_nextId, $"Gracz {number}", Colour: Enumerable.Range(0, MatchSetup.MaximumPlayers)
            .First(colour => CanUseColour(_nextId, colour)));
        _nextId++;
        _slots.Add(slot);
        return slot;
    }

    public void RemoveSlot(int id)
    {
        if (!CanRemoveSlot)
            throw new InvalidOperationException();
        _slots.RemoveAt(SlotIndex(id));
    }

    public string? Rename(int id, string value)
    {
        var index = SlotIndex(id);
        var name = value.Trim().Normalize(NormalizationForm.FormC);
        if (name.Length == 0)
            return "Wpisz nazwę gracza.";
        if (StringInfo.ParseCombiningCharacters(name).Length > MaximumNameLength)
            return $"Nazwa może mieć najwyżej {MaximumNameLength} znaki.";
        if (NameInUse(name, id))
            return "Ta nazwa jest już zajęta.";

        _slots[index] = _slots[index] with { Name = name };
        return null;
    }

    public void SelectCharacter(int id, LocalPlayer character)
    {
        var index = SlotIndex(id);
        if (!IsAvailable(id, character))
            throw new ArgumentException("Postać jest niedostępna.", nameof(character));
        _slots[index] = _slots[index] with { Character = character };
    }

    public bool CanDrawCharacter(int id) => Characters.Any(character => IsAvailable(id, character));

    public IReadOnlyList<LocalPlayer> CharacterDrawCandidates(int id, LocalPlayer? current)
    {
        var candidates = Characters.Where(character => IsAvailable(id, character)).ToList();
        if (candidates.Count > 1 && current is not null)
            candidates.Remove(current);
        return candidates;
    }

    public LocalPlayer? DrawCharacter(int id, LocalPlayer? current, Random? random = null)
    {
        var candidates = CharacterDrawCandidates(id, current);
        return candidates.Count == 0 ? null : candidates[(random ?? Random.Shared).Next(candidates.Count)];
    }

    public MatchSetup CreateSetup() => Setup with
    {
        Players = Slots.Select(slot => slot.Character is { } character
            ? character with { Name = slot.Name }
            : throw new InvalidOperationException("Wybierz postać dla każdego gracza.")).ToArray()
    };

    private int SlotIndex(int id)
    {
        var index = _slots.FindIndex(slot => slot.Id == id);
        return index >= 0 ? index : throw new ArgumentOutOfRangeException(nameof(id));
    }

    private bool NameInUse(string name, int? except = null) =>
        _slots.Any(slot => slot.Id != except && StringComparer.OrdinalIgnoreCase.Equals(slot.Name, name));
}
