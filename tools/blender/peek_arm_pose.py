# The peek pose (the user's pick A of the drafts, 2026-11-07): the left hand flat on a door leaf, fingers and thumb on its face.
# Run: blender -b FP_Body_climb.blend --python tools/blender/peek_arm_pose.py -- <out dir>
import bpy,sys
sp=sys.argv[sys.argv.index('--')+1]
ns=globals()
exec(bpy.data.texts['sv_pose_lib'].as_string(),ns)
exec(bpy.data.texts['sv_pose_lib2'].as_string().replace('import json',''),ns)
import json
ns['json']=json
FLAT={'Index':(2,4,3),'Middle':(2,4,3),'Ring':(2,4,3),'Pinky':(2,4,3)}
scene=bpy.context.scene
scene.render.resolution_x=960; scene.render.resolution_y=540
scene.render.image_settings.file_format='PNG'
skin=bpy.data.materials.new('draftskin'); skin.use_nodes=True
next(n for n in skin.node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs[0].default_value=(0.62,0.5,0.42,1)
steel=bpy.data.materials.new('draftsteel'); steel.use_nodes=True
next(n for n in steel.node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs[0].default_value=(0.3,0.33,0.36,1)
for o in bpy.data.objects:
    if o.name.startswith('SV_') and o.type=='MESH': o.hide_render=True
    if o.type=='MESH' and o.name.startswith('Body'):
        o.data.materials.clear(); o.data.materials.append(skin)

import math
side='Left'
W=(0.17,-0.42,1.52); E=(0.40,-0.22,1.22)
reset_all()
# the shoulder comes forward with the reach: the leaf is about 0.5 m from the body's axis once it has swung away
protract(18)
pb['mixamorig:RightForeArm'].constraints[0].mute=True
arm(side,W,E)
bake_visual()
orient(side,(-0.10,0.0,1),(0,-1,0))
FINGERS=['Index','Middle','Ring','Pinky']
def joints(f): return [mw@pb[f'mixamorig:{side}Hand{f}{i}'].head for i in (1,2,3)]+[mw@pb[f'mixamorig:{side}Hand{f}3'].tail]
palm=mw@pb[f'mixamorig:{side}HandMiddle1'].head
wrist=bone(side+'Hand')
# the face: the palm's pad, a palm's half thickness in front of the knuckle line
PAD=0.022
face=min(palm.y,wrist.y)-PAD
for f in FINGERS:
    best=None
    for a in range(-20,41,1):
        curl(side,{f:(a,a*0.6,a*0.5)})
        tip=joints(f)[-1]
        pad=0.008
        gap=(tip.y-pad)-face
        if best is None or abs(gap)<abs(best[0]): best=(gap,a)
    a=best[1]
    curl(side,{f:(a,a*0.6,a*0.5)})
    print('FINGER',f,'curl',a,'tip gap mm',round(best[0]*1000,1),'joints y',[round(j.y,3) for j in joints(f)])
tgt=(wrist.x-0.105,face+0.010,wrist.z+0.085)
print('THUMB off target',thumb_to(side,tgt),'tip',mw@pb[f'mixamorig:{side}HandThumb3'].tail)
print('FACE',face,'knuckle',palm.y,'wrist',wrist.y,'thumb',(mw@pb[f'mixamorig:{side}HandThumb3'].tail).y)
for nm,x in (('SV_LeafL',0.47),('SV_LeafR',-0.47)):
    o=prop(nm,'cube',(0.9,0.1,2.2),(x,face-0.05,1.1),(0,0,0)); o.hide_render=False
    o.data.materials.clear(); o.data.materials.append(steel)
save('peek')
make_action('peek')
cam=bpy.data.objects.new('SV_Close',bpy.data.cameras.new('SV_Close')); bpy.context.collection.objects.link(cam)
cam.location=(wrist.x+0.75,face+0.42,1.50)
d=Vector((wrist.x,face,1.50))-Vector(cam.location)
cam.rotation_mode='QUATERNION'; cam.rotation_quaternion=d.to_track_quat('-Z','Y')
for c,tag in (('FP_ViewCam','own'),('SV_SideCam','side'),('SV_Close','close')):
    scene.camera=bpy.data.objects[c]
    scene.render.filepath=f'{sp}/P_{tag}.png'
    bpy.ops.render.render(write_still=True)

for o in bpy.data.objects:
    if o.name.startswith('SV_Leaf') or o.name=='SV_Close': bpy.data.objects.remove(o)
ad=rig.animation_data
ad.action=None
names=sorted(a.name for a in bpy.data.actions if a.name.startswith('ArmPose_'))
for n in names:
    t=ad.nla_tracks.new(); t.name=n
    act=bpy.data.actions[n]
    st=t.strips.new(n,1,act); st.action_frame_start,st.action_frame_end=1,2; st.frame_end=2
print('TAKES',len(names))
bpy.ops.object.select_all(action='DESELECT')
for b in pb:
    for c in b.constraints: c.mute=True
rig.select_set(True); bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.fbx(filepath=sp+'/ArmPoses.fbx',use_selection=True,object_types={'ARMATURE'},add_leaf_bones=False,bake_anim=True,bake_anim_use_all_bones=True,bake_anim_use_nla_strips=True,bake_anim_use_all_actions=False,bake_anim_force_startend_keying=True,apply_scale_options='FBX_SCALE_ALL',bake_anim_simplify_factor=0.0)
for t in list(ad.nla_tracks): ad.nla_tracks.remove(t)
bpy.ops.wm.save_as_mainfile(filepath=sp+'/FP_Body_peek_saved.blend')
