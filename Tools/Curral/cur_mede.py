"""Mede os clipes do cavalo osso a osso: casco que escorrega, laço que salta, gesto que não volta à pose neutra, cabo que não alcança, tranco.
  blender -b Builds/curral/cavalo_rig.blend -P cur_mede.py [-- clipe,clipe]
Medidas em cm e graus. escorrega: quanto um casco assentado (sola no chão, sem flexão) se afasta de onde pisou; no andar, quanto se desvia do chão que passa.
emenda: maior distância entre o último e o primeiro quadro de um laço. pontas: maior distância de um gesto à pose em que o jogo o liga. cabo: do laço do cabresto ao nó (1,05 m é a corda inteira).
tranco: maior mudança de velocidade da nuca de um quadro para o outro (cm por quadro de 30 por segundo)."""
import bpy, sys, numpy as np
from mathutils import Vector
s = bpy.context.scene; ro = [o for o in s.objects if o.type == 'ARMATURE'][0]; A = sys.argv[sys.argv.index('--') + 1].split(',') if '--' in sys.argv else [a.name for a in bpy.data.actions]
NO = Vector((-.38, -1.96, 1.16)); PES = ('FE', 'FD', 'TE', 'TD'); LACO = ('parado', 'comer', 'dormir', 'andar'); PONTAS = dict(baixar=('n', 'comer'), erguer=('comer', 'n'), adormecer=('n', 'dormir'), acordar=('dormir', 'n')); CALMO = dict(parado=(0, 8.8, 17.2), comer=(0, 16.4))
def le(c):
    ac = bpy.data.actions[c]; ro.animation_data.action = ac; n = int(ac.frame_range[1]); r = []
    for i in range(n + 1): s.frame_set(i); r.append({b.name: (np.array(b.head), np.array(b.tail), np.array(b.matrix)[:3, :3]) for b in ro.pose.bones})
    return r, ac.get('fps', 30)
def longe(a, b): return max((np.linalg.norm(a[n][1] - b[n][1]) * 100, n) for n in a if 'palpebra' not in n)
Q = {c: le(c) for c in dict.fromkeys(list(A) + ['parado', 'comer', 'dormir']) if c in bpy.data.actions}; ref = {b.name: (np.array(b.head_local), np.array(b.tail_local), np.array(b.matrix_local)[:3, :3]) for b in ro.data.bones}; neutro = Q['parado'][0][0]
for c in A:
    r, fps = Q[c]; esc = {}
    for q in PES:
        n = 'casco' + q; ch = [(f[n][1][2] < .004) and (np.degrees(np.arccos(np.clip((np.trace(ref[n][2].T @ f[n][2]) - 1) / 2, -1, 1))) < 4.5) for f in r]; pior = 0.; i = 0
        while i < len(r):
            if not ch[i]: i += 1; continue
            j = i
            while j + 1 < len(r) and ch[j + 1]: j += 1
            P = np.array([r[k][n][1][:2] for k in range(i, j + 1)])
            if c == 'andar' and j > i + 1: k = np.arange(len(P)); y = np.polyval(np.polyfit(k, P[:, 1], 1), k); P = np.stack([P[:, 0], P[:, 1] - y], 1); pior = max(pior, np.ptp(P, 0).max() * 100)
            elif c != 'andar': pior = max(pior, np.linalg.norm(P - P[0], axis=1).max() * 100)
            i = j + 1
        esc[q] = round(float(pior), 2)
    cab = max(np.linalg.norm(f['laco'][0] - np.array(NO)) for f in r) if 'laco' in r[0] else 0
    p = np.array([f['cabeca'][0] for f in r]); tr = np.linalg.norm(np.diff(p, 2, axis=0), axis=1).max() * 100 * (fps / 30) ** 2 if len(r) > 3 else 0; t = f'[mede] {c:10s} {(len(r) - 1) / fps:5.1f} s  escorrega {esc}  cabo {cab:.2f} m  tranco {tr:.2f}'
    if c in LACO:
        t += '  emenda %.2f (%s)' % longe(r[-1], r[0]); v0, v1 = p[1] - p[0], p[-1] - p[-2]; t += '  velocidade na emenda %.2f' % (np.linalg.norm(v0 - v1) * 100)
        for k in CALMO.get(c, ()): t += '  calmo %.1f: %.1f (%s)' % (k, *longe(r[int(round(k * fps))], neutro if c == 'parado' else r[0]))
    else:
        a, b = PONTAS.get(c, ('n', 'n')); o = lambda k: neutro if k == 'n' else Q[k][0][0]; t += '  pontas %.2f (%s) e %.2f (%s)' % (*longe(r[0], o(a)), *longe(r[-1], o(b)))
    print(t)
