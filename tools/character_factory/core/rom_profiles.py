"""Pure-Python 12-Pose ROM stress test profiles, bone hierarchy, and isolation masks.

Zero ``bpy`` dependency so Tier 1 pytest runs standalone in <2s.
Conforms to Cross-Project Character & Animation Factory Spec §3.2 & §4.5.
"""

from __future__ import annotations

from dataclasses import dataclass, field
from typing import Dict, List, Mapping, Optional, Sequence, Tuple

# ---------------------------------------------------------------------------
# Canonical Humanoid v1 Bone Hierarchy & Legacy Aliases (Spec §3.2)
# ---------------------------------------------------------------------------

CANONICAL_BONE_PARENTS: Dict[str, Optional[str]] = {
    "Root": None,
    "Pelvis": "Root",
    "Spine_01": "Pelvis",
    "Spine_02": "Spine_01",
    "Spine_03": "Spine_02",
    "Neck_01": "Spine_03",
    "Head": "Neck_01",
    "Helper_Helmet": "Head",
    "Socket_Helmet": "Helper_Helmet",
    "Socket_EyeAnchor": "Head",
    "Socket_Back": "Spine_03",
    "Socket_Cape": "Spine_03",
    # Left arm (Parallel leaf twist & helper bones per Spec §3.2)
    "Clavicle_L": "Spine_03",
    "Helper_Pauldron_L": "Clavicle_L",
    "Socket_Pauldron_L": "Helper_Pauldron_L",
    "UpperArm_L": "Clavicle_L",
    "UpperArmTwist_L": "UpperArm_L",
    "LowerArm_L": "UpperArm_L",
    "ForeArmTwist_L": "LowerArm_L",
    "Hand_L": "LowerArm_L",
    "Socket_Weapon_L": "Hand_L",
    # Right arm
    "Clavicle_R": "Spine_03",
    "Helper_Pauldron_R": "Clavicle_R",
    "Socket_Pauldron_R": "Helper_Pauldron_R",
    "UpperArm_R": "Clavicle_R",
    "UpperArmTwist_R": "UpperArm_R",
    "LowerArm_R": "UpperArm_R",
    "ForeArmTwist_R": "LowerArm_R",
    "Hand_R": "LowerArm_R",
    "Socket_Weapon_R": "Hand_R",
    # Left leg
    "Thigh_L": "Pelvis",
    "ThighTwist_L": "Thigh_L",
    "Calf_L": "Thigh_L",
    "Foot_L": "Calf_L",
    "Toe_L": "Foot_L",
    # Right leg
    "Thigh_R": "Pelvis",
    "ThighTwist_R": "Thigh_R",
    "Calf_R": "Thigh_R",
    "Foot_R": "Calf_R",
    "Toe_R": "Foot_R",
}

CANONICAL_CORE_DEFORM_BONES: Tuple[str, ...] = (
    "Pelvis",
    "Spine_01",
    "Spine_02",
    "Spine_03",
    "Neck_01",
    "Head",
    "Helper_Helmet",
    "Clavicle_L",
    "Helper_Pauldron_L",
    "UpperArm_L",
    "UpperArmTwist_L",
    "LowerArm_L",
    "ForeArmTwist_L",
    "Hand_L",
    "Clavicle_R",
    "Helper_Pauldron_R",
    "UpperArm_R",
    "UpperArmTwist_R",
    "LowerArm_R",
    "ForeArmTwist_R",
    "Hand_R",
    "Thigh_L",
    "Calf_L",
    "Foot_L",
    "Toe_L",
    "Thigh_R",
    "Calf_R",
    "Foot_R",
    "Toe_R",
)

# Fallback aliases for non-canonical rigs (Mixamo, Unity Humanoid, UE5 Mannequin)
DEFAULT_BONE_ALIASES: Dict[str, Tuple[str, ...]] = {
    "Root": ("Root", "root"),
    "Pelvis": ("Pelvis", "pelvis", "Hips", "mixamorig:Hips"),
    "Spine_01": ("Spine_01", "spine_01", "Spine", "mixamorig:Spine"),
    "Spine_02": ("Spine_02", "spine_02", "Spine1", "Chest", "mixamorig:Spine1"),
    "Spine_03": ("Spine_03", "spine_03", "Spine2", "UpperChest", "Chest", "mixamorig:Spine2"),
    "Neck_01": ("Neck_01", "neck_01", "Neck", "mixamorig:Neck"),
    "Head": ("Head", "head", "mixamorig:Head"),
    "Helper_Helmet": ("Helper_Helmet", "HelmetHelper"),
    "Clavicle_L": ("Clavicle_L", "clavicle_l", "LeftShoulder", "mixamorig:LeftShoulder"),
    "Helper_Pauldron_L": ("Helper_Pauldron_L", "Pauldron_L"),
    "UpperArm_L": ("UpperArm_L", "upperarm_l", "LeftUpperArm", "LeftArm", "mixamorig:LeftArm"),
    "UpperArmTwist_L": ("UpperArmTwist_L", "upperarm_twist_01_l", "LeftUpperArmTwist"),
    "LowerArm_L": ("LowerArm_L", "lowerarm_l", "LeftLowerArm", "LeftForeArm", "mixamorig:LeftForeArm"),
    "ForeArmTwist_L": ("ForeArmTwist_L", "lowerarm_twist_01_l", "LeftForeArmTwist"),
    "Hand_L": ("Hand_L", "hand_l", "LeftHand", "mixamorig:LeftHand"),
    "Clavicle_R": ("Clavicle_R", "clavicle_r", "RightShoulder", "mixamorig:RightShoulder"),
    "Helper_Pauldron_R": ("Helper_Pauldron_R", "Pauldron_R"),
    "UpperArm_R": ("UpperArm_R", "upperarm_r", "RightUpperArm", "RightArm", "mixamorig:RightArm"),
    "UpperArmTwist_R": ("UpperArmTwist_R", "upperarm_twist_01_r", "RightUpperArmTwist"),
    "LowerArm_R": ("LowerArm_R", "lowerarm_r", "RightLowerArm", "RightForeArm", "mixamorig:RightForeArm"),
    "ForeArmTwist_R": ("ForeArmTwist_R", "lowerarm_twist_01_r", "RightForeArmTwist"),
    "Hand_R": ("Hand_R", "hand_r", "RightHand", "mixamorig:RightHand"),
    "Thigh_L": ("Thigh_L", "thigh_l", "LeftUpperLeg", "LeftUpLeg", "mixamorig:LeftUpLeg"),
    "ThighTwist_L": ("ThighTwist_L", "thigh_twist_01_l"),
    "Calf_L": ("Calf_L", "calf_l", "LeftLowerLeg", "LeftLeg", "mixamorig:LeftLeg"),
    "Foot_L": ("Foot_L", "foot_l", "LeftFoot", "mixamorig:LeftFoot"),
    "Toe_L": ("Toe_L", "ball_l", "LeftToes", "LeftToeBase", "mixamorig:LeftToeBase"),
    "Thigh_R": ("Thigh_R", "thigh_r", "RightUpperLeg", "RightUpLeg", "mixamorig:RightUpLeg"),
    "ThighTwist_R": ("ThighTwist_R", "thigh_twist_01_r"),
    "Calf_R": ("Calf_R", "calf_r", "RightLowerLeg", "RightLeg", "mixamorig:RightLeg"),
    "Foot_R": ("Foot_R", "foot_r", "RightFoot", "mixamorig:RightFoot"),
    "Toe_R": ("Toe_R", "ball_r", "RightToes", "RightToeBase", "mixamorig:RightToeBase"),
}


# ---------------------------------------------------------------------------
# Joint Band Definitions for Volume Collapse & Normal-Flip Evaluation
# ---------------------------------------------------------------------------


@dataclass(frozen=True)
class JointBandDefinition:
    """Defines an anatomical joint band (±0.12 L) evaluated for collapse and normal inversion."""

    name: str
    parent_bone: str
    child_bone: str
    limb_bones: Tuple[str, ...]
    band_half_ratio: float = 0.12
    # Center along child bone: 0.0 = at joint (child head), 0.5 = mid-segment (e.g. twist seam)
    center_t_on_child: float = 0.0


CANONICAL_JOINT_BANDS: Tuple[JointBandDefinition, ...] = (
    JointBandDefinition(
        name="Shoulder_L",
        parent_bone="Clavicle_L",
        child_bone="UpperArm_L",
        limb_bones=("Clavicle_L", "UpperArm_L", "UpperArmTwist_L"),
    ),
    JointBandDefinition(
        name="Shoulder_R",
        parent_bone="Clavicle_R",
        child_bone="UpperArm_R",
        limb_bones=("Clavicle_R", "UpperArm_R", "UpperArmTwist_R"),
    ),
    JointBandDefinition(
        name="Elbow_L",
        parent_bone="UpperArm_L",
        child_bone="LowerArm_L",
        limb_bones=("UpperArm_L", "UpperArmTwist_L", "LowerArm_L", "ForeArmTwist_L"),
    ),
    JointBandDefinition(
        name="Elbow_R",
        parent_bone="UpperArm_R",
        child_bone="LowerArm_R",
        limb_bones=("UpperArm_R", "UpperArmTwist_R", "LowerArm_R", "ForeArmTwist_R"),
    ),
    JointBandDefinition(
        name="Wrist_L",
        parent_bone="LowerArm_L",
        child_bone="Hand_L",
        limb_bones=("LowerArm_L", "ForeArmTwist_L", "Hand_L"),
    ),
    JointBandDefinition(
        name="Wrist_R",
        parent_bone="LowerArm_R",
        child_bone="Hand_R",
        limb_bones=("LowerArm_R", "ForeArmTwist_R", "Hand_R"),
    ),
    JointBandDefinition(
        name="Hip_L",
        parent_bone="Pelvis",
        child_bone="Thigh_L",
        limb_bones=("Pelvis", "Thigh_L", "ThighTwist_L"),
    ),
    JointBandDefinition(
        name="Hip_R",
        parent_bone="Pelvis",
        child_bone="Thigh_R",
        limb_bones=("Pelvis", "Thigh_R", "ThighTwist_R"),
    ),
    JointBandDefinition(
        name="Knee_L",
        parent_bone="Thigh_L",
        child_bone="Calf_L",
        limb_bones=("Thigh_L", "ThighTwist_L", "Calf_L"),
    ),
    JointBandDefinition(
        name="Knee_R",
        parent_bone="Thigh_R",
        child_bone="Calf_R",
        limb_bones=("Thigh_R", "ThighTwist_R", "Calf_R"),
    ),
)


# ---------------------------------------------------------------------------
# 12-Pose ROM Matrix (Spec §4.5: P01..P12)
# ---------------------------------------------------------------------------


@dataclass(frozen=True)
class ROMPoseSpec:
    """Single pose in the 12-Pose ROM stress test matrix.

    ``bone_rotations_deg`` maps canonical bone names to local XYZ Euler rotations
    in degrees in Canonical Humanoid v1 bone space (+Y along bone, +X primary
    flexion hinge, +Z forward / palm normal).
    """

    pose_id: str
    name: str
    frame: int
    description: str
    bone_rotations_deg: Dict[str, Tuple[float, float, float]]
    pelvis_offset_norm: Tuple[float, float, float] = (0.0, 0.0, 0.0)  # Fraction of H
    active_bones: Tuple[str, ...] = ()
    # Non-adjacent static bones checked for weight bleed (hop >= 2 from active bones)
    static_bleed_check_bones: Tuple[str, ...] = ()
    # Joint bands of primary interest in this pose (all bands are still evaluated)
    focus_joint_bands: Tuple[str, ...] = ()
    # Focus camera target bone & zoom radius multiplier for View 3 (Focus Close-up)
    focus_bone: str = "Spine_03"
    focus_radius_scale: float = 0.28


ROM_12_POSES: Tuple[ROMPoseSpec, ...] = (
    ROMPoseSpec(
        pose_id="P01",
        name="Rest_APose",
        frame=1,
        description="Neutral -42 deg A-Pose bind baseline reference.",
        bone_rotations_deg={},
        active_bones=(),
        static_bleed_check_bones=(),
        focus_joint_bands=(),
        focus_bone="Spine_03",
        focus_radius_scale=0.35,
    ),
    ROMPoseSpec(
        pose_id="P02",
        name="ArmsDown_Relaxed",
        frame=2,
        description="Arms relaxed down to -78 deg (-36 deg adduction from -42 deg A-Pose); isolates arms vs torso/back-gear/legs.",
        bone_rotations_deg={
            "UpperArm_L": (0.0, 0.0, -36.0),
            "LowerArm_L": (10.0, 0.0, 0.0),
            "UpperArm_R": (0.0, 0.0, 36.0),
            "LowerArm_R": (10.0, 0.0, 0.0),
        },
        active_bones=(
            "UpperArm_L", "UpperArmTwist_L", "LowerArm_L", "ForeArmTwist_L", "Hand_L",
            "UpperArm_R", "UpperArmTwist_R", "LowerArm_R", "ForeArmTwist_R", "Hand_R",
            "Helper_Pauldron_L", "Helper_Pauldron_R",
        ),
        static_bleed_check_bones=(
            "Spine_03", "Spine_02", "Spine_01", "Pelvis", "Head",
            "Thigh_L", "Calf_L", "Thigh_R", "Calf_R",
        ),
        focus_joint_bands=("Shoulder_L", "Shoulder_R"),
        focus_bone="UpperArm_L",
        focus_radius_scale=0.25,
    ),
    ROMPoseSpec(
        pose_id="P03",
        name="Overhead_Reach_160",
        frame=3,
        description="Arms raised overhead to 160 deg (+22 deg clavicle elevation); tests shoulder stretch & 35 deg pauldron clamp.",
        bone_rotations_deg={
            "Clavicle_L": (0.0, 0.0, 22.0),
            "UpperArm_L": (10.0, 0.0, 90.0),
            "LowerArm_L": (15.0, 0.0, 0.0),
            "Clavicle_R": (0.0, 0.0, -22.0),
            "UpperArm_R": (10.0, 0.0, -90.0),
            "LowerArm_R": (15.0, 0.0, 0.0),
        },
        active_bones=(
            "Clavicle_L", "Helper_Pauldron_L", "UpperArm_L", "UpperArmTwist_L",
            "LowerArm_L", "ForeArmTwist_L", "Hand_L",
            "Clavicle_R", "Helper_Pauldron_R", "UpperArm_R", "UpperArmTwist_R",
            "LowerArm_R", "ForeArmTwist_R", "Hand_R",
        ),
        static_bleed_check_bones=(
            "Spine_02", "Spine_01", "Pelvis", "Head",
            "Thigh_L", "Calf_L", "Thigh_R", "Calf_R",
        ),
        focus_joint_bands=("Shoulder_L", "Shoulder_R"),
        focus_bone="Clavicle_L",
        focus_radius_scale=0.28,
    ),
    ROMPoseSpec(
        pose_id="P04",
        name="CrossChest_RifleAim",
        frame=4,
        description="Two-handed TPS/FPS rifle aim across chest with left support reach and right firing grip.",
        bone_rotations_deg={
            "Spine_02": (5.0, -8.0, 0.0),
            "Spine_03": (5.0, -10.0, 0.0),
            "Clavicle_L": (12.0, 0.0, 8.0),
            "UpperArm_L": (65.0, 25.0, 30.0),
            "LowerArm_L": (75.0, 0.0, 0.0),
            "Hand_L": (0.0, -35.0, 0.0),
            "Clavicle_R": (6.0, 0.0, -5.0),
            "UpperArm_R": (48.0, -20.0, -18.0),
            "LowerArm_R": (88.0, 0.0, 0.0),
            "Hand_R": (0.0, 25.0, 0.0),
            "Head": (0.0, 14.0, 0.0),
        },
        active_bones=(
            "Spine_02", "Spine_03", "Neck_01", "Head", "Helper_Helmet",
            "Clavicle_L", "Helper_Pauldron_L", "UpperArm_L", "UpperArmTwist_L",
            "LowerArm_L", "ForeArmTwist_L", "Hand_L",
            "Clavicle_R", "Helper_Pauldron_R", "UpperArm_R", "UpperArmTwist_R",
            "LowerArm_R", "ForeArmTwist_R", "Hand_R",
        ),
        static_bleed_check_bones=("Pelvis", "Thigh_L", "Calf_L", "Thigh_R", "Calf_R"),
        focus_joint_bands=("Shoulder_L", "Shoulder_R", "Elbow_L", "Elbow_R"),
        focus_bone="Spine_03",
        focus_radius_scale=0.32,
    ),
    ROMPoseSpec(
        pose_id="P05",
        name="Elbow_MaxFlex_140",
        frame=5,
        description="Maximum 140 deg elbow flexion; tests inner-elbow crease volume preservation and normal inversion.",
        bone_rotations_deg={
            "UpperArm_L": (25.0, 0.0, 15.0),
            "LowerArm_L": (140.0, 0.0, 0.0),
            "UpperArm_R": (25.0, 0.0, -15.0),
            "LowerArm_R": (140.0, 0.0, 0.0),
        },
        active_bones=(
            "UpperArm_L", "UpperArmTwist_L", "LowerArm_L", "ForeArmTwist_L", "Hand_L",
            "UpperArm_R", "UpperArmTwist_R", "LowerArm_R", "ForeArmTwist_R", "Hand_R",
            "Helper_Pauldron_L", "Helper_Pauldron_R",
        ),
        static_bleed_check_bones=(
            "Spine_03", "Spine_02", "Spine_01", "Pelvis", "Head",
            "Thigh_L", "Calf_L", "Thigh_R", "Calf_R",
        ),
        focus_joint_bands=("Elbow_L", "Elbow_R"),
        focus_bone="LowerArm_L",
        focus_radius_scale=0.22,
    ),
    ROMPoseSpec(
        pose_id="P06",
        name="Forearm_Twist_90",
        frame=6,
        description="Forearm pronation stress (>=90 deg nominal, 115 deg full pronation + 25 deg wrist flex); catches candy-wrapper pinch if ForeArmTwist +0.60 is missing.",
        bone_rotations_deg={
            "UpperArm_L": (35.0, 0.0, 20.0),
            "LowerArm_L": (55.0, 0.0, 0.0),
            "Hand_L": (25.0, 115.0, 0.0),
            "UpperArm_R": (35.0, 0.0, -20.0),
            "LowerArm_R": (55.0, 0.0, 0.0),
            "Hand_R": (25.0, -115.0, 0.0),
        },
        active_bones=(
            "UpperArm_L", "UpperArmTwist_L", "LowerArm_L", "ForeArmTwist_L", "Hand_L",
            "UpperArm_R", "UpperArmTwist_R", "LowerArm_R", "ForeArmTwist_R", "Hand_R",
            "Helper_Pauldron_L", "Helper_Pauldron_R",
        ),
        static_bleed_check_bones=(
            "Spine_03", "Spine_02", "Spine_01", "Pelvis", "Head",
            "Thigh_L", "Calf_L", "Thigh_R", "Calf_R",
        ),
        focus_joint_bands=("Wrist_L", "Wrist_R"),
        focus_bone="Hand_L",
        focus_radius_scale=0.24,
    ),
    ROMPoseSpec(
        pose_id="P07",
        name="UpperArm_Twist_80",
        frame=7,
        description="Upper arm raised 90 deg with 80 deg axial twist; tests UpperArmTwist -0.55 counter-twist against deltoid pinch.",
        bone_rotations_deg={
            "UpperArm_L": (90.0, 80.0, 0.0),
            "LowerArm_L": (25.0, 0.0, 0.0),
            "UpperArm_R": (90.0, -80.0, 0.0),
            "LowerArm_R": (25.0, 0.0, 0.0),
        },
        active_bones=(
            "UpperArm_L", "UpperArmTwist_L", "LowerArm_L", "ForeArmTwist_L", "Hand_L",
            "UpperArm_R", "UpperArmTwist_R", "LowerArm_R", "ForeArmTwist_R", "Hand_R",
            "Helper_Pauldron_L", "Helper_Pauldron_R",
        ),
        static_bleed_check_bones=(
            "Spine_03", "Spine_02", "Spine_01", "Pelvis", "Head",
            "Thigh_L", "Calf_L", "Thigh_R", "Calf_R",
        ),
        focus_joint_bands=("Shoulder_L", "Shoulder_R"),
        focus_bone="UpperArm_L",
        focus_radius_scale=0.26,
    ),
    ROMPoseSpec(
        pose_id="P08",
        name="Spine_Twist_50",
        frame=8,
        description="50 deg upper-body axial yaw twist across Spine_01..03; isolates torso twist from pelvis/legs.",
        bone_rotations_deg={
            "Spine_01": (0.0, 15.0, 0.0),
            "Spine_02": (0.0, 17.0, 0.0),
            "Spine_03": (0.0, 18.0, 0.0),
        },
        active_bones=(
            "Spine_01", "Spine_02", "Spine_03", "Neck_01", "Head", "Helper_Helmet",
            "Clavicle_L", "Helper_Pauldron_L", "UpperArm_L", "UpperArmTwist_L",
            "LowerArm_L", "ForeArmTwist_L", "Hand_L",
            "Clavicle_R", "Helper_Pauldron_R", "UpperArm_R", "UpperArmTwist_R",
            "LowerArm_R", "ForeArmTwist_R", "Hand_R",
        ),
        static_bleed_check_bones=("Thigh_L", "Calf_L", "Foot_L", "Thigh_R", "Calf_R", "Foot_R"),
        focus_joint_bands=(),
        focus_bone="Spine_02",
        focus_radius_scale=0.32,
    ),
    ROMPoseSpec(
        pose_id="P09",
        name="Spine_Flex_Arch",
        frame=9,
        description="TPS forward torso hunch (+45 deg spine flexion) with -25 deg neck/head counter-arch; isolates spine from legs.",
        bone_rotations_deg={
            "Spine_01": (15.0, 0.0, 0.0),
            "Spine_02": (15.0, 0.0, 0.0),
            "Spine_03": (15.0, 0.0, 0.0),
            "Neck_01": (-10.0, 0.0, 0.0),
            "Head": (-15.0, 0.0, 0.0),
        },
        active_bones=(
            "Spine_01", "Spine_02", "Spine_03", "Neck_01", "Head", "Helper_Helmet",
            "Clavicle_L", "Helper_Pauldron_L", "UpperArm_L", "UpperArmTwist_L",
            "LowerArm_L", "ForeArmTwist_L", "Hand_L",
            "Clavicle_R", "Helper_Pauldron_R", "UpperArm_R", "UpperArmTwist_R",
            "LowerArm_R", "ForeArmTwist_R", "Hand_R",
        ),
        static_bleed_check_bones=("Thigh_L", "Calf_L", "Foot_L", "Thigh_R", "Calf_R", "Foot_R"),
        focus_joint_bands=(),
        focus_bone="Spine_02",
        focus_radius_scale=0.34,
    ),
    ROMPoseSpec(
        pose_id="P10",
        name="Deep_Squat_Cover",
        frame=10,
        description="TPS low-cover deep squat with 125 deg knee flexion and 100 deg hip flexion; checks knee collapse & torso stability.",
        bone_rotations_deg={
            "Spine_01": (8.0, 0.0, 0.0),
            "Spine_02": (7.0, 0.0, 0.0),
            "Thigh_L": (100.0, 0.0, 0.0),
            "Calf_L": (-125.0, 0.0, 0.0),
            "Foot_L": (25.0, 0.0, 0.0),
            "Thigh_R": (100.0, 0.0, 0.0),
            "Calf_R": (-125.0, 0.0, 0.0),
            "Foot_R": (25.0, 0.0, 0.0),
        },
        pelvis_offset_norm=(0.0, 0.0, -0.22),
        active_bones=(
            "Pelvis", "Spine_01", "Spine_02",
            "Thigh_L", "ThighTwist_L", "Calf_L", "Foot_L", "Toe_L",
            "Thigh_R", "ThighTwist_R", "Calf_R", "Foot_R", "Toe_R",
        ),
        static_bleed_check_bones=("Head", "UpperArm_L", "UpperArm_R"),
        focus_joint_bands=("Knee_L", "Knee_R", "Hip_L", "Hip_R"),
        focus_bone="Calf_L",
        focus_radius_scale=0.28,
    ),
    ROMPoseSpec(
        pose_id="P11",
        name="Sprint_HighLunge",
        frame=11,
        description="Isolated leg high-lunge (+85 deg left hip / -30 deg right hip) with completely static torso/back-gear to catch leg-to-back weight bleed.",
        bone_rotations_deg={
            "Thigh_L": (85.0, 0.0, 0.0),
            "Calf_L": (-70.0, 0.0, 0.0),
            "Foot_L": (-15.0, 0.0, 0.0),
            "Thigh_R": (-30.0, 0.0, 0.0),
            "Calf_R": (-45.0, 0.0, 0.0),
            "Foot_R": (15.0, 0.0, 0.0),
        },
        active_bones=(
            "Thigh_L", "ThighTwist_L", "Calf_L", "Foot_L", "Toe_L",
            "Thigh_R", "ThighTwist_R", "Calf_R", "Foot_R", "Toe_R",
        ),
        static_bleed_check_bones=(
            "Spine_02", "Spine_03", "Neck_01", "Head", "Helper_Helmet",
            "Clavicle_L", "Helper_Pauldron_L", "UpperArm_L", "LowerArm_L", "Hand_L",
            "Clavicle_R", "Helper_Pauldron_R", "UpperArm_R", "LowerArm_R", "Hand_R",
        ),
        focus_joint_bands=("Hip_L", "Hip_R", "Knee_L", "Knee_R"),
        focus_bone="Pelvis",
        focus_radius_scale=0.35,
    ),
    ROMPoseSpec(
        pose_id="P12",
        name="Head_Look_Extreme",
        frame=12,
        description="Isolated extreme head look (Yaw 55 deg / Pitch -30 deg); tests Helper_Helmet 40% tracking and catches head-to-shoulder bleed.",
        bone_rotations_deg={
            "Neck_01": (-10.0, 20.0, 0.0),
            "Head": (-20.0, 35.0, 0.0),
        },
        active_bones=("Neck_01", "Head", "Helper_Helmet"),
        static_bleed_check_bones=(
            "Clavicle_L", "Helper_Pauldron_L", "UpperArm_L", "LowerArm_L",
            "Clavicle_R", "Helper_Pauldron_R", "UpperArm_R", "LowerArm_R",
            "Spine_02", "Spine_01", "Pelvis", "Thigh_L", "Thigh_R",
        ),
        focus_joint_bands=(),
        focus_bone="Head",
        focus_radius_scale=0.22,
    ),
)


# ---------------------------------------------------------------------------
# Quantitative Gate Threshold Profiles (Spec §4.5)
# ---------------------------------------------------------------------------


@dataclass(frozen=True)
class ROMThresholds:
    """Hard PASS/FAIL thresholds for all 5 quantitative gates (Spec §4.5)."""

    # Gate 1: Joint Volume Collapse / Candy-Wrapper Pinch
    min_radial_ratio: float = 0.62
    min_area_ratio: float = 0.55
    max_area_ratio: float = 1.65

    # Gate 2: Non-Adjacent Region Weight Bleed
    max_bleed_p99_m: float = 0.005
    max_bleed_max_m: float = 0.015
    max_hop_distance_allowed: int = 2
    max_non_adjacent_weight: float = 0.01

    # Gate 3: Edge Stretch / Compression / Rigid Armor / Normal Inversion
    cloth_stretch_p99_9: float = 2.2
    cloth_stretch_max: float = 3.0
    cloth_stretch_delta_ref_m: float = 0.04
    cloth_reference_height_m: float = 1.75
    cloth_compress_min: float = 0.25
    rigid_stretch_p99: float = 1.08
    rigid_compress_p01: float = 0.92
    normal_flip_dot_threshold: float = -0.2
    normal_flip_max_fraction: float = 0.005

    # Gate 4: Static Weight & Rig Hygiene
    max_bone_influences: int = 4
    max_weight_sum_error: float = 1e-3
    min_nonzero_weight: float = 1e-6
    max_loc_error_m: float = 1e-4
    max_rot_error_rad: float = 1e-3
    max_scale_error: float = 1e-3

    # Gate 5: Heatmap visualization thresholds
    heatmap_stretch_threshold: float = 1.8
    heatmap_bleed_threshold_m: float = 0.005


@dataclass(frozen=True)
class DriverConfig:
    """Swing-Twist & Semi-Rigid Helper parameters (1:1 with PostAnimatorRigDriver.cs)."""

    forearm_twist_weight: float = 0.60
    upper_arm_counter_twist_weight: float = -0.55
    pauldron_swing_weight: float = 0.45
    pauldron_max_angle_deg: float = 35.0
    helmet_track_weight: float = 0.40
    helmet_max_angle_deg: float = 30.0
    twist_axis: Tuple[float, float, float] = (0.0, 1.0, 0.0)


@dataclass(frozen=True)
class ROMProfile:
    """Named ROM profile preset pairing poses, thresholds, and driver config."""

    name: str
    description: str
    poses: Tuple[ROMPoseSpec, ...] = ROM_12_POSES
    joint_bands: Tuple[JointBandDefinition, ...] = CANONICAL_JOINT_BANDS
    thresholds: ROMThresholds = field(default_factory=ROMThresholds)
    drivers: DriverConfig = field(default_factory=DriverConfig)
    require_rigid_armor_check: bool = False


ROM_PROFILES: Dict[str, ROMProfile] = {
    "tps_heavy_armored": ROMProfile(
        name="tps_heavy_armored",
        description="Third-person over-the-shoulder heavy armored unit (Gears-style cover/aim/lunge + strict rigid plate check).",
        poses=ROM_12_POSES,
        joint_bands=CANONICAL_JOINT_BANDS,
        thresholds=ROMThresholds(),
        drivers=DriverConfig(),
        require_rigid_armor_check=True,
    ),
    "fps_standard": ROMProfile(
        name="fps_standard",
        description="First-person / standard humanoid character (full 12-pose ROM matrix, cloth + optional armor check).",
        poses=ROM_12_POSES,
        joint_bands=CANONICAL_JOINT_BANDS,
        thresholds=ROMThresholds(),
        drivers=DriverConfig(),
        require_rigid_armor_check=False,
    ),
}


def get_rom_profile(profile_name: str = "tps_heavy_armored") -> ROMProfile:
    """Look up a ROM profile preset by name."""
    if profile_name not in ROM_PROFILES:
        raise KeyError(
            f"Unknown ROM profile '{profile_name}'. Available: {sorted(ROM_PROFILES.keys())}"
        )
    return ROM_PROFILES[profile_name]


def resolve_bone_map(
    available_bones: Sequence[str],
    custom_aliases: Optional[Mapping[str, str]] = None,
) -> Dict[str, str]:
    """Map Canonical Humanoid v1 bone names to actual bone names present on a rig.

    ``custom_aliases`` maps ``canonical_name -> actual_rig_bone_name``.
    """
    avail_set = set(available_bones)
    resolved: Dict[str, str] = {}

    if custom_aliases:
        for canon, actual in custom_aliases.items():
            if actual in avail_set:
                resolved[canon] = actual

    for canon, candidates in DEFAULT_BONE_ALIASES.items():
        if canon in resolved:
            continue
        for cand in candidates:
            if cand in avail_set:
                resolved[canon] = cand
                break

    # Direct passthrough for any extra canonical bones present verbatim
    for canon in CANONICAL_BONE_PARENTS:
        if canon not in resolved and canon in avail_set:
            resolved[canon] = canon

    return resolved
