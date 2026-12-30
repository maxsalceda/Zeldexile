"""separa os dedos: a escultura veio com as raízes coladas até o meio; um corte fino em cada vão e uma parede de cada lado"""
import bmesh,numpy as np
from mathutils import Vector
VAOS=(((.820,.0150),(.900,.0140)),((.820,.0485),(.900,.0425)),((.820,.0765),(.900,.0715))); BASE=.829; w=.0006
def separa(me):
    bm=bmesh.new(); bm.from_mesh(me)
    for sx in (1,-1):
        for (xa,ya),(xb,yb) in VAOS:
            a=Vector((xa*sx,ya,1.42)); e=Vector(((xb-xa)*sx,yb-ya,0)).normalized(); n=Vector((-e.y,e.x,0)); d=lambda c:(c-a).dot(n); dx=lambda c:c.x*sx-BASE
            def corta(co,no,ok):
                fs=[f for f in bm.faces if abs(f.calc_center_bounds().x)>.8 and ok(f.calc_center_bounds())]; g=fs+list({x for f in fs for x in f.edges})+list({x for f in fs for x in f.verts}); bmesh.ops.bisect_plane(bm,geom=g,dist=1e-6,plane_co=co,plane_no=no)
            per=lambda c:c.x*sx>BASE-.008 and c.x*sx<.905 and abs(d(c))<.007
            corta(a+n*w,n,per); corta(a-n*w,n,per); corta(Vector((BASE*sx,0,0)),Vector((1,0,0)),lambda c:abs(dx(c))<.006 and abs(d(c))<w+1e-5)
            sai=[f for f in bm.faces if abs(f.calc_center_median().x)>.8 and per(f.calc_center_median()) and abs(d(f.calc_center_median()))<w and dx(f.calc_center_median())>0]; bmesh.ops.delete(bm,geom=sai,context='FACES')
            bor=lambda x:x.is_boundary; cant={}
            bv=[v for v in bm.verts if abs(v.co.x)>.8 and v.co.x*sx>0 and v.is_boundary and abs(d(v.co))<w+2e-5]
            for s in (1,-1):
                q=[v for v in bv if abs(d(v.co)-s*w)<2e-5 and abs(dx(v.co))<2e-5]; q.sort(key=lambda v:v.co.z); cant[s]=(q[-1],q[0]); assert len(q)>=2,(sx,ya,s,len(q))
            def anda(v0,v1,ok):
                pilha=[(v0,[v0])]; vis={v0}
                while pilha:
                    v,c=pilha.pop(0)
                    if v is v1: return c
                    for ed in v.link_edges:
                        o=ed.other_vert(v)
                        if ed.is_boundary and o not in vis and ok(o): vis.add(o); pilha.append((o,c+[o]))
                return None
            novas=[]
            for s in (1,-1):
                c=anda(*cant[s],lambda v:abs(d(v.co)-s*w)<2e-5 and dx(v.co)>-2e-5); assert c and len(c)>4,(sx,ya,s,c and len(c)); novas.append(bm.faces.new(c))
            t=anda(cant[1][0],cant[-1][0],lambda v:abs(dx(v.co))<2e-5); b=anda(cant[-1][1],cant[1][1],lambda v:abs(dx(v.co))<2e-5); novas.append(bm.faces.new(t+b))
            bmesh.ops.recalc_face_normals(bm,faces=novas); 
            for f in novas:       # para fora: ao contrário da vizinha seria furo
                ed=[l for l in f.loops if len(l.edge.link_faces)==2][0]; ou=[l for l in ed.edge.link_loops if l.face is not f][0]
                if ou.vert is ed.vert: f.normal_flip()
            bmesh.ops.triangulate(bm,faces=novas,ngon_method='EAR_CLIP')
    r=bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if e.is_boundary],sides=0)['faces']; bmesh.ops.triangulate(bm,faces=r); print('[ros] dedos separados; sobras fechadas',len(r),'bordas',sum(e.is_boundary for e in bm.edges)); bm.to_mesh(me); bm.free()
