from .assignment_tree import action_lists, walk_actions
from .roll_tables import roll_table_errors, roll_table_gaps


ENCOUNTERS = "encounters"
SPELLS = "spells"
EQUIPMENT = "equipment"
STATS = {"power", "magic", "gold", "health"}


def matches(action, mechanic, trigger, *, optional=False, condition=None):
    return (action["mechanic_id"] == mechanic and action["trigger"] == trigger
            and action.get("optional", False) == optional and action.get("condition") == condition
            and "opponent" not in action)


def change_stat(stat: str, amount: int) -> dict:
    return dict(type="changeStat", stat=stat, amount=amount)


def inventory_trade(params):
    if params["offer"] not in {"item", "companion"} or params["offer_amount"] != 1 or params["receive"] not in {
            "gold", "health", "power", "magic"}:
        raise ValueError("Wymiana ekwipunku wymaga jednej karty oraz nagrody w punktach.")
    return dict(resource=params["offer"], stat=params["receive"],
                amount=params["receive_amount"], repeat=params["quantity"] == "player")


def combat(stat: str, strength: int, opponent: str, groups=()) -> dict:
    effect = dict(type="challenge", stat=stat, target=strength, isCombat=True, opponent=opponent,
                  rollAgainst=True, onFailure=[change_stat("health", -1)])
    if groups:
        effect["opponentGroups"] = groups
    return effect


def compile_roll_table(action, compile_branch) -> dict:
    params = action["parameters"]
    count, sides = params["count"], params["sides"]
    adjustment = params.get("adjustment", "none")
    unmatched = params.get("unmatched", "unresolved")
    branches = action.get("branches", [])
    errors = roll_table_errors(params, branches) or roll_table_gaps(params, branches)
    if errors:
        raise ValueError(" ".join(errors))
    table = dict(type="rollTable", count=count, sides=sides, ranges=[
        dict(minimum=row["min"], maximum=row["max"], effects=compile_branch(row["actions"]))
        for row in branches
    ])
    if params.get("context", "any") != "any":
        table["context"] = params["context"]
    if unmatched == "clamp":
        table["clampToRanges"] = True
    if unmatched == "no_effect":
        table["allowUnmatched"] = True
    if adjustment != "none":
        sign, stat = adjustment.split("_", 1)
        table.update(adjustmentStat=stat, subtractStat=sign == "subtract")
    return table


class EffectCompiler:
    def __init__(self, cards, fields, assignments, source_card_ids, report, board_ids):
        self.cards = cards
        self.fields = fields
        self.card_actions = assignments
        self.source_card_ids = source_card_ids
        self.report = report
        self.board_ids = board_ids
        self._compiling_status = {}

    def compile_actions(self, card: dict, actions: list[dict], trigger="on_encounter") -> list[dict]:
        effects = []
        for index, action in enumerate(actions, 1):
            try:
                if action["trigger"] != trigger or "opponent" in action:
                    raise ValueError(f"Nieobsługiwany moment {action['trigger']} lub dodatkowy kontekst.")
                effect = self.compile_action(card, action)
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

    def compile_action(self, card: dict, action: dict) -> dict:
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
            effect = self.group(action, lambda children: self.compile_actions(card, children, "in_branch"))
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
            if "actions" in action:
                effect["onArrival"] = self.compile_actions(card, action["actions"], "in_branch")
        elif mechanic == "roll_dice":
            effect = compile_roll_table(action, lambda children: self.compile_actions(card, children, "in_branch"))
        elif mechanic == "combat" and p["strength"] > 0 and p["opponent"] != "unresolved":
            opponent = p["opponent"]
            if opponent == "source_card":
                opponent = card["id"]
            elif opponent in self.source_card_ids and opponent not in self.cards:
                self.report(card["id"], "combat", f"Przeciwnik {opponent} poza talią. Starcie użyje wartości z przypisania.")
            effect = combat(p["stat"], p["strength"], opponent, p.get("opponent_groups", ()))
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
            options = [dict(id=row["id"], effects=self.compile_actions(card, row["actions"], "in_branch"))
                       for row in action["branches"] if self.branch_is_available(card, row["actions"])]
            if not options:
                if action.get("optional"):
                    return {}
                raise ValueError("Brak dostępnych wariantów obowiązkowego wyboru.")
            effect = dict(type="choose", kind="action", source=card["id"], optional=action.get("optional", False),
                          repeat=p.get("repeat", False), options=options)
        elif mechanic == "set_status" and card["id"] in self._compiling_status and p["duration"] == "turns":
            effect = dict(type="timedStatus", marker=card["id"], turns=p["turns"],
                          restrictions=self._compiling_status[card["id"]])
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
            effect = dict(type="choose", kind="optionalAction", source=card["id"], optional=True,
                          options=[dict(id="apply", effects=[effect])])
        def report_missing_board(board):
            self.report(card["id"], mechanic, f"Niedostępna plansza {board}. Warunek nie zostanie spełniony.")

        return condition_effect(action.get("condition"), effect, self.board_ids, report_missing_board)

    def status_effect(self, marker: str) -> dict:
        if marker in self._compiling_status:
            raise ValueError(f"Cykl odwołań do karty stanu: {marker}.")
        self._compiling_status[marker] = []
        try:
            return self.compile_status(marker)
        finally:
            del self._compiling_status[marker]

    def compile_status(self, marker: str) -> dict:
        actions = self.card_actions.get(marker, [])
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
        self._compiling_status[marker] = restrictions
        active = [action for action in actions if action["trigger"] != "while_active"]
        if restrictions and not any(a["mechanic_id"] == "set_status" for a in walk_actions(active)):
            raise ValueError(f"{marker}: ograniczenia wymagają czasu obowiązywania stanu.")
        return dict(type="group", scope="once", effects=self.compile_actions(self.cards[marker], active, "on_use"))

    @staticmethod
    def group(action, compile_branch):
        effects = compile_branch(action["actions"])
        if action["parameters"]["scope"] in {"players", "alignment", "ring"}:
            for effect in effects:
                validate_player_effect(effect)
        return dict(type="group", **action["parameters"], effects=effects)

    def relocation(self, record, params):
        destination = params["destination"]
        if destination != "same_ring" and destination not in self.fields:
            self.report(record["id"], "relocate", f"Niedostępny cel przeniesienia: {destination}.")
        return dict(type="relocate", destination=destination, exploreOnArrival=params["arrival"] == "encounter")


    def branch_is_available(self, record, actions):
        for action in actions:
            if action["mechanic_id"] == "crossing" and action["parameters"]["destination"] not in self.fields:
                self.report(record["id"], "crossing", f"Niedostępna przeprawa do {action['parameters']['destination']}.")
                return False
            if any(
                    not self.branch_is_available(record, children) for children in action_lists(action)):
                return False
        return True

    @staticmethod
    def trade(params: dict, error: ValueError) -> dict:
        offer, receive = params["offer"], params["receive"]
        repeat = params["quantity"] == "player"
        if offer in {"item", "companion"}:
            return dict(type="inventoryTrade", **inventory_trade(params))
        if offer in STATS and receive in STATS:
            return dict(type="trade", give=offer, giveAmount=params["offer_amount"], receive=receive,
                        receiveAmount=params["receive_amount"], repeat=repeat, limitReceiveToInitial=receive == "health")
        raise error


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


def condition_effect(condition, effect, board_ids, report_missing_board):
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
        elif kind == "field_empty":
            test["fieldEmpty"] = True
        elif kind == "board_available":
            board = params["board"]
            if board == "unresolved":
                raise ValueError("Wskaż planszę wymaganą przez warunek.")
            if board not in board_ids:
                report_missing_board(board)
            test["availableBoard"] = board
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
