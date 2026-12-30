"""Abre o jogo para uma captura, no segundo monitor e sem tirar o foco de quem está jogando.

    python Tools/Biblioteca/captura.py <foto.png> <argumentos da captura...>     (EXZEL=outro executável)

Sai com 3, sem abrir nada, se não houver vaga: um Unity trabalhando ou já duas janelas do jogo (limite do dono).
"""
import os, subprocess, sys

EXE = os.environ.get("EXZEL") or os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Builds", "Windows", "Exzel.exe")


def abertos(nome):
    r = subprocess.run(["tasklist", "/FI", f"IMAGENAME eq {nome}", "/FO", "CSV", "/NH"], capture_output=True, text=True, errors="replace")
    return r.stdout.lower().count(nome.lower())


if abertos("Unity.exe") or abertos("Exzel.exe") > 1:
    print("sem vaga: Unity trabalhando ou duas janelas do jogo abertas")
    sys.exit(3)
foto = os.path.abspath(sys.argv[1])
os.makedirs(os.path.dirname(foto), exist_ok=True)
quieto = subprocess.STARTUPINFO()
quieto.dwFlags, quieto.wShowWindow = subprocess.STARTF_USESHOWWINDOW, 4  # SW_SHOWNOACTIVATE
r = subprocess.run([os.path.abspath(EXE), "-screen-width", "1600", "-screen-height", "900", "-screen-fullscreen", "0", "-monitor", "2",
                    "-zxshot", foto, *sys.argv[2:], "-logFile", os.path.splitext(foto)[0] + ".log"], startupinfo=quieto,
                   creationflags=subprocess.BELOW_NORMAL_PRIORITY_CLASS)
print("captura saiu com", r.returncode)
sys.exit(r.returncode)
