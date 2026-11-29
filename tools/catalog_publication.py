import fcntl
import hashlib
import shutil
from contextlib import contextmanager
from pathlib import Path
from tempfile import TemporaryDirectory, gettempdir

from .assignment_tree import walk_actions
from .catalog import review_status, validate_entries
from .card_fields import validate_play_details
from .board_catalog import validate_geometry, validate_text
from .files import copy_asset, file_sha256, write_json
from .match_catalog import MatchCatalog, RUNTIME_CATALOG
from .mechanic_catalog import read_json, require_approved_actions, usable_card


CATALOG_FILES = {"cards": "cards.json", "boards": "boards.json", "assignments": "mechanic_assignments.json"}
PUBLISHED_ART = "catalog_export"

def empty_assignments() -> dict:
    return {"cards": {}, "fields": {}}


class CatalogPublication:
    def __init__(self, game_assets: Path, seed_assets: Path, assets: Path):
        self.game_assets = game_assets
        self.seed_assets = seed_assets
        self.assets = assets

    @contextmanager
    def lock(self):
        key = hashlib.sha256(str(self.game_assets).encode()).hexdigest()
        path = Path(gettempdir()) / f"magiczny_miecz_catalog_{key}.lock"
        with path.open("a") as lock:
            fcntl.flock(lock, fcntl.LOCK_EX)
            yield

    def publish(self, snapshot: dict, identifier: int, revision: int, bank) -> dict:
        source_card_ids = {card["id"] for card in snapshot["cards"]}
        snapshot, counts = self.ready_entries(snapshot)
        if snapshot["cards"]:
            validate_entries(snapshot["cards"], self.assets)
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
            runtime = MatchCatalog(snapshot, source_card_ids=source_card_ids).compile(identifier, revision)
            runtime["definitionUuids"] = {
                "mechanics": {key: value["uuid"] for key, value in bank.definitions.items()},
                "conditions": {key: value["uuid"] for key, value in bank.conditions.items()},
                "opponentGroups": {key: group["uuid"] for key, group in snapshot["opponent_groups"].items()},
            }
            runtime["choiceCaptions"] = self.choice_captions(snapshot["assignments"], snapshot["choice_captions"])
            exports = {filename: snapshot[key] for key, filename in CATALOG_FILES.items()}
            exports[RUNTIME_CATALOG] = runtime
            for filename, value in exports.items():
                current = self.game_assets / filename
                if current.is_file():
                    shutil.copyfile(current, backups / filename)
                write_json(staged / filename, value)
            self.commit(staged, backups, artwork, old_artwork)
        return {"id": identifier, **counts, "diagnostics": runtime["diagnostics"]}

    @staticmethod
    def choice_captions(assignments, stored):
        captions = {}
        for records in assignments.values():
            for record, actions in records.items():
                for action in walk_actions(actions):
                    for branch in action.get("branches", []):
                        identifier = branch.get("id")
                        if identifier in stored.get(record, {}):
                            captions.setdefault(record, {})[identifier] = stored[record][identifier]
        return captions

    def commit(self, staged, backups, artwork, old_artwork):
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

    @staticmethod
    def ready_entries(snapshot: dict) -> tuple[dict, dict]:
        fronts = [card for card in snapshot["cards"] if usable_card(card) and review_status(card) == "approved"]
        all_fields = {field["id"] for board in snapshot["boards"] for field in board["fields"]}
        for card in fronts:
            validate_play_details(card, all_fields, complete=True)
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
                for field in approved:
                    try:
                        validate_text(field["name"], field["text"])
                        validate_geometry(field, board["size"])
                    except ValueError as error:
                        raise ValueError(f"{field['id']} · {error}") from error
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
        return dict(cards=cards, boards=boards, assignments=assignments,
                    opponent_groups=snapshot.get("opponent_groups", {}),
                    choice_captions=snapshot.get("choice_captions", {})), dict(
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

    def install(self, staged: Path, filename: str, published: list) -> None:
        target = self.game_assets / filename
        target.parent.mkdir(parents=True, exist_ok=True)
        (staged / filename).replace(target)
        published.append(filename)
