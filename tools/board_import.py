import json
import os
import subprocess
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass
from pathlib import Path
from tempfile import TemporaryDirectory

from PIL import Image, ImageChops, ImageOps, __version__ as pillow_version

from .files import file_sha256, write_json
from .ocr_service import PROJECT, SOCKET_PATH, WORK, send_request

ASSETS = PROJECT / "game/assets"
CATALOG = ASSETS / "boards.json"
IMPORT = WORK / "board_import"
LAYOUTS = Path(__file__).with_name("data") / "boards.json"


def relative(path: Path) -> str:
    return path.relative_to(PROJECT).as_posix()


@dataclass(frozen=True)
class BoardLayout:
    data: dict

    @property
    def id(self) -> str:
        return self.data["id"]

    @property
    def source(self) -> Path:
        return PROJECT / self.data["source"]

    @property
    def image(self) -> Path:
        return ASSETS / "boards" / f"{self.id}.jpg"

    @property
    def work(self) -> Path:
        return IMPORT / self.id

    def render(self, renderer: str) -> None:
        self.work.mkdir(parents=True, exist_ok=True)
        self.image.parent.mkdir(parents=True, exist_ok=True)
        raster = self.work / "page.png"
        render_page(self.source, self.data["page"], self.data["dpi"], raster)
        with TemporaryDirectory(dir=self.image.parent) as directory:
            temporary = Path(directory) / self.image.name
            with Image.open(raster) as source:
                oriented = source.rotate(self.data["rotation"], expand=True)
                oriented.save(temporary, quality=94, subsampling=0)
            temporary.replace(self.image)
        write_json(self.work / "render.json", {
            "source_sha256": file_sha256(self.source), "image_sha256": file_sha256(self.image),
            "raster_sha256": file_sha256(raster), "page": self.data["page"], "dpi": self.data["dpi"],
            "rotation": self.data["rotation"], "renderer": renderer, "pillow": pillow_version,
        })

    def verify_render(self) -> dict:
        metadata = load(self.work / "render.json")
        if (metadata["source_sha256"] != file_sha256(self.source)
                or metadata["image_sha256"] != file_sha256(self.image)
                or any(metadata[key] != self.data[key] for key in ("page", "dpi", "rotation"))):
            raise ValueError(f"{self.id}: scan or render changed, run boards render.")
        return metadata

    def read_fields(self, pool: ThreadPoolExecutor, refresh: bool) -> None:
        metadata = self.verify_render()
        raster = self.work / "page.png"
        if metadata["raster_sha256"] != file_sha256(raster):
            raise ValueError(f"{self.id}: raster changed, run boards render.")
        with Image.open(raster) as source:
            oriented = source.rotate(self.data["rotation"], expand=True)
            oriented.load()
            list(pool.map(
                lambda field: self.read(field, oriented, source.width, metadata["source_sha256"], refresh),
                self.data["fields"],
            ))

    def ocr_path(self, field: dict) -> Path:
        return self.work / f'{field["id"]}.json'

    def read(self, field: dict, oriented: Image.Image, source_width: int, source_digest: str, refresh: bool) -> None:
        output = self.ocr_path(field)
        image = output.with_suffix(".png")
        x, y, width, height = self.scale_box(field["ocr_box"], oriented.size)
        crop = oriented.crop((x, y, x + width, y + height))
        angle = field.get("ocr_rotation", 0)
        if angle:
            crop = crop.rotate(angle, resample=Image.Resampling.BICUBIC, expand=True, fillcolor="white")
        if self.id == "jaskinia" and field["id"] != "wejscie":
            crop = ImageOps.invert(crop.convert("L")).point(lambda value: 0 if value < 118 else 255)
        elif self.id in ("labirynt_magow", "krypta_upiorow"):
            red, green, blue = crop.convert("RGB").split()
            crop = ImageChops.lighter(ImageChops.lighter(red, green), blue)
            crop = crop.point(lambda value: 0 if value < 100 else 255)
        crop = ImageOps.expand(crop, border=16, fill="white")
        crop.save(image)
        box = self.unrotate_box((x, y, width, height), source_width)
        recognize(image, self.source, output, self.data["page"], box, field.get("ocr_psm", 6), source_digest, refresh)

    def unrotate_box(self, box, source_width: int) -> list[int]:
        x, y, width, height = box
        # Source coordinates refer to the PDF raster before browser orientation.
        if self.data["rotation"] == 90:
            return [source_width - y - height, x, height, width]
        return [x, y, width, height]

    def scale_point(self, point, size):
        return [round(value * limit / base) for value, limit, base in
                zip(point, size, self.data["reference_size"], strict=True)]

    def scale_box(self, box, size):
        x, y, width, height = box
        left, top = self.scale_point((x, y), size)
        right, bottom = self.scale_point((x + width, y + height), size)
        return left, top, right - left, bottom - top

    def record(self, previous: dict) -> dict:
        render = self.verify_render()
        with Image.open(self.image) as artwork:
            size = artwork.size
        old_fields = {field["id"]: field for field in previous.get("fields", [])}
        fields = [self.field_record(field, size, old_fields) for field in self.data["fields"]]
        for field in fields:
            old = old_fields.get(field["id"], {})
            if old.get("geometry_edited"):
                if list(size) != previous["size"] or render["rotation"] != previous["source"]["rotation"]:
                    raise ValueError(f"{self.id}: board dimensions or orientation changed with saved geometry edits.")
                field.update(polygon=old["polygon"], pawn=old["pawn"], geometry_edited=True)
        links = [
            {**link, "start": self.field_id(link["start"]), "end": self.field_id(link["end"])}
            for link in self.data["links"]
        ]
        if previous.get("links_edited"):
            links = previous["links"]
        return {
            "id": self.id, "name": self.data["name"],
            "image": self.image.relative_to(ASSETS).as_posix(),
            "size": list(size), "source": {
                "file": relative(self.source), "page": self.data["page"], "dpi": self.data["dpi"],
                "rotation": render["rotation"], "sha256": render["source_sha256"],
                "image_sha256": render["image_sha256"], "renderer": render["renderer"], "pillow": render["pillow"],
            },
            "areas": self.data["areas"], "fields": fields, "links": links,
            **({"links_edited": True} if previous.get("links_edited") else {}),
        }

    def field_id(self, identifier: str) -> str:
        return identifier if "." in identifier else f"{self.id}.{identifier}"

    def field_record(self, field: dict, size, previous: dict) -> dict:
        identifier = self.field_id(field["id"])
        raw = load(self.ocr_path(field))
        source_width = size[1] if self.data["rotation"] == 90 else size[0]
        box = self.unrotate_box(self.scale_box(field["ocr_box"], size), source_width)
        if box != list(raw["source"]["box"].values()):
            raise ValueError(f"{identifier}: OCR crop changed, run boards ocr.")
        lines = raw["text"].strip().splitlines()
        name = field["name"]
        text = field.get("text")
        if text is None:
            start, end = field["body_slice"]
            text = "\n".join(lines[start:end]).strip()
        record = {
            "id": identifier, "area": field["area"], "name": name, "text": text,
            "text_status": "ocr", "polygon": [self.scale_point(p, size) for p in field["polygon"]],
            "pawn": self.scale_point(field.get("pawn") or [
                sum(values) / len(values) for values in zip(*field["polygon"])
            ], size),
            "source": {**raw["source"], "dpi": self.data["dpi"], "ocr_rotation": field.get("ocr_rotation", 0)},
            "ocr": {"body": relative(self.ocr_path(field))},
        }
        if "rules" in field:
            record["rules"] = [dict(rule, ocr=relative(rule_ocr_path(rule))) for rule in field["rules"]]
        old = previous.get(identifier, {})
        record["review_status"] = old.get("review_status", "pending")
        if old.get("text_status") == "edited":
            record.update(name=old["name"], text=old["text"], text_status="edited")
        return record


def load(path: Path):
    return json.loads(path.read_text(encoding="utf-8"))


def render_page(source: Path, page: int, dpi: int, output: Path) -> None:
    output.parent.mkdir(parents=True, exist_ok=True)
    with TemporaryDirectory(dir=output.parent) as directory, output.with_suffix(".render.log").open("wb") as log:
        temporary = Path(directory) / "page"
        subprocess.run([
            "pdftoppm", "-f", str(page), "-l", str(page), "-r", str(dpi),
            "-singlefile", "-png", str(source), str(temporary),
        ], check=True, stderr=log, timeout=180)
        temporary.with_suffix(".png").replace(output)


def recognize(image, source, output, page, box, psm, source_digest, refresh) -> None:
    if output.is_file() and not refresh:
        previous = load(output)
        previous_box = previous["source"].get("box")
        if (previous["input"]["sha256"] == file_sha256(image)
                and previous["source"]["sha256"] == source_digest
                and previous["source"]["page"] == page
                and (list(previous_box.values()) if previous_box else None) == box
                and previous["ocr"]["psm"] == psm):
            return
    send_request(os.environ.get("OCR_SOCKET", SOCKET_PATH), {
        "image": relative(image), "source": relative(source),
        "output": relative(output), "box": box, "page": page, "psm": psm,
    })


def rule_ocr_path(rule: dict) -> Path:
    source = Path(rule["file"])
    return IMPORT / "rules" / source.parent.name / f'{source.stem}_{rule["page"]}.json'


def rule_sources(layouts):
    rules = {}
    for layout in layouts:
        for field in layout.data["fields"]:
            for rule in field.get("rules", []):
                rules[rule_ocr_path(rule)] = rule
        for transition in layout.data["links"]:
            rule = transition.get("source", {})
            if "file" in rule:
                rules[rule_ocr_path(rule)] = rule
    return rules


def read_rule_source(rule: dict, refresh: bool) -> None:
    output = rule_ocr_path(rule)
    source = PROJECT / rule["file"]
    image = output.with_suffix(".png")
    page = rule["page"]
    render_page(source, page, 300 if source.stem.startswith("tabela_") else 150, image)
    recognize(image, source, output, page, None, 3, file_sha256(source), refresh)


def import_boards(action: str, jobs: int, refresh: bool) -> None:
    layouts = [BoardLayout(data) for data in load(LAYOUTS)]
    if action in ("all", "render"):
        renderer = subprocess.run(["pdftoppm", "-v"], capture_output=True, text=True, check=True).stderr.splitlines()[0]
        for layout in layouts:
            layout.render(renderer)
    if action in ("all", "ocr"):
        with ThreadPoolExecutor(max_workers=jobs) as pool:
            for layout in layouts:
                layout.read_fields(pool, refresh)
                print(f"OCR ready: {layout.id}", flush=True)
            list(pool.map(lambda rule: read_rule_source(rule, refresh), rule_sources(layouts).values()))
    if action in ("all", "build"):
        from .board_catalog import build

        build(layouts)
    if action in ("all", "audit"):
        from .board_catalog import audit

        audit(layouts)
