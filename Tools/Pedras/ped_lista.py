"""As pedras: de que peça do conjunto saem (centro aproximado no modelo), largura no jogo em metros, triângulos e tamanho da pintura (pontos)."""
def P(nome, em, larg, tris, tela, **k): return dict(nome=nome, em=em, larg=larg, tris=tris, tela=tela, **k)
CONJUNTOS = {
    'monolitos': dict(arquivo='monolitos.glb', grade=200, pedras=[
        P('monolito_0', (-.50, -.13, .01), 5.2, 4200, 1024, fino=2), P('monolito_1', (.48, .19, -.01), 5.6, 4200, 1024, fino=2)]),
    'macico': dict(arquivo='macico.glb', grade=60, inteiro=True, pedras=[P('macico_0', (0, 0, 0), 9.5, 7000, 1536, grade=170, fino=3)]),
    'trio': dict(arquivo='trio.glb', grade=60, inteiro=True, pedras=[P('trio_0', (0, 0, 0), 5.0, 3600, 1024, grade=140, fino=3)]),
    'degraus': dict(arquivo='degraus.usdz', grade=200, capim=.27, pedras=[
        P('degrau_0', (-.325, -.032, .104), 6.2, 3600, 1024, fino=2), P('degrau_1', (.02, -.012, .131), 3.6, 3000, 1024, fino=2), P('degrau_2', (.345, .005, .129), 5.4, 3800, 1024, fino=2),
        P('degrau_3', (-.015, .013, -.231), 5.2, 3000, 1024, fino=2), P('degrau_4', (-.362, -.052, -.211), 3.0, 2000, 512, fino=2), P('degrau_5', (.33, -.007, -.208), 2.8, 2000, 512, fino=2)]),
    'soltas': dict(arquivo='soltas.glb', grade=200, pedras=[
        P('solta_0', (-.374, .605, -.01), 4.2, 3000, 1024), P('solta_1', (.286, .258, -.068), 5.0, 3400, 1024), P('solta_2', (.467, -.289, -.053), 3.6, 2800, 1024),
        P('solta_3', (-.522, -.013, 0), 1.7, 1800, 512), P('solta_4', (-.369, -.408, -.09), 2.8, 1800, 512), P('solta_5', (.505, .686, 0), 2.0, 1900, 512),
        P('solta_6', (-.203, -.032, -.087), 1.6, 1300, 512), P('solta_7', (.5, -.726, -.106), 2.2, 1500, 512), P('solta_8', (-.417, -.793, -.106), 2.1, 1500, 512),
        P('solta_9', (-.279, .32, -.106), 1.2, 900, 512), P('solta_10', (.125, .833, -.096), 1.5, 1100, 512),
        P('solta_11', (.111, .524, -.091), 1.1, 900, 512), P('solta_12', (.115, -.165, -.077), 1.2, 1000, 512)]),
}
