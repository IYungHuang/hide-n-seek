"""Unit tests for multiview_project_bake pure-NumPy helpers (Z-buffer occlusion & micro-normal)."""

from pathlib import Path
from PIL import Image
import numpy as np

from tools.character_factory.pipeline_a.multiview_project_bake import (
    _blend_micro_normal_from_albedo,
    _compute_ortho_visibility,
    _extract_fg_and_bbox,
)


def test_ortho_visibility_blocks_occluded_hip_behind_arm() -> None:
    # 4x4 texel grid: (0,0) = arm at x=+0.35, (0,1) = hip at x=+0.15, same (y,z)
    pos = np.zeros((8, 8, 3), dtype=np.float32)
    uv_mask = np.zeros((8, 8), dtype=bool)
    u_img = np.full((8, 8), 0.5, dtype=np.float32)
    v_img = np.full((8, 8), 0.5, dtype=np.float32)

    # Arm texel at (2, 2), hip texel at (2, 3) projecting to the exact same +X ortho pixel
    uv_mask[2, 2] = True
    uv_mask[2, 3] = True
    pos[2, 2] = [0.35, 0.0, 0.90]
    pos[2, 3] = [0.15, 0.0, 0.90]

    # +X side view (right_crop.png)
    vis_side = _compute_ortho_visibility(
        pos, uv_mask, u_img, v_img,
        np.array([1.0, 0.0, 0.0], dtype=np.float32),
        height_m=1.75,
        zres=64,
        depth_tol_frac=0.025,
    )
    assert vis_side[2, 2] is np.True_
    assert vis_side[2, 3] is np.False_

    # Front view (-Y): both arm and hip are at different u_img (0.7 vs 0.55) so both visible
    u_front = np.full((8, 8), 0.5, dtype=np.float32)
    u_front[2, 2] = 0.70
    u_front[2, 3] = 0.55
    vis_front = _compute_ortho_visibility(
        pos, uv_mask, u_front, v_img,
        np.array([0.0, -1.0, 0.0], dtype=np.float32),
        height_m=1.75,
        zres=64,
        depth_tol_frac=0.025,
    )
    assert vis_front[2, 2] is np.True_
    assert vis_front[2, 3] is np.True_


def test_blend_micro_normal_from_albedo_adds_edge_perturbation() -> None:
    h, w = 32, 32
    normal_rgb = np.full((h, w, 3), [0.5, 0.5, 1.0], dtype=np.float32)
    albedo_rgb = np.full((h, w, 3), 0.3, dtype=np.float32)
    albedo_rgb[:, 16:, :] = 0.7  # sharp vertical edge at x=16
    uv_mask = np.ones((h, w), dtype=bool)
    uv_mask[0, :] = False

    out = _blend_micro_normal_from_albedo(normal_rgb, albedo_rgb, uv_mask, strength=2.0)
    assert out.shape == (h, w, 3)
    # Outside uv_mask remains untouched
    assert np.allclose(out[0, 16], [0.5, 0.5, 1.0])
    # Along the albedo edge (x=15..16), X component of normal deviates from 0.5
    assert abs(float(out[16, 15, 0]) - 0.5) > 0.05
    # Output vectors remain unit length
    vec = out[16, 15] * 2.0 - 1.0
    assert abs(float(np.linalg.norm(vec)) - 1.0) < 1e-3


def test_extract_fg_suppresses_floor_shadow_flare(tmp_path: Path) -> None:
    # 100x100 neutral gray studio bg (128), dark narrow body (x=40..60), wide floor shadow at bottom rows (y=88..96, x=15..85)
    img = np.full((100, 100, 3), 128, dtype=np.uint8)
    img[10:95, 42:58] = [40, 38, 36]  # dark robe/legs
    img[88:96, 15:40] = [90, 90, 90]  # neutral gray left floor shadow
    img[88:96, 60:86] = [90, 90, 90]  # neutral gray right floor shadow
    p = tmp_path / "shadow_test.png"
    Image.fromarray(img, mode="RGB").save(p)

    _, mask, (x0, y0, x1, y1) = _extract_fg_and_bbox(p, bg_threshold=22.0)
    assert y0 <= 12 and y1 >= 90
    # Body width (16px) preserved without shadow flare (x0..x1 should stay tight around 42..58)
    assert x0 >= 38 and x1 <= 62
    assert mask[92, 20] is np.False_
    assert mask[92, 50] is np.True_
