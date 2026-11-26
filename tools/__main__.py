import argparse
import os
import subprocess
from pathlib import Path

from .ocr import run_ocr_job
from .ocr_service import PROJECT, send_request


def run_ocr(args: argparse.Namespace) -> None:
    socket_path = os.environ.get("OCR_SOCKET")
    if socket_path:
        send_request(socket_path, {
            "image": workspace_path(args.image),
            "source": workspace_path(args.source),
            "output": workspace_path(args.output),
            "page": args.page,
            "box": args.box,
            "psm": args.psm,
        })
        return

    model_directory = os.environ.get("TESSDATA_PREFIX")
    if not model_directory:
        raise ValueError("Set TESSDATA_PREFIX or run this command in the OCR container.")
    box = tuple(args.box) if args.box is not None else None
    run_ocr_job(Path(model_directory), args.image, args.source, args.output, args.page, box, args.psm)


def workspace_path(path: Path) -> str:
    return Path(os.path.abspath(path)).relative_to(PROJECT).as_posix()


def main() -> None:
    parser = argparse.ArgumentParser(prog="python3 -m tools", description="Game asset tools.")
    commands = parser.add_subparsers(required=True)
    ocr = commands.add_parser("ocr", help="Read a Polish image and save the raw OCR record.")
    ocr.set_defaults(run=run_ocr)
    ocr.add_argument("image", type=Path, help="Image to recognize.")
    ocr.add_argument("--source", type=Path, required=True, help="Original PDF or image.")
    ocr.add_argument("--page", type=int, help="One-based page number in the original PDF.")
    ocr.add_argument(
        "--box", type=int, nargs=4, metavar=("X", "Y", "WIDTH", "HEIGHT"),
        help="Crop location in pixels on the source page image.",
    )
    ocr.add_argument(
        "--psm", type=int, choices=(3, 4, 6, 7, 11), default=3,
        help="Tesseract page segmentation mode (default: 3).",
    )
    ocr.add_argument("--output", type=Path, required=True, help="Destination JSON file.")
    args = parser.parse_args()
    try:
        args.run(args)
    except (OSError, ValueError, subprocess.SubprocessError) as error:
        parser.exit(1, f"Asset tool failed: {error}\n")


if __name__ == "__main__":
    main()
