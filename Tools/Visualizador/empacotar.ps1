$ErrorActionPreference = 'Stop'
Push-Location (Resolve-Path "$PSScriptRoot/../..")
$old = $env:PYTHONPATH
try {
    $build = 'Builds/visualizador'
    $deps = "$build/empacotador"
    if (!(Test-Path "$deps/PyInstaller")) {
        python -m pip install --target $deps pyinstaller==6.22.3 pywebview==6.2.1
        if ($LASTEXITCODE) { throw 'Falha na instalação do empacotador' }
    }
    $env:PYTHONPATH = (Resolve-Path $deps).Path
    python -m PyInstaller --noconfirm --onefile --windowed --name "Exzel Editor" --icon "$PSScriptRoot/exzel-editor.png" --version-file "$PSScriptRoot/editor-version.txt" --distpath Builds/VisualizadorWindows --specpath Builds/VisualizadorWindows/spec --workpath Builds/VisualizadorWindows/work --collect-all webview --exclude-module matplotlib --exclude-module scipy --exclude-module pandas --exclude-module PyQt5 --exclude-module PySide6 Tools/Visualizador/desktop.py
    if ($LASTEXITCODE) { throw 'Falha na geração do executável' }
    New-Item -ItemType Directory -Path 'Exzel Editor' -Force | Out-Null
    Copy-Item -LiteralPath 'Builds/VisualizadorWindows/Exzel Editor.exe' -Destination 'Exzel Editor/Exzel Editor.exe' -Force
} finally {
    $env:PYTHONPATH = $old
    Pop-Location
}
