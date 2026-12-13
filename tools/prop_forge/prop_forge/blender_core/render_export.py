"""Studio Cycles preview rendering and Unity-oriented FBX export."""

import os
import bpy
from mathutils import Vector


def setup_render(cam_loc, target_loc, out_path, res=768, samples=64):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.render.resolution_x = res
    scene.render.resolution_y = res
    scene.render.filepath = out_path

    world = bpy.data.worlds.new("PreviewWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.16, 0.17, 0.19, 1.0)
        bg.inputs["Strength"].default_value = 1.4

    bpy.ops.object.light_add(type="AREA", location=(cam_loc[0] + 0.65, cam_loc[1] + 0.45, cam_loc[2] + 0.75))
    key = bpy.context.active_object
    key.data.energy = 36.0
    key.data.size = 1.2

    bpy.ops.object.light_add(type="POINT", location=(-cam_loc[0] - 0.3, cam_loc[1] + 0.3, cam_loc[2] + 0.4))
    rim = bpy.context.active_object
    rim.data.energy = 18.0

    bpy.ops.object.camera_add(location=cam_loc)
    cam = bpy.context.active_object
    direction = Vector(target_loc) - Vector(cam_loc)
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam
    bpy.ops.render.render(write_still=True)

    for o in list(bpy.data.objects):
        if o.type in ("CAMERA", "LIGHT"):
            bpy.data.objects.remove(o, do_unlink=True)


def export_fbx(out_dir, filename):
    os.makedirs(out_dir, exist_ok=True)
    path = os.path.join(out_dir, filename)
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=False,
        apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=False,
    )
    print("Exported:", path)
