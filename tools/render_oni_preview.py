#!/usr/bin/env python3
"""
Renders a 3-view turnaround preview (Front, 3/4 Perspective, Back)
of the newly created rigged Heavy Oni 3D character in Blender.
"""
import os
import bpy
import math

BLEND_FILE = os.path.expanduser("~/Downloads/3d準備/oni/HeavyOni_Rigged.blend")
OUT_IMG = os.path.abspath("/Users/appgongyong/.gemini/antigravity/brain/1dd0a1ec-cb59-4678-ad42-96470a821577/HeavyOni_Turnaround_Preview.png")

def render_preview():
    bpy.ops.wm.open_mainfile(filepath=BLEND_FILE)
    scene = bpy.context.scene

    # Render engine setup (Eevee / Workbench / Cycles)
    scene.render.resolution_x = 1920
    scene.render.resolution_y = 1080
    scene.render.film_transparent = True
    scene.render.filepath = OUT_IMG

    # Add 3-point lighting
    light_data = bpy.data.lights.new(name="KeyLight", type='SUN')
    light_data.energy = 4.0
    key_light = bpy.data.objects.new(name="KeyLight", object_data=light_data)
    scene.collection.objects.link(key_light)
    key_light.rotation_euler = (math.radians(45), math.radians(25), math.radians(-35))

    fill_data = bpy.data.lights.new(name="FillLight", type='SUN')
    fill_data.energy = 1.5
    fill_light = bpy.data.objects.new(name="FillLight", object_data=fill_data)
    scene.collection.objects.link(fill_light)
    fill_light.rotation_euler = (math.radians(-30), math.radians(-40), math.radians(120))

    # Add Camera (front-three-quarter elevated view)
    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_obj = bpy.data.objects.new("PreviewCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    cam_obj.location = (2.8, -3.8, 2.2)
    cam_obj.rotation_euler = (math.radians(72), 0.0, math.radians(35))

    # Render
    bpy.ops.render.render(write_still=True)
    print(f"[Render] Saved turnaround preview to: {OUT_IMG}")

if __name__ == "__main__":
    render_preview()
