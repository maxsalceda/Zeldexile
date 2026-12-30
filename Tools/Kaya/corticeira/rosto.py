"""O rosto do Kaya, que no jogo é desenhado pelo shader, posto na textura para a prancha. python rosto.py saida.png"""
import sys, os, numpy as np
from PIL import Image
A = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, A + '/..'); import kaya_rosto as K
t = Image.open(A + '/../../../Zeldexile/Assets/Zeldexile/Resources/Models/Skinned/kaya_rosto_cor.png').convert('RGB').resize((2048, 2048), Image.LANCZOS)
j = K.rosto(2048 / K.LADO, janela=(-66, 66, -52, 70)); f = Image.fromarray((np.clip(j, 0, 1) * 255).astype(np.uint8)); e = 2048 / K.LADO
t.paste(f, (round((84 - 66) * e), round((84 - 70) * e))); t.save(sys.argv[1])
