from .card_fields import ENEMIES


ENCOUNTERS = "encounters"
SPELLS = "spells"
OWNER = {"all": [{"type": "owns_source", "parameters": {}}]}


def matches(action, mechanic, trigger, *, optional=False, condition=None):
    return (action["mechanic_id"] == mechanic and action["trigger"] == trigger
            and action.get("optional", False) == optional and action.get("condition") == condition
            and "opponent" not in action)


def change_stat(stat: str, amount: int) -> dict:
    return dict(type="changeStat", stat=stat, amount=amount)


def optional_action(prompt: str, label: str, *effects: dict) -> dict:
    return dict(type="choose", prompt=prompt, optional=True, options=[dict(label=label, effects=list(effects))])


def combat(stat: str, strength: int, opponent: str) -> dict:
    return dict(type="challenge", stat=stat, target=strength, isCombat=True, opponent=opponent,
                rollAgainst=True, onFailure=[change_stat("health", -1)])


def compile_roll_table(action, compile_branch) -> dict:
    params = action["parameters"]
    count, sides = params["count"], params["sides"]
    adjustment = params.get("adjustment", "none")
    unmatched = params.get("unmatched", "no_effect")
    branches = action.get("branches", [])
    if not 1 <= count <= 100 or not 2 <= sides <= 1000 or not branches:
        raise ValueError("Tabela wymaga od 1 do 100 kości o 2–1000 ścianach.")
    if adjustment == "none" and any(not count <= row["min"] <= row["max"] <= count * sides for row in branches):
        raise ValueError("Przedziały tabeli muszą odpowiadać możliwym wynikom rzutu.")
    if adjustment != "none" and unmatched not in {"clamp", "no_effect"}:
        raise ValueError("Tabela z korektą wymaga ustawienia wyniku spoza tabeli.")
    table = dict(type="rollTable", count=count, sides=sides, ranges=[
        dict(minimum=row["min"], maximum=row["max"], effects=compile_branch(row["actions"]))
        for row in branches
    ])
    if params.get("context") == "prayer":
        table["context"] = "prayer"
    if adjustment != "none":
        sign, stat = adjustment.split("_", 1)
        table.update(adjustmentStat=stat, subtractStat=sign == "subtract", clampToRanges=unmatched == "clamp")
    return table


def compile_field_override(action: dict, *, before_loss: bool) -> dict:
    mechanic = action["mechanic_id"]
    params = action["parameters"]
    if mechanic == "ignore_encounter" and params["subject"] == "field_rule" and not before_loss:
        effect = dict(type="ignoreField")
    elif mechanic == "cancel_card_loss" and before_loss:
        effect = dict(type="cancelInventoryLoss")
    elif mechanic == "no_effect":
        return {}
    elif mechanic in {"gain_stat", "lose_stat"} and params["target"] == "self":
        amount = params["amount"] if mechanic == "gain_stat" else -params["amount"]
        effect = change_stat(params["stat"], amount)
    elif mechanic == "roll_dice" and params.get("adjustment", "none") == "none":
        def compile_branch(children):
            if any(child["trigger"] != "in_branch" or "condition" in child or "opponent" in child for child in children):
                raise ValueError("Tabela tej reakcji obsługuje akcje wariantu bez dodatkowych warunków.")
            return [value for child in children if (value := compile_field_override(child, before_loss=before_loss))]

        effect = compile_roll_table(action, compile_branch)
    else:
        raise ValueError(f"Nieobsługiwana akcja w tym momencie: {mechanic}.")
    if action.get("optional"):
        return optional_action("Użyć zdolności na tym polu?", "Użyj zdolności", effect)
    return effect


def compile_field_rules(actions: list[dict], trigger: str) -> list[dict]:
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
        effect = compile_field_override(action, before_loss=before_loss)
        if effect:
            rules.append(dict(rule, effects=[effect]))
    return rules


class MatchCards:
    def player(self, card: dict) -> dict:
        if not all(key in card for key in ("mgr_field_id", "miecz", "magia")):
            raise ValueError(f"Niepełne dane postaci {card['name']}.")
        player = dict(name=card["name"], startSpace=card["mgr_field_id"],
                      initialStats={"power": card["miecz"], "magic": card["magia"]},
                      alignment={
                          "dobra": "good", "zla": "evil", "chaotyczna": "neutral",
                      }[card["natura"]])
        return player

    def ids_by_type(self, kind: str) -> list[str]:
        return [key for key, card in self.cards.items() if card["type"] == kind]

    @staticmethod
    def add_field_rules(result: dict, actions: list[dict]) -> None:
        for key, trigger in (("fieldEntryRules", "on_enter"), ("cardLossRules", "before_card_loss")):
            if rules := compile_field_rules(actions, trigger):
                result[key] = rules

    def card_setup(self, card: dict) -> dict:
        key = card["id"]
        result = dict(id=key, name=card["name"], description=card["text"] or "")
        actions = self.assignments["cards"].get(key, [])
        subtype = card.get("subtype")
        kind = card["type"]
        mechanics = [action["mechanic_id"] for action in actions]
        if kind == "zaklecie":
            if actions and all(matches(a, "move_card", a["trigger"], optional=True)
                               and a["trigger"] in {"turn_start", "after_movement"}
                               and a["parameters"] == {"card": "face_up_event", "destination": "same_ring_unoccupied"}
                               for a in actions):
                return dict(result, handTiming="moveEvent", spellTriggers=[a["trigger"] for a in actions])
            if len(actions) == 1 and matches(actions[0], "counter_spell", "on_spell", optional=True):
                return dict(result, handTiming="counterSpell")
            raise ValueError("Nieobsługiwane przypisania zaklęcia: " + self.action_list(actions))
        if kind == "wyposazenie" or subtype == "przedmiot_magiczny":
            self.inventory_rules(result, actions)
            if kind == "zdarzenie":
                result["resolutionOrder"] = card["resolution_order"]
            return dict(result, collect=True, canSell=True)
        if kind == "charakter":
            if len(actions) == 1 and matches(actions[0], "show_alignment", "while_active"):
                return dict(result, goodAlignmentSide=actions[0]["parameters"]["good"])
            raise ValueError("Nieobsługiwany znacznik natury: " + self.action_list(actions))
        if kind == "kamien":
            self.status_effect(key)
            return result
        if kind != "zdarzenie":
            return result

        result["resolutionOrder"] = card["resolution_order"]
        if subtype in ENEMIES:
            if (len(actions) != 1 or not matches(actions[0], "combat", "on_encounter")
                    or actions[0]["parameters"]["opponent"] != "source_card"):
                raise ValueError("Nieobsługiwane przypisania wroga: " + self.action_list(actions))
            p = actions[0]["parameters"]
            return dict(result, remainUnlessWon=True, effects=[combat(p["stat"], p["strength"], key)])
        if mechanics == ["card_pool", "consume_card_pool"]:
            pool, take = actions
            if (matches(pool, "card_pool", "on_draw") and pool["parameters"]["resource"] == "health"
                    and matches(take, "consume_card_pool", "on_encounter", optional=True)):
                return dict(result, remainOnField=True, healthStock=pool["parameters"]["amount"],
                            effects=self.encounter_effects(card, [take]))
            raise ValueError("Nieobsługiwany zapas karty: " + self.action_list(actions))
        if "recruit_companion" in mechanics:
            return self.companion_setup(card, result, actions)
        if len(actions) == 1 and matches(actions[0], "trade", "on_use", optional=True, condition=OWNER):
            trade = actions[0]["parameters"]
            if (trade["offer"] == "item" and trade["offer_amount"] == 1 and trade["receive"] == "gold"
                    and trade["quantity"] == "player"):
                return dict(result, collect=True, isCompanion=True, goldPerItem=trade["receive_amount"])
        if not actions:
            raise ValueError("Brak przypisań spotkania.")
        remain = subtype in {"nieznajomy", "miejsce"}
        if (remain and "discard_source" in mechanics) or "discard_source" in mechanics[:-1]:
            raise ValueError("Nieobsługiwany moment odrzucenia karty: " + self.action_list(actions))
        return dict(result, remainOnField=remain, effects=self.encounter_effects(card, actions))

    @staticmethod
    def action_list(actions):
        return ", ".join(f"{index} ({action['mechanic_id']})" for index, action in enumerate(actions, 1))

    def inventory_rules(self, result, actions):
        self.add_field_rules(result, actions)
        for index, action in enumerate(actions, 1):
            kind, trigger, p = action["mechanic_id"], action["trigger"], action["parameters"]
            if trigger in {"on_enter", "before_card_loss"}:
                continue
            if (kind == "bonus_stat" and p["stat"] == "power" and trigger == "while_active"
                    and not action.get("optional")
                    and action.get("condition") == {"all": [{"type": "in_combat", "parameters": {}}]}):
                result.setdefault("weaponBonuses", []).append(dict(amount=p["delta"], opponent=action.get("opponent")))
                continue
            if kind == "choose_action" and trigger == "before_combat":
                condition = {"all": [*OWNER["all"], {"type": "enemy_stat", "parameters": {"stat": "power"}}]}
                if (matches(action, kind, trigger, optional=True, condition=condition)
                        and not p.get("repeat") and len(action["branches"]) == 1):
                    children = action["branches"][0]["actions"]
                    if children and all(child["mechanic_id"] == "bonus_stat" and child["trigger"] == "in_branch"
                                        and child["parameters"]["stat"] == "power"
                                        and not child.get("optional") and not child.get("condition") for child in children):
                        result.setdefault("weaponBonuses", []).extend(
                            dict(amount=child["parameters"]["delta"], opponent=child.get("opponent")) for child in children)
                        continue
            if kind == "roll_dice" and trigger == "after_combat" and "combatProtectionRolls" not in result:
                condition = {"all": [*OWNER["all"], {"type": "combat_result", "parameters": {"result": "loss"}},
                                     {"type": "enemy_stat", "parameters": {"stat": "power"}}]}
                if matches(action, kind, trigger, optional=True, condition=condition):
                    def protects(children):
                        if not children or len(children) == 1 and matches(children[0], "no_effect", "in_branch"):
                            return []
                        if (len(children) == 1 and matches(children[0], "prevent_effect", "in_branch")
                                and children[0]["parameters"] == {"effect": "combat_health_loss", "target": "self"}):
                            return [True]
                        raise ValueError("Nieobsługiwany wariant ochrony w walce.")

                    table = compile_roll_table(action, protects)
                    if p == {"adjustment": "none", "count": 1, "sides": 6}:
                        result["combatProtectionRolls"] = [
                            value for row in table["ranges"] if row["effects"]
                            for value in range(row["minimum"], row["maximum"] + 1)]
                        continue
            if matches(action, "win_combat", "on_encounter", condition=OWNER):
                opponent = p["opponent"]
                if opponent == "demon" or opponent in self.cards:
                    result.setdefault("automaticVictories", []).append("demons" if opponent == "demon" else opponent)
                    continue
            predicates = action.get("condition", {}).get("all", [])
            if (len(predicates) == 2 and predicates[0] == OWNER["all"][0] and predicates[1]["type"] == "at_field"
                    and action.get("optional") and "opponent" not in action
                    and ((kind, trigger) == ("bonus_stat", "before_roll") and p["stat"] in {"power", "magic"}
                         or (kind, trigger) == ("change_roll", "after_roll"))):
                result.setdefault("fieldBonuses", []).append(
                    dict(field=predicates[1]["parameters"]["field"], amount=p["delta"], stat=p.get("stat")))
                continue
            raise ValueError(f"Nieobsługiwane przypisanie {index} ({kind}) w ekwipunku.")

    def companion_setup(self, card, result, actions):
        recruits = []
        for index, action in enumerate(actions, 1):
            p = action["parameters"]
            if action["mechanic_id"] == "recruit_companion" and action["trigger"] == "on_encounter":
                recruits.append(action)
            elif matches(action, "bonus_stat", "while_active", condition=OWNER) and p["stat"] == "magic":
                result["ownedMagic"] = result.get("ownedMagic", 0) + p["delta"]
            elif (matches(action, "draw_select", "before_spell_draw",
                          optional=action.get("optional", False), condition=OWNER)
                  and (p["deck"], p["quantity"], p["keep"]) == ("spell", "fixed", "keep_one")
                  and "spellChoiceCount" not in result):
                result["spellChoiceCount"] = p["count"]
                result["optionalSpellSelection"] = action.get("optional", False)
            else:
                raise ValueError(f"Nieobsługiwane przypisanie {index} ({action['mechanic_id']}) przyjaciela.")
        return dict(result, remainOnField=True, isCompanion=True, effects=self.encounter_effects(card, recruits))

    def encounter_effects(self, card: dict, actions: list[dict], trigger="on_encounter") -> list[dict]:
        effects = []
        for index, action in enumerate(actions, 1):
            try:
                if action["trigger"] != trigger or "opponent" in action:
                    raise ValueError(f"Nieobsługiwany moment {action['trigger']} lub dodatkowy kontekst.")
                effect = self.encounter_effect(card, action)
            except (KeyError, ValueError) as error:
                raise ValueError(f"Przypisanie {index} ({action['mechanic_id']}): {error}") from error
            if effect:
                effects.append(effect)
        return effects

    def encounter_effect(self, card: dict, action: dict) -> dict:
        mechanic = action["mechanic_id"]
        p = action["parameters"]
        if p.get("target", "self") != "self" and mechanic != "skip_turns":
            raise ValueError("Ta operacja wymaga celu „Rozpatrujący”.")
        if mechanic == "discard_source":
            if not matches(action, "discard_source", "on_encounter"):
                raise ValueError("Silnik odkłada tę kartę na końcu spotkania.")
            return {}
        if mechanic == "no_effect":
            return {}
        if mechanic == "roll_dice" and p.get("adjustment", "none") == "none":
            effect = compile_roll_table(action, lambda children: self.encounter_effects(card, children, "in_branch"))
        elif mechanic == "combat":
            effect = combat(p["stat"], p["strength"], p["opponent"])
        elif mechanic == "gain_stat" and p["stat"] in {"power", "magic"}:
            effect = change_stat(p["stat"], p["amount"])
        elif mechanic in {"grant_resource", "lose_stat"} and p.get("resource", p.get("stat")) in {"gold", "health"}:
            effect = change_stat(p.get("resource", p.get("stat")),
                                 p["amount"] if mechanic == "grant_resource" else -p["amount"])
        elif (mechanic == "draw_cards" and p["deck"] == "spell" or
              mechanic == "grant_resource" and p["resource"] == "spell"):
            effect = dict(type="offerSpell", deck=SPELLS, alignment="any", count=p["amount"])
        elif mechanic == "heal":
            effect = dict(type="heal", amount=p["amount"])
        elif mechanic == "skip_turns":
            effect = dict(type="skipTurns", turns=p["turns"], includesCurrent=p["includes_current"], target=p["target"])
        elif mechanic == "collect_tax":
            selector = {"alignment": p["alignment"]} if p["group"] == "alignment" else {"area": p["ring"]}
            effect = dict(type="tax", gold=p["gold"], health=p["health"], **selector)
        elif mechanic == "consume_card_pool":
            effect = dict(type="takeSourceHealth", amount=p["amount"])
        elif mechanic == "recruit_companion":
            effect = dict(type="recruitSource", healthCost=p["health_cost"])
        elif mechanic == "lose_item_or_companion":
            effect = dict(type="inventoryLoss", resource=p.get("resource", "item_or_companion"))
        elif mechanic == "discard_cards" and p == {"resource": "item", "amount": 1, "all_cards": False}:
            effect = dict(type="inventoryLoss", resource="item")
        elif mechanic == "roll_cliff":
            effect = dict(type="cliff", maximum=p["maximum"])
        elif mechanic == "roll_ravine":
            effect = dict(type="ravine", minimum=p["minimum"], opponent=p["opponent"])
        elif mechanic == "bridge_trap":
            effect = dict(type="bridgeTrap", stat=p["stat"],
                          destinations=[p[f"destination_{value}"] for value in range(1, 7)])
        elif mechanic == "change_alignment_from":
            effect = dict(type="fortuneNature", source=p["source"], destination=p["destination"])
        elif mechanic == "choose_action" and action.get("branches") and not p.get("repeat"):
            effect = dict(type="choose", prompt=card["name"], optional=action.get("optional", False),
                          options=[dict(label=row["label"], effects=self.encounter_effects(card, row["actions"], "in_branch"))
                                   for row in action["branches"]])
        elif mechanic == "apply_status_card":
            marker = p["card"]
            effect = self.status_effect(marker)
        else:
            raise ValueError(f"Nieobsługiwana akcja rekordu {card['name']}: {mechanic}.")
        if action.get("optional") and mechanic != "choose_action":
            effect = optional_action(f"{card['name']} · użyć efektu?", "Użyj", effect)
        return condition_effect(action.get("condition"), effect)

    def status_effect(self, marker: str) -> dict:
        actions = self.assignments["cards"].get(marker, [])
        if self.cards.get(marker, {}).get("type") != "kamien":
            raise ValueError(f"Niedostępna karta stanu: {marker}.")
        for index, action in enumerate(actions, 1):
            p = action["parameters"]
            valid = (
                matches(action, "set_status", "on_use") and p["target"] == "self" and p["status"] == "petrified"
                or matches(action, "drop_cards", "on_use") and p["all_cards"] and p["resource"] in {"item", "gold"}
                or matches(action, "discard_cards", "on_use") and p == {"resource": "companion", "all_cards": True}
                or matches(action, "restrict_action", "while_active") and p["action"] in {"own_companions", "use_spells"}
                or matches(action, "prevent_effect", "while_active") and p["target"] == "self"
                   and p["effect"] in {"owner_health_loss", "targeted_spell"}
            )
            if not valid:
                raise ValueError(f"{marker}: nieobsługiwane przypisanie {index} ({action['mechanic_id']}) stanu.")
        states = [a["parameters"] for a in actions
                  if a["mechanic_id"] == "set_status" and a["parameters"]["status"] == "petrified"]
        if len(states) != 1 or states[0]["duration"] != "turns":
            raise ValueError("Karta stanu musi definiować czas przemiany w turach.")
        drop = {a["parameters"]["resource"] for a in actions
                if a["mechanic_id"] == "drop_cards" and a["parameters"]["all_cards"]}
        discard = {a["parameters"]["resource"] for a in actions
                   if a["mechanic_id"] == "discard_cards" and a["parameters"]["all_cards"]}
        blocked = {a["parameters"]["action"] for a in actions if a["mechanic_id"] == "restrict_action"}
        prevented = {a["parameters"]["effect"] for a in actions if a["mechanic_id"] == "prevent_effect"}
        coin = next((key for key in self.ids_by_type("zdarzenie")
                     if any(a["mechanic_id"] == "grant_resource" and a["parameters"] ==
                            {"resource": "gold", "amount": 1, "target": "self"}
                            for a in self.assignments["cards"].get(key, []))), None)
        if "gold" in drop and coin is None:
            raise ValueError("Do odłożenia złota potrzeba karty przyznającej jedną sztukę złota.")
        return dict(type="petrify", turns=states[0]["turns"], marker=marker, oneGold=coin, deck=ENCOUNTERS,
                    dropItems="item" in drop, dropGold="gold" in drop, discardCompanions="companion" in discard,
                    blockSpells="use_spells" in blocked, preventHealthLoss="owner_health_loss" in prevented)




def condition_effect(condition, effect):
    if not condition:
        return effect
    predicates = next(iter(condition.values()))
    if not predicates or any(predicate["type"] != "alignment" for predicate in predicates):
        raise ValueError("W tym momencie obsługiwane są warunki natury.")
    alignments = {predicate["parameters"]["alignment"] for predicate in predicates}
    if "all" in condition and len(alignments) > 1:
        return {}
    return dict(type="conditional", requirements=[], alignments=sorted(alignments), onMatch=[effect])
