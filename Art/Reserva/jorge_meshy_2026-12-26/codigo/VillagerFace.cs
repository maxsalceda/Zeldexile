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
            public float[] eyeL, eyeR, eyeSize, iris, lid, lash, mouth, gap, ball;
            /// <summary>The cut of the eyes: tilt, upper and lower curve, depth of the lower lid, where the arch is; and how strong the lower rim.</summary>
            public float[] shape;
            public float lower = 1f;
            /// <summary>How far past the outer corner the lashes run, in half widths of the eye.</summary>
            public float wing;
            /// <summary>How bright the lamp shines in the eye: an old man's is softer.</summary>
            public float lamp = 1f;
            public float irisRadius, open, smile;
            /// <summary>How far the lips part with the whole "bocao" shape.</summary>
            public float wide;
            /// <summary>1 undoes the frown the sculpture was born with: a forehead at peace.</summary>
            public float serene;
            public bool evenBrows;
            /// <summary>The eyes are the painted ones of the sculpture: they blink, but the iris does not turn.</summary>
            public bool painted;
        }
#pragma warning restore 0649

        private struct Pose
        {
            /// <summary>-1 the corners hang, 0 rest, 1 the widest smile.</summary>
            internal float Corner, Open, Pout, BrowL, BrowR, Frown, Upper, Lower;
            /// <summary>The inner ends of the brows rise: grief, worry, fear.</summary>
            internal float Grief;
            /// <summary>How the lids lean: 1 the inner half comes down in anger, -1 the outer one in sorrow.</summary>
            internal float Slant;

            internal static Pose Mix(in Pose a, in Pose b, float t) => new Pose
            {
                Corner = Mathf.Lerp(a.Corner, b.Corner, t), Open = Mathf.Lerp(a.Open, b.Open, t), Pout = Mathf.Lerp(a.Pout, b.Pout, t), BrowL = Mathf.Lerp(a.BrowL, b.BrowL, t),
                BrowR = Mathf.Lerp(a.BrowR, b.BrowR, t), Frown = Mathf.Lerp(a.Frown, b.Frown, t), Upper = Mathf.Lerp(a.Upper, b.Upper, t), Lower = Mathf.Lerp(a.Lower, b.Lower, t), Grief = Mathf.Lerp(a.Grief, b.Grief, t), Slant = Mathf.Lerp(a.Slant, b.Slant, t)
            };
        }

        private const int Jaw = 0, Smile = 1, Sad = 2, Pout = 3, BrowL = 4, BrowR = 5, Frown = 6, Shapes = 7;

        // How far the jaw falls and the lips close in for a, e, i, o, u; below zero they stretch.
        private static readonly Vector2[] Vowels = { new Vector2(0.80f, 0f), new Vector2(0.50f, -0.45f), new Vector2(0.26f, -0.80f), new Vector2(0.56f, 0.70f), new Vector2(0.24f, 1f) };

        private static readonly int BlinkId = Shader.PropertyToID("_Blink"), LidId = Shader.PropertyToID("_Lid"), EyeLId = Shader.PropertyToID("_EyeL"), EyeRId = Shader.PropertyToID("_EyeR"),
            IrisId = Shader.PropertyToID("_Iris"), LashId = Shader.PropertyToID("_Lash"), LookId = Shader.PropertyToID("_Look"), LidsId = Shader.PropertyToID("_Lids"), MouthId = Shader.PropertyToID("_Mouth"),
            ShapeId = Shader.PropertyToID("_Shape"), BallId = Shader.PropertyToID("_Ball"), Shape2Id = Shader.PropertyToID("_Shape2"), PaintedId = Shader.PropertyToID("_Painted");

        /// <summary>Cheeks drawn in, each cheek filled, the lips closed around a thin stem, closed around the stem of a sweet, the mouth wide for a big one
        /// and the grieved brow: only some bodies have them.</summary>
        private static readonly string[] Extra = { "suga", "bochechaE", "bochechaD", "piteira", "doce", "bocao", "aflige" };
        private const int Sweet = 4, Wide = 5, Grieve = 6;

        /// <summary>Works even when no camera sees it (tests).</summary>
        internal static bool Always;

        /// <summary>0..1 how open the mouth is, -1..1 how far the corners are from rest, 0..1 how shut the eyes are.</summary>
        internal float Open => Mathf.Max(_now.Open * Loose, _act[0]) * (1f - Mathf.Clamp01(Mathf.Max(_act[9], _act[10])));
        /// <summary>What a mouth that holds or presses something leaves of moods and words.</summary>
        private float Loose => 1f - Mathf.Clamp01(Mathf.Max(Mathf.Max(_act[7], _act[8]), Mathf.Max(_act[9], _act[10])));
        internal float Corner => _now.Corner;
        internal float Shut { get; private set; }
        internal float Brows => (_now.BrowL + _now.BrowR) * 0.5f;
        /// <summary>Degrees to the right and up.</summary>
        internal Vector2 Eyes => _eyes;
        /// <summary>Half the angle between both eyes: below zero they meet on something near.</summary>
        internal float Verge => _verge.x;
        internal Mood Showing => _held ?? (_moodFor > 0f ? _mood : Mood.Calm);
        internal bool Ready { get; }
        /// <summary>Head and eyes as sculpted, without the light and hair made for the redrawn portrait.</summary>
        internal bool Painted { get; }
        /// <summary>Half the distance between the eyes (m).</summary>
        internal float Apart { get; } = 0.034f;

        private SkinnedMeshRenderer _skin;
        private readonly Material _paint;
        private readonly float[] _sent = new float[Shapes];
        private readonly float _cheer, _tempo, _rest, _high, _sculpted, _reachX, _reachY, _ball, _opening, _wide, _seed;
        private readonly Vector4 _mouth, _cut;
        private Pose _now;
        private Mood _mood, _duty;
        private Mood? _held;
        private float _moodFor, _dutyBy, _next, _blink = -1f, _nextBlink, _syllable, _length = 0.15f, _loud, _stress, _hold, _far;
        private Vector2 _vowel, _eyes, _aim, _verge;
        private readonly int[] _extra = { -1, -1, -1, -1, -1, -1, -1 };
        private readonly float[] _extraSent = new float[7], _act = new float[11];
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
            Learn();
            Apart = Mathf.Abs(c.eyeL[0] - c.eyeR[0]) * 0.05f;
            _paint.SetVector(EyeLId, new Vector4(c.eyeL[0], c.eyeL[1], c.eyeSize[0], c.eyeSize[1]));
            _paint.SetVector(EyeRId, new Vector4(c.eyeR[0], c.eyeR[1], c.eyeSize[0], c.eyeSize[1]));
            _paint.SetVector(IrisId, new Vector4(c.iris[0], c.iris[1], c.iris[2], c.irisRadius));
            _paint.SetVector(LashId, new Vector4(c.lash[0], Mathf.InverseLerp(0.10f, 0.34f, c.lash[1]), c.gap[0], c.gap[1]));
            if (c.shape != null && c.shape.Length == 5)
            {
                _paint.SetVector(ShapeId, new Vector4(c.shape[0], c.shape[1], c.shape[2], c.shape[3]));
                _cut = new Vector4(c.shape[4], c.lower, c.wing, 0f);
                _paint.SetVector(Shape2Id, _cut);
            }
            if (c.ball != null && c.ball.Length >= 3) _paint.SetColor(BallId, new Color(c.ball[0], c.ball[1], c.ball[2], c.lamp));
            _paint.SetColor(LidId, new Color(c.lid[0], c.lid[1], c.lid[2]));
            _mouth = new Vector4(c.mouth[0], c.mouth[1], 0f, 0f);
            _opening = c.open;
            _wide = c.wide;
            // Some were sculpted smiling: at rest the corners come down to what the temper asks for (millimetres).
            _sculpted = Mathf.Max(0f, c.smile);
            _serene = c.serene;
            _evenBrows = c.evenBrows;
            Painted = c.painted;
            _paint.SetFloat(PaintedId, Painted ? 1f : 0f);
            _rest = 0.30f * _sculpted + 0.8f + 1.8f * cheer + 1.4f * _serene;
            _high = Mathf.Clamp(_sculpted + 4.5f, 5f, 13f);
            _ball = c.eyeSize[0] * 1.15f;
            _reachX = Mathf.Max(0.01f, c.eyeSize[0] - c.irisRadius * 0.55f);
            _reachY = c.eyeSize[1] * 0.42f;
            Ready = true;
        }

        private void Learn()
        {
            for (var k = 0; k < _extra.Length; k++) _extra[k] = -1;
            for (var i = 0; i < _skin.sharedMesh.blendShapeCount; i++)
            {
                var name = _skin.sharedMesh.GetBlendShapeName(i);
                for (var k = 0; k < Extra.Length; k++) if (name.EndsWith(Extra[k])) _extra[k] = i;
            }
        }

        /// <summary>The same face on another body: whoever changes clothes changes the mesh too.</summary>
        internal void Wear(SkinnedMeshRenderer skin)
        {
            if (skin == null || skin == _skin || skin.sharedMesh.blendShapeCount < Shapes) return;
            _skin = skin;
            Learn();
            // Below anything it can ask for, so that all of them are sent again.
            for (var i = 0; i < _sent.Length; i++) _sent[i] = -999f;
            for (var i = 0; i < _extraSent.Length; i++) _extraSent[i] = -9f;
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

        /// <summary>What a pipe, a sweet or an effort does to the face this frame, 0..1 each. The caller brings the timing: it is not smoothed.</summary>
        internal void Act(float open, float pout, float suck, float cheekL, float cheekR, float squint, float smile, float stem, float effort, float sweet = 0f, float wide = 0f)
        {
            _act[7] = stem; _act[8] = effort;
            // A body without these shapes makes do with the plain ones.
            _act[9] = _extra[Sweet] < 0 ? 0f : sweet;
            _act[10] = _extra[Wide] < 0 ? 0f : wide;
            _act[0] = open; _act[1] = pout; _act[2] = suck; _act[3] = cheekL; _act[4] = cheekR; _act[5] = squint; _act[6] = smile;
        }

        /// <summary>
        /// One frame. "sight" is where each eye should point, in degrees from the face (right, up); "sure" when there is
        /// somebody to look at, otherwise it only draws a glance now and then.
        /// </summary>
        internal void Tick(float dt, bool asleep, float talk, (Vector2 left, Vector2 right)? sight, bool sure)
        {
            if (!Ready) return;
            var aim = sight.HasValue ? (sight.Value.left + sight.Value.right) * 0.5f : (Vector2?)null;
            // From far away only sleep shows.
            if (!Always && !_skin.isVisible)
            {
                _far += dt;
                if (_far > 0.5f) { _moodFor -= dt; if (!Mathf.Approximately(Shut, asleep ? 1f : 0f)) Lids(asleep ? 1f : 0f, 0f); return; }
            }
            else _far = 0f;

            var still = _held.HasValue;
            // A mood held for a picture is not pressed shut by the blow of a hammer.
            if (still) _act[8] = 0f;
            _moodFor -= dt;
            if (!still && !asleep && _moodFor <= 0f && talk <= 0f) Whims(dt);

            var goal = Idle();
            if (_dutyBy > 0f) goal = Pose.Mix(goal, Of(_duty), _dutyBy);
            var moved = still || _moodFor > 0f;
            if (moved) goal = Pose.Mix(goal, Of(still ? _held.Value : _mood), 1f);
            if (asleep) goal = new Pose { Upper = 1f, Open = 0.05f + 0.05f * Mathf.Sin(Time.time * 1.6f + _seed) };
            // The smile of what the hands do gives way to a feeling that does not smile.
            var smile = moved && Showing is Mood.Surprise or Mood.Fear or Mood.Sad or Mood.Worry or Mood.Stern ? 0f : _act[6];
            goal.Corner = Mathf.Lerp(goal.Corner, Mathf.Max(goal.Corner, 0.85f), smile);
            goal.Lower = Mathf.Max(goal.Lower, 0.30f * smile);
            Speak(dt, asleep ? 0f : talk, ref goal);
            Follow(ref _now, goal, dt, talk > 0f ? 13f : moved ? 9f : 3.2f, talk > 0f ? 24f : 9f);
            Look(dt, asleep, aim, sure && !still, still);
            // Each eye goes to the thing itself: they cross a little on what is near and part again on what is far.
            var cross = sight.HasValue && !still && !asleep ? (sight.Value.right - sight.Value.left) * 0.5f : Vector2.zero;
            _verge = Vector2.Lerp(_verge, new Vector2(Mathf.Clamp(cross.x, -13f, 2f), Mathf.Clamp(cross.y, -2f, 2f)), 1f - Mathf.Exp(-9f * dt));
            // Below zero the eyes open wider than at rest; whoever is startled stops squinting at the work.
            var squint = moved && Showing is Mood.Surprise or Mood.Fear ? 0f : _act[5];
            var lid = Mathf.Clamp((squint > 0.01f ? Mathf.Max(_now.Upper, squint * 0.62f) : _now.Upper) + Mathf.Max(0f, -_eyes.y) * 0.013f - Mathf.Max(0f, _eyes.y) * 0.004f, _now.Upper < 0f ? -1f : 0f, 1f);
            Lids(Mathf.Lerp(lid, 1f, asleep || still ? 0f : Blink(dt)), Mathf.Max(_now.Lower, Mathf.Max(squint * 0.45f, _act[8] * 0.35f)));
            Shape();
        }

        /// <summary>A face at rest is never still: the brows go up with the eyes, one a little more than the other, the forehead gathers and lets go, the lids weigh.</summary>
        private Pose Idle()
        {
            float both = Mathf.Max(0f, Drift(17f)) * 0.22f + Mathf.Clamp01(_eyes.y / 13f) * 0.30f;
            float odd = _evenBrows ? 0f : Drift(31f) * 0.09f;
            return new Pose
            {
                Upper = 0.06f + Mathf.Max(0f, Drift(53f)) * 0.09f, Lower = Mathf.Max(0f, Drift(71f)) * 0.10f, Corner = Drift(0f) * 0.17f,
                BrowL = Mathf.Max(0f, both + odd), BrowR = Mathf.Max(0f, both - odd), Frown = Grave(0f, -0.40f) + Mathf.Max(0f, Drift(43f) - 0.10f) * (_cheer < 0f ? 0.75f : 0.18f)
            };
        }

        private float Drift(float at) => Mathf.PerlinNoise(_seed + at, Time.time * 0.21f) * 2f - 1f;

        // ------------------------------------------------------------------------------------------------ moods

        /// <summary>Whoever has the grieved brow does not knit it as if in anger.</summary>
        private float Knot(float frown) => _extra[Grieve] < 0 ? frown : 0f;

        /// <summary>The five of the camp have lids of their own; for the others the old numbers stay.</summary>
        private float Lift(float plain, float grieved) => _extra[Grieve] < 0 ? plain : grieved;

        /// <summary>A grave one of the camp has brows made low: at ease they part, or serious reads as angry and a smile as scorn.</summary>
        private float Grave(float plain, float grave) => _extra[Grieve] >= 0 && _cheer < 0f ? grave : plain;

        /// <summary>A mood held for a picture is shown whole; the one that passes over a grave face goes only part of the way.</summary>
        private float Living(float whole, float passing) => _held.HasValue ? whole : passing;

        private Pose Of(Mood mood)
        {
            var beat = Mathf.Abs(Mathf.Sin(Time.time * 13f + _seed));
            switch (mood)
            {
                case Mood.Warm: return new Pose { Corner = Grave(0.50f, Living(0.95f, 0.40f)), BrowL = Grave(0.18f, 0.45f), BrowR = Grave(0.18f, 0.45f), Frown = Grave(0f, -0.80f), Lower = Grave(0.17f, 0.32f), Upper = 0.07f };
                // The teeth show for a moment, then the smile stays with the lips shut.
                case Mood.Joy: return new Pose { Corner = Grave(0.88f, Living(1f, 0.62f)), BrowL = Grave(0.42f, 0.70f), BrowR = Grave(0.42f, 0.70f), Frown = Grave(0f, -1f), Lower = Lift(0.24f, 0.34f), Upper = 0.05f, Open = _held.HasValue || _moodFor > 0.9f ? 0.24f : 0f };
                case Mood.Laugh: return new Pose { Corner = 1f, BrowL = Grave(0.55f, 0.85f), BrowR = Grave(0.55f, 0.85f), Frown = Grave(0f, -1f), Lower = Lift(0.46f, _cheer > 0.7f ? 0.97f : 0.93f), Upper = Lift(_cheer > 0.7f ? 1f : 0.45f, 0.05f), Open = 0.34f + 0.20f * beat };
                case Mood.Sad: return new Pose { Corner = Grave(-0.85f, -1f), BrowL = Lift(0.42f, Grave(0.25f, 0f)), BrowR = Lift(0.42f, Grave(0.25f, 0f)), Frown = Knot(0.45f), Grief = Grave(0.8f, 0.95f), Upper = Lift(0.30f, Grave(0.20f, 0.42f)), Slant = -1f };
                case Mood.Worry: return new Pose { Corner = -0.40f, BrowL = Lift(0.52f, Grave(0.25f, 0.70f)), BrowR = Lift(0.52f, Grave(0.25f, 0.70f)), Frown = Knot(0.70f), Grief = 1f, Upper = Lift(0.04f, Grave(0.13f, -0.30f)), Open = Grave(0f, 0.09f), Slant = -1f };
                case Mood.Fear: return new Pose { Corner = -0.55f, BrowL = Lift(1f, 0.8f), BrowR = Lift(1f, 0.8f), Frown = Knot(0.45f), Grief = 0.8f, Upper = Lift(0f, -0.45f), Open = 0.26f };
                case Mood.Surprise: return new Pose { BrowL = 0.95f, BrowR = 0.95f, Upper = Lift(0f, -0.85f), Open = _held.HasValue || _moodFor > 0.6f ? Lift(0.30f, 0.42f) : 0.08f, Pout = Lift(0.35f, 0.60f) };
                case Mood.Think: return new Pose { Corner = -0.12f, BrowL = _seed > 45f ? 0.75f : 0.05f, BrowR = _seed > 45f ? 0.05f : 0.75f, Frown = 0.20f, Pout = 0.28f, Upper = 0.12f };
                case Mood.Stern: return new Pose { Corner = -0.35f, Frown = 1f, Upper = 0.24f, Lower = 0.10f, Pout = 0.10f, Slant = 1f };
                case Mood.Strain: return new Pose { Corner = -0.10f, Frown = 0.45f, Upper = 0.20f, Lower = 0.08f, Pout = 0.12f };
                default: return new Pose { Upper = 0.05f, Frown = Grave(0f, -0.40f) };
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
                // One in four begins with the lips shut: m, b, p.
                _sealed = Random.value < 0.26f;
                _length = (_pause ? Random.Range(0.14f, 0.26f) : Random.Range(0.125f, 0.195f)) / _tempo;
                _syllable = _length;
                _vowel = Vowels[Random.Range(0, Vowels.Length)];
                _loud = Random.Range(0.62f, 1f);
                _stress = Random.value < 0.22f ? Random.Range(0.25f, 0.55f) : _stress * 0.55f;
            }

            var at = Mathf.Clamp01(1f - _syllable / _length);
            var wave = _pause ? 0f : _sealed ? at < 0.24f ? 0f : Mathf.Sin(Mathf.PI * (at - 0.24f) / 0.76f) : 0.18f + 0.82f * Mathf.Sin(Mathf.PI * at);
            goal.Open = Mathf.Clamp01(goal.Open * (_sealed ? 0f : 0.35f) + talk * _loud * _vowel.x * wave * 1.25f);
            goal.Pout = Mathf.Clamp(goal.Pout * 0.4f + talk * _vowel.y * 0.8f, 0f, 1f);
            // An open vowel draws the corners up; on a grave face that reads as a grin in the middle of a warning.
            goal.Corner = Mathf.Clamp(goal.Corner * 0.75f - 0.35f * Mathf.Max(0f, _vowel.y) + Mathf.Max(0f, -_vowel.y) * Grave(0.65f, 0.12f), -1f, 1f);
            // Whoever is grave speaks with a quiet forehead.
            var brow = _stress * Mathf.Lerp(0.30f, 1f, Mathf.InverseLerp(-0.40f, 0f, _cheer));
            goal.BrowL = Mathf.Clamp01(goal.BrowL + brow);
            goal.BrowR = Mathf.Clamp01(goal.BrowR + brow);
        }

        // ------------------------------------------------------------------------------------------------ eyes

        private float Blink(float dt)
        {
            _nextBlink -= dt;
            if (_nextBlink <= 0f)
            {
                _blink = 0f;
                // Some only go halfway, never two in a row.
                _full = _full > 0.99f && Random.value < 0.16f ? Random.Range(0.55f, 0.8f) : 1f;
                // Now and then two, never three.
                _twice = !_twice && Random.value < 0.14f;
                _nextBlink = _twice ? Random.Range(0.33f, 0.55f) : Random.Range(2.0f, 6.2f);
                _slow = Random.Range(0.85f, 1.35f);
            }
            if (_blink < 0f) return 0f;
            _blink += dt / _slow;
            // Down in 70 ms, up in 150.
            if (_blink > 0.29f) { _blink = -1f; return 0f; }
            return Lash(_blink);
        }

        private float Lash(float at) => _full * (at < 0f ? 0f : at < 0.07f ? Mathf.SmoothStep(0f, 1f, at / 0.07f) : at < 0.10f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (at - 0.10f) / 0.15f));

        private float _full = 1f, _slow = 1f;
        private bool _twice, _sealed;

        private void Look(float dt, bool asleep, Vector2? aim, bool sure, bool still)
        {
            _hold -= dt;
            // Nobody keeps the eyes in their corners: what is out of reach is let go, and what is far aside gets a rest now and then.
            if (sure && aim.HasValue)
            {
                var far = Mathf.Abs(aim.Value.x);
                _aside = far > 15f ? _aside + dt : Mathf.Max(0f, _aside - 2f * dt);
                if (far > 27f || _aside > 1.5f) { sure = false; aim = null; if (_aside > 1.5f) { _hold = 0f; _aside = -Random.Range(1.2f, 2.6f); _rests = -_aside; } }
                if (_rests > 0f) { _rests -= dt; sure = false; aim = null; }
                if (!sure && Mathf.Abs(_aim.x) > 14f) _hold = Mathf.Min(_hold, 0.2f);
            }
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
                var glance = aim.HasValue && Mathf.Abs(aim.Value.x) < 16f && Random.value < 0.45f;
                var down = _dutyBy > 0f && _duty == Mood.Strain ? -9f : 0f;
                _aim = glance ? aim.Value : new Vector2(Random.Range(-17f, 17f) * Random.value, down + Random.Range(-5f, 5f));
                _hold = Random.Range(0.5f, 3.0f);
            }

            var to = new Vector2(Mathf.Clamp(_aim.x, -23f, 23f), Mathf.Clamp(_aim.y, -16f, 13f));
            // A long jump of the eyes brings a blink along.
            if ((to - _eyes).sqrMagnitude > 200f && _blink < 0f && _nextBlink > 0.4f && _nextBlink < 5f && Random.value < 4f * dt) _nextBlink = 0f;
            _eyes = Vector2.MoveTowards(_eyes, to, 380f * dt);
        }

        private Vector2 _wander;
        private float _aside, _rests;
        private float _serene;
        private readonly bool _evenBrows;

        // ------------------------------------------------------------------------------------------------ out

        private void Lids(float upper, float lower)
        {
            Shut = Mathf.Max(0f, upper);
            // The face is drawn from the front: what is right for the person is left on it.
            Vector2 Turn(Vector2 eye) => new Vector2(Mathf.Clamp(-Mathf.Sin(eye.x * Mathf.Deg2Rad) * _ball, -_reachX, _reachX), Mathf.Clamp(Mathf.Sin(eye.y * Mathf.Deg2Rad) * _ball, -_reachY, _reachY));
            Vector2 l = Turn(_eyes - _verge), r = Turn(_eyes + _verge);
            _paint.SetVector(LookId, new Vector4(l.x, l.y, r.x, r.y));
            SetEyelids(upper, upper, lower, lower);
            if (_cut.y > 0f) _paint.SetVector(Shape2Id, new Vector4(_cut.x, _cut.y, _cut.z, _now.Slant));
        }

        // Per-eye posing after Tick, in portrait coordinates. The distant texture only has a paired blink.
        internal void SetEyelids(float left, float right, float lowerLeft = 0f, float lowerRight = 0f)
        {
            _paint.SetVector(LidsId, new Vector4(left, right, lowerLeft, lowerRight));
            _paint.SetFloat(BlinkId, Mathf.Min(left, right) > 0.75f ? 1f : 0f);
        }

        private void Shape()
        {
            // Lips around a stem do not smile with the teeth; under a blow they press together and the forehead knots.
            float loose = Loose, corner = Mathf.Lerp(_now.Corner, _act[8] > _act[7] ? -0.22f : Mathf.Min(_now.Corner, 0.10f), 1f - loose);
            var height = corner >= 0f ? Mathf.Lerp(_rest, _high, corner) : Mathf.Lerp(_rest, -2.5f, -corner);
            var off = height - _sculpted;
            Send(Jaw, Open);
            Send(Smile, Mathf.Max(0f, off) / 5.2f);
            Send(Sad, Mathf.Max(0f, -off) / (4.2f + 0.62f * _sculpted));
            Send(Pout, Mathf.Max(_now.Pout * loose, Mathf.Max(_act[1], 0.16f * _act[8])) * (1f - Mathf.Clamp01(Mathf.Max(_act[9], _act[10]))));
            Send(BrowL, _now.BrowL + 0.45f * _serene);
            Send(BrowR, _now.BrowR + 0.45f * _serene);
            Send(Frown, Mathf.Max(_now.Frown, 0.95f * _act[8]) * (1f - 0.4f * _serene) - 0.9f * _serene, -1f);
            var held = Mathf.Clamp01(Mathf.Max(_act[9], _act[10]));
            for (var k = 0; k < _extra.Length; k++)
            {
                var want = k == Grieve ? _now.Grief : k == Sweet ? _act[9] * (1f - _act[10]) : k == Wide ? _act[10] : k == 3 ? _act[7] * (1f - held) : _act[2 + k];
                if (_extra[k] < 0 || Mathf.Abs(want - _extraSent[k]) < 0.004f) continue;
                _extraSent[k] = want;
                _skin.SetBlendShapeWeight(_extra[k], Mathf.Clamp01(want) * 100f);
            }
            var mouth = _mouth;
            mouth.z = _opening * Open + _wide * _act[10];
            mouth.w = _extra[Grieve] < 0 ? 0f : Mathf.Clamp01(Mathf.Max(_now.Pout * loose, _act[1]));
            _paint.SetVector(MouthId, mouth);
        }

        private void Send(int shape, float weight, float least = 0f)
        {
            weight = Mathf.Clamp(weight, least, 1f) * 100f;
            if (Mathf.Abs(weight - _sent[shape]) < 0.25f) return;
            _sent[shape] = weight;
            _skin.SetBlendShapeWeight(shape, weight);
        }
    }
}
