#!/usr/bin/env python3
import os
import bpy
import math

BLEND_FILE = os.path.expanduser("~/Downloads/3d準備/oni/HeavyOni_Meshy_Rigged.blend")
OUT_IMG = "/Users/appgongyong/.gemini/antigravity/brain/1dd0a1ec-cb59-4678-ad42-96470a821577/HeavyOni_Meshy_Rigged_Preview.png"

def render_preview():
    bpy.ops.wm.open_mainfile(filepath=BLEND_FILE)
    scene = bpy.context.scene

    scene.render.resolution_x = 1600
    scene.render.resolution_y = 1200
    scene.render.film_transparent = True
    scene.render.filepath = OUT_IMG

    # Lighting
    light_data = bpy.data.lights.new(name="Sun1", type='SUN')
    light_data.energy = 4.0
    l1 = bpy.data.objects.new(name="Sun1", object_data=light_data)
    scene.collection.objects.link(l1)
    l1.rotation_euler = (math.radians(48), math.radians(20), math.radians(-30))

    fill_data = bpy.data.lights.new(name="Sun2", type='SUN')
    fill_data.energy = 2.0
    l2 = bpy.data.objects.new(name="Sun2", object_data=fill_data)
    scene.collection.objects.link(l2)
    l2.rotation_euler = (math.radians(-30), math.radians(-35), math.radians(140))

    # Camera
    cam_data = bpy.data.cameras.new("Cam")
    cam_obj = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    cam_obj.location = (3.2, -4.8, 1.2)
    cam_obj.rotation_euler = (math.radians(90), 0.0, math.radians(33))

    bpy.ops.render.render(write_still=True)
    print(f"Rendered: {OUT_IMG}")

if __name__ == "__main__":
    render_preview()
