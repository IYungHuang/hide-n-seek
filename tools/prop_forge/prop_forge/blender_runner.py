"""Blender discovery and headless execution bridge."""

import json
import os
import shutil
import subprocess
import tempfile
from typing import Dict, Optional

PROP_BAKE_PREFIXES: Dict[str, str] = {
    "wall_breaker": "Prop_WallBreakerBody",
    "seismograph": "Prop_SeismographBody",
    "explosion_lamp": "Prop_LampBody",
    "steel_cabinet": "Prop_SteelCabinetBody",
}


def find_blender(explicit_path: Optional[str] = None) -> str:
    """Locate the Blender binary from explicit arg, BLENDER_BIN, PATH, or macOS default."""
    candidates = [
        explicit_path,
        os.environ.get("BLENDER_BIN"),
        shutil.which("blender"),
        "/Applications/Blender.app/Contents/MacOS/Blender",
    ]
    for path in candidates:
        if path and os.path.isfile(path) and os.access(path, os.X_OK):
            return path
    raise FileNotFoundError(
        "Blender binary not found. Pass --blender /path/to/Blender or set BLENDER_BIN."
    )


def run_blender_build(config: dict, blender_bin: Optional[str] = None) -> None:
    """Invoke Blender in background mode running `blender_core/entry.py` with a JSON config."""
    _run_blender_script("entry.py", config, blender_bin=blender_bin)


def run_blender_import_normalize(config: dict, blender_bin: Optional[str] = None) -> None:
    """Invoke Blender in background mode running `blender_core/import_normalize.py`."""
    _run_blender_script("import_normalize.py", config, blender_bin=blender_bin)


def _run_blender_script(script_name: str, config: dict, blender_bin: Optional[str] = None) -> None:
    blender = find_blender(blender_bin)
    pkg_dir = os.path.dirname(os.path.abspath(__file__))
    entry_script = os.path.join(pkg_dir, "blender_core", script_name)
    if not os.path.isfile(entry_script):
        raise FileNotFoundError(f"Missing Blender script: {entry_script}")

    fd, cfg_path = tempfile.mkstemp(prefix="prop_forge_", suffix=".json")
    try:
        with os.fdopen(fd, "w", encoding="utf-8") as f:
            json.dump(config, f, indent=2)
        cmd = [blender, "-b", "--python", entry_script, "--", "--config", cfg_path]
        subprocess.run(cmd, check=True)
    finally:
        if os.path.exists(cfg_path):
            os.remove(cfg_path)
