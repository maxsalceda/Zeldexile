using System.Collections.Generic;

namespace Zeldexile.Domain
{
    /// <summary>
    /// What a villager says. The orchard people were counted by the moon: they repeat themselves, and at every blood moon
    /// they forget whoever they had met (Docs/Lore.md, section 6).
    /// </summary>
    public sealed class DialogueDefinition
    {
        /// <summary>First meeting.</summary>
        public readonly string Intro;
        /// <summary>First meeting after a blood moon took the memory of the hero away.</summary>
        public readonly string Forgot;
        /// <summary>Greetings of the morning, the afternoon and the night.</summary>
        public readonly string Morning, Afternoon, Night;
        public readonly string Farewell;
        /// <summary>Things to ask about: the question and the answer.</summary>
        public readonly (string ask, string answer)[] Topics;

        public DialogueDefinition(string intro, string forgot, string morning, string afternoon, string night, string farewell, params (string, string)[] topics)
        {
            Intro = intro; Forgot = forgot; Morning = morning; Afternoon = afternoon; Night = night; Farewell = farewell; Topics = topics;
        }

        public string GreetingAt(float hour) => hour >= 5f && hour < 12f ? Morning : hour >= 12f && hour < 18f ? Afternoon : Night;
    }

    public static class Dialogues
    {
        private static readonly Dictionary<string, DialogueDefinition> Lines = new Dictionary<string, DialogueDefinition>
        {
            ["zefa"] = new DialogueDefinition(
                "Entra, entra! Limpa o pé, que o chão é novo. Novo não: lavado. Eu sou a Zefa, e esta é a Taberna do Tacho. Você tem cara de quem não come direito.",
                "Entra, entra! Limpa o pé, que o chão é novo. Eu sou a Zefa… Ué. Já falei isso pra você, não falei? Essa cara não me é estranha.",
                "Bom dia, flor! O tacho já está no fogo. Senta, que café parado esfria.",
                "Boa tarde! Chegou na hora boa. Aqui toda hora é hora boa.",
                "Boa noite, meu bem. Se for pra dormir, tem cama lá em cima. Se for pra prosear, tem banco.",
                "Vai com cuidado. E volta com fome!",
                ("Sobre a Taberna do Tacho", "O tacho é de cobre e foi da minha avó. Faço doce de pera, de laranja e de abóbora. O segredo é não parar de mexer. Eu acho que nunca parei."),
                ("Sobre a vila", "A Vó Jurema mora no casão amarelo, o Seu Hideo vende flecha na feira, e o Tico corre no meio de tudo. De noite todo mundo acaba no meu salão."),
                ("Dá para cozinhar aqui?", "A panela do fogão é de quem tiver fome. Põe o que colheu, mexe e come. Só não me peça remédio: o que cura gente como você é o que você {mesmo|mesma} prepara.")),

            ["jurema"] = new DialogueDefinition(
                "Chega mais perto, {meu filho|minha filha}, que a minha vista anda curta. Eu sou a Jurema. Está vendo essas tiras de pano nas laranjeiras? É a minha memória. O que eu não amarro, eu perco.",
                "Eu conheço você? Espera. Tenho uma tira aqui: “{moço de olho claro|moça de cabelo comprido, olho cor de violeta}, passo leve, não assusta passarinho”. É você! Me desculpa. A lua levou o resto.",
                "Bom dia, {meu filho|minha filha}. Acordei e li as minhas tiras. Hoje eu sei quem eu sou.",
                "Senta comigo um pouco. A tarde é comprida para quem não tem pressa.",
                "Boa noite. Fala baixo, que os antigos também escutam.",
                "Vai em paz. E se me encontrar esquecida, conta tudo de novo. Eu gosto de ouvir.",
                ("Sobre as tiras de pano", "Uma tira por coisa importante. O nome dos meus filhos. O dia de podar. A receita da Zefa, que ela pensa que é segredo. A cada lua vermelha eu leio tudo de novo, desde a primeira."),
                ("Sobre a lua vermelha", "De cinco em cinco noites ela enche de sangue, e o que morreu levanta. Gente, bicho, espinho. No começo a vila fez festa. Depois a gente reparou que voltava faltando um pedacinho."),
                ("Sobre as laranjas", "Repara: aqui nenhuma passa do ponto. Não apodrece, não cai de velha, não vira muda. Faz catorze anos que não nasce uma laranjeira nova. Um pomar que não morre também não vive.")),

            ["tico"] = new DialogueDefinition(
                "Oi! Eu sou o Tico! Você é de fora, né? Dá pra ver. Você olha as coisas como se elas fossem mudar de lugar. Aqui nada muda de lugar. Só eu!",
                "Oi de novo! Eles esqueceram de você, né? Eu não. Eu nunca esqueço ninguém. É chato, porque eu tenho que me apresentar toda hora.",
                "Bom dia! Já corri a vila inteira duas vezes. Quer apostar corrida?",
                "Oi! Psiu, estou me escondendo. Não conta que me viu. Quer dizer, pode contar, ninguém está procurando.",
                "Eu não estou com sono. Não estou! Só estou… descansando os olhos.",
                "Tchau! Escuta os guizos!",
                ("Você não esquece?", "A Vó falou que é porque eu nasci depois da lua fazer a conta. Eu sou o único que cresce. Ano passado eu batia aqui, olha. Os outros meninos são do mesmo tamanho desde sempre."),
                ("Sobre os guizos", "São sininhos. Eu escondo um em cada lugar que eu gosto. Se você juntar bastante, dá pra costurar na bolsa e caber mais coisa. Foi a Zefa que descobriu."),
                ("Tem algum lugar secreto?", "Tem! Debaixo da mesa grande do nordeste tem uma caverna com um lago azul dentro. E no lago de fora tem uma cidade afundada. Eu vi do barco. Ninguém acredita em mim.")),

            ["hideo"] = new DialogueDefinition(
                "Ha ha! {Freguês|Freguesa}! Chega, chega! Hideo, fazedor de flechas, vendedor de laranja, contador de piada. As flechas são boas. As piadas, você decide.",
                "Ha ha! {Freguês novo|Freguesa nova}! Hideo, fazedor de… hum. Você já riu dessa, não riu? Tudo bem. Eu conto de novo, e você ri de novo!",
                "Bom dia, {freguês|freguesa}! Flecha fresquinha, feita agora. Ou ontem. Dá no mesmo!",
                "Boa tarde! O sol está no meio da feira e o preço está no chão. Mentira, está igual. Ha ha!",
                "Fechei a banca, mas a prosa continua. Paga uma laranjada e eu conto a do bugio.",
                "Volta sempre! Quem volta é {freguês|freguesa}, quem não volta é flecha perdida! Ha ha ha!",
                ("Sobre as flechas", "Pinho do bosque, reto que nem conversa de padre. Pena de maritaca, que ela solta sozinha, não precisa correr atrás. E ponta de pedra do rio. Arma eu não vendo: arma, aqui, quebra antes de pagar."),
                ("Sobre a feira", "Quando a carroça da Halina chega, a feira enche. Quando não chega, a gente conta história. Meu avô plantou a primeira pereira deste vale. Trouxe a muda no bolso, de navio."),
                ("Conta uma piada", "O goblin entrou no pomar e perguntou: “Tem laranja estragada?” A Vó respondeu: “Aqui não estraga nada.” E o goblin: “Então me vê uma nova!” Ha ha ha! … É triste, se pensar bem.")),

            ["tiao"] = new DialogueDefinition(
                "Opa. Tião. Cuido das laranjeiras. Se quiser colher, colha. Só não sacode o galho.",
                "Opa. Tião. Cuido das laranjeiras. … A gente já se viu? Todo dia parece ontem.",
                "Dia. As laranjas estão no ponto.",
                "Tarde. As laranjas continuam no ponto.",
                "Noite. Amanhã as laranjas vão estar no ponto.",
                "Vai com Deus. Cuidado com o galho.",
                ("Sobre o pomar", "Sessenta pés deste lado da estrada. Colho o dia inteiro, e no outro dia está tudo carregado de novo. Antes eu achava bom."),
                ("Viu algo estranho?", "Fogo no morro do oeste. E goblin na estrada, de chapéu de folha. De noite eles deitam que nem gente. Se for passar, passe de noite.")),

            ["cida"] = new DialogueDefinition(
                "Oi! Eu sou a Cida. Colho pera de manhã e vendo de tarde. Se me achar com sono, é porque eu canto de noite na taberna. Mentira: canto só na minha cabeça.",
                "Oi! Eu sou a Cida, eu colho pera de… Que engraçado. Me deu a impressão de já ter dito isso com você aí, nesse mesmo lugar.",
                "Bom dia! Está um dia lindo para pera.",
                "Boa tarde! Está uma tarde linda para pera.",
                "Boa noite! Até para dormir, está uma noite linda para pera.",
                "Tchauzinho! Leva uma pera, tem no chão.",
                ("Sobre as peras", "Dourada é a madura. Verde não tem mais: faz anos que eu não vejo uma pera verde. Já nascem prontas, coitadas, nem tiveram infância."),
                ("Sobre o lago", "O Lago Espelho é fundo que dá medo. Tem peixe do tamanho de um barco, o pirarucu, que sobe para respirar. O Mestre Raimundo conhece todos pelo nome.")),

            ["inacio"] = new DialogueDefinition(
                "Psiu. Não pisa no canteiro. … Isso. Inácio, às ordens. Planto couve, abóbora e paciência. A paciência é a única que ainda dá trabalho.",
                "Psiu. Não pisa no… Ah, você sabe onde pisar. Então já esteve aqui. Bom. Me poupa a lição.",
                "Bom dia. A terra está fria. Terra fria é boa de mexer.",
                "Boa tarde. Vim olhar se nasceu alguma coisa. Não nasceu.",
                "Boa noite. A esta hora, só a minha cadeira e eu.",
                "Vai pela beirada. Pela beirada!",
                ("Sobre a roça", "Eu planto a semente, rego, espero. Ela fica lá, quietinha, do mesmo jeito. O que já era planta volta todo dia; o que era semente continua semente. Mas eu rego. Vai que um dia."),
                ("Sobre o espantalho", "Já espantou goblin, já espantou maritaca, já me espantou uma noite. O Tico vive de segredo com ele.")),

            ["rosa"] = new DialogueDefinition(
                "Bom, você não é do vale. Aqui eu conheço todo mundo pelo passo. Eu sou a Rosa, ajudo a Dona Zefa. Se ela perguntar, eu estava varrendo.",
                "Esse passo eu não… conheço? Conheço. Acho. Eu sou a Rosa. Se a Dona Zefa perguntar, eu estava varrendo.",
                "Bom dia! Cuidado, acabei de varrer aí. Tudo bem, eu varro de novo.",
                "Boa tarde! Doce de pera, doce de laranja, e doce de pera com laranja.",
                "Boa noite! O salão é seu, menos a cadeira do Seu Inácio.",
                "Até mais! Pisa leve!",
                ("O que se ouve na taberna?", "Que o Damião, lá na ponte, ouviu ronco de bugio às três da manhã. Que os sinos do morro tocam sozinhos quando venta. E que tem uma palavra antiga para quem a lua não enxerga. A Vó sabe qual é."),
                ("Sobre a Dona Zefa", "Ela mexe o tacho mesmo quando ele está vazio. Eu finjo que não vejo. Todo mundo aqui tem uma coisa dessas.")),

            ["damiao"] = new DialogueDefinition(
                "Entra. Não morde. Eu, digo. O bugio morde. Damião. A taberna é minha, a ponte é de todos. Aqui passa quem vai para qualquer lugar.",
                "Entra. Não morde. Eu, di… Hum. Já lhe disse isso. Estranho. Normalmente é o viajante que não se lembra de mim.",
                "Dia. Tem café, tem pão e tem silêncio. O silêncio é de graça.",
                "Tarde. Se vai atravessar a ponte, atravesse {seco|seca}: a chuva vem do oeste.",
                "Noite. Tranco a porta às dez e meia. Quem bater, eu abro.",
                "Boa estrada.",
                ("Sobre a ponte", "É a ponte dos Antigos. Dizem que o vale foi medido a partir dela: tantos passos ao norte, tantos ao leste. Tudo aqui conta do meio da ponte."),
                ("Sobre a estrada", "Ao norte, a mesa, e lá em cima só vento. A oeste, o bosque dos bugios, e depois o Passo. A leste, o lago. Ao sul, a vila e doce bom. Perdido aqui, só quem quer."),
                ("Sobre a sua força", "Fui ferreiro. Mas aço que volta, volta mais fino. Martelei a mesma espada onze vezes, e na décima segunda ela quebrou como biscoito. Fechei a forja e abri a taberna. Caneca não vai à guerra.")),

            ["nonato"] = new DialogueDefinition(
                "Saudações, colega de estrada! Nonato. Estou de passagem. Faz… uns dias. Amanhã eu sigo viagem.",
                "Saudações, colega de estrada! Nonato. Estou de passagem. Amanhã eu sigo. O Damião ri toda vez que eu digo isso, não sei por quê.",
                "Bom dia! Hoje eu parto. Só vou terminar o café.",
                "Boa tarde! Ficou tarde para partir, não acha? Amanhã cedinho.",
                "Boa noite! Mala pronta. Amanhã, sem falta.",
                "A gente se cruza por aí!",
                ("Para onde você vai?", "Para o Passo, e de lá para casa. Tenho uma filha me esperando. Ela tem… Olha só. Eu ia dizer a idade dela, e a conta não fecha."),
                ("Uma dica de viajante?", "Pedra que brilha no fundo da água ilumina o caminho do mergulho. Fumaça de chaminé se vê de longe. E de noite os goblins dormem, menos quando a lua sobe vermelha.")),

            ["bento"] = new DialogueDefinition(
                "Boas. Bento, tropeiro. A mula parou aqui um dia e não quis mais sair, então eu abri uma taberna em volta dela. A mula já foi. A taberna ficou.",
                "Boas. Bento, tropeiro. Diga lá: a gente já fez negócio? Eu nunca esqueço um rosto. É o que está escrito no meu caderno, pelo menos.",
                "Boas. Vento do norte, dia seco. Vento do oeste, capa.",
                "Boas. Quer ver o que tem no baú? Veio de longe e não morde.",
                "Boas noites. Senta perto do fogo, que o Passo assobia.",
                "Estrada boa, e mula mansa.",
                ("Sobre o Passo", "Do outro lado é serra, e depois da serra é outra terra. O caminho desabou na primeira lua vermelha. A pedra cai de novo toda vez que a gente limpa. Eu parei de limpar."),
                ("Sobre as roupas", "Traje do campo, para quem anda; roupa de pena, para quem sobe. Roupa não gasta como aço: ninguém contou o fio, só a espada. É o melhor negócio que um andarilho pode fazer."),
                ("Sobre o seu caderno", "Tropeiro anota tudo: légua, dívida, nome de mula. Tem páginas com a minha letra que eu não me lembro de ter escrito. A Vó Jurema usa pano. Eu uso papel.")),

            ["zulmira"] = new DialogueDefinition(
                "Cuidado que está quente! Oi. Zulmira. O Bento cuida do balcão, e eu cuido de tudo o que importa. Já provou caldo de pinhão?",
                "Cuidado que está quente! Oi. Zulmira. Você… já provou o meu caldo, não provou? O seu rosto lembra, mesmo que eu não.",
                "Bom dia! O caldo está quase.",
                "Boa tarde! O caldo está quase.",
                "Boa noite! O caldo… ah, você entendeu.",
                "Se agasalha!",
                ("Sobre o caldo", "Pinhão, cogumelo e sal da serra. O sal está acabando desde que a estrada fechou. Engraçado: está acabando há catorze anos e nunca acaba."),
                ("Sobre o frio", "Aqui no Passo venta frio. Comida com pimenta esquenta por dentro por um bom tempo. Lá em cima, na mesa do norte, sem isso você não aguenta.")),

            ["raimundo"] = new DialogueDefinition(
                "Bons ventos, {moço|moça}. Raimundo. Este rio e eu somos da mesma idade, só que ele não reclama do joelho. Quer saber da água? Pergunte a quem ela molhou.",
                "Bons ventos, {moço|moça}. Raimundo. … A água me disse que você já esteve aqui. Eu não me lembro, mas nela eu confio.",
                "Bom dia. O lago amanheceu liso. Lago liso está pensando.",
                "Boa tarde. Daqui a pouco o pirarucu sobe para respirar. Fique olhando.",
                "Boa noite. Ouviu? É o cascudo raspando a pedra. Dorme bem quem dorme ouvindo rio.",
                "Que a água lhe leve e lhe traga.",
                ("Sobre o Lago Espelho", "Por cima, espelho; por baixo, outro vale. Tem mata em pé, tem torre de sino, tem um buraco azul onde nem eu desci. Quando fizeram a barragem dos Antigos, a aldeia ficou lá embaixo. Dizem que, com o vento sul, ela toca."),
                ("Como mergulhar?", "No fundo, abra o olho devagar. Suba antes de precisar: o fôlego avisa tarde. E as pedras de cristal marcam o caminho."),
                ("Sobre as gelecas", "Água que o sol juntou. De dia pulam, de noite escorrem. Não têm maldade, têm fome. Se grudar, sacuda e pule.")),

            ["benedita"] = new DialogueDefinition(
                "Benedita. Remendo rede. Todo dia o Raimundo rasga, todo dia eu remendo, e o peixe agradece aos dois.",
                "Benedita. Remendo rede. Essa malha aqui eu já fechei, tenho certeza. E você eu já vi. Também tenho certeza. Quase.",
                "Bom dia. A rede de hoje é a de ontem.",
                "Boa tarde. Senta aí, segura esta ponta. Brincadeira. Ou não.",
                "Boa noite. O Raimundo já contou a do batelão? Vai contar.",
                "Vai com jeito.",
                ("Sobre os barqueiros", "Éramos doze. Agora somos dois e as camas. Os outros foram rio abaixo numa lua vermelha, para ver se fora do vale também era assim. Nenhum voltou para contar. Eu acho isso boa notícia."),
                ("Sobre as garças", "Quando a garça voa em bando, tem gente chegando. Voaram hoje cedo, e aqui está você.")),

            ["halina"] = new DialogueDefinition(
                "Oi! Cuidado com a cerca. Halina. A fazenda é do meu bisavô, o trabalho é meu. Se veio ajudar, seja {bem-vindo|bem-vinda}. Se veio comer, também.",
                "Oi! Cuidado com a… você desviou da cerca. Quem não conhece, tropeça. Então a gente se conhece. Me perdoa, hein? Foi a lua.",
                "Bom dia! Já estou atrasada. Eu acordo atrasada.",
                "Boa tarde! Mais uma caixa e eu paro. Falo isso desde o almoço.",
                "Boa noite! Senta, tem sopa. O Firmino fez, então tem sopa e coragem.",
                "Bom caminho! Fecha a porteira!",
                ("Sobre a fazenda", "Os casões de tábua vieram na cabeça dos bisavós, da terra fria deles. O rendado do telhado chama lambrequim: serve para pingar a chuva longe da parede. E para ser bonito, que também serve."),
                ("Sobre a colheita", "Colho, e no outro dia a árvore está cheia. Parece fartura, não é? Mas a minha avó guardava semente, e a semente dela não brota mais. Fartura sem semente é só repetição.")),

            ["firmino"] = new DialogueDefinition(
                "Salve. Firmino. Peão, tratador e cozinheiro quando a Halina deixa. Ela não deixa muito.",
                "Salve. Firmino. … Tenho uma sensação esquisita. Você já comeu a minha sopa? Se comeu e voltou, é {meu amigo|minha amiga}.",
                "Dia! O palheiro não se arruma sozinho. Já esperei para ver.",
                "Tarde! O sol hoje está com vontade.",
                "Noite! A sopa é de abóbora. E de outras coisas.",
                "Até! Se vir uma roda de carroça, é nossa.",
                ("Sobre o paiol", "Lá em cima, atrás do feno, tem um baú que o antigo dono deixou. Ninguém nunca pediu de volta. Se servir para você, sobe lá."),
                ("Sobre a carroça perdida", "Fui eu que carreguei demais. Não conta para a Halina. Ela sabe. Mas não conta.")),

            // ---------------------------------------------------------------- the camp of the first fire
            ["matinta"] = new DialogueDefinition(
                "Não pise no círculo. Isso. Pode chegar. Eu sou Matinta, e você é quem o mar devolveu. O caldo avisou ontem à noite.",
                "Não pise no círculo. Ah. Você já sabia do círculo. Então já nos vimos, e a lua levou. Ela me deve muitas noites, essa lua.",
                "Bom dia, se é que é dia. Aqui dentro é sempre a hora do caldo.",
                "O caldo engrossou. Bom sinal para mim. Para você, vamos ver.",
                "Boa noite. Se ouvir um assobio lá fora, não responda. Sou eu passeando.",
                "Vá. E não olhe para trás na encruzilhada. Superstição minha. Quase toda.",
                ("O que tem no caldeirão?", "Aguapé, casca de jatobá, orvalho de noite sem lua e um segredo. O segredo é sal. Não conte. Quem bebe fica por um tempo com o que o bicho tem de melhor."),
                ("É verdade que você vira pássaro?", "Quem lhe disse isso? Um homem que assobiou de volta, aposto. Digamos que, em certas noites, a tenda fica vazia e o telhado da vila fica ocupado."),
                ("Sobre a lua", "Todo mundo aqui tem medo da vermelha. Eu tenho medo é da outra, a mansa, que conta a gente em silêncio. Por isso o pouso tem esse nome: para ela achar que é elogio.")),

            ["justino"] = new DialogueDefinition(
                "Chegue, {meu filho|minha filha}. Tem lugar junto do fogo e tem café. Me chamam de Pai Justino. Não precisa dizer nada agora. Quem atravessa água grande chega com o peito cheio.",
                "Chegue, {meu filho|minha filha}. A lua levou o seu nome da minha cabeça, mas não levou o seu passo. Eu conheço quem já sentou no meu fogo.",
                "Bom dia, {meu filho|minha filha}. O sol veio. Já é uma bênção, e ainda tem café.",
                "Boa tarde. Escute o vento um pouco. Ele passou por muita gente antes de chegar aqui.",
                "Boa noite. Traga o seu cansaço para perto do fogo, que ele amansa.",
                "Vá em paz. E pise devagar: o chão também tem memória.",
                ("Quem é o senhor?", "Sou neto de gente que veio de longe, trazida à força, no fundo de um navio. Nasci no cativeiro. Trabalhei terra que não era minha. Um dia não teve mais corrente que me segurasse, e fui andando. Estou aqui, sentado, porque quero. Isso é a liberdade: escolher onde sentar."),
                ("Sobre o cachimbo", "Foi do meu pai, que ganhou do pai dele. É de barro da terra e de pau de lá. Quando eu acendo, não é o fumo que eu busco, {meu filho|minha filha}. É a conversa deles."),
                ("Sobre os mais velhos", "Quem tirou o nosso nome queria que a gente esquecesse. Então a gente guardou no canto, na reza, na comida, no jeito de trançar o cabelo. Nome bem guardado, nem a lua apaga.")),

            ["carmem"] = new DialogueDefinition(
                "Ora, ora. Gente nova, e com poeira de estrada boa. Eu sou a Carmem. Pode olhar a carroça à vontade. Só não encoste no que não pode pagar, meu bem.",
                "Ora, ora. Esse olhar eu conheço. Ou você já me deve dinheiro, ou eu já lhe devo um sorriso. Vamos começar de novo: Carmem.",
                "Bom dia, meu bem. Cedo assim, só para negócio ou para elogio.",
                "Boa tarde. Este calor pede sombra, leque e um bom negócio.",
                "Boa noite. À luz da lanterna o ouro fica mais bonito. Eu também.",
                "Volte com a bolsa cheia. Ou com uma boa história. Eu aceito as duas.",
                ("O que você vende?", "Eu compro mais do que vendo. O que bicho larga e a terra cospe, eu pago melhor que qualquer balcão deste vale. As joias da carroça não têm preço. Têm dono, e um dia eles voltam."),
                ("De onde vem a carroça?", "De toda parte. A minha avó dançava em cima dela, a minha mãe fugiu com ela, e eu ganhei as rodas numa aposta. Vermelho e preto, para ninguém dizer que não me viu chegar."),
                ("E esse leque?", "Abano o calor, escondo o riso e afasto conversa fiada. Três ofícios. Você tem quantos?")),

            ["jorge"] = new DialogueDefinition(
                "Fique desse lado da bigorna. Jorge. Faço ferro e guardo este pouso. Se a sua lâmina cansar, eu dou jeito.",
                "Fique desse lado da bigorna. Já disse isso para você, não disse? O braço lembra antes da cabeça. Jorge.",
                "Bom dia. O fogo já pegou. Mostre a lâmina.",
                "Boa tarde. Fale. O martelo não me atrapalha.",
                "Boa noite. Eu fico de olho no escuro. Pode descansar.",
                "Vá com firmeza. E volte com a espada inteira.",
                ("Sobre a espada nas costas", "Pesa o que tem de pesar. Forjei em sete noites, uma para cada sino. Não uso escudo. Quem está atrás de mim é que precisa de proteção. Eu fico na frente."),
                ("Sobre o ofício", "Ferro é sincero. Se você mente para ele, ele quebra na sua mão. Esquento, bato, espero. Quase tudo na vida é esperar o ferro ficar na cor certa."),
                ("O que ameaça este pouso?", "Goblin, de vez em quando. Uma coisa maior, lá longe, que eu escuto e não vejo. Ninguém dorme tranquilo por acaso, {rapaz|moça}. Alguém está acordado.")),

            ["cosme"] = new DialogueDefinition(
                "Oi! Oi! Você chegou do mar? De barco? Tinha tubarão? Eu sou o Cosme! Quer ver a minha melancia? Ela é maior que a minha cabeça!",
                "Oi! Você é {novo|nova}? Não, espera! Você é quem gosta da melancia! Ou fui eu? Eu sou o Cosme!",
                "Bom dia! Eu já acordei faz tempo! Acordei até antes da melancia!",
                "Oi! Este pirulito dura até a noite. Eu contei. Dá mil lambidas!",
                "O Pai Justino vai contar história! Eu durmo no meio, mas é de propósito.",
                "Tchau! Traz uma coisa legal! Uma pedra serve!",
                ("Sobre as frutas", "A laranja é para trocar, a banana é para comer andando, e a melancia é da minha turma. O nome dela é Dona Redonda. Não pode comer a Dona Redonda!"),
                ("Quem são os outros?", "O Pai Justino sabe tudo. O Jorge levanta uma pedra com uma mão só. A Matinta faz sopa que brilha, mas não pode provar. E a Carmem me deu o pirulito!"),
                ("Você não tem medo?", "Do escuro não. De goblin, um pouquinho. Mas aí eu corro para trás do Jorge, e o Jorge não corre para trás de ninguém!")),

            ["chiquinha"] = new DialogueDefinition(
                "Chegou na hora boa! Eu sou a Chiquinha, trançadeira. O espelho está no lugar e o pente está na mão. Pode olhar, pode mexer nas fitas. Só não suma com o meu pente.",
                "Chegou na hora boa! Chiquinha, trançadeira. Espere. Eu conheço essa cabeça de algum lugar. Rosto eu esqueço. Cabelo, nunca.",
                "Bom dia! Acordei com três tranças desfeitas e nenhuma queixa. Vamos começar de novo.",
                "Boa tarde. Puxe o banco. Eu trabalho, você conversa, e o dia passa bonito.",
                "Boa noite. De noite eu tranço de cor. A mão enxerga mais do que o olho.",
                "Vá com cuidado. E se ventar, segure o chapéu, não o cabelo.",
                ("O que você faz aqui?", "Tranço, penteio, conto história e escuto as dos outros. Cabeça é a parte da gente que mais viaja. Quando quiser mudar a sua, é só pedir."),
                ("Sobre a sua coroa de tranças", "É a minha placa. Quem vê de longe já sabe o que eu faço. Cada conta veio de uma pessoa que passou por aqui. A de madeira é da minha avó, que me ensinou com fita de saco, porque linha era cara."),
                ("Por que as tranças se desfazem?", "Toda Lua de Sangue. Eu durmo com elas firmes e acordo com tudo solto: as minhas e as que eu fiz nos outros. Ninguém sabe dizer por quê. Então eu lavo o pente e recomeço. Trança é isso, {moço|moça}: uma volta depois da outra."),
                ("Que música é essa?", "Eu estava cantarolando? Nem percebo. É uma marchinha que a minha madrinha tocava no piano, de janela aberta. Diziam que mulher não tocava aquilo na rua. Ela tocava mais alto.")),

            ["rosalino"] = new DialogueDefinition(
                "Ô de casa! Pode chegar, que o gado é manso. Rosalino, boiadeiro. A sua tenda é essa aí do lado? Então somos vizinhos.",
                "Ô de casa! Rosalino, boiadeiro. Engraçado: as vacas já conhecem você. Quem não conhece sou eu. Boi não esquece, gente esquece.",
                "Bom dia, {vizinho|vizinha}. Já soltei o gado no pasto. Quem dorme com vaca por perto acorda cedo.",
                "Boa tarde. Sol alto, boi na sombra. Eu também queria.",
                "Boa noite. Elas já se deitaram. Fale baixo, que vaca acordada acorda as outras.",
                "Vá com calma. Quem anda no passo do boi chega inteiro.",
                ("Sobre as vacas", "Aquela mais clara é a Fubá. A vermelha é a Moça. A escura é a Jabuticaba, que manda nas outras. E a novinha é a Prosa, porque não para quieta. Pode entrar, só não corra: vaca não gosta de pressa."),
                ("Sobre o cavalo", "É o Sete-Estrelo. Andou comigo da serra até aqui sem tropeçar uma vez. Agora está descansando, e eu tirei a sela para o lombo respirar. Ninguém monta nele, só eu. Não é orgulho, é combinado."),
                ("Por que tanta lama?", "Onde o boi bebe, a terra vira barro. Já calcei a porteira com pedra três vezes, e três vezes eles afundaram a pedra. Limpe a bota antes de entrar na sua tenda, {vizinho|vizinha}."),
                ("De onde você vem?", "De longe. Eu levava boiada de um lado para o outro do vale. Depois que a lua mudou, a estrada ficou perigosa, e eu parei onde tinha pasto e gente boa. Anoto tudo num caderninho, para contar um dia."))
        };

        public static DialogueDefinition Of(string villager) => Lines.TryGetValue(villager, out var lines) ? lines : null;
    }
}
