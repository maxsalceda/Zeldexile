using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot andira.png -zxandira": the Andirás-lume in the built game. andira-modelo-* are close views,
    /// andira-caverna-* the swarm asleep on the ceiling and its fight, andira-vale-* the same at night in the valley, and
    /// the empty place by day. It exits with code 1 if a swarm is out by day, if the ones of the cave do not hang from the
    /// rock, if a wave does not bite, if the shield does not stop a whole one or if a swing after it takes fewer than three.
    /// "-zxparte modelo,caverna,vale" runs only those parts.
    /// </summary>
    internal static class AndiraCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxandira", path => new Run(path).All());

        private sealed class Run
        {
            private readonly string _stem;
            private RegionWorld _world;
            private Camera _cam;
            private PlayerMotor _hero;
            private PlayerCharacter _kaya;
            private UI.GameHud _hud;
            private Keyboard _keys;
            private int _failures;
            private float _camBack = 4.4f;

            internal Run(string path) => _stem = System.IO.Path.ChangeExtension(path, null);

            private void Expect(bool ok, string what)
            {
                Debug.Log($"Andirá: {(ok ? "certo" : "FALHOU")}: {what}");
                if (!ok) _failures++;
            }

            private IEnumerator Shot(string name)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot($"{_stem}-{name}.png");
                yield return null;
            }

            private static IEnumerator Frames(int n) { for (var i = 0; i < n; i++) yield return null; }

            internal IEnumerator All()
            {
                yield return new WaitForSecondsRealtime(4f);
                _world = RegionWorld.Current;
                _cam = Camera.main;
                if (_world == null || _world.Motor == null || _cam == null || AndiraSwarm.All.Count == 0)
                {
                    Debug.LogError("Andirá capture requires the valley, the hero and the swarms.");
                    Application.Quit(1);
                    yield break;
                }

                _hero = _world.Motor;
                _kaya = _world.Player;
                _hud = Object.FindAnyObjectByType<UI.GameHud>();
                _hero.CameraRig.enabled = false;
                foreach (var other in new List<EnemyBrain>(EnemyBrain.Active)) other.enabled = false;
                _keys = InputSystem.AddDevice<Keyboard>();
                Time.captureFramerate = 30;
                var args = System.Environment.GetCommandLineArgs();
                var at = System.Array.IndexOf(args, "-zxparte");
                var parts = at >= 0 && at + 1 < args.Length ? args[at + 1].Split(',') : new[] { "modelo", "caverna", "vale" };
                foreach (var part in parts)
                {
                    if (part == "modelo") yield return Model();
                    if (part == "caverna") yield return Cave();
                    if (part == "vale") yield return Valley();
                }

                Debug.Log(_failures == 0 ? "Andirá: tudo certo." : $"Andirá: {_failures} falhas.");
                Time.captureFramerate = 0;
                yield return new WaitForSecondsRealtime(0.6f);
                Application.Quit(_failures == 0 ? 0 : 1);
            }

            // ------------------------------------------------------------ close views

            private IEnumerator Model()
            {
                AndiraSwarm.Quiet = true;
                _hud.enabled = false;
                var spot = _world.SpawnPoint + new Vector3(6f, 3.4f, 14f);
                Put(_world.SpawnPoint, 0f);
                var block = new MaterialPropertyBlock();
                IEnumerator View(string name, float hour, float yaw, float up, float metres, Quaternion pose, Vector4 flight, Vector4 fate)
                {
                    AtmosphereController.Current.Set(hour, WeatherKind.Clear);
                    var eye = spot + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * metres + Vector3.up * up;
                    _cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(spot - eye));
                    _cam.fieldOfView = 34f;
                    for (var i = 0; i < 4; i++)
                    {
                        block.SetVectorArray("_Flight", new[] { flight });
                        block.SetVectorArray("_Fate", new[] { fate });
                        Graphics.DrawMeshInstanced(AndiraMesh.Near, 0, AndiraMesh.Skin, new[] { Matrix4x4.TRS(spot, pose, Vector3.one * 0.92f) }, 1, block, ShadowCastingMode.On, false, 0, null, LightProbeUsage.Off);
                        if (i == 3) { yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot($"{_stem}-modelo-{name}.png"); }
                        yield return null;
                    }
                }

                var level = Quaternion.identity;
                var open = new Vector4(0.5f, 0.45f, 0f, 1f);
                yield return View("dia-frente", 10f, 12f, 0.05f, 1.35f, level, open, Vector4.zero);
                yield return View("dia-lado", 10f, 75f, 0.15f, 1.35f, level, open, Vector4.zero);
                yield return View("dia-cima", 10f, 150f, 0.95f, 1.0f, level, open, Vector4.zero);
                yield return View("dia-rosto", 10f, 22f, 0.05f, 0.62f, level, open, Vector4.zero);
                yield return View("noite-frente", 22f, 12f, 0.05f, 1.35f, level, open, new Vector4(0f, 1f, 0f, 0f));
                yield return View("noite-dorme", 22f, 20f, -0.1f, 1.1f, Quaternion.Euler(84f, 0f, 0f), new Vector4(0f, 0f, 1f, 1f), Vector4.zero);
                for (var i = 0; i < 6; i++)
                    yield return View("asa-" + (i + 1), 10f, 28f, 0.12f, 1.5f, level, new Vector4(i * Mathf.PI / 3f, 1f, 0f, 1f), Vector4.zero);
            }

            // ------------------------------------------------------------ the hero

            private void Put(Vector3 at, float yaw)
            {
                var controller = _hero.GetComponent<CharacterController>();
                controller.enabled = false;
                _hero.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                controller.enabled = true;
            }

            /// <summary>Behind the shoulder, as in the game, but still.</summary>
            private void Follow()
            {
                var t = _hero.transform;
                var chest = t.position + Vector3.up * 1.5f;
                var back = Quaternion.AngleAxis(24f, Vector3.up) * -t.forward * _camBack + Vector3.up * 0.75f;
                if (Physics.SphereCast(chest, 0.2f, back.normalized, out var hit, back.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) back = back.normalized * hit.distance;
                _cam.transform.SetPositionAndRotation(chest + back, Quaternion.LookRotation(t.position + t.forward * 1.6f + Vector3.up * 1.35f - (chest + back)));
                _cam.fieldOfView = 55f;
            }

            private void Press(params Key[] keys) => InputSystem.QueueStateEvent(_keys, new KeyboardState(keys));

            // ------------------------------------------------------------ the fight

            private IEnumerator Fight(AndiraSwarm swarm, string tag)
            {
                _hud.enabled = true;
                _kaya.TakeUpArms();
                _kaya.Health.SetMax(200f, true);
                // Sword in hand before they come: the first press only draws it.
                PlayerInputReader.ScriptedAttackPress = true;
                for (var i = 0; i < 75; i++) { Follow(); yield return null; }
                int bitten = 0, stopped = 0, shot = 0;
                void Note(int bites, bool guarded) { if (guarded) stopped++; else bitten += bites; }
                swarm.Met += Note;
                AndiraSwarm.Quiet = false;
                float before = _kaya.Health.Current + _kaya.Health.Ward.Current, afterFirst = before, atGuard = before, lost = 0f;
                var seen = new HashSet<AndiraSwarm.Mood>();
                bool guard = false, waiting = false;
                int answered = 0, swings = 0, best = 0, aliveBefore = 0, since = 0, phase = 0, most = swarm.Haunt.Count;
                for (var i = 0; i < 1100; i++)
                {
                    var life = _kaya.Health.Current + _kaya.Health.Ward.Current;
                    seen.Add(swarm.Now);
                    Follow();
                    since++;
                    // 0: hands down, the first wave bites. 1: shield up until a wave is stopped. 2: strike back.
                    if (phase == 0 && bitten > 0 && swarm.Now == AndiraSwarm.Mood.Hunt)
                    {
                        phase = 1;
                        afterFirst = atGuard = life;
                        guard = true;
                    }
                    else if (phase == 1 && stopped > answered && !waiting)
                    {
                        waiting = true;
                        answered = stopped;
                        lost = Mathf.Max(lost, atGuard - life);
                        since = 0;
                        yield return Shot($"{tag}-escudo-{++shot}");
                    }
                    else if (phase == 1 && waiting && since == 9)
                    {
                        guard = false;
                        phase = 2;
                        since = 0;
                        aliveBefore = swarm.Alive;
                        PlayerInputReader.ScriptedAttackPress = true;
                        foreach (var bat in swarm.Bats)
                            if (bat.State == AndiraSwarm.Wing.Dazed)
                            {
                                var local = _hero.transform.InverseTransformPoint(bat.At);
                                Debug.Log($"Andirá: tonto em lado={local.x:F2} alto={local.y:F2} frente={local.z:F2}");
                            }
                        swings++;
                    }
                    else if (phase == 2)
                    {
                        // Still drawing the sword: press again, as anyone would.
                        if (since < 24 && since % 6 == 0 && _kaya.GetComponent<PlayerCombat>().PendingHits == 0 && swarm.Alive == aliveBefore) PlayerInputReader.ScriptedAttackPress = true;
                        if (since == 3) Debug.Log($"Andirá: golpe {swings} em curso={_kaya.GetComponent<PlayerCombat>().PendingHits} tontos={swarm.Dazed}");
                        if (since % 4 == 2 && since < 36) yield return Shot($"{tag}-contra-{swings}-{since / 4 + 1}");
                        if (since == 42)
                        {
                            best = Mathf.Max(best, aliveBefore - swarm.Alive);
                            Debug.Log($"Andirá: golpe {swings} levou {aliveBefore - swarm.Alive}, restam {swarm.Alive}");
                            phase = 1;
                            guard = true;
                            waiting = false;
                            atGuard = _kaya.Health.Current + _kaya.Health.Ward.Current;
                        }
                    }

                    if (guard) Press(PlayerInputReader.GuardKey); else Press();
                    if (i % 14 == 0 && phase < 2 && i < 260) yield return Shot($"{tag}-luta-{i / 14 + 1:D2}");
                    if (phase == 2) best = Mathf.Max(best, aliveBefore - swarm.Alive);
                    if (swarm.Now == AndiraSwarm.Mood.Away || swarm.Now == AndiraSwarm.Mood.Leave) break;
                    yield return null;
                }

                Press();
                yield return Shot($"{tag}-fim");
                swarm.Met -= Note;
                Debug.Log($"Andirá {tag}: {string.Join(",", seen)}; primeira onda tirou {before - afterFirst:F0}, ondas seguradas {stopped}, golpes {swings}, melhor golpe {best} de {most}, vivos {swarm.Alive}");
                Expect(before - afterFirst >= 3f && before - afterFirst <= 24f, $"{tag}: a onda sem escudo tira vida ({before - afterFirst:F0})");
                Expect(stopped > 0 && lost <= 0f, $"{tag}: o escudo segura a onda inteira (perdeu {lost:F0})");
                Expect(best >= 4 && best <= 10, $"{tag}: um contra-ataque derruba vários ({best})");
                Expect(swarm.Alive <= AndiraSites.Coward, $"{tag}: o bando acaba (restam {swarm.Alive})");
                _hud.enabled = false;
            }

            private IEnumerator Cave()
            {
                AndiraSwarm.Quiet = true;
                _hud.enabled = false;
                AtmosphereController.Current.Set(12f, WeatherKind.Clear);
                foreach (var swarm in AndiraSwarm.All.FindAll(s => s.Haunt.Cave))
                {
                    var ground = swarm.Home;
                    ground.y = _world.Cave.FloorY(ground);
                    Put(ground + Vector3.up * 0.05f, 200f);
                    _cam.transform.position = ground + Vector3.up * 1.6f;
                    yield return Frames(30);
                    var hung = 0;
                    foreach (var bat in swarm.Bats)
                        if (bat.State == AndiraSwarm.Wing.Hang && Physics.Raycast(bat.At, Vector3.up, 0.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) hung++;
                    var top = swarm.Bats[0].Roost;
                    Debug.Log($"Andirá {swarm.Haunt.Id}: chão {ground.y - _world.Origin.y:F1}, teto {top.y - _world.Origin.y:F1}, água {_world.Cave.WaterY - _world.Origin.y:F1}, ar {_world.Cave.Air(ground + Vector3.up)}");
                    Expect(hung == swarm.Haunt.Count, $"{swarm.Haunt.Id}: {hung} de {swarm.Haunt.Count} pendurados na rocha ao meio-dia");
                    for (var k = 0; k < 3; k++)
                    {
                        var eye = k == 0 ? ground + new Vector3(1.5f, 1.6f, -1.5f) : top + Quaternion.Euler(0f, k * 140f, 0f) * new Vector3(0f, -0.7f, 2.4f);
                        if (!_world.Cave.Air(eye)) eye = Vector3.Lerp(top, ground, 0.35f);
                        _cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(top - eye));
                        _cam.fieldOfView = 50f;
                        yield return Frames(3);
                        yield return Shot($"caverna-{swarm.Haunt.Id}-{k + 1}");
                    }
                }

                var first = AndiraSwarm.All.Find(s => s.Haunt.Cave);
                var stand = first.Home;
                stand.y = _world.Cave.FloorY(stand);
                Put(stand + Vector3.up * 0.05f, 200f);
                yield return Frames(20);
                yield return Fight(first, "caverna");
            }

            private IEnumerator Valley()
            {
                AndiraSwarm.Quiet = true;
                _hud.enabled = false;
                var sky = AtmosphereController.Current;
                var n = 0;
                foreach (var swarm in AndiraSwarm.All.FindAll(s => !s.Haunt.Cave && RegionWorld.At(s.Home) == _world))
                {
                    var s0 = _world.Terrain.Sample(swarm.Haunt.U, swarm.Haunt.V);
                    var foot = _world.WorldAt(swarm.Haunt.U - 7f, swarm.Haunt.V - 5f, 0.1f);
                    Put(foot, 55f);
                    _cam.transform.position = foot + Vector3.up * 2f;
                    sky.Set(12f, WeatherKind.Clear);
                    yield return Frames(6);
                    var day = swarm.Now == AndiraSwarm.Mood.Away;
                    sky.Set(21f, WeatherKind.Clear);
                    yield return Frames(110);
                    var night = swarm.Now == AndiraSwarm.Mood.Calm && swarm.Alive == swarm.Haunt.Count;
                    Expect(day && night, $"{swarm.Haunt.Id}: sai só à noite (água {s0.Water}, penhasco {s0.Cliff:F1}, altura {foot.y - _world.Origin.y:F0})");
                    var eye = foot + Vector3.up * 1.7f;
                    _cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(swarm.Home - eye));
                    _cam.fieldOfView = 55f;
                    yield return Frames(3);
                    yield return Shot($"vale-{++n}");
                }

                var bells = AndiraSwarm.All.Find(s => s.Haunt.Id == "andiras_da_mata");
                Put(_world.WorldAt(bells.Haunt.U, bells.Haunt.V, 0.1f), 60f);
                yield return Frames(70);
                yield return Fight(bells, "vale");

                // The ones that remain leave at sunrise.
                var other = AndiraSwarm.All.Find(s => s.Haunt.Id == "andiras_da_trilha");
                AndiraSwarm.Quiet = true;
                Put(_world.WorldAt(other.Haunt.U - 6f, other.Haunt.V - 5f, 0.1f), 50f);
                sky.Set(5.5f, WeatherKind.Clear);
                yield return Frames(90);
                var there = other.Now == AndiraSwarm.Mood.Calm;
                sky.Set(6.05f, WeatherKind.Clear);
                yield return Frames(45);
                _cam.transform.SetPositionAndRotation(_hero.transform.position + Vector3.up * 1.7f, Quaternion.LookRotation(other.Home + Vector3.up * 3f - _hero.transform.position));
                yield return Shot("vale-aurora");
                yield return Frames(110);
                Expect(there && other.Now == AndiraSwarm.Mood.Away, "ao nascer do sol o bando vai embora");
            }
        }
    }
}
