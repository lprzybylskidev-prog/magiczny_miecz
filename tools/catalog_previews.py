import hashlib
import subprocess
from pathlib import Path
from tempfile import TemporaryDirectory

from PIL import Image, ImageDraw

from .card_import import IMPORT
from .ocr_service import WORK


def field_preview(artwork: Path, board: dict, field: dict) -> Path:
    source = field["source"]
    box = source["box"]
    x, y, width, height = (box[key] for key in ("x", "y", "width", "height"))
    if board["source"]["rotation"] == 90:
        x, y, width, height = y, board["size"][1] - x - width, height, width
    xs, ys = zip(*field["polygon"])
    bounds = (min(xs), min(ys), max(xs), max(ys)) if field.get("geometry_edited") else (
        min(x, *xs), min(y, *ys), max(x + width, *xs), max(y + height, *ys),
    )
    rotation = source.get("ocr_rotation", 0)
    stamp = f"{artwork}:{artwork.stat().st_mtime_ns}:{field['polygon']}:{x}:{y}:{width}:{height}:{rotation}:{field.get('geometry_edited')}"
    key = hashlib.sha256(stamp.encode()).hexdigest()
    directory = WORK / "board_import" / "field_previews"
    directory.mkdir(parents=True, exist_ok=True)
    output = directory / f"{key}.jpg"
    if not output.is_file():
        with TemporaryDirectory(dir=directory) as temporary, Image.open(artwork) as image:
            crop = image.crop(bounds)
            left, top = bounds[:2]
            mask = Image.new("L", crop.size)
            draw = ImageDraw.Draw(mask)
            draw.polygon([(px - left, py - top) for px, py in field["polygon"]], fill=255)
            if not field.get("geometry_edited"):
                draw.rectangle((x - left, y - top, x + width - left - 1, y + height - top - 1), fill=255)
            crop = Image.composite(crop, Image.new("RGB", crop.size, "white"), mask)
            if rotation:
                crop = crop.rotate(rotation, resample=Image.Resampling.BICUBIC, expand=True, fillcolor="white")
            preview = Path(temporary) / output.name
            crop.save(preview, quality=94, subsampling=0)
            preview.replace(output)
    return output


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
