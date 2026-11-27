import fcntl
import hashlib
import json
import logging
import shutil
import sqlite3
from contextlib import closing, contextmanager
from datetime import datetime, timezone
from pathlib import Path
from tempfile import NamedTemporaryFile, TemporaryDirectory, gettempdir

from .catalog import CATALOG_SOURCE, review_status
from .files import file_sha256, write_json
from .mechanic_migration import migrate_assignments
from .match_catalog import MatchCatalog, RUNTIME_CATALOG
from .mechanic_catalog import (
    BANK, MechanicBank, catalog_entries, migrate_action_statuses, read_json, require_approved_actions,
    review_catalog, usable_card,
)
from .ocr_service import PROJECT, WORK, shared_path

DATABASE = WORK / "catalog" / "versions.sqlite3"
GAME_ASSETS = PROJECT / "game/assets"
CATALOG_FILES = {"cards": "cards.json", "boards": "boards.json", "assignments": "mechanic_assignments.json"}
PUBLISHED_ART = "catalog_export"
LOGGER = logging.getLogger(__name__)


def empty_assignments() -> dict:
    return {"cards": {}, "fields": {}}


def encode(value) -> str:
    return json.dumps(value, ensure_ascii=False, separators=(",", ":"))


def copy_asset(source: Path, target: Path) -> None:
    if target.is_file():
        return
    target.parent.mkdir(parents=True, exist_ok=True)
    with NamedTemporaryFile(dir=target.parent, delete=False) as output:
        temporary = Path(output.name)
        try:
            with source.open("rb") as input_file:
                shutil.copyfileobj(input_file, output)
            output.close()
            temporary.chmod(0o644)
            temporary.replace(target)
        finally:
            temporary.unlink(missing_ok=True)


class CatalogVersions:
    def __init__(self, database: Path, game_assets: Path = GAME_ASSETS, *, seed_assets: Path = CATALOG_SOURCE):
        self.database = database.resolve()
        self.assets = self.database.with_name(self.database.name + ".assets")
        self.game_assets = game_assets.resolve()
        self.seed_assets = seed_assets.resolve()
        self.database.parent.mkdir(parents=True, exist_ok=True)
        with self.write() as connection:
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
                    ocr TEXT NOT NULL
                )
            """)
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
        snapshot["assignments"] = migrate_action_statuses(snapshot["assignments"])
        migrate_assignments(snapshot["assignments"], snapshot["cards"])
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
            INSERT INTO versions (name, created_at, kind, is_main, cards, boards, assignments, ocr)
            VALUES (?, ?, ?, ?, ?, ?, ?, ?)
        """, (name, datetime.now(timezone.utc).isoformat(), kind, main,
              *(encode(snapshot[key]) for key in CATALOG_FILES), encode(archive)))
        return result.lastrowid

    def baseline(self, kind: str) -> tuple[list, int | None]:
        with self.connect() as connection:
            row = connection.execute("""
                SELECT id, cards, boards FROM versions
                WHERE kind IN (?, 'initial') ORDER BY id DESC LIMIT 1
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
            snapshot = {kind: records, other: companion_records, "assignments": empty_assignments()}
            return self.insert(connection, name, kind, snapshot, {kind: ocr, other: companion_ocr})

    def list(self) -> list[dict]:
        with self.connect() as connection:
            rows = connection.execute("""
                SELECT id, name, created_at, kind, is_main FROM versions ORDER BY id DESC
            """)
            return [dict(row) for row in rows]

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
        if key not in (*CATALOG_FILES, "ocr"):
            raise ValueError("Nieznana część katalogu.")
        with self.connect() as connection:
            row = connection.execute(f"SELECT {key} FROM versions WHERE id = ?", (identifier,)).fetchone()
            if row is None:
                raise FileNotFoundError("Wersja katalogu już nie istnieje.")
            return json.loads(row[key])

    @contextmanager
    def edit(self, identifier: int, key: str):
        if key not in CATALOG_FILES:
            raise ValueError("Nieznana część katalogu.")
        with self.write() as connection:
            payload = json.loads(self.row(connection, identifier)[key])
            yield payload
            connection.execute(f"UPDATE versions SET {key} = ?, revision = revision + 1 WHERE id = ?",
                               (encode(payload), identifier))

    def snapshot(self, identifier: int) -> dict:
        with self.connect() as connection:
            row = self.row(connection, identifier)
            return {key: json.loads(row[key]) for key in CATALOG_FILES}

    @staticmethod
    def validate_rules(snapshot: dict, mechanics: Path) -> dict:
        catalogs = catalog_entries(snapshot["cards"], snapshot["boards"])
        bank = MechanicBank.load(mechanics, catalogs)
        return review_catalog(bank, snapshot["assignments"], catalogs)

    @contextmanager
    def publication_lock(self):
        key = hashlib.sha256(str(self.game_assets).encode()).hexdigest()
        path = Path(gettempdir()) / f"magiczny_miecz_catalog_{key}.lock"
        with path.open("a") as lock:
            fcntl.flock(lock, fcntl.LOCK_EX)
            yield

    def export(self, identifier: int, mechanics: Path) -> dict:
        with self.publication_lock(), self.write() as connection:
            row = self.row(connection, identifier)
            snapshot = {key: json.loads(row[key]) for key in CATALOG_FILES}
            self.validate_rules(snapshot, mechanics)
            source_card_ids = {card["id"] for card in snapshot["cards"]}
            snapshot, counts = self.ready_entries(snapshot)
            self.game_assets.mkdir(parents=True, exist_ok=True)
            with TemporaryDirectory(dir=self.game_assets, prefix=".catalog-export-") as directory:
                staged = Path(directory)
                backups = staged / "previous"
                backups.mkdir()
                artwork = set()
                old_artwork = set()
                for kind in ("cards", "boards"):
                    old_artwork.update(self.exported_artwork(self.game_assets / CATALOG_FILES[kind]).values())
                    images = self.publish_artwork(kind, snapshot[kind], staged=staged)
                    for entry in snapshot[kind]:
                        entry["image"] = images[entry["id"]]
                    artwork.update(images.values())
                runtime = MatchCatalog(snapshot, source_card_ids=source_card_ids).compile(identifier, row["revision"])
                exports = {filename: snapshot[key] for key, filename in CATALOG_FILES.items()}
                exports[RUNTIME_CATALOG] = runtime
                for filename, value in exports.items():
                    current = self.game_assets / filename
                    if current.is_file():
                        shutil.copyfile(current, backups / filename)
                    write_json(staged / filename, value)
                published = []
                removed = []
                try:
                    for filename in sorted(artwork):
                        if (staged / filename).is_file():
                            self.install(staged, filename, published)
                    for filename in CATALOG_FILES.values():
                        self.install(staged, filename, published)
                    for filename in sorted(old_artwork - artwork):
                        path = Path(filename)
                        if path.parent != Path(PUBLISHED_ART) or path.suffix not in {".png", ".jpg"}:
                            continue
                        for retired in (path, path.with_suffix(path.suffix + ".import")):
                            if (self.game_assets / retired).is_file():
                                (backups / retired).parent.mkdir(exist_ok=True)
                                (self.game_assets / retired).replace(backups / retired)
                                removed.append(retired)
                    self.install(staged, RUNTIME_CATALOG, published)
                except OSError:
                    for filename in reversed(removed):
                        (backups / filename).replace(self.game_assets / filename)
                    for filename in reversed(published):
                        backup = backups / filename
                        if backup.is_file():
                            backup.replace(self.game_assets / filename)
                        else:
                            (self.game_assets / filename).unlink()
                    raise
        return {"id": identifier, **counts, "diagnostics": runtime["diagnostics"]}

    def install(self, staged: Path, filename: str, published: list) -> None:
        target = self.game_assets / filename
        target.parent.mkdir(parents=True, exist_ok=True)
        (staged / filename).replace(target)
        published.append(filename)

    @staticmethod
    def ready_entries(snapshot: dict) -> tuple[dict, dict]:
        fronts = [card for card in snapshot["cards"] if usable_card(card) and review_status(card) == "approved"]
        card_ids = {card["id"] for card in fronts}
        related = {record[key] for record in fronts for key in ("back_id", "pawn_id") if record.get(key)}
        pawn_backs = {card["back_id"] for card in snapshot["cards"]
                      if card["id"] in related and card.get("back_id")}
        published_cards = card_ids | related | pawn_backs
        cards = [card for card in snapshot["cards"] if card["id"] in published_cards]

        boards = []
        fields = []
        for board in snapshot["boards"]:
            approved = [field for field in board["fields"] if field.get("review_status") == "approved"]
            if approved:
                field_ids = {field["id"] for field in approved}
                links = [link for link in board["links"] if {link["start"], link["end"]} <= field_ids]
                boards.append(dict(board, fields=approved, links=links))
                fields.extend(approved)

        assignments = empty_assignments()
        for scope, entries in (("cards", fronts), ("fields", fields)):
            stored = snapshot["assignments"][scope]
            for entry in entries:
                identifier = entry["id"]
                require_approved_actions(entry, stored.get(identifier, []))
                if identifier in stored:
                    assignments[scope][identifier] = stored[identifier]
        return dict(cards=cards, boards=boards, assignments=assignments), dict(
            cards=len(fronts), boards=len(boards), fields=len(fields),
        )

    def publish_artwork(self, kind: str, entries, *, staged: Path) -> dict[str, str]:
        original = self.exported_artwork(self.seed_assets / CATALOG_FILES[kind])
        published = {}
        for entry in entries:
            source = self.assets / entry["image"]
            if initial := original.get(entry["id"]):
                path = (self.game_assets / initial).resolve()
                if path.is_relative_to(self.game_assets) and path.is_file() and file_sha256(path) == source.stem:
                    published[entry["id"]] = initial
                    continue
            name = Path(PUBLISHED_ART) / source.name
            if not (self.game_assets / name).is_file():
                copy_asset(source, staged / name)
            published[entry["id"]] = name.as_posix()
        return published

    @staticmethod
    def exported_artwork(path: Path) -> dict:
        try:
            records = read_json(path)
        except (FileNotFoundError, ValueError):
            return {}
        if not isinstance(records, list):
            return {}
        return {record["id"]: record["image"] for record in records if isinstance(record, dict)
                and isinstance(record.get("id"), str) and isinstance(record.get("image"), str)}
