#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal sealed class MatchInventory(MatchPlayers _participants, IReadOnlyDictionary<string, CardSetup> _cards,
    IReadOnlyDictionary<string, MatchDeck> _decks, IReadOnlyList<LocalPlayer> _playerDefinitions)
{
    public bool LossPending { get; private set; }
    private bool _inventoryLossCancelled;

    public EffectStep Execute(EffectFrame frame, EffectSequence effects, int active, string space,
        string lossOrigin, FieldEncounters encounters)
    {
        var target = frame.Target;
        switch (frame.Effect)
        {
            case TradeEffect trade:
                if (_participants.TradeStats(active, trade) is not { } stats)
                    effects.Push(trade.OnUnavailable!, target);
                else if (trade.Repeat)
                {
                    effects.Offer(new ChooseEffect(null,
                        new[] { EffectSequence.Option(new ExecuteTradeEffect(trade), "exchange") },
                        Optional: true, Kind: DecisionKind.StatExchange), target);
                    return EffectStep.Suspend;
                }
                else
                    _participants.SetStats(active, stats);
                break;
            case ExecuteTradeEffect purchase:
                _participants.SetStats(active, _participants.TradeStats(active, purchase.Trade)!);
                effects.Push(purchase.Trade, target);
                break;
            case ShopEffect shop:
                if (CanBuy(active, shop) && _decks[shop.Deck].Take(shop.Card))
                {
                    _participants.ChangeStat(active, "gold", -shop.Price);
                    _participants.Collect(active, _cards[shop.Card]);
                }
                break;
            case InventoryTradeEffect sale:
                var saleOptions = _participants.EligibleCards(active, sale.Resource).Select(card =>
                    EffectSequence.Option(new ExchangeInventoryEffect(card.Index, sale), target:
                        new DecisionTarget(Card: _participants.States[active].Inventory[card.Index].Id, Player: active, Slot: card.Index))).ToArray();
                if (saleOptions.Length > 0)
                {
                    effects.Offer(new ChooseEffect(null, saleOptions, Optional: true, Kind: DecisionKind.InventoryExchange), target);
                    return EffectStep.Suspend;
                }
                break;
            case ExchangeInventoryEffect item:
                ApplyInventoryTrade(active, item.Index, item.Sale);
                if (item.Sale.Repeat)
                    effects.Push(item.Sale, target);
                break;
            case MoveInventoryEffect move:
                MoveInventory(active, space, encounters, move);
                break;
            case DropStatEffect drop:
                var amount = _participants.States[active].Stats[drop.Stat];
                _participants.ChangeStat(active, drop.Stat, -amount);
                for (var unit = 0; unit < amount; unit++)
                    encounters.Drop(space, new DrawnCard(null, _cards[drop.Card]));
                break;
            case InventoryLossEffect { Resource: "selected" }:
                if (target.Card is null)
                    throw new InvalidOperationException("Selected card loss requires an inventory iteration.");
                for (var slot = 0; slot < _participants.States[active].Inventory.Count; slot++)
                    if (ReferenceEquals(_participants.States[active].Inventory[slot], target.Card))
                    {
                        var resource = _cards[target.Card.Id].IsCompanion ? "companion" : "item";
                        StartInventoryLoss(effects, target, active, lossOrigin, new InventoryLossEffect(resource), slot);
                        break;
                    }
                break;
            case InventoryLossEffect loss:
                StartInventoryLoss(effects, target, active, lossOrigin, loss);
                break;
            case ContinueInventoryLossEffect nextLoss:
                if (ContinueInventoryLoss(effects, target, active, nextLoss))
                    return EffectStep.Suspend;
                break;
            case CancelInventoryLossEffect:
                if (!LossPending)
                    throw new InvalidOperationException("There is no pending inventory loss to cancel.");
                _inventoryLossCancelled = true;
                break;
            case LeaveInventoryEffect leave:
                DiscardInventory(_participants.RemoveInventory(leave.Player, leave.Index));
                break;
        }
        return EffectStep.Continue;
    }

    public IEnumerable<InventoryTradeEffect> AvailableTrades(int active, bool includeEquipment)
    {
        var trades = _playerDefinitions[active].InventoryTrades!;
        return (includeEquipment ? trades.Concat(
            _participants.States[active].Inventory.SelectMany(card => _cards[card.Id].InventoryTrades!)) : trades)
            .Distinct().Where(trade => _participants.EligibleCards(active, trade.Resource).Any());
    }

    public bool CanBuy(int active, ShopEffect shop) =>
        _participants.States[active].Stats["gold"] >= shop.Price && _decks[shop.Deck].HasAvailable(shop.Card);

    public void ApplyInventoryTrade(int active, int index, InventoryTradeEffect trade)
    {
        DiscardInventory(_participants.RemoveInventory(active, index));
        _participants.ChangeStat(active, trade.Stat, trade.Amount);
    }

    public IEnumerable<ChoiceOption> RecoveryOptions(int active, string space) =>
        _playerDefinitions[active].EquipmentRecovery is { } rules
            ? rules.Select((rule, index) => (rule, index)).Where(entry => entry.rule.Field == space &&
                _participants.States[active].Inventory.All(item => item.Id != entry.rule.Card) &&
                SourceDeck(_cards[entry.rule.Card])!.HasAvailable(entry.rule.Card))
                .Select(entry => new ChoiceOption(entry.index, _cards[entry.rule.Card].Name))
            : Enumerable.Empty<ChoiceOption>();

    public void Recover(int active, int index)
    {
        var card = _cards[_playerDefinitions[active].EquipmentRecovery![index].Card];
        SourceDeck(card)!.Take(card.Id);
        _participants.Collect(active, card);
    }

    private MatchDeck? SourceDeck(CardSetup card) => MatchDeck.SourceOf(_decks.Values, card);
    private void DiscardInventory(CardSetup card) => SourceDeck(card)?.Discard(card);

    private void MoveInventory(int active, string space, FieldEncounters encounters, MoveInventoryEffect move)
    {
        for (var slot = _participants.States[active].Inventory.Count - 1; slot >= 0; slot--)
        {
            if (_cards[_participants.States[active].Inventory[slot].Id].IsCompanion != (move.Resource == "companion"))
                continue;
            var card = _participants.RemoveInventory(active, slot);
            if (move.Drop)
                encounters.Drop(space, new DrawnCard(SourceDeck(card), card));
            else
                DiscardInventory(card);
        }
    }

    private IEnumerable<ChoiceOption> LossCandidates(int active, InventoryLossEffect loss) => _participants.States[active].Inventory
        .Select((card, index) => new ChoiceOption(index, card.Name))
        .Where(option => loss.Resource == "item_or_companion" ||
            _cards[_participants.States[active].Inventory[option.Index].Id].IsCompanion == (loss.Resource == "companion"));

    private void StartInventoryLoss(EffectSequence effects, EffectTarget target, int active, string lossOrigin, InventoryLossEffect loss, int? selected = null)
    {
        if (LossPending)
            throw new InvalidOperationException("An inventory loss reaction cannot start another inventory loss.");
        if (!LossCandidates(active, loss).Any())
            return;
        var ownedRules = _participants.States[active].Inventory.SelectMany(card => _cards[card.Id].CardLossRules!);
        var rules = ownedRules.Concat(_playerDefinitions[active].CardLossRules!)
            .Where(rule => (rule.Fields.Count == 0 || rule.Fields.Contains(lossOrigin)) &&
                _participants.States[active].Inventory.Count >= rule.MinimumInventory &&
                (rule.LossResource is null || rule.LossResource == loss.Resource)).ToArray();
        LossPending = true;
        _inventoryLossCancelled = false;
        effects.Push(new[] { new ContinueInventoryLossEffect(loss, rules, 0, selected) }, target);
    }

    private bool ContinueInventoryLoss(EffectSequence effects, EffectTarget target, int active, ContinueInventoryLossEffect next)
    {
        if (!_inventoryLossCancelled && next.NextRule < next.Rules.Count)
        {
            effects.Push(new[] { next with { NextRule = next.NextRule + 1 } }, target);
            effects.Push(next.Rules[next.NextRule].Effects, target);
            return false;
        }
        LossPending = false;
        if (_inventoryLossCancelled)
            return false;
        if (next.Selected is int index)
        {
            DiscardInventory(_participants.RemoveInventory(active, index));
            return false;
        }
        effects.Offer(new ChooseEffect(null, LossCandidates(active, next.Loss)
            .Select(card => EffectSequence.Option(new LeaveInventoryEffect(active, card.Index), target:
                new DecisionTarget(Card: _participants.States[active].Inventory[card.Index].Id, Player: active, Slot: card.Index))).ToArray(),
            Kind: DecisionKind.InventoryLoss), target);
        return true;
    }
}
