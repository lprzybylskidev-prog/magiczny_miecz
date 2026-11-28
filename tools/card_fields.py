"""Editable card classification and game parameters."""

from .catalog import INT_MAX, require_string


SETS = ("podstawka", "grod", "jaskinia", "labirynt_magow", "krypta_upiorow", "magia")
CATEGORIES = (
    "postac", "zdarzenie", "zaklecie", "wyposazenie", "grod", "jaskinia", "krypta",
    "labirynt", "upior", "kredyt", "charakter", "kamien", "specjalna", "wyjety", "zakonczenie",
)
ENCOUNTERS = ("zdarzenie", "grod", "jaskinia", "krypta", "labirynt")
SUBTYPES = (
    "spotkanie", "miejsce", "nieznajomy", "przyjaciel", "przedmiot", "przedmiot_magiczny",
    "wrog", "wrog_bestia", "wrog_demon", "nieoznaczony",
)
ENEMIES = ("wrog", "wrog_bestia", "wrog_demon")
NATURES = ("dobra", "zla", "chaotyczna", "dowolna")
STATS = ("miecz", "magia")
CHARACTER_FIELDS = ("miecz", "magia", "natura", "mgr_field_id")
ENEMY_FIELDS = ("combat_stat", "combat_strength")
ENCOUNTER_FIELDS = ("subtype", "resolution_order", *ENEMY_FIELDS)
EDITABLE = ("name", "text", "set", "type", *CHARACTER_FIELDS, *ENCOUNTER_FIELDS)


def editable_values(entry: dict) -> dict:
    return {key: entry.get(key) for key in EDITABLE}


def apply_details(entry: dict, values: dict, field_exists) -> None:
    if not isinstance(values, dict) or values.keys() != set(EDITABLE):
        raise ValueError("Podaj komplet pól formularza karty.")
    name = require_string(values, "name").strip()
    text = values["text"]
    if not isinstance(text, (str, type(None))):
        raise ValueError("Opis musi być tekstem.")
    set_id, kind, subtype = (values[key] for key in ("set", "type", "subtype"))
    if set_id not in SETS or kind not in CATEGORIES:
        raise ValueError("Wybierz zestaw i kategorię z listy.")
    if kind in ENCOUNTERS and subtype not in (*SUBTYPES, None):
        raise ValueError("Wybierz podtyp z listy.")
    if kind == "charakter":
        name, text = "Charakter", None
    entry.update(name=name, text=text, set=set_id, type=kind)
    for key in (*CHARACTER_FIELDS, *ENCOUNTER_FIELDS):
        entry.pop(key, None)

    if kind == "postac":
        for stat in STATS:
            set_integer(entry, values, stat, 0)
        nature = values["natura"]
        if nature is not None:
            if nature not in NATURES:
                raise ValueError("Wybierz naturę z listy.")
            entry["natura"] = nature
        field_id = values["mgr_field_id"]
        if field_id is not None:
            if not isinstance(field_id, str) or not field_exists(field_id):
                raise ValueError("MGR musi wskazywać pole istniejące na planszy.")
            entry["mgr_field_id"] = field_id
    if kind in ENCOUNTERS:
        if subtype is not None:
            entry["subtype"] = subtype
        set_integer(entry, values, "resolution_order", 1, 6)
        if subtype in ENEMIES:
            stat = values["combat_stat"]
            if stat is not None:
                if stat not in STATS:
                    raise ValueError("Wybierz Miecz albo Magię.")
                entry["combat_stat"] = stat
            set_integer(entry, values, "combat_strength", 0)


def prune_inapplicable_details(entry: dict) -> None:
    kind = entry["type"]
    if kind != "postac":
        for key in (*CHARACTER_FIELDS, "mgr_ocr"):
            entry.pop(key, None)
    if kind not in ENCOUNTERS:
        for key in (*ENCOUNTER_FIELDS, "resolution_order_source"):
            entry.pop(key, None)
    elif entry.get("subtype") not in ENEMIES:
        for key in ENEMY_FIELDS:
            entry.pop(key, None)


def set_integer(entry: dict, values: dict, key: str, minimum: int, maximum: int = INT_MAX) -> None:
    value = values[key]
    if value is None:
        return
    check_integer(key, value, minimum, maximum)
    entry[key] = value


def check_integer(key: str, value, minimum: int, maximum: int = INT_MAX) -> None:
    if value is not None and (type(value) is not int or not minimum <= value <= maximum):
        raise ValueError(f"{key} · wpisz liczbę całkowitą od {minimum} do {maximum}.")


def validate_play_details(entry: dict, fields: set[str], *, complete: bool) -> None:
    kind = entry["type"]
    required = []
    if kind == "postac":
        required = CHARACTER_FIELDS
        for stat in STATS:
            check_integer(stat, entry.get(stat), 0)
        if entry.get("natura") not in (*NATURES, None):
            raise ValueError("Wybierz naturę z listy.")
        mgr = entry.get("mgr_field_id")
        if mgr is not None and (not isinstance(mgr, str) or mgr not in fields):
            raise ValueError("MGR musi wskazywać pole istniejące na planszy.")
    elif kind in ENCOUNTERS and entry.get("subtype") in ENEMIES:
        required = ENEMY_FIELDS + ("resolution_order",)
        check_integer("combat_strength", entry.get("combat_strength"), 0)
        if entry.get("combat_stat") not in (*STATS, None):
            raise ValueError("Wybierz Miecz albo Magię jako parametr walki.")
    if kind in ENCOUNTERS:
        check_integer("resolution_order", entry.get("resolution_order"), 1, 6)
    if complete:
        missing = [key for key in required if entry.get(key) is None]
        if missing:
            raise ValueError(f"Uzupełnij dane karty {entry['name']} · {', '.join(missing)}.")
