import hashlib
import json
import os
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass
from functools import cached_property
from pathlib import Path

from PIL import Image, ImageFilter, ImageOps, ImageStat

from .files import file_sha256, write_json
from .ocr_service import PROJECT, SOCKET_PATH, WORK, send_request
from .sheets import SheetLayout, load_format_sizes


DATA = Path(__file__).with_name("data")
RULES = DATA / "card_sheets.json"
IMPORT = WORK / "card_import"
KINDS = dict(p="pion", c="postac", k="kredyt", d="zdarzenie", g="wyjety", s="kamien", a="charakter", m="specjalna")
OCR_PROFILES = {
    "postac": (
        ("title_clean", (0.06, 0.007, 0.94, 0.077), 7, "ink"),
        ("body_clean", (0.105, 0.086, 0.9, 0.925), 11),
        ("character_info", (0.49, 0.09, 0.883, 0.228), 6),
        ("sword", (0.006, 0.103, 0.094, 0.39), 7, "side"),
        ("magic", (0.006, 0.59, 0.094, 0.9), 7, "side"),
    ),
    "kredyt": (
        ("title_clean", (0.17, 0.11, 0.83, 0.21), 7),
        ("body_clean", (0.135, 0.235, 0.865, 0.885), 6),
    ),
    "charakter": (("title_clean", (0.26, 0.13, 0.74, 0.46), 7),),
    "pion": (("title_clean", (0.18, 0.046, 0.84, 0.198), 6, "ink"),),
    "ending": (("title_clean", (0.04, 0.02, 0.96, 0.208), 6, "ink"),),
    "entrance": (("title_clean", (0.04, 0.008, 0.96, 0.156), 6),),
    "upior": (
        ("title_clean", (0.04, 0.0, 0.96, 0.07), 7),
        ("body_clean", (0.04, 0.497, 0.96, 0.98), 6),
    ),
    "upior_magia": (
        ("title", (0.04, 0.008, 0.96, 0.14), 6),
        ("body_clean", (0.04, 0.46, 0.96, 0.98), 6),
    ),
    "default": (
        ("title", (0.04, 0.008, 0.96, 0.14), 6),
        ("order", (0.39, 0.005, 0.61, 0.071), 7, "ink"),
        ("body", (0.04, 0.56, 0.96, 0.98), 6),
    ),
}


@dataclass(frozen=True)
class Sheet:
    key: str
    settings: dict
    layout: Path
    geometry: SheetLayout

    @cached_property
    def directory(self) -> Path:
        cache = IMPORT / "cuts" / self.key
        if not cache.exists():
            return cache
        manifest = json.loads((cache / "manifest.json").read_text(encoding="utf-8"))
        layout_digest = file_sha256(self.layout)
        source_digest = file_sha256(self.geometry.source.path)
        sizes = load_format_sizes(self.geometry.crops)
        if (manifest["layout"]["sha256"] == layout_digest
                and manifest["source"]["sha256"] == source_digest
                and all(not crop.get("format") or tuple(crop.get("size", ())) == tuple(sizes.get(crop["format"], ()))
                        for crop in manifest["crops"])):
            return cache
        fingerprint = hashlib.sha256(json.dumps([layout_digest, source_digest, sizes], sort_keys=True).encode())
        return IMPORT / "cuts_by_source" / fingerprint.hexdigest() / self.key

    @property
    def ocr_directory(self) -> Path:
        if self.directory.is_relative_to(IMPORT / "cuts"):
            return IMPORT / "ocr" / self.key
        return IMPORT / "ocr_by_source" / self.directory.relative_to(IMPORT / "cuts_by_source")

    def cut(self) -> None:
        if not self.directory.exists():
            self.geometry.cut(self.layout.relative_to(PROJECT), self.directory)

    def candidates(self):
        manifest = json.loads((self.directory / "manifest.json").read_text(encoding="utf-8"))
        for index, region in enumerate(manifest["crops"]):
            row, column = region.get("row"), region.get("column")
            if row is None:
                columns = len(self.settings.get("cells", ["x"])[0])
                row, column = index // columns + 1, index % columns + 1
            if "cells" in self.settings:
                cell = self.settings["cells"][row - 1][column - 1]
                kind = "rewers" if cell == "b" else KINDS.get(cell)
                if kind is None:
                    continue
            else:
                kind = self.settings.get("kind", "rewers")
            if "back" in self.settings and index != 0:
                continue
            image = self.directory / region["image"]
            with Image.open(image) as png:
                interior = png.crop((15, 15, png.width - 15, png.height - 15)).convert("L")
                if ImageStat.Stat(interior).mean[0] > 252:
                    continue
            source = manifest["source"] | {
                "row": row, "column": column, "box": region["box"], "size": manifest["render"]["size"],
            }
            if "dpi" in manifest["render"]:
                source["dpi"] = manifest["render"]["dpi"]
            override = self.settings.get("overrides", {}).get(f"r{row:02}_c{column:02}", {})
            yield Card(self, image, override.get("kind", kind), source, override)


@dataclass(frozen=True)
class Card:
    sheet: Sheet
    image: Path
    kind: str
    source: dict
    override: dict

    @property
    def rear(self) -> bool:
        return self.kind == "rewers" or "back" in self.sheet.settings or self.sheet.settings.get("back_sheet", False)

    @property
    def key(self) -> str:
        return f'r{self.source["row"]:02}_c{self.source["column"]:02}'

    @property
    def raw_directory(self) -> Path:
        return self.sheet.ocr_directory / self.key

    def ocr(self, refresh: bool = False) -> None:
        if self.rear:
            return
        profile = self.override.get("ocr", self.kind)
        with Image.open(self.image) as card:
            for region in OCR_PROFILES.get(profile, OCR_PROFILES["default"]):
                self.read_region(card, *region, refresh=refresh)

    def read_region(
        self, card: Image.Image, label: str, relative_box: tuple[float, ...], psm: int,
        mode: str = "gray", *, refresh: bool = False,
    ) -> None:
        directory = self.raw_directory
        result = directory / f"{label}.json"
        if result.exists() and not refresh:
            return
        directory.mkdir(parents=True, exist_ok=True)
        image = directory / f"{label}.png"
        left, top, right, bottom = relative_box
        crop = card.crop(tuple(round(axis * size) for axis, size in zip(relative_box, (card.width, card.height) * 2)))
        crop = crop.convert("L")
        if mode == "side":
            crop = crop.transpose(Image.Transpose.ROTATE_90)
            # The lettering has a white outline on its colored background.
            crop = crop.point(lambda value: 0 if value > 205 else 255)
            crop = crop.filter(ImageFilter.MinFilter(3))
            crop = ImageOps.expand(crop, border=12, fill=255)
        elif mode == "ink":
            crop = crop.point(lambda value: 0 if value < 65 else 255).filter(ImageFilter.MinFilter(3))
            crop = ImageOps.expand(crop, border=10, fill=255)
        else:
            crop = ImageOps.autocontrast(crop)
        crop.save(image)
        x, y, width, height = self.source["box"]
        new_left, new_top = round(left * width), round(top * height)
        region = [x + new_left, y + new_top, round(right * width) - new_left, round(bottom * height) - new_top]
        send_request(os.environ.get("OCR_SOCKET", SOCKET_PATH), {
            "image": image.relative_to(PROJECT).as_posix(), "source": self.source["file"],
            "page": self.source.get("page"), "output": result.relative_to(PROJECT).as_posix(),
            "box": region, "psm": psm,
        })


def load_sheets() -> list[Sheet]:
    settings = json.loads(RULES.read_text(encoding="utf-8"))
    sheets = []
    for key, entry in settings["sheets"].items():
        if "layout" in entry:
            file = DATA / "sheets" / f'{entry["layout"]}.json'
            geometry = SheetLayout.load(file)
        else:
            file = IMPORT / "layouts" / f"{key}.json"
            data = {key: entry[key] for key in ("source", "page", "dpi", "grid")}
            if isinstance(data["grid"], str):
                data["grid"] = settings["grids"][data["grid"]]
            if not file.exists() or json.loads(file.read_text(encoding="utf-8")) != data:
                write_json(file, data)
            geometry = SheetLayout.from_data(data, key)
        sheets.append(Sheet(key, entry, file, geometry))
    return sheets


def cut_sheets(sheets: list[Sheet], jobs: int) -> None:
    with ThreadPoolExecutor(max_workers=jobs) as pool:
        for sheet, _ in zip(sheets, pool.map(Sheet.cut, sheets)):
            print(sheet.key, flush=True)


def read_cards(cards: list[Card], jobs: int, refresh: bool = False) -> None:
    fronts = [card for card in cards if not card.rear]
    with ThreadPoolExecutor(max_workers=jobs) as pool:
        for index, _ in enumerate(pool.map(lambda card: card.ocr(refresh), fronts), 1):
            if index % 50 == 0 or index == len(fronts):
                print(f"OCR {index}/{len(fronts)}", flush=True)
