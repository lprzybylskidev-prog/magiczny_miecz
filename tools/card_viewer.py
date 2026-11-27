import hashlib
import json
import mimetypes
import sqlite3
import subprocess
from email import policy
from email.parser import BytesParser
from functools import lru_cache
from http import HTTPStatus
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from tempfile import TemporaryDirectory
from threading import Lock
from urllib.parse import parse_qs, urlsplit

from PIL import Image, ImageDraw

from .board_catalog import validate_geometry, validate_links, validate_text
from .card_art import UPLOAD_LIMIT, ArtworkConflict, upload_artwork
from .card_fields import ENEMIES, apply_details, editable_values
from .card_import import IMPORT
from .catalog import CatalogEntry, REVIEW_STATUSES, review_status
from .catalog_versions import CatalogVersions
from .mechanic_catalog import (
    BANK, TRIGGERS, AssignmentConflict, MechanicBank, catalog_entries, require_approved_actions, rule_issues,
    usable_card,
)
from .ocr_service import PROJECT, SCANS, WORK, shared_path


WEB = Path(__file__).with_name("card_view")
STATIC = {
    "/": "index.html", "/style.css": "style.css", "/app.js": "app.js", "/boards.js": "boards.js",
    "/icons.js": "icons.js", "/board_edit.js": "board_edit.js", "/versions.js": "versions.js", "/mechanics.js": "mechanics.js", "/desktop.js": "desktop.js",
}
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

    def update_details(self, data: dict, boards: "BoardLibrary") -> dict:
        def field_exists(identifier):
            return any(field["id"] == identifier for board in boards.load() for field in board["fields"])

        def edit(entry: dict) -> None:
            if entry["face"] != "awers" or entry["type"] == "pion":
                raise ValueError("Wybierz kartę do edycji.")
            before = editable_values(entry)
            if before != data["previous"]:
                raise EditConflict("Karta została zmieniona. Odśwież widok przed zapisem.")
            entry.setdefault("review_status", review_status(entry))
            apply_details(entry, data["values"], field_exists)
            if entry.get("resolution_order") != before["resolution_order"]:
                entry.pop("resolution_order_source", None)
            if any(entry.get(key) != before[key] for key in ("name", "text")):
                entry["text_status"] = "edited"
            if entry.get("mgr_field_id"):
                entry.pop("mgr_ocr", None)

        return self.change_entry(data["id"], edit)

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

        def edit(entry: dict) -> None:
            if entry["face"] != "awers" or entry["type"] == "pion":
                raise ValueError("Status można zmienić dla karty.")
            current = review_status(entry)
            if current != data["previous_status"] and current != status:
                raise EditConflict("Status został zmieniony. Odśwież widok przed zapisem.")
            self.check_approval(entry, status)
            entry["review_status"] = status

        return self.change_entry(data["id"], edit)

    def check_approval(self, entry: dict, status: str) -> None:
        if status == "approved":
            assignments = self.versions.read(self.identifier, "assignments")[self.mechanic_scope]
            require_approved_actions(entry, assignments.get(entry["id"], []))

    def change_entry(self, identifier: str, edit) -> dict:
        with self.versions.edit(self.identifier, self.kind) as entries:
            for entry in entries:
                if entry["id"] != identifier:
                    continue
                edit(entry)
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

        def edit(field: dict, _board: dict) -> dict:
            current = field.get("review_status", "pending")
            if current != data["previous_status"] and current != status:
                raise EditConflict("Status został zmieniony. Odśwież widok przed zapisem.")
            self.check_approval(field, status)
            return dict(field, review_status=status)

        return self.change_entry(data["id"], edit)

    def update_geometry(self, data: dict) -> dict:
        def edit(field: dict, board: dict) -> dict:
            if field["polygon"] != data["previous_polygon"] or field["pawn"] != data["previous_pawn"]:
                raise EditConflict("Obrys został zmieniony. Odśwież widok przed zapisem.")
            saved = dict(field, polygon=data["polygon"], pawn=data["pawn"], geometry_edited=True)
            validate_geometry(saved, board["size"])
            return saved

        return self.change_entry(data["id"], edit)

    def update_links(self, data: dict) -> list[dict]:
        identifier = data["id"]
        proposed = data["links"]

        def incident(link):
            return identifier in (link["start"], link["end"])

        if not isinstance(proposed, list) or not all(incident(link) for link in proposed):
            raise ValueError("Można zapisać tylko trasy wybranego pola.")

        def edit(board: dict) -> dict:
            if not any(field["id"] == identifier for field in board["fields"]):
                raise FileNotFoundError(identifier)
            current = [link for link in board["links"] if incident(link)]
            if current != data["previous_links"]:
                raise EditConflict("Trasy zostały zmienione. Odśwież widok przed zapisem.")
            remaining = iter(proposed)
            links = [next(remaining, None) if incident(link) else link for link in board["links"]]
            links = [link for link in links if link is not None] + list(remaining)
            validate_links(board["fields"], links)
            return dict(board, links=links)

        return self.change_board(identifier, edit)["links"]

    def change_entry(self, identifier: str, edit) -> dict:
        def update(board: dict) -> dict:
            fields = board["fields"].copy()
            for index, field in enumerate(fields):
                if field["id"] == identifier:
                    fields[index] = edit(field, board)
                    return dict(board, fields=fields)
            raise FileNotFoundError(identifier)

        board = self.change_board(identifier, update)
        return next(field for field in board["fields"] if field["id"] == identifier)

    def change_board(self, identifier: str, edit) -> dict:
        board_id = identifier.split(".", 1)[0]
        with self.versions.edit(self.identifier, self.kind) as boards:
            for index, board in enumerate(boards):
                if board["id"] == board_id:
                    boards[index] = edit(board)
                    return boards[index]
        raise FileNotFoundError(identifier)


class EditConflict(ValueError):
    pass


class ViewerHandler(BaseHTTPRequestHandler):
    versions: CatalogVersions
    mechanic_directory: Path

    def select_version(self, query: str) -> None:
        identifier = int(parse_qs(query).get("catalog", ["0"])[0])
        if identifier <= 0:
            raise FileNotFoundError("Wybierz wersję katalogu.")
        self.version = identifier
        self.library, self.boards = self.libraries(identifier)

    def set_main(self, data: dict) -> dict:
        self.versions.set_main(self.version, data["is_main"])
        return {"ok": True}

    def delete_version(self, _data: dict) -> dict:
        self.versions.delete(self.version)
        return {"ok": True}

    def export_version(self, _data: dict) -> dict:
        return self.versions.export(self.version, self.mechanic_directory)

    def mechanic_entry(self, scope: str, identifier: str) -> dict:
        if scope == "fields":
            return self.boards.lookup_field(identifier)
        if scope == "cards":
            card = self.library.lookup(identifier)
            if usable_card(card):
                return card
        raise FileNotFoundError(identifier)

    def opponent_options(self) -> dict:
        return {card["id"]: {"name": card["name"], "subtype": card.get("subtype"), "set": card["set"]}
                for card in self.library.load() if usable_card(card)}

    def mechanic_bank(self) -> MechanicBank:
        return MechanicBank.load(self.mechanic_directory, catalog_entries(self.library.load(), self.boards.load()))

    def mechanic_details(self, scope: str, identifier: str) -> dict:
        self.mechanic_entry(scope, identifier)
        bank = self.mechanic_bank()
        assigned = self.versions.read(self.version, "assignments")[scope].get(identifier, [])
        opponents = self.opponent_options()
        bank.check_assignments(assigned, set(ENEMIES) | opponents.keys())
        return {
            "definitions": bank.definitions,
            "conditions": bank.conditions,
            "triggers": TRIGGERS,
            "opponents": opponents,
            "assignments": assigned,
            "issues": rule_issues(assigned) if assigned else ["Brak przypisań"],
        }

    def update_mechanics(self, data: dict) -> list | dict:
        scope = data["scope"]
        identifier = data["id"]
        self.mechanic_entry(scope, identifier)
        self.mechanic_bank().check_assignments(
            data["assignments"], set(ENEMIES) | self.opponent_options().keys()
        )
        saved = data["assignments"]
        with self.versions.edit(self.version, "assignments") as assignments:
            if assignments[scope].get(identifier, []) != data["previous"]:
                raise AssignmentConflict("Przypisania zostały zmienione. Odśwież widok przed zapisem.")
            assignments[scope][identifier] = saved
        if data.get("include_issues"):
            return {"assignments": saved, "issues": rule_issues(saved) if saved else ["Brak przypisań"]}
        return saved

    def send_payload(self, status: HTTPStatus, payload: bytes, content_type: str) -> None:
        try:
            self.send_response(status)
            self.send_header("Content-Type", content_type)
            self.send_header("Content-Length", str(len(payload)))
            self.send_header("X-Content-Type-Options", "nosniff")
            self.send_header("Cache-Control", "no-store")
            self.end_headers()
            self.wfile.write(payload)
        except ConnectionError:
            self.close_connection = True

    def send_json(self, value, status: HTTPStatus = HTTPStatus.OK) -> None:
        payload = json.dumps(value, ensure_ascii=False).encode()
        self.send_payload(status, payload, "application/json; charset=utf-8")

    def send_file(self, path: Path) -> None:
        content_type = mimetypes.guess_type(path)[0] or "application/octet-stream"
        self.send_payload(HTTPStatus.OK, path.read_bytes(), content_type)

    def check_host(self) -> None:
        host = self.headers.get("Host", "")
        port = self.server.server_port
        if host not in (f"127.0.0.1:{port}", f"localhost:{port}"):
            raise PermissionError("Użyj adresu lokalnego przeglądarki kart.")

    def do_GET(self) -> None:
        try:
            self.check_host()
            request = urlsplit(self.path)
            route = request.path
            if route in STATIC:
                self.send_file(WEB / STATIC[route])
                return
            if route == "/api/versions":
                self.send_json(self.versions.list())
                return
            self.select_version(request.query)
            if route == "/api/mechanics":
                params = parse_qs(request.query)
                self.send_json(self.mechanic_details(params["scope"][0], params["id"][0]))
            elif route == "/api/boards":
                self.send_json(self.boards.load())
            elif route in ("/board-art", "/board-source", "/api/field-ocr", "/field-rule", "/field-art"):
                identifier = parse_qs(request.query)["id"][0]
                if route == "/field-rule":
                    index = int(parse_qs(request.query)["index"][0])
                    rules = self.boards.lookup_field(identifier).get("rules", [])
                    if not 0 <= index < len(rules):
                        raise FileNotFoundError(identifier)
                    self.send_file(PROJECT / shared_path(rules[index]["file"], SCANS))
                elif route == "/api/field-ocr":
                    self.send_json(self.boards.ocr(self.boards.lookup_field(identifier)))
                elif route == "/field-art":
                    self.send_file(self.boards.preview(identifier))
                else:
                    board = self.boards.lookup(identifier)
                    resolve = self.boards.art_path if route == "/board-art" else self.boards.source_path
                    self.send_file(resolve(board))
            elif route == "/api/cards":
                self.send_json(self.library.load())
            elif route in ("/art", "/thumb", "/source", "/sheet", "/api/ocr"):
                identifier = parse_qs(request.query)["id"][0]
                entry = self.library.lookup(identifier)
                self.serve_entry(route, entry)
            else:
                self.send_error(HTTPStatus.NOT_FOUND)
        except PermissionError as error:
            self.send_json({"error": str(error)}, HTTPStatus.FORBIDDEN)
        except (FileNotFoundError, KeyError):
            self.send_error(HTTPStatus.NOT_FOUND)
        except (ValueError, OSError, sqlite3.Error, subprocess.SubprocessError) as error:
            self.send_json({"error": str(error)}, HTTPStatus.BAD_REQUEST)

    def serve_entry(self, route: str, entry: dict) -> None:
        if route == "/api/ocr":
            self.send_json(self.library.ocr(entry))
        elif route == "/source":
            self.send_file(self.library.source_path(entry))
        elif route == "/art":
            self.send_file(self.library.art_path(entry))
        elif route == "/thumb":
            from io import BytesIO

            with Image.open(self.library.art_path(entry)) as image:
                image.thumbnail((90, 125))
                output = BytesIO()
                image.convert("RGB").save(output, "JPEG", quality=83)
            self.send_payload(HTTPStatus.OK, output.getvalue(), "image/jpeg")
        elif route == "/sheet":
            self.send_file(sheet_preview(self.library.source_path(entry), entry["source"]))

    def do_POST(self) -> None:
        try:
            self.check_host()
            route = urlsplit(self.path)
            self.select_version(route.query)
            updates = {
                "/api/catalog-main": self.set_main, "/api/catalog-delete": self.delete_version,
                "/api/catalog-export": self.export_version,
                "/api/cards": lambda data: self.library.update_details(data, self.boards), "/api/review": self.library.update_review,
                "/api/fields": self.boards.update, "/api/field-review": self.boards.update_review,
                "/api/field-geometry": self.boards.update_geometry, "/api/field-links": self.boards.update_links,
                "/api/mechanics": self.update_mechanics,
            }
            if route.path not in updates and route.path not in ("/api/card-art", "/api/card-bulk-back"):
                self.send_error(HTTPStatus.NOT_FOUND)
                return
            origin = self.headers.get("Origin")
            if origin and origin != f'http://{self.headers["Host"]}':
                raise PermissionError("Zapis jest dostępny z lokalnego podglądu.")
            limit = int(self.headers["Content-Length"])
            if route.path == "/api/card-bulk-back":
                if self.headers.get_content_type() != "multipart/form-data" or not 0 < limit <= UPLOAD_LIMIT + 524288:
                    raise ValueError("Wybierz grafikę o rozmiarze do 16 MB.")
                content_type = self.headers["Content-Type"]
                header = f"Content-Type: {content_type}\r\n\r\n".encode("ascii")
                message = BytesParser(policy=policy.default).parsebytes(header + self.rfile.read(limit))
                parts = {part.get_param("name", header="content-disposition"): part for part in message.iter_parts()}
                targets = json.loads(parts["targets"].get_payload(decode=True))
                image = parts["image"]
                self.send_json(self.library.upload_backs(targets, image.get_filename() or "", image.get_payload(decode=True)))
                return
            if route.path == "/api/card-art":
                if self.headers.get_content_type() != "application/octet-stream" or not 0 < limit <= UPLOAD_LIMIT:
                    raise ValueError("Wybierz grafikę o rozmiarze do 16 MB.")
                query = parse_qs(route.query)
                self.send_json(self.library.upload(
                    query["id"][0], query["role"][0], query.get("previous", [None])[0],
                    query["filename"][0], self.rfile.read(limit),
                ))
                return
            if self.headers.get_content_type() != "application/json" or not 0 < limit <= 131072:
                raise ValueError("Nieprawidłowy format zapisu.")
            self.send_json(updates[route.path](json.loads(self.rfile.read(limit))))
        except PermissionError as error:
            self.send_json({"error": str(error)}, HTTPStatus.FORBIDDEN)
        except (EditConflict, ArtworkConflict, AssignmentConflict) as error:
            self.send_json({"error": str(error)}, HTTPStatus.CONFLICT)
        except FileNotFoundError as error:
            self.send_json({"error": str(error)}, HTTPStatus.NOT_FOUND)
        except (TypeError, ValueError, OSError, KeyError, sqlite3.Error) as error:
            self.send_json({"error": str(error)}, HTTPStatus.BAD_REQUEST)


def field_preview(artwork: Path, board: dict, field: dict) -> Path:
    source = field["source"]
    box = source["box"]
    x, y, width, height = (box[key] for key in ("x", "y", "width", "height"))
    if board["source"]["rotation"] == 90:
        x, y, width, height = y, board["size"][1] - x - width, height, width
    xs, ys = zip(*field["polygon"])
    bounds = (min(xs), min(ys), max(xs), max(ys)) if field.get("geometry_edited") else (
        min(x, *xs), min(y, *ys), max(x + width, *xs), max(y + height, *ys),
    )
    rotation = source.get("ocr_rotation", 0)
    stamp = f"{artwork}:{artwork.stat().st_mtime_ns}:{field['polygon']}:{x}:{y}:{width}:{height}:{rotation}:{field.get('geometry_edited')}"
    key = hashlib.sha256(stamp.encode()).hexdigest()
    directory = WORK / "board_import" / "field_previews"
    directory.mkdir(parents=True, exist_ok=True)
    output = directory / f"{key}.jpg"
    if not output.is_file():
        with TemporaryDirectory(dir=directory) as temporary, Image.open(artwork) as image:
            crop = image.crop(bounds)
            left, top = bounds[:2]
            mask = Image.new("L", crop.size)
            draw = ImageDraw.Draw(mask)
            draw.polygon([(px - left, py - top) for px, py in field["polygon"]], fill=255)
            if not field.get("geometry_edited"):
                draw.rectangle((x - left, y - top, x + width - left - 1, y + height - top - 1), fill=255)
            crop = Image.composite(crop, Image.new("RGB", crop.size, "white"), mask)
            if rotation:
                crop = crop.rotate(rotation, resample=Image.Resampling.BICUBIC, expand=True, fillcolor="white")
            preview = Path(temporary) / output.name
            crop.save(preview, quality=94, subsampling=0)
            preview.replace(output)
    return output


def sheet_preview(source: Path, metadata: dict) -> Path:
    stamp = f'{source}:{source.stat().st_mtime_ns}:{metadata.get("page", 1)}'
    key = hashlib.sha256(stamp.encode()).hexdigest()
    directory = IMPORT / "sheet_previews"
    directory.mkdir(parents=True, exist_ok=True)
    output = directory / f"{key}.jpg"
    if not output.is_file():
        with TemporaryDirectory(dir=directory) as temporary:
            prefix = Path(temporary) / "preview"
            if source.suffix.lower() == ".pdf":
                page = str(metadata.get("page", 1))
                subprocess.run([
                    "pdftoppm", "-f", page, "-l", page, "-scale-to", "1350",
                    "-singlefile", "-jpeg", str(source), str(prefix),
                ], check=True, timeout=30)
            else:
                with Image.open(source) as image:
                    image.thumbnail((1350, 1350))
                    image.convert("RGB").save(prefix.with_suffix(".jpg"), quality=85)
            prefix.with_suffix(".jpg").replace(output)
    return output


def serve(port: int, versions: CatalogVersions, mechanics: Path = BANK) -> None:
    class Handler(ViewerHandler):
        @staticmethod
        @lru_cache(maxsize=12)
        def libraries(identifier: int) -> tuple[Library, BoardLibrary]:
            return Library(versions, identifier), BoardLibrary(versions, identifier)

    Handler.versions = versions
    Handler.mechanic_directory = mechanics
    with ThreadingHTTPServer(("127.0.0.1", port), Handler) as server:
        print(f"Podgląd katalogu: http://127.0.0.1:{server.server_port}", flush=True)
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            pass
