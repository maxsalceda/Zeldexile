using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot chefe.png -zxmapinguari": the Mapinguari in the built game. "-zxparte a,b" runs only some of: "modelo"
    /// (views beside the hero, on the mesa, at night), "clipes" (six moments of each motion), "golpes" (each blow against a hero who
    /// stands still: all must reach him), "raio" (the three figures of the prism), "luta" (the fight on its own, half
    /// life, defeat, dust), "espada" (the sword in the stone: the place, the pull while he lives, the pull after he fell, the empty stone). Exits with code 1 if
    /// anything of that fails.
    /// </summary>
    internal static class MapinguariCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxmapinguari", path => new Session(path).Run());

        private sealed class Session
        {
            private readonly string _stem;
            private readonly List<string> _errors = new List<string>();
            private RegionWorld _world;
            private PlayerMotor _hero;
            private PlayerCharacter _kaya;
            private Camera _cam;
            private EnemyBrain _brain;
            private MapinguariMind _mind;
            private MapinguariActor _actor;
            private UI.GameHud _hud;
            private float _fov;

            internal Session(string path) => _stem = System.IO.Path.ChangeExtension(path, null);

            private static bool Wanted(string part)
            {
                var args = Environment.GetCommandLineArgs();
                var at = Array.IndexOf(args, "-zxparte");
                return at < 0 || at + 1 >= args.Length || Array.IndexOf(args[at + 1].Split(','), part) >= 0;
            }

            private void Expect(bool ok, string what)
            {
                if (ok) Debug.Log("Mapinguari: certo: " + what);
                else
                {
                    _errors.Add(what);
                    Debug.LogError("Mapinguari: FALHOU: " + what);
                }
            }

            internal IEnumerator Run()
            {
                yield return new WaitForSecondsRealtime(4f);
                _world = RegionWorld.Current;
                _cam = Camera.main;
                _mind = MapinguariMind.Current;
                if (_world == null || _world.Motor == null || _cam == null || _mind == null)
                {
                    Debug.LogError("Mapinguari: faltam o vale, o herói ou o chefe.");
                    Application.Quit(1);
                    yield break;
                }

                _brain = _mind.Brain;
                _actor = _brain.GetComponent<MapinguariActor>();
                _hero = _world.Motor;
                _kaya = _hero.GetComponent<PlayerCharacter>();
                _hud = UnityEngine.Object.FindAnyObjectByType<UI.GameHud>();
                foreach (var other in new List<EnemyBrain>(EnemyBrain.Active)) if (other != _brain) other.enabled = false;
                _hero.CameraRig.enabled = false;
                _hud.enabled = false;
                _fov = _cam.fieldOfView;
                Time.captureFramerate = 30;
                AtmosphereController.Current.Clock.SetHour(10f);
                Debug.Log($"Mapinguari: vida {_brain.Health.Max}, ataque {_brain.Attack}, em {_brain.transform.position}");
                _kaya.Health.SetMax(20000f, true);
                if (Wanted("modelo")) yield return Model();
                if (Wanted("clipes")) yield return ClipsOf();
                if (Wanted("golpes")) yield return Blows();
                if (Wanted("raio")) yield return Rays();
                if (Wanted("espada")) yield return Sword();
                if (Wanted("luta")) yield return Fight();
                Time.captureFramerate = 0;
                Debug.Log(_errors.Count == 0 ? "Mapinguari: tudo certo." : "Mapinguari: " + _errors.Count + " falhas: " + string.Join("; ", _errors));
                yield return new WaitForSecondsRealtime(1f);
                Application.Quit(_errors.Count == 0 ? 0 : 1);
            }

            private IEnumerator Shot(string name)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(_stem + "-" + name + ".png");
                yield return null;
            }

            private void Look(float yaw, float height, float distance, float target, float fov)
            {
                var t = _brain.transform;
                var at = t.position + Vector3.up * target;
                var from = at + Quaternion.Euler(0f, t.eulerAngles.y + yaw, 0f) * Vector3.forward * distance + Vector3.up * (height - target);
                var floor = _world.GroundY(from) + 0.5f;
                if (from.y < floor) from.y = floor;
                _cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                _cam.fieldOfView = fov;
            }

            private void Stand(float metres, float yaw = 0f)
            {
                var t = _brain.transform;
                var way = Quaternion.Euler(0f, t.eulerAngles.y + yaw, 0f) * Vector3.forward;
                var p = t.position + way * metres;
                var body = _hero.GetComponent<CharacterController>();
                body.enabled = false;
                _hero.transform.SetPositionAndRotation(_world.WorldAt(p.x - _world.Origin.x, p.z - _world.Origin.z, 0.05f), Quaternion.LookRotation(-way));
                body.enabled = true;
            }

            /// <summary>The giant back at home, whole and calm, minding only what it is asked.</summary>
            private IEnumerator Reset(bool obeying)
            {
                _mind.Obeying = obeying;
                _brain.enabled = false;
                var body = _brain.GetComponent<CharacterController>();
                body.enabled = false;
                _brain.transform.SetPositionAndRotation(_brain.Home, Quaternion.Euler(0f, MapinguariFight.HomeYaw, 0f));
                body.enabled = true;
                yield return null;
                _brain.enabled = true;
            }

            private IEnumerator Model()
            {
                _brain.enabled = false;
                Stand(3.4f, -34f);
                _actor.Held = (MapinguariActor.Motion.Idle, 0.12f);
                var views = new[] { (-22f, 1.7f, 13f, 3.1f, 34f), (28f, 1.6f, 9f, 3.4f, 38f), (180f, 3.6f, 13f, 3.0f, 34f), (90f, 3f, 13f, 3f, 34f), (-12f, 5.2f, 4.6f, 5.0f, 38f), (10f, 9f, 46f, 3f, 40f), (-150f, 12f, 40f, 4f, 40f) };
                for (var i = 0; i < views.Length; i++)
                {
                    var (yaw, height, distance, target, fov) = views[i];
                    Look(yaw, height, distance, target, fov);
                    yield return null;
                    yield return null;
                    yield return Shot("modelo-" + (i + 1));
                }

                AtmosphereController.Current.Clock.SetHour(22f);
                Look(-22f, 1.7f, 11f, 3.4f, 36f);
                for (var i = 0; i < 40; i++) yield return null;
                yield return Shot("noite");
                AtmosphereController.Current.Clock.SetHour(10f);
                for (var i = 0; i < 30; i++) yield return null;
                _actor.Held = null;
                _brain.enabled = true;
            }

            private IEnumerator ClipsOf()
            {
                _brain.enabled = false;
                Stand(14f, 60f);
                foreach (MapinguariActor.Motion motion in Enum.GetValues(typeof(MapinguariActor.Motion)))
                {
                    Look(52f, 4f, 15f, 2.8f, 42f);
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
                yield return Reset(true);
                foreach (GiantMove move in Enum.GetValues(typeof(GiantMove)))
                foreach (var far in new[] { false, true })
                {
                    var reached = "";
                    void Note(string what, bool guarded) => reached += what + " ";
                    _mind.Reached += Note;
                    var metres = move == GiantMove.Bash ? 3.0f : move == GiantMove.Stomp ? 4f : move == GiantMove.Thrust ? 6.5f : 5f;
                    // And at the end of the reach from which it chooses the blow.
                    if (far) metres = MapinguariFight.Blow(move).Far - 0.1f;
                    Stand(metres);
                    _mind.Ask(move);
                    var life = _kaya.Health.Current;
                    var begun = false;
                    int after = 0, shot = 0;
                    for (var i = 0; i < 330 && after < 75; i++)
                    {
                        // He stands still: whatever pushes him, he is back in place until the blow starts.
                        if (!begun) Stand(metres);
                        begun |= _mind.Now == MapinguariMind.Stage.Blow && _mind.Move == move;
                        if (begun)
                        {
                            Look(58f, 3.2f, 15f, 2.4f, 44f);
                            if (after % 9 == 0) yield return Shot($"golpe-{move}{(far ? "-longe" : "")}-{++shot}");
                            after++;
                        }

                        yield return null;
                    }

                    _mind.Reached -= Note;
                    Expect(begun && reached.Length > 0 && (!MapinguariFight.IsSword(move) || life - _kaya.Health.Current >= MapinguariFight.SwordLeast), $"{move} acerta o herói parado a {metres} m (tirou {life - _kaya.Health.Current:F0}, {reached})");
                    for (var i = 0; i < 60; i++) yield return null;
                }
            }

            private IEnumerator Rays()
            {
                yield return Reset(true);
                foreach (PrismDance dance in Enum.GetValues(typeof(PrismDance)))
                {
                    var hits = 0;
                    void Note(string what, bool guarded) { if (what == "raio") hits++; }
                    _mind.Reached += Note;
                    Stand(13f);
                    _mind.Ask(dance);
                    var most = 0;
                    var shot = 0;
                    var lit = 0;
                    var burnt = 0f;
                    float left = 0f, right = 0f, apart = 0f;
                    var life = _kaya.Health.Current;
                    for (var i = 0; i < 540; i++)
                    {
                        // High in front of the giant, so the circle on the ground is seen.
                        var t = _brain.transform;
                        var eye = t.position + Quaternion.Euler(0f, MapinguariFight.HomeYaw + 62f, 0f) * Vector3.forward * 27f + Vector3.up * 17f;
                        _cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(t.position + Quaternion.Euler(0f, MapinguariFight.HomeYaw, 0f) * Vector3.forward * 9f - eye));
                        _cam.fieldOfView = 58f;
                        if (_mind.RayOnHim) burnt += Time.deltaTime;
                        if (_mind.Beams.Burning)
                        {
                            most = Mathf.Max(most, _mind.Beams.Count);
                            apart = Mathf.Max(apart, Vector3.Distance(_mind.Beams.EyeAt, _brain.GetComponentInChildren<MapinguariActor>().Eye.position));
                            for (var ray = 0; ray < _mind.Beams.Count; ray++)
                            {
                                var side = Vector3.SignedAngle(t.forward, Vector3.ProjectOnPlane(_mind.Beams.End(ray) - t.position, Vector3.up), Vector3.up);
                                left = Mathf.Min(left, side);
                                right = Mathf.Max(right, side);
                            }

                            if (lit++ % 22 == 0)
                            {
                                yield return Shot($"raio-{dance}-{++shot}");
                                // And from the hero's side, where the eye is seen.
                                var low = t.position + Quaternion.Euler(0f, MapinguariFight.HomeYaw + 24f, 0f) * Vector3.forward * 17f + Vector3.up * 3.2f;
                                _cam.transform.SetPositionAndRotation(low, Quaternion.LookRotation(t.position + Vector3.up * 3.6f - low));
                                if (shot % 3 == 1) yield return Shot($"raio-{dance}-olho-{shot}");
                            }
                        }
                        else if (_mind.Now == MapinguariMind.Stage.Gather && i % 14 == 0) yield return Shot($"raio-{dance}-aviso");
                        else if (lit > 0) break;
                        yield return null;
                    }

                    _mind.Reached -= Note;
                    Expect(most >= 7, $"o raio {dance} sai em {most} direções");
                    Expect(apart < 0.05f, $"o raio {dance} nasce no olho (a {apart:F2} m)");
                    Expect(left < -25f && right > 25f, $"o raio {dance} varre de {left:F0} a {right:F0} graus");
                    Expect(hits > 0, $"o raio {dance} alcança o herói parado");
                    Expect(burnt >= 0.5f && Mathf.Abs((life - _kaya.Health.Current) / burnt - MapinguariFight.RayPerSecond) < 6f,
                        $"o raio {dance} tira {(life - _kaya.Health.Current) / Mathf.Max(0.01f, burnt):F0} de vida por segundo de contato ({burnt:F1} s)");
                }
            }

            private void SeeStone(float yaw, float height, float distance, float target, float fov)
            {
                var stone = StoneSword.Current.Stone;
                var at = stone.position + Vector3.up * target;
                var from = at + Quaternion.Euler(0f, stone.eulerAngles.y + yaw, 0f) * Vector3.forward * distance + Vector3.up * (height - target);
                from.y = Mathf.Max(from.y, _world.GroundY(from) + 0.4f);
                _cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                _cam.fieldOfView = fov;
            }

            private IEnumerator Sword()
            {
                var sword = StoneSword.Current;
                Expect(sword != null && sword.Blade != null, "a espada está na pedra");
                if (sword == null || sword.Blade == null) yield break;
                var clock = AtmosphereController.Current.Clock;
                yield return Reset(true);
                _brain.enabled = false;
                Stand(20f, 70f);
                Expect(_world.GetComponentsInChildren<LootBeam>().Length == 0 || sword.GetComponentInChildren<LootBeam>() == null, "nada anuncia a espada");
                foreach (var (name, hour) in new[] { ("dia", 10f), ("tarde", 17.4f), ("noite", 22f) })
                {
                    clock.SetHour(hour);
                    for (var i = 0; i < 40; i++) yield return null;
                    var views = new[] { (12f, 1.5f, 3.2f, 0.75f, 40f), (-68f, 1.4f, 2.9f, 0.7f, 40f), (165f, 1.7f, 3.4f, 0.7f, 40f), (20f, 2.4f, 1.5f, 0.45f, 42f), (150f, 3.2f, 16f, 1.6f, 44f), (-14f, 5.5f, 40f, 2.5f, 40f) };
                    for (var i = 0; i < (hour < 12f ? views.Length : 2); i++)
                    {
                        SeeStone(views[i].Item1, views[i].Item2, views[i].Item3, views[i].Item4, views[i].Item5);
                        for (var w = 0; w < 4; w++) yield return null;
                        yield return Shot($"espada-{name}-{i + 1}");
                    }
                }

                clock.SetHour(10f);
                yield return Reset(true);
                _hud.enabled = true;
                var deaths = 0;
                void Fell(Health _) => deaths++;
                _kaya.Health.Died += Fell;
                void Place()
                {
                    var feet = sword.transform.position + sword.transform.right * 0.55f - sword.transform.forward * 0.75f;
                    _hero.StandAt(_world.WorldAt(feet.x - _world.Origin.x, feet.z - _world.Origin.z, 0.02f), sword.transform.eulerAngles.y);
                }

                // With him alive: a life no blow of the game could end, armour, a shield of time around him. One ray.
                foreach (var armed in new[] { false, true })
                {
                    if (armed) _kaya.TakeUpArms();
                    _kaya.Health.SetMax(20000f, true);
                    _kaya.Health.Defense = 9999;
                    _kaya.Health.MakeInvulnerable(6f);
                    Place();
                    for (var i = 0; i < 20; i++) yield return null;
                    Expect(Interactable.Nearest(_hero.transform.position) == sword, "a tecla de usar alcança a espada");
                    var before = deaths;
                    sword.Interact(_kaya);
                    var stem = armed ? "castigo-armado" : "castigo";
                    var stepped = 0;
                    for (var i = 0; i < 260 && deaths == before; i++)
                    {
                        // From the side of the stone, so that both are seen.
                        SeeStone(i % 2 == 0 ? 118f : 40f, 2.6f, i % 2 == 0 ? 7f : 4.2f, 1.6f, 58f);
                        if (_mind.Now == MapinguariMind.Stage.Doom || i % 6 < 2 && i < 60) yield return Shot($"{stem}-{++stepped:D2}");
                        yield return null;
                    }

                    Expect(deaths == before + 1, "com o guardião vivo, puxar a espada mata de uma vez" + (armed ? ", mesmo com arma e escudo na mão" : ""));
                    Expect(!sword.Drawn && sword.Blade != null, "e a espada continua na pedra");
                    var gone = _hero.transform.position - sword.Stone.position;
                    for (var i = 0; i < 24; i++)
                    {
                        SeeStone(118f, 2.6f, 9f, 2.2f, 58f);
                        if (i % 6 == 0) yield return Shot($"{stem}-depois-{i / 6 + 1}");
                        yield return null;
                    }

                    Debug.Log($"Mapinguari: o herói renasceu a {gone.magnitude:F0} m da pedra");
                    for (var i = 0; i < 60; i++) yield return null;
                    Expect(!sword.Busy && !_hero.Input.Led.HasValue, "o herói recupera os movimentos");
                }

                // With him dead.
                _kaya.Health.Defense = 0;
                _brain.Health.TakeDamage(9999999f, Element.None, true, Vector3.forward);
                for (var i = 0; i < 240 && !_actor.IsDust; i++) yield return null;
                Place();
                for (var i = 0; i < 20; i++) yield return null;
                var had = _kaya.Gear.Items(GearKind.Weapon).Count;
                var died = deaths;
                sword.Interact(_kaya);
                var pulled = 0;
                for (var i = 0; i < 330; i++)
                {
                    SeeStone(i % 2 == 0 ? 74f : 8f, 1.7f, i % 2 == 0 ? 3.0f : 3.8f, 0.95f, 46f);
                    if (i % 5 < 2 && i < 170) yield return Shot($"tira-{++pulled:D2}");
                    yield return null;
                    if (sword.Drawn && i % 60 == 59) break;
                }

                Expect(sword.Drawn && sword.Blade == null, "com o guardião morto, a espada sai da pedra");
                Expect(deaths == died, "e ninguém morre por isso");
                Expect(_kaya.Gear.Items(GearKind.Weapon).Count == had + 1 && _kaya.Gear.Items(GearKind.Weapon)[had].Traits?.Unique?.Id == SwordInStone.Id && _kaya.Gear.Items(GearKind.Weapon)[had].Rarity == ItemRarity.Unique, "ela vai para a mochila como item único");
                Expect(!_hero.Input.Led.HasValue && !sword.Busy, "o herói recupera os movimentos com a espada");
                for (var i = 0; i < 60; i++) yield return null;
                Stand(20f, 70f);
                SeeStone(12f, 1.5f, 3.2f, 0.45f, 40f);
                for (var i = 0; i < 8; i++) yield return null;
                yield return Shot("pedra-vazia-1");
                SeeStone(20f, 2.2f, 1.2f, 0.45f, 42f);
                for (var i = 0; i < 4; i++) yield return null;
                yield return Shot("pedra-vazia-2");
                // Even when he comes back to life.
                _brain.Revive();
                yield return null;
                Expect(sword.Drawn && sword.Blade == null && Interactable.Nearest(sword.transform.position) != sword, "a espada não volta, nem com o guardião de volta");
                _kaya.Health.Died -= Fell;

                // In his hands, then at his belt.
                _kaya.Equip(_kaya.Gear.Items(GearKind.Weapon)[had]);
                _brain.enabled = false;
                for (var i = 0; i < 30; i++) yield return null;
                foreach (var (name, yaw, distance) in new[] { ("frente", 0f, 3.4f), ("esquerda", -90f, 3.4f), ("costas", 180f, 3.4f), ("perto", -62f, 1.5f) })
                {
                    var t = _hero.transform;
                    var at = t.position + Vector3.up * (distance < 2f ? 0.85f : 0.9f);
                    var from = at + Quaternion.Euler(0f, t.eulerAngles.y + yaw, 0f) * Vector3.forward * distance + Vector3.up * 0.25f;
                    _cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                    _cam.fieldOfView = 42f;
                    yield return null;
                    yield return Shot("bainha-" + name);
                }

                // Whole again for whatever comes next: a sword in hand counted his life anew.
                _kaya.Health.SetMax(20000f, true);
                _hud.enabled = false;
                yield return Reset(false);
            }

            private IEnumerator Fight()
            {
                _hud.enabled = true;
                yield return Reset(false);
                Stand(18f);
                var seen = new HashSet<MapinguariMind.Stage>();
                var moves = new HashSet<GiantMove>();
                var hits = 0;
                var early = 0;
                var now = 0;
                void Note(string what, bool guarded)
                {
                    hits++;
                    if (now < 540 && what != "raio") early++;
                    Debug.Log($"Mapinguari luta: {what} alcançou no quadro {now}");
                }
                _mind.Reached += Note;
                var shot = 0;
                float nearest = 99f, farthest = 0f, costliest = 0f, spent = 0f;
                var frames = 0;
                for (var i = 0; i < 2100; i++)
                {
                    now = i;
                    seen.Add(_mind.Now);
                    if (_mind.Now == MapinguariMind.Stage.Blow) moves.Add(_mind.Move);
                    var from = _brain.transform.position - _brain.Home;
                    from.y = 0f;
                    farthest = Mathf.Max(farthest, from.magnitude);
                    // Behind the hero, as the player sees it.
                    var to = _brain.transform.position - _hero.transform.position;
                    to.y = 0f;
                    var eye = _hero.transform.position - to.normalized * 5.5f + Vector3.up * 2.6f + Vector3.Cross(Vector3.up, to.normalized) * 1.2f;
                    eye.y = Mathf.Max(eye.y, _world.GroundY(eye) + 0.6f);
                    _cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(_brain.transform.position + Vector3.up * 2.6f - eye));
                    _cam.fieldOfView = _fov;
                    // He runs off once, so that it has to come after him.
                    if (i == 540) Stand(9f);
                    // A hero who comes back to it after every throw, as one with a sword does.
                    else if (i > 540 && i % 90 == 0 && i < 1900 && to.magnitude > 7f && _mind.Now == MapinguariMind.Stage.Fight) Stand(6f);
                    if (i < 540) nearest = Mathf.Min(nearest, to.magnitude);
                    if (i == 1200) _brain.Health.TakeDamage(_brain.Health.Current - _brain.Health.Max * 0.45f, Element.None, true);
                    if (i == 1930) _brain.Health.TakeDamage(99999f, Element.None, true, -to);
                    if (i % 30 == 0) yield return Shot($"luta-{++shot:D2}");
                    spent += Time.unscaledDeltaTime;
                    costliest = Mathf.Max(costliest, Time.unscaledDeltaTime);
                    frames++;
                    if (i % 60 == 0) Debug.Log($"Mapinguari luta {shot:D2}: {_mind.Now} {_actor.Current} dist={to.magnitude:F1} vida={_brain.Health.Current:F0} herói={_kaya.Health.Current:F0}");
                    yield return null;
                }

                _mind.Reached -= Note;
                Debug.Log($"Mapinguari: fases {string.Join(",", seen)}; golpes {string.Join(",", moves)}; acertos {hits}; mais longe de casa {farthest:F1} m; quadro {spent / Mathf.Max(1, frames) * 1000f:F1} ms");
                Expect(seen.Contains(MapinguariMind.Stage.Rise), "ele percebe o herói e urra");
                Expect(early > 0, $"veio até o herói e o golpeou (a {nearest:F1} m)");
                Expect(moves.Count >= 3, $"usou {moves.Count} golpes diferentes");
                Expect(seen.Contains(MapinguariMind.Stage.Ray), "usou o raio na luta");
                Expect(hits > 0, "acertou o herói");
                Expect(_mind.Furious, "ficou furioso na metade da vida");
                for (var i = 0; i < 90 && !_actor.IsDust; i++) yield return null;
                Expect(_brain.Health.IsDead && _actor.IsDust, "caiu e virou pó");
            }
        }
    }
}
