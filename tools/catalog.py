import json
import re
from dataclasses import dataclass
from pathlib import Path

from PIL import Image

from .ocr_service import PROJECT, SCANS, shared_path


CODE = re.compile(r"[a-z0-9_]+")
IDENTIFIER = re.compile(r"[a-z0-9_]+(?:\.[a-z0-9_]+)+")
REVIEW_STATUSES = ("pending", "approved", "invalid")
INT_MIN, INT_MAX = -(2**31), 2**31 - 1
CATALOG_SOURCE = PROJECT / "asset_sources/katalog"


def review_status(data: dict) -> str:
    if "review_status" in data:
        return data["review_status"]
    if not data.get("back_id") or data.get("subtype") == "nieoznaczony":
        return "invalid"
    return "pending"


@dataclass(frozen=True)
class CatalogEntry:
    identifier: str
    face: str
    kind: str
    set_id: str
    size: tuple[int, int]
    back_id: str | None
    pawn_id: str | None

    @classmethod
    def load(cls, data: dict, images: Path) -> "CatalogEntry":
        identifier = require_string(data, "id", IDENTIFIER)
        set_id = require_string(data, "set", CODE)
        kind = require_string(data, "type", CODE)
        if "subtype" in data:
            require_string(data, "subtype", CODE)
        require_string(data, "name")
        if data["text"] is not None and not isinstance(data["text"], str):
            raise ValueError("text must be a string or null.")
        face = require_string(data, "face")
        if face not in ("awers", "rewers"):
            raise ValueError("face must be awers or rewers.")
        if "review_status" in data and (face != "awers" or kind == "pion" or data["review_status"] not in REVIEW_STATUSES):
            raise ValueError("Invalid review status for this entry.")
        back_id = data.get("back_id")
        if back_id is not None:
            require_string(data, "back_id", IDENTIFIER)
            if face == "rewers":
                raise ValueError("A back cannot reference another back.")
        pawn_id = data.get("pawn_id")
        if pawn_id is not None:
            require_string(data, "pawn_id", IDENTIFIER)
            if face != "awers" or kind == "pion":
                raise ValueError("Only a card front can reference a pawn.")
        if "source" in data:
            validate_source(data["source"])
        elif not data.get("uploaded_art") or not data.get("added_in_editor"):
            raise ValueError("Missing scan or uploaded artwork provenance.")

        image = Path(require_string(data, "image"))
        path = (images / image).resolve()
        if image.is_absolute() or not path.is_relative_to(images) or image.suffix != ".png":
            raise ValueError("image must refer to a PNG under the image root.")
        with Image.open(path, formats=["PNG"]) as png:
            size = png.size
            png.verify()
        return cls(identifier, face, kind, set_id, size, back_id, pawn_id)


def validate_source(data: dict) -> None:
    source = PROJECT / shared_path(require_string(data, "file"), SCANS)
    if not source.is_file():
        raise ValueError(f"Source file does not exist: {source.relative_to(PROJECT)}")
    if source.suffix.lower() == ".pdf" and not positive_integer(data.get("page")):
        raise ValueError("PDF sources require a positive page number.")
    if "row" in data or "column" in data:
        if not all(positive_integer(data.get(axis)) for axis in ("row", "column")):
            raise ValueError("Source row and column must be supplied together as positive integers.")
    if "box" in data:
        box = data["box"]
        if not isinstance(box, list) or len(box) != 4 or any(type(value) is not int for value in box):
            raise ValueError("Source box must contain four integers.")
        x, y, width, height = box
        if min(x, y) < 0 or min(width, height) < 1:
            raise ValueError("Source box requires nonnegative origin and positive size.")
        if "size" in data:
            size = data["size"]
            if not isinstance(size, list) or len(size) != 2 or not all(map(positive_integer, size)):
                raise ValueError("Source size must contain two positive integers.")
            if x + width > size[0] or y + height > size[1]:
                raise ValueError("Source box exceeds the source size.")
        if (source.suffix.lower() == ".pdf" or "dpi" in data) and not positive_integer(data.get("dpi")):
            raise ValueError("Source box DPI must be a positive integer and is required for PDFs.")


def require_string(data: dict, key: str, pattern: re.Pattern | None = None) -> str:
    value = data[key]
    if not isinstance(value, str) or not value.strip() or (pattern and not pattern.fullmatch(value)):
        raise ValueError(f"Invalid {key}: {value!r}")
    return value


def positive_integer(value: object) -> bool:
    return type(value) is int and value > 0


def validate_catalog(path: Path, images: Path) -> int:
    return validate_entries(json.loads(path.read_text(encoding="utf-8")), images)


def validate_entries(data: list, images: Path) -> int:
    if not isinstance(data, list) or not data:
        raise ValueError("The catalog must be a nonempty list of entries.")
    images = images.resolve()
    entries: dict[str, CatalogEntry] = {}
    for index, item in enumerate(data, 1):
        try:
            entry = CatalogEntry.load(item, images)
            if entry.identifier in entries:
                raise ValueError(f"Duplicate identifier: {entry.identifier}")
            entries[entry.identifier] = entry
        except (KeyError, OSError, SyntaxError, TypeError, ValueError) as error:
            raise ValueError(f"Catalog entry {index}: {error}") from error

    for entry in entries.values():
        if entry.pawn_id is not None:
            pawn = entries.get(entry.pawn_id)
            if pawn is None or (pawn.face, pawn.kind) != ("awers", "pion"):
                raise ValueError(f"{entry.identifier}: invalid pawn reference {entry.pawn_id}.")
        if entry.back_id is None:
            continue
        back = entries.get(entry.back_id)
        if back is None or back.face != "rewers":
            raise ValueError(f"{entry.identifier}: invalid back reference {entry.back_id}.")
        if entry.size != back.size:
            raise ValueError(f"{entry.identifier}: front size {entry.size} differs from back size {back.size}.")
    return len(entries)
