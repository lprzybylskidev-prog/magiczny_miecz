import argparse
import fcntl
import json
import os
import sqlite3
import subprocess
from contextlib import contextmanager
from pathlib import Path
from tempfile import TemporaryDirectory

from .catalog import CATALOG_SOURCE
from .catalog_versions import DATABASE, GAME_ASSETS, CatalogVersions
from .mechanic_catalog import BANK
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


@contextmanager
def import_cache(directory: Path):
    directory.mkdir(parents=True, exist_ok=True)
    with (directory / "import.lock").open("a") as lock:
        fcntl.flock(lock, fcntl.LOCK_EX)
        yield


def run_cards(args: argparse.Namespace) -> None:
    from .card_audit import audit_cards
    from .card_catalog import build_catalog
    from .card_import import IMPORT, cut_sheets, load_sheets, read_cards

    with import_cache(IMPORT):
        sheets = load_sheets()
        if args.action in ("all", "cut"):
            cut_sheets(sheets, args.jobs)
        if args.action == "cut":
            return
        cards = [card for sheet in sheets for card in sheet.candidates()]
        if args.action in ("all", "ocr"):
            read_cards(cards, args.jobs, refresh=args.refresh_ocr)
        if args.action == "ocr":
            return
        versions = CatalogVersions(args.database)
        companion = versions.baseline("boards")
        with TemporaryDirectory(dir=IMPORT) as directory:
            assets = Path(directory)
            entries = build_catalog(cards, assets, companion[0])
            audit_cards(cards, entries, assets)
            if args.action != "audit":
                identifier = versions.add_import("cards", entries, assets, companion)
                print(f"Zapisano import kart jako wersję {identifier}.")


def run_boards(args: argparse.Namespace) -> None:
    from .board_import import ARTWORK, IMPORT, import_boards

    with import_cache(IMPORT):
        entries = import_boards(args.action, args.jobs, args.refresh_ocr)
        if args.action in ("all", "build"):
            versions = CatalogVersions(args.database)
            identifier = versions.add_import("boards", entries, ARTWORK, versions.baseline("cards"))
            print(f"Zapisano import plansz jako wersję {identifier}.")


def run_browse(args: argparse.Namespace) -> None:
    from .card_viewer import serve

    serve(args.port, CatalogVersions(args.database, args.game_assets), args.mechanics)


def run_mechanics(args: argparse.Namespace) -> None:
    from .files import write_json
    from .mechanic_catalog import runtime_rules

    versions = CatalogVersions(args.database)
    available = versions.list()
    identifier = args.version
    if identifier is None:
        main = [version for version in available if version["is_main"]]
        if not available:
            raise ValueError("Brak wersji do sprawdzenia.")
        identifier = (main[-1] if main else available[0])["id"]
    outputs = [path.resolve() for path in (args.runtime, args.output) if path]
    if len(set(outputs)) != len(outputs) or versions.database in outputs:
        raise ValueError("Wybierz osobne pliki wyjściowe.")
    report = versions.validate_rules(versions.snapshot(identifier), args.mechanics)
    if args.runtime:
        write_json(args.runtime, runtime_rules(report))
    if args.output:
        write_json(args.output, report)
    print(json.dumps({key: report[key] for key in ("definitions", "summary")}, ensure_ascii=False, indent=2))


def add_database_path(parser: argparse.ArgumentParser) -> None:
    parser.add_argument("--database", type=Path, default=DATABASE)


def run_local_test(args: argparse.Namespace) -> None:
    from .local_game import export_new_game
    from .local_test import export_test_scenario

    export = export_new_game if args.new_game else export_test_scenario
    result = export(CatalogVersions(args.database), args.version, BANK, args.output)
    print(f"Zapisano scenariusz z {result['cards']} kartami: {result['path']}")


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
    validate.add_argument("--images", type=Path, default=CATALOG_SOURCE, help="Root of catalog artwork.")
    cards = commands.add_parser("cards", help="Import the configured card sheets.")
    cards.set_defaults(run=run_cards)
    add_database_path(cards)
    cards.add_argument("action", choices=("all", "cut", "ocr", "build", "audit"))
    cards.add_argument("--jobs", type=int, default=8)
    cards.add_argument("--refresh-ocr", action="store_true", help="Replace previous raw OCR results.")
    boards = commands.add_parser("boards", help="Import and audit the board catalog.")
    boards.set_defaults(run=run_boards)
    add_database_path(boards)
    boards.add_argument("action", choices=("all", "render", "ocr", "build", "audit"))
    boards.add_argument("--jobs", type=int, default=4)
    boards.add_argument("--refresh-ocr", action="store_true")
    mechanics = commands.add_parser("mechanics", help="Validate the bank and review potential mechanic assignments.")
    mechanics.set_defaults(run=run_mechanics)
    add_database_path(mechanics)
    mechanics.add_argument("--mechanics", type=Path, default=BANK)
    mechanics.add_argument("--version", type=int, help="Catalog version to audit.")
    mechanics.add_argument("--runtime", type=Path, help="Export complete typed records for the game.")
    mechanics.add_argument("--output", type=Path, help="Write the review report with matching excerpts.")
    local_test = commands.add_parser("local-test", help="Build the stage 5 hot-seat test scenario from the catalog.")
    local_test.set_defaults(run=run_local_test)
    add_database_path(local_test)
    local_test.add_argument("--version", type=int, default=1, help="Catalog version to read.")
    local_test.add_argument("--output", type=Path, help="Write the scenario to a different path.")
    local_test.add_argument("--new-game", action="store_true", help="Export the Lower Ring for the New Game menu.")
    browse = commands.add_parser("browse", help="Open the local card and board catalog editor.")
    browse.set_defaults(run=run_browse)
    browse.add_argument("--port", type=int, default=8765)
    add_database_path(browse)
    browse.add_argument("--mechanics", type=Path, default=BANK)
    browse.add_argument("--game-assets", type=Path, default=GAME_ASSETS, help="Destination for Godot exports.")
    args = parser.parse_args()
    try:
        args.run(args)
    except (OSError, ValueError, sqlite3.Error, subprocess.SubprocessError) as error:
        parser.exit(1, f"Asset tool failed: {error}\n")


if __name__ == "__main__":
    main()
