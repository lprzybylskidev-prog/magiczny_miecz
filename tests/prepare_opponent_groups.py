"""Prepare an isolated editor database with synthetic opponents and equipment."""

import shutil
import sqlite3
import sys
from pathlib import Path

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
        if "opponent_groups" in {column[1] for column in connection.execute("PRAGMA table_info(versions)")}:
            connection.execute("ALTER TABLE versions DROP COLUMN opponent_groups")
        connection.execute("PRAGMA user_version=7")

    versions = CatalogVersions(database, work / "assets")
    with versions.connect() as connection:
        assert connection.execute("PRAGMA user_version").fetchone()[0] == 8
        assert connection.execute("PRAGMA integrity_check").fetchone()[0] == "ok"
        for identifier in (1, other):
            row = versions.row(connection, identifier)
            assert tuple(row[key] for key in ("revision", "cards", "boards", "assignments", "ocr")) == original
            assert versions.read(identifier, "opponent_groups") == {}

    with versions.edit(1, "cards") as cards:
        for identifier, name, template in (
            ("test.enemy_a", "Przeciwnik A", "podstawka.zdarzenia_2.r01_c02"),
            ("test.enemy_b", "Przeciwnik B", "podstawka.zdarzenia_2.r01_c03"),
            ("test.weapon", "Broń próbna", "podstawka.wyposazenie.r03_c04"),
            ("test.victory", "Amulet próbny", "podstawka.wyposazenie.r03_c04"),
        ):
            record = next(card for card in cards if card["id"] == template)
            cards.append(dict(record, id=identifier, name=name, review_status="pending", copies=[]))
    print(f"OPPONENT_GROUP_MIGRATION_OK {other}")


if __name__ == "__main__":
    prepare(Path(sys.argv[1]).resolve())
