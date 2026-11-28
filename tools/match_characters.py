from .opponent_groups import GROUP_PREFIX, runtime_selector
from .match_effects import compile_roll_table, inventory_trade, matches


class CharacterRules:
    def __init__(self, fields, cards):
        self.fields = fields
        self.cards = cards

    def player(self, card: dict) -> dict:
        if not all(key in card for key in ("mgr_field_id", "miecz", "magia")):
            raise ValueError(f"Niepełne dane postaci {card['name']}.")
        player = dict(name=card["name"], startSpace=card["mgr_field_id"],
                      initialStats={"power": card["miecz"], "magic": card["magia"]},
                      alignment={
                          "dobra": "good", "zla": "evil", "chaotyczna": "neutral",
                      }[card["natura"]])
        return player

    def apply(self, player: dict, action: dict) -> None:
        kind = action["mechanic_id"]
        trigger = action["trigger"]
        p = action["parameters"]
        predicates = action.get("condition", {}).get("all", [])
        field = next((item["parameters"]["field"] for item in predicates if item["type"] == "at_field"), None)
        if action["review_status"] == "invalid":
            raise ValueError(f"Niepoprawne przypisanie postaci {player['name']}: {kind}.")
        if trigger in {"on_enter", "before_card_loss"}:
            return
        if "condition" in action and kind not in {"choose_roll", "select_card", "transfer", "lose_stat"}:
            raise ValueError(f"Nieobsługiwany warunek zdolności {kind}.")
        if "opponent" in action and (kind, trigger) not in {
            ("roll_dice", "before_combat"), ("choose_roll", "before_roll"), ("ignore_encounter", "on_encounter")
        }:
            raise ValueError(f"Nieobsługiwany przeciwnik dla {kind}.")
        if matches(action, "steal_spell", "on_encounter", optional=True) and "spellTheftCount" not in player:
            player["spellTheftCount"] = p["amount"]
            return
        if matches(action, "repeat_attack", "after_combat", optional=True):
            player["repeatAttackExceptSpoils"] = p["except_spoils"]
            return
        if kind == "choose_roll" and trigger == "before_roll" and "combatRollRule" not in player:
            if {predicate["type"] for predicate in predicates} == {"in_combat", "enemy_stat"} and len(predicates) == 2:
                stat = next(predicate["parameters"]["stat"] for predicate in predicates if predicate["type"] == "enemy_stat")
                player["combatRollRule"] = dict(stat=stat, count=p["count"], choice=p["choice"],
                                                optional=action.get("optional", False))
                if "opponent" in action:
                    player["combatRollRule"]["opponent"] = runtime_selector(action["opponent"])
                return
        if matches(action, "grant_resource", "setup") and p["target"] == "self":
            if p["resource"] == "spell":
                player["startingSpells"] = p["amount"]
                return
            if p["resource"] == "gold":
                player["initialStats"]["gold"] = p["amount"]
                return
        elif kind == "select_card" and p["pool"] == "available" and (
            matches(action, kind, "setup") or (trigger == "on_use" and field in self.fields and len(predicates) == 1
                                            and action.get("optional") and "opponent" not in action)
        ):
            card = self.cards.get(p["card"])
            if not card or card["type"] != "wyposazenie":
                raise ValueError(f"Niedostępne wyposażenie: {p['card']}.")
            if trigger == "setup":
                player.setdefault("initialCards", []).append(card["id"])
            else:
                player.setdefault("equipmentRecovery", []).append(dict(field=field, card=card["id"]))
            return
        elif matches(action, "spell_reserve", "while_active"):
            player["spellReserve"] = p["minimum"]
            return
        elif kind == "ignore_encounter":
            if (trigger == "before_explore" and p["subject"] == "leave_drawn_face_down" and action.get("optional")
                    and not p.get("newly_drawn")):
                player["skipFieldFaceDown"] = True
                return
            if trigger == "on_encounter":
                subject = p["subject"]
                if (subject in {"any_enemy", "demons", "meetings", "strangers", "non_demon", "power_enemy", "magic_enemy"}
                        or subject in self.cards
                        or subject.startswith(GROUP_PREFIX)):
                    ability = dict(subject=subject, optional=action.get("optional", False),
                                   newlyDrawn=p.get("newly_drawn", False))
                    if "opponent" in action:
                        ability["opponent"] = runtime_selector(action["opponent"])
                    player.setdefault("encounterAbilities", []).append(ability)
                    return
        elif kind == "roll_dice" and trigger in {"before_combat", "before_spell_effect"}:
            if trigger == "before_spell_effect":
                if "spellDefense" in player:
                    raise ValueError("Postać ma już skonfigurowaną próbę obrony przed zaklęciem.")
                player["spellDefense"] = compile_trial(action, "prevent_effect", "effect", "targeted_spell")
                if not action.get("optional"):
                    player["optionalSpellDefense"] = False
            else:
                subject = runtime_selector(action.get("opponent", "any_enemy"))
                player.setdefault("encounterAbilities", []).append(dict(
                    subject=subject, optional=action.get("optional", False),
                    victoryRoll=compile_trial(action, "win_combat", "opponent", subject)))
            return
        elif matches(action, "reroll", "after_roll", optional=True) and p.get("context") == "prayer":
            player["fieldRollRetry"] = dict(context=p["context"], attempts=p["attempts"])
            return
        elif matches(action, "trade", "on_use", optional=action.get("optional", False)):
            player.setdefault("inventoryTrades", []).append(inventory_trade(p))
            return
        elif matches(action, "displace_defeated", "after_spoils", optional=True):
            player["displaceDefeated"] = dict(count=p["count"], sides=p["sides"])
            return
        elif trigger == "choose_spoils" and action.get("optional"):
            stat = next((item["parameters"]["stat"] for item in predicates if item["type"] == "enemy_stat"), None)
            transfer = kind == "transfer" and p["resource"] == "health" and p["source"] == "defeated" and p["recipient"] == "self"
            take = kind == "lose_stat" and p["stat"] == "health" and p["target"] == "one"
            if len(predicates) == 1 and stat in {"power", "magic"} and (take or transfer):
                player["combatLifeReward"] = dict(stat=stat, amount=p["amount"], transfer=transfer)
                return
        raise ValueError(f"Nieobsługiwana akcja postaci {player['name']}: {kind} ({trigger}).")

def compile_trial(action: dict, mechanic: str, parameter: str, value: str) -> dict:
    def branch(children):
        if not children:
            return []
        child = children[0]
        if (len(children) != 1 or child["trigger"] != "in_branch" or child["mechanic_id"] != mechanic or
                child["review_status"] == "invalid" or child.get("optional") or "condition" in child or "opponent" in child):
            raise ValueError(f"Próba zdolności wymaga rozstrzygnięcia {mechanic}.")
        selector = runtime_selector(child["parameters"][parameter])
        if mechanic == "win_combat" and selector not in {"unresolved", "source_card"}:
            return [{} if selector in {value, "any_enemy"} else {"opponent": selector}]
        if mechanic == "prevent_effect" and child["parameters"] == {"effect": value, "target": "self"}:
            return [{}]
        raise ValueError(f"Nieobsługiwany parametr rozstrzygnięcia {mechanic}.")

    if action["parameters"].get("adjustment", "none") != "none":
        raise ValueError("Próba zdolności wymaga rzutu bez korekty.")
    table = compile_roll_table(action, branch)
    if table.get("context"):
        raise ValueError("Moment przypisania określa kontekst rzutu zdolności.")
    if table.get("clampToRanges"):
        first = min(table["ranges"], key=lambda row: row["minimum"])
        last = max(table["ranges"], key=lambda row: row["maximum"])
        first["minimum"] = table["count"]
        last["maximum"] = table["count"] * table["sides"]
    success = [
        dict(minimum=row["minimum"], maximum=row["maximum"], **row["effects"][0])
        for row in table["ranges"] if row["effects"]
    ]
    if not success:
        raise ValueError(f"Próba zdolności wymaga co najmniej jednego wyniku {mechanic}.")
    return dict(count=table["count"], sides=table["sides"], success=success)
