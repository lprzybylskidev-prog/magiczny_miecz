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
from urllib.parse import parse_qs, urlsplit

from PIL import Image

from .card_art import UPLOAD_LIMIT, ArtworkConflict
from .catalog_editor import BoardLibrary, EditConflict, Library
from .catalog_previews import sheet_preview
from .catalog_versions import CatalogVersions
from .mechanic_catalog import (
    BANK, TRIGGERS, AssignmentConflict, MechanicBank, catalog_entries, rule_issues,
    usable_card, validate_status_dependencies,
)
from .match_catalog import MatchCatalog
from .opponent_groups import OPPONENT_FILTERS, enemy_cards, group_references, validate_groups
from .catalog_identity import assign_group_ids, definition_index, require_uuid
from .ocr_service import PROJECT, SCANS, shared_path


WEB = Path(__file__).with_name("card_view")
STATIC = {
    "/": "index.html", "/style.css": "style.css", "/app.js": "app.js", "/boards.js": "boards.js",
    "/bulk_backs.js": "bulk_backs.js", "/roll_validation.js": "roll_validation.js",
    "/opponent_groups.js": "opponent_groups.js", "/identity.js": "identity.js",
    "/icons.js": "icons.js", "/board_edit.js": "board_edit.js", "/versions.js": "versions.js", "/mechanics.js": "mechanics.js", "/desktop.js": "desktop.js",
}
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

    def copy_version(self, _data: dict) -> dict:
        return {"id": self.versions.copy(self.version)}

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

    def group_details(self) -> dict:
        snapshot = self.versions.snapshot(self.version)
        return self.group_payload(snapshot["opponent_groups"], snapshot["cards"],
                                  snapshot["boards"], snapshot["assignments"])

    @staticmethod
    def group_payload(groups, cards, boards, assignments):
        names = {
            "cards": {card["id"]: card["name"] for card in cards},
            "fields": {field["id"]: field["name"] for board in boards for field in board["fields"]},
        }
        characters = {card["id"] for card in cards if card.get("type") == "postac"}
        usage = {group: [] for group in groups}
        for scope, records in assignments.items():
            for group, record, assignment in group_references({scope: records}):
                if group in usage:
                    entry = dict(scope=scope, record=record, name=names[scope].get(record, record),
                                 character=scope == "cards" and record in characters, assignment=assignment)
                    if entry not in usage[group]:
                        usage[group].append(entry)
        return {
            "groups": groups,
            "cards": {key: card["name"] for key, card in enemy_cards(cards).items()},
            "usage": usage,
        }

    def update_groups(self, data: dict) -> dict:
        with self.versions.edit(self.version, "opponent_groups", related=("cards", "boards", "assignments")) as state:
            groups, cards, boards, assignments = state
            if groups != data["previous"]:
                raise EditConflict("Grupy zostały zmienione. Odśwież formularz przed zapisem.")
            updated = data["groups"]
            validate_groups(updated, cards)
            removed = groups.keys() - updated.keys()
            for group, record, assignment in group_references(assignments):
                if group in removed:
                    raise ValueError(f"Grupa {groups[group]['name']} jest używana: {record} · {assignment}.")
            assign_group_ids(updated, groups)
            groups.clear()
            groups.update(updated)
            return self.group_payload(groups, cards, boards, assignments)

    def find_definition(self, value: str) -> dict:
        value = require_uuid(value.strip().lower())
        snapshot = self.versions.snapshot(self.version)
        bank = MechanicBank.load(self.mechanic_directory,
            catalog_entries(snapshot["cards"], snapshot["boards"], snapshot["opponent_groups"]))
        if (definition := definition_index(snapshot, bank).get(value)) is None:
            return {}
        if definition["kind"] == "card":
            records = snapshot["cards"]
            card = next(card for card in records if card["id"] == definition["id"])
            definition["front"] = next((entry["id"] for entry in records if
                usable_card(entry) and (entry.get("pawn_id") == card["id"] or entry.get("back_id") == card["id"])),
                card["id"])
            if card["type"] == "pion" and card["face"] == "rewers":
                pawn = next((entry for entry in records if entry.get("back_id") == card["id"]), None)
                if pawn:
                    definition["front"] = next((entry["id"] for entry in records
                        if entry.get("pawn_id") == pawn["id"]), card["id"])
            definition["type"] = card["type"]
            definition["face"] = card["face"]
        elif definition["kind"] in ("mechanic", "condition"):
            records = bank.definitions if definition["kind"] == "mechanic" else bank.conditions
            definition["definition"] = records[definition["id"]]
        return definition

    def mechanic_details(self, scope: str, identifier: str) -> dict:
        self.mechanic_entry(scope, identifier)
        snapshot = self.versions.snapshot(self.version)
        groups = snapshot["opponent_groups"]
        cards = snapshot["cards"]
        bank = MechanicBank.load(self.mechanic_directory, catalog_entries(cards, snapshot["boards"], groups))
        assigned = snapshot["assignments"][scope].get(identifier, [])
        opponents = {key: {"name": card["name"], "subtype": card["subtype"], "set": card["set"]}
                     for key, card in enemy_cards(cards).items()}
        bank.check_assignments(assigned, OPPONENT_FILTERS.keys() | opponents.keys() | groups.keys())
        return {
            "definitions": bank.definitions,
            "conditions": bank.conditions,
            "triggers": TRIGGERS,
            "opponents": opponents,
            "opponent_filters": OPPONENT_FILTERS,
            "opponent_groups": {key: group["name"] for key, group in groups.items()},
            "assignments": assigned,
            "issues": self.mechanic_issues(snapshot, scope, identifier),
        }

    @staticmethod
    def mechanic_issues(snapshot, scope, identifier):
        assigned = snapshot["assignments"][scope].get(identifier, [])
        if not assigned:
            return ["Brak przypisań"]
        return rule_issues(assigned) or MatchCatalog(snapshot).check_record(scope, identifier)

    def update_mechanics(self, data: dict) -> list | dict:
        scope = data["scope"]
        identifier = data["id"]
        self.mechanic_entry(scope, identifier)
        saved = data["assignments"]
        related = ("cards", "boards", "opponent_groups")
        with self.versions.edit(self.version, "assignments", related=related) as state:
            assignments, cards, boards, groups = state
            if assignments[scope].get(identifier, []) != data["previous"]:
                raise AssignmentConflict("Przypisania zostały zmienione. Odśwież widok przed zapisem.")
            catalogs = catalog_entries(cards, boards, groups)
            allowed = OPPONENT_FILTERS.keys() | {card["id"] for card in catalogs["enemy_cards"]} | groups.keys()
            MechanicBank.load(self.mechanic_directory, catalogs).check_assignments(saved, allowed, writing=True)
            assignments[scope][identifier] = saved
            if scope == "cards":
                validate_status_dependencies(assignments)
            if data.get("include_issues"):
                snapshot = dict(assignments=assignments, cards=cards, boards=boards, opponent_groups=groups)
                return {"assignments": saved, "issues": self.mechanic_issues(snapshot, scope, identifier)}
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
            elif route == "/api/definition":
                self.send_json(self.find_definition(parse_qs(request.query)["uuid"][0]))
            elif route == "/api/opponent-groups":
                self.send_json(self.group_details())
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
                "/api/catalog-copy": self.copy_version,
                "/api/catalog-export": self.export_version,
                "/api/cards": self.library.update_details, "/api/review": self.library.update_review,
                "/api/fields": self.boards.update, "/api/field-review": self.boards.update_review,
                "/api/field-geometry": self.boards.update_geometry, "/api/field-links": self.boards.update_links,
                "/api/board-rings": self.boards.update_rings,
                "/api/mechanics": self.update_mechanics, "/api/opponent-groups": self.update_groups,
            }
            if route.path not in updates and route.path not in ("/api/card-art", "/api/card-bulk-back"):
                self.send_error(HTTPStatus.NOT_FOUND)
                return
            origin = self.headers.get("Origin")
            if origin and origin != f'http://{self.headers["Host"]}':
                raise PermissionError("Zapis jest dostępny z lokalnego podglądu.")
            limit = int(self.headers.get("Content-Length", "0"))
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
            data = json.loads(self.rfile.read(limit))
            if not isinstance(data, dict):
                raise ValueError("Zapis wymaga obiektu JSON.")
            if route.path in ("/api/catalog-copy", "/api/catalog-delete", "/api/catalog-export") and data:
                raise ValueError("Ta operacja nie przyjmuje dodatkowych danych.")
            self.send_json(updates[route.path](data))
        except PermissionError as error:
            self.send_json({"error": str(error)}, HTTPStatus.FORBIDDEN)
        except (EditConflict, ArtworkConflict, AssignmentConflict) as error:
            self.send_json({"error": str(error)}, HTTPStatus.CONFLICT)
        except FileNotFoundError as error:
            self.send_json({"error": str(error)}, HTTPStatus.NOT_FOUND)
        except (TypeError, ValueError, OSError, KeyError, RecursionError, sqlite3.Error) as error:
            self.send_json({"error": str(error)}, HTTPStatus.BAD_REQUEST)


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
