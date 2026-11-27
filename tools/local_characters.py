from .local_test import compile_roll_table


class CharacterRules:
    def __init__(self, fields, board_fields, cards, equipment):
        self.fields = fields
        self.board_fields = board_fields
        self.cards = cards
        self.equipment = equipment

    def apply(self, player: dict, actions: list[dict]) -> None:
        for action in actions:
            kind = action["mechanic_id"]
            trigger = action["trigger"]
            p = action["parameters"]
            predicates = action.get("condition", {}).get("all", [])
            field = next((item["parameters"]["field"] for item in predicates if item["type"] == "at_field"), None)
            if field in self.board_fields and field not in self.fields:
                continue
            if action["review_status"] == "invalid":
                raise ValueError(f"Niepoprawne przypisanie postaci {player['name']}: {kind}.")
            if (kind, trigger) in {
                ("steal_spell", "on_encounter"), ("choose_roll", "before_roll"), ("repeat_attack", "after_combat"),
                ("ignore_encounter", "on_enter"), ("roll_dice", "before_card_loss"),
            }:
                continue
            if kind == "grant_resource" and trigger == "setup" and p["target"] == "self":
                if p["resource"] == "spell":
                    player["startingSpells"] = p["amount"]
                    continue
                if p["resource"] == "gold":
                    player["initialStats"]["gold"] = p["amount"]
                    continue
            elif kind == "select_card" and p["pool"] == "available" and (
                trigger == "setup" or (trigger == "on_use" and field in self.fields and action.get("optional"))
            ):
                card = self.cards.get(p["card"])
                if card and card["type"] == "wyposazenie":
                    self.equipment[card["id"]] = card
                    if trigger == "setup":
                        player.setdefault("initialCards", []).append(card["id"])
                    else:
                        player.setdefault("equipmentRecovery", []).append(dict(field=field, card=card["id"]))
                    continue
            elif kind == "spell_reserve" and trigger == "while_active":
                player["spellReserve"] = p["minimum"]
                continue
            elif kind == "ignore_encounter":
                if trigger == "before_explore" and p["subject"] == "leave_drawn_face_down" and action.get("optional"):
                    player["skipFieldFaceDown"] = True
                    continue
                if trigger == "on_encounter":
                    subject = p["subject"]
                    if subject in {"demons", "meetings", "strangers"} or subject in self.cards:
                        player.setdefault("encounterAbilities", []).append(dict(
                            subject=subject, optional=action.get("optional", False), newlyDrawn=p.get("newly_drawn", False)))
                        continue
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
                continue
            elif kind == "reroll" and trigger == "after_roll" and p.get("context") == "prayer":
                player["fieldRollRetry"] = dict(context=p["context"], attempts=p["attempts"])
                continue
            elif kind == "trade" and trigger == "on_use" and p == {
                "offer": "companion", "offer_amount": 1, "receive": "health",
                "receive_amount": p["receive_amount"], "quantity": "once",
            }:
                player["companionLife"] = p["receive_amount"]
                continue
            elif kind == "displace_defeated" and trigger == "after_spoils" and action.get("optional"):
                player["displaceDefeated"] = dict(count=p["count"], sides=p["sides"])
                continue
            elif trigger == "choose_spoils" and action.get("optional"):
                stat = next((item["parameters"]["stat"] for item in predicates if item["type"] == "enemy_stat"), None)
                transfer = kind == "transfer" and p["resource"] == "health" and p["source"] == "defeated" and p["recipient"] == "self"
                take = kind == "lose_stat" and p["stat"] == "health" and p["target"] == "one"
                if stat in {"power", "magic"} and (take or transfer):
                    player["combatLifeReward"] = dict(stat=stat, amount=p["amount"], transfer=transfer)
                    continue
            raise ValueError(f"Nieobsługiwana akcja postaci {player['name']}: {kind} ({trigger}).")


def compile_trial(action: dict, mechanic: str, parameter: str, value: str) -> dict:
    def branch(children):
        if not children:
            return []
        if len(children) != 1 or children[0]["trigger"] != "in_branch" or children[0]["mechanic_id"] != mechanic or (
            children[0]["parameters"].get(parameter) != value or children[0]["review_status"] == "invalid"
        ):
            raise ValueError(f"Próba zdolności wymaga rozstrzygnięcia {mechanic}.")
        return [True]

    if action["parameters"].get("adjustment", "none") != "none":
        raise ValueError("Próba zdolności wymaga rzutu bez korekty.")
    table = compile_roll_table(action, branch)
    return dict(count=table["count"], sides=table["sides"], success=[
        dict(minimum=row["minimum"], maximum=row["maximum"]) for row in table["ranges"] if row["effects"]
    ])
