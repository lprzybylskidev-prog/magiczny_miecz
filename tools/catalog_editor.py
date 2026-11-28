import json
from pathlib import Path
from threading import Lock

from .assignment_tree import walk_actions
from .board_catalog import validate_field_placement, validate_geometry, validate_links, validate_rings, validate_text
from .card_art import UPLOAD_LIMIT, ArtworkConflict, upload_artwork
from .card_fields import apply_details, editable_values, validate_play_details
from .catalog import CatalogEntry, REVIEW_STATUSES, review_status
from .catalog_previews import field_preview
from .catalog_versions import CatalogVersions
from .mechanic_catalog import require_approved_actions, usable_card
from .opponent_groups import is_enemy_card
from .ocr_service import PROJECT, SCANS, shared_path


OCR_PATHS = ("title", "body", "order", "character_info", "sword", "magic")


class Library:
    kind = "cards"
    mechanic_scope = "cards"

    def __init__(self, versions: CatalogVersions, identifier: int):
        self.versions = versions
        self.identifier = identifier
        self.assets = versions.assets
        self.cache_lock = Lock()
        self.revision = None
        self.entries = []

    def load(self) -> list[dict]:
        with self.cache_lock:
            revision = self.versions.revision(self.identifier)
            if revision != self.revision:
                self.entries = self.versions.read(self.identifier, self.kind)
                self.revision = revision
            return self.entries

    def lookup(self, identifier: str) -> dict:
        for entry in self.load():
            if entry["id"] == identifier:
                return entry
        raise FileNotFoundError(identifier)

    def art_path(self, entry: dict) -> Path:
        path = (self.assets / entry["image"]).resolve()
        if not path.is_relative_to(self.assets):
            raise ValueError("Invalid artwork path.")
        return path

    def source_path(self, entry: dict) -> Path:
        if "source" not in entry:
            raise FileNotFoundError(entry["id"])
        return PROJECT / shared_path(entry["source"]["file"], SCANS)

    def ocr(self, entry: dict) -> dict:
        if "ocr" not in entry:
            return {}
        archive = self.versions.read(self.identifier, "ocr")[self.kind]
        return {
            label: json.loads((self.assets / archive[reference]).read_text(encoding="utf-8"))
            for label, reference in entry["ocr"].items() if label in OCR_PATHS and reference in archive
        }

    def update_details(self, data: dict) -> dict:
        def edit(entry: dict, entries: list, boards: list, assignments: dict) -> None:
            fields = {field["id"] for board in boards for field in board["fields"]}
            if entry["face"] != "awers" or entry["type"] == "pion":
                raise ValueError("Wybierz kartę do edycji.")
            before = editable_values(entry)
            if before != data["previous"]:
                raise EditConflict("Karta została zmieniona. Odśwież widok przed zapisem.")
            entry.setdefault("review_status", review_status(entry))
            was_enemy = is_enemy_card(entry)
            apply_details(entry, data["values"], fields.__contains__)
            lost_status = before["type"] == "kamien" and entry["type"] != "kamien"
            lost_enemy = was_enemy and not is_enemy_card(entry)
            lost_equipment = before["type"] == "wyposazenie" and entry["type"] != "wyposazenie"
            if lost_status or lost_enemy or lost_equipment:
                characters = {card["id"] for card in entries if card["type"] == "postac"}
                for records in assignments.values():
                    for identifier, actions in records.items():
                        for action in walk_actions(actions):
                            mechanic = action["mechanic_id"]
                            params = action["parameters"]
                            if lost_equipment and (mechanic == "shop" and params["item"] == entry["id"] or
                                    mechanic == "select_card" and identifier in characters and
                                    action["trigger"] in {"setup", "on_use"} and params.get("pool") == "available" and
                                    params.get("card") == entry["id"]):
                                raise ValueError(f"Karta wyposażenia jest używana w przypisaniach rekordu {identifier}.")
                            if lost_status and mechanic == "apply_status_card" and params["card"] == entry["id"]:
                                raise ValueError(f"Karta stanu jest używana w przypisaniach rekordu {identifier}.")
                            if lost_enemy and (action.get("opponent") == entry["id"] or
                                    mechanic in {"win_combat", "avoid_combat"} and params["opponent"] == entry["id"]):
                                raise ValueError(f"Karta wroga jest używana w przypisaniach rekordu {identifier}.")
            validate_play_details(entry, fields, complete=review_status(entry) == "approved")
            if entry.get("resolution_order") != before["resolution_order"]:
                entry.pop("resolution_order_source", None)
            if any(entry.get(key) != before[key] for key in ("name", "text")):
                entry["text_status"] = "edited"
            if entry.get("mgr_field_id"):
                entry.pop("mgr_ocr", None)

        return self.change_entry(data["id"], edit, related=("boards", "assignments"))

    def upload(self, identifier: str, role: str, previous, filename: str, payload: bytes) -> list[dict]:
        with self.versions.edit(self.identifier, self.kind) as records:
            entries = {entry["id"]: entry for entry in records}
            changed = upload_artwork(entries, entries[identifier], role, payload, filename, previous, self.assets)
            records[:] = entries.values()
            return changed

    def upload_backs(self, targets: list[dict], filename: str, payload: bytes) -> list[dict]:
        if not isinstance(targets, list) or not 0 < len(targets) <= 2000 or not 0 < len(payload) <= UPLOAD_LIMIT:
            raise ValueError("Wybierz karty i grafikę o rozmiarze do 16 MB.")
        with self.versions.edit(self.identifier, self.kind) as records:
            entries = {entry["id"]: entry for entry in records}
            seen = set()
            for target in targets:
                identifier = target["id"]
                owner = entries[identifier]
                if identifier in seen:
                    raise ValueError("Karta występuje w zaznaczeniu więcej niż raz.")
                seen.add(identifier)
                back = entries.get(owner.get("back_id"))
                if target["back_id"] != owner.get("back_id") or target["previous"] != (back["image"] if back else None):
                    raise ArtworkConflict("Rewersy zostały zmienione. Odśwież widok przed zapisem.")
            prepared = {}
            changed = []
            for target in targets:
                changed.extend(upload_artwork(
                    entries, entries[target["id"]], "back", payload, filename, target["previous"], self.assets, prepared,
                ))
            records[:] = entries.values()
            return changed

    def update_review(self, data: dict) -> dict:
        status = data["review_status"]
        if status not in REVIEW_STATUSES:
            raise ValueError("Nieznany status karty.")

        def edit(entry: dict, _entries: list, assignments: dict, boards: list) -> None:
            if entry["face"] != "awers" or entry["type"] == "pion":
                raise ValueError("Status można zmienić dla karty.")
            current = review_status(entry)
            if current != data["previous_status"] and current != status:
                raise EditConflict("Status został zmieniony. Odśwież widok przed zapisem.")
            if status == "approved":
                fields = {field["id"] for board in boards for field in board["fields"]}
                validate_play_details(entry, fields, complete=True)
                require_approved_actions(entry, assignments[self.mechanic_scope].get(entry["id"], []))
            entry["review_status"] = status

        return self.change_entry(data["id"], edit, related=("assignments", "boards"))

    def change_entry(self, identifier: str, edit, *, related) -> dict:
        with self.versions.edit(self.identifier, self.kind, related=related) as state:
            entries, *dependencies = state
            for entry in entries:
                if entry["id"] != identifier:
                    continue
                edit(entry, entries, *dependencies)
                CatalogEntry.load(entry, self.assets)
                return entry
        raise FileNotFoundError(identifier)


class BoardLibrary(Library):
    kind = "boards"
    mechanic_scope = "fields"

    def lookup_field(self, identifier: str) -> dict:
        for board in self.load():
            for field in board["fields"]:
                if field["id"] == identifier:
                    return field
        raise FileNotFoundError(identifier)

    def preview(self, identifier: str) -> Path:
        board = self.lookup(identifier.split(".", 1)[0])
        field = self.lookup_field(identifier)
        return field_preview(self.art_path(board), board, field)

    def update(self, data: dict) -> dict:
        validate_text(data["name"], data["text"])

        def edit(field: dict, _board: dict) -> dict:
            if field["name"] != data["previous_name"] or field["text"] != data["previous_text"]:
                raise EditConflict("Pole zostało zmienione. Odśwież widok przed zapisem.")
            return dict(field, name=data["name"].strip(), text=data["text"], text_status="edited")

        return self.change_entry(data["id"], edit)

    def update_review(self, data: dict) -> dict:
        status = data["review_status"]
        if status not in REVIEW_STATUSES:
            raise ValueError("Nieznany status pola.")

        def edit(field: dict, board: dict, assignments: dict) -> dict:
            current = field.get("review_status", "pending")
            if current != data["previous_status"] and current != status:
                raise EditConflict("Status został zmieniony. Odśwież widok przed zapisem.")
            if status == "approved":
                validate_text(field["name"], field["text"])
                validate_geometry(field, board["size"])
                validate_field_placement(field, board["fields"])
                require_approved_actions(field, assignments["fields"].get(field["id"], []))
            return dict(field, review_status=status)

        return self.change_entry(data["id"], edit, related=("assignments",))

    def update_geometry(self, data: dict) -> dict:
        def edit(field: dict, board: dict) -> dict:
            if field["polygon"] != data["previous_polygon"] or field["pawn"] != data["previous_pawn"]:
                raise EditConflict("Obrys został zmieniony. Odśwież widok przed zapisem.")
            saved = dict(field, polygon=data["polygon"], pawn=data["pawn"], geometry_edited=True)
            validate_geometry(saved, board["size"])
            validate_field_placement(saved, board["fields"])
            return saved

        return self.change_entry(data["id"], edit)

    def update_rings(self, data: dict) -> dict:
        identifier = data["id"]
        rings = data["rings"]

        def edit(board: dict) -> dict:
            if board.get("rings", []) != data["previous_rings"]:
                raise EditConflict("Kręgi zostały zmienione. Odśwież widok przed zapisem.")
            validate_rings(rings, board["areas"], identifier)
            return dict(board, rings=rings)

        saved = self.change_board(identifier, edit)
        return {"rings": saved["rings"]}

    def update_links(self, data: dict) -> dict:
        identifier = data["id"]
        proposed = data["links"]
        if ("movement" in data) != ("previous_movement" in data):
            raise ValueError("Przy zapisie reguł ruchu podaj poprzednią konfigurację.")

        def incident(link):
            return isinstance(link, dict) and identifier in (link.get("start"), link.get("end"))

        if not isinstance(proposed, list) or not all(incident(link) for link in proposed):
            raise ValueError("Można zapisać tylko trasy wybranego pola.")

        def edit(board: dict) -> dict:
            if not any(field["id"] == identifier for field in board["fields"]):
                raise FileNotFoundError(identifier)
            current = [link for link in board["links"] if incident(link)]
            movement = board.get("movement", {})
            if current != data["previous_links"] or movement != data.get("previous_movement", movement):
                raise EditConflict("Trasy zostały zmienione. Odśwież widok przed zapisem.")
            remaining = iter(proposed)
            links = [next(remaining, None) if incident(link) else link for link in board["links"]]
            links = [link for link in links if link is not None] + list(remaining)
            movement = data.get("movement", movement)
            validate_links(board["fields"], links, movement)
            return dict(board, links=links, movement=movement)

        board = self.change_board(identifier, edit)
        return {"links": board["links"], "movement": board["movement"]}

    def change_entry(self, identifier: str, edit, *, related=()) -> dict:
        def update(board: dict, *dependencies) -> dict:
            fields = board["fields"].copy()
            for index, field in enumerate(fields):
                if field["id"] == identifier:
                    fields[index] = edit(field, board, *dependencies)
                    return dict(board, fields=fields)
            raise FileNotFoundError(identifier)

        board = self.change_board(identifier, update, related=related)
        return next(field for field in board["fields"] if field["id"] == identifier)

    def change_board(self, identifier: str, edit, *, related=()) -> dict:
        board_id = identifier.split(".", 1)[0]
        with self.versions.edit(self.identifier, self.kind, related=related) as state:
            boards, *dependencies = state if related else (state,)
            for index, board in enumerate(boards):
                if board["id"] == board_id:
                    boards[index] = edit(board, *dependencies)
                    return boards[index]
        raise FileNotFoundError(identifier)


class EditConflict(ValueError):
    pass
