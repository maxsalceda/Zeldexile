"""Acabamento da pintura do cavalo: some com os fios pretos nas bordas das ilhas e pinta o quadradinho que veste o cabresto de corda.
  python Tools/Curral/cur_corda.py [saida.png]    (depois de cur_pinta.py e cur_bicho.py, que diz o lugar em Builds/curral/cavalo_corda.txt)"""
import sys, os, numpy as np
from PIL import Image
R = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')); S = R + '/Builds/curral'
A = np.array(Image.open(S + '/cavalo_cor.png').convert('RGBA')).astype(np.float64); L = A.shape[0]
def caixa(X, r):
    P = np.pad(X, ((r + 1, r), (r + 1, r)) + ((0, 0),) * (X.ndim - 2)).cumsum(0).cumsum(1); d = 2 * r + 1; return P[d:, d:] - P[:-d, d:] - P[d:, :-d] + P[:-d, :-d]
for _ in range(2):                    # traço fino e escuro cercado de pelo claro: fica da cor dos vizinhos; olho, narina e casco são manchas largas e ficam
    claro = A[..., :3].max(2) >= 52; n = caixa(claro.astype(float), 3); c = caixa(A[..., :3] * claro[..., None], 3) / np.maximum(n, 1)[..., None]; troca = ~claro & (n >= 49 * .5); A[troca, :3] = c[troca]; print('[cur] pixels de borda trocados', int(troca.sum()))
u, v, B = [float(x) for x in open(S + '/cavalo_corda.txt').read().split()]; B = int(round(B * L)); i, j = int(round(u * L)), L - int(round(v * L)) - B
y, x = np.mgrid[0:B, 0:B]; fio = .86 + .14 * np.sin((x + y * 1.0) * 2 * np.pi / 8); A[j:j + B, i:i + B, :3] = np.array((196, 158, 104)) * fio[..., None]; A[j:j + B, i:i + B, 3] = 0
Image.fromarray(A.round().clip(0, 255).astype(np.uint8)).save(sys.argv[1] if len(sys.argv) > 1 else R + '/Zeldexile/Assets/Zeldexile/Resources/Models/Skinned/cavalo_cor.png')
