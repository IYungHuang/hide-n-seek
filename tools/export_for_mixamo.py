#!/usr/bin/env python3
"""
Exports a 100% clean, unrigged mesh FBX and OBJ specifically for Mixamo Auto-Rigger:
- NO armature, NO bones, NO cameras, NO lights
- Applied transforms, centered, feet on ground
"""
import os
import bpy
from mathutils import Vector

SRC_FBX = "/Users/appgongyong/Downloads/Meshy_AI_Rustbound_Juggernaut_20261027_texture_fbx/Meshy_AI_Rustbound_Juggernaut_20261027_texture.fbx"
OUT_FBX = os.path.expanduser("~/Downloads/HeavyOni_For_Mixamo.fbx")
OUT_OBJ = os.path.expanduser("~/Downloads/HeavyOni_For_Mixamo.obj")

def export_for_mixamo():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene

    # Import Meshy FBX
    bpy.ops.import_scene.fbx(filepath=SRC_FBX)

    # Delete everything except MESH
    for obj in list(scene.objects):
        if obj.type != 'MESH':
            bpy.data.objects.remove(obj, do_unlink=True)

    mesh_objs = [o for o in scene.objects if o.type == 'MESH']
    if not mesh_objs:
        raise RuntimeError("No mesh found!")

    mesh = mesh_objs[0]
    mesh.name = "HeavyOni"

    # Remove any existing vertex groups or armature modifiers
    mesh.vertex_groups.clear()
    for mod in list(mesh.modifiers):
        mesh.modifiers.remove(mod)

    # Scale to ~2.0m height
    target_h = 2.0
    scale = target_h / mesh.dimensions.z
    mesh.scale = (scale, scale, scale)
    bpy.context.view_layer.objects.active = mesh
    mesh.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Move feet to Z=0 and center XY
    bbox = [mesh.matrix_world @ Vector(c) for c in mesh.bound_box]
    min_z = min(c.z for c in bbox)
    mid_x = (max(c.x for c in bbox) + min(c.x for c in bbox)) * 0.5
    mid_y = (max(c.y for c in bbox) + min(c.y for c in bbox)) * 0.5

    mesh.location.x -= mid_x
    mesh.location.y -= mid_y
    mesh.location.z -= min_z
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)

    print(f"Prepared clean unrigged mesh: {mesh.name}, dimensions: {mesh.dimensions}")

    # Export clean FBX (NO skeleton)
    bpy.ops.export_scene.fbx(
        filepath=OUT_FBX,
        use_selection=True,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z',
        axis_up='Y',
        bake_space_transform=True,
        object_types={'MESH'},
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        add_leaf_bones=False
    )
    print(f"Exported clean FBX for Mixamo: {OUT_FBX}")

    # Also export clean OBJ (Mixamo's most foolproof format)
    bpy.ops.wm.obj_export(
        filepath=OUT_OBJ,
        export_selected_objects=True,
        forward_axis='NEGATIVE_Z',
        up_axis='Y'
    )
    print(f"Exported clean OBJ for Mixamo: {OUT_OBJ}")

if __name__ == "__main__":
    export_for_mixamo()
