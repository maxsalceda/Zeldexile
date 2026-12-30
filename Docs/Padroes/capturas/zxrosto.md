# `-zxrosto`: rosto, olhos e cabelo da Anahí (`-zxrosto`, `-zxcabelo`, `-zxpente`)

O jogo tem dois heróis, Kaya e Anahí (`Docs/Personagem-Anahi.md`). **`-zxheroi anahi` vale em qualquer captura** e troca o herói só naquela execução;
sem ele, é o Kaya. Quem mexer em corpo, roupa, golpe, pose ou câmera confere com os dois. Para o rosto e os olhos dela, rode `-zxheroi anahi -zxrosto`
(`-zxparte retrato,formas,expressoes,olhar,atuacao`); para o cabelo em movimento, `-zxheroi anahi -zxcabelo` (o log diz o balanço, quanto entrou no corpo e na roupa e o custo; em `vento`, sai com 1 se o vento inclinar o rabo mais de 12 graus;
com `-zxperto`, também `<nome>-<situação>-perto.jpg`, peito e cabeça de três lados; com `-zxcostas`, `<nome>-<situação>-costas.jpg`, das escápulas ao quadril, por trás).
Para os olhos dela sob a barra da franja (de frente, de cima, em volta da cabeça, à noite), `-zxheroi anahi -zxponto Tools/Anahi/olhos_de_cima.txt`; para o cabelo ao sacar e guardar o escudo, `-zxheroi anahi -zxcrouch -zxtri -zxgolpes espada -zxempe`, quadros 050 a 070 e 290 a 305.

`-zxpenteado solto` veste o outro cabelo em **qualquer** captura, só naquela execução. Com ele o `-zxcabelo` cobra o limite de 15 mm que vale para o rabo: as pontas das costas passam dele (16 a 20 mm, em tecido) ao andar, correr e girar.

`-zxpente` (sempre `-zxshot <foto.png> -zxpente`: sem o `-zxshot` o jogo só abre no menu e fica lá) é a troca com a Chiquinha, como o jogador a faz: `-01-pedido`, `-02-<penteado>-1..3` (três lados), `-03-fica`, `-04-depois`. Sai com código 1 se faltar uma resposta, se a cabeça não mostrar o escolhido, se algo sólido tapar o rosto, se o que só foi
experimentado ficar ou for salvo, ou se o escolhido se perder. Rode com os dois heróis: com o Kaya ela só responde que o cabelo ainda é curto. Pano sem colisor na frente da câmera só se vê olhando as fotos.

A arte dela se refaz com `bash Tools/Anahi/refaz.sh`; **nunca rode os scripts de `Tools/Kaya` para ela**.
