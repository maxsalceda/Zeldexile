"""Blender 3.6. Mantém o FBX original, inclusive pilhas, repouso e curvas não editadas."""
import bpy
from io_scene_fbx import import_fbx
from io_scene_fbx.fbx_utils import FBX_KTIME
from mathutils import Euler, Matrix, Quaternion, Vector
from pathlib import Path
import json
import math
import numpy as np
import struct
import sys


def build_tracks(source, missing):
    """Cria canais T quando o exportador só gravou R para aquele osso."""
    extra = {b'Objects':[], b'Connections':[]}
    if not missing: return extra
    from io_scene_fbx import parse_fbx
    root,_ = parse_fbx.parse(str(source))
    objects = next(e.elems for e in root.elems if e.id==b'Objects')
    links = [e.props for block in root.elems if block.id==b'Connections' for e in block.elems if e.id==b'C']
    uid = max(e.props[0] for e in objects if e.props and isinstance(e.props[0],int))+1
    def node(name,*args,children=()):
        return (name,args,children)
    def link(*args):
        extra[b'Connections'].append(node(b'C',*args))
    for rotation,defaults,times,values in missing:
        r = next(c[2] for c in links if c[1]==rotation and c[0]==b'OP')
        model = next(c[2] for c in links if c[1]==r and c[0]==b'OP')
        layer = next(c[2] for c in links if c[1]==r and c[0]==b'OO')
        channels = [b'd|X',b'd|Y',b'd|Z']
        props = [node(b'P',ch,b'Number',b'',b'A',float(defaults[i])) for i,ch in enumerate(channels)]
        base=uid
        extra[b'Objects'].append(node(b'AnimationCurveNode',base,b'T\x00\x01AnimCurveNode',b'',
                                    children=[node(b'Properties70',children=props)]))
        link(b'OP',base,model,b'Lcl Translation')
        link(b'OO',base,layer)
        for k,ch in enumerate(channels):
            uid+=1
            attrs=[node(b'Default',float(defaults[k])),node(b'KeyVer',4008),
                   node(b'KeyTime',times),node(b'KeyValueFloat',values[:,k].astype('<f4')),
                   node(b'KeyAttrFlags',np.array([4],dtype='<i4')),
                   node(b'KeyAttrDataFloat',np.zeros(4,dtype='<i4')),
                   node(b'KeyAttrRefCount',np.array([len(times)],dtype='<i4'))]
            extra[b'Objects'].append(node(b'AnimationCurve',uid,b'\x00\x01AnimCurve',b'',children=attrs))
            link(b'OP',uid,base,ch)
        uid+=1
    return extra


def prop_bytes(v):
    if isinstance(v,bytes): return b'S'+struct.pack('<I',len(v))+v
    if isinstance(v,float): return b'D'+struct.pack('<d',v)
    if isinstance(v,int): return b'L'+struct.pack('<q',v)
    kind={'int32':b'i','float32':b'f','int64':b'l'}[v.dtype.name]
    return kind+struct.pack('<III',len(v),0,v.nbytes)+v.tobytes()


def replace_arrays(data, updates, extra):
    """Só substitui os vetores de curvas indicados e recalcula offsets absolutos."""
    wide = struct.unpack_from('<I', data, 23)[0] >= 7500
    header = struct.Struct('<QQQB' if wide else '<IIIB')
    out = bytearray(data[:27])
    found = set()

    def append_node(name,args,children):
        props = b''.join(prop_bytes(v) for v in args)
        if name==b'KeyVer': props=b'I'+struct.pack('<i',4008)
        pos=len(out)
        out.extend(bytes(header.size)+name+props)
        for child in children: append_node(*child)
        if children: out.extend(bytes(header.size))
        header.pack_into(out,pos,len(out),len(args),len(props),len(name))

    def emit(start, curve=None, owner=None):
        end, count, length, size = header.unpack_from(data, start)
        at = start + header.size
        name = data[at:at+size]
        at += size
        props = data[at:at+length]
        at += length
        if name==b'ObjectType': owner=props[5:]
        if name==b'Count' and extra[b'Objects'] and props[:1]==b'I':
            n=len(extra[b'Objects'])//4
            inc={b'AnimationCurve':3*n,b'AnimationCurveNode':n,b'Definitions':4*n}.get(owner,0)
            props=b'I'+struct.pack('<i',struct.unpack_from('<i',props,1)[0]+inc)
        if name==b'Definitions': owner=name
        if name == b'AnimationCurve':
            curve = struct.unpack_from('<q',props,1)[0]
        if (curve,name) in updates:
            values = updates[curve,name]
            if count != 1 or props[:1] != {b'KeyTime':b'l', b'KeyValueFloat':b'f',
                                           b'KeyAttrRefCount':b'i'}[name]:
                raise ValueError('Tipo de curva FBX inesperado')
            props = props[:1]+struct.pack('<III',len(values),0,values.nbytes)+values.tobytes()
            found.add((curve,name))
        pos = len(out)
        out.extend(bytes(header.size)+name+props)
        while at < end-header.size:
            at = emit(at,curve,owner)
        for child in extra.get(name,()): append_node(*child)
        out.extend(data[at:end])
        header.pack_into(out,pos,len(out),count,len(props),size)
        return end

    at = 27
    while header.unpack_from(data,at)[0]:
        at = emit(at)
    if found != set(updates): raise ValueError('Canal FBX ausente')
    # Sentinela, identificador do arquivo e preenchimento até o próximo bloco de 16.
    cut = at + header.size + 20
    out.extend(data[at:cut])
    out.extend(bytes(16-len(out)%16))
    out.extend(data[cut+16-cut%16:])
    return out


def load(path, key):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(path),anim_offset=0)
    actions = [a for a in bpy.data.actions if any(c.data_path.startswith('pose.bones') for c in a.fcurves)]
    action = actions[0] if len(actions)==1 else next(a for a in actions if a.name.split('|')[-1]==key)
    arm = next(o for o in bpy.data.objects if o.type=='ARMATURE')
    bpy.context.view_layer.objects.active=arm
    bpy.ops.object.mode_set(mode='EDIT')
    for b in arm.data.edit_bones: b.use_connect=False
    bpy.ops.object.mode_set(mode='OBJECT')
    arm.animation_data_create().action = action
    return arm, action, {b.name.split(':')[-1]:b for b in arm.pose.bones}


def edit(source, output, job):
    edits = job['edits']
    wanted = {e['source'] for e in edits}
    tracks = {}
    original = import_fbx.blen_read_animations_action_item

    def collect(action,item,nodes,*args):
        if getattr(item,'is_bone',False) and item.bl_bone.split(':')[-1] in wanted:
            td = item.fbx_transform_data
            post = td.rot_alt_mat.to_quaternion() @ Euler(tuple(map(math.radians,td.pst_rot))).to_quaternion().inverted()
            for m in (item.anim_compensation_matrix,item.post_matrix):
                if m: post = post @ m.to_quaternion()
            channels = {axis:curve for curves,prop in nodes.values() if prop==b'Lcl Rotation'
                        for (curve,_),axis in curves.values()}
            positions = {axis:curve for curves,prop in nodes.values() if prop==b'Lcl Translation'
                         for (curve,_),axis in curves.values()}
            pre = item.pre_matrix.to_3x3() if item.pre_matrix else Matrix.Identity(3)
            tracks[action.name,item.bl_bone.split(':')[-1]] = (channels,td.rot_ord,post,positions,pre,tuple(td.loc))
        return original(action,item,nodes,*args)

    import_fbx.blen_read_animations_action_item = collect
    try:
        arm,action,bones = load(source,job['key'])
    finally:
        import_fbx.blen_read_animations_action_item = original
    scene = bpy.context.scene
    start,end = action.frame_range
    steps = job['frames']-1
    tick = FBX_KTIME*scene.render.fps_base/scene.render.fps
    updates = {}
    checks = []
    missing = []
    for name in wanted:
        bone = bones[name]
        channels,order,post,positions,pre,defaults = tracks[action.name,name]
        if set(channels)!={0,1,2}: raise ValueError('Sem trilha completa de rotação para '+name)
        curves = [{e.id:e.props[0] for e in channels[i].elems if e.id.startswith(b'Key')} for i in range(3)]
        rest = (arm.matrix_world @ bone.bone.matrix_local).to_quaternion()
        basis = post @ rest.inverted()
        times = set(t for c in curves for t in c[b'KeyTime'])
        changes = {}
        moves = {}
        for change in edits:
            if change['source']!=name: continue
            frame = change['frame']-1
            mat = change['rotation']
            delta = Matrix([mat[:3],mat[3:6],mat[6:]]).to_quaternion()
            changes[frame] = basis @ delta @ basis.inverted()
            for i in range(max(0,frame-1),min(steps,frame+1)+1):
                t = round((start+(end-start)*i/steps)*tick)
                if min(abs(x-t) for x in times)>max(15000,tick*.0001): times.add(t)
            t = start+(end-start)*frame/steps
            scene.frame_set(int(t),subframe=t-int(t))
            world = (arm.matrix_world @ bone.matrix).to_quaternion()
            parent = (arm.matrix_world @ bone.parent.matrix).to_quaternion() if bone.parent else arm.matrix_world.to_quaternion()
            expected = parent.inverted() @ world @ rest.inverted() @ delta @ rest
            offset=Vector(change.get('translation',[0,0,0]))
            parent_world=arm.matrix_world @ bone.parent.matrix if bone.parent else arm.matrix_world
            local_shift=parent_world.to_3x3().inverted() @ offset
            if offset.length: moves[frame]=pre.inverted() @ local_shift
            local=bone.parent.matrix.inverted() @ bone.matrix if bone.parent else bone.matrix
            checks.append((name,t,expected,local.translation+local_shift))
        times = np.array(sorted(times),dtype='<i8')
        values = np.stack([np.interp(times,c[b'KeyTime'],c[b'KeyValueFloat']) for c in curves],axis=1)
        for i,time in enumerate(times):
            f = (time/tick-start)*steps/(end-start)
            if abs(f-round(f))<.0002: f=round(f)
            left=math.floor(f)
            if left not in changes and left+1 not in changes: continue
            correction=changes.get(left,Quaternion()).slerp(changes.get(left+1,Quaternion()),f-left)
            old=Euler(tuple(map(math.radians,values[i])),order)
            values[i]=np.degrees((old.to_quaternion() @ correction).to_euler(order,old))
        for axis,c in enumerate(curves):
            uid=channels[axis].props[0]
            updates[uid,b'KeyValueFloat']=values[:,axis].astype('<f4')
            if not np.array_equal(times,c[b'KeyTime']):
                updates[uid,b'KeyTime']=times
                counts=np.array(c[b'KeyAttrRefCount'],dtype='<i4')
                if len(counts)!=1: raise ValueError('Curva com interpolação variável em '+name)
                updates[uid,b'KeyAttrRefCount']=np.array([len(times)],dtype='<i4')
        if moves:
            if positions and set(positions)!={0,1,2}: raise ValueError('Trilha de posição parcial em '+name)
            loc=[{e.id:e.props[0] for e in positions[i].elems if e.id.startswith(b'Key')} for i in range(len(positions))]
            if loc:
                times=np.unique(np.concatenate([times]+[c[b'KeyTime'] for c in loc]))
                values=np.stack([np.interp(times,c[b'KeyTime'],c[b'KeyValueFloat']) for c in loc],axis=1)
            else:
                values=np.tile(np.array(defaults,dtype=float),(len(times),1))
            for i,time in enumerate(times):
                f=(time/tick-start)*steps/(end-start)
                if abs(f-round(f))<.0002: f=round(f)
                k=math.floor(f)
                values[i]+=moves.get(k,Vector()).lerp(moves.get(k+1,Vector()),f-k)
            if not loc:
                missing.append((channels[0].props[0],defaults,times,values))
            for axis,c in enumerate(loc):
                uid=positions[axis].props[0]
                updates[uid,b'KeyValueFloat']=values[:,axis].astype('<f4')
                if not np.array_equal(times,c[b'KeyTime']):
                    if len(c[b'KeyAttrRefCount'])!=1: raise ValueError('Interpolação variável em '+name)
                    updates[uid,b'KeyTime']=times
                    updates[uid,b'KeyAttrRefCount']=np.array([len(times)],dtype='<i4')
    output.write_bytes(replace_arrays(source.read_bytes(),updates,build_tracks(source,missing)))
    # Uma versão só sai da área de trabalho quando o Blender consegue relê-la.
    arm,action,bones = load(output,job['key'])
    scene = bpy.context.scene
    for name,t,expected,position in checks:
        scene.frame_set(int(t),subframe=t-int(t))
        bone=bones[name]
        local=bone.parent.matrix.inverted() @ bone.matrix if bone.parent else bone.matrix
        if (local.translation-position).length>.0001:
            raise ValueError('Falha na posição de '+name+' no quadro '+str(t)+' '+str(local.translation)+' versus '+str(position))
        if abs(local.to_quaternion().dot(expected)) < .99999:
            raise ValueError('A conferência do giro falhou em '+name+' no quadro '+str(t))


if __name__=='__main__':
    src,dst,recipe=sys.argv[sys.argv.index('--')+1:]
    edit(Path(src),Path(dst),json.loads(Path(recipe).read_text(encoding='utf8')))
