using System;
using UnityEngine;
using Zeldexile.Domain;
using Random = UnityEngine.Random;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The face of a villager: seven shapes of the mesh (jaw, smile, sadness, pout, each brow, frown) and the eyes drawn by
    /// the shader. At rest the mouth is shut and the corners only hint at the temper; moods come, are held for a moment and
    /// fade; lines are spoken syllable by syllable; the eyes jump from place to place, blink and lead the head. The numbers
    /// of each body come from Tools/Moradores/mor_rosto_vivo.py.
    /// </summary>
    internal sealed class VillagerFace
    {
#pragma warning disable 0649
        [Serializable]
        private sealed class Card
        {
            public float[] eyeL, eyeR, eyeSize, iris, lid, lash, mouth, gap;
            public float irisRadius, open, smile;
        }
#pragma warning restore 0649

        private struct Pose
        {
            /// <summary>-1 the corners hang, 0 rest, 1 the widest smile.</summary>
            internal float Corner, Open, Pout, BrowL, BrowR, Frown, Upper, Lower;

            internal static Pose Mix(in Pose a, in Pose b, float t) => new Pose
            {
                Corner = Mathf.Lerp(a.Corner, b.Corner, t), Open = Mathf.Lerp(a.Open, b.Open, t), Pout = Mathf.Lerp(a.Pout, b.Pout, t), BrowL = Mathf.Lerp(a.BrowL, b.BrowL, t),
                BrowR = Mathf.Lerp(a.BrowR, b.BrowR, t), Frown = Mathf.Lerp(a.Frown, b.Frown, t), Upper = Mathf.Lerp(a.Upper, b.Upper, t), Lower = Mathf.Lerp(a.Lower, b.Lower, t)
            };
        }

        private const int Jaw = 0, Smile = 1, Sad = 2, Pout = 3, BrowL = 4, BrowR = 5, Frown = 6, Shapes = 7;

        // How far the jaw falls and the lips close in for a, e, i, o, u; below zero they stretch.
        private static readonly Vector2[] Vowels = { new Vector2(0.62f, 0f), new Vector2(0.42f, -0.12f), new Vector2(0.24f, -0.22f), new Vector2(0.46f, 0.55f), new Vector2(0.22f, 0.85f) };

        private static readonly int BlinkId = Shader.PropertyToID("_Blink"), LidId = Shader.PropertyToID("_Lid"), EyeLId = Shader.PropertyToID("_EyeL"), EyeRId = Shader.PropertyToID("_EyeR"),
            IrisId = Shader.PropertyToID("_Iris"), LashId = Shader.PropertyToID("_Lash"), LookId = Shader.PropertyToID("_Look"), LidsId = Shader.PropertyToID("_Lids"), MouthId = Shader.PropertyToID("_Mouth");

        /// <summary>Works even when no camera sees it (tests).</summary>
        internal static bool Always;

        /// <summary>0..1 how open the mouth is, -1..1 how far the corners are from rest, 0..1 how shut the eyes are.</summary>
        internal float Open => _now.Open;
        internal float Corner => _now.Corner;
        internal float Shut { get; private set; }
        internal float Brows => (_now.BrowL + _now.BrowR) * 0.5f;
        /// <summary>Degrees to the right and up.</summary>
        internal Vector2 Eyes => _eyes;
        internal Mood Showing => _held ?? (_moodFor > 0f ? _mood : Mood.Calm);
        internal bool Ready { get; }

        private readonly SkinnedMeshRenderer _skin;
        private readonly Material _paint;
        private readonly float[] _sent = new float[Shapes];
        private readonly float _cheer, _tempo, _rest, _high, _sculpted, _reachX, _reachY, _ball, _opening, _seed;
        private readonly Vector4 _mouth;
        private Pose _now;
        private Mood _mood, _duty;
        private Mood? _held;
        private float _moodFor, _dutyBy, _next, _blink = -1f, _nextBlink, _syllable, _length = 0.15f, _loud, _stress, _hold, _far;
        private Vector2 _vowel, _eyes, _aim;
        private bool _pause;

        internal VillagerFace(SkinnedMeshRenderer skin, Material paint, string card, float cheer, float voice)
        {
            _skin = skin;
            _paint = paint;
            _cheer = cheer;
            _tempo = Mathf.Sqrt(Mathf.Clamp(voice, 0.6f, 1.7f));
            _seed = Random.value * 90f;
            _nextBlink = Random.Range(0.5f, 4f);
            _next = Random.Range(2f, 7f);
            if (card == null || skin == null || skin.sharedMesh.blendShapeCount < Shapes) return;
            var c = JsonUtility.FromJson<Card>(card);
            _paint.SetVector(EyeLId, new Vector4(c.eyeL[0], c.eyeL[1], c.eyeSize[0], c.eyeSize[1]));
            _paint.SetVector(EyeRId, new Vector4(c.eyeR[0], c.eyeR[1], c.eyeSize[0], c.eyeSize[1]));
            _paint.SetVector(IrisId, new Vector4(c.iris[0], c.iris[1], c.iris[2], c.irisRadius));
            _paint.SetVector(LashId, new Vector4(c.lash[0], 0f, c.gap[0], c.gap[1]));
            _paint.SetColor(LidId, new Color(c.lid[0], c.lid[1], c.lid[2]));
            _mouth = new Vector4(c.mouth[0], c.mouth[1], 0f, 0f);
            _opening = c.open;
            // Some were sculpted smiling: at rest the corners come down to what the temper asks for (millimetres).
            _sculpted = Mathf.Max(0f, c.smile);
            _rest = 0.30f * _sculpted + 0.8f + 1.8f * cheer;
            _high = Mathf.Clamp(_sculpted + 4.5f, 5f, 13f);
            _ball = c.eyeSize[0] * 1.15f;
            _reachX = Mathf.Max(0.01f, c.eyeSize[0] - c.irisRadius * 0.55f);
            _reachY = c.eyeSize[1] * 0.42f;
            Ready = true;
        }

        /// <summary>A mood that passes.</summary>
        internal void Feel(Mood mood, float seconds)
        {
            _mood = mood;
            _moodFor = seconds;
            _next = Mathf.Max(_next, seconds + 1.5f);
        }

        /// <summary>What the work of the moment does to the face while nothing else happens.</summary>
        internal void Work(Mood duty, float by)
        {
            _duty = duty;
            _dutyBy = by;
        }

        /// <summary>Keeps one mood, without blinks nor whims, for the captures; null lets go.</summary>
        internal void Hold(Mood? mood) => _held = mood;

        /// <summary>
        /// One frame. "aim" is where the eyes should point, in degrees from the face (right, up); "sure" when there is
        /// somebody to look at, otherwise it only draws a glance now and then.
        /// </summary>
        internal void Tick(float dt, bool asleep, float talk, Vector2? aim, bool sure)
        {
            if (!Ready) return;
            // From far away only sleep shows.
            if (!Always && !_skin.isVisible)
            {
                _far += dt;
                if (_far > 0.5f) { _moodFor -= dt; if (!Mathf.Approximately(Shut, asleep ? 1f : 0f)) Lids(asleep ? 1f : 0f, 0f); return; }
            }
            else _far = 0f;

            var still = _held.HasValue;
            _moodFor -= dt;
            if (!still && !asleep && _moodFor <= 0f && talk <= 0f) Whims(dt);

            var goal = new Pose { Upper = 0.05f, Corner = Drift(0f) * 0.10f, BrowL = Mathf.Max(0f, Drift(17f)) * 0.14f, BrowR = Mathf.Max(0f, Drift(17f)) * 0.14f };
            if (_dutyBy > 0f) goal = Pose.Mix(goal, Of(_duty), _dutyBy);
            var moved = still || _moodFor > 0f;
            if (moved) goal = Pose.Mix(goal, Of(still ? _held.Value : _mood), 1f);
            if (asleep) goal = new Pose { Upper = 1f, Open = 0.05f + 0.05f * Mathf.Sin(Time.time * 1.6f + _seed) };
            Speak(dt, asleep ? 0f : talk, ref goal);
            Follow(ref _now, goal, dt, moved ? 9f : 3.2f, talk > 0f ? 24f : 9f);
            Look(dt, asleep, aim, sure && !still, still);
            var lid = Mathf.Clamp01(_now.Upper + Mathf.Max(0f, -_eyes.y) * 0.022f - Mathf.Max(0f, _eyes.y) * 0.004f);
            Lids(Mathf.Max(lid, asleep || still ? 0f : Blink(dt)), _now.Lower);
            Shape();
        }

        private float Drift(float at) => Mathf.PerlinNoise(_seed + at, Time.time * 0.21f) * 2f - 1f;

        // ------------------------------------------------------------------------------------------------ moods

        private Pose Of(Mood mood)
        {
            var beat = Mathf.Abs(Mathf.Sin(Time.time * 13f + _seed));
            switch (mood)
            {
                case Mood.Warm: return new Pose { Corner = 0.42f, BrowL = 0.16f, BrowR = 0.16f, Lower = 0.10f, Upper = 0.06f };
                // The teeth show for a moment, then the smile stays with the lips shut.
                case Mood.Joy: return new Pose { Corner = 0.88f, BrowL = 0.42f, BrowR = 0.42f, Lower = 0.24f, Upper = 0.05f, Open = _held.HasValue || _moodFor > 0.9f ? 0.24f : 0f };
                case Mood.Laugh: return new Pose { Corner = 1f, BrowL = 0.55f, BrowR = 0.55f, Lower = 0.46f, Upper = _cheer > 0.7f ? 1f : 0.45f, Open = 0.34f + 0.20f * beat };
                case Mood.Sad: return new Pose { Corner = -0.85f, BrowL = 0.42f, BrowR = 0.42f, Frown = 0.45f, Upper = 0.30f };
                case Mood.Worry: return new Pose { Corner = -0.40f, BrowL = 0.52f, BrowR = 0.52f, Frown = 0.70f, Upper = 0.04f };
                case Mood.Fear: return new Pose { Corner = -0.55f, BrowL = 1f, BrowR = 1f, Frown = 0.45f, Open = 0.26f };
                case Mood.Surprise: return new Pose { BrowL = 0.95f, BrowR = 0.95f, Open = _held.HasValue || _moodFor > 0.6f ? 0.30f : 0.08f, Pout = 0.35f };
                case Mood.Think: return new Pose { Corner = -0.12f, BrowL = _seed > 45f ? 0.75f : 0.05f, BrowR = _seed > 45f ? 0.05f : 0.75f, Frown = 0.20f, Pout = 0.28f, Upper = 0.12f };
                case Mood.Stern: return new Pose { Corner = -0.35f, Frown = 1f, Upper = 0.24f, Lower = 0.10f, Pout = 0.10f };
                case Mood.Strain: return new Pose { Corner = -0.10f, Frown = 0.45f, Upper = 0.20f, Lower = 0.08f, Pout = 0.12f };
                default: return new Pose { Upper = 0.05f };
            }
        }

        // Now and then something crosses the mind.
        private void Whims(float dt)
        {
            _next -= dt;
            if (_next > 0f) return;
            _next = Random.Range(4.5f, 11f);
            var dice = Random.value;
            if (dice < 0.34f + 0.30f * _cheer) Feel(Mood.Warm, Random.Range(1.4f, 3.2f));
            else if (dice < 0.62f + 0.14f * _cheer) Feel(Mood.Think, Random.Range(1.2f, 2.6f));
            else if (dice < 0.78f) Feel(_cheer < 0f ? Mood.Stern : Mood.Worry, Random.Range(0.9f, 1.8f));
            else if (dice > 1f - 0.10f * Mathf.Max(0f, _cheer)) Feel(Mood.Joy, 1.8f);
        }

        private static void Follow(ref Pose now, in Pose goal, float dt, float pace, float jaw)
        {
            float k = 1f - Mathf.Exp(-pace * dt), j = 1f - Mathf.Exp(-jaw * dt);
            var next = Pose.Mix(now, goal, k);
            next.Open = Mathf.Lerp(now.Open, goal.Open, j);
            next.Pout = Mathf.Lerp(now.Pout, goal.Pout, j * 0.7f);
            now = next;
        }

        // ------------------------------------------------------------------------------------------------ speech

        private void Speak(float dt, float talk, ref Pose goal)
        {
            if (talk <= 0f) { _syllable = 0f; return; }
            _syllable -= dt;
            if (_syllable <= 0f)
            {
                _pause = !_pause && Random.value < 0.13f;
                _length = (_pause ? Random.Range(0.14f, 0.26f) : Random.Range(0.125f, 0.195f)) / _tempo;
                _syllable = _length;
                _vowel = Vowels[Random.Range(0, Vowels.Length)];
                _loud = Random.Range(0.62f, 1f);
                _stress = Random.value < 0.22f ? Random.Range(0.25f, 0.55f) : _stress * 0.55f;
            }

            var wave = _pause ? 0f : Mathf.Sin(Mathf.PI * Mathf.Clamp01(1f - _syllable / _length));
            goal.Open = Mathf.Clamp01(goal.Open * 0.35f + talk * _loud * _vowel.x * wave * 1.25f);
            goal.Pout = Mathf.Clamp(goal.Pout * 0.4f + talk * _vowel.y * 0.8f, 0f, 1f);
            goal.Corner = Mathf.Clamp(goal.Corner * 0.85f + Mathf.Max(0f, -_vowel.y) * 0.8f, -1f, 1f);
            goal.BrowL = Mathf.Clamp01(goal.BrowL + _stress);
            goal.BrowR = Mathf.Clamp01(goal.BrowR + _stress);
        }

        // ------------------------------------------------------------------------------------------------ eyes

        private float Blink(float dt)
        {
            _nextBlink -= dt;
            if (_nextBlink <= 0f)
            {
                _blink = 0f;
                _nextBlink = Random.value < 0.14f ? 0.30f : Random.Range(2.0f, 6.2f);
            }
            if (_blink < 0f) return 0f;
            _blink += dt;
            // Down in 70 ms, up in 150.
            if (_blink > 0.25f) { _blink = -1f; return 0f; }
            return _blink < 0.07f ? Mathf.SmoothStep(0f, 1f, _blink / 0.07f) : _blink < 0.10f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (_blink - 0.10f) / 0.15f);
        }

        private void Look(float dt, bool asleep, Vector2? aim, bool sure, bool still)
        {
            _hold -= dt;
            if (still) _aim = Showing == Mood.Think ? new Vector2(14f, 7f) : Showing == Mood.Strain ? new Vector2(0f, -10f) : Vector2.zero;
            else if (asleep) _aim = Vector2.zero;
            else if (sure && aim.HasValue)
            {
                if (_hold <= 0f)
                {
                    // Holds the look, aside for a moment when searching for a word.
                    var away = Showing == Mood.Think ? Random.value < 0.55f : Random.value < 0.10f;
                    _wander = away ? new Vector2(Random.Range(9f, 17f) * (_seed > 45f ? 1f : -1f), Random.Range(3f, 9f)) : Random.insideUnitCircle * 1.6f;
                    _hold = away ? Random.Range(0.4f, 1.0f) : Random.Range(0.7f, 2.2f);
                }
                _aim = aim.Value + _wander;
            }
            else if (_hold <= 0f)
            {
                var glance = aim.HasValue && Random.value < 0.45f;
                var down = _dutyBy > 0f && _duty == Mood.Strain ? -9f : 0f;
                _aim = glance ? aim.Value : new Vector2(Random.Range(-17f, 17f) * Random.value, down + Random.Range(-5f, 5f));
                _hold = Random.Range(0.5f, 3.0f);
            }

            var to = new Vector2(Mathf.Clamp(_aim.x, -27f, 27f), Mathf.Clamp(_aim.y, -16f, 13f));
            // A long jump of the eyes brings a blink along.
            if ((to - _eyes).sqrMagnitude > 200f && _blink < 0f && _nextBlink > 0.4f && Random.value < 4f * dt) _nextBlink = 0f;
            _eyes = Vector2.MoveTowards(_eyes, to, 380f * dt);
        }

        private Vector2 _wander;

        // ------------------------------------------------------------------------------------------------ out

        private void Lids(float upper, float lower)
        {
            Shut = upper;
            // The face is drawn from the front: what is right for the person is left on it.
            var x = Mathf.Clamp(-Mathf.Sin(_eyes.x * Mathf.Deg2Rad) * _ball, -_reachX, _reachX);
            var y = Mathf.Clamp(Mathf.Sin(_eyes.y * Mathf.Deg2Rad) * _ball, -_reachY, _reachY);
            _paint.SetVector(LookId, new Vector4(x, y, 0f, 0f));
            _paint.SetVector(LidsId, new Vector4(upper, upper, lower, lower));
            _paint.SetFloat(BlinkId, upper > 0.75f ? 1f : 0f);
        }

        private void Shape()
        {
            var height = _now.Corner >= 0f ? Mathf.Lerp(_rest, _high, _now.Corner) : Mathf.Lerp(_rest, -2.5f, -_now.Corner);
            var off = height - _sculpted;
            Send(Jaw, _now.Open);
            Send(Smile, Mathf.Max(0f, off) / 5.2f);
            Send(Sad, Mathf.Max(0f, -off) / (4.2f + 0.62f * _sculpted));
            Send(Pout, _now.Pout);
            Send(BrowL, _now.BrowL);
            Send(BrowR, _now.BrowR);
            Send(Frown, _now.Frown);
            var mouth = _mouth;
            mouth.z = _opening * _now.Open;
            _paint.SetVector(MouthId, mouth);
        }

        private void Send(int shape, float weight)
        {
            weight = Mathf.Clamp01(weight) * 100f;
            if (Mathf.Abs(weight - _sent[shape]) < 0.25f) return;
            _sent[shape] = weight;
            _skin.SetBlendShapeWeight(shape, weight);
        }
    }
}
