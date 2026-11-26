import json
from collections import Counter

from .card_import import ASSETS, CATALOG, DATA, IMPORT, Card
from .catalog import validate_catalog, validate_source
from .files import file_sha256, write_json
from .ocr_service import PROJECT, WORK, shared_path


def source_key(source: dict) -> tuple:
    return source["file"], source.get("page"), source["row"], source["column"]


def audit_cards(cards: list[Card]) -> None:
    entries = json.loads(CATALOG.read_text(encoding="utf-8"))
    validate_catalog(CATALOG, ASSETS)
    known = {source_key(card.source): card for card in cards}
    scanned_fronts = {key for key, card in known.items() if not card.rear}
    included_fronts = set()
    counts = Counter()
    missing_backs = []
    sources = {}
    for entry in entries:
        source = entry["source"]
        card = known[source_key(source)]
        image = ASSETS / entry["image"]
        if source != card.source or file_sha256(image) != file_sha256(card.image):
            raise ValueError(f"{entry['id']}: artwork or scan metadata disagrees with the cut.")
        if source["file"] not in sources:
            sources[source["file"]] = file_sha256(PROJECT / source["file"])
        if source["sha256"] != sources[source["file"]]:
            raise ValueError(f"{entry['id']}: the source file changed after the cut.")
        if entry["face"] != "awers":
            continue
        kind = f'{entry["set"]}.{entry["type"]}'
        for copy in [source, *entry.get("copies", [])]:
            validate_source(copy)
            key = source_key(copy)
            if key not in scanned_fronts or key in included_fronts or copy != known[key].source:
                raise ValueError(f"{entry['id']}: invalid or reused front source {key}.")
            included_fronts.add(key)
            counts[kind] += 1
        if not entry["back_id"]:
            missing_backs.append(entry["id"])
            if entry["type"] != "upior":
                raise ValueError(f"{entry['id']}: missing a back outside the known Upiór gap.")
        title_file = entry["ocr"].get("title")
        if not title_file:
            raise ValueError(f"{entry['id']}: missing the local OCR record.")
        for path in entry["ocr"].values():
            raw = json.loads((PROJECT / shared_path(path, WORK)).read_text(encoding="utf-8"))
            if raw["source"]["sha256"] != source["sha256"] or raw["source"]["file"] != source["file"]:
                raise ValueError(f"{entry['id']}: OCR source does not match the scan.")
            if file_sha256(PROJECT / shared_path(raw["input"]["file"], WORK)) != raw["input"]["sha256"]:
                raise ValueError(f"{entry['id']}: OCR input does not match the recorded image.")
    expected = json.loads((DATA / "card_audit.json").read_text(encoding="utf-8"))
    expected = Counter({f"{group}.{kind}": count for group, types in expected.items() for kind, count in types.items()})
    if scanned_fronts != included_fronts:
        raise ValueError(f"Unaccounted front sources: {sorted(scanned_fronts - included_fronts)}.")
    if counts != expected:
        raise ValueError(f"Unexpected card counts: {dict(counts - expected)}; missing: {dict(expected - counts)}.")
    if len(missing_backs) != 5:
        raise ValueError(f"Expected five entries with the missing Upiór back, got {len(missing_backs)}.")
    report = {
        "catalog_entries": len(entries), "verified_front_cuts": len(included_fronts),
        "source_files_represented": len(sources), "counts": dict(sorted(counts.items())),
        "missing_backs": missing_backs,
    }
    write_json(IMPORT / "audit.json", report)
    print(f"Validated {len(entries)} catalog entries and {len(included_fronts)} front cuts; {len(missing_backs)} known missing backs.")
