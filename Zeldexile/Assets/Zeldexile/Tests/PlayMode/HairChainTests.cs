using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Zeldexile.Characters;
using Zeldexile.Gameplay;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Zeldexile.Tests
{
    /// <summary>The long hair on a body of bare joints: 18 locks of the shape of the real ones, moved by hand.</summary>
    public sealed class HairChainTests
    {
        private static readonly (string name, string parent, Vector3 at)[] Joints =
        {
            ("Hips", null, new Vector3(0f, 0.925f, 0f)), ("Spine", "Hips", new Vector3(0f, 1.03f, 0f)), ("Spine1", "Spine", new Vector3(0f, 1.15f, -0.005f)),
            ("Spine2", "Spine1", new Vector3(0f, 1.28f, -0.01f)), ("Neck", "Spine2", new Vector3(0f, 1.42f, -0.015f)), ("Head", "Neck", new Vector3(0f, 1.508f, 0f)),
            ("LeftShoulder", "Spine2", new Vector3(-0.05f, 1.40f, -0.01f)), ("LeftArm", "LeftShoulder", new Vector3(-0.16f, 1.39f, -0.01f)),
            ("LeftForeArm", "LeftArm", new Vector3(-0.26f, 1.15f, -0.01f)), ("LeftHand", "LeftForeArm", new Vector3(-0.34f, 0.93f, 0.01f)),
            ("RightShoulder", "Spine2", new Vector3(0.05f, 1.40f, -0.01f)), ("RightArm", "RightShoulder", new Vector3(0.16f, 1.39f, -0.01f)),
            ("RightForeArm", "RightArm", new Vector3(0.26f, 1.15f, -0.01f)), ("RightHand", "RightForeArm", new Vector3(0.34f, 0.93f, 0.01f)),
            ("LeftUpLeg", "Hips", new Vector3(-0.09f, 0.87f, 0f)), ("LeftLeg", "LeftUpLeg", new Vector3(-0.10f, 0.48f, 0f)), ("LeftFoot", "LeftLeg", new Vector3(-0.10f, 0.09f, -0.02f)),
            ("RightUpLeg", "Hips", new Vector3(0.09f, 0.87f, 0f)), ("RightLeg", "RightUpLeg", new Vector3(0.10f, 0.48f, 0f)), ("RightFoot", "RightLeg", new Vector3(0.10f, 0.09f, -0.02f)),
        };

        private GameObject _owner;
        private Transform _root, _head, _chest;
        private HairChains _hair;
        private Vector3 _still;

        [SetUp]
        public void Build()
        {
            _owner = new GameObject("Corpo de prova");
            _root = _owner.transform;
            var made = new Dictionary<string, Transform>();
            foreach (var (name, parent, at) in Joints)
            {
                var bone = new GameObject(name).transform;
                bone.SetParent(parent == null ? _root : made[parent], false);
                bone.position = at;
                // Bones of a real skeleton never stand square to the body.
                bone.rotation = Quaternion.Euler(at.x * 90f, 30f + at.y * 40f, 12f);
                made[name] = bone;
            }

            _head = made["Head"];
            _chest = made["Spine2"];
            var (chains, joints, body) = HairRehearsal.Design(name => made[name].position);
            HairRehearsal.Build(_head, _root, chains, joints, made);
            var rig = _owner.AddComponent<KayaRig>();
            rig.Bind(null, _root, new KayaBody.RigData
            {
                torcoes = new KayaBody.Twist[0], meias = new KayaBody.Half[0], encaixes = new KayaBody.SocketData[0], corretivos = new KayaBody.Corrective[0],
            });
            rig.enabled = false;
            _hair = HairChains.Fit(_owner, rig, chains, body);
            _hair.Calm = true;
            // Where the game's regions are: far enough from the origin to lose precision.
            _still = new Vector3(812.3f, 240f, 1530.7f);
            _root.position = _still;
            Time.captureFramerate = 60;
        }

        [TearDown]
        public void Clear()
        {
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
            UnityEngine.Object.Destroy(_owner);
        }

        private Vector3[] Tips()
        {
            var tips = new Vector3[_hair.Count];
            for (var c = 0; c < tips.Length; c++)
            {
                var (first, count) = _hair.Chain(c);
                tips[c] = _hair.Point(first + count - 1) - _head.position;
            }

            return tips;
        }

        private static float Apart(Vector3[] a, Vector3[] b)
        {
            var worst = 0f;
            for (var i = 0; i < a.Length; i++) worst = Mathf.Max(worst, Vector3.Distance(a[i], b[i]));
            return worst;
        }

        private static IEnumerator Frames(int count, Action<int> each = null)
        {
            for (var i = 0; i < count; i++)
            {
                each?.Invoke(i);
                yield return null;
            }
        }

        private Transform[] Locks()
        {
            var bones = new List<Transform>();
            foreach (var t in _head.GetComponentsInChildren<Transform>())
                if (t.name.StartsWith("Cabelo")) bones.Add(t);
            return bones.ToArray();
        }

        [Test]
        public void HeroWithoutChainsGetsNone()
        {
            Assert.That(HairChains.Fit(_owner, _owner.GetComponent<KayaRig>(), new HairChainData[0], new HairColliderData[0]), Is.Null);
            Assert.That(_hair.Count, Is.EqualTo(18));
            Assert.That(_hair.Bones, Is.GreaterThan(90));
        }

        [UnityTest]
        public IEnumerator StandingStillKeepsTheModelledShape()
        {
            var bones = Locks();
            var modelled = Array.ConvertAll(bones, b => (b.localPosition, b.localRotation));
            yield return Frames(150);
            var worst = 0f;
            for (var i = 0; i < bones.Length; i++)
            {
                Assert.That(Vector3.Distance(bones[i].localPosition, modelled[i].localPosition), Is.LessThan(1e-6f), "o osso só pode girar: " + bones[i].name);
                worst = Mathf.Max(worst, Quaternion.Angle(bones[i].localRotation, modelled[i].localRotation));
            }

            Assert.That(worst, Is.LessThan(0.3f), "a forma modelada não se manteve em repouso (graus)");
            Assert.That(_hair.Stray(), Is.LessThan(0.0005f));

            var before = Tips();
            var shake = 0f;
            for (var i = 0; i < 90; i++)
            {
                yield return null;
                var now = Tips();
                shake = Mathf.Max(shake, Apart(now, before));
                before = now;
            }

            Assert.That(shake, Is.LessThan(0.00005f), "treme parado");
        }

        [UnityTest]
        public IEnumerator FollowsTheHeadAndComesToRest()
        {
            yield return Frames(20);
            var facing = Tips();
            var swing = 0f;
            var rest = _head.localRotation;
            yield return Frames(20, i =>
            {
                _head.localRotation = rest;
                _head.Rotate(Vector3.up, 45f * Mathf.SmoothStep(0f, 1f, (i + 1) / 20f), Space.World);
                swing = Mathf.Max(swing, _hair.Swing);
            });
            yield return Frames(40, i => swing = Mathf.Max(swing, _hair.Swing));
            Assert.That(swing, Is.GreaterThan(5f), "virar a cabeça tem de balançar o cabelo");
            yield return Frames(300);
            var before = Tips();
            // The fringe goes all the way with the face.
            for (var c = 0; c < 5; c++)
                Assert.That(Vector3.Distance(before[c], Quaternion.Euler(0f, 45f, 0f) * facing[c]), Is.LessThan(0.02f), "a franja não seguiu a cabeça");
            yield return null;
            Assert.That(Apart(before, Tips()), Is.LessThan(0.0002f), "não assentou depois de virar");
        }

        [UnityTest]
        public IEnumerator RunningLiftsItAndStoppingLetsItFall()
        {
            yield return Frames(20);
            var at = _still;
            var swing = 0f;
            yield return Frames(90, i =>
            {
                at += Vector3.forward * (6f * Mathf.Min(1f, i / 15f) / 60f);
                _root.position = at;
                swing = Mathf.Max(swing, _hair.Swing);
            });
            Assert.That(swing, Is.GreaterThan(20f));
            var (first, count) = _hair.Chain(Array.FindIndex(Chains(), p => p == HairSim.Place.Nape));
            Assert.That((_hair.Point(first + count - 1) - _head.position).z, Is.LessThan(-0.30f), "correndo, o cabelo tem de ir para trás");
            yield return Frames(300);
            Assert.That(_hair.Swing, Is.LessThan(2f), "não assentou depois de parar");
            Assert.That(_hair.Stray(), Is.LessThan(0.01f));
        }

        private HairSim.Place[] Chains()
        {
            var places = new HairSim.Place[_hair.Count];
            for (var c = 0; c < places.Length; c++) places[c] = _hair.PlaceOf(c);
            return places;
        }

        /// <summary>Runs, turns back, looks from side to side, jumps and spins: the same path at any frame rate.</summary>
        private void Dance(float t)
        {
            var run = Mathf.SmoothStep(0f, 1f, t / 0.6f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 1.6f) / 0.5f));
            _root.position = _still + new Vector3(Mathf.Sin(t * 1.7f) * 0.8f, Mathf.Max(0f, Mathf.Sin((t - 1f) * 4f)) * 0.6f, run * 3f);
            _root.rotation = Quaternion.Euler(Mathf.Sin(t * 2.3f) * 14f, 180f * Mathf.SmoothStep(0f, 1f, (t - 1.2f) / 0.35f) + 360f * Mathf.SmoothStep(0f, 1f, (t - 2.4f) / 0.5f), Mathf.Sin(t * 3.1f) * 8f);
            _head.localRotation = _nod * Quaternion.Euler(Mathf.Sin(t * 4f) * 25f, Mathf.Sin(t * 3f) * 50f, 0f);
        }

        private Quaternion _nod;

        [UnityTest]
        public IEnumerator NeverEntersTheBodyNorStretches()
        {
            _nod = _head.localRotation;
            var bones = Locks();
            var lengths = Array.ConvertAll(bones, b => Vector3.Distance(b.position, b.parent.position));
            yield return Frames(10);
            var depth = 0f;
            var where = "";
            var stretch = 0f;
            for (var i = 0; i < 240; i++)
            {
                Dance(i / 60f);
                yield return null;
                var deep = _hair.Depth(false, out var part);
                if (deep > depth) (depth, where) = (deep, part);
                for (var b = 0; b < bones.Length; b++) stretch = Mathf.Max(stretch, Mathf.Abs(Vector3.Distance(bones[b].position, bones[b].parent.position) - lengths[b]));
                for (var p = 0; p < _hair.Points; p++) Assert.That(float.IsNaN(_hair.Point(p).x), Is.False);
            }

            Assert.That(depth, Is.LessThan(0.015f), "entrou no corpo, em " + where);
            Assert.That(stretch, Is.LessThan(0.0006f), "uma mecha esticou");
            Assert.That(_hair.Faults, Is.Zero);
        }

        [UnityTest]
        public IEnumerator SameSwingAtAnyFrameRate()
        {
            _nod = _head.localRotation;
            var paths = new List<Vector3[]>[3];
            var rates = new[] { 30, 60, 144 };
            for (var r = 0; r < rates.Length; r++)
            {
                Time.captureFramerate = rates[r];
                Dance(0f);
                _hair.Restart();
                yield return null;
                yield return null;
                paths[r] = new List<Vector3[]>();
                var next = 0f;
                for (var i = 0; i <= rates[r] * 2; i++)
                {
                    var t = i / (float)rates[r];
                    Dance(t);
                    yield return null;
                    // The tips read here are of the frame just drawn, at this very time.
                    if (t + 1e-4f < next) continue;
                    paths[r].Add(Tips());
                    next += 1f / 6f;
                }
            }

            var mean = new float[3];
            for (var r = 0; r < 3; r++)
            {
                var samples = 0;
                for (var k = 0; k < paths[1].Count; k++)
                for (var c = 0; c < _hair.Count; c++, samples++)
                    mean[r] += Vector3.Distance(paths[r][k][c], paths[1][k][c]);
                mean[r] /= samples;
            }

            Debug.Log($"Cabelo: a 30 e a 144 quadros por segundo a ponta fica em média a {mean[0] * 100f:F2} e {mean[2] * 100f:F2} cm de onde está a 60.");
            Assert.That(mean[0], Is.LessThan(0.05f), "a 30 quadros por segundo o balanço é outro");
            Assert.That(mean[2], Is.LessThan(0.05f), "a 144 quadros por segundo o balanço é outro");
        }

        [UnityTest]
        public IEnumerator TeleportPauseAndSleepDoNotThrowIt()
        {
            yield return Frames(30);
            var rest = Tips();
            _root.position += new Vector3(260f, -35f, 90f);
            yield return null;
            yield return null;
            Assert.That(Apart(rest, Tips()), Is.LessThan(0.002f), "o teleporte jogou o cabelo");

            Time.timeScale = 0f;
            yield return Frames(5, i => _root.position += Vector3.right * 0.02f);
            Time.timeScale = 1f;
            yield return null;
            yield return null;
            Assert.That(_hair.Swing, Is.LessThan(40f), "sair da pausa jogou o cabelo");

            _owner.SetActive(false);
            _root.position += Vector3.forward * 3f;
            yield return null;
            _owner.SetActive(true);
            yield return null;
            yield return null;
            Assert.That(Apart(rest, Tips()), Is.LessThan(0.002f), "voltar a ligar o herói jogou o cabelo");
        }

        /// <summary>Worn out in deep water the hero is taken ashore as he swam, lying, and is on his feet within a few frames.</summary>
        [UnityTest]
        public IEnumerator StandingUpWhereHeWakesDoesNotCrossTheBody()
        {
            var hips = _root.Find("Hips");
            var upright = hips.localRotation;
            var nod = _head.localRotation;
            var worst = 0f;
            var where = "";
            for (var trial = 0; trial < 24; trial++)
            {
                var lies = Quaternion.Euler(60f + 15f * (trial % 4), 0f, 0f);
                var twist = Quaternion.Euler(0f, 0f, trial % 3 * 25f - 25f);
                var stands = trial < 12 ? 1 : 7;
                hips.localRotation = lies * twist * upright;
                _head.localRotation = Quaternion.Euler(-20f * (trial / 4 % 3), 0f, 0f) * nod;
                yield return Frames(20, i => _root.position += Vector3.forward * 0.03f);
                _root.position += new Vector3(40f, 1.2f, -25f);
                // From the very frame in which he appears there: that is where the hair is hung anew, over a body that is not upright.
                var still = trial % 3;
                for (var i = -still; i < 30; i++)
                {
                    if (i >= 0) hips.localRotation = Quaternion.Slerp(lies * twist, Quaternion.identity, (i + 1f) / stands) * upright;
                    if (i + 1 >= stands) _head.localRotation = nod;
                    yield return null;
                    var deep = _hair.Depth(false, out var part);
                    if (deep > worst) (worst, where) = (deep, $"{part}, {_hair.NameOf(_hair.Deepest)}, tentativa {trial}, quadro {i}");
                }
            }

            Debug.Log($"Cabelo ao levantar depois do teleporte: entrou {worst * 1000f:F1} mm, em {where}.");
            Assert.That(worst, Is.LessThan(0.015f), "entrou no corpo, em " + where);
            Assert.That(_hair.Faults, Is.Zero);
        }

        [UnityTest]
        public IEnumerator LostNumberStartsOver()
        {
            yield return Frames(10);
            var rest = Tips();
            _hair.Blow = new Vector3(float.NaN, 0f, 0f);
            _hair.Tick(1f / 60f);
            Assert.That(_hair.Faults, Is.EqualTo(1));
            _hair.Blow = Vector3.zero;
            yield return Frames(30);
            Assert.That(_hair.Faults, Is.EqualTo(1));
            Assert.That(Apart(rest, Tips()), Is.LessThan(0.002f));
            foreach (var bone in Locks()) Assert.That(float.IsNaN(bone.localRotation.x), Is.False, bone.name);
        }

        [UnityTest]
        public IEnumerator WindMovesItGently()
        {
            yield return Frames(20);
            var rest = Tips();
            _hair.Blow = new Vector3(2.4f, 0f, 0f);
            var far = 0f;
            var step = 0f;
            var before = rest;
            for (var i = 0; i < 180; i++)
            {
                yield return null;
                var now = Tips();
                far = Mathf.Max(far, Apart(now, rest));
                step = Mathf.Max(step, Apart(now, before));
                before = now;
            }

            Assert.That(far, Is.InRange(0.03f, 0.45f), "o vento tem de se ver, sem levantar o cabelo");
            Assert.That(step, Is.LessThan(0.02f), "o vento sacode o cabelo");
        }

        [UnityTest]
        public IEnumerator HangsStillFromAHeroWhoStandsStill()
        {
            yield return HeroRunway.Run(0f, false, (motor, rig) => Stand(rig), 1500);
        }

        /// <summary>The same with the heroine's own hair, as her model brings it.</summary>
        [UnityTest]
        public IEnumerator HangsStillFromAnahiWhoStandsStill()
        {
            yield return HeroRunway.Run(0f, false, (motor, rig) => Stand(rig, true), 1500, "anahi");
        }

        /// <summary>The owner, 29/12/2026: her hair has weight. A strong wind only stirs the horse tail; her own run is what lifts it.</summary>
        [UnityTest]
        public IEnumerator WindDoesNotLiftHerTail() =>
            HeroRunway.Run(0f, false, (motor, rig) => Lifts(rig, new Vector3(8f, 0f, -3f), lean => Assert.That(lean, Is.InRange(0.3f, 15f), "vento forte")), 700, "anahi");

        [UnityTest]
        public IEnumerator HerRunLiftsHerTail() =>
            HeroRunway.Run(1f, true, (motor, rig) => Lifts(rig, Vector3.zero, lean => Assert.That(lean, Is.GreaterThan(20f), "correndo")), 700, "anahi");

        private static IEnumerator Lifts(CharacterRig rig, Vector3 blow, System.Action<float> says)
        {
            var hair = rig.GetComponentInChildren<HairChains>();
            hair.Calm = true;
            // The runway is 25 m long: a run has to be read at once.
            var runs = blow == Vector3.zero;
            for (var i = 0; i < (runs ? 40 : 100); i++) yield return null;
            hair.Blow = blow;
            var most = 0f;
            for (var i = 0; i < (runs ? 110 : 200); i++)
            {
                yield return null;
                float lean = 0f;
                var tails = 0;
                for (var c = 0; c < hair.Chains; c++)
                {
                    if (hair.PlaceOf(c) != HairSim.Place.Tail) continue;
                    // The lower half of the tail, against the plumb line: that is where it hangs free.
                    var (first, count) = hair.Chain(c);
                    lean += Vector3.Angle(hair.Point(first + count - 1) - hair.Point(first + count / 2), Vector3.down);
                    tails++;
                }

                Assert.That(tails, Is.EqualTo(6));
                most = Mathf.Max(most, lean / tails);
            }

            Debug.Log($"Cabelo: o rabo sai {most:F1} graus do prumo com vento {blow.magnitude:F1} m/s.");
            says(most);
        }

        private static IEnumerator Stand(CharacterRig rig, bool own = false)
        {
            for (var i = 0; i < 40; i++) yield return null;
            var hair = own ? rig.GetComponentInChildren<HairChains>() : HairRehearsal.Hang(rig.GetComponent<KayaRig>());
            Assert.That(hair != null, Is.True, "o modelo veio sem as cadeias de cabelo");
            Assert.That(hair.Count, Is.GreaterThanOrEqualTo(own ? 12 : 18));
            hair.Calm = true;
            for (var i = 0; i < 120; i++) yield return null;
            var points = hair.Points;
            Vector3[] a = new Vector3[points], b = new Vector3[points];
            Vector3 headA = default, headB = default;
            float jerkA = 0f, jerkB = 0f;
            var shake = 0f;
            var which = "";
            // Twenty seconds: he breathes, shifts his weight and looks around, and the locks brush against his arms and his back.
            // Read once the pose of the frame is finished: after a yield the head is already on its way to the next one.
            var seen = 0;
            IEnumerator Read()
            {
                for (; seen < 1200; seen++)
                {
                    // Seen from the head and in the air, and beyond the jerk of the head itself: her standing clip
                    // shakes it up to 0.9 mm in one frame, and the locks take two more to settle.
                    var nod = rig.Head.position - 2f * headA + headB;
                    var jerk = Mathf.Max(nod.magnitude, Mathf.Max(jerkA, jerkB));
                    (jerkA, jerkB) = (nod.magnitude, jerkA);
                    (headA, headB) = (rig.Head.position, headA);
                    for (var p = 0; p < points; p++)
                    {
                        var now = hair.Point(p) - rig.Head.position;
                        var turned = now - 2f * a[p] + b[p];
                        var back = Mathf.Min(turned.magnitude, (turned + nod).magnitude);
                        if (seen > 1 && back > shake && back > 1.1f * jerk) (shake, which) = (back, $"{hair.NameOf(p)}, quadro {seen}");
                        b[p] = a[p];
                        a[p] = now;
                    }

                    yield return null;
                }
            }

            rig.gameObject.AddComponent<MovementPoseSampler>().Frames = Read();
            for (var i = 0; i < 1260 && seen < 1200; i++) yield return null;
            Assert.That(seen, Is.EqualTo(1200));

            Debug.Log($"Cabelo no herói parado: tremor de {shake * 1000f:F3} mm em {which}.");
            Assert.That(shake, Is.LessThan(0.0005f), "treme com o herói parado, em " + which);
        }

        [UnityTest]
        public IEnumerator CostsLittleAndLeavesNoGarbage()
        {
            _nod = _head.localRotation;
            yield return Frames(20, i => Dance(i / 60f));
            Assert.That(() => _hair.Tick(1f / 60f), Is.Not.AllocatingGCMemory());
            var cost = 0f;
            yield return Frames(120, i =>
            {
                Dance(i / 60f);
                cost += _hair.Took;
            });
            Debug.Log($"Cabelo: {_hair.Bones} ossos em {_hair.Count} mechas custam {cost / 120f:F3} ms por quadro a 60 por segundo.");
            Assert.That(cost / 120f, Is.LessThan(1.5f));
        }
    }
}
