# Leva o projeto inteiro de um computador ao outro pelo Google Drive.
#   sincronizar.ps1 enviar | receber | instalar | conferir      (Docs/Dois-computadores.md)
# No Drive: EXZEL\repositorio.git (historico), EXZEL\fora-do-git (o que o git nao leva), EXZEL\estado.json (numero do envio e lista).
param(
    [Parameter(Mandatory = $true)][ValidateSet('enviar', 'receber', 'instalar', 'conferir')][string]$Acao,
    [string]$Pasta = 'D:\19 - Zeldexile',
    [string]$Drive = '',
    [string]$Memoria = '',
    [string]$Mensagem = '',
    [switch]$UsarHead
)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object Text.UTF8Encoding $false
$utf8 = New-Object Text.UTF8Encoding $false
$LimiteMB = 95                                        # o GitHub recusa acima de 100 MB
$Pacotes = 'Tools/rea', 'Tools/renderdoc-mcp'         # milhares de arquivos pequenos: um .tar cada
# Ignorado pelo git e que nao viaja: o que se gera de novo e o que pode ter chave de API.
$NaoLevar = '^(Builds|Zeldexile/(Library|Temp|Logs|obj|UserSettings|Build|Builds|MemoryCaptures|Recordings))/|^Tools/(DomainCheck|Mapa)/(bin|obj)/|(^|/)(__pycache__|node_modules|\.vs|\.vscode|\.idea)/|^Zeldexile/[^/]+$|\.(pyc|blend1|blend2)$|^\.serena/|^\.mcp\.json$|^\.claude/settings\.local\.json$|(^|/)(Thumbs\.db|desktop\.ini|\.DS_Store)$'

function Parar($t) { Write-Host ''; Write-Host "PAROU: $t" -ForegroundColor Red; exit 1 }
function Dizer($t) { Write-Host $t -ForegroundColor Cyan }
function Git {
    $ErrorActionPreference = 'Continue'
    & git.exe -c core.quotepath=false -c core.longpaths=true @args
    if ($LASTEXITCODE -ne 0) { Parar "o git falhou em: git $($args -join ' ')" }
}
function Lista-Git { $s = (& git.exe -c core.quotepath=false @args) -join "`n"; if ($LASTEXITCODE -ne 0) { Parar 'o git nao conseguiu listar os arquivos' }; $s.Split([char]0) | Where-Object { $_ } }

function Achar-Drive {
    foreach ($d in [IO.DriveInfo]::GetDrives()) {
        if (-not $d.IsReady) { continue }
        foreach ($n in 'Meu Drive', 'My Drive') {
            $p = Join-Path $d.Name "$n\EXZEL"
            if (Test-Path -LiteralPath $p) { return $p }
        }
    }
    Parar 'nao achei a pasta EXZEL no Google Drive. Abra o Google Drive neste computador e entre na sua conta.'
}
function Caminho($chave) {
    if ($chave.StartsWith('@memoria/')) { return Join-Path $Memoria $chave.Substring(9).Replace('/', '\') }
    Join-Path $Pasta $chave.Replace('/', '\')
}
function Marca($arquivo) { $i = New-Object IO.FileInfo $arquivo; "$($i.Length)|$([long]($i.LastWriteTimeUtc.Ticks / 20000000))" }
function Marca-Pacote($dir) {
    $n = 0; $s = 0L; $m = 0L
    foreach ($f in [IO.Directory]::EnumerateFiles($dir, '*', 'AllDirectories')) {
        $i = New-Object IO.FileInfo $f; $n++; $s += $i.Length; if ($i.LastWriteTimeUtc.Ticks -gt $m) { $m = $i.LastWriteTimeUtc.Ticks }
    }
    "$n|$s|$([long]($m / 20000000))"
}
function Ler-Estado($arquivo) {
    $e = @{ n = 0; pc = ''; data = ''; commit = ''; arquivos = @{}; pacotes = @{} }
    if ($arquivo -and (Test-Path -LiteralPath $arquivo)) {
        $j = [IO.File]::ReadAllText($arquivo, $utf8) | ConvertFrom-Json
        $e.n = [int]$j.n; $e.pc = $j.pc; $e.data = $j.data; $e.commit = $j.commit
        foreach ($p in $j.arquivos.PSObject.Properties) { $e.arquivos[$p.Name] = $p.Value }
        foreach ($p in $j.pacotes.PSObject.Properties) { $e.pacotes[$p.Name] = $p.Value }
    }
    $e
}
function Gravar-Estado($e, $arquivo) { [IO.File]::WriteAllText($arquivo, ($e | ConvertTo-Json -Depth 4), $utf8) }

# Tudo o que o git nao leva e o outro computador precisa: chave -> tamanho e data.
function Fora-Do-Git {
    $r = @{}
    foreach ($c in (Lista-Git ls-files -z -o -i --exclude-standard -- . ':!Builds' ':!Zeldexile/Library' ':!Zeldexile/Logs' ':!Zeldexile/Temp')) {
        if ($c.EndsWith('/') -or $c -match $NaoLevar) { continue }
        if ($Pacotes | Where-Object { $c.StartsWith("$_/") }) { continue }
        $a = Caminho $c
        if ([IO.File]::Exists($a)) { $r[$c] = Marca $a }
    }
    if (Test-Path -LiteralPath $Memoria) {
        foreach ($f in Get-ChildItem -LiteralPath $Memoria -Recurse -File) { $r['@memoria/' + $f.FullName.Substring($Memoria.Length + 1).Replace('\', '/')] = Marca $f.FullName }
    }
    $r
}
# O Drive guarda no C: o que ainda nao subiu; espera quando o disco aperta.
function Esperar-Espaco($precisa) {
    $avisou = $false
    for ($i = 0; (New-Object IO.DriveInfo $env:SystemDrive).AvailableFreeSpace -lt ($precisa + 3GB); $i++) {
        if (-not $avisou) { Dizer '   disco C: apertado; esperando o Google Drive subir o que ja recebeu...'; $avisou = $true }
        if ($i -gt 240) { Parar 'o disco C: continua sem espaco. Libere espaco e clique em Enviar de novo; ele continua de onde parou.' }
        Start-Sleep 15
    }
}
function Copiar($de, $para) {
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($para))
    [IO.File]::Copy($de, $para, $true)
    [IO.File]::SetLastWriteTimeUtc($para, [IO.File]::GetLastWriteTimeUtc($de))
}
function No-Drive($chave) { Join-Path $ForaDrive $chave.Replace('@memoria/', '_memoria-do-claude/').Replace('/', '\') }
function Pacote-No-Drive($p) { Join-Path $ForaDrive ('_pacotes\' + $p.Replace('/', '-') + '.tar') }

# Arquivo novo grande demais para o GitHub sai do git e passa a viajar por fora-do-git.
function Separar-Grandes {
    $novos = @()
    foreach ($c in (Lista-Git ls-files -z -m -o --exclude-standard | Select-Object -Unique)) {
        $a = Caminho $c
        if ([IO.File]::Exists($a) -and (New-Object IO.FileInfo $a).Length -gt $LimiteMB * 1MB) {
            $novos += '/' + ($c -replace '([\[\]*?\\ ])', '\$1')
            Git rm --cached --quiet --ignore-unmatch -- $c
            Dizer "   grande demais para o GitHub, vai por fora: $c"
        }
    }
    if (-not $novos) { return }
    $gi = Join-Path $Pasta '.gitignore'; $t = [IO.File]::ReadAllText($gi, $utf8).TrimEnd()
    $titulo = '# Grandes demais para o GitHub: viajam pelo Drive (Tools/Drive/sincronizar.ps1)'
    if (-not $t.Contains($titulo)) { $t += "`n`n$titulo" }
    [IO.File]::WriteAllText($gi, $t + "`n" + ($novos -join "`n") + "`n", $utf8)
}
function Conferir-Drive($e) {
    # Um envio que ainda esta descendo do Drive apareceria pela metade: confere antes de mexer em qualquer coisa.
    foreach ($c in $e.arquivos.Keys) {
        $a = No-Drive $c
        if (-not [IO.File]::Exists($a) -or (New-Object IO.FileInfo $a).Length -ne [long]$e.arquivos[$c].Split('|')[0]) { Parar "o Drive ainda nao terminou de baixar ($c). Espere a sincronizacao acabar e tente de novo." }
    }
    foreach ($p in $e.pacotes.Keys) { if (-not (Test-Path -LiteralPath (Pacote-No-Drive $p))) { Parar "o Drive ainda nao terminou de baixar o pacote $p." } }
}
function Trazer($e, $base) {
    $n = 0
    foreach ($c in $e.arquivos.Keys) {
        $a = Caminho $c
        if ([IO.File]::Exists($a) -and (Marca $a) -eq $e.arquivos[$c]) { continue }
        Copiar (No-Drive $c) $a
        [IO.File]::SetLastWriteTimeUtc($a, (New-Object DateTime (([long]$e.arquivos[$c].Split('|')[1]) * 20000000), ([DateTimeKind]::Utc)))
        $n++
    }
    foreach ($c in $base.arquivos.Keys) {      # apagado no outro computador: guarda aqui, nao destroi
        $a = Caminho $c
        if (-not $e.arquivos.ContainsKey($c) -and [IO.File]::Exists($a) -and $c -notin $script:VirouGit) {
            $g = Join-Path $Pasta ('.git\exzel-removidos\' + $c.Replace('@', '').Replace('/', '\'))
            [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($g)); Copiar $a $g; [IO.File]::Delete($a)
        }
    }
    foreach ($p in $e.pacotes.Keys) {
        if ($base.pacotes[$p] -eq $e.pacotes[$p] -and (Test-Path -LiteralPath (Caminho $p))) { continue }
        Dizer "   abrindo o pacote $p"
        if (Test-Path -LiteralPath $tarGit) {
            # O tar do Windows troca caracteres UTF-8 nos nomes dos arquivos.
            $arquivoTar = (Pacote-No-Drive $p).Replace('\','/')
            & $tarGit --force-local -xf $arquivoTar -C $Pasta.Replace('\','/')
        } else {
            & "$env:SystemRoot\System32\tar.exe" -xf (Pacote-No-Drive $p) -C $Pasta
        }
        if ($LASTEXITCODE -ne 0) { Parar "nao consegui abrir o pacote $p" }
        $n++
    }
    Dizer "   $n itens de fora do git trazidos"
}
function Pendencias($base) {
    $p = @(Lista-Git status --porcelain -z)
    if ($base.commit) { if ((& git.exe rev-parse HEAD) -ne $base.commit) { $p += 'commit feito aqui e ainda nao enviado' } }
    $f = Fora-Do-Git
    foreach ($c in $f.Keys) { if ($base.arquivos[$c] -ne $f[$c]) { $p += "fora do git: $c" } }
    $p
}

if (-not (Get-Command git.exe -ErrorAction SilentlyContinue)) { Parar 'instale o Git primeiro: https://git-scm.com' }
# O tar do Windows interrompe a leitura no meio de Tools/rea em alguns PCs.
# O Git for Windows fornece GNU tar ao lado das pastas cmd e bin.
$gitDir = Split-Path -Parent (Get-Command git.exe).Source
$tarGit = Join-Path (Split-Path -Parent $gitDir) 'usr\bin\tar.exe'
if (-not $Drive) { $Drive = Achar-Drive }
if (-not $Memoria) { $Memoria = Join-Path $env:USERPROFILE ('.claude\projects\' + ($Pasta -replace '[^A-Za-z0-9]', '-') + '\memory') }
$Repo = Join-Path $Drive 'repositorio.git'; $RepoGit = $Repo.Replace('\', '/')
$ForaDrive = Join-Path $Drive 'fora-do-git'
$EstadoDrive = Join-Path $Drive 'estado.json'
$EstadoAqui = Join-Path $Pasta '.git\exzel-drive.json'
$script:VirouGit = @()

# O Drive nao informa o dono dos arquivos, e o git so abre repositorio assim com esta permissao, dada so para esta pasta.
if ($Acao -ne 'conferir' -and @(& git.exe config --global --get-all safe.directory) -notcontains $RepoGit) { Git config --global --add safe.directory $RepoGit }

if ($Acao -eq 'instalar') {
    $e = Ler-Estado $EstadoDrive
    if ($e.n -eq 0) { Parar 'ainda nao ha envio completo no Drive. Espere a sincronizacao acabar.' }
    $continua = (Test-Path -LiteralPath (Join-Path $Pasta '.git')) -and -not (Test-Path -LiteralPath $EstadoAqui) -and ((& git.exe -C $Pasta config exzel.instalando) -eq 'sim')
    if (-not $continua -and (Test-Path -LiteralPath $Pasta)) { Parar "a pasta $Pasta ja existe. Se o projeto ja esta instalado, use o botao Receber." }
    if (-not (Test-Path -LiteralPath ([IO.Path]::GetPathRoot($Pasta)))) { Parar "este computador nao tem o disco $([IO.Path]::GetPathRoot($Pasta)). Veja Docs/Dois-computadores.md, ou peca ajuda ao Claude." }
    Conferir-Drive $e
    Dizer "Instalando o envio $($e.n), feito em $($e.data) no computador $($e.pc)..."
    if (-not $continua) { Git clone --branch main $RepoGit $Pasta }
    Set-Location -LiteralPath $Pasta
    if ((& git.exe rev-parse HEAD) -ne $e.commit) { Parar 'o historico no Drive ainda esta incompleto. Apague a pasta criada, espere a sincronizacao e tente de novo.' }
    Git config core.longpaths true
    if (-not $continua) {
        Git remote rename origin drive
        Git remote add origin https://github.com/maxsalceda/Zeldexile.git
        Git config exzel.instalando sim
    }
    Trazer $e (Ler-Estado '')
    [void][IO.Directory]::CreateDirectory((Join-Path $Pasta 'Anim_Temp-EXZELEDIT'))
    Gravar-Estado $e $EstadoAqui
    Git config --unset exzel.instalando
    Dizer "PRONTO. Abra $Pasta no Claude Code e a pasta Zeldexile no Unity 6000.6.4f1."
    exit 0
}

if (-not (Test-Path -LiteralPath (Join-Path $Pasta '.git'))) { Parar "nao achei o projeto em $Pasta" }
Set-Location -LiteralPath $Pasta
$aqui = Ler-Estado $EstadoAqui
$la = Ler-Estado $EstadoDrive
if ((& git.exe branch --show-current) -ne 'main') { Parar 'o projeto nao esta no ramo main. Peca ajuda ao Claude.' }

if ($Acao -eq 'conferir') {
    $f = Fora-Do-Git; $s = 0L; foreach ($v in $f.Values) { $s += [long]$v.Split('|')[0] }
    Dizer ("Este computador: envio {0}. Drive: envio {1} ({2}, {3})." -f $aqui.n, $la.n, $la.pc, $la.data)
    Dizer ("Fora do git: {0} arquivos, {1:N2} GB, mais os pacotes {2}." -f $f.Count, ($s / 1GB), ($Pacotes -join ', '))
    Dizer ("Ainda nao enviado: {0} itens." -f @(Pendencias $aqui).Count)
    exit 0
}

if (Test-Path -LiteralPath (Join-Path $Pasta 'Zeldexile\Temp\UnityLockfile')) { Parar 'o projeto esta aberto no Unity. Salve, feche o Unity e tente de novo.' }

if ($Acao -eq 'receber') {
    if (Get-Process Exzel -ErrorAction SilentlyContinue | Where-Object { "$($_.Path)".StartsWith($Pasta, 'OrdinalIgnoreCase') }) { Parar 'o jogo esta aberto. Feche o Exzel e tente de novo.' }
    if ($la.n -eq 0) { Parar 'ainda nao ha nada no Drive.' }
    if ($la.n -eq $aqui.n) { Dizer "Nada a receber: este computador ja tem o envio $($la.n)."; exit 0 }
    if ($la.n -lt $aqui.n) { Parar 'o Drive ainda mostra um envio antigo. Espere a sincronizacao acabar.' }
    $p = @(Pendencias $aqui)
    if ($p) { $p | Select-Object -First 15 | ForEach-Object { Write-Host "   $_" }; Parar "ha $($p.Count) mudancas neste computador que nunca foram enviadas, e o outro tambem mudou. Nada foi tocado: peca ao Claude para juntar as duas." }
    Conferir-Drive $la
    Dizer "Recebendo o envio $($la.n), feito em $($la.data) no computador $($la.pc)..."
    Git fetch $RepoGit main
    if ((& git.exe rev-parse FETCH_HEAD) -ne $la.commit) { Parar 'o historico no Drive ainda esta incompleto. Espere a sincronizacao acabar.' }
    Git merge --ff-only --quiet FETCH_HEAD
    $script:VirouGit = @(Lista-Git ls-files -z)
    Trazer $la $aqui
    Gravar-Estado $la $EstadoAqui
    Dizer 'PRONTO. O projeto esta igual ao do outro computador. O executavel do jogo se gera de novo aqui.'
    exit 0
}

# enviar
if ($la.n -ne $aqui.n) { Parar "o outro computador ($($la.pc)) enviou uma versao que este ainda nao tem. Use Receber antes, para nao apagar o trabalho dele." }
Dizer '1/4 Salvando no historico...'
if ($UsarHead) {
    Dizer '   usando o commit atual sem incluir edicoes locais do git'
} else {
    Separar-Grandes
    for ($i = 1; ; $i++) {      # um arquivo sendo gravado nesse instante derruba o add; tenta de novo
        $ErrorActionPreference = 'Continue'; & git.exe -c core.longpaths=true -c core.safecrlf=false add -A; $ok = $LASTEXITCODE -eq 0; $ErrorActionPreference = 'Stop'
        if ($ok) { break }
        if ($i -ge 4) { Parar 'o git nao conseguiu ler todos os arquivos. Feche os programas que estao gravando no projeto e tente de novo.' }
        Start-Sleep 5
    }
    & git.exe diff --cached --quiet
    if ($LASTEXITCODE -ne 0) {
        if (-not $Mensagem) { $Mensagem = "Envio do computador $env:COMPUTERNAME em $(Get-Date -Format 'dd/MM/yyyy HH:mm')" }
        Git commit --quiet -m $Mensagem
    }
}
$commit = & git.exe rev-parse HEAD
Dizer '2/4 Enviando o historico para o Drive...'
if (-not (Test-Path -LiteralPath $Repo)) {
    Git init --bare --quiet --initial-branch=main $RepoGit
    Git --git-dir=$RepoGit config gc.auto 0
    Git --git-dir=$RepoGit config receive.autogc false
}
Esperar-Espaco 0
Git push --all $RepoGit
Dizer '3/4 Enviando o que o git nao leva...'
[void][IO.Directory]::CreateDirectory((Join-Path $ForaDrive 'Anim_Temp-EXZELEDIT'))
$novo = @{ n = $aqui.n + 1; pc = $env:COMPUTERNAME; data = (Get-Date -Format 'dd/MM/yyyy HH:mm'); commit = $commit; arquivos = (Fora-Do-Git); pacotes = @{} }
$n = 0
foreach ($c in @($novo.arquivos.Keys)) {
    $a = Caminho $c; $d = No-Drive $c
    if ($la.arquivos[$c] -eq $novo.arquivos[$c] -and [IO.File]::Exists($d)) { continue }
    if ([IO.File]::Exists($d) -and (Marca $d) -eq $novo.arquivos[$c]) { continue }
    Esperar-Espaco (New-Object IO.FileInfo $a).Length
    Copiar $a $d; $n++
}
foreach ($c in $la.arquivos.Keys) { if (-not $novo.arquivos.ContainsKey($c)) { $d = No-Drive $c; if ([IO.File]::Exists($d)) { [IO.File]::Delete($d) } } }
foreach ($p in $Pacotes) {
    $dir = Caminho $p
    if (-not (Test-Path -LiteralPath $dir)) { if ($la.pacotes[$p]) { $novo.pacotes[$p] = $la.pacotes[$p] }; continue }
    $novo.pacotes[$p] = Marca-Pacote $dir
    $tar = Pacote-No-Drive $p
    if ($la.pacotes[$p] -eq $novo.pacotes[$p] -and (Test-Path -LiteralPath $tar)) { continue }
    Dizer "   empacotando $p"
    $tmp = Join-Path $Pasta '.git\exzel-pacote.tar'
    if (Test-Path -LiteralPath $tarGit) {
        # Set-Location ja aponta para a raiz do projeto. Caminhos relativos evitam o prefixo D: do Windows.
        & $tarGit -cf '.git/exzel-pacote.tar' $p
    } else {
        & "$env:SystemRoot\System32\tar.exe" -cf $tmp -C $Pasta $p
    }
    if ($LASTEXITCODE -ne 0) { Parar "nao consegui empacotar $p" }
    Esperar-Espaco (New-Object IO.FileInfo $tmp).Length
    Copiar $tmp $tar; [IO.File]::Delete($tmp); $n++
}
Dizer "   $n itens copiados"
Dizer '4/4 Fechando o envio...'
Copy-Item -LiteralPath (Join-Path $Pasta 'Tools\Drive\sincronizar.ps1') -Destination $Drive -Force
Copy-Item -LiteralPath (Join-Path $Pasta 'Tools\Drive\Instalar neste computador.cmd') -Destination $Drive -Force
Copy-Item -LiteralPath (Join-Path $Pasta 'Docs\Dois-computadores.md') -Destination (Join-Path $Drive 'LEIA-ME.md') -Force
Gravar-Estado $novo $EstadoDrive
Gravar-Estado $novo $EstadoAqui
Dizer "PRONTO: envio $($novo.n). Antes de desligar este computador, espere o icone do Google Drive mostrar que tudo foi sincronizado."
