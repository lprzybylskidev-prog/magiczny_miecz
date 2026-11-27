from collections import Counter
from pathlib import Path

from .local_characters import CharacterRules
from .mechanic_catalog import read_json
from .local_test import ENCOUNTERS, RING, SPELLS, LocalTestScenario, change_stat, combat, compile_roll_table, export_scenario, optional_action

NEW_GAME = "scenarios/dolny_krag.json"
EQUIPMENT = "equipment"
ROSTER = Path(__file__).with_name("data") / "local_game_cards.json"
STATS = {"power", "magic", "gold", "health"}


def export_new_game(versions, version, bank, output=None):
    return export_scenario(versions, version, bank, LowerRingScenario, NEW_GAME, output)


class LowerRingScenario(LocalTestScenario):
    def __init__(self, snapshot: dict):
        super().__init__(snapshot)
        self.board_fields = {field["id"]: field for field in self.board["fields"]}
        self.fields = {key: field for key, field in self.board_fields.items() if field["area"] == RING}
        self.catalog_cards = {card["id"]: card for card in snapshot["cards"]}
        self.shop_items = {}
        self.start_equipment = {}
        extra = read_json(ROSTER)
        for key in extra["characters"] + extra["cards"]:
            if key not in self.catalog_cards:
                raise ValueError(f"Brak karty nowej gry: {key}.")
            self.cards[key] = self.catalog_cards[key]

    def build(self) -> dict:
        spaces = self.spaces()
        characters = [card for card in self.cards.values() if card["type"] == "postac"]
        if len(characters) < 6 or any(card.get("mgr_field_id") not in self.fields for card in characters):
            raise ValueError("Nowa gra wymaga co najmniej sześciu postaci z polami startowymi w Dolnym Kręgu.")

        compiler = CharacterRules(self.fields, self.board_fields, self.catalog_cards, self.start_equipment)
        players = []
        for card in characters:
            player = dict(self.player(card), characterCard=card["id"])
            compiler.apply(player, self.assignments["cards"].get(card["id"], []))
            players.append(player)
        self.cards.update(self.shop_items)
        self.cards.update(self.start_equipment)
        cards = [self.card_setup(card) for card in self.cards.values()]
        for record in players + cards:
            for key in ("fieldEntryRules", "cardLossRules"):
                if key not in record:
                    continue
                rules = record[key]
                record[key] = [dict(rule, fields=[field for field in rule["fields"] if field in self.fields])
                               for rule in rules
                               if not rule["fields"] or any(field in self.fields for field in rule["fields"])]

        setup = self.match_data(cards, players[:2], spaces)
        setup.update(progressGoal=1, cardsBeforeFieldEffects=True, characterPool=players, spellDeck=SPELLS)
        for stat in setup["stats"]:
            if stat["id"] in {"power", "magic"}:
                stat["useInitialAsMinimum"] = True
            if stat["id"] == "health":
                stat.pop("maximum")
        spell_deck = next(deck for deck in setup["decks"] if deck["id"] == SPELLS)
        spell_deck.update(shuffle=True, recycleDiscarded=True)
        if len(spell_deck["cards"]) < sum(sorted((player.get("startingSpells", 0) for player in players), reverse=True)[:6]):
            raise ValueError("Talia zaklęć nie wystarcza na wyposażenie startowe.")
        equipment_ids = dict.fromkeys([*self.shop_items, *self.start_equipment]).keys()
        stock = Counter(equipment_ids) | Counter(
            key for player in players for key in player.get("initialCards", []))
        if stock:
            setup["decks"].append(dict(id=EQUIPMENT, cards=list(stock.elements()), returnDiscarded=True))
        return setup

    def card_setup(self, card: dict) -> dict:
        actions = self.assignments["cards"].get(card["id"], [])
        if card["type"] == "zaklecie":
            effect = self.spell(actions)
            if effect:
                return dict(id=card["id"], name=card["name"], description=card["text"], **effect)
        if card["type"] == "zdarzenie" and card.get("subtype") == "nieznajomy" and any(
            action.get("branches") and any(
                child["mechanic_id"] == "apply_status_card" for row in action["branches"] for child in row["actions"]
            ) for action in actions
        ):
            setup = dict(id=card["id"], name=card["name"], description=card["text"],
                         resolutionOrder=card["resolution_order"], remainOnField=True,
                         effects=self.field_actions(card, actions, "on_encounter"))
        else:
            setup = super().card_setup(card)
        tags = {"spotkanie": "meetings", "nieznajomy": "strangers", "wrog_demon": "demons",
                "wrog": "enemies", "wrog_bestia": "beasts"}
        if kind := tags.get(card.get("subtype")):
            setup["encounterKind"] = kind
        return setup

    def spell(self, actions: list[dict]) -> dict:
        if not actions or any(action["review_status"] == "invalid" for action in actions):
            return {}
        if all(action["mechanic_id"] == "move_card" and action["parameters"] ==
               {"card": "face_up_event", "destination": "discard_pile"} for action in actions):
            return dict(handTiming="removeEvent", spellTriggers=[action["trigger"] for action in actions])
        if len(actions) == 1:
            action = actions[0]
            kind, params = action["mechanic_id"], action["parameters"]
            if kind == "restore_initial_health" and params.get("target") == "one":
                return dict(handTiming="restorePlayer")
            if kind == "relocate" and action["trigger"] == "instead_of_movement" and params == {
                "destination": "same_ring", "arrival": "encounter", "target": "self",
            }:
                return dict(handTiming="replaceMovement")
            if kind == "trade" and action["trigger"] == "turn_start":
                effect = self.trade(params, ValueError("Nieobsługiwana wymiana zasobów zaklęcia."))
                return dict(handTiming="openingSpell", effects=[effect])
        return {}

    def spaces(self) -> list[dict]:
        width, height = self.board["size"]
        spaces = {}
        for key, record in self.fields.items():
            x, y = record["pawn"]
            space = dict(id=key, name=record["name"], links=[], description=record["text"] or "",
                         area=record["area"], pawn=dict(x=x / width, y=y / height))
            actions = self.assignments["fields"].get(key, [])
            draw = [action for action in actions if action["mechanic_id"] == "fill_card_slots"]
            if draw:
                if len(draw) != 1 or draw[0]["trigger"] != "on_enter" or draw[0]["parameters"]["deck"] != "encounter" or (
                    draw[0].get("optional") or draw[0].get("condition") or draw[0]["review_status"] == "invalid"
                ):
                    raise ValueError(f"Nieobsługiwane dobieranie na polu {record['name']}.")
                space["draw"] = dict(deck=ENCOUNTERS, slots=draw[0]["parameters"]["total"])
            effects = self.field_actions(record, [action for action in actions if action not in draw])
            if effects:
                space["effects"] = effects
            if not draw and not effects:
                raise ValueError(f"Brak wykonywalnych zasad pola {record['name']}.")
            spaces[key] = space

        for link in self.board["links"]:
            start, end = link["start"], link["end"]
            if link["kind"] != "path" or start not in spaces or end not in spaces:
                continue
            spaces[start]["links"].append(dict(destination=end, direction="forward"))
            if link["two_way"]:
                spaces[end]["links"].append(dict(destination=start, direction="backward"))
        if not spaces or any(
            len(space["links"]) != 2 or {link["direction"] for link in space["links"]} != {"forward", "backward"}
            for space in spaces.values()
        ):
            raise ValueError("Nowa gra wymaga zamkniętego Dolnego Kręgu z dwiema trasami ruchu.")
        return list(spaces.values())

    def field_actions(self, record: dict, actions: list[dict], trigger="on_enter") -> list[dict]:
        return [effect for action in actions if (effect := self.field_action(record, action, trigger))]

    def field_action(self, record: dict, action: dict, trigger: str) -> dict:
        kind, params = action["mechanic_id"], action["parameters"]
        error = ValueError(f"Nieobsługiwana akcja pola {record['name']}: {kind}.")
        if action["review_status"] == "invalid" or action["trigger"] != trigger:
            raise error

        if kind == "choose_action":
            branches = action.get("branches")
            if not branches or (params.get("repeat") and not action.get("optional")):
                raise error
            options = [dict(label=branch["label"], effects=self.field_actions(record, branch["actions"], "in_branch"))
                       for branch in branches
                       if not any(entry["mechanic_id"] == "crossing" and
                                  self.is_outside_ring(entry["parameters"]["destination"]) for entry in branch["actions"])]
            if not options:
                return {}
            effect = dict(type="choose", prompt=record["name"], options=options,
                          optional=action.get("optional", False), repeat=params.get("repeat", False))
        elif kind == "roll_dice" and params.get("adjustment", "none") == "none":
            effect = compile_roll_table(action, lambda children: self.field_actions(record, children, "in_branch"))
        elif kind in {"gain_stat", "lose_stat"} and params["stat"] in STATS and params["target"] == "self":
            effect = change_stat(params["stat"], params["amount"] * (-1 if kind == "lose_stat" else 1))
        elif kind == "discard_cards" and params == {"resource": "item", "amount": 1, "all_cards": False}:
            effect = dict(type="inventoryLoss", resource="item")
        elif kind == "lose_gold" and params["target"] == "self":
            effect = change_stat("gold", -params["amount"])
        elif kind == "combat" and params["strength"] > 0 and params["opponent"] != "unresolved":
            effect = combat(params["stat"], params["strength"], params["opponent"])
        elif kind == "restore_initial_health":
            effect = dict(type="heal", amount=2**31 - 1)
        elif kind == "extra_move":
            effect = dict(type="extraMove", count=params["amount"])
        elif kind == "relocate" and params["target"] == "self" and params["arrival"] in {"encounter", "end_turn"}:
            destination = params["destination"]
            if self.is_outside_ring(destination):
                return {}
            if destination != "same_ring" and destination not in self.fields:
                raise error
            effect = dict(type="relocate", destination=destination, exploreOnArrival=params["arrival"] == "encounter",
                          optional=action.get("optional", False))
        elif kind == "trade":
            effect = self.trade(params, error)
        elif kind == "shop":
            card = self.catalog_cards.get(params["item"])
            if not card or card["type"] != "wyposazenie":
                raise error
            self.shop_items[card["id"]] = card
            effect = dict(type="shop", deck=EQUIPMENT, card=card["id"], price=params["price"])
        elif kind in {"apply_status_card", "change_alignment_from", "skip_turns", "no_effect"} or (
            kind == "grant_resource" and params["resource"] in {"gold", "health", "spell"} and params["target"] == "self"
        ):
            action = {key: value for key, value in action.items() if key not in {"optional", "condition"}}
            effect = self.encounter_effect(record, action)
        else:
            raise error

        if not effect:
            return {}
        if action.get("optional") and kind not in {"choose_action", "relocate"}:
            effect = optional_action(record["name"], "Wykonaj", effect)
        if condition := action.get("condition"):
            predicates = next(iter(condition.values()))
            if not all(predicate["type"] == "alignment" for predicate in predicates):
                raise error
            alignments = {predicate["parameters"]["alignment"] for predicate in predicates}
            if "all" in condition and len(alignments) != 1:
                raise error
            effect = dict(type="conditional", requirements=[], alignments=sorted(alignments), onMatch=[effect])
        return effect

    def is_outside_ring(self, destination: str) -> bool:
        return destination in self.board_fields and destination not in self.fields

    @staticmethod
    def trade(params: dict, error: ValueError) -> dict:
        offer, receive = params["offer"], params["receive"]
        repeat = params["quantity"] == "player"
        if offer == "item" and params["offer_amount"] == 1 and receive == "gold":
            return dict(type="sellEquipment", gold=params["receive_amount"], repeat=repeat)
        if offer in STATS and receive in STATS:
            return dict(type="trade", give=offer, giveAmount=params["offer_amount"], receive=receive,
                        receiveAmount=params["receive_amount"], repeat=repeat, limitReceiveToInitial=receive == "health")
        raise error
