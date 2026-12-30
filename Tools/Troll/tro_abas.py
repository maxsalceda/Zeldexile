"""As duas abas da tanga em arco. O Meshy entrega cada aba como uma tábua: 25 cm de largura por 2 de espessura, toda no mesmo plano. De frente é palha; de lado some, vira uma fita.
Aqui cada uma ganha o arco de um pano que pende: a da frente cai com o meio para fora, a de trás abraça as coxas com os lados, e as duas ondulam em pregas. De lado veem-se uns 10 cm de palha.

O arco entra no fim do rig, por cima do que já está pronto: cada ponto anda (só para a frente ou para trás) o que o arco pede, na medida do peso que as abas têm nele. A corda e as pontas
do nó que pendem sobre a aba vão junto, a bainha fica onde estava, e as normais viram com a superfície (é por elas que a luz do jogo mostra a curva). O lugar de antes fica guardado na
malha ('co0'): é por ele que a lista dos versos (versos.json) reconhece os triângulos, e o arco pode mudar sem a refazer do nada."""
import bpy
import numpy as np

# por aba: quanto o meio anda em y (- = para a frente dele), quanto andam os lados, meia largura, altura em que o arco começa e em que já está inteiro (metros)
ARCO = {'F': (-.050, .012, .130, 1.00, .84), 'T': (.022, -.082, .150, 1.00, .84)}
PREGA = {'F': (.0050, .086, .6), 'T': (.0055, .092, -.4)}      # as pregas: altura, distância entre elas (metros) e onde começam (radianos)


def arco(aba, x, z):
    """Quanto a aba anda em y no ponto (x, z)."""
    meio, lado, larg, z0, z1 = ARCO[aba]; a, passo, fase = PREGA[aba]; u = np.clip(np.abs(x) / larg, 0, 1.2) ** 2; r = np.clip((z0 - z) / (z0 - z1), 0, 1); r = r * r * (3 - 2 * r)
    return r * (meio * (1 - u) + lado * u + a * np.sin(2 * np.pi * x / passo + fase))


def arqueia(ob, guarda=False):
    """Põe as abas da malha `ob` em arco; com `guarda`, deixa nela o lugar de antes de cada vértice ('co0'). Devolve quantos vértices andaram mais de 1 mm e até onde."""
    me = ob.data; n = len(me.vertices); P = np.empty(n * 3); me.vertices.foreach_get('co', P); P = P.reshape(-1, 3); gi = {g.index: g.name for g in ob.vertex_groups}; w = {a: np.zeros(n) for a in ARCO}
    for v in me.vertices:
        for g in v.groups:
            nome = gi.get(g.group, '')
            if nome.startswith('tanga_'): w[nome[6]][v.index] += g.weight
    if guarda: at = me.attributes.new('co0', 'FLOAT_VECTOR', 'POINT'); at.data.foreach_set('vector', P.astype(np.float32).ravel())
    x, z = P[:, 0], P[:, 2]; h = 1e-4; d = sum(w[a] * arco(a, x, z) for a in ARCO); dx = sum(w[a] * (arco(a, x + h, z) - arco(a, x - h, z)) for a in ARCO) / (2 * h); dz = sum(w[a] * (arco(a, x, z + h) - arco(a, x, z - h)) for a in ARCO) / (2 * h)
    tem = me.has_custom_normals
    if tem: me.calc_normals_split(); ln = np.empty(len(me.loops) * 3); me.loops.foreach_get('normal', ln); ln = ln.reshape(-1, 3); lv = np.empty(len(me.loops), int); me.loops.foreach_get('vertex_index', lv)
    Q = P.copy(); Q[:, 1] += d; me.vertices.foreach_set('co', Q.ravel()); me.update()
    if tem: ny = ln[:, 1].copy(); ln[:, 0] -= dx[lv] * ny; ln[:, 2] -= dz[lv] * ny; ln /= np.maximum(np.linalg.norm(ln, axis=1, keepdims=True), 1e-9); me.normals_split_custom_set([tuple(v) for v in ln]); me.update()
    return int((np.abs(d) > .001).sum()), float(d.min()), float(d.max())
