"""Movement data shared by the editor and board compiler."""

DIRECTIONS = ("north", "east", "south", "west")
OPPOSITE = dict(zip(DIRECTIONS, ("south", "west", "north", "east"), strict=True))
MOVEMENT_KEYS = {"stay_roll", "choice_roll"}


def valid_roll(value) -> bool:
    return type(value) is int and 1 <= value <= 6


def validate_movement(movement: dict) -> None:
    if (not isinstance(movement, dict) or movement.keys() - MOVEMENT_KEYS
            or any(not valid_roll(value) for value in movement.values())):
        raise ValueError("Wyniki ponownego badania i wyboru trasy muszą mieścić się w zakresie 1–6.")
    if movement.get("stay_roll") is not None and movement.get("stay_roll") == movement.get("choice_roll"):
        raise ValueError("Ponowne badanie i wybór trasy wymagają różnych wyników rzutu.")


def directed_routes(link):
    direction = link.get("direction")
    yield link["start"], link["end"], direction or "forward", link.get("roll")
    if link["two_way"]:
        reverse = link.get("reverse_direction", OPPOSITE.get(direction, "backward"))
        yield link["end"], link["start"], reverse, link.get("reverse_roll")


def migrate_legacy_movement(boards: list) -> bool:
    """Materialize rules formerly supplied by the navigation and compiler."""
    changed = False
    for board in boards:
        rolled = [link for link in board["links"] if "roll" in link]
        if not rolled or "movement" in board:
            continue
        # Only rolls 1–4 had an executable reverse rule in the old format.
        for link in rolled:
            roll = link["roll"]
            if link["two_way"] and "reverse_roll" not in link and type(roll) is int and 1 <= roll <= 4:
                link["reverse_roll"] = (roll + 1) % 4 + 1
        used = {link[key] for link in rolled for key in ("roll", "reverse_roll") if valid_roll(link.get(key))}
        board["movement"] = {key: roll for key, roll in (("stay_roll", 5), ("choice_roll", 6)) if roll not in used}
        changed = True
    return changed
