"""Headless Blender entry script invoked by `prop_forge.blender_runner`."""

import argparse
import json
import os
import sys


def _bootstrap_pkg_path():
    # entry.py lives at <pkg_root>/prop_forge/blender_core/entry.py
    pkg_root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    if pkg_root not in sys.path:
        sys.path.insert(0, pkg_root)


def main():
    _bootstrap_pkg_path()
    from prop_forge.blender_core.props import PROP_REGISTRY

    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []

    parser = argparse.ArgumentParser()
    parser.add_argument("--config", required=True)
    args = parser.parse_args(argv)

    with open(args.config, "r", encoding="utf-8") as f:
        ctx = json.load(f)

    for prop_name in ctx.get("props", []):
        if prop_name not in PROP_REGISTRY:
            raise ValueError(f"Unknown prop: {prop_name}")
        builder_fn, _prefix = PROP_REGISTRY[prop_name]
        builder_fn(ctx)


if __name__ == "__main__":
    main()
