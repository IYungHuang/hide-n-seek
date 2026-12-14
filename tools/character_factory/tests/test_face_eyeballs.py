"""Unit tests for Layer 2 independent eyeball texture & 3D pupil detection."""
from __future__ import annotations

import tempfile
from pathlib import Path

import numpy as np
from PIL import Image

from tools.character_factory.pipeline_a.face_eyeballs import (
    detect_3d_pupil_centers,
    generate_eyeball_textures,
)


def test_generate_eyeball_textures_produces_valid_maps():
    with tempfile.TemporaryDirectory() as td:
        paths = generate_eyeball_textures(Path(td), iris_rgb=(0.36, 0.43, 0.37), size=256)
        alb = np.asarray(Image.open(paths["albedo"]).convert("RGB"), dtype=np.float32) / 255.0
        nrm = np.asarray(Image.open(paths["normal"]).convert("RGB"), dtype=np.float32) / 255.0
        mg = np.asarray(Image.open(paths["metallic_gloss"]).convert("RGBA"), dtype=np.float32) / 255.0

        assert alb.shape == (256, 256, 3)
        # Center pupil must be very dark, outer sclera must be natural off-white
        assert float(alb[128, 128].mean()) < 0.08
        assert float(alb[128, 200].mean()) > 0.55
        # Cornea smoothness in alpha must be high gloss (> 0.90)
        assert float(mg[:, :, 3].mean()) > 0.90
        # Normal map must point forward (+Z)
        assert float((nrm[:, :, 2] * 2.0 - 1.0).min()) > 0.70


def test_detect_3d_pupil_centers_finds_symmetric_eyes():
    H = 2.0
    res = 64
    yy, xx = np.mgrid[0:res, 0:res].astype(np.float32)
    px = (xx / (res - 1) - 0.5) * 0.16 * H
    pz = (0.86 + (1.0 - yy / (res - 1)) * 0.10) * H
    pos_w = np.stack([px, np.full_like(px, -0.15), pz], axis=2)
    nrm_w = np.zeros_like(pos_w)
    nrm_w[:, :, 1] = -1.0
    uv_mask = np.ones((res, res), dtype=bool)

    alb = np.full((res, res, 3), 0.7, dtype=np.float32)
    p_l = (np.abs(px - 0.022 * H) < 0.004 * H) & (np.abs(pz - 0.920 * H) < 0.004 * H)
    p_r = (np.abs(px + 0.022 * H) < 0.004 * H) & (np.abs(pz - 0.920 * H) < 0.004 * H)
    alb[p_l | p_r] = 0.05

    res_p = detect_3d_pupil_centers(pos_w, nrm_w, uv_mask, alb, H)
    assert abs(res_p["L"][0] - 0.022 * H) < 0.005 * H
    assert abs(res_p["R"][0] + 0.022 * H) < 0.005 * H
    assert abs(res_p["L"][2] - 0.920 * H) < 0.005 * H
    assert res_p["L"][2] == res_p["R"][2]
