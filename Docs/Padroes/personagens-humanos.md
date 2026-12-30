# Personagens humanos: padrão de implementação

Leia antes de criar qualquer pessoa nova (morador, vendedor, viajante, inimigo humano) ou uma peça para ela: rosto, cabelo, roupa, sapato, chapéu, adorno.

## Regras
Decisão oficial do dono, 30/12/2026. Vale para **todos os humanos** criados desde então.

1. Parta de um dos dois corpos base: `base_mulher` ou `base_homem`. Não gere corpo novo no Meshy, no Tripo nem à mão.
2. Não mude o esqueleto do corpo base: são os 463 ossos da Anahí sem os do cabelo dela (82 de músculo, 196 de rosto, 2 olhos, torções, meias juntas e 27 encaixes).
3. Faça cada coisa como peça separada: rosto, cabelo, blusa, calça, sapato, luva, chapéu, adorno. Nada fundido no corpo nem pintado na pele.
4. Encaixe com perfeição: a peça nasce sobre o corpo base na pose de repouso, com os pesos dele, e diz que pele cobre (`cobre`, `mascara`).
5. O corpo base não tem rosto nem cor. Os dois são de cada pessoa: rosto próprio em `VillagerLook.Face`, tom de pele em `VillagerLook.Skin`.
6. Ninguém do vale fica sem rosto ou sem cor: `HumanBaseTests` falha se alguém de `Villagers.All` estiver assim.
7. Não aumente nem estique o corpo base para fazer outra pessoa. Criança, idoso e outros portes estão "Em aberto".
8. Os moradores feitos antes, de uma peça só, ficam como estão até o dono pedir.
9. Kaya e Anahí continuam sendo os heróis, com a ficha deles: [herois-e-roupas](herois-e-roupas.md). O corpo base não os substitui.

## Como funciona

### Os dois corpos
| | `base_mulher` | `base_homem` |
|---|---|---|
| Altura | 1,716 m | 1,708 m |
| Forma, zonas e recuo da pele | os da Anahí | os do Kaya |
| Guarda-roupa que já serve | o da Anahí | o do Kaya |
| Cabeça | sem rosto, com orelhas, peça à parte | a mesma malha e a mesma UV, nas proporções dele |

- A mesma cabeça nos dois faz um rosto, uma barba ou um brinco servir de ponto de partida para o outro.
- Arquivos em `Resources/Models/Skinned/Moradores`: `<base>.fbx`, `<base>_rig.json` (ossos, zonas, peças, músculos: o formato dos heróis), `<base>_juntas.json` e `<base>_mao.json` (dedos, pernas e punho: o formato dos moradores) e quatro texturas `_cor`.
- As texturas são neutras, em tom 0,86: só o desenho da pele. `HumanBase` multiplica pela cor da pessoa e já desconta esse tom, então a cor pedida é a que aparece na luz.
- Níveis de distância: 206 mil triângulos no corpo e 21 mil na cabeça a mais de 42% da altura da tela; depois 45 mil, 12 mil e 3,5 mil. Corpo e cabeça são reduzidos juntos, para o pescoço não abrir.
- A roupa de baixo são peças (`baixo_cima`, `baixo_baixo`), sempre postas. `KayaRig` as esconde sob blusa e calça.

### No código
- `VillagerDefinition.Look` é um `VillagerLook`: corpo, pele, rosto e uma lista de `VillagerGarment` (conjunto, peça, tinta). Nulo quer dizer morador antigo, de uma peça só.
- `VillagerActor.Build` lê o corpo; `HumanBase` pinta, veste, põe o rosto e monta os níveis de distância; `KayaRig` move torções, meias juntas e músculos e esconde a pele sob a roupa, igual nos heróis.
- `HeroModel.Woman` e `HeroModel.Man` são os corpos base para o `KayaRig`. Não estão em `HeroModel.All`, que é só dos jogáveis. `HeroModel.Wardrobe` diz de qual herói é a roupa que também serve.
- `KayaRig.Hang` procura primeiro a peça feita para a base (`<base>_<conjunto>.fbx` com JSON do mesmo nome) e depois a do herói. `KayaRig.HangBasic` pega a roupa básica do arquivo do herói.
- Os movimentos são os mesmos 15 de todos os moradores (`clipes_moradores.fbx`), com dedos e pés resolvidos por `VillagerJoints`.
- As clavículas dos corpos base descem 18° do pescoço ao ombro, como nos heróis; nos corpos antigos são retas. `VillagerActor.Shouldered` guarda a linha esculpida de cada um: sem isso eles encolhem os ombros.
- A sola da peça (`sola`) levanta o corpo; ela entra na conta do pé em `VillagerActor`.

## Receitas

### Criar uma pessoa
1. Escolha `VillagerLook.Woman` ou `VillagerLook.Man`.
2. Faça o rosto dela (receita abaixo) e o cabelo.
3. Escolha as roupas entre as que existem ou faça as dela.
4. Escreva o `VillagerDefinition` em `Villagers.All` com `look:` preenchido. O campo do corpo recebe o mesmo nome do corpo base.
   ```
   look: new VillagerLook(VillagerLook.Woman, new[] { .62f, .41f, .29f }, "rosto_dela",
       new[] { new VillagerGarment("cabelo_dela", "cabelo_dela"), new VillagerGarment(null, "camisa_de_linho", new[] { .8f, .5f, .4f }) })
   ```
5. Siga o resto de "Acrescentar um morador" em [moradores-dialogos-e-missoes](moradores-dialogos-e-missoes.md) a partir do dia e das falas.

### Fazer um rosto
1. Abra o blend do corpo em `Builds/corpobase`, que o `refaz.sh` cria (nome terminado em "_pronto"), e trabalhe sobre `Mulher_Cabeca` ou `Homem_Cabeca`. **Não mexa no anel do pescoço nem na UV**: é por eles que a cabeça casa com o corpo.
2. Exporte só a cabeça com a armadura, os níveis com final `_lod1`, `_lod2`, `_lod3`, para `<rosto>.fbx` na mesma pasta. Use as opções de exportação de `cb30_exporta.py`.
3. Ela precisa das sete formas e da ficha `<rosto>_rosto.json` que `VillagerFace` lê; `Tools/Moradores/mor_rosto_vivo.py` mostra como se fazem. Boca em descanso é fechada.
4. A textura `<rosto>_cor.png` já leva o tom de pele da pessoa. Confira a emenda do pescoço com a cor de `VillagerLook.Skin`.

### Fazer uma peça de roupa, sapato, chapéu, cabelo ou adorno
1. Modele sobre o corpo base na pose de repouso. `peca_de_pele` em `Tools/CorpoBase/cb_util.py` tira da própria pele uma peça justa, já com os pesos.
2. Peça solta segue o encaixe (`Encaixe_Cabeca`, `Encaixe_OrelhaE`...): dê a ela peso 1 no osso do encaixe.
3. Exporte `<base>_<conjunto>.fbx` e um JSON com `pecas`, no formato dos conjuntos dos heróis. `lugar` é um de `cabeca`, `tronco`, `pernas`, `maos`, `pes`, `cabelo`. Uma peça por lugar; adorno usa um lugar novo só dele.
4. Meça a pele coberta (`cobre`, `mascara`), como `cb30_exporta.py` faz com a roupa de baixo.
5. Confira com `-zxcorpobase -zxparte roupa`.

### Experimentar no jogo
F8, `base mulher` ou `base homem` põe o corpo à frente do herói; `base homem vaqueiro` o veste; `base` retira todos. Serve no Vale dos Pomares, perto de um povoado. Não fica salvo.

### Refazer os corpos
Rode `Tools/CorpoBase/refaz.sh` no bash. `cb10_mulher.py` tira o corpo da Anahí e limpa o rosto, `cb20_homem.py` tira o do Kaya e leva a ele a cabeça, os músculos e os ossos do rosto, `cb30_exporta.py` faz roupa de baixo, níveis, texturas e fichas. Depende de `Builds/anahi` e `Builds/kaya`.

## Não faça
- Corpo e roupa numa casca só, como `chiquinha` e `boiadeiro`: é o caminho antigo.
- Ponto de roupa preso a osso de músculo sem precisar: pano solto segue o osso do membro.
- Salto alto em morador: `HumanBase` recusa, porque os pés deles pisam retos.
- `Nook` (trocar de roupa à noite) em quem está num corpo base: ainda não existe.
- Pôr um corpo base sem rosto como gente do vale. `BaseTrial` é só para experimentar.

## Conferir
- `HumanBaseTests`: ossos, avatar, níveis, emenda do pescoço, roupas, cor e músculos.
- Mexeu em `KayaRig`: também `KayaTests`, `KayaOutfitTests`, `KayaExtremesTests`, `HairstyleSwitchTests` e `HairChainTests`, porque os heróis usam o mesmo código.
- Captura [`-zxcorpobase`](capturas/zxcorpobase.md). Olhe pescoço, axila, virilha, joelho e a barra das roupas.

## Em aberto
- Criança, idoso, gordo, muito alto: não há corpo base para eles. Pergunte ao dono antes de criar.
- Nenhuma pessoa foi feita ainda nos corpos base: o caminho do rosto próprio está escrito, mas não foi provado com um rosto de verdade. Os 196 ossos de rosto existem e ainda não são movidos nos moradores.
- Cabelo comprido com movimento (`HairChains`) só funciona nos heróis.
- As quantidades de triângulos e a roupa de baixo foram escolha da IA, ainda não comentada pelo dono.
