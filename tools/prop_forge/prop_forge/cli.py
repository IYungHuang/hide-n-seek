"""Command-line interface for prop-forge."""

import argparse
import os
import shutil
import sys
import tempfile
from typing import List, Optional

from prop_forge.atlas import build_ortho_atlas
from prop_forge.blender_runner import PROP_BAKE_PREFIXES, run_blender_build
from prop_forge.decals import generate_stencil_decals, pack_metallic_maps
from prop_forge.pbr_maps import build_contact_sheet, build_industrial_base_maps


def _cmd_list(_args: argparse.Namespace) -> int:
    print("Registered props:")
    for name, prefix in PROP_BAKE_PREFIXES.items():
        print(f"  - {name:16s} -> {prefix}_{{Albedo,Normal,Metallic}}.png")
    return 0


def _cmd_decals(args: argparse.Namespace) -> int:
    written = generate_stencil_decals(os.path.abspath(args.out_textures))
    for p in written:
        print(f"Generated: {p}")
    return 0


def _cmd_pbr(args: argparse.Namespace) -> int:
    out_dir = os.path.abspath(args.out_textures)
    names = build_industrial_base_maps(out_dir, size=args.size)
    print(f"Generated {len(names)} PBR texture sets in {out_dir}")
    if args.contact_sheet:
        sheet = build_contact_sheet(out_dir, names, os.path.abspath(args.contact_sheet))
        print(f"Saved contact sheet: {sheet}")
    return 0


def _cmd_pack(args: argparse.Namespace) -> int:
    prefixes = args.prefixes or list(PROP_BAKE_PREFIXES.values())
    written = pack_metallic_maps(
        os.path.abspath(args.temp_dir),
        os.path.abspath(args.out_textures),
        prefixes,
    )
    for p in written:
        print(f"Packed: {p}")
    return 0


def _cmd_build(args: argparse.Namespace) -> int:
    props: List[str] = args.props if args.props else list(PROP_BAKE_PREFIXES.keys())
    unknown = [p for p in props if p not in PROP_BAKE_PREFIXES]
    if unknown:
        print(f"Error: unknown prop(s): {', '.join(unknown)}", file=sys.stderr)
        print(f"Available: {', '.join(PROP_BAKE_PREFIXES.keys())}", file=sys.stderr)
        return 2

    out_models = os.path.abspath(args.out_models)
    out_textures = os.path.abspath(args.out_textures)
    os.makedirs(out_models, exist_ok=True)
    os.makedirs(out_textures, exist_ok=True)

    temp_dir = tempfile.mkdtemp(prefix="prop_forge_bake_")
    out_previews = os.path.abspath(args.out_previews) if args.out_previews else temp_dir
    os.makedirs(out_previews, exist_ok=True)

    try:
        generate_stencil_decals(out_textures)

        config = {
            "props": props,
            "out_models": out_models,
            "out_textures": out_textures,
            "out_previews": out_previews,
            "temp_dir": temp_dir,
            "bake_res": args.bake_res,
            "render_res": args.render_res,
            "samples": args.samples,
            "do_render": not args.no_render,
            "do_export": not args.no_export,
        }
        run_blender_build(config, blender_bin=args.blender)

        prefixes = [PROP_BAKE_PREFIXES[p] for p in props]
        packed = pack_metallic_maps(temp_dir, out_textures, prefixes)
        for p in packed:
            print(f"Packed: {p}")
    finally:
        if not args.keep_temp and os.path.exists(temp_dir):
            shutil.rmtree(temp_dir, ignore_errors=True)

    return 0


def _cmd_atlas(args: argparse.Namespace) -> int:
    outputs = build_ortho_atlas(
        front_path=os.path.abspath(args.front),
        side_path=os.path.abspath(args.side),
        out_textures_dir=os.path.abspath(args.out_textures),
        name=args.name,
        back_path=os.path.abspath(args.back) if args.back else None,
        size=args.size,
        normal_strength=args.normal_strength,
    )
    for kind, path in outputs.items():
        print(f"Atlas {kind}: {path}")
    return 0


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        prog="prop-forge",
        description="Standalone Blender 3D prop authoring, Cycles PBR baking, and FBX export CLI.",
    )
    sub = parser.add_subparsers(dest="command", required=True)

    p_list = sub.add_parser("list", help="List registered prop builders.")
    p_list.set_defaults(func=_cmd_list)

    p_decals = sub.add_parser("decals", help="Generate stencil nameplate decals.")
    p_decals.add_argument("--out-textures", required=True, help="Output directory for decal PNGs.")
    p_decals.set_defaults(func=_cmd_decals)

    p_pbr = sub.add_parser("pbr", help="Generate procedural industrial base PBR texture sets.")
    p_pbr.add_argument("--out-textures", required=True, help="Output directory for PBR PNGs.")
    p_pbr.add_argument("--size", type=int, default=1024, help="Texture size in pixels (default: 1024).")
    p_pbr.add_argument("--contact-sheet", default=None, help="Optional contact sheet PNG path.")
    p_pbr.set_defaults(func=_cmd_pbr)

    p_pack = sub.add_parser("pack", help="Pack MetalTmp + RoughTmp into Unity RGBA Metallic.png.")
    p_pack.add_argument("--temp-dir", required=True, help="Directory containing *_MetalTmp.png and *_RoughTmp.png.")
    p_pack.add_argument("--out-textures", required=True, help="Output directory for *_Metallic.png.")
    p_pack.add_argument("--prefixes", nargs="*", help="Optional bake prefixes to pack.")
    p_pack.set_defaults(func=_cmd_pack)

    p_atlas = sub.add_parser("atlas", help="Build 2048x2048 orthographic PBR atlas (Albedo/Normal/Metallic) from Front/Side/Back views.")
    p_atlas.add_argument("--front", required=True, help="Front orthographic elevation image.")
    p_atlas.add_argument("--side", required=True, help="Side orthographic elevation image.")
    p_atlas.add_argument("--back", default=None, help="Optional Back elevation image (defaults to Side).")
    p_atlas.add_argument("--name", required=True, help="Output texture prefix (e.g. Prop_SteelCabinetAtlas).")
    p_atlas.add_argument("--out-textures", required=True, help="Output directory for atlas PNGs.")
    p_atlas.add_argument("--size", type=int, default=2048, help="Atlas square resolution (default: 2048).")
    p_atlas.add_argument("--normal-strength", type=float, default=3.6, help="Sobel normal strength (default: 3.6).")
    p_atlas.set_defaults(func=_cmd_atlas)

    p_build = sub.add_parser("build", help="Build 3D props, bake Cycles PBR maps, render previews, and export FBXs.")
    p_build.add_argument("--props", nargs="*", help="Prop names to build (default: all).")
    p_build.add_argument("--out-models", required=True, help="Output directory for exported .fbx models.")
    p_build.add_argument("--out-textures", required=True, help="Output directory for baked PBR textures.")
    p_build.add_argument("--out-previews", default=None, help="Output directory for studio preview PNGs.")
    p_build.add_argument("--bake-res", type=int, default=1024, help="Cycles bake resolution (default: 1024).")
    p_build.add_argument("--render-res", type=int, default=768, help="Preview render resolution (default: 768).")
    p_build.add_argument("--samples", type=int, default=64, help="Cycles preview samples (default: 64).")
    p_build.add_argument("--blender", default=None, help="Explicit path to Blender executable.")
    p_build.add_argument("--no-render", action="store_true", help="Skip studio preview rendering.")
    p_build.add_argument("--no-export", action="store_true", help="Skip FBX export.")
    p_build.add_argument("--keep-temp", action="store_true", help="Keep temporary bake files.")
    p_build.set_defaults(func=_cmd_build)

    return parser


def main(argv: Optional[List[str]] = None) -> int:
    parser = build_parser()
    args = parser.parse_args(argv)
    return args.func(args)
