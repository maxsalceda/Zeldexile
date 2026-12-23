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
                ("Sobre a carroça perdida", "Fui eu que carreguei demais. Não conta para a Halina. Ela sabe. Mas não conta."))
        };

        public static DialogueDefinition Of(string villager) => Lines.TryGetValue(villager, out var lines) ? lines : null;
    }
}
