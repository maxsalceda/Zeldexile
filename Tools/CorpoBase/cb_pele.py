"""cb_pele: tira da textura neutra do corpo base (2048) as clavículas e os tendões pintados que vieram da Anahí. Ali a UV é torcida: o traço sai quebrado e de perto parece mancha. O volume já está na forma.
Usado por cb30_exporta.py. Sozinho (python Tools/CorpoBase/cb_pele.py) lê a textura do jogo e grava a limpa em Builds/corpobase/pele, sem mexer no jogo."""
CLARO = .86; X0, Y0, X1, Y1 = 1600, 108, 1990, 266                      # o retângulo do desenho, em pontos a partir do alto

def claviculas(r):
    """r: altura x largura x 3, de 0 a 1, com a linha 0 no alto"""
    assert r.shape[:2] == (2048, 2048); r = r.copy(); r[Y0:Y1, X0:X1] = CLARO; return r

if __name__ == '__main__':
    import os, numpy as np; from PIL import Image
    os.chdir(os.path.dirname(os.path.abspath(__file__)) + '/../..'); os.makedirs('Builds/corpobase/pele', exist_ok=True); n = 'base_mulher_corpo_cor.png'
    a = np.asarray(Image.open('Zeldexile/Assets/Zeldexile/Resources/Models/Skinned/Moradores/' + n).convert('RGB')) / 255.; Image.fromarray((claviculas(a) * 255 + .5).astype(np.uint8)).save('Builds/corpobase/pele/' + n); print('Builds/corpobase/pele/' + n)
