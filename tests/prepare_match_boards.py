"""Publish a disposable two-board catalog via the same editor services as the game."""
import shutil
import sqlite3
import sys
from pathlib import Path

from tools.card_fields import editable_values
from tools.catalog_editor import BoardLibrary, Library
from tools.catalog_versions import CatalogVersions, DATABASE
from tools.mechanic_catalog import BANK


def prepare(output: Path) -> None:
    output.mkdir(parents=True)
    database = output / "editor.sqlite3"
    with sqlite3.connect(f"file:{DATABASE}?mode=ro", uri=True) as original, sqlite3.connect(database) as target:
        original.backup(target)
    shutil.copytree(DATABASE.with_name(DATABASE.name + ".assets"), database.with_name(database.name + ".assets"))
    versions = CatalogVersions(database, output / "assets")
    boards = BoardLibrary(versions, 1)
    cards = Library(versions, 1)
    addition = next(board for board in boards.load() if not board["rings"] and board["fields"])
    home = next(board for board in boards.load() if board["rings"])
    field = addition["fields"][0]
    identifier = field["id"]

    # The extra board is for exercising the view. Replace its first field's behavior on the copy.
    with versions.edit(1, "assignments") as assignments:
        assignments["fields"][identifier] = [
            dict(mechanic_id="no_effect", parameters={}, review_status="approved", trigger="on_enter")
        ]
        for entry in home["fields"]:
            if entry.get("review_status") == "approved":
                assignments["fields"][entry["id"]] = [
                    dict(mechanic_id="relocate", parameters=dict(destination=identifier, target="self", arrival="end_turn"),
                         review_status="approved", trigger="on_enter")
                ]

    boards.update(dict(id=identifier, name=field["name"], text="Pole dodatkowej planszy w próbie 5B.",
                       previous_name=field["name"], previous_text=field["text"]))
    boards.update_review(dict(id=identifier, previous_status=field.get("review_status", "pending"), review_status="approved"))
    pool = [card for card in cards.load() if card["type"] == "postac" and card.get("review_status") == "approved"]
    with versions.edit(1, "assignments") as assignments:
        for card in pool[:2]:
            assignments["cards"].pop(card["id"], None)
    card = pool[0]
    previous = editable_values(card)
    cards.update_details(dict(id=card["id"], previous=previous, values=dict(previous, mgr_field_id=identifier)))
    result = versions.export(1, BANK)
    assert result["boards"] == 2 and not any(entry["blocking"] for entry in result["diagnostics"])
    print("MATCH_MULTI_BOARD_PUBLICATION_OK")


if __name__ == "__main__":
    prepare(Path(sys.argv[1]))
