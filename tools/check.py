"""Runs all checks: format, compiler, analysis, all tests, and the two packages.

A warning of the compiler or of the analysis is an error. CI runs the same command.
"""

import os
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor

import dotnet

BUILD = [["restore", "--locked-mode"], ["build", "--no-restore"]]
TESTS = "tests/NestPhotoCounter.Tests/bin/Debug/net10.0/NestPhotoCounter.Tests.dll"


def run(name: str, command: list[str]) -> bool:
    start = time.monotonic()
    # Git sets variables for its hooks. They would point the tests to the wrong repository.
    environment = {
        name: value for name, value in dotnet.environment().items() if not name.startswith("GIT_")
    }
    result = subprocess.run(
        command,
        cwd=dotnet.ROOT,
        env=environment | {"PYTHONUTF8": "1"},
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        encoding="utf-8",
        errors="replace",
    )
    passed = result.returncode == 0
    word = "passed" if passed else "FAILED"
    print(f"{word}: {name} ({time.monotonic() - start:.0f} s)", flush=True)
    if not passed:
        print(result.stdout, flush=True)
    return passed


def main() -> int:
    program = dotnet.find()
    for arguments in BUILD:
        if not run(f"dotnet {arguments[0]}", [program, *arguments]):
            return 1
    # These do not need each other, so they run at the same time.
    checks = {
        "format": [program, "format", "--no-restore", "--verify-no-changes"],
        "tests of the app": [program, TESTS],
        "tests of the tools": [sys.executable, "tools/run_tests.py"],
        "packages": [sys.executable, "tools/package.py"],
    }
    with ThreadPoolExecutor() as pool:
        results = list(pool.map(run, checks.keys(), checks.values()))
    return 0 if all(results) else 1


if __name__ == "__main__":
    # The text of a failed test can have a letter that an old Windows terminal cannot show.
    sys.stdout.reconfigure(errors="replace")
    os.chdir(dotnet.ROOT)
    sys.exit(main())
