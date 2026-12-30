using System;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.World.Village
{
    /// <summary>
    /// What is being said on the screen and what the hero may answer: talk, trade, a request, a bed for the night. The HUD
    /// only draws it (GameHud.Talk).
    /// </summary>
    internal sealed class Conversation
    {
        private const float LettersPerSecond = 52f;

        /// <summary>Null in front of an empty bed.</summary>
        internal readonly VillagerActor Who;
        /// <summary>Where the hero looks while it lasts.</summary>
        internal Transform Place => Styling ? _ahead : _place;
        private readonly Transform _place;
        private Transform _ahead;
        internal string Name { get; }
        internal string Role { get; }
        internal string Line { get; private set; } = "";
        internal readonly List<(string label, Action act, bool main)> Choices = new List<(string, Action, bool)>();
        internal ShopDefinition Shop { get; }
        /// <summary>The counter is on the screen instead of the answers.</summary>
        internal bool Trading { get; private set; }
        internal string Receipt { get; private set; }
        internal bool Over { get; private set; }
        internal int Letters => Mathf.Min(Line.Length, (int)_letters);
        internal bool Complete => _letters >= Line.Length;

        private readonly VillageLife _life;
        private readonly PlayerCharacter _hero;
        private readonly DialogueDefinition _words;
        private readonly QuestDefinition _quest;
        private readonly HashSet<int> _asked = new HashSet<int>();
        private float _letters;
        private bool _parting, _askedMaren;
        private int _sentence = -1;
        private Mood? _mood;
        private float _partingFor;

        internal Conversation(VillageLife life, VillagerActor who, PlayerCharacter hero, float hour)
        {
            _life = life;
            _hero = hero;
            Who = who;
            _place = who.transform;
            Name = who.Definition.Name;
            Role = who.Definition.Role;
            _words = Dialogues.Of(who.Definition.Id);
            _quest = QuestCatalog.Of(who.Definition.Id);
            Shop = Trade.Of(who.Definition.Id);
            // While they greet each other the file comes from the disk.
            if (who.Definition.Id == Braider) foreach (var style in Hairstyles.Of(Heroes.Current)) Characters.KayaBody.Await(Characters.HeroModel.Current, style);
            Say(who.Met ? _words.GreetingAt(hour) : who.Forgot ? _words.Forgot : _words.Intro);
            who.Met = true;
            who.Forgot = false;
            Menu();
        }

        /// <summary>An empty bed: until when to sleep.</summary>
        internal Conversation(VillageLife life, RestSpot bed, PlayerCharacter hero, string house)
        {
            _life = life;
            _hero = hero;
            _place = bed.transform;
            Name = "Cama";
            Role = house;
            var price = Trade.BedPrice(bed.House);
            Say(bed.House == Zeldexile.Domain.Regions.Encampment.HeroBed ? "Sua cama está arrumada. Dormir até quando?"
                : price > 0 ? $"A cama está arrumada. Uma noite custa {price} solares." : "A cama está arrumada, e ninguém cobra por ela.");
            Hours(price, () => _life.Leave());
        }

        internal void Tick(float dt)
        {
            _letters += dt * LettersPerSecond;
            if (Who != null)
            {
                Who.Speech = Complete || Trading ? 0f : 1f;
                // Each sentence with its own face.
                var sentence = Tone.SentenceAt(Line, Letters);
                if (sentence != _sentence)
                {
                    _sentence = sentence;
                    Who.Feel(_mood ?? Tone.Of(Tone.Sentence(Line, sentence)), 2.6f);
                }
            }
            if (!_parting || !Complete) return;
            _partingFor += dt;
            if (_partingFor > 1.3f) _life.Leave();
        }

        internal void End()
        {
            Over = true;
            Styling = false;
            _hero.TryHair(null);
            HairShot.End();
            if (_ahead != null) UnityEngine.Object.Destroy(_ahead.gameObject);
            if (Who != null) Who.Speech = 0f;
        }

        /// <summary>Shows the whole line at once; after a goodbye, leaves.</summary>
        internal void Hurry()
        {
            if (!Complete) _letters = Line.Length;
            else if (_parting) _life.Leave();
        }

        internal void Choose(int i)
        {
            if (!Complete || i < 0 || i >= Choices.Count) return;
            Choices[i].act();
        }

        private void Say(string line, Mood? mood = null)
        {
            // Letters, sentences and faces are read from the line as this hero hears it.
            Line = Heroes.Fit(line);
            _mood = mood;
            _sentence = -1;
            _letters = 0f;
            if (Who != null) Who.Murmur();
        }

        private void Offer(string label, Action act, bool main = false) => Choices.Add((label, act, main));

        // ------------------------------------------------------------------------------------------------ answers

        private void Menu()
        {
            Choices.Clear();
            if (_quest != null)
                switch (_life.Quests.StateOf(_quest))
                {
                    case QuestState.Unknown: Offer("Precisa de alguma ajuda?", Ask, true); break;
                    case QuestState.Ready: Offer(_quest.Goal == QuestGoal.Bring ? "Trouxe o que você pediu." : "Fiz o que você pediu.", Deliver, true); break;
                    case QuestState.Active: Offer($"Sobre “{_quest.Name}”…", () => Say(_quest.Reminder)); break;
                    default: Offer($"Como ficou “{_quest.Name}”?", () => Say(_quest.After)); break;
                }
            // Who lost somebody asks everybody.
            var maren = _life.Quests.Knows(Story.Letter) ? Story.AnswerOf(Who.Definition.Id) : null;
            if (maren != null) Offer(_askedMaren || Who.Definition.Id == "jurema" && _life.Quests.Knows(Story.Jurema) ? Story.AskAgain : Story.AskAbout, () =>
            {
                _askedMaren = true;
                Say(maren, Mood.Sad);
                if (Who.Definition.Id == "jurema") _life.Quests.Witnessed(Story.Jurema);
                Menu();
            }, Who.Definition.Id == "jurema" && !_life.Quests.Knows(Story.Jurema));
            if (Shop != null && (Shop.Buys || Shop.Wares.Length > 0)) Offer("Quero fazer negócio.", OpenShop);
            if (Shop != null && Shop.Lodging != null)
            {
                var price = Trade.BedPrice(Shop.Lodging);
                Offer($"Uma cama para descansar ({price} solares).", () =>
                {
                    Say("Tem uma arrumada lá em cima. Até que horas?");
                    Choices.Clear();
                    Hours(price, () => { Say("Quando quiser. A cama não sai do lugar."); Menu(); });
                });
            }
            Services();
            for (var i = 0; i < _words.Topics.Length; i++)
            {
                var k = i;
                var (ask, answer) = _words.Topics[i];
                Offer(ask, () => { _asked.Add(k); Say(answer); });
            }
            Offer("Até logo.", Part);
        }

        /// <summary>This answer was already heard.</summary>
        internal bool Heard(string label)
        {
            if (_words == null) return false;
            if (label == Story.AskAgain) return true;
            for (var i = 0; i < _words.Topics.Length; i++) if (_words.Topics[i].ask == label) return _asked.Contains(i);
            return false;
        }

        private void Part()
        {
            Say(_words.Farewell);
            Choices.Clear();
            _parting = true;
        }

        private void Ask()
        {
            Say(_quest.Ask);
            Choices.Clear();
            Offer($"Pode contar comigo. ({_quest.RewardText})", () =>
            {
                _life.Quests.Accept(_quest);
                _hero.Announce("Missão nova: " + _quest.Name);
                Say(_quest.Accept, Mood.Joy);
                Menu();
            }, true);
            Offer("Agora não posso.", () => { Say("Sem pressa. Aqui o que mais tem é tempo."); Menu(); });
        }

        private void Deliver()
        {
            if (_quest.Goal == QuestGoal.Bring)
                foreach (var (id, count) in _quest.Needs)
                    if (_hero.Count(MaterialCatalog.Find(id)) < count) { Menu(); return; }
            if (!_life.Quests.Finish(_quest)) { Menu(); return; }
            if (_quest.Goal == QuestGoal.Bring)
                foreach (var (id, count) in _quest.Needs) _hero.TakeMaterial(MaterialCatalog.Find(id), count);
            if (_quest.Solares > 0) _hero.AddSolares(_quest.Solares);
            if (_quest.Arrows > 0) _hero.AddArrows(_quest.Arrows);
            if (_quest.Guizos > 0) _hero.AddGuizos(_quest.Guizos);
            if (_quest.RewardSet != null)
            {
                var reward = new ArmorPiece(_quest.RewardSet, _quest.RewardSlot);
                if (!_hero.GiveArmor(reward)) _hero.LeaveAhead(reward);
            }

            Say(_quest.Thanks, Mood.Joy);
            Menu();
        }

        // ------------------------------------------------------------------------------------------------ what only one of them does

        private void Services()
        {
            switch (Who.Definition.Id)
            {
                case "matinta": Offer($"Quero um gole do caldeirão ({Trade.PotionPrice} solares).", Potions); break;
                case "justino":
                    Offer("O senhor me dá um conselho?", () => Say(Story.CounselOf(_life.Quests.Knows)));
                    Offer("Posso descansar junto ao fogo?", () =>
                    {
                        Say("O fogo é de quem chega. Encoste aí, que eu fico acordado. Até que horas?");
                        Choices.Clear();
                        Hours(0, () => { Say("Então fique só pela conversa."); Menu(); });
                    });
                    break;
                case "jorge":
                    var price = 0;
                    foreach (var weapon in Worn()) price += Trade.MendPrice(weapon);
                    Offer(price > 0 ? $"Conserte as minhas armas ({price} solares)." : "Dê uma olhada nas minhas armas.", () => Mend(price));
                    break;
                case "cosme": Offer("Posso pegar uma fruta?", Fruit); break;
                case Braider: Offer("Quero mudar o cabelo.", Sit); break;
            }
        }

        private IEnumerable<WeaponInstance> Worn()
        {
            if (_hero.Weapon != null) yield return _hero.Weapon;
            if (_hero.OffHand != null) yield return _hero.OffHand;
            if (_hero.Bow != null) yield return _hero.Bow;
        }

        private void Mend(int price)
        {
            if (price <= 0)
            {
                var armed = false;
                foreach (var _ in Worn()) armed = true;
                Say(armed ? "Estão inteiras. Não gaste moeda à toa. Volte quando o fio cansar." : "Que armas? Mão vazia eu não conserto. Ache uma lâmina e volte.");
                return;
            }
            if (_hero.Solares < price) { Say($"Faltam {price - _hero.Solares} solares. Venda alguma coisa para a Carmem, na carroça. Ela paga bem.", Mood.Worry); return; }
            _hero.AddSolares(-price);
            foreach (var weapon in Worn()) if (Trade.MendPrice(weapon) > 0) weapon.Mend();
            _hero.Recalculate();
            _hero.Announce("Armas consertadas");
            Say("Pronto. Fio novo e cabo firme. Bata reto, e ela dura.", Mood.Warm);
            Menu();
        }

        private void Potions()
        {
            Say("Um gole só. O caldo empresta, não dá. Qual bicho você quer dentro de você?");
            Choices.Clear();
            foreach (var potion in Trade.Potions)
            {
                var (name, note, effect, seconds) = potion;
                Offer($"{name}: {note}, por {seconds / 60} min.", () =>
                {
                    if (_hero.Solares < Trade.PotionPrice) Say($"Faltam {Trade.PotionPrice - _hero.Solares} solares. Fiado eu só faço para defunto.", Mood.Stern);
                    else
                    {
                        _hero.AddSolares(-Trade.PotionPrice);
                        var dish = new CookedDish { Name = name, Kind = DishKind.Elixir, Effect = effect, Level = 1, DurationSeconds = seconds };
                        _hero.Food.Add(dish);
                        _hero.Eat(dish);
                        _hero.Announce($"{name}: {note}");
                        Say("De uma vez. Isso. Se a língua ficar verde, é normal. Se ficar azul, me procure.", Mood.Joy);
                    }
                    Menu();
                });
            }
            Offer("Melhor não.", () => { Say("Juízo também é poção. Só que ninguém compra."); Menu(); });
        }

        private void Fruit()
        {
            var day = _life.Today;
            if (_life.FruitDay == day) { Say("Já pegou a de hoje! Eu contei nos dedos! Amanhã tem mais."); return; }
            _life.FruitDay = day;
            var fruit = new[] { "banana", "laranja_vale", "maca", "melancia" };
            var one = MaterialCatalog.Find(fruit[((day % fruit.Length) + fruit.Length) % fruit.Length]);
            if (!_hero.AddMaterial(one, 1)) _hero.LeaveAhead(one);
            Say(one.Id == "melancia" ? "Toma um pedaço! Não é da Dona Redonda, é da prima dela!" : "Pega! Escolhi a mais bonita. A segunda mais bonita. A primeira eu comi.", Mood.Joy);
        }

        // ------------------------------------------------------------------------------------------------ the hair

        private const string Braider = "chiquinha";

        /// <summary>The hero stands by the mirror and the answers are hairstyles: each is seen on the head as it is picked.</summary>
        internal bool Styling { get; private set; }

        private void Sit()
        {
            if (!Hairstyles.HasChoice(Heroes.Current)) { Say("O seu ainda está curto, não dá uma volta no meu dedo. Deixe crescer, que eu já estou separando os cortes.", Mood.Warm); return; }
            if (!_life.AtTheMirror(Who)) { Say("Aqui, longe do espelho? Nem pensar. Me procure na tenda, que lá eu trabalho direito."); return; }
            Say("Venha para a luz, do lado do espelho. Fique à vontade, que eu não puxo.", Mood.Joy);
            Choices.Clear();
            _life.Blink(() =>
            {
                if (Over) return;
                _life.StandByTheMirror();
                _ahead = new GameObject("Diante do espelho").transform;
                _ahead.position = _hero.transform.position + _hero.transform.forward * 5f;
                Styling = true;
                HairShot.Begin(_life.View, _hero.transform);
                Styles();
            });
        }

        private void Styles()
        {
            Choices.Clear();
            foreach (var one in Hairstyles.Of(Heroes.Current))
            {
                var style = one;
                Offer(style.Name, () => { _hero.TryHair(style); Say(style.Done, Mood.Warm); Styles(); }, style == _hero.Hair);
            }
            Offer("Ficar assim.", () => Rise(true));
            Offer("Deixar como estava.", () => Rise(false));
        }

        /// <summary>Leaves the mirror, with the hair that is on the head or with the one the hero came with.</summary>
        internal void Rise(bool keep)
        {
            if (!Styling || _life.Blinking) return;
            var now = _hero.Hair;
            _hero.TryHair(null);
            var changed = keep && now != _hero.Hair;
            // Seen until the eyes are closed.
            _hero.TryHair(now);
            Choices.Clear();
            Say(changed ? "Ficou uma beleza. É seu, e não custa nada: quem anda por aí com cabelo meu já me paga." : "Então fica como veio. Cabelo bom também é o que a gente já tem.", changed ? Mood.Joy : Mood.Warm);
            _life.Blink(() =>
            {
                if (Over) return;
                _hero.TryHair(null);
                if (changed) _hero.Comb(now);
                Styling = false;
                HairShot.End();
                _life.StandByTheMirror(Who.transform);
                if (changed) _life.Kept();
                Menu();
            });
        }

        // ------------------------------------------------------------------------------------------------ the counter

        private void OpenShop()
        {
            Trading = true;
            Receipt = null;
            _letters = Line.Length;
        }

        internal void CloseShop()
        {
            Trading = false;
            Say(Receipt != null ? "Bom negócio! Mais alguma coisa?" : "Só olhando? Olhar não paga.");
            Receipt = null;
            Menu();
        }

        internal bool Owns(Ware ware)
        {
            if (!ware.IsArmor) return false;
            if (_hero.Worn(ware.Slot)?.Set == ware.Set) return true;
            foreach (var piece in _hero.Wardrobe) if (piece.Set == ware.Set && piece.Slot == ware.Slot) return true;
            return false;
        }

        internal bool Buy(Ware ware)
        {
            if (Owns(ware) || _hero.Solares < ware.Price) return false;
            if (ware.IsArmor && !_hero.HasRoom())
            {
                Receipt = "A mochila está cheia.";
                return false;
            }

            _hero.AddSolares(-ware.Price);
            if (ware.IsArmor) _hero.GiveArmor(new ArmorPiece(ware.Set, ware.Slot));
            else _hero.AddArrows(ware.Arrows);
            Receipt = $"Comprou: {ware.Name}.";
            if (Who != null)
            {
                Who.Murmur();
                Who.Feel(Mood.Joy, 2.2f);
            }
            return true;
        }

        internal bool Sell(MaterialDefinition material, int count)
        {
            if (!Shop.Buys || Shop.PriceOf(material) <= 0 || count <= 0 || !_hero.TakeMaterial(material, count)) return false;
            _hero.AddSolares(Shop.PriceOf(material) * count);
            Receipt = count == 1 ? $"Vendeu: {material.Name}." : $"Vendeu: {count} × {material.Name}.";
            if (Who != null) Who.Feel(Mood.Warm, 1.8f);
            return true;
        }

        // ------------------------------------------------------------------------------------------------ a night

        private void Hours(int price, Action later)
        {
            void Until(string label, float hour, bool main = false) => Offer(label, () =>
            {
                if (_hero.Solares < price) { Say($"Faltam {price - _hero.Solares} solares. Frutas e partes de monstro se vendem em qualquer balcão.", Mood.Worry); Choices.Clear(); Offer("Tudo bem.", later); return; }
                if (_life.Danger) { Say("Tem criatura brava aqui perto. Assim ninguém dorme.", Mood.Fear); Choices.Clear(); Offer("Tudo bem.", later); return; }
                if (price > 0) _hero.AddSolares(-price);
                _life.Leave();
                _life.Sleep(hour);
            }, main);
            Until("Até o amanhecer.", 6f, true);
            Until("Até o meio-dia.", 12f);
            Until("Até o anoitecer.", 19f);
            Offer("Agora não.", later);
        }
    }
}
