import bpy, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
abre('k51b.blend'); O=bpy.data.objects
for nm in ('Camisa','Calca','corpo'):
    X,F,UV=le(O[nm]); E=bordas(F,len(X))[0]; print('BO',nm,len(X),len(F),'arestas de borda',len(E), 'materiais',[m.name if m else None for m in O[nm].data.materials], 'z',X[:,2].min().round(3),X[:,2].max().round(3))
    if len(E):
        import collections
        ad=collections.defaultdict(list)
        for a,b in E: ad[int(a)].append(int(b)); ad[int(b)].append(int(a))
        vis=set(); L=[]
        for v in ad:
            if v in vis: continue
            p=[v]; vis.add(v); c=[]
            while p:
                q=p.pop(); c.append(q)
                for w in ad[q]:
                    if w not in vis: vis.add(w); p.append(w)
            L.append(c)
        L.sort(key=len,reverse=True)
        for c in L[:8]: print('BO   laço',len(c),X[c].min(0).round(3),X[c].max(0).round(3))
c,k,b=O['Camisa'],O['Calca'],O['corpo']
S=co(b)[:,2].max()/1.75
V=[('a',(0,0.12,0.99),(0.1,1,0.25),0.16,[c,k],'cor'),('b',(0,0.12,0.99),(0.1,1,0.25),0.16,[c,k],'forma'),('c',(0.02,-0.12,0.985),(0.1,-1,0.3),0.16,[c,k],'cor'),('d',(0.02,-0.12,0.985),(0.1,-1,0.3),0.16,[c,k],'forma'),
('e',(0.0,0.12,0.985),(0.1,1,0.3),0.20,[k],'cor'),('f',(0.0,0.12,0.985),(0.1,1,0.3),0.20,[k],'forma'),('g',(0.0,0.02,1.47),(0.2,-0.6,1),0.24,[c],'cor'),('h',(0.0,0.02,1.47),(0.2,-0.6,1),0.24,[c],'forma')]
for n,a,d,l,S_,m in V:
    a=np.array(a)*S; foto('_bp-'+n,tuple(a+unit(np.array(d))*0.9),tuple(a),l*S,res=(640,640),modo=m,so=S_)
