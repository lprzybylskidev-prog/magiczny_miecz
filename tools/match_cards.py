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


def inventory_trade(params):
    if params["offer"] not in {"item", "companion"} or params["offer_amount"] != 1 or params["receive"] not in {
            "gold", "health", "power", "magic"}:
        raise ValueError("Wymiana ekwipunku wymaga jednej karty oraz nagrody w punktach.")
    return dict(resource=params["offer"], stat=params["receive"],
                amount=params["receive_amount"], repeat=params["quantity"] == "player")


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
    if params.get("context", "any") != "any":
        table["context"] = params["context"]
    if adjustment != "none":
        sign, stat = adjustment.split("_", 1)
        table.update(adjustmentStat=stat, subtractStat=sign == "subtract", clampToRanges=unmatched == "clamp")
    return table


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

    def add_field_rules(self, result: dict, actions: list[dict]) -> None:
        for key, trigger in (("fieldEntryRules", "on_enter"), ("cardLossRules", "before_card_loss")):
            record = dict(result, id=result.get("id", result.get("characterCard")))
            if rules := compile_field_rules(actions, trigger, lambda action: self.encounter_effect(record, action)):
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
        pools = [a for a in actions if a["trigger"] == "on_draw" and a["mechanic_id"] == "card_pool"]
        if pools:
            if len(pools) != 1 or not matches(pools[0], "card_pool", "on_draw"):
                raise ValueError("Karta wymaga jednego bezwarunkowego zapasu na początku.")
            pool = pools[0]["parameters"]
            if pool["resource"] not in {"gold", "magic", "power", "health"}:
                raise ValueError(f"Nieobsługiwany zasób zapasu: {pool['resource']}.")
            return dict(result, remainOnField=True, stock=pool["amount"], stockStat=pool["resource"],
                        effects=self.encounter_effects(card, [a for a in actions if a is not pools[0]]))
        if subtype == "przyjaciel":
            return self.companion_setup(card, result, actions)
        if not actions:
            raise ValueError("Brak przypisań spotkania.")
        remain = subtype in {"nieznajomy", "miejsce"}
        if (remain and "discard_source" in mechanics) or "discard_source" in mechanics[:-1]:
            raise ValueError("Nieobsługiwany moment odrzucenia karty: " + self.action_list(actions))
        return dict(result, remainOnField=remain, effects=self.encounter_effects(card, actions))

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

    def inventory_rules(self, result, actions):
        self.add_field_rules(result, actions)
        for index, action in enumerate(actions, 1):
            kind, trigger, p = action["mechanic_id"], action["trigger"], action["parameters"]
            if trigger in {"on_enter", "before_card_loss"} or self.owned_bonus(result, action):
                continue
            if matches(action, "trade", "on_use", optional=action.get("optional", False), condition=OWNER):
                result.setdefault("inventoryTrades", []).append(inventory_trade(p))
                continue
            if matches(action, "bonus_stat", "while_active", condition={"all": [{"type": "in_combat", "parameters": {}}]}):
                result.setdefault("combatOptions", []).append(dict(label=result["name"], stat=p["stat"],
                    bonuses=[dict(amount=p["delta"], opponent=action.get("opponent"))]))
                continue
            if kind == "choose_action" and trigger == "before_combat":
                filters = action.get("condition", {}).get("all", [])
                stat = next((f["parameters"]["stat"] for f in filters if f["type"] == "enemy_stat"), None)
                if (stat and len(filters) == 2 and OWNER["all"][0] in filters and action.get("optional")
                        and "opponent" not in action and not p.get("repeat")):
                    for branch in action["branches"]:
                        bonuses = []
                        for child in branch["actions"]:
                            if (child["mechanic_id"] != "bonus_stat" or child["trigger"] != "in_branch" or
                                    child["parameters"]["stat"] != stat or child.get("optional") or child.get("condition")):
                                raise ValueError(f"Nieobsługiwana czynność w wariancie walki {branch['label']}.")
                            bonuses.append(dict(amount=child["parameters"]["delta"], opponent=child.get("opponent")))
                        result.setdefault("combatOptions", []).append(dict(label=branch["label"], stat=stat, bonuses=bonuses))
                    continue
            if trigger == "after_combat" and "opponent" not in action:
                predicates = action.get("condition", {}).get("all", [])
                loss = {"type": "combat_result", "parameters": {"result": "loss"}}
                if loss in predicates:
                    stats = {c["parameters"]["stat"] for c in predicates if c["type"] == "enemy_stat"}
                    if len(stats) > 1:
                        continue
                    remaining = [c for c in predicates if c not in [loss, *OWNER["all"]] and c["type"] != "enemy_stat"]
                    reaction = {k: v for k, v in action.items() if k not in {"optional", "condition"}}
                    if remaining:
                        reaction["condition"] = {"all": remaining}
                    effect = self.encounter_effect(result, reaction)
                    if effect:
                        validate_player_effect(effect, combat_loss=True)
                        result.setdefault("combatLossRules", []).append(dict(stat=next(iter(stats), None),
                            optional=action.get("optional", False), effects=[effect]))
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
                    effects=self.encounter_effects(card, encounters))

    def encounter_effects(self, card: dict, actions: list[dict], trigger="on_encounter") -> list[dict]:
        effects = []
        for index, action in enumerate(actions, 1):
            try:
                if action["trigger"] != trigger or "opponent" in action:
                    raise ValueError(f"Nieobsługiwany moment {action['trigger']} lub dodatkowy kontekst.")
                effect = self.encounter_effect(card, action)
                if trigger in {"on_enter", "on_use", "on_encounter"}:
                    for child in walk_actions([action]):
                        if child["mechanic_id"] == "prevent_effect" and child["parameters"]["effect"] == "combat_health_loss":
                            raise ValueError("Zapobieganie stracie bojowej wymaga reakcji po walce.")
                        if child["mechanic_id"] == "ignore_encounter" and child["parameters"]["subject"] == "field_rule":
                            raise ValueError("Pominięcie pola wymaga reakcji postaci lub wyposażenia.")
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
        if mechanic == "run_actions":
            effect = self.group(action, lambda children: self.encounter_effects(card, children, "in_branch"))
        elif mechanic == "extra_move":
            effect = dict(type="extraMove", count=p["amount"])
        elif mechanic == "restore_initial_health" and not p:
            effect = dict(type="heal", amount=2**31 - 1)
        elif mechanic == "trade":
            effect = self.trade(p, ValueError("Nieobsługiwana wymiana."))
        elif mechanic == "shop":
            stock = self.cards.get(p["item"])
            if not stock or stock["type"] != "wyposazenie":
                raise ValueError(f"Niedostępny towar: {p['item']}.")
            effect = dict(type="shop", deck="equipment", card=stock["id"], price=p["price"])
        elif mechanic == "relocate" and p["target"] == "self" and p["arrival"] in {"encounter", "end_turn"}:
            effect = dict(self.relocation(card, p), optional=action.get("optional", False))
            if "branches" in action:
                effect["onArrival"] = [effect for row in action["branches"]
                                       for effect in self.encounter_effects(card, row["actions"], "in_branch")]
        elif mechanic == "roll_dice":
            effect = compile_roll_table(action, lambda children: self.encounter_effects(card, children, "in_branch"))
        elif mechanic == "combat" and p["strength"] > 0 and p["opponent"] != "unresolved":
            opponent = p["opponent"]
            if opponent == "source_card":
                opponent = card["id"]
            elif opponent in self.source_card_ids and opponent not in self.cards:
                self.report(card["id"], "combat", f"Przeciwnik {opponent} poza talią. Starcie użyje wartości z przypisania.")
            effect = combat(p["stat"], p["strength"], opponent)
        elif mechanic == "gain_stat" and p["stat"] in {"power", "magic", "health", "gold"}:
            effect = change_stat(p["stat"], p["amount"])
        elif mechanic in {"grant_resource", "lose_stat"} and p.get("resource", p.get("stat")) in {"gold", "health", "power", "magic"}:
            effect = change_stat(p.get("resource", p.get("stat")),
                                 p["amount"] if mechanic == "grant_resource" else -p["amount"])
        elif (mechanic == "draw_cards" and p["deck"] == "spell" or
              mechanic == "grant_resource" and p["resource"] == "spell"):
            effect = dict(type="offerSpell", deck=SPELLS, alignment="any", count=p["amount"])
        elif mechanic == "heal":
            effect = dict(type="heal", amount=p["amount"])
        elif mechanic == "skip_turns":
            effect = dict(type="skipTurns", turns=p["turns"], includesCurrent=p["includes_current"], target=p["target"])
        elif mechanic == "consume_card_pool":
            effect = dict(type="takeStock", amount=p["amount"], limitToInitial=p.get("limit_to_initial", True))
        elif mechanic == "recruit_companion":
            effect = dict(type="recruitSource", healthCost=p["health_cost"])
        elif mechanic == "lose_item_or_companion":
            effect = dict(type="inventoryLoss", resource=p.get("resource", "item_or_companion"))
        elif mechanic == "discard_cards" and p == {"resource": "item", "amount": 1, "all_cards": False}:
            effect = dict(type="inventoryLoss", resource="item")
        elif mechanic == "set_alignment" and p["alignment"] in {"good", "neutral", "evil"}:
            effect = dict(type="setAlignment", alignment=p["alignment"])
        elif mechanic == "choose_action" and action.get("branches"):
            if p.get("repeat") and not action.get("optional"):
                raise ValueError("Powtarzany wybór musi pozwalać na zakończenie.")
            options = [dict(label=row["label"], effects=self.encounter_effects(card, row["actions"], "in_branch"))
                       for row in action["branches"] if self.branch_is_available(card, row["actions"])]
            if not options:
                if action.get("optional"):
                    return {}
                raise ValueError("Brak dostępnych wariantów obowiązkowego wyboru.")
            effect = dict(type="choose", prompt=card["name"], optional=action.get("optional", False),
                          repeat=p.get("repeat", False), options=options)
        elif mechanic == "set_status" and card["id"] in self.compiling_status and p["duration"] == "turns":
            effect = dict(type="timedStatus", marker=card["id"], turns=p["turns"],
                          restrictions=self.compiling_status[card["id"]])
        elif mechanic in {"drop_cards", "discard_cards"} and p["all_cards"] and p["resource"] in {"companion", "item"}:
            effect = dict(type="moveInventory", resource=p["resource"], drop=mechanic == "drop_cards")
        elif mechanic == "drop_cards" and p["resource"] == "gold" and p["all_cards"]:
            if p.get("card") not in self.cards:
                raise ValueError(f"Niedostępna karta reprezentująca złoto: {p.get('card')}.")
            effect = dict(type="dropStat", stat="gold", card=p["card"])
        elif mechanic == "prevent_effect" and p == {"effect": "combat_health_loss", "target": "self"}:
            effect = dict(type="cancelCombatLoss")
        elif mechanic == "cancel_card_loss":
            effect = dict(type="cancelInventoryLoss")
        elif mechanic == "ignore_encounter" and p["subject"] == "field_rule":
            effect = dict(type="ignoreField")
        elif mechanic == "apply_status_card":
            marker = p["card"]
            effect = self.status_effect(marker)
        else:
            raise ValueError(f"Nieobsługiwana akcja rekordu {card['name']}: {mechanic}.")
        if action.get("optional") and mechanic not in {"choose_action", "relocate"}:
            effect = optional_action(f"{card['name']} · użyć efektu?", "Użyj", effect)
        return condition_effect(action.get("condition"), effect)

    def status_effect(self, marker: str) -> dict:
        if marker in self.compiling_status:
            raise ValueError(f"Cykl odwołań do karty stanu: {marker}.")
        self.compiling_status[marker] = []
        try:
            return self.compile_status(marker)
        finally:
            del self.compiling_status[marker]

    def compile_status(self, marker: str) -> dict:
        actions = self.assignments["cards"].get(marker, [])
        if marker not in self.cards or not actions:
            raise ValueError(f"Niedostępna karta stanu: {marker}.")
        restrictions = []
        for action in actions:
            if action["trigger"] != "while_active":
                continue
            p = action["parameters"]
            if matches(action, "restrict_action", "while_active") and p["action"] in {
                    "own_companions", "use_spells", "take_turn", "player_encounter"}:
                restrictions.append(p["action"])
            elif matches(action, "prevent_effect", "while_active") and p["target"] == "self" and p["effect"] in {
                    "owner_health_loss", "targeted_spell"}:
                restrictions.append(p["effect"])
            else:
                raise ValueError(f"{marker}: nieobsługiwane ograniczenie {action['mechanic_id']}.")
        self.compiling_status[marker] = restrictions
        active = [action for action in actions if action["trigger"] != "while_active"]
        if restrictions and not any(a["mechanic_id"] == "set_status" for a in walk_actions(active)):
            raise ValueError(f"{marker}: ograniczenia wymagają czasu obowiązywania stanu.")
        return dict(type="group", scope="once", effects=self.encounter_effects(self.cards[marker], active, "on_use"))

    @staticmethod
    def group(action, compile_branch):
        effects = [effect for row in action["branches"] for effect in compile_branch(row["actions"])]
        if action["parameters"]["scope"] in {"players", "alignment", "ring"}:
            for effect in effects:
                validate_player_effect(effect)
        return dict(type="group", **action["parameters"], effects=effects)

    def relocation(self, record, params):
        destination = params["destination"]
        if destination != "same_ring" and destination not in self.fields:
            self.report(record["id"], "relocate", f"Niedostępny cel przeniesienia: {destination}.")
        return dict(type="relocate", destination=destination, exploreOnArrival=params["arrival"] == "encounter")


def validate_player_effect(effect, *, combat_loss=False):
    kind = effect["type"]
    if kind in {"changeStat", "setAlignment"} or kind == "cancelCombatLoss" and combat_loss:
        return
    if kind == "conditional":
        children = effect["onMatch"] + effect.get("otherwise", [])
    elif kind == "group" and effect["scope"] == "once":
        children = effect["effects"]
    elif kind in {"rollTable", "choose"}:
        children = [child for row in effect.get("ranges", effect.get("options", [])) for child in row["effects"]]
    else:
        raise ValueError(f"Operacja {kind} nie obsługuje wskazanej postaci.")
    for child in children:
        validate_player_effect(child, combat_loss=combat_loss)


def walk_actions(actions):
    for action in actions:
        yield action
        for branch in action.get("branches", []):
            yield from walk_actions(branch["actions"])


def condition_effect(condition, effect):
    if not condition:
        return effect
    predicates = next(iter(condition.values()))
    def guarded(predicate, yes, no):
        kind, params = predicate["type"], predicate["parameters"]
        test = dict(type="conditional", requirements=[], onMatch=yes, otherwise=no)
        if kind == "area_changed":
            test["areaChanged"] = True
        elif kind == "alignment":
            test["alignments"] = [params["alignment"]]
        elif kind in {"resource_min", "stat_below"} and params.get("stat", params.get("resource")) in {
                "health", "power", "gold", "magic"}:
            test["requirements"] = [dict(stat=params.get("stat", params.get("resource")), minimum=params["amount"])]
            if kind == "stat_below":
                test.update(onMatch=no, otherwise=yes)
        else:
            raise ValueError(f"Nieobsługiwany warunek w tym momencie: {kind}.")
        return test

    if not predicates:
        raise ValueError("Pusty warunek.")
    result = [effect] if "all" in condition else []
    for predicate in reversed(predicates):
        result = [guarded(predicate, result, []) if "all" in condition else guarded(predicate, [effect], result)]
    return result[0]
