"""Command-line interface for prop-forge."""

import argparse
import os
import shutil
import sys
import tempfile
from typing import List, Optional

from prop_forge.atlas import build_ortho_atlas, generate_metallic_from_albedo, generate_normal_from_albedo
from prop_forge.blender_runner import PROP_BAKE_PREFIXES, run_blender_build, run_blender_import_normalize
from prop_forge.decals import generate_stencil_decals, pack_metallic_maps
from prop_forge.drive_queue import (
    DEFAULT_INBOX_ID,
    DEFAULT_INBOX_MV_ID,
    DEFAULT_OUTBOX_ID,
    upload_and_wait_glb,
    upload_multiview_and_wait_glb,
)
from prop_forge.hunyuan_client import generate_from_image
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


def _normalize_and_extract_mesh(raw_mesh: str, args: argparse.Namespace, out_previews: str) -> None:
    import numpy as np
    from PIL import Image

    out_models = os.path.abspath(args.out_models)
    out_textures = os.path.abspath(args.out_textures)
    os.makedirs(out_models, exist_ok=True)
    os.makedirs(out_textures, exist_ok=True)

    config = {
        "raw_mesh": raw_mesh,
        "name": args.name,
        "out_models": out_models,
        "out_textures": out_textures,
        "out_previews": out_previews,
        "height": args.height,
        "max_tris": args.max_tris,
        "rot_z": args.rot_z,
        "render_res": args.render_res,
        "samples": args.samples,
        "do_render": not args.no_render,
        "do_export": not args.no_export,
    }
    run_blender_import_normalize(config, blender_bin=args.blender)

    albedo_path = os.path.join(out_textures, f"Prop_{args.name}_Albedo.png")
    normal_path = os.path.join(out_textures, f"Prop_{args.name}_Normal.png")
    metallic_path = os.path.join(out_textures, f"Prop_{args.name}_Metallic.png")
    if os.path.isfile(albedo_path):
        albedo_arr = np.asarray(Image.open(albedo_path).convert("RGB"), dtype=np.uint8)
        if not os.path.isfile(normal_path):
            n_arr = generate_normal_from_albedo(albedo_arr, strength=3.4)
            Image.fromarray(n_arr, mode="RGB").save(normal_path)
            print(f"Synthesized Normal: {normal_path}")
        if not os.path.isfile(metallic_path):
            m_arr = generate_metallic_from_albedo(albedo_arr)
            Image.fromarray(m_arr, mode="RGBA").save(metallic_path)
            print(f"Synthesized Metallic: {metallic_path}")


def _cmd_hunyuan(args: argparse.Namespace) -> int:
    temp_dir = tempfile.mkdtemp(prefix="prop_forge_hunyuan_")
    out_previews = os.path.abspath(args.out_previews) if args.out_previews else temp_dir
    os.makedirs(out_previews, exist_ok=True)

    try:
        raw_mesh = generate_from_image(
            image_path=os.path.abspath(args.image),
            out_dir=temp_dir,
            api_url=args.api_url,
            timeout=args.timeout,
        )
        print(f"Downloaded Hunyuan3D mesh: {raw_mesh}")
        _normalize_and_extract_mesh(raw_mesh, args, out_previews)
    finally:
        if not args.keep_temp and os.path.exists(temp_dir):
            shutil.rmtree(temp_dir, ignore_errors=True)

    return 0


def _cmd_import_glb(args: argparse.Namespace) -> int:
    raw_mesh = os.path.abspath(args.mesh)
    if not os.path.isfile(raw_mesh):
        print(f"Error: mesh file not found: {raw_mesh}", file=sys.stderr)
        return 2

    temp_dir = tempfile.mkdtemp(prefix="prop_forge_import_")
    out_previews = os.path.abspath(args.out_previews) if args.out_previews else temp_dir
    os.makedirs(out_previews, exist_ok=True)
    try:
        _normalize_and_extract_mesh(raw_mesh, args, out_previews)
    finally:
        if os.path.exists(temp_dir):
            shutil.rmtree(temp_dir, ignore_errors=True)
    return 0


def _cmd_drive_generate(args: argparse.Namespace) -> int:
    temp_dir = tempfile.mkdtemp(prefix="prop_forge_drive_")
    out_previews = os.path.abspath(args.out_previews) if args.out_previews else temp_dir
    os.makedirs(out_previews, exist_ok=True)
    try:
        local_glb = upload_and_wait_glb(
            image_path=os.path.abspath(args.image),
            name=args.name,
            out_dir=temp_dir,
            inbox_id=args.inbox_id,
            outbox_id=args.outbox_id,
            poll_interval=args.poll_interval,
            timeout=args.timeout,
        )
        print(f"Downloaded from Drive outbox: {local_glb}")
        _normalize_and_extract_mesh(local_glb, args, out_previews)
    finally:
        if not args.keep_temp and os.path.exists(temp_dir):
            shutil.rmtree(temp_dir, ignore_errors=True)
    return 0


def _cmd_drive_generate_mv(args: argparse.Namespace) -> int:
    views = {"front": os.path.abspath(args.front)}
    if args.left:
        views["left"] = os.path.abspath(args.left)
    if args.back:
        views["back"] = os.path.abspath(args.back)
    if args.right:
        views["right"] = os.path.abspath(args.right)

    out_dir = os.path.abspath(args.out_dir)
    local_glb = upload_multiview_and_wait_glb(
        views=views,
        name=args.name,
        out_dir=out_dir,
        inbox_mv_id=args.inbox_mv_id,
        outbox_id=args.outbox_id,
        poll_interval=args.poll_interval,
        timeout=args.timeout,
    )
    print(f"Downloaded multi-view GLB (ready for character_factory Station A3->A5): {local_glb}")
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

    p_hy = sub.add_parser("hunyuan", help="Generate 3D mesh via remote Hunyuan3D API, normalize/decimate in Blender, and export FBX.")
    p_hy.add_argument("--image", required=True, help="Input reference image for Hunyuan3D.")
    p_hy.add_argument("--name", required=True, help="Asset name (e.g. OldRadiator -> OldRadiator.fbx).")
    p_hy.add_argument("--api-url", default=None, help="Remote /generate URL (or set HUNYUAN3D_URL).")
    p_hy.add_argument("--height", type=float, default=1.0, help="Target height in meters (default: 1.0).")
    p_hy.add_argument("--max-tris", type=int, default=12000, help="Triangle budget for Decimate (default: 12000).")
    p_hy.add_argument("--rot-z", type=float, default=0.0, help="Optional Z rotation in degrees before export.")
    p_hy.add_argument("--out-models", required=True, help="Output directory for exported .fbx.")
    p_hy.add_argument("--out-textures", required=True, help="Output directory for extracted/synthesized PBR PNGs.")
    p_hy.add_argument("--out-previews", default=None, help="Output directory for studio preview PNG.")
    p_hy.add_argument("--render-res", type=int, default=768, help="Preview render resolution (default: 768).")
    p_hy.add_argument("--samples", type=int, default=48, help="Cycles preview samples (default: 48).")
    p_hy.add_argument("--blender", default=None, help="Explicit path to Blender executable.")
    p_hy.add_argument("--timeout", type=int, default=300, help="HTTP timeout in seconds (default: 300).")
    p_hy.add_argument("--no-render", action="store_true", help="Skip studio preview rendering.")
    p_hy.add_argument("--no-export", action="store_true", help="Skip FBX export.")
    p_hy.add_argument("--keep-temp", action="store_true", help="Keep downloaded raw mesh.")
    p_hy.set_defaults(func=_cmd_hunyuan)

    p_imp = sub.add_parser("import-glb", help="Import a local .glb/.obj (e.g. from Google Drive Hunyuan3D_Queue/outbox), normalize, and export FBX.")
    p_imp.add_argument("--mesh", required=True, help="Path to local .glb/.gltf/.obj file.")
    p_imp.add_argument("--name", required=True, help="Asset name (e.g. OldRadiator -> OldRadiator.fbx).")
    p_imp.add_argument("--height", type=float, default=1.0, help="Target height in meters (default: 1.0).")
    p_imp.add_argument("--max-tris", type=int, default=12000, help="Triangle budget for Decimate (default: 12000).")
    p_imp.add_argument("--rot-z", type=float, default=0.0, help="Optional Z rotation in degrees before export.")
    p_imp.add_argument("--out-models", required=True, help="Output directory for exported .fbx.")
    p_imp.add_argument("--out-textures", required=True, help="Output directory for extracted/synthesized PBR PNGs.")
    p_imp.add_argument("--out-previews", default=None, help="Output directory for studio preview PNG.")
    p_imp.add_argument("--render-res", type=int, default=768, help="Preview render resolution (default: 768).")
    p_imp.add_argument("--samples", type=int, default=48, help="Cycles preview samples (default: 48).")
    p_imp.add_argument("--blender", default=None, help="Explicit path to Blender executable.")
    p_imp.add_argument("--no-render", action="store_true", help="Skip studio preview rendering.")
    p_imp.add_argument("--no-export", action="store_true", help="Skip FBX export.")
    p_imp.set_defaults(func=_cmd_import_glb)

    p_drv = sub.add_parser("drive-generate", help="Upload image to Drive Hunyuan3D_Queue/inbox, auto-wait for outbox .glb, and export FBX.")
    p_drv.add_argument("--image", required=True, help="Input reference image.")
    p_drv.add_argument("--name", required=True, help="Asset name (e.g. RustedToolbox -> RustedToolbox.fbx).")
    p_drv.add_argument("--inbox-id", default=DEFAULT_INBOX_ID, help="Google Drive inbox folder ID.")
    p_drv.add_argument("--outbox-id", default=DEFAULT_OUTBOX_ID, help="Google Drive outbox folder ID.")
    p_drv.add_argument("--poll-interval", type=int, default=25, help="Seconds between Drive outbox polls (default: 25).")
    p_drv.add_argument("--timeout", type=int, default=600, help="Max wait seconds (default: 600).")
    p_drv.add_argument("--height", type=float, default=1.0, help="Target height in meters (default: 1.0).")
    p_drv.add_argument("--max-tris", type=int, default=12000, help="Triangle budget for Decimate (default: 12000).")
    p_drv.add_argument("--rot-z", type=float, default=0.0, help="Optional Z rotation in degrees before export.")
    p_drv.add_argument("--out-models", required=True, help="Output directory for exported .fbx.")
    p_drv.add_argument("--out-textures", required=True, help="Output directory for extracted/synthesized PBR PNGs.")
    p_drv.add_argument("--out-previews", default=None, help="Output directory for studio preview PNG.")
    p_drv.add_argument("--render-res", type=int, default=768, help="Preview render resolution (default: 768).")
    p_drv.add_argument("--samples", type=int, default=48, help="Cycles preview samples (default: 48).")
    p_drv.add_argument("--blender", default=None, help="Explicit path to Blender executable.")
    p_drv.add_argument("--no-render", action="store_true", help="Skip studio preview rendering.")
    p_drv.add_argument("--no-export", action="store_true", help="Skip FBX export.")
    p_drv.add_argument("--keep-temp", action="store_true", help="Keep downloaded raw mesh.")
    p_drv.set_defaults(func=_cmd_drive_generate)

    p_mv = sub.add_parser(
        "drive-generate-mv",
        help="Upload multi-view character/creature images to Drive inbox_mv, wait for Hunyuan3D-2mv .glb.",
    )
    p_mv.add_argument("--front", required=True, help="Front A-Pose view image (required).")
    p_mv.add_argument("--left", default=None, help="Left profile view image.")
    p_mv.add_argument("--back", default=None, help="Back view image.")
    p_mv.add_argument("--right", default=None, help="Right profile view image.")
    p_mv.add_argument("--name", required=True, help="Character/asset ID (e.g. StalkerOni_v2 -> StalkerOni_v2.glb).")
    p_mv.add_argument("--out-dir", required=True, help="Output directory to save downloaded .glb.")
    p_mv.add_argument("--inbox-mv-id", default=DEFAULT_INBOX_MV_ID, help="Google Drive inbox_mv folder ID.")
    p_mv.add_argument("--outbox-id", default=DEFAULT_OUTBOX_ID, help="Google Drive outbox folder ID.")
    p_mv.add_argument("--poll-interval", type=int, default=25, help="Seconds between Drive outbox polls (default: 25).")
    p_mv.add_argument("--timeout", type=int, default=600, help="Max wait seconds (default: 600).")
    p_mv.set_defaults(func=_cmd_drive_generate_mv)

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
