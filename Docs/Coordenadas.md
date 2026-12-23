# Coordenadas do mundo

Todo lugar do Exzel é escrito como **X, Y, Z, H**, em metros, a partir do **marco zero**: o meio da Ponte Central do Vale dos Pomares. Os eixos e o sentido do H são os mesmos do **FiveM**. O mapa cresce em volta desse ponto, para todos os lados, e o marco nunca muda de lugar.

| Eixo | O que é | Cresce para |
| --- | --- | --- |
| X | Leste/oeste | Leste (oeste é negativo) |
| Y | Norte/sul | Norte (sul é negativo) |
| Z | Altitude | Cima. O piso da ponte fica em **100** |
| H | Direção para onde o personagem ou objeto está virado | 0 a 360 no sentido anti-horário: 0 norte, 90 oeste, 180 sul, 270 leste |

Escreva `10,15,108,35` (x,y,z,h), `10,15,108` (x,y,z) ou `10,15` (x,y, apoiado na superfície). O separador decimal é o ponto. Também valem espaços e `vector3(...)`/`vector4(...)`.

Marco zero: `0, 0, 100`. O Vale dos Pomares vai de X -480 a 520 e de Y -540 a 460.

## No jogo: F8

F8 abre o console de desenvolvedor (F8 ou Esc fecha). O jogo continua rodando atrás dele, mas o teclado fica só para o console.

| Comando | Efeito |
| --- | --- |
| `ajuda` | Lista os comandos |
| `cds` | Mostra as coordenadas do herói, medidas na sola do pé, e copia para a área de transferência |
| `tp x,y,z,h` | Leva o herói até lá. Sem z, para na superfície; h é opcional |
| `nc` | Câmera livre: o herói some (nada o vê nem o fere) e você voa pelo mapa, atravessando objetos. WASD voa para onde você olha, Espaço sobe, Ctrl desce, Shift acelera (14 → 70 m/s). `cds` e `tp` valem para a câmera. `nc` de novo devolve o herói à superfície abaixo dela |
| `limpar` | Limpa a tela |

As setas ↑ e ↓ repetem comandos. Para criar um comando, acrescente uma linha em `Commands`, em `DevConsole.cs`.

## No código

- `WorldCoords` (`Scripts/Domain/Regions/WorldCoords.cs`) é o único lugar que liga essas coordenadas aos eixos da Unity (X leste, Y cima, Z norte) e o H ao giro da Unity, que é horário (`EngineYaw`). As constantes estão congeladas, e `RegionTests` falha se a ponte sair do marco.
- `Cds.TryParse` lê o texto; `RegionWorld.TryPlace` devolve o ponto na Unity, na superfície quando não há altitude.
- Nos arquivos do vale (`vale_inicial.json`, `ValleySites`), as posições são U (leste) e V (norte) a partir do canto sudoeste: **U = X + 480** e **V = Y + 540**.
- Uma região nova declara `originX` (leste) e `originZ` (norte) em metros da Unity, múltiplos de 200 e negativos quando ficar a oeste ou ao sul do vale.
- Antes de criar terras abaixo da altitude 43, ajuste `PlayerMotor`: hoje ele trata o que fica abaixo disso (Y -30 na Unity) como queda no vazio e devolve o herói ao início.
