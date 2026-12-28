"""Starts the .NET SDK for the other tools."""

import os
import shutil
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent


def find() -> str:
    # The install script of Microsoft uses the folder ".dotnet", and does not change the PATH.
    program = shutil.which("dotnet") or shutil.which("dotnet", path=str(Path.home() / ".dotnet"))
    if program is None:
        raise SystemExit("There is no .NET SDK. The file global.json gives the version to install.")
    return program


def environment() -> dict[str, str]:
    return os.environ | {
        "DOTNET_ROOT": str(Path(find()).resolve().parent),
        "DOTNET_CLI_TELEMETRY_OPTOUT": "1",
        "DOTNET_NOLOGO": "1",
        # Without these, build programs stay open after the command. They then keep files locked.
        "MSBUILDDISABLENODEREUSE": "1",
        "UseSharedCompilation": "false",
    }


def run(*arguments: str) -> None:
    result = subprocess.run(
        [find(), *arguments],
        cwd=ROOT,
        env=environment(),
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        text=True,
        encoding="utf-8",
        errors="replace",
    )
    if result.returncode != 0:
        raise SystemExit(f"dotnet {' '.join(arguments)}\n{result.stdout}")
