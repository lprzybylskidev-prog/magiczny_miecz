import argparse
import fcntl
import json
import os
import signal
import socket
import socketserver
import subprocess
from pathlib import Path

from .ocr import run_ocr_job


PROJECT = Path(__file__).resolve().parents[1]
WORK = PROJECT / "asset_sources/pliki_robocze"
SCANS = PROJECT / "asset_sources/skany"
SOCKET_PATH = Path("/run/ocr/worker.sock")
MAX_REQUEST_BYTES = 16_384


def send_request(path: str | Path, request: dict, timeout: float = 300) -> None:
    with socket.socket(socket.AF_UNIX) as connection:
        connection.settimeout(timeout)
        try:
            connection.connect(str(path))
        except OSError as error:
            raise OSError(f"Cannot connect to the OCR service at {path}: {error}") from error
        connection.sendall(json.dumps(request).encode() + b"\n")
        with connection.makefile("rb") as response:
            result = json.loads(response.readline())
    if "error" in result:
        raise ValueError(result["error"])


def shared_path(value: str, *roots: Path) -> Path:
    path = (PROJECT / value).resolve()
    if not any(path.is_relative_to(root) and path != root for root in roots):
        raise ValueError(f"Path is outside the OCR folders: {value}")
    return path.relative_to(PROJECT)


class OcrRequestHandler(socketserver.StreamRequestHandler):
    timeout = 2

    def handle(self) -> None:
        try:
            request = json.loads(self.rfile.readline(MAX_REQUEST_BYTES))
            if request != {"ping": True}:
                self.run_job(request)
            response = {"ok": True}
        except (OSError, ValueError, TypeError, KeyError, subprocess.SubprocessError) as error:
            response = {"error": str(error)}
        self.wfile.write(json.dumps(response).encode() + b"\n")

    @staticmethod
    def run_job(request: dict) -> None:
        image = shared_path(request["image"], SCANS, WORK)
        source = shared_path(request["source"], SCANS, WORK)
        output = shared_path(request["output"], WORK)
        box = tuple(request["box"]) if request["box"] is not None else None
        run_ocr_job(Path(os.environ["TESSDATA_PREFIX"]), image, source, output, request["page"], box, request["psm"])


class OcrServer(socketserver.ThreadingUnixStreamServer):
    daemon_threads = True


def stop_server(*_ignored: object) -> None:
    raise SystemExit(0)


def serve() -> None:
    languages = subprocess.check_output(["tesseract", "--list-langs"], text=True).splitlines()
    if "pol" not in languages:
        raise RuntimeError("The Polish Tesseract model is unavailable.")
    signal.signal(signal.SIGTERM, stop_server)
    with SOCKET_PATH.with_suffix(".lock").open("a") as lock:
        fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
        SOCKET_PATH.unlink(missing_ok=True)
        with OcrServer(str(SOCKET_PATH), OcrRequestHandler) as server:
            try:
                SOCKET_PATH.chmod(0o600)
                server.serve_forever()
            finally:
                SOCKET_PATH.unlink(missing_ok=True)


def main() -> None:
    parser = argparse.ArgumentParser(description="Local OCR service.")
    parser.add_argument("--check", action="store_true", help="Check whether the service is ready.")
    if parser.parse_args().check:
        send_request(SOCKET_PATH, {"ping": True}, timeout=1)
    else:
        serve()


if __name__ == "__main__":
    main()
