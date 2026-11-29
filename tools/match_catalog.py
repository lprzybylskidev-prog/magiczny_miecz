from .opponent_groups import card_filter_references, group_references
from .match_boards import BoardCompiler
from .match_cards import CardCompiler
from .match_effects import ENCOUNTERS, EQUIPMENT, SPELLS, EffectCompiler
from .match_characters import CharacterRules


RUNTIME_CATALOG = "match_catalog.json"


class MatchCatalog:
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
        self.groups = snapshot.get("opponent_groups", {})
        board_ids = {board["id"] for board in self.boards if board["fields"]}
        effects = EffectCompiler(self.cards, self.fields, self.assignments["cards"], self.source_card_ids,
                                 self.report, board_ids)
        self.card_compiler = CardCompiler(self.cards, effects)
        self.board_compiler = BoardCompiler(self.boards, self.assignments["fields"], effects, self.report)

    def compile(self, version: int, revision: int) -> dict:
        for key, card in self.catalog_cards.items():
            if card["face"] == "awers" and card["type"] != "pion" and key not in self.cards:
                self.report(key, card["type"], "Silnik lokalnej partii nie ma talii ani reguł tego rodzaju karty.")
        spaces = self.spaces()
        characters = self.compile_characters()
        cards = self.compile_cards()
        decks = self.compile_decks()
        for key, present in (("plansza", spaces), ("postacie", len(characters) >= 2),
                             ("Zdarzenia", decks[0]["cards"]), ("Zaklęcia", decks[1]["cards"])):
            if not present:
                self.report(key, "katalog", "Za mało zatwierdzonej zawartości.", blocking=True)

        playable_cards = {card["id"] for card in cards if card.get("remainUnlessWon")}
        for card, record, assignment in card_filter_references(self.assignments, self.source_card_ids):
            if card not in playable_cards:
                self.report(record, assignment, f"Niedostępny wróg {card}. Filtr nie dopasuje karty w talii.")
        for group, record, assignment in group_references(self.assignments):
            missing = [card for card in self.groups[group]["cards"] if card not in playable_cards]
            if missing:
                self.report(record, assignment, f"Grupa {group} bez niedostępnych kart: {', '.join(missing)}.")
        markers = [card["id"] for card in cards if card.get("goodAlignmentSide")]
        if len(markers) > 1:
            self.report(", ".join(markers), "show_alignment", "Oczekiwano jednego znacznika natury.", blocking=True)
        package = dict(formatVersion=2, catalogVersion=version, revision=revision, diagnostics=self.diagnostics, setup=dict(
            players=[], spaces=spaces, progressGoal=1, characterPool=characters,
            cards=cards, decks=decks, spellDeck=SPELLS, alignmentMarker=next(iter(markers), None),
            boards=[dict(id=board["id"], name=board["name"], image=board["image"],
                         width=board["size"][0], height=board["size"][1],
                         **({"uuid": board["uuid"]} if "uuid" in board else {}),
                         catalogSet=board.get("set", board["id"]),
                         rings=[area for area in board.get("rings", [])
                                if any(field["area"] == area for field in board["fields"])])
                    for board in self.boards if board["fields"]],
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
        if self.groups:
            package["setup"]["opponentGroups"] = {
                key: [card for card in group["cards"] if card in playable_cards] for key, group in self.groups.items()
            }
        return package

    def compile_characters(self):
        characters = []
        rules = CharacterRules(self.fields, self.cards)
        for key in self.ids_by_type("postac"):
            try:
                if character := self.compile_character(self.cards[key], rules):
                    characters.append(character)
            except (KeyError, ValueError) as error:
                self.report(key, "postać", str(error))
        return characters

    def compile_character(self, card, rules):
        key = card["id"]
        if card.get("mgr_field_id") not in self.fields:
            self.report(key, "MGR", f"Niedostępne pole startowe: {card.get('mgr_field_id')}.")
            return None
        character = dict(rules.player(card), characterCard=key)
        available_actions = []
        for index, action in enumerate(self.assignments["cards"].get(key, []), 1):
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
        self.card_compiler.add_field_rules(character, available_actions)
        self.filter_field_rules(character)
        return character

    def check_record(self, scope, identifier):
        try:
            if scope == "fields":
                self.board_compiler.compile_field_rules(self.fields[identifier])
            elif identifier not in self.cards:
                return ["Silnik lokalnej partii nie obsługuje jeszcze tej kategorii karty."]
            elif self.cards[identifier]["type"] == "postac":
                self.compile_character(self.cards[identifier], CharacterRules(self.fields, self.cards))
            else:
                self.card_setup(self.cards[identifier])
        except (KeyError, ValueError) as error:
            self.report(identifier, "kompilacja", str(error))
        return [f"{item['assignment']} · {item['message']}" for item in self.diagnostics]

    def compile_cards(self):
        cards = []
        for key, card in self.cards.items():
            try:
                compiled = dict(self.card_setup(card), image=card["image"],
                                category=card["type"], subtype=card.get("subtype"),
                                backImage=self.related_image(card.get("back_id")),
                                pawnImage=self.related_image(card.get("pawn_id")))
                if "uuid" in card:
                    compiled["uuid"] = card["uuid"]
                if back := self.catalog_cards.get(card.get("back_id")):
                    if "uuid" in back:
                        compiled["backUuid"] = back["uuid"]
                if pawn := self.catalog_cards.get(card.get("pawn_id")):
                    compiled["pawnBackImage"] = self.related_image(pawn.get("back_id"))
                    if "uuid" in pawn:
                        compiled["pawnUuid"] = pawn["uuid"]
                    if pawn_back := self.catalog_cards.get(pawn.get("back_id")):
                        if "uuid" in pawn_back:
                            compiled["pawnBackUuid"] = pawn_back["uuid"]
                self.filter_field_rules(compiled)
                cards.append(compiled)
            except (KeyError, ValueError) as error:
                self.report(key, "karta", str(error), blocking=True)
        return cards

    def compile_decks(self):
        decks = []
        for kind, deck, name, options in (
            ("zdarzenie", ENCOUNTERS, "Zdarzenia", dict(shuffle=True)),
            ("zaklecie", SPELLS, "Zaklęcia", dict(shuffle=True, isPrivate=True, recycleDiscarded=True)),
            ("wyposazenie", EQUIPMENT, "Wyposażenie", dict(returnDiscarded=True)),
        ):
            ids = [key for key in self.ids_by_type(kind) for _ in range(1 + len(self.cards[key].get("copies", [])))]
            back = next((self.cards[key].get("back_id") for key in ids if self.cards[key].get("back_id")), None)
            decks.append(dict(id=deck, cards=ids, name=name, category=kind,
                              backImage=self.related_image(back), **options))
        return decks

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
        return self.board_compiler.compile()

    def ids_by_type(self, kind):
        return [key for key, card in self.cards.items() if card["type"] == kind]

    def card_setup(self, card: dict) -> dict:
        actions = self.assignments["cards"].get(card["id"], [])
        for index, action in enumerate(actions, 1):
            if card["type"] != "postac":
                self.unavailable_field_rule(card["id"], action, str(index))
        if card["type"] == "zaklecie" and (effect := self.card_compiler.compile_spell(card, actions)):
            return dict(id=card["id"], name=card["name"], description=card["text"], **effect)
        setup = self.card_compiler.compile(card, actions)
        tags = {"spotkanie": "meetings", "nieznajomy": "strangers", "wrog_demon": "demons",
                "wrog": "enemies", "wrog_bestia": "beasts"}
        if kind := tags.get(card.get("subtype")):
            setup["encounterKind"] = kind
        return setup
