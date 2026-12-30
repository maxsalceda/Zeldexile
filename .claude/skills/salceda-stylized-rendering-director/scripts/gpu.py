"""GPU: amostra a memória de vídeo e o uso de GPU de um jogo que já está aberto.

O jogo não mede tempo de GPU nem memória de vídeo. O Windows mede por processo, e este
programa lê esses contadores sem mexer no jogo. bateria.py --gpu faz o mesmo sozinho para
as capturas que ele abre; use este quando o jogo foi aberto de outro jeito (por exemplo,
o dono jogando, ou uma captura longa já em andamento).

Exemplos (da raiz do repositório):
  python .claude/skills/salceda-stylized-rendering-director/scripts/gpu.py --segundos 30
  python .claude/skills/salceda-stylized-rendering-director/scripts/gpu.py --pid 12345 --segundos 60 --saida Builds/vis/<assunto>/gpu.csv

Sem --pid ele procura o processo de --nome (padrão Exzel.exe). Se houver mais de um aberto, lista
os que achou e pede --pid: medir um sem dizer que há outro engana. --saida relativa parte da raiz
do repositório (fora dele, da pasta atual), e a pasta é criada se faltar.

O que sai:
  memória de vídeo   memória dedicada do processo na placa (MB): pico e patamar (mediana das
                     amostras com pelo menos 90% do pico, o que deixa a carga do jogo de fora)
  uso 3D             quanto do motor 3D da placa o processo usou (%): no patamar e no pico
  outros programas   uso 3D somado de todos os outros processos (%): diz se a placa estava livre
Limites: cada leitura abre um PowerShell, então não sai uma amostra por segundo: sai uma a cada
2 s, mais ou menos (em 23/12/2026, 10 amostras em 20 s, uma a cada 1,8 s), e o programa diz o
passo que conseguiu. Em menos de 30 s são poucas amostras: confie no pico, e saiba que um pico de
menos de 2 s pode não ser visto. É uma medida vista de fora: diz se uma mudança aumentou a memória
de vídeo ou encostou a placa em 100%, não diz qual desenho custa mais; para isso use o RenderDoc
(references/bancada.md). Com VSync ligado o uso 3D mostra a folga da placa, não o custo máximo.

Código de saída: 0 = mediu; 1 = não achou o processo, achou mais de um, ou o Windows não devolveu
contadores; 2 = erro de uso.
"""
import argparse
import os
import sys
import threading
import time

from _comum import console_utf8, da_raiz
from bateria import amostrar_gpu, gravar_gpu_csv, linhas_do_resumo_gpu, processos, resumir_gpu


def achar_pid(nome):
    """pid do único processo com esse nome. Sai com erro se não houver nenhum ou houver mais de um."""
    try:
        achados = [p for p in processos(nome) if p[1].lower() == nome.lower()]
    except Exception as erro:
        sys.exit(f"não consegui listar os processos ({erro}); passe --pid")
    if not achados:
        sys.exit(f"{nome} não está aberto")
    if len(achados) > 1:
        linhas = "\n".join(f"  pid {pid}: {linha[:150] or '(sem linha de comando)'}" for pid, _, linha in achados[:12])
        resto = f"\n  (e mais {len(achados) - 12})" if len(achados) > 12 else ""
        sys.exit(f"há {len(achados)} {nome} abertos: passe --pid\n{linhas}{resto}")
    return achados[0][0]


def main():
    console_utf8()
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--pid", type=int, help="processo a medir (obrigatório se houver mais de um aberto)")
    ap.add_argument("--nome", default="Exzel.exe", help="nome do processo, quando não vem --pid (padrão Exzel.exe)")
    ap.add_argument("--segundos", type=float, default=30, help="quanto tempo amostrar (padrão 30)")
    ap.add_argument("--saida", help="arquivo .csv com as amostras (relativo à raiz do repositório)")
    args = ap.parse_args()
    if args.segundos <= 0:
        ap.error("--segundos precisa ser maior que zero")
    if args.saida:  # conferido antes de amostrar, para não descobrir o erro depois da espera
        args.saida = da_raiz(args.saida)
        if os.path.isdir(args.saida):
            ap.error(f"--saida pede um arquivo .csv e {args.saida} é uma pasta")
        pai = os.path.dirname(os.path.abspath(args.saida))
        while pai and not os.path.exists(pai) and os.path.dirname(pai) != pai:
            pai = os.path.dirname(pai)
        if os.path.isfile(pai):
            ap.error(f"--saida fica dentro de {pai}, que é um arquivo e não uma pasta")

    pid = args.pid or achar_pid(args.nome)
    parar, amostras = threading.Event(), []
    fio = threading.Thread(target=amostrar_gpu, args=(pid, parar, amostras), daemon=True)
    inicio = time.time()
    fio.start()
    time.sleep(args.segundos)
    parar.set()
    fio.join(timeout=25)
    amostras = sorted(amostras)
    if not amostras:
        sys.exit(f"o Windows não devolveu contadores de GPU para o pid {pid} (o processo está aberto e desenhando?)")
    passo = (amostras[-1][0] - amostras[0][0]) / (len(amostras) - 1) if len(amostras) > 1 else 0.0
    print(f"pid {pid}, {len(amostras)} amostras em {args.segundos:g} s"
          + (f" (uma a cada {passo:.1f} s, a primeira aos {amostras[0][0] - inicio:.1f} s)" if passo else ""))
    for linha in linhas_do_resumo_gpu(resumir_gpu(amostras)):
        print(linha)
    if args.saida:
        gravar_gpu_csv(args.saida, amostras, inicio)
        print(f"amostras em {args.saida}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
