using System;
using System.Collections.Generic;

namespace Zeldexile.Domain
{
    public enum QuestGoal
    {
        /// <summary>Hand over materials.</summary>
        Bring,
        /// <summary>Defeat creatures of a kind.</summary>
        Defeat,
        /// <summary>See something with one's own eyes: a place, a bell, a wreck.</summary>
        Witness,
        /// <summary>Collect the little bells of Tico.</summary>
        Bells
    }

    public enum QuestState { Unknown, Active, Ready, Done }

    /// <summary>One request of a villager. People describe the place; the player marks the map (GDD).</summary>
    public sealed class QuestDefinition
    {
        public readonly string Id, Name, Giver;
        public readonly QuestGoal Goal;
        /// <summary>Materials to bring, the creature to defeat or the sight to witness.</summary>
        public readonly (string id, int count)[] Needs;
        public readonly string Ask, Accept, Reminder, Thanks, After, Journal;
        public readonly int Solares, Arrows, Guizos;
        public readonly ArmorSetDefinition RewardSet;
        public readonly ArmorSlot RewardSlot;

        public QuestDefinition(string id, string name, string giver, QuestGoal goal, (string, int)[] needs, string ask, string accept, string reminder,
            string thanks, string after, string journal, int solares, int arrows = 0, int guizos = 0, ArmorSetDefinition rewardSet = null, ArmorSlot rewardSlot = ArmorSlot.Head)
        {
            Id = id; Name = name; Giver = giver; Goal = goal; Needs = needs; Ask = ask; Accept = accept; Reminder = reminder; Thanks = thanks; After = after;
            Journal = journal; Solares = solares; Arrows = arrows; Guizos = guizos; RewardSet = rewardSet; RewardSlot = rewardSlot;
        }

        public int Total
        {
            get
            {
                var sum = 0;
                foreach (var n in Needs) sum += n.count;
                return sum;
            }
        }

        public string RewardText
        {
            get
            {
                var parts = new List<string>();
                if (Solares > 0) parts.Add($"{Solares} solares");
                if (Arrows > 0) parts.Add($"{Arrows} flechas");
                if (Guizos > 0) parts.Add(Guizos == 1 ? "1 guizo" : $"{Guizos} guizos");
                if (RewardSet != null) parts.Add(RewardSet.NameOf(RewardSlot));
                return string.Join(" e ", parts);
            }
        }
    }

    /// <summary>What was asked, what is done and what was already thanked for. Pure rules: the world only reports facts.</summary>
    public sealed class QuestLog
    {
        private readonly Dictionary<string, QuestState> _states = new Dictionary<string, QuestState>();
        private readonly Dictionary<string, int> _tally = new Dictionary<string, int>();
        /// <summary>Sights seen and bells found count even before anybody asks.</summary>
        private readonly HashSet<string> _seen = new HashSet<string>();
        private readonly Func<string, int> _carried;

        /// <summary>Raised when a quest starts, moves, becomes ready or ends.</summary>
        public event Action<QuestDefinition, QuestState> Moved;
        /// <summary>A sight seen for the first time, whether or not anybody asked for it.</summary>
        public event Action<string> Learned;

        /// <param name="carried">How many of a material the hero has.</param>
        public QuestLog(Func<string, int> carried) => _carried = carried;

        public IEnumerable<QuestDefinition> Started
        {
            get
            {
                foreach (var q in QuestCatalog.All) if (StateOf(q) != QuestState.Unknown) yield return q;
            }
        }

        public QuestState StateOf(QuestDefinition quest)
        {
            if (!_states.TryGetValue(quest.Id, out var state)) return QuestState.Unknown;
            if (state == QuestState.Done) return state;
            return Progress(quest) >= quest.Total ? QuestState.Ready : QuestState.Active;
        }

        public int Progress(QuestDefinition quest)
        {
            if (_states.TryGetValue(quest.Id, out var state) && state == QuestState.Done) return quest.Total;
            var sum = 0;
            foreach (var (id, count) in quest.Needs)
                switch (quest.Goal)
                {
                    case QuestGoal.Bring: sum += Math.Min(count, _carried(id)); break;
                    case QuestGoal.Witness: sum += _seen.Contains(id) ? 1 : 0; break;
                    case QuestGoal.Bells: sum += Math.Min(count, _tally.TryGetValue("guizos", out var bells) ? bells : 0); break;
                    default: sum += Math.Min(count, _tally.TryGetValue(quest.Id, out var done) ? done : 0); break;
                }
            return sum;
        }

        public bool Accept(QuestDefinition quest)
        {
            if (_states.ContainsKey(quest.Id)) return false;
            _states[quest.Id] = QuestState.Active;
            Moved?.Invoke(quest, StateOf(quest));
            return true;
        }

        /// <summary>Closes a finished quest. The caller hands over the goods and the reward.</summary>
        public bool Finish(QuestDefinition quest)
        {
            if (StateOf(quest) != QuestState.Ready) return false;
            _states[quest.Id] = QuestState.Done;
            Moved?.Invoke(quest, QuestState.Done);
            return true;
        }

        /// <summary>A creature fell.</summary>
        public void Defeated(string kind)
        {
            foreach (var quest in QuestCatalog.All)
            {
                if (quest.Goal != QuestGoal.Defeat || quest.Needs[0].id != kind || StateOf(quest) != QuestState.Active) continue;
                _tally[quest.Id] = (_tally.TryGetValue(quest.Id, out var n) ? n : 0) + 1;
                Moved?.Invoke(quest, StateOf(quest));
            }
        }

        /// <summary>The hero already saw this.</summary>
        public bool Knows(string sight) => _seen.Contains(sight);

        /// <summary>The hero saw something worth telling. True the first time.</summary>
        public bool Witnessed(string sight)
        {
            if (!_seen.Add(sight)) return false;
            foreach (var quest in QuestCatalog.All)
                if (quest.Goal == QuestGoal.Witness && quest.Needs[0].id == sight && _states.ContainsKey(quest.Id)) Moved?.Invoke(quest, StateOf(quest));
            Learned?.Invoke(sight);
            return true;
        }

        public void FoundBell()
        {
            _tally["guizos"] = (_tally.TryGetValue("guizos", out var n) ? n : 0) + 1;
            foreach (var quest in QuestCatalog.All)
                if (quest.Goal == QuestGoal.Bells && StateOf(quest) != QuestState.Unknown && StateOf(quest) != QuestState.Done) Moved?.Invoke(quest, StateOf(quest));
        }

        /// <summary>Everything asked, done and seen, for a saved journey.</summary>
        public SavedQuests Save()
        {
            var saved = new SavedQuests();
            foreach (var pair in _states) (pair.Value == QuestState.Done ? saved.done : saved.accepted).Add(pair.Key);
            saved.seen.AddRange(_seen);
            foreach (var pair in _tally) saved.tally.Add(new SavedCount(pair.Key, pair.Value));
            return saved;
        }

        /// <summary>Back to a saved journey, in silence: nothing was asked or finished just now.</summary>
        public void Restore(SavedQuests saved)
        {
            _states.Clear();
            _tally.Clear();
            _seen.Clear();
            foreach (var id in saved.accepted) if (QuestCatalog.Find(id) != null) _states[id] = QuestState.Active;
            foreach (var id in saved.done) if (QuestCatalog.Find(id) != null) _states[id] = QuestState.Done;
            foreach (var sight in saved.seen) _seen.Add(sight);
            foreach (var t in saved.tally) _tally[t.id] = Math.Max(0, t.count);
        }

        /// <summary>"Peras douradas 2/5 · Lenha 3/3" for the journal.</summary>
        public string Describe(QuestDefinition quest)
        {
            if (StateOf(quest) == QuestState.Done) return "Cumprida";
            var parts = new List<string>();
            switch (quest.Goal)
            {
                case QuestGoal.Bring:
                    foreach (var (id, count) in quest.Needs) parts.Add($"{MaterialCatalog.Find(id)?.Name ?? id} {Math.Min(count, _carried(id))}/{count}");
                    break;
                case QuestGoal.Defeat: parts.Add($"Derrotados {Progress(quest)}/{quest.Total}"); break;
                case QuestGoal.Bells: parts.Add($"Guizos {Progress(quest)}/{quest.Total}"); break;
                default: parts.Add(Progress(quest) > 0 ? "Já vi com meus olhos" : "Ainda não encontrei"); break;
            }

            if (StateOf(quest) == QuestState.Ready) parts.Add("voltar para " + Villagers.Find(quest.Giver).Name);
            return string.Join(" · ", parts);
        }
    }

    public static class QuestCatalog
    {
        public const string Goblin = "goblin", Bell = "sino_rachado", Wreck = "batelao";
        public const int VillageBells = 5;

        public static readonly IReadOnlyList<QuestDefinition> All = new[]
        {
            new QuestDefinition("guizos_do_tico", "Os guizos do Tico", "tico", QuestGoal.Bells, new[] { ("guizos", VillageBells) },
                "Psiu! Eu escondi cinco guizos por aqui e ninguém acha nunca. O povo esquece até que estava procurando! Você parece que não esquece. Quer brincar?",
                "Eba! Um eu deixei onde a água sobe de balde. Um, onde a palha espia a horta. Um, onde a Vó balança. Um, na feira, atrás do que a carroça trouxe. E um onde o trem de comer fica frio, nos fundos do Tacho.",
                "Água de balde, palha que espia, balanço da Vó, carroça da feira, fundos do Tacho. Escuta: eles tilintam quando você chega perto!",
                "Você achou TODOS! Ninguém nunca tinha achado todos! Fica com eles, e com este aqui, que era o meu melhor. Tem mais uns trezentos espalhados pelo mundo. Eu ando muito.",
                "Escondi mais. Não aqui: longe! Quando ouvir um tilintar onde não tem ninguém, sou eu que passei.",
                "Tico escondeu cinco guizos na Vila dos Pomareiros: no poço, no espantalho da roça, na varanda da Vó Jurema, junto da carroça da feira e nos fundos da Taberna do Tacho.",
                30, guizos: 1),
            new QuestDefinition("doce_de_pera", "Doce de tacho", "zefa", QuestGoal.Bring, new[] { ("pera_dourada", 5), ("lenha", 3) },
                "O tacho está limpo, o açúcar está pesado, e cadê as peras? Meu joelho não sobe mais em escada. Me traz cinco peras douradas e três paus de lenha que eu faço doce pra vila inteira.",
                "As pereiras ficam a leste da feira, no caminho do lago. Colha as do chão, que são as mais doces. Lenha tem em qualquer pé de árvore.",
                "Cinco peras douradas e três paus de lenha. O tacho não esquenta sozinho, viu?",
                "Olha que beleza de pera! Senta que já vai ferver. Toma aqui, e isso não é paga, é agradecimento: paga era se você pedisse antes.",
                "O doce ficou no ponto. No ponto de sempre, aliás. Tem dia que eu juro que já fiz esse mesmo tacho ontem.",
                "Dona Zefa quer cinco peras douradas e três paus de lenha para o doce. As pereiras ficam a leste da feira.",
                45),
            new QuestDefinition("fogo_no_morro", "Fogo no morro", "jurema", QuestGoal.Witness, new[] { (Bell, 1) },
                "Está vendo o morro a oeste, {meu filho|minha filha}? As Ruínas dos Sete Sinos. Tem fogo aceso lá de noite, e não fomos nós. Um sino caiu inteiro no pátio. Eu queria ouvir ele mais uma vez antes de esquecer que existia.",
                "Siga a estrada de lampiões para oeste da vila. Cuidado: goblin gosta de pedra velha. Ache o sino caído e toque. Eu vou escutar daqui.",
                "O sino está no pátio das ruínas, no morro a oeste. Não precisa ser forte. Precisa só tocar.",
                "Eu ouvi. Ouvi! Sete toques fechavam a noite, e os mortos podiam ir. Depois calaram os sinos, e ninguém mais foi embora. Você não está {escrito|escrita} na lua, está? Tem uma palavra pra isso. Está nesta tira aqui, com a minha letra: exzel. Quem ficou fora da conta.",
                "Exzel. Amarrei a palavra na laranjeira da varanda, pra eu não perder. Quando eu esquecer você, me mostra a tira.",
                "Vó Jurema pediu para tocar o sino caído no pátio das Ruínas dos Sete Sinos, no morro a oeste da vila.",
                60),
            new QuestDefinition("pinhas_do_bugio", "Ponta de pinha", "hideo", QuestGoal.Bring, new[] { ("pinha_araucaria", 4) },
                "Ha ha! {Freguês novo|Freguesa nova}! Escuta uma coisa: flecha boa leva resina de pinha na ponta. E quem tem pinha? O bugio! Ele joga na cabeça da gente. Me traz quatro pinhas de araucária que eu faço flecha pra você.",
                "Os bugios ruivos moram no bosque do oeste e na encosta norte. Quando roncar, abaixe a cabeça. Quando jogar, agradeça! Ha ha ha!",
                "Quatro pinhas de araucária. O bugio entrega de graça, é só ele não gostar de você.",
                "Perfeitas! Uma até tem marca de dente. Toma: vinte flechas, feitas ontem à noite. Ou anteontem. Aqui os dias são todos parecidos, ha ha!",
                "Com resina a ponta não solta. Meu pai me ensinou. Ou eu ensinei a ele? Ha ha ha!",
                "Seu Hideo troca quatro pinhas de araucária por flechas. Os bugios ruivos do bosque arremessam pinhas.",
                20, arrows: 20),
            new QuestDefinition("geleca_no_copo", "Geleca no copo", "damiao", QuestGoal.Bring, new[] { ("gota_de_geleca", 4) },
                "Boa. Senta. Tenho um problema: a goteira. Já tentei barro, cera e reza. O que segura mesmo é gota de geleca, que seca feito vidro. Quatro gotas resolvem o meu telhado.",
                "Na margem do rio e do lago, com sol alto. De noite elas viram água e somem. Se grudar em você, pule.",
                "Quatro gotas de geleca. Só aparecem de dia, na beira d'água.",
                "É isso mesmo. Cheira mal, mas segura. Fica com o dinheiro e com estas flechas que um caçador deixou no lugar da conta.",
                "Nem uma gota no salão desde então. Bom, na próxima lua a goteira volta. Tudo volta.",
                "Damião quer quatro gotas de geleca para o telhado da Taberna da Ponte. As gelecas aparecem de dia, na beira d'água.",
                45, arrows: 10),
            new QuestDefinition("estrada_limpa", "Estrada limpa", "bento", QuestGoal.Defeat, new[] { (Goblin, 5) },
                "Chegou a pé? Então viu. A estrada está tomada de goblin do mato. Minha tropa não passa, e sem tropa não tem sal, não tem pano, não tem notícia. Derrube cinco e eu lhe devo uma.",
                "Qualquer bando serve. Tem acampamento deles no bosque e perto das ruínas. De noite dormem, se a lua deixar.",
                "Cinco goblins. Não importa quais. Eles também não se lembram uns dos outros.",
                "Cinco! Já dá pra ouvir a estrada respirar. Estas botas vieram da serra e já me tiraram de muito atoleiro. Agora são suas.",
                "Eles vão voltar, claro. Na lua vermelha volta tudo. Mas uma semana de estrada é uma semana de estrada.",
                "Bento pediu para derrotar cinco Goblins do Mato, de qualquer bando, para a tropa voltar a passar.",
                40, rewardSet: ArmorCatalog.Basic, rewardSlot: ArmorSlot.Feet),
            new QuestDefinition("barca_do_fundo", "A barca do fundo", "raimundo", QuestGoal.Witness, new[] { (Wreck, 1) },
                "O lago guarda tudo o que a gente esquece. O meu batelão, por exemplo. Afundou carregado, defronte do trapiche, a nordeste. Eu queria saber se ainda está inteiro. Meu fôlego já não desce tanto.",
                "Nade do trapiche para nordeste, até a água ficar escura, e mergulhe. Leve o fôlego cheio. E não brigue com o pirarucu: ele só quer passar.",
                "Do trapiche, para nordeste, no fundo. É um barco grande de madeira. Você vai saber.",
                "Inteiro? Com peixe morando dentro? Então ele não afundou: mudou de serviço. Obrigado, {moço|moça}. Toma. Era o frete daquela viagem.",
                "Barco parado também navega, sabia? É a água que passa.",
                "Mestre Raimundo quer saber se o batelão dele ainda está inteiro no fundo do lago, a nordeste do trapiche.",
                70),
            new QuestDefinition("carga_perdida", "Carga perdida", "halina", QuestGoal.Bring, new[] { ("laranja_vale", 8) },
                "Você vem da estrada do leste? Perdi uma carroça lá, com roda e tudo, e as laranjas todas no mato. A carroça eu refaço. As laranjas eu prometi pra feira. Me consegue oito?",
                "A carroça virou na estrada do leste, passando a ravina. Se não achar todas lá, qualquer laranjeira serve. Eu não conto pra ninguém.",
                "Oito laranjas do vale. A carroça quebrada está na estrada do leste.",
                "Oito! E nem estão machucadas. Aqui elas nunca passam do ponto, já reparou? Minha avó dizia que laranja que não apodrece também não vira árvore.",
                "A feira agradeceu. Eu ainda quero ver uma laranja estragar. Uma só.",
                "Halina prometeu laranjas para a feira. Ela perdeu uma carroça na estrada do leste; servem oito laranjas de qualquer lugar.",
                50, arrows: 5),
            new QuestDefinition("caldo_da_lua_mansa", "Caldo da lua mansa", "matinta", QuestGoal.Bring, new[] { ("gota_de_geleca", 3), ("ourico_castanha", 2) },
                "Você tem cheiro de sal e de caminho. Serve. O meu caldo está sem corpo e sem espinho. Traga três gotas de geleca e dois ouriços de castanha, e eu lhe devo um favor. Favor de feiticeira vale mais que ouro.",
                "Geleca aparece de dia, na beira d'água. O ouriço vem com os goblins do mato, que usam aquilo na ponta da arma. Mexa com cuidado.",
                "Três gotas de geleca e dois ouriços de castanha. A panela espera. Eu, nem tanto.",
                "Agora sim, ele borbulha do jeito certo. Cheire. Não, não cheire. Tome: é o que uma viagem merece no começo.",
                "O caldo da lua mansa segura o sonho de quem dorme. Repare: neste pouso ninguém acorda gritando.",
                "Matinta quer três gotas de geleca, que aparecem de dia na beira d'água, e dois ouriços de castanha, dos goblins do mato.",
                45, arrows: 5),
            new QuestDefinition("lenha_da_noite", "Lenha da noite", "justino", QuestGoal.Bring, new[] { ("lenha", 5) },
                "A noite aqui é longa, {meu filho|minha filha}, e fogo que apaga deixa história pela metade. Os meus joelhos já carregaram o que tinham de carregar. Você me traz cinco paus de lenha?",
                "Tem galho caído perto de qualquer árvore. Pegue só o que a árvore soltou. O que ela ainda segura é dela.",
                "Cinco paus de lenha, sem pressa. Quem corre com lenha tropeça.",
                "Boa lenha. Seca, leve. O meu avô dizia que quem alimenta o fogo dos outros nunca passa frio. Tome, foi o que juntei. E senta: esta noite a história vai até o fim.",
                "O fogo está bem servido. Enquanto ele arder, os meus mais velhos têm onde sentar.",
                "Pai Justino pediu cinco paus de lenha para o fogo do acampamento atravessar a noite.",
                30, arrows: 5),
            new QuestDefinition("penas_do_leque", "Penas para o leque", "carmem", QuestGoal.Bring, new[] { ("pena_de_flamirubu", 4) },
                "Olhe para este leque. Lindo, não é? Pois eu quero outro, de pena cor-de-rosa. Quatro penas de flamirubu. O bicho é feio de cara, mas se veste melhor que muita gente.",
                "Eles andam em bando nas margens, só de dia. Bicam sem pedir licença. Eu, no seu lugar, pediria menos ainda.",
                "Quatro penas de flamirubu, meu bem. Inteiras. Eu reparo.",
                "Ah, que cor! Você tem olho bom, sabia? Pago o combinado e mais um sorriso. O sorriso é de graça. Hoje.",
                "O leque novo está quase pronto. Vou abanar o vale inteiro.",
                "Carmem quer quatro penas de flamirubu para um leque novo. As aves ficam nas margens, só de dia.",
                70),
            new QuestDefinition("ferro_que_lembra", "Ferro que lembra", "jorge", QuestGoal.Bring, new[] { ("lasca_ferrugem", 2), ("lenha", 3) },
                "Você bate torto, mas bate com vontade. Isso se conserta. Preciso de ferrugem lunar, duas lascas, e de três paus de lenha para o carvão. Ferro que a lua mordeu fica mais duro, se a mão não tremer.",
                "Goblin forte carrega lasca no corpo. Procure os maiores do bando. E não vá sem descansar antes.",
                "Duas lascas de ferrugem lunar e três de lenha. A forja não espera. Eu espero.",
                "Bom material. Ouça o som. Limpo. Estas luvas são suas. Quem luta com a mão protegida segura a espada até o fim.",
                "A lasca virou fio. A espada em que ela mora já tem nome. Um dia eu conto.",
                "Jorge precisa de duas lascas de ferrugem lunar, que os goblins mais fortes carregam, e de três paus de lenha.",
                30, rewardSet: ArmorCatalog.Basic, rewardSlot: ArmorSlot.Hands),
            new QuestDefinition("cesta_do_cosme", "A cesta do Cosme", "cosme", QuestGoal.Bring, new[] { ("laranja_vale", 3), ("pera_dourada", 3) },
                "Oi! Eu estava contando as frutas e comi a conta! Agora falta laranja e falta pera. Três de cada! Se o Pai Justino perguntar, foi um passarinho.",
                "Eba! A laranja mora perto da vila, e a pera mora do lado da feira. Eu ia junto, mas estou vigiando.",
                "Três laranjas e três peras! Eu não comi mais nenhuma. Só uma. Duas.",
                "Ficou cheinha! Toma, eu achei isso no rio, é brilhante. E toma este sininho também: o Tico, lá da vila, deixou cair, e disse que podia ficar com quem ajuda!",
                "A cesta está cheia. Eu só olho. Olhar não gasta!",
                "Cosme comeu parte das frutas que devia vigiar. Quer três laranjas do vale e três peras douradas para completar a cesta.",
                20, guizos: 1)
        };

        public static QuestDefinition Of(string villager)
        {
            foreach (var q in All) if (q.Giver == villager) return q;
            return null;
        }

        public static QuestDefinition Find(string id)
        {
            foreach (var q in All) if (q.Id == id) return q;
            return null;
        }
    }
}
