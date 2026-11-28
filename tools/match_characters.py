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
        if "opponent" in action and (kind, trigger) != ("roll_dice", "before_combat"):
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
            if trigger == "before_explore" and p["subject"] == "leave_drawn_face_down" and action.get("optional"):
                player["skipFieldFaceDown"] = True
                return
            if trigger == "on_encounter":
                subject = p["subject"]
                if subject in {"demons", "meetings", "strangers"} or subject in self.cards:
                    player.setdefault("encounterAbilities", []).append(dict(
                        subject=subject, optional=action.get("optional", False), newlyDrawn=p.get("newly_drawn", False)))
                    return
        elif kind == "roll_dice" and trigger in {"before_combat", "before_spell_effect"}:
            if trigger == "before_spell_effect":
                player["spellDefense"] = compile_trial(action, "prevent_effect", "effect", "targeted_spell")
            else:
                enemy_types = {"wrog": ("enemies", "any_enemy"), "wrog_demon": ("demons", "demon"),
                               "wrog_bestia": ("beasts", "beast")}
                subject, opponent = enemy_types.get(action.get("opponent"), (action.get("opponent"), action.get("opponent")))
                if subject is None:
                    raise ValueError("Próba walki wymaga wskazania przeciwnika.")
                player.setdefault("encounterAbilities", []).append(dict(
                    subject=subject, optional=action.get("optional", False),
                    victoryRoll=compile_trial(action, "win_combat", "opponent", opponent)))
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
        if len(children) != 1 or children[0]["trigger"] != "in_branch" or children[0]["mechanic_id"] != mechanic or (
            children[0]["parameters"].get(parameter) != value or children[0]["review_status"] == "invalid" or children[0].get("optional")
            or "condition" in children[0] or "opponent" in children[0]
        ):
            raise ValueError(f"Próba zdolności wymaga rozstrzygnięcia {mechanic}.")
        return [True]

    if action["parameters"].get("adjustment", "none") != "none":
        raise ValueError("Próba zdolności wymaga rzutu bez korekty.")
    table = compile_roll_table(action, branch)
    return dict(count=table["count"], sides=table["sides"], success=[
        dict(minimum=row["minimum"], maximum=row["maximum"]) for row in table["ranges"] if row["effects"]
    ])
