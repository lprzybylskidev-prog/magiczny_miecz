"""Exercise the editor's catalog operations against a disposable copy."""
import argparse
import json
import shutil
import sqlite3
from contextlib import closing
from copy import deepcopy
from pathlib import Path
from unittest.mock import patch

from tools.board_routes import migrate_legacy_movement
from tools.card_fields import editable_values
from tools.card_viewer import BoardLibrary, Library, ViewerHandler
from tools.catalog_publication import CatalogPublication
from tools.catalog_versions import BANK, CATALOG_FILES, CATALOG_SOURCE, DATABASE, CatalogVersions
from tools.match_catalog import RUNTIME_CATALOG, MatchCatalog


GOLD = "podstawka.zdarzenia_5.r01_c05"
RETIRED = "podstawka.zdarzenia_2.r01_c01"
HELMET = "podstawka.wyposazenie.r01_c01"
WIZARD = "podstawka.postacie_1.r02_c01"
WIZARD_ENCOUNTER = "podstawka.zdarzenia_4.r01_c05"


def snapshot_bytes(output):
    paths = [*(output / filename for filename in (*CATALOG_FILES.values(), RUNTIME_CATALOG)),
             *sorted(path for path in (output / "catalog_export").rglob("*") if path.is_file())]
    return {path.relative_to(output): path.read_bytes() for path in paths}


def verify_routes(work):
    def field(key):
        return dict(id=key, name=key, area="grid", text="", pawn=[10, 20], polygon=[[0, 0], [20, 0], [20, 40], [0, 40]])

    board = dict(id="grid-board", name="Grid", image="board.png", size=[40, 40], areas={"grid": "Grid"},
                 fields=[field(key) for key in ("a", "b", "c")],
                 links=[dict(start="a", end="b", two_way=True, kind="wrap", roll=1, direction="north"),
                        dict(start="a", end="c", two_way=False, kind="path", roll=2, direction="west")])
    assert migrate_legacy_movement([board])
    assert not migrate_legacy_movement([board])
    assert board["links"][0]["reverse_roll"] == 3
    board["movement"] = {"stay_roll": 4, "choice_roll": 3}
    board["links"][0].update(reverse_roll=6, reverse_direction="east")
    assignments = {key: [dict(mechanic_id="no_effect", trigger="on_enter", parameters={})] for key in ("a", "b", "c")}
    compiler = MatchCatalog(dict(cards=[], boards=[board], assignments=dict(fields=assignments, cards={})))
    a, b, c = compiler.spaces()
    assert a["pawn"] == {"x": 0.25, "y": 0.5} and a["areaName"] == "Grid"
    assert a["links"] == [
        {"destination": "b", "direction": "north", "roll": 1, "kind": "wrap"},
        {"destination": "c", "direction": "west", "roll": 2, "kind": "path"},
    ]
    assert b["links"] == [{"destination": "a", "direction": "east", "roll": 6, "kind": "wrap"}]
    assert a["stayRoll"] == b["stayRoll"] == 4 and a["choiceRoll"] == b["choiceRoll"] == 3
    assert c["links"] == [] and "stayRoll" not in c

    source_boards = json.loads((CATALOG_SOURCE / "boards.json").read_text())
    crypt = next(board for board in source_boards if board["id"] == "krypta_upiorow")
    assignments = {field["id"]: [dict(mechanic_id="no_effect", trigger="on_enter", parameters={})]
                   for field in crypt["fields"]}
    compiler = MatchCatalog(dict(cards=[], boards=[crypt], assignments=dict(fields=assignments, cards={})))
    spaces = compiler.spaces()
    assert not compiler.diagnostics
    expected = {}
    for field in crypt["fields"]:
        identifier = field["id"]
        routes = [link for link in crypt["links"] if link["start"] == identifier]
        assert sorted(link["roll"] for link in routes) == [1, 2, 3, 4]
        assert [link["direction"] for link in sorted(routes, key=lambda route: route["roll"])] == [
            "north", "west", "south", "east",
        ]
        single = [[next(link["end"] for link in routes if link["roll"] == roll)] for roll in range(1, 5)]
        expected[identifier] = [*single, [identifier], sorted(link["end"] for link in routes)]
    assert len(expected) == 28 and any(link["kind"] == "wrap" for link in crypt["links"])
    (work / "crypt_routes.json").write_text(json.dumps(dict(spaces=spaces, expected=expected)), encoding="utf-8")


def run(source, work):
    work.mkdir(parents=True, exist_ok=False)
    database = work / "test.sqlite3"
    if source.is_file():
        with closing(sqlite3.connect(source)) as original, closing(sqlite3.connect(database)) as copy:
            original.backup(copy)
        shutil.copytree(source.with_name(source.name + ".assets"), database.with_name(database.name + ".assets"))
    elif source != DATABASE.resolve():
        raise FileNotFoundError(source)
    output = work / "assets"
    versions = CatalogVersions(database, output)
    handler = ViewerHandler.__new__(ViewerHandler)
    handler.version = 1
    handler.library = Library(versions, 1)
    handler.boards = BoardLibrary(versions, 1)
    handler.versions = versions
    handler.mechanic_directory = BANK

    def review(identifier, old, new):
        handler.library.update_review(dict(id=identifier, previous_status=old, review_status=new))

    def set_rules(identifier, previous, actions):
        handler.update_mechanics(dict(scope="cards", id=identifier, previous=previous, assignments=actions))

    def publish_as(name):
        result = handler.export_version({})
        shutil.copyfile(output / RUNTIME_CATALOG, work / f"{name}.json")
        return result

    baseline = publish_as("initial")
    assert (baseline["cards"], baseline["boards"], baseline["fields"]) == (39, 1, 14)
    assert not any(item["blocking"] for item in baseline["diagnostics"])
    previous_package = snapshot_bytes(output)

    original_boards = versions.read(1, "boards")
    field, neighboring_field = original_boards[0]["fields"][:2]
    invalid_geometry = [
        ({"pawn": [-1, 0]}, "poza planszą"),
        ({"polygon": neighboring_field["polygon"], "pawn": neighboring_field["pawn"]}, "zasłania punkt"),
    ]
    overlapping, message = invalid_geometry[1]
    update = dict(id=field["id"], previous_polygon=field["polygon"], previous_pawn=field["pawn"]) | overlapping
    try:
        handler.boards.update_geometry(update)
    except ValueError as error:
        assert message in str(error), error
    else:
        raise AssertionError("overlapping geometry was saved")
    assert versions.read(1, "boards") == original_boards

    cards = {card["id"]: card for card in versions.read(1, "cards")}
    for item, dependent in ((HELMET, "podstawka.postacie_2.r02_c03"), ("podstawka.wyposazenie.r04_c05", "podstawka.osada")):
        previous = editable_values(cards[item])
        try:
            handler.library.update_details(dict(id=item, previous=previous, values=dict(previous, type="zaklecie")))
        except ValueError as error:
            assert "Karta wyposażenia" in str(error) and dependent in str(error), error
        else:
            raise AssertionError("referenced equipment changed role")

    for field_change, link_change, expected in (
        *((geometry, {}, message) for geometry, message in invalid_geometry),
        ({"area": "unknown_area"}, {}, "obszarze"),
        ({}, {"unknown_setting": True}, "nieznane ustawienia"),
        ({}, {"condition": {"minimum": 1}}, "adnotacja źródłowa"),
    ):
        with versions.edit(1, "boards") as boards:
            boards[0]["fields"][0].update(field_change)
            boards[0]["links"][0].update(link_change)
        try:
            handler.export_version({})
        except ValueError as error:
            assert expected in str(error).lower(), error
        else:
            raise AssertionError("invalid board snapshot was published")
        assert snapshot_bytes(output) == previous_package
        with versions.edit(1, "boards") as boards:
            boards[:] = deepcopy(original_boards)

    previous_helmet = versions.read(1, "assignments")["cards"][HELMET]
    helmet = deepcopy(previous_helmet)
    helmet[0]["branches"][0]["actions"][0]["review_status"] = "pending"
    set_rules(HELMET, previous_helmet, helmet)
    try:
        handler.export_version({})
    except ValueError as error:
        assert "Hełm" in str(error), error
    else:
        raise AssertionError("unapproved nested assignment was published")
    assert snapshot_bytes(output) == previous_package
    set_rules(HELMET, helmet, previous_helmet)

    previous_gold = versions.read(1, "assignments")["cards"][GOLD]
    gold = deepcopy(previous_gold)
    gold[0]["parameters"]["amount"] = 3
    review(GOLD, "approved", "pending")
    set_rules(GOLD, previous_gold, gold)
    review(GOLD, "pending", "approved")

    install = CatalogPublication.install

    def fail_after_retirement(publication, staged, filename, published):
        if filename == RUNTIME_CATALOG:
            raise OSError("injected publication error")
        install(publication, staged, filename, published)

    card = next(card for card in json.loads((output / "cards.json").read_text()) if card["id"] == RETIRED)
    art = output / card["image"]
    import_file = art.with_suffix(art.suffix + ".import")
    import_file.write_text("test import metadata", encoding="utf-8")
    previous_package = snapshot_bytes(output)

    review(RETIRED, "approved", "pending")
    with patch.object(CatalogPublication, "install", autospec=True, side_effect=fail_after_retirement):
        try:
            handler.export_version({})
        except OSError as error:
            assert str(error) == "injected publication error"
        else:
            raise AssertionError("expected installation failure")
    assert snapshot_bytes(output) == previous_package, "rollback must restore every file and removed graphic"

    review(RETIRED, "pending", "approved")
    assert not any(item["blocking"] for item in publish_as("edited")["diagnostics"])
    review(RETIRED, "approved", "pending")
    assert not any(item["blocking"] for item in publish_as("retired")["diagnostics"])
    assert not art.exists() and not import_file.exists()
    assert RETIRED not in (output / "cards.json").read_text() and RETIRED not in (output / RUNTIME_CATALOG).read_text()

    review(WIZARD_ENCOUNTER, "approved", "pending")
    result = handler.export_version({})
    assert any(item["record"] == WIZARD and item["assignment"] == "5 (ignore_encounter)" and
               WIZARD_ENCOUNTER in item["message"] and not item["blocking"] for item in result["diagnostics"])
    package = json.loads((output / RUNTIME_CATALOG).read_text())
    wizard = next(character for character in package["setup"]["characterPool"] if character["characterCard"] == WIZARD)
    assert all(rule["subject"] != WIZARD_ENCOUNTER for rule in wizard["encounterAbilities"])
    review(WIZARD_ENCOUNTER, "pending", "approved")

    approved = deepcopy(previous_helmet)
    unsupported = deepcopy(approved)
    unsupported[0]["condition"]["all"][1]["parameters"]["result"] = "draw"
    set_rules(HELMET, approved, unsupported)
    assert any(item["record"] == HELMET and "1 (roll_dice)" in item["message"] and item["blocking"]
               for item in publish_as("unsupported")["diagnostics"])
    verify_routes(work)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("output", type=Path)
    parser.add_argument("--database", type=Path, default=DATABASE)
    args = parser.parse_args()
    run(args.database.resolve(), args.output.resolve())
    print("CATALOG_EXPORT_CHECKS_OK")
