"""Validate source roll tables before compiling effects and trials."""

from .assignment_tree import action_lists

def roll_table_errors(params, rows):
    count, sides = params["count"], params["sides"]
    adjusted = params.get("adjustment", "none") != "none"
    if type(count) is not int or type(sides) is not int or not 1 <= count <= 100 or not 2 <= sides <= 1000:
        return ["Tabela wymaga od 1 do 100 kości o 2–1000 ścianach."]

    errors = []
    intervals = []
    for index, row in enumerate(rows, 1):
        low, high = row["min"], row["max"]
        if type(low) is not int or type(high) is not int or not -(2**31) <= low <= high < 2**31:
            errors.append(f"Zakres {index}: podaj całkowite granice we właściwej kolejności.")
            continue
        if not adjusted and not count <= low <= high <= count * sides:
            errors.append(f"Zakres {index}: możliwy wynik mieści się między {count} a {count * sides}.")
        intervals.append((low, high, index))

    ordered = sorted(intervals)
    for (_, high, previous), (low, _, index) in zip(ordered, ordered[1:]):
        if low <= high:
            errors.append(f"Zakresy {previous} i {index} nakładają się.")
    return errors


def roll_table_gaps(params, rows):
    ordered = sorted((row["min"], row["max"]) for row in rows)
    if not ordered:
        return ["Brak rozstrzygnięcia rzutu."]
    adjusted = params.get("adjustment", "none") != "none"
    unmatched = params.get("unmatched", "unresolved")
    if params.get("context") == "stat_check" and not adjusted:
        return ["Próba parametru wymaga korekty o wskazany parametr."]
    if unmatched == "no_effect":
        return []
    if adjusted and unmatched != "clamp":
        return ["Wybierz skutek wyniku spoza tabeli po korekcie."]
    if any(previous + 1 != low for (_, previous), (low, _) in zip(ordered, ordered[1:])):
        return ["Wypełnij luki między przedziałami albo wybierz brak efektu."]
    if unmatched != "clamp" and (ordered[0][0] != params["count"] or ordered[-1][1] != params["count"] * params["sides"]):
        return ["Uzupełnij skrajne wyniki albo wybierz skutek wyniku spoza tabeli."]
    return []


def migrate_implicit_roll_outcomes(assignments):
    """Approved partial tables previously resolved an unmatched result without effects."""
    changed = False

    def visit(actions):
        nonlocal changed
        for action in actions:
            branches = action.get("branches", [])
            if action["mechanic_id"] == "roll_dice" and action["review_status"] == "approved" and branches:
                params = action["parameters"]
                if params.get("adjustment", "none") == "none" and "unmatched" not in params:
                    if not roll_table_errors(params, branches) and roll_table_gaps(params, branches):
                        params["unmatched"] = "no_effect"
                        changed = True
            for children in action_lists(action):
                visit(children)

    for records in assignments.values():
        for actions in records.values():
            visit(actions)
    return changed
