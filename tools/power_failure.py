"""The power failure test: a virtual computer stops hard, again and again, during fast counting.

It runs on Linux with QEMU and KVM. CONTRIBUTING.md says how to prepare it. After each start, the test
compares all counts in the database with the changes that the app marked as "Saved" before all stops.

The virtual disk of the database has a cache, as a real disk. A hard stop loses each write that the
computer did not flush, or only some of them, in any order. Killing QEMU alone is not sufficient: the
system of the test computer would still write the data to its disk.
"""

import argparse
import contextlib
import json
import random
import socket
import struct
import subprocess
import sys
import tempfile
import threading
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

BLOCK = 4096
START_SECONDS = 40
APP = "/run/app"
# One stop in ten is during the start of the app, when it repairs the database and makes a copy.
STOPS_AT_START = 10


class Disk:
    """A disk with a cache that a power failure empties."""

    def __init__(self, content: bytes, chance: random.Random, flush_seconds: float = 0.02) -> None:
        self._durable = bytearray(content)
        self._current = bytearray(content)
        self._cached: set[int] = set()
        self._chance = chance
        self._flush_seconds = flush_seconds
        self._has_power = True
        self._lock = threading.Lock()
        self.flushes = 0
        self.stops_with_losses = 0

    def __len__(self) -> int:
        return len(self._current)

    def read(self, start: int, length: int) -> bytes:
        with self._lock:
            return bytes(self._current[start : start + length])

    def write(self, start: int, data: bytes, through: bool = False) -> bool:
        with self._lock:
            if not self._has_power:
                return False
            self._current[start : start + len(data)] = data
            blocks = set(range(start // BLOCK, (start + len(data) + BLOCK - 1) // BLOCK))
            self._cached |= blocks
            if through:
                self._keep(blocks)
            return True

    def flush(self) -> bool:
        # A real disk needs time. Without it, almost no stop is between a write and its flush.
        time.sleep(self._chance.uniform(0, self._flush_seconds))
        with self._lock:
            if not self._has_power:
                return False
            self.flushes += 1
            self._keep(self._cached)
            return True

    def cut_power(self) -> None:
        """A part of the blocks in the cache is on the disk, and the others are lost."""
        with self._lock:
            self._has_power = False
            part = self._chance.choice([0.0, 0.5, 0.9])
            self._keep({block for block in self._cached if self._chance.random() < part})
            self.stops_with_losses += bool(self._cached)
            self._cached = set()

    def give_power(self) -> None:
        with self._lock:
            self._current = bytearray(self._durable)
            self._has_power = True

    def _keep(self, blocks: set[int]) -> None:
        for block in blocks:
            here = slice(block * BLOCK, (block + 1) * BLOCK)
            self._durable[here] = self._current[here]
        self._cached = self._cached - blocks


class DiskServer:
    """Gives the disk to QEMU with the NBD protocol, for one start of the virtual computer.

    https://github.com/NetworkBlockDevice/nbd/blob/master/doc/proto.md
    """

    HAS_FLAGS, SEND_FLUSH, SEND_FUA = 1, 4, 8
    READ, WRITE, DISCONNECT, FLUSH = 0, 1, 2, 3
    OPTION_GO, ACKNOWLEDGE, INFORMATION, UNSUPPORTED = 7, 1, 3, 0x80000001

    def __init__(self, disk: Disk, address: str) -> None:
        self._disk = disk
        self._listener = socket.socket(socket.AF_UNIX)
        self._listener.bind(address)
        self._listener.listen(1)
        self._connection: socket.socket | None = None
        self._thread = threading.Thread(target=self._serve, daemon=True)
        self._thread.start()

    def stop(self) -> None:
        for side in (self._listener, self._connection):
            # A side can be closed already, because the virtual computer is off.
            with contextlib.suppress(OSError, AttributeError):
                side.shutdown(socket.SHUT_RDWR)
        self._thread.join()
        self._listener.close()

    def _serve(self) -> None:
        try:
            self._connection, _ = self._listener.accept()
            with self._connection, self._connection.makefile("rb") as source:
                if self._greet(source):
                    while self._answer(source):
                        pass
        except (OSError, struct.error):
            # The virtual computer is off.
            pass

    def _greet(self, source) -> bool:
        self._connection.sendall(b"NBDMAGICIHAVEOPT" + struct.pack(">H", 3))
        source.read(4)
        while True:
            _, option, length = struct.unpack(">8sII", source.read(16))
            source.read(length)
            if option != self.OPTION_GO:
                self._reply(option, self.UNSUPPORTED)
                continue
            flags = self.HAS_FLAGS | self.SEND_FLUSH | self.SEND_FUA
            self._reply(option, self.INFORMATION, struct.pack(">HQH", 0, len(self._disk), flags))
            self._reply(option, self.ACKNOWLEDGE)
            return True

    def _reply(self, option: int, kind: int, data: bytes = b"") -> None:
        self._connection.sendall(struct.pack(">QIII", 0x3E889045565A9, option, kind, len(data)) + data)

    def _answer(self, source) -> bool:
        _, flags, kind, handle, start, length = struct.unpack(">IHH8sQI", source.read(28))
        data = b""
        if kind == self.READ:
            data = self._disk.read(start, length)
        elif kind == self.WRITE:
            content = source.read(length)
            if len(content) < length or not self._disk.write(start, content, through=bool(flags & 1)):
                return False
        elif kind == self.FLUSH:
            if not self._disk.flush():
                return False
        elif kind == self.DISCONNECT:
            return False
        self._connection.sendall(struct.pack(">II8s", 0x67446698, 0, handle) + data)
        return True


class Record:
    """What the app said, and what the database must thus contain."""

    def __init__(self) -> None:
        self.saved: dict[str, str] = {}
        self.saved_changes = 0
        self.problems: list[str] = []
        self.comparisons = 0
        self._possible: list[tuple[str, str]] = []
        self._visible: str | None = None
        self._is_moving = False

    def will_change(self, photo: str, content: str) -> None:
        self._possible.append((photo, content))

    def is_saved(self) -> None:
        self.saved_changes += len(self._possible)
        self.saved |= dict(self._possible)
        self._possible = []

    def goes(self) -> None:
        self._is_moving = True

    def shows(self, photo: str) -> None:
        self._visible = photo
        self._is_moving = False

    def compare(self, found: dict[str, str], last: str | None) -> None:
        """Compares the counts after a start. A change without "Saved" can be there or not."""
        for photo in sorted(self.saved.keys() | found.keys()):
            right = {self.saved.get(photo)} | {text for name, text in self._possible if name == photo}
            self.comparisons += 1
            if found.get(photo) not in right:
                self.problems.append(f"{photo}: found {found.get(photo)}, saved {self.saved.get(photo)}")
        if self._visible is not None and last != self._visible and not self._is_moving:
            self.problems.append(f"The app opens at {last}, and not at {self._visible}")
        # The next stop compares with the database of now.
        self.saved = dict(found)
        self._possible = []


class Computer:
    """One start of the virtual computer, until its hard stop."""

    def __init__(
        self, options: argparse.Namespace, disk: Disk, address: Path, logs: Path, start: int, seed: int
    ) -> None:
        self._disk = disk
        self._server = DiskServer(disk, str(address))
        self._log = (logs / f"start-{start}.log").open("wb")
        self._process = subprocess.Popen(
            [
                "qemu-system-x86_64", "-enable-kvm", "-cpu", "host", "-m", "1024", "-smp", "2",
                "-nodefaults", "-display", "none", "-serial", "stdio", "-no-reboot",
                "-kernel", options.kernel, "-initrd", options.initrd,
                "-append", "root=/dev/vda rw console=ttyS0 quiet fsck.mode=skip init=/bin/bash",
                # The test does not change the system disk.
                "-drive", f"file={options.system},format=raw,if=virtio,snapshot=on",
                "-drive", f"file={options.app},format=raw,if=virtio,readonly=on",
                "-drive", f"file=nbd+unix:///?socket={address},format=raw,if=virtio,cache=writeback",
            ],  # fmt: skip
            stdin=subprocess.PIPE,
            stdout=subprocess.PIPE,
            stderr=subprocess.STDOUT,
        )
        self._limit = threading.Timer(START_SECONDS, self._process.kill)
        self._limit.start()
        self._wait_for(b"# ")
        self.send(f"mkdir -p {APP}; mount -o ro /dev/vdb {APP}; exec sh {APP}/run.sh {seed} {options.mode}")

    def send(self, line: str) -> None:
        self._process.stdin.write(line.encode() + b"\n")
        self._process.stdin.flush()

    def read_line(self) -> str:
        line = self._process.stdout.readline()
        self._log.write(line)
        if not line.endswith(b"\n"):
            # The stop cut the last line.
            raise EOFError
        return line.decode("utf-8", "replace").rstrip("\r\n")

    def is_on_time(self) -> None:
        """The app is ready. The long time limit of the start ends."""
        self._limit.cancel()

    def stop_hard(self) -> None:
        self._disk.cut_power()
        self._process.kill()

    def close(self) -> None:
        self._limit.cancel()
        self._process.kill()
        self._process.wait()
        self._server.stop()
        self._process.stdin.close()
        self._process.stdout.close()
        self._log.close()

    def _wait_for(self, text: bytes) -> None:
        seen = b""
        while not seen.endswith(text):
            byte = self._process.stdout.read(1)
            if not byte:
                raise EOFError
            seen += byte


def count_until_stop(computer: Computer, record: Record, seconds: float, at_start: bool) -> None:
    """Reads the lines of the program, until the time of the stop."""
    counts: dict[str, str] = {}
    last: str | None = None
    timer: threading.Timer | None = None

    def stop_after(delay: float) -> None:
        nonlocal timer
        computer.is_on_time()
        timer = threading.Timer(delay, computer.stop_hard)
        timer.start()

    try:
        while True:
            word, _, text = computer.read_line().partition(" ")
            if word == "START" and at_start:
                stop_after(seconds)
            elif word == "COUNT":
                photo, _, content = text.partition("\t")
                counts[photo] = content
            elif word == "COPIES":
                number, damaged, *error = text.split(" ", 2)
                if int(number) > 10 or damaged != "0" or error != [""]:
                    record.problems.append(f"Copies: {text}")
            elif word == "LAST":
                last = text
            elif word == "SHOWS":
                if timer is None or at_start:
                    if counts is not None:
                        record.compare(counts, last)
                        counts = None
                    if timer is None:
                        stop_after(seconds)
                record.shows(text)
            elif word == "WILL":
                photo, _, content = text.partition(" ")[2].partition("\t")
                record.will_change(photo, content)
            elif word == "GO":
                record.goes()
            elif word == "ASK":
                computer.send("ok")
            elif word == "SAVED":
                record.is_saved()
            elif word in ("WRONG", "ERROR", "Unhandled"):
                record.problems.append(f"{word} {text}")
    except (EOFError, BrokenPipeError):
        if timer is None:
            raise SystemExit("The virtual computer stopped too early. Look at its log.") from None
        timer.cancel()


def work(options: argparse.Namespace, number: int, stops: int) -> dict[str, object]:
    chance = random.Random(f"{options.seed}-{number}")
    record = Record()
    disk = Disk(Path(options.data).read_bytes(), chance)
    at_start = 0
    with tempfile.TemporaryDirectory(prefix="power-failure-") as name:
        logs = Path(options.logs or name) / str(number)
        logs.mkdir(parents=True, exist_ok=True)
        # The last start only compares.
        for start in range(stops + 1):
            computer = Computer(options, disk, Path(name) / f"disk-{start}", logs, start, number * 1000 + start)
            is_at_start = start % STOPS_AT_START == STOPS_AT_START - 1 and start < stops
            at_start += is_at_start
            limit = 1.5 if is_at_start else options.seconds
            count_until_stop(computer, record, chance.uniform(0.1, limit), is_at_start)
            computer.close()
            disk.give_power()
            if start % 10 == 0:
                print(f"{number}: {start} stops, {record.saved_changes} changes, {len(record.problems)} problems",
                      flush=True)  # fmt: skip
    return {
        "stops": stops,
        "stops during the start of the app": at_start,
        "changes marked as Saved": record.saved_changes,
        "comparisons of a photo": record.comparisons,
        "flushes of the disk": disk.flushes,
        "stops that lost data in the cache": disk.stops_with_losses,
        "problems": record.problems,
    }


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.split("\n", 1)[0])
    parser.add_argument("--kernel", required=True)
    parser.add_argument("--initrd", required=True)
    parser.add_argument("--system", required=True, help="raw image of an Ubuntu 24.04 system")
    parser.add_argument("--app", required=True, help="ext4 image with the test program and its photos")
    parser.add_argument("--data", required=True, help="empty ext4 image of 64 MB")
    parser.add_argument("--stops", type=int, default=200)
    parser.add_argument("--computers", type=int, default=2, help="virtual computers at the same time")
    parser.add_argument("--seconds", type=float, default=3, help="longest time until a stop")
    parser.add_argument("--seed", type=int, default=1)
    parser.add_argument("--mode", default="", help='"unsafe" does not wait for the disk: the test must then fail')
    parser.add_argument("--logs", help="folder for the logs of each start")
    options = parser.parse_args()
    shares = [len(range(first, options.stops, options.computers)) for first in range(options.computers)]
    begin = time.monotonic()
    with ThreadPoolExecutor(options.computers) as pool:
        results = list(pool.map(lambda share: work(options, *share), enumerate(shares)))
    total = {key: sum((result[key] for result in results[1:]), results[0][key]) for key in results[0]}
    print(json.dumps(total | {"minutes": round((time.monotonic() - begin) / 60, 1)}, indent=2))
    return 1 if total["problems"] else 0


if __name__ == "__main__":
    sys.exit(main())
