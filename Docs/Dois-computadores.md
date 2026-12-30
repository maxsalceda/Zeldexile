# Trabalhar no Exzel em dois computadores

O projeto viaja pelo Google Drive, em `Meu Drive\EXZEL`. Não precisa que o outro computador esteja ligado.

## No dia a dia

1. Ao começar: duplo clique em **Receber do Drive**.
2. Ao terminar: feche o Unity, espere as sessões do Claude acabarem e dê duplo clique em **Enviar para o Drive**.
3. Antes de desligar, espere o ícone do Google Drive mostrar que tudo foi sincronizado.

Use um computador por vez. Se os dois mudarem sem trocar, os botões param sem tocar em nada: peça ao Claude para juntar.

## Primeira vez no outro computador

1. Instale Google Drive (mesma conta), Git, Claude Code e Unity **6000.6.4f1**. Para refazer a arte, também Python e Blender.
2. Espere a pasta `EXZEL` sincronizar e dê duplo clique em **Instalar neste computador**, dentro dela.
3. Abra `D:\19 - Zeldexile` no Claude Code. O caminho tem de ser esse: cerca de 100 arquivos de `Tools` o têm escrito, e as memórias do Claude são ligadas a ele.
   Sem disco `D:`, crie um com `subst D: C:\Exzel` (a cada vez que ligar) ou uma partição.
4. A primeira abertura no Unity demora, porque ele recria a `Library`. Gere o executável em seguida.

## O que vai e o que não vai

| No Drive | O que é |
|---|---|
| `repositorio.git` | o histórico do git, com todos os ramos |
| `fora-do-git` | arquivos acima de 95 MB, `MAXFiles`, `Backups`, fontes das árvores, `Exzel Editor/Exzel Editor.exe`, `Anim_Temp-EXZELEDIT`, `Tools/Mapa/Mapa.csproj`, `Tools/rea`, `Tools/renderdoc-mcp` e as memórias do Claude |
| `estado.json` | número do último envio e lista de arquivos; não edite |

Não vão: `Library` e `Builds` (geram-se de novo), `.mcp.json` e `.claude/settings.local.json` (podem ter chaves de API; refaça lá), as jornadas salvas do jogo e as conversas do Claude.

Não abra nem edite o projeto dentro da pasta do Drive. O botão não envia nada ao GitHub.

Por dentro: `Tools/Drive/sincronizar.ps1` (`enviar`, `receber`, `instalar`, `conferir`).

Para criar e abrir os pacotes auxiliares, o sincronizador prefere o GNU tar do Git for Windows para preservar nomes em UTF-8. Se ele estiver ausente, usa o tar do Windows. O envio só está completo quando o instalador, o sincronizador e o arquivo de estado estão presentes e o commit em `estado.json` coincide com a versão da main no Drive. No segundo computador, abra o Exzel Editor pela pasta da raiz e selecione a raiz do projeto e o Blender 3.6 se solicitado.

Para enviar o commit atual sem incorporar edições em andamento, use `Tools/Drive/sincronizar.ps1 enviar -UsarHead`. Esse modo ainda inclui os arquivos de fora do Git. O botão normal continua salvando todas as edições.
