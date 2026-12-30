using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Zeldexile.Domain;

namespace Zeldexile.Tests
{
    /// <summary>What is said to the hero agrees with whoever was chosen, and Kaya still hears what he always heard.</summary>
    public sealed class HeroWordsTests
    {
        /// <summary>The lines that gained a choice, as Kaya heard them before there was one (commit a1d469e of 23/12/2026).</summary>
        private static readonly string[] Before =
        {
            "A panela do fogão é de quem tiver fome. Põe o que colheu, mexe e come. Só não me peça remédio: o que cura gente como você é o que você mesmo prepara.",
            "Chega mais perto, meu filho, que a minha vista anda curta. Eu sou a Jurema. Está vendo essas tiras de pano nas laranjeiras? É a minha memória. O que eu não amarro, eu perco.",
            "Eu conheço você? Espera. Tenho uma tira aqui: “moço de olho claro, passo leve, não assusta passarinho”. É você! Me desculpa. A lua levou o resto.",
            "Bom dia, meu filho. Acordei e li as minhas tiras. Hoje eu sei quem eu sou.",
            "Ha ha! Freguês! Chega, chega! Hideo, fazedor de flechas, vendedor de laranja, contador de piada. As flechas são boas. As piadas, você decide.",
            "Ha ha! Freguês novo! Hideo, fazedor de… hum. Você já riu dessa, não riu? Tudo bem. Eu conto de novo, e você ri de novo!",
            "Bom dia, freguês! Flecha fresquinha, feita agora. Ou ontem. Dá no mesmo!",
            "Volta sempre! Quem volta é freguês, quem não volta é flecha perdida! Ha ha ha!",
            "Tarde. Se vai atravessar a ponte, atravesse seco: a chuva vem do oeste.",
            "Bons ventos, moço. Raimundo. Este rio e eu somos da mesma idade, só que ele não reclama do joelho. Quer saber da água? Pergunte a quem ela molhou.",
            "Bons ventos, moço. Raimundo. … A água me disse que você já esteve aqui. Eu não me lembro, mas nela eu confio.",
            "Oi! Cuidado com a cerca. Halina. A fazenda é do meu bisavô, o trabalho é meu. Se veio ajudar, seja bem-vindo. Se veio comer, também.",
            "Salve. Firmino. … Tenho uma sensação esquisita. Você já comeu a minha sopa? Se comeu e voltou, é meu amigo.",
            "Está vendo o morro a oeste, meu filho? As Ruínas dos Sete Sinos. Tem fogo aceso lá de noite, e não fomos nós. Um sino caiu inteiro no pátio. Eu queria ouvir ele mais uma vez antes de esquecer que existia.",
            "Eu ouvi. Ouvi! Sete toques fechavam a noite, e os mortos podiam ir. Depois calaram os sinos, e ninguém mais foi embora. Você não está escrito na lua, está? Tem uma palavra pra isso. Está nesta tira aqui, com a minha letra: exzel. Quem ficou fora da conta.",
            "Ha ha! Freguês novo! Escuta uma coisa: flecha boa leva resina de pinha na ponta. E quem tem pinha? O bugio! Ele joga na cabeça da gente. Me traz quatro pinhas de araucária que eu faço flecha pra você.",
            "Inteiro? Com peixe morando dentro? Então ele não afundou: mudou de serviço. Obrigado, moço. Toma. Era o frete daquela viagem.",
            "Kaya, se você abriu este embrulho, já atravessou o mar, e eu não fui junto. Não me procure na volta. Na nossa ilha, quem morre fica morto. Aí não é assim. Um dia você vai entender que isso é um presente.",
            "Eco: passos correndo. A voz de uma mulher, sem fôlego: “Bastião já está na água. O menino vai com ele.”",
            "Eco: “Levem o menino para a ilha.” E então, só o vento.",
            "Uma luz de âmbar se junta ao lado do sino. Ela tem os seus olhos. “Quem está aí? Fale baixo. O menino está dormindo no barco.”",
            "“Kaya? Não. Kaya tem cinco anos.” A luz treme. “Você cresceu. Então a lua não achou você. Então deu certo.”",
            "“Metuktire contou tudo o que vivia, para ninguém mais morrer. Eu volto a cada lua, meu filho, e a cada lua volto menos. Isto não é viver.”",
            "Maren… Espera, eu tenho essa tira. É das mais velhas, olha como desbotou. “Maren subiu a Mesa Norte na noite em que calaram os sinos. Ninguém a viu descer.” A letra é minha. Você tem os olhos dela, meu filho. O sino caído das ruínas ainda guarda aquela noite. E lá em cima, na mesa, talvez ela guarde o resto.",
            "Hmm... Esse tem cheiro de batalha. Venha!"
        };

        /// <summary>What would be said to a man, and the same said to a woman.</summary>
        private const string ToHim = "meu filho|moço|menino|garoto|rapaz|freguês|bem-vindo|meu amigo|amigo|herói|senhor|irmão|você mesmo|atravesse seco|não está escrito|esse tem cheiro|kaya",
            ToHer = "minha filha|moça|menina|garota|freguesa|bem-vinda|minha amiga|amiga|heroína|senhora|irmã|você mesma|atravesse seca|não está escrita|essa tem cheiro|anahí";

        private static IEnumerable<string> Everybody() => Heroes.All.Select(hero => hero.Id);

        /// <summary>Everything the valley says or writes, still with its choices, and where it is from.</summary>
        private static IEnumerable<(string from, string line)> Lines()
        {
            foreach (var who in Villagers.All)
            {
                var says = Dialogues.Of(who.Id);
                foreach (var line in new[] { says.Intro, says.Forgot, says.Morning, says.Afternoon, says.Night, says.Farewell })
                    if (line != null) yield return (who.Id, line);
                foreach (var (_, answer) in says.Topics) yield return (who.Id, answer);
                var maren = Story.AnswerOf(who.Id);
                if (maren != null) yield return (who.Id + " sobre Maren", maren);
            }

            foreach (var quest in QuestCatalog.All)
                foreach (var line in new[] { quest.Ask, quest.Accept, quest.Reminder, quest.Thanks, quest.After, quest.Journal })
                    yield return (quest.Id, line);

            foreach (var pages in new[] { Story.LetterPages, Story.EchoMemory, Story.CourtMemory, Story.MarenWords })
                foreach (var page in pages) yield return ("história", page);
            // The journal says something else for each thing that is known.
            var facts = Story.Facts;
            for (var known = 0; known < 1 << facts.Count; known++)
            {
                bool Knows(string fact)
                {
                    for (var i = 0; i < facts.Count; i++) if (facts[i] == fact) return (known >> i & 1) != 0;
                    return false;
                }

                yield return ("diário", Story.Lead(Knows));
                yield return ("diário", Story.Journal(Knows));
                foreach (var step in Story.Steps(Knows)) yield return ("diário", step.Text);
            }

            var greetings = new HashSet<string>();
            for (var turn = 0; greetings.Add(MapinguariFight.Greet(turn)); turn++) yield return ("Mapinguari", MapinguariFight.Greet(turn));
            foreach (var line in new[] { MapinguariFight.Furious, MapinguariFight.Fled, MapinguariFight.Won, MapinguariFight.Fallen, MapinguariFight.Theft }) yield return ("Mapinguari", line);
        }

        /// <summary>The faces of a line, one for each sentence, as the conversation shows them.</summary>
        private static List<Mood> Faces(string line)
        {
            var faces = new List<Mood>();
            var last = -1;
            for (var letter = 0; letter <= line.Length; letter++)
            {
                var start = Tone.SentenceAt(line, letter);
                if (start == last) continue;
                faces.Add(Tone.Of(Tone.Sentence(line, last = start)));
            }

            return faces;
        }

        [Test]
        public void KayaHearsWhatHeAlwaysHeard()
        {
            var now = new HashSet<string>(Lines().Select(l => Heroes.Fit(l.line, Heroes.Kaya)));
            foreach (var line in Before) Assert.That(now, Does.Contain(line));
        }

        [Test]
        public void ALineWithoutAChoiceIsNotTouched()
        {
            foreach (var (from, line) in Lines())
                if (line.IndexOf('{') < 0)
                    foreach (var hero in Heroes.All) Assert.That(Heroes.Fit(line, hero), Is.SameAs(line), from);
        }

        [TestCaseSource(nameof(Everybody))]
        public void NoChoiceIsLeftOpen(string id)
        {
            var hero = Heroes.Find(id);
            foreach (var (from, line) in Lines())
            {
                var said = Heroes.Fit(line, hero);
                Assert.That(said, Is.Not.Empty, from);
                Assert.That(said.IndexOfAny(new[] { '{', '|', '}' }), Is.EqualTo(-1), $"{from}: {said}");
                Assert.That(said, Does.Not.Contain("  "), $"{from}: {said}");
            }
        }

        [TestCaseSource(nameof(Everybody))]
        public void NobodyIsSpokenToAsTheOther(string id)
        {
            var hero = Heroes.Find(id);
            var wrong = new Regex(@"(?<!\w)(" + (hero.Feminine ? ToHim : ToHer) + @")(?!\w)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            foreach (var (from, line) in Lines())
            {
                // One of the cows of Rosalino is called Moça: it is her name, nobody is being spoken to.
                var said = Heroes.Fit(line, hero).Replace("é a Moça.", "é a vaca.");
                Assert.That(wrong.IsMatch(said), Is.False, $"{from}: {said}");
            }
        }

        [Test]
        public void TheFaceIsTheSameForEverybody()
        {
            foreach (var (from, line) in Lines())
            {
                var faces = Faces(Heroes.Fit(line, Heroes.Kaya));
                foreach (var hero in Heroes.All) Assert.That(Faces(Heroes.Fit(line, hero)), Is.EqualTo(faces), $"{from}: {Heroes.Fit(line, hero)}");
            }
        }

        [TestCase("Chega mais perto, minha filha, que a minha vista anda curta.", Mood.Warm)]
        [TestCase("Se veio ajudar, seja bem-vinda.", Mood.Warm)]
        [TestCase("Se comeu e voltou, é minha amiga.", Mood.Warm)]
        public void AWarmWordIsWarmToHerToo(string sentence, Mood mood) => Assert.That(Tone.Of(sentence), Is.EqualTo(mood));

        /// <summary>Questions, names and prizes are drawn and compared as they are written (Conversation.Heard).</summary>
        [Test]
        public void WhatIsNotFittedHasNoChoice()
        {
            var raw = new List<string> { Story.Title, Story.LetterTitle, Story.EchoTitle, Story.MarenTitle, Story.AskAbout, Story.AskAgain };
            foreach (var who in Villagers.All)
            {
                raw.Add(who.Name);
                raw.Add(who.Role);
                raw.AddRange(Dialogues.Of(who.Id).Topics.Select(topic => topic.ask));
            }

            foreach (var quest in QuestCatalog.All)
            {
                raw.Add(quest.Name);
                raw.Add(quest.RewardText);
            }

            foreach (var text in raw) Assert.That(text.IndexOfAny(new[] { '{', '|', '}' }), Is.EqualTo(-1), text);
        }
    }
}
