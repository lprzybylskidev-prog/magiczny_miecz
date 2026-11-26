import hashlib
import json
import subprocess
from dataclasses import dataclass
from pathlib import Path
from tempfile import NamedTemporaryFile


def file_sha256(path: Path) -> str:
    with path.open("rb") as file:
        return hashlib.file_digest(file, "sha256").hexdigest()


@dataclass(frozen=True)
class ScanSource:
    path: Path
    page: int | None = None
    box: tuple[int, int, int, int] | None = None

    def __post_init__(self) -> None:
        if not self.path.is_file():
            raise FileNotFoundError(f"Source file not found: {self.path}")
        if self.path.suffix.lower() == ".pdf":
            if self.page is None or self.page < 1:
                raise ValueError("A PDF source requires a positive --page number.")
        elif self.page is not None:
            raise ValueError("--page applies only to PDF sources.")
        if self.box is not None:
            x, y, width, height = self.box
            if min(x, y) < 0 or min(width, height) < 1:
                raise ValueError("--box requires nonnegative X and Y and positive WIDTH and HEIGHT.")

    def to_record(self) -> dict[str, object]:
        record: dict[str, object] = {"file": self.path.as_posix(), "sha256": file_sha256(self.path)}
        if self.page is not None:
            record["page"] = self.page
        if self.box is not None:
            record["box"] = dict(zip(("x", "y", "width", "height"), self.box))
        return record


@dataclass(frozen=True)
class TesseractOcr:
    model_directory: Path
    page_segmentation_mode: int = 3

    def recognize(self, image: Path, source: ScanSource) -> dict[str, object]:
        language = "pol"
        engine_mode = 1
        model = self.model_directory / f"{language}.traineddata"
        image_digest = file_sha256(image)
        model_digest = file_sha256(model)
        source_record = source.to_record()
        version = self._run("--version").splitlines()[0]
        text = self._run(
            str(image.resolve()), "stdout",
            "--tessdata-dir", str(self.model_directory),
            "-l", language,
            "--oem", str(engine_mode),
            "--psm", str(self.page_segmentation_mode),
        )
        return {
            "source": source_record,
            "input": {"file": image.as_posix(), "sha256": image_digest},
            "ocr": {
                "engine": version,
                "language": language,
                "model": model.name,
                "model_sha256": model_digest,
                "oem": engine_mode,
                "psm": self.page_segmentation_mode,
            },
            "text": text,
        }

    @staticmethod
    def _run(*arguments: str) -> str:
        return subprocess.run(
            ["tesseract", *arguments], check=True, stdout=subprocess.PIPE, encoding="utf-8", timeout=240
        ).stdout


def write_ocr_record(path: Path, record: dict[str, object]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    file = NamedTemporaryFile(mode="w", encoding="utf-8", dir=path.parent, delete=False)
    temporary_path = Path(file.name)
    try:
        with file:
            json.dump(record, file, ensure_ascii=False, indent=2)
            file.write("\n")
        temporary_path.replace(path)
    finally:
        temporary_path.unlink(missing_ok=True)


def run_ocr_job(
    model_directory: Path, image: Path, source: Path, output: Path,
    page: int | None, box: tuple[int, int, int, int] | None, psm: int,
) -> None:
    if output.suffix.lower() != ".json":
        raise ValueError("--output must be a JSON file.")
    scan = ScanSource(source, page, box)
    engine = TesseractOcr(model_directory, psm)
    write_ocr_record(output, engine.recognize(image, scan))
