import fcntl
import hashlib
import json
import mimetypes
import subprocess
from http import HTTPStatus
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from tempfile import TemporaryDirectory
from threading import Lock
from urllib.parse import parse_qs, urlsplit

from PIL import Image

from .card_import import ASSETS, CATALOG, IMPORT
from .catalog import CatalogEntry, REVIEW_STATUSES, review_status
from .files import write_json
from .ocr_service import PROJECT, SCANS, WORK, shared_path


WEB = Path(__file__).with_name("card_view")
STATIC = {"/": "index.html", "/style.css": "style.css", "/app.js": "app.js"}
OCR_PATHS = ("title", "body")


class Library:
    def __init__(self, catalog: Path, assets: Path):
        self.catalog = catalog
        self.assets = assets.resolve()
        self.cache_lock = Lock()
        self.generation = None
        self.entries = []

    def load(self) -> list[dict]:
        with self.cache_lock:
            info = self.catalog.stat()
            generation = (info.st_ino, info.st_mtime_ns, info.st_size)
            if generation != self.generation:
                self.entries = json.loads(self.catalog.read_text(encoding="utf-8"))
                self.generation = generation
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
        return PROJECT / shared_path(entry["source"]["file"], SCANS)

    def ocr(self, entry: dict) -> dict:
        if "ocr" not in entry:
            return {}
        result = {}
        for label in OCR_PATHS:
            if label in entry["ocr"]:
                path = PROJECT / shared_path(entry["ocr"][label], WORK)
                if path.is_file():
                    result[label] = json.loads(path.read_text(encoding="utf-8"))
        return result

    def update(self, data: dict) -> dict:
        if not isinstance(data["name"], str) or not isinstance(data["text"], (str, type(None))):
            raise ValueError("Nazwa i opis muszą być tekstem.")

        def edit(entry: dict) -> None:
            if entry["name"] != data["previous_name"] or entry["text"] != data["previous_text"]:
                raise EditConflict("Karta została zmieniona. Odśwież widok przed zapisem.")
            entry.update(name=data["name"].strip(), text=data["text"], text_status="edited")

        return self.change_entry(data["id"], edit)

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
            entry["review_status"] = status

        return self.change_entry(data["id"], edit)

    def change_entry(self, identifier: str, edit) -> dict:
        IMPORT.mkdir(parents=True, exist_ok=True)
        with (IMPORT / "catalog.lock").open("a") as lock:
            fcntl.flock(lock, fcntl.LOCK_EX)
            entries = [entry.copy() for entry in self.load()]
            for entry in entries:
                if entry["id"] != identifier:
                    continue
                edit(entry)
                CatalogEntry.load(entry, self.assets)
                write_json(self.catalog, entries)
                return entry
        raise FileNotFoundError(identifier)


class EditConflict(ValueError):
    pass


class ViewerHandler(BaseHTTPRequestHandler):
    library: Library

    def send_payload(self, status: HTTPStatus, payload: bytes, content_type: str) -> None:
        self.send_response(status)
        self.send_header("Content-Type", content_type)
        self.send_header("Content-Length", str(len(payload)))
        self.send_header("X-Content-Type-Options", "nosniff")
        self.send_header("Cache-Control", "no-store")
        self.end_headers()
        self.wfile.write(payload)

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
        except (ValueError, OSError, subprocess.SubprocessError) as error:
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
            if self.path not in ("/api/cards", "/api/review"):
                self.send_error(HTTPStatus.NOT_FOUND)
                return
            origin = self.headers.get("Origin")
            if origin and origin != f'http://{self.headers["Host"]}':
                raise PermissionError("Zapis jest dostępny z lokalnego podglądu.")
            limit = int(self.headers["Content-Length"])
            if self.headers.get_content_type() != "application/json" or not 0 < limit <= 131072:
                raise ValueError("Nieprawidłowy zapis karty.")
            update = self.library.update_review if self.path == "/api/review" else self.library.update
            self.send_json(update(json.loads(self.rfile.read(limit))))
        except PermissionError as error:
            self.send_json({"error": str(error)}, HTTPStatus.FORBIDDEN)
        except EditConflict as error:
            self.send_json({"error": str(error)}, HTTPStatus.CONFLICT)
        except (TypeError, ValueError, OSError, KeyError) as error:
            self.send_json({"error": str(error)}, HTTPStatus.BAD_REQUEST)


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


def serve(port: int, catalog: Path = CATALOG, assets: Path = ASSETS) -> None:
    library = Library(catalog, assets)
    library.load()

    class Handler(ViewerHandler):
        pass

    Handler.library = library
    with ThreadingHTTPServer(("127.0.0.1", port), Handler) as server:
        print(f"Podgląd kart: http://127.0.0.1:{server.server_port}", flush=True)
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            pass
