# Exzel — Documento de Design (v0.2)

> "Exzel" é o nome do jogo (o nome de trabalho era "Zeldexile", que continua nas pastas e no código). Universo, nomes, arte, música e UI são próprios.
> **Padrão de design: tudo neste jogo segue a Bíblia de Design no formato de *Breath of the Wild***
> (documento vivo: [claude.ai/code/artifact/a37f7bd0-7e67-4e64-8dee-852e05bb0b9a](https://claude.ai/code/artifact/a37f7bd0-7e67-4e64-8dee-852e05bb0b9a);
> cópia em [Docs/Biblia-de-Design.md](Biblia-de-Design.md) quando exportada).
> Copiamos o que o jogo de referência **faz**, nunca a **cara** dele (nada de nomes, arte, ícones, UI ou mapas dele).
> **História, herói, vilão e mundo:** [Lore.md](Lore.md).

## 1. Gancho central

**O mundo tem uma física e uma química únicas, e tudo que o jogador faz passa por elas.**

Toda ferramenta é dada no início e nunca é substituída: a profundidade vem de combinar as ferramentas com o
mundo (gameplay multiplicativo). Um projétil de fogo acende grama, a grama cria uma corrente de ar, a corrente
leva o planador ao topo da mesa. A mesma regra vale para inimigos, armas, clima e comida.

## 2. Pilares (da Bíblia)

1. **Gameplay multiplicativo**: poucas ferramentas genéricas que combinam entre si; o jogador inventa a solução.
2. **Mundo físico e químico**: todo objeto tem material e estado; elementos (fogo, gelo, raio, vento, água) mudam
   materiais; as regras valem igual para jogador, inimigos e cenário.
3. **Liberdade de exploração**: o mapa inteiro abre após a área inicial; curiosidade é recompensada, nunca bloqueada.

Princípios derivados: escassez cria decisão (armas quebram, stamina acaba, clima pune); descoberta sem tutorial;
silêncio como padrão; mesma regra para todos.

**Proibido (rejeição automática):** classes, nível de personagem, XP, árvore de talentos, armas indestrutíveis (além da âncora), cura comprável, muro invisível, marcador de quest
para lugar não visto, puzzle com solução única, regra que vale só para o jogador.

## 3. Jogador

| Sistema | Regra | Valores |
|---|---|---|
| Vida | Medida em pontos no orbe vermelho da barra; +4 de vida máxima por 4 Orbes Espirituais; vida temporária (dourada) de comida | 40 → 108 pontos |
| Escudo de energia | Camada sobre a vida que leva o golpe primeiro (depois da vida temporária); volta sozinho. Só vem de itens e passivas | 0 pontos de base, e por enquanto nenhum item dá; quando houver, recarrega em 2,5 s após 4 s sem levar dano |
| Mana | Orbe azul; paga as runas; volta sozinha | 40 pontos; 2/s; Brasa 8, Geada 10, Faísca 14, Lufada 6 |
| Itens no chão | Só entram na bolsa com F, nunca sozinhos | Armas e roupas a até 2,4 m; materiais a até 1,8 m, todos de uma vez; com várias coisas ao alcance, F serve a mais próxima |
| Frascos | Vida (Q) e mana (E), 3 cargas cada; um gole devolve aos poucos | Vida 60 % em 1,5 s; mana 70 % em 1,5 s; +½ carga por inimigo derrotado; estátua, panela e renascer enchem |
| Teclas de habilidade | 6 teclas remapeáveis na tela Habilidades (K); cada habilidade fica em uma tecla só | Padrão: esquerdo golpe pesado, direito golpe/mirar, 1–4 runas |
| Stamina | Roda de 1000 unidades; Vessels de 200 (4 orbes); 3 rodas no máximo; zerar exaure até encher | Corrida 132/s, escalada 114/s (lateral 50 %), salto de escalada 180, nado 156/s, dash 240, planador 30/s, mira aérea 300/s; regen 50/s após 0,5 s; exausto, só anda até a roda encher |
| Movimento | Andar 1,6 m/s (ritmo do clipe de caminhada), correr 7 m/s, controle no ar 4 m/s, escalar 2 m/s, nadar 2,4 m/s | Chuva: escalada +20 % e escorregões |
| Mergulho | Ctrl na superfície; nada para onde a câmera olha a 3,3 m/s (5,8 m/s com Shift, 60/s de stamina); prende o ar em vez de gastar stamina | 80 s de ar, volta em 3 s na superfície; sem ar, 4 de vida a cada 1,5 s |
| Queda | Sem dano até 6 m; 1 coração até 12 m; +1 por 3 m; morte a 30 m; planador aberto ou água funda anulam | |
| Dano recebido | `max(1, ataque − defesa)`; fogo, raio, queda e clima ignoram defesa | |
| Dano causado | ataque da arma × multiplicador × bônus Potente; furtivo ×8, congelado ×3, último golpe ×2, crítico ×1,5 | Chance de crítico só vem dos itens |
| Inventário | Tecla I: uma placa com o herói e a soma dos atributos, outra com os espaços na forma do corpo (duas mãos, elmo, peitoral, luvas, calça, botas e o arco nas costas) sobre a mochila de 12 × 5; o cartão de cada item mostra a diferença para o equipado | Clique equipa ou guarda, arrastar leva ao espaço, Shift + clique põe na segunda mão, direito larga no chão, C melhora a raridade, arrastar o herói gira |
| Duas mãos | Segunda mão: um escudo ou outra arma, só se **as duas forem de uma mão**. Lança e arma de duas mãos ocupam as duas; o que não couber volta para a mochila. Com duas armas, cada corte acerta de novo 0,1 s depois com 50% do dano da segunda, e não há guarda | Escudo = defesa, segunda arma = dano |

## 4. Travessia

Escalar qualquer superfície íngreme, planar de qualquer altura (correntes de ar quente sobem), nadar, esquivar.
**Trava de mira** (R, roda do mouse ou LB): um toque trava no inimigo visível mais próximo do centro da tela até 22 m (28 m se ele já
persegue o herói), com preferência pelos que já o notaram, e outro toque solta. Uma seta âmbar cai sobre ele; a câmera o acompanha e o herói anda em volta sem lhe dar as costas,
menos quando corre. Mouse ou analógico direito para o lado passa ao inimigo daquele lado. Quem cai passa a trava ao próximo que esteja lutando a até 14 m. Ela se perde a mais de 34 m,
depois de 2,5 s sem linha de visão, ao escalar, planar e nadar, ou quando o herói renasce em outro lugar. Travado ele não escala parede, e
criatura nenhuma serve de parede. Quem está grudado nele (geleca) não vira alvo novo nem faz o corpo girar. Segurar o botão ergue o escudo e trava só enquanto segura. O arco puxado
já abre mirando o peito do alvo e depois fica livre; enquanto ele está puxado a trava não troca de dono. Sem inimigo por perto, o botão leva a câmera para trás do herói.
Esquiva no fim do telegrafo do inimigo = esquiva perfeita, câmera lenta e **Rajada** (ataques 3× mais rápidos).

## 5. Química do mundo

| Superfície | Fogo | Gelo | Raio | Vento |
|---|---|---|---|---|
| Grama | Queima, espalha e gera corrente de ar | — | — | Espalha fogo próximo |
| Grama queimando | — | Apaga | — | Espalha mais rápido |
| Água | — | Pilar de gelo (3 ativos no máximo, derrete) | Eletrifica (dano em quem está na água) | — |
| Gelo | Derrete | — | — | — |
| Metal | Aquece | — | Conduz para metais vizinhos (raio salta 3×) e ativa mecanismos | — |
| Criaturas | Queimam (1/4 por 0,5 s) | Congelam 1,2 s; próximo golpe ×3 | Paralisam 2 s e soltam a arma | Empurradas |

## 6. Runas (ferramentas permanentes, todas no início)

Brasa (fogo), Geada (gelo), Faísca (raio, salta por 3 metais), Lufada (vento). Dano em pontos de vida, recarga
de 1 a 2 s. Nenhuma runa nova surge no meio do jogo.

## 7. Armas, arcos e escudos

- Classes: uma mão (combo 4, Rajada 7), duas mãos (×1,5 ataque, combo 3, Rajada 4), lança (×0,7 ataque, ×1,3
  durabilidade, combo 5, Rajada 9), arco, escudo.
- Curva (uma mão): tier 0 a 5 = ataque 4/10/18/26/36/45, durabilidade 8/20/26/32/40/50. Vidro: 48/12.
  Âncora: Espada lendária 28 (56 contra corrupção), 40 de energia, recarrega em 8 min. Escudo lendário 80/600.
- Cada golpe que acerta consome 1 de durabilidade; o último golpe causa dano dobrado; arremesso quebra a arma
  (dano dobrado se estava gasta). Escudo bloqueia até sua guarda; defesa perfeita (pular com o escudo erguido)
  não gasta nada e atordoa.
- Modificadores só em armas do mundo (nunca de loja), a partir de 120 pontos de escala: Ataque+, Durabilidade+,
  Crítico, Arremesso longo, Tiro rápido, Tiro triplo, Guarda+.
- Bolsas: armas 6 → 16, arcos 4 → 10, escudos 3 → 14; 170 guizos para o máximo.

## 8. Inimigos

Famílias: Goblin do Mato (a primeira criatura do jogo, no Vale de entrada), Bugio Ruivo (o vigia do bosque), Geleca do Aguapé (o slime das margens, só de dia), Andirá-lume (o morcego em bando, só no escuro), Mapinguari (o chefe escondido na Mesa Norte), Cascudo (grunt), Brutamontes, Lagartão, Vigia (santuários), Juba de Ferro (elite), Gigante, Golem,
Sentinela. Tiers vermelho → azul → negro → prateado com HP ×3 (Goblin do Mato 14/42/120/360; Bugio Ruivo 30/90/270/810; Geleca do Aguapé 9/27/81/243; Cascudo 12/40/130/400; Brutamontes 45/120/300/900;
Juba de Ferro 1500/2250/3000). O tier define a arma carregada (0-1/2/3/4). Percebem por cone de visão e audição
(chuva reduz à metade); dormem à noite (21:00–05:00); deixam cair a arma e partes fixas.
**Goblin do Mato**: ronda perto de casa, pula e provoca por cerca de 1 s ao notar o herói, avisa os outros a até
9 m, alterna golpe de cima e golpe largo (0,6 s de preparo) e fica 0,55 s aberto depois de cada um. Larga a arma, o
ouriço de castanha e, às vezes, a lasca de ferrugem lunar. O corpo vira pó de ferrugem em 3,7 s.
**Geleca do Aguapé**: slime das margens do lago e dos riachos, em grupos de 2 ou 3 a no máximo 4,5 m da água.
Corpo redondo de gel verde-azulado, translúcido, com dois olhos e uma semente lilás de aguapé no miolo; sem ossos,
tudo é esmagar e esticar. Só aparece de dia (06:00–18:00): ao pôr do sol escorre para dentro do chão em 1,5 s (se
estiver em luta, só depois de esquecer o herói) e ao nascer do sol brota de novo em casa. Não dorme nem conta para
a Lua de Sangue antes de amanhecer. Sente o herói a até 9 m, por todos os lados; anda aos pulos (0,72 s cada, só
avança no ar, 2,5 m/s em perseguição); para atacar se achata por 0,7 s e se atira de corpo inteiro (alcance 1,5 m).
Se o salto acerta, ela gruda no herói e suga 1 de vida por segundo até somar 5 (sem armadura e sem
interromper o herói; o corpo dela fica rosado a cada gole); então solta com um pulo para trás e leva 2,6 s para
saltar de novo. Qualquer golpe a derruba antes; o escudo impede o grude e a defesa perfeita a atordoa. É a criatura mais fraca: ataque 2/6/12/22. O tier muda a água (verde do lago, azul
fundo, tinta da noite, prata) e o tamanho (+16% por tier). Estoura em gotas e some em 1,15 s. Larga gota de geleca
e, às vezes, flor de aguapé.
**Bugio Ruivo**: macaco do bosque, em bandos de 2 ou 3 (o terceiro é um tier acima). Anda de quatro, apoiado nos
nós dos dedos, com a cauda erguida. Ao notar o herói fica de pé e ronca por 1,45 s: todas as criaturas a até 25 m
ouvem, de qualquer família (um bando vigia o acampamento de goblins do bosque). De longe (5 a 17 m, com linha
livre) arremessa pinhas em arco, com 0,8 s de preparo: o escudo segura e a defesa perfeita devolve a pinha. De
perto galopa a 4,2 m/s, dá duas braçadas (0,6 s de preparo, alcance 2 m) e recua para voltar a arremessar. Não
carrega arma; ataque 5/12/22/38. Larga pinha de araucária, barba-de-velho e, às vezes, lasca de ferrugem lunar.
**Andirá-lume**: morcego pequeno (0,85 m de asa a asa), roxo, de orelhas enormes, olhos amarelos e uma folha no focinho que brilha azul.
Só ataca em bando, de 10 a 14, e só no escuro: na Lapa da Mãe-d'Água a qualquer hora (dois bandos, dormindo pendurados no teto) e em
cinco lugares do vale entre 18:00 e 06:00 (ao amanhecer vão embora). Notam o herói a 12 m, guincham, juntam-se na frente dele com os olhos
acesos por 1,15 s e mergulham em ondas de 6; cada mordida tem ataque 2. Cada um cai com qualquer golpe. **O escudo segura a onda inteira** como
um golpe só e deixa os 6 tontos ao alcance da espada por 2,4 s (na defesa perfeita, o bando todo, por 3,6 s): um contra-ataque leva
vários. A esquiva também evita. Restando 2, fogem. O bando desfeito dá carga aos frascos e larga âmbar, e só volta na noite seguinte.
**Mapinguari**: chefe secreto do alto da Mesa Norte. Nada o anuncia: nem mapa, nem placa, nem ruína (pedido do dono, para
quem o descobrir). Ciclope de 6 m com elmo, colete, espada e escudo de
pedra; vida 12000, ataque 340, um só tier no mundo. Lento (anda a 2 m/s) e com avisos longos. Nota o herói a 26 m, não
sai do alto da mesa e volta para casa, com a vida cheia, se ele fugir para além de 52 m. Não dorme, não congela e não
é empurrado. Ataca quem aparecer, fraco ou forte
(regra do dono em 22/12/2026). Cada golpe da espada tira **no mínimo 300** de vida, com qualquer armadura; só o escudo
ou a esquiva salvam. Golpes, com o aviso e a força: corte (0,96 s; ×1) e volta do corte (0,70 s; ×0,9),
giro (0,92 s; ×1,1), pancada vertical (1,22 s; ×1,5), estocada (0,94 s; ×1,2), escudada (0,60 s; ×0,8) e pisada (1,02 s;
×0,7, com uma onda no chão até 9 m que se evita pulando). A lâmina só acerta onde ela passa de verdade. De longe
investe com o escudo na frente; apanhando muito, se fecha atrás dele. **Raio**: o olho carrega por 1,4 s com linhas
finas mostrando de onde vai partir; o laser nasce na pupila já dividido em 9 a 12 feixes, que giram em círculo em volta de
um feixe central mais grosso, e o círculo inteiro varre a mesa de um lado para o outro e volta (40° para cada lado, 3 voltas,
6,4 s), com a cabeça acompanhando. Três variações: um círculo, um círculo que abre e fecha, dois que se cruzam. O meio da
varredura acompanha devagar o herói (dano canalizado: 30 de vida por segundo de contato, sem armadura nem escudo). Pedra segura o raio: as rochas
grandes da mesa são abrigo. Na metade da vida fica furioso: 16% mais rápido, mais raios, menos pausa. Defesas perfeitas
e muita pancada o desequilibram até cair sobre um joelho por 4,5 s. Larga um item raro, 4 âmbares e um núcleo ancestral.
**Acampamentos**: os goblins vivem em grupos de 5 ou mais, sempre com pelo menos um arqueiro, em volta de uma
fogueira com abrigos, estacas, totem e alvo. No Vale dos Pomares são três: entrada (5), prado (6) e bosque (7, com 2
arqueiros e um chefe azul). Quem vê o herói avisa o acampamento inteiro; só 2 golpeiam ao mesmo tempo e os outros
rondam. O **Goblin arqueiro** é o branco, com atributos de iniciante (tier vermelho): fica longe, recua quando o herói
chega perto e solta a flecha 0,95 s depois de começar a puxar. O escudo segura a flecha; a defesa perfeita a devolve.
**Lugares do vale**: a Vila dos Pomareiros (praça, taberna e dois casões), mais duas tabernas, dois casões e um paiol
espalhados, todos com porta que abre, andar de cima, cama e panela no fogo; a **Lapa da Mãe-d'Água**, caverna com lago
e toca de goblins; e as **Ruínas dos Sete Sinos**, ocupadas por cinco goblins. Baús premiam quem sobe, desce ou
mergulha. Placas dizem o que há em cada direção e os quadros de recados das tabernas dão pistas; o sino rachado conta
um pedaço da Noite da Rapyta.
**Moradores**: 16 pessoas com rotina de 24 horas (cozinhar, varrer, colher, vender na feira, conversar, dormir na própria
cama), que abrem portas, sobem escadas, se abrigam da chuva e fogem de goblins. F conversa. Oito têm um pedido (uma missão
curta); cinco compram o que o herói junta, e três delas vendem flechas ou roupa. Nas tabernas e no casão da Vó Jurema a cama é paga.
O pedido descreve o lugar com palavras e o jogador marca o mapa; o **diário** (J) guarda o que pediram. Na Lua de Sangue os
contados esquecem o herói; Tico, não. O rosto deles muda: descansam de boca fechada, piscam, olham em volta, sorriem para quem
chega e, na conversa, a câmera chega perto do rosto e cada frase vem com a sua expressão.
**Escala de dificuldade**: cada morte soma pontos (até 10 por família); 60 → azul, 120 → modificadores,
180 → negro, 400 → prateado. **Lua de Sangue** a cada 5 dias à meia-noite: criaturas, frutas e
lenha renascem; baús e guizos são de uma vez só.
**Salvamento**: uma jornada, guardada sozinha e retomada em Continuar no menu ([Salvamento.md](Salvamento.md)).

## 9. Materiais, culinária e economia

Até 5 ingredientes na panela; cura dobra ao cozinhar; um efeito por prato (dois diferentes se anulam); nível 1/2/3
por potência somada (1-2 / 3-4 / 5+; cinco iguais dão o máximo); durações base por efeito + 30 s por ingrediente extra, máx. 30:00; crítico
10 % (garantido na janela da Lua de Sangue 23:30–00:15). Criaturinha + parte de monstro = elixir; comida + parte
de monstro = duvidosa; minério ou madeira = dura como pedra. Efeitos: Robusto, Energizante, Resistente (stamina),
Picante, Gelado, Isolante, Ignífugo, Veloz, Furtivo, Potente, Resistente (defesa). **Não existe cura comprável.**
Solares (a moeda) só compram armadura, flechas, cama e registro de cavalo; armas nunca.

## 9b. Itens e atributos

Todo item tem o **atributo implícito** da sua base (arma, arco, escudo e cada peça de roupa têm o seu). A raridade diz
quantos **modificadores explícitos** ele tem além disso:

| Raridade | Cor | Modificadores explícitos |
|---|---|---|
| Comum | branco | Nenhum: é a base limpa, boa para melhorar |
| Mágico | azul | 1 ou 2: até 1 prefixo e 1 sufixo |
| Raro | amarelo | 4 a 6: até 3 prefixos e 3 sufixos |
| Único | laranja | Fixos, em torno de uma regra própria e com um preço em troca |

**Prefixos**: ataque, vida, defesa, mana, dano de runa, dano de flecha. **Sufixos**: crítico, vida por inimigo derrotado,
recuperação de mana, desgaste mais lento (só da própria arma), velocidade, escalada, nado. Um item não repete modificador.
Só contam com o item equipado. A arma que as criaturas de um mundo endurecido carregam com um bônus (ataque +5, tiro triplo) é
mágica: o bônus ocupa um prefixo.

**Melhoria** (tecla **C** sobre o item, no inventário): Comum → Mágico → Raro, um passo por vez, em qualquer lugar. O item
guarda o que já tinha e ganha o resto por sorteio; não existe rerrola. Raro é o fim do caminho.

| Passo | Custo (nível 0 a 3 do item: tier da arma − 1, ou estrelas da roupa) |
|---|---|
| Comum → Mágico | 2 lascas de ferrugem lunar, +1 por nível |
| Mágico → Raro | 4 lascas, +2 por nível, e 1 âmbar, +1 por nível |

**Únicos** não se criam nem se melhoram. Existe um de cada por jornada: depois que cai, nenhum outro igual aparece. Por isso a
arma única não quebra; gasta, descansa 8 minutos, como a Âncora, e não pode ser arremessada.

| Único | Base | O que faz | O preço |
|---|---|---|---|
| Língua do Boitatá | Espada de cavaleiro | Golpes com arma põem fogo | −20% de ataque |
| Fome do Corpo-Seco | Montante de cavaleiro | +3 de vida por golpe que acerta | −60% de vida do frasco |
| Três-Marias | Arco de cavaleiro | +2 flechas por tiro, sem gastar mais | −40% de dano de flecha |
| Casco do Tatu-canastra | Escudo de cavaleiro | Devolve 60% do golpe que o escudo segura | −8% de velocidade |
| Carapuça do Saci | Capuz do campo | Runas recarregam em 40% menos tempo | −8 de vida máxima |
| Gibão do Vaqueiro Misterioso | Gibão de couro | Até +60% de ataque, quanto menos vida tiver | −5 de defesa |
| Perneira da Mula sem Cabeça | Perneira de couro | 60% menos stamina ao correr; imune a pegar fogo | −50% de recuperação de mana |
| Punhos de Besouro | Luvas de couro | +16 de ataque de mãos vazias | −30% de ataque com arma na mão |
| Rastro do Curupira | Botinas de couro | 80% menos ruído: ouvem o herói de bem mais perto | −6% de velocidade |

**Queda**: qualquer criatura derrotada pode largar um item. A chance é baixa: 8 % no tier vermelho, +3 % por tier e
+17 % em Juba de Ferro, Gigante, Golem e Sentinela; cada morte sem item soma 1 %. Um facho de luz na cor da raridade
marca o item no chão (arma comum não tem facho). Dos itens que caem, no tier vermelho, 2 % são únicos, 12 % raros, 33 % mágicos e
o resto comuns; cada tier soma 1 % aos únicos e 3 % aos raros. Com todos os únicos achados, cai um raro. A arma que a criatura carregava e os materiais continuam caindo à parte.

## 10. Armaduras e acessórios

Cinco peças por conjunto (elmo, peitoral, calça, luvas, botas); defesa por peça 3 → 5 → 8 → 12 → 20 nos 4 níveis de
upgrade (materiais, nas Grandes Fadas), com luvas e botas valendo metade na base; bônus de conjunto com 3 peças quaisquer
dele no nível 2+. Cada conjunto resolve UMA pressão do mundo (frio, calor,
fogo, nado, escalada, furtividade, sentinelas) e tem alternativa por comida e por comportamento. Oito conjuntos
no protótipo: campo, furtivo, penas (frio), deserto (calor), ígneo, águas, escalador, ancestral.

## 11. Clima e sobrevivência

Dia de 24 min reais (1 s = 1 min). Frio abaixo de 0 °C (nível 1) e −10 °C (nível 2); calor acima de 40 °C e
50 °C; 1/4 de coração a cada 5 s (nível 1) ou 2,5 s (nível 2); roupa ou comida do mesmo nível anula. Raios caem
em quem porta metal (aviso de 5 s, 5 corações, ignora armadura). Fogueira anula frio nível 1 por perto.

## 12. Mundo aberto (ilha de protótipo → 5 regiões)

Regra do triângulo em 3 escalas; pontos de interesse nos picos; nunca mais de 60–90 s sem algo novo à vista;
nenhum muro invisível (fronteiras naturais). Provas (santuários) dão 1 Orbe Espiritual; Estátua da Deusa troca
4 orbes por coração ou stamina. Meta de conteúdo: 5 regiões, 80 santuários, 300 guizos, 3 masmorras + fortaleza.

## 13. Direção de arte, áudio e HUD

Low-poly pintado com toon em faixas; paleta por região; silhueta legível a 50 m; código de cor funcional
(metal brilha, madeira opaca, explosivo vermelho, tecnologia ancestral ciano/laranja, tiers de inimigo por cor).
HUD: barra no pé da tela com o orbe de vida (escudo de energia em anel ciano, vida temporária em anel dourado),
frasco de vida, as 6 teclas de habilidade (custo de mana e recarga em cada uma), frasco de mana e orbe de mana;
arma/arco/escudo no canto superior esquerdo, relógio e temperatura no superior direito, roda de stamina ao lado
do personagem, prompts só com ação possível, acima da barra. Música esparsa; o som do mundo guia.

## 13b. Personagem e animação

- **Herói:** Kaya, dezenove anos, pele morena, cabelo castanho-escuro ondulado, olhos âmbar; personagem original no
  espírito da referência. Começa com camisa de linho, calça de algodão e alpercatas, sem acessório e de mãos vazias;
  roupas, joias e armas entram durante a campanha. Modelo, esqueleto e roupas em
  [Personagem-Kaya.md](Personagem-Kaya.md).
- **Equipamento visível:** espada, escudo e arco existem duas vezes no modelo (nas costas e nas mãos);
  `HeroPresenter` mostra uma versão ou outra conforme a bolsa e o estado (espada em punho por 4 s após um
  ataque, com alvo travado ou escudo erguido; escudo no braço ao defender; arco na mão ao mirar). A lâmina
  muda de proporção conforme a classe da arma (uma mão, duas mãos, lança).
- **Animações por ação** (`CharacterAnimator`, procedurais sobre o rig): golpe de uma mão (alterna lateral e
  de cima), golpe pesado de duas mãos, estocada de lança, arremesso, tiro, runa, dano, pegar objeto, defesa
  perfeita, aterrissagem pesada, salto de escalada, dash aquático; posturas mantidas: escudo erguido, mira com
  arco, ajoelhar (panela e estátua); locomoção: parado (olhar ao redor), andar/correr, pulo, escalada,
  planador, nado. Criaturas usam o mesmo animador com o golpe da arma que carregam.

## 14. Forma técnica

- Unity 6 (6000.6.4f1), Built-in RP no protótipo (migrar para URP antes do lançamento), Input System.
- Domínio em C# puro (`Zeldexile.Domain`, sem Unity, testado em EditMode): corações, stamina, armas, inventário,
  inimigos/escala, culinária, armaduras, clima, regras de dano. MonoBehaviours só fazem a ponte.
- Todo efeito elemental passa por um único `ImpactResolver`; golpes corpo a corpo reportam pelo mesmo evento.
- Compilação rápida do domínio fora do Unity: `Tools/DomainCheck` (dotnet build).

## 15. Decisões registradas

| Data | Decisão |
|---|---|
| 16/10/2026 | Projeto novo e independente, em `D:\19 - Zeldexile`. |
| 16/10/2026 | Visão 2.5D em terceira pessoa; Unity 6000.6.4f1 com Built-in RP; personagens low-poly com toon. |
| 16/10/2026 | Regra de arte: polígonos otimizados e arestas chanfradas; modelos do Blender por script. |
| 17/10/2026 | Pesquisa de referência aplicada: toon v2, atmosfera, grama, clima, esquiva perfeita, furtividade. |
| 17/10/2026 | **Adotada a Bíblia de Design no formato de Breath of the Wild como padrão único.** Removidos: raridades, afixos, encaixes/elos, crafting de rerrola e árvore passiva (proibidos pela Bíblia). Entraram: corações e orbes, roda de stamina de 1000, armas com durabilidade e bolsas, inimigos por família/tier com escala de dificuldade e Lua de Sangue, culinária, armaduras por pressão do mundo, calor, queda, escudo/defesa perfeita, arremesso, arco, objetos interativos (panela, estátua, armas no chão). |
| 17/10/2026 | Herói redesenhado (silhueta élfica, túnica azul, equipamento visível nas costas e nas mãos) e animações distintas por ação; a folha de poses (`Logs/preview-poses.png`) mostra todas. |
| 17/10/2026 | Custos de escalada (95/s a 2 m/s) e nado (130/s a 2,4 m/s) calibrados para a ilha atual (Mesa Alta de 26 m e lago continuam fora do alcance de uma roda); a aba "Valores propostos" da Bíblia traz 70/s e 60/s como alvo para o mapa final. |
| 17/10/2026 | Herói jogável refeito a partir da referência de seis poses (`Docs/Personagem-Aventureiro.md`) e ganhou esqueleto de 26 ossos com segmentos rígidos: coluna em dois segmentos, pescoço, mandíbula, clavículas, cotovelos, pulsos, dedos, joelhos, tornozelos, pontas dos pés e bolsa secundária. Pés plantados e altura do quadril vêm das pernas. Ossos de torção, rig facial e falanges ficaram de fora por não terem efeito numa malha rígida low-poly. |
| 17/10/2026 | **Primeira região do mundo aberto: Vale dos Pomares** (1 km², 25 setores de 200 m com ids estáveis). Região descrita em dados (`Resources/World/Regions/vale_inicial.json`) e montada em tempo de execução com sementes fixas; vizinhos futuros se encaixam pelo contrato de borda. Natureza instanciada a partir de modelos do Blender. Ver [Regiao-Vale-Inicial.md](Regiao-Vale-Inicial.md). |
| 17/10/2026 | Herói do Meshy com clipes de captura: caminhada e corrida tocam os clipes do Meshy (`Resources/Models/Skinned/Animacoes`), sincronizados com o chão. Andar passou de 4 para 1,6 m/s, o ritmo do clipe; o controle no ar ficou em 4 m/s para os saltos manterem o alcance. |
| 17/10/2026 | Clipes do Mixamo por papel: começar/parar de andar, curvas, meia-volta, correr, agachado (Ctrl), saltos parado e correndo, escalada, subida da beirada e chute (fecho do combo). O combo "Sword And Shield Slash" virou o **ataque pesado no botão direito** (toque; com arco, segurar mira), com um acerto por golpe do combo e a arma travada até o fim. |
| 19/12/2026 | Lore inicial em [Lore.md](Lore.md). Nomes próprios no lugar dos do jogo de referência: **guizos** (colecionáveis que ampliam as bolsas) e **solares** (moeda). |
| 19/12/2026 | **Jogo brasileiro, referências ao Brasil.** O mundo é **Tekoa**, o vilão é **Metuktire**, o herói é **Kaya**, o rito do vilão é a **Rapyta**, e a Árvore Anciã é uma araucária. A referência e o motivo de cada nome ficam em [Lore.md, seção 12](Lore.md#12-origem-dos-nomes-e-referências-ao-brasil). |
| 19/12/2026 | **Itens com atributos e raridade**, a pedido do dono do projeto: volta atrás na remoção de raridades e afixos de 17/10/2026. Vida inicial 40; escudo de energia sem valor de base; goblins em acampamentos de 5 ou mais com arqueiro branco; tela de equipamento na tecla I. Continuam fora: classes, nível de personagem, XP, árvore de talentos e rerrola. |
| 22/12/2026 | **Moradores**, a pedido do dono: 16 pessoas, conversas, 8 missões, comércio em solares e cama paga. Falas só em texto, com um murmúrio por voz. |
| 21/12/2026 | **O vale ganha lugares de RPG**, a pedido do dono: 3 tabernas de pedra, 4 casões de madeira, 1 paiol, a praça da vila, uma caverna com interior e uma grande ruína de pedras, todos no mapa (M) e nas placas. Vaga-lumes reduzidos a poucos focos. O Lago Espelho foi refeito: até 39 m de fundo, com vida própria e mergulho (Ctrl desce, Espaço sobe). |
| 22/12/2026 | **Kaya refeito do zero**, a pedido do dono: herói novo de 191 ossos e 27 encaixes, com cada roupa em malha própria, pronto para trocar elmo, peitoral, calça, botas, luvas, joias e armas. Começa de mãos vazias, com um galho e uma tampa de panela na mochila. |
| 22/12/2026 | **Raridade refeita**, a pedido do dono: Comum (0 modificadores), Mágico (até 2), Raro (até 6) e Único (fixos), no lugar de Comum/Encantado/Raro/Lendário. O jogador melhora Comum → Mágico → Raro com materiais; Único não se cria nem se melhora. Itens de jornadas antigas passam para a raridade que hoje tem aquele número de modificadores. |
| 22/12/2026 | **Inventário novo**, a pedido do dono: espaços na forma do corpo, luvas e botas como peças próprias (não há cinto), e duas mãos: a segunda aceita escudo ou outra arma, se as duas forem de uma mão. O arco fica nas costas, em espaço próprio. Jornadas antigas abrem; um escudo junto de arma de duas mãos fica na mochila. |
| 22/12/2026 | **Luvas e botas no corpo**, a pedido do dono: as do Couro de vaqueiro, do Traje do campo e do Traje de penas aparecem no Kaya, nos ícones e no chão. Sem botas ele calça as alpercatas; sem luvas, mãos nuas. |
| 22/12/2026 | **Salvamento**, a pedido do dono: a jornada é guardada sozinha e retomada pelo menu. Frutas e lenha colhidas passam a voltar só na Lua de Sangue. |
