# Salvamento

O jogo guarda uma jornada por vez, sozinho. No menu de abertura, **Continuar** volta ao ponto em que ela parou;
**Novo jogo** pergunta antes, abre a escolha entre Kaya e Anahí e só então deixa a jornada antiga em uma cópia: desistir da escolha não mexe nela.

## Quando salva

- A cada 2 min e meio, em um momento calmo (nenhum inimigo atento a menos de 30 m; depois de 5 min salva mesmo assim).
- Logo depois de abrir um baú, avançar uma missão, usar a panela ou a estátua e acordar.
- Ao trocar de janela e ao fechar o jogo.
- Quando o jogador pede: bolsa (Tab) → **Salvar** ou **Salvar e sair**; ou `salvar` no console (F8), que mostra onde está o arquivo.

O aviso "Jogo salvo" aparece uma vez, embaixo do relógio. O disco é escrito fora do quadro.

## O que guarda

| Parte | O quê |
|---|---|
| Herói | Quem foi escolhido, Kaya ou Anahí (`hero.body`; sem o campo, é o Kaya), lugar e direção, vida, mana, frascos, solares, guizos, orbes, flechas, armas (desgaste, raridade e modificadores), os itens únicos que já apareceram (`uniques`), o que está em cada mão (`weapon`, `shield` ou `second`), roupas, materiais, comida, efeito ativo, criaturas derrotadas |
| Mundo | Dia, hora, previsão do tempo, baús abertos, guizos achados, frutas e lenha colhidas, criaturas caídas, itens no chão |
| Moradores | Quem já conheceu o herói, quem o esqueceu, missões aceitas e concluídas e o andamento de cada uma |

Não guarda portas abertas, recarga das runas nem uma luta em andamento. Teclas e habilidades já eram guardadas à parte.

**Lua de Sangue** (dia 5, 10, 15…, à meia-noite): criaturas, frutas e lenha voltam. Baús e guizos são de uma vez só.

## Onde fica

`%USERPROFILE%\AppData\LocalLow\Exzel\Exzel\`

| Arquivo | Para quê |
|---|---|
| `jornada.json` | A jornada de agora |
| `jornada-anterior.json` | A gravação antes dela; se a primeira estiver estragada, o jogo abre esta e avisa no menu |
| `jornadas-antigas\` | As últimas jornadas trocadas por um Novo jogo |

O editor usa a subpasta `Editor`, e cada captura a sua (`<foto>-jornada`): testar nunca mexe na jornada do jogador.
Só sessões abertas pelo menu gravam; `-vale`, `-ilha` e as capturas não.

## Para quem mexe no código

- `Domain/Journey.cs` é o formato; `Gameplay/JourneyFile.cs` escreve e lê; `Gameplay/JourneyKeeper.cs` junta, devolve e decide a hora.
- A gravação vai para um rascunho e só então troca de lugar com a anterior: faltar luz no meio não perde a jornada.
- Tudo é guardado **pelo nome** (id do item, nome do efeito), nunca pela posição na lista. **Não renomeie ids** de armas,
  roupas, materiais, missões ou moradores: quem já joga perderia essas coisas. Id desconhecido é ignorado, sem erro.
- Campo novo pode entrar sem mudar `JourneyData.CurrentVersion`: jornadas antigas o recebem vazio (a segunda arma, `second`,
  entrou assim em 22/12/2026). Mude a versão só quando o
  sentido de um campo mudar, e converta as antigas. Jornada de versão mais nova que o jogo não é aberta nem apagada.
- Item único é guardado só pelo id: os valores vêm de `Domain/Uniques.cs`. As raridades antigas (`Enchanted`, `Legendary` e `Common` com
  um atributo) são convertidas ao abrir, em `SavedTraits.Back`.
- Baús, criaturas e itens no chão são achados pelo lugar, em coordenadas do mapa ([Coordenadas](Coordenadas.md)).

Para conferir: `Exzel.exe -zxshot <pasta>\m.png -zxsalvar -zxparte guardar` e, em seguida, o mesmo com `-zxparte voltar`.
