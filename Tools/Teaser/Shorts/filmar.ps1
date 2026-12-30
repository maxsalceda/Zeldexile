param(
    [ValidateSet('kaya','anahi')][string]$Roteiro='kaya',
    [ValidateSet('ensaio','cine')][string]$Modo='ensaio',
    [string]$Cenas='',
    [ValidateRange(1,24)][int]$Exposicoes=6
)
$ErrorActionPreference='Stop'
$raiz=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../..')).Path
$jogo=Join-Path $raiz 'Builds/Windows/Exzel.exe'
$saida=Join-Path $raiz "Builds/Teaser/Shorts/$Modo"
New-Item -ItemType Directory -Force -Path $saida | Out-Null
$log=Join-Path $saida ("log-"+$Roteiro+"-"+[datetime]::Now.ToString("HHmmss")+".txt")
$opcoes='-screen-width 1280 -screen-height 720 -screen-fullscreen 0 -zxshot "'+$saida+'\t.png" -logFile "'+$log+'"'
$ff=python -c 'import imageio_ffmpeg;print(imageio_ffmpeg.get_ffmpeg_exe())'
$opcoes+=' -zxteaser "'+$PSScriptRoot+'\'+$Roteiro+'.txt" -zxffmpeg "'+$ff+'"'
$opcoes+=" -zxheroi $Roteiro -zxcine"
if ($Modo -eq 'cine') { $opcoes+=" -zx4k -zxexposicoes $Exposicoes" }
else { $opcoes+=' -zxexposicoes 1' }
if ($Cenas) { $opcoes+=" -zxparte $Cenas" }
$processo=Start-Process -FilePath $jogo -ArgumentList $opcoes -WindowStyle Hidden -Wait -PassThru
Select-String -LiteralPath $log -Pattern '^Teaser|Exception|NullRef|Direct3D 11|ERROR' | ForEach-Object Line
if ($processo.ExitCode -ne 0) { throw "Exzel terminou com código $($processo.ExitCode). Veja $log" }
