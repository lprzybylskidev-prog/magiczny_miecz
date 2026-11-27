import json
import queue
import subprocess
import threading
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
SCENE = "res://scenes/bootstrap.tscn"


def check(process):
    responses = queue.Queue()
    request_id = 0

    def read_responses():
        try:
            for line in process.stdout:
                responses.put(json.loads(line))
        except ValueError as error:
            responses.put(error)
        finally:
            responses.put(EOFError("MCP closed stdout"))

    def send(method, params, identifier=None):
        message = {"jsonrpc": "2.0", "method": method, "params": params}
        if identifier is not None:
            message["id"] = identifier
        print(json.dumps(message), file=process.stdin, flush=True)

    def request(method, params):
        nonlocal request_id
        request_id += 1
        send(method, params, request_id)
        while True:
            response = responses.get(timeout=40)
            if isinstance(response, Exception):
                raise response
            if response.get("id") == request_id:
                if "error" in response:
                    raise RuntimeError(response["error"])
                return response["result"]

    def call(name, arguments):
        result = request("tools/call", {"name": name, "arguments": arguments})
        if result.get("isError"):
            raise RuntimeError(result)
        if "structuredContent" in result:
            return result["structuredContent"]
        return json.loads(result["content"][0]["text"])

    threading.Thread(target=read_responses, daemon=True).start()
    server = request("initialize", {
        "protocolVersion": "2025-03-26",
        "capabilities": {},
        "clientInfo": {"name": "magiczny-miecz-check", "version": "1.0.0"},
    })
    send("notifications/initialized", {})
    tools = {tool["name"] for tool in request("tools/list", {})["tools"]}
    if not {"godot_status", "godot_scene_tree"} <= tools:
        raise RuntimeError("Required Godot MCP tools are missing")

    status = call("godot_status", {})
    if status.get("project_name") != "Magiczny Miecz" or not status.get("editor_connected"):
        raise RuntimeError("Open Magiczny Miecz in the host Godot editor before checking MCP")
    tree = call("godot_scene_tree", {"scene": SCENE})
    root = tree.get("root", {})
    if (tree.get("backend") != "editor" or root.get("name") != "Bootstrap"
            or root.get("script") != "res://scripts/Bootstrap.cs"):
        raise RuntimeError(f"Expected the live bootstrap scene: {tree}")
    print(f"MCP_OK: {server['serverInfo']['version']}, {SCENE}, backend=editor")


def main():
    with subprocess.Popen(
        ["bash", "scripts/godot-mcp.sh"],
        cwd=ROOT,
        stdin=subprocess.PIPE,
        stdout=subprocess.PIPE,
        text=True,
    ) as process:
        try:
            check(process)
        finally:
            process.stdin.close()
            try:
                process.wait(timeout=5)
            except subprocess.TimeoutExpired:
                process.kill()


if __name__ == "__main__":
    main()
