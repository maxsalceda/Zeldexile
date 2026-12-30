"""Tira as fotos da biblioteca visual no próprio jogo e guarda em Tools/Biblioteca/fotos.

    python Tools/Biblioteca/fotos.py id,id... [pasta]     com a pasta, usa as capturas que já estão nela, sem abrir o jogo

Cada peça é fotografada onde o jogo já a põe. Um lugar tem centro (u, v) e rumo; x é a direita dele e z a frente, como em
CampCraft.Put, Furnishing.In e Furnishing.Out. Se uma peça mudar de lugar no jogo, mude aqui a linha dela.
"""
import math, sys

BLENDER = "E:/Steam/steamapps/common/Blender/blender.exe"

LUGAR = {  # u, v, rumo
    # Domain/Regions/BuildingSites.cs
    "tacho": (337, 195, 44), "jurema": (335, 230, 134), "pomareiros": (372, 194, 314), "barqueiros": (641, 240, 350),
    "fazenda": (786, 160, 0), "paiol": (815, 172, 285),
    # Domain/Regions/ValleySites.cs
    "pouso": (562, 175, 135), "feira": (394, 238, 221), "horta": (364, 301, 277), "guardia": (447, 486, 102), "patio": (498, 603, 90),
    "cabeca": (556, 643, 315), "ruina_oeste": (71, 614, 180), "lenhador": (241, 669, 327), "tropeiros": (445, 762, 135), "mirante": (515, 794, 180),
    "pedras_norte": (839, 817, 225), "carroca": (949, 539, 270), "colmeias": (954, 378, 270), "colheita": (787, 268, 225), "poco": (601, 206, 135),
    "passo": (414, 921, 76), "cais": (648, 296, 21), "capivaras": (741, 290, 19), "mao": (789, 599, 106), "praca": (372, 214.5, 262),
    "onca": (493, 133.3, 150), "coruja": (328, 280, 207), "lampiao": (471.5, 161.5, 225), "placa": (553.5, 152.5, 142),
    "sinos": (141, 168, 90), "goblins": (475, 205, 170), "lapa": (885, 836, 0), "encruzilhada": (349.11, 266.42, -5.4), "campo": (606, 306, 225), "acampamento": (510, 122, 0), "curral": (528, 105.5, 0),
}


def _peca(leste, norte, rumo):  # Domain/Regions/Encampment.cs: metros a partir da fogueira
    return (510 + leste, 122 + norte, rumo)


LUGAR.update(matinta=_peca(-8.6, 6.2, 122), forja=_peca(0.6, 12.9, 180), carmem=_peca(8.9, 9.0, 204), toco=_peca(-3.0, 2.2, 152),
             cosme=_peca(-6.1, -0.7, 168), familia=_peca(-5.6, 13.4, 158), solo=_peca(6.6, 14.6, 196), heroi=_peca(4.2, -10, -18), chiquinha=_peca(-4.2, -12.8, 16))

CASA, SOBRADO, TABERNA_CIMA, PAIOL = 0.16, 3.10, 2.92, 0.05  # alturas de piso

# id: (lugar, x, z, rumo da peça, altura do meio, tamanho, giro da câmera, elevação, campo, piso)
F = {
    # móveis
    "mesa": ("tacho", -2.73, 2.58, 0, 0.55, 2.3, 200, 24, 45, CASA), "banco": ("feira", -5.3, 3.6, 40, 0.3, 1.5, 28, 18, 40, 0),
    "banqueta": ("tacho", 2.64, 1.10, 0, 0.35, 1.0, -70, 14, 45, CASA), "cadeira": ("jurema", -2.53, 0.86, 180, 0.6, 1.3, 150, 14, 45, CASA),
    "balanco": ("tacho", -4.55, 1.25, -118, 0.6, 1.4, 30, 14, 45, CASA), "balcao": ("tacho", 3.36, 0.75, -90, 0.7, 3.0, 22, 12, 50, CASA),
    "prateleiras": ("tacho", 6.45, -1.05, -90, 1.3, 2.3, 8, 4, 55, CASA), "barris_deitados": ("tacho", 5.5, -3.8, 0, 0.8, 1.9, -20, 10, 50, CASA),
    "cama": ("tacho", 5.38, 0, -90, 0.6, 2.0, 38, 26, 50, TABERNA_CIMA), "criado_mudo": ("tacho", 6.18, 0.96, -90, 0.45, 1.0, 20, 18, 45, TABERNA_CIMA),
    "bau_pano": ("tacho", 3.95, 1.92, -90, 0.35, 1.2, 20, 26, 45, TABERNA_CIMA), "guarda_roupa": ("jurema", 5.99, 0, -90, 1.05, 2.4, 14, 4, 55, CASA),
    "fogao": ("jurema", -5.78, 0, 90, 1.0, 2.4, 22, 8, 50, CASA), "lavatorio": ("jurema", 1.46, -3.07, 90, 0.6, 1.4, 22, 14, 45, SOBRADO),
    "roca": ("pomareiros", -3.61, 2.57, 200, 0.6, 1.5, -40, 14, 45, CASA), "la": ("jurema", -4.42, 4.20, 0, 0.15, 0.7, 160, 32, 45, CASA),
    # parede, teto e chão de dentro
    "tapete": ("tacho", -4.5, 0, 90, 0.02, 2.2, 0, 48, 50, CASA), "lustre": ("tacho", -1.26, 1.05, 0, 2.35, 1.5, 30, -12, 45, CASA),
    "luminaria": ("tacho", -1.68, -4.28, 0, 1.95, 0.9, 30, 2, 40, CASA), "panejamento": ("tacho", -3.22, 4.28, 180, 2.1, 1.6, 12, 0, 45, CASA),
    "lareira": ("tacho", -6.3, 0, 90, 0.7, 2.2, 6, 6, 50, CASA), "ervas": ("jurema", -3.57, 0, 90, 2.2, 2.0, 60, -14, 50, CASA),
    "cortinas": ("jurema", -2.47, 4.80, 180, 1.7, 2.0, 10, 0, 50, CASA), "cuco": ("jurema", 6.31, 3.92, -90, 1.95, 1.2, 20, 0, 40, CASA),
    "quadro": ("jurema", 6.31, -4.07, -90, 1.80, 1.0, 10, 0, 40, CASA), "alvo": ("tacho", -1.95, -4.28, 0, 1.75, 2.0, 0, 0, 50, CASA),
    "vaso": ("jurema", 2.79, 3.67, 0, 0.98, 0.8, 150, 14, 40, CASA), "toalha": ("jurema", -2.53, -0.75, 90, 0.75, 2.4, 40, 30, 50, CASA),
    "ferramentas": ("paiol", 5.24, 0.1, -90, 1.0, 2.5, -14, 14, 50, PAIOL), "arreios": ("paiol", 5.32, 2.75, -90, 1.2, 1.7, 0, 34, 50, PAIOL),
    "monte_palha": ("paiol", 0.75, -4.39, 0, 0.5, 2.6, 24, 16, 50, PAIOL), "forcado": ("paiol", -2.99, -4.59, 90, 0.9, 1.9, 20, 10, 50, PAIOL),
    "polia": ("paiol", 0.75, -0.88, 0, 2.2, 1.9, 30, -10, 50, PAIOL), "rede": ("barqueiros", 6.05, 2.64, 90, 1.8, 1.9, 14, 2, 45, 0),
    "cabide": ("tacho", -0.35, 4.28, 180, 1.6, 1.5, 8, 0, 45, CASA),
    "caminho_lajes": ("lapa", 0, 0, 0, 0.1, 4.6, 20, 32, 55, 0), "capim": ("campo", 0, 0, 0, 0.5, 6.7, 0, 4, 50, 0), "palha": ("paiol", -0.6, 0.4, 0, 0.0, 2.6, 20, 40, 50, PAIOL),
    # rua e ofício
    "fogueira": ("pouso", 0, 0.6, 0, 0.7, 2.6, 20, 12, 45, 0),
    "barraca": ("pouso", 4.4, -3.6, -24, 0.9, 2.9, 24, 12, 45, 0), "tenda_redonda": ("pouso", -4.6, -3.2, 28, 1.6, 4.8, 14, 8, 45, 0),
    "carroca_coberta": ("pouso", 5.8, 2.6, 118, 1.1, 3.6, 46, 12, 45, 0), "carroca": ("feira", 7.0, 1.8, -62, 0.8, 3.2, 46, 14, 45, 0),
    "carroca_quebrada": ("carroca", 0, 0, 24, 0.6, 3.6, 40, 18, 45, 0), "varal": ("pouso", -0.6, -6.4, 4, 1.1, 3.6, 20, 8, 45, 0),
    "banca": ("feira", -3.4, -1.8, 24, 1.2, 3.3, 14, 8, 45, 0), "bandeirinhas": ("feira", 0, 0, 0, 2.6, 9.0, 0, 6, 50, 0),
    "caixote": ("feira", 0.35, -4.7, 0, 0.25, 1.5, 200, 28, 40, 0), "cesto": ("feira", 4.9, 3.9, 0, 0.2, 1.4, 20, 28, 40, 0),
    "barril": ("pouso", 2.1, -5.3, 0, 0.5, 1.3, 170, 22, 40, 0), "sacos": ("pouso", -6.9, 1.6, -18, 0.4, 1.6, 20, 20, 40, 0),
    "potes": ("feira", -6.4, -4.4, 0, 0.35, 1.4, 160, 22, 40, 0), "feno": ("pouso", 7.3, -0.6, 14, 0.6, 2.2, 40, 16, 45, 0),
    "lenha": ("lenhador", -3.0, -1.6, 24, 0.5, 2.4, 24, 16, 45, 0), "cepo": ("lenhador", 0.2, 1.0, 0, 0.45, 1.7, 30, 18, 45, 0),
    "poco": ("praca", 0, 0, 90, 1.2, 3.4, 40, 10, 45, 0), "cerca": ("horta", -6.1, -1.6, -90, 0.6, 4.0, 40, 12, 45, 0),
    "cerca_gado": ("curral", 7.5, -1.0, 0, 0.7, 4.4, 250, 12, 45, 0), "cocho": ("curral", 4.5, 4.75, 12, 0.35, 2.3, 200, 26, 45, 0),
    "manjedoura": ("curral", -4.4, 9.85, 4, 0.7, 2.8, 215, 14, 45, 0), "cavalete": ("curral", -7.9, 9.0, 62, 0.75, 2.2, 60, 14, 45, 0),
    "horta": ("horta", -2.6, -2.0, 0, 0.3, 4.6, 30, 26, 50, 0), "espantalho": ("horta", -2.6, 2.0, 12, 1.1, 2.7, 190, 8, 45, 0),
    "escada": ("horta", 7.4, 2.4, 150, 1.3, 3.1, 24, 6, 45, 0), "fitas": ("passo", 0, -0.8, 0, 1.8, 4.2, 10, 4, 45, 0),
    "oferendas": ("guardia", 0, 1.15, 0, 0.2, 1.4, 14, 28, 40, 0), "colmeias": ("colmeias", -1.2, -1.6, 8, 0.7, 2.8, 20, 12, 45, 0),
    "oferenda": ("encruzilhada", 0, 0, 0, 0.14, 1.5, 12, 30, 40, 0),
    "luneta": ("mirante", 0.6, -2.6, 180, 0.9, 2.0, 50, 8, 45, 0), "peixes_secando": ("cais", -4.4, -5.0, 30, 0.9, 2.8, 20, 10, 45, 0),
    "canoa": ("cais", -6.2, -1.6, 104, 0.3, 3.6, 130, 24, 45, 0), "cais": ("cais", 0, 5.0, 0, 0.6, 8.0, 205, 16, 50, 0),
    "poste": ("lampiao", 0, 0, 0, 1.4, 3.3, 50, 4, 45, 0), "placa": ("placa", 0, 0, 0, 1.3, 2.9, 20, 4, 45, 0),
    "mastro": ("praca", 5.2, 4.0, 180, 2.2, 5.0, 20, 2, 45, 0), "quadro_avisos": ("tacho", 5.15, 7.15, -24, 1.2, 2.3, 12, 6, 45, 0),
    "tabuleta": ("tacho", 3.36, 5.3, 0, 2.7, 1.7, 60, -4, 45, 0), "jardineira": ("tacho", -1.82, 4.83, 0, 1.0, 1.7, 16, 10, 40, 0),
    "bebedouro": ("tacho", -5.8, 7.35, 6, 0.7, 2.6, 24, 14, 45, 0), "tocha": ("sinos", 2.45, 4.06, 0, 3.0, 1.7, 26, -6, 40, 0),
    # conjuntos do acampamento inicial
    "tenda_matinta": ("matinta", 0, 0, 0, 2.1, 6.4, 10, 6, 50, 0), "dentro_matinta": ("matinta", 0, -0.6, 0, 1.0, 3.0, 0, 10, 65, 0),
    "ferraria": ("forja", 0, 0, 0, 1.6, 6.0, 12, 6, 50, 0), "bigorna": ("forja", 0.30, 0.95, 0, 0.6, 1.6, 20, 18, 45, 0),
    "fornalha": ("forja", -1.72, -1.22, 0, 1.0, 2.6, 24, 8, 50, 0), "carroca_tesouros": ("carmem", 0, 0, 0, 1.6, 5.2, 14, 6, 50, 0),
    "toco": ("toco", 0, 0.2, 0, 0.5, 2.2, 20, 18, 45, 0), "frutas_cosme": ("cosme", 0, 0, 0, 0.7, 3.2, 10, 14, 45, 0),
    "barraca_familia": ("familia", 0, 0, 0, 1.2, 4.0, -14, 8, 45, 0), "barraca_solo": ("solo", 0, 0, 0, 1.2, 3.6, 12, 8, 45, 0),
    "tenda_heroi": ("heroi", 0, 0, 0, 1.5, 5.2, 14, 7, 50, 0), "bau_heroi": ("heroi", 1.20, -1.66, 0, 0.4, 1.4, -24, 20, 45, 0),
    "tenda_chiquinha": ("chiquinha", 0, 0, 0, 1.5, 4.6, 16, 7, 50, 0), "dentro_chiquinha": ("chiquinha", 0.70, 0.30, 0, 0.95, 2.6, -14, 12, 55, 0),
    "jarros": ("matinta", 1.85, 2.70, 0, 0.32, 1.7, 40, 14, 45, 0),
    "atabaque": ("forja", -1.80, 2.00, 0, 0.58, 1.5, 24, 12, 45, 0),
    "acampamento": ("acampamento", 0, 6, 180, 1.5, 17, 10, 20, 55, 0),
    # construções
    "taberna": ("tacho", 0, 0, 0, 2.6, 15, 28, 5, 50, 0), "taberna_dentro": ("tacho", 1.0, 0, 90, 1.4, 4.4, 180, 8, 75, 0),
    "casao": ("jurema", 0, 0, 0, 3.6, 16, 28, 4, 50, 0), "casao_dentro": ("jurema", -2.5, 0, 90, 1.4, 3.6, 40, 8, 75, 0),
    "paiol": ("paiol", 0, 0, 0, 3.2, 15.5, 26, 4, 50, 0), "paiol_dentro": ("paiol", 0, -1.0, 0, 1.6, 5.0, 8, 6, 75, 0),
    "goblins": ("goblins", 0, 0, 0, 1.4, 12, 10, 18, 55, 0),
    # esculturas que se veem em terra
    "guardia": ("guardia", 0, -0.6, 0, 1.7, 4.2, 16, 4, 45, 0), "arcada": ("patio", 0, -5.2, 0, 2.3, 6.2, 14, 6, 50, 0),
    "altar": ("patio", 0, -0.6, 0, 0.6, 2.6, 20, 18, 45, 0), "coluna": ("patio", -5.0, -2.2, 0, 1.7, 4.2, 20, 4, 45, 0),
    "tambor": ("patio", 4.8, 1.9, 30, 0.5, 2.2, 20, 16, 45, 0), "muro": ("patio", -7.6, -5.4, 64, 1.0, 4.2, 14, 8, 50, 0),
    "cabeca": ("cabeca", 0, -0.4, 18, 1.5, 4.6, 14, 6, 50, 0), "coruja": ("coruja", 0, 0, 0, 0.9, 2.4, 16, 4, 45, 0),
    "capivara": ("capivaras", 0, -3.4, 12, 0.8, 3.4, 40, 12, 45, 0), "mao": ("mao", 0, 8.5, 172, 2.4, 6.6, 10, 6, 50, 0),
    "onca": ("onca", 0, 0, 0, 0.8, 2.6, 30, 8, 45, 0), "lajes": ("sinos", 0.2, 9.6, 12, 0.1, 6.0, 20, 40, 55, 0),
    "fachada": ("sinos", 0, 3, 0, 4.5, 12, 10, 4, 55, 0), "nave": ("sinos", -7, -5.2, 90, 3.0, 8.0, 20, 4, 60, 0),
    "muralha": ("sinos", -12.6, -4.6, -90, 2.2, 7.0, 16, 6, 50, 0), "escadaria": ("sinos", 0, -20.1, 0, 0.6, 4.4, -24, 22, 55, 0),
    "sinocaido": ("sinos", 3.7, 7.6, -28, 0.9, 3.2, 20, 12, 45, 0), "torreao": ("sinos", -14.2, 11.6, 0, 4.0, 11, 40, 6, 55, 0),
    "megalito": ("sinos", 14, 12.4, 0, 1.4, 9.0, 20, 16, 55, 0),
}
# As frutas são soltas no chão de terra só para a foto: id do material, metros à direita e ao fundo do ponto.
CHAO = (507.6, 118.6)
FRUTAS = [("melancia", -0.62, 0.34), ("abobora", -0.12, 0.40), ("duriao", 0.32, 0.34), ("cenoura", 0.72, 0.30), ("banana", -0.60, -0.06),
          ("pimenta", -0.26, -0.08), ("maca", 0.0, 0.0), ("laranja_vale", 0.22, -0.02), ("pera_dourada", 0.44, 0.0), ("fruta_raio", 0.68, -0.04)]
HORA = {"tocha": 20.5, "luminaria": 10, "poste": 19.2, "oferenda": 20.5}
DEMORA = {"oferenda": 7}  # segundos que a peça leva para surgir depois que a hora muda


def linha(nome):
    if nome == "frutas":
        u, v = CHAO
        return "\n".join([f"solta {i} {u + x:.2f} ~0 {v + z:.2f}" for i, x, z in FRUTAS]
                         + ["espera 3", f"foto frutas 10.5 {u:.2f} ~0.95 {v - 1.45:.2f} {u + 0.04:.2f} ~0.10 {v + 0.16:.2f} 41"])
    lugar, x, z, rumo, meio, tam, giro, eleva, campo, piso = F[nome]
    u0, v0, yaw = LUGAR[lugar]
    a = math.radians(yaw)
    u = u0 + math.cos(a) * x + math.sin(a) * z
    v = v0 - math.sin(a) * x + math.cos(a) * z
    longe = tam * 1.18 / (2 * math.tan(math.radians(campo) / 2))
    b, e = math.radians(yaw + rumo + giro), math.radians(eleva)
    eu, ev = u + math.sin(b) * math.cos(e) * longe, v + math.cos(b) * math.cos(e) * longe
    alto = max(piso + 0.25, piso + meio + math.sin(e) * longe)
    foto = f"foto {nome} {HORA.get(nome, 10.5)} {eu:.2f} ~{alto:.2f} {ev:.2f} {u:.2f} ~{piso + meio:.2f} {v:.2f} {campo}"
    return f"{foto}\nespera {DEMORA[nome]}\n{foto}" if nome in DEMORA else foto


# Fotos que saem de outras capturas: id: (pasta, argumentos, arquivo sem o "f-", corte em frações: esquerda, cima, direita, baixo)
def _arv(arquivo, a, c, b=0.18, d=0.86):
    return ("arvores", ["-zxarvores"], arquivo, (a, b, c, d))


LAGO = ["-zxlago", "-zxparte", "fundo,peixes"]
CURRAL = ["-zxcurral", "-zxparte", "porteira,gado,cavalo"]
OUTRAS = {
    "arv_ipes": _arv("flora-ipes", 0.03, 0.93, 0.25, 0.75), "arv_floridas": _arv("flora-floridas", 0.02, 0.96, 0.25, 0.70), "arv_novas": _arv("flora-novas", 0.0, 0.94, 0.20, 0.75),
    "arv_gigantes": _arv("flora-gigantes", 0.0, 0.96, 0.10, 0.86), "arv_altas": _arv("flora-altas", 0.0, 0.98, 0.20, 0.80), "arv_claras": _arv("flora-claras", 0.02, 0.98, 0.22, 0.72),
    "arv_baixas": _arv("flora-baixas", 0.0, 0.92, 0.20, 0.78), "arv_palmeiras": _arv("flora-palmeiras", 0.02, 0.92, 0.22, 0.72), "arv_touceiras": _arv("flora-touceiras", 0.02, 0.98, 0.22, 0.75),
    "arv_frondosas": _arv("frondosas", 0.0, 1.0, 0.12, 0.84), "arv_laranjeiras": _arv("laranjeiras", 0.0, 1.0, 0.20, 0.82), "arv_pereiras": _arv("pereiras", 0.0, 1.0, 0.18, 0.84),
    "arv_ciprestes": _arv("ciprestes", 0.22, 0.80, 0.08, 0.92), "arv_arbustos": _arv("arbustos", 0.0, 1.0, 0.25, 0.80), "arv_ancia": _arv("ancia", 0.22, 0.78, 0.14, 0.90),
    "cri_goblin": ("goblin", ["-zxgoblin"], "retrato-1", None), "cri_bugio": ("bugio", ["-zxbugio", "-zxparte", "modelo"], "retrato-3", None),
    "cri_flamirubu": ("flamirubu", ["-zxflamirubu", "-zxparte", "modelo"], "retrato-4", None), "cri_geleca": ("geleca", ["-zxslime"], "retrato-1", None),
    "cri_andira": ("andira", ["-zxandira", "-zxparte", "modelo"], "modelo-dia-rosto", None), "cri_troll": ("troll", ["-zxtroll", "-zxparte", "modelo"], "retrato-1", (0.22, 0.12, 0.72, 0.95)),
    "cri_vaca": ("curral", CURRAL, "perto-1", None), "cri_cavalo": ("curral", CURRAL, "cavalo-parado-1", None), "porteira": ("curral", CURRAL, "porteira-7", None),
    "cri_sereno": ("sereno", ["-zxsereno", "-zxparte", "canto,clipes"], "clipe-parado-1", None), "canto_sereno": ("sereno", ["-zxsereno", "-zxparte", "canto,clipes"], "canto-2", None),
    "cri_mapinguari": ("mapinguari", ["-zxmapinguari", "-zxparte", "modelo"], "modelo-1", None), "cri_ipupiara": ("ipupiara", ["-zxipupiara", "-zxparte", "modelo"], "modelo-1", None), "cri_dormideira": ("dormideira", ["-zxdormideira", "-zxparte", "modelo"], "retrato-6", None),
    "lag_fundo": ("lago", LAGO, "fundo-prado-sul", None), "torre": ("lago", LAGO, "fundo-praca", (0.33, 0.18, 0.67, 0.86)), "arcos": ("lago", LAGO, "fundo-nave", (0.55, 0.45, 1.0, 1.0)),
    "arco": ("lago", LAGO, "fundo-arco", (0.22, 0.20, 0.80, 0.95)), "batel": ("lago", LAGO, "fundo-batel", (0.20, 0.30, 0.82, 0.95)),
    "queda": ("queda", ["-zxqueda"], "1-frente", None),
    "corpo_base": ("corpobase", ["-zxcorpobase", "-zxparte", "corpo"], "corpo-2", (0.22, 0.03, 0.78, 0.97)),
    "kaya": ("kaya", None, "heroi", (0.30, 0.12, 0.72, 0.92)), "anahi": ("anahi", None, "heroi", (0.30, 0.12, 0.72, 0.92)),
}
MORADORES = "matinta jorge carmem justino cosme zefa jurema tico hideo tiao cida damiao bento raimundo halina rosalino chiquinha".split()
PEIXES = "lambari piraputanga dourado pacu tucunare pirarucu cascudo arraia tracaja".split()  # o pintado se esconde sob o batel
HEROI = "tempo Clear\nheroi 503 ~0 116 0\nespera 2\nfoto heroi 10.5 505.0 ~1.3 119.6 503 ~0.95 116 34\n"


def tira(quais, pasta, abre=True):
    """Fotografa no jogo (a menos que abre seja falso: usa o que já está na pasta) e guarda em Tools/Biblioteca/fotos."""
    import os, shutil, subprocess
    from PIL import Image
    from biblioteca import JOGO, guarda
    aqui = os.path.dirname(os.path.abspath(__file__))

    def junta(nome, arquivos, colunas, forma):
        w, h = int(240 * forma), 240
        folha = Image.new("RGB", (w * colunas, h * -(-len(arquivos) // colunas)))
        for i, a in enumerate(arquivos):
            r = Image.open(a).convert("RGB")
            largo = int(r.height * forma)
            folha.paste(r.crop(((r.width - largo) // 2, 0, (r.width + largo) // 2, r.height)).resize((w, h), Image.LANCZOS), (i % colunas * w, i // colunas * h))
        folha.save(os.path.join(pasta, nome + ".png"))
        guarda(nome, os.path.join(pasta, nome + ".png"), (0, 0, 1, 1))

    def captura(sub, args):
        if abre:
            subprocess.run([sys.executable, os.path.join(aqui, "captura.py"), os.path.join(pasta, sub, "f.png"), *args], check=True)

    def grava(nome, texto):
        os.makedirs(pasta, exist_ok=True)
        open(os.path.join(pasta, nome), "w", encoding="utf-8", newline="\n").write(texto)
        return os.path.join(pasta, nome)

    pecas = [q for q in quais if q in F or q == "frutas"]
    if pecas:
        captura("pecas", ["-zxponto", grava("roteiro.txt", roteiro(pecas))])
    feitas = set()
    for q in quais:
        if q in pecas:
            guarda(q, os.path.join(pasta, "pecas", f"f-{q}.png"))
        elif q in OUTRAS:
            sub, args, arquivo, corte = OUTRAS[q]
            if sub not in feitas:
                captura(sub, args or ["-zxheroi", q, "-zxponto", grava("heroi.txt", HEROI)])
                feitas.add(sub)
            tirada = os.path.join(pasta, sub, f"f-{arquivo}.png")
            guarda(q, tirada if os.path.exists(tirada) else tirada[:-3] + "jpg", corte)  # há capturas que salvam em JPG
        elif q == "moradores":
            captura("moradores", ["-zxmoradores", "-zxparte", "rostos"])
            junta(q, [os.path.join(pasta, "moradores", f"f-rosto-{m}.png") for m in MORADORES], 4, 1)
        elif q == "lag_peixes":
            if "lago" not in feitas:
                captura("lago", LAGO)
                feitas.add("lago")
            junta(q, [os.path.join(pasta, "lago", f"f-peixes-{b}-1.png") for b in PEIXES], 3, 4 / 3)
        elif q == "pedras":  # a folha do Blender: bash Tools/Pedras/refaz.sh as refaz
            res, p = os.path.join(JOGO, "Resources"), os.path.join(pasta, "ped")
            os.makedirs(p, exist_ok=True)
            for f in ("Models/Nature/pedras.bytes", "Textures/pedras_tom.png", "Textures/pedras_relevo.png"):
                shutil.copy(os.path.join(res, f), p)
            subprocess.run([BLENDER, "-b", "--factory-startup", "-P", os.path.join(aqui, "..", "Pedras", "ped_ve.py"), "--", p, os.path.join(p, "folha.png")],
                           check=True, stdout=subprocess.DEVNULL)
            guarda(q, os.path.join(p, "folha.png"), (0, 0.06, 1, 0.88))
        elif q == "agulha":  # longe demais da câmera do lago: a prova de Tools/Esculturas/tudo.sh
            guarda(q, os.path.join(aqui, "..", "..", "Builds", "esculturas", "agulha_0.png"), (0, 0.1, 1, 0.85))
        elif q.startswith("mat_"):  # uma camada da folha de matérias
            m = Image.open(os.path.join(JOGO, "Resources", "World", "Materia", "cor.png")).convert("RGB")
            i = int(q[4:])
            os.makedirs(pasta, exist_ok=True)
            m.crop((0, i * 1024, 1024, i * 1024 + 768)).save(os.path.join(pasta, q + ".png"))
            guarda(q, os.path.join(pasta, q + ".png"))
        elif q.startswith("ui_"):
            f = {"ui_bronze": "UI/bronze", "ui_inventario": "UI/inventario", "ui_vazios": "UI/vazios", "ui_icones": "World/Maps/icones"}[q]
            m = Image.open(os.path.join(JOGO, "Resources", f + ".png")).convert("RGBA")
            fundo = Image.new("RGBA", m.size, (35, 66, 74, 255))
            fundo.alpha_composite(m)
            os.makedirs(pasta, exist_ok=True)
            fundo.convert("RGB").save(os.path.join(pasta, q + ".png"))
            guarda(q, os.path.join(pasta, q + ".png"), (0, 0, 1, 1))
        else:
            sys.exit(f"não sei fotografar {q}: acrescente a linha dela em fotos.py")


def roteiro(quais):
    # O herói espera longe, para não entrar na foto.
    return "\n".join(["tempo Clear", "heroi 300 ~0 420 0", "portas abertas", "janelas abertas", "espera 1"] + [linha(n) for n in quais]) + "\n"


if __name__ == "__main__":
    import shutil, tempfile
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    quais = sys.argv[1].split(",")
    if len(sys.argv) > 2:
        tira(quais, sys.argv[2], abre=False)
    else:
        temporaria = tempfile.mkdtemp(prefix="biblioteca-")
        try:
            tira(quais, temporaria)
        finally:
            shutil.rmtree(temporaria, ignore_errors=True)
    print(len(quais), "fotos guardadas")
