# Capturas e testes: padrão de implementação

Leia antes de criar teste, captura ou de dar uma tarefa por pronta.

## Regras
1. Prove no executável: o teste roda no editor e esconde o que só o build mostra (clipe que não mexe osso, shader que ficou de fora).
2. Abra e olhe as imagens da captura; código de saída 0 diz só que as contas fecharam.
3. Conta e tabela se testam em Edit Mode; o que precisa de mundo, física ou osso, em Play Mode; aparência, em captura.
4. Toda captura nova sai com código 1 quando falha, escreve no log o que mediu e aceita `-zxparte` quando tem mais de uma parte.
5. Registre a captura no próprio arquivo, com `BuildCapture.Register`; não acrescente ramo em `BuildCapture`.
6. Rode qualquer captura do herói com Kaya e com Anahí (`-zxheroi anahi`).
7. No máximo 2 janelas do jogo e 5 processos do Unity ao mesmo tempo; captura e Unity em lote não rodam juntos.
8. Ao terminar, apague só as capturas e os builds de prova que você criou.

## Como funciona

### Captura
`Exzel.exe -zxshot <foto.png> -zx<nome>` abre o vale e entrega o caminho da foto à rotina registrada. `BuildCapture.Install` cala teclado, mouse e controle de verdade, então só o que a captura manda mexe no herói.

Marcas que valem com qualquer uma: `-zxheroi`, `-zxroupa`, `-zxsem`, `-zxarma`, `-zxcajado`, `-zxqualidade`. O herói recebe galho e tampa em toda captura com marca `-zx`, menos nas da lista `BuildCapture.Unarmed`.

Ajudantes prontos:
- `BuildCapture.Until(condição, segundos)`: espera sem travar para sempre.
- `PlayerInputReader.ScriptedMove`, `ScriptedSprint`, `ScriptedJump`, `ScriptedAttackPress`, `ScriptedHeavyPress`, `ScriptedSheathePress`, `ScriptedInteractPress`, `ScriptedLook`: movem o herói como um jogador.
- `PlayerMotor.StandAt(lugar, giro)`: põe o herói em um ponto.
- `AtmosphereController.Current.Set(hora, WeatherKind.Clear)`: hora e tempo fixos.
- `GameHud.CaptureWithoutUI`: tira a interface da foto.
- `TriView`: três vistas na mesma imagem (`-zxtri`).
- `AndiraSwarm.Quiet`, `Dormideira.Quiet`: bichos que não atacam em capturas dos outros.

### Testes
- Edit Mode: `Tests/EditMode/<Assunto>Tests.cs`, NUnit puro sobre o domínio.
- Play Mode: `Tests/PlayMode/<Assunto>Tests.cs`. Quem precisa do vale carrega a cena `ValeInicial` em um `[UnitySetUp]` e só se `RegionWorld.Current` for nulo, porque montar o vale é caro. Quem só precisa de herói e chão usa `Prototype`.
- Nome do teste é uma frase em inglês que diz a regra (`ASeedAlwaysMakesTheSameScarecrow`).

## Receitas

### Captura nova
1. Crie `Runtime/Gameplay/<Assunto>Capture.cs`, `internal static class`, com `<summary>` que lista as fotos e o que faz sair com 1.
2. Registre: método com `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]` que chama `BuildCapture.Register("-zxassunto", Sequence)`.
3. Na rotina, espere o mundo, confira `RegionWorld.Current` e saia com 1 se ele faltar.
4. Fixe hora, tempo e `Time.captureFramerate` (30 ou 60), para o resultado não depender da máquina.
5. Fotografe com `ScreenCapture.CaptureScreenshot`, nomes `<foto>-<parte>-NN.png`, e espere dois quadros.
6. Meça, some as falhas, escreva uma linha por conferência no log.
7. Desfaça `Time.captureFramerate` e `ScriptedMove`; termine com `Application.Quit(faults == 0 ? 0 : 1)`.
8. Se o herói deve começar de mãos vazias, ponha a marca em `BuildCapture.Unarmed`.
9. Escreva o manual dela em `Docs/Padroes/capturas/<marca>.md` (o que salva, o que a faz sair com 1, as partes, o script que refaz a arte) e ponha a marca na tabela do `AGENTS.md`. Não descreva a captura no `AGENTS.md`: ele é lido em toda sessão.

Exemplo inteiro e curto para imitar: `CurtainCapture`.

### Só ver um lugar
Não crie captura: use `-zxponto roteiro.txt` (`PlacesCapture`), com as ordens descritas em [zxponto](capturas/zxponto.md).

### Rodar
Build de prova em pasta própria, que não derruba o jogo aberto:
```
bash Tools/Build/gera.sh
```
Testes:
```
"C:\Program Files\Unity\Hub\Editor\6000.6.4f1\Editor\Unity.exe" -batchmode -projectPath "D:\19 - Zeldexile\Zeldexile" -runTests -testPlatform PlayMode -testFilter Zeldexile.Tests.RegionWorldTests -testResults "D:\19 - Zeldexile\Zeldexile\Logs\testes.xml" -logFile "D:\19 - Zeldexile\Zeldexile\Logs\testes.log"
```
Para o domínio, `-testPlatform EditMode`. Vários de uma vez: nomes separados por `;` em `-testFilter`. Com `-runTests` não use `-quit`: o Unity fecharia antes de testar.

## Não faça
- Não use `UnityEngine.Input` nem tecla simulada do sistema em captura: os aparelhos estão calados. Use os `Scripted*`.
- Não espere por tempo fixo algo que pode não acontecer: use `BuildCapture.Until` e confira depois.
- Não afrouxe o limite de um teste ou captura para ele passar; ache a causa.
- Não grave na jornada do jogador: captura de salvamento usa `<foto>-jornada`.

## Conferir
O log (`-logFile`) traz as linhas da captura; o código de saída é 0; as imagens foram abertas e olhadas, de perto e à distância de jogo.

## Em aberto
- `BuildCapture.cs` ainda guarda as capturas antigas (`-zxwalk`, `-zxduel`, `-zxsky`) em uma escolha encadeada. O jeito novo é um arquivo por assunto com `Register`; as antigas não precisam ser movidas.
- O prefixo no log varia (`ZXCORTINA`, `[troll]`, `Caminhada:`). Use um só por captura, com o nome dela.
