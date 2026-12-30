@echo off
rem Abre o Visualizador do Exzel: personagens e objetos do projeto em 3D, com lugar para pedir mudancas.
where pythonw >nul 2>nul || (echo Falta o Python neste computador. & pause & exit /b 1)
start "" pythonw "%~dp0Tools\Visualizador\programa.py"
