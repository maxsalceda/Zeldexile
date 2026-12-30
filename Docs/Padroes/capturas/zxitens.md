# `-zxitens`: documento de itens, modelos e raridade

**Todo item novo entra sozinho no documento do dono** (`Docs/Itens-do-jogo.html` e `.pdf`: foto, nome no jogo, nome de drop do comando `item` do F8 e de quem é): o build compara a lista de itens com a do documento e, se mudou, abre o jogo
por cerca de um minuto e refaz os dois (`Editor/ItemCatalogue.cs`). Procure no `Logs/build.log` a linha `[itens] documento atualizado`; se vier `[itens] FALHOU`, conserte antes de encerrar: falta foto, o item não chega à mochila
ou `ItemDirectory.OnlyFor` (de quem é cada traje) não combina com os modelos que existem. Item novo precisa estar em um dos catálogos que `Domain/ItemDirectory.cs` lê (armas, trajes, únicos, frascos, materiais); um tipo novo de item se acrescenta lá.
**Só entra no jogo roupa que tem modelo, peça por peça, e uma arma para cada modelo** (o que muda entre duas espadas é a força e os atributos): a captura `-zxitens` falha se não for assim.
Quem só mudou o **modelo** de um item que já existia roda `bash Tools/Itens/refaz.sh [pasta do build]`. A captura é `-zxitens`: salva `<nome>-foto-<drop>[-<herói>]`, `<nome>-lista.json`, `<nome>-console` e `<nome>-mochila`.
