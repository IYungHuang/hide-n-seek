"""Cross-project character and animation factory.

Engine-neutral by contract: nothing in this package may reference a specific game
project or engine runtime. Engine-specific logic lives only in ``adapters/``.
"""
from pathlib import Path

__version__ = "0.1.0"

PACKAGE_ROOT = Path(__file__).resolve().parent
SCHEMA_DIR = PACKAGE_ROOT / "schemas"
SPEC_DIR = PACKAGE_ROOT / "specs"
