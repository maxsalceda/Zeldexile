using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.Player;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot ipupiara.png -zxipupiara": the Ipupiara in the built game. "-zxparte a,b" runs only some of: "modelo" (views beside
    /// the hero, by day and by night), "clipes" (six moments of each motion), "chegada" (out of the sea at one place, under the
    /// sand at the other), "golpes" (each blow against a hero who stands still, and the tail against one who jumps), "emboscada"
    /// (it comes out under him; one who runs gets away), "espetaculo" (the great leap before him), "fuga" (he leaves; it goes back
    /// to the sea and heals), "luta" (the fight on its own with the hero's own camera and HUD, fury, defeat, sand), "custo"
    /// (the frame with and without it). Exits with code 1 if anything of that fails.
    /// </summary>
    internal static class IpupiaraCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxipupiara", path => new Session(path).Run());

        private sealed class Session
        {
            private readonly string _stem;
            private readonly List<string> _errors = new List<string>();
            private RegionWorld _world;
            private PlayerMotor _hero;
            private PlayerCharacter _person;
            private Camera _cam;
            private EnemyBrain _brain;
            private IpupiaraMind _mind;
            private IpupiaraActor _actor;
            private UI.GameHud _hud;
            private Vector3 _aim;

            internal Session(string path) => _stem = System.IO.Path.ChangeExtension(path, null);

            private static bool Wanted(string part)
            {
                var args = Environment.GetCommandLineArgs();
                var at = Array.IndexOf(args, "-zxparte");
                return at < 0 || at + 1 >= args.Length || Array.IndexOf(args[at + 1].Split(','), part) >= 0;
            }

            private void Expect(bool ok, string what)
            {
                if (ok) Debug.Log("Ipupiara: certo: " + what);
                else
                {
                    _errors.Add(what);
                    Debug.LogError("Ipupiara: FALHOU: " + what);
                }
            }

            internal IEnumerator Run()
            {
                yield return new WaitForSecondsRealtime(4f);
                _cam = Camera.main;
                _mind = IpupiaraLair.Current;
                if (RegionWorld.Current == null || RegionWorld.Current.Motor == null || _cam == null || _mind == null)
                {
                    Debug.LogError("Ipupiara: faltam a Mata da Juçara, o herói ou o chefe.");
                    Application.Quit(1);
                    yield break;
                }

                foreach (var region in RegionWorld.All)
                    if (region.Data.id == RegionIds.South) _world = region;
                _brain = _mind.Brain;
                _actor = _mind.Body;
                _hero = RegionWorld.Current.Motor;
                _person = _hero.GetComponent<PlayerCharacter>();
                _hud = UnityEngine.Object.FindAnyObjectByType<UI.GameHud>();
                foreach (var other in new List<EnemyBrain>(EnemyBrain.Active)) if (other != _brain) other.enabled = false;
                _hero.CameraRig.enabled = false;
                _hud.enabled = false;
                Time.captureFramerate = 30;
                AtmosphereController.Current.Clock.SetHour(10f);
                Debug.Log($"Ipupiara: vida {_brain.Health.Max}, ataque {_brain.Attack}, espera em {_brain.transform.position}");
                _person.Health.SetMax(20000f, true);
                _mind.Obeying = true;
                Put(IpupiaraFight.ArenaU, IpupiaraFight.ArenaV, 90f);
                for (var i = 0; i < 60; i++) yield return null;
                if (Wanted("modelo")) yield return Model();
                if (Wanted("clipes")) yield return ClipsOf();
                if (Wanted("golpes")) yield return Blows();
                if (Wanted("emboscada")) yield return Ambush();
                if (Wanted("espetaculo")) yield return Show();
                if (Wanted("chegada")) yield return Arrival();
                if (Wanted("fuga")) yield return Flight();
                if (Wanted("custo")) yield return Cost();
                if (Wanted("luta")) yield return Fight();
                Time.captureFramerate = 0;
                Debug.Log(_errors.Count == 0 ? "Ipupiara: tudo certo." : "Ipupiara: " + _errors.Count + " falhas: " + string.Join("; ", _errors));
                yield return new WaitForSecondsRealtime(1f);
                Application.Quit(_errors.Count == 0 ? 0 : 1);
            }

            private IEnumerator Shot(string name)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(_stem + "-" + name + ".png");
                yield return null;
            }

            private Vector3 Ground(float u, float v, float up = 0f)
            {
                var at = _world.Origin + new Vector3(u, 0f, v);
                at.y = _world.GroundY(at) + up;
                return at;
            }

            private void Put(float u, float v, float yaw)
            {
                _hero.StandAt(Ground(u, v), yaw);
            }

            /// <summary>The lens at a place, looking at another.</summary>
            private void View(Vector3 from, Vector3 at, float fov)
            {
                var floor = Mathf.Max(_world.GroundY(from), _world.Origin.y) + 0.45f;
                if (from.y < floor) from.y = floor;
                _cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                _cam.fieldOfView = fov;
            }

            private void Look(float yaw, float height, float distance, float target, float fov)
            {
                var t = _brain.transform;
                var at = t.position + Vector3.up * target;
                View(at + Quaternion.Euler(0f, t.eulerAngles.y + yaw, 0f) * Vector3.forward * distance + Vector3.up * (height - target), at, fov);
            }

            private void Stand(float metres, float yaw = 0f)
            {
                var t = _brain.transform;
                var way = Quaternion.Euler(0f, t.eulerAngles.y + yaw, 0f) * Vector3.forward;
                var p = t.position + way * metres;
                p.y = _world.GroundY(p);
                _hero.StandAt(p, Quaternion.LookRotation(-way).eulerAngles.y);
            }

            private void Beast(float u, float v, float yaw, bool furious = false)
            {
                _mind.Obeying = true;
                _mind.Stand(Ground(u, v), yaw, furious);
            }

            private IEnumerator Model()
            {
                Beast(893f, 747f, 250f);
                _brain.enabled = false;
                Stand(4.6f, -32f);
                _actor.Held = (IpupiaraActor.Motion.Idle, 0.12f);
                var views = new[] { (-26f, 1.5f, 11f, 1.9f, 40f), (34f, 1.4f, 8.5f, 1.8f, 42f), (90f, 2.4f, 13f, 1.6f, 38f), (180f, 3.2f, 12f, 1.5f, 38f), (-14f, 1.9f, 5.4f, 1.6f, 42f), (60f, 3.4f, 5f, 2.4f, 44f), (8f, 7f, 42f, 2f, 40f), (-140f, 10f, 80f, 4f, 40f) };
                for (var i = 0; i < 40; i++) yield return null;
                for (var i = 0; i < views.Length; i++)
                {
                    var (yaw, height, distance, target, fov) = views[i];
                    Look(yaw, height, distance, target, fov);
                    for (var k = 0; k < 4; k++) yield return null;
                    yield return Shot("modelo-" + (i + 1));
                }

                foreach (var hour in new[] { 17.6f, 22f })
                {
                    AtmosphereController.Current.Clock.SetHour(hour);
                    Look(-26f, 1.5f, 10f, 1.9f, 40f);
                    for (var i = 0; i < 40; i++) yield return null;
                    yield return Shot(hour > 20f ? "noite" : "tarde");
                }

                AtmosphereController.Current.Clock.SetHour(10f);
                for (var i = 0; i < 30; i++) yield return null;
                _actor.Held = null;
                _brain.enabled = true;
            }

            private IEnumerator ClipsOf()
            {
                Beast(893f, 747f, 250f);
                _brain.enabled = false;
                Stand(14f, 60f);
                foreach (IpupiaraActor.Motion motion in Enum.GetValues(typeof(IpupiaraActor.Motion)))
                {
                    Look(58f, 3.6f, 15f, 1.8f, 44f);
                    for (var i = 0; i < 6; i++)
                    {
                        _actor.Held = (motion, i / 5.5f);
                        yield return null;
                        yield return Shot("clipe-" + motion + "-" + (i + 1));
                    }
                }

                _actor.Held = null;
                _brain.enabled = true;
            }

            private IEnumerator Blows()
            {
                foreach (DeepMove move in Enum.GetValues(typeof(DeepMove)))
                foreach (var way in new[] { "", "longe", "salto" })
                {
                    if (way == "salto" && move != DeepMove.Tail) continue;
                    var reached = "";
                    void Note(string what, bool guarded) => reached += what + " ";
                    Beast(893f, 747f, 250f);
                    _mind.Reached += Note;
                    var blow = IpupiaraFight.Blow(move);
                    var metres = way == "longe" ? blow.Far - 0.1f : move == DeepMove.Bite ? 4.6f : move == DeepMove.Lunge ? 7.5f : 3.6f;
                    // The tail is for whoever is beside it.
                    var side = move >= DeepMove.Tail ? 100f : 0f;
                    Stand(metres, side);
                    for (var i = 0; i < 12; i++) yield return null;
                    _mind.Ask((DeepPlan)(int)move);
                    var life = _person.Health.Current;
                    var begun = false;
                    var highest = 0f;
                    int after = 0, shot = 0;
                    for (var i = 0; i < 330 && after < 78; i++)
                    {
                        if (!begun) Stand(metres, side);
                        begun |= _mind.Now == IpupiaraMind.Stage.Blow && _mind.Move == move;
                        if (begun)
                        {
                            if (way == "salto" && after == (int)(blow.From * 30f) - 4) _hero.AddImpulse(Vector3.up * 0.01f);
                            if (way == "salto" && after == (int)(blow.From * 30f) - 5) _hero.Throw(Vector3.up * 11.5f);
                            Look(62f, 3.6f, 14f, 1.6f, 46f);
                            if (after % 5 == 0) yield return Shot($"golpe-{move}{(way == "" ? "" : "-" + way)}-{++shot:00}");
                            after++;
                            highest = Mathf.Max(highest, _hero.Feet.y - _world.GroundY(_hero.Feet));
                        }

                        yield return null;
                    }

                    _mind.Reached -= Note;
                    if (way == "salto") Expect(begun && reached.Length == 0, $"{move} passa por baixo de quem salta ({reached}, subiu {highest:F1} m)");
                    else Expect(begun && reached.Length > 0, $"{move} acerta o herói parado a {metres} m (tirou {life - _person.Health.Current:F0}, {reached})");
                    for (var i = 0; i < 20; i++) yield return null;
                }
            }

            private IEnumerator Ambush()
            {
                foreach (var runs in new[] { false, true })
                {
                    var reached = "";
                    void Note(string what, bool guarded) => reached += what + " ";
                    Beast(900f, 746f, 267f, runs);
                    Put(886f, 748f, 90f);
                    for (var i = 0; i < 12; i++) yield return null;
                    _mind.Reached += Note;
                    _mind.Ask(DeepPlan.Ambush);
                    var name = runs ? "emboscada-corre" : "emboscada";
                    int shot = 0, after = 0;
                    float highest = 0f, apart = -1f;
                    var stage = _mind.Now;
                    for (var i = 0; i < 480 && after < 95; i++)
                    {
                        // One who runs is carried at the speed of a run, straight along the beach.
                        if (runs && (_mind.Now == IpupiaraMind.Stage.Tremble || _mind.Now == IpupiaraMind.Stage.Burst && after < 6))
                        {
                            var at = _hero.Feet + Vector3.back * (6f / 30f);
                            at.y = _world.GroundY(at);
                            _hero.StandAt(at, 180f);
                        }

                        if (_mind.Now == IpupiaraMind.Stage.Burst || after > 0) after++;
                        if (after == 7) apart = Vector3.Distance(_hero.Feet, _mind.Hole);
                        highest = Mathf.Max(highest, _hero.Feet.y - _world.GroundY(_hero.Feet));
                        var middle = after > 0 ? Vector3.Lerp(_mind.Hole, _brain.transform.position, 0.6f) : _hero.Feet;
                        _aim = i == 0 ? middle : Vector3.Lerp(_aim, middle, 0.15f);
                        View(_aim + new Vector3(3f, 3.4f, -13.5f), _aim + Vector3.up * 1.9f, 50f);
                        var changed = stage != _mind.Now;
                        stage = _mind.Now;
                        if (changed || (after > 0 ? after % 4 == 0 : i % 12 == 0)) yield return Shot($"{name}-{++shot:00}-{stage}");
                        yield return null;
                    }

                    _mind.Reached -= Note;
                    if (runs) Expect(after > 0 && !reached.Contains("explosão"), $"quem corre escapa da explosão (ficou a {apart:F1} m do buraco, {reached})");
                    else Expect(reached.Contains("explosão") && highest > 2.5f, $"sai debaixo do herói parado e o joga para o alto ({highest:F1} m, {reached})");
                    for (var i = 0; i < 20; i++) yield return null;
                }
            }

            private IEnumerator Show()
            {
                Beast(900f, 746f, 267f);
                Put(886f, 748f, 90f);
                for (var i = 0; i < 12; i++) yield return null;
                _mind.Ask(DeepPlan.Breach);
                int shot = 0, after = 0;
                var highest = 0f;
                var stage = _mind.Now;
                var life = _person.Health.Current;
                for (var i = 0; i < 520 && after < 116; i++)
                {
                    if (_mind.Now == IpupiaraMind.Stage.Breach || after > 0) after++;
                    if (after > 0) highest = Mathf.Max(highest, _actor.Head.y - _world.GroundY(_actor.Head));
                    var from = after > 0 || _mind.Now == IpupiaraMind.Stage.Tremble ? Vector3.ProjectOnPlane(_mind.Hole - _hero.Feet, Vector3.up).normalized : Vector3.right;
                    var side = Vector3.Cross(Vector3.up, from);
                    // From behind his shoulder: what the player sees.
                    var at = _hero.Feet - from * 6.5f + side * 2.6f + Vector3.up * 2.4f;
                    _cam.transform.position = i == 0 ? at : Vector3.Lerp(_cam.transform.position, at, 0.12f);
                    View(_cam.transform.position, _hero.Feet + from * 7f + Vector3.up * 2.6f, 56f);
                    var changed = stage != _mind.Now;
                    stage = _mind.Now;
                    if (changed || (after > 0 ? after % 4 == 0 : i % 14 == 0)) yield return Shot($"espetaculo-{++shot:00}-{stage}");
                    yield return null;
                }

                Expect(after > 0 && highest > 5f, $"explode para o alto diante do herói (cabeça a {highest:F1} m; a onda tirou {life - _person.Health.Current:F0})");
            }

            private IEnumerator Arrival()
            {
                _mind.Obeying = false;
                Put(886f, 743f, 90f);
                for (var i = 0; i < 6; i++) yield return null;
                _mind.Come();
                Vector3 rose = Vector3.zero, dived = Vector3.zero;
                var stage = _mind.Now;
                int shot = 0, since = 0;
                var order = "";
                for (var i = 0; i < 1500; i++)
                {
                    since++;
                    if (stage != _mind.Now)
                    {
                        order += _mind.Now + " ";
                        if (_mind.Now == IpupiaraMind.Stage.Rise) rose = _brain.transform.position;
                        if (_mind.Now == IpupiaraMind.Stage.Tunnel) dived = _mind.Hole;
                        since = 0;
                    }

                    var moved = stage != _mind.Now;
                    stage = _mind.Now;
                    var body = stage == IpupiaraMind.Stage.Tunnel || stage == IpupiaraMind.Stage.Tremble ? _hero.Feet : _brain.transform.position + _brain.transform.forward * 1.2f;
                    if (stage == IpupiaraMind.Stage.Swim) body.y = _world.Origin.y;
                    _aim = i == 0 ? body : Vector3.Lerp(_aim, body, 0.12f);
                    var off = stage == IpupiaraMind.Stage.Swim ? new Vector3(-15f, 3.2f, -7f) : stage == IpupiaraMind.Stage.Rise ? new Vector3(-10f, 1.6f, -5f) : new Vector3(-6f, 3.2f, -13f);
                    var from = _aim + off;
                    _cam.transform.position = i == 0 ? from : Vector3.Lerp(_cam.transform.position, from, 0.06f);
                    View(_cam.transform.position, _aim + Vector3.up * 1.7f, 48f);
                    var every = stage == IpupiaraMind.Stage.Swim ? 18 : stage == IpupiaraMind.Stage.Wade ? 24 : 9;
                    if (moved || since % every == 0) yield return Shot($"chegada-{++shot:000}-{stage}");
                    yield return null;
                    // Out of the sand its tail may already be on the way: the stance between the two lasts a single frame.
                    if (stage == IpupiaraMind.Stage.Fight || stage == IpupiaraMind.Stage.Blow) break;
                }

                Vector3 one = Ground(IpupiaraFight.RiseU, IpupiaraFight.RiseV), two = Ground(IpupiaraFight.DiveU, IpupiaraFight.DiveV);
                Expect(Flat(rose - one) < 1f, $"ergue-se do mar no lugar do dono (a {Flat(rose - one):F2} m)");
                Expect(Flat(dived - two) < 1f, $"entra na areia no lugar do dono (a {Flat(dived - two):F2} m)");
                Expect(order.StartsWith("Rise Wade Dive Tunnel Tremble Burst "), "nada, ergue-se, anda, mergulha na areia e sai debaixo do herói (" + order + ")");
            }

            private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

            /// <summary>He leaves the beach: it goes under, waits, goes back to the sea and heals.</summary>
            private IEnumerator Flight()
            {
                Beast(893f, 747f, 250f);
                _mind.Obeying = false;
                _brain.Health.TakeDamage(400f, Element.None);
                Put(836f, 747f, 90f);
                var seen = "";
                var stage = _mind.Now;
                for (var i = 0; i < 1500 && _mind.Now != IpupiaraMind.Stage.Hidden; i++)
                {
                    if (stage != _mind.Now) seen += (stage = _mind.Now) + " ";
                    _hero.StandAt(Ground(836f, 747f), 90f);
                    View(_hero.Feet + new Vector3(-6f, 4f, 0f), _hero.Feet + new Vector3(30f, 0f, 0f), 50f);
                    if (i % 45 == 0) yield return Shot($"fuga-{i / 45 + 1:00}-{_mind.Now}");
                    yield return null;
                }

                Expect(_mind.Now == IpupiaraMind.Stage.Hidden && _brain.Health.Current >= _brain.Health.Max, "sem herói na praia, volta ao mar inteiro (" + seen + ")");
                Expect(_brain.Health.Untouchable == false || _mind.Now == IpupiaraMind.Stage.Hidden, "não fica intocável fora do esconderijo");
            }

            private IEnumerator Cost()
            {
                Time.captureFramerate = 0;
                QualitySettings.vSyncCount = 0;
                Beast(893f, 747f, 250f);
                _brain.enabled = false;
                Stand(5f, -30f);
                Look(-20f, 2f, 9f, 1.8f, 50f);
                var text = "";
                foreach (var shown in new[] { true, false, true, false })
                {
                    _actor.Shown = shown;
                    for (var i = 0; i < 40; i++) yield return null;
                    float all = 0f, worst = 0f;
                    for (var i = 0; i < 200; i++)
                    {
                        yield return null;
                        all += Time.unscaledDeltaTime;
                        worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                    }

                    text += $"{(shown ? "com" : "sem")} {all / 200f * 1000f:F2} ms (pior {worst * 1000f:F1}); ";
                }

                Debug.Log("Ipupiara: custo do quadro: " + text);
                _actor.Shown = true;
                _brain.enabled = true;
                Time.captureFramerate = 30;
            }

            private IEnumerator Fight()
            {
                Beast(900f, 747f, 267f);
                Put(886f, 748f, 90f);
                yield return null;
                _hero.CameraRig.enabled = true;
                _hud.enabled = true;
                _hero.CameraRig.Face(90f);
                _mind.Obeying = false;
                var did = "";
                void Note(string what, bool guarded) => did += what + " ";
                _mind.Reached += Note;
                var stages = new HashSet<IpupiaraMind.Stage>();
                var plans = new HashSet<string>();
                var dazed = false;
                for (var i = 0; i < 2700 && !_brain.Health.IsDead; i++)
                {
                    stages.Add(_mind.Now);
                    if (_mind.Now == IpupiaraMind.Stage.Blow) plans.Add(_mind.Move.ToString());
                    // The hero walks toward it and strikes now and then: here only its life is worn down, evenly.
                    if (i % 30 == 29 && !_mind.Brain.IsBuried) _brain.Health.TakeDamage(_brain.Health.Max / 34f, Element.None, direction: _brain.transform.forward);
                    if (i == 900)
                    {
                        dazed = true;
                        var seconds = 9f;
                        _mind.Staggers(ref seconds);
                    }

                    _person.Health.Heal(20f);
                    if (i % 18 == 0) yield return Shot($"luta-{i / 18 + 1:000}-{_mind.Now}");
                    yield return null;
                    var to = _brain.transform.position - _hero.Feet;
                    if (i % 60 == 0 && !_brain.IsBuried) _hero.CameraRig.Face(Quaternion.LookRotation(new Vector3(to.x, 0f, to.z)).eulerAngles.y);
                }

                _mind.Reached -= Note;
                Expect(_brain.Health.IsDead, $"cai em luta ({string.Join(" ", stages)}; golpes {string.Join(" ", plans)}; acertos {did})");
                Expect(stages.Contains(IpupiaraMind.Stage.Rage) && _mind.Furious, "enfurece à meia vida");
                Expect(!dazed || stages.Contains(IpupiaraMind.Stage.Down), "atordoa quando o equilíbrio acaba");
                _hero.CameraRig.enabled = false;
                // From the side with nothing in the way.
                var side = 56f;
                foreach (var yaw in new[] { 56f, 90f, 124f, -56f, -90f, -124f, 20f, 160f, 0f, 180f })
                {
                    Look(yaw, 3.4f, 13f, 1.2f, 46f);
                    side = yaw;
                    if (!Physics.SphereCast(_cam.transform.position, 0.8f, _cam.transform.forward, out _, 9f, ~4, QueryTriggerInteraction.Ignore)) break;
                }

                for (var i = 0; i < 350; i++)
                {
                    Look(side, 3.4f, 13f, 1.2f, 46f);
                    if (i % 15 == 0) yield return Shot($"queda-{i / 15 + 1:00}");
                    yield return null;
                }

                Expect(_actor == null || _actor.IsDust, "o corpo vira areia e some");
            }
        }
    }
}
