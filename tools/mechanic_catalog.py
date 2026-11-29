import json
import re
from collections import Counter
from dataclasses import dataclass
from graphlib import CycleError, TopologicalSorter
from pathlib import Path

from .assignment_tree import action_lists
from .catalog_identity import require_uuid, source_uuid
from .catalog import CATALOG_SOURCE, INT_MAX, INT_MIN, REVIEW_STATUSES
from .opponent_groups import OPPONENT_FILTERS, enemy_cards
from .ocr_service import PROJECT
from .roll_tables import roll_table_errors, roll_table_gaps


ASSETS = PROJECT / "game/assets"
BANK = ASSETS / "mechanics"
TRIGGERS = {
    "in_branch": "Przy rozpatrywaniu wariantu",
    "unspecified": "Do ustalenia", "setup": "Przy przygotowaniu gry",
    "on_encounter": "Przy rozpatrywaniu karty", "on_draw": "Po dobraniu karty", "on_use": "Przy użyciu",
    "on_enter": "Po wejściu na pole", "turn_start": "Na początku tury", "turn_end": "Na końcu tury",
    "after_movement": "Po zakończeniu ruchu", "on_spell": "Po rzuceniu zaklęcia",
    "before_spell_draw": "Przed dobraniem zaklęcia",
    "before_card_loss": "Przed utratą karty",
    "before_explore": "Przed badaniem pola", "before_spell_effect": "Przed skutkiem zaklęcia",
    "choose_spoils": "Przy wyborze skutku wygranej", "after_spoils": "Po wykonaniu skutku wygranej",
    "instead_of_movement": "Zamiast zwykłego ruchu",
    "before_roll": "Przed rzutem", "after_roll": "Po rzucie", "before_combat": "Przed walką",
    "on_loss": "Przy utracie karty", "after_combat": "Po walce", "while_active": "Gdy obowiązuje",
}
ID = re.compile(r"[a-z][a-z0-9_]*")
PARAMETER_TYPES = {"integer", "boolean", "enum", "symbols", "symbol"}
PARAMETER_FIELDS = {"type", "label", "default", "required", "options", "catalog", "min", "max", "when",
                    "include_opponent_groups"}
class AssignmentConflict(ValueError):
    pass


def read_json(path: Path):
    return json.loads(path.read_text(encoding="utf-8"))


def check_parameter(name: str, spec: dict, value) -> None:
    kind = spec["type"]
    valid = {
        "symbol": isinstance(value, str) and len(value) <= 80 and bool(ID.fullmatch(value)),
        "symbols": isinstance(value, list) and len(value) <= 100 and
                   all(isinstance(tag, str) and len(tag) <= 80 and ID.fullmatch(tag) and
                       ("options" not in spec or tag in spec["options"]) for tag in value) and
                   len(value) == len(set(value)),
        "integer": type(value) is int and INT_MIN <= value <= INT_MAX,
        "boolean": type(value) is bool,
        "enum": isinstance(value, str) and value in spec.get("options", {}),
    }[kind]
    if kind == "integer" and valid:
        valid = all(
            bound not in spec or compare(value, spec[bound])
            for bound, compare in (("min", int.__ge__), ("max", int.__le__))
        )
    if not valid:
        raise ValueError(f"Nieprawidłowa wartość parametru {name}.")


@dataclass(frozen=True)
class MechanicBank:
    definitions: dict

    conditions: dict

    @classmethod
    def load(cls, directory: Path, catalogs: dict | None = None) -> "MechanicBank":
        definitions = {}
        if catalogs is None:
            catalogs = catalog_entries(read_json(CATALOG_SOURCE / "cards.json"),
                                       read_json(CATALOG_SOURCE / "boards.json"))
        references = {
            scope: {row["id"]: f'{row["name"]} · {row["id"]}' for row in rows}
            for scope, rows in catalogs.items()
        }
        conditions = read_json(directory.parent / "mechanic_conditions.json")
        if not isinstance(conditions, dict) or not conditions:
            raise ValueError("Podaj definicje warunków mechanik.")
        for identifier, condition in conditions.items():
            if (not ID.fullmatch(identifier) or not isinstance(condition, dict) or
                    (condition.keys() - {"name", "parameters", "uuid"} or not {"name", "parameters"} <= condition.keys()) or
                    not isinstance(condition["name"], str) or not condition["name"].strip()):
                raise ValueError(f"Nieprawidłowa definicja warunku {identifier}.")
            condition["uuid"] = require_uuid(condition.get("uuid", source_uuid("condition", identifier)))
            cls.prepare_parameters(condition["parameters"], references)
        for path in sorted(directory.glob("*.json")):
            definition = read_json(path)
            identifier = path.stem
            if not isinstance(definition, dict) or not ID.fullmatch(identifier) or definition.get("id") != identifier:
                raise ValueError(f"Nazwa pliku musi odpowiadać identyfikatorowi mechaniki. {path}")
            for name in ("name", "description"):
                if not isinstance(definition.get(name), str) or not definition[name].strip():
                    raise ValueError(f"Brakuje tytułu lub opisu mechaniki. {path}")
            cls.prepare_parameters(definition.get("parameters"), references)
            definition["uuid"] = require_uuid(definition.get("uuid", source_uuid("mechanic", identifier)))
            definitions[identifier] = definition
        if not definitions:
            raise ValueError(f"Bank mechanik jest pusty. {directory}")
        return cls(definitions, conditions)

    @classmethod
    def prepare_parameters(cls, parameters, references):
        if not isinstance(parameters, dict):
            raise ValueError("Podaj obiekt definicji parametrów.")
        for name, parameter in parameters.items():
            cls.check_definition(name, parameter)
        for name, parameter in parameters.items():
            if (catalog := parameter.get("catalog")) is not None:
                if not isinstance(catalog, str) or catalog not in references:
                    raise ValueError(f"Nieznane źródło opcji parametru {name}.")
                parameter.setdefault("options", {}).update(references[catalog])
            if parameter.get("include_opponent_groups"):
                parameter["options"].update(references["opponent_groups"])
            for parent, value in parameter.get("when", {}).items():
                if parent == name or parent not in parameters or "when" in parameters[parent]:
                    raise ValueError(f"Błędna zależność parametru {name}.")
                matches = value if isinstance(value, list) else [value]
                if not matches:
                    raise ValueError(f"Pusta zależność parametru {name}.")
                for match in matches:
                    check_parameter(parent, parameters[parent], match)

    @staticmethod
    def check_definition(name: str, spec: dict) -> None:
        if (
            not ID.fullmatch(name) or not isinstance(spec, dict)
            or spec.keys() - PARAMETER_FIELDS or not isinstance(spec.get("type"), str) or spec["type"] not in PARAMETER_TYPES
        ):
            raise ValueError(f"Nieprawidłowa definicja parametru {name}.")
        if not isinstance(spec.get("label"), str) or not spec["label"].strip() or "default" not in spec:
            raise ValueError(f"Brakuje etykiety lub wartości domyślnej parametru {name}.")
        kind = spec["type"]
        if any(type(spec[key]) is not bool for key in ("required", "include_opponent_groups") if key in spec):
            raise ValueError(f"Nieprawidłowa flaga parametru {name}.")
        if "when" in spec and (not isinstance(spec["when"], dict) or not spec["when"]):
            raise ValueError(f"Nieprawidłowa zależność parametru {name}.")
        if (("catalog" in spec or "options" in spec) and kind not in {"enum", "symbols"} or
                spec.get("include_opponent_groups", False) and kind != "enum"):
            raise ValueError(f"Typ parametru {name} nie obsługuje opcji katalogowych.")
        if kind == "enum" or "options" in spec:
            options = spec.get("options")
            if not isinstance(options, dict) or not options or not all(
                ID.fullmatch(key) and isinstance(value, str) and value.strip() for key, value in options.items()
            ):
                raise ValueError(f"Nieprawidłowe opcje parametru {name}.")
        for bound in ("min", "max"):
            if bound in spec and (
                spec["type"] != "integer" or type(spec[bound]) is not int or not INT_MIN <= spec[bound] <= INT_MAX
            ):
                raise ValueError(f"Nieprawidłowe ograniczenie parametru {name}.")
        check_parameter(name, spec, spec["default"])

    def check_values(self, identifier: str, values: dict, *, complete: bool) -> None:
        if not isinstance(identifier, str) or identifier not in self.definitions:
            raise ValueError(f"Nieznana mechanika {identifier}.")
        specs = self.definitions[identifier]["parameters"]
        if not isinstance(values, dict):
            raise ValueError("Podaj obiekt parametrów.")
        specs = {name: spec for name, spec in specs.items() if all(
            values.get(key) in (match if isinstance(match, list) else [match]) for key, match in spec.get("when", {}).items()
        )}
        required = {name for name, spec in specs.items() if spec.get("required", True)}
        if not isinstance(values, dict) or values.keys() - specs.keys() or (complete and required - values.keys()):
            raise ValueError(f"Nieprawidłowe parametry mechaniki {identifier}.")
        for name, value in values.items():
            check_parameter(name, specs[name], value)

    def check_predicate(self, predicate: dict) -> None:
        if not isinstance(predicate, dict) or predicate.keys() != {"type", "parameters"}:
            raise ValueError("Nieprawidłowy warunek.")
        kind = predicate["type"]
        if not isinstance(kind, str) or kind not in self.conditions:
            raise ValueError("Nieznany typ warunku.")
        specs = self.conditions[kind]["parameters"]
        values = predicate["parameters"]
        if not isinstance(values, dict) or specs.keys() != values.keys():
            raise ValueError("Nieprawidłowe parametry warunku.")
        for key, value in values.items():
            check_parameter(key, specs[key], value)

    def check_assignments(self, assignments: list, opponents: set[str], depth: int = 0,
                          parent_trigger: str | None = None, inventory_target=False, after_arrival=False,
                          *, writing=False, linear=False, choice_ids=None) -> None:
        if choice_ids is None:
            choice_ids = set()
        limit = 10_000 if linear else 100
        if depth > 16 or not isinstance(assignments, list) or len(assignments) > limit:
            raise ValueError(f"Podaj listę do {limit} przypisań i maksymalnie 16 poziomów zagnieżdżenia.")
        for entry in assignments:
            if writing and depth and isinstance(entry, dict):
                entry.setdefault("trigger", "in_branch")
            if not isinstance(entry, dict) or entry.keys() - {"actions", "branches", "opponent", "condition", "optional", "legacy_group_labels"} != {"mechanic_id", "parameters", "trigger", "review_status"}:
                raise ValueError("Nieprawidłowe przypisanie mechaniki.")
            self.check_values(entry["mechanic_id"], entry["parameters"], complete=True)
            if not isinstance(entry["trigger"], str) or entry["trigger"] not in TRIGGERS:
                raise ValueError("Nieznany moment uruchomienia.")
            trigger = parent_trigger if entry["trigger"] == "in_branch" else entry["trigger"]
            if entry["mechanic_id"] == "cancel_card_loss" and trigger != "before_card_loss":
                raise ValueError("Anulowanie utraty wymaga momentu „Przed utratą karty”.")
            if "optional" in entry and type(entry["optional"]) is not bool:
                raise ValueError("Nieprawidłowa opcjonalność.")
            if not isinstance(entry["review_status"], str) or entry["review_status"] not in REVIEW_STATUSES:
                raise ValueError("Nieznany status mechaniki.")
            if "condition" in entry:
                condition = entry["condition"]
                if not isinstance(condition, dict) or condition.keys() not in ({"all"}, {"any"}):
                    raise ValueError("Wybierz sposób łączenia warunków.")
                predicates = next(iter(condition.values()))
                if not isinstance(predicates, list) or not 1 <= len(predicates) <= 30:
                    raise ValueError("Podaj od 1 do 30 warunków.")
                for predicate in predicates:
                    self.check_predicate(predicate)
                    if predicate["type"] == "area_changed" and not after_arrival:
                        raise ValueError("Zmianę obszaru można sprawdzić po przeniesieniu.")
                    if predicate["type"] == "card_loss_resource" and trigger != "before_card_loss":
                        raise ValueError("Rodzaj nadchodzącej utraty można sprawdzić przed utratą karty.")
            if depth == 0 and entry["trigger"] == "in_branch":
                raise ValueError("Moment wykonania wariantu wymaga akcji zagnieżdżonej.")
            if entry["mechanic_id"] == "trade" and entry["parameters"]["offer"] == entry["parameters"]["receive"] != "unresolved":
                raise ValueError("Wybierz dwa różne zasoby wymiany.")

            if "opponent" in entry and (not isinstance(entry["opponent"], str) or entry["opponent"] not in opponents):
                raise ValueError("Nieznana karta lub rodzaj przeciwnika.")
            if entry["mechanic_id"] == "lose_item_or_companion" and entry["parameters"].get("resource") == "selected" and not inventory_target:
                raise ValueError("Wybór bieżącej karty wymaga grupy powtarzanej dla ekwipunku.")
            mechanic = entry["mechanic_id"]
            if (mechanic == "combat" and entry["parameters"].get("opponent_groups") and
                    entry["parameters"]["opponent"] == "source_card"):
                raise ValueError("Przypisz grupy rozpatrywanej karty w ustawieniach grup przeciwników.")
            if "legacy_group_labels" in entry:
                labels = entry["legacy_group_labels"]
                if (mechanic not in {"run_actions", "relocate"} or not isinstance(labels, list) or len(labels) > 100
                        or any(not isinstance(item, dict) or item.keys() != {"label", "count"}
                               or not isinstance(item["label"], str) or len(item["label"]) > 120
                               or type(item["count"]) is not int or not 0 <= item["count"] <= 100
                               for item in labels)):
                    raise ValueError("Nieprawidłowe archiwum dawnych nazw grup.")
            if "actions" in entry:
                if mechanic not in {"run_actions", "relocate"}:
                    raise ValueError("Bezpośrednia lista czynności wymaga grupy lub przeniesienia.")
                child_target = inventory_target
                if mechanic == "run_actions" and entry["parameters"]["scope"] != "once":
                    child_target = entry["parameters"]["scope"] in {"inventory", "item", "companion"}
                self.check_assignments(entry["actions"], opponents, depth + 1, trigger, child_target,
                                       after_arrival or mechanic == "relocate", writing=writing, linear=True,
                                       choice_ids=choice_ids)
            if "branches" in entry:
                branches = entry["branches"]
                choice = mechanic == "choose_action"
                if not (choice or entry["mechanic_id"] == "roll_dice") or not isinstance(branches, list) or len(branches) > 100:
                    raise ValueError("Warianty można przypisać do rzutu lub wyboru akcji.")
                child_target = inventory_target
                ranges = []
                for branch in branches:
                    if choice:
                        if not isinstance(branch, dict) or branch.keys() != {"id", "actions"}:
                            raise ValueError("Wariant wyboru wymaga identyfikatora oraz listy działań.")
                        identifier = branch["id"]
                        if not isinstance(identifier, str) or not re.fullmatch(r"[0-9a-f]{32}", identifier) or identifier in choice_ids:
                            raise ValueError("Nieprawidłowy lub powtórzony identyfikator wariantu wyboru.")
                        choice_ids.add(identifier)
                        self.check_assignments(branch["actions"], opponents, depth + 1, trigger, child_target,
                                               after_arrival, writing=writing, choice_ids=choice_ids)
                        continue
                    if not isinstance(branch, dict) or branch.keys() != {"min", "max", "actions"}:
                        raise ValueError("Nieprawidłowy wiersz tabeli.")
                    low, high = branch["min"], branch["max"]
                    if type(low) is not int or type(high) is not int or low > high:
                        raise ValueError("Nieprawidłowy zakres wyniku.")
                    if any(low <= b and high >= a for a, b in ranges):
                        raise ValueError("Zakresy tego rzutu nakładają się.")
                    ranges.append((low, high))
                    self.check_assignments(branch["actions"], opponents, depth + 1, trigger, child_target,
                                           after_arrival, writing=writing, choice_ids=choice_ids)
            if writing:
                errors = (action_issues(entry) if entry["review_status"] == "approved" else
                          roll_table_errors(entry["parameters"], entry.get("branches", []))
                          if mechanic == "roll_dice" else [])
                if errors:
                    raise ValueError(" ".join(errors))


def action_issues(entry: dict) -> list[str]:
    issues = []
    mechanic = entry["mechanic_id"]
    params = entry["parameters"]
    predicates = next(iter(entry.get("condition", {}).values()), [])
    if any("unresolved" in predicate["parameters"].values() for predicate in predicates):
        issues.append(f"{mechanic} — nieuzupełniony warunek")
    if entry["trigger"] == "unspecified" or any(
        key != "unmatched" and value in ("unresolved", "scripted", "unspecified") for key, value in params.items()
    ):
        issues.append(f"{mechanic} — nieuzupełnione parametry lub moment uruchomienia")
    branches = entry.get("branches", [])
    if mechanic == "choose_action":
        if not branches or any(not b["actions"] for b in branches):
            issues.append("choose_action — uzupełnij akcje wariantów")
        if params.get("repeat") and not entry.get("optional"):
            issues.append("choose_action — powtarzany wybór musi pozwalać na zakończenie")
    if mechanic == "run_actions" and not entry.get("actions"):
        issues.append("run_actions — uzupełnij czynności grupy")
    if mechanic == "combat" and params["strength"] == 0:
        issues.append("combat — nieustalona siła")
    if mechanic == "roll_dice":
        errors = roll_table_errors(params, branches)
        issues.extend(errors or roll_table_gaps(params, branches))
    return issues


def rule_issues(actions: list) -> list[str]:
    issues = []
    for entry in actions:
        issues.extend(action_issues(entry))
        if entry["review_status"] == "invalid":
            issues.append(f"{entry['mechanic_id']} — oznaczona jako błędna")
        for children in action_lists(entry):
            issues.extend(rule_issues(children))
    return issues


def unapproved_actions(actions: list) -> list[str]:
    labels = {"pending": "do weryfikacji", "invalid": "błędna"}
    issues = []
    for action in actions:
        status = action.get("review_status", "pending")
        if status != "approved":
            issues.append(f"{action['mechanic_id']} ({labels.get(status, status)})")
        for children in action_lists(action):
            issues.extend(unapproved_actions(children))
    return list(dict.fromkeys(issues))


def validate_status_dependencies(assignments: dict) -> None:
    def links(actions):
        for action in actions:
            if action["review_status"] == "approved":
                if action["mechanic_id"] == "apply_status_card":
                    yield action["parameters"]["card"]
                for children in action_lists(action):
                    yield from links(children)

    graph = {card: set(links(actions)) for card, actions in assignments["cards"].items()}
    try:
        tuple(TopologicalSorter(graph).static_order())
    except CycleError as error:
        cycle = " → ".join(error.args[1])
        raise ValueError(f"Cykl zależności kart stanu · {cycle}.") from error


def require_approved_actions(entry: dict, actions: list) -> None:
    if issues := unapproved_actions(actions) + rule_issues(actions):
        raise ValueError(f"{entry['name']} — mechaniki wymagają weryfikacji: {', '.join(issues)}.")


def migrate_action_statuses(assignments: dict) -> dict:
    def migrate(entry: dict) -> dict:
        action = {key: value for key, value in entry.items() if key != "review"}
        action.setdefault("review_status", "invalid" if action_issues(action) else "pending")
        if "actions" in action:
            action["actions"] = [migrate(child) for child in action["actions"]]
        if "branches" in action:
            action["branches"] = [
                dict(branch, actions=[migrate(child) for child in branch["actions"]])
                for branch in action["branches"]
            ]
        return action

    return {
        scope: {identifier: [migrate(action) for action in actions] for identifier, actions in records.items()}
        for scope, records in assignments.items()
    }


def usable_card(card: dict) -> bool:
    return card.get("face") == "awers" and card.get("type") != "pion"


def catalog_entries(cards: list, boards: list, groups=None) -> dict:
    return {
        "cards": [card for card in cards if usable_card(card)],
        "status_cards": [card for card in cards if usable_card(card) and card["type"] == "kamien"],
        "enemy_cards": list(enemy_cards(cards).values()),
        "opponent_groups": [dict(id=key, name=group["name"]) for key, group in (groups or {}).items()],
        "fields": [field for board in boards for field in board["fields"]],
        "boards": boards,
        "areas": [dict(id=board["id"] + "_" + area, name=name + " · " + board["name"])
                  for board in boards for area, name in board["areas"].items()],
        "rings": [dict(id=area, name=name) for board in boards for area, name in board["areas"].items()],
    }


def action_count(actions: list) -> int:
    return len(actions) + sum(
        action_count(children) for action in actions for children in action_lists(action)
    )


def review_catalog(bank: MechanicBank, stored: dict, catalogs: dict) -> dict:
    summary = {}
    entries = {}
    opponents = OPPONENT_FILTERS.keys() | {row["id"] for scope in ("enemy_cards", "opponent_groups") for row in catalogs[scope]}
    for scope in ("cards", "fields"):
        records = catalogs[scope]
        unknown = stored[scope].keys() - {record["id"] for record in records}
        if unknown:
            raise ValueError(f"Przypisania do nieistniejących rekordów: {', '.join(sorted(unknown))}")
        for binding in stored[scope].values():
            bank.check_assignments(binding, opponents)
        scope_entries = {}
        for entry in records:
            text = entry.get("text") or ""
            scope_entries[entry["id"]] = {
                "name": entry["name"], "role": entry.get("type", "field"),
                "source": entry.get("source"),
                "review_status": entry.get("review_status", "pending"),
                "text_present": bool(text.strip()),
                "assignments": stored[scope].get(entry["id"], []),
                "issues": rule_issues(stored[scope].get(entry["id"], [])) if stored[scope].get(entry["id"]) else ["Brak przypisań"],
            }
            if scope == "fields":
                scope_entries[entry["id"]]["rules"] = entry.get("rules", [])
        entries[scope] = scope_entries
        summary[scope] = {
            "records": len(records),
            "exportable": sum(not record["issues"] for record in scope_entries.values()),
            "missing_text": sum(not item["text_present"] for item in scope_entries.values()),
            "with_assignments": sum(bool(values) for values in stored[scope].values()),
            "assignments": sum(action_count(values) for values in stored[scope].values()),
            "cleared_assignments": sum(not values for values in stored[scope].values()),
            "records_by_role": dict(Counter(item["role"] for item in scope_entries.values())),
        }
    return {"definitions": len(bank.definitions), "summary": summary, "entries": entries}


def runtime_rules(report: dict) -> dict:
    def runtime_actions(actions: list) -> list:
        runtime = []
        for action in actions:
            entry = {key: value for key, value in action.items() if key not in {"review_status", "legacy_group_labels"}}
            if "actions" in entry:
                entry["actions"] = runtime_actions(entry["actions"])
            if "branches" in entry:
                entry["branches"] = [
                    dict(branch, actions=runtime_actions(branch["actions"])) for branch in entry["branches"]
                ]
            runtime.append(entry)
        return runtime

    return {"version": 1, **{
        scope: {key: runtime_actions(entry["assignments"]) for key, entry in records.items() if not entry["issues"]}
        for scope, records in report["entries"].items()
    }}
