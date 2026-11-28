#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using MagicznyMiecz.Gameplay;

namespace MagicznyMiecz.Presentation;

internal sealed class DecisionText(
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? captions,
    Func<string, string> recordName, Func<string, string> statName, Func<int, string> playerName)
{
    public string Prompt(ChooseEffect choice, int player, string? targetCard) => choice.Kind switch
    {
        DecisionKind.OptionalAction => $"{recordName(choice.Source!)} · użyć efektu?",
        DecisionKind.Action => recordName(choice.Source!),
        DecisionKind.CombatMode => $"{playerName(player)} · wybierz sposób walki",
        DecisionKind.CombatReaction => $"{playerName(player)} · zastosować reakcję?",
        DecisionKind.CombatSpoils => $"{playerName(player)} · wybierz skutek walki",
        DecisionKind.CombatDisplace => $"{playerName(player)} · przepędzić pokonaną postać?",
        DecisionKind.CombatRepeat => "Zaatakować drugi raz?",
        DecisionKind.CombatRoll => $"{playerName(player)} · wybierz wynik rzutu",
        DecisionKind.StatBonus => "Premia do próby",
        DecisionKind.RollBonus => $"Premia do rzutu · wypadło {choice.Value}",
        DecisionKind.RollRetry => $"Rzut {choice.Value} · powtórzyć?",
        DecisionKind.StatExchange => "Wymiana",
        DecisionKind.InventoryExchange => "Wybierz kartę do wymiany",
        DecisionKind.InventoryLoss => "Wybierz kartę do odłożenia",
        DecisionKind.SpellPlayer => "Komu przywrócić początkowe Życie?",
        DecisionKind.SpellRelocation => "Na które pole się przenieść?",
        DecisionKind.SpellDraw => $"{recordName(choice.Source!)} · jak dobrać zaklęcie?",
        DecisionKind.SpellKeep => "Wybierz jedno zaklęcie",
        DecisionKind.SpellEvent => "Wybierz odkrytą kartę Zdarzeń",
        DecisionKind.SpellEventDestination => "Na które pole przenieść kartę?",
        DecisionKind.EncounterAbility => $"Zdolność postaci · {recordName(targetCard!)}",
        DecisionKind.Displacement => $"Wybierz, dokąd przepędzić postać · rzut {choice.Value}",
        DecisionKind.Relocation => "Wybierz pole przeniesienia",
        DecisionKind.Legacy => choice.Prompt!,
        _ => throw new ArgumentOutOfRangeException(nameof(choice))
    };

    public string Label(ChooseEffect choice, MatchDecisionOption option, string? legacyLabel)
    {
        if (option.CombatMode is { } mode)
        {
            var name = mode.Card is { } card
                ? Caption(card, mode.Mode) ?? legacyLabel ?? recordName(card) : "Bez broni";
            if (!mode.UseRollAbility)
                return $"{name} · Rzuć raz";
            var keep = mode.Keep switch { "lowest" => "najniższy", "chosen" => "wybrany", _ => "najwyższy" };
            return $"{name} · Rzuty: {mode.Rolls}, zachowaj {keep} wynik";
        }
        return choice.Kind switch
        {
            DecisionKind.Action => Caption(choice.Source!, option.Id) ?? Summary(option.Effects, option.Index),
            DecisionKind.OptionalAction => "Użyj",
            DecisionKind.CombatReaction => option.Id == "apply" ? "Zastosuj" : "Pomiń",
            DecisionKind.CombatSpoils => SpoilsLabel(option.Spoils!, option),
            DecisionKind.CombatDisplace => "Przepędź",
            DecisionKind.CombatRepeat => "Zaatakuj ponownie",
            DecisionKind.CombatRoll => $"{option.Value}",
            DecisionKind.StatBonus => option.Id == "keep" ? "Bez premii" : $"Premia do parametru: {option.Value:+0;-0}",
            DecisionKind.RollBonus => option.Id == "keep" ? $"Zachowaj {option.Value}" : $"Zmień wynik na {option.Value}",
            DecisionKind.RollRetry => option.Id == "keep" ? $"Zachowaj {option.Value}" : "Powtórz rzut",
            DecisionKind.StatExchange => ExchangeLabel((TradeEffect)option.Effects[0]),
            DecisionKind.InventoryExchange => ExchangeLabel((InventoryTradeEffect)option.Effects[0], option.Target!.Card!),
            DecisionKind.InventoryLoss or DecisionKind.SpellKeep => recordName(option.Target!.Card!),
            DecisionKind.SpellPlayer => playerName(option.Target!.Player!.Value),
            DecisionKind.SpellDraw => option.Id == "draw" ? "Dobierz jedno zaklęcie" : "Wybierz spośród dobranych zaklęć",
            DecisionKind.SpellEvent => $"{recordName(option.Target!.Field!)} · {recordName(option.Target.Card!)}",
            DecisionKind.Relocation or DecisionKind.Displacement or DecisionKind.SpellRelocation or DecisionKind.SpellEventDestination
                => recordName(option.Target!.Field!),
            DecisionKind.EncounterAbility => option.Encounter switch
            {
                EncounterResponse.Continue => "Rozpatrz normalnie",
                EncounterResponse.Ignore => "Pomiń kartę",
                _ => "Spróbuj pokonać rzutem"
            },
            DecisionKind.Legacy => legacyLabel!,
            _ => throw new ArgumentOutOfRangeException(nameof(choice))
        };
    }

    private string ExchangeLabel(TradeEffect trade) =>
        $"{statName(trade.Give)} −{trade.GiveAmount} · {statName(trade.Receive)} +{trade.ReceiveAmount}";

    private string ExchangeLabel(InventoryTradeEffect trade, string card) =>
        $"{recordName(card)} · +{trade.Amount} {statName(trade.Stat)}";

    private string SpoilsLabel(CombatSpoils spoils, MatchDecisionOption option) => spoils.Kind switch
    {
        "health" when spoils.Transfer => "Odbierz i przejmij Życie",
        "health" when option.Id == "health" => "Odbierz 1 Życie",
        "health" => $"Odbierz {spoils.Amount} Życia",
        "gold" => "Zabierz 1 złoto",
        "item" => $"Zabierz: {recordName(option.Target!.Card!)}",
        _ => "Zakończ bez zdobyczy"
    };

    private string? Caption(string record, string? id) =>
        id is not null && captions is not null && captions.TryGetValue(record, out var options) &&
        options.TryGetValue(id, out var caption) ? caption : null;

    private string Summary(IReadOnlyList<MatchEffect> effects, int index)
    {
        var descriptions = effects.Select(effect => effect switch
        {
            ChangeStatEffect change => $"{statName(change.Stat)} {change.Amount:+0;-0;0}",
            TradeEffect trade => $"{trade.GiveAmount} × {statName(trade.Give)} → {trade.ReceiveAmount} × {statName(trade.Receive)}",
            RelocateEffect { Destination: "same_ring" } => "Przenieś się w obrębie kręgu",
            RelocateEffect relocation => recordName(relocation.Destination),
            ShopEffect shop => $"{recordName(shop.Card)} · {shop.Price} złota",
            _ => null
        }).OfType<string>().ToArray();
        return descriptions.Length == effects.Count && descriptions.Length > 0
            ? string.Join(", ", descriptions) : $"Wariant {index + 1}";
    }
}
