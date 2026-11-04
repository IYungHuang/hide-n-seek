import bpy,sys,json,math
from mathutils import Vector,Quaternion
out=sys.argv[sys.argv.index('--')+1]
bpy.ops.wm.read_factory_settings(use_empty=True)
with bpy.data.libraries.load(out+'/t.blend') as (src,dst):
    dst.objects=['OneHandRig']
r=dst.objects[0]; bpy.context.scene.collection.objects.link(r); bpy.context.view_layer.update()
pb=r.pose.bones
def upd(): bpy.context.view_layer.update()
for k,fingers in (('Breaker',0),('Stalker',38)):
    src=json.load(open(f'{out}/{k}.json'))
    prefix='HeavyOni' if k=='Breaker' else 'Stalker'
    for tag,clip in (('hold','GrabHold'),('legs','GrabLegs')):
        r.animation_data_create(); r.animation_data.action=None
        for b in pb:
            b.rotation_mode='QUATERNION'; b.rotation_quaternion=(1,0,0,0); b.location=(0,0,0); b.scale=(1,1,1)
        upd()
        for s in ('Left','Right'):
            for bn,key in ((f'mixamorig:{s}Arm','upper'),(f'mixamorig:{s}ForeArm','fore'),(f'mixamorig:{s}Hand','fore')):
                b=pb[bn]; upd()
                now=(b.tail-b.head).normalized()
                want=Vector(src[tag][s][key])
                rot=now.rotation_difference(want)
                m=b.matrix.copy(); p=m.translation.copy()
                b.matrix=__import__('mathutils').Matrix.Translation(p)@rot.to_matrix().to_4x4()@__import__('mathutils').Matrix.Translation(-p)@m
                upd()
            for f in ('Index','Middle','Ring','Pinky'):
                for i in (1,2,3):
                    b=pb[f'mixamorig:{s}Hand{f}{i}']; b.rotation_quaternion=Quaternion((1,0,0),math.radians(fingers if fingers else 35))
            upd()
        act=bpy.data.actions.new(f'{prefix}_{clip}'); r.animation_data.action=act
        for f in (1,2):
            for b in pb:
                b.keyframe_insert('location',frame=f); b.keyframe_insert('rotation_quaternion',frame=f)
        bpy.context.scene.frame_start=1; bpy.context.scene.frame_end=2
        bpy.ops.object.select_all(action='DESELECT'); r.select_set(True); bpy.context.view_layer.objects.active=r
        bpy.ops.export_scene.fbx(filepath=f'{out}/{prefix}_{clip}.fbx',use_selection=True,object_types={'ARMATURE'},add_leaf_bones=False,bake_anim=True,bake_anim_use_all_bones=True,bake_anim_use_nla_strips=False,bake_anim_use_all_actions=False,bake_anim_force_startend_keying=True,apply_scale_options='FBX_SCALE_ALL',bake_anim_simplify_factor=0.0)
        print('OUT',prefix,clip,'Rhand',[round(x,2) for x in r.matrix_world@pb['mixamorig:RightHand'].head],'Lhand',[round(x,2) for x in r.matrix_world@pb['mixamorig:LeftHand'].head])
