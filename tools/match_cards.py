from .assignment_tree import walk_actions
from .card_fields import ENEMIES
from .catalog import INT_MAX, INT_MIN
from .match_effects import combat, inventory_trade, matches, validate_player_effect
from .match_field_rules import compile_field_rules
from .opponent_groups import GROUP_PREFIX, runtime_selector


OWNER = {"all": [{"type": "owns_source", "parameters": {}}]}


class CardCompiler:
    def __init__(self, cards, effects):
        self.cards = cards
        self.effects = effects

    def compile(self, card: dict, actions: list[dict]) -> dict:
        key = card["id"]
        result = dict(id=key, name=card["name"], description=card["text"] or "")
        subtype = card.get("subtype")
        kind = card["type"]
        mechanics = [action["mechanic_id"] for action in actions]
        if kind == "zaklecie":
            if len(actions) == 1 and matches(actions[0], "counter_spell", "on_spell", optional=True):
                return dict(result, handTiming="counterSpell")
            raise ValueError("Nieobsługiwane przypisania zaklęcia: " + self.action_list(actions))
        if kind == "wyposazenie" or subtype == "przedmiot_magiczny":
            self.inventory_rules(result, actions)
            self.validate_owned_bonuses(result)
            if kind == "zdarzenie":
                result["resolutionOrder"] = card["resolution_order"]
            return dict(result, collect=True, canSell=True)
        if kind == "charakter":
            if len(actions) == 1 and matches(actions[0], "show_alignment", "while_active"):
                return dict(result, goodAlignmentSide=actions[0]["parameters"]["good"])
            raise ValueError("Nieobsługiwany znacznik natury: " + self.action_list(actions))
        if kind == "kamien":
            self.effects.status_effect(key)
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
        pools = [a for a in actions if a["trigger"] == "on_draw" and a["mechanic_id"] == "card_pool"]
        if pools:
            if len(pools) != 1 or not matches(pools[0], "card_pool", "on_draw"):
                raise ValueError("Karta wymaga jednego bezwarunkowego zapasu na początku.")
            pool = pools[0]["parameters"]
            if pool["resource"] not in {"gold", "magic", "power", "health"}:
                raise ValueError(f"Nieobsługiwany zasób zapasu: {pool['resource']}.")
            return dict(result, remainOnField=True, stock=pool["amount"], stockStat=pool["resource"],
                        effects=self.effects.compile_actions(card, [a for a in actions if a is not pools[0]]))
        if subtype == "przyjaciel":
            companion = self.companion_setup(card, result, actions)
            self.validate_owned_bonuses(companion)
            return companion
        if not actions:
            raise ValueError("Brak przypisań spotkania.")
        remain = subtype in {"nieznajomy", "miejsce"}
        if (remain and "discard_source" in mechanics) or "discard_source" in mechanics[:-1]:
            raise ValueError("Nieobsługiwany moment odrzucenia karty: " + self.action_list(actions))
        return dict(result, remainOnField=remain, effects=self.effects.compile_actions(card, actions))

    def compile_spell(self, card: dict, actions: list[dict]) -> dict:
        if not actions or any(action["review_status"] == "invalid" for action in actions):
            return {}
        for destination, timing in (("discard_pile", "removeEvent"), ("same_ring_unoccupied", "moveEvent")):
            if all(action["trigger"] in {"turn_start", "after_movement"}
                   and matches(action, "move_card", action["trigger"], optional=action.get("optional", False))
                   and action["parameters"] == {"card": "face_up_event", "destination": destination}
                   for action in actions):
                timings = [action["trigger"] for action in actions]
                if len(set(timings)) != len(actions):
                    raise ValueError("Zaklęcie wymaga jednego przypisania na moment.")
                result = dict(handTiming=timing, spellTriggers=timings)
                required = [action["trigger"] for action in actions if not action.get("optional", False)]
                if required:
                    result["requiredSpellTargetTriggers"] = required
                return result
        if len(actions) == 1:
            action = actions[0]
            kind, params = action["mechanic_id"], action["parameters"]
            optional = action.get("optional", False)
            if kind == "restore_initial_health" and matches(action, kind, "on_use", optional=optional) and params.get("target") == "one":
                return dict(handTiming="restorePlayer", mayDeclineSpellTarget=optional)
            if kind == "relocate" and matches(action, kind, "instead_of_movement", optional=optional) and not action.get("actions") and params == {
                "destination": "same_ring", "arrival": "encounter", "target": "self",
            }:
                return dict(handTiming="replaceMovement", mayDeclineSpellTarget=optional)
        if all(a["trigger"] == "turn_start" for a in actions):
            return dict(handTiming="openingSpell", effects=self.effects.compile_actions(card, actions, "turn_start"))
        return {}

    def add_field_rules(self, result: dict, actions: list[dict]) -> None:
        for key, trigger in (("fieldEntryRules", "on_enter"), ("cardLossRules", "before_card_loss")):
            record = dict(result, id=result.get("id", result.get("characterCard")))
            if rules := compile_field_rules(actions, trigger, lambda action: self.effects.compile_action(record, action)):
                result[key] = rules

    @staticmethod
    def action_list(actions):
        return ", ".join(f"{index} ({action['mechanic_id']})" for index, action in enumerate(actions, 1))

    @staticmethod
    def owned_bonus(result, action):
        if not matches(action, "bonus_stat", "while_active", condition=OWNER):
            return False
        params = action["parameters"]
        bonuses = result.setdefault("ownedBonuses", {})
        stat = params["stat"]
        bonuses[stat] = bonuses.get(stat, 0) + params["delta"]
        return True

    @staticmethod
    def validate_owned_bonuses(result):
        for stat, amount in result.get("ownedBonuses", {}).items():
            if not INT_MIN <= amount <= INT_MAX:
                raise ValueError(f"Suma stałych premii {stat} przekracza zakres liczby całkowitej.")

    def combat_conditions(self, record, action):
        condition = action.get("condition")
        if not condition:
            return {}
        mode, predicates = next(iter(condition.items()))
        remaining = [predicate for predicate in predicates if predicate not in OWNER["all"]]
        if not remaining or (mode == "any" and len(remaining) != len(predicates)):
            return {}
        tests = self.effects.compile_conditions(record, action["mechanic_id"], {mode: remaining}, combat_context=True)
        return dict(conditions=tests)

    def inventory_rules(self, result, actions):
        self.add_field_rules(result, actions)
        for index, action in enumerate(actions, 1):
            kind, trigger, p = action["mechanic_id"], action["trigger"], action["parameters"]
            if trigger in {"on_enter", "before_card_loss"} or self.owned_bonus(result, action):
                continue
            if matches(action, "trade", "on_use", optional=action.get("optional", False), condition=OWNER):
                result.setdefault("inventoryTrades", []).append(inventory_trade(p))
                continue
            predicates = next(iter(action.get("condition", {}).values()), [])
            combat_bonus = trigger == "before_combat" or trigger == "while_active" and (
                "opponent" in action or any(test["type"] in {"in_combat", "enemy_stat"} for test in predicates))
            if kind == "bonus_stat" and combat_bonus and p["stat"] in {"power", "magic"}:
                result.setdefault("combatOptions", []).append(dict(id=f"bonus_{index}", stat=p["stat"],
                    opponent=runtime_selector(action.get("opponent")),
                    bonuses=[dict(amount=p["delta"], optional=action.get("optional", False))],
                    **self.combat_conditions(result, action)))
                continue
            if kind == "choose_action" and trigger == "before_combat" and action.get("optional") and not p.get("repeat"):
                conditions = self.combat_conditions(result, action)
                for branch in action["branches"]:
                    bonuses = []
                    stats = set()
                    for child in branch["actions"]:
                        if child["mechanic_id"] != "bonus_stat" or child["trigger"] != "in_branch":
                            raise ValueError(f"Nieobsługiwana czynność w wariancie walki {branch['id']}.")
                        stats.add(child["parameters"]["stat"])
                        bonus = dict(amount=child["parameters"]["delta"], opponent=runtime_selector(child.get("opponent")),
                                     **self.combat_conditions(result, child))
                        if child.get("optional"):
                            bonus["optional"] = True
                        bonuses.append(bonus)
                    if len(stats) != 1 or not stats <= {"power", "magic"}:
                        raise ValueError(f"Wariant walki {branch['id']} wymaga premii do jednego parametru walki.")
                    mode = dict(id=branch["id"], stat=next(iter(stats)), bonuses=bonuses, **conditions)
                    if "opponent" in action:
                        mode["opponent"] = runtime_selector(action["opponent"])
                    result.setdefault("combatOptions", []).append(mode)
                continue
            if trigger == "after_combat":
                predicates = action.get("condition", {}).get("all", [])
                loss = {"type": "combat_result", "parameters": {"result": "loss"}}
                if loss in predicates:
                    stats = {c["parameters"]["stat"] for c in predicates if c["type"] == "enemy_stat"}
                    if len(stats) > 1:
                        raise ValueError("Reakcja po walce wymaga jednego parametru starcia.")
                    remaining = [c for c in predicates if c not in [loss, *OWNER["all"]] and c["type"] != "enemy_stat"]
                    reaction = {k: v for k, v in action.items() if k not in {"optional", "condition", "opponent"}}
                    if remaining:
                        reaction["condition"] = {"all": remaining}
                        if action.get("optional"):
                            reaction["optional"] = True
                    effect = self.effects.compile_action(result, reaction, combat_context=True)
                    if effect:
                        validate_player_effect(effect, combat_loss=True)
                        rule = dict(stat=next(iter(stats), None),
                                    optional=not remaining and action.get("optional", False), effects=[effect])
                        if "opponent" in action:
                            rule["opponent"] = runtime_selector(action["opponent"])
                        result.setdefault("combatLossRules", []).append(rule)
                    continue
            if matches(action, "win_combat", "on_encounter", optional=action.get("optional", False), condition=OWNER):
                opponent = p["opponent"]
                if opponent == "source_card":
                    raise ValueError("Wskaż przeciwnika dla wygranej wynikającej z posiadanego wyposażenia.")
                if (opponent in {"any_enemy", "demon", "beast", "non_demon", "power_enemy", "magic_enemy"}
                        or opponent in self.effects.source_card_ids or opponent in self.cards or opponent.startswith(GROUP_PREFIX)):
                    key = "optionalVictories" if action.get("optional") else "automaticVictories"
                    result.setdefault(key, []).append(runtime_selector(opponent))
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
        encounters = []
        for index, action in enumerate(actions, 1):
            p = action["parameters"]
            if action["trigger"] == "on_encounter":
                encounters.append(action)
            elif matches(action, "trade", "on_use", optional=action.get("optional", False), condition=OWNER):
                result.setdefault("inventoryTrades", []).append(inventory_trade(p))
            elif self.owned_bonus(result, action):
                continue
            elif (matches(action, "draw_select", "before_spell_draw",
                          optional=action.get("optional", False), condition=OWNER)
                  and (p["deck"], p["quantity"], p["keep"]) == ("spell", "fixed", "keep_one")
                  and "spellChoiceCount" not in result):
                result["spellChoiceCount"] = p["count"]
                result["optionalSpellSelection"] = action.get("optional", False)
            else:
                raise ValueError(f"Nieobsługiwane przypisanie {index} ({action['mechanic_id']}) przyjaciela.")
        requires_recruitment = any(a["mechanic_id"] == "recruit_companion" for a in walk_actions(encounters))
        return dict(result, remainOnField=requires_recruitment, collect=not requires_recruitment, isCompanion=True,
                    effects=self.effects.compile_actions(card, encounters))
