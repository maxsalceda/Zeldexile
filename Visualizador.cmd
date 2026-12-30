@echo off
rem Abre o Exzel Editor: personagens e objetos do projeto em 3D, com lugar para pedir mudancas.
if exist "%~dp0Exzel Editor\Exzel Editor.exe" (
    start "" "%~dp0Exzel Editor\Exzel Editor.exe" %*
    exit /b
)
if exist "%~dp0Builds\VisualizadorWindows\Exzel Editor.exe" (
    start "" "%~dp0Builds\VisualizadorWindows\Exzel Editor.exe" %*
    exit /b
)
where pythonw >nul 2>nul || (echo Falta o Python neste computador. & pause & exit /b 1)
start "" pythonw "%~dp0Tools\Visualizador\programa.py"
