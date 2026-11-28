import re
from collections import Counter
from pathlib import Path

from PIL import Image

from .board_import import ARTWORK, IMPORT, load, relative, rule_sources
from .board_routes import DIRECTIONS, directed_routes, valid_roll, validate_movement
from .catalog import REVIEW_STATUSES
from .files import file_sha256, write_json
from .ocr_service import PROJECT, SCANS, shared_path

BOARD_DEFINITIONS = Path(__file__).parent / "data/boards.json"
CODE = re.compile(r"[a-z0-9_]+")
LINK_KINDS = {"path", "wrap"}


def add_default_rings(boards):
    defaults = {item["id"]: item.get("rings", []) for item in load(BOARD_DEFINITIONS)}
    changed = False
    for board in boards:
        if "rings" not in board:
            board["rings"] = [area for area in defaults.get(board["id"], []) if area in board["areas"]]
            changed = True
    return changed


def validate_rings(rings, areas, identifier):
    if (not isinstance(rings, list) or any(not isinstance(ring, str) or ring not in areas for ring in rings)
            or len(set(rings)) != len(rings)):
        raise ValueError(f"Plansza {identifier} zawiera nieprawidłową listę kręgów.")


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
    polygon = field.get("polygon")
    pawn = field.get("pawn")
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


def validate_field_placement(field, fields) -> None:
    for other in fields:
        if other["id"] == field["id"]:
            continue
        if contains(other["polygon"], field["pawn"]):
            raise ValueError(f"Obrys pola {other['id']} zasłania punkt pionka pola {field['id']}.")
        if contains(field["polygon"], other["pawn"]):
            raise ValueError(f"Obrys pola {field['id']} zasłania punkt pionka pola {other['id']}.")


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
        if board["image"] != layout.image.relative_to(ARTWORK).as_posix():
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
        validate_links(board["fields"], board["links"], board.get("movement", {}))
        validate_layout_connectivity(board)
        for field in board["fields"]:
            validate_field_placement(field, board["fields"])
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


def validate_links(fields, links, movement) -> None:
    validate_movement(movement)
    if not isinstance(links, list):
        raise ValueError("Trasy planszy muszą być listą.")
    identifiers = {field["id"] for field in fields}
    directions = set()
    for link in links:
        if not isinstance(link, dict) or not {"start", "end", "kind", "two_way"} <= link.keys():
            raise ValueError("Niekompletny zapis trasy.")
        if link.keys() - {"start", "end", "kind", "two_way", "condition", "source",
                          "roll", "reverse_roll", "direction", "reverse_direction"}:
            raise ValueError("Trasa zawiera nieznane ustawienia.")
        if "condition" in link and not isinstance(link["condition"], str):
            raise ValueError("Adnotacja źródłowa trasy musi być tekstem.")
        start, end = link["start"], link["end"]
        if (not isinstance(start, str) or not isinstance(end, str)
                or start not in identifiers or end not in identifiers or start == end
                or not isinstance(link["kind"], str) or link["kind"] not in LINK_KINDS or type(link["two_way"]) is not bool):
            raise ValueError("Połączenie musi wskazywać dwa różne pola tej planszy.")
        if "source" in link:
            validate_rule(link["source"], identifiers)
        for key in ("roll", "reverse_roll"):
            if key in link and not valid_roll(link[key]):
                raise ValueError("Wynik rzutu musi mieścić się w zakresie 1–6.")
        for key in ("direction", "reverse_direction"):
            if key in link and link[key] not in DIRECTIONS:
                raise ValueError("Nieznany kierunek połączenia.")
        if not link["two_way"] and {"reverse_roll", "reverse_direction"} & link.keys():
            raise ValueError("Ustawienia powrotu wymagają trasy dwukierunkowej.")
        for origin, target, direction, roll in directed_routes(link):
            if roll is not None and roll == movement.get("stay_roll"):
                raise ValueError(f"{origin}: wynik {roll} jest przeznaczony na ponowne badanie pola.")
            key = origin, target, direction, roll
            if key in directions:
                raise ValueError("Takie połączenie już istnieje.")
            directions.add(key)


def validate_board_snapshot(boards) -> None:
    if not isinstance(boards, list):
        raise ValueError("Katalog plansz musi być listą.")
    board_ids = set()
    field_ids = set()
    for board in boards:
        if not isinstance(board, dict) or not isinstance(board.get("id"), str) or not CODE.fullmatch(board["id"]):
            raise ValueError("Plansza wymaga identyfikatora.")
        identifier = board["id"]
        if identifier in board_ids:
            raise ValueError(f"Powtórzony identyfikator planszy {identifier}.")
        board_ids.add(identifier)
        size = board.get("size")
        areas = board.get("areas")
        fields = board.get("fields")
        if (not isinstance(size, list) or len(size) != 2 or any(type(value) is not int or value < 1 for value in size)
                or not isinstance(areas, dict) or not isinstance(fields, list)):
            raise ValueError(f"Plansza {identifier} wymaga poprawnych wymiarów, obszarów i listy pól.")
        if any(not isinstance(key, str) or not CODE.fullmatch(key) or not isinstance(name, str) or not name.strip()
               for key, name in areas.items()):
            raise ValueError(f"Plansza {identifier} zawiera nieprawidłowy obszar.")
        validate_rings(board.get("rings", []), areas, identifier)
        for field in fields:
            if (not isinstance(field, dict) or not isinstance(field.get("id"), str) or not field["id"].strip()
                    or field["id"] in field_ids or not isinstance(field.get("area"), str) or field["area"] not in areas
                    or field.get("review_status", "pending") not in REVIEW_STATUSES):
                raise ValueError(f"Plansza {identifier} zawiera pole o błędnym identyfikatorze, obszarze lub statusie.")
            field_ids.add(field["id"])
            try:
                validate_geometry(field, size)
            except ValueError as error:
                raise ValueError(f"{field['id']} · {error}") from error
        for field in fields:
            validate_field_placement(field, fields)
        validate_links(fields, board.get("links"), board.get("movement", {}))


def audit(layouts, boards) -> None:
    result = validate(boards, layouts)
    for layout, board in zip(layouts, boards, strict=True):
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
