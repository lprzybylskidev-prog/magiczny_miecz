import json
import re
import subprocess
from dataclasses import dataclass
from pathlib import Path
from tempfile import TemporaryDirectory

import PIL
from PIL import Image

from .files import file_sha256, write_json
from .ocr import ScanSource
from .ocr_service import PROJECT, SCANS, WORK, shared_path


CARD_FORMATS = Path(__file__).with_name("data") / "card_formats.json"


@dataclass(frozen=True)
class CardCrop:
    name: str
    box: tuple[int, int, int, int]
    row: int | None = None
    column: int | None = None
    format_name: str | None = None

    def __post_init__(self) -> None:
        if not isinstance(self.name, str) or not re.fullmatch(r"[a-z0-9_]+", self.name):
            raise ValueError("Crop names must use lowercase ASCII letters, digits or underscores.")
        if len(self.box) != 4 or any(type(value) is not int for value in self.box):
            raise ValueError(f"{self.name}: box must contain four integers.")
        x, y, width, height = self.box
        if min(x, y) < 0 or min(width, height) < 1:
            raise ValueError(f"{self.name}: box requires nonnegative origin and positive size.")

    def bounds(self, page_size: tuple[int, int]) -> tuple[int, int, int, int]:
        x, y, width, height = self.box
        if x + width > page_size[0] or y + height > page_size[1]:
            raise ValueError(f"{self.name}: crop {self.box} is outside the {page_size} page.")
        return x, y, x + width, y + height

    def to_record(self, image_path: Path) -> dict[str, object]:
        record = {"image": image_path.name, "sha256": file_sha256(image_path), "box": list(self.box)}
        if self.row is not None:
            record.update(row=self.row, column=self.column)
        return record


@dataclass(frozen=True)
class SheetLayout:
    source: ScanSource
    dpi: int | None
    crops: tuple[CardCrop, ...]

    @classmethod
    def load(cls, path: Path) -> "SheetLayout":
        return cls.from_data(json.loads(path.read_text(encoding="utf-8")), path)

    @classmethod
    def from_data(cls, data: dict, label: Path | str) -> "SheetLayout":
        try:
            source = PROJECT / shared_path(data["source"], SCANS)
            page, dpi = data.get("page"), data.get("dpi")
            if source.suffix.lower() == ".pdf":
                if type(page) is not int or type(dpi) is not int or dpi < 1:
                    raise ValueError("A PDF requires an integer page and positive integer DPI.")
            elif source.suffix.lower() in (".jpg", ".jpeg"):
                if "page" in data or "dpi" in data:
                    raise ValueError("A JPEG uses its native pixels and accepts no page or DPI.")
            else:
                raise ValueError("Expected a PDF or JPEG source.")
            if ("grid" in data) == ("rectangles" in data):
                raise ValueError("Specify exactly one of grid or rectangles.")
            if "grid" in data:
                crops = grid_crops(data["grid"])
            else:
                crops = tuple(
                    CardCrop(item["name"], tuple(item["box"]), format_name=item.get("format"))
                    for item in data["rectangles"]
                )
            if not crops or len({crop.name for crop in crops}) != len(crops):
                raise ValueError("A layout needs at least one crop and unique crop names.")
            return cls(ScanSource(source, page), dpi, crops)
        except (TypeError, KeyError, ValueError) as error:
            raise ValueError(f"Invalid layout {label}: {error}") from error

    def cut(self, layout_path: Path, output: Path) -> None:
        output = PROJECT / shared_path(str(output.resolve()), WORK)
        if output.exists():
            raise FileExistsError(f"Choose a new output directory: {output}")
        output.parent.mkdir(parents=True, exist_ok=True)
        source = self.source.to_record()
        source["file"] = self.source.path.relative_to(PROJECT).as_posix()
        layout_digest = file_sha256(layout_path)
        format_sizes = load_format_sizes(self.crops)
        with TemporaryDirectory(dir=output.parent) as temporary:
            staging = Path(temporary)
            page_path, render = self.prepare_page(staging)
            cards = staging / "cards"
            cards.mkdir()
            with Image.open(page_path) as image:
                render.update(size=list(image.size), pillow=PIL.__version__)
                bounds = [crop.bounds(image.size) for crop in self.crops]
                records = []
                for crop, box in zip(self.crops, bounds):
                    path = cards / f"{crop.name}.png"
                    card = image.crop(box)
                    if card.mode == "CMYK":
                        card = card.convert("RGB")
                    target = format_sizes.get(crop.format_name)
                    if target is not None:
                        card = card.resize(target, Image.Resampling.LANCZOS)
                        card.save(path)
                    else:
                        options = {"dpi": (self.dpi, self.dpi)} if self.dpi is not None else {}
                        card.save(path, **options)
                    record = crop.to_record(path)
                    if target is not None:
                        record.update(format=crop.format_name, size=list(target), resampling="lanczos")
                    records.append(record)
            write_json(cards / "manifest.json", {
                "source": source,
                "layout": {"file": layout_path.as_posix(), "sha256": layout_digest},
                "render": render,
                "crops": records,
            })
            cards.rename(output)

    def prepare_page(self, staging: Path) -> tuple[Path, dict[str, object]]:
        if self.dpi is None:
            return self.source.path, {}
        poppler_version = subprocess.run(
            ["pdftoppm", "-v"], check=True, capture_output=True, text=True,
        ).stderr.splitlines()[0]
        prefix = staging / "page"
        page = str(self.source.page)
        subprocess.run(
            ["pdftoppm", "-f", page, "-l", page, "-r", str(self.dpi), "-singlefile",
             "-png", str(self.source.path), str(prefix)],
            check=True,
        )
        return prefix.with_suffix(".png"), {"dpi": self.dpi, "poppler": poppler_version}


def load_format_sizes(crops: tuple[CardCrop, ...]) -> dict[str, tuple[int, int]]:
    data = json.loads(CARD_FORMATS.read_text(encoding="utf-8"))
    sizes = {}
    for crop in crops:
        name = crop.format_name
        if name is None:
            continue
        if not isinstance(name, str) or name not in data:
            raise ValueError(f"{crop.name}: unknown card format {name!r}.")
        size = data[name]
        if not isinstance(size, list) or len(size) != 2 or any(type(value) is not int or value < 1 for value in size):
            raise ValueError(f"{name}: card format requires positive integer width and height.")
        sizes[name] = tuple(size)
    return sizes


def grid_crops(grid: dict) -> tuple[CardCrop, ...]:
    columns = edges_to_intervals(grid["x_edges"])
    rows = edges_to_intervals(grid["y_edges"])
    format_name = grid.get("format")
    return tuple(
        CardCrop(f"r{row:02d}_c{column:02d}", (left, top, right - left, bottom - top), row, column, format_name)
        for row, (top, bottom) in enumerate(rows, 1)
        for column, (left, right) in enumerate(columns, 1)
    )


def edges_to_intervals(edges: list[int]) -> list[tuple[int, int]]:
    if len(edges) < 2 or any(type(edge) is not int or edge < 0 for edge in edges):
        raise ValueError("Grid edges must contain at least two nonnegative integers.")
    intervals = list(zip(edges, edges[1:]))
    if any(start >= end for start, end in intervals):
        raise ValueError("Grid edges must be strictly increasing.")
    return intervals
