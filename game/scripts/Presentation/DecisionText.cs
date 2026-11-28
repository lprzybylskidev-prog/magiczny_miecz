#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using MagicznyMiecz.Gameplay;

namespace MagicznyMiecz.Presentation;

internal sealed class DecisionText(
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? captions,
    Func<string, string> recordName, Func<string, string> statName, Func<int, string> playerName)
{
    public static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? ReadCaptions(string json)
    {
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = MatchSetupJson.MaxCatalogDepth });
        if (!document.RootElement.TryGetProperty("choiceCaptions", out var captions))
            return null;
        var items = captions.Deserialize<Dictionary<string, IReadOnlyDictionary<string, string>>>();
        if (items is null || items.Values.Any(options => options is null ||
                options.Values.Any(string.IsNullOrWhiteSpace)))
            throw new JsonException("Nieprawidłowe podpisy wariantów.");
        return items;
    }

    public string Prompt(MatchDecision choice) => choice.Kind switch
    {
        DecisionKind.OptionalAction => $"{recordName(choice.Source!)} · użyć efektu?",
        DecisionKind.Action => recordName(choice.Source!),
        DecisionKind.CombatMode => $"{playerName(choice.Player)} · wybierz sposób walki",
        DecisionKind.CombatBonus => $"{recordName(choice.Source!)} · zastosować premię w walce?",
        DecisionKind.CombatReaction => $"{playerName(choice.Player)} · zastosować reakcję?",
        DecisionKind.CombatSpoils => $"{playerName(choice.Player)} · wybierz skutek walki",
        DecisionKind.CombatDisplace => $"{playerName(choice.Player)} · przepędzić pokonaną postać?",
        DecisionKind.CombatRepeat => "Zaatakować drugi raz?",
        DecisionKind.CombatRoll => $"{playerName(choice.Player)} · wybierz wynik rzutu",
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
        DecisionKind.EncounterAbility => choice.TargetCard is { } target ? $"Zdolność postaci · {recordName(target)}" : "Zdolność postaci",
        DecisionKind.AutomaticVictory => "Rozstrzygnąć starcie bez rzutu?",
        DecisionKind.SkipTurnsTarget => "Wybierz postać, która utraci tury",
        DecisionKind.EffectPlayerTarget => "Wybierz postać, którą obejmie skutek",
        DecisionKind.Displacement => $"Wybierz, dokąd przepędzić postać · rzut {choice.Value}",
        DecisionKind.Relocation => "Wybierz pole przeniesienia",
        _ => throw new ArgumentOutOfRangeException(nameof(choice))
    };

    public string Label(MatchDecision choice, MatchDecisionOption option)
    {
        if (option.CombatMode is { } mode)
        {
            var name = mode.Card is { } card
                ? Caption(card, mode.Mode) ?? recordName(card) : "Bez broni";
            if (!mode.UseRollAbility)
                return $"{name} · Rzuć raz";
            var keep = mode.Keep switch { "lowest" => "najniższy", "chosen" => "wybrany", _ => "najwyższy" };
            return $"{name} · Rzuty: {mode.Rolls}, zachowaj {keep} wynik";
        }
        return choice.Kind switch
        {
            DecisionKind.Action => Caption(choice.Source!, option.Id) ?? Summary(option.Effects, option.Index),
            DecisionKind.OptionalAction => "Użyj",
            DecisionKind.CombatBonus => $"Zastosuj {option.Value:+0;-0;0}",
            DecisionKind.CombatReaction => "Zastosuj",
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
            DecisionKind.SpellPlayer or DecisionKind.SkipTurnsTarget or DecisionKind.EffectPlayerTarget =>
                playerName(option.Target!.Player!.Value),
            DecisionKind.SpellDraw => option.Id == "draw" ? "Dobierz jedno zaklęcie" : "Wybierz spośród dobranych zaklęć",
            DecisionKind.SpellEvent => $"{recordName(option.Target!.Field!)} · {recordName(option.Target.Card!)}",
            DecisionKind.Relocation or DecisionKind.Displacement or DecisionKind.SpellRelocation or DecisionKind.SpellEventDestination
                => recordName(option.Target!.Field!),
            DecisionKind.EncounterAbility => option.Encounter switch
            {
                EncounterResponse.Ignore => "Pomiń kartę",
                _ => "Spróbuj pokonać rzutem"
            },
            DecisionKind.AutomaticVictory => option.Source is { } equipment
                ? $"{recordName(equipment)} · {recordName(option.Target!.Card!)}"
                : $"Użyj {recordName(choice.Source!)}",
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
        var descriptions = effects.Select(Describe).OfType<string>().ToArray();
        return descriptions.Length == effects.Count && descriptions.Length > 0
            ? string.Join(", ", descriptions) : $"Wariant {index + 1}";
    }

    private string? Describe(MatchEffect effect) => effect switch
    {
        ChangeStatEffect change => $"{statName(change.Stat)} {change.Amount:+0;-0;0}",
        TradeEffect trade => $"{trade.GiveAmount} × {statName(trade.Give)} → {trade.ReceiveAmount} × {statName(trade.Receive)}",
        RelocateEffect { Destination: "same_ring" } => "Przenieś się w obrębie kręgu",
        RelocateEffect relocation => recordName(relocation.Destination),
        ShopEffect shop => $"{recordName(shop.Card)} · {shop.Price} złota",
        HealEffect { Amount: int.MaxValue } => "Przywróć początkowe Życie",
        HealEffect heal => $"Odnów do {heal.Amount} Życia",
        OfferSpellEffect spell => $"Zaklęcia do dobrania · {spell.Count}",
        PlayerTargetsEffect targeted when Describe(targeted.Effect) is { } action => targeted.Target switch
        {
            "area" => $"Postacie w obszarze · {action}",
            "all" => $"Wszystkie postacie · {action}",
            _ => $"Wybrana postać · {action}"
        },
        _ => null
    };
}
