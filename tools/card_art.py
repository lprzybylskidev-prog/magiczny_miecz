import hashlib
import json
from io import BytesIO
from pathlib import Path
from tempfile import NamedTemporaryFile

from PIL import Image, ImageOps

from .catalog import CatalogEntry


UPLOAD_LIMIT = 16 * 1024 * 1024
ROLES = ("front", "back", "pawn-front", "pawn-back")
FORMATS = json.loads((Path(__file__).with_name("data") / "card_formats.json").read_text(encoding="utf-8"))


def artwork_at(entries: dict, owner: dict, role: str) -> dict | None:
    pawn = entries.get(owner.get("pawn_id"))
    if role == "front":
        return owner
    if role == "back":
        return entries.get(owner.get("back_id"))
    if role == "pawn-front":
        return pawn
    return entries.get(pawn.get("back_id")) if pawn else None


def upload_artwork(
    entries: dict, owner: dict, role: str, image_bytes: bytes, filename: str,
    previous, assets: Path, prepared: dict | None = None,
) -> list[dict]:
    if role not in ROLES or owner["face"] != "awers" or owner["type"] == "pion":
        raise ValueError("Wybierz stronę karty.")
    if role.startswith("pawn") and owner["type"] != "postac":
        raise ValueError("Grafika pionka jest dostępna dla postaci.")
    current = artwork_at(entries, owner, role)
    if (current["image"] if current else None) != previous:
        raise ArtworkConflict("Grafika została zmieniona. Odśwież widok przed zapisem.")

    pawn = artwork_at(entries, owner, "pawn-front")
    if role == "pawn-back" and not pawn:
        raise ValueError("Najpierw dodaj awers pionka.")
    paired = {
        "front": artwork_at(entries, owner, "back"),
        "back": owner,
        "pawn-front": artwork_at(entries, owner, "pawn-back"),
        "pawn-back": pawn,
    }
    large = owner["type"] in ("postac", "kredyt") and not role.startswith("pawn")
    fallback = tuple(FORMATS["large_card" if large else "small_card"])
    size = artwork_size(assets, (paired[role], current), fallback)
    if prepared is None:
        prepared = {}
    if size not in prepared:
        png = normalize_upload(image_bytes, size)
        digest = hashlib.sha256(png).hexdigest()
        path = Path("catalog_art", f"{digest}.png")
        publish_artwork(assets, path, png)
        prepared[size] = path.as_posix(), digest
    path, digest = prepared[size]
    key = role.replace("-", "_")

    if role in ("front", "pawn-front") and current:
        saved = current.copy()
    else:
        saved = dict(current or {}, id=f"{owner['id']}.edycja_{key}", set=owner["set"], added_in_editor=True)
        if current and saved["id"] != current["id"]:
            saved.pop("uuid", None)
        saved.update(
            type="pion" if role.startswith("pawn") else owner["type"],
            face="awers" if role == "pawn-front" else "rewers",
            name=f"{owner['name']} · " + {"back": "rewers", "pawn-front": "pionek", "pawn-back": "rewers pionka"}[role],
            text=None,
        )
    saved.update(image=path, uploaded_art={
        "file": Path(filename.replace("\\", "/")).name[:255],
        "sha256": digest,
    })
    if role == "front":
        changed = [saved]
    elif role == "back":
        changed = [dict(owner, back_id=saved["id"]), saved]
    elif role == "pawn-front":
        changed = [dict(owner, pawn_id=saved["id"]), saved]
    else:
        changed = [owner, dict(pawn, back_id=saved["id"]), saved]
    CatalogEntry.load(saved, assets)
    for entry in changed:
        entries[entry["id"]] = entry
    return changed


def artwork_size(assets: Path, references: tuple, fallback: tuple[int, int]) -> tuple[int, int]:
    for reference in references:
        if reference:
            try:
                with Image.open(assets / reference["image"]) as image:
                    return image.size
            except OSError:
                continue
    return fallback


def publish_artwork(assets: Path, path: Path, data: bytes) -> None:
    target = assets / path
    if not target.resolve().is_relative_to(assets):
        raise ValueError("Nieprawidłowa ścieżka grafiki.")
    target.parent.mkdir(parents=True, exist_ok=True)
    with NamedTemporaryFile(dir=target.parent, delete=False) as staged:
        staged_path = Path(staged.name)
        try:
            staged.write(data)
            staged.close()
            staged_path.chmod(0o644)
            staged_path.replace(target)
        finally:
            staged_path.unlink(missing_ok=True)


class ArtworkConflict(ValueError):
    pass


def normalize_upload(data: bytes, size: tuple[int, int]) -> bytes:
    try:
        with Image.open(BytesIO(data), formats=["PNG", "JPEG", "WEBP"]) as image:
            if image.width * image.height > 30_000_000 or getattr(image, "is_animated", False):
                raise ValueError("Wybierz pojedynczą grafikę do 30 megapikseli.")
            oriented = ImageOps.exif_transpose(image)
            rgba = oriented.convert("RGBA")
            scaled = ImageOps.contain(rgba, size, Image.Resampling.LANCZOS)
            output = Image.new("RGBA", size)
            output.paste(scaled, ((size[0] - scaled.width) // 2, (size[1] - scaled.height) // 2))
            buffer = BytesIO()
            output.save(buffer, "PNG")
            return buffer.getvalue()
    except (OSError, SyntaxError, Image.DecompressionBombError) as error:
        raise ValueError("Plik musi być poprawnym obrazem PNG, JPEG lub WebP.") from error
