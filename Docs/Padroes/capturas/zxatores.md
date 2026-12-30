# `-zxatores`: como os moradores atuam, e a bancada do rosto

Para julgar **como** os moradores atuam (juntas, passos, boca, olhos, peças na mão), rode com `-zxatores -zxquem matinta,jorge`: o jogo salva folhas de quadros seguidos
vistas por uma câmera própria e uma tabela com os ossos de cada quadro. Sem `-zxquem`, são os cinco do acampamento inicial. `-zxparte` roda só `corpo` (a volta inteira), `trabalho` (16 s de três
lados), `malha` (a pele e as peças de cada pose, para medir), `boca` (o rosto no mesmo ciclo), `olhos` (o herói dá a volta; duas piscadas), `fala`, `anda` (levanta, anda, vira, assenta), `cama` (dormindo), `noite` (Jorge e Cosme: a troca de roupa atrás da cortina,
sentados na cama, deitar e a manhã; falha se a roupa não for a da hora) ou `hora` (à distância de jogo, de manhã, à tarde, à noite e na chuva). Depois `python Tools/Moradores/atores_mede.py <pasta> <nomes>` diz se algo atravessa o corpo, se uma junta dobra ao contrário,
se há estalo ou se o pé escorrega. Quem mexer em peso, osso ou roupa de morador abre também a folha `olhos`: é virando a cabeça que aparece queixo ou lábio preso ao osso errado.
A parte `anda` grava também a pele a cada 15 quadros (`<nome>-passo-<id>-<trecho>-NN.bin`) e a `cama` a de quem dorme (`<nome>-deitado-<id>.bin`): `python Tools/Moradores/panos_mede.py <pasta> matinta carmem`
diz se a perna fura a saia no caminho. A coluna `folga` da tabela é a distância entre a mão e o que ela devia segurar.
Para mexer no rosto desses cinco sem gerar o jogo, use a bancada `bash Tools/Moradores/retrato/retrato.sh <nome> volta expressao perto` (escultura e pintura
em `Tools/Moradores/feicoes/<nome>.py`, consertos do corpo em `reparos/<nome>.py`); depois gere e olhe também no executável.
