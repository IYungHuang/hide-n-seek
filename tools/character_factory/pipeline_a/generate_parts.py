"""Station A2 Split-Part 3D Generation Orchestrator.

Reads a character spec + A1 normalized views and produces a deterministic `a2_plan.json`
splitting the character into:
  1. Base-body 3D generation job (multi-view Hyper3D/Hunyuan3D or Meshy A-Pose, or local mesh).
  2. Separate single-object 3D jobs for each `rigid_socket` / `semi_rigid_helper` attachment.
  3. Parametric soft-body entries for each `soft_body` attachment (no paid 3D generation).

Pure Python (zero bpy, zero OpenCV, zero project-specific imports).
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path
from typing import Any, Dict, List, Mapping, Optional

REPO_ROOT = Path(__file__).resolve().parents[3]
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from tools.character_factory.core.input_gate import validate_attachment_specs
from tools.character_factory.core.manifest import load_character_spec


def _canonical_socket_names() -> List[str]:
    canon_path = REPO_ROOT / "tools/character_factory/specs/canonical_humanoid_v1.json"
    data = json.loads(canon_path.read_text(encoding="utf-8"))
    return [b["name"] for b in data.get("bones", []) if isinstance(b, dict) and b.get("name")]


def build_a2_plan(
    spec: Mapping[str, Any],
    a1_dir: Optional[Path] = None,
    out_dir: Optional[Path] = None,
    mode: str = "plan",
    provider: str = "hyper3d",
    base_dir: Optional[Path] = None,
) -> Dict[str, Any]:
    """Build or validate a split-part Station A2 generation plan from `spec`."""
    if mode not in ("plan", "local"):
        raise ValueError(f"Unsupported mode {mode!r}; expected 'plan' or 'local'")

    char_id = str(spec["character_id"])
    height_m = float(spec.get("height_m", 1.75))
    source = dict(spec.get("source") or {})
    attachments = list(spec.get("attachments") or [])

    att_check = validate_attachment_specs(attachments, _canonical_socket_names(), base_dir=base_dir)
    if not att_check["passed"]:
        raise ValueError(f"Attachment spec validation failed: {att_check['failures']}")

    # 1. Base-body job
    base_views: List[str] = []
    if a1_dir is not None:
        for v in ("front", "right", "back", "left"):
            vp = Path(a1_dir) / f"{v}.png"
            if vp.exists():
                base_views.append(str(vp))

    local_base_model = source.get("model")
    if mode == "local" and local_base_model:
        p = Path(str(local_base_model)).expanduser()
        if not p.is_absolute() and base_dir is not None:
            p = base_dir / p
        if not p.exists():
            raise FileNotFoundError(f"Local base model not found: {p}")

    base_job: Dict[str, Any] = {
        "part_id": f"{char_id}_BaseBody",
        "kind": "base_body",
        "track": (spec.get("retopo") or {}).get("track", "organic"),
        "height_m": height_m,
        "provider": "local_mesh" if mode == "local" else provider,
        "pose_mode": "a-pose",
        "input_views": base_views,
        "local_mesh": str(local_base_model) if local_base_model else None,
        "prompt": source.get("prompt") or f"Clean A-Pose humanoid base body for {char_id}, no bulky gear",
    }

    # 2. Separate attachment jobs
    attachment_jobs: List[Dict[str, Any]] = []
    soft_body_entries: List[Dict[str, Any]] = []

    for att in attachments:
        att_id = str(att["id"])
        cls = str(att["class"])
        socket = str(att["socket"])

        if cls == "soft_body":
            soft_body_entries.append(
                {
                    "part_id": att_id,
                    "class": cls,
                    "socket": socket,
                    "generator": "parametric_soft_body",
                    "profile": att.get("profile", "cape"),
                    "paid_3d_gen": False,
                }
            )
            continue

        img_path = att.get("image")
        if img_path and base_dir is not None and not Path(str(img_path)).is_absolute():
            img_path = str(base_dir / str(img_path))

        local_mesh = att.get("mesh")
        if mode == "local" and local_mesh:
            mp = Path(str(local_mesh)).expanduser()
            if not mp.is_absolute() and base_dir is not None:
                mp = base_dir / mp
            if not mp.exists():
                raise FileNotFoundError(f"Local attachment mesh not found for '{att_id}': {mp}")
            local_mesh = str(mp)

        attachment_jobs.append(
            {
                "part_id": att_id,
                "class": cls,
                "socket": socket,
                "provider": "local_mesh" if mode == "local" else provider,
                "image": str(img_path) if img_path else None,
                "local_mesh": str(local_mesh) if local_mesh else None,
                "scale_m": att.get("scale_m"),
                "prompt": att.get("prompt") or f"Isolated watertight {att_id} attachment piece",
                "paid_3d_gen": mode != "local",
            }
        )

    plan: Dict[str, Any] = {
        "station": "A2",
        "character_id": char_id,
        "mode": mode,
        "base_body_job": base_job,
        "attachment_jobs": attachment_jobs,
        "soft_body_entries": soft_body_entries,
        "counts": {
            "total_attachments": len(attachments),
            "paid_3d_jobs": (0 if mode == "local" else 1 + len(attachment_jobs)),
            "parametric_soft_bodies": len(soft_body_entries),
        },
    }

    if out_dir is not None:
        out_path = Path(out_dir)
        out_path.mkdir(parents=True, exist_ok=True)
        (out_path / "a2_plan.json").write_text(json.dumps(plan, indent=2), encoding="utf-8")

    return plan


def main() -> None:
    parser = argparse.ArgumentParser(description="Station A2 Split-Part 3D Generation Orchestrator")
    parser.add_argument("--spec", required=True, help="Path to character_spec.yaml or .json")
    parser.add_argument("--a1-dir", default=None, help="Directory with A1 normalized views (front/right/back/left.png)")
    parser.add_argument("--out-dir", required=True, help="Output directory for a2_plan.json")
    parser.add_argument("--mode", default="plan", choices=["plan", "local"])
    parser.add_argument("--provider", default="hyper3d", choices=["hyper3d", "hunyuan3d", "meshy", "tripo"])
    args = parser.parse_args()

    spec_path = Path(args.spec)
    spec = load_character_spec(str(spec_path))
    plan = build_a2_plan(
        spec,
        a1_dir=Path(args.a1_dir) if args.a1_dir else None,
        out_dir=Path(args.out_dir),
        mode=args.mode,
        provider=args.provider,
        base_dir=spec_path.parent,
    )
    print(json.dumps({"station": "A2", "character_id": plan["character_id"], "counts": plan["counts"]}))


if __name__ == "__main__":
    main()
