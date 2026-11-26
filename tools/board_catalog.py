import fcntl
import re
from collections import Counter
from contextlib import contextmanager

from PIL import Image

from .board_import import ASSETS, CATALOG, IMPORT, load, relative, rule_sources
from .catalog import REVIEW_STATUSES
from .files import file_sha256, write_json
from .ocr_service import PROJECT, SCANS, shared_path

CODE = re.compile(r"[a-z0-9_]+")
LINK_KINDS = {"path", "wrap"}


@contextmanager
def catalog_lock():
    IMPORT.mkdir(parents=True, exist_ok=True)
    with (IMPORT / "catalog.lock").open("a") as lock:
        fcntl.flock(lock, fcntl.LOCK_EX)
        yield


def validate_text(name: str, text: str) -> None:
    if not isinstance(name, str) or not name.strip() or len(name) > 300:
        raise ValueError("Podaj nazwę pola (1–300 znaków).")
    if not isinstance(text, str) or not text.strip():
        raise ValueError("Podaj opis pola.")


def cross(first, second, point):
    ax, ay = first
    bx, by = second
    x, y = point
    return (bx - ax) * (y - ay) - (by - ay) * (x - ax)


def on_segment(first, second, point):
    return cross(first, second, point) == 0 and all(
        min(a, b) <= value <= max(a, b) for a, b, value in zip(first, second, point)
    )


def intersects(first, second):
    a, b = first
    c, d = second
    if any(on_segment(*line, point) for line, point in [(first, c), (first, d), (second, a), (second, b)]):
        return True
    return cross(a, b, c) * cross(a, b, d) < 0 and cross(c, d, a) * cross(c, d, b) < 0


def contains(polygon: list, point: list) -> bool:
    x, y = point
    inside = False
    for (ax, ay), (bx, by) in zip(polygon, polygon[1:] + polygon[:1]):
        if (ay > y) != (by > y) and x < ax + (bx - ax) * (y - ay) / (by - ay):
            inside = not inside
    return inside


def validate_geometry(field, size) -> None:
    polygon = field["polygon"]
    pawn = field["pawn"]
    if not isinstance(polygon, list) or not 3 <= len(polygon) <= 256:
        raise ValueError("Obrys musi mieć od 3 do 256 wierzchołków.")
    points = [*polygon, pawn]
    if not all(isinstance(point, list) and len(point) == 2 and all(
        type(value) is int and 0 <= value <= limit for value, limit in zip(point, size)
    ) for point in points):
        raise ValueError("Punkt znajduje się poza planszą albo ma nieprawidłowe współrzędne.")
    if len({tuple(point) for point in polygon}) != len(polygon):
        raise ValueError("Obrys zawiera powtórzone wierzchołki.")
    segments = list(zip(polygon, polygon[1:] + polygon[:1]))
    if not sum(a[0] * b[1] - a[1] * b[0] for a, b in segments):
        raise ValueError("Obrys musi obejmować część planszy.")
    for index, segment in enumerate(segments):
        for other in range(index + 2, len(segments)):
            if (index != 0 or other != len(segments) - 1) and intersects(segment, segments[other]):
                raise ValueError("Krawędzie obrysu przecinają się.")
    if any(on_segment(*segment, pawn) for segment in segments) or not contains(polygon, pawn):
        raise ValueError("Ustaw punkt pionka wewnątrz obrysu.")


def validate_rule(source, identifiers):
    if "field" in source:
        if source["field"] not in identifiers:
            raise ValueError(f"Unknown rule source field: {source}")
    else:
        path = PROJECT / shared_path(source["file"], SCANS)
        if not path.is_file() or type(source["page"]) is not int or source["page"] < 1 or not source["section"]:
            raise ValueError(f"Invalid rule source: {source}")


def validate(boards, layouts) -> dict:
    expected = {layout.id: layout for layout in layouts}
    if Counter(board["id"] for board in boards) != Counter(expected.keys()):
        raise ValueError("Board inventory differs from layout configuration.")
    identifiers = {}
    for board in boards:
        layout = expected[board["id"]]
        if board["image"] != layout.image.relative_to(ASSETS).as_posix():
            raise ValueError(f"Invalid artwork reference: {layout.id}")
        with Image.open(layout.image) as image:
            size = list(image.size)
            image.verify()
        source = board["source"]
        if (board["size"] != size or source["file"] != relative(layout.source)
                or source["sha256"] != file_sha256(layout.source)
                or source["image_sha256"] != file_sha256(layout.image)
                or any(source[key] != layout.data[key] for key in ("page", "dpi", "rotation"))):
            raise ValueError(f"Invalid artwork dimensions or source: {layout.id}")
        wanted = Counter(layout.field_id(field["id"]) for field in layout.data["fields"])
        if Counter(f["id"] for f in board["fields"]) != wanted:
            raise ValueError(f"Field inventory differs from layout: {layout.id}")
        for field in board["fields"]:
            identifier = field["id"]
            try:
                if (identifier in identifiers or not CODE.fullmatch(identifier.split(".")[-1])
                        or field["area"] not in board["areas"]
                        or field["text_status"] not in ("ocr", "edited")
                        or field["review_status"] not in REVIEW_STATUSES):
                    raise ValueError("Duplicate ID, unknown area or invalid status.")
                validate_text(field["name"], field["text"])
                validate_geometry(field, size)
                identifiers[identifier] = field
            except ValueError as error:
                raise ValueError(f"{identifier}: {error}") from error
    for field in identifiers.values():
        for source in field.get("rules", []):
            validate_rule(source, identifiers)
    for board in boards:
        validate_links(board["fields"], board["links"])
        if not board.get("links_edited"):
            validate_layout_connectivity(board)
        for field in board["fields"]:
            if any(other is not field and not field.get("geometry_edited") and not other.get("geometry_edited")
                   and contains(other["polygon"], field["pawn"]) for other in board["fields"]):
                raise ValueError(f'Pawn point is obscured by another field: {field["id"]}')
    return {"boards": len(boards), "fields": len(identifiers),
            "connections": sum(len(board["links"]) for board in boards)}


def validate_layout_connectivity(board) -> None:
    neighbors = {field["id"]: set() for field in board["fields"]}
    for link in board["links"]:
        neighbors[link["start"]].add(link["end"])
        neighbors[link["end"]].add(link["start"])
    for area in board["areas"]:
        fields = {field["id"] for field in board["fields"] if field["area"] == area}
        if not fields:
            continue
        reached = set()
        pending = [next(iter(fields))]
        while pending:
            current = pending.pop()
            reached.add(current)
            pending.extend(neighbors[current] - reached)
        if fields != reached or any(not neighbors[field] for field in fields):
            raise ValueError(f"Disconnected movement area {area}: {sorted(fields - reached)}")


def validate_links(fields, links) -> None:
    areas = {field["id"]: field["area"] for field in fields}
    directions = set()
    for link in links:
        start, end = link["start"], link["end"]
        if (start not in areas or end not in areas or start == end
                or areas[start] != areas[end] or link["kind"] not in LINK_KINDS
                or type(link["two_way"]) is not bool):
            raise ValueError("Połączenie musi wskazywać dwa różne pola w tym samym obszarze.")
        if "source" in link:
            validate_rule(link["source"], areas)
        if "roll" in link and (type(link["roll"]) is not int or not 1 <= link["roll"] <= 6):
            raise ValueError("Wynik rzutu musi mieścić się w zakresie 1–6.")
        if "direction" in link and link["direction"] not in ("north", "east", "south", "west"):
            raise ValueError("Nieznany kierunek połączenia.")
        pairs = [(start, end), (end, start)] if link["two_way"] else [(start, end)]
        for origin, target in pairs:
            key = origin, target, link.get("roll")
            if key in directions:
                raise ValueError("Takie połączenie już istnieje.")
            directions.add(key)


def build(layouts) -> None:
    with catalog_lock():
        previous = {board["id"]: board for board in load(CATALOG)} if CATALOG.exists() else {}
        boards = [layout.record(previous.get(layout.id, {})) for layout in layouts]
        validate(boards, layouts)
        write_json(CATALOG, boards)
    print(f"Built {len(boards)} boards.")


def audit(layouts) -> None:
    with catalog_lock():
        boards = load(CATALOG)
        result = validate(boards, layouts)
        by_id = {board["id"]: board for board in boards}
        for layout in layouts:
            board = by_id[layout.id]
            exported = layout.record(board)
            if exported != board:
                raise ValueError(f"{layout.id}: catalog differs from the configured import.")
            scan_digest = board["source"]["sha256"]
            for field, config in zip(board["fields"], layout.data["fields"], strict=True):
                raw_path = layout.ocr_path(config)
                raw = load(raw_path)
                image = raw_path.with_suffix(".png")
                x, y, w, h = raw["source"]["box"].values()
                width, height = board["size"][::-1] if board["source"]["rotation"] == 90 else board["size"]
                if (raw["source"]["sha256"] != scan_digest or raw["source"]["file"] != relative(layout.source)
                        or raw["source"]["page"] != board["source"]["page"]
                        or x < 0 or y < 0 or w <= 0 or h <= 0 or x + w > width or y + h > height
                        or raw["input"]["file"] != relative(image) or raw["input"]["sha256"] != file_sha256(image)
                        or raw["ocr"]["language"] != "pol" or raw["ocr"]["model"] != "pol.traineddata"
                        or not re.fullmatch(r"[0-9a-f]{64}", raw["ocr"]["model_sha256"])
                        or raw["ocr"]["psm"] != config.get("ocr_psm", 6)
                        or not raw["ocr"]["engine"].startswith("tesseract")):
                    raise ValueError(f'Invalid OCR provenance: {field["id"]}')
        rules = rule_sources(layouts)
        for path, rule in rules.items():
            source = PROJECT / rule["file"]
            raw = load(path)
            if (raw["source"]["file"] != rule["file"] or raw["source"]["page"] != rule["page"]
                    or raw["source"]["sha256"] != file_sha256(source) or not raw["text"].strip()
                    or raw["input"]["sha256"] != file_sha256(path.with_suffix(".png"))):
                raise ValueError(f"Invalid rule OCR provenance: {path}")
        result["rule_pages"] = len(rules)
        write_json(IMPORT / "audit.json", result)
    print(f"Validated {result['boards']} boards, {result['fields']} fields, "
          f"{result['connections']} movement connections.")
