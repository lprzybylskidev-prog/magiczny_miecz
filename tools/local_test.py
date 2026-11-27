from .card_fields import ENEMIES
from .files import write_json
from .mechanic_catalog import read_json
from .ocr_service import PROJECT


TEST_CARD_IDS = PROJECT / "tools/data/local_test_cards.json"
TEST_SCENARIO = "scenarios/stage5_base.json"
BOARD_ID = "podstawka"
RING = "dolny_krag"
FINISH = "podstawka.studnia_wiecznosci"
ENCOUNTERS = "encounters"
SPELLS = "spells"
BRIDGE = ("wejscie_zachod", "pulapka", "gra_ze_smiercia", "demon_zaglady", "zamek_bestii",
          "monstrum", "cerber", "magiczna_pulapka", "wejscie_wschod")


def field(name: str) -> str:
    return f"{BOARD_ID}.{name}"


def export_test_scenario(versions, version: int, bank, output=None) -> dict:
    return export_scenario(versions, version, bank, LocalTestScenario, TEST_SCENARIO, output)


def export_scenario(versions, version, bank, scenario_type, default_output, output=None) -> dict:
    target = (output or versions.game_assets / default_output).resolve()
    if target == versions.database:
        raise ValueError("Scenariusz musi mieć własny plik wyjściowy.")
    snapshot = versions.snapshot(version)
    versions.validate_rules(snapshot, bank)
    source = scenario_type(snapshot)
    scenario = source.build()
    images = versions.publish_artwork("cards", source.cards.values())
    scenario["boardImage"] = versions.publish_artwork("boards", [source.board])[source.board["id"]]
    for card in scenario["cards"]:
        card["image"] = images[card["id"]]
    write_json(target, scenario)
    return {"id": version, "cards": len(scenario["cards"]), "path": str(target)}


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
    if not 1 <= count <= 100 or not 2 <= sides <= 1000 or not action.get("branches"):
        raise ValueError("Partia testowa wymaga tabeli rzutu oraz od 1 do 100 kości o 2–1000 ścianach.")
    if any(not count <= row["min"] <= row["max"] <= count * sides for row in action["branches"]):
        raise ValueError("Przedziały tabeli muszą odpowiadać możliwym wynikom rzutu.")
    table = dict(type="rollTable", count=count, sides=sides, ranges=[
        dict(minimum=row["min"], maximum=row["max"], effects=compile_branch(row["actions"]))
        for row in action["branches"]
    ])
    if params.get("context") == "prayer":
        table["context"] = "prayer"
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
        if (not fields and not before_loss) or any(predicate["type"] not in recognized for predicate in predicates):
            raise ValueError(f"Nieobsługiwane warunki mechaniki {action['mechanic_id']} przy {trigger}.")
        if "all" in filters and len(set(fields)) > 1:
            continue
        minimum_items = max((p["parameters"]["amount"] for p in predicates if p["type"] == "inventory_min"), default=0)
        resources = {p["parameters"]["resource"] for p in predicates if p["type"] == "card_loss_resource"}
        if len(resources) > 1:
            continue
        effect = compile_field_override(action, before_loss=before_loss)
        if effect:
            rules.append(dict(fields=fields, effects=[effect], minimumInventory=minimum_items,
                              lossResource=next(iter(resources), None)))
    return rules


class LocalTestScenario:
    def __init__(self, snapshot: dict):
        indexed = {card["id"]: card for card in snapshot["cards"]}
        identifiers = read_json(TEST_CARD_IDS)
        if len(set(identifiers)) != len(identifiers):
            raise ValueError("Lista kart testowych zawiera duplikaty.")
        self.cards = {key: indexed[key] for key in identifiers if key in indexed}
        if missing := set(identifiers) - self.cards.keys():
            raise ValueError("Brak kart testowych: " + ", ".join(sorted(missing)))
        self.assignments = snapshot["assignments"]
        self.board = next((board for board in snapshot["boards"] if board["id"] == BOARD_ID), None)
        if self.board is None:
            raise ValueError("Brak planszy podstawki w wybranej wersji.")

    def player(self, card: dict, equipment: str | None = None, *, show_spells: bool = False) -> dict:
        if not all(key in card for key in ("mgr_field_id", "miecz", "magia")):
            raise ValueError(f"Niepełne dane postaci {card['name']}.")
        player = dict(name=card["name"], startSpace=card["mgr_field_id"],
                      initialStats={"power": card["miecz"], "magic": card["magia"]},
                      alignment={
                          "dobra": "good", "zla": "evil", "chaotyczna": "neutral",
                      }[card["natura"]])
        if equipment is not None:
            player["initialCards"] = [equipment]
        for action in self.assignments["cards"].get(card["id"], []):
            mechanic = action["mechanic_id"]
            if mechanic == "steal_spell" and action["trigger"] == "on_encounter":
                player["spellTheftCount"] = action["parameters"]["amount"]
            if mechanic == "repeat_attack" and action["trigger"] == "after_combat":
                player["canRepeatAttack"] = True
            if mechanic == "choose_roll" and action["trigger"] == "before_roll":
                predicates = action.get("condition", {}).get("all", [])
                stat = next((p["parameters"]["stat"] for p in predicates if p["type"] == "enemy_stat"), None)
                values = action["parameters"]
                player["combatRollRule"] = dict(stat=stat, count=values["count"], choice=values["choice"],
                                                optional=action.get("optional", False))
        self.add_field_rules(player, self.assignments["cards"].get(card["id"], []))
        if show_spells:
            player["setupEffects"] = [dict(type="drawHand", deck=SPELLS, count=1)]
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
            if mechanics and set(mechanics) == {"move_card"}:
                timings = [a["trigger"] for a in actions if a["parameters"] == {
                    "card": "face_up_event", "destination": "same_ring_unoccupied",
                }]
                return dict(result, handTiming="moveEvent", spellTriggers=timings)
            if mechanics == ["counter_spell"] and actions[0]["trigger"] == "on_spell":
                return dict(result, handTiming="counterSpell")
            raise ValueError(f"Nieobsługiwane przypisanie zaklęcia: {card['name']}.")
        if kind == "wyposazenie":
            self.add_field_rules(result, actions)
            bonuses = [a for a in actions if a["mechanic_id"] == "bonus_stat"
                       and a["trigger"] == "while_active" and a["parameters"]["stat"] == "power"
                       and a.get("condition") == {"all": [{"type": "in_combat", "parameters": {}}]}]
            if bonuses:
                result["weaponBonuses"] = [
                    dict(amount=a["parameters"]["delta"], opponent=a.get("opponent")) for a in bonuses
                ]
            protects = next((action for action in actions if action["trigger"] == "after_combat"
                             and action["mechanic_id"] == "roll_dice"), None)
            if protects:
                outcomes = [value for row in protects["branches"] if any(
                    child["mechanic_id"] == "prevent_effect"
                    and child["parameters"]["effect"] == "combat_health_loss" for child in row["actions"]
                ) for value in range(row["min"], row["max"] + 1)]
                result["combatProtectionRolls"] = outcomes
            return dict(result, collect=True, canSell=True)
        if kind != "zdarzenie":
            if mechanics == ["show_alignment"]:
                result["goodAlignmentSide"] = actions[0]["parameters"]["good"]
            return result

        result["resolutionOrder"] = card["resolution_order"]
        if subtype in ENEMIES and mechanics == ["combat"]:
            p = actions[0]["parameters"]
            return dict(result, remainUnlessWon=True, effects=[combat(p["stat"], p["strength"], key)])
        if mechanics == ["card_pool", "consume_card_pool"]:
            pool, take = actions
            return dict(result, remainOnField=True, healthStock=pool["parameters"]["amount"],
                        effects=self.encounter_effects(card, [take]))
        if "recruit_companion" in mechanics:
            bonus = next((a["parameters"]["delta"] for a in actions if a["mechanic_id"] == "bonus_stat"
                          and a["trigger"] == "while_active" and a["parameters"]["stat"] == "magic"), 0)
            spell_choice = next((a["parameters"]["count"] for a in actions if a["mechanic_id"] == "draw_select"
                                 and a["trigger"] == "before_spell_draw" and a["parameters"]["keep"] == "keep_one"), 0)
            return dict(result, remainOnField=True, isCompanion=True, spellChoiceCount=spell_choice, ownedMagic=bonus,
                        effects=self.encounter_effects(card, [a for a in actions if a["mechanic_id"] == "recruit_companion"]))
        if subtype == "przedmiot_magiczny":
            bonuses = [a for choice in actions if choice["mechanic_id"] == "choose_action"
                       and choice["trigger"] == "before_combat"
                       for branch in choice["branches"] for a in branch["actions"]
                       if a["mechanic_id"] == "bonus_stat" and a["parameters"]["stat"] == "power"]
            result["weaponBonuses"] = [
                dict(amount=a["parameters"]["delta"], opponent=a.get("opponent")) for a in bonuses
            ]
            result["fieldBonuses"] = [
                dict(field=predicate["parameters"]["field"], amount=a["parameters"]["delta"],
                     stat=a["parameters"].get("stat"))
                for a in actions if (a["mechanic_id"], a["trigger"]) in {
                    ("bonus_stat", "before_roll"), ("change_roll", "after_roll"),
                } for predicate in a.get("condition", {}).get("all", []) if predicate["type"] == "at_field"
            ]
            return dict(result, collect=True, canSell=True)
        if mechanics == ["trade"]:
            trade = actions[0]["parameters"]
            if trade["offer"] == "item" and trade["offer_amount"] == 1 and trade["receive"] == "gold":
                return dict(result, collect=True, isCompanion=True, goldPerItem=trade["receive_amount"])
        return dict(result, remainOnField=subtype in {"nieznajomy", "miejsce"},
                    effects=self.encounter_effects(card, actions))

    def encounter_effects(self, card: dict, actions: list[dict]) -> list[dict]:
        return [effect for action in actions if (effect := self.encounter_effect(card, action))]

    def encounter_effect(self, card: dict, action: dict) -> dict:
        mechanic = action["mechanic_id"]
        p = action["parameters"]
        if mechanic in {"discard_source", "no_effect"}:
            return {}
        if mechanic == "roll_dice" and p.get("adjustment", "none") == "none":
            effect = compile_roll_table(action, lambda children: self.encounter_effects(card, children))
        elif mechanic == "combat":
            effect = combat(p["stat"], p["strength"], p["opponent"])
        elif mechanic in {"grant_resource", "lose_stat"} and p.get("resource", p.get("stat")) in {"gold", "health"}:
            effect = change_stat(p.get("resource", p.get("stat")),
                                 p["amount"] if mechanic == "grant_resource" else -p["amount"])
        elif (mechanic == "draw_cards" and p["deck"] == "spell" or
              mechanic == "grant_resource" and p["resource"] == "spell"):
            predicates = action.get("condition", {}).get("all", [])
            alignment = next((a["parameters"]["alignment"] for a in predicates if a["type"] == "alignment"), "any")
            effect = dict(type="offerSpell", deck=SPELLS, alignment=alignment, count=p["amount"])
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
        elif mechanic == "roll_cliff":
            effect = dict(type="cliff", maximum=p["maximum"])
        elif mechanic == "roll_ravine":
            effect = dict(type="ravine", minimum=p["minimum"], opponent=p["opponent"])
        elif mechanic == "bridge_trap":
            effect = dict(type="bridgeTrap", stat=p["stat"],
                          destinations=[p[f"destination_{value}"] for value in range(1, 7)])
        elif mechanic == "change_alignment_from":
            effect = dict(type="fortuneNature", source=p["source"], destination=p["destination"])
        elif mechanic == "apply_status_card":
            marker = p["card"]
            effect = self.status_effect(marker)
        else:
            raise ValueError(f"Nieobsługiwana akcja rekordu {card['name']}: {mechanic}.")
        return optional_action(f"{card['name']} · użyć efektu?", "Użyj", effect) if action.get("optional") else effect

    def status_effect(self, marker: str) -> dict:
        actions = self.assignments["cards"].get(marker, [])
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

    def field_effects(self, field_record: dict, actions: list[dict]) -> list[dict]:
        supported = {"lose_item_or_companion", "roll_cliff", "roll_ravine", "bridge_trap"}
        chosen = [action for action in actions if action["mechanic_id"] in supported]
        if not chosen:
            chosen = [action for action in actions if action["mechanic_id"] == "roll_dice"
                      and action.get("branches") and action["parameters"] == {"count": 1, "sides": 6, "adjustment": "none"}
                      and (all(child["mechanic_id"] == "lose_stat" and child["parameters"]["stat"] == "health"
                               for row in action["branches"] for child in row["actions"])
                           or any(child["mechanic_id"] == "apply_status_card" for row in action.get("branches", [])
                                  for child in row["actions"]))]
        if not chosen:
            chosen = [dict(child, optional=True) for choice in actions if choice["mechanic_id"] == "choose_action"
                      for option in choice.get("branches", []) for child in option["actions"]
                      if child["mechanic_id"] == "roll_dice" and any(
                          effect["mechanic_id"] == "apply_status_card"
                          for row in child.get("branches", []) for effect in row["actions"]
                      )]
        return self.encounter_effects(field_record, chosen)

    def spaces(self) -> list[dict]:
        fields = {field["id"]: field for field in self.board["fields"]}
        width, height = self.board["size"]
        spaces = {}
        for key, field in fields.items():
            actions = self.assignments["fields"].get(key, [])
            x, y = field["pawn"]
            space = dict(id=key, name=field["name"], links=[], description=field["text"] or "",
                         isFinish=key == FINISH, area=field["area"], pawn=dict(x=x / width, y=y / height))
            effects = self.field_effects(field, actions)
            if effects:
                space["effects"] = effects
            elif any(action["mechanic_id"] != "fill_card_slots" for action in actions):
                space["description"] += "\nW tym teście instrukcja pola służy do podglądu."
            if field["area"] == "kamienny_most":
                space.update(fixedMovement=1, progressReward=1)
            draw = next((action for action in actions if action["mechanic_id"] == "fill_card_slots"), None)
            if draw:
                space["draw"] = dict(deck=ENCOUNTERS, slots=draw["parameters"]["total"])
                space["progressReward"] = 1
            spaces[key] = space
        for link in self.board["links"]:
            start, end = link["start"], link["end"]
            if start not in spaces or end not in spaces or link["kind"] != "path":
                continue
            direction = "forward"
            if fields[start]["area"] == "kamienny_most":
                if BRIDGE.index(start.split(".", 1)[1]) > BRIDGE.index(end.split(".", 1)[1]):
                    direction = "backward"
            elif start == "podstawka.magiczne_wrota" and end == "podstawka.straznik_magicznych_wrot":
                direction = "backward"
            spaces[start]["links"].append(dict(destination=end, direction=direction))
            if link["two_way"]:
                spaces[end]["links"].append(dict(destination=start, direction="backward"))
        if FINISH not in spaces or any({link["direction"] for link in s["links"]} != {"forward", "backward"}
                                       or len(s["links"]) != 2 for s in spaces.values() if s["area"] == RING):
            raise ValueError("Scenariusz wymaga zamkniętego Dolnego Kręgu z dwiema trasami ruchu.")
        return list(spaces.values())

    def build(self) -> dict:
        characters = [card for card in self.cards.values() if card["type"] == "postac"]
        equipment = self.ids_by_type("wyposazenie")
        if len(characters) != 2 or len(equipment) != 2:
            raise ValueError("Scenariusz wymaga dwóch postaci i dwóch kart wyposażenia.")
        cards = [self.card_setup(card) for card in self.cards.values()]
        bridge_item = next((card["id"] for card in cards if card.get("fieldBonuses")), None)
        return dict(
            self.match_data(cards, [self.player(card, equipment[index], show_spells=index == 0)
                                    for index, card in enumerate(characters)], self.spaces()),
            description="Cel testowy: zbadaj dwa pola z dobieraniem i zakończ turę przy Studni Wieczności. "
                        "Wyposażenie startowe i Władca Zdarzeń na ręce Awanturnika służą do testów kart.",
            testPresets=[
                dict(name="Górny Krąg · Bagna i Urwisko", starts=list(map(field, ("dolina_czaszek", "ruchome_skaly_polnoc"))),
                     finish=field("rownina_traw"), swapEquipment=True),
                dict(name="Kamienny Most · Czarodziejska Kość", starts=list(map(field, ("wejscie_zachod", "wejscie_wschod"))),
                     finish=field("zamek_bestii"), extraItem=bridge_item),
            ],
        )

    def match_data(self, cards: list[dict], players: list[dict], spaces: list[dict]) -> dict:
        marker = next((card["id"] for card in cards if "goodAlignmentSide" in card), None)
        return dict(
            players=players,
            spaces=spaces,
            firstPlayer=0,
            progressGoal=2,
            playerContest=dict(stat="power", chooseSpoils=True),
            handLimit=dict(stat="magic", bands=[
                dict(minimum=2, capacity=1), dict(minimum=3, capacity=2), dict(minimum=6, capacity=3),
            ]),
            stats=[
                dict(id="power", name="Miecz", initial=0),
                dict(id="magic", name="Magia", initial=0),
                dict(id="health", name="Życie", initial=4, maximum=4),
                dict(id="gold", name="Złoto", initial=1),
            ],
            cards=cards,
            alignmentMarker=marker,
            decks=[
                dict(id=ENCOUNTERS, cards=self.ids_by_type("zdarzenie"), shuffle=True),
                dict(id=SPELLS, cards=list(reversed(self.ids_by_type("zaklecie"))), isPrivate=True),
            ],
        )
