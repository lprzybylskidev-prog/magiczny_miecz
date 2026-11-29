import json
import logging
import shutil
import sqlite3
from contextlib import closing, contextmanager
from datetime import datetime, timezone
from pathlib import Path

from .assignment_tree import extract_choice_captions, migrate_choice_branches, migrate_linear_groups
from .board_catalog import add_default_rings, validate_board_snapshot
from .board_routes import migrate_legacy_movement
from .catalog import CATALOG_SOURCE
from .catalog_identity import assign_group_ids, definition_index, register_sources
from .files import copy_asset, file_sha256
from .mechanic_migration import migrate_assignments
from .catalog_publication import CATALOG_FILES, CatalogPublication, empty_assignments
from .mechanic_catalog import (
    BANK, MechanicBank, catalog_entries, migrate_action_statuses, read_json,
    review_catalog, validate_status_dependencies,
)
from .opponent_groups import group_references, validate_groups
from .ocr_service import PROJECT, WORK, shared_path
from .roll_tables import migrate_implicit_roll_outcomes

DATABASE = WORK / "catalog" / "versions.sqlite3"
GAME_ASSETS = PROJECT / "game/assets"
LOGGER = logging.getLogger(__name__)
CATALOG_KEYS = (*CATALOG_FILES, "opponent_groups", "choice_captions")


def encode(value) -> str:
    return json.dumps(value, ensure_ascii=False, separators=(",", ":"))


class CatalogVersions:
    def __init__(self, database: Path, game_assets: Path = GAME_ASSETS, *, seed_assets: Path = CATALOG_SOURCE):
        self.database = database.resolve()
        self.assets = self.database.with_name(self.database.name + ".assets")
        self.game_assets = game_assets.resolve()
        self.seed_assets = seed_assets.resolve()
        self.database.parent.mkdir(parents=True, exist_ok=True)
        with self.write() as connection:
            if connection.execute("PRAGMA user_version").fetchone()[0] > 11:
                raise ValueError("Katalog pochodzi z nowszej wersji edytora.")
            connection.execute("""
                CREATE TABLE IF NOT EXISTS versions (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    name TEXT NOT NULL,
                    created_at TEXT NOT NULL,
                    kind TEXT NOT NULL CHECK (kind IN ('initial', 'cards', 'boards')),
                    is_main INTEGER NOT NULL CHECK (is_main IN (0, 1)),
                    revision INTEGER NOT NULL DEFAULT 0,
                    cards TEXT NOT NULL,
                    boards TEXT NOT NULL,
                    assignments TEXT NOT NULL,
                    opponent_groups TEXT NOT NULL DEFAULT '{}',
                    choice_captions TEXT NOT NULL DEFAULT '{}',
                    copied_from INTEGER,
                    ocr TEXT NOT NULL
                )
            """)
            columns = {column["name"] for column in connection.execute("PRAGMA table_info(versions)")}
            for column in ("opponent_groups", "choice_captions"):
                if column not in columns:
                    connection.execute(f"ALTER TABLE versions ADD COLUMN {column} TEXT NOT NULL DEFAULT '{{}}'")
            if "copied_from" not in columns:
                connection.execute("ALTER TABLE versions ADD COLUMN copied_from INTEGER")
            if not connection.execute("SELECT 1 FROM sqlite_sequence WHERE name = 'versions'").fetchone():
                self.seed(connection)
            else:
                self.remove_card_rule_links(connection)

            if connection.execute("PRAGMA user_version").fetchone()[0] < 3:
                for row in connection.execute("SELECT id, assignments, cards FROM versions").fetchall():
                    assignments = json.loads(row["assignments"])
                    if migrate_assignments(assignments, json.loads(row["cards"])):
                        connection.execute("UPDATE versions SET assignments=?, revision=revision+1 WHERE id=?",
                                           (encode(assignments), row["id"]))
                connection.execute("PRAGMA user_version=3")

            if connection.execute("PRAGMA user_version").fetchone()[0] < 4:
                for row in connection.execute("SELECT id, boards FROM versions").fetchall():
                    boards = json.loads(row["boards"])
                    if migrate_legacy_movement(boards):
                        connection.execute("UPDATE versions SET boards=?, revision=revision+1 WHERE id=?",
                                           (encode(boards), row["id"]))
                connection.execute("PRAGMA user_version=4")
            if connection.execute("PRAGMA user_version").fetchone()[0] < 5:
                for row in connection.execute("SELECT id, assignments FROM versions").fetchall():
                    assignments = json.loads(row["assignments"])
                    if migrate_implicit_roll_outcomes(assignments):
                        connection.execute("UPDATE versions SET assignments=?, revision=revision+1 WHERE id=?",
                                           (encode(assignments), row["id"]))
                connection.execute("PRAGMA user_version=5")
            if connection.execute("PRAGMA user_version").fetchone()[0] < 6:
                for row in connection.execute("SELECT id, assignments FROM versions").fetchall():
                    assignments = json.loads(row["assignments"])
                    if migrate_linear_groups(assignments):
                        connection.execute("UPDATE versions SET assignments=?, revision=revision+1 WHERE id=?",
                                           (encode(assignments), row["id"]))
                connection.execute("PRAGMA user_version=6")
            if connection.execute("PRAGMA user_version").fetchone()[0] < 7:
                for row in connection.execute("SELECT id, assignments FROM versions").fetchall():
                    assignments = json.loads(row["assignments"])
                    if migrate_choice_branches(assignments):
                        connection.execute("UPDATE versions SET assignments=?, revision=revision+1 WHERE id=?",
                                           (encode(assignments), row["id"]))
                connection.execute("PRAGMA user_version=7")
            if connection.execute("PRAGMA user_version").fetchone()[0] < 9:
                for row in connection.execute("SELECT id, assignments FROM versions").fetchall():
                    assignments = json.loads(row["assignments"])
                    if captions := extract_choice_captions(assignments):
                        connection.execute("UPDATE versions SET assignments=?, choice_captions=? WHERE id=?",
                                           (encode(assignments), encode(captions), row["id"]))
                connection.execute("PRAGMA user_version=9")

            if connection.execute("PRAGMA user_version").fetchone()[0] < 10:
                for row in connection.execute("SELECT id, boards FROM versions").fetchall():
                    boards = json.loads(row["boards"])
                    if add_default_rings(boards):
                        connection.execute("UPDATE versions SET boards=?, revision=revision+1 WHERE id=?",
                                           (encode(boards), row["id"]))
                connection.execute("PRAGMA user_version=10")

            if connection.execute("PRAGMA user_version").fetchone()[0] < 11:
                connection.execute("""
                    CREATE TABLE IF NOT EXISTS definition_ids (
                        kind TEXT NOT NULL,
                        source_id TEXT NOT NULL,
                        uuid TEXT NOT NULL UNIQUE,
                        PRIMARY KEY (kind, source_id)
                    )
                """)
                snapshots = [
                    (row["id"], row["copied_from"],
                     {key: json.loads(row[key]) for key in ("cards", "boards", "opponent_groups")})
                    for row in connection.execute(
                        "SELECT id, copied_from, cards, boards, opponent_groups FROM versions ORDER BY id")
                ]
                for _, _, snapshot in snapshots:
                    register_sources(connection, snapshot, existing_only=True)
                groups_by_version = {}
                for identifier, parent, snapshot in snapshots:
                    register_sources(connection, snapshot)
                    groups = snapshot["opponent_groups"]
                    origin = parent if parent is not None and parent not in groups_by_version else identifier
                    assign_group_ids(groups, groups_by_version.get(parent, {}), migration_origin=origin)
                    groups_by_version[identifier] = groups
                    definition_index(snapshot)
                    connection.execute("UPDATE versions SET cards=?, boards=?, opponent_groups=? WHERE id=?",
                                       (*(encode(snapshot[key]) for key in ("cards", "boards", "opponent_groups")),
                                        identifier))
                connection.execute("PRAGMA user_version=11")

    @staticmethod
    def remove_card_rule_links(connection) -> None:
        rows = connection.execute("""
            SELECT id, cards, ocr FROM versions
            WHERE EXISTS (
                SELECT 1 FROM json_each(versions.cards) AS card
                WHERE json_type(card.value, '$.rules') IS NOT NULL
            )
        """).fetchall()
        for row in rows:
            cards = json.loads(row["cards"])
            archive = json.loads(row["ocr"])
            rule_ocr = set()
            card_ocr = set()
            for card in cards:
                rule_ocr.update(rule.get("ocr") for rule in card.pop("rules", []) or [])
                card_ocr.update(card.get("ocr", {}).values())
            for reference in rule_ocr - card_ocr:
                archive["cards"].pop(reference, None)
            connection.execute("""
                UPDATE versions SET cards = ?, ocr = ?, revision = revision + 1 WHERE id = ?
            """, (encode(cards), encode(archive), row["id"]))

    @contextmanager
    def connect(self):
        with closing(sqlite3.connect(self.database, timeout=30)) as connection:
            connection.row_factory = sqlite3.Row
            yield connection

    @contextmanager
    def write(self):
        with self.connect() as connection, connection:
            connection.execute("BEGIN IMMEDIATE")
            yield connection

    @staticmethod
    def row(connection, identifier: int) -> sqlite3.Row:
        row = connection.execute("SELECT * FROM versions WHERE id = ?", (identifier,)).fetchone()
        if row is None:
            raise FileNotFoundError("Wersja katalogu już nie istnieje.")
        return row

    def seed(self, connection) -> None:
        snapshot = {}
        for kind, default in (("cards", []), ("boards", []), ("assignments", empty_assignments())):
            path = self.seed_assets / CATALOG_FILES[kind]
            snapshot[kind] = read_json(path) if path.is_file() else default
        groups = self.seed_assets / "opponent_groups.json"
        snapshot["opponent_groups"] = read_json(groups) if groups.is_file() else {}
        snapshot["assignments"] = migrate_action_statuses(snapshot["assignments"])
        migrate_assignments(snapshot["assignments"], snapshot["cards"])
        migrate_legacy_movement(snapshot["boards"])
        migrate_implicit_roll_outcomes(snapshot["assignments"])
        migrate_linear_groups(snapshot["assignments"])
        migrate_choice_branches(snapshot["assignments"])
        snapshot["choice_captions"] = extract_choice_captions(snapshot["assignments"])
        self.validate_rules(snapshot, BANK)
        archive = {}
        for kind in ("cards", "boards"):
            snapshot[kind], archive[kind] = self.archive(kind, snapshot[kind], self.seed_assets)
        self.insert(connection, "Katalog początkowy", "initial", snapshot, archive, main=True)

    def archive(self, kind: str, entries: list, source_assets: Path) -> tuple[list, dict]:
        archive = {}
        records = []
        for entry in entries:
            source = (source_assets / entry["image"]).resolve()
            if not source.is_relative_to(source_assets.resolve()):
                raise ValueError("Nieprawidłowa ścieżka grafiki katalogu.")
            path = self.store_file(source, "catalog_art")
            archived = dict(entry, image=path)
            if kind == "cards":
                archived.pop("rules", None)
            records.append(archived)
            for record in (archived, *archived.get("fields", [])):
                references = [*record.get("ocr", {}).values(), *(rule.get("ocr") for rule in record.get("rules", []))]
                for reference in references:
                    if not reference or reference in archive:
                        continue
                    original = PROJECT / shared_path(reference, WORK)
                    if original.is_file():
                        archive[reference] = self.store_file(original, "catalog_ocr")
        return records, archive

    def store_file(self, source: Path, folder: str) -> str:
        name = Path(folder) / (file_sha256(source) + source.suffix.lower())
        copy_asset(source, self.assets / name)
        return name.as_posix()

    @staticmethod
    def insert(connection, name: str, kind: str, snapshot: dict, archive: dict, *, main: bool = False) -> int:
        result = connection.execute("""
            INSERT INTO versions (name, created_at, kind, is_main, cards, boards, assignments, opponent_groups, choice_captions, ocr)
            VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
        """, (name, datetime.now(timezone.utc).isoformat(), kind, main,
              *(encode(snapshot[key]) for key in CATALOG_KEYS), encode(archive)))
        return result.lastrowid

    def baseline(self, kind: str) -> tuple[list, int | None]:
        with self.connect() as connection:
            row = connection.execute("""
                SELECT id, cards, boards FROM versions
                WHERE kind IN (?, 'initial') AND copied_from IS NULL ORDER BY id DESC LIMIT 1
            """, (kind,)).fetchone()
        return (json.loads(row[kind]), row["id"]) if row else ([], None)

    def add_import(self, kind: str, entries: list, source_assets: Path, companion: tuple[list, int | None]) -> int:
        other = "boards" if kind == "cards" else "cards"
        companion_records, companion_id = companion
        name = "Import kart" if kind == "cards" else "Import plansz"
        with self.write() as connection:
            companion_ocr = json.loads(self.row(connection, companion_id)["ocr"])[other] if companion_id else {}
            if any(not (self.assets / record["image"]).is_file() for record in companion_records):
                raise ValueError("Grafiki katalogu powiązanego zmieniły się podczas importu. Ponów import.")
            records, ocr = self.archive(kind, entries, source_assets)
            snapshot = {kind: records, other: companion_records, "assignments": empty_assignments(),
                        "opponent_groups": {}, "choice_captions": {}}
            register_sources(connection, snapshot)
            definition_index(snapshot)
            return self.insert(connection, name, kind, snapshot, {kind: ocr, other: companion_ocr})

    def list(self) -> list[dict]:
        with self.connect() as connection:
            rows = connection.execute("""
                SELECT id, name, created_at, kind, is_main FROM versions ORDER BY id DESC
            """)
            return [dict(row) for row in rows]

    def copy(self, identifier: int) -> int:
        with self.write() as connection:
            self.row(connection, identifier)
            copy = connection.execute("""
                INSERT INTO versions (name, created_at, kind, is_main, cards, boards, assignments,
                                      opponent_groups, choice_captions, ocr, copied_from)
                SELECT 'Kopia · ' || name, ?, kind, 0, cards, boards, assignments,
                       opponent_groups, choice_captions, ocr, id FROM versions WHERE id = ?
            """, (datetime.now(timezone.utc).isoformat(), identifier))
            return copy.lastrowid

    def set_main(self, identifier: int, main: bool) -> None:
        if type(main) is not bool:
            raise ValueError("Wybierz, czy wersja ma być główna.")
        with self.write() as connection:
            self.row(connection, identifier)
            connection.execute("UPDATE versions SET is_main = ? WHERE id = ?", (main, identifier))

    def delete(self, identifier: int) -> None:
        with self.write() as connection:
            if self.row(connection, identifier)["is_main"]:
                raise ValueError("Zdejmij oznaczenie głównej wersji przed usunięciem.")
            connection.execute("DELETE FROM versions WHERE id = ?", (identifier,))
        try:
            self.prune_assets()
        except sqlite3.Error:
            LOGGER.warning("Could not prune unused catalog assets", exc_info=True)

    def prune_assets(self) -> None:
        with self.write() as connection:
            references = set()
            for row in connection.execute("SELECT cards, boards, ocr FROM versions"):
                for kind in ("cards", "boards"):
                    references.update(entry["image"] for entry in json.loads(row[kind]))
                for archive in json.loads(row["ocr"]).values():
                    references.update(archive.values())
            for folder in ("catalog_art", "catalog_ocr"):
                for path in (self.assets / folder).glob("*"):
                    if path.relative_to(self.assets).as_posix() not in references:
                        try:
                            path.unlink()
                        except OSError:
                            LOGGER.warning("Could not remove unused catalog file %s", path, exc_info=True)

    def revision(self, identifier: int) -> int:
        with self.connect() as connection:
            row = connection.execute("SELECT revision FROM versions WHERE id = ?", (identifier,)).fetchone()
            if row is None:
                raise FileNotFoundError("Wersja katalogu już nie istnieje.")
            return row["revision"]

    def read(self, identifier: int, key: str):
        if key not in (*CATALOG_KEYS, "ocr"):
            raise ValueError("Nieznana część katalogu.")
        with self.connect() as connection:
            row = connection.execute(f"SELECT {key} FROM versions WHERE id = ?", (identifier,)).fetchone()
            if row is None:
                raise FileNotFoundError("Wersja katalogu już nie istnieje.")
            return json.loads(row[key])

    @contextmanager
    def edit(self, identifier: int, key: str, *, related=()):
        if key not in CATALOG_KEYS or any(part not in CATALOG_KEYS for part in related):
            raise ValueError("Nieznana część katalogu.")
        with self.write() as connection:
            row = self.row(connection, identifier)
            payload = json.loads(row[key])
            yield (payload, *(json.loads(row[part]) for part in related)) if related else payload
            if key in ("cards", "boards", "opponent_groups"):
                identity = {part: payload if part == key else json.loads(row[part])
                            for part in ("cards", "boards", "opponent_groups")}
                if key != "opponent_groups":
                    register_sources(connection, identity)
                definition_index(identity)
                if key == "cards":
                    validate_groups(identity["opponent_groups"], payload)
            connection.execute(f"UPDATE versions SET {key} = ?, revision = revision + 1 WHERE id = ?",
                               (encode(payload), identifier))

    def snapshot(self, identifier: int) -> dict:
        with self.connect() as connection:
            row = self.row(connection, identifier)
            return {key: json.loads(row[key]) for key in CATALOG_KEYS}

    @staticmethod
    def validate_rules(snapshot: dict, mechanics: Path) -> dict:
        validate_board_snapshot(snapshot["boards"])
        groups = snapshot.get("opponent_groups", {})
        validate_groups(groups, snapshot["cards"])
        for group, record, assignment in group_references(snapshot["assignments"]):
            if group not in groups:
                raise ValueError(f"{record} · {assignment} · Nieznana grupa {group}.")
        catalogs = catalog_entries(snapshot["cards"], snapshot["boards"], groups)
        bank = MechanicBank.load(mechanics, catalogs)
        report = review_catalog(bank, snapshot["assignments"], catalogs)
        validate_status_dependencies(snapshot["assignments"])
        return report

    def export(self, identifier: int, mechanics: Path) -> dict:
        publisher = CatalogPublication(self.game_assets, self.seed_assets, self.assets)
        with publisher.lock(), self.write() as connection:
            row = self.row(connection, identifier)
            snapshot = {key: json.loads(row[key]) for key in CATALOG_KEYS}
            self.validate_rules(snapshot, mechanics)
            bank = MechanicBank.load(mechanics, catalog_entries(
                snapshot["cards"], snapshot["boards"], snapshot["opponent_groups"]))
            definition_index(snapshot, bank)
            return publisher.publish(snapshot, identifier, row["revision"], bank)
