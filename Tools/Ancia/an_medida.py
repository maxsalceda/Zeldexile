"""Medidas da Árvore Anciã no jogo, para todas as etapas."""
LARGO, ALTO = 43.0, 51.0      # metros por unidade do arquivo: 81 x 69 m de copa, 59 m de altura (o tronco sobe um pouco mais esbelto)
PISO = -.587                  # altura do pé no arquivo
def metros(V):
    import numpy as np
    return ((V - [0, 0, PISO]) * [LARGO, LARGO, ALTO]).astype(np.float32)
