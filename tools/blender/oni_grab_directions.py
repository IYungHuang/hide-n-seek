import bpy,sys,json
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:]; kind,out=a[0],a[1]
L,R=bpy.data.objects['IK_Left'],bpy.data.objects['IK_Right']
if kind=='Breaker':
    arm=bpy.data.objects['HeavyOni_Armature']; arm.scale=(1.18,1.18,1.18)
    names={'Left':('LeftUpperArm','LeftLowerArm','LeftHand'),'Right':('RightUpperArm','RightLowerArm','RightHand')}
    hold,z=1.14,1.43; legsZ=1.60
else:
    arm=bpy.data.objects['Armature']
    names={'Left':('mixamorig:LeftArm','mixamorig:LeftForeArm','mixamorig:LeftHand'),'Right':('mixamorig:RightArm','mixamorig:RightForeArm','mixamorig:RightHand')}
    hold,z=0.67,1.40; legsZ=1.52
res={}
def grab(tag):
    bpy.context.view_layer.update()
    d={}
    for s,(u,f,h) in names.items():
        pu,pf,ph=[arm.matrix_world@arm.pose.bones[n].head for n in (u,f,h)]
        d[s]=dict(upper=list((pf-pu).normalized()),fore=list((ph-pf).normalized()),hand=[round(x,3) for x in ph])
    res[tag]=d
L.location=(0.17,-hold+0.04,z); R.location=(-0.17,-hold+0.04,z)
grab('hold')
L.location=(0.12,-hold+0.10,legsZ); R.location=(-0.12,-hold+0.10,legsZ+0.22)
grab('legs')
json.dump(res,open(f'{out}/{kind}.json','w')); print('SRC',kind,res['hold']['Right']['hand'],res['legs']['Right']['hand'])
