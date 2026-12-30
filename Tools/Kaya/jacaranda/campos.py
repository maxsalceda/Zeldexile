# ---------- recortes do gibão, lidos por jac_modelo.py (malha) e jac_pinta.py (tinta): positivo = dentro da peça
def abre_(z): return -.004 + .080 * ss(1.140, 1.42, z)                    # meia abertura do decote em cada altura
def smin(a, b, k): g = np.clip(.5 + .5 * (b - a) / k, 0, 1); return b + (a - b) * g - k * g * (1 - g)        # canto redondo
def campos_gibao(P, tronco, ombro):
    x, y, z = P.T; ax = np.abs(x); frente = 1 - ss(-.03, .05, y); v = ax - abre_(z) + .5 * ss(.0, .06, y); gola = 1.470 - .034 * frente - z; cava = np.where(z > 1.20, ombro + .030 - ax, 1.)
    gibao = np.minimum.reduce([tronco, smin(v, gola, .016), cava, z - .985]); lapela = np.minimum(gibao + .001, smin(-smin(v - .032, gola - .030, .016), z - 1.128, .010)); return gibao, lapela
