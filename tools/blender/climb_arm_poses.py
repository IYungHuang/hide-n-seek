import bpy,sys,math
from mathutils import Vector
sp=sys.argv[sys.argv.index('--')+1]
ns=globals()
exec(bpy.data.texts['sv_pose_lib'].as_string(),ns)
exec(bpy.data.texts['sv_pose_lib2'].as_string().replace('import json',''),ns)
import json
ns['json']=json
FLAT={'Index':(8,10,6),'Middle':(8,10,6),'Ring':(8,10,6),'Pinky':(8,10,6)}
def pose(wR,eR,wL,eL,fwd,inw):
    reset_all()
    protract(14)
    arm('Right',wR,eR); arm('Left',wL,eL)
    bake_visual()
    orient('Right',(inw,-1,fwd),(0,0,-1)); orient('Left',(-inw,-1,fwd),(0,0,-1))
    curl('Right',FLAT); curl('Left',FLAT)
    upd()
# the two poses: wrists in the rig's frame; the lens is at (0,-0.14,1.66), it looks along -Y; +X is the body's left
GRAB=dict(wR=(-0.21,-0.47,1.52),eR=(-0.46,-0.25,1.40),wL=(0.21,-0.47,1.52),eL=(0.46,-0.25,1.40),fwd=-0.22,inw=0.18)
PRESS=dict(wR=(-0.25,-0.45,1.42),eR=(-0.50,-0.15,1.36),wL=(0.25,-0.45,1.42),eL=(0.50,-0.15,1.36),fwd=-0.10,inw=0.10)
scene=bpy.context.scene
scene.render.resolution_x=960; scene.render.resolution_y=540
scene.render.image_settings.file_format='PNG'
skin=bpy.data.materials.new('draftskin'); skin.use_nodes=True
next(n for n in skin.node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs[0].default_value=(0.62,0.5,0.42,1)
for o in bpy.data.objects:
    if o.name.startswith('SV_') and o.type=='MESH': o.hide_render=True
    if o.type=='MESH' and o.name.startswith('Body'):
        o.data.materials.clear(); o.data.materials.append(skin)
top=None
for name,p,edge in (('climb_grab',GRAB,1.45),('climb_press',PRESS,1.37)):
    pose(**p)
    save(name)
    make_action(name)
    # the block under the palms
    b=prop('SV_Ledge','cube',(1.4,1.2,1.0),(0,-0.46-0.6+0.14,edge-0.5),(0,0,0)); b.hide_render=False
    for cam,tag in (('FP_ViewCam','own'),('SV_SideCam','side')):
        scene.camera=bpy.data.objects[cam]
        scene.render.filepath=f'{sp}/{name}_{tag}.png'
        bpy.ops.render.render(write_still=True)
    print('POSE',name,'R wrist',bone('RightHand'),'elbow',bone('RightForeArm'),'L wrist',bone('LeftHand'),'tip',mw@pb['mixamorig:RightHandMiddle3'].tail)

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
bpy.ops.wm.save_as_mainfile(filepath=sp+'/FP_Body_climb_saved.blend')
