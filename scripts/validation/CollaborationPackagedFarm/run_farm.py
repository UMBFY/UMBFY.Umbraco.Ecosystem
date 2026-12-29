"""Disposable packaged farm orchestration. No credentials or customer data enter arguments/evidence."""
import argparse
import json
from pathlib import Path
import select
import socket
import socketserver
import subprocess
import threading
import time
import uuid


class RedisFaultProxy(socketserver.ThreadingTCPServer):
    daemon_threads = True

    def __init__(self):
        self.lock = threading.Lock()
        self.links = set()
        self.offline = False
        super().__init__(("127.0.0.1", 0), RedisRelay)

    def cut(self):
        with self.lock:
            self.offline = True
            for link in list(self.links):
                for sock in link:
                    try:
                        sock.shutdown(socket.SHUT_RDWR)
                    except OSError:
                        pass
                    sock.close()

    def restore(self):
        with self.lock:
            self.offline = False


class RedisRelay(socketserver.BaseRequestHandler):
    def handle(self):
        upstream = socket.socket()
        pair = (self.request, upstream)
        try:
            with self.server.lock:
                if self.server.offline:
                    return
                self.server.links.add(pair)
            upstream.settimeout(5)
            upstream.connect(("127.0.0.1", 6379))
            upstream.settimeout(None)
            while True:
                readers, _, _ = select.select(pair, [], [], 1)
                for source in readers:
                    data = source.recv(65536)
                    if not data:
                        return
                    target = upstream if source is self.request else self.request
                    target.sendall(data)
        except (OSError, ValueError):
            # Cutting the sockets is the intended failure mode.
            pass
        finally:
            with self.server.lock:
                self.server.links.discard(pair)
            upstream.close()


def wait_until(predicate, message, seconds=180):
    end = time.monotonic() + seconds
    while time.monotonic() < end:
        if predicate():
            return
        time.sleep(0.2)
    raise RuntimeError(message)


def main():
    parser = argparse.ArgumentParser()
    for name in ("previous", "candidate", "site", "evidence"):
        parser.add_argument("--" + name, type=Path, required=True)
    args = parser.parse_args()
    site = args.site.resolve()
    site.mkdir(parents=True, exist_ok=False)
    shared = site / "shared"
    shared.mkdir()
    evidence = args.evidence.resolve()
    result = json.loads(evidence.read_text(encoding="utf-8-sig"))
    database = "collab_farm_" + uuid.uuid4().hex
    proxy = RedisFaultProxy()
    proxy_thread = threading.Thread(target=proxy.serve_forever, daemon=True)
    proxy_thread.start()
    workers = {}

    def record(phase, value):
        result["phases"][phase] = value
        temp = evidence.with_suffix(".tmp")
        temp.write_text(json.dumps(result, indent=2), encoding="utf-8")
        temp.replace(evidence)

    def launch(mode, dll):
        root = site / mode
        root.mkdir(exist_ok=True)
        cmd = ["dotnet", str(dll.resolve()), mode, str(root), str(shared),
               database, str(proxy.server_address[1])]
        # No connection strings in the command or JSON evidence. Stdout/stderr flow to CI.
        return subprocess.Popen(cmd, cwd=dll.resolve().parent)

    def terminate(process):
        if process.poll() is None:
            process.terminate()
            try:
                process.wait(timeout=15)
            except subprocess.TimeoutExpired:
                process.kill()
                process.wait(timeout=15)

    def cleanup():
        process = launch("cleanup", args.candidate)
        try:
            finish(process, 60)
        finally:
            terminate(process)

    def run_phase(phase, action):
        record(phase, "running")
        try:
            action()
        except BaseException:
            record(phase, "failed")
            raise
        record(phase, "passed")

    def finish(process, timeout=180):
        if process.wait(timeout=timeout):
            raise RuntimeError("Packaged process exited unsuccessfully")

    def check_nodes():
        for name, process in workers.items():
            if process.poll() is not None:
                raise RuntimeError(f"{name} exited before completing the farm scenario")

    def previous():
        process = launch("previous", args.previous)
        workers["previous"] = process
        # Previous host is stopped before the candidate starts package migrations.
        finish(process)
        del workers["previous"]

    def start_node(name):
        workers[name] = launch(name, args.candidate)

        def ready():
            check_nodes()
            marker = site / name / "ready"
            if not marker.exists():
                return False
            try:
                return int(marker.read_text()) == workers[name].pid
            except ValueError:
                return False

        wait_until(ready, name + " startup timed out")

    def send(name, command):
        check_nodes()
        root = site / name
        (root / (command + ".request")).touch()

        def complete():
            marker = root / (command + ".done")
            if marker.exists() and marker.read_text() == "pass":
                return True
            check_nodes()
            return False

        wait_until(complete, name + " " + command + " timed out")

    def both(command):
        for node in ("node-a", "node-b"):
            send(node, command)

    try:
        run_phase("previous-install-publish", previous)
        run_phase("node-a-upgrade", lambda: start_node("node-a"))
        run_phase("node-b-shared-database", lambda: start_node("node-b"))
        if workers["node-a"].pid == workers["node-b"].pid:
            raise RuntimeError("Expected independent OS processes")
        run_phase("shared-presence", lambda: (both("presence"), both("observe")))
        proxy.cut()
        try:
            run_phase("outage-native-save-publish-and-reply", lambda: both("outage"))
        finally:
            # Reconnect before any cleanup or host shutdown.
            proxy.restore()
        run_phase("redis-recovery-without-restart", lambda: (both("recover"), both("observe-recovered")))
        run_phase("cross-node-durable-data", lambda: both("verify"))
        for node in ("node-a", "node-b"):
            run_phase(node + "-stop", lambda n=node: (send(n, "stop"), finish(workers[n])))
            del workers[node]
        result["scenariosPassed"] = True
    finally:
        proxy.restore()
        try:
            for process in workers.values():
                terminate(process)
            run_phase("database-cleanup", cleanup)
        finally:
            proxy.cut()
            proxy.shutdown()
            proxy.server_close()
            proxy_thread.join(timeout=5)
            result["passed"] = result.get("scenariosPassed", False) and result["phases"].get("database-cleanup") == "passed"
            record("complete", "passed" if result["passed"] else "failed")


if __name__ == "__main__":
    main()
