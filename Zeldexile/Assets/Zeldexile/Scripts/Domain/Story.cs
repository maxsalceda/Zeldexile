using System;
using System.Collections.Generic;

namespace Zeldexile.Domain
{
    /// <summary>One thing to do about the search for Maren.</summary>
    public readonly struct StoryStep
    {
        public readonly string Text;
        public readonly bool Done;
        public StoryStep(string text, bool done) { Text = text; Done = done; }
    }

    /// <summary>
    /// The search for Maren (Docs/Lore.md, 8). It never closes a road: each step is a fact of the world, seen in any order,
    /// and the text follows whatever the hero already knows. Facts live with the sights of the QuestLog, so a saved journey
    /// keeps them. Their ids are never renamed.
    /// </summary>
    public static class Story
    {
        public const string Title = "Encontre Maren";

        /// <summary>A journey begun at the title: the letter is still in the bundle. Older journeys never had one.</summary>
        public const string Began = "historia_comeco";
        public const string Letter = "historia_carta", Jurema = "historia_jurema", Observatory = "historia_observatorio", Maren = "historia_maren";

        public static readonly IReadOnlyList<string> Facts = new[] { Began, Letter, Jurema, QuestCatalog.Bell, Observatory, Maren };

        public static bool IsFact(string sight)
        {
            foreach (var fact in Facts) if (fact == sight) return true;
            return false;
        }

        /// <summary>What to look for now, in one line.</summary>
        public static string Lead(Func<string, bool> knows)
        {
            if (knows(Maren)) return "Descubra como tocar o Sino da Aurora";
            if (knows(Observatory)) return "Volte ao alto da Mesa Norte numa noite de Lua de Sangue";
            if (!knows(Letter)) return "Abra o embrulho de Bastião, ao lado da fogueira";
            if (!knows(Jurema)) return "Pergunte por ela na Vila dos Pomareiros, a oeste";
            if (!knows(QuestCatalog.Bell)) return "Ouça o sino caído nas Ruínas dos Sete Sinos";
            return "Suba ao alto da Mesa Norte";
        }

        /// <summary>The page of the journal: what is done and what is known to be left.</summary>
        public static List<StoryStep> Steps(Func<string, bool> knows)
        {
            var steps = new List<StoryStep> { new StoryStep("Abrir o embrulho de Bastião", knows(Letter)) };
            if (knows(Letter) || knows(Jurema)) steps.Add(new StoryStep("Perguntar por Maren a Vó Jurema, na vila", knows(Jurema)));
            if (knows(Jurema) || knows(QuestCatalog.Bell)) steps.Add(new StoryStep("Ouvir o sino caído nas Ruínas dos Sete Sinos", knows(QuestCatalog.Bell)));
            if (knows(Letter) || knows(Observatory)) steps.Add(new StoryStep("Subir ao alto da Mesa Norte", knows(Observatory)));
            if (knows(Observatory) || knows(Maren)) steps.Add(new StoryStep("Voltar à Mesa Norte numa noite de Lua de Sangue", knows(Maren)));
            return steps;
        }

        /// <summary>What the hero would say he knows.</summary>
        public static string Journal(Func<string, bool> knows)
        {
            if (knows(Maren)) return "Maren volta a cada Lua de Sangue, por uma noite, e volta menos. Só o Sino da Aurora, na Fortaleza do Zênite, deixa partir quem a lua prende. O caminho até lá fica além do vale.";
            if (knows(Observatory)) return "Foi no alto da Mesa Norte que minha mãe tocou o último sino, na noite em que a lua ficou vermelha. O Eco diz que ela volta quando a lua volta.";
            if (!knows(Letter)) return "Bastião morreu na ilha, e eu atravessei o mar. Ele deixou um embrulho para eu abrir só deste lado.";
            if (knows(Jurema)) return "Vó Jurema tem uma tira com o nome da minha mãe: Maren subiu a Mesa Norte na noite em que calaram os sinos, e ninguém a viu descer.";
            return "Minha mãe se chama Maren. Ela me pôs no barco de Bastião e voltou para tocar o último sino. A carta manda perguntar por ela na vila e olhar para o norte.";
        }

        /// <summary>The northern mesa can be told apart on the compass once the letter, or the place itself, pointed at it.</summary>
        public static bool PointsNorth(Func<string, bool> knows) => knows(Letter) && !knows(Maren);

        /// <summary>From nine at night to five in the morning around the midnight of a Blood Moon, Maren is on the northern mesa.</summary>
        public static bool MarenWalks(GameClock clock) =>
            clock.Hour >= GameClock.CreatureNightStart && BloodMoon.IsBloodMoonDay(clock.Day + 1) ||
            clock.Hour < GameClock.CreatureNightEnd && BloodMoon.IsBloodMoonDay(clock.Day);

        // ------------------------------------------------------------------------------------------------ what is read and heard

        public const string LetterTitle = "Carta de Bastião";

        public static readonly string[] LetterPages =
        {
            "{nome}, se você abriu este embrulho, já atravessou o mar, e eu não fui junto. Não me procure na volta. Na nossa ilha, quem morre fica morto. Aí não é assim. Um dia você vai entender que isso é um presente.",
            "Sua mãe se chama Maren. Na noite em que a lua ficou vermelha, ela pôs você no meu barco e voltou para tocar o último sino. Eu nunca contei porque você iria atrás dela. Agora vá.",
            "O bracelete é dela. Leve com você. Comece pela vila e pergunte a quem ainda tiver memória. Depois olhe para o norte. Onde a pedra segura o sol, foi lá que a vi pela última vez. — Bastião"
        };

        public const string EchoTitle = "Sino da vigília";

        public static readonly string[] EchoMemory =
        {
            "O sino responde baixo. A pedra em volta se lembra.",
            "Eco: passos correndo. A voz de uma mulher, sem fôlego: “Bastião já está na água. {O menino|A menina} vai com ele.”",
            "Eco: “Maren, desça! O rei mandou calar os sinos!” E ela: “Então este toca mais uma vez.”",
            "Eco: um toque só, claro como a manhã. Depois a lua acende, vermelha, e o toque para no meio.",
            "Riscado no bronze, com letra firme: “Quando ela voltar, eu volto. Uma noite. Maren.”"
        };

        /// <summary>What a cracked bell tells when it has no memory of its own (EchoBell).</summary>
        public static readonly string[] CourtMemory =
        {
            "O sino geme baixo, e o pátio inteiro responde.",
            "Eco: sete Guardiãs correm para as cordas. “Mais uma vez! Enquanto tocar, a noite não fecha!”",
            "Eco: um sino se cala. Depois outro. Alguém conta os toques em voz baixa e para no sexto.",
            "Eco: “Levem {o menino|a menina} para a ilha.” E então, só o vento."
        };

        public const string MarenTitle = "Maren";

        public static readonly string[] MarenWords =
        {
            "Uma luz de âmbar se junta ao lado do sino. Ela tem os seus olhos. “Quem está aí? Fale baixo. {O menino|A menina} está dormindo no barco.”",
            "“{nome}? Não. {nome} tem cinco anos.” A luz treme. “Você cresceu. Então a lua não achou você. Então deu certo.”",
            "“Metuktire contou tudo o que vivia, para ninguém mais morrer. Eu volto a cada lua, {meu filho|minha filha}, e a cada lua volto menos. Isto não é viver.”",
            "“Três Ponteiros seguram a lua. No alto da Fortaleza do Zênite está o Sino da Aurora. Toque, e quem já foi pode ir. Eu também. Não tenha pressa. Mas vá.”"
        };

        // ------------------------------------------------------------------------------------------------ asking about her

        public const string AskAbout = "Procuro uma mulher chamada Maren.";
        public const string AskAgain = "Me conte de novo sobre Maren.";

        private static readonly Dictionary<string, string> Answers = new Dictionary<string, string>
        {
            ["jurema"] = "Maren… Espera, eu tenho essa tira. É das mais velhas, olha como desbotou. “Maren subiu a Mesa Norte na noite em que calaram os sinos. Ninguém a viu descer.” A letra é minha. Você tem os olhos dela, {meu filho|minha filha}. O sino caído das ruínas ainda guarda aquela noite. E lá em cima, na mesa, talvez ela guarde o resto.",
            ["zefa"] = "Maren? Esse nome me dá vontade de pôr mais um prato na mesa, e eu não sei por quê. Fala com a Vó Jurema, no casão amarelo. O que ela não lembra, ela amarrou.",
            ["hideo"] = "Maren, Maren… Tinha uma Guardiã que comprava corda na minha banca. Corda de sino! Ha ha… Ué. Por que eu fiquei triste? Pergunta pra Vó Jurema.",
            ["tico"] = "Eu não conheci, eu nasci depois. Mas a Vó tem uma tira com esse nome! É a que ela lê mais devagar.",
            ["damiao"] = "Não conheço. Mas de noite, com a lua vermelha, tem uma luz lá em cima, na Mesa Norte. Uma luz só. Eu não subo para ver.",
            ["bento"] = "Está no meu caderno, de quando os sinos ainda tocavam: “levei azeite para a Guardiã Maren, Mesa Norte”. A letra é minha. A lembrança, não.",
            ["raimundo"] = "Naquela noite passou um barco pequeno, sem lanterna, rio abaixo. Um velho nos remos e uma criança dormindo. Na margem, uma mulher ficou olhando até sumir. Se era Maren, eu não sei. Era mãe.",
            ["justino"] = "Conheci. Ela subia a estrada cantando baixo, para não acordar a noite. Uma vez parou aqui, bebeu do meu café e disse que ia ter {um filho|uma filha}. Senta, {meu filho|minha filha}. Você tem o jeito dela de escutar. Pergunta na vila, pela Vó Jurema. Memória guardada por dois não se perde.",
            ["matinta"] = "Maren pediu uma coisa que eu não sei fazer: uma poção contra o esquecimento. Eu disse que não existe. Ela disse: “Então eu mesma vou lembrar por todo mundo.” Procure a velha Jurema, na vila a oeste.",
            ["carmem"] = "Nome bonito. Nunca passou pela minha balança. Mas segredo antigo quem guarda é a Jurema, na vila, e ela não vende. Eu já tentei comprar.",
            ["jorge"] = "Consertei a corrente de um sino para uma Maren. Mão firme. Não regateou. Foi para o norte e não voltou para buscar o troco. Está guardado.",
            ["cosme"] = "Maren? Não sei! Mas o Pai Justino canta uma cantiga com esse nome quando acha que eu já dormi. Eu finjo que durmo. É bonita. Pergunta para a Vó Jurema, ela sabe tudo que é cantiga!",
            ["chiquinha"] = "Maren? O nome não me diz nada, mas a mão diz. Uma vez eu trancei uma mulher que pediu nove voltas, uma para cada sino, e amarrou a ponta com uma tira de pano escrita. A trança se desfez, como todas. A tira ela levou para a Vó Jurema, na vila.",
            ["rosalino"] = "Maren? Cruzei com uma Guardiã na subida do norte, faz muita lua. Abriu a porteira para a minha boiada passar e fechou depois. Quem fecha porteira é gente de confiança. O nome eu não perguntei. A Vó Jurema, na vila, deve saber."
        };

        /// <summary>What Pai Justino would do next, told as he tells things.</summary>
        public static string CounselOf(Func<string, bool> knows)
        {
            if (knows(Maren)) return "Você viu quem procurava. Agora vem a parte mais dura, que é deixar ir. O Sino da Aurora fica além do vale. Prepare o corpo primeiro: a alma já está pronta.";
            if (knows(Observatory)) return "Quem mora na lua vermelha só aparece com ela. Tenha paciência até a noite certa e volte ao alto da Mesa Norte. Leve comida e leve silêncio.";
            if (knows(Began) && !knows(Letter)) return "Tem um embrulho seu ao lado do fogo, {meu filho|minha filha}. Quem amarrou aquele nó gostava de você. Abra. Palavra guardada pesa mais que ouro.";
            if (!knows(Jurema)) return "Siga a estrada para o oeste e procure a Vó Jurema, na vila. Ela esquece, mas amarra tudo o que importa numa tira de pano. Pergunte com calma.";
            if (!knows(QuestCatalog.Bell)) return "Nas ruínas do morro, a oeste, tem um sino no chão. Sino caído também fala. Toque uma vez só e espere a resposta.";
            return "O caminho agora é o norte, no alto da Mesa. Subida se vence descansando no meio. E de noite não ande {sozinho|sozinha}: ande com o fogo aceso na mão.";
        }

        /// <summary>What a villager answers about Maren, or null for who has nothing to tell.</summary>
        public static string AnswerOf(string villager) => Answers.TryGetValue(villager, out var words) ? words : null;
    }
}
