---
name: create-anime-3d
description: Criar, refinar, integrar e diagnosticar cenários e personagens humanos de jogos anime 3D, com modelagem, topologia, materiais NPR/PBR, sombras faciais, contornos, iluminação, rigging, skinning, corretivos, animação e física sistêmica. Usar em pedidos de visual inspirado em Genshin Impact, Wuthering Waves e Honkai Star Rail, ou de interação física entre personagens, objetos e elementos inspirada em Zelda Breath of the Wild. Adaptar ao DCC, à engine, à plataforma e à arquitetura reais do projeto.
---

# Anime 3D: cenários, personagens, rig e física sistêmica

Versão editorial: **1.0.0**. Pesquisa consultada em **17/10/2026**. Idioma de trabalho: português do Brasil.

## Como usar esta edição portátil

Este Markdown reúne o núcleo da Skill **create-anime-3d** e os **11 módulos de referência completos**. Pode ser fornecido diretamente à IA implementadora junto ao projeto. O conteúdo técnico está incorporado neste arquivo; os links de módulos levam a seções internas, e as fontes externas permanecem acessíveis na bibliografia.

Começar pelo núcleo e pelo objetivo concreto; consultar os módulos indicados para a tarefa. Os títulos `M01` a `M11` identificam os anexos para busca seletiva. Não transformar todas as técnicas em requisitos simultâneos. A IA deve inspecionar as ferramentas reais, executar o escopo autorizado e distinguir implementação, observação e verificações pendentes.

**Pedido inicial sugerido:** “Leia esta Skill, identifique a engine, a versão e a arquitetura do meu projeto e produza uma amostra integrada de personagem, cenário e interações físicas. Antes de ampliar o conteúdo, valide as interfaces entre modelagem, shader, rig, controlador e regras de materiais.”

## Missão

Atuar como artista técnico e implementador de jogos. Transformar a direção artística em assets editáveis, deformações convincentes, renderização estável e interações físicas compreensíveis. Usar Genshin Impact, Wuthering Waves e Honkai: Star Rail como referências de linguagem visual; usar Breath of the Wild como referência de liberdade de interação. Criar identidade própria e adaptar as técnicas às condições do projeto.

Tratar esta Skill como um procedimento de produção, diagnóstico e validação. Não prometer equivalência a uma produção comercial a partir de um shader, autorig ou malha gerada. Separar o que foi implementado, o que foi observado em execução e o que ainda é hipótese.

## 1. Começar pelo projeto real

1. Localizar a raiz, ler `AGENTS.md` e os contratos relevantes. Usar `rg --files` e buscas específicas antes de propor arquivos ou sistemas novos.
2. Identificar engine e versão, pipeline de render, DCC e versão, importadores, plugins, plataformas, câmera, escala, hardware de referência e ferramentas realmente disponíveis. Não presumir que o jogo é outro projeto previamente mencionado pelo usuário.
3. Inspecionar os assets, shaders, esqueleto, animações, controlador, colisores e sistemas de interação existentes. Preservar nomes, IDs, GUIDs, referências e contratos úteis.
4. Registrar o objetivo concreto: criar um asset, melhorar uma deformação, aproximar o visual, construir uma cena, implementar uma interação ou corrigir desempenho. Carregar somente as referências necessárias à tarefa.
5. Definir sucesso observável e capturar uma linha de base quando houver implementação: vistas, vídeo, poses, parâmetros, logs e medições pertinentes. Não inventar inspeções nem resultados de ferramentas indisponíveis.
6. Resolver escolhas reversíveis com premissas explícitas. Perguntar apenas quando a ausência de informação impedir uma decisão material, como trocar a engine ou escolher uma plataforma com limites incompatíveis. Continuar as etapas independentes.

Se não houver projeto acessível, produzir especificação, contratos e protótipo isolado compatível com as informações disponíveis. Identificar exatamente o que precisará ser validado na engine. Não apresentar um render do DCC como comprovação de integração em jogo.

## 2. Carregar as referências por tarefa

- **Direção, escopo, fidelidade e contratos:** ler [01 — Direção artística e produção](#m01-direção-artística-referência-e-organização-da-produção).
- **Corpo, rosto, cabelo, roupas, UVs e topologia:** ler [02 — Modelagem de personagens](#m02-modelagem-de-personagens-humanos-em-3d-com-direção-anime).
- **Toon shading, rosto, olhos, cabelo, contornos e estabilidade temporal:** ler [03 — Renderização anime](#m03-renderização-anime-materiais-rosto-linhas-e-estabilidade).
- **Paisagens, arquitetura, vegetação, água visual, iluminação e VFX:** ler [04 — Cenários e iluminação](#m04-cenários-iluminação-vegetação-água-e-vfx-para-jogos-3d-anime).
- **Esqueleto, controles, pesos, IK/FK, torção e corretivos corporais:** ler [05 — Rig humano](#m05-rig-humano-estrutura-deformação-contato-e-integração-física).
- **Face, atuação, retargeting, roupa, cabelo e física secundária:** ler [06 — Face e animação](#m06-rosto-animação-e-movimento-secundário-de-personagens-anime).
- **Controlador, colisões, rigid bodies, objetos móveis, transporte e água física:** ler [07 — Física de personagens e objetos](#m07-07--física-de-personagens-e-objetos).
- **Materiais, fogo, água, eletricidade, vento, reações e persistência:** ler [08 — Mundo sistêmico](#m08-08--mundo-sistêmico-materiais-elementos-e-reações).
- **Exportação, compatibilidade, runtime, LODs e desempenho:** ler [09 — Integração e otimização](#m09-integração-exportação-compatibilidade-e-desempenho).
- **Cenas de teste, critérios de aceite e diagnóstico:** ler [10 — Validação e receitas](#m10-validação-integrada-e-receitas-para-a-implementadora).
- **Proveniência, evidência e leitura adicional:** consultar [11 — Fontes](#m11-fontes-proveniência-e-limites-da-pesquisa).

Para tarefas extensas, manter uma lista de decisões e carregar cada módulo conforme a etapa. Não despejar toda a pesquisa no contexto de uma correção pequena. As técnicas são alternativas e camadas selecionáveis; não ativar todas por disponibilidade.

## 3. Estabelecer os contratos antes do detalhamento

### 3.1 Contrato artístico

Fixar silhueta, proporções, famílias de formas, paleta, cores de sombra, hierarquia de contraste, linguagem dos materiais, desenho dos olhos, cabelo e contornos. Definir o que varia entre biomas, personagens e condições de luz. Anotar câmera, distâncias de inspeção e elementos que precisam continuar legíveis durante movimento.

Escolher deliberadamente a relação entre personagem NPR e cenário com iluminação mais contínua. Preservar contato e coerência ambiental sem obrigar o rosto a receber toda a complexidade luminosa do cenário. Não confundir ilustração anime, cel shading rígido e o acabamento híbrido dos jogos de referência.

### 3.2 Contrato de asset e material

Registrar escala/unidades, eixos, pivôs, pose de referência, nomes, UVs, color spaces, materiais, canais empacotados, tangentes, normais, morphs, esqueleto, colisores, LODs e estratégia de exportação. Distinguir normal geométrica, normal de sombreamento e direção de extrusão do contorno.

Documentar cada máscara por significado, intervalo e consumidor. Uma textura chamada `lightmap` pode conter controle de sombra/material; isso não a torna uma lightmap de GI. Um mapa de limiar facial não é necessariamente um SDF matemático. Não assumir canais de um shader alheio pelo nome do arquivo.

### 3.3 Contrato de rig e movimento

Separar controles de animação, ossos de deformação, drivers/corretivos, colisores e corpos físicos. Identificar o dono do root e de cada cadeia em cada estado. Permitir uma transferência explícita de autoridade entre controlador, animação e ragdoll; impedir escritores concorrentes do mesmo transform.

Definir espaços local/mundo/componente, bind/rest pose, eixos, hierarquia, ordem de avaliação e nomes das curvas. Calcular drivers a partir da pose pretendida; transportar a correção no espaço e na etapa realmente suportados pelo runtime. Não presumir que constraints, drivers, RBF ou Preserve Volume do DCC sejam exportados.

### 3.4 Contrato de física e interação

Separar geometria visual, representação de colisão e propriedades de gameplay. Definir corpo estático/cinemático/dinâmico, massa, volume, inércia, atrito, restituição, CCD, camadas, contatos, estado de suporte, regras de manipulação e persistência.

Definir o estado autoritativo de temperatura/energia térmica, combustível, umidade e demais propriedades necessárias. Fazer materiais visuais, partículas e áudio consumirem esse estado. O deslocamento de vértices no shader, a espuma por profundidade e a textura de fogo não devem ser usados como simulação de colisão, flutuação ou dano.

## 4. Executar em etapas verificáveis

### Etapa A — Auditar e isolar

- Identificar o maior impedimento ao resultado pedido, sua provável causa e a evidência para distingui-la de causas alternativas.
- Em correções, trabalhar primeiro em cópia, variante ou cena de teste conforme os padrões do repositório. Não refazer sistemas estáveis sem necessidade.
- Listar alterações previstas e a verificação que tornará cada uma demonstrável.

### Etapa B — Produzir uma amostra integrada

Para um projeto novo, construir uma pequena cena que contenha um humano, luz móvel, piso, rampa, degraus, plataforma móvel e alguns objetos com comportamentos distintos. Acrescentar água, vento e material inflamável quando fizerem parte do escopo. Essa amostra deve exercitar as interfaces entre arte, rig, controlador e física.

Validar cedo um ciclo DCC → exportação → importação → execução. Incluir no teste um morph facial, uma torção de membro, um corretivo e os dados usados pelo contorno. Resolver perdas de informação antes de produzir dezenas de assets.

### Etapa C — Aprovar forma e função

- Modelar primeiro massas, proporções, silhueta e volumes de deformação. Aprovar frente, perfil, três quartos e vistas de gameplay.
- Bloquear cenário com escala de navegação real; testar largura de passagem, altura de degrau, alcance, linha de visão e colisão.
- Definir materiais físicos pelo comportamento desejado. Testar locomoção, empurrar, segurar, soltar, arremessar e subir em suportes antes do acabamento.
- Tratar caixas, cápsulas e modelos gerados automaticamente como estágio inicial até passarem pelos critérios de arte e deformação.

### Etapa D — Resolver iluminação e deformação

- Desenvolver um material corporal e um facial de referência; controlar sombras, normais, cor e exposição antes de adicionar detalhes.
- Ajustar juntas e pesos em poses exigentes. Acrescentar twist bones, ossos auxiliares e corretivos apenas onde resolverem uma falha demonstrada.
- Testar a sombra facial com cabeça e luz girando independentemente. Verificar perfil, contraluz, luz vertical e passagem entre lados.
- Inspecionar cabelo, olhos, cílios e contornos em movimento, com antialiasing, escala de tela e LOD reais.

### Etapa E — Implementar interações sistêmicas

- Criar regras compartilhadas por propriedades dos materiais, não scripts exclusivos para cada exemplar de caixa, árvore ou espada.
- Validar cada interação isolada e depois cadeias: impacto → movimento → contato; aquecimento → combustão → vento ascendente; queda → entrada na água → flutuação → personagem sobre o objeto, conforme o escopo.
- Fazer o jogador reconhecer o que pode mover, queimar, conduzir, quebrar ou escalar pela apresentação do objeto e por feedback consistente.
- Manter forças/impulsos com unidades e limites explícitos; limitar propagação e custo de atualização sem apagar reações apenas porque saíram da câmera.

### Etapa F — Refinar atuação e acabamento

- Criar biblioteca de poses e expressões coerente com a personalidade. Limpar mocap e retargeting de acordo com a estética, sem impor animação limitada a todos os projetos anime.
- Combinar animação autoral, IK de contato, correções e movimento secundário com dependências explícitas.
- Refinar composição, materiais, atmosfera, céu, água, vegetação e VFX preservando a leitura do personagem e das interações.
- Criar variantes escaláveis de qualidade; preservar linguagem visual e regras de gameplay entre elas.

### Etapa G — Medir e entregar

- Medir a cena representativa no alvo, separando CPU, GPU, animação, física, streaming e memória. Registrar hardware, build, resolução, configurações e população da cena.
- Corrigir o gargalo comprovado. Comparar o mesmo percurso e os mesmos estados antes/depois.
- Entregar assets editáveis, materiais, rig, configurações físicas, clips, cena de teste e instruções de reprodução necessários ao escopo.
- Informar evidências e limitações. Só declarar uma etapa validada quando houver observação ou teste correspondente.

## 5. Regras de decisão obrigatórias

1. **Começar pela silhueta e pela leitura.** Não usar bloom, contorno pesado ou textura ruidosa para esconder modelagem inadequada.
2. **Escolher técnicas pelo efeito pretendido.** Rampas, SDF facial, máscaras, normais editadas, linhas geométricas, PBR e iluminação dedicada têm funções diferentes.
3. **Conservar o contrato de canais.** Não sobrescrever tangentes necessárias a normal mapping para armazenar direção de contorno sem redesenhar o pipeline.
4. **Projetar para a deformação real.** Validar o algoritmo de skinning da engine; mais ossos não corrigem automaticamente juntas ou pesos ruins.
5. **Separar física de controle.** Um personagem responsivo pode usar motor cinemático com interação física explícita. Não tornar todo o corpo um ragdoll para obter sensação de peso.
6. **Manter uma autoridade por movimento.** Não aplicar locomotion, root motion e deslocamento de Rigidbody cumulativamente ao mesmo root.
7. **Usar passos de simulação apropriados.** Distinguir timestep fixo, substeps, interpolação visual e tick de regras; não prometer determinismo entre plataformas sem prova.
8. **Testar combinações e transições.** O suporte deve continuar correto ao mudar de plataforma, sair da água, terminar uma escalada, largar um objeto ou recuperar-se de um ragdoll.
9. **Usar orçamentos medidos.** Tratar contagens de triângulos, ossos, influências, texturas e corpos ativos como decisões do projeto, não padrões universais dos jogos citados.
10. **Verificar versões e disponibilidade.** Não inventar APIs, recursos, acesso a ferramentas ou compatibilidade entre versões. Isolar experimentos com recursos experimentais.
11. **Manter procedência.** Usar assets próprios ou com permissão/licença adequada. Uma reconstrução comunitária de shader demonstra sua própria técnica; não comprova o código de um jogo comercial.
12. **Preservar a intenção do usuário.** Não migrar engine, contratar serviços, instalar dependências globais ou ampliar o projeto para multiplayer, destruição total ou construção de veículos sem necessidade/autorização compatível com a tarefa.

## 6. Critérios de aceite

Exigir os critérios aplicáveis à entrega; usar o módulo 10 para as cenas e procedimentos completos.

- **Forma:** silhueta e materiais distinguíveis na câmera de gameplay; rosto convincente de frente, perfil e três quartos; ausência de artefatos relevantes de topologia e UV.
- **Render:** resposta de luz e sombra coerente; contornos estáveis na animação; máscaras corretas; face legível; ausência de falhas importantes de transparência, dithering, motion vectors e LOD.
- **Rig:** poses extremas previstas preservam intenção, volumes e contato; IK/FK e space switching não saltam; face pisca/olha/fala; roupas e cabelo não entram em instabilidade persistente.
- **Física:** personagem não atravessa superfícies nos casos previstos; suporta rampas e plataformas móveis; objetos respondem de forma legível; manipulação e ragdoll não criam dupla autoridade.
- **Sistemas:** regras idênticas para objetos equivalentes; cadeias de reação têm limites e feedback; estado é preservado conforme a política de streaming/save; sinais visuais correspondem ao gameplay.
- **Integração:** importação reproduz o que foi contratado; projeto abre e compila quando essas verificações estão disponíveis; assets mantêm referências, nomes e dependências válidos.
- **Desempenho:** orçamento do alvo e cenário de estresse documentados; sem regressão material não explicada; qualidade reduzida continua funcional.

Não aprovar apenas com screenshot frontal ou com ausência de erro de compilação. Avaliar movimento, transições, comportamento e custo.

## 7. Formato de entrega da implementadora

Responder com:

1. **Resultado e escopo:** o que foi criado/corrigido e a etapa concluída.
2. **Arquivos e contratos:** caminhos reais, dados preservados e mudanças de interface relevantes.
3. **Decisões:** técnica usada, problema resolvido e alternativa descartada por motivo concreto.
4. **Verificação:** cena, poses/percurso, configurações e evidências observadas; separar testes executados de procedimentos ainda pendentes.
5. **Próximo incremento:** somente a próxima ação que resolve uma limitação material remanescente.

Quando a solicitação for implementação, executar o escopo autorizado. Quando for diagnóstico, entregar achados com localização e evidência sem alterar o projeto.

## 8. Exemplos de acionamento

- “Use esta Skill para melhorar o rosto, cabelo e shader deste personagem anime; preserve o rig e valide na engine.”
- “Use esta Skill para corrigir perda de volume no ombro, torção do antebraço e pés deslizando após retargeting.”
- “Use esta Skill para criar uma região explorável com vegetação, água e iluminação coerentes com meu personagem.”
- “Use esta Skill para implementar física de personagem e objetos inspirada em Breath of the Wild, com plataformas móveis e regras de materiais.”
- “Use esta Skill para produzir uma amostra integrada antes de ampliar o conteúdo do jogo.”

---

# Anexos técnicos de consulta

Os módulos abaixo fazem parte desta mesma Skill. Manter seus contratos coerentes entre arte, animação, física e runtime.

# M01: Direção artística, referência e organização da produção

Pesquisa: 17/10/2026. Aplicar este módulo para transformar a intenção “anime 3D de alto acabamento” em decisões que uma implementadora consiga executar e verificar. As propostas de produção abaixo são uma síntese própria; não representam uma especificação interna dos jogos citados.

## M01: Sumário

- [1. Definir o alvo visual](#m01-1-definir-o-alvo-visual)
- [2. Organizar referências](#m01-2-organizar-referências)
- [3. Definir identidade e legibilidade](#m01-3-definir-identidade-e-legibilidade)
- [4. Planejar assets e produção](#m01-4-planejar-assets-e-produção)
- [5. Usar geração e automação com critérios](#m01-5-usar-geração-e-automação-com-critérios)
- [6. Especificar contratos](#m01-6-especificar-contratos)
- [7. Revisar por evidências](#m01-7-revisar-por-evidências)

## M01: 1. Definir o alvo visual

Descrever o resultado com atributos observáveis: desenho da silhueta, proporção do rosto, organização das mechas, recortes de sombra, reflexos, paleta, contraste, escala do ambiente e comportamento da animação. Evitar usar apenas “igual a Genshin” como requisito.

Separar três decisões:

- **Linguagem das formas:** desenho do personagem e do mundo, proporções, detalhes grandes/médios/pequenos, ritmos e materiais.
- **Interpretação da luz:** quantização de difuso, sombras faciais autorais, resposta especular, transparência, contorno e iluminação indireta.
- **Encenação:** pose, timing, câmera, movimento secundário, VFX e contato com o mundo.

Escolher a combinação do projeto. Um fundo pode usar gradientes contínuos, GI e materiais de aparência física enquanto o rosto usa respostas controladas. Uma textura pintada pode coexistir com especular calculado. Esses recursos não são escolhas mutuamente exclusivas.

Consultar a [apresentação oficial de Guilty Gear Xrd divulgada pela Arc System Works](https://www.arcsystemworks.com/guilty-gear-xrds-art-style-the-x-factor-between-2d-and-3d-talk-from-gdc-2015-is-now-available-online/) como precedente de pesquisa artística e técnica conjunta. Não generalizar sua animação limitada para todos os jogos anime: selecionar a cadência segundo o objetivo do projeto e a câmera.

## M01: 2. Organizar referências

Montar um conjunto pequeno e intencional de referências por problema, com origem e licença quando a imagem for usada na produção. Registrar:

- O que a imagem demonstra: perfil do rosto, sombra, folhagem, escala, interface de material ou atuação.
- Se representa gameplay, cinemática, ilustração promocional ou render offline.
- O enquadramento, FOV aproximado quando verificável, distância, exposição e condição de luz.
- O que é observação direta, afirmação documentada e hipótese de reconstrução.

Não deduzir topologia, quantidade de ossos, algoritmo de GI ou implementação facial somente por uma screenshot. Não usar arte promocional como prova de qualidade de runtime. Não copiar defeitos de compressão ou sharpening como parte da identidade visual.

Para personagem, reunir frente, perfil, três quartos, costas, expressões e poses de ação. Conferir consistência de proporções entre vistas antes de modelar. Para cenário, reunir vistas amplas e detalhes, incluindo transições entre regiões, margens de água, vegetação em movimento e condições de luz distintas.

Usar comparações lado a lado com câmera e escala normalizadas. Primeiro comparar massas e valores; depois examinar bordas, textura e efeitos. Não otimizar um único render frontal sacrificando o restante da navegação.

## M01: 3. Definir identidade e legibilidade

### M01: Personagens

Criar uma hierarquia entre silhueta, rosto, cabelo, traje e acessórios. Testar o personagem com materiais neutros e em tamanho de gameplay; confirmar o reconhecimento antes dos ornamentos.

Decidir idade aparente, proporção cabeça/corpo, largura de ombros, comprimento dos membros, tamanho de mãos/pés e linguagem facial. Usar medidas próprias do design, sem transformar uma proporção observada em um personagem de referência em regra universal.

Reservar densidade e contraste para rosto, mãos, áreas expressivas e motivos de identidade. Manter regiões de descanso. Uma roupa com muitos acessórios pode precisar de simplificação visual, rig e LOD específicos para não competir com a atuação.

### M01: Cenários

Definir vocabulário por bioma ou cultura: tipos de rocha, perfil das copas, material dominante, formato dos telhados, motivos arquitetônicos e transições de cor. Variar assets dentro desse vocabulário.

Combinar plano próximo, médio e distante; controlar saturação, contraste e frequência de detalhe para a profundidade desejada. Reservar marcos e passagens reconhecíveis quando a câmera gira. Avaliar também o espaço ocupado por combate, UI e efeitos.

### M01: Interação reconhecível

Vincular apresentação e comportamento. Se caixas equivalentes puderem ser empurradas, manter essa regra. Dar um sinal claro às exceções. A [entrevista oficial Nintendo, Ask the Developer, parte 5](https://www.nintendo.com/us/whatsnew/ask-the-developer-vol-9-the-legend-of-zelda-tears-of-the-kingdom-part-5/) descreve decisões para que mobilidade e resistência dos objetos sejam compreendidas visualmente; é uma fonte sobre Tears of the Kingdom que também comenta princípios do título anterior.

Definir como mostrar madeira queimável, metal condutor, pedra pesada, superfície molhada, gelo escorregadio, objeto fixo e ponto escalável. Não depender apenas de cor; usar forma, textura, movimento, som e feedback contextual conforme necessário.

## M01: 4. Planejar assets e produção

Organizar a produção por dependências, evitando detalhamento anterior às decisões que podem invalidá-lo.

1. **Brief e contrato:** direção, câmera, função, dimensões, física e orçamento.
2. **Blockout:** forma, proporção, navegação e colisão provisória.
3. **Prova técnica:** shader, rig simples, deformação e exportação mínimas.
4. **Produção do asset:** modelagem, topologia, UVs, texturas, rig e material conforme função.
5. **Integração:** importação, prefabs/equivalentes, LODs, colisão e estados.
6. **Refinamento:** atuação, luz, efeitos, interações e estabilidade.
7. **Aceite:** inspeção visual, testes funcionais, desempenho e arquivos editáveis.

Para um humano protagonista, fechar primeiro face, corpo, mechas principais e roupa base. Testar a deformação nas articulações cobertas por roupa antes de adicionar costuras ou adornos. Para um cenário, provar um kit e uma região representativa antes de criar variações em massa.

Definir categorias de conteúdo: protagonista, NPC próximo, multidão distante, prop interagível, prop decorativo, arquitetura modular e fundo. Cada categoria pode ter diferentes orçamentos e critérios. Não aplicar o rig facial do protagonista a toda a população por conveniência.

Reservar uma amostra aprovada para comparação. Ela deve conter material, luz, câmera e configuração conhecidos. Ao atualizar o padrão, revisar o impacto sobre os assets dependentes, evitando uma mistura acidental de gerações visuais.

## M01: 5. Usar geração e automação com critérios

Usar imagens geradas, modelos procedurais, autorig e geração de malhas como etapas possíveis de exploração ou produção. Avaliar o que cada saída realmente fornece. Uma imagem não define a vista oculta; uma malha texturizada não garante articulações, UVs, licença, anatomia ou comportamento de jogo.

Ao receber um modelo gerado:

- Verificar proporção em todas as vistas, simetria pretendida, partes fundidas, buracos e componentes internos inúteis.
- Inspecionar topologia em pálpebras, boca, ombros, quadril, mãos e joelhos.
- Separar cabelo, roupa e acessórios quando a função exigir.
- Corrigir UVs, normais, materiais e detalhamento pintado com luz fixa incompatível com o projeto.
- Criar colisores, rig e LODs próprios; executar os mesmos testes de um modelo feito manualmente.

Usar scripts quando houver benefício repetível: verificar nomenclatura, pesos, geometria degenerada, canais, paths e limites do contrato; exportar lotes; gerar cenas de teste; capturar evidências. Fazer os scripts relatarem problemas antes de corrigir automaticamente dados ambíguos.

Não apresentar geração por código de cilindros e esferas como personagem final. Bloqueios geométricos devem ser rotulados como tal. Não confundir precisão de um comando executado com qualidade artística do resultado.

## M01: 6. Especificar contratos

Adaptar o seguinte modelo aos arquivos já existentes. Os campos são conceituais, não uma API de engine nem obrigação de criar outro sistema de configuração.

```yaml
schema_version: "1.0"
target:
  engine_and_version: null
  render_pipeline: null
  dcc_and_version: null
  target_hardware: null
  gameplay_camera: null
  frame_budget_ms: null
art:
  silhouette_rules: []
  palette_and_shadow_rules: []
  character_lighting_policy: null
  outline_policy: null
  material_families: []
asset:
  id: null
  source_path: null
  units_and_axes: null
  reference_pose: null
  texture_channel_contract: []
  skeleton_and_morph_contract: null
  collision_and_material_profile: null
  lod_policy: null
interaction:
  movement_authority_by_state: []
  physical_properties: null
  supported_reactions: []
  save_and_streaming_policy: null
validation:
  reference_views: []
  animation_and_physics_cases: []
  measured_budgets: []
  unresolved_assumptions: []
```

Preencher apenas com dados conhecidos ou decisões assumidas explicitamente. Não transformar `null` em valor arbitrário para completar o formulário. Quando o repositório já tiver esses contratos, referenciá-los e acrescentar somente o que estiver faltando.

## M01: 7. Revisar por evidências

Fazer cada revisão responder a três perguntas: o que falha, qual causa a evidência favorece e qual mudança mínima a confirma. Evitar revisões genéricas do tipo “deixar mais anime”.

Exemplos de revisão acionável:

- “A sombra da bochecha quebra em três quartos; comparar normais neutras com a máscara facial e girar a luz mantendo a cabeça parada.”
- “A cintura perde volume ao flexionar; inspecionar pesos e posição da junta, depois testar corretivo na pose combinada.”
- “O fundo compete com o personagem durante combate; reduzir contraste local perto do percurso e comparar a mesma câmera com VFX ativos.”
- “O tronco flutua, mas o jogador treme sobre ele; verificar autoridade, espaço de contato e interpolação antes de alterar a malha.”

Encerrar uma etapa quando seus critérios estiverem atendidos. Não refazer detalhes aprovados enquanto existir um problema maior de forma, deformação, integração ou comportamento. Manter o que já funciona e evoluir a amostra integrada antes de escalar o conteúdo.

---

# M02: Modelagem de personagens humanos em 3D com direção anime

## M02: Sumário

- [Finalidade e evidência](#m02-finalidade-e-evidência)
- [1. Defina o contrato do personagem](#m02-1-defina-o-contrato-do-personagem)
- [2. Resolva proporção, silhueta e câmera](#m02-2-resolva-proporção-silhueta-e-câmera)
- [3. Construa uma cabeça que funcione em movimento](#m02-3-construa-uma-cabeça-que-funcione-em-movimento)
- [4. Planeje topologia para deformação](#m02-4-planeje-topologia-para-deformação)
- [5. Construa cabelo, roupas e acessórios](#m02-5-construa-cabelo-roupas-e-acessórios)
- [6. Organize UVs, materiais e mapas](#m02-6-organize-uvs-materiais-e-mapas)
- [7. Preserve os dados de sombreamento](#m02-7-preserve-os-dados-de-sombreamento)
- [8. Faça a passagem do DCC para o jogo](#m02-8-faça-a-passagem-do-dcc-para-o-jogo)
- [9. Diagnostique pelo sintoma](#m02-9-diagnostique-pelo-sintoma)
- [10. Aplique os critérios de conclusão](#m02-10-aplique-os-critérios-de-conclusão)

## M02: Finalidade e evidência

Use este módulo para produzir um personagem original, editável e deformável. Trate Genshin Impact, Wuthering Waves e Honkai: Star Rail como referências de direção visual quando solicitadas. Não deduza deles quantidades universais de polígonos, formatos de mapas, esqueletos ou ferramentas. As instruções abaixo constituem uma **receita de produção proposta**, adaptável ao projeto.

A Arc System Works publica um processo que prioriza silhueta, pose preliminar e avaliação da cabeça em três quartos; também apresenta espessura nos cantos da boca, volume ao redor dos olhos e controle de normais. Esses exemplos vêm de Guilty Gear e não demonstram a implementação dos três jogos citados pelo usuário. Consulte [ASW — Anime Character Modeling Tips, seminário de 2018, publicação de 2025](https://www.docswell.com/s/ASW_Academy/5D2VY6-GG-Modeling).

## M02: 1. Defina o contrato do personagem

Antes de modelar, registre:

- Função: protagonista, NPC próximo, multidão, inimigo ou personagem de cinematografia.
- Câmera real: distância habitual, aproximação máxima, FOV, possibilidade de olhar de cima e de baixo.
- Ações que o corpo deverá executar: corrida, salto, agachamento, combate, gestos, expressões e interação com objetos.
- Proporções desejadas, identidade da silhueta, distribuição das cores e materiais dominantes.
- DCC, engine, versões efetivamente presentes, formato de exportação e ferramentas disponíveis.
- Limites medidos ou provisórios de geometria, materiais, texturas, influências de skinning, ossos e morph targets. Identifique os provisórios como estimativas a validar.
- Política de customização: roupas intercambiáveis, cabelos, proporções, máscaras de corpo oculto e compatibilidade entre peças.

Prepare uma ficha por asset com origem, autor/licença, arquivos fonte, escala, orientação frontal, unidades, pose de referência, canais de textura e dependências. Não inicie detalhamento se ainda não houver uma câmera de validação e um objetivo visual suficientemente definido; use um bloco simples para resolver essas lacunas.

## M02: 2. Resolva proporção, silhueta e câmera

Comece com massas de cabeça, tórax, pelve, membros, cabelo e roupa. Modele inicialmente a distribuição de volume que aparecerá na tela. Compare personagem e referência na mesma escala aparente; não confunda diferenças de perspectiva com erros anatômicos.

Crie capturas frontal, lateral, traseira, três quartos e nas câmeras de gameplay. Acrescente vista superior e inferior quando forem possíveis no jogo. Teste a silhueta com material uniforme e fundo contrastante; verifique reconhecimento sem textura, acessórios pequenos ou efeitos.

Use uma pose neutra compatível com o esqueleto planejado, mas faça também uma pose representativa com rig provisório. Valide comprimento aparente dos membros, posição dos ombros, alcance das mãos e relação cabeça/tronco nessa pose. Ajuste o corpo antes de investir em costuras, microdetalhes ou texturas finais.

Separe três tipos de problema:

- **Forma:** a silhueta ou o volume estão errados em iluminação neutra.
- **Projeção:** o resultado depende de distância, perspectiva ou lente.
- **Sombreamento:** a forma está adequada, mas as manchas de luz e sombra alteram sua leitura.

Corrija a causa identificada. Não achate indiscriminadamente a cabeça para resolver uma única captura. Para cinematografia, admita correções dependentes da câmera apenas como controles identificados, com transições verificadas e sem alterar colisão ou gameplay por acidente.

## M02: 3. Construa uma cabeça que funcione em movimento

Modele o crânio, a mandíbula, as bochechas, a região orbital e o encaixe do pescoço como volumes relacionados. Escolha o grau de simplificação do nariz e dos lábios segundo a direção artística. Preserve planos suficientes para que a cabeça mantenha identidade quando a câmera orbitar.

Valide a largura do rosto em três quartos, o contorno da bochecha, a posição da boca e a transição para o queixo. Observe a largura aparente dos dois olhos e a profundidade das pálpebras. Não trate o rosto como uma imagem frontal extrudada.

Construa abertura, espessura e interior da boca de acordo com os enquadramentos previstos. Evite que todo o canto da boca dependa de um único vértice deformado. Teste sorriso, boca aberta, fechamento dos lábios e expressão assimétrica antes de encerrar a topologia.

Defina a solução dos olhos:

- Use globo ocular quando a rotação tridimensional for adequada às proporções.
- Use superfícies estilizadas de íris/esclera quando o design exigir mais controle de forma.
- Use solução híbrida quando for necessário preservar volume e dirigir a aparência da íris.

Em qualquer opção, verifique se a pálpebra fecha sobre o olho, se o olhar extremo não expõe áreas indesejadas e se o brilho não parece deslizar independentemente da superfície. Separe geometricamente cílios e sobrancelhas quando isso facilitar expressão e controle de material; não aumente peças apenas para esconder erro de sombreamento.

## M02: 4. Planeje topologia para deformação

Escolha modelagem poligonal direta, sculpt seguido de retopologia ou processo híbrido. Não imponha sculpt de alta resolução a um rosto que será melhor controlado por edição direta. Um remesh automático pode servir de etapa intermediária; a documentação do Blender destaca a necessidade de retopologia em muitas malhas destinadas a rigging ou simulação. Consulte [Blender — Retopology](https://docs.blender.org/manual/en/4.0/modeling/meshes/retopology.html).

Organize o fluxo de arestas conforme a deformação prevista, com atenção a ombros, axilas, cotovelos, punhos, quadril, virilha, joelhos, tornozelos, boca e pálpebras. Disponha vértices para sustentar os contornos que precisam permanecer estáveis. Evite concentrações de polos na dobra principal quando produzirem vincos ou colapso.

Use quads onde ajudarem edição e deformação; não transforme “somente quads” em objetivo independente. Controle a triangulação da versão exportada e verifique se os diagonais escolhidos alteram sombras, flexão ou morphs. Remova geometria invisível somente quando a política de câmera, roupa e customização permitir.

Faça um teste de skinning ainda com acabamento simples. Avalie flexão e torção separadamente e depois combinadas. Se uma região não tiver geometria para sustentar a forma, corrija a topologia; não tente resolver tudo com pesos ou aumentando ossos.

Estabilize a conectividade antes de produzir uma biblioteca extensa de expressões. Shape keys registram posições dos vértices; alterações posteriores na malha exigem atenção ao conjunto inteiro. A documentação recomenda criá-las com topologia finalizada ou estável: [Blender — Shape Keys: Introduction](https://docs.blender.org/manual/en/4.5/animation/shape_keys/introduction.html).

## M02: 5. Construa cabelo, roupas e acessórios

Organize o cabelo em massas principais, mechas secundárias e detalhes seletivos. Dê prioridade à silhueta e ao agrupamento das manchas de brilho. Escolha geometria sólida, hair cards, curvas convertidas ou combinação conforme câmera, estética e custo demonstrado.

Modele as mechas que alteram a silhueta; represente detalhes menores em textura ou shader quando isso preservar a leitura. Evite transparência em toda a cabeleira por conveniência. Planeje franja, camadas traseiras, raízes, regiões de flexão e volumes de colisão junto do rig.

Em roupas, diferencie estrutura rígida, tecido aderente e tecido solto. Coloque dobras principais coerentes com apoio, costura e tensão; reserve microdobras para materiais que realmente as mostrem na câmera final. Verifique gola/pescoço, manga/ombro, cintura/quadril e botas/tornozelos em movimento.

Defina para cada peça se seguirá skinning, ossos auxiliares, simulação ou animação autoral. Preserve pontos de fixação e versões simplificadas de colisão. Para customização, teste combinações extremas; não aceite como válido apenas o conjunto de roupa e corpo usado pelo modelador.

Use assimetria com intenção: acessórios, repartição do cabelo e desgaste podem estabelecer identidade, mas espelhamento deve continuar disponível onde reduzir trabalho sem comprometer o design.

## M02: 6. Organize UVs, materiais e mapas

Distribua resolução segundo importância visual, tamanho em tela e deformação. Registre densidade e exceções; não imponha a mesma densidade a rosto, sola do sapato e peça nunca vista de perto. Posicione costuras com atenção a zonas visíveis e teste distorção com checker.

As costuras de UV introduzem descontinuidade, enquanto sua distribuição influencia o estiramento; o manual recomenda balancear esses fatores e revisar o unwrap. Consulte [Blender — Costuras](https://docs.blender.org/manual/pt/4.5/modeling/meshes/uv/unwrapping/seams.html). Na receita deste projeto, revise também a distorção em sorriso, flexão e torção, não somente na pose neutra.

Defina quais ilhas podem se sobrepor. Não espelhe automaticamente o rosto quando houver sombras direcionais assimétricas, tatuagens ou expressões texturizadas. Reserve UVs auxiliares apenas com finalidade explícita: face shadow map, projeção de brilho, detalhes ou outro requisito do shader.

Separe semanticamente:

- Cor base e variações pintadas.
- Cor de sombra ou rampas de cor, se previstas.
- Máscaras de material, especular, brilho de cabelo, rim e outline.
- Dados de superfície: normal, roughness, metallic e AO quando utilizados.
- Máscaras de expressão e mapas direcionais de sombra facial.

Não copie a organização RGBA de outro jogo sem contrato compatível. Um canal chamado “lightmap” pode conter dados de controle e não iluminação global assada. Registre o significado, intervalo e valor padrão de cada canal.

Use detalhamento seletivo para distinguir tecido, couro, metal e pele. Um relato de produção da Supercell mostra uso deliberado de albedo simples, variações de roughness e gradações em materiais estilizados; é uma referência de método, não de estética anime ou especificação de runtime. Veja [Adobe/Supercell — Creating Stylized Content](https://www.adobe.com/products/substance3d/magazine/supercell-helsinki-creating-stylized-content-for-clash-of-clans-and-clash-royale.html).

## M02: 7. Preserve os dados de sombreamento

Mantenha distintos os vetores usados para iluminação, extrusão de outline e normal mapping. Use edição manual, normais de uma forma auxiliar ou mistura parcial apenas onde o resultado justificar. O modificador Normal Edit permite geração radial/direcional e mistura por grupos; confirme a interface na versão instalada: [Blender — Normal Edit](https://docs.blender.org/manual/en/latest/modeling/modifiers/normals/normal_edit.html).

Teste o personagem com normal maps desligados e depois ligados. Se detalhes destruírem as manchas gráficas, reduza sua influência na componente difusa e avalie reservá-los para especular. Unity Toon Shader demonstra controles independentes para aplicação de normal map nas cores básicas, highlights e rim: [Unity — Normal Map Settings](https://github.com/Unity-Technologies/com.unity.toonshader/blob/master/com.unity.toonshader/Documentation~/NormalMap.md).

Não deixe a exportação recalcular silenciosamente normais artísticas. Faça um teste de importação com uma expressão e uma pose torcida. Documente também como normais de blendshapes, tangentes, UVs e vertex colors sobrevivem ao trajeto.

## M02: 8. Faça a passagem do DCC para o jogo

Trate preview de DCC e renderização de runtime como ambientes distintos. Um material de render offline não constitui um shader implementado na engine. Transporte dados, reconstrua o material compatível e compare sob câmera, exposição e luz equivalentes.

No primeiro personagem, exporte uma amostra pequena contendo corpo, rosto, olhos, cabelo, material transparente quando necessário, uma expressão e uma animação curta. Verifique escala, orientação, bind pose, nomes, hierarchy, submeshes, canais e arquivos de textura antes de exportar a produção completa.

Os importadores podem importar ou recalcular normais e tangentes, inclusive normais de blendshapes; essas escolhas afetam o resultado. Consulte a documentação do importador efetivamente usado; como exemplo: [Unity — Model Import Settings](https://docs.unity3d.com/6000.0/Documentation/Manual/FBXImporter-Model.html).

Crie LODs a partir das câmeras e do perfil de desempenho. Preserve identidade facial e silhueta do cabelo antes de detalhe interno. Verifique transição de materiais, sombras, morphs e largura das linhas. Não trate decimação automática como validação de LOD.

Considere qualquer mesh produzido por IA um candidato a asset. Audite anatomia, peças fundidas, espessura, orientação das faces, topologia, UVs, mapas, edição, licença e deformação. Uma imagem atraente ou um GLB que abre não comprova preparo para jogo.

## M02: 9. Diagnostique pelo sintoma

- **Rosto muda de identidade ao orbitar:** reveja volumes, projeção e proporções; só depois introduza correções por câmera.
- **Boca rasga ao sorrir:** revise cantos, espessura, conectividade, pesos e combinações de morphs.
- **Ombro perde volume:** isole topologia, posição do pivô e skinning antes de solicitar corrective shapes ao módulo de rig.
- **Cabelo parece uma peça plástica:** examine agrupamento de mechas, normais e largura/direção do highlight; não adicione ruído indiscriminadamente.
- **Textura borra apenas em certas poses:** inspecione UVs deformadas, resolução local e filtros.
- **Preview bonito e jogo diferente:** compare importação, luz, espaço de cor, câmera, shader e pós-processamento separadamente.
- **Outline quebra na animação:** verifique os vetores de extrusão e seu tratamento no skinning no módulo de renderização.

## M02: 10. Aplique os critérios de conclusão

Considere a etapa concluída quando houver:

- Arquivo fonte editável, exportação reproduzível e ficha de asset completa.
- Capturas nas câmeras previstas e uma sequência curta de movimento.
- Silhueta aprovada, rosto consistente e detalhes legíveis no tamanho final.
- Testes de abertura/fechamento dos olhos e boca, sem interseções críticas.
- Topologia, UVs e normais verificadas em deformação e no runtime.
- Materiais e canais documentados; ausência de texturas externas faltantes.
- LODs e peças intercambiáveis avaliados quando fizerem parte do escopo.
- Lista objetiva de limitações remanescentes, distinguindo defeitos de escolhas artísticas.

Não apresente apenas um render promocional como evidência de conclusão. Entregue o personagem no contexto técnico e visual em que será utilizado.

---

# M03: Renderização anime: materiais, rosto, linhas e estabilidade

## M03: Sumário

- [Escopo e grau de evidência](#m03-escopo-e-grau-de-evidência)
- [1. Especifique o contrato dos materiais](#m03-1-especifique-o-contrato-dos-materiais)
- [2. Desenvolva luz e resposta de superfície](#m03-2-desenvolva-luz-e-resposta-de-superfície)
- [3. Implemente sombra facial com semântica explícita](#m03-3-implemente-sombra-facial-com-semântica-explícita)
- [4. Separe normais de iluminação e de outline](#m03-4-separe-normais-de-iluminação-e-de-outline)
- [5. Controle contornos e linhas internas](#m03-5-controle-contornos-e-linhas-internas)
- [6. Trate olhos e cabelo como materiais específicos](#m03-6-trate-olhos-e-cabelo-como-materiais-específicos)
- [7. Organize as sombras](#m03-7-organize-as-sombras)
- [8. Resolva transparência e ordem dos passes](#m03-8-resolva-transparência-e-ordem-dos-passes)
- [9. Valide estabilidade temporal](#m03-9-valide-estabilidade-temporal)
- [10. Feche o gerenciamento de cor](#m03-10-feche-o-gerenciamento-de-cor)
- [11. Use uma bancada verificável](#m03-11-use-uma-bancada-verificável)

## M03: Escopo e grau de evidência

Implemente uma direção visual original, adequada à engine e ao hardware existentes. Anime 3D pode combinar personagens com sombras gráficas e ambientes com respostas contínuas, reflexos, neblina e iluminação global. Não aplique automaticamente o mesmo cel shader a toda a cena.

Os slides oficiais de Genshin Impact citam mapa dinâmico de iluminação facial, pipelines distintos para personagens/cenários e sombras dirigidas artisticamente. Não revelam ali uma especificação completa de SDF, canais ou código: [miHoYo/GDC — Crafting an Anime Style Open World, 2021](https://media.gdcvault.com/GDC%2B2021/2021GDC%2B_%2BHaoyu%2BCai%2B_%2Bpresentation%2Bfile.pdf); [página oficial da sessão](https://gdcvault.com/play/1027539/-Genshin-Impact-Crafting-an).

A Kuro descreve, em 2024, iluminação independente de personagens, gradientes em cor e máscaras, LUT e texturas especiais de sombra facial para performance. Trata-se de um retrato daquele estágio de produção: [Epic/Kuro — Wuthering Waves](https://www.unrealengine.com/developer-interviews/exploring-the-post-apocalyptic-charm-of-asg-open-worlds-in-wuthering-waves).

Use código comunitário como referência da implementação do autor. A documentação v2.7 do StarRailNPRShader identifica uma recriação visual fan-made e declara que não é engenharia reversa: [stalomeow — StarRail NPR Shader](https://srshader.stalomeow.com/v2.7/). Não o apresente como código de Honkai: Star Rail.

As etapas seguintes são uma **receita proposta**, não uma reprodução comprovada desses jogos.

## M03: 1. Especifique o contrato dos materiais

Antes do shader, registre para cada material:

- Modelo de iluminação e influência da luz principal, ambiente e luzes adicionais.
- Texturas, canais, UVs, intervalos, valores padrão e espaço de cor.
- Geometria ou máscara responsável por pele, rosto, olho, cabelo, tecido, couro, metal e emissão.
- Recebimento/projeção de sombra, outline, transparência e participação em profundidade, normais e motion vectors.
- Variações de qualidade e parâmetros animáveis durante gameplay ou cinematografia.

Evite nomes ambíguos como `maskMap` sem documentação RGBA. Não presuma que “lightmap” significa GI assada: em um shader estilizado, o arquivo pode ser um conjunto de dados de controle. Não trate mapas de sombra facial como albedo.

Construa debug views para cor base, identificação de material, máscaras, normais, sombra facial, sombras projetadas, especular, rim e outline. Valide cada termo isoladamente antes da composição final.

## M03: 2. Desenvolva luz e resposta de superfície

Comece com uma luz branca, ambiente controlado e exposição fixa. Separe a direção responsável pela leitura principal do personagem das contribuições que apenas o integram à cena. Introduza luzes locais gradualmente; decida como evitar mudanças bruscas quando duas luzes disputarem a função principal.

Para um material básico, calcule `n = dot(N, L)` com vetores normalizados no mesmo espaço. Remapeie `n` com threshold e feather ou use uma rampa; misture cores de luz e sombra. Uma rampa colorida não é equivalente a um mapa numérico de controle. Unity e MToon documentam cores de sombra independentes e ajuste da fronteira: [Unity — Three Color Map](https://github.com/Unity-Technologies/com.unity.toonshader/blob/master/com.unity.toonshader/Documentation~/Basic.md), [VRM Consortium — MToon 1.0](https://github.com/vrm-c/vrm-specification/blob/master/specification/VRMC_materials_mtoon-1.0/README.md).

Use poucas regiões legíveis como ponto de partida e acrescente complexidade somente quando melhorar o material. Preserve uma transição mínima compatível com a resolução; evite aplicar `step` em sinais ruidosos e esperar que pós-processamento resolva tudo.

Diferencie materiais por cor, amplitude e formato do brilho, roughness, normal map seletivo e resposta na sombra. Não use pele, cabelo e metal com a mesma resposta especular. Evite que AO escureça o rosto inteiro ou que várias luzes aditivas apaguem a paleta.

Consulte [Unity — Highlight Settings](https://github.com/Unity-Technologies/com.unity.toonshader/blob/master/com.unity.toonshader/Documentation~/Highlight.md) para exemplos de controle artístico de brilho. Use o [exemplo de iluminação de Colin Leung/NiloCat](https://github.com/ColinLeung-NiloCat/UnityURPToonLitShaderExample/blob/master/SimpleURPToonLitOutlineExample_LightingEquation.hlsl) como estudo didático; seus limites de intensidade e mistura de termos não são uma BRDF universal nem parâmetros para copiar cegamente.

## M03: 3. Implemente sombra facial com semântica explícita

Distinga três dados diferentes:

- **Shadow map:** profundidade renderizada do ponto de vista de uma luz, usada para verificar oclusão.
- **SDF:** distância com sinal até uma fronteira; o sinal distingue seus lados. O trabalho de [Chris Green/Valve, SIGGRAPH 2007](https://steamcdn-a.akamaihd.net/apps/valve/2007/SIGGRAPH2007_AlphaTestedMagnification.pdf) exemplifica essa representação e filtragem de bordas.
- **Face shadow threshold map:** campo autoral que informa quando uma região muda entre luz e sombra conforme a direção da luz. Pode ser produzido com SDFs, sem que cada valor final continue representando distância geométrica.

Não chame qualquer máscara em cinza de SDF. Documente a representação realmente consumida pelo shader.

Receita proposta para mapas direcionais:

1. Defina frente, direita e cima da cabeça, considerando a orientação real do osso e um offset de calibração. Use a cabeça animada; não o eixo fixo do objeto raiz.
2. Transforme a direção da luz para essa base ortonormal. Fixe a convenção: vetor em direção à luz ou direção de propagação. Não misture as duas.
3. Escolha como converter azimute/elevação em parâmetros do mapa. Defina se lados usam canais distintos ou espelhamento de UV.
4. Pinte máscaras de sombra em direções representativas, preservando desenho de nariz, bochechas e região orbital. Gere/interpole dados com ferramenta cujo contrato seja conhecido.
5. Aplique threshold coerente com o mapa. Para um mapa `M` que mantém o texel iluminado enquanto `M > q`, uma convenção possível é `lit = smoothstep(q-w, q+w, M)`, com `w > 0`. Não use essa fórmula com mapas de convenção diferente sem conversão.
6. Trate iluminação quase vertical explicitamente: a projeção horizontal pode ter comprimento próximo de zero. Use fallback definido ou máscaras superiores/inferiores; evite normalização indefinida.
7. Verifique varredura de 360°, rotação/inclinação da cabeça, transição esquerda/direita e expressões.

Forneça orientação e parâmetros faciais por personagem/instância e na etapa correspondente à pose renderizada. Teste duas instâncias com cabeças orientadas de formas diferentes para detectar parâmetros globais compartilhados indevidamente ou atraso de um frame.

O [workflow autoral Anime Shading Plus](https://erichu33.github.io/ASPDocs/en/articles/face-shadow-map-creation-and-baking-workflow.html) demonstra máscaras pintadas em ângulos, geração/combinação de SDFs e referência ao osso da cabeça. Seu número de máscaras é uma escolha da ferramenta, não padrão obrigatório. Trate sombras de franja, expressões e oclusão externa como camadas distintas; impeça escurecimento duplicado.

## M03: 4. Separe normais de iluminação e de outline

Normais editadas podem organizar sombras sem modificar a silhueta. Entretanto, extrudir um contorno pelas mesmas normais pode abrir fendas ou deslocar mechas na direção errada. Mantenha vetores adequados para cada finalidade.

A ASW documenta dois conjuntos de normais e armazenamento auxiliar em tangentes em seu pipeline sem normal mapping. Também explica que dados armazenados apenas em vertex colors não acompanham automaticamente a rotação dos ossos: [ASW — Toon Line Control Techniques, slides 57–63](https://www.docswell.com/s/ASW_Academy/5LVY67-GG-Toonline-Eng).

Na implementação proposta:

- Preserve a tangent e o sinal da bitangent se forem necessários ao TBN do normal map.
- Ao usar UV, cor ou buffer adicional para vetores, defina codificação, espaço e transformação pelo skinning/morph.
- Renormalize vetores após transformações e interpolação conforme necessário.
- Verifique hard edges, costuras UV, escalas não uniformes e LODs.
- Não permita que importação ou otimização de mesh apague atributos necessários.

## M03: 5. Controle contornos e linhas internas

Escolha entre inverted hull, detecção em tela por profundidade/normais/IDs, linhas autorais em textura/geometria ou combinação.

Inverted hull oferece controle localizado; não produz automaticamente linhas em toda interseção de meshes. Detecção em tela depende dos buffers disponíveis e da resolução. Para o hull, ajuste espessura conforme projeção, distância/FOV ou largura em tela; trate câmera ortográfica separadamente. Use máscaras para afinar linhas de rosto e detalhes e controlar offset de profundidade. A documentação de [Unity — Outline Settings](https://github.com/Unity-Technologies/com.unity.toonshader/blob/master/com.unity.toonshader/Documentation~/Outline.md) exemplifica esses controles.

Desenhe linhas internas conscientemente: cílios, sobrancelhas, bordas de roupa, sulcos e marcas não precisam da mesma técnica da silhueta. Teste se decal, geometria estreita ou textura mantém a definição necessária. Reserve preto absoluto para onde a direção pedir; uma cor relacionada ao material pode integrar melhor o traço.

Meça o custo das passagens adicionais. Em crowds e objetos distantes, reduza ou remova linhas cuja contribuição não sobreviva à resolução final.

## M03: 6. Trate olhos e cabelo como materiais específicos

Controle esclera, íris, pupila, borda, sombra de pálpebra e highlights separadamente quando necessário. Escolha entre brilho ancorado na luz, na superfície ou dirigido artisticamente, e verifique a coerência com rotação dos olhos e câmera. Não mantenha emissão involuntária em cenas escuras.

Para cabelo, compare brilho especular anisotrópico, faixas pintadas, MatCap e projeção de “angel ring”; selecione uma base e combine outras apenas com propósito. Um MatCap representa iluminação/material por imagem de uma esfera; não corresponde automaticamente aos reflexos reais da cena. Unity documenta máscara, intensidade em sombra e estabilização de camera roll: [Unity — MatCap](https://github.com/Unity-Technologies/com.unity.toonshader/blob/master/com.unity.toonshader/Documentation~/MatCap.md).

O Angel Ring do UTS é uma projeção controlada em relação à câmera e exige UV adicional nesse shader: [Unity — Angel Ring](https://github.com/Unity-Technologies/com.unity.toonshader/blob/master/com.unity.toonshader/Documentation~/AngelRing.md). Não generalize essa exigência a outras implementações.

Se a franja precisar revelar olhos/sobrancelhas, implemente recorte ou passes seletivos com máscara e profundidade. Teste duas personagens sobrepostas para impedir que o olho de uma apareça através do cabelo da outra. Não resolva o efeito desligando todo o teste de profundidade.

## M03: 7. Organize as sombras

Separe sombra de forma, sombra própria, sombra do cabelo no rosto, sombra do personagem no chão e sombra externa recebida. Exponha controles distintos. Mantenha contato com o cenário mesmo quando a sombra facial for dirigida.

Compare shadow maps da cena, sombras por personagem, proxies simplificados e máscaras específicas. Sombras por objeto adicionam custo e precisam de seleção/atlas/LOD; adote-as apenas com benefício demonstrado. Proxies não devem projetar contorno incompatível com a silhueta visível.

Ao investigar acne ou sombra destacada, ajuste resolução, cascatas, filtros e biases no conjunto. Bias excessivo pode gerar vazamento de luz e distanciamento da sombra: [Unity — Troubleshooting Shadows](https://docs.unity.com/en-us/engine/6000.5/manual/lighting-overview/lighting/shadows-in-urp/shadows-troubleshooting-urp). Confirme os parâmetros equivalentes na versão do projeto.

## M03: 8. Resolva transparência e ordem dos passes

Use opaco quando possível, alpha clip para recortes binários e blending para transparência efetiva. A distinção está documentada em [Epic — Material Blend Modes](https://dev.epicgames.com/documentation/unreal-engine/material-blend-modes-in-unreal-engine?lang=en-US); capacidades específicas de iluminação variam por engine, versão e pipeline.

Especifique escrita/teste de profundidade, stencil, fila, culling e alpha em cada pass. Faça depth/shadow passes respeitarem os recortes relevantes. Evite misturar alpha pré-multiplicado e convencional sem converter os dados. Teste cabelo, cílios e efeitos contra fundos claros/escuros, em sobreposição e com a câmera próxima.

## M03: 9. Valide estabilidade temporal

Inspecione o resultado em movimento. MSAA melhora bordas geométricas, mas não resolve todo aliasing de shader/textura; TAA usa histórico e pode produzir ghosting. Consulte [Unity — Anti-aliasing in URP](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@15.0/manual/anti-aliasing.html), observando que a matriz de compatibilidade é específica daquela versão.

Inclua motion vectors de objetos e deformações exigidos pelo pipeline. Ausência ou erro nesses vetores pode causar borramento, rastros e antialiasing incorreto: [Unity — Troubleshooting Motion Vectors](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/features/motion-vectors-troubleshooting.html).

Teste franja, cílios, brilho estreito, contornos, tecido, mudanças de LOD e movimentos rápidos. Inspecione também disoclusões e cortes de câmera. Não use sharpen intenso para mascarar vetores errados. Verifique mipmaps, precisão/compressão das máscaras, frequência dos detalhes e largura das transições antes de elevar resolução ou custo global.

## M03: 10. Feche o gerenciamento de cor

Defina espaço de trabalho, transformação de exibição, tonemapping, exposição e saída esperada. Mantenha DCC e runtime comparáveis. LUT e bloom devem finalizar uma base já estável.

Importe como dados lineares as máscaras e lookup tables numéricas; texturas de cor devem seguir a codificação em que foram criadas. A Unity destaca que dados com significado numérico não devem sofrer remoção indevida de gamma: [Unity — Linear Textures](https://docs.unity.com/en-us/engine/6000.3/manual/materials-and-shaders/graphics-color/color-spaces/linear-color-space/linear-textures).

Não prescreva desativar AgX/ACES como regra anime. AgX altera a resposta de áreas superexpostas e tende a levar cores intensas para branco, conforme [Blender 4.0 — Color Management](https://developer.blender.org/docs/release_notes/4.0/color_management/). Escolha conscientemente a transformação que preserve a intenção da paleta, depois valide valores de emissão e luz nesse contexto.

## M03: 11. Use uma bancada verificável

Entregue um cenário de validação com:

- Personagem estático e animado; luz orbitando e câmera orbitando em testes separados.
- Face frontal, perfis, três quartos e cabeça inclinada, incluindo luz superior/inferior.
- Condições de dia/noite, interior, luz colorida e passagem por sombra.
- Dois personagens sobrepostos e materiais transparentes relevantes.
- Capturas dos debug views, vídeo em resolução alvo e medição de custo por etapa.
- Testes nas configurações de qualidade realmente suportadas.

Aceite somente quando não houver erros de compilação, dados faltantes, inversões de lado facial, fendas de outline, sombras duplicadas ou artefatos temporais críticos. Registre escolhas de estilo separadamente de defeitos e indique qualquer efeito que exista apenas no DCC.

---

# M04: Cenários, iluminação, vegetação, água e VFX para jogos 3D anime

Referência operacional. Pesquisa: 17/10/2026. Use este documento para construir ou revisar cenários estilizados dentro da engine e da plataforma efetivamente encontradas no projeto. As recomendações são uma síntese de produção; exemplos públicos não representam a totalidade do pipeline interno dos jogos citados.

## M04: Sumário

- [1. Direção visual e evidência](#m04-1-direção-visual-e-evidência)
- [2. Contrato antes da produção](#m04-2-contrato-antes-da-produção)
- [3. Blockout e composição navegável](#m04-3-blockout-e-composição-navegável)
- [4. Kits, materiais e UVs](#m04-4-kits-materiais-e-uvs)
- [5. Terreno e rochas](#m04-5-terreno-e-rochas)
- [6. Vegetação e vento](#m04-6-vegetação-e-vento)
- [7. Iluminação, céu e atmosfera](#m04-7-iluminação-céu-e-atmosfera)
- [8. Água e reflexos](#m04-8-água-e-reflexos)
- [9. VFX e estado físico](#m04-9-vfx-e-estado-físico)
- [10. Streaming e desempenho](#m04-10-streaming-e-desempenho)
- [11. Verificação e diagnóstico](#m04-11-verificação-e-diagnóstico)
- [12. Entrega](#m04-12-entrega)

## M04: 1. Direção visual e evidência

Trate o resultado anime como uma combinação de formas, composição, material, luz, animação e controle artístico. Antes de escolher um shader, descreva o que a referência apresenta: massas de cor, silhuetas, contraste, densidade de detalhe, tratamento de sombra, profundidade atmosférica e integração do personagem. Separe observação visual de hipótese sobre implementação.

Há evidência pública de direção e pipeline em [Genshin Impact — Crafting an Anime Style Open World, GDC 2021](https://gdcvault.com/play/1027539/-Genshin-Impact-Crafting-an). O diretor técnico também documentou a introdução de GI em certas regiões na [versão 4.0](https://blog.br.playstation.com/?p=99732). Isso não revela todo o algoritmo nem permite generalizar o mesmo renderer a todas as versões e plataformas.

A [entrevista de Solon Li à Epic, de maio de 2024](https://www.unrealengine.com/developer-interviews/exploring-the-post-apocalyptic-charm-of-asg-open-worlds-in-wuthering-waves), documenta em Wuthering Waves controles próprios de luz, gradientes, céu estilizado e representações de árvores por plataforma/distância. Use-a como exemplo de escolhas integradas. A palestra pública de [Honkai: Star Rail na GDC 2025](https://gdcvault.com/play/1035480/-Honkai-Star-Rail-Reimagining) é sobre design; não serve, sozinha, para confirmar técnicas de shading.

Não transforme essas referências em uma lista de efeitos obrigatórios. Cada técnica adicionada precisa resolver um problema visível ou técnico do projeto.

## M04: 2. Contrato antes da produção

Localize a versão da engine, render pipeline, pacotes, shaders, plataformas, câmera e assets existentes. Não troque pipeline para encaixar uma receita. A [documentação Unity sobre seleção de pipeline](https://docs.unity.com/en-us/engine/6000.0/manual/render-pipelines/choose-a-render-pipeline/pipeline) explicita diferenças de plataforma, iluminação e extensibilidade entre URP e HDRP; a compatibilidade precisa ser examinada antes de portar técnicas.

Registre no projeto:

- Três a cinco regras de arte verificáveis, com imagens anotadas e exemplos aprovados.
- Unidades, escala do personagem, cápsula, dimensões de passagem, degraus e espaço dos ataques.
- Câmeras de gameplay e conversa, FOV, zoom, resolução interna e de saída.
- Hardware e APIs alvo; metas de CPU/GPU, memória e streaming.
- Famílias de materiais, tratamento de normals, color space e transformação de cor.
- Conteúdo estático, interagível e destrutível; origem dos estados ambientais.

Não fixe um número universal de polígonos, materiais ou texturas. Distribua recursos conforme importância, distância de observação e orçamento medido. Para 60 FPS, o frame completo dispõe matematicamente de aproximadamente 16,67 ms; cenário, personagens, física, UI e demais sistemas compartilham esse tempo.

Monte uma cena de calibração com personagem, chão, rocha, vegetação, metal e água. Compare luz neutra e luz final usando exposição e transformação de cor fixas. Uma mudança deve poder ser avaliada sem alterar simultaneamente câmera, luz e pós-processamento.

## M04: 3. Blockout e composição navegável

Produza primeiro uma pequena área jogável que prove escala, câmera, percurso e linguagem visual. Inclua pelo menos um ponto focal, transição de iluminação, vegetação e mudança de distância. Ela será a amostra de referência para o restante do mundo.

1. Marque percurso principal, áreas de combate, entradas, saídas e vistas importantes.
2. Componha planos próximo, médio e distante; preserve intervalos de descanso visual.
3. Use marcos que ajudem orientação ao mover a câmera. Evite depender de uma vista cinematográfica impossível durante gameplay.
4. Teste personagem, câmera, colisão e traversal antes de ornamentar.
5. Verifique silhueta e grupos de valor em tamanho reduzido; use escala de cinza como diagnóstico complementar à leitura cromática.
6. Só então detalhe as superfícies e amplie a área.

Controle densidade de ornamentos perto de personagens, alvos e interações. Uma textura detalhada ou uma luz forte pode competir com o objetivo. Faça a avaliação também durante combate, quando UI e VFX aumentam a informação na tela.

Reserve edição manual para vistas principais, entradas e pontos de decisão. A geração procedural deve obedecer a máscaras e regras espaciais; aleatoriedade uniforme tende a eliminar composição e identidade.

## M04: 4. Kits, materiais e UVs

### M04: Módulos

Separe estrutura, transições e peças de identidade. Um kit arquitetônico precisa de quinas internas/externas, aberturas, bordas, telhados e junções suficientes para compor o espaço sem deformação arbitrária.

- Defina grid, pivôs e orientação; mantenha convenções compatíveis com a engine.
- Teste encaixes em uma construção real antes de multiplicar variantes.
- Preserve escala de portas, degraus e vigas; escalas não uniformes podem distorcer textura e proporção.
- Compartilhe a estrutura e varie cor, desgaste, ornamento e grupos de acessórios com limites claros.
- Inspecione frestas, faces sobrepostas, z-fighting, sombras e colisores.

### M04: Estratégia de material

Use texturas repetíveis em áreas extensas, trim sheets em faixas e molduras, atlas para motivos/props pequenos e texturas únicas onde identidade justificar o custo. O [breakdown autoral Dorado](https://slime_contactme.artstation.com/projects/2BDeex) demonstra a combinação de tiling, trims e vertex paint em ambiente estilizado; ele não é documentação de pipeline dos estúdios de referência.

Não crie um material diferente para toda variação. Planeje parâmetros e dados por instância, respeitando as regras de batching. Atlas reduz potencialmente trocas de textura, mas não garante uma única draw call: geometria, passes e variantes continuam relevantes.

Vertex painting pode misturar materiais ou adicionar variação local; sua resolução depende da malha. Não aumente geometria sem medir para obter um detalhe que uma máscara ou decal resolveria melhor. Documente o significado dos canais para impedir que vento, tint e blend disputem o mesmo dado.

### M04: UV e bake

Meça densidade em unidade declarada e ajuste segundo distância mínima de câmera. [SideFX Labs Texel Density](https://www.sidefx.com/docs/houdini/nodes/sop/labs--texel_density.html) exemplifica um processo de medição e correção por UV e resolução, sem estabelecer orçamento universal.

Verifique margens entre ilhas, orientação, stretching e seams nos mipmaps usados pelo jogo. Se o bake depende de tangent space, preserve triangulação, normals e tangents até a engine. A [documentação de Bake Geometry Textures](https://www.sidefx.com/docs/houdini/nodes/cop/bakegeometrytextures.html) alerta que triangulações diferentes podem alterar a interpolação, além de recomendar padding e tratamento adequado de hard edges.

Mantenha cor e mapas de dados nos color spaces corretos. Reduza microdetalhe que cintila ou compete com personagens. Acabamento estilizado pode conter gradientes pintados, mas iluminação direcional permanente deve ser uma escolha deliberada quando existe ciclo de dia/noite.

## M04: 5. Terreno e rochas

Heightfields representam altura em uma grade 2D; esse modelo não descreve toda forma de caverna, arco ou sobreposição. Use meshes complementares onde necessário. A [documentação SideFX de terrain](https://www.sidefx.com/docs/houdini/model/heightfields) explica a representação e suas camadas.

Construa o relevo em três escalas:

- Macro: massas, horizonte, depressões e passagem do jogador.
- Média: estratos, patamares, caminhos e grupos de rochas.
- Fina: textura e pequenos acentos perceptíveis na câmera alvo.

Use máscaras nomeadas para inclinação, altura, bioma, caminho e exclusão. Elas podem ser pintadas ou derivadas de geometria e características do terreno, como documentado em [SideFX Masking](https://www.sidefx.com/docs/houdini/heightfields/masking.html). Preserve correções manuais para gameplay e composição.

Misture materiais por pesos, altura ou inclinação conforme a transição. No Unreal, [Landscape Materials](https://dev.epicgames.com/documentation/en-us/unreal-engine/landscape-materials-in-unreal-engine) distingue Weight, Alpha e Height Blend; não são operações equivalentes. Limite camadas simultâneas conforme custo medido.

Use projeção world/triplanar nos trechos em que UVs esticam, após verificar custo e normals. Ela não deve eliminar alinhamentos intencionais, como estratos e fluxo de uma superfície. Acrescente variação ampla de cor para quebrar repetição antes de aumentar frequência de ruído.

Coordene transições entre rocha, solo e vegetação. Verifique cor, roughness, normals e contacto na engine. Decal ou blend ajuda na aparência, mas não corrige interseção, escala ou colisão errada. Caminhos devem controlar distribuição de grama e manter portas, escadas e bordas jogáveis legíveis.

## M04: 6. Vegetação e vento

### M04: Forma e iluminação

Defina famílias por silhueta, tamanho, densidade e função no bioma. Construa copas como grupos com vazios coerentes. Escolha cards alpha, geometria, billboard ou impostor pela distância, plataforma e medição; nenhuma opção é sempre superior.

Normals ajustadas podem produzir iluminação contínua em grupos de folhas. [SpeedTree 9](https://docs9.speedtree.com/modeler/doku.php?id=card_generator) documenta controles específicos para esse uso em modelos de tempo real. Confira ambos os lados da folha e transições entre grupos. Uma aproximação de transmissão contra a luz pode ajudar, mas não deve fazer toda planta parecer emissiva à noite.

Mantenha massa de cor, cobertura e contorno ao reduzir LOD. Compare modelo e billboard com câmera inclinada e em movimento, incluindo passe de sombras. Teste se o billboard gira sua sombra quando a câmera gira.

### M04: Movimento

Compartilhe direção, intensidade e rajada ambiental; adicione fase local e rigidez para evitar sincronização excessiva. Separe flexão principal de tronco/ramo e detalhe de folha, mantendo a base ancorada. O [capítulo da Crytek em GPU Gems 3](https://developer.nvidia.com/gpugems/gpugems3/part-iii-rendering/chapter-16-vegetation-procedural-animation-and-shading-crysis) documenta esse particionamento como precedente histórico; seus compromissos de hardware não devem ser copiados automaticamente.

O [relato técnico de Sucker Punch](https://blog.playstation.com/?p=345372) exemplifica vento visual compartilhado e efeitos associados a biomas. No projeto, faça plantas, partículas e demais reações consumirem parâmetros coerentes, com amplitudes específicas para cada material.

Atualize bounds para conter a deformação sem torná-los desnecessariamente grandes. Verifique depth, sombras e motion vectors da geometria animada. Em reconstrução temporal, movimento gerado no shader também requer histórico correto: [Epic TSR](https://dev.epicgames.com/documentation/unreal-engine/temporal-super-resolution-in-unreal-engine) explica o tratamento de WPO e parâmetros atuais/anteriores.

### M04: Cobertura e custo

Meça overdraw e custo de fragmentos além de triângulos. Cards com regiões transparentes extensas podem consumir muito processamento. Gere mipmaps e avalie preservação de cobertura alpha; as [propriedades de importação Unity](https://docs.unity.com/ja-jp/engine/6000.0/script-reference/unityeditor/textureimportersettings) distinguem esse recurso de padding em áreas transparentes.

Teste dither e transições com todas as opções de AA suportadas. A [amostra estilizada histórica da Epic](https://dev.epicgames.com/documentation/unreal-engine/stylized-rendering-materials?application_version=4.27) depende de TAA em uma técnica de folhas; ela deixou de ser mantida após UE4.24 e não deve ser adotada como pacote atual.

[Nanite](https://dev.epicgames.com/documentation/unreal-engine/working-with-naniteenabled-content) exige análise de geometria agregada, masked materials e WPO. Converter folhagem em cards pode piorar desempenho. Detecte versão e suporte antes de considerar recursos específicos; não adote novos pipelines de folhagem por nome ou pressuposição.

## M04: 7. Iluminação, céu e atmosfera

Defina relações entre sol/lua, céu, preenchimento, sombras, exposição e luz local. Para TOD, crie presets representativos e transições; verifique personagem, arquitetura e vegetação juntos em cada condição.

Escolha GI baked, probes, dinâmica ou híbrida segundo movimento das luzes, tamanho do mundo e orçamento. Probes baked não equivalem a uma solução geral de GI dinâmica. [Unity APV](https://docs.unity.com/en-us/engine/6000.0/manual/lighting-overview/lighting/probevolumes/concept) automatiza probes e oferece streaming de dados; confirme que o shader customizado realmente consome essa iluminação e teste vazamentos/seams.

[Lumen Performance Guide](https://dev.epicgames.com/documentation/unreal-engine/lumen-performance-guide-for-unreal-engine?lang=en-US) relaciona qualidade, resolução e budget. Os números de um perfil de console são exemplos específicos, não garantia para o projeto. Teste iluminação indireta com câmera rápida, objetos móveis e transições interior/exterior.

Não trate controle artístico e coerência espacial como opostos. Um personagem pode ter regras próprias de luz, mas direção, exposição e sombra de contato precisam integrá-lo ao ambiente. Diagnostique a causa de um personagem “colado” no fundo antes de aumentar AO ou rim light.

Organize profundidade por distância, altura e região. Escolha fog analítico, volumes, cards, skybox ou nuvens volumétricas pelo efeito necessário. Coordenar céu, fog e reflexos é mais útil que habilitar o recurso mais caro.

Use LUT e color grading para consolidar o resultado, mantendo controle sobre clipping e saturação. Não esconda materiais incompatíveis sob um filtro global. Preserve leitura de inimigos, passagens e quedas em névoa, contraluz e efeitos intensos.

## M04: 8. Água e reflexos

Separe as decisões de superfície, ondas, absorção, refração, reflexo, espuma, litoral e interação. Implemente apenas o necessário ao enquadramento e plataforma.

- Gradientes de profundidade e espuma por depth são visuais; não fornecem profundidade física autoritativa.
- SSR precisa de fallback para informação fora da tela; examine céu, probes ou outra solução compatível.
- Teste margem, borda da tela, objetos próximos, vista rasante e câmera submersa quando aplicável.
- Garanta coerência entre direção do fluxo, espuma, corrente e objetos flutuantes.
- Defina tolerância entre ondas visuais pequenas e superfície consultada pela física.

No Unreal, [Single Layer Water](https://dev.epicgames.com/documentation/unreal-engine/single-layer-water-shading-model-in-unreal-engine) usa um shading model/passe específico e caminhos simplificados por plataforma. No Unity, [HDRP Water 17.6](https://docs.unity.cn/Packages/com.unity.render-pipelines.high-definition%4017.6/manual/water-capabilities-of-the-water-system.html) tem capacidades e limitações explícitas. Não presumir que água HDRP exista em URP ou que um sistema de superfície resolva automaticamente cachoeiras, aquários e arrebentação.

## M04: 9. VFX e estado físico

Priorize direção, timing, forma e hierarquia dos efeitos. Use mesh, ribbon, flipbook e partículas conforme o comportamento requerido. Preserve a leitura de personagem, alvo, alcance e trajetória; brilho não substitui animação legível.

Faça o renderer consumir estados e eventos com origem declarada: molhado, queimando, congelado, quebrado, impacto, vento e corrente. O shader não deve determinar silenciosamente colisão, dano, combustão ou condutividade.

Vento visual pode ser decorativo. Quando influencia planagem, fogo ou objetos, compartilhe dados com o sistema físico autoritativo, usando unidades e espaços de coordenadas explícitos. Água com flutuabilidade necessita altura/normal/corrente consultáveis pela simulação. Cor de material não substitui classificação física.

Separe debris decorativo de fragmentos interagíveis. Controle pooling, tempo de vida, bounds e desligamento dos efeitos. Redução visual por distância não deve interromper uma simulação importante nem alterar o resultado de gameplay.

## M04: 10. Streaming e desempenho

Distinga LOD de asset, HLOD de conjuntos, culling, streaming e batching. Eles resolvem problemas diferentes. Preserve identidade de cor e silhueta das proxies, além do custo.

[World Partition](https://dev.epicgames.com/documentation/unreal-engine/world-partition-in-unreal-engine) organiza streaming por células/fontes; [HLOD](https://dev.epicgames.com/documentation/unreal-engine/world-partition---hierarchical-level-of-detail-in-unreal-engine?lang=en-US) representa conteúdo distante. Defina alcance conforme câmera, velocidade, teleporte e dependências; inclua políticas explícitas para colisores e estado.

No Unity, [GPU Resident Drawer](https://docs.unity.com/en-us/engine/6000.0/manual/analysis/graphics-performance-profiling/in-urp/reduce-draw-calls-urp/reduce-rendering-work-on-cpu) usa BatchRendererGroup. Examine compatibilidade dos objetos e shaders. [GPU occlusion culling](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/gpu-culling.html) pode acrescentar custo quando oculta pouco; valide com a cena real.

Registre CPU main/render thread, GPU por passe, memória residente, materiais/variantes, shadow casters, transparências e carregamento. Identifique gargalo antes de reduzir geometria ou resolução indiscriminadamente.

Use uma rota reprodutível e também gameplay real. Anote build, hardware, resolução interna/saída, AA/upscaler, qualidade, v-sync e frame cap. Observe percentis, hitches e picos de memória; FPS médio sozinho oculta problemas. Em mobile, avalie aquecimento se houver acesso ao dispositivo. Faça mudanças delimitadas e compare com baseline.

## M04: 11. Verificação e diagnóstico

### M04: Gate visual e temporal

- Gameplay legível nas vistas reais, com escala, colisão e câmera funcionais.
- Sem frestas, z-fighting, stretching, materiais destoantes ou padrões repetitivos involuntários.
- Vegetação sem raiz flutuante, perda abrupta de cobertura, sombra giratória ou desaparecimento por bounds.
- Água sem vazamento de refração, buracos ou reflexos presos à tela.
- Luz/fog sem flashes, exposição abrupta ou vazamento entre regiões.
- Pan lateral, rotação, zoom, cut de câmera, vento forte e efeitos intensos testados.
- Contornos, folhas e detalhes finos sem ghosting/shimmer excessivo nas opções suportadas de AA e resolução.

### M04: Diagnóstico por sintoma

- **Plástico:** examine roughness/specular, gradientes e separação de materiais.
- **Assets incompatíveis:** compare linguagem de formas, saturação, densidade e resposta à luz.
- **Bonito só de um ângulo:** retorne ao blockout e à câmera de gameplay.
- **Personagem colado no fundo:** investigue direção de luz, preenchimento, exposição e contato.
- **Folhas somem longe:** verifique mip, cobertura alpha e massa de LOD.
- **Rastros no vento:** examine motion vectors e histórico da deformação.
- **GPU lenta com poucos triângulos:** visualize overdraw, passes, sombras e material.
- **Travamento ao atravessar:** perfile carregamento, descompressão, instanciação e compilação de shaders.

## M04: 12. Entrega

Entregue assets editáveis, parâmetros/materiais organizados, prefabs ou equivalentes integrados, versões e dependências registradas. Acrescente capturas de vistas representativas, um trecho em movimento e medições do percurso quando a engine estiver disponível.

Explique o que mudou, o motivo, como foi verificado e a limitação restante. Se só houve render offline, declare esse limite: ele não comprova exportação correta, gameplay ou desempenho. Se não houver hardware alvo, marque desempenho como não validado nesse hardware; mantenha arte, integração e evidências disponíveis prontas para a próxima etapa.

---

# M05: Rig humano: estrutura, deformação, contato e integração física

Use esta referência para criar ou aprimorar o rig corporal de personagens humanos estilizados. Preserve o esqueleto, as animações e os contratos de gameplay existentes quando forem adequados. As instruções abaixo são recomendações de produção; nenhuma hierarquia ou quantidade de bones é atribuída aos jogos de referência.

## M05: Sumário

- [1. Contrato e inspeção inicial](#m05-1-contrato-e-inspeção-inicial)
- [2. Topologia, articulações e pose de referência](#m05-2-topologia-articulações-e-pose-de-referência)
- [3. Arquitetura modular](#m05-3-arquitetura-modular)
- [4. Tratamento das regiões do corpo](#m05-4-tratamento-das-regiões-do-corpo)
- [5. IK/FK, troca de espaços e singularidades](#m05-5-ikfk-troca-de-espaços-e-singularidades)
- [6. Skinning e distribuição de torção](#m05-6-skinning-e-distribuição-de-torção)
- [7. Corretivos PSD/RBF](#m05-7-corretivos-psdrbf)
- [8. Retarget, root motion e contato](#m05-8-retarget-root-motion-e-contato)
- [9. Integração com ragdoll](#m05-9-integração-com-ragdoll)
- [10. Ordem de avaliação](#m05-10-ordem-de-avaliação)
- [11. Validação, diagnóstico e entrega](#m05-11-validação-diagnóstico-e-entrega)

## M05: 1. Contrato e inspeção inicial

Antes de alterar o personagem, identifique DCC, engine, importador, plugins e versões instalados. Registre unidade, eixos, orientação frontal, escala, convenção de nomes, hierarquia, bind matrices, root de locomoção, pelvis, sockets e bones lidos por gameplay. Inspecione uma animação existente no runtime.

Declare o envelope de movimento necessário: corrida, agachamento, salto, combate, escalada, apoio de mãos ou outras ações realmente previstas. Defina câmeras de gameplay e close-up. Não introduza um rig cinematográfico inteiro para um personagem cuja mão ocupa poucos pixels.

Confirme quais deformações sobrevivem ao pipeline: bones, blendshapes, LBS/DQS, constraints reconstruídos em runtime e física. Exporte uma amostra pequena com dobra, torção e corretivo antes de produzir a biblioteca completa. Registre orçamento por quantidade simultânea de personagens; não fixe um número universal de bones ou influências como sinônimo de qualidade.

## M05: 2. Topologia, articulações e pose de referência

Revise a silhueta em frente, perfil, costas e três quartos. Distribua loops onde há compressão e extensão: ombro/axila, cotovelo, virilha/quadril, joelho, punho e dedos. Mantenha transições de densidade e polos fora das dobras que precisam permanecer limpas. Preserve geometria suficiente no volume externo da dobra; aumentar subdivisão global não corrige um pivô errado.

Posicione juntas pelo arco de movimento pretendido, testando em três dimensões. Prepare polegar para oposição e mão para empunhaduras reais. Separe placas, dentes, unhas e acessórios rígidos quando necessário.

Estabilize a topologia antes da produção de corretivos. Shape keys armazenam posições por vértice; alterações estruturais exigem migração e nova validação de todas as formas. [Blender: Shape Keys](https://docs.blender.org/manual/en/4.5/animation/shape_keys/introduction.html)

Distinga pose de modelagem, rest pose, bind pose e pose de retarget. A-pose e T-pose são opções de compatibilidade, não níveis de qualidade. No Blender, a referência de transformação dos bones deriva da rest position definida em Edit Mode; bone roll também integra essa orientação. [Posing](https://docs.blender.org/manual/en/4.5/animation/armatures/posing/editing/introduction.html) · [Bone Roll](https://docs.blender.org/manual/en/latest/animation/armatures/bones/editing/bone_roll.html)

Audite escalas negativas, shear, espelhamento e parent inverses. Não aplique transforms indiscriminadamente em um personagem já vinculado. Faça uma alteração controlada, mantenha a versão anterior e compare poses.

## M05: 3. Arquitetura modular

Separe responsabilidades, ainda que compartilhem o mesmo asset:

- Controles do animador: FK/IK, poles, pivôs, espaços e propriedades.
- Esqueleto de deformação: bones base, twist e helpers justificados.
- Contrato de runtime: hierarquia exportável, animações, sockets e referências de gameplay.
- Representação física: corpos, juntas e colisores aproximados.

Organize módulos de pelvis/coluna, cabeça/pescoço, braços, pernas, mãos, acessórios e facial. Padronize interface e nomes sem assumir que todos os personagens têm as mesmas proporções. Preserve identificadores usados por animações, saves ou código ao refatorar.

Adicione um helper apenas quando ele corrigir uma forma observável ou cumprir uma necessidade de controle. Um gerador de rig acelera a montagem, mas não aprova pesos nem exportação. Rigify, por exemplo, documenta geração modular separada do skinning. [Blender: Rigify](https://docs.blender.org/manual/en/5.4/addons/rigify/introduction.html)

## M05: 4. Tratamento das regiões do corpo

- **Pelvis e coluna:** distribua inclinação, flexão e torção; permita contrapposto e compensação de apoio. Evite dobrar todo o tronco em uma única junta ou mover pelvis depois de uma solução de pés sem reavaliá-la.
- **Clavícula, escápula e ombro:** teste elevação frontal/lateral, alcance cruzado e mão na nuca. Faça a cintura escapular contribuir para o movimento quando necessário. Ajuste distribuição por direção e pose; não imponha uma razão fixa universal. Corrija axila, deltoide e peito arrastado.
- **Cotovelo:** preserve compressão interna e volume externo. Teste flexão combinada a pronação/supinação; confira manga e direção do pole.
- **Antebraço e punho:** distribua rotação axial ao longo do segmento, mantendo a flexão do punho localizada e a base da palma estável.
- **Mãos:** ofereça curl, spread, cup e oposição como conveniências, mantendo controle individual. Revise contato dos dedos em cada arma, ferramenta ou objeto relevante.
- **Quadril e virilha:** ensaie agachamento, abertura, joelho elevado e passada longa. Corrija cavidades, transições pelvis/coxa e deformação da roupa.
- **Joelho:** conserve plano de flexão, volume da patela e compressão posterior; bloqueie inversão indesejada sem restringir ações necessárias.
- **Tornozelo e pé:** separe pivôs de calcanhar, ponta e bordas. Conheça a geometria da sola; ankle bone não é o plano de contato.
- **Pescoço e cabeça:** distribua o olhar entre tronco, pescoço, cabeça e olhos, com limites e suavização próprios.

Use anatomia funcional para desenhar soluções plausíveis, mantendo o estilo. Não importe amplitudes clínicas como limites automáticos de um personagem anime.

## M05: 5. IK/FK, troca de espaços e singularidades

Use FK para arcos e poses livres, IK para contatos e alcance. Implemente matching antes de trocar IK/FK: alinhe alvo, orientação da mão/pé, pole e stretch à pose atual. Compare a transformação mundial antes/depois da troca.

Na troca de parent/space, conserve a transformação mundial. Para matrizes com vetores-coluna, o caso simples é `M_local_new = inverse(M_parent_new) * M_world_old`; inclua os offsets reais do controle e valide a convenção do SDK. Não copie diretamente uma matriz mundial para um campo local.

Rigify documenta snap, bake e parent switching com preservação mundial; a alteração direta da propriedade pode produzir salto. Use ferramentas equivalentes já existentes antes de construir outra solução. [Generated Rig Features](https://docs.blender.org/manual/ru/5.1/addons/rigging/rigify/rig_features.html)

Para inicializar pole de um membro, projete a junta intermediária perpendicularmente à linha entre raiz e extremidade. Se o membro estiver quase reto, conserve/reprojete uma direção de referência ou do frame anterior. Nunca normalize vetor quase zero. Teste os dois lados, alvos fora de alcance, mudança de direção e retorno à extensão.

No Two Bone IK do Unity, Target e Hint controlam aspectos diferentes e existem pesos separados de posição, orientação e hint. Adapte-os à base local do personagem. [Unity Animation Rigging](https://docs.unity3d.com/Packages/com.unity.animation.rigging@1.4/manual/constraints/TwoBoneIKConstraint.html)

Adicione soft IK ou stretch artístico somente quando houver propósito. Evite acumular extensão do solver, scale herdado e correção de comprimento.

## M05: 6. Skinning e distribuição de torção

Use auto-bind como ponto inicial. Inspecione axila/tórax, dedos adjacentes, pernas próximas e roupas. Elimine influência remota, vazamento para o lado oposto, vértices sem peso e valores inválidos. Normalize e valide novamente depois de limitar influências no importador. Transferência de pesos para roupa exige ajuste de folga e comportamento da peça.

Distribua twist em braço, antebraço ou coxa quando o teste mostrar necessidade. Defina se helpers são irmãos ou cadeia: aplicar a mesma rotação absoluta sucessivamente a filhos pode somar torção indevida. Leia rotação relativa à referência e converta para a base de cada helper.

O Twist Correction do Unity espera geralmente nós folha com pai comum e eixos iniciais alinhados ao Source. Essa expectativa pertence àquele constraint, não a todo sistema de twist. [Twist Correction](https://docs.unity3d.com/Packages/com.unity.animation.rigging@1.4/manual/constraints/TwistCorrection.html)

Use decomposição swing–twist validada quando necessária. Trate singularidades, continuidade de sinal dos quaternions e ângulos ao cruzar limites; não distribua torção por média de Euler.

DQS reduz artefatos de colapso, mas exige tratamento de escala/shear e pode apresentar problemas de continuidade. Não use números de desempenho de um paper antigo como estimativa atual. [Kavan et al., 2008](https://users.cs.utah.edu/~ladislav/dq/index.html) A opção Preserve Volume do Blender altera o método de deformação e documenta descontinuidade perto de 180°. Ela não prova suporte equivalente na engine. [Armature Modifier](https://docs.blender.org/manual/en/latest/modeling/modifiers/deform/armature.html)

## M05: 7. Corretivos PSD/RBF

Corrija pivô, topologia, pesos e twist antes de acrescentar complexidade. Depois combine helpers para volume simples com blendshapes para formas locais.

1. Capture a pose defeituosa e escolha os parâmetros que realmente a explicam.
2. Crie neutral sem contribuição e amostras nos extremos relevantes.
3. Esculpa a forma desejada, preservando silhueta, vizinhança e partes rígidas.
4. Converta o corretivo para o espaço de aplicação. Uma diferença esculpida em espaço posado não é automaticamente um delta válido antes do skinning.
5. Ajuste interpolação, falloff e regularização; acrescente intermediárias apenas onde necessário.
6. Teste combinações e poses não amostradas, neutral, inversão de direção e extremos.
7. Exporte os alvos e implemente/bake a lógica necessária no destino.

PSD descreve deformação dependente de pose; RBF é uma família de interpoladores que pode dirigir essa deformação. Não trate os termos como sinônimos. [Lewis, Cordner e Fong, 2000](https://doi.org/10.1145/344779.344862)

Maya documenta poses neutras, Swing/Twist e ajustes contra oscilação/overshoot. Use o equivalente existente no pipeline e confira o espaço dos drivers. [Pose Editor](https://help.autodesk.com/cloudhelp/2022/ENU/Maya-CharacterAnimation/files/GUID-2AB6C4C3-75AC-4094-A65C-C232739AFB30.htm)

O Pose Driver da Epic permanece marcado Experimental na documentação consultada. Confirme a versão e não o transforme em dependência obrigatória. [Pose Driver](https://dev.epicgames.com/documentation/unreal-engine/pose-driver-in-unreal-engine)

Delta Mush, DQS customizado ou ML Deformer são opções avançadas: exija demonstração de ganho e custo. ML Deformer depende de deformações de referência para treino; valide movimentos separados dos de treinamento. [Epic: ML Deformer](https://dev.epicgames.com/documentation/en-us/unreal-engine/how-to-use-the-machine-learning-deformer-in-unreal-engine)

## M05: 8. Retarget, root motion e contato

Mapeie cadeias reais, ajuste pose de retarget e revise diferenças de proporção. Nomes iguais não garantem braços, dedos e pés equivalentes. O IK Retargeter da Epic permite cadeias com contagens diferentes e pose de referência ajustável. [IK Retargeting](https://dev.epicgames.com/documentation/unreal-engine/ik-rig-animation-retargeting-in-unreal-engine?lang=en-US)

Separe trajetória/root motion da oscilação corporal. Defina quem aplica deslocamento ao personagem e evite aplicar o mesmo delta na animação e no motor. No Unity Humanoid, configurações de importação distribuem componentes entre root transform e pose; registre-as por clip. [How Root Motion Works](https://docs.unity3d.com/6000.0/Documentation/Manual/RootMotion.html)

Use curvas de apoio, estado da locomoção e contatos válidos para foot locking. Meça deslizamento no espaço da plataforma de apoio. Não cole o pé no mundo quando o piso se move. Solucione pelvis e alcance dos membros de maneira coordenada, preserve ponta/calcanhar e libere IK ao perder apoio.

Speed Planting da Epic usa curvas de velocidade e IK goals para reduzir deslizamento. Seus limiares de exemplo não são parâmetros universais; confirme unidades e espaço da curva, sobretudo em clips in-place. [Fix Foot Sliding](https://dev.epicgames.com/documentation/unreal-engine/fix-foot-sliding-with-ik-retargeter-in-unreal-engine?lang=en-US)

## M05: 9. Integração com ragdoll

Implemente apenas os modos exigidos pelo jogo: animado, reação física parcial, ragdoll e recuperação. Active ragdoll é opcional; use-o quando reações/contatos físicos justificarem motores, ajuste e custo.

Defina, por estado e fase, a autoridade sobre root, membros, colisores e câmera. Em physical animation, a pose animada fornece alvos a drives e a simulação resolve corpos/contatos; isso não equivale a Animator e Rigidbody escrevendo livremente o mesmo transform.

Use colliders simples e joints com frames, limites e massas coerentes. Não crie corpo rígido para todo twist bone. Configure deliberadamente self-collision e interação com a capsule de locomoção. Epic documenta o caso da malha tentando se expulsar da própria capsule. [Physical Animation Profile](https://dev.epicgames.com/documentation/unreal-engine/applying-a-physical-animation-profile-in-unreal-engine?lang=en-US)

Ao entrar em física, copie a pose atual, transfira velocidades úteis e evite penetração inicial. Ao recuperar, valide apoio/espaço livre, escolha get-up compatível com orientação, alinhe root/capsule preservando continuidade e faça blend da pose física para animação. Reative contato e secundários no momento adequado.

Para jitter/explosão, investigue colisão impossível, escalas, disparidade de massa, frames/limites e drives antes de elevar iterações globais. [Unity: Joint and Ragdoll Stability](https://docs.unity3d.com/6000.0/Documentation/Manual/RagdollStability.html)

## M05: 10. Ordem de avaliação

Construa um grafo por dependências. A pose que alimenta corretivos deve incluir as mudanças de IK/física que eles precisam corrigir. Colisores de cabelo/cloth devem representar a pose correspondente. A sequência muda conforme controle animado, active ragdoll, jobs e passes de GPU; não prescreva uma ordem universal de callbacks.

Unity Animation Rigging aplica jobs após o Animator e usa a hierarquia na ordenação dos constraints. [Rigging Workflow](https://docs.unity3d.com/Packages/com.unity.animation.rigging@1.4/manual/RiggingWorkflow.html) Blender possui regras especiais para IK, inclusive necessidade possível de cadeia de cópia para operações posteriores. [IK Constraint](https://docs.blender.org/manual/pt/4.5/animation/constraints/tracking/ik_solver.html)

## M05: 11. Validação, diagnóstico e entrega

Execute uma suíte curta reutilizável no DCC e runtime:

- Neutral, braços elevados/cruzados, dobra/torção combinadas, agachamento, apoio unilateral, grips e ataques reais.
- IK→FK→IK e troca de espaços em movimento, extensão quase total e alvos inalcançáveis.
- Retarget entre proporções diferentes, rampa/degrau/borda/plataforma móvel e root motion.
- Entrada/saída de física, teleporte, pose extrema, troca de roupa e LOD.

Meça erros de contato, saltos de matching, pesos inválidos e custo representativo. Avalie silhueta visualmente; conservação numérica de volume não garante forma anime correta.

Diagnostique pelo sintoma:

- Articulação afina: pivô/loops/pesos, depois helpers/corretivos.
- Membro torce excessivamente: base local e herança cumulativa de twist.
- Corretivo some no jogo: alvo, driver, espaço, ordem e escala do peso.
- Pé desliza: contato, referencial, trajetória, velocidade e plataforma.
- Acessório perde vínculo: socket, bone removido ou transform não exposto.
- Mesh desaparece: bounds/culling e amplitude de deformação.

Reduza bones por LOD sem perder sockets, contato e referências de gameplay; valide transições. [Epic: Skeletal Mesh LODs](https://dev.epicgames.com/documentation/en-us/unreal-engine/skeletal-mesh-lods-in-unreal-engine) No Unity, verifique limites de influências e transforms que precisam ser expostos após otimização. [Rig Import Settings](https://docs.unity3d.com/6000.0/Documentation/Manual/FBXImporter-Rig.html)

Entregue fonte editável, exportação, mapa de bones/controles, drivers/corretivos, configuração de importação, poses de QA e capturas do runtime. Declare claramente o que não foi executado ou validado.

---

# M06: Rosto, animação e movimento secundário de personagens anime

Use esta referência para construir expressão facial, atuação, cabelo, roupas e acessórios móveis. Combine-a com o rig corporal, o shader do personagem e o contrato de física. Preserve identidade, silhueta e legibilidade em movimento; quantidade de blendshapes ou de ossos não constitui critério de qualidade isoladamente.

## M06: Sumário

- [1. Contrato visual e técnico](#m06-1-contrato-visual-e-técnico)
- [2. Estrutura facial e olhos](#m06-2-estrutura-facial-e-olhos)
- [3. Biblioteca de expressões e composição](#m06-3-biblioteca-de-expressões-e-composição)
- [4. Fala e captura facial](#m06-4-fala-e-captura-facial)
- [5. Atuação e animação corporal](#m06-5-atuação-e-animação-corporal)
- [6. Cabelo, roupas e acessórios](#m06-6-cabelo-roupas-e-acessórios)
- [7. Dependências, física e ciclo de vida](#m06-7-dependências-física-e-ciclo-de-vida)
- [8. Exportação e LOD](#m06-8-exportação-e-lod)
- [9. Suíte visual de validação](#m06-9-suíte-visual-de-validação)
- [10. Diagnóstico e entrega](#m06-10-diagnóstico-e-entrega)

## M06: 1. Contrato visual e técnico

Identifique as câmeras de gameplay, diálogos e cenas especiais. Registre FOV, enquadramentos, escala em tela, direção de luz e expressões essenciais. Aprove o rosto neutral em frente, perfil e três quartos antes de construir dezenas de formas.

Separe três decisões: desenho do personagem, sistema de controle e representação de exportação. Uma expressão pode ser dirigida por controles de alto nível e realizada por bones, morphs e materiais; o runtime precisa receber os dados e a lógica necessários para reproduzi-la.

Não atribua o seu sistema aos jogos citados. Como evidência pública específica, Kuro descreveu a adoção de blendshapes e uma biblioteca de expressões no fluxo DCC de Wuthering Waves; a entrevista não publica sua lista completa de canais. [Kuro Games/Epic, 2024](https://www.unrealengine.com/developer-interviews/exploring-the-post-apocalyptic-charm-of-asg-open-worlds-in-wuthering-waves)

Crie nomes semânticos estáveis para expressão, fala e olhar. Documente ranges e unidades, neutral, assimetria permitida, prioridades e combinação de canais. Preserve identificadores já usados por animações, lip-sync ou código.

## M06: 2. Estrutura facial e olhos

### M06: Malha e deformação

Construa loops úteis para pálpebras, cantos de boca e lábios; mantenha espessura suficiente para fechamento e perspectiva. Estabilize topologia antes da biblioteca facial. Shape keys dependem das posições dos vértices da malha; se precisar mudar a estrutura, migre e revalide todas as expressões. [Blender: Shape Keys](https://docs.blender.org/manual/en/4.5/animation/shape_keys/introduction.html)

Use mandíbula e olhos por bones quando forem adequados ao pipeline, combinando blendshapes para formas que exigem controle preciso. Não substitua todas as escolhas por um único método. Preserve dentes superiores com crânio, inferiores com mandíbula e adapte língua/cavidade oral aos planos previstos.

### M06: Olhos anime

Escolha deliberadamente entre globo próximo de esfera, geometria achatada, íris projetada ou transformação de superfície/UV. Teste o método no perfil; uma rotação esférica aplicada a um olho achatado pode produzir penetração ou aparência inadequada.

Defina limites de gaze por olho e direção, contribuição de cabeça/pescoço e suavização. Faça as pálpebras acompanharem o olhar quando necessário. Conserve legibilidade da íris e áreas claras; não permita atravessar o canto do olho para alcançar um alvo extremo.

Crie blink completo e unilateral. Feche cílios e pálpebras sem globo exposto, auto-interseção ou linha preta duplicada. Ajuste a trajetória de fechamento para o desenho; um movimento linear entre duas malhas pode exigir forma intermediária.

Teste normal, toon shadow, outline e materiais durante a deformação. A expressão deve funcionar no shader real: não aprove um sorriso apenas em material cinza se o contorno e a sombra facial quebram quando a boca abre.

### M06: Dependência da câmera

Projete um rosto consistente nas vistas usadas. Se uma cena requer deformação específica de perspectiva, isole-a por contexto e controle explícito. Valide a transição ao gameplay. Não altere globalmente nariz, boca ou olhos para corrigir um único quadro e quebrar as demais vistas.

## M06: 3. Biblioteca de expressões e composição

Construa primeiro um conjunto pequeno e revisado: neutral, alegria, tristeza, raiva, surpresa, esforço/dor e a emoção característica do personagem. Acrescente variantes apenas quando a atuação pedir. Diferencie intensidade, assimetria e formas de boca; não crie emoções mudando somente sobrancelhas.

Para cada expressão, salve referência visual, canais ativos, pesos, limites e enquadramentos aprovados. Teste valores baixos, médios e altos. Conserve uma neutral realmente neutra para zerar e depurar o sistema.

Organize composição em camadas:

- Atuação/emoção autorada.
- Mandíbula, lábios e fala.
- Gaze e acompanhamento de pálpebras.
- Piscada automática ou autorada.
- Corretivos de combinações problemáticas.
- Ajustes especiais de cena, quando necessários.

Defina quais camadas somam, misturam, atenuam ou substituem outras. Sorriso de olhos fechados com blink integral não deve fechar a pálpebra duas vezes. Boca aberta por emoção mais jawOpen de fala não deve dobrar a abertura.

VRM oferece um exemplo público de expressions e overrides para blink, look-at e mouth. Seus presets são uma convenção de interoperabilidade, não a biblioteca obrigatória de qualquer personagem. [VRM: Expressions](https://vrm.dev/en/vrm1/expression/) · [Configuração de Expression](https://vrm.dev/univrm1/vrm1_tutorial/expression/)

Quando houver falha de composição, corrija prioridade, pesos ou a forma combinada. Não esconda o defeito limitando todas as expressões a uma intensidade tão baixa que a atuação perde leitura.

## M06: 4. Fala e captura facial

### M06: Visemas e lip-sync

Escolha visemas segundo idioma, sistema de fala e distância da câmera. Fonema e visema não são a mesma coisa: sons distintos podem compartilhar aparência de boca. Um conjunto de cinco vogais serve a certos casos, mas não garante consoantes, fechamento labial e coarticulação convincentes.

Inclua repouso, fechamento, abertura e formas arredondadas/largas conforme necessidade. Verifique transições, antecipação, duração e retorno ao repouso usando frases reais do jogo. Respeite dentes, língua, volume dos lábios e mandíbula; não anime todo o movimento como deslocamento da boca no plano do rosto.

Preserve interpretação do personagem: fala calma, esforço e grito podem exigir amplitudes diferentes. Teste fala com sorriso, tristeza, olhar lateral e blink. Limite ou reponha contribuições concorrentes de maneira explícita.

### M06: Captura facial

Trate ARKit ou outra captura como entrada semântica. Mapeie, calibre e filtre para o desenho. O canal `jawOpen`, por exemplo, descreve abertura da mandíbula; isso não determina a escultura anime apropriada. [Apple: ARFaceAnchor.BlendShapeLocation](https://developer.apple.com/documentation/arkit/arfaceanchor/blendshapelocation) · [JawOpen](https://developer.apple.com/documentation/arkit/arfaceanchor/blendshapelocation/jawopen?language=objc)

Defina ganho, dead zone, resposta temporal, limites, assimetria e reset por canal. Evite filtragem que crie atraso perceptível nos contatos labiais. Mantenha atuação autorada capaz de corrigir a captura.

Valide escalas de peso: uma fonte pode usar 0–1 e uma API de destino 0–100. Centralize a conversão em um adaptador e teste neutral, metade e máximo. Não espalhe multiplicadores arbitrários pelo rig.

Se houver geração automática de fala/animação, guarde curvas editáveis e pontos de revisão. Não declare sincronismo aprovado sem reproduzir áudio e animação juntos.

## M06: 5. Atuação e animação corporal

Trabalhe pose, linha de ação, transferência de peso, silhueta e ritmo antes de secundários. Defina antecipação, ação principal, impacto e recuperação conforme a intenção do movimento. Mantenha leitura dos membros e rosto na câmera de gameplay.

Use referências próprias ou autorizadas para entender ação, tempo e contato. Retarget/mocap fornece base, mas revise proporções, empunhadura, apoio, exagero e personalidade. Não confunda copiar curvas com reproduzir intenção.

Em estilo anime, escolha onde simplificar interpolação, segurar poses, acelerar transições ou criar deformações de impacto. Preserve comportamento coerente de câmera, arma, root e efeitos. Não reduza globalmente o FPS da simulação para conseguir poses em cadência reduzida.

Se usar stepped timing, mantenha uma distinção entre a cadência visual e os domínios contínuos de gameplay/física/câmera. Avalie motion vectors e pós-processamento; bone interpolation, hair e cloth podem parecer pertencer a ritmos diferentes se a composição não for deliberada.

Crie poses de mão para os objetos reais. Ajuste arco da arma e contato de ambas as mãos quando aplicável. Garanta matching IK/FK e space switching sem salto durante troca de empunhadura.

Para edição de animação importada, aproveite recursos de bake/matching existentes. Control Rig da Epic distingue controle→ossos e ossos→controles para esses fluxos. Isso é capacidade de uma ferramenta, não exigência de engine. [Control Rig Solve Directions](https://dev.epicgames.com/documentation/unreal-engine/control-rig-forwards-solve-and-backwards-solve-in-unreal-engine?lang=en-US)

## M06: 6. Cabelo, roupas e acessórios

### M06: Classificação e escolha

Classifique cada componente: rígido, malha com skin, cadeia de bones, cloth ou movimento autorado. Escolha conforme contato, silhueta, orçamento e distância de câmera. Não aplique física a tudo como acabamento automático.

- Joias pequenas podem usar animação simples ou cadeia curta.
- Mechas e fitas podem usar bones com limites e colisões locais.
- Capas e saias amplas podem exigir cloth ou sistema híbrido por regiões.
- Armadura rígida deve preservar forma e pivô, com articulação própria quando necessária.
- Objetos segurados precisam de contrato de attachment, colisão e liberação, em conjunto com o sistema de física de objetos.

### M06: Cabelo

Construa massas e mechas legíveis. Coloque raízes estáveis e distribua mobilidade ao longo de grupos; não destrua o penteado por excesso de amplitude. Faça a silhueta em repouso funcionar antes de simular.

Defina pose alvo, eixos, comprimento, rigidez, amortecimento e limites. Registre unidades e solver: valores numéricos não são portáveis entre sistemas. Teste giro, aceleração, parada, salto, queda, vento e poses de cabeça extremas.

Use colisores simples para cabeça, pescoço, ombros ou peito onde necessário. Ajuste folga e espessura para que o repouso seja possível; mecha inicialmente dentro do colisor pode oscilar permanentemente. Verifique raiz, franja e sobreposição entre grupos.

VRM/UniVRM oferece uma referência pública de spring bones; a documentação registra requisitos de pose inicial e mudanças de inicialização entre versões. Se adotar esse formato, mantenha compatibilidade explícita entre importador e runtime. [VRMC_springBone-1.0](https://vrm.dev/en/api/springbone/vrm1/)

### M06: Roupa

Corrija malha, peso e folga antes de aumentar colisões. Transferência dos pesos do corpo é ponto inicial; roupa possui costuras, espessura e comportamento próprios.

Separe regiões presas, semipresas e livres. Defina pinning e mobilidade ao redor de cintura, ombros, punhos ou gola. Para um sistema híbrido, deixe inequívoco onde termina skin autorado e começa simulação; evite dupla deformação da mesma região.

Teste agachamento, pernas abertas, braço elevado, empunhadura e recuperação física. Valide cada roupa alternativa. Ocultar corpo permanentemente coberto pode ajudar, mas não resolve roupa aberta, transparência ou regiões que aparecem em movimento.

Simule uma superfície simplificada quando houver suporte adequado e transfira sua deformação para a malha visual. Compare perda de detalhe, clipping, custo e comportamento nas dobras; uma simulação mais densa não é automaticamente melhor.

### M06: Direção artística

Controle intensidade por estado, sem mascarar instabilidade. Um ataque pode ter vento autorado, amplitude ou pose alvo especial. Faça blend de entrada/saída e teste interrupção da ação. Preserve uma versão depurável com efeitos e vento especiais desligados.

## M06: 7. Dependências, física e ciclo de vida

Registre quem escreve cada transform/canal em cada fase. A animação pode fornecer alvo e o solver fornecer offset; dois sistemas alterando a mesma propriedade sem composição explícita produzem disputa e atraso.

Monte a ordem pela dependência: pose corporal/resultado físico antes dos colisores consumidos pelo secundário; gaze antes da composição de pálpebras que o acompanha; mistura facial antes dos corretivos das combinações. Verifique a integração real entre animation jobs, physics tick e render, não apenas nomes de callbacks.

UniVRM documenta sua própria sequência de control rig, constraints, gaze, expression e spring bones. Ela vale para aquele runtime; não a transforme em ordem universal. [UniVRM: atualização 0.x→1.0](https://vrm.dev/en/api/api_update/)

Projete explicitamente:

- Spawn e inicialização na pose de referência correta.
- Teleporte/warp e grandes deslocamentos do root.
- Pausar/retomar e mudanças de velocidade do jogo.
- Frames longos, substeps e limites de recuperação temporal do solver.
- Troca de roupa, cabelo, arma ou skeleton compatível.
- Entrada/saída de ragdoll, preservando/resetando estado segundo intenção.
- Culling e volta à tela, incluindo simulação desativada por distância.
- Troca de LOD e mudança de referência de uma cadeia.

Escolha reset, warm start ou transporte do estado conforme o caso. Não deixe um frame de teleporte ser interpretado como velocidade física infinita. Teste comportamento após vários ciclos, não apenas uma inicialização limpa.

## M06: 8. Exportação e LOD

Exporte cedo um caso com expressão, fala, cabelo e acessório. Verifique shape names, pesos, curvas, bone transforms, normais/tangentes e materiais no jogo. Um morph target exportado não carrega automaticamente o driver, a prioridade de expressão ou a simulação do DCC.

O exporter glTF do Blender documenta skin, shape keys, normais/tangentes de morph e baking de bones, com restrições de compatibilidade por opção/destino. Teste a combinação real de versões e importador, seja glTF, FBX ou outro formato. [Blender: glTF 2.0](https://docs.blender.org/manual/en/4.2/addons/import_export/scene_gltf2.html)

Prepare LOD facial e de secundários por tamanho em tela. Reduza formas sutis, cadeias e frequência de atualização quando a perda for aceitável; preserve silhueta, piscar e emoções necessárias. Mantenha transições sem pop, expressão resetada ou cabelo atravessando o corpo.

Perfilar inclui bones, morphs ativos, vértices afetados, CPU de solver, GPU de deformação e materiais. Limites de skin importados e runtime podem divergir. No Unity, confirme configuração do renderer e bounds, sobretudo com cabelo/capa/poses além das animações conhecidas na importação. [Skinned Mesh Renderer](https://docs.unity3d.com/6000.0/Documentation/Manual/class-SkinnedMeshRenderer.html)

Não sacrifique sockets, colliders necessários ou canais de gameplay ao reduzir um LOD. Guarde fonte de autoria completa e derive versões leves.

## M06: 9. Suíte visual de validação

Capture no DCC e na engine com câmera, iluminação e pose comparáveis:

- Neutral e cada emoção em frente, perfil e três quartos; intensidade baixa/média/alta.
- Blink completo/unilateral e olhar nas quatro direções; blink durante gaze e emoção.
- Mandíbula aberta, lábios fechados, sorriso com fala e frases com consoantes/ vogais previstas.
- Close-up com shader, outlines e sombras finais; ausência de eye clipping e linhas duplicadas.
- Idle, giro rápido, corrida/parada, salto/queda e ações extremas com todas as roupas relevantes.
- Vento desligado/ligado, teleporte, pausa, frame longo, culling/retorno, LOD e ragdoll/recuperação.

Exija fechamento legível dos olhos/lábios, identidade preservada, contatos coerentes, secundários estáveis em repouso e ausência de salto na transição. Registre custo em cenário representativo. Se áudio, física ou runtime não puderam ser executados, marque a validação correspondente como pendente.

## M06: 10. Diagnóstico e entrega

- **Olho atravessa pálpebra:** confira geometria/rotação do olho, limites, eyelid follow e composição blink/emoção.
- **Expressão parece outra pessoa:** revise silhueta de boca/olhos/sobrancelhas em três quartos e intensidade, antes de adicionar canais.
- **Boca abre demais durante fala:** procure dupla contribuição de emoção/jaw/visema e conversão 0–1/0–100.
- **Rosto funciona no DCC e falha no jogo:** compare alvos, curvas, ordem, drivers e normais/tangentes importadas.
- **Cabelo vibra parado:** investigue interpenetração em repouso, colisores, rigidez/amortecimento e escritores concorrentes.
- **Capa atravessa coxa:** reveja pose, folga, skin, pinning e cobertura de colisão antes de aumentar resolução.
- **Secundário explode ao teleportar:** reinicialize ou transporte estado e referencial do solver.
- **Acessório atrasa um frame:** investigue fase de leitura/escrita do attachment, skeleton e simulação.

Entregue a fonte editável, biblioteca de expressões/visemas, mapeamento de entradas, regras de composição, clips de atuação, configuração de secundários/colisores, exportações e evidência visual. Documente limitações conhecidas e mantenha nomes e contratos suficientes para a próxima IA continuar sem reconstruir o sistema.

---

# M07: 07 — Física de personagens e objetos

## M07: Sumário

- [Objetivo e limites da referência](#m07-objetivo-e-limites-da-referência)
- [1. Registrar o contrato físico](#m07-1-registrar-o-contrato-físico)
- [2. Escolher o motor do personagem](#m07-2-escolher-o-motor-do-personagem)
- [3. Separar tempo, força e apresentação](#m07-3-separar-tempo-força-e-apresentação)
- [4. Projetar colisores e consultas](#m07-4-projetar-colisores-e-consultas)
- [5. Construir locomoção e contato com o chão](#m07-5-construir-locomoção-e-contato-com-o-chão)
- [6. Acompanhar plataformas móveis](#m07-6-acompanhar-plataformas-móveis)
- [7. Dar propriedades coerentes aos corpos](#m07-7-dar-propriedades-coerentes-aos-corpos)
- [8. Implementar empurrar, segurar e arremessar](#m07-8-implementar-empurrar-segurar-e-arremessar)
- [9. Integrar estados corporais especiais](#m07-9-integrar-estados-corporais-especiais)
- [10. Implementar água física e flutuação](#m07-10-implementar-água-física-e-flutuação)
- [11. Conservar custo, estado e capacidade de diagnóstico](#m07-11-conservar-custo-estado-e-capacidade-de-diagnóstico)
- [12. Verificar e diagnosticar](#m07-12-verificar-e-diagnosticar)

## M07: Objetivo e limites da referência

Construir movimento responsivo e interações legíveis: caminhar, cair, saltar, receber impactos, empurrar, transportar, arremessar e permanecer sobre objetos móveis. Acrescentar escalada, natação e planar somente quando pertencerem ao jogo. Tratar as receitas abaixo como **proposta de arquitetura inspirada na experiência de Breath of the Wild**, não como descrição do código proprietário da Nintendo.

A apresentação da Nintendo na GDC 2017 documenta a discussão de suas decisões de projeto; o catálogo da Havok inclui Breath of the Wild entre os jogos que utilizam sua física. Isso não torna Havok obrigatório nem revela a implementação de cada interação. Usar o backend já integrado ao projeto, salvo impedimento comprovado. Fontes: [GDC Vault](https://www.gdcvault.com/play/1024562/Change-and-Constant-Breaking-Conventions) e [Havok Physics](https://www.havok.com/havok-physics/).

## M07: 1. Registrar o contrato físico

Antes de programar, documentar:

- Unidades de distância, massa, tempo e ângulo; direção da gravidade; limites de velocidade; dimensões representativas do humano.
- Backend, versão, frequência de simulação, APIs de queries, modos CCD disponíveis e ordem de atualização.
- Dono de posição, rotação e velocidade em cada estado: controlador, animação, corpo dinâmico ou recuperação.
- Representações distintas para aparência, movimento, acerto/dano, interação e ragdoll; respectivos grupos de colisão.
- Critérios de chão, rampas, degraus, suportes móveis, esmagamento, queda e mudança de postura.
- Objetos manipuláveis, limites de alcance/esforço, comportamento quando bloqueados, soltura e persistência.

Manter esses dados nos mecanismos já utilizados pelo projeto. Os nomes exemplificados neste módulo são contratos conceituais, não exigência de novas classes, plugins ou frameworks.

## M07: 2. Escolher o motor do personagem

**Cinemático:** calcular intenção de deslocamento e resolver o caminho com varreduras do volume, contatos e deslizamento. Priorizar quando controle de velocidade, degraus e resposta imediata forem centrais. Implementar explicitamente gravidade, impactos externos e interação bidirecional com corpos.

**Dinâmico:** usar um corpo integrado pelo solver e um motor de forças/velocidades limitado. Escolher quando a transferência contínua de movimento for central. Resolver estabilidade vertical, aderência, rampas e aterrissagem sem sobrescrever a velocidade de impactos a cada tick.

**Híbrido:** usar controlador durante locomoção e transferência explícita para reação física ou ragdoll; alternativamente, usar controlador com proxy e forças de interação. Definir estados de autoridade, evitando dois sistemas corrigindo simultaneamente o mesmo root.

O PhysX apresenta CCTs cinemáticos e explica por que empurrar rigid bodies frequentemente exige código específico de gameplay. O Jolt distingue `CharacterVirtual` de um corpo dinâmico e permite um corpo interno que o represente para a simulação. Essas são opções concretas, não prova da escolha de Zelda. Fontes: [PhysX Character Controllers](https://nvidia-omniverse.github.io/PhysX/physx/5.6.0/docs/CharacterControllers.html) e [Jolt CharacterVirtual](https://jrouwe.github.io/JoltPhysics/class_character_virtual.html).

Integrar root motion como intenção de movimento submetida à colisão. Se a animação pedir um avanço bloqueado, corrigir a apresentação; não atravessar a parede para preservar o deslocamento do clip.

## M07: 3. Separar tempo, força e apresentação

Adotar passo físico estável e consumir entradas conforme o relógio do projeto. Capturar botões curtos em buffer para não perdê-los entre ticks; consumir cada comando discreto uma vez. Um frame renderizado pode conter zero, um ou vários ticks físicos. A documentação Unity explicita essa diferença e o custo de aumentar a frequência. Fonte: [Fixed updates, Unity 6000.3](https://docs.unity.com/en-us/engine/6000.3/manual/scripting/managing-time-and-frame-rate/fixed-updates).

Fixar a ordem de execução: entrada → intenção e alvos → queries/motor na etapa apropriada ao backend → solver → leitura de contatos → eventos diferidos → pose visual. Não presumir que o controlador deva rodar antes do solver em todas as engines; documentar quais contatos são atuais e quais pertencem ao tick anterior.

Usar relações dimensionais coerentes:

- `Δv = F × Δt / m`: força em newtons aplicada durante segundos.
- `Δv = J / m`: impulso em newton-segundos aplicado uma vez.
- `Δx = v × Δt`: deslocamento solicitado a partir de velocidade.
- `τ = r × F`: torque de uma força fora do centro de massa.

Se a API integra força internamente, fornecer a força sem multiplicá-la novamente por `Δt`. Se aceitar impulso, não reaplicar um evento a cada substep. Distinguir modos que recebem aceleração ou mudança de velocidade daqueles que recebem força ou impulso.

**Substeps** subdividem tempo de simulação; **iterações do solver** refinam a solução dentro do passo; **interpolação** suaviza apresentação. Não tratá-los como equivalentes. A interpolação do Rigidbody Unity utiliza poses anteriores e acrescenta atraso visual de um tick; a extrapolação pode ultrapassar visualmente limites de colisão. Sincronizar câmera e personagem com a mesma referência temporal. Fonte: [Rigidbody interpolation](https://docs.unity.com/en-us/engine/6000.0/manual/physics-section/physics-overview/rigidbody/rigidbody-interpolation).

Limitar recuperação de atraso de acordo com a engine e medir o pior caso. Registrar se o jogo reduz velocidade de simulação, acumula atraso ou aplica outra política; não descartar tempo silenciosamente nem alterar a gravidade conforme FPS.

## M07: 4. Projetar colisores e consultas

Usar cápsula ou volume simples compatível com o movimento; dimensioná-lo pela passagem e contato pretendidos. Reservar malha detalhada para renderização. Usar colisão estática apropriada ao cenário e primitivas/convexos compostos nos corpos móveis, conforme suporte do backend. Verificar buracos, faces, espessuras e escalas na geometria importada. Fonte técnica: [PhysX Rigid Body Collision](https://nvidia-omniverse.github.io/PhysX/physx/5.4.0/docs/RigidBodyCollision.html).

Separar máscaras de consultas das máscaras de resposta: um alvo pode ser detectável pelo alcance da mão sem bloquear a cápsula. Excluir cabelo e ornamentos do bloqueio de locomoção. Testar se hurtboxes, gatilhos e colliders filhos duplicam eventos de dano ou interação.

Antes de spawn, teleporte, levantar do chão ou sair do agachamento, testar o volume de destino. Usar recuperação limitada de penetração e posição segura conhecida quando necessário. Não confundir teleporte com deslocamento varrido.

Para objetos rápidos, avaliar distância percorrida por tick, espessura do obstáculo e rotação. Ativar CCD nos casos que exigirem; testar sua cobertura na versão utilizada. O CCD por sweep da Unity documenta limitações para movimento angular; aumentar CCD indiscriminadamente não resolve todos os casos. Fonte: [Sweep-based CCD](https://docs.unity.com/en-us/engine/6000.5/manual/physics-section/physics-overview/collision-section/collision-detection/continuous/sweep-based-ccd).

## M07: 5. Construir locomoção e contato com o chão

Separar velocidade desejada, velocidade externa e resultado resolvido. Definir aceleração, frenagem, giro e controle aéreo por estado. Usar curvas autorais para sensação de peso; preservar impulsos relevantes durante sua duração. Calibrar salto por altura e tempo desejados: `v₀ = √(2gh)` só corresponde ao caso balístico simplificado, com gravidade constante e sem arrasto.

Classificar contato por normal e intenção. Com normal unitária `n` e vetor vertical unitário `up`, considerar superfície caminhável quando `dot(n, up) ≥ cos(ângulo_máximo)`, respeitando a semântica da API. Não importar o limite numérico de outra engine sem verificar unidades.

**Rampas:** projetar intenção no plano de suporte e escolher se a velocidade será constante sobre a superfície ou na projeção horizontal. Separar estabilidade parado de deslizamento em inclinação proibida. Resolver quinas sem alternar rapidamente entre chão e parede.

**Degraus:** verificar espaço superior, avanço e apoio final antes de aceitar subida. Limitar altura, continuidade e distância de avanço; uma parede baixa não deve transformar-se em elevador infinito. Exercitar degraus em sequência, diagonal e bordas de degrau. Não pressupor que raio da cápsula e altura configurada sejam independentes.

**Ground snap:** aplicar apenas durante continuidade válida de apoio, dentro da distância permitida. Desativar durante salto, lançamento, velocidade de afastamento do chão, queda além do limite ou saída deliberada de borda. Uma query longa para procurar chão não autoriza colar o personagem numa plataforma distante.

**Tolerâncias:** usar margem de contato, histerese de apoio e tolerância curta de salto conforme a escala. Registrar sua finalidade; não elevar todas para ocultar geometria ruim. O Godot expõe separadamente ângulo de piso, snap, margem, camadas de plataforma e política ao deixá-la, exemplificando a necessidade dessas decisões distintas. Fonte: [CharacterBody3D 4.5](https://docs.godotengine.org/en/4.5/classes/class_characterbody3d.html).

Fazer IK dos pés consumir o apoio resolvido; IK não substitui o controlador nem transforma um pé visualmente encostado em contato físico válido.

## M07: 6. Acompanhar plataformas móveis

Registrar ID estável do suporte, subforma quando necessário, contato no espaço local e transform anterior. Reconstruir a posição desse contato no transform atual para obter o deslocamento do suporte; incluir rotação. Submeter o deslocamento resultante à colisão para não transportar o personagem através de tetos.

A velocidade de um ponto de corpo rígido é `v_ponto = v_COM + ω × (p − COM)`. Usar velocidade linear em unidades por segundo e angular em radianos por segundo. No suporte rotativo, usar somente a velocidade do centro descarta o movimento tangencial.

Escolher uma convenção:

- Guardar velocidade relativa ao suporte e compor a velocidade mundial uma vez.
- Ou guardar velocidade mundial e compensar a mudança de suporte explicitamente.

Ao saltar, herdar a velocidade do ponto de apoio conforme a regra do jogo, uma única vez. Se a engine já transporta o personagem e aplica velocidade de saída, não somar novamente esse resultado. O Jolt fornece velocidade do chão, enquanto o Godot possui política específica de saída de plataforma; consultar a implementação selecionada antes de acrescentar código próprio. Fontes: [Jolt CharacterVirtual](https://jrouwe.github.io/JoltPhysics/class_character_virtual.html) e [Godot CharacterBody3D](https://docs.godotengine.org/en/4.5/classes/class_characterbody3d.html).

Invalidar suporte removido, descarregado ou destruído. Testar troca entre plataformas, elevadores, rotação com personagem fora do centro, aterrissagem sobre plataforma descendente e esmagamento. Definir se esmagamento bloqueia o mecanismo, desloca com segurança ou causa dano; não resolver por penetração crescente.

## M07: 7. Dar propriedades coerentes aos corpos

Definir massa a partir de volume e densidade plausíveis ou de valores autorais documentados. Separar massa, peso, amortecimento e esforço necessário para manipular. Aumentar massa não é uma solução geral para tremor.

Inspecionar centro de massa e tensor de inércia com visualização de debug. Objetos com mesma massa e distribuições diferentes devem poder girar de forma diferente. Atualizar propriedades quando a geometria física ou composição mudar. Usar ajuste autoral de COM somente quando sua função estiver explícita.

Definir atrito estático/dinâmico, restituição e política de combinação por material e backend. Testar madeira, pedra, metal e superfície molhada em rampa e colisão. Um shader metálico não configura atrito; uma textura molhada não muda automaticamente a física. A documentação do PhysX cobre massa, inércia, forças, corpos cinemáticos e sleep. Fonte: [Rigid Body Dynamics](https://nvidia-omniverse.github.io/PhysX/physx/5.4.0/docs/RigidBodyDynamics.html).

Usar geometrias estáveis e relações de massa compatíveis com os contatos/juntas previstos. Aumentar iterações apenas após identificar a dificuldade de convergência; não copiar um limite de razão de massas como lei universal.

## M07: 8. Implementar empurrar, segurar e arremessar

**Empurrar:** detectar contato relevante e aplicar esforço limitado no plano permitido. Considerar velocidade relativa, normal, massa e ponto de aplicação. Não gerar impulso novo de magnitude fixa em cada callback. Se houver várias formas tocando o mesmo corpo, agregar contatos por interação/tick.

**Receber movimento:** definir como uma caixa em queda, pêndulo ou plataforma dinâmica afeta o controlador parado. Só tratar colisões iniciadas pelo personagem deixa esse caso incompleto. Converter impactos em deslocamento/velocidade externa, bloqueio, dano ou mudança de estado conforme contrato. Se o controlador representar peso sobre uma prancha, aplicar a carga pelo mecanismo apropriado uma vez; verificar se o backend já a aplica.

**Segurar/carregar:** usar junta ou drive com força/torque limitados, ou transporte cinemático varrido quando essa for a regra escolhida. Definir alvo em espaço de interação, alcance, colisão do objeto com o mundo e condição de quebra da pegada. Um drive proporcional derivativo pode utilizar `F = k × erro_posição + c × erro_velocidade`; calibrar rigidez e amortecimento com massa e timestep. A documentação PhysX descreve drives com limites, lag e dependência da configuração das juntas. Fonte: [PhysX Joints](https://nvidia-omniverse.github.io/PhysX/physx/5.4.0/docs/Joints.html).

Projetar o alvo para posição alcançável antes de mover. Se o objeto bater numa parede, reduzir avanço, reposicionar o personagem ou soltar conforme regra. Impedir que uma pegada de força infinita catapulte pilhas. Não parentear um corpo dinâmico à mão e teletransportá-lo a cada frame mantendo colisão ativa.

**Mãos e animação:** fazer IK acompanhar os pontos de pega efetivamente resolvidos. Preservar limites do braço; adaptar postura ou recusar alcance impossível. Não deixar o braço puxar o objeto e o objeto puxar o braço em um ciclo sem autoridade definida.

**Soltar/arremessar:** remover a restrição, preservar velocidade pertinente e adicionar o efeito de lançamento uma vez. Para alcançar velocidade mundial desejada, usar `J = m × (v_alvo − v_atual)` quando a API recebe impulso linear e o modelo permitir. Se configurar velocidade diretamente, não aplicar também esse impulso. Verificar espaço de soltura, colisão temporária com o portador e sua restauração, CCD e possíveis giros.

## M07: 9. Integrar estados corporais especiais

Na escalada, exigir superfície elegível, normal, contato, espaço de corpo e destino de transição; usar IK para mãos/pés após resolver a trajetória. Validar passar do paredão ao piso sem atravessar a borda. Separar custo de stamina, deslizamento por umidade e animação de esforço.

Na natação, distinguir entrar, submergir, nadar na superfície, sair na margem e apoiar-se em objeto flutuante. Evitar mudança contínua de estado perto da linha d'água com limiares distintos de entrada/saída.

Ao planar, definir aceleração, sustentação autoral, arrasto, vento relativo, perda de altura e stamina. Não exigir aerodinâmica completa para obter resposta consistente. Aplicar correntes ascendentes do mesmo campo que alimenta sinais visuais.

Para ragdoll e recuperação, seguir [05 — Rig humano](#m05-rig-humano-estrutura-deformação-contato-e-integração-física); para cabelo e roupa, seguir [06 — Face, animação e movimento secundário](#m06-rosto-animação-e-movimento-secundário-de-personagens-anime). Transferir pose e velocidades, suspender autoridade incompatível, testar espaço antes de erguer a cápsula e retornar à locomoção sem teleporte perceptível. Manter física de cabelo/roupa subordinada ao corpo e ao orçamento.

## M07: 10. Implementar água física e flutuação

Manter uma consulta de água que retorne presença, altura ou distância à superfície, corrente e propriedades necessárias. Fazer shader e física compartilharem parâmetros de onda relevantes, sem exigir que cada ondulação decorativa seja simulada. Não usar espuma por profundidade como teste de submersão.

Aproximar volume submerso com pontos ponderados, volumes simples ou análise geométrica compatível com o custo. Distribuir a sustentação espacialmente para produzir torque; somar volumes sem duplicação. A Epic documenta uma aproximação por esferas/pontoons para seu componente de buoyancy. Fonte: [Water Buoyancy Component](https://dev.epicgames.com/documentation/en-us/unreal-engine/water-buoyancy-component-in-unreal-engine).

Para uma aproximação arquimediana, aplicar `F_empuxo = −ρ_água × V_submerso × g` no centro de empuxo, ou parcelas equivalentes nos volumes amostrados. Acrescentar arrasto pela velocidade relativa à corrente, incluindo velocidade angular nos pontos. Coeficientes de jogabilidade devem ser identificados como ajustes, não propriedades medidas do material.

Testar uma prancha vazia e depois com personagem fora do centro. Um controlador cinemático sem transferência de carga pode parecer sem peso; resolver a integração antes de aumentar artificialmente o empuxo. Verificar estabilidade ao entrar na água, virar, encalhar, receber impacto e cruzar limites de volumes aquáticos. Atualizar dados físicos ao quebrar ou alterar o objeto.

Definir por qual caminho a carga de um objeto carregado chega ao suporte. Não contar o peso da caixa novamente no portador se ele já estiver sendo transmitido à prancha por outro contato ou mecanismo físico. Tratar carga sustentada e impacto de aterrissagem como contribuições diferentes, com limites próprios.

## M07: 11. Conservar custo, estado e capacidade de diagnóstico

Filtrar consultas cedo, reutilizar buffers e restringir buscas a candidatos espaciais. Separar camadas para mundo, corpos móveis, personagens, interação, projéteis, ragdolls e sensores conforme necessidade. O PhysX documenta filtros anteriores ao teste detalhado para descartar formas sem executar a fase mais cara. Fonte: [Scene Queries](https://nvidia-omniverse.github.io/PhysX/physx/5.6.1/docs/SceneQueries.html).

Permitir sleep de corpos estabilizados; despertar quando força, suporte, junta ou regra material exigir. Manter estado químico separado de repouso mecânico. Não aplicar forças nulas que despertem todos os objetos. Preservar IDs, transform, velocidades, propriedades alteradas e relações importantes segundo [08 — Mundo sistêmico](#m08-08--mundo-sistêmico-materiais-elementos-e-reações).

Medir corpos ativos, pares, contatos, queries, CCD, juntas, iterações, tempo do motor e tempo de animação. Timestep fixo não comprova determinismo entre plataformas; o PhysX documenta condições específicas de repetibilidade. Fonte: [Simulation](https://nvidia-omniverse.github.io/PhysX/physx/5.4.0/docs/Simulation.html).

## M07: 12. Verificar e diagnosticar

Criar uma pista pequena com rampa limite, escada, borda, corredor estreito, teto, elevador, plataforma rotativa, caixa, esfera, pêndulo e prancha na água. Reproduzir o mesmo percurso em FPS distintos com passo físico constante; variar o passo apenas em experimento separado.

- **Escorrega parado:** visualizar apoio, normal, velocidade relativa, atrito e autoridade do motor.
- **Salta em rampas:** verificar continuidade de contato e gates de snap; preservar saltos intencionais.
- **Voa ao sair da plataforma:** rastrear herança duplicada e referência local/mundial.
- **Caixa atravessa parede carregada:** inspecionar teleporte do alvo, sweep, CCD e limite da pegada.
- **Pilhas explodem:** verificar sobreposição inicial, massas, COM, timestep, juntas e impulsos duplicados.
- **Boia sem inclinar:** conferir pontos de empuxo, distribuição de volume e transferência da carga.
- **Treme somente na câmera:** comparar estado físico com apresentação interpolada antes de alterar o solver.
- **Colisão causa dano múltiplo:** registrar IDs de ataque, corpo, colliders e substep; deduplicar o evento de gameplay.

Aceitar quando o personagem mantém controle, as transições preservam autoridade, os objetos respondem dentro dos limites definidos e a cena representativa atende ao orçamento medido. Entregar logs, vídeo e parâmetros necessários para reproduzir o resultado; marcar verificações indisponíveis como pendentes.

---

# M08: 08 — Mundo sistêmico: materiais, elementos e reações

## M08: Sumário

- [Propósito e evidência](#m08-propósito-e-evidência)
- [1. Separar responsabilidades sem fragmentar o projeto](#m08-1-separar-responsabilidades-sem-fragmentar-o-projeto)
- [2. Definir propriedades de material e estados da instância](#m08-2-definir-propriedades-de-material-e-estados-da-instância)
- [3. Escolher o nível de aproximação](#m08-3-escolher-o-nível-de-aproximação)
- [4. Atualizar por estágios e eventos limitados](#m08-4-atualizar-por-estágios-e-eventos-limitados)
- [5. Implementar calor e fogo](#m08-5-implementar-calor-e-fogo)
- [6. Integrar água, chuva, umidade e gelo](#m08-6-integrar-água-chuva-umidade-e-gelo)
- [7. Implementar eletricidade como regra de jogo](#m08-7-implementar-eletricidade-como-regra-de-jogo)
- [8. Compartilhar vento e correntes ascendentes](#m08-8-compartilhar-vento-e-correntes-ascendentes)
- [9. Destruir e transformar com controle](#m08-9-destruir-e-transformar-com-controle)
- [10. Comunicar possibilidades e estados](#m08-10-comunicar-possibilidades-e-estados)
- [11. Separar LOD visual, simulação e streaming](#m08-11-separar-lod-visual-simulação-e-streaming)
- [12. Salvar, restaurar e reproduzir](#m08-12-salvar-restaurar-e-reproduzir)
- [13. Acrescentar poderes somente se aprovados no escopo](#m08-13-acrescentar-poderes-somente-se-aprovados-no-escopo)
- [14. Validar combinações, não somente efeitos isolados](#m08-14-validar-combinações-não-somente-efeitos-isolados)

## M08: Propósito e evidência

Criar um conjunto pequeno de regras reutilizáveis que produza combinações interessantes entre personagens, objetos e ambiente. Priorizar previsibilidade, descoberta e feedback. **A arquitetura deste módulo é uma proposta de implementação**, não uma reconstrução do código da Nintendo.

A divulgação da palestra dos desenvolvedores de Breath of the Wild na GDC 2017 descreve a intenção de criar objetos e sistemas que interagem entre si e com o jogador, formando uma sensação de química no mundo. Usar essa intenção como referência de design; o texto publicado não documenta um esquema de componentes, algoritmo de propagação ou valores internos. Fontes: [divulgação pelo grupo organizador da GDC](https://www.gamedeveloper.com/design/video-designing-i-zelda-breath-of-the-wild-i-s-unconventional-mechanics) e [registro da apresentação](https://www.gdcvault.com/play/1024562/Change-and-Constant-Breaking-Conventions).

## M08: 1. Separar responsabilidades sem fragmentar o projeto

Manter três responsabilidades identificáveis, aproveitando a arquitetura existente:

- **Física mecânica:** posição, velocidade, colisões, massa, juntas, forças e empuxo.
- **Regras de estado:** calor, combustível, umidade, congelamento, condução, resistência e transformações.
- **Apresentação:** materiais, animação, partículas, luz, áudio, câmera e indicadores que comunicam os estados.

Fazer o estado autoritativo alimentar as três responsabilidades. Um tronco incendiado deve continuar incendiado quando o efeito visual for reduzido. Um objeto com textura de metal não se torna condutor por aparência; seu perfil deve informar o comportamento. Consultar [07 — Física de personagens e objetos](#m07-07--física-de-personagens-e-objetos) para integração mecânica.

Definir um primeiro conjunto de verbos: mover, atingir, aquecer, molhar, queimar, conduzir e quebrar, por exemplo. Acrescentar outros apenas quando criarem decisões úteis. Não tornar todos os objetos interativos por obrigação; comunicar claramente os limites escolhidos.

## M08: 2. Definir propriedades de material e estados da instância

Modelar propriedades reutilizáveis em vez de uma lista de exceções por nome de objeto. Separar perfil compartilhado de estado mutável da instância.

**Perfil de material/interação:**

- Densidade ou classe de massa, atrito, restituição e resistência mecânica.
- Combustibilidade, combustível inicial e velocidade de consumo.
- Capacidade de aquecer/esfriar, limiares de ignição e emissão térmica.
- Capacidade de absorver água, secagem e efeito da umidade.
- Condução elétrica, isolamento superficial e interação com líquidos.
- Elegibilidade de congelamento, transições permitidas e efeito sobre atrito/resistência.
- Resposta a vento, área efetiva, flutuabilidade e representações de colisão.
- Elegibilidade para poderes específicos e regras de destruição/transformação.

**Estado da instância:** ID persistente, perfil/versão, transform, integridade, combustível restante, calor ou temperatura, umidade, estados ativos, tempos de transição, relações com outros objetos e origem causal dos eventos.

Não concentrar todas as combinações num enum gigante: um objeto pode estar quente, molhado e danificado simultaneamente. Usar grandezas e estados ortogonais, com regras para combinações proibidas. Validar dados de entrada: combustível não negativo, raios válidos, limites coerentes e referências existentes.

**Distinguir condução e magnetismo.** Ser metálico/condutor não implica comportamento ferromagnético. O National MagLab explica as diferentes respostas dos materiais a campos magnéticos. Se um poder deve afetar todos os metais, tratá-lo como regra mágica autoral, com uma propriedade como `manipulavel_por_poder`, sem alegar magnetismo real. Fonte: [MagLab — Diamagnetism and Paramagnetism](https://nationalmaglab.org/magnet-academy/watch-play/interactive-tutorials/diamagnetism-and-paramagnetism/).

Criar perfis como madeira seca, madeira encharcada, pedra, cerâmica, metal condutor e material isolante, mas permitir que um perfil base adquira umidade durante o jogo. Evitar duplicar um asset inteiro para cada combinação de estado.

## M08: 3. Escolher o nível de aproximação

Para cada grandeza, definir se é física ou abstrata. Se usar temperatura em graus e energia em joules, manter unidades coerentes; uma aproximação térmica concentrada pode relacionar `ΔT = energia_líquida / (massa × calor_específico)`. Se usar uma barra de calor de zero a um, nomeá-la como normalizada e calibrá-la por gameplay. Não misturar as duas interpretações no mesmo cálculo.

Preferir modelos simples controláveis quando a fidelidade adicional não produzir decisões perceptíveis. Umidade pode ser uma quantidade normalizada; fogo pode assumir oxigênio ambiente disponível; eletricidade pode ser um pulso em grafo. Não adicionar fluidodinâmica, combustão química real ou solver elétrico completo sem necessidade demonstrada.

Definir estabilidade numérica: limitar valores, subdividir atualizações longas quando necessário e evitar taxas negativas inesperadas. Calcular alterações usando o tempo transcorrido do sistema correspondente. Um efeito aplicado duas vezes por segundo não deve depender da quantidade de partículas ou de frames renderizados.

Usar histerese: estabelecer condições distintas para entrar e sair de um estado. Para combustão, exigir calor suficiente, combustível e umidade aceitável; para extinguir, considerar perda de calor, água ou esgotamento. Distinguir apagado ainda quente de frio, evitando reacender/apagar a cada tick no limiar.

## M08: 4. Atualizar por estágios e eventos limitados

Definir o tick das regras independentemente do frame visual, coordenado ao relógio de simulação. Usar callbacks de colisão para registrar contatos/eventos; processar mutações na etapa permitida pela engine. O PhysX, por exemplo, documenta restrições de alteração da cena durante simulação e uma sequência específica de callbacks. Fonte: [PhysX Simulation](https://nvidia-omniverse.github.io/PhysX/physx/5.4.0/docs/Simulation.html).

Usar o seguinte fluxo conceitual, adaptado à infraestrutura existente:

```text
capturar contatos e comandos com tick, IDs e origem causal
agrupar eventos repetidos da mesma interação
ler um estado consistente para avaliar regras
selecionar vizinhos com filtros espaciais e de material
acumular efeitos compatíveis por destino
resolver prioridades e limites
aplicar alterações de estado em lote
agendar novas consequências para a etapa/tick definido
publicar mudanças para física, renderização e áudio
registrar excesso de orçamento e tarefas adiadas
```

Não criar uma cadeia recursiva infinita dentro de `OnCollision`, trigger ou callback equivalente. Usar ID da cadeia, ID do evento, origem, destino, tipo e tick para deduplicação apropriada. Não deduplicar indiscriminadamente todos os golpes no mesmo tick: ataques diferentes podem ser legítimos.

Definir precedência de eventos simultâneos: submersão pode extinguir combustão; destruição pode invalidar um contato; um objeto removido não pode receber novo dano na mesma transação. Ordenar por IDs estáveis quando útil à reprodução. Isso melhora diagnóstico, mas não demonstra determinismo físico entre máquinas.

Estabelecer orçamento de vizinhos, contatos, raios, eventos por origem e custo por tick. Quando excedido, adiar com idade/prioridade e evitar inanição; não descartar silenciosamente consequências críticas. Exibir contadores em debug e permitir reproduzir a sobrecarga.

## M08: 5. Implementar calor e fogo

Escolher fontes térmicas explícitas: chama, superfície quente, habilidade e ambiente, conforme escopo. Fazer a fonte fornecer taxa ou efeito de aquecimento; combinar múltiplas fontes com limites documentados. Aquecer material inflamável antes de acendê-lo quando essa antecipação contribuir para a leitura.

Para propagação, buscar candidatos próximos, filtrar combustível/umidade e verificar caminho de transferência apropriado. Contato, proximidade e exposição ao vento podem ter regras distintas. Não permitir transmissão através de paredes só porque os centros estão dentro de uma esfera, salvo escolha deliberada do jogo.

Representar vegetação extensa por células ou regiões de combustível, com resolução independente das folhas renderizadas. Usar objetos individuais onde identidade, transporte ou destruição importarem. Sincronizar fronteiras entre regiões; não atualizar cada lâmina de grama como Rigidbody ou emissor completo.

Ao queimar, consumir combustível, produzir calor e atualizar integridade conforme o perfil. Fazer emissões visuais reagirem à intensidade e área; não usar o número de partículas para calcular dano. Aplicar dano contínuo com tempo e alvo deduplicados. Um personagem com vários colliders não deve receber multiplicação acidental de dano.

Ao acabar o combustível, transicionar para estado consumido, brasas ou carvão segundo a regra. Persistir essa mudança. Diferenciar uma fogueira de recurso renovável de uma caixa destrutível. Se o fogo gerar corrente ascendente, publicar uma contribuição no campo de vento com intensidade, extensão e decaimento definidos.

## M08: 6. Integrar água, chuva, umidade e gelo

Distinguir contato superficial, chuva, imersão parcial e submersão. Ajustar umidade e resfriamento pela exposição relevante. Definir proteção por cobertura quando fizer parte do gameplay; um telhado visual precisa de representação consultável se deve bloquear chuva.

Fazer água reduzir calor e/ou extinguir conforme quantidade, duração e material. Evitar que qualquer partícula de gota apague instantaneamente todo incêndio. Para simplificação intencional, documentar o limiar de gameplay e comunicá-lo claramente.

Relacionar umidade a aderência, ignição, efeitos elétricos e aparência apenas nos materiais previstos. Manter o estado comum; não criar quatro sistemas de “molhado” que expiram em tempos diferentes. Vapor e gotejamento devem ler esse estado.

Se gelo pertencer ao escopo, definir quantidade congelável, mudança de atrito, integridade e reversão. Atualizar colisão e suporte em etapas seguras. Não criar um volume sólido sobre personagem/objeto sem resolver ocupação. Testar derretimento sob os pés e retorno à água, com transição do controlador e persistência.

## M08: 7. Implementar eletricidade como regra de jogo

Escolher explicitamente entre circuito simplificado, pulso em grafo de contatos ou área de efeito. Não misturar essas representações sem contrato. Para um pulso, construir vizinhança elegível por contato/conectividade e material; restringir distância e obstáculos quando a regra exigir.

Usar uma fila com visitados por pulso, energia/intensidade finita e atenuação. Não transformar cada receptor em nova fonte de intensidade total, criando amplificação ilimitada. Definir ramificação, duração, imunidade temporária por evento e término. Interromper conectividade quando um objeto for removido ou perder contato.

Representar trechos de água por volumes/regiões adequados à escala. A eletrização de uma poça não deve atingir todo um oceano por compartilhar o mesmo asset. Definir explicitamente limites de alcance e conexão. Tratar umidade como modificador autoral de resposta; esses efeitos são regras de entretenimento, não modelo de segurança elétrica real.

Fazer arcos, luz e som indicarem fontes e caminhos válidos. Se o jogador mover uma peça condutora para fechar uma ligação, atualizar o grafo antes de avaliar o próximo pulso. Reservar simulação de tensão/corrente para puzzles que realmente dependam desses valores.

## M08: 8. Compartilhar vento e correntes ascendentes

Criar uma fonte comum consultável de vento espacial/temporal. Compor direção regional, rajadas e fontes locais conforme orçamento. Definir se a saída representa velocidade do ar ou aceleração de gameplay; não usar o mesmo número com unidades diferentes em consumidores distintos.

Calcular resposta de objeto ou personagem a partir do vento relativo ao ponto relevante. Aplicar área/exposição, massa, arrasto e limites conforme o modelo escolhido. Evitar que um objeto já acompanhando o vento acelere indefinidamente por ignorar velocidade relativa.

Fazer vegetação, roupas, fumaça, faíscas e partículas consumirem o campo compartilhado. Permitir ruído visual secundário de pequena escala, preservando a direção que orienta o jogador. Uma corrente ascendente pode afetar planar sem obrigar todas as pedras a levitarem; explicar elegibilidade por regra de resposta.

## M08: 9. Destruir e transformar com controle

Começar por peças previamente preparadas, juntas quebráveis ou substituição por estados de dano. Definir quais impactos contam: velocidade relativa, impulso estimado, tipo de ferramenta, integridade e cooldown. Não interpretar quantidade de callbacks como energia de impacto.

Ao quebrar um objeto, remover/substituir o corpo pai uma vez, distribuir massa e velocidades de forma coerente e transferir combustível, umidade e estados relevantes. Atribuir IDs derivados/estáveis às peças persistentes. Evitar peças nascendo sobrepostas e explosões numéricas.

Separar detritos decorativos de fragmentos que podem bloquear, conduzir, queimar ou apoiar personagem. Limitar duração e quantidade dos decorativos. Não desaparecer com um fragmento de gameplay enquanto ele sustenta o jogador ou participa de um puzzle.

Atualizar contatos, grafo elétrico, suporte, navegação e apresentação somente onde forem afetados. Destruição total do mundo não é requisito para interações ricas; ampliar a simulação apenas após validar a necessidade e o custo.

## M08: 10. Comunicar possibilidades e estados

Criar sinais consistentes de objeto móvel, inflamável, condutor, quebrável e escalável. Usar material, silhueta, fixações, estado visual e feedback de tentativa. Não usar apenas cor para informação essencial; associar forma, animação, som ou ícone quando necessário.

Numa entrevista sobre Tears of the Kingdom, os desenvolvedores relacionam sua abordagem à do título anterior e discutem sinais para indicar objetos que não podem ser movidos/quebrados. Usar o princípio de legibilidade como referência; os exemplos específicos pertencem ao contexto dessa entrevista sobre a continuação. Fonte: [Nintendo — Ask the Developer, parte 5](https://www.nintendo.com/us/whatsnew/ask-the-developer-vol-9-the-legend-of-zelda-tears-of-the-kingdom-part-5/).

Exibir antecipação antes de consequências fortes: aquecimento, madeira escurecendo, faíscas de condução, estrutura prestes a romper. Preservar o visual anime por massas de cor, formas claras e efeitos controlados, conforme [04 — Cenários, iluminação e VFX](#m04-cenários-iluminação-vegetação-água-e-vfx-para-jogos-3d-anime).

## M08: 11. Separar LOD visual, simulação e streaming

Não usar visibilidade de câmera como único critério de existência de uma reação. Definir níveis distintos: apresentação completa, apresentação reduzida, simulação próxima, simulação distante agregada e estado persistido/descarregado.

Manter consequências relevantes fora da câmera. Reduzir frequência de regras distantes quando permitido, acumulando tempo corretamente. Preservar uma região ativa quando ela puder afetar diretamente o jogador ou um objeto importante. Evitar fazer a física mudar ao girar a câmera.

Planejar fronteiras de streaming: quem possui a fonte de fogo, quem calcula seus vizinhos e como eventos cruzam regiões. Evitar propagação duplicada ou interrompida na borda. Quando uma região estiver ausente, usar política explícita: pausa, evolução agregada ou processamento adiado com limites. Não simular horas de incêndio tick a tick durante um carregamento.

**Sleep mecânico não é suspensão química.** Um corpo imóvel pode continuar queimando, secando ou conduzindo. Se uma reação alterar suporte, massa ou junta, despertar somente os corpos necessários e atualizar a representação física correspondente.

## M08: 12. Salvar, restaurar e reproduzir

Persistir IDs, versão de perfil, estados mutáveis, transform, velocidades quando pertinentes, relações, peças destruídas e tempos de referência. Definir quais eventos pendentes sobrevivem ao save; não repetir recompensa, dano ou criação de item ao recarregar.

Restaurar primeiro objetos e IDs; depois relações/juntas/conexões; em seguida estados das regras; por fim apresentação e participação na simulação. Validar referências ausentes e spawn ocupado. Resolver estado incompatível com nova versão por migração explícita.

Registrar seed quando houver aleatoriedade, tick inicial, comandos e configuração relevante para diagnóstico. Mesmo um solver com garantias de determinismo depende de condições de integração. A Havok declara essa dependência em relação à engine; não prometer repetição entre plataformas apenas por usar timestep fixo ou uma seed. Fonte: [Havok Physics — determinismo](https://www.havok.com/havok-physics/).

## M08: 13. Acrescentar poderes somente se aprovados no escopo

Para uma habilidade inspirada em **Stasis**, definir elegibilidade, duração, estado salvo, comportamento de juntas, captação limitada de impulsos e soltura segura. O acúmulo de energia durante congelamento é uma regra autoral; delimitar direção, intensidade, colisão na liberação e interação com save/streaming.

Para uma habilidade inspirada em **Magnesis**, definir alvos, alcance, oclusão, força/torque máximos e controle de pose. Reutilizar manipulação física do módulo 07; não teleportar rigid bodies através de paredes. Nomear a regra fictícia de elegibilidade sem confundi-la com ferromagnetismo real.

Não acrescentar automaticamente Ultrahand, construção de veículos ou sistemas da continuação. A referência solicitada orienta a experiência; não exige copiar todas as habilidades de outro jogo.

## M08: 14. Validar combinações, não somente efeitos isolados

Montar as cenas abaixo conforme os sistemas escolhidos. Para cada cena, registrar preparação, ação, resultado esperado, observação e custo:

1. **Caixa e rampa:** empurrar dois materiais com massas comparáveis; verificar atrito, rotação, esforço e contato do personagem.
2. **Prancha flutuante:** subir fora do centro e arremessar carga sobre ela; verificar peso, torque, empuxo e suporte móvel.
3. **Fogo e madeira molhada:** aquecer peças seca/molhada equivalentes; observar atraso, ignição e feedback coerentes.
4. **Chuva e cobertura:** incendiar material coberto e exposto; verificar exposição e política de extinção.
5. **Fogo e vento:** mudar rajada junto à vegetação; conferir direção visual, propagação e limites de custo.
6. **Fogo e planador:** atravessar corrente ascendente produzida por combustão; extinguir a fonte e verificar decaimento.
7. **Condutor móvel:** aproximar/remover peça que fecha uma cadeia elétrica; verificar conectividade e ausência de dano duplicado.
8. **Poças independentes:** aplicar pulso numa delas; confirmar que outra isolada não é atingida por identidade compartilhada de material.
9. **Destruição em combustão:** quebrar caixa incendiada; conferir continuidade de combustível, identidade das peças e remoção do pai.
10. **Gelo sob apoio:** derreter plataforma, quando implementada; validar queda/natação e remoção segura de colisão.
11. **Objeto fora da câmera:** iniciar reação, olhar para outro lado e retornar; confirmar política de simulação e apresentação.
12. **Fronteira de streaming:** propagar calor e mover objeto através da borda; verificar propriedade, continuidade e eventos únicos.
13. **Save durante reação:** salvar durante combustão, carga elétrica ou poder; recarregar e conferir estados, relações e ausência de repetição de recompensas.
14. **Sobrecarga controlada:** provocar cadeia grande de materiais; medir filas, latência e orçamento, preservando os efeitos críticos.
15. **FPS diferentes:** repetir entrada equivalente com o mesmo tick físico; verificar taxas de dano, consumo e propagação independentes do render.

Considerar aprovada uma interação quando o jogador puder prever a regra, reconhecer sua ativação, explorar combinações e reproduzir o resultado dentro das tolerâncias documentadas. Corrigir primeiro a regra ou sua representação quando houver contradição; não acrescentar VFX para esconder falha de estado.

---

# M09: Integração, exportação, compatibilidade e desempenho

Pesquisa: 17/10/2026. Usar a versão encontrada no projeto como autoridade para APIs e recursos. Os links documentam ferramentas e contratos; não autorizam trocar a arquitetura existente.

## M09: Sumário

- [1. Auditar o ambiente](#m09-1-auditar-o-ambiente)
- [2. Provar o transporte dos dados](#m09-2-provar-o-transporte-dos-dados)
- [3. Integrar o renderer](#m09-3-integrar-o-renderer)
- [4. Integrar animação, rig e física](#m09-4-integrar-animação-rig-e-física)
- [5. Construir níveis de qualidade](#m09-5-construir-níveis-de-qualidade)
- [6. Medir e corrigir gargalos](#m09-6-medir-e-corrigir-gargalos)
- [7. Preservar reprodução e manutenção](#m09-7-preservar-reprodução-e-manutenção)

## M09: 1. Auditar o ambiente

Localizar os arquivos que identificam engine, versão, render pipeline e dependências. Em Unity, examinar `ProjectSettings/ProjectVersion.txt`, manifests/locks de pacotes e assets do pipeline; em Unreal, examinar `.uproject`, plugins, configuração e versão efetiva do editor/build; em Godot, examinar `project.godot`, renderer e versão do executável. Usar o equivalente para outra engine.

Confirmar formato dos assets de origem, importador, configuração de automação, DCC e versões de ferramentas. Registrar plataforma/API gráfica, recursos disponíveis, backend de física, precisão, frequência de simulação e processamento de animação. Não confundir a versão da documentação recuperada com a instalada.

Separar quatro estados para cada recurso: já implementado e observado; disponível, mas ainda não integrado; protótipo; indisponível/não verificado. Não adicionar dependência externa para um recurso já resolvido pelo projeto.

Antes de automatizar, inspecionar as interfaces expostas e executar uma operação pequena e reversível. Não inventar comandos de Blender, Unity ou Unreal. Quando trabalhar sem acesso à engine, entregar código/especificação e marcar os testes de runtime como pendentes.

## M09: 2. Provar o transporte dos dados

### M09: Arquivo mínimo de teste

Criar uma amostra de exportação contendo uma mesh com mais de um material, canais auxiliares, esqueleto, uma torção, uma expressão, um corretivo e a informação usada pelo outline. Incluir uma textura de dados com valores distinguíveis. Verificar o resultado no destino antes do lote de produção.

Comparar:

- Escala, orientação frontal, handedness, pivôs e espelhamento.
- Hierarquia, nomes, bind matrices, número de influências e pesos após importação.
- Triangulação, UVs, seams, normals/tangents e atributos adicionais.
- Quantidade, nomes e amplitude dos morphs; normais de morph quando necessárias.
- Clips, duração, frequência de amostra, root motion e curvas/eventos relevantes.
- Materiais, submeshes, texturas, color spaces, compressão e transparência.
- Sockets, bounds, LODs e representação física.

Não interpretar “arquivo abriu” como preservação dos dados. Comparar uma pose e uma expressão deliberadamente exigentes.

### M09: Limites dos formatos

O [glTF 2.0](https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html) transporta meshes, skins, morph targets e canais de animação de transforms/pesos, além de materiais e extensões. Seu núcleo não é um transporte geral de todo grafo de rig, shader e física de um DCC. Definir o que será convertido, assado, reconstruído ou mantido em formato nativo.

O [exportador glTF do Blender 4.2](https://docs.blender.org/manual/en/4.2/addons/import_export/scene_gltf2.html) possui opções para shape keys e dados associados. Isso não garante que qualquer shader de nodes ou driver seja convertido. O [pipeline FBX Skeletal Mesh da Epic](https://dev.epicgames.com/documentation/unreal-engine/fbx-skeletal-mesh-pipeline-in-unreal-engine?lang=en-US) também tem convenções e limitações próprias; confirmar versão do exportador e do importador, inclusive no uso de alternativas como Interchange.

Quando uma constraint apenas produz animação offline, considerar bake das transformações finais em uma cópia exportável. Quando precisa responder em tempo real a chão, alvo, pose ou objeto, implementar a lógica correspondente no runtime. Não substituir uma necessidade interativa por um clip assado sem explicitar a perda.

Se considerar VRM/MToon, confirmar suporte dos dois lados. A [especificação MToon 1.0](https://github.com/vrm-c/vrm-specification/blob/master/specification/VRMC_materials_mtoon-1.0/README.md) define um modelo toon específico, não um formato universal para qualquer shader anime. Preservar materiais alternativos quando o destino não interpretar a extensão.

### M09: Cor e texturas

Separar arquivo fonte, codificação da textura, espaço de trabalho e transformação de exibição. Equalizar iluminação, exposição e tonemapping ao comparar DCC e engine. Uma diferença de view transform pode parecer um defeito de material: consultar [Blender — Displays and Views](https://docs.blender.org/manual/en/5.4/render/color_management/displays_views.html) e a documentação da versão realmente usada.

Definir compressão por conteúdo e plataforma. Máscara facial pode sofrer com blocos/quantização; normal map precisa de canais e convenção corretos; recorte de cabelo precisa de alpha e mip adequados. Avaliar texturas comprimidas no jogo, não somente o PNG original. Evitar duas conversões sRGB→linear ou a conversão de dados numéricos tratados como cor.

## M09: 3. Integrar o renderer

### M09: Unity

Preservar Built-in, URP ou HDRP identificado. Consultar os pacotes instalados antes de escrever HLSL, Shader Graph, Renderer Features ou RenderGraph. Não copiar callbacks e includes de outra geração de URP sem verificar.

Implementar os passes e dados requeridos pelo projeto: cor, profundidade, normals, sombras e motion vectors. Um shader que só aparece no passe de cor pode falhar em SSAO, antialiasing temporal, sombras ou composição. Demonstrar consumo de probes/GI quando essa integração for prometida.

Verificar compatibilidade com SRP Batcher e com a estratégia de instancing adotada; são mecanismos diferentes. A organização de constant buffers e o layout das propriedades são relevantes, como mostra o [código oficial LitInput da Unity](https://github.com/Unity-Technologies/Graphics/blob/master/Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl). Usar a revisão compatível com o pacote, não copiar `master` sem fixar contexto.

### M09: Unreal

Preferir os recursos e materiais já usados. Diferenciar material comum, post-process, custom node e alteração de shading model/engine: eles têm capacidades e custos de manutenção distintos. Um custom node de material não transforma automaticamente a arquitetura de iluminação deferred.

Verificar depth, custom depth/stencil, motion vectors, translucência, sombras e iluminação indireta nos passes em que o efeito atua. Não atribuir a SSR/GTAO uma necessidade universal de deferred apenas porque um estúdio o escolheu para seu projeto.

Adotar Lumen, Nanite, sistemas de água e recursos experimentais somente após compatibilidade e medição. Testar meshes deformadas, material masked, WPO e conteúdo distante conforme o recurso suportado na versão. Não converter toda a vegetação ou todos os personagens por associação ao nome de um recurso.

### M09: Godot ou engine própria

Adaptar o mesmo contrato a shader, renderer e recursos efetivamente presentes. Para locomoção em Godot, verificar o comportamento documentado de [CharacterBody3D 4.5](https://docs.godotengine.org/en/4.5/classes/class_characterbody3d.html), incluindo plataformas e funções que já incorporam o passo de física. Evitar multiplicar `delta` ou adicionar velocidade de suporte duas vezes.

Em renderer próprio, priorizar recursos básicos verificáveis: transforms, skinning, morphs, luz/sombras, dados de material, passes auxiliares e captura de diagnóstico. Não criar um novo renderer como pré-requisito para uma tarefa de arte se a engine existente puder atendê-la.

## M09: 4. Integrar animação, rig e física

Definir um grafo de dependências e os espaços de cada dado. Distinguir pose calculada, transform físico, pose visual interpolada e câmera. Alvos de gameplay devem consultar a representação adequada, não inferir velocidade autoritativa de uma mesh interpolada.

Por estado, registrar:

- Quem calcula o movimento desejado e quem resolve colisão.
- Quem aplica root motion e quando uma delta é consumida.
- De que pose são lidos drivers corretivos e colisores dos secundários.
- Quais contatos prendem mãos/pés e em qual referencial.
- Quem controla o root no ragdoll e na recuperação.
- Quando emitir eventos de impacto/apoio e quando consumi-los em animação/VFX.

No modo de gameplay, sincronizar curvas de contato com o motor. Em ragdoll/physical animation, compor alvos e resultado do solver explicitamente. Recalcular a orientação da cabeça usada no shader a partir da pose correspondente, não de um frame anterior por ordem acidental.

Verificar culling de animação. Desligar atualização visual fora da tela pode interromper ossos usados por attachment, colisores ou lógica. A [documentação do Skinned Mesh Renderer](https://docs.unity.com/en-us/engine/6000.0/manual/assets-and-media/asset-types/mesh/components-reference/class-skinned-mesh-renderer) descreve bounds e comportamento de atualização. Separar necessidades de gameplay de economia de render em vez de ativar atualização completa para todos.

## M09: 5. Construir níveis de qualidade

Projetar LODs em múltiplas dimensões:

- Geometria e silhueta.
- Materiais, máscaras, efeitos de tela e passes.
- Bones, influências, morphs e frequência de animação.
- Cloth, spring bones, ragdoll e proxies de colisão.
- Vegetação, sombras, probes/reflexos, partículas e distância.
- Carregamento de assets e atualização de estados sistêmicos.

Vincular cada redução à câmera, plataforma e medição. Preservar sockets, colisores de gameplay e identidade necessária. Reduzir o número de bones exportados exige remapeamento de pesos e referências, não apenas apagar objetos da hierarquia.

Não vincular automaticamente LOD visual a simulação. Uma árvore fora da câmera pode continuar queimando; uma caixa distante pode sustentar um objeto persistente. Usar critérios de relevância física, dependências e política de mundo para decidir o que pode dormir ou ser simplificado.

Testar transições em ambas as direções, após pausa, teleporte e troca de roupa. Evitar expressão resetada, perda de alpha, hair pop, objeto que muda de massa, colisor desaparecido e mudança de regras entre perfis gráficos.

## M09: 6. Medir e corrigir gargalos

Montar uma captura de referência com versão do projeto, build, hardware, resolução interna/saída, AA, qualidade, VSync/cap, câmera, duração e população. Incluir carregamento frio e percurso aquecido quando hitches fizerem parte do problema. Não comparar Editor em uma condição com build final em outra.

Usar as ferramentas presentes: [Unity Profiling Tools](https://docs.unity.com/en-us/engine/6000.0/manual/analysis/performance-profiling-tools), [coleta de dados na plataforma](https://docs.unity.com/en-us/engine/6000.0/manual/analysis/profiler/profiling-applications), [Unreal Insights](https://dev.epicgames.com/documentation/pt-br/unreal-engine/unreal-insights-in-unreal-engine) ou equivalente. Captura de frame ajuda a localizar passes e buffers; tracing temporal ajuda a localizar picos e dependências. A [Epic distingue esses usos](https://dev.epicgames.com/documentation/unreal-engine/introduction-to-performance-profiling-and-configuration-in-unreal-engine).

Registrar medianas/percentis de frame time, picos, CPU main/render thread, GPU, física, animação, memória e streaming relevantes. Considerar interferência do profiler. Não somar cegamente CPU e GPU, pois podem executar em sobreposição; investigar caminho crítico, sincronização e esperas.

A relação matemática é `tempo_por_frame_ms = 1000 / FPS`: 60 FPS corresponde a cerca de 16,67 ms; 30 FPS, 33,33 ms. Esses números não atribuem todo o intervalo a um único sistema. Definir margens e orçamentos por alvo após medir a amostra.

Priorizar segundo o gargalo:

- **CPU de física:** contatos, bodies ativos, colisores complexos, queries, substeps, iterações e regras por objeto; aproveitar sleep e índices espaciais sem quebrar sistemas.
- **CPU de animação:** constraints, retarget, IK, secundários, crowd e trabalho fora da câmera; reduzir apenas o que não participa de gameplay.
- **CPU de render:** materiais, instâncias, submissões e variantes; verificar batching real.
- **GPU:** overdraw, transparência, outlines, sombras, samples, bandwidth e resolução; medir por passe.
- **Memória:** texturas residentes, duplicação, morphs, buffers, caches e picos de streaming.
- **Hitches:** instanciação, descompressão, compilação de shader/PSO, carregamento e garbage collection conforme a engine.

Alterar um grupo de causas por vez. Repetir o cenário que revelou o problema e um caso adjacente que possa regredir. Encerrar otimização quando o alvo estiver atendido ou o limite restante estiver claramente identificado.

## M09: 7. Preservar reprodução e manutenção

Guardar fontes editáveis, configurações de exportação/importação, versões e as cenas usadas para verificar. Não versionar caches regeneráveis como se fossem assets fonte, nem remover dados autorais durante otimização.

Documentar canais de material, dados de rig, perfis físicos, IDs estáveis e regras de estados no local já adotado pelo projeto. Em atualização, preservar referências e migrar contratos de forma explícita. Testar um asset antigo e um novo.

Ao entregar, separar “gerado”, “importado”, “executado”, “validado visualmente” e “medido no alvo”. Fornecer caminhos e evidências correspondentes. Uma falha de acesso a uma ferramenta limita apenas as verificações dependentes dela; concluir o trabalho independente e deixar o procedimento necessário pronto.

---

# M10: Validação integrada e receitas para a implementadora

Aplicar os casos relevantes ao escopo e aos riscos da mudança. Não executar a suíte inteira para um ajuste visual isolado sem dependências. Os procedimentos e critérios abaixo são propostas de engenharia desta Skill; adaptar números e tolerâncias ao contrato do jogo.

## M10: Sumário

- [1. Preparar uma verificação honesta](#m10-1-preparar-uma-verificação-honesta)
- [2. Bancada de arte e render](#m10-2-bancada-de-arte-e-render)
- [3. Bancada de rig e animação](#m10-3-bancada-de-rig-e-animação)
- [4. Bancada de física e materiais](#m10-4-bancada-de-física-e-materiais)
- [5. Testar continuidade e desempenho](#m10-5-testar-continuidade-e-desempenho)
- [6. Corrigir por hipótese](#m10-6-corrigir-por-hipótese)
- [7. Organizar incrementos executáveis](#m10-7-organizar-incrementos-executáveis)
- [8. Entregar evidências](#m10-8-entregar-evidências)

## M10: 1. Preparar uma verificação honesta

Antes da alteração, registrar cena, configuração, câmera, pose/percurso e versão dos assets. Guardar uma captura ou resultado comparável quando houver baseline. Fixar os parâmetros que não fazem parte do experimento.

Para cada caso, registrar pré-condição, ação, resultado esperado, tolerância e evidência. Distinguir:

- Verificação de estrutura: arquivos, canais, nomes, pesos e referências.
- Teste funcional: resultado observado no sistema.
- Revisão visual: qualidade de forma, leitura e atuação.
- Medição de custo: tempo/memória no cenário e hardware definidos.

Não marcar uma verificação funcional como executada porque o código parece correto. Não tratar ausência de exceção como prova de silhueta, contato ou estabilidade temporal. Quando a ferramenta estiver indisponível, concluir a parte possível e registrar o teste pendente com procedimento reproduzível.

## M10: 2. Bancada de arte e render

### M10: ART-01 — Forma

Usar material uniforme, câmera conhecida e luz neutra. Capturar frente, perfil, costas, três quartos e vistas de gameplay. Verificar proporções, espessura de elementos, encaixes e identidade. Fazer uma segunda rodada com o personagem no tamanho habitual de tela.

Aceitar quando as formas importantes forem reconhecíveis e não houver uma vista prevista que desfaça a identidade. Separar problemas de perspectiva daqueles de geometria antes de alterar o modelo.

### M10: ART-02 — Luz, rosto e contorno

Manter personagem parado e orbitar a luz; depois manter luz parada e animar cabeça/corpo. Testar luz acima, abaixo e quase alinhada ao eixo vertical da cabeça. Inspecionar máscara facial, direção da luz, normais, sombra externa e outline em debug views separados.

Aceitar quando não houver troca errada de lado, normalização indefinida, fronteira de sombra fora do contrato ou contorno que abre ao torcer. Não corrigir o lado facial invertendo albedo ou iluminando o personagem inteiro permanentemente.

### M10: ART-03 — Materiais e transparência

Comparar pele, tecido, metal, cabelo e olhos sob a mesma iluminação. Colocar dois personagens parcialmente sobrepostos. Testar franja, sobrancelhas, cílios, partículas e água contra fundo claro e escuro.

Aceitar quando os passes preservarem oclusão pretendida, materiais forem distinguíveis e olhos de uma pessoa não aparecerem através de outra. Confirmar depth/shadow/motion passes quando participarem do renderer.

### M10: ART-04 — Cenário e navegação

Percorrer o cenário com câmera real, combate/efeitos ativos e condições de dia/noite previstas. Verificar marcos, caminhos, entradas, vegetação, terreno, margens e volumes físicos.

Aceitar quando as interações forem legíveis, passagens corresponderem à escala e a composição sobreviver à navegação. Não aceitar uma área que só funciona a partir da câmera usada pelo artista.

### M10: ART-05 — Movimento e distância

Gravar pan lateral, giro rápido, aproximação, afastamento, mudança de LOD e corte de câmera. Testar antialiasing, resolução interna e upscaler suportados. Inspecionar cabelo, folhas, highlights, linhas finas e sombras.

Comparar sem e com o recurso suspeito para localizar ghosting, shimmer, perda de cobertura ou pop. Aceitar segundo a tolerância visual do projeto, registrando as condições; não prometer ausência absoluta de aliasing em qualquer resolução.

## M10: 3. Bancada de rig e animação

### M10: RIG-01 — Juntas

Montar um clip curto com neutral, braço elevado frontal/lateralmente, mão na nuca, alcance cruzado, cotovelo flexionado com rotação do antebraço, mão fechando, agachamento, joelho alto, passada longa, apoio unilateral e pé articulado.

Testar flexão e torção isoladas e combinadas. Comparar silhueta e zonas de compressão. Medir volume apenas como dado auxiliar: um volume conservado pode manter uma forma esteticamente errada.

### M10: RIG-02 — Controles

Alternar IK→FK→IK e espaços em poses estáticas e durante movimento. Testar alvo inalcançável e membro quase estendido. Conferir posição/orientação mundial, pole, comprimento e continuidade do twist.

Aceitar quando o matching não produzir salto perceptível e o solver tiver comportamento definido nas singularidades. Inspecionar frame anterior e posterior; não aprovar só porque o controle mudou de nome ou modo.

### M10: RIG-03 — Correctives e exportação

Testar neutral, cada amostra treinada/esculpida, pontos intermediários e combinações não amostradas. Exportar e repetir na engine. Verificar driver, espaço, ganho e ordem de aplicação.

Aceitar quando as correções sejam suaves dentro do envelope definido, zerem na neutral e sobrevivam ao pipeline. Registrar onde não generalizam. Para soluções aprendidas, separar movimentos de validação daqueles usados na preparação/treinamento.

### M10: RIG-04 — Face e fala

Testar emoções, intensidade baixa/média/alta, blink unilateral/completo, gaze, mandíbula e fala com áudio. Combinar sorriso com visema, blink com emoção e olhar extremo com fechamento da pálpebra.

Aceitar quando houver identidade consistente, fechamento de olho/lábios, ausência de dupla abertura e bom contato das partes. Não aceitar lip-sync apenas com um slider de vogal movendo-se sem reprodução da frase.

### M10: RIG-05 — Contatos e física

Executar locomoção em rampa, degrau, borda e plataforma que translada/gira. Testar empunhaduras, apoio das duas mãos, início/fim da escalada e transição ragdoll→get-up quando existente.

Medir deslizamento do pé no referencial do suporte e verificar pelvis/alcance. Aceitar quando o pé for liberado durante swing/perda de suporte e não arrastar a plataforma nem puxar o personagem para fora de uma ação.

### M10: RIG-06 — Secundários

Testar giro, corrida/parada, salto, queda, vento, postura extrema, pausa, teleporte, troca de roupa, culling/retorno e LOD. Executar vários ciclos.

Aceitar quando o estado de repouso for estável, não houver energia crescente sem estímulo e as transições preservarem ou reinicializarem o estado conforme a regra. Não esconder uma interpenetração permanente com amortecimento extremo.

## M10: 4. Bancada de física e materiais

Montar uma área pequena com chão, rampa, escada, borda, teto baixo, plataforma móvel, caixa, esfera/pedra, tronco, objeto metálico e tanque/área de água. Incluir vento, fonte de calor e fonte elétrica apenas se essas interações estiverem no escopo.

Definir perfis físicos e regras antes do teste. Os resultados abaixo exemplificam a intenção; adaptar ao design documentado.

### M10: PHY-01 — Locomoção e apoio

Subir/descer a rampa, atravessar emendas, encostar em cantos, agachar sob teto e tentar levantar. Saltar na borda e aterrissar. Aceitar quando o corpo não atravessar superfícies previstas, não ganhar subida indevida em paredes e ground snap não cancelar um salto válido.

### M10: PHY-02 — Suporte móvel

Andar e parar sobre plataforma que translada, gira e inverte direção. Saltar e pousar nela. Repetir com um tronco flutuante se existir.

Aceitar quando a política de herança de movimento estiver clara, sem soma dupla de velocidade nem perda de contato por comparação em referenciais diferentes. Verificar a velocidade no ponto de apoio, inclusive contribuição angular.

### M10: PHY-03 — Massa e manipulação

Empurrar objetos de massas diferentes, segurar perto de uma parede, girar, soltar e arremessar. Tentar pegar um objeto sem espaço livre.

Aceitar quando peso/resistência forem percebidos, manipulação não atravessar paredes, limites forem respeitados e soltar não injetar energia ou deslocar o jogador por colisão inicial. Confirmar que força e impulso não dependem da taxa de render.

### M10: PHY-04 — Estabilidade e impacto rápido

Empilhar objetos, aplicar uma perturbação controlada e deixá-los repousar. Lançar o menor/mais rápido objeto previsto contra uma superfície fina representativa. Testar joints existentes com cargas plausíveis.

Aceitar quando o sistema repousar dentro da tolerância, não produzir energia crescente e o conjunto de testes de colisão rápida não apresentar passagem através da superfície. Não afirmar que CCD elimina todo tunneling em qualquer condição.

### M10: PHY-05 — Flutuação

Largar objetos com perfis distintos na água, inclinados e com impulso. Testar objeto parcialmente submerso, carga adicional, corrente e contato com margem.

Aceitar quando a flutuação respeitar volume/massa/configuração, forças nos pontos não multiplicarem o volume total e a altura física permanecer coerente com a água visual. Testar custo com vários objetos ativos.

### M10: SYS-01 — Calor, combustível e água

Aproximar fonte de calor de material inflamável seco e molhado. Remover a fonte, consumir combustível e aplicar água. Repetir a mesma regra em dois assets de geometria diferente.

Aceitar quando o resultado seguir propriedades e limiares definidos, sem chamar uma regra exclusiva pelo nome do objeto. Conferir dissipação, secagem, combustível, extinção e feedback; não exigir química científica completa.

### M10: SYS-02 — Eletricidade

Energizar um conjunto de materiais condutores e isolantes conforme as regras do jogo. Alterar conexões, contato com água e estado molhado. Repetir com metal que não possui propriedade magnética.

Aceitar quando condutividade e magnetismo forem independentes e a propagação não executar infinitamente em ciclos. Verificar TTL, alcance/custo, deduplicação e duração do estado energizado.

### M10: SYS-03 — Vento e combinações

Aplicar um campo de vento conhecido a vegetação, partículas, objeto leve e planagem quando existentes. Gerar uma corrente ascendente por uma regra prevista e verificar seus consumidores.

Aceitar quando os efeitos derivarem de dados coerentes, ainda que a resposta visual seja exagerada artisticamente. Não exigir que toda folha seja um rigid body nem que partículas decorativas determinem a força.

### M10: SYS-04 — Cadeia física/material

Testar uma cadeia prevista, como árvore queimando → transição para tronco → queda → água → flutuação → suporte do personagem. Conferir troca de representação, IDs, massa, colliders, estados e eventos.

Aceitar quando cada transição ocorrer uma vez, conserve o que o design exigir e não produza fragmentos/efeitos duplicados. Repetir interrupções: apagar antes da queda, remover suporte e salvar durante um estado intermediário suportado.

### M10: SYS-05 — Persistência e relevância

Sair da câmera e da região de streaming; voltar. Salvar/carregar um conjunto de estados suportados. Testar um objeto dormente que recebe um estímulo capaz de acordá-lo.

Aceitar quando LOD visual não alterar regras e o resultado corresponder à política documentada de mundo distante. Não restaurar apenas aparência de fogo enquanto o combustível, os contatos e o estado lógico voltam ao início.

## M10: 5. Testar continuidade e desempenho

Reproduzir trajetórias simples sob taxas de render diferentes, por exemplo 30/60/120 FPS quando disponíveis, mantendo a frequência de simulação definida. Comparar salto, deslocamento, impulso e reação por tolerâncias. Não exigir igualdade bit a bit de um solver não determinístico.

Injetar um frame longo ou usar uma situação real equivalente; verificar política de catch-up, limites de substeps, input buffer e recuperação. Diferenciar desaceleração deliberada da simulação de perda silenciosa de eventos. Não alterar timestep global apenas para fazer um caso passar sem reavaliar os consumidores.

Executar um cenário representativo e um de estresse coerente com o jogo: mais personagens, folhagem, transparências, objetos e reações que a vista mínima. Medir o gargalo com ferramentas da engine. Limitar testes adicionais aos riscos concretos encontrados.

## M10: 6. Corrigir por hipótese

Usar ciclos curtos:

1. Reproduzir o sintoma.
2. Inspecionar dados e fases relevantes.
3. Formular uma causa testável.
4. Mudar um conjunto pequeno de variáveis.
5. Repetir o caso e verificar regressão adjacente.

Exemplos:

- Ombro colapsa: comparar geometria/pivô/pesos com corretivo desligado antes de aumentar bones.
- Cabelo explode: visualizar colisores e estado inicial; testar teleporte e autorias de transform antes de aumentar frequência global.
- Personagem treme sobre caixa: desativar temporariamente IK visual para separar motor/contato de rig.
- Água parece errada: mostrar superfície física e onda visual juntas antes de ajustar buoyancy.
- Vento causa ghosting: verificar motion vectors/histórico antes de aumentar partículas ou sharpen.
- Propagação duplica dano: inspecionar ID do evento, tick, par de contatos e reentrada do sistema antes de reduzir intensidade.

## M10: 7. Organizar incrementos executáveis

Para projeto novo, dividir o trabalho em resultados independentes e verificáveis:

- **Incremento de forma e escala:** humano básico, câmera, terreno e colisão.
- **Incremento de rig:** locomoção, mãos/pés, face mínima e exportação.
- **Incremento de render:** material corporal, facial, cabelo/olhos e contorno.
- **Incremento de interação:** motor e objetos com massa/manipulação/suporte.
- **Incremento sistêmico:** poucos materiais e elementos com combinações.
- **Incremento de região:** kit, terreno, água, vegetação e iluminação.
- **Incremento de qualidade:** atuação, corretivos, secundários, LODs e desempenho.

Reordenar conforme dependências reais; esses incrementos não impõem esperar o último para medir. Para um projeto existente, começar no defeito ou funcionalidade pedida e preservar os demais módulos.

## M10: 8. Entregar evidências

Entregar uma lista de casos aplicados, status e localização das evidências. Classificar cada caso como aprovado, falhou, não se aplica ou não executado, com motivo. Não converter “não executado” em “aprovado por inspeção”.

Incluir configurações relevantes, assets fonte, parâmetros de exportação/importação e o menor procedimento que reproduz o resultado. Separar uma limitação de ferramenta de um defeito conhecido. Não esconder problemas de gameplay atrás de uma captura bonita nem problemas artísticos atrás de uma medição de FPS.

---

# M11: Fontes, proveniência e limites da pesquisa

Pesquisa consolidada em **17/10/2026**. Este catálogo reúne **119 endereços de fontes e documentação**; páginas distintas de um mesmo manual não equivalem a estudos independentes. Os módulos indicam onde cada fonte é utilizada. A bibliografia inclui leituras adicionais identificadas como tais.

## M11: Como interpretar a evidência

- **Relato de um estúdio sobre seu próprio jogo:** sustenta o que foi explicitamente publicado, na data indicada. Não revela automaticamente todos os algoritmos, assets, valores ou versões atuais.
- **Documentação oficial, especificação e paper dos autores:** sustenta o recurso descrito e seus limites. Confirmar a versão instalada antes de implementar uma API ou importar um contrato.
- **Tutorial, shader ou breakdown do próprio criador:** é fonte primária sobre aquela implementação. Uma reprodução visual comunitária não comprova técnicas internas de Genshin, Wuthering Waves ou Honkai: Star Rail.
- **Síntese desta Skill:** escolhas de arquitetura, contratos, sequências de trabalho e testes propostos. São recomendações para o projeto, identificadas como tal, sem atribuição ao código proprietário dos jogos.

### M11: Limites de acesso e atribuição

O material público de **Genshin Impact na GDC 2021** confirma o estudo de direção anime. Trechos indexados dos slides incluem controle de iluminação facial; a obtenção integral do PDF oficial encontrou restrição de acesso. Não tratar os trechos como auditoria completa do renderer nem como prova de um SDF específico.

A entrevista **Kuro/Epic de maio de 2024** documenta escolhas daquela produção, incluindo controles artísticos de iluminação, blendshapes e RBF. Ela não comprova o pipeline completo de versões posteriores.

A sessão **Honkai: Star Rail na GDC 2025** tem escopo de projeto/produção. Ela não foi usada para confirmar layouts internos de máscaras, rig ou shaders. O StarRail NPR Shader listado adiante descreve sua própria reprodução visual comunitária.

O anúncio, o catálogo e os trechos indexados da palestra **Guilty Gear Xrd de 2015** foram consultados; o download integral daquele PDF falhou. Os materiais posteriores publicados pela **ASW Academy** complementam o estudo com documentação própria de modelagem, rig e linhas. Não generalizar limitações de uma ferramenta histórica para todas as versões atuais.

O registro da **Nintendo na GDC 2017**, sua divulgação e os metadados dos vídeos comprovam autoria e escopo; não foi obtida uma transcrição integral dos vídeos nesta pesquisa. A arquitetura sistêmica proposta aqui não é apresentada como código da Nintendo. A entrevista **Ask the Developer de 2023** é sobre Tears of the Kingdom e inclui referências ao jogo anterior; suas mecânicas específicas não viram requisitos de Breath of the Wild.

Algumas páginas de manuais foram consultadas por trechos indexados quando o acesso direto falhou. Repositórios em `master`, páginas `latest` e URLs sem versão são mutáveis. Links em idiomas diferentes preservam a página oficial encontrada; procurar o equivalente da versão do projeto antes de reproduzir exemplos de API.

Não copiar assets, personagens, texturas, código ou marcas a partir dessas referências sem direitos adequados. Consultar a licença do material efetivamente incorporado ao projeto; uma fonte educacional não concede licença sobre assets de um jogo.

## M11: Sumário do catálogo

- [1. Estudos de caso publicados por estúdios e organizadores](#m11-1-estudos-de-caso-publicados-por-estúdios-e-organizadores)
- [2. Personagens, modelagem, UVs e normais](#m11-2-personagens-modelagem-uvs-e-normais)
- [3. Materiais NPR, linhas, sombreamento facial e cor](#m11-3-materiais-npr-linhas-sombreamento-facial-e-cor)
- [4. Cenários, vegetação, iluminação, água e mundo extenso](#m11-4-cenários-vegetação-iluminação-água-e-mundo-extenso)
- [5. Rig humano, skinning, face, animação e movimento secundário](#m11-5-rig-humano-skinning-face-animação-e-movimento-secundário)
- [6. Física mecânica, controle e interações sistêmicas](#m11-6-física-mecânica-controle-e-interações-sistêmicas)
- [7. Intercâmbio, integração e medição](#m11-7-intercâmbio-integração-e-medição)

## M11: 1. Estudos de caso publicados por estúdios e organizadores

Casos específicos e intenção de produção; preservar autoria, época e limites de acesso.

- **F001.** [Arc System Works — anúncio oficial da palestra Guilty Gear Xrd: The X Factor Between 2D and 3D (2015)](https://www.arcsystemworks.com/guilty-gear-xrds-art-style-the-x-factor-between-2d-and-3d-talk-from-gdc-2015-is-now-available-online/). Módulos 01.
- **F002.** [Nintendo — Ask the Developer, Tears of the Kingdom, parte 5 (09/05/2023)](https://www.nintendo.com/us/whatsnew/ask-the-developer-vol-9-the-legend-of-zelda-tears-of-the-kingdom-part-5/). Módulos 01, 08.
- **F003.** [ASW — Anime Character Modeling Tips, seminário de 2018, publicação de 2025](https://www.docswell.com/s/ASW_Academy/5D2VY6-GG-Modeling). Módulos 02.
- **F004.** [miHoYo/GDC — Crafting an Anime Style Open World, 2021](https://media.gdcvault.com/GDC%2B2021/2021GDC%2B_%2BHaoyu%2BCai%2B_%2Bpresentation%2Bfile.pdf). Módulos 03.
- **F005.** [miHoYo / GDC 2021 — Genshin Impact: Crafting an Anime Style Open World, registro da sessão](https://gdcvault.com/play/1027539/-Genshin-Impact-Crafting-an). Módulos 03, 04.
- **F006.** [Kuro Games / Epic — Exploring the Post-Apocalyptic Charm of ASG Open Worlds in Wuthering Waves (21/05/2024)](https://www.unrealengine.com/developer-interviews/exploring-the-post-apocalyptic-charm-of-asg-open-worlds-in-wuthering-waves). Módulos 03, 04, 06.
- **F007.** [ASW — Toon Line Control Techniques, slides 57–63](https://www.docswell.com/s/ASW_Academy/5LVY67-GG-Toonline-Eng). Módulos 03.
- **F008.** [HoYoverse / PlayStation — apresentação técnica e artística da versão 4.0 de Genshin Impact](https://blog.br.playstation.com/?p=99732). Módulos 04.
- **F009.** [Honkai: Star Rail na GDC 2025](https://gdcvault.com/play/1035480/-Honkai-Star-Rail-Reimagining). Módulos 04.
- **F010.** [Nintendo / GDC 2017 — Change and Constant: Breaking Conventions with The Legend of Zelda: Breath of the Wild](https://www.gdcvault.com/play/1024562/Change-and-Constant-Breaking-Conventions). Módulos 07, 08.
- **F011.** [GDC / Game Developer — divulgação da palestra sobre as mecânicas de Breath of the Wild](https://www.gamedeveloper.com/design/video-designing-i-zelda-breath-of-the-wild-i-s-unconventional-mechanics). Módulos 08.
- **F012.** [Arc System Works — ASW Academy: catálogo de aulas de modelagem, ossos, skinning e rig](https://www.arcsystemworks.jp/academy/). Leitura adicional.
- **F013.** [Junya Motomura / Arc System Works — slides de Guilty Gear Xrd, GDC 2015](https://www.ggxrd.com/Motomura_Junya_GuiltyGearXrd.pdf). Leitura adicional.
- **F014.** [ASW Academy — Guilty Gear Bone Placement](https://www.docswell.com/s/ASW_Academy/KMVEWW-GG-BonePlacement). Leitura adicional.
- **F015.** [ASW Academy — Guilty Gear Skinning](https://www.docswell.com/s/ASW_Academy/56JDMV-GG-Skinning). Leitura adicional.
- **F016.** [ASW Academy — Guilty Gear Rigging Basics](https://www.docswell.com/s/ASW_Academy/Z6JXM7-GG-RiggingBasics). Leitura adicional.
- **F017.** [GDC — vídeo oficial Change and Constant: Breath of the Wild (10/03/2017)](https://www.youtube.com/watch?v=QyMsF31NdNc). Leitura adicional.
- **F018.** [Nintendo — vídeo oficial sobre a produção de Breath of the Wild (17/04/2017)](https://www.youtube.com/watch?v=niIVdlavc7I). Leitura adicional.
- **F019.** [Nintendo — Discover Hyrule: Lanayru, vento e exploração](https://www.nintendo.com/sg/zelda/botw/discovery/lanayru.html). Leitura adicional.

## M11: 2. Personagens, modelagem, UVs e normais

Ferramentas de autoria e organização dos dados do personagem.

- **F020.** [Blender — Retopology](https://docs.blender.org/manual/en/4.0/modeling/meshes/retopology.html). Módulos 02.
- **F021.** [Blender — Shape Keys: Introduction](https://docs.blender.org/manual/en/4.5/animation/shape_keys/introduction.html). Módulos 02, 05, 06.
- **F022.** [Blender — Costuras](https://docs.blender.org/manual/pt/4.5/modeling/meshes/uv/unwrapping/seams.html). Módulos 02.
- **F023.** [Adobe/Supercell — Creating Stylized Content](https://www.adobe.com/products/substance3d/magazine/supercell-helsinki-creating-stylized-content-for-clash-of-clans-and-clash-royale.html). Módulos 02.
- **F024.** [Blender — Normal Edit](https://docs.blender.org/manual/en/latest/modeling/modifiers/normals/normal_edit.html). Módulos 02.
- **F025.** [Unity — Normal Map Settings](https://github.com/Unity-Technologies/com.unity.toonshader/blob/master/com.unity.toonshader/Documentation~/NormalMap.md). Módulos 02.
- **F026.** [Unity — Model Import Settings](https://docs.unity3d.com/6000.0/Documentation/Manual/FBXImporter-Model.html). Módulos 02.

## M11: 3. Materiais NPR, linhas, sombreamento facial e cor

Especificações, código de exemplo e documentação dos próprios autores.

- **F027.** [stalomeow — StarRail NPR Shader](https://srshader.stalomeow.com/v2.7/). Módulos 03.
- **F028.** [Unity — Three Color Map](https://github.com/Unity-Technologies/com.unity.toonshader/blob/master/com.unity.toonshader/Documentation~/Basic.md). Módulos 03.
- **F029.** [VRM Consortium — MToon 1.0](https://github.com/vrm-c/vrm-specification/blob/master/specification/VRMC_materials_mtoon-1.0/README.md). Módulos 03, 09.
- **F030.** [Unity — Highlight Settings](https://github.com/Unity-Technologies/com.unity.toonshader/blob/master/com.unity.toonshader/Documentation~/Highlight.md). Módulos 03.
- **F031.** [exemplo de iluminação de Colin Leung/NiloCat](https://github.com/ColinLeung-NiloCat/UnityURPToonLitShaderExample/blob/master/SimpleURPToonLitOutlineExample_LightingEquation.hlsl). Módulos 03.
- **F032.** [Chris Green/Valve, SIGGRAPH 2007](https://steamcdn-a.akamaihd.net/apps/valve/2007/SIGGRAPH2007_AlphaTestedMagnification.pdf). Módulos 03.
- **F033.** [workflow autoral Anime Shading Plus](https://erichu33.github.io/ASPDocs/en/articles/face-shadow-map-creation-and-baking-workflow.html). Módulos 03.
- **F034.** [Unity — Outline Settings](https://github.com/Unity-Technologies/com.unity.toonshader/blob/master/com.unity.toonshader/Documentation~/Outline.md). Módulos 03.
- **F035.** [Unity — MatCap](https://github.com/Unity-Technologies/com.unity.toonshader/blob/master/com.unity.toonshader/Documentation~/MatCap.md). Módulos 03.
- **F036.** [Unity — Angel Ring](https://github.com/Unity-Technologies/com.unity.toonshader/blob/master/com.unity.toonshader/Documentation~/AngelRing.md). Módulos 03.
- **F037.** [Unity — Troubleshooting Shadows](https://docs.unity.com/en-us/engine/6000.5/manual/lighting-overview/lighting/shadows-in-urp/shadows-troubleshooting-urp). Módulos 03.
- **F038.** [Epic — Material Blend Modes](https://dev.epicgames.com/documentation/unreal-engine/material-blend-modes-in-unreal-engine?lang=en-US). Módulos 03.
- **F039.** [Unity — Anti-aliasing in URP](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@15.0/manual/anti-aliasing.html). Módulos 03.
- **F040.** [Unity — Troubleshooting Motion Vectors](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/features/motion-vectors-troubleshooting.html). Módulos 03.
- **F041.** [Unity — Linear Textures](https://docs.unity.com/en-us/engine/6000.3/manual/materials-and-shaders/graphics-color/color-spaces/linear-color-space/linear-textures). Módulos 03.
- **F042.** [Blender 4.0 — Color Management](https://developer.blender.org/docs/release_notes/4.0/color_management/). Módulos 03.

## M11: 4. Cenários, vegetação, iluminação, água e mundo extenso

Técnicas ambientais e recursos cuja disponibilidade depende da engine e da versão.

- **F043.** [Unity — Choosing a Render Pipeline](https://docs.unity.com/en-us/engine/6000.0/manual/render-pipelines/choose-a-render-pipeline/pipeline). Módulos 04.
- **F044.** [Victor Castaño González — Dorado: Stylized Materials & Trim Sheet Breakdown, estudo autoral inspirado em Overwatch](https://slime_contactme.artstation.com/projects/2BDeex). Módulos 04.
- **F045.** [SideFX Labs Texel Density](https://www.sidefx.com/docs/houdini/nodes/sop/labs--texel_density.html). Módulos 04.
- **F046.** [documentação de Bake Geometry Textures](https://www.sidefx.com/docs/houdini/nodes/cop/bakegeometrytextures.html). Módulos 04.
- **F047.** [documentação SideFX de terrain](https://www.sidefx.com/docs/houdini/model/heightfields). Módulos 04.
- **F048.** [SideFX Masking](https://www.sidefx.com/docs/houdini/heightfields/masking.html). Módulos 04.
- **F049.** [Landscape Materials](https://dev.epicgames.com/documentation/en-us/unreal-engine/landscape-materials-in-unreal-engine). Módulos 04.
- **F050.** [SpeedTree 9](https://docs9.speedtree.com/modeler/doku.php?id=card_generator). Módulos 04.
- **F051.** [capítulo da Crytek em GPU Gems 3](https://developer.nvidia.com/gpugems/gpugems3/part-iii-rendering/chapter-16-vegetation-procedural-animation-and-shading-crysis). Módulos 04.
- **F052.** [Sucker Punch / PlayStation — How stunning visual effects bring Ghost of Tsushima to life](https://blog.playstation.com/?p=345372). Módulos 04.
- **F053.** [Epic TSR](https://dev.epicgames.com/documentation/unreal-engine/temporal-super-resolution-in-unreal-engine). Módulos 04.
- **F054.** [Unity — TextureImporterSettings, documentação de importação de texturas](https://docs.unity.com/ja-jp/engine/6000.0/script-reference/unityeditor/textureimportersettings). Módulos 04.
- **F055.** [Epic — Stylized Rendering Materials, amostra histórica UE 4.27](https://dev.epicgames.com/documentation/unreal-engine/stylized-rendering-materials?application_version=4.27). Módulos 04.
- **F056.** [Nanite](https://dev.epicgames.com/documentation/unreal-engine/working-with-naniteenabled-content). Módulos 04.
- **F057.** [Unity APV](https://docs.unity.com/en-us/engine/6000.0/manual/lighting-overview/lighting/probevolumes/concept). Módulos 04.
- **F058.** [Lumen Performance Guide](https://dev.epicgames.com/documentation/unreal-engine/lumen-performance-guide-for-unreal-engine?lang=en-US). Módulos 04.
- **F059.** [Single Layer Water](https://dev.epicgames.com/documentation/unreal-engine/single-layer-water-shading-model-in-unreal-engine). Módulos 04.
- **F060.** [HDRP Water 17.6](https://docs.unity.cn/Packages/com.unity.render-pipelines.high-definition%4017.6/manual/water-capabilities-of-the-water-system.html). Módulos 04.
- **F061.** [World Partition](https://dev.epicgames.com/documentation/unreal-engine/world-partition-in-unreal-engine). Módulos 04.
- **F062.** [HLOD](https://dev.epicgames.com/documentation/unreal-engine/world-partition---hierarchical-level-of-detail-in-unreal-engine?lang=en-US). Módulos 04.
- **F063.** [Unity — GPU Resident Drawer / Reduce Rendering Work on the CPU](https://docs.unity.com/en-us/engine/6000.0/manual/analysis/graphics-performance-profiling/in-urp/reduce-draw-calls-urp/reduce-rendering-work-on-cpu). Módulos 04.
- **F064.** [GPU occlusion culling](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/gpu-culling.html). Módulos 04.

## M11: 5. Rig humano, skinning, face, animação e movimento secundário

Fundamentos de deformação e documentação dos sistemas de animação.

- **F065.** [Blender — Posing: Introduction](https://docs.blender.org/manual/en/4.5/animation/armatures/posing/editing/introduction.html). Módulos 05.
- **F066.** [Blender — Bone Roll](https://docs.blender.org/manual/en/latest/animation/armatures/bones/editing/bone_roll.html). Módulos 05.
- **F067.** [Blender: Rigify](https://docs.blender.org/manual/en/5.4/addons/rigify/introduction.html). Módulos 05.
- **F068.** [Blender Rigify — Generated Rig Features](https://docs.blender.org/manual/ru/5.1/addons/rigging/rigify/rig_features.html). Módulos 05.
- **F069.** [Unity Animation Rigging](https://docs.unity3d.com/Packages/com.unity.animation.rigging@1.4/manual/constraints/TwoBoneIKConstraint.html). Módulos 05.
- **F070.** [Twist Correction](https://docs.unity3d.com/Packages/com.unity.animation.rigging@1.4/manual/constraints/TwistCorrection.html). Módulos 05.
- **F071.** [Ladislav Kavan e colaboradores — Dual Quaternion Skinning, artigo e materiais dos autores](https://users.cs.utah.edu/~ladislav/dq/index.html). Módulos 05.
- **F072.** [Armature Modifier](https://docs.blender.org/manual/en/latest/modeling/modifiers/deform/armature.html). Módulos 05.
- **F073.** [Lewis, Cordner e Fong — Pose Space Deformation: A Unified Approach to Shape Interpolation and Skeleton-driven Deformation (2000)](https://doi.org/10.1145/344779.344862). Módulos 05.
- **F074.** [Pose Editor](https://help.autodesk.com/cloudhelp/2022/ENU/Maya-CharacterAnimation/files/GUID-2AB6C4C3-75AC-4094-A65C-C232739AFB30.htm). Módulos 05.
- **F075.** [Pose Driver](https://dev.epicgames.com/documentation/unreal-engine/pose-driver-in-unreal-engine). Módulos 05.
- **F076.** [Epic: ML Deformer](https://dev.epicgames.com/documentation/en-us/unreal-engine/how-to-use-the-machine-learning-deformer-in-unreal-engine). Módulos 05.
- **F077.** [IK Retargeting](https://dev.epicgames.com/documentation/unreal-engine/ik-rig-animation-retargeting-in-unreal-engine?lang=en-US). Módulos 05.
- **F078.** [How Root Motion Works](https://docs.unity3d.com/6000.0/Documentation/Manual/RootMotion.html). Módulos 05.
- **F079.** [Fix Foot Sliding](https://dev.epicgames.com/documentation/unreal-engine/fix-foot-sliding-with-ik-retargeter-in-unreal-engine?lang=en-US). Módulos 05.
- **F080.** [Physical Animation Profile](https://dev.epicgames.com/documentation/unreal-engine/applying-a-physical-animation-profile-in-unreal-engine?lang=en-US). Módulos 05.
- **F081.** [Unity: Joint and Ragdoll Stability](https://docs.unity3d.com/6000.0/Documentation/Manual/RagdollStability.html). Módulos 05.
- **F082.** [Rigging Workflow](https://docs.unity3d.com/Packages/com.unity.animation.rigging@1.4/manual/RiggingWorkflow.html). Módulos 05.
- **F083.** [IK Constraint](https://docs.blender.org/manual/pt/4.5/animation/constraints/tracking/ik_solver.html). Módulos 05.
- **F084.** [Epic: Skeletal Mesh LODs](https://dev.epicgames.com/documentation/en-us/unreal-engine/skeletal-mesh-lods-in-unreal-engine). Módulos 05.
- **F085.** [Rig Import Settings](https://docs.unity3d.com/6000.0/Documentation/Manual/FBXImporter-Rig.html). Módulos 05.
- **F086.** [VRM: Expressions](https://vrm.dev/en/vrm1/expression/). Módulos 06.
- **F087.** [Configuração de Expression](https://vrm.dev/univrm1/vrm1_tutorial/expression/). Módulos 06.
- **F088.** [Apple: ARFaceAnchor.BlendShapeLocation](https://developer.apple.com/documentation/arkit/arfaceanchor/blendshapelocation). Módulos 06.
- **F089.** [JawOpen](https://developer.apple.com/documentation/arkit/arfaceanchor/blendshapelocation/jawopen?language=objc). Módulos 06.
- **F090.** [Control Rig Solve Directions](https://dev.epicgames.com/documentation/unreal-engine/control-rig-forwards-solve-and-backwards-solve-in-unreal-engine?lang=en-US). Módulos 06.
- **F091.** [VRMC_springBone-1.0](https://vrm.dev/en/api/springbone/vrm1/). Módulos 06.
- **F092.** [UniVRM: atualização 0.x→1.0](https://vrm.dev/en/api/api_update/). Módulos 06.
- **F093.** [Blender: glTF 2.0](https://docs.blender.org/manual/en/4.2/addons/import_export/scene_gltf2.html). Módulos 06, 09.
- **F094.** [Skinned Mesh Renderer](https://docs.unity3d.com/6000.0/Documentation/Manual/class-SkinnedMeshRenderer.html). Módulos 06.

## M11: 6. Física mecânica, controle e interações sistêmicas

Contratos de solver, controladores, tempo, contatos e aproximações de gameplay.

- **F095.** [Havok Physics](https://www.havok.com/havok-physics/). Módulos 07, 08.
- **F096.** [PhysX Character Controllers](https://nvidia-omniverse.github.io/PhysX/physx/5.6.0/docs/CharacterControllers.html). Módulos 07.
- **F097.** [Jolt CharacterVirtual](https://jrouwe.github.io/JoltPhysics/class_character_virtual.html). Módulos 07.
- **F098.** [Fixed updates, Unity 6000.3](https://docs.unity.com/en-us/engine/6000.3/manual/scripting/managing-time-and-frame-rate/fixed-updates). Módulos 07.
- **F099.** [Rigidbody interpolation](https://docs.unity.com/en-us/engine/6000.0/manual/physics-section/physics-overview/rigidbody/rigidbody-interpolation). Módulos 07.
- **F100.** [PhysX Rigid Body Collision](https://nvidia-omniverse.github.io/PhysX/physx/5.4.0/docs/RigidBodyCollision.html). Módulos 07.
- **F101.** [Sweep-based CCD](https://docs.unity.com/en-us/engine/6000.5/manual/physics-section/physics-overview/collision-section/collision-detection/continuous/sweep-based-ccd). Módulos 07.
- **F102.** [CharacterBody3D 4.5](https://docs.godotengine.org/en/4.5/classes/class_characterbody3d.html). Módulos 07, 09.
- **F103.** [Rigid Body Dynamics](https://nvidia-omniverse.github.io/PhysX/physx/5.4.0/docs/RigidBodyDynamics.html). Módulos 07.
- **F104.** [PhysX Joints](https://nvidia-omniverse.github.io/PhysX/physx/5.4.0/docs/Joints.html). Módulos 07.
- **F105.** [Water Buoyancy Component](https://dev.epicgames.com/documentation/en-us/unreal-engine/water-buoyancy-component-in-unreal-engine). Módulos 07.
- **F106.** [Scene Queries](https://nvidia-omniverse.github.io/PhysX/physx/5.6.1/docs/SceneQueries.html). Módulos 07.
- **F107.** [Simulation](https://nvidia-omniverse.github.io/PhysX/physx/5.4.0/docs/Simulation.html). Módulos 07, 08.
- **F108.** [MagLab — Diamagnetism and Paramagnetism](https://nationalmaglab.org/magnet-academy/watch-play/interactive-tutorials/diamagnetism-and-paramagnetism/). Módulos 08.
- **F109.** [Jolt Physics — documentação do projeto e arquitetura](https://jrouwe.github.io/JoltPhysics/). Leitura adicional.
- **F110.** [Glenn Fiedler — Fix Your Timestep!, texto no repositório do autor](https://github.com/mas-bandwidth/gafferongames/blob/main/content/post/fix_your_timestep.md). Leitura adicional.

## M11: 7. Intercâmbio, integração e medição

Formatos, importadores, renderers e ferramentas para validar o jogo no alvo.

- **F111.** [glTF 2.0](https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html). Módulos 09.
- **F112.** [Epic — FBX Skeletal Mesh Pipeline](https://dev.epicgames.com/documentation/unreal-engine/fbx-skeletal-mesh-pipeline-in-unreal-engine?lang=en-US). Módulos 09.
- **F113.** [Blender — Displays and Views](https://docs.blender.org/manual/en/5.4/render/color_management/displays_views.html). Módulos 09.
- **F114.** [Unity Graphics — URP LitInput.hlsl, código oficial](https://github.com/Unity-Technologies/Graphics/blob/master/Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl). Módulos 09.
- **F115.** [Unity — Skinned Mesh Renderer, referência de componente](https://docs.unity.com/en-us/engine/6000.0/manual/assets-and-media/asset-types/mesh/components-reference/class-skinned-mesh-renderer). Módulos 09.
- **F116.** [Unity Profiling Tools](https://docs.unity.com/en-us/engine/6000.0/manual/analysis/performance-profiling-tools). Módulos 09.
- **F117.** [Unity — Collecting Performance Data / Profiling Applications](https://docs.unity.com/en-us/engine/6000.0/manual/analysis/profiler/profiling-applications). Módulos 09.
- **F118.** [Unreal Insights](https://dev.epicgames.com/documentation/pt-br/unreal-engine/unreal-insights-in-unreal-engine). Módulos 09.
- **F119.** [Epic — Introduction to Performance Profiling and Configuration](https://dev.epicgames.com/documentation/unreal-engine/introduction-to-performance-profiling-and-configuration-in-unreal-engine). Módulos 09.

## M11: Atualizar a pesquisa ao implementar

1. Verificar a versão real do projeto e usar documentação correspondente; manter a referência consultada e, para código externo, versão/commit e licença.
2. Confirmar qualquer nova atribuição a um jogo em publicação de seus desenvolvedores. Se só houver observação visual ou exemplo comunitário, registrar esse nível de evidência.
3. Reproduzir primeiro um caso pequeno que exercite a técnica e sua exportação. Anotar parâmetros, limitações e resultado medido.
4. Atualizar o módulo correspondente e seus critérios de aceite quando uma nova evidência modificar a decisão. Não acumular técnicas incompatíveis sem resolver seu contrato.

---
