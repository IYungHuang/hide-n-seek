"""Tier 1 (pure Python, < 2 s) + opt-in Tier 2 (headless Blender) tests for core schemas and Station A3.

Run:  python3 -m pytest tools/character_factory/tests/test_core_a3.py
Tier 2 (about a minute, launches Blender):  CF_RUN_BLENDER=1 python3 -m pytest tools/character_factory/tests/test_core_a3.py -k blender
"""
from __future__ import annotations

import json
import os
import re
import subprocess
import sys
from pathlib import Path

import numpy as np
import pytest

TOOLS_DIR = Path(__file__).resolve().parents[2]
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

from character_factory import SCHEMA_DIR, SPEC_DIR  # noqa: E402
from character_factory.core import bone_map, manifest, texture_polish as tp  # noqa: E402

PACKAGE_DIR = TOOLS_DIR / "character_factory"
BLENDER = os.environ.get("BLENDER_BIN", "/Applications/Blender.app/Contents/MacOS/Blender")


# ------------------------------------------------------------------------------------------
# Schemas and manifest
# ------------------------------------------------------------------------------------------

@pytest.mark.parametrize("name", ["character_spec", "manifest_v2", "motion_brief"])
def test_schemas_are_valid_json_schema(name):
    jsonschema = pytest.importorskip("jsonschema")
    schema = json.loads((SCHEMA_DIR / f"{name}.schema.json").read_text())
    jsonschema.validators.validator_for(schema).check_schema(schema)


def test_heavy_oni_spec_validates():
    spec = manifest.load_character_spec(SPEC_DIR / "heavy_oni_v2.yaml")
    assert spec["finger_tier"] == "none"
    assert spec["height_m"] == pytest.approx(2.18)
    assert spec["rom_profile"] == "tps_heavy_armored"
    assert spec["retopo"]["target_faces"] == 14000
    assert spec["retopo"]["use_mesh_symmetry"] is False
    assert spec["helper_drivers"]["Helper_Pauldron_L"]["elevation_clamp_deg"] == 35.0
    # Armor bounds are relative: no value may look like an absolute metre height of the old rig.
    for key, value in spec["armor_bounds"].items():
        assert isinstance(value, (int, float)) and abs(value) <= 60, key


def test_character_spec_rejects_bad_finger_tier():
    spec = manifest.load_character_spec(SPEC_DIR / "heavy_oni_v2.yaml")
    spec["finger_tier"] = "claws"
    with pytest.raises(manifest.ManifestError):
        manifest.validate_character_spec(spec)


def _example_manifest():
    doc = manifest.new_manifest("HeavyOni_v2", "v2", finger_tier="none",
                                extra={"bone_map": bone_map.manifest_bone_map("none"),
                                       "textures": {"albedo": "textures/Albedo.png",
                                                    "normal": {"path": "textures/Normal.png", "colorspace": "Linear",
                                                               "convention": "OpenGL +Y"}},
                                       "twist_drivers": [{"bone": "ForeArmTwist_L", "source": "Hand_L", "factor": 0.6}],
                                       "helper_drivers": [{"bone": "Helper_Pauldron_L", "source": "UpperArm_L",
                                                           "follow": 0.45, "twist_follow": 0.0,
                                                           "elevation_clamp_deg": 35.0}]})
    return doc


def test_manifest_roundtrip_and_hashes(tmp_path):
    tex = tmp_path / "textures" / "Albedo.png"
    tex.parent.mkdir()
    tex.write_bytes(b"not really a png")
    doc = _example_manifest()
    doc["textures"]["albedo"] = manifest.file_ref(tex, tmp_path, colorspace="sRGB")
    out = manifest.save_manifest(doc, tmp_path / "manifest_v2.json")
    back = manifest.load_manifest(out)
    assert back == json.loads(json.dumps(doc))
    assert back["textures"]["albedo"]["sha256"] == manifest.sha256_bytes(b"not really a png")
    assert manifest.verify_hashes(back, tmp_path) == []
    tex.write_bytes(b"changed")
    assert manifest.verify_hashes(back, tmp_path)


def test_manifest_rejects_invalid():
    doc = _example_manifest()
    del doc["canonical_pose"]
    with pytest.raises(manifest.ManifestError):
        manifest.validate_manifest(doc)
    doc = _example_manifest()
    doc["textures"]["albedo"] = "/abs/path/Albedo.png"  # paths must be relative to the manifest
    with pytest.raises(manifest.ManifestError):
        manifest.validate_manifest(doc)
    doc = _example_manifest()
    doc["schema_version"] = "1.0"
    with pytest.raises(manifest.ManifestError):
        manifest.validate_manifest(doc)


def test_motion_brief_schema_conditionals():
    brief = {"brief_version": 1, "motion_id": "Roar", "source_type": "multiview_sheet",
             "target_skeleton": "canonical_humanoid_v1", "fps": 30, "duration_s": 2.0,
             "sheet": {"image": "roar.png", "rows": 2, "columns": 8}}
    manifest.validate_motion_brief(brief)
    long_sheet = dict(brief, duration_s=5.0)
    with pytest.raises(manifest.ManifestError):
        manifest.validate_motion_brief(long_sheet)
    video = {"brief_version": 1, "motion_id": "Combo", "source_type": "video_mocap",
             "target_skeleton": "canonical_humanoid_v1", "fps": 30}
    with pytest.raises(manifest.ManifestError):
        manifest.validate_motion_brief(video)


# ------------------------------------------------------------------------------------------
# Canonical skeleton and bone map
# ------------------------------------------------------------------------------------------

@pytest.mark.parametrize("tier", ["none", "mitten_2bone", "full_15bone"])
def test_canonical_hierarchy_contract(tier):
    assert bone_map.validate_hierarchy(tier) == []


def test_finger_tiers():
    none = set(bone_map.bone_names("none"))
    mitten = set(bone_map.bone_names("mitten_2bone"))
    full = set(bone_map.bone_names("full_15bone"))
    assert not any(n.startswith(("Thumb_", "Index_", "Fingers_")) for n in none)
    assert mitten - none == {"Thumb_01_L", "Fingers_01_L", "Thumb_01_R", "Fingers_01_R"}
    assert len(full - none) == 30
    assert "Fingers_01_L" not in full


def test_core_bones_and_parallel_twists():
    pm = bone_map.parent_map("none")
    assert pm["UpperArmTwist_L"] == "UpperArm_L" and pm["LowerArm_L"] == "UpperArm_L"
    assert pm["ForeArmTwist_R"] == "LowerArm_R" and pm["Hand_R"] == "LowerArm_R"
    assert pm["Helper_Pauldron_L"] == "Clavicle_L" and pm["Helper_Helmet"] == "Head"
    deform = set(bone_map.deform_bones("none"))
    assert "Root" not in deform and not any(n.startswith("Socket_") for n in deform)
    assert {"UpperArmTwist_L", "ForeArmTwist_L", "Helper_Pauldron_L", "Helper_Helmet"} <= deform


@pytest.mark.parametrize("canonical,unity,ue5,mixamo", [
    ("Pelvis", "Hips", "pelvis", "Hips"),
    ("Spine_01", "Spine", "spine_01", "Spine"),
    ("Spine_02", "Chest", "spine_02", "Spine1"),
    ("Spine_03", "UpperChest", "spine_03", "Spine2"),
    ("Clavicle_L", "LeftShoulder", "clavicle_l", "LeftShoulder"),
    ("UpperArm_L", "LeftUpperArm", "upperarm_l", "LeftArm"),
    ("LowerArm_R", "RightLowerArm", "lowerarm_r", "RightForeArm"),
    ("Thigh_L", "LeftUpperLeg", "thigh_l", "LeftUpLeg"),
    ("Toe_R", "RightToes", "ball_r", "RightToeBase"),
])
def test_bone_map_tables(canonical, unity, ue5, mixamo):
    assert bone_map.to_target(canonical, "unity") == unity
    assert bone_map.to_target(canonical, "ue5") == ue5
    assert bone_map.to_target(canonical, "mixamo") == mixamo
    assert bone_map.to_target(canonical, "mixamo", mixamo_prefix=True) == "mixamorig:" + mixamo
    for target, name in (("unity", unity), ("ue5", ue5), ("mixamo", mixamo)):
        assert bone_map.from_target(name, target) == canonical
    assert bone_map.from_target("mixamorig:" + mixamo, "mixamo") == canonical
    assert bone_map.from_target("mixamorig1:" + mixamo, "mixamo") == canonical


def test_bone_map_unmapped_and_tiers():
    assert bone_map.to_target("UpperArmTwist_L", "unity") is None
    assert bone_map.to_target("UpperArmTwist_L", "ue5") == "upperarm_twist_01_l"
    assert bone_map.to_target("Root", "mixamo") is None
    assert bone_map.from_target("HeadTop_End", "mixamo") is None
    assert bone_map.from_target("LeftIndexProximal", "unity", "full_15bone") == "Index_01_L"
    assert bone_map.from_target("LeftIndexProximal", "unity", "mitten_2bone") == "Fingers_01_L"
    assert bone_map.unity_human_trait_name("LeftThumbProximal") == "Left Thumb Proximal"
    assert bone_map.unity_human_trait_name("RightLittleDistal") == "Right Little Distal"
    assert bone_map.unity_human_trait_name("UpperChest") == "UpperChest"
    rename = bone_map.rename_map("mixamo", "ue5")
    assert rename["LeftForeArm"] == "lowerarm_l" and rename["Spine2"] == "spine_03"
    with pytest.raises(KeyError):
        bone_map.to_target("NoSuchBone", "unity")


def test_manifest_bone_map_unity_covers_required_humanoid():
    unity = bone_map.manifest_bone_map("none")["unity"]
    required = {"Hips", "Spine", "Chest", "UpperChest", "Neck", "Head", "LeftUpperArm", "LeftLowerArm", "LeftHand",
                "RightUpperArm", "RightLowerArm", "RightHand", "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
                "RightUpperLeg", "RightLowerLeg", "RightFoot"}
    assert required <= set(unity.values())


# ------------------------------------------------------------------------------------------
# Texture polish
# ------------------------------------------------------------------------------------------

def _height_field(n=128, seed=0):
    rng = np.random.default_rng(seed)
    y, x = np.mgrid[0:n, 0:n].astype(np.float32) / n
    big = 0.6 * np.sin(2 * np.pi * x) * np.cos(2 * np.pi * 1.5 * y)
    detail = np.zeros_like(x)
    for _ in range(12):
        fx, fy, ph = rng.uniform(4, 12), rng.uniform(4, 12), rng.uniform(0, 2 * np.pi)
        detail += 0.03 * np.sin(2 * np.pi * (fx * x + fy * y) + ph)
    return big, detail


def _gl_normals(height, rows_top_down=True):
    """OpenGL tangent normals of a height field stored with rows top-down (v grows upward)."""
    n = height.shape[0]
    dh_drow, dh_du = np.gradient(height * n * 0.05)
    dh_dv = -dh_drow if rows_top_down else dh_drow
    v = np.stack([-dh_du, -dh_dv, np.ones_like(height)], -1)
    v /= np.linalg.norm(v, axis=-1, keepdims=True)
    return tp.encode_normal(v)


def test_y_flip_detection_against_geometry():
    big, detail = _height_field()
    n_geo = _gl_normals(big + detail)
    n_src_gl = _gl_normals(big + detail * 1.6)  # the map adds more of the same detail
    n_src_dx = n_src_gl.copy()
    n_src_dx[..., 1] = 1.0 - n_src_dx[..., 1]
    keep = tp.detect_normal_y_flip(n_geo, n_src_gl)
    flip = tp.detect_normal_y_flip(n_geo, n_src_dx)
    assert keep["flip"] is False and keep["corr_keep"] > 0.5
    assert flip["flip"] is True and flip["corr_flip"] - flip["corr_keep"] > 0.02
    assert keep["corr_red"] > 0.5 and flip["corr_red"] > 0.0  # red is the control channel
    same = tp.detect_normal_y_flip(n_geo, n_geo)  # no map detail at all -> never flip
    assert same["flip"] is False


def test_y_flip_fix_restores_unit_opengl_normals():
    big, detail = _height_field(seed=3)
    gl = _gl_normals(big + detail)
    dx = gl.copy()
    dx[..., 1] = 1.0 - dx[..., 1]
    fixed = tp.fix_normal_y(dx)
    assert np.abs(fixed - gl).max() < 2e-3
    length = np.linalg.norm(tp.decode_normal(fixed), axis=-1)
    assert np.abs(length - 1).max() < 1e-4
    sloppy = gl * 0.9 + 0.05  # off-unit encoded normals get re-normalised
    assert np.abs(np.linalg.norm(tp.decode_normal(tp.renormalize_normals(sloppy)), axis=-1) - 1).max() < 1e-4


def test_y_flip_curl_vote():
    big, detail = _height_field(seed=5)
    gl = _gl_normals(big + detail)
    dx = gl.copy()
    dx[..., 1] = 1.0 - dx[..., 1]
    assert tp.y_flip_curl_vote(gl)["vote"] == "opengl"
    assert tp.y_flip_curl_vote(dx)["vote"] == "directx"


def test_decide_y_flip_uses_curl_when_geometry_inconclusive():
    weak = {"flip": False, "conclusive": False}
    assert tp.decide_y_flip(weak, {"vote": "directx", "ratio": 0.05})["flip"] is True
    assert tp.decide_y_flip(weak, {"vote": "opengl", "ratio": 6.0})["flip"] is False
    assert tp.decide_y_flip(weak, {"vote": "directx", "ratio": 0.8})["basis"] == "inconclusive_default_opengl"
    assert tp.decide_y_flip(weak, None)["flip"] is False
    strong = {"flip": True, "conclusive": True}
    assert tp.decide_y_flip(strong, {"vote": "opengl", "ratio": 9.0}) == {"flip": True, "basis": "geometry_correlation"}


def test_albedo_delighting_clamps_and_balances():
    n = 128
    rng = np.random.default_rng(1)
    y, x = np.mgrid[0:n, 0:n].astype(np.float32) / n
    base = np.stack([0.35 + 0.0 * x, 0.20 + 0.0 * x, 0.12 + 0.0 * x], -1)
    light = (0.35 + 1.3 * x)[..., None]  # baked-in left-to-right lighting gradient
    albedo = np.clip(base * light * (0.9 + 0.2 * rng.random((n, n, 1))), 0, None).astype(np.float32)
    albedo[:8] = 0.0005   # absurdly dark texels
    albedo[-8:] = 1.0     # blown-out texels
    ao = np.ones((n, n), np.float32)
    ao[40:60, 40:60] = 0.3
    metallic = np.zeros((n, n), np.float32)
    metallic[:, n // 2:] = 1.0
    out, stats = tp.delight_albedo(albedo, ao, metallic)
    lum = tp.luminance(out)
    diel, metal = metallic < 0.5, metallic >= 0.5
    assert lum[diel].min() >= 0.03 - 1e-3 and lum[diel].max() <= 0.80 + 1e-3
    assert lum[metal].min() >= 0.15 - 1e-3 and lum[metal].max() <= 0.95 + 1e-3
    assert out[diel].max() <= 0.80 + 1e-4 and out[metal].max() <= 0.95 + 1e-4
    assert stats["lowfreq_std_after"] < stats["lowfreq_std_before"]  # Retinex flattened the light field
    # Chroma is kept: hue ratios of a mid texel survive the delighting.
    i, j = 70, 20
    assert out[i, j, 0] / out[i, j, 1] == pytest.approx(albedo[i, j, 0] / albedo[i, j, 1], rel=1e-3)
    # AO fill lifts occluded texels relative to their neighbours.
    lifted = tp.delight_albedo(albedo, ao, metallic, retinex=0.0)[0]
    plain = tp.delight_albedo(albedo, np.ones_like(ao), metallic, retinex=0.0)[0]
    assert tp.luminance(lifted)[50, 50] > tp.luminance(plain)[50, 50] * 1.3


def test_clamp_albedo_exact_bounds():
    rgb = np.array([[[0.0, 0.0, 0.0], [1.0, 1.0, 1.0], [0.0, 0.0, 1.0], [0.5, 0.4, 0.3]]], np.float32)
    for m, (lo, hi) in ((0.0, tp.ALBEDO_DIELECTRIC), (1.0, tp.ALBEDO_METAL)):
        out = tp.clamp_albedo(rgb, np.full(rgb.shape[:2], m, np.float32))
        lum = tp.luminance(out)
        assert (lum >= lo - 1e-4).all() and (lum <= hi + 1e-4).all()
        assert out.max() <= hi + 1e-5


def test_segmented_roughness_ranges():
    n = 96
    rng = np.random.default_rng(2)
    rough = rng.random((n, n)).astype(np.float32) * 0.3 + 0.1  # glossy "plastic" source
    metallic = np.zeros((n, n), np.float32)
    metallic[:, :32] = 0.95      # bare metal
    metallic[:, 32:64] = 0.4     # rusty / painted armour
    metallic[:, 64:] = 0.02      # cloth / rubber
    neutral = np.full((n, n), 0.5, np.float32)
    out, stats = tp.remap_roughness(rough, metallic, neutral)
    for sl, (lo, hi) in ((np.s_[:, :32], tp.ROUGH_METAL), (np.s_[:, 32:64], tp.ROUGH_PAINTED),
                         (np.s_[:, 64:], tp.ROUGH_CLOTH)):
        seg = out[sl]
        assert seg.min() >= lo - 1e-6 and seg.max() <= hi + 1e-6
        assert seg.max() - seg.min() > 0.5 * (hi - lo)  # variation survives
    curv = neutral.copy()
    curv[:, :16] = 1.0   # convex metal edges
    curv[:, 16:32] = 0.0  # metal crevices
    worn, _ = tp.remap_roughness(rough, metallic, curv)
    assert np.allclose(worn[:, :16], out[:, :16] - tp.EDGE_WEAR, atol=1e-6)
    assert np.allclose(worn[:, 16:32], out[:, 16:32] + tp.CREVICE_DIRT, atol=1e-6)
    assert np.allclose(worn[:, 32:], out[:, 32:])  # wear only on bare metal


def test_emission_extraction():
    n = 64
    albedo = np.full((n, n, 3), 0.3, np.float32)
    albedo[10:14, 10:14] = [1.0, 0.25, 0.1]   # glowing eye
    albedo[40:50, 40:50] = [0.45, 0.22, 0.12]  # rust: red-brown but dark and muted
    em, stats = tp.extract_emission(albedo)
    assert stats["texels"] == 16
    assert em[12, 12, 0] > 0.9 and em[12, 12, 0] > em[12, 12, 1] * 2
    assert em[45, 45].max() == 0.0
    assert em[9, 12, 0] > 0.0  # gaussian glow bleeds past the core


def test_colour_roundtrip():
    c = np.linspace(0, 1, 101, dtype=np.float32)
    assert np.abs(tp.linear_to_srgb(tp.srgb_to_linear(c)) - c).max() < 1e-5


def test_polish_bake_dir_end_to_end(tmp_path):
    pytest.importorskip("PIL")
    n = 64
    big, detail = _height_field(n, seed=7)
    bake = tmp_path / "bake"
    bake.mkdir()
    np.save(bake / "n_geo.npy", _gl_normals(big + detail))
    src = _gl_normals(big + 1.5 * detail)
    src[..., 1] = 1 - src[..., 1]  # DirectX source -> must be detected and fixed
    np.save(bake / "n_src.npy", src)
    np.save(bake / "ao.npy", np.full((n, n), 0.8, np.float32))
    np.save(bake / "curvature.npy", np.full((n, n), 0.5, np.float32))
    np.save(bake / "albedo.npy", np.full((n, n, 3), 0.2, np.float32))
    met = np.zeros((n, n), np.float32)
    met[:, : n // 2] = 1
    np.save(bake / "metallic.npy", met)
    np.save(bake / "roughness.npy", np.random.default_rng(0).random((n, n)).astype(np.float32))
    np.save(bake / "mask.npy", np.ones((n, n), np.float32))
    report = tp.polish_bake_dir(bake, tmp_path / "out")
    assert report["normal"]["y_flip"]["flip"] is True and report["normal"]["applied_flip_in_polish"] is True
    for name in report["outputs"]:
        assert (tmp_path / "out" / name).exists()
    normal = tp.load_png(tmp_path / "out" / "Normal.png")
    assert normal.shape == (n, n, 3)
    assert report["albedo"]["clamp_violations"] == 0


# ------------------------------------------------------------------------------------------
# Engine neutrality guard
# ------------------------------------------------------------------------------------------

def test_package_has_no_forbidden_references():
    forbidden = re.compile(
        "Hide" + "NSeek|hide-n-seek|import\\s+cv" + "2|from\\s+cv" + "2|Assets/",
        re.IGNORECASE,
    )
    offenders = []
    own = [PACKAGE_DIR / "core", PACKAGE_DIR / "pipeline_a" / "retopo_bake.py", PACKAGE_DIR / "schemas",
           PACKAGE_DIR / "specs", PACKAGE_DIR / "pyproject.toml", PACKAGE_DIR / "__init__.py"]
    files = []
    for p in own:
        files.extend(sorted(p.rglob("*")) if p.is_dir() else [p])
    for f in files:
        if f.is_file() and f.suffix in (".py", ".json", ".yaml", ".toml"):
            text = f.read_text(encoding="utf-8")
            if forbidden.search(text):
                offenders.append(str(f))
    assert offenders == []


# ------------------------------------------------------------------------------------------
# Tier 2: headless Blender smoke test (opt in)
# ------------------------------------------------------------------------------------------

@pytest.mark.blender
@pytest.mark.skipif(os.environ.get("CF_RUN_BLENDER") != "1" or not Path(BLENDER).exists(),
                    reason="set CF_RUN_BLENDER=1 (and have Blender) to run the Tier 2 smoke test")
def test_blender_a3_smoke(tmp_path):
    script = PACKAGE_DIR / "pipeline_a" / "retopo_bake.py"
    cmd = [BLENDER, "-b", "--factory-startup", "--python", str(script), "--", "--smoke", "--out", str(tmp_path),
           "--polish-python", sys.executable]
    proc = subprocess.run(cmd, capture_output=True, text=True, timeout=900)
    assert proc.returncode == 0, proc.stdout[-4000:] + proc.stderr[-4000:]
    report = json.loads((tmp_path / "a3_report.json").read_text())
    assert report["smoke"]["passed"] is True, report["smoke"]
