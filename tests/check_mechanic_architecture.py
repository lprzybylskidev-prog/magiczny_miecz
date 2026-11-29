"""Exercise the editor and the runtime contract on independent mod records."""
import json
import re
import subprocess
from copy import deepcopy
from pathlib import Path
from tempfile import TemporaryDirectory

from tools.card_viewer import BoardLibrary, Library, ViewerHandler
from tools.catalog_versions import BANK, CatalogVersions, encode
from tools.mechanic_catalog import CATALOG_SOURCE, MechanicBank, check_parameter, read_json
from tools.mechanic_migration import migrate_assignments


ROOT = Path(__file__).resolve().parents[1]
CARD = "mod.sample_event"
FIELD = "mod.sample_field"


def check_production_dependencies():
    cards = read_json(CATALOG_SOURCE / "cards.json")
    boards = read_json(CATALOG_SOURCE / "boards.json")
    ids = {entry["id"] for entry in (*cards, *boards)}
    ids.update(field["id"] for board in boards for field in board["fields"])
    forbidden = {"roll_cliff", "roll_ravine", "bridge_trap", "collect_tax", "swamp", "petrify",
                 "cliff", "ravine", "bridgeTrap", "fortuneNature"}
    definitions = {path.stem for path in BANK.glob("*.json")}
    report = (ROOT / "docs/BANK_MECHANIK.md").read_text().split("## Inwentarz definicji", 1)[1]
    audited = set(re.findall(r"^\| `(\w+)` \|", report, re.MULTILINE))
    assert definitions == audited, definitions.symmetric_difference(audited)
    assert not forbidden.intersection(definitions)
    gameplay = ROOT / "game/scripts/Gameplay"
    for path in gameplay.rglob("*.cs"):
        source = path.read_text()
        assert not re.search(r"\bGodot\s*\.|\busing\s+Godot\s*;", source), path
        assert not re.search(r"\bMagicznyMiecz\.Presentation\b|\bDecisionText\b", source), path
        assert not re.search(r"\b(ChoiceOption|ChoiceOptions|ChoicePrompt)\b|DecisionKind\.Legacy", source), path
        assert not re.search(r"\bpartial\s+class\s+LocalMatch\b", source), path
        if path.name not in {"LocalMatch.cs", "LocalMatchCatalog.cs"}:
            assert not re.search(r"\bLocalMatch\b", source), path

    sources = [*gameplay.rglob("*.cs"), *(ROOT / "tools").glob("match*.py"),
               ROOT / "tools/catalog_versions.py", ROOT / "tools/catalog_publication.py",
               ROOT / "tools/card_view/board_edit.js", ROOT / "tools/board_routes.py"]
    for path in sources:
        source = path.read_text()
        literals = set(re.findall(r"""["']([\w.]+)["']""", source))
        assert not literals.intersection(ids | forbidden), path
        assert not re.search(r"(Swamp|Cliff|Ravine|Petrify|BridgeTrap)Effect", source), path


def check_parameter_boundaries():
    bank = MechanicBank.load(BANK)
    for kind, definitions in (("mechanic", bank.definitions), ("condition", bank.conditions)):
        for identifier, definition in definitions.items():
            for name, spec in definition["parameters"].items():
                check_parameter(name, spec, spec["default"])
                if spec["type"] == "integer":
                    minimum = spec.get("min", -(2**31))
                    maximum = spec.get("max", 2**31 - 1)
                    check_parameter(name, spec, minimum)
                    check_parameter(name, spec, maximum)
                    invalid = [minimum - 1, maximum + 1, True, 1.5, "1"]
                else:
                    invalid = [None, 42, float("nan")]
                for value in invalid:
                    try:
                        check_parameter(name, spec, value)
                    except ValueError:
                        continue
                    raise AssertionError(f"{kind} {identifier} · {name} accepted {value!r}")
    print("MECHANIC_PARAMETER_BOUNDARIES_OK")


def check_parameter_dependencies():
    bank = MechanicBank.load(BANK)

    def rejects(check):
        try:
            check()
        except ValueError:
            return
        raise AssertionError("Invalid mechanic parameters were accepted.")

    for identifier, definition in bank.definitions.items():
        specs = definition["parameters"]
        for name, spec in specs.items():
            if "when" not in spec:
                continue
            values = {key: entry["default"] for key, entry in specs.items() if "when" not in entry}
            for parent, match in spec["when"].items():
                values[parent] = match[0] if isinstance(match, list) else match
            for key, entry in specs.items():
                if "when" in entry and all(values[parent] in (match if isinstance(match, list) else [match])
                                           for parent, match in entry["when"].items()):
                    values[key] = entry["default"]
            bank.check_values(identifier, values, complete=True)
            without = {key: value for key, value in values.items() if key != name}
            if spec.get("required", True):
                rejects(lambda: bank.check_values(identifier, without, complete=True))
            else:
                bank.check_values(identifier, without, complete=True)
            for parent, match in spec["when"].items():
                accepted = match if isinstance(match, list) else [match]
                parent_spec = specs[parent]
                alternatives = parent_spec.get("options", {}) if parent_spec["type"] != "boolean" else (False, True)
                for alternative in alternatives:
                    if alternative not in accepted:
                        rejects(lambda: bank.check_values(identifier, {**values, parent: alternative}, complete=False))

    print("MECHANIC_PARAMETER_DEPENDENCIES_OK")


def action(kind, params, trigger="in_branch", **extra):
    return dict(mechanic_id=kind, parameters=params, trigger=trigger, review_status="approved", **extra)


def composition(trigger, changed):
    reward = action("gain_stat", dict(stat="power", amount=3 if changed else 2, target="self"))
    reward["condition"] = {"all": [dict(type="resource_min", parameters=dict(resource="gold", amount=2 if changed else 1))]}
    if changed:
        tests = [dict(type="stat_below", parameters=dict(stat="gold", amount=threshold))
                 for threshold in range(1, 31)]
        for _ in range(14):
            reward = action("run_actions", dict(scope="once"), condition={"any": tests}, actions=[reward])
    children = [reward]
    if changed:
        children.insert(0, action("grant_resource", dict(resource="gold", amount=1, target="self")))
    group = action("run_actions", dict(scope="players" if changed else "once"),
                   actions=children)
    return [action("roll_dice", dict(count=1, sides=8), trigger,
                   branches=[dict(min=1, max=8, actions=[group])])]


def verify_migration(versions):
    legacy = action("roll_cliff", dict(maximum=3), trigger="on_enter", optional=True)
    legacy["review_status"] = "invalid"
    payload = dict(cards={}, fields={FIELD: [legacy]})
    with versions.write() as connection:
        original = dict(versions.row(connection, 1))
        for name in ("Szkic A", "Szkic B"):
            connection.execute("""
                INSERT INTO versions (name,created_at,kind,is_main,revision,cards,boards,assignments,ocr)
                VALUES (?,?,'boards',0,7,?,?,?,?)
            """, (name, original["created_at"], original["cards"], original["boards"], encode(payload), original["ocr"]))
        roll = action("roll_dice", dict(count=1, sides=6), branches=[dict(min=2, max=4, actions=[])])
        effect = action("gain_stat", dict(stat="health", target="self", amount=1))
        group = action("run_actions", dict(scope="once"), trigger="on_enter", optional=True,
                       branches=[dict(label="Pierwszy", actions=[roll]), dict(label="Drugi", actions=[effect])])
        payload = dict(cards={}, fields={FIELD: [group]})
        connection.execute("""
            INSERT INTO versions (name,created_at,kind,is_main,revision,cards,boards,assignments,ocr)
            VALUES ('Szkic C',?,'boards',0,7,?,?,?,?)
        """, (original["created_at"], original["cards"], original["boards"], encode(payload), original["ocr"]))
        legacy_choice = action("choose_action", {}, trigger="on_enter",
                               branches=[dict(label="Podpis użytkownika", actions=[effect])])
        legacy_choice["review_status"] = "pending"
        for name in ("Wariant A", "Wariant B"):
            connection.execute("""
                INSERT INTO versions (name,created_at,kind,is_main,revision,cards,boards,assignments,ocr)
                VALUES (?,?,'boards',0,7,?,?,?,?)
            """, (name, original["created_at"], original["cards"], original["boards"],
                  encode(dict(cards={}, fields={FIELD: [legacy_choice]})), original["ocr"]))
        connection.execute("PRAGMA user_version=0")
    for _ in range(2):
        reopened = CatalogVersions(versions.database, versions.game_assets)
        with reopened.connect() as connection:
            for identifier in (2, 3):
                row = reopened.row(connection, identifier)
                assert row["revision"] == 8
                assert all(row[key] == original[key] for key in ("cards", "boards", "ocr"))
                actions = json.loads(row["assignments"])
                group = actions["fields"][FIELD][0]
                assert group["optional"] and group["review_status"] == "invalid"
                assert group["actions"][0]["branches"][0]["max"] == 3
                assert not migrate_assignments(actions, [])
            row = reopened.row(connection, 4)
            assert row["revision"] == 9
            group = json.loads(row["assignments"])["fields"][FIELD][0]
            assert group["optional"] and group["review_status"] == "approved" and "branches" not in group
            assert group["legacy_group_labels"] == [dict(label="Pierwszy", count=1), dict(label="Drugi", count=1)]
            assert group["actions"] == [
                dict(roll, parameters=dict(count=1, sides=6, unmatched="no_effect")), effect,
            ]
            assert all(row[key] == original[key] for key in ("cards", "boards", "ocr"))
            assert reopened.row(connection, 1)["revision"] == original["revision"]
            variants = [reopened.row(connection, identifier) for identifier in (5, 6)]
            assert all(row["revision"] == 8 for row in variants)
            assert variants[0]["assignments"] == variants[1]["assignments"]
            migrated = json.loads(variants[0]["assignments"])["fields"][FIELD][0]
            assert migrated["review_status"] == "pending"
            branch = migrated["branches"][0]
            assert re.fullmatch(r"[0-9a-f]{32}", branch["id"])
            assert "presentation" not in branch
            captions = {FIELD: {branch["id"]: "Podpis użytkownika"}}
            assert all(json.loads(row["choice_captions"]) == captions for row in variants)
            assert reopened.read(5, "choice_captions") == captions
            assert branch["actions"] == [effect]


def run(work):
    versions = CatalogVersions(work / "versions.sqlite3", work / "assets")
    verify_migration(versions)
    handler = ViewerHandler.__new__(ViewerHandler)
    handler.version, handler.versions, handler.mechanic_directory = 1, versions, BANK
    handler.library, handler.boards = Library(versions, 1), BoardLibrary(versions, 1)
    with versions.edit(1, "cards") as cards:
        event = next(c for c in cards if c.get("subtype") == "spotkanie" and c.get("review_status") == "approved")
        event = dict(event, id=CARD, name="Test zdarzenia", copies=[])
        event.pop("uuid")
        cards.append(event)
    with versions.edit(1, "boards") as boards:
        board = next(b for b in boards if any(f.get("review_status") == "approved" for f in b["fields"]))
        field = next(f for f in board["fields"] if f.get("review_status") == "approved")
        added = dict(field, id=FIELD, name="Test pola",
                     polygon=[[1293, 2418], [1297, 2418], [1297, 2422], [1293, 2422]], pawn=[1295, 2420])
        added.pop("uuid")
        board["fields"].append(added)
        board["links"].append(dict(start=field["id"], end=FIELD, kind="path", two_way=True))
    paths = []
    for changed in (False, True):
        for scope, identifier, trigger in (("fields", FIELD, "on_enter"), ("cards", CARD, "on_encounter")):
            previous = handler.mechanic_details(scope, identifier)["assignments"]
            assigned = composition(trigger, changed)
            handler.update_mechanics(dict(scope=scope, id=identifier, previous=previous, assignments=deepcopy(assigned)))
            assert handler.mechanic_details(scope, identifier)["assignments"] == assigned
        assert not any(d["blocking"] for d in handler.export_version({})["diagnostics"])
        path = work / f"variant-{int(changed)}.json"
        path.write_bytes((versions.game_assets / "match_catalog.json").read_bytes())
        assert path.stat().st_size < 1_000_000, "nested alternatives must share a single compiled continuation"
        paths.append(path)
    subprocess.run(["dotnet", "run", "--project", "tests/LocalMatchChecks", "--", "--composition", *paths], check=True)


if __name__ == "__main__":
    check_production_dependencies()
    check_parameter_boundaries()
    check_parameter_dependencies()
    with TemporaryDirectory() as temporary:
        run(Path(temporary))
    print("MECHANIC_ARCHITECTURE_OK")
