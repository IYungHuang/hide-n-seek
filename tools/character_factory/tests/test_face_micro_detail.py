"""Unit tests for Layer 1 facial realism (tileable skin pore detail normal + zoned smoothness)."""
from __future__ import annotations

import tempfile
from pathlib import Path

import numpy as np
from PIL import Image

from tools.character_factory.pipeline_a.face_micro_detail import (
    compute_zoned_smoothness_and_detail_mask,
    generate_tileable_skin_pore_normal,
)


def test_tileable_skin_pore_normal_is_unit_and_periodic():
    with tempfile.TemporaryDirectory() as td:
        out = generate_tileable_skin_pore_normal(Path(td) / "SkinPore_DetailNormal.png", size=128, seed=7)
        arr = np.asarray(Image.open(out).convert("RGB"), dtype=np.float32) / 255.0
        nrm = arr * 2.0 - 1.0
        lens = np.linalg.norm(nrm, axis=2)
        assert arr.shape == (128, 128, 3)
        assert float(nrm[:, :, 2].min()) > 0.55
        assert np.allclose(lens, 1.0, atol=0.04)
        # Periodic wrap continuity between opposite edges
        edge_lr = np.abs(arr[:, 0, :] - arr[:, -1, :]).mean()
        edge_tb = np.abs(arr[0, :, :] - arr[-1, :, :]).mean()
        assert edge_lr < 0.08
        assert edge_tb < 0.08


def test_zoned_smoothness_separates_eyes_tzone_cheeks_and_cloth():
    H = 1.80
    res = 64
    yy, xx = np.mgrid[0:res, 0:res].astype(np.float32)
    px = (xx / (res - 1) - 0.5) * 0.24 * H
    pz = (0.82 + (1.0 - yy / (res - 1)) * 0.16) * H
    pos_w = np.stack([px, np.zeros_like(px), pz], axis=2)
    nrm_w = np.zeros_like(pos_w)
    nrm_w[:, :, 1] = -1.0
    uv_mask = np.ones((res, res), dtype=bool)

    # Warm skin everywhere except neutral grey cloth at outer perimeter and cool sclera at eyes
    albedo = np.full((res, res, 3), [0.72, 0.56, 0.48], dtype=np.float32)
    cloth = (np.abs(px) > 0.08 * H) | (pz < 0.84 * H)
    albedo[cloth] = [0.65, 0.65, 0.65]
    eye_l = (np.abs(px - 0.0225 * H) < 0.008 * H) & (np.abs(pz - 0.918 * H) < 0.005 * H)
    albedo[eye_l] = [0.75, 0.76, 0.75]

    smooth, dmask, stats = compute_zoned_smoothness_and_detail_mask(albedo, pos_w, nrm_w, uv_mask, H)

    eye_val = float(smooth[eye_l].mean())
    nose_val = float(smooth[(np.abs(px) < 0.008 * H) & (np.abs(pz - 0.898 * H) < 0.008 * H)].mean())
    cheek_val = float(smooth[(np.abs(px - 0.040 * H) < 0.008 * H) & (np.abs(pz - 0.888 * H) < 0.008 * H)].mean())
    cloth_val = float(smooth[cloth].mean())

    assert eye_val > 0.72, f"Expected glossy eyeball smoothness, got {eye_val}"
    assert nose_val > cheek_val + 0.06, f"Expected T-zone sheen > cheek ({nose_val} vs {cheek_val})"
    assert cheek_val > cloth_val + 0.12, f"Expected skin > cloth smoothness ({cheek_val} vs {cloth_val})"
    assert float(dmask[eye_l].mean()) < 0.25, "Eyes must be masked out of skin pore detail"
    assert float(dmask[cloth].mean()) < 0.15, "Cloth must be masked out of skin pore detail"
    assert stats["skin_detail_pct"] > 5.0
