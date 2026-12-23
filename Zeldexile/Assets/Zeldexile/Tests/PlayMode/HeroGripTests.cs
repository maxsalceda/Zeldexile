using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Gameplay;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    /// <summary>
    /// What the hands do through the blows, on the finished pose of each frame: the shield fist stays closed on its
    /// handle, the weapon passes outside the legs, and with nothing in the hand the heavy attack is a kick straight ahead.
    /// </summary>
    public sealed class HeroGripTests
    {
        [DefaultExecutionOrder(3000)]
        private sealed class Probe : MonoBehaviour
        {
            public CharacterRig Rig;
            public PlayerCombat Combat;
            public float Gap = float.MaxValue, Curl = float.MaxValue, Kick, KickSide, KickAt;
            public string GapAt = "", CurlAt = "";
            public int Frames;
            /// <summary>Frames of each blow in which the weapon goes through the board, and how far inside its rim.</summary>
            public readonly System.Collections.Generic.Dictionary<string, (int frames, float deepest, string when)> Through = new();
            /// <summary>Frames in which the shield was found on the arm and measured.</summary>
            public int Boarded;
            private Transform _board;
            private float _kickStart = -1f;
            private MeshFilter _weapon;
            private int[] _fingers;

            private void LateUpdate()
            {
                var animator = Rig.GetComponentInParent<CharacterAnimator>() ?? Rig.GetComponentInChildren<CharacterAnimator>();
                if (animator != null && animator.CurrentAction == ActionKind.Kick)
                {
                    if (_kickStart < 0f) _kickStart = Time.time;
                    var body = Combat.transform;
                    foreach (var ankle in new[] { Rig.AnkleL, Rig.AnkleR })
                    {
                        var reach = body.InverseTransformVector(ankle.position - Rig.Hips.position);
                        if (Mathf.Abs(reach.z) <= Mathf.Abs(Kick) || reach.y < -0.45f) continue;
                        Kick = reach.z;
                        KickSide = reach.x;
                        KickAt = Time.time - _kickStart;
                    }
                }

                if (Combat.CurrentClip is not (PlayerCombat.ClipAction.Attack1 or PlayerCombat.ClipAction.Attack2 or PlayerCombat.ClipAction.Heavy)) return;
                Frames++;
                var at = $"{Combat.CurrentClip} {Time.time - Combat.ClipStart:F2} s";
                if (_weapon == null) _weapon = Rig.GetComponentsInChildren<MeshFilter>().First(m => m.name == "Arma equipada");
                Vector3 hilt = _weapon.transform.position, tip = _weapon.transform.TransformPoint(Vector3.forward * _weapon.sharedMesh.bounds.max.z);
                foreach (var (a, b) in new[] { (Rig.LegL, Rig.KneeL), (Rig.LegR, Rig.KneeR), (Rig.KneeL, Rig.AnkleL), (Rig.KneeR, Rig.AnkleR) })
                    for (var i = 0; i <= 24; i++)
                        for (var j = 0; j <= 12; j++)
                        {
                            var d = Vector3.Distance(Vector3.Lerp(hilt, tip, Mathf.Lerp(0.12f, 1f, i / 24f)), Vector3.Lerp(a.position, b.position, j / 12f));
                            if (d >= Gap) continue;
                            Gap = d;
                            GapAt = at + " " + a.name;
                        }

                if (_board == null)
                    _board = Rig.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Encaixe do escudo" && t.parent != null && t.parent.name == "Escudo no braço");
                if (_board != null)
                {
                    Boarded++;
                    var rim = HeroShield.Rim * 0.001f;
                    var inside = 0f;
                    for (var i = 0; i <= 60; i++)
                    {
                        var p = Quaternion.Inverse(_board.rotation) * (Vector3.Lerp(hilt, tip, i / 60f) - _board.position);
                        // The planks: from the battens behind to the crown of the painted face.
                        if (p.z > -0.012f && p.z < 0.020f) inside = Mathf.Max(inside, rim - new Vector2(p.x, p.y).magnitude);
                    }

                    var blow = Combat.CurrentClip.ToString();
                    Through.TryGetValue(blow, out var so);
                    if (inside > 0f) Through[blow] = (so.frames + 1, Mathf.Max(so.deepest, inside), so.when + $" {Time.time - Combat.ClipStart:F2}({inside * 1000f:F0})");
                }

                var skeleton = Rig.Direct.Skeleton;
                _fingers ??= Enumerable.Range(0, skeleton.Names.Count).Where(i => skeleton.Names[i] is "LeftHandIndex2" or "LeftHandMiddle2" or "LeftHandRing2").ToArray();
                if (Rig.Direct.ShieldGrip < 1f) return;
                var curl = _fingers.Min(i => Vector3.Angle(skeleton.Bones[i].position - skeleton.Bones[i].parent.position,
                    skeleton.Bones[i].GetChild(0).position - skeleton.Bones[i].position));
                if (curl >= Curl) return;
                Curl = curl;
                CurlAt = at;
            }
        }

        private PrototypeWorld _world;
        private Probe _probe;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene("Prototype");
            yield return null;
            _world = Object.FindAnyObjectByType<PrototypeWorld>();
            yield return new WaitForSeconds(1f);
            Time.captureFramerate = 60;
            _probe = new GameObject("Sonda").AddComponent<Probe>();
            _probe.Combat = _world.Player.GetComponent<PlayerCombat>();
            _probe.Rig = _probe.Combat.Rig;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureFramerate = 0;
            PlayerInputReader.ScriptedAttackPress = PlayerInputReader.ScriptedHeavyPress = false;
            // The island and everything it dropped at the root of the scene, as the other tests count what lies on the ground.
            var ours = new[]
            {
                "Zeldexile", "Mundo", "Jogador", "Câmera", "HUD", "Efeitos", "Loot", "Sol", "Corrente de ar",
                "Plataforma de gelo", "Projétil", "Arco", "Atmosfera", "Game feel", "Grama densa", "Clima", "Raio", "Sonda"
            };
            foreach (var go in Object.FindObjectsByType<GameObject>())
                if (go != null && go.transform.parent == null &&
                    (ours.Contains(go.name) || go.name.StartsWith("Arma:") || go.name.StartsWith("Material:")))
                    Object.Destroy(go);
            yield return null;
        }

        [UnityTest]
        public IEnumerator WeaponClearsTheLegsAndTheShieldStaysHeld()
        {
            _world.Player.GetComponent<PlayerCharacter>().TakeUpArms();
            yield return null;
            var seen = 0;
            foreach (var clip in new[] { PlayerCombat.ClipAction.Attack1, PlayerCombat.ClipAction.Attack2, PlayerCombat.ClipAction.Attack1, PlayerCombat.ClipAction.Heavy })
            {
                if (clip == PlayerCombat.ClipAction.Heavy) PlayerInputReader.ScriptedHeavyPress = true;
                else PlayerInputReader.ScriptedAttackPress = true;
                var serial = _probe.Combat.ClipSerial;
                for (var i = 0; i < 400 && !(_probe.Combat.CurrentClip == clip && _probe.Combat.ClipSerial != serial); i++) yield return null;
                if (_probe.Combat.CurrentClip == clip) seen++;
                for (var i = 0; i < 30; i++) yield return null;
            }

            for (var i = 0; i < 200 && _probe.Combat.ClipRunning; i++) yield return null;
            Debug.Log($"Grip: {_probe.Frames} frames, weapon to leg bones {_probe.Gap * 100f:F1} cm ({_probe.GapAt}), shield fingers bent {_probe.Curl:F0} deg at least ({_probe.CurlAt})");
            foreach (var (blow, t) in _probe.Through) Debug.Log($"Grip: {blow} goes through the shield in {t.frames} frames, {t.deepest * 1000f:F0} mm inside the rim:{t.when}");
            Assert.That(seen, Is.EqualTo(4), "The combo and the heavy were played.");
            Assert.That(_probe.Boarded, Is.GreaterThan(100), "The shield was not found on the arm.");
            // The clip alone takes the weapon 81 mm inside the rim on the way back from the first swing; turned, it grazes
            // the rolled steel at most (6 mm). The second one still crosses it for two frames at full speed.
            Assert.That(_probe.Through.TryGetValue("Attack1", out var first) ? first.deepest : 0f, Is.LessThan(0.01f), "The first swing goes through the shield.");
            // Kaya's trousers stand 7 to 12 cm off the bones. The clips alone
            // carry the weapon to 1.0 cm from a leg bone in the first swing, 0.9 in the second and 4.1 in the heavy.
            Assert.That(_probe.Gap, Is.GreaterThan(0.08f), "The weapon went through a leg, " + _probe.GapAt);
            Assert.That(_probe.Curl, Is.GreaterThan(40f), "The left hand opened on the shield, " + _probe.CurlAt);
        }

        [UnityTest]
        public IEnumerator BareHandsKickStraightAhead()
        {
            PlayerInputReader.ScriptedHeavyPress = true;
            for (var i = 0; i < 100; i++) yield return null;
            Debug.Log($"Kick: foot {_probe.Kick:F2} m ahead, {_probe.KickSide:F2} m aside, at {_probe.KickAt:F2} s");
            Assert.That(_probe.Combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.None), "No sword clip without a sword.");
            Assert.That(_probe.Kick, Is.GreaterThan(0.6f), "The foot goes out ahead of him.");
            Assert.That(Mathf.Abs(_probe.KickSide), Is.LessThan(0.2f));
            Assert.That(_probe.Combat.KickHitTime(), Is.EqualTo(_probe.KickAt).Within(0.07f), "The blow lands when the foot does.");
        }
    }
}
