using UnityEngine;
using Zeldexile.Combat;

namespace Zeldexile.UI
{
    /// <summary>The great creature of the region: its life across the top of the screen while it fights, and its words.</summary>
    public sealed partial class GameHud
    {
        private float _bossShown, _bossTrail = 1f;
        private GUIStyle _bossWords;
        private BossMind _boss;

        /// <summary>The one that fights; with none fighting, the one whose bar still fades or who still has something to say.</summary>
        private BossMind GreatOne()
        {
            if (_boss != null && _boss.Fighting) return _boss;
            foreach (var creature in EnemyBrain.Active)
            {
                var mind = creature != null ? creature.Mind : null;
                if (mind == null || mind == _boss || !mind.Fighting && (_bossShown > 0.01f || mind.Saying == null || Time.time > mind.SayingUntil)) continue;
                _bossTrail = 1f;
                return mind;
            }

            return _boss;
        }

        private void DrawBoss()
        {
            var boss = _boss = GreatOne();
            if (boss == null || boss.Brain == null) return;
            var dt = Time.unscaledDeltaTime;
            _bossShown = Mathf.MoveTowards(_bossShown, boss.Fighting ? 1f : 0f, dt / 0.5f);
            var life = Mathf.Clamp01(boss.Brain.Health.Current / boss.Brain.Health.Max);
            // What a blow took stays lit for a moment.
            _bossTrail = life > _bossTrail ? life : Mathf.MoveTowards(_bossTrail, life, dt * 0.12f);
            const float top = 66f;
            var width = Mathf.Min(460f, _width * 0.44f);
            if (_bossShown > 0.01f)
            {
                StruckText(new Rect((_width - width) * 0.5f, top, width, 20f), boss.Title, _message, Fade(Paper));
                var bar = new Rect((_width - width) * 0.5f, top + 23f, width, 11f);
                Fill(bar, Fade(Dark));
                Fill(new Rect(bar.x + 1f, bar.y + 1f, (bar.width - 2f) * _bossTrail, bar.height - 2f), Fade(new Color(1f, 0.78f, 0.55f, 0.75f)));
                Fill(new Rect(bar.x + 1f, bar.y + 1f, (bar.width - 2f) * life, bar.height - 2f), Fade(new Color(0.80f, 0.13f, 0.11f)));
                Fill(new Rect(bar.x + 1f, bar.y + 1f, (bar.width - 2f) * life, 1f), Fade(new Color(1f, 0.56f, 0.46f)));
            }

            var now = Time.time;
            if (boss.Saying == null || now > boss.SayingUntil) return;
            var hero = Character.transform.position - boss.transform.position;
            if (hero.sqrMagnitude > 60f * 60f) return;
            _bossWords ??= new GUIStyle(_message) { wordWrap = true, fontStyle = FontStyle.BoldAndItalic };
            var alpha = Mathf.Clamp01((now - boss.SayingSince) / 0.25f) * Mathf.Clamp01((boss.SayingUntil - now) / 0.5f);
            var room = Mathf.Min(560f, _width - 2f * Margin);
            var tall = _bossWords.CalcHeight(new GUIContent(boss.Saying), room - 44f) + 18f;
            var card = new Rect((_width - room) * 0.5f, PromptTop - tall - 26f, room, tall);
            _ink.Card(card, 0.86f * alpha);
            Text(new Rect(card.x + 22f, card.y, card.width - 44f, card.height), boss.Saying, _bossWords, new Color(Gold.r, Gold.g, Gold.b, alpha));
        }

        private Color Fade(Color c) => new Color(c.r, c.g, c.b, c.a * _bossShown);
    }
}
