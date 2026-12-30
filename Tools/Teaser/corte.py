"""O corte do teaser: a trilha e a montagem leem daqui, para cada batida cair no plano certo. 120 batidas por minuto: meio segundo, 12 quadros."""
FPS, B = 24, .5
OPEN, CARD, NAME, VALE, MOON, TROLL, ROAR, ACT, HUSH, LAST, LOGO, STING, END = 0, 14, 17, 20, 32, 36, 38, 41, 57, 61, 69, 75.5, 78
# gamma, contrast, saturation
DIA, TARDE, SANGUE, NOITE, GRUTA, AGUA = (1.10, 1.10, 1.04), (1.26, 1.12, 1.08), (1.55, 1.17, .98), (1.50, 1.10, 1.02), (.98, 1.10, .86), (1.05, 1.14, 1.05)
# start, length, what, from (s of the take), grade
CUTS = [
    (0, 2, 'ruina', .8, SANGUE), (2, 2, 'levante', 1.5, SANGUE), (4, 1.5, 'olhos', .4, SANGUE), (5.5, 1, 'goblins', .6, SANGUE), (6.5, 1.5, 'saque', .2, SANGUE),
    (8, 2, 'costas', 1.7, SANGUE), (10, 1.5, 'investida', .4, SANGUE), (11.5, 1.5, 'choque', .15, SANGUE), (13, 1, '*preto'),
    (CARD, 3, '*claude'), (NAME, 3, '*salceda'),
    (VALE, 3.5, 'vale', .9, TARDE), (23.5, 2.5, 'vento', .6, TARDE), (26, 3, 'nado', .3, AGUA), (29, 3, 'dupla', 1.4, TARDE),
    (MOON, 1.5, '*frase'), (33.5, 1, 'trollolho', 0, GRUTA), (34.5, 1.5, '*frase'), (TROLL, 2, 'trollolho', 1.0, GRUTA), (ROAR, 2.5, 'trollurro', .35, GRUTA), (40.5, .5, '*preto'),
    (41, 1.5, 'salto', .3, TARDE), (42.5, 1, 'correk', .2, TARDE), (43.5, 1, 'bote', .3, TARDE), (44.5, 1.5, 'corte', .2, DIA), (46, 1.5, 'flecha', .15, TARDE),
    (47.5, 1, 'runafogo', .45, TARDE), (48.5, 2, 'bando', 1.9, NOITE), (50.5, 1, 'planador', .27, DIA), (51.5, 1.5, 'montante', .3, TARDE), (53, 1.5, 'corte', 1.48, DIA),
    (54.5, 1, 'olhosa', .5, SANGUE), (55.5, 1.5, 'trollporrete', .35, GRUTA), (HUSH, .5, '*preto'),
    (57.5, 3.5, 'duplafrente', .4, SANGUE),
    (LAST, 1, 'posek', .6, TARDE), (62, 1, 'posea', .5, TARDE), (63, 1, 'posekv', .7, DIA), (64, 1, 'poseav', .3, DIA), (65, 1.5, 'montante', 1.45, TARDE), (66.5, 2.5, 'final', .4, SANGUE),
    (LOGO, 6.5, '*exzel'), (STING, 1.75, 'ferrao', .1, SANGUE), (77.25, .75, '*preto'),
]
# start, end, words
WORDS = [(VALE+.5, 23.4, 'Em Tekoa, nada termina.'), (MOON, 33.5, 'A cada cinco noites,'), (34.5, TROLL, 'a lua devolve o que morreu.'), (HUSH+.9, LAST-.2, 'Mas há alguém que ela não conhece.')]
# The blows that the picture asks for: when, how hard
BLOWS = [(4.5, .5), (13, 1.3), (47.9, .8), (56.08, 1.4), (75.92, 1.2)]
# The game's own sounds, from the takes of the first teaser: when, take, from, length, gain
VOICES = [(12.98, 'combo', 1.95, .7, .7), (38.1, 'trolls', .5, 2.3, 1.1), (47.5, 'brasa', .75, .5, .4), (47.9, 'brasa', 1.5, 1., .5), (56.0, 'pancada', 4.05, .7, 1.), (75.86, 'carga', 2.2, .8, 1.1)]
