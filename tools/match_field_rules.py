from .assignment_tree import walk_actions

def compile_field_rules(actions: list[dict], trigger: str, compile_action) -> list[dict]:
    before_loss = trigger == "before_card_loss"
    rules = []
    for action in actions:
        if action["trigger"] != trigger:
            continue
        filters = action.get("condition", {})
        predicates = filters.get("any", filters.get("all", []))
        fields = [predicate["parameters"]["field"] for predicate in predicates if predicate["type"] == "at_field"]
        recognized = {"at_field"} if "any" in filters else {"at_field", "owns_source", "inventory_min"}
        if before_loss and "any" not in filters:
            recognized.add("card_loss_resource")
        elif "all" in filters:
            recognized.add("alignment")
        if (not fields and not before_loss) or any(predicate["type"] not in recognized for predicate in predicates):
            raise ValueError(f"Nieobsługiwane warunki mechaniki {action['mechanic_id']} przy {trigger}.")
        if "all" in filters and len(set(fields)) > 1:
            continue
        minimum_items = max((p["parameters"]["amount"] for p in predicates if p["type"] == "inventory_min"), default=0)
        resources = {p["parameters"]["resource"] for p in predicates if p["type"] == "card_loss_resource"}
        alignments = {p["parameters"]["alignment"] for p in predicates if p["type"] == "alignment"}
        if len(resources) > 1 or len(alignments) > 1:
            continue
        rule = dict(fields=fields, effects=[], minimumInventory=minimum_items, lossResource=next(iter(resources), None))
        if alignments:
            rule["alignment"] = next(iter(alignments))
        if (not before_loss and action["mechanic_id"] == "prevent_effect" and not action.get("optional")
                and action["parameters"] == {"effect": "owner_health_loss", "target": "self"}):
            rules.append(dict(rule, preventHealthLoss=True))
            continue
        if any(a["mechanic_id"] == "ignore_encounter" for a in walk_actions([action])) and before_loss:
            raise ValueError("Pominięcie pola wymaga reakcji wejścia.")
        if before_loss and any(a["mechanic_id"] in {"lose_item_or_companion", "discard_cards", "drop_cards", "apply_status_card"}
                               for a in walk_actions([action])):
            raise ValueError("Reakcja na utratę nie może zmienić ekwipunku w trakcie tej samej utraty.")
        effect = compile_action({key: value for key, value in action.items() if key != "condition"})
        if effect:
            rules.append(dict(rule, effects=[effect]))
    return rules
