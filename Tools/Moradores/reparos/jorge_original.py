"""O Jorge como saiu da Meshy: nenhuma mudança de forma nem de pintura, só os pesos, para o metal não dobrar e as abas da túnica se soltarem das pernas.
As contas são as de reparos/jorge.py, sem as peças que só existem na versão refeita (lâminas, camisa, colar)."""
import numpy as np
from reparos import jorge as J
from reparos.jorge import suave


def pesos(c):
    P = c.P; x, y, z = P.T; ax = np.abs(x); N = np.array([v.normal[:] for v in c.o.data.vertices]); d = J.partes(P, c.A, c.cor, N); peito, cab, pes = [c.nomes.index(k) for k in ('Spine', 'Head', 'neck')]
    alto = d['gola'] | d['E'] | d['D'] | ~d['pele'] & d['corpo'] & (z < 1.70) & (np.hypot(x, y) > .085) & (c.cor[:, 2] > .85 * c.cor[:, 0]); t = c.W[alto][:, [cab, pes]].sum(1); c.W[np.ix_(alto, [cab, pes])] = 0; c.W[alto, peito] += t
    c.W[d['gola']] = 0; c.W[d['gola'], peito] = 1
    for l in 'ED': c.W[d[l]] = 0; c.W[np.ix_(d[l], [peito, c.c('zx_ombro_' + l), c.c('zx_braco0_' + l)])] = J.PESO['cupula']
    # pescoço: parado dentro da gola, dobra entre a borda dela e a nuca; na frente, até o queixo
    escuro = c.cor[:, 2] < .85 * c.cor[:, 0]; dentro = (d['pele'] | escuro) & d['corpo'] & ~d['gola'] & (z > 1.53) & (z < 1.76) & (np.hypot(x, y - .01) < .15) & ~((ax > .072) & (z > 1.695)); az = np.abs(J.angulo(P)); fr = suave(70, 20, az); borda = J.aro(P, d['gola'])(az) - .012; z0 = borda + (1.570 - borda) * fr; s = np.clip((z - z0) / (.060 + .006 * fr), 0, 1); s = np.maximum(s, suave(-.058, -.078, y) * (z > 1.605))
    h, b = suave(.30, 1., s), 1 - suave(0., .60, s); k = np.where(dentro)[0]; c.W[k] = 0; c.W[k, cab] = h[k]; c.W[k, peito] = b[k]; c.W[k, pes] = np.clip(1 - h - b, 0, 1)[k]
    J.abas(c, d, N); print('[rep] jorge original: gola', int(d['gola'].sum()), 'ombreiras', int(d['E'].sum()), int(d['D'].sum()), 'pescoço', len(k), 'pano', int(d['pano'].sum()))
