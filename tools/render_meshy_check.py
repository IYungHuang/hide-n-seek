#!/usr/bin/env python3
import os
import bpy
import math

FBX_PATH = "/Users/appgongyong/Downloads/Meshy_AI_Rustbound_Juggernaut_20261027_generate.fbx"
OUT_IMG = "/Users/appgongyong/.gemini/antigravity/brain/1dd0a1ec-cb59-4678-ad42-96470a821577/Meshy_Generated_Check.png"

def render_check():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene

    # Import FBX
    bpy.ops.import_scene.fbx(filepath=FBX_PATH)

    mesh_objs = [o for o in scene.objects if o.type == 'MESH']
    if not mesh_objs:
        print("No mesh found!")
        return

    obj = mesh_objs[0]
    print(f"Mesh: {obj.name}, Dim: {obj.dimensions}, Loc: {obj.location}")

    # Set up render
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 960
    scene.render.film_transparent = True
    scene.render.filepath = OUT_IMG

    # Light
    light_data = bpy.data.lights.new(name="Sun", type='SUN')
    light_data.energy = 3.5
    light_obj = bpy.data.objects.new(name="Sun", object_data=light_data)
    scene.collection.objects.link(light_obj)
    light_obj.rotation_euler = (math.radians(50), math.radians(20), math.radians(-30))

    # Camera
    cam_data = bpy.data.cameras.new("Cam")
    cam_obj = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    # Center camera on mesh
    center_z = obj.dimensions.z * 0.5
    cam_obj.location = (obj.dimensions.x * 0.8, -obj.dimensions.y * 3.2, center_z * 1.2)
    cam_obj.rotation_euler = (math.radians(75), 0, math.radians(25))

    bpy.ops.render.render(write_still=True)
    print(f"Rendered to: {OUT_IMG}")

if __name__ == "__main__":
    render_check()
