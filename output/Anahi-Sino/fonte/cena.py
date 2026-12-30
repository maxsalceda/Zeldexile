"""O sino | Anahí. Blender 3.6, 24 fps. Cenário e animação independentes do Unity."""
import bpy, os, sys, json, math, random
from mathutils import Vector as V, Quaternion as Q, Euler
from pathlib import Path
from math import sin,cos,pi,radians as rad,exp
import numpy as np
D=Path(__file__).resolve().parent
R=D.parents[2]
M=R/'Zeldexile/Assets/Zeldexile/Resources/Models/Skinned'
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
rig=json.loads((M/'anahi_rig.json').read_text(encoding='utf8'))
if (D/'base.blend').exists():
    bpy.ops.wm.open_mainfile(filepath=str(D/'base.blend'))
else:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(M/'anahi.fbx'),use_anim=False)
sc=bpy.context.scene
r=sc.render
r.engine='CYCLES'
sc.cycles.max_bounces=0
sc.cycles.transparent_max_bounces=8
sc.cycles.samples=18
sc.cycles.use_adaptive_sampling=False
sc.cycles.use_denoising=False
sc.cycles.device='GPU'
prefs=bpy.context.preferences.addons['cycles'].preferences
prefs.compute_device_type='OPTIX'
prefs.get_devices()
for d in prefs.devices:d.use=d.type=='OPTIX'
sc.cycles.filter_width=1.38
sc.cycles.use_animated_seed=False
sc.view_settings.view_transform='Standard'
r.fps=24
r.resolution_x,r.resolution_y=1920,960
r.resolution_percentage=100
r.image_settings.file_format='PNG'
r.image_settings.color_mode='RGB'
r.image_settings.compression=12
r.image_settings.color_depth='8'
r.use_persistent_data=True
sc.frame_start,sc.frame_end=1,240
O=bpy.data.objects
A=O['Anahi']
A.name='Anahí | corpo e movimento'
bones=A.pose.bones
keys=O['Anahi_Rosto'].data.shape_keys.key_blocks
O['Anahi_Correia'].hide_render=True
O['Anahi_Correia'].hide_set(True)
# A superfície que a roupa cobre se recolhe conforme o mapa de recuo da própria personagem.
skin=O['Anahi_Corpo'].data
idx=np.empty(len(skin.loops),np.int32)
skin.loops.foreach_get('vertex_index',idx)
uv=np.empty(len(idx)*2,np.float32)
skin.uv_layers['UV3'].data.foreach_get('uv',uv)
recuo=np.zeros(len(skin.vertices))
np.maximum.at(recuo,idx,uv.reshape(-1,2).max(axis=1))
print('recuo',recuo.min(),recuo.max())
recuo*=rig['recuo_max']
if recuo.max()<.1:
    xyz=np.empty(len(recuo)*3,np.float32)
    norm=np.empty_like(xyz)
    skin.vertices.foreach_get('co',xyz)
    skin.vertices.foreach_get('normal',norm)
    xyz-=norm*recuo.repeat(3)
    skin.vertices.foreach_set('co',xyz)
skin.update()
# Ocultação das regiões sob o linho e a calça usada na roupa original.
import bmesh
hide={rig['zonas'].index(z) for p in rig['pecas'] for z in p.get('cobre',[])}
b=bmesh.new()
b.from_mesh(skin)
layer=b.loops.layers.uv.get('UV2')
remove=[poly for poly in b.faces if all(int(l[layer].uv[0]*256) in hide for l in poly.loops)]
bmesh.ops.delete(b,geom=remove,context='FACES')
b.to_mesh(skin)
b.free()
print('pele',len(remove),flush=True)
def obj(name,data):
    o=bpy.data.objects.new(name,data)
    sc.collection.objects.link(o)
    return o
def setv(v,to):
    if isinstance(v,bpy.types.NodeSocket):L(v,to)
    else:to.default_value=v
def node(kind,*v):
    n=N('ShaderNode'+kind)
    for i,q in enumerate(v):setv(q,n.inputs[i])
    return n
def mat(name):
    global N,L,nt,output
    m=bpy.data.materials.new(name)
    m.use_nodes=True
    if hasattr(m.cycles,'emission_sampling'):m.cycles.emission_sampling='NONE'
    nt=m.node_tree
    nt.nodes.clear()
    N=nt.nodes.new
    L=nt.links.new
    output=node('OutputMaterial')
    return m
def emit(color,strength=1):
    e=node('Emission',color,strength)
    L(e.outputs[0],output.inputs[0])
    # Lay out expressions from the output back to the painted texture.
    steps={}
    def step(n,i):
        if steps.get(n,-1)>=i:return
        steps[n]=i
        for pin in n.inputs:
            for l in pin.links:step(l.from_node,i+1)
    step(output,0)
    rows={}
    for n,i in steps.items():
        n.location=(-i*260,-rows.get(i,0)*365)
        rows[i]=rows.get(i,0)+1
    return e
def vec(op,x,y):
    n=node('VectorMath')
    n.operation=op
    setv(x,n.inputs[0])
    setv(y,n.inputs[1])
    return n.outputs['Value' if op in ('DOT_PRODUCT','DISTANCE') else 'Vector']
def op(f,a,b):
    n=node('Math',a,b)
    n.operation=f
    return n.outputs[0]
def ramp(x,a,b):
    n=node('MapRange')
    n.clamp=True
    n.interpolation_type='SMOOTHSTEP'
    for i,v in enumerate((x,a,b,0.,1.)):setv(v,n.inputs[i])
    return n.outputs[0]
def mix(x,c,d,blend='MIX'):
    n=node('MixRGB',x,c,d)
    n.blend_type=blend
    return n.outputs[0]
def add(c,d,t=1):return mix(t,c,d,'ADD')
def mul(c,d):return mix(1,c,d,'MULTIPLY')
def rgb(a,b,c):return (a,b,c,1.)
def img(path):
    n=node('TexImage')
    n.image=bpy.data.images.load(str(path),check_existing=True)
    n.image.alpha_mode='NONE'
    uv=node('UVMap')
    uv.uv_map='UVMap'
    L(uv.outputs[0],n.inputs[0])
    return n.outputs[0],uv.outputs[0]
def anim(p,v,ks):
    for f,k in ks:
        setattr(p,v,k)
        p.keyframe_insert(data_path=v,frame=f)
def base(m):
    return m.removeprefix('anahi_').removesuffix('_cor')
cache={}
# Pálpebra e cílios em vista frontal. Manter o traço sobre a pele nos olhos fechados.
face_mesh=O['Anahi_Rosto'].data
lashes={v for poly in face_mesh.polygons if poly.material_index==2 for v in poly.vertices}
for side,sign in [('Left',1),('Right',-1)]:
    lid=keys['eyeBlink'+side]
    for i in lashes:
        v=lid.data[i]
        if v.co.x*sign>0 and 1.556<v.co.z<1.59:
            v.co.y-=.0015
            v.co.z+=.36*(keys['Basis'].data[i].co.z-1.594) if keys['Basis'].data[i].co.z>1.594 else 0
lights=[]
def paint(name):
    if name in cache:return cache[name]
    typ=base(name)
    m=cache[name]=mat('Pintura · '+typ)
    tex,uv=img(M/((name if typ!='corpo' else 'anahi_corpo_lisa_cor')+'.png'))
    G=node('NewGeometry').outputs
    n=G['Normal']
    view=G['Incoming']
    light=node('CombineXYZ',.86,.42,.26)
    for i,(a,b) in enumerate(zip((.86,.42,.26),(.42,-.85,.31))):
        anim(light.inputs[i],'default_value',[(1,a),(190,a),(191,b)])
    dot=vec('DOT_PRODUCT',n,light.outputs[0])
    front=vec('DOT_PRODUCT',n,view)
    silhouette=ramp(front,.11,.015)
    edge=op('MULTIPLY',ramp(dot,.15,.68),ramp(front,.48,.04))
    if typ=='olhos':
        col=mul(tex,rgb(1,.82,.89))
        for x,y,s,c in [(.416,.616,.047,rgb(1.5,1.22,1.10)),(.447,.649,.013,rgb(2,1.8,1.5)),(.599,.404,.024,rgb(1,.69,.59)),(.575,.381,.009,rgb(1.3,1.,.8))]:
            col=mix(ramp(vec('DISTANCE',uv,(x,y,0)),s+.006,s-.003),col,c)
    elif typ in ('tracos','boca'):
        col=mul(tex,rgb(.87,.69,.74))
    elif typ=='cabelo':
        band=op('POWER',ramp(node('RGBToBW',tex).outputs[0],.06,.55),1.15)
        col=mix(band,rgb(.009,.005,.016),rgb(.081,.031,.100))
        col=add(col,rgb(.021,.004,.010),ramp(dot,.04,.42))
        col=add(col,rgb(.146,.037,.011),op('MULTIPLY',ramp(dot,.46,.81),ramp(front,.64,.21)))
        col=mix(silhouette,col,rgb(.012,.004,.016))
        col=add(col,rgb(.89,.252,.053),op('MULTIPLY',op('POWER',edge,3.9),ramp(front,0,.115)))
    else:
        face=typ=='rosto'
        cloth=typ in ('traje','alpercatas')
        tint=mix(ramp(dot,-.58,-.34),rgb(.27,.218,.351) if cloth else rgb(.43,.232,.295),rgb(.69,.401,.378) if not cloth else rgb(.68,.452,.472))
        tint=mix(ramp(dot,.075,.19),tint,rgb(1.13,.72,.49))
        col=mul(tex,tint)
        if face:
            col=mix(.32,col,mul(tex,rgb(.92,.54,.5)))
        col=add(col,rgb(.65,.251,.04),edge)
        col=mix(op('MULTIPLY',silhouette,ramp(dot,.45,.10)),col,rgb(.067,.019,.04))
        if face or typ=='corpo':
            h=node('SeparateXYZ',G['Position']).outputs['Z']
            hshadow=ramp(h,1.463,1.39)
            col=mix(hshadow,col,mul(col,rgb(.61,.46,.57)))
            col=mix(ramp(front,.17,.025),col,rgb(.041,.008,.014))
    if typ in ('rosto','olhos','cabelo','traje','corpo'):
        hit=node('CombineXYZ')
        lights.append(hit)
        diff=vec('SUBTRACT',hit.outputs[0],G['Position'])
        incidence=ramp(vec('DOT_PRODUCT',n,vec('NORMALIZE',diff,(0,0,0))),-.23,.70)
        local=op('POWER',ramp(vec('DISTANCE',hit.outputs[0],G['Position']),.455,.01),2.75)
        col=add(col,rgb(.027,.011,.004) if typ=='olhos' else rgb(.38,.118,.015) if typ!='cabelo' else rgb(.059,.019,.006),op('MULTIPLY',local,incidence))
        pulse=node('Value').outputs[0]
        anim(pulse,'default_value',[(1,0),(38,0),(42,1),(47,.67),(61,.12),(73,0)])
        col=add(col,rgb(.57,.19,.015),op('MULTIPLY',pulse,op('POWER',ramp(dot,.035,.78),2.5)))
    emit(col)
    return m
for piece in rig['pecas']:
    o=O[piece['malha']]
    for i,name in enumerate(piece['materiais']):
        o.data.materials[i]=paint(name)
def smooth(t):
    t=min(max(t,0),1)
    return t*t*(3-2*t)
def window(x,a,b):return smooth((x-a)/(b-a))
# Curvas cúbicas de Hermite. Se anulam nos extremos locais para evitar ultrapassar os limites da atuação.
def curve(t,*points):
    if t<=points[0][0]:return points[0][1]
    if t>=points[-1][0]:return points[-1][1]
    def slope(i):
        if i==0 or i==len(points)-1:return 0
        x,y=points[i-1]
        a,b=points[i+1]
        z,w=points[i]
        if (w-y)*(b-w)<=0:return 0
        return 2/((z-x)/(w-y)+(a-z)/(b-w))
    for i,((x,y),(a,b)) in enumerate(zip(points,points[1:])):
        if x<=t<=a:
            h=(t-x)/(a-x)
            return y+(b-y)*smooth(h)+(a-x)*h*(1-h)*((1-h)*slope(i)-h*slope(i+1))
rot0={b.name:b.bone.matrix_local.to_quaternion() for b in bones}
def rot(f,name,pitch=0,roll=0,yaw=0):
    b=bones[name]
    q=rot0[name]
    b.rotation_mode='QUATERNION'
    b.rotation_quaternion=q.inverted() @ Euler(tuple(map(rad,(pitch,roll,yaw))),'XYZ').to_quaternion() @ q
    b.keyframe_insert('rotation_quaternion',frame=f,group=name)
def shape(f,name,k):
    for key in ([name] if name in keys else [name+'Left',name+'Right']):
        obj=keys[key]
        obj.value=min(1,max(k,0))
        obj.keyframe_insert('value',frame=f,group=name)
def act(f):
    def c(*ps):return curve(f,*ps)
    breath=sin((f-7)*.069)
    startle=exp(-((f-46)/5)**2)
    lift=c((1,0),(26,1),(39,0),(50,2.5),(72,0),(103,1),(136,3),(169,0),(200,2),(239,1))
    body=c((1,-7),(37,-8.5),(56,-7),(87,-3),(110,-1),(145,9),(159,8),(172,10),(195,37),(210,44),(239,42))
    turn=c((1,4),(32,6),(46,4),(61,12),(75,14),(95,12),(110,17),(143,34),(153,32),(170,37),(194,66),(208,65),(232,62))
    bend=c((1,11),(35,14),(44,15),(63,4),(72,5),(92,8),(109,4),(139,-6),(154,-4),(173,-5),(190,-11),(204,-8),(232,-3))
    lean=c((1,-4),(39,-3),(49,1),(69,3),(95,2),(133,-4),(163,-1),(180,-2),(202,2),(234,1))
    spine=2.8-.36*breath-.48*lift
    rot(f,'Hips',0,0,body*.35)
    rot(f,'Spine',spine*.30,.7*sin(f*.036),body*.19)
    rot(f,'Spine1',spine*.32,lean*.16,body*.25)
    rot(f,'Spine2',spine*.38,lean*.14,body*.21)
    rot(f,'Neck',(bend-spine)*.39,lean*.2,(turn-body)*.37)
    rot(f,'Head',(bend-spine)*.61+.32*breath,lean*.50,(turn-body)*.63)
    for side,s in [('Left',1),('Right',-1)]:
        rot(f,side+'Shoulder',0,-s*(lift+.6*breath+1.4*startle),s*(-4+2*breath)-2)
        rot(f,side+'Arm',-4-4*startle-2*s*breath,s*(16-2*startle-1.4*sin(f*.057)),0)
        rot(f,side+'ForeArm',-11-5*breath,0,0)
    # O olhar antecipa o movimento da cabeça.
    blink=c((1,1),(45,1),(48,.43),(52,0),(67,.08),(69,.07),(72,1),(76,0),(97,.04),(99,1),(103,0),(124,.02),(154,0),(158,1),(162,0),(180,0),(183,1),(187,0),(220,.02),(239,.1))
    gx=c((1,-1),(45,0),(51,5),(60,4),(64,13),(73,9),(84,7),(100,4),(106,16),(112,18),(124,17),(137,12),(149,15),(164,11),(172,13),(185,9),(202,6),(223,2))
    gy=c((1,-8),(47,-5),(53,1),(63,-1),(69,-8),(80,-7),(94,-11),(100,-9),(111,0),(121,5),(135,3),(145,5),(157,2),(165,4),(180,10),(201,5),(219,0))
    surprise=c((1,0),(40,0),(50,.75),(64,.28),(78,.22),(94,.02),(113,.7),(131,.53),(151,.08),(165,.06),(181,.35),(213,0))
    smile=c((1,0),(122,0),(145,.11),(163,.38),(179,.26),(203,.14))
    shape(f,'browInnerUp',c((1,.52),(28,.65),(42,.44),(50,.33),(88,.21),(122,.44),(146,.28),(176,.18),(232,.11)))
    shape(f,'browOuterUp',surprise*.76)
    shape(f,'mouthFrown',c((1,.27),(40,.33),(55,.07),(90,.06),(123,0)))
    shape(f,'mouthSmile',smile)
    shape(f,'jawOpen',c((1,0),(23,0),(43,0),(55,.20),(70,.11),(96,.025),(113,.18),(132,.21),(146,.08),(161,.035),(180,.14),(208,.05)))
    shape(f,'eyeBlink',blink)
    shape(f,'eyeBlinkHalf',4*blink*(1-blink))
    shape(f,'eyeLookUp',max(gy,0)/16*(1-blink))
    shape(f,'eyeLookDown',max(-gy,0)/18*(1-blink))
    shape(f,'eyeWide',surprise*.69*(1-blink))
    shape(f,'eyeSquint',smile*.48*(1-blink))
    shape(f,'cheekSquint',smile*.5)
    for side,s in [('Left',1),('Right',-1)]:rot(f,side+'Eye',-gy,0,gx-s*1.1)
    for j,ch in enumerate(rig['cadeias']):
        for i,name in enumerate(ch['ossos']):
            t=f-i*1.9
            wave=sin(t*.107+j*.26)+.52*sin(t*.154+j*.78)
            wind=curve(t,(0,1.8),(20,5),(43,2.4),(72,.8),(97,2.5),(120,4),(143,8.1),(164,4.8),(190,8),(237,1))
            if j<9:
                u=1.0 if i<5 else .42
                rot(f,name,((max(0,bend)*.52+7) if i==0 else 0)+.24*wave+wind*.22,u*(1.51*wind+wave*1.15),-.46*wave-.22*wind)
            elif j<13:
                s=1 if j in (9,11) else -1
                rot(f,name,min(0,bend)*.48-5-(max(0,bend)*.45+4 if s>0 else 0) if i==0 else wave*.35+(.9 if s>0 and i>2 else 0),(wind*.86+1.2*wave)*(1 if s<0 else .16)-s*.45,-.16*wind)
            elif j<18:
                rot(f,name,-.41*wind-.51*wave,wind*.4+wave*.22,.16*wave)
            else:
                rot(f,name,-2.6-.31*wind,(wind*.84+wave)*(.21 if j==18 else 1),0)
# Quatro enquadramentos. Esquerda e direita permanecem constantes nos cortes.
cam=obj('Lente',bpy.data.cameras.new('Lente'))
sc.camera=cam
cam.data.dof.use_dof=True
cam.data.sensor_width=36
cam.data.clip_start=.015
def plane(name,w,h):
    me=bpy.data.meshes.new(name)
    me.from_pydata([(-w/2,0,-h/2),(w/2,0,-h/2),(w/2,0,h/2),(-w/2,0,h/2)],[],[(0,1,2,3)])
    uv=me.uv_layers.new(name='UVMap')
    for l,coord in zip(uv.data,[(0,0),(1,0),(1,1),(0,1)]):l.uv=coord
    return obj(name,me)
bg=plane('Horizonte | vale dos pomares',2,1)
m=mat('Horizonte · pintura')
sky,uv=img(D/'vale.png')
dist=vec('DISTANCE',uv,(.773,.557,0))
flash=node('Value').outputs[0]
anim(flash,'default_value',[(1,0),(38,0),(41,1),(45,.67),(59,.18),(75,.0),(190,0),(216,.15),(228,.72),(240,.22)])
glow=add(sky,rgb(1.8,.68,.094),op('MULTIPLY',flash,op('POWER',ramp(dist,.041,0),4)))
emit(add(glow,rgb(5,2.65,.45),op('MULTIPLY',flash,ramp(dist,.012,.002))))
bg.data.materials.append(m)
def key(o,f,*ps):
    for p in ps:o.keyframe_insert(data_path=p,frame=f)
def camera(f):
    if f<=76:
        a=(f-1)/75
        yaw=-5+6*a
        cen=V((.069+.013*a,-.023,1.499+.039*a))
        dist=1.69-.44*a
        tilt=.056-.07*a
        lens=56
        plate=1.57
        u,v=.403-.027*a,.495+.015*a
        focus=dist-.077
        stop=20.0+14*(1-window(f,41,63))
    elif f<=123:
        a=(f-77)/46
        yaw=6+1.5*a
        cen=V((.048+.018*a,-.067,1.558+.026*a))
        dist=.709-.059*a
        tilt=.016-.021*a
        lens=72
        plate=2.24
        u,v=.50,.444
        focus=dist-.033
        stop=30
    elif f<=190:
        a=(f-124)/66
        yaw=2-9*a
        cen=V((.096+.052*a,-.026,1.555+.035*a))
        dist=1.04+.218*a
        tilt=-.038-.095*a
        lens=58
        plate=1.59
        u,v=.40-.03*a,.423-.029*a
        focus=dist-.047
        stop=22
    else:
        a=(f-191)/49
        yaw=-91-11*a
        cen=V((.028,-.01,1.509))
        dist=1.42+.75*a
        tilt=.042-.02*a
        lens=49
        plate=1.052+.034*(1-a)
        u,v=.537-.014*a,.493+.008*a
        focus=(dist-.05)+(12-dist)*window(f,204,233)
        stop=10
    az=rad(yaw)
    side=V((cos(az),sin(az),0))
    up=V((0,0,1))
    line=V((-sin(az)*cos(tilt),cos(az)*cos(tilt),-sin(tilt)))
    high=side.cross(line)
    if f>=191:cen+=side*(.159+.19*a)
    cam.location=cen-line*dist
    cam.rotation_euler=line.to_track_quat('-Z','Y').to_euler()
    cam.data.lens=lens
    cam.data.dof.focus_distance=focus
    cam.data.dof.aperture_fstop=stop
    key(cam,f,'location','rotation_euler')
    key(cam.data,f,'lens','dof.focus_distance','dof.aperture_fstop')
    size=12*36/lens*plate
    bg.location=cam.location+line*12+side*size*(.5-u)+high*size*.5*(v-.5)
    bg.rotation_euler=(-tilt,0,az)
    bg.scale=(size*.5,)*3
    key(bg,f,'location','rotation_euler','scale')
    return side,line,high
def ico(name,radius,material):
    import bmesh
    bm=bmesh.new()
    bmesh.ops.create_icosphere(bm,subdivisions=2,radius=radius)
    me=bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o=obj(name,me)
    o.data.materials.append(material)
    return o
fire=mat('Brasa do vaga-lume')
emit(rgb(19.,6.4,.4))
wing=mat('Asas de âmbar')
emit(rgb(1.38,.65,.118))
dark=mat('Vaga-lume · quitina')
emit(rgb(.093,.023,.01))
bug=obj('Lume | voo',None)
bug.empty_display_size=.025
for name,p,s,ma in [('Abdômen',(0,0,0),(4,3.4,5),fire),('Tórax',(0,0,.0055),(2.5,2,3.1),dark),('Cabeça',(0,0,.009),(2.2,1.8,2),dark)]:
    o=ico(name,.001,ma)
    o.parent=bug
    o.location=p
    o.scale=s
wings=[]
for sign in (-1,1):
    root=obj('Batida',None)
    root.empty_display_size=.01
    root.parent=bug
    root.location.z=.006
    o=ico('Asa',.001,wing)
    o.parent=root
    o.scale=(7.6,.54,2.36)
    o.location=(.0076*sign,0,0)
    wings.append(root)
def flight(f):
    def c(*ps):return curve(f,*ps)
    x=c((1,.73),(77,.42),(91,.235),(106,.162),(118,.178),(127,.21),(146,.267),(161,.236),(175,.337),(190,.52),(195,.66),(224,3),(240,4))
    y=c((1,-.10),(84,-.112),(113,-.166),(126,-.174),(158,-.17),(176,-.124),(190,.012),(210,.28),(238,.44))
    z=c((1,1.18),(87,1.37),(96,1.494),(107,1.56),(123,1.614),(135,1.65),(152,1.634),(166,1.668),(183,1.751),(191,1.808),(223,2.1),(240,2.3))+.006*sin(.38*f)
    return V((x,y,z))
def fly(f,p):
    bug.location=p
    bug.rotation_euler=(.2*sin(f*.33),.35*sin(f*.18)-.36,.64*sin(.23*f))
    bug.scale=(1.06+.1*sin(f*.63),)*3
    key(bug,f,'location','rotation_euler','scale')
    for s,o in zip((-1,1),wings):
        o.rotation_euler=(0,-s*(.83+.60*sin(f*2.39)),s*.35)
        key(o,f,'rotation_euler')
# Atmosfera | poeira no ar sobre a água
rnd=random.Random(132)
dustmat=mat('Reflexos no ar')
emit(rgb(2.1,.84,.17))
for i in range(56):
    x,y,z=rnd.uniform(-1.5,1.9),rnd.uniform(.31,1.9),rnd.uniform(.74,2.3)
    size=rnd.uniform(.00065,.0025)
    o=ico('Pólen %02d'%i,size,dustmat)
    for f in range(1,251,15):
        t=f/24
        o.location=(x-t*.056+.063*sin(t*1.81+i),y+.12*sin(t+i),z+.031*t+.055*sin(t*1.36+i*11))
        o.scale=(.04+.91*(sin(.93*t+i*12)**4),)*3
        key(o,f,'location','scale')
# Folhas recortadas no primeiro plano, com pivôs individuais em cada galho.
rnd=random.Random(81)
palette=[]
for color in ((.008,.021,.041),(.012,.045,.061),(.033,.075,.072),(.075,.101,.059),(.13,.105,.042),(.030,.047,.048),(.016,.013,.030),(.45,.072,.021)):
    ma=mat('Margem · copa')
    emit(rgb(*color))
    palette.append(ma)
def branch(a,b,rad1,rad2):
    vs=[];fs=[]
    ax=(b-a).normalized()
    x=ax.cross(V((0,1,0))).normalized()
    z=x.cross(ax)
    for i in range(3):
        t=i/2
        p=a.lerp(b,t)
        radius=(1-t)*rad1+t*rad2
        for j in range(6):
            theta=j*pi/3
            vs.append(p+(x*cos(theta)+z*sin(theta))*radius)
            if i>0:
                k=(i-1)*6+j;q=(i-1)*6+(j+1)%6
                fs.append((k,q,q+6,k+6))
    me=bpy.data.meshes.new('Ramo')
    me.from_pydata(vs,[],fs)
    ob=obj('Ramo',me)
    ob.data.materials.append(palette[6])
def sprig(a,b,n):
    branch(a,b,.009,.001)
    vs=[];fs=[];ms=[]
    for i in range(n):
        p=a.lerp(b,rnd.uniform(.01,1))
        p+=V([rnd.uniform(-.004,.004) for _ in range(3)])
        ang=rnd.uniform(-1.44,1.44)
        w=rnd.uniform(.009,.021)
        length=rnd.uniform(.046,.113)
        v=V((sin(ang),rnd.uniform(-.46,.46),-cos(ang)))
        vx=V((cos(ang),rnd.uniform(-.48,.48),sin(ang)))
        col=rnd.choice((0,1,1,1,2,2,3,4,5))
        k=len(vs)
        for j in range(9):
            t=j/8
            mid=p+v*length*t+V((ang*.009,0,-.013))*t*t
            d=w*(sin(pi*t**.84)**.84)
            vs.extend([mid+vx*d,mid+V((0,-.009,0))*sin(pi*t),mid-vx*d])
            if j>0:
                l=k+3*j
                fs.extend([(l-3,l-2,l+1,l),(l-2,l-1,l+2,l+1)])
                ms.extend((col,max(0,col-1)))
    me=bpy.data.meshes.new('Folhagem')
    me.from_pydata([v-a for v in vs],[],fs)
    for ma in palette:me.materials.append(ma)
    for poly,c in zip(me.polygons,ms):poly.material_index=c
    ob=obj('Ramo | vento',me)
    ob.location=a
    shift=rnd.uniform(0,5)
    for f in range(1,251,6):
        ob.rotation_euler.y=.12*sin(shift+f*.126)+.055*sin(.29*f+shift)
        ob.rotation_euler.x=.16*sin(shift+f*.153)
        key(ob,f,'rotation_euler')
a=V((-1.22,.76,1.40))
b=V((-.81,.71,1.77))
d=V((-.35,.67,1.926))
branch(a,b,.06,.029)
branch(b,d,.029,.004)
for i in range(9):
    p=b.lerp(d,i/9)
    sprig(p,p+V((rnd.uniform(.015,.12),rnd.uniform(-.28,.28),rnd.uniform(-.11,.035))),rnd.randint(8,20))
for i in range(6):
    p=V((-1.06+i*.065,.48,.865+.085*sin(i*.91)))
    sprig(p,p+V((.075,.01,.25)),23)
# Faíscas pequenas em torno do lume.
for i in range(11):
    o=ico('Cintilação %02d'%i,rnd.uniform(.00042,.001),wing)
    for f in range(78,197):
        time=((f+i*4)%22)/22
        t=V((sin(i*5.4)*.043,cos(i*2)*.012,.028*sin(4*i)-.038))
        o.location=flight(f-6*time)+t*time
        o.scale=(sin(pi*time)**2*window(f,85,102)*(1-window(f,178,191)),)*3
        key(o,f,'location','scale')
# Halo óptico nas luzes da cena.
sc.use_nodes=True
comp=sc.node_tree
comp.nodes.clear()
layer=comp.nodes.new('CompositorNodeRLayers')
prev=layer
for j,(sz,threshold,mixval) in enumerate([(7,1.11,-.28)]):
    gl=comp.nodes.new('CompositorNodeGlare')
    gl.glare_type='FOG_GLOW'
    gl.quality='LOW'
    gl.threshold=threshold
    gl.size=sz
    gl.mix=mixval
    gl.location=(j*245+270,0)
    comp.links.new(prev.outputs[0],gl.inputs[0])
    prev=gl
end=comp.nodes.new('CompositorNodeComposite')
end.location=(790,0)
comp.links.new(prev.outputs[0],end.inputs[0])
print('CENA pronta',flush=True)
quick='quick' in args
frames=[int(x) for x in args if x.isdigit()]
for f in (frames if quick else range(1,241)):
    act(f)
    side,line,high=camera(f)
    p=flight(f)
    if f>=191:
        k=window(f,191,227)
        p=cam.location+(line+side*(.088+.106*k)+high*(.077-.052*k+sin(f*.37)*.005))*(1.89+6*k)
    fly(f,p)
    if f>=191:
        bug.scale=((1.08+1.64*k)*(1-window(f,220,231)),)*3
        key(bug,f,'scale')
    for hit in lights:
        for i in range(3):
            hit.inputs[i].default_value=p[i]
            hit.inputs[i].keyframe_insert('default_value',frame=f)
for title,start in [('I. A badalada',1),('II. Um sinal',77),('III. Lume',124),('IV. O chamado',191)]:
    sc.timeline_markers.new(title,frame=start)
sc.frame_set(1)
r.filepath='//render/anahi-'
if 'save' in args:
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.file.pack_all()
    bpy.ops.wm.save_as_mainfile(filepath=str(D.parent/'Anahi - O sino.blend'),compress=True)
if 'render' in args:
    r.filepath=str(D/'animacao'/'quadro-')
    r.use_overwrite=False
    bpy.ops.render.render(animation=True)
if frames:
    r.resolution_percentage=50
    sc.cycles.samples=9
    for f in frames:
        sc.frame_set(f)
        r.filepath=str(D/('c-%03d.png'%f))
        bpy.ops.render.render(write_still=True)

