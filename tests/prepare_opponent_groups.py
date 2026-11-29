"""Prepare an isolated editor database with synthetic opponents and equipment."""

import json
import shutil
import sqlite3
import sys
from pathlib import Path

from tools.assignment_tree import extract_choice_captions
from tools.board_catalog import add_default_rings
from tools.catalog_versions import CatalogVersions, DATABASE


def prepare(work: Path):
    database = work / "editor.sqlite3"
    work.mkdir(parents=True, exist_ok=True)
    with sqlite3.connect(DATABASE) as source, sqlite3.connect(database) as target:
        source.backup(target)
    shutil.copytree(DATABASE.with_name(DATABASE.name + ".assets"),
                    database.with_name(database.name + ".assets"))
    with sqlite3.connect(database) as connection:
        original = connection.execute(
            "SELECT revision, cards, boards, assignments, ocr FROM versions WHERE id = 1"
        ).fetchone()
        other = connection.execute("""
            INSERT INTO versions (name, created_at, kind, is_main, revision, cards, boards, assignments, ocr)
            SELECT 'Próba wersji', created_at, kind, 0, revision, cards, boards, assignments, ocr FROM versions WHERE id = 1
        """).lastrowid
        columns = {column[1] for column in connection.execute("PRAGMA table_info(versions)")}
        stored_captions = {}
        if "choice_captions" in columns:
            stored_captions = json.loads(connection.execute("SELECT choice_captions FROM versions WHERE id = 1").fetchone()[0])
            connection.execute("UPDATE versions SET choice_captions = ? WHERE id = ?", (json.dumps(stored_captions), other))
        if "opponent_groups" in columns:
            connection.execute("ALTER TABLE versions DROP COLUMN opponent_groups")
        connection.execute("PRAGMA user_version=7")

    versions = CatalogVersions(database, work / "assets")
    with versions.connect() as connection:
        assert connection.execute("PRAGMA user_version").fetchone()[0] == 11
        assert connection.execute("PRAGMA integrity_check").fetchone()[0] == "ok"
        for identifier in (1, other):
            row = versions.row(connection, identifier)
            assert row["ocr"] == original[4]
            previous_boards = json.loads(original[2])
            assert row["revision"] == original[0] + int(add_default_rings(previous_boards))
            for key, previous in (("cards", json.loads(original[1])), ("boards", previous_boards)):
                migrated = json.loads(row[key])
                for entry in migrated:
                    assert entry.pop("uuid")
                    for field in entry.get("fields", []):
                        assert field.pop("uuid")
                for entry in previous:
                    entry.pop("uuid", None)
                    for field in entry.get("fields", []):
                        field.pop("uuid", None)
                assert migrated == previous
            assignments = json.loads(original[3])
            migrated_captions = extract_choice_captions(assignments)
            assert versions.read(identifier, "choice_captions") == (migrated_captions or stored_captions)
            assert versions.read(identifier, "assignments") == assignments
            assert versions.read(identifier, "opponent_groups") == {}

    with versions.edit(1, "cards") as cards:
        for identifier, name, template in (
            ("test.enemy_a", "Przeciwnik A", "podstawka.zdarzenia_2.r01_c02"),
            ("test.enemy_b", "Przeciwnik B", "podstawka.zdarzenia_2.r01_c03"),
            ("test.weapon", "Broń próbna", "podstawka.wyposazenie.r03_c04"),
            ("test.victory", "Amulet próbny", "podstawka.wyposazenie.r03_c04"),
            ("test.optional_victory", "Amulet z wyborem", "podstawka.wyposazenie.r03_c04"),
            ("test.character", "Postać próbna", "podstawka.postacie_1.r01_c01"),
        ):
            record = next(card for card in cards if card["id"] == template)
            created = dict(record, id=identifier, name=name, review_status="pending", copies=[])
            created.pop("uuid")
            cards.append(created)
        marker = next(card for card in cards if card["type"] == "kamien" and card["face"] == "awers")
        for suffix in ("a", "b"):
            created = dict({key: value for key, value in marker.items() if key != "uuid"},
                            id=f"test.status_{suffix}", name=f"Stan próbny {suffix}",
                              review_status="pending", copies=[])
            cards.append(created)
    print(f"OPPONENT_GROUP_MIGRATION_OK {other}")


if __name__ == "__main__":
    prepare(Path(sys.argv[1]).resolve())
