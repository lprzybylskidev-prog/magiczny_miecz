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


def run_cut(args: argparse.Namespace) -> None:
    from .sheets import SheetLayout

    SheetLayout.load(args.layout).cut(args.layout, args.output)


def run_validate(args: argparse.Namespace) -> None:
    from .catalog import validate_catalog

    count = validate_catalog(args.catalog, args.images)
    print(f"Validated {count} catalog entries.")


def run_cards(args: argparse.Namespace) -> None:
    from .card_audit import audit_cards
    from .card_catalog import build_catalog
    from .card_import import cut_sheets, load_sheets, read_cards

    sheets = load_sheets()
    if args.action in ("all", "cut"):
        cut_sheets(sheets, args.jobs)
    if args.action != "cut":
        cards = [card for sheet in sheets for card in sheet.candidates()]
        if args.action in ("all", "ocr"):
            read_cards(cards, args.jobs, refresh=args.refresh_ocr)
        if args.action in ("all", "build"):
            build_catalog(cards)
        if args.action in ("all", "audit"):
            audit_cards(cards)


def run_boards(args: argparse.Namespace) -> None:
    from .board_import import import_boards

    import_boards(args.action, args.jobs, args.refresh_ocr)


def run_browse(args: argparse.Namespace) -> None:
    from .card_viewer import serve

    serve(args.port, args.catalog, args.images, args.boards_catalog)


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
    cut = commands.add_parser("cut", help="Cut a PDF or JPEG sheet into PNG files with a manifest.")
    cut.set_defaults(run=run_cut)
    cut.add_argument("layout", type=Path, help="JSON file describing the source and crop layout.")
    cut.add_argument("--output", type=Path, required=True, help="New directory under asset_sources/pliki_robocze.")
    validate = commands.add_parser("validate", help="Validate catalog entries, artwork and source references.")
    validate.set_defaults(run=run_validate)
    validate.add_argument("catalog", type=Path, help="Catalog JSON file.")
    validate.add_argument("--images", type=Path, default=PROJECT / "game/assets", help="Root of catalog artwork.")
    cards = commands.add_parser("cards", help="Import the configured card sheets.")
    cards.set_defaults(run=run_cards)
    cards.add_argument("action", choices=("all", "cut", "ocr", "build", "audit"))
    cards.add_argument("--jobs", type=int, default=8)
    cards.add_argument("--refresh-ocr", action="store_true", help="Replace previous raw OCR results.")
    boards = commands.add_parser("boards", help="Import and audit the board catalog.")
    boards.set_defaults(run=run_boards)
    boards.add_argument("action", choices=("all", "render", "ocr", "build", "audit"))
    boards.add_argument("--jobs", type=int, default=4)
    boards.add_argument("--refresh-ocr", action="store_true")
    browse = commands.add_parser("browse", help="Open the local card and board catalog editor.")
    browse.set_defaults(run=run_browse)
    browse.add_argument("--port", type=int, default=8765)
    browse.add_argument("--catalog", type=Path, default=PROJECT / "game/assets/cards.json")
    browse.add_argument("--boards-catalog", type=Path, default=PROJECT / "game/assets/boards.json")
    browse.add_argument("--images", type=Path, default=PROJECT / "game/assets")
    args = parser.parse_args()
    try:
        args.run(args)
    except (OSError, ValueError, subprocess.SubprocessError) as error:
        parser.exit(1, f"Asset tool failed: {error}\n")


if __name__ == "__main__":
    main()
