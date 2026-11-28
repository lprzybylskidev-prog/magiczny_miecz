"""Exercise the editor and the runtime contract on independent mod records."""
import json
import re
import subprocess
from copy import deepcopy
from pathlib import Path
from tempfile import TemporaryDirectory

from tools.card_viewer import BoardLibrary, Library, ViewerHandler
from tools.catalog_versions import BANK, CatalogVersions, encode
from tools.mechanic_catalog import CATALOG_SOURCE, read_json
from tools.mechanic_migration import migrate_assignments


ROOT = Path(__file__).resolve().parents[1]
CARD = "mod.sample_event"
FIELD = "mod.sample_field"


def check_production_dependencies():
    cards = read_json(CATALOG_SOURCE / "cards.json")
    boards = read_json(CATALOG_SOURCE / "boards.json")
    ids = {entry["id"] for entry in cards}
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
        assert not re.search(r"\bpartial\s+class\s+LocalMatch\b", source), path
        if path.name not in {"LocalMatch.cs", "LocalMatchCatalog.cs"}:
            assert not re.search(r"\bLocalMatch\b", source), path

    sources = [*gameplay.rglob("*.cs"), *(ROOT / "tools").glob("match*.py"),
               ROOT / "tools/catalog_versions.py", ROOT / "tools/catalog_publication.py"]
    for path in sources:
        source = path.read_text()
        literals = set(re.findall(r"""["']([\w.]+)["']""", source))
        assert not literals.intersection(ids | forbidden), path
        assert not re.search(r"(Swamp|Cliff|Ravine|Petrify|BridgeTrap)Effect", source), path


def action(kind, params, trigger="in_branch", **extra):
    return dict(mechanic_id=kind, parameters=params, trigger=trigger, review_status="approved", **extra)


def composition(trigger, changed):
    reward = action("gain_stat", dict(stat="power", amount=3 if changed else 2, target="self"))
    reward["condition"] = {"all": [dict(type="resource_min", parameters=dict(resource="gold", amount=2 if changed else 1))]}
    children = [reward]
    if changed:
        children.insert(0, action("grant_resource", dict(resource="gold", amount=1, target="self")))
    group = action("run_actions", dict(scope="players" if changed else "once"),
                   branches=[dict(label="Test", actions=children)])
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
                assert group["branches"][0]["actions"][0]["branches"][0]["max"] == 3
                assert not migrate_assignments(actions, [])
            assert reopened.row(connection, 1)["revision"] == original["revision"]


def run(work):
    versions = CatalogVersions(work / "versions.sqlite3", work / "assets")
    verify_migration(versions)
    handler = ViewerHandler.__new__(ViewerHandler)
    handler.version, handler.versions, handler.mechanic_directory = 1, versions, BANK
    handler.library, handler.boards = Library(versions, 1), BoardLibrary(versions, 1)
    with versions.edit(1, "cards") as cards:
        event = next(c for c in cards if c.get("subtype") == "spotkanie" and c.get("review_status") == "approved")
        cards.append(dict(event, id=CARD, name="Test zdarzenia", copies=[]))
    with versions.edit(1, "boards") as boards:
        board = next(b for b in boards if any(f.get("review_status") == "approved" for f in b["fields"]))
        field = next(f for f in board["fields"] if f.get("review_status") == "approved")
        board["fields"].append(dict(field, id=FIELD, name="Test pola"))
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
        paths.append(path)
    subprocess.run(["dotnet", "run", "--project", "tests/LocalMatchChecks", "--", "--composition", *paths], check=True)


if __name__ == "__main__":
    check_production_dependencies()
    with TemporaryDirectory() as temporary:
        run(Path(temporary))
    print("MECHANIC_ARCHITECTURE_OK")
