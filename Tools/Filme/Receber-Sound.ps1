param([Parameter(Mandatory)][ValidateSet('vozes','som')][string]$Pasta)
$ErrorActionPreference = "Stop"
$folder = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot "../../Art/Filme/$Pasta")).Path
$helper = "$HOME/.codex/plugins/cache/openai-curated-remote/audiogen/1.0.25/skills/generate-audio/scripts/save_track.py"
$rsa = [Security.Cryptography.RSA]::Create(3072)
$base = Join-Path $folder ([guid]::NewGuid().ToString("N"))
try {
    [IO.File]::WriteAllText("$base.pub",$rsa.ExportSubjectPublicKeyInfoPem())
    Write-Output ("Ready " + [IO.Path]::GetFileName($base))
    $limit = [datetime]::UtcNow.AddMinutes(4)
    while (-not [IO.File]::Exists("$base.envelope")) {
        if ([datetime]::UtcNow -gt $limit) {throw "No data"}
        Start-Sleep -Milliseconds 300
    }
    $e = [IO.File]::ReadAllText("$base.envelope") | ConvertFrom-Json
    $key = $rsa.Decrypt([Convert]::FromBase64String($e.key),[Security.Cryptography.RSAEncryptionPadding]::OaepSHA256)
    $gcm = [Security.Cryptography.AesGcm]::new($key,16)
    $inBytes = [Convert]::FromBase64String($e.payload)
    $outBytes = [byte[]]::new($inBytes.Length)
    $gcm.Decrypt([Convert]::FromBase64String($e.iv),$inBytes,[Convert]::FromBase64String($e.tag),$outBytes)
    $gcm.Dispose()
    $i=0
    foreach ($line in ([Text.Encoding]::UTF8.GetString($outBytes) -split "`n")){
        if (-not $line) {continue}
        $proc=[System.Diagnostics.ProcessStartInfo]::new('C:/Program Files/Python311/python.exe')
        $proc.ArgumentList.Add('-I')
        $proc.ArgumentList.Add($helper)
        $proc.UseShellExecute=$false
        $proc.CreateNoWindow=$true
        $proc.WorkingDirectory=$folder
        $proc.RedirectStandardInput=$true
        $proc.RedirectStandardOutput=$true
        $proc.RedirectStandardError=$true
        $proc.StandardInputEncoding = [Text.UTF8Encoding]::new($false)
        $p=[Diagnostics.Process]::Start($proc)
        $p.StandardInput.WriteLine($line)
        $p.StandardInput.Close()
        $null=$p.StandardOutput.ReadToEnd()
        $null=$p.StandardError.ReadToEnd()
        $p.WaitForExit()
        Write-Output ("file {0} exit {1}" -f $i,$p.ExitCode)
        $p.Dispose()
        $i++
    }
} finally {
    $rsa.Dispose()
    [IO.File]::Delete("$base.pub")
    [IO.File]::Delete("$base.envelope")
}
