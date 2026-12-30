using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.World.Village;
using Mark = Zeldexile.UI.HudInk.Mark;

namespace Zeldexile.UI
{
    /// <summary>
    /// Talking with the villagers: the line being said, the answers, the counter of a shop, a bed for the night, and the
    /// journal of what was asked (J). The rules live in <see cref="Conversation"/>; here they are drawn and answered.
    /// </summary>
    public sealed partial class GameHud
    {
        private const float TalkWidth = 432f;

        private VillageLife _village;
        private Conversation _talk;
        private GUIStyle _talkLine, _talkRow, _talkAmount, _nightText;
        private string _talkText, _talkSource;
        private int _talkLetters = -1, _talkPick, _shopTab, _journalPick;
        private float _talkSince;
        private Vector2 _shopScroll;
        private readonly List<MaterialDefinition> _forSale = new List<MaterialDefinition>();
        private readonly List<QuestDefinition> _requests = new List<QuestDefinition>();

        internal bool Talking => _screen == Screen.Talk;
        internal bool JournalOpen => _screen == Screen.Journal;
        private bool Asleep => _screen == Screen.Night;
        private float Veil => _village != null ? _village.Veil : 0f;

        private void WatchVillage()
        {
            var village = Gameplay.RegionWorld.Current != null ? Gameplay.RegionWorld.Current.Village : null;
            if (village == _village) return;
            if (_village != null) _village.Met -= OnMet;
            _village = village;
            if (_village != null) _village.Met += OnMet;
        }

        private void OnMet(Conversation talk)
        {
            _talk = talk;
            _talkPick = 0;
            _talkLetters = -1;
            _talkSource = null;
            _shopTab = 0;
            _shopScroll = Vector2.zero;
            _talkSince = Time.unscaledTime;
            Open(Screen.Talk);
        }

        /// <summary>True when the frame belongs to a conversation, to the journal or to a night's sleep.</summary>
        private bool TickTalk()
        {
            WatchVillage();
            if (_village == null) return false;
            if (_village.Sleeping != Asleep)
            {
                Open(_village.Sleeping ? Screen.Night : Screen.None);
                return true;
            }

            if (Asleep) return true;
            if (Talking)
            {
                if (_talk == null || _talk.Over) { Open(Screen.None); return true; }
                // Before the mirror the hero looks ahead, and not at who talks.
                if (Motor != null) Motor.RestAt = _talk.Place;
                if (Input.MenuPressed)
                {
                    if (_talk.Trading) _talk.CloseShop();
                    else if (_talk.Styling) _talk.Rise(false);
                    else _village.Leave();
                    return true;
                }
                AnswerWithKeys();
                return true;
            }

            if (Input.JournalPressed && (JournalOpen || _screen == Screen.None && !Input.GameplayBlocked))
            {
                if (JournalOpen) Open(Screen.None);
                else ShowJournal();
                return true;
            }
            return false;
        }

        internal void ShowJournal()
        {
            _requests.Clear();
            _requests.AddRange(_village.Quests.Started);
            _journalPick = 0;
            // Whatever is still to be done comes first.
            for (var i = _requests.Count - 1; i >= 0; i--)
                if (_village.Quests.StateOf(_requests[i]) != QuestState.Done) _journalPick = i;
            Open(Screen.Journal);
        }

        /// <summary>Captures: the selling side of the counter.</summary>
        internal void ShowSales() => _shopTab = 1;

        private void AnswerWithKeys()
        {
            var keys = Keyboard.current;
            // The press that started the conversation does not answer it.
            if (keys == null || Time.unscaledTime < _talkSince + 0.2f) return;
            if (_talk.Trading) return;
            if (_talk.Styling)
                HairShot.Circle((keys.dKey.isPressed || keys.rightArrowKey.isPressed ? 1f : 0f) - (keys.aKey.isPressed || keys.leftArrowKey.isPressed ? 1f : 0f), PlayerInputReader.PresentationDelta);
            var next = keys[PlayerInputReader.InteractKey].wasPressedThisFrame || keys.enterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame;
            if (!_talk.Complete || _talk.Choices.Count == 0)
            {
                if (next || Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) _talk.Hurry();
                return;
            }

            var count = _talk.Choices.Count;
            if (keys.sKey.wasPressedThisFrame || keys.downArrowKey.wasPressedThisFrame) _talkPick = (_talkPick + 1) % count;
            if (keys.wKey.wasPressedThisFrame || keys.upArrowKey.wasPressedThisFrame) _talkPick = (_talkPick + count - 1) % count;
            for (var i = 0; i < count && i < 9; i++)
                if (keys[UnityEngine.InputSystem.Key.Digit1 + i].wasPressedThisFrame) { Answer(i); return; }
            if (next) Answer(Mathf.Min(_talkPick, count - 1));
        }

        private void Answer(int i)
        {
            _talk.Choose(i);
            // Among hairstyles the mark stays on the one that was picked.
            _talkPick = _talk.Styling ? i : 0;
        }

        private void EnsureTalkStyles()
        {
            if (_talkLine != null) return;
            _talkLine = new GUIStyle(Letter(16, false, TextAnchor.UpperLeft)) { wordWrap = true };
            _talkRow = Letter(14);
            _talkAmount = Letter(14, true, TextAnchor.MiddleRight);
            _nightText = Letter(26, true, TextAnchor.MiddleCenter);
        }

        // ------------------------------------------------------------------------------------------------ the conversation

        private void DrawTalk()
        {
            if (_talk == null || _talk.Over) return;
            EnsureTalkStyles();
            var paint = Event.current.type == EventType.Repaint;
            var trading = _talk.Trading;
            var w = Mathf.Min(TalkWidth, _width * 0.46f);
            if (_talkSource != _talk.Line || _talkLetters != _talk.Letters)
            {
                // The whole line is laid out from the start, unseen, so no word jumps to the next row while it is typed.
                _talkSource = _talk.Line;
                _talkLetters = _talk.Letters;
                _talkText = _talkLetters >= _talkSource.Length ? _talkSource
                    : _talkSource.Substring(0, _talkLetters) + "<color=#00000000>" + _talkSource.Substring(_talkLetters) + "</color>";
            }

            _content.text = _talk.Line;
            var tall = trading ? 0f : Mathf.Ceil(_talkLine.CalcHeight(_content, w - 48f));
            var rows = _talk.Choices.Count;
            var h = trading ? Mathf.Min(_height - 60f, 430f) : 92f + Mathf.Max(64f, tall) + (rows > 0 ? 18f + rows * 34f : 26f) + (_talk.Styling ? 34f : 10f);
            // Stays where it is while the answers change: grows from its middle only when it must.
            var box = new Rect(_width - w - Margin, Mathf.Round(Mathf.Max(10f, (_height - h) * 0.5f)), w, h);
            GUI.BeginGroup(box);
            try
            {
                if (paint)
                {
                    _ink.Panel(new Rect(0f, 0f, w, h), true);
                    _ink.Badge(Mark.Seal, new Rect(20f, 17f, 46f, 46f), Color.white);
                    _ink.Badge(_talk.Who == null ? Mark.Moon : trading ? Mark.Sun : Mark.Leaf, new Rect(28f, 25f, 30f, 30f), Gold);
                    Text(new Rect(76f, 17f, w - 196f, 28f), trading ? _talk.Shop.Title : _talk.Name, _clock, Paper);
                    Text(new Rect(76f, 43f, w - 96f, 18f), _talk.Role, _body, Gold);
                    Rule(74f, w);
                }

                if (RestButton(new Rect(w - 112f, 20f, 92f, 27f), (trading || _talk.Styling ? "Voltar   " : "Sair   ") + Key + "Tab" + End, true, style: _key))
                {
                    if (trading) _talk.CloseShop();
                    else if (_talk.Styling) _talk.Rise(false);
                    else _village.Leave();
                    return;
                }

                if (trading) DrawCounter(w, h, paint);
                else
                {
                    if (paint) Text(new Rect(24f, 90f, w - 48f, tall + 4f), _talkText, _talkLine, Paper);
                    DrawAnswers(w, 92f + Mathf.Max(64f, tall) + 12f, paint);
                    if (paint && _talk.Styling) Text(new Rect(24f, h - 32f, w - 48f, 20f), Key + "A" + End + "  " + Key + "D" + End + "   ver de outro lado", _body, Muted);
                }
            }
            finally { GUI.EndGroup(); }
        }

        private void DrawAnswers(float w, float top, bool paint)
        {
            var ready = _talk.Complete;
            if (!ready && paint) Text(new Rect(0f, top - 2f, w - 24f, 18f), Key + "F" + End + "  continuar", _talkAmount, Muted);
            if (!ready) return;
            var mouse = Event.current.mousePosition;
            for (var i = 0; i < _talk.Choices.Count; i++)
            {
                var (label, _, main) = _talk.Choices[i];
                var row = new Rect(18f, top + i * 34f, w - 36f, 31f);
                var hover = row.Contains(mouse);
                if (hover && Event.current.type == EventType.MouseMove) _talkPick = i;
                if (paint)
                {
                    var on = hover || i == _talkPick;
                    Fill(row, on ? new Color32(31, 87, 89, 205) : new Color32(8, 26, 35, 150));
                    if (on) Fill(new Rect(row.x, row.y + 3f, 2f, row.height - 6f), main ? Gold : Mint);
                    Text(new Rect(row.x + 10f, row.y, 18f, row.height), (i + 1).ToString(), _key, Gold);
                    Text(new Rect(row.x + 34f, row.y, row.width - 40f, row.height), label,
                        Measure(label, _talkRow) > row.width - 42f ? _body : _talkRow, main ? Gold : _talk.Heard(label) ? Muted : Paper);
                }
                if (GUI.Button(row, GUIContent.none, GUIStyle.none)) { Answer(i); return; }
            }
        }

        // ------------------------------------------------------------------------------------------------ the counter

        private void DrawCounter(float w, float h, bool paint)
        {
            var shop = _talk.Shop;
            var sells = shop.Wares.Length > 0;
            if (!sells) _shopTab = 1;
            else if (!shop.Buys) _shopTab = 0;
            if (sells && shop.Buys)
            {
                var half = (w - 48f - 8f) * 0.5f;
                for (var i = 0; i < 2; i++)
                    if (RestButton(new Rect(24f + i * (half + 8f), 86f, half, 28f), i == 0 ? "Comprar" : "Vender", true, _shopTab == i) && _shopTab != i)
                    {
                        _shopTab = i;
                        _shopScroll = Vector2.zero;
                    }
            }
            else if (paint) Text(new Rect(24f, 86f, w - 48f, 28f), _shopTab == 0 ? "Comprar" : "Vender o que você juntou", _name, Gold);

            _forSale.Clear();
            if (_shopTab == 1)
                foreach (var pair in Character.Materials)
                    if (pair.Key.SellPrice > 0) _forSale.Add(pair.Key);
            var rows = _shopTab == 0 ? shop.Wares.Length : _forSale.Count;
            var view = new Rect(18f, 122f, w - 36f, h - 122f - 46f);
            const float stride = 46f;
            var inner = view.width - (rows * stride > view.height ? 17f : 0f);
            if (rows == 0 && paint) Text(view, "Sua bolsa não tem nada que se venda.\nFrutas, cogumelos e partes de monstro valem solares.", new GUIStyle(_talkLine) { alignment = TextAnchor.MiddleCenter }, Muted);
            _shopScroll = GUI.BeginScrollView(view, _shopScroll, new Rect(0f, 0f, inner, rows * stride));
            for (var i = 0; i < rows; i++)
            {
                var row = new Rect(0f, i * stride, inner, stride - 4f);
                if (row.yMax < _shopScroll.y || row.y > _shopScroll.y + view.height) continue;
                if (paint) Fill(row, new Color32(8, 26, 35, 150));
                if (_shopTab == 0) WareRow(row, shop.Wares[i], paint);
                else SaleRow(row, _forSale[i], paint);
            }
            GUI.EndScrollView();
            if (!paint) return;
            Fill(new Rect(23f, h - 42f, w - 46f, 1f), new Color32(225, 190, 126, 90));
            Text(new Rect(24f, h - 38f, w - 170f, 28f), _talk.Receipt ?? "", _body, Mint);
            Text(new Rect(w - 184f, h - 38f, 160f, 28f), $"{Character.Solares} solares", _talkAmount, Gold);
        }

        private void WareRow(Rect row, Ware ware, bool paint)
        {
            var owned = _talk.Owns(ware);
            var short_ = Character.Solares < ware.Price;
            if (paint)
            {
                Text(new Rect(row.x + 10f, row.y + 3f, row.width - 190f, 20f), ware.Name, _name, owned ? Muted : Paper);
                Text(new Rect(row.x + 10f, row.y + 21f, row.width - 190f, 17f), ware.Note, _body, Muted);
                Text(new Rect(row.xMax - 182f, row.y, 76f, row.height), ware.Price.ToString(), _talkAmount, short_ && !owned ? Hot : Gold);
            }
            if (RestButton(new Rect(row.xMax - 96f, row.y + 7f, 88f, 28f), owned ? "Já tem" : "Comprar", !owned && !short_, style: _key)) _talk.Buy(ware);
        }

        private void SaleRow(Rect row, MaterialDefinition material, bool paint)
        {
            var count = Character.Count(material);
            if (paint)
            {
                Text(new Rect(row.x + 10f, row.y + 3f, row.width - 190f, 20f), material.Name, _name, Paper);
                Text(new Rect(row.x + 10f, row.y + 21f, row.width - 190f, 17f), $"{count} na bolsa  ·  {_talk.Shop.PriceOf(material)} cada", _body, Muted);
            }
            if (RestButton(new Rect(row.xMax - 172f, row.y + 7f, 78f, 28f), "Vender 1", count > 0, style: _key)) _talk.Sell(material, 1);
            else if (RestButton(new Rect(row.xMax - 88f, row.y + 7f, 80f, 28f), "Todos", count > 1, style: _key)) _talk.Sell(material, count);
        }

        // ------------------------------------------------------------------------------------------------ the journal

        private void DrawJournal()
        {
            EnsureTalkStyles();
            const float w = 680f, h = 390f, list = 252f, stride = 46f;
            var paint = Event.current.type == EventType.Repaint;
            GUI.BeginGroup(new Rect((_width - w) * 0.5f, Mathf.Max(8f, (_height - h) * 0.5f), w, h));
            try
            {
                if (paint)
                {
                    _ink.Panel(new Rect(0f, 0f, w, h), true);
                    _ink.Badge(Mark.Seal, new Rect(22f, 18f, 46f, 46f), Color.white);
                    _ink.Badge(Mark.Leaf, new Rect(30f, 26f, 30f, 30f), Gold);
                    Text(new Rect(78f, 19f, 200f, 16f), "DIÁRIO", _caption, Gold);
                    Text(new Rect(78f, 34f, 260f, 28f), "O que me pediram", _clock, Paper);
                    Text(new Rect(w - 372f, 26f, 240f, 31f), $"{Character.Solares} solares   ·   {Character.Guizos} guizos", _talkAmount, Gold);
                }
                if (RestButton(new Rect(w - 118f, 26f, 94f, 31f), "Fechar   " + Key + "J" + End, true, style: _key))
                {
                    Open(Screen.None);
                    return;
                }
                if (paint) Rule(76f, w);
                if (_requests.Count == 0)
                {
                    if (paint) Text(new Rect(60f, 90f, w - 120f, h - 120f), "Ninguém pediu nada ainda.\nConverse com os moradores do vale: quem tem um losango dourado sobre a cabeça precisa de ajuda.",
                        new GUIStyle(_talkLine) { alignment = TextAnchor.MiddleCenter }, Muted);
                    return;
                }

                _journalPick = Mathf.Clamp(_journalPick, 0, _requests.Count - 1);
                var mouse = Event.current.mousePosition;
                var gap = Mathf.Min(stride, (h - 100f) / _requests.Count);
                for (var i = 0; i < _requests.Count; i++)
                {
                    var quest = _requests[i];
                    var state = _village.Quests.StateOf(quest);
                    var row = new Rect(20f, 88f + i * gap, list, gap - 4f);
                    if (paint)
                    {
                        var on = i == _journalPick;
                        Fill(row, on ? new Color32(39, 99, 94, 196) : row.Contains(mouse) ? new Color32(31, 87, 89, 170) : new Color32(8, 26, 35, 150));
                        if (on) Fill(new Rect(row.x, row.y + 3f, 2f, row.height - 6f), Mint);
                        var half = row.height * 0.5f;
                        Text(new Rect(row.x + 12f, row.y, list - 20f, half + 2f), quest.Name, _name, state == QuestState.Done ? Muted : Paper);
                        Text(new Rect(row.x + 12f, row.y + half - 1f, list - 20f, half), state == QuestState.Done ? "Cumprida" : state == QuestState.Ready ? "Pronta: volte a falar" : _village.Quests.Describe(quest),
                            _body, state == QuestState.Ready ? Mint : state == QuestState.Done ? Muted : Gold);
                    }
                    if (GUI.Button(row, GUIContent.none, GUIStyle.none)) _journalPick = i;
                }

                if (!paint) return;
                var pick = _requests[_journalPick];
                var at = _village.Quests.StateOf(pick);
                const float left = list + 44f, width = w - list - 68f;
                var giver = Villagers.Find(pick.Giver);
                Text(new Rect(left, 90f, width, 26f), pick.Name, _clock, Paper);
                Text(new Rect(left, 116f, width, 18f), $"Pedido de {giver.Name}, {giver.Role}", _body, Gold);
                var page = Heroes.Fit(pick.Journal);
                _content.text = page;
                var tall = _talkLine.CalcHeight(_content, width);
                Text(new Rect(left, 146f, width, tall + 4f), page, _talkLine, Paper);
                var y = 146f + tall + 18f;
                Fill(new Rect(left, y - 8f, width, 1f), new Color32(225, 190, 126, 90));
                Text(new Rect(left, y, width, 20f), at == QuestState.Done ? "Cumprida" : at == QuestState.Ready ? $"Pronta: volte a falar com {giver.Name}" : _village.Quests.Describe(pick), _name, at == QuestState.Active ? Gold : Mint);
                Text(new Rect(left, y + 24f, width, 20f), "Recompensa: " + pick.RewardText, _body, Muted);
            }
            finally { GUI.EndGroup(); }
        }

        // ------------------------------------------------------------------------------------------------ over the world

        /// <summary>A small gold diamond over whoever has a request the hero has not heard, or is waiting for him.</summary>
        private void DrawRequests()
        {
            if (_village == null || ViewCamera == null || Talking) return;
            foreach (var person in _village.People)
            {
                if (person.Dormant || person.IsSleeping || !person.Shown) continue;
                var quest = QuestCatalog.Of(person.Definition.Id);
                if (quest == null) continue;
                var state = _village.Quests.StateOf(quest);
                if (state != QuestState.Unknown && state != QuestState.Ready) continue;
                var distance = Vector3.Distance(person.transform.position, Character.transform.position);
                if (distance > 17f) continue;
                var p = ViewCamera.WorldToScreenPoint(person.Head.position + Vector3.up * 0.42f);
                if (p.z < 0.5f) continue;
                var ink = state == QuestState.Ready ? Mint : Gold;
                ink.a = Mathf.InverseLerp(17f, 12f, distance) * 0.92f;
                _ink.Badge(Mark.Diamond, new Rect(p.x / _scale - 6f, (UnityEngine.Screen.height - p.y) / _scale - 8f, 12f, 16f), ink);
            }
        }

        private void DrawNight()
        {
            var veil = Veil;
            if (veil <= 0f || Event.current.type != EventType.Repaint) return;
            EnsureTalkStyles();
            Fill(new Rect(0f, 0f, _width, _height), new Color(0.01f, 0.02f, 0.035f, veil));
            var ink = Gold;
            ink.a = Mathf.InverseLerp(0.75f, 1f, veil);
            if (ink.a > 0f) Text(new Rect(0f, _height * 0.5f - 24f, _width, 48f), $"{Mathf.FloorToInt(_village.WakeHour):00}:00", _nightText, ink);
        }
    }
}
