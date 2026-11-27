from .match_cards import ENCOUNTERS, SPELLS, MatchCards, change_stat, combat, compile_roll_table, condition_effect, matches, optional_action
from .match_characters import CharacterRules


EQUIPMENT = "equipment"
STATS = {"power", "magic", "gold", "health"}
RUNTIME_CATALOG = "match_catalog.json"


class MatchCatalog(MatchCards):
    def __init__(self, snapshot: dict, *, source_card_ids=()):
        self.catalog_cards = {card["id"]: card for card in snapshot["cards"]}
        self.source_card_ids = set(source_card_ids)
        self.cards = {key: card for key, card in self.catalog_cards.items()
                      if card["face"] == "awers" and card["type"] in
                      {"postac", "wyposazenie", "zdarzenie", "zaklecie", "kamien", "charakter"}}
        self.boards = snapshot["boards"]
        self.fields = {field["id"]: field for board in self.boards for field in board["fields"]}
        self.assignments = snapshot["assignments"]
        self.diagnostics = []

    def compile(self, version: int, revision: int) -> dict:
        for key, card in self.catalog_cards.items():
            if card["face"] == "awers" and card["type"] != "pion" and key not in self.cards:
                self.report(key, card["type"], "Silnik lokalnej partii nie ma talii ani reguł tego rodzaju karty.")
        spaces = self.spaces()
        characters = []
        for key in self.ids_by_type("postac"):
            card = self.cards[key]
            if card.get("mgr_field_id") not in self.fields:
                self.report(key, "MGR", f"Niedostępne pole startowe: {card.get('mgr_field_id')}.")
                continue
            try:
                character = dict(self.player(card), characterCard=key)
                rules = CharacterRules(self.fields, self.cards)
                actions = self.assignments["cards"].get(key, [])
                available_actions = []
                for index, action in enumerate(actions, 1):
                    if self.unavailable_field_rule(key, action, str(index)):
                        continue
                    if (action["mechanic_id"], action["trigger"]) == ("ignore_encounter", "on_encounter"):
                        subject = action["parameters"].get("subject", "")
                        if subject in self.source_card_ids and subject not in self.cards:
                            self.report(key, f"{index} (ignore_encounter)", f"Niedostępna karta spotkania: {subject}.")
                            continue
                    available_actions.append(action)
                    try:
                        rules.apply(character, action)
                    except (KeyError, ValueError) as error:
                        raise ValueError(f"Przypisanie {index} ({action['mechanic_id']}): {error}") from error
                self.add_field_rules(character, available_actions)
                self.filter_field_rules(character)
                characters.append(character)
            except (KeyError, ValueError) as error:
                self.report(key, "postać", str(error))

        cards = []
        for key, card in self.cards.items():
            try:
                compiled = dict(self.card_setup(card), image=card["image"],
                                backImage=self.related_image(card.get("back_id")),
                                pawnImage=self.related_image(card.get("pawn_id")))
                if pawn := self.catalog_cards.get(card.get("pawn_id")):
                    compiled["pawnBackImage"] = self.related_image(pawn.get("back_id"))
                self.filter_field_rules(compiled)
                cards.append(compiled)
            except (KeyError, ValueError) as error:
                self.report(key, "karta", str(error), blocking=True)

        decks = []
        for kind, deck, options in (
            ("zdarzenie", ENCOUNTERS, dict(shuffle=True)),
            ("zaklecie", SPELLS, dict(shuffle=True, isPrivate=True, recycleDiscarded=True)),
            ("wyposazenie", EQUIPMENT, dict(returnDiscarded=True)),
        ):
            ids = [key for key in self.ids_by_type(kind) for _ in range(1 + len(self.cards[key].get("copies", [])))]
            decks.append(dict(id=deck, cards=ids, **options))
        for key, present in (("plansza", spaces), ("postacie", len(characters) >= 2),
                             ("Zdarzenia", decks[0]["cards"]), ("Zaklęcia", decks[1]["cards"])):
            if not present:
                self.report(key, "katalog", "Za mało zatwierdzonej zawartości.", blocking=True)

        markers = [card["id"] for card in cards if card.get("goodAlignmentSide")]
        if len(markers) > 1:
            self.report(", ".join(markers), "show_alignment", "Oczekiwano jednego znacznika natury.", blocking=True)
        return dict(formatVersion=1, catalogVersion=version, revision=revision, diagnostics=self.diagnostics, setup=dict(
            players=[], spaces=spaces, progressGoal=1, characterPool=characters,
            cards=cards, decks=decks, spellDeck=SPELLS, alignmentMarker=next(iter(markers), None),
            boardImage=self.boards[0]["image"] if len(self.boards) == 1 else None,
            cardsBeforeFieldEffects=True, playerContest=dict(stat="power", chooseSpoils=True),
            handLimit=dict(stat="magic", bands=[
                dict(minimum=2, capacity=1), dict(minimum=3, capacity=2), dict(minimum=6, capacity=3),
            ]),
            stats=[
                dict(id="power", name="Miecz", initial=0, useInitialAsMinimum=True),
                dict(id="magic", name="Magia", initial=0, useInitialAsMinimum=True),
                dict(id="health", name="Życie", initial=4),
                dict(id="gold", name="Złoto", initial=1),
            ],
        ))

    def related_image(self, key):
        if key is None:
            return None
        if key not in self.catalog_cards:
            raise ValueError(f"Niedostępny zasób graficzny: {key}.")
        return self.catalog_cards[key]["image"]

    def report(self, record, assignment, message, *, blocking=False):
        self.diagnostics.append(dict(record=record, assignment=assignment, message=message, blocking=blocking))

    def unavailable_field_rule(self, record, action, assignment):
        condition = action.get("condition", {})
        predicates = next(iter(condition.values()), [])
        missing = [predicate["parameters"]["field"] for predicate in predicates
                   if predicate["type"] == "at_field" and predicate["parameters"]["field"] not in self.fields]
        if missing:
            self.report(record, f"{assignment} ({action['mechanic_id']})", "Niedostępne pola: " + ", ".join(missing))
        return bool(missing) and ("all" in condition or len(missing) == len(predicates))

    def filter_field_rules(self, record):
        for kind in ("fieldEntryRules", "cardLossRules"):
            if kind in record:
                record[kind] = [dict(rule, fields=[field for field in rule["fields"] if field in self.fields])
                                for rule in record[kind]
                                if not rule["fields"] or any(field in self.fields for field in rule["fields"])]
        if "fieldBonuses" in record:
            record["fieldBonuses"] = [bonus for bonus in record["fieldBonuses"] if bonus["field"] in self.fields]

    def spaces(self):
        spaces = {}
        for board in self.boards:
            width, height = board["size"]
            for record in board["fields"]:
                key = record["id"]
                x, y = record["pawn"]
                space = dict(id=key, name=record["name"], links=[], description=record["text"] or "",
                             area=record["area"], areaName=board["areas"][record["area"]], board=board["id"],
                             image=board["image"], pawn=dict(x=x / width, y=y / height))
                actions = self.assignments["fields"].get(key, [])
                draws = [action for action in actions if action["mechanic_id"] == "fill_card_slots"]
                try:
                    if draws:
                        draw = draws[0]
                        draw_index = actions.index(draw) + 1
                        if len(draws) != 1 or draw["trigger"] != "on_enter" or draw.get("optional") or draw.get("condition") \
                                or draw["parameters"]["deck"] != "encounter":
                            raise ValueError(f"Nieobsługiwane przypisanie {draw_index} (fill_card_slots).")
                        space["draw"] = dict(deck=ENCOUNTERS, slots=draw["parameters"]["total"])
                    space["effects"] = self.field_actions(record, actions)
                    if not actions:
                        raise ValueError("Brak przypisania pola.")
                except (KeyError, ValueError) as error:
                    self.report(key, "pole", str(error), blocking=True)
                spaces[key] = space

            for link in board["links"]:
                start, end = link["start"], link["end"]
                direction = link.get("direction")
                roll = link.get("roll")
                kind = link["kind"]
                if (kind not in {"path", "wrap"} or start not in spaces or end not in spaces
                        or roll is not None and (roll not in range(1, 5) or direction is None)
                        or kind == "wrap" and roll is None):
                    self.report(start, f"trasa → {end}", "Niespójna lub nieobsługiwana trasa.", blocking=True)
                    continue
                spaces[start]["links"].append(dict(destination=end, direction=direction or "forward", roll=roll, kind=kind))
                if link["two_way"]:
                    reverse = {"north": "south", "south": "north", "east": "west", "west": "east"}.get(direction)
                    reverse_roll = (roll + 1) % 4 + 1 if roll is not None else None
                    spaces[end]["links"].append(dict(destination=start, direction=reverse or "backward",
                                                     roll=reverse_roll, kind=kind))
        return list(spaces.values())

    def card_setup(self, card: dict) -> dict:
        actions = self.assignments["cards"].get(card["id"], [])
        for index, action in enumerate(actions, 1):
            if card["type"] != "postac":
                self.unavailable_field_rule(card["id"], action, str(index))
        if card["type"] == "zaklecie":
            effect = self.spell(actions)
            if effect:
                return dict(id=card["id"], name=card["name"], description=card["text"], **effect)
        setup = super().card_setup(card)
        tags = {"spotkanie": "meetings", "nieznajomy": "strangers", "wrog_demon": "demons",
                "wrog": "enemies", "wrog_bestia": "beasts"}
        if kind := tags.get(card.get("subtype")):
            setup["encounterKind"] = kind
        return setup

    def spell(self, actions: list[dict]) -> dict:
        if not actions or any(action["review_status"] == "invalid" for action in actions):
            return {}
        if all(action["trigger"] in {"turn_start", "after_movement"}
               and matches(action, "move_card", action["trigger"], optional=action.get("optional", False))
               and action["parameters"] ==
               {"card": "face_up_event", "destination": "discard_pile"} for action in actions):
            return dict(handTiming="removeEvent", spellTriggers=[action["trigger"] for action in actions])
        if len(actions) == 1:
            action = actions[0]
            kind, params = action["mechanic_id"], action["parameters"]
            if kind == "restore_initial_health" and matches(action, kind, "on_use") and params.get("target") == "one":
                return dict(handTiming="restorePlayer")
            if kind == "relocate" and matches(action, kind, "instead_of_movement") and params == {
                "destination": "same_ring", "arrival": "encounter", "target": "self",
            }:
                return dict(handTiming="replaceMovement")
            if kind == "trade" and matches(action, kind, "turn_start", optional=True):
                effect = self.trade(params, ValueError("Nieobsługiwana wymiana zasobów zaklęcia."))
                return dict(handTiming="openingSpell", effects=[effect])
        return {}

    def field_actions(self, record: dict, actions: list[dict], trigger="on_enter") -> list[dict]:
        effects = []
        for index, action in enumerate(actions, 1):
            if trigger == "on_enter" and action["mechanic_id"] == "fill_card_slots":
                continue
            try:
                effect = self.field_action(record, action, trigger)
            except (KeyError, ValueError) as error:
                raise ValueError(f"Przypisanie {index} ({action['mechanic_id']}): {error}") from error
            if effect:
                effects.append(effect)
        return effects

    def field_action(self, record: dict, action: dict, trigger: str) -> dict:
        kind, params = action["mechanic_id"], action["parameters"]
        error = ValueError(f"Nieobsługiwana akcja pola {record['name']}: {kind}.")
        if action["trigger"] != trigger or "opponent" in action:
            raise error

        if kind == "choose_action":
            branches = action.get("branches")
            if not branches or (params.get("repeat") and not action.get("optional")):
                raise error
            options = [dict(label=branch["label"], effects=self.field_actions(record, branch["actions"], "in_branch"))
                       for branch in branches
                       if self.branch_is_available(record, branch["actions"])]
            if not options and action.get("optional"):
                return {}
            if not options:
                raise error
            effect = dict(type="choose", prompt=record["name"], options=options,
                          optional=action.get("optional", False), repeat=params.get("repeat", False))
        elif kind == "roll_dice":
            effect = compile_roll_table(action, lambda children: self.field_actions(record, children, "in_branch"))
        elif kind in {"gain_stat", "lose_stat"} and params["stat"] in STATS and params["target"] == "self":
            effect = change_stat(params["stat"], params["amount"] * (-1 if kind == "lose_stat" else 1))
        elif kind == "discard_cards" and params == {"resource": "item", "amount": 1, "all_cards": False}:
            effect = dict(type="inventoryLoss", resource="item")
        elif kind == "lose_gold" and params["target"] == "self":
            effect = change_stat("gold", -params["amount"])
        elif kind == "combat" and params["strength"] > 0 and params["opponent"] != "unresolved":
            effect = combat(params["stat"], params["strength"], params["opponent"])
        elif kind == "restore_initial_health" and not params:
            effect = dict(type="heal", amount=2**31 - 1)
        elif kind == "extra_move":
            effect = dict(type="extraMove", count=params["amount"])
        elif kind == "relocate" and params["target"] == "self" and params["arrival"] in {"encounter", "end_turn"}:
            destination = params["destination"]
            if destination != "same_ring" and destination not in self.fields:
                self.report(record["id"], kind, f"Niedostępny cel przeniesienia: {destination}.")
            effect = dict(type="relocate", destination=destination, exploreOnArrival=params["arrival"] == "encounter",
                          optional=action.get("optional", False))
        elif kind == "trade":
            effect = self.trade(params, error)
        elif kind == "shop":
            card = self.cards.get(params["item"])
            if not card or card["type"] != "wyposazenie":
                raise error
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
        return condition_effect(action.get("condition"), effect)

    def branch_is_available(self, record, actions):
        for action in actions:
            if action["mechanic_id"] == "crossing" and action["parameters"]["destination"] not in self.fields:
                self.report(record["id"], "crossing", f"Niedostępna przeprawa do {action['parameters']['destination']}.")
                return False
            if action["mechanic_id"] == "roll_dice" and any(
                    not self.branch_is_available(record, row["actions"]) for row in action.get("branches", [])):
                return False
        return True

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
