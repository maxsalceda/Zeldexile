# ---------- o recorte do colete, lido por cor_modelo.py (malha) e cor_pinta.py (tinta): positivo = dentro da peça
def abre_(z): return -.004 + .086 * ss(1.120, 1.40, z)                    # meia abertura do decote em cada altura
def smin(a, b, k): g = np.clip(.5 + .5 * (b - a) / k, 0, 1); return b + (a - b) * g - k * g * (1 - g)        # canto redondo
def campos_colete(P, tronco, ombro):
    x, y, z = P.T; ax = np.abs(x); frente = 1 - ss(-.03, .05, y); v = ax - abre_(z) + .5 * ss(.0, .06, y); gola = 1.462 - .030 * frente - z; a_, b_ = ombro - .020 - .012 * ss(1.40, 1.25, z) - ax, 1.243 - z; g = np.clip(.5 + .5 * (a_ - b_) / .035, 0, 1); cava = b_ + (a_ - b_) * g + .035 * g * (1 - g)        # o fundo da cava é redondo
    colete = np.minimum.reduce([tronco, smin(v, gola, .022), cava, z - .985]); lapela = np.minimum(colete + .001, smin(-smin(v - .030, gola - .036, .020), z - 1.135, .014)); return colete, lapela
