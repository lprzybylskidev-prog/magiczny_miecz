"""Upgrade authored actions in place, preserving review and activation metadata."""


def migrate_assignments(assignments, cards):
    changed = False
    coin = next((card["id"] for card in cards if card["type"] == "zdarzenie"
                 and card.get("review_status") == "approved"
                 and any(a["mechanic_id"] == "grant_resource" and
                         a["parameters"] == {"resource": "gold", "amount": 1, "target": "self"}
                         for a in assignments["cards"].get(card["id"], []))), "unresolved")

    def migrate(action):
        nonlocal changed
        if "actions" in action:
            action["actions"] = [child for a in action["actions"] for child in migrate(a)]
        for row in action.get("branches", []):
            row["actions"] = [child for a in row["actions"] for child in migrate(a)]
        kind, p = action["mechanic_id"], action["parameters"]
        status = action["review_status"]

        def child(kind, **params):
            return dict(mechanic_id=kind, parameters=params, trigger="in_branch", review_status=status)

        def table(rows, **params):
            return dict(child("roll_dice", **{"count": 1, "sides": 6, **params}),
                        branches=[dict(min=lo, max=hi, actions=acts) for lo, hi, acts in rows if lo <= hi])

        def group(scope, actions):
            return dict(child("run_actions", scope=scope), actions=actions)

        if kind == "duel_card" and "defeats" not in p:
            result = {"parameters": {"defeats": [symbol for symbol, wins in p.items() if wins]}}
        elif kind == "repeat_attack" and "except_spoils" not in p:
            result = {"parameters": {"except_spoils": "health"}}
        elif kind == "collect_tax":
            def loss(stat, amount, predicate):
                return dict(child("lose_stat", stat=stat, amount=amount, target="self"),
                            condition={"all": [predicate]})
            actions = [loss("health", p["health"], dict(type="stat_below", parameters=dict(stat="gold", amount=p["gold"]))),
                       loss("gold", p["gold"], dict(type="resource_min", parameters=dict(resource="gold", amount=p["gold"])))]
            result = group("players", actions)
            result["parameters"].update(scope=p["group"], **{p["group"]: p[p["group"]]})
        elif kind == "choose_reward":
            result = {"mechanic_id": "choose_action"}
        elif kind == "lose_gold":
            result = {"mechanic_id": "lose_stat", "parameters": dict(p, stat="gold")}
        elif kind == "change_alignment_from":
            assignment = child("set_alignment", alignment=p["destination"])
            assignment["condition"] = {"all": [dict(type="alignment", parameters=dict(alignment=p["source"]))]}
            result = group("once", [assignment])
        elif kind == "roll_cliff":
            limit = min(p["maximum"], 6)
            def trial(loss):
                return table([(1, limit, [loss]), (limit + 1, 6, [child("no_effect")])])
            result = group("once", [trial(child("lose_stat", stat="health", amount=1, target="self")),
                                    group("companion", [trial(child("lose_item_or_companion", resource="selected"))])])
        elif kind == "roll_ravine":
            result = table([(n, n, [child("combat", stat="power", strength=n, opponent=p["opponent"])
                                    if n >= p["minimum"] else child("no_effect")]) for n in range(1, 7)])
        elif kind == "bridge_trap":
            rows = [(0, 0, [child("no_effect")])]
            for n in range(1, 7):
                dest = p[f"destination_{n}"]
                losses = group("inventory", [table([(1, 2, [child("no_effect")]),
                                                    (3, 6, [child("lose_item_or_companion", resource="selected")])])])
                losses["condition"] = {"all": [dict(type="area_changed", parameters={})]}
                move = child("relocate", destination=dest, target="self", arrival="end_turn")
                move["actions"] = [losses]
                rows.append((n, n, [move]))
            result = table(rows, count=3, adjustment="subtract_" + p["stat"], unmatched="clamp", context="stat_check")
        else:
            return [action]
        changed = True
        return [action | result | {"trigger": action["trigger"]}]

    for scope in assignments.values():
        for key, actions in scope.items():
            # Old status cards implicitly ended the turn and prevented encounters.
            timed = any(a["mechanic_id"] == "set_status" and a["trigger"] == "on_use" and
                        a["parameters"].get("duration") == "turns" and a["parameters"]["status"] == "petrified"
                        for a in actions)
            if timed:
                for action in actions:
                    p = action["parameters"]
                    if action["mechanic_id"] == "drop_cards" and p["resource"] == "gold" and "card" not in p:
                        p["card"] = coin
                        changed = True
                    if action["mechanic_id"] == "set_status" and p["status"] == "petrified" and not any(
                            a["mechanic_id"] == "restrict_action" and a["parameters"]["action"] == "take_turn" for a in actions):
                        for restriction in ("take_turn", "player_encounter"):
                            actions.append(dict(mechanic_id="restrict_action", trigger="while_active",
                                                parameters={"action": restriction}, review_status=action["review_status"]))
                        actions.append(dict(mechanic_id="skip_turns", trigger="on_use", review_status=action["review_status"],
                                            parameters=dict(turns=1, includes_current=True, target="self")))
                        changed = True
            scope[key] = [child for a in actions for child in migrate(a)]
    return changed
