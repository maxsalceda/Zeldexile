"""Baixa um arquivo de uma tarefa da Meshy pelo endereço assinado que a ferramenta já devolveu nesta conversa.
Uso: python baixar.py registro.jsonl trecho_do_endereco saida  (o trecho é, por exemplo, '<id>/output/Character_output.fbx')"""
import re, sys, urllib.request
t = open(sys.argv[1], encoding='utf8', errors='ignore').read()
u = [x for x in re.findall(r'https://assets\.meshy\.ai/[^"\\\s]+', t) if sys.argv[2] in x]
assert u, 'endereco nao encontrado'
d = urllib.request.urlopen(u[-1], timeout=100).read(); open(sys.argv[3], 'wb').write(d); print(sys.argv[3], len(d))
