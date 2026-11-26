import fcntl
import json
import re
import shutil
import unicodedata
from collections import Counter, defaultdict
from dataclasses import dataclass
from difflib import SequenceMatcher
from pathlib import PurePosixPath
from tempfile import NamedTemporaryFile

from PIL import Image, ImageChops, ImageStat

from .card_import import ASSETS, CATALOG, DATA, IMPORT, RULES, Card
from .catalog import review_status, validate_catalog
from .files import write_json
from .ocr_service import PROJECT


BACK_NAMES = {
    "postac": "Postacie", "zdarzenie": "Zdarzenie", "wyposazenie": "Wyposażenie",
    "zaklecie": "Zaklęcie", "grod": "Gród", "jaskinia": "Jaskinia", "krypta": "Krypta Upiorów",
    "labirynt": "Labirynt", "kredyt": "Kredyt", "wyjety": "Wyjęty spod prawa",
    "zakonczenie": "Alternatywne zakończenia", "charakter": "Dobry",
    "kamien": "Zaklęty w Kamień",
    "smok_bialy": "Smok i Księżniczka · biały", "smok_czarny": "Smok i Księżniczka · czarny",
}
HEADERS = ("spotkanie", "miejsce", "nieznajomy", "wrog", "przedmiot", "magiczny przedmiot", "przyjaciel", "zaklecie", "wyposazenie", "typ karty")
DECKS_WITH_SUBTYPES = {"zdarzenie", "grod", "jaskinia", "krypta", "labirynt"}
CARD_DIRECTORIES = {
    "zdarzenie": "zdarzenia", "grod": "karty_grodu", "jaskinia": "karty_jaskini",
    "krypta": "karty_krypty", "labirynt": "karty_labiryntu", "postac": "postacie",
    "pion": "postacie/pionki", "zaklecie": "zaklecia", "wyposazenie": "wyposazenie",
    "kredyt": "kredyty", "upior": "upiory", "wyjety": "wyjeci_spod_prawa",
    "zakonczenie": "alternatywne_zakonczenia", "charakter": "charaktery",
    "kamien": "zakleci_w_kamien", "specjalna": "karty_specjalne",
    "smok_bialy": "karty_specjalne", "smok_czarny": "karty_specjalne",
}
EQUIPMENT_NAMES = {
    "sztylet": "Sztylet", "posiadacz tarczy": "Tarcza", "tarcze tolimana": "Tarcza Tolimana",
    "posiadacz zbroi": "Zbroja", "miecz podczas": "Miecz", "rekawicom": "Rękawice",
}


def plain(value: str) -> str:
    return "".join(
        c for c in unicodedata.normalize("NFD", value.casefold().replace("ł", "l"))
        if not unicodedata.combining(c)
    )


def normalized_text(value: str) -> str:
    return "".join(c for c in plain(value) if c.isalnum())


def display_title(value: str) -> str:
    if not value.isupper():
        return value
    return " ".join(
        word.lower() if index and word.lower() in ("i", "z", "ze", "w", "we", "do", "po", "de", "spod", "na")
        else word.title()
        for index, word in enumerate(value.split())
    )


def card_path(card: Card) -> str:
    return f"{card.sheet.key}/{card.key}"


def rear_id(deck: str) -> str:
    return f"wspolne.{deck}.rewers"


def position(card: Card) -> tuple[int, int]:
    return card.source["row"], card.source["column"]


def stem_id(card: Card) -> str:
    return card.sheet.key.replace("/", ".") + f".{card.key}"


def raw_ref(card: Card, label: str):
    target = card.raw_directory / f"{label}.json"
    if target.is_file():
        data = json.loads(target.read_text(encoding="utf-8"))
        return target.relative_to(PROJECT).as_posix(), data["text"]
    return None, ""


def paired_rear(card: Card, rears: dict) -> Card | None:
    settings = card.sheet.settings.get("pion_back")
    if card.kind != "pion" or not settings:
        return None
    row, column = position(card)
    if settings.get("mirror"):
        column = 6 - column
    return rears.get((settings["sheet"], row + settings.get("row_offset", 0), column))


def deck_for(card: Card, header: str) -> str:
    if card.kind != "talia":
        return card.kind
    head = plain(header)
    if head.startswith(("zaklecie", "typ karty zaklecie")):
        return "zaklecie"
    if head.startswith("wyposazenie"):
        return "wyposazenie"
    return card.sheet.settings["deck"]


def header_subtype(deck: str, header: str) -> str | None:
    if deck not in DECKS_WITH_SUBTYPES:
        return None
    head = plain(header)
    if head.startswith("wrog"):
        for kind in ("bestia", "demon"):
            if re.search(rf"\b{kind}\b", head):
                return f"wrog_{kind}"
        return "wrog"
    if head.startswith(("przedmiot", "magiczny przedmiot")):
        return "przedmiot_magiczny" if "magiczny" in head else "przedmiot"
    for kind in ("spotkanie", "miejsce", "nieznajomy", "przyjaciel"):
        if head.startswith(kind):
            return kind
    return "nieoznaczony"


def entry_for(card: Card, kind: str, name: str, side: str, identifier: str) -> dict:
    return {
        "id": identifier, "set": card.sheet.key.split("/")[0], "type": kind, "face": side,
        "name": name, "text": None, "source": card.source,
    }


def crop_thumbnail(card: Card) -> Image.Image:
    with Image.open(card.image) as image:
        return image.crop((15, 15, image.width - 15, image.height - 15)).convert("L").resize((96, 128), Image.Resampling.LANCZOS)


@dataclass
class Front:
    card: Card
    entry: dict
    thumbnail: Image.Image

    def matches(self, other: "Front") -> bool:
        if self.entry.get("back_id") != other.entry.get("back_id"):
            return False
        first = self.entry["text"] or ""
        second = other.entry["text"] or ""
        if re.findall(r"\d+", first) != re.findall(r"\d+", second):
            return False
        first, second = normalized_text(first), normalized_text(second)
        if SequenceMatcher(None, first, second, autojunk=False).ratio() < 0.94:
            return False
        tolerance = 17 if first == second else 7
        a = self.thumbnail.crop((3, 3, 93, 125))
        b = other.thumbnail
        return any(
            ImageStat.Stat(ImageChops.difference(a, b.crop((3 + dx, 3 + dy, 93 + dx, 125 + dy)))).mean[0] < tolerance
            for dx in (0, -1, 1, -2, 2) for dy in (0, -1, 1, -2, 2)
        )


def front_record(card: Card, patches: dict, rears: dict) -> dict:
    key = card_path(card)
    title_file, title_text = raw_ref(card, "title_clean")
    if title_file is None:
        title_file, title_text = raw_ref(card, "title")
    body_file, body_text = raw_ref(card, "body_clean")
    if body_file is None:
        body_file, body_text = raw_ref(card, "body")
    lines = [line.strip() for line in title_text.splitlines() if line.strip()]
    header = ""
    if len(lines) > 1 and plain(lines[0]).startswith(HEADERS):
        header = lines.pop(0)
    deck = deck_for(card, header)
    kind = deck
    name = " ".join(lines)
    if normalized_text(name) == "nazwakarty":
        name = next((value for hint, value in EQUIPMENT_NAMES.items() if hint in plain(body_text)), name)
    if card.kind == "kredyt":
        name = "Kredyt"
    name = patches.get(key, display_title(name))
    if normalized_text(name) in ("isztukazlota", "1sztukazlota"):
        name = "1 Sztuka Złota"
    if len(name) < 2 or not any(c.isalpha() for c in name):
        name = f"Karta {card.key}"
    pair = paired_rear(card, rears)
    back = rear_id(card.override.get("back", deck))
    if pair is not None:
        back = stem_id(pair)
    elif deck in ("upior", "pion"):
        back = None

    entry = entry_for(card, kind, name, "awers", stem_id(card))
    subtype = header_subtype(deck, header)
    if subtype is not None:
        entry["subtype"] = subtype
    if body_text.strip() and deck not in ("pion", "charakter", "specjalna", "zakonczenie") and card.override.get("ocr") != "entrance":
        body = re.sub(r"(?<=\w)-\n(?=\w)", "", body_text.strip())
        body = re.sub(r"(?<!\w)[I|l](?=\. | (?:punkt|Sztuk))", "1", body)
        body = re.sub(r"(?<=\n)[I|l](?= oznacza)", "1", body)
        entry["text"] = re.sub(r"(MIECZ |MAGIA )[I|l](?=\s|$)", r"\g<1>1", body)
    entry.update(
        back_id=back,
        text_status="review",
        ocr={key: value for key, value in (("title", title_file), ("body", body_file)) if value},
    )
    return entry


def save_art(card: Card, entry: dict) -> None:
    target = ASSETS / entry["image"]
    target.parent.mkdir(parents=True, exist_ok=True)
    with card.image.open("rb") as source, NamedTemporaryFile(dir=target.parent, delete=False) as output:
        staged = target.parent / output.name
        try:
            shutil.copyfileobj(source, output)
            output.close()
            staged.chmod(0o644)
            staged.replace(target)
        finally:
            staged.unlink(missing_ok=True)


def keep_corrections(entries: list[dict]) -> None:
    if not CATALOG.is_file():
        return
    previous = {entry["id"]: entry for entry in json.loads(CATALOG.read_text(encoding="utf-8"))}
    for entry in entries:
        old = previous.get(entry["id"])
        if old and old.get("text_status") == "edited":
            entry.update(name=old["name"], text=old["text"], text_status="edited")
        if old and "review_status" in old and "review_status" in entry:
            entry["review_status"] = old["review_status"]


def link_pawns(entries: list[dict]) -> None:
    pawns = {}
    for entry in entries:
        if entry["face"] != "awers" or entry["type"] != "pion":
            continue
        key = entry["set"], normalized_text(entry["name"])
        if key in pawns:
            raise ValueError(f"Ambiguous pawn within set {key[0]}: {entry['name']}.")
        pawns[key] = entry["id"]

    for entry in entries:
        if entry["face"] != "awers" or entry["type"] != "postac":
            continue
        key = entry["set"], normalized_text(entry["name"])
        if key not in pawns:
            raise ValueError(f"Missing pawn within set {key[0]}: {entry['name']}.")
        entry["pawn_id"] = pawns[key]


def asset_name(value: str) -> str:
    return re.sub(r"[^a-z0-9]+", "_", plain(value)).strip("_")


def preferred_asset_path(entry: dict) -> PurePosixPath:
    kind = entry["type"]
    shared = entry["id"].startswith("wspolne.")
    directory = PurePosixPath("cards", "wspolne" if shared else entry["set"], CARD_DIRECTORIES[kind])
    if subtype := entry.get("subtype"):
        directory /= subtype
    if shared:
        name = f"{kind}_rewers" if kind in ("smok_bialy", "smok_czarny") else "rewers"
    else:
        name = asset_name(entry["name"]) or asset_name(entry["id"])
    return directory / f"{name}.png"


def assign_art_paths(entries: list[dict]) -> None:
    candidates = [preferred_asset_path(entry) for entry in entries]
    totals = Counter(candidates)
    reserved = set(candidates)
    next_variant = Counter()
    for entry, base in zip(entries, candidates):
        path = base
        if totals[base] > 1:
            stat = re.fullmatch(r"(?:miecz|magia)_\d+", asset_name(entry.get("variant", "")))
            if stat:
                path = base.with_stem(f"{base.stem}_{stat[0]}")
            while path in reserved:
                next_variant[base] += 1
                path = base.with_stem(f"{base.stem}_wariant_{next_variant[base]}")
            reserved.add(path)
        entry["image"] = path.as_posix()


def build_catalog(cards: list[Card]) -> None:
    patches = json.loads((DATA / "card_titles.json").read_text(encoding="utf-8"))
    rear_cards = [card for card in cards if card.rear]
    rears = {(card.sheet.key, *position(card)): card for card in rear_cards}
    shared = {card.sheet.settings["back"]: card for card in rear_cards if "back" in card.sheet.settings}
    rears_by_key = {card_path(card): card for card in rear_cards}
    definitions = json.loads(RULES.read_text(encoding="utf-8"))["semantic_backs"]
    shared.update({deck: rears_by_key[key] for deck, key in definitions.items()})
    back_entries = {rear_id(deck): (card, entry_for(card, deck, BACK_NAMES[deck], "rewers", rear_id(deck))) for deck, card in shared.items()}
    named_rears = {stem_id(card): card for card in rear_cards}
    groups = defaultdict(list)
    fronts = []
    missing_back = []
    duplicate_count = 0
    represented = set()
    for card in cards:
        if card.rear:
            continue
        entry = front_record(card, patches, rears)
        identifier = entry["back_id"]
        if identifier in named_rears and identifier not in back_entries:
            back = named_rears[identifier]
            back_entries[identifier] = (back, entry_for(back, entry["type"], entry["name"] + " · rewers", "rewers", identifier))
        if identifier not in back_entries:
            missing_back.append({"id": entry["id"], "name": entry["name"], "deck": entry["type"], "source": entry["source"]})
            entry["back_id"] = None
        key = (entry["set"], entry["type"], normalized_text(entry["name"]))
        front = Front(card, entry, crop_thumbnail(card))
        match = next((candidate for candidate in groups[key] if candidate.matches(front)), None)
        represented.add(card_path(card))
        if match:
            match.entry.setdefault("copies", []).append(entry["source"])
            duplicate_count += 1
        else:
            groups[key].append(front)
            fronts.append(front)
    entries = [front.entry for front in fronts] + [entry for _, entry in back_entries.values()]
    for front in fronts:
        if front.entry["type"] != "pion":
            front.entry["review_status"] = review_status(front.entry)
    link_pawns(entries)
    for same_name in groups.values():
        if len(same_name) > 1:
            for front in same_name:
                text = front.entry["text"] or ""
                stat = re.match(r"(MIECZ|MAGIA) (\d+)\b", text, flags=re.IGNORECASE)
                if stat:
                    front.entry["variant"] = f"{stat[1].title()} {stat[2]}"
                else:
                    row, column = position(front.card)
                    sheet = front.card.sheet.key.split("/")[1]
                    front.entry["variant"] = f"{sheet.replace('_', ' ')} · {row}/{column}"
    assign_art_paths(entries)
    for front in fronts:
        save_art(front.card, front.entry)
    for card, entry in back_entries.values():
        save_art(card, entry)
    with (IMPORT / "catalog.lock").open("a") as lock:
        fcntl.flock(lock, fcntl.LOCK_EX)
        keep_corrections(entries)
        draft = ASSETS / ".cards.build.json"
        try:
            write_json(draft, entries)
            validate_catalog(draft, ASSETS)
            draft.replace(CATALOG)
        finally:
            draft.unlink(missing_ok=True)
    source_cells = Counter()
    for front in fronts:
        entry = front.entry
        source_cells[f'{entry["set"]}.{entry["type"]}'] += 1 + len(entry.get("copies", []))
    report = {
        "front_cuts": len(represented), "front_entries": len(fronts), "back_entries": len(back_entries),
        "consolidated_copies": duplicate_count, "missing_backs": missing_back,
        "sets": dict(Counter(front.entry["set"] for front in fronts)),
        "source_cells": dict(source_cells),
        "unresolved_titles": [front.entry["id"] for front in fronts if front.entry["name"].startswith("Karta r")],
    }
    write_json(IMPORT / "coverage.json", report)
    print(json.dumps({key: value for key, value in report.items() if key not in ("missing_backs", "source_cells")}, ensure_ascii=False, indent=2))
