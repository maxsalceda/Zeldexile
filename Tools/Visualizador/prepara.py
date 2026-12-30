"""Converte de uma vez todas as peças do Visualizador que faltam, para nenhuma demorar na primeira abertura: python Tools/Visualizador/prepara.py [grupo]"""
import sys, time
import catalogo as C, monta
sys.stdout.reconfigure(encoding='utf-8'); t = time.time(); ruins = []; L = [x for x in C.lista().values() if (x['grupo'] == sys.argv[1] if len(sys.argv) > 1 else 'pai' not in x)]
for x in L:
    try: monta.faz(x)
    except Exception as e: ruins.append(x['id']); print('FALHOU', x['id'], str(e)[-700:], flush=True)
print('%d peças, %d com falha, %.0f s' % (len(L), len(ruins), time.time() - t), *ruins); sys.exit(bool(ruins))
