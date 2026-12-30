# `-zxarvores`: árvores e flora

Para as árvores (27 espécies), rode com `-zxarvores`: o jogo salva cada espécie, os níveis de detalhe lado a lado, a troca a 45 e a 150 m e o vale de dia,
à tarde e à noite, e anota no log a tabela `ZXARVORES` (triângulos por nível e altura). `-zxparte flora` salva só as espécies da flora e as modeladas
(`<nome>-flora-<grupo>`, `-flora-niveis-<modelo>`, `-flora-troca45|150-<modelo>`, closes e tarde). As modeladas (14 espécies, a partir dos modelos do dono em `Art/Arvores`) se refazem com `bash Tools/Arvores/modelos/refaz.sh`. As texturas de flor e de palmeira se refazem com
`python Tools/Arvores/pintar_flora.py`; quem mudar o plantio repinta o mapa (`python Tools/Mapa/pintar_mapa.py vale_inicial`).
