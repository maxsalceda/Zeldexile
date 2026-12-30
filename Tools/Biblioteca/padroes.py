"""Confere as fichas de Docs/Padroes: cada nome de codigo entre crases, cada arquivo e cada link precisa existir.

python Tools/Biblioteca/padroes.py --confere     sai com codigo 1 se algo citado nao existe mais, se faltar secao, ficha no indice
                                                 ou manual de captura na tabela do AGENTS.md
"""
import os, re, sys
from pathlib import Path

RAIZ = Path(__file__).resolve().parents[2]
FICHAS = RAIZ / 'Docs' / 'Padroes'
SECOES = ['Regras', 'Como funciona', 'Receitas', 'Não faça', 'Conferir', 'Em aberto']
LIMITE = 220
CODIGO = re.compile(r'^[A-Za-z_]\w*(\.[A-Za-z_]\w*)*(\(.*\))?$')
ARQUIVO = re.compile(r'^[\w./ -]*\.(cs|py|sh|md|html|shader|cginc|json|png|fbx|glb|txt|unity|asset|mat|pdf|ogg|wav)$')


def palavras():
    """Palavras de todo o codigo, palavras dos arquivos que declaram cada tipo, e os arquivos do projeto."""
    caminhos, vistas, tipos = [], set(), {}
    for raiz in ('Docs', 'Tools', 'Zeldexile/Assets/Zeldexile', '.claude', 'Zeldexile/Assets/StreamingAssets', 'Zeldexile/Packages', 'Art'):
        for pasta, dentro, nomes in os.walk(RAIZ / raiz):
            dentro[:] = [d for d in dentro if d not in ('__pycache__', 'obj', 'bin', 'node_modules', 'fotos')]
            rel = os.path.relpath(pasta, RAIZ).replace(os.sep, '/')
            caminhos += [f'{rel}/{n}' for n in nomes if not n.endswith('.meta')]
    caminhos += [p.name for p in RAIZ.iterdir() if p.is_file()]
    for c in caminhos:
        vistas.add(Path(c).stem)
        fonte = c.startswith('Zeldexile/Assets/Zeldexile/') and c.endswith(('.cs', '.shader', '.cginc', '.asmdef', '.json'))
        if not fonte and not (c.startswith('Tools/') and c.endswith(('.py', '.sh', '.cs')) and not c.endswith('padroes.py')):
            continue
        if c.endswith('.json') and os.path.getsize(RAIZ / c) > 1_000_000:
            continue
        texto = (RAIZ / c).read_text(encoding='utf-8-sig', errors='ignore')
        achadas = set(re.findall(r'[A-Za-z_]\w*', texto))
        vistas |= achadas
        if c.endswith('.cs'):
            for t in set(re.findall(r'\b(?:class|struct|enum|interface)\s+([A-Za-z_]\w*)', texto)):
                tipos.setdefault(t, set()).update(achadas)
    return vistas, tipos, caminhos


def confere():
    vistas, tipos, caminhos = palavras()
    inteiros = {'/' + c for c in caminhos}
    pastas = {'/' + str(p.as_posix()) + '/' for c in caminhos for p in Path(c).parents}
    faltas = []
    fichas = sorted(p for p in FICHAS.glob('*.md') if p.name not in ('_modelo.md', 'README.md'))
    indice = (FICHAS / 'README.md').read_text(encoding='utf-8') if (FICHAS / 'README.md').exists() else ''
    for ficha in fichas + [FICHAS / 'README.md']:
        if not ficha.exists():
            faltas.append(f'{ficha.name}: não existe')
            continue
        texto = ficha.read_text(encoding='utf-8')
        if ficha.name != 'README.md':
            for s in SECOES:
                if not re.search(rf'^## {s}\s*$', texto, re.M):
                    faltas.append(f'{ficha.name}: falta a seção "{s}"')
            if texto.count('\n') > LIMITE:
                faltas.append(f'{ficha.name}: {texto.count(chr(10))} linhas, o limite é {LIMITE}')
            if f'({ficha.name})' not in indice:
                faltas.append(f'{ficha.name}: fora do índice em README.md')
        for alvo in re.findall(r'\]\(([^)#]+)[^)]*\)', texto):
            if '://' not in alvo and not (FICHAS / alvo.replace('%20', ' ')).exists():
                faltas.append(f'{ficha.name}: link quebrado {alvo}')
        limpo = re.sub(r'```.*?```', '', texto, flags=re.S)
        for c in sorted(set(re.findall(r'`([^`\n]+)`', limpo))):
            c = c.strip()
            if re.search(r'[<>*{}…]|\.\.\.', c) or c.startswith(('-', 'Builds')):
                continue
            if ARQUIVO.match(c):
                if not any(i.endswith('/' + c) for i in inteiros) and not (RAIZ / c).exists():
                    faltas.append(f'{ficha.name}: arquivo `{c}` não existe')
            elif CODIGO.match(c):
                partes = c.split('(')[0].split('.')
                for i, p in enumerate(partes):
                    dono = tipos.get(partes[i - 1]) if i else None
                    if p not in (vistas if dono is None else dono):
                        faltas.append(f'{ficha.name}: `{c}`: "{p}" não aparece ' + ('no código' if dono is None else f'onde {partes[i - 1]} é declarado'))
            elif '/' in c and ' ' not in c and not c.startswith(('-', '/')):
                if not any(('/' + c.strip('/') + '/') in p for p in pastas) and not any(i.endswith('/' + c) or ('/' + c + '.') in i for i in inteiros):
                    faltas.append(f'{ficha.name}: caminho `{c}` não existe')
    manuais = {p.stem for p in (FICHAS / 'capturas').glob('*.md')}
    tabela = '\n'.join(l for l in (RAIZ / 'AGENTS.md').read_text(encoding='utf-8').splitlines() if l.strip().startswith('|'))
    citados = set(re.findall(r'`(zx[a-z]+)`', tabela))
    faltas += [f'capturas/{m}.md: fora da tabela do AGENTS.md' for m in sorted(manuais - citados)]
    faltas += [f'AGENTS.md: `{m}` sem manual em Docs/Padroes/capturas' for m in sorted(citados - manuais)]
    print('\n'.join(faltas) if faltas else f'padrões em dia: {len(fichas)} fichas')
    return 1 if faltas else 0


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    sys.exit(confere())
