using UnityEngine;

namespace Zeldexile.UI
{
    /// <summary>The card shown while the hero reads a signpost, a note on a board or an echo: the whole text, for as long
    /// as it takes to read it. Walking away puts it down.</summary>
    public sealed partial class GameHud
    {
        private const float ReadingWidth = 540f;
        private const float ReadingReach = 7f;

        private GUIStyle _readingTitle, _readingText;
        private string _readingName, _readingBody;
        private float _readingSince, _readingUntil;
        private Vector3 _readingFrom;

        /// <summary>What is on the card now, or null.</summary>
        internal string Reading => _readingBody != null && Time.unscaledTime < _readingUntil ? _readingBody : null;

        private void OnTold(string title, string text)
        {
            // A second page follows on the same card, without fading in again.
            if (Reading == null) _readingSince = Time.unscaledTime;
            _readingName = title;
            _readingBody = text;
            _readingUntil = Time.unscaledTime + 2.6f + text.Length * 0.055f;
            _readingFrom = Character.transform.position;
        }

        private void DrawReading()
        {
            if (Reading == null) return;
            if ((Character.transform.position - _readingFrom).sqrMagnitude > ReadingReach * ReadingReach)
                _readingUntil = Mathf.Min(_readingUntil, Time.unscaledTime + 0.35f);
            _readingTitle ??= Letter(14, true, TextAnchor.MiddleCenter);
            _readingText ??= new GUIStyle(Letter(16, false, TextAnchor.UpperCenter)) { wordWrap = true };

            var alpha = Mathf.Clamp01(Mathf.Min((Time.unscaledTime - _readingSince) / 0.2f, (_readingUntil - Time.unscaledTime) / 0.35f));
            var width = Mathf.Min(ReadingWidth, _width - 2f * Margin);
            _content.text = _readingBody;
            var tall = Mathf.Ceil(_readingText.CalcHeight(_content, width - 64f));
            var card = new Rect((_width - width) * 0.5f, 62f, width, tall + 58f);
            _ink.Card(card, alpha);
            Text(new Rect(card.x, card.y + 13f, width, 20f), _readingName, _readingTitle, new Color(Gold.r, Gold.g, Gold.b, alpha));
            Text(new Rect(card.x + 32f, card.y + 37f, width - 64f, tall + 2f), _readingBody, _readingText, new Color(Paper.r, Paper.g, Paper.b, alpha));
        }
    }
}
