# Padrões do Exzel

Para a IA que vai implementar. Diz como cada sistema funciona e o jeito único de mexer nele, para não ser preciso analisar o jogo inteiro nem inventar outro caminho.

## Como usar
1. Leia [arquitetura](arquitetura.md). Vale para tudo.
2. Ache a tarefa na tabela e leia **só** as fichas dela.
3. Siga a receita e abra o exemplo que ela manda imitar. Vai criar algo que se veja? Procure antes na [biblioteca visual](../Biblioteca-visual.html) (texto em `Tools/Biblioteca/lista.py`).
4. Confira com o que a ficha manda e com o roteiro do `AGENTS.md`: a tabela dele diz quais manuais de `capturas/` ler. Só os da tarefa.
5. Mudou o modo de um sistema funcionar? Atualize a ficha na mesma tarefa.

| Vou mexer em | Ficha |
|---|---|
| Qualquer código | [arquitetura](arquitetura.md) |
| Móvel, casa, objeto, ruína, caverna, lugar novo | [cenario-e-construcoes](cenario-e-construcoes.md) |
| Relevo, estrada, água, árvore, pedra, capim, região nova | [terreno-agua-e-vegetacao](terreno-agua-e-vegetacao.md) |
| Modelar qualquer coisa nova | [modelagem-em-barro](modelagem-em-barro.md), antes da ficha do assunto |
| Bicho, bando, chefe, acampamento inimigo | [criaturas](criaturas.md) |
| Dano, arma, golpe, projétil, elemento, escudo | [combate-e-armas](combate-e-armas.md) |
| Corpo, rosto, cabelo ou roupa de Kaya e Anahí | [herois-e-roupas](herois-e-roupas.md) |
| Andar, correr, nadar, escalar, clipe, pose, câmera | [movimento-e-animacao](movimento-e-animacao.md) |
| Item, mochila, raridade, frasco, material, jornada salva | [itens-inventario-e-salvamento](itens-inventario-e-salvamento.md) |
| Pessoa nova, corpo base, rosto ou roupa de morador | [personagens-humanos](personagens-humanos.md) |
| Morador, conversa, missão, loja | [moradores-dialogos-e-missoes](moradores-dialogos-e-missoes.md) |
| HUD, menu, mapa, tecla, controle, opção de vídeo | [interface-e-entrada](interface-e-entrada.md) |
| Shader, cor, luz, clima, partícula, textura | [shaders-luz-e-efeitos](shaders-luz-e-efeitos.md) |
| Teste, captura, build de prova | [capturas-e-testes](capturas-e-testes.md) |

## Quando algo não bate
- Pedido do dono vale mais que a ficha; ficha vale mais que o hábito de um arquivo isolado.
- Ficha diz uma coisa e o código faz outra: o código é o que existe hoje. Confirme, siga o código e corrija a ficha.
- A ficha não cobre o caso: faça como o sistema mais parecido, acrescente a receita e diga isso na entrega.
- "Em aberto" não é permissão para escolher: se a tarefa depender daquilo, pergunte ao dono.

## Escrever ou mudar uma ficha
Formato e regras em [_modelo](_modelo.md). Ficha nova entra na tabela acima. Antes de encerrar:
```
python Tools/Biblioteca/padroes.py --confere
```
Sai com código 1 se um manual de `capturas/` não estiver na tabela do `AGENTS.md` (ou o contrário), se uma ficha citar classe, membro, arquivo ou link que não existe mais, se faltar uma seção ou se a ficha passar de 220 linhas. Ele não descobre regra que mudou de sentido: isso é de quem mudou o sistema.
