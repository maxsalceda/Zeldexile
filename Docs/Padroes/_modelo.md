# <Sistema>: padrão de implementação

Leia antes de <quando esta ficha vale, em uma linha>.

## Regras
Numeradas, no imperativo, uma frase cada, com o motivo em até uma frase. Só o que é obrigatório e que o código atual já cumpre.

## Como funciona
O caminho do dado até a tela: quem cria, quem atualiza, quem apaga. Classes, arquivos e métodos pelo nome. Unidades, eixos, tempos e limites com o número real.

## Receitas
Uma por tarefa comum ("Acrescentar um X"). Passos na ordem, com o arquivo e o membro de cada passo e um exemplo existente para imitar.

## Não faça
Erros já cometidos ou caminhos antigos que parecem certos, e o que usar no lugar.

## Conferir
Testes (nome da classe) e a captura (`capturas/<marca>.md`) que provam que ficou certo, e o que olhar na imagem.

## Em aberto
O que o código faz de dois jeitos diferentes ou não está decidido. Diga qual dos dois é o mais novo; não invente decisão do dono.

---

# Como escrever uma ficha (não copie esta parte)

- Quem lê é uma IA sem nenhum contexto, prestes a implementar. Depois da ficha ela deve saber onde mexer e o que imitar sem varrer o projeto.
- Até 200 linhas por ficha. Português do Brasil com acentos, frases curtas e diretas.
- A fonte é o código de hoje. Documento em `Docs/` pode estar velho: confirme no código. Não repita o que um documento já explica bem; aponte para ele com link relativo.
- Só afirme o que você leu. Se não confirmou, deixe de fora ou ponha em "Em aberto".
- Nome de código sempre entre crases e exato: `Classe`, `Classe.Membro`, `Arquivo.cs`, `Pasta/Arquivo.cs`. `python Tools/Biblioteca/padroes.py --confere` procura cada um no projeto e falha se não existir.
- Não cite número de linha: muda toda semana. Cite o membro.
- Regra é o que se repete no código ou está escrito em `AGENTS.md`/`Docs`. Hábito visto uma vez não é regra.
