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
    /// "-zxshot troll.png -zxtroll": the Troll da Lapa in the built game. "-zxparte a,b" runs only some of: "modelo"
    /// (troll-retrato-1..4 from four sides, troll-rosto, troll-escala beside the hero, troll-par-1..2: the two of the
    /// den side by side, the second the first in a mirror and a little smaller, troll-tiers), "clipes"
    /// (troll-[clip file]-1..6: six instants of each of the fourteen clips, from the side and from three quarters in one
    /// picture; the fourth instant of each blow is the contact), "toca" (troll-toca-1..3: by day, one on watch at the
    /// way in and the other by the fire; troll-troca-1..4: the watch changes hands; troll-sentar-1..6: night falls,
    /// they go back to where they sleep and sit down, one a while after the other; troll-sono-1..2: asleep, sitting,
    /// the second with what the game writes over a sleeper; troll-aurora-1..4: morning, one gets up and then the
    /// other; troll-passeio-1..4: each goes to its post of the day; all but toca-1 and sono-2 are seen by an eye of
    /// the capture's own), "luz" (troll-luz-frio-1..4, -fogo-1..4 and -misto-1..4: the hide of the four tiers under the
    /// cold light of the crystals and by the fire, with the hero beside it), "gestos" (troll-atica-a-1..8 and
    /// troll-atica-b-1..8: whoever keeps the fire stirs it by itself, and then the other when its turn comes;
    /// troll-pancada-frio-1..8 and troll-pancada-fogo-1..8: a blow from above meets the floor, seen from beside it;
    /// troll-provoca-1..6: it beats the floor and calls the hero), "luta" (troll-luta-01..: the hero walks
    /// in, the sleeper wakes, gets up and roars, the other wakes to that roar, they come, bring the club down and
    /// across, the hero takes a blow without guarding, steps out from under one, stands against the belly of one,
    /// which steps back, and then cuts them down until they are dust) and "tomba" (troll-tomba-1..7: one of them is
    /// killed where it sleeps, tumbles from where it sits, lies in the light of the fire, turns to dust and leaves
    /// its tusk; -8: then the other one, in its mirror). "-zxquadros N" runs the game at N frames a second instead of 30.
    /// "-zxfilme N" also films "toca", "gestos", "luta" and "tomba", N pictures for each second of the game, in
    /// troll-filme-[part]-00001.jpg on: what stills do not show (a foot that slides, a pose that jumps). It exits with code 1 if the
    /// model, a bone, a texture or a clip is missing, if a clip moves no bone, if there is a goblin in the cave, if
    /// the den does not hold exactly two trolls born on its floor, a right-handed one and a smaller left-handed one,
    /// with ways between their places, if by day they do not keep the way in and the fire or do not change places,
    /// if at nightfall they do not sit down with their bodies, one after the other, or in the morning do not get up
    /// by themselves, one after the other, and walk to their posts, if one spins on its heels (it turns at 150
    /// degrees a second at most and only steps the way it faces), if a sleeper does not wake and get up, does not
    /// roar or does not strike, if both wake, roar or raise the club as one, if one strikes three times in a row with
    /// the other waiting beside it, if neither ever defies the hero, if nobody stirs the fire or the club misses the
    /// embers, if they huddle, if one raises the club
    /// with the hero against its belly, if a blow from above takes no life from a hero standing in its reach, if the
    /// life bar strays from the head, if a troll does not fall, lies inside the rock, does not turn to dust or
    /// leaves its tusk before that, or if one killed in its sleep stands up before it falls or its club
    /// leaves the place where it lay. What it measured is in the log, in the lines that start with "[troll]".
    /// </summary>
    internal static class TrollCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxtroll", path => new Session(path).Run());

        /// <summary>How long each clip was agreed to last with Tools/Troll (s), in the order of <see cref="TrollActor.Motion"/>.</summary>
        private static readonly float[] Agreed = { 7.5f, 4.6f, 1.8f, 1.0f, 2.4f, 2.0f, 2.6f, 2.3f, 0.7f, 2.4f, 5.2f, 3.2f, 5.0f, 2.4f };

        private static readonly string[] Phases = { "chega", "recua", "apanha", "desvia", "encosta", "revida", "vira pó" };

        private static Vector3 Way(float bearing) => Quaternion.Euler(0f, bearing, 0f) * Vector3.forward;
        private static float Bearing(Vector3 way) => Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// <summary>A point of the world the way the owner writes it: X, Y, Z of the "cds".</summary>
        private static string Place(Vector3 at)
        {
            var cds = WorldCoords.FromEngine(at.x, at.y, at.z, 0f);
            return new Cds(cds.X, cds.Y, cds.Z).ToString();
        }

        private static void Note(string what) => Debug.Log("[troll] " + what);
        private static void Warn(string what) => Debug.LogWarning("[troll] aviso: " + what);

        private sealed class Session
        {
            /// <summary>Where the corridor opens into the den, seen from the fire (0 is north, clockwise): see CaveWorld.Den.</summary>
            private const float DoorBearing = 120f;
            /// <summary>The brain starts a blow within 2.6 m and lets it land a quarter farther (EnemyBrain.Setup, Troll).</summary>
            private const float Reach = 2.6f * 1.25f;
            /// <summary>How near a sleeping troll hears a hero as loud as anybody: half of the 3.5 m it hears awake. Quiet clothes shorten it.</summary>
            private const float SleepingEar = 1.75f;
            /// <summary>The fastest a troll comes round (EnemyBrain.HeavyTurn, degrees a second), with a tenth to spare for the measuring.</summary>
            private const float TurnLimit = 150f * 1.1f;
            /// <summary>The most a troll may come round with a blow on its way: 45 degrees a second for all but the last 0.35 s of the wind-up, and a little over.</summary>
            private const float FollowLimit = 45f * (1.05f - 0.35f) + 3f;
            /// <summary>
            /// With the hero nearer than 1.7 m it steps back before it raises the club (EnemyBrain.Setup, Troll: BlowRoom);
            /// a little less here, for the measuring.
            /// </summary>
            private const float Room = 1.65f;

            private readonly string _stem;
            private readonly List<string> _errors = new List<string>();
            private readonly List<EnemyBrain> _trolls = new List<EnemyBrain>();
            private readonly List<(Vector3 feet, float bearing, float metres)> _spots = new List<(Vector3 feet, float bearing, float metres)>();
            private RegionWorld _world;
            private CaveWorld _cave;
            private PlayerMotor _hero;
            private PlayerCharacter _kaya;
            private ThirdPersonCamera _rig;
            private Camera _cam;
            private UI.GameHud _hud;
            private Transform _stage;
            private Vector3 _centre, _park;
            private float _fov;
            /// <summary>In the fight, the side of the one it watches the view is turned to (-1 or 1), and by how much now (degrees).</summary>
            private float _beside = 1f, _aside;
            /// <summary>
            /// Frames of game time in a second of the capture: 30, or what "-zxquadros N" asks for. A few of them (6, 8)
            /// show that nothing the troll does depends on short frames.
            /// </summary>
            private readonly int _rate = 30;
            /// <summary>Pictures of film for each second of the game ("-zxfilme N"); 0 is no film.</summary>
            private readonly int _filmed;
            private Reel _reel;

            internal Session(string path)
            {
                _stem = System.IO.Path.ChangeExtension(path, null);
                var args = Environment.GetCommandLineArgs();
                var at = Array.IndexOf(args, "-zxquadros");
                if (at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out var rate)) _rate = Mathf.Clamp(rate, 4, 120);
                at = Array.IndexOf(args, "-zxfilme");
                if (at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out var filmed)) _filmed = Mathf.Clamp(filmed, 1, _rate);
            }

            /// <summary>From here on, what the window shows goes to the film of this part of the capture.</summary>
            private void Film(string part)
            {
                if (_filmed <= 0) return;
                if (_reel == null) _reel = new GameObject("Filme da captura").AddComponent<Reel>();
                _reel.Roll(_stem + "-filme-" + part, Mathf.Max(1, Mathf.RoundToInt(_rate / (float)_filmed)));
            }

            /// <summary>From here on, how still the feet of the two stay on the ground while they carry them.</summary>
            private void Tread()
            {
                foreach (var troll in _trolls)
                {
                    if (!troll.TryGetComponent<Soles>(out var soles)) soles = troll.gameObject.AddComponent<Soles>();
                    soles.Begin(troll);
                }
            }

            private void Trod(string part)
            {
                var all = new List<float>();
                for (var i = 0; i < _trolls.Count; i++)
                    if (_trolls[i] != null && _trolls[i].TryGetComponent<Soles>(out var soles))
                    {
                        Note($"pés em {part}, troll {Who(i)}: {soles.Tell(all)}");
                        soles.enabled = false;
                    }

                if (all.Count < 8)
                {
                    Note($"pés em {part}: só {all.Count} apoios, pouco para julgar");
                    return;
                }

                all.Sort();
                var dragged = all.FindAll(slip => slip > 0.12f).Count;
                Expect(all[all.Count / 2] < 0.05f && dragged <= all.Count / 8f,
                    $"o pé que apoia fica onde pisou ({part}: {all[all.Count / 2] * 100f:F1} cm no meio da lista de {all.Count} apoios, {dragged} acima de 12 cm)");
            }

            /// <summary>So many seconds of game time, in frames of the capture.</summary>
            private int Sec(float seconds) => Mathf.Max(1, Mathf.RoundToInt(seconds * _rate));

            /// <summary>The two of the den, the way the log tells them apart: A is the right-handed one, B the left-handed.</summary>
            private static string Who(int i) => i == 0 ? "A" : "B";

            private static Vector3 Level(Vector3 way)
            {
                way.y = 0f;
                return way;
            }

            private static bool Wanted(string part)
            {
                var args = Environment.GetCommandLineArgs();
                var at = Array.IndexOf(args, "-zxparte");
                return at < 0 || at + 1 >= args.Length || Array.IndexOf(args[at + 1].Split(','), part) >= 0;
            }

            private void Expect(bool ok, string what)
            {
                if (ok) Debug.Log("[troll] certo: " + what);
                else
                {
                    _errors.Add(what);
                    Debug.LogError("[troll] FALHOU: " + what);
                }
            }

            private static string Has(bool there) => there ? "sim" : "não";

            private void Hud(bool on)
            {
                if (_hud != null) _hud.enabled = on;
            }

            private float Life() => _kaya.Health.Current + _kaya.Health.Temporary + _kaya.Health.Ward.Current;

            private static void Halt()
            {
                Time.captureFramerate = 0;
                PlayerInputReader.ScriptedMove = null;
                PlayerInputReader.ScriptedLook = Vector2.zero;
            }

            private static IEnumerator Frames(int count)
            {
                for (var i = 0; i < count; i++) yield return null;
            }

            private IEnumerator Shot(string name)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(_stem + "-" + name + ".png");
                yield return null;
            }

            /// <summary>
            /// Runs the parts one inside the other by hand. Left to the engine, an exception in any of them would only stop
            /// its routine and leave the window open for ever, with whoever started the capture waiting for a code that
            /// never comes: here it ends the game with code 1.
            /// </summary>
            internal IEnumerator Run()
            {
                var stack = new Stack<IEnumerator>();
                stack.Push(Steps());
                while (stack.Count > 0)
                {
                    var top = stack.Peek();
                    bool more;
                    var broken = false;
                    try
                    {
                        more = top.MoveNext();
                    }
                    catch (Exception error)
                    {
                        more = false;
                        broken = true;
                        Debug.LogError("[troll] FALHOU: a captura parou em um erro: " + error);
                    }

                    if (broken)
                    {
                        Halt();
                        Application.Quit(1);
                        yield break;
                    }

                    if (!more) stack.Pop();
                    else if (top.Current is IEnumerator inner) stack.Push(inner);
                    else yield return top.Current;
                }
            }

            private IEnumerator Steps()
            {
                yield return new WaitForSecondsRealtime(4f);
                _world = RegionWorld.Current;
                _cam = Camera.main;
                _cave = _world != null ? _world.Cave : null;
                if (_world == null || _world.Motor == null || _world.Player == null || _cam == null || _cave == null || AtmosphereController.Current == null)
                {
                    Debug.LogError("[troll] FALHOU: a captura precisa do vale, do herói, da câmera e da Lapa da Mãe-d'Água.");
                    Application.Quit(1);
                    yield break;
                }

                _hero = _world.Motor;
                _kaya = _world.Player;
                _rig = _hero.CameraRig;
                _hud = UnityEngine.Object.FindAnyObjectByType<UI.GameHud>();
                _fov = _cam.fieldOfView;
                // The doorstep of the cave is level and kept free of trees: the stage of the close views, in daylight. Near
                // the mouth, so that the two lamp posts at the foot of the doorstep stand beside or behind every camera.
                _centre = _world.WorldAt(LapaSite.MouthU, LapaSite.MouthV - 5f);
                _park = _world.WorldAt(LapaSite.MouthU - 3f, LapaSite.MouthV - 20f, 0.05f);
                Time.captureFramerate = _rate;
                if (_rate != 30) Note($"a captura corre a {_rate} quadros por segundo de jogo (-zxquadros), em vez de 30");
                AtmosphereController.Current.Set(10f, WeatherKind.Clear);
                foreach (var other in new List<EnemyBrain>(EnemyBrain.Active)) other.enabled = false;
                yield return Frames(3);

                var tiers = "";
                foreach (EnemyTier tier in Enum.GetValues(typeof(EnemyTier)))
                    tiers += $" {EnemyStats.TierName(tier)} {EnemyStats.HealthOf(EnemyFamily.Troll, tier)}/{EnemyStats.AttackOf(EnemyFamily.Troll, tier)}";
                Note($"herói {BuildCapture.Hero ?? "kaya"} com {Life():F0} de vida; vida/ataque do troll por tier:{tiers}");

                var body = Art();
                var home = (Wanted("toca") || Wanted("luz") || Wanted("gestos") || Wanted("luta") || Wanted("tomba")) && Census();
                if (body && Wanted("modelo")) yield return Model();
                if (body && Wanted("clipes")) yield return Clips();
                if (_stage != null) UnityEngine.Object.Destroy(_stage.gameObject);
                if (home && Wanted("toca"))
                {
                    Film("toca");
                    Tread();
                    yield return Den();
                    Trod("toca");
                }

                if (home && Wanted("luz")) yield return Light();
                if (home && Wanted("gestos"))
                {
                    Film("gestos");
                    yield return Gestures();
                }

                if (home && Wanted("luta"))
                {
                    Film("luta");
                    Tread();
                    yield return Fight();
                    Trod("luta");
                }

                if (home && Wanted("tomba"))
                {
                    Film("tomba");
                    yield return Tumble();
                }


                if (_reel != null) _reel.enabled = false;
                Halt();
                Debug.Log(_errors.Count == 0 ? "[troll] tudo certo." : $"[troll] {_errors.Count} falhas: " + string.Join("; ", _errors));
                yield return new WaitForSecondsRealtime(1f);
                Application.Quit(_errors.Count == 0 ? 0 : 1);
            }

            // ------------------------------------------------------------ what there is to show

            /// <summary>What the body needs from Resources. False when there is no model to put on a stage.</summary>
            private bool Art()
            {
                var prefab = Resources.Load<GameObject>("Models/Skinned/troll");
                Expect(prefab != null, "o modelo está em Resources/Models/Skinned/troll");

                var missing = new List<string>();
                foreach (TrollActor.Motion motion in Enum.GetValues(typeof(TrollActor.Motion)))
                {
                    var clip = TrollActor.ClipOf(motion);
                    var file = "troll_" + TrollActor.FileOf(motion);
                    if (clip == null)
                    {
                        missing.Add(file);
                        continue;
                    }

                    var agreed = Agreed[(int)motion];
                    Note($"clipe {file}: {clip.length:F2} s (o combinado é {agreed:F1} s)");
                    if (Mathf.Abs(clip.length - agreed) > 0.15f) Warn($"{file} dura {clip.length:F2} s e o combinado é {agreed:F1} s");
                }

                Expect(missing.Count == 0, missing.Count == 0
                    ? "os catorze clipes estão em Resources/Models/Skinned/Animacoes"
                    : "os catorze clipes estão em Resources/Models/Skinned/Animacoes (faltam " + string.Join(", ", missing) + ")");
                // The brain lands the blow, opens the roar and drops the body at fixed instants: the clip has to get there.
                Lasts(TrollActor.Motion.Smash, TrollActor.Contact, "o porrete chegar");
                Lasts(TrollActor.Motion.Sweep, TrollActor.Contact, "o porrete passar");
                Lasts(TrollActor.Motion.Notice, TrollActor.RoarAt, "a boca abrir");
                Lasts(TrollActor.Motion.Death, TrollActor.FallAt, "o corpo chegar ao chão");
                if (prefab == null) return false;

                bool near = false, far = false, nearGear = false, farGear = false;
                foreach (var skin in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var gear = skin.name.Contains("pecas");
                    if (skin.name.EndsWith("_lod"))
                    {
                        if (gear) farGear = true;
                        else far = true;
                    }
                    else if (gear) nearGear = true;
                    else near = true;
                }

                Expect(near && far && nearGear && farGear,
                    $"o modelo traz as quatro malhas (troll {Has(near)}, troll_lod {Has(far)}, troll_pecas {Has(nearGear)}, troll_pecas_lod {Has(farGear)})");
                var rig = prefab.transform.Find("troll_rig");
                Expect(rig != null, "a armadura troll_rig é filha direta do modelo");
                if (rig != null && rig.Find("raiz") == null) Warn("o osso raiz não é filho direto de troll_rig: os clipes começam nele");
                var bones = new HashSet<string>();
                foreach (var bone in prefab.GetComponentsInChildren<Transform>(true)) bones.Add(bone.name);
                foreach (var bone in new[] { "raiz", "cabeca", "ponta" }) Expect(bones.Contains(bone), "o modelo tem o osso " + bone);
                foreach (var bone in new[] { "mandibula", "arma" })
                    if (!bones.Contains(bone)) Warn("o modelo não tem o osso " + bone + " (o código não depende dele)");
                Expect(Resources.Load<Texture2D>("Models/Skinned/troll_cor") != null, "a textura troll_cor está em Resources/Models/Skinned");
                Expect(Resources.Load<Texture2D>("Models/Skinned/troll_pecas") != null, "a textura troll_pecas está em Resources/Models/Skinned");
                return true;
            }

            private void Lasts(TrollActor.Motion motion, float instant, string until)
            {
                var clip = TrollActor.ClipOf(motion);
                if (clip == null) return;
                Expect(clip.length >= instant, $"troll_{TrollActor.FileOf(motion)} dura até {until}, aos {instant:F2} s (dura {clip.length:F2} s)");
            }

            /// <summary>Who lives in the cave. False when the den cannot be shown: not two trolls, or one without a body.</summary>
            private bool Census()
            {
                _trolls.Clear();
                var empty = 0;
                foreach (var troll in _cave.Trolls)
                {
                    if (troll == null) empty++;
                    else _trolls.Add(troll);
                }

                int goblins = 0, kin = 0;
                foreach (var brain in UnityEngine.Object.FindObjectsByType<EnemyBrain>(FindObjectsInactive.Include))
                {
                    if (brain.Family == EnemyFamily.Troll) kin++;
                    if (brain.Family != EnemyFamily.Goblin) continue;
                    if (!_cave.Air(brain.transform.position + Vector3.up) && !_cave.Air(brain.Home + Vector3.up)) continue;
                    goblins++;
                    Note($"goblin dentro da caverna: {brain.DisplayName} em {Place(brain.transform.position)}");
                }

                Expect(goblins == 0, $"não há goblin dentro da caverna (há {goblins})");
                Expect(_trolls.Count == 2 && empty == 0 && kin == 2,
                    $"a toca tem exatamente 2 trolls (na lista da caverna {_cave.Trolls.Count}, vazios {empty}, no vale inteiro {kin})");
                var whole = _trolls.Count == 2;
                var fire = _cave.DenFire;
                Note($"fogo da toca em {Place(fire)}");
                foreach (var troll in _trolls)
                {
                    // Where it was born, not where it is: by day it strolls around its place.
                    var home = troll.Home;
                    var probe = home + Vector3.up * 0.5f;
                    var floor = _cave.FloorY(probe);
                    // FloorY gives the height back untouched where no rock lies under the point.
                    var found = floor < probe.y - 0.01f;
                    var above = home.y - floor;
                    var away = Flat(home, fire);
                    Note($"{troll.DisplayName} mora em {Place(home)}: vida {troll.Health.Max:F0}, ataque {troll.Attack}, a {away:F2} m do fogo, {above:F2} m acima do chão da toca");
                    Expect(found && above > -0.1f && above < 0.4f && _cave.Air(home + Vector3.up * 1.3f) && away > 1.5f && away < 6f && Mathf.Abs(home.y - fire.y) < 1.2f,
                        $"o troll de {Place(home)} nasceu no chão da toca, junto ao fogo");
                    // Goblins lived here before: nothing says that the rock leaves room for somebody 2.6 m tall.
                    var roof = Roof(new Vector3(home.x, floor, home.z));
                    Note($"teto da toca a {roof:F2} m do chão em {Place(home)}; o troll tem {TrollDen.Height:F1} m de altura");
                    if (roof < TrollDen.Height + 0.1f) Warn($"o troll de {Place(home)} não cabe de pé onde mora: o teto fica a {roof:F2} m do chão");
                    var actor = troll.GetComponent<TrollActor>();
                    Expect(actor != null, $"o troll de {Place(home)} tem corpo");
                    whole &= actor != null;
                }

                // Who keeps their day: the places have to be within walking of one another, for a body of that width.
                var watch = _cave.DenWatch;
                Expect(watch != null && watch.Ready(), "os lugares dos dois (onde dormem, o fogo, a vigia) se ligam por caminhos livres de rocha"
                                                       + (watch != null && !watch.Sound ? " (" + watch.Trouble + ")" : ""));
                if (watch == null || !whole) return false;
                Note($"toca: a vigia fica em {Place(watch.WatchPost)}, olhando para {Place(watch.Mouth)}; {watch.Ways} trechos de chão livres entre os lugares deles");
                var left = 0;
                for (var i = 0; i < _trolls.Count; i++)
                {
                    var troll = _trolls[i];
                    var actor = troll.GetComponent<TrollActor>();
                    if (actor.LeftHanded) left++;
                    var visual = troll.transform.Find("Visual");
                    var size = visual != null ? visual.localScale.y : 1f;
                    var room = actor.RoomBehind(troll.Home, troll.HomeFacing);
                    Note($"troll {Who(i)}: {(actor.LeftHanded ? "canhoto" : "destro")}, {size * 100f:F0}% do tamanho, dorme em {Place(troll.Home)} virado para o rumo {Mathf.Repeat(troll.HomeFacing.eulerAngles.y, 360f):F0} "
                         + $"e cuida do fogo em {Place(watch.FirePost(troll))}; atrás de onde dorme há {room:F2} m de chão sem pedra");
                    Expect(room >= 2.29f, $"onde o troll {Who(i)} dorme, o chão atrás dele está livre de pedra para o corpo tombar ({room:F2} m; ele precisa de 2,30 m)");
                }

                Expect(left == 1 && _trolls.Count == 2 && !_trolls[0].GetComponent<TrollActor>().LeftHanded,
                    $"os dois não são o mesmo troll duas vezes: o primeiro é destro e o segundo, canhoto e menor (canhotos: {left})");
                return whole;
            }

            /// <summary>How far above a point of the floor the rock of the ceiling is (m); 12 where there is none that near.</summary>
            private static float Roof(Vector3 floor)
            {
                var nearest = 12f;
                // From a little above the floor, so that the floor itself is never what the ray meets.
                foreach (var hit in Physics.RaycastAll(floor + Vector3.up * 0.3f, Vector3.up, nearest - 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    if (hit.collider is MeshCollider) nearest = Mathf.Min(nearest, hit.distance + 0.3f);
                return nearest;
            }

            // ------------------------------------------------------------ the stage in daylight

            /// <summary>A troll of the capture's own, standing still wherever it is put.</summary>
            private EnemyBrain Raise(Vector3 at, float yaw, EnemyTier tier, int which = 0)
            {
                if (_stage == null) _stage = new GameObject("Palco do troll").transform;
                var troll = TrollDen.Spawn(_stage, at + Vector3.up * 0.02f, yaw, null, tier, which);
                if (troll != null) troll.enabled = false;
                return troll;
            }

            /// <summary>The camera at a bearing and a distance from what it looks at, never under the ground.</summary>
            private void Eye(Vector3 focus, float bearing, float metres, float rise, float fov)
            {
                var from = focus + Way(bearing) * metres + Vector3.up * rise;
                from.y = Mathf.Max(from.y, _world.GroundY(from) + 0.4f);
                _cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(focus - from));
                _cam.fieldOfView = fov;
            }

            /// <summary>How high the skin of the body reaches above the feet in the pose it has now (m).</summary>
            private static float Top(EnemyBrain troll)
            {
                var top = float.NaN;
                foreach (var skin in troll.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (skin.sharedMesh == null || skin.name.Contains("pecas") || skin.name.EndsWith("_lod")) continue;
                    var mesh = new Mesh();
                    skin.BakeMesh(mesh, true);
                    foreach (var point in mesh.vertices)
                    {
                        var up = skin.transform.TransformPoint(point).y - troll.transform.position.y;
                        if (float.IsNaN(top) || up > top) top = up;
                    }

                    UnityEngine.Object.Destroy(mesh);
                }

                return top;
            }

            private IEnumerator Model()
            {
                Hud(false);
                _rig.enabled = false;
                AtmosphereController.Current.Set(10f, WeatherKind.Clear);
                _hero.StandAt(_park, 0f);
                // The camera stays south of it, with the morning sun on its right, and the troll is the one that turns:
                // every side is lit the same way.
                const float eye = 170f;
                var troll = Raise(_centre, eye - 25f, EnemyTier.Red);
                var actor = troll != null ? troll.GetComponent<TrollActor>() : null;
                Expect(actor != null, "o troll nasce com corpo no palco");
                if (actor == null) yield break;
                actor.Held = (TrollActor.Motion.Idle, 0.15f);
                var feet = troll.transform.position;
                // Front and right, right side, back and left, left side.
                var sides = new[] { 25f, 90f, 205f, 270f };
                for (var i = 0; i < sides.Length; i++)
                {
                    troll.transform.rotation = Quaternion.Euler(0f, eye - sides[i], 0f);
                    Eye(feet + Vector3.up * 1.35f, eye, 5.6f, 0.4f, 38f);
                    yield return Frames(3);
                    yield return Shot("retrato-" + (i + 1));
                }

                yield return new WaitForEndOfFrame();
                var top = Top(troll);
                var head = actor.Head != null ? actor.Head.position.y - feet.y : float.NaN;
                Note($"altura parado: topo do corpo a {top:F2} m do chão, osso cabeca a {head:F2} m; a cápsula do jogo tem {TrollDen.Height:F1} m de altura e {TrollDen.Radius:F2} m de raio");
                Expect(top > 2.0f && top < 3.2f, $"o modelo tem a altura da cápsula de 2,6 m (o topo do corpo fica a {top:F2} m)");

                if (actor.Head != null)
                {
                    troll.transform.rotation = Quaternion.Euler(0f, eye - 20f, 0f);
                    Eye(actor.Head.position + Vector3.up * 0.12f, eye, 2.6f, -0.05f, 34f);
                    yield return Frames(3);
                    yield return Shot("rosto");
                }

                // Beside the hero, both facing the camera, he on the side away from the club.
                troll.transform.rotation = Quaternion.Euler(0f, eye, 0f);
                var left = Quaternion.Euler(0f, eye, 0f) * Vector3.left;
                var beside = feet + left * 1.9f;
                beside.y = _world.GroundY(beside) + 0.05f;
                _hero.StandAt(beside, eye);
                Eye(feet + left * 0.95f + Vector3.up * 1.3f, eye, 7f, 0.3f, 38f);
                yield return Frames(20);
                yield return Shot("escala");
                _hero.StandAt(_park, 0f);
                UnityEngine.Object.Destroy(troll.gameObject);

                // The two of the den side by side, from the front and from behind: the second is the first in a mirror
                // (the club in its left hand, the crystals on the other shoulder) and a little smaller.
                var right = Vector3.Cross(Vector3.up, -Way(eye));
                var pair = new List<EnemyBrain>();
                for (var i = 0; i < 2; i++)
                {
                    var at = _centre + right * ((i - 0.5f) * 3.2f);
                    at.y = _world.GroundY(at);
                    var one = Raise(at, eye, EnemyTier.Red, i);
                    if (one == null) continue;
                    var body = one.GetComponent<TrollActor>();
                    if (body != null) body.Held = (TrollActor.Motion.Idle, 0.15f);
                    pair.Add(one);
                }

                Eye(_centre + Vector3.up * 1.35f, eye, 8.2f, 0.4f, 38f);
                yield return Frames(3);
                yield return Shot("par-1");
                yield return new WaitForEndOfFrame();
                if (pair.Count == 2)
                {
                    float first = Top(pair[0]), second = Top(pair[1]);
                    var clubs = new float[2];
                    for (var i = 0; i < 2; i++)
                    {
                        var body = pair[i].GetComponent<TrollActor>();
                        clubs[i] = body != null && body.ClubHead != null ? pair[i].transform.InverseTransformPoint(body.ClubHead.position).x : float.NaN;
                    }

                    Note($"par: o destro tem {first:F2} m de altura e a ponta do porrete {clubs[0]:F2} m à direita do corpo; o canhoto tem {second:F2} m e a ponta do porrete {clubs[1]:F2} m à direita (negativo é à esquerda)");
                    Expect(second < first * 0.97f && second > first * 0.90f, $"o canhoto é um pouco menor que o destro ({second:F2} m contra {first:F2} m)");
                    Expect(clubs[0] > 0.1f && clubs[1] < -0.1f, "o destro leva o porrete do lado direito e o canhoto do esquerdo");
                }

                foreach (var one in pair) one.transform.rotation = Quaternion.Euler(0f, eye + 150f, 0f);
                yield return Frames(3);
                yield return Shot("par-2");
                foreach (var one in pair) UnityEngine.Object.Destroy(one.gameObject);
                yield return null;

                // The four tiers in a row, the first on the left of the picture.
                var row = new List<EnemyBrain>();
                for (var i = 0; i < 4; i++)
                {
                    var at = _centre + right * ((i - 1.5f) * 2.6f);
                    at.y = _world.GroundY(at);
                    var one = Raise(at, eye - 10f, (EnemyTier)i);
                    if (one == null) continue;
                    var body = one.GetComponent<TrollActor>();
                    if (body != null) body.Held = (TrollActor.Motion.Idle, 0.15f + 0.2f * i);
                    row.Add(one);
                }

                Eye(_centre + Vector3.up * 1.35f, eye, 10.5f, 0.5f, 38f);
                yield return Frames(3);
                yield return Shot("tiers");
                foreach (var one in row) UnityEngine.Object.Destroy(one.gameObject);
                yield return null;
            }

            /// <summary>The six instants of a clip that are saved (s). Each blow shows its contact, the roar its open mouth, the fall its landing.</summary>
            private static float[] Instants(TrollActor.Motion motion, float length)
            {
                float[] at;
                switch (motion)
                {
                    case TrollActor.Motion.Smash:
                    case TrollActor.Motion.Sweep:
                        at = new[] { 0f, 0.45f, 0.8f, TrollActor.Contact, 1.45f, length - 0.3f };
                        break;
                    case TrollActor.Motion.Notice:
                        at = new[] { 0f, TrollActor.RoarAt, 0.95f, 1.35f, 1.75f, length };
                        break;
                    case TrollActor.Motion.Death:
                        at = new[] { 0f, 0.6f, 1.2f, 1.8f, TrollActor.FallAt, length };
                        break;
                    case TrollActor.Motion.Stoke:
                        at = new[] { 0.45f, TrollActor.Pokes[0], 1.42f, TrollActor.Pokes[2], 3.1f, 3.65f };
                        break;
                    case TrollActor.Motion.Taunt:
                        at = new[] { 0.31f, TrollActor.Knocks[0], 0.73f, 1.28f, 1.52f, 2.05f };
                        break;
                    case TrollActor.Motion.Idle:
                    case TrollActor.Motion.Walk:
                    case TrollActor.Motion.Run:
                    case TrollActor.Motion.Stun:
                    case TrollActor.Motion.Sleep:
                        // A loop ends where it starts: six steps of one turn, none of them twice.
                        at = new float[6];
                        for (var i = 0; i < 6; i++) at[i] = length * i / 6f;
                        break;
                    default:
                        at = new float[6];
                        for (var i = 0; i < 6; i++) at[i] = length * i / 5f;
                        break;
                }

                for (var i = 0; i < at.Length; i++) at[i] = Mathf.Clamp(at[i], 0f, length);
                return at;
            }

            private IEnumerator Clips()
            {
                Hud(false);
                _rig.enabled = false;
                AtmosphereController.Current.Set(10f, WeatherKind.Clear);
                _hero.StandAt(_park, 0f);
                // It faces east-southeast: the side view looks at its right flank from the south, lit by the morning sun.
                const float facing = 110f;
                var troll = Raise(_centre, facing, EnemyTier.Red);
                var actor = troll != null ? troll.GetComponent<TrollActor>() : null;
                Expect(actor != null, "o troll nasce com corpo no palco");
                if (actor == null) yield break;
                var feet = troll.transform.position;
                // A little ahead of it, so that the club fits in the picture where it lands.
                var focus = feet + Way(facing) * 0.6f + Vector3.up * 1.7f;
                // The game's own camera stays near as well: far from it a creature moves only a few times a second.
                Eye(focus, facing + 62f, 9f, 0.3f, 44f);
                var bones = troll.GetComponentsInChildren<Transform>(true);
                var before = new Vector3[bones.Length];
                float standing = float.NaN, seated = float.NaN, lying = float.NaN;
                using (var sheet = new Sheet(_world, _cam))
                {
                    foreach (TrollActor.Motion motion in Enum.GetValues(typeof(TrollActor.Motion)))
                    {
                        var clip = TrollActor.ClipOf(motion);
                        // A missing clip is already in the list of what failed.
                        if (clip == null) continue;
                        var file = TrollActor.FileOf(motion);
                        var instants = Instants(motion, clip.length);
                        var moved = 0f;
                        for (var i = 0; i < instants.Length; i++)
                        {
                            actor.Held = (motion, clip.length > 0f ? instants[i] / clip.length : 0f);
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            // It falls over backwards, two metres and more: the eyes move back with it and stand a little
                            // farther, or the head of the fallen body would end against the edge of the picture.
                            var falls = motion == TrollActor.Motion.Death;
                            var seen = falls ? feet - Way(facing) * 1.0f + Vector3.up * 1.25f : focus;
                            var metres = falls ? 9.6f : 8.5f;
                            // From its flank, from three quarters ahead and from three quarters behind (where the back flap of the loincloth shows).
                            sheet.Save($"{_stem}-{file}-{i + 1}.png", seen, metres, 0.1f, 44f, facing + 90f, facing + 35f, facing + 148f);
                            if (falls && i == instants.Length - 1 && actor.Head != null)
                            {
                                var edge = 1f;
                                foreach (var bearing in new[] { facing + 90f, facing + 35f, facing + 148f })
                                    edge = Mathf.Min(edge, sheet.Edge(actor.Head.position, seen, metres, 0.1f, 44f, bearing));
                                Note($"troll_{file}, último quadro: nas três vistas a cabeça fica a {edge * 100f:F0}% do quadro da borda mais próxima");
                                Expect(edge > 0.08f, $"na folha de troll_{file} a cabeça do corpo caído não fica colada na borda do quadro ({edge * 100f:F0}% do quadro)");
                            }
                            for (var b = 0; b < bones.Length; b++)
                            {
                                var at = troll.transform.InverseTransformPoint(bones[b].position);
                                if (i > 0) moved = Mathf.Max(moved, (at - before[b]).magnitude);
                                before[b] = at;
                            }

                            var blow = motion == TrollActor.Motion.Smash || motion == TrollActor.Motion.Sweep;
                            if (blow && i == 3 && actor.ClubHead != null)
                            {
                                var club = troll.transform.InverseTransformPoint(actor.ClubHead.position);
                                Note($"troll_{file} no contato ({TrollActor.Contact:F2} s): ponta do porrete {club.z:F2} m à frente, {club.x:F2} m para a direita e {club.y:F2} m acima do chão");
                                Expect(club.z > 0.5f, $"em troll_{file} o porrete está à frente do corpo no contato ({club.z:F2} m)");
                                if (motion == TrollActor.Motion.Smash)
                                {
                                    if (club.y > 0.6f) Warn($"em troll_{file} o porrete ainda está a {club.y:F2} m do chão no contato");
                                    if (club.z < 1.6f || club.z > Reach) Warn($"em troll_{file} o porrete cai a {club.z:F2} m; o cérebro começa o golpe a 2,6 m e acerta até {Reach:F2} m");
                                }
                            }

                            if (actor.Head == null) continue;
                            var head = actor.Head.position.y - feet.y;
                            if (motion == TrollActor.Motion.Idle && i == 0) standing = head;
                            else if (motion == TrollActor.Motion.Sleep && i == 0) seated = head;
                            else if (motion == TrollActor.Motion.Death && i == instants.Length - 1) lying = head;
                        }

                        Expect(moved > 0.002f, $"o clipe troll_{file} mexe os ossos (o que mais andou entre dois quadros foi {moved:F3} m)");
                    }
                }

                Note($"osso cabeca: {standing:F2} m parado, {seated:F2} m dormindo sentado, {lying:F2} m no fim da queda");
                if (!float.IsNaN(standing) && !float.IsNaN(seated))
                    Expect(seated < standing - 0.3f, $"dormindo ele está sentado, de cabeça mais baixa que de pé ({seated:F2} m contra {standing:F2} m)");
                if (!float.IsNaN(standing) && !float.IsNaN(lying))
                    Expect(lying < standing * 0.5f, $"no fim de troll_morrer o corpo está no chão (cabeça a {lying:F2} m, de pé a {standing:F2} m)");
                actor.Held = null;
                UnityEngine.Object.Destroy(troll.gameObject);
                yield return null;
            }

            // ------------------------------------------------------------ inside the den

            /// <summary>A troll back where it sleeps, turned the way it was set down there, doing nothing by itself.</summary>
            private void Rest(EnemyBrain troll)
            {
                troll.enabled = false;
                Set(troll, troll.Home, troll.HomeFacing);
            }

            private static void Set(EnemyBrain troll, Vector3 at, Quaternion facing)
            {
                var body = troll.GetComponent<CharacterController>();
                var solid = body.enabled;
                body.enabled = false;
                troll.transform.SetPositionAndRotation(at, facing);
                body.enabled = solid;
            }

            /// <summary>A troll at the post the day gives it now, looking at what it keeps from there; its brain goes on.</summary>
            private void Post(EnemyBrain troll)
            {
                var at = _cave.DenWatch.PostOf(troll, out var faces);
                Set(troll, at + Vector3.up * 0.05f, Quaternion.Euler(0f, Bearing(faces - at), 0f));
            }

            /// <summary>At the post the day gives it, turned to what it keeps there, and standing still.</summary>
            private bool Posted(EnemyBrain troll, out float off, out float turned)
            {
                var at = _cave.DenWatch.PostOf(troll, out var faces);
                off = Flat(troll.transform.position, at);
                turned = Vector3.Angle(troll.transform.forward, Level(faces - troll.transform.position));
                return off < 0.4f && turned < 12f && troll.Stride.sqrMagnitude < 0.01f;
            }

            /// <summary>How far above the rock under it a point is (m); far below zero where the rock is all around it.</summary>
            private float Over(Vector3 point)
            {
                var floor = _cave.FloorY(point, 1.2f);
                // FloorY gives the height back untouched where it finds no rock under the point it starts from: that
                // start, 1.2 m above this point, was already inside the rock.
                return Mathf.Abs(floor - point.y) < 0.0005f ? -9f : point.y - floor;
            }

            /// <summary>The colour the game shows where a point of the world is drawn: the middle of a small patch of the picture. Call after <see cref="WaitForEndOfFrame"/>.</summary>
            private Color Seen(Vector3 world, out Vector2 at)
            {
                var screen = _cam.WorldToScreenPoint(world);
                at = new Vector2(screen.x, Screen.height - screen.y);
                const int patch = 13;
                var x = Mathf.Clamp(Mathf.RoundToInt(screen.x) - patch / 2, 0, Screen.width - patch);
                var y = Mathf.Clamp(Mathf.RoundToInt(screen.y) - patch / 2, 0, Screen.height - patch);
                var picture = new Texture2D(patch, patch, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(x, y, patch, patch), 0, 0);
                var sum = Vector3.zero;
                foreach (var pixel in picture.GetPixels()) sum += new Vector3(pixel.r, pixel.g, pixel.b);
                UnityEngine.Object.Destroy(picture);
                sum /= patch * patch;
                return new Color(sum.x, sum.y, sum.z, 1f);
            }

            /// <summary>Pictures asked for at instants that are only known as things happen.</summary>
            private sealed class Album
            {
                private readonly List<(string name, float at)> _due = new List<(string name, float at)>();
                private readonly HashSet<string> _asked = new HashSet<string>();

                internal int Pending => _due.Count;
                internal bool Asked(string name) => _asked.Contains(name);

                /// <summary>Once for each name: asking again changes nothing.</summary>
                internal void Ask(string name, float at)
                {
                    if (_asked.Add(name)) _due.Add((name, at));
                }

                /// <summary>The name of a picture whose time has come, or null.</summary>
                internal string Next()
                {
                    for (var i = 0; i < _due.Count; i++)
                    {
                        if (Time.time < _due[i].at) continue;
                        var name = _due[i].name;
                        _due.RemoveAt(i);
                        return name;
                    }

                    return null;
                }
            }

            /// <summary>The floor of the den under a point, where there is one about the level of the fire.</summary>
            private bool Floor(Vector3 at, out Vector3 feet)
            {
                var probe = new Vector3(at.x, _cave.DenFire.y + 0.2f, at.z);
                var floor = _cave.FloorY(probe, 1.4f);
                feet = new Vector3(at.x, floor, at.z);
                // FloorY gives the height back untouched where no rock lies under the point.
                return Mathf.Abs(floor - probe.y) > 0.001f && Mathf.Abs(floor - _cave.DenFire.y) < 0.9f;
            }

            /// <summary>Room for the hero to stand: air up to his head, away from the bodies and from the embers.</summary>
            private bool Free(Vector3 feet)
            {
                if (!_cave.Air(feet + Vector3.up * 0.9f) || !_cave.Air(feet + Vector3.up * 1.8f)) return false;
                if (Flat(feet, _cave.DenFire) < 1.6f) return false;
                var watch = _cave.DenWatch;
                // Nor where one of them sleeps, stands by the fire or keeps watch: they walk to those places.
                if (watch != null && Flat(feet, watch.WatchPost) < 2.6f) return false;
                foreach (var troll in _trolls)
                    if (Flat(feet, troll.Home) < 2.6f || watch != null && Flat(feet, watch.FirePost(troll)) < 2.0f) return false;
                return _hero.FitsAt(feet + Vector3.up * 0.05f);
            }

            /// <summary>No rock between two points. Bodies and the fire do not count: they are what is to be seen.</summary>
            private static bool Sees(Vector3 from, Vector3 to)
            {
                var way = to - from;
                foreach (var hit in Physics.RaycastAll(from, way.normalized, way.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    if (hit.collider is MeshCollider) return false;
                return true;
            }

            /// <summary>
            /// Every place around the fire where the hero can stand and see it. The rock is read where it is, instead of
            /// writing positions down here: whoever reshapes the cave does not have to come back to this file.
            /// </summary>
            private void Survey()
            {
                _spots.Clear();
                // The trolls were just put back home: the physics has to know before it is asked what is in the way.
                Physics.SyncTransforms();
                var fire = _cave.DenFire;
                for (var bearing = 0f; bearing < 360f; bearing += 10f)
                for (var metres = 2f; metres <= 13f; metres += 0.5f)
                {
                    if (!Floor(fire + Way(bearing) * metres, out var feet) || !Free(feet)) continue;
                    if (!Sees(feet + Vector3.up * 1.5f, fire + Vector3.up)) continue;
                    _spots.Add((feet, bearing, metres));
                }

                Note($"toca: {_spots.Count} lugares livres para o herói em volta do fogo");
            }

            /// <summary>The free place nearest to a bearing and a distance from the fire.</summary>
            private bool Pick(float bearing, float metres, out Vector3 feet, float slack = 40f)
            {
                feet = default;
                var best = float.MaxValue;
                foreach (var spot in _spots)
                {
                    var off = Mathf.Abs(Mathf.DeltaAngle(spot.bearing, bearing));
                    if (off > slack) continue;
                    var cost = off / 20f + Mathf.Abs(spot.metres - metres);
                    if (cost >= best) continue;
                    best = cost;
                    feet = spot.feet;
                }

                return best < float.MaxValue;
            }

            /// <summary>
            /// The free place from which every one of these points of the floor is seen whole, as near as it can be
            /// without being on top of them, and out of the way of whoever walks between their places.
            /// <paramref name="bias"/> adds to the cost of a place (in metres): a view from in front, say.
            /// </summary>
            private bool Vantage(Vector3[] points, out Vector3 feet, Func<Vector3, float> bias = null, float nearest = 3.2f, float aside = 1.5f)
            {
                feet = default;
                var best = float.MaxValue;
                var middle = Vector3.zero;
                foreach (var point in points) middle += point / points.Length;
                var watch = _cave.DenWatch;
                foreach (var spot in _spots)
                {
                    if (aside > 0f && watch != null && watch.Clearance(spot.feet) < aside) continue;
                    var eye = Perch(spot.feet, middle);
                    var look = Quaternion.LookRotation(middle + Vector3.up * 1.15f - eye);
                    float least = float.MaxValue, farthest = 0f, across = 0f;
                    var sees = true;
                    foreach (var point in points)
                    {
                        var gap = Flat(spot.feet, point);
                        least = Mathf.Min(least, gap);
                        farthest = Mathf.Max(farthest, gap);
                        var to = Quaternion.Inverse(look) * (point + Vector3.up * 1.3f - eye);
                        across = Mathf.Max(across, Mathf.Abs(Mathf.Atan2(to.x, to.z)) * Mathf.Rad2Deg);
                        if (to.z > 0.5f && Sees(eye, point + Vector3.up * 1.9f) && Sees(eye, point + Vector3.up * 0.5f)) continue;
                        sees = false;
                        break;
                    }

                    if (!sees || least < nearest || farthest > 14f || across > 42f) continue;
                    var cost = farthest + across / 20f + (bias != null ? bias(spot.feet) : 0f);
                    if (cost >= best) continue;
                    best = cost;
                    feet = spot.feet;
                }

                return best < float.MaxValue;
            }

            /// <summary>The same, giving way a little at a time where the den is too small for the first choice.</summary>
            private bool Outlook(Vector3[] points, out Vector3 feet, Func<Vector3, float> bias = null)
            {
                foreach (var (nearest, aside) in new[] { (3.2f, 1.5f), (3.2f, 1.2f), (2.7f, 1.2f), (2.7f, 0.9f) })
                    if (Vantage(points, out feet, bias, nearest, aside)) return true;
                feet = default;
                return false;
            }

            /// <summary>Dearer the farther round a place is from in front of where each of them sleeps (up to 6 m apiece).</summary>
            private Func<Vector3, float> Facing(List<EnemyBrain> trolls) => feet =>
            {
                var cost = 0f;
                foreach (var troll in trolls)
                    cost += (1f - Vector3.Dot(troll.HomeFacing * Vector3.forward, Level(feet - troll.Home).normalized)) * 3f;
                return cost;
            };

            /// <summary>The hero on a free place and the capture's own eye over him, on these points of the floor.</summary>
            private IEnumerator Overlook(Vector3 feet, params Vector3[] points)
            {
                var middle = Vector3.zero;
                foreach (var point in points) middle += point / points.Length;
                yield return Stand(feet, Bearing(middle - feet), 5f);
                Behold(Perch(feet, middle), points);
            }

            /// <summary>
            /// Room to show a troll standing on a point of the floor: a place beside it for the hero and, a few steps
            /// away, one from which both are seen whole. With <paramref name="lit"/>, the eye is preferred on the side of
            /// that light.
            /// </summary>
            private bool Scene(Vector3 at, Vector3? lit, out Vector3 beside, out Vector3 eye)
            {
                beside = eye = default;
                var best = float.MaxValue;
                foreach (var spot in _spots)
                {
                    var gap = Flat(spot.feet, at);
                    if (gap < 4.2f || gap > 7.5f) continue;
                    var from = Perch(spot.feet, at);
                    if (!Sees(from, at + Vector3.up * 2.3f) || !Sees(from, at + Vector3.up * 0.4f)) continue;
                    var cost = gap;
                    if (lit.HasValue) cost += Vector3.Angle(Level(spot.feet - at), Level(lit.Value - at)) / 12f;
                    if (cost >= best) continue;
                    // The hero to one side of it as seen from there, a little nearer the eye than the troll.
                    var to = Level(at - spot.feet).normalized;
                    var right = Vector3.Cross(Vector3.up, to);
                    foreach (var side in new[] { 1f, -1f })
                    {
                        if (!Floor(at + right * (side * 1.9f) - to * 0.4f, out var feet)) continue;
                        if (!_cave.Air(feet + Vector3.up * 0.9f) || !_cave.Air(feet + Vector3.up * 1.8f) || !_hero.FitsAt(feet + Vector3.up * 0.05f)) continue;
                        if (Flat(feet, _cave.DenFire) < 1.3f || !Sees(from, feet + Vector3.up * 1.5f) || !Sees(from, feet + Vector3.up * 0.3f)) continue;
                        best = cost;
                        beside = feet;
                        eye = spot.feet;
                        break;
                    }
                }

                return best < float.MaxValue;
            }

            /// <summary>
            /// How a fallen body lies on the rock: the least height of its head, chest and hips over the floor under each
            /// of them (m), how much lower than the fall itself leaves it over level ground the lowest of them is, and
            /// the least height of its hands and feet.
            /// </summary>
            private void Lie(TrollActor actor, ref float low, ref float sunk, ref float limb)
            {
                var visual = actor.Visual;
                var size = visual.localScale.y;
                for (var i = 0; i < 3; i++)
                {
                    var bone = i == 0 ? actor.Head : i == 1 ? actor.Chest : actor.Hips;
                    if (bone == null) continue;
                    var over = Over(bone.position);
                    low = Mathf.Min(low, over);
                    sunk = Mathf.Min(sunk, over - visual.InverseTransformPoint(bone.position).y * size);
                }

                foreach (var bone in actor.Limbs)
                    if (bone != null) limb = Mathf.Min(limb, Over(bone.position));
            }

            /// <summary>
            /// Whether the head really comes round by what the body asks of it, read on the bones once the pose of the
            /// frame is on them (call after <see cref="WaitForEndOfFrame"/>): the turn is taken back for an instant, and
            /// the axis of the head that lies flattest is compared before and after. In a body that is another one in a
            /// mirror, a turn to the wrong hand would show here as minus one.
            /// </summary>
            private static void Probe(Fighter fighter)
            {
                var head = fighter.Actor.Head;
                var look = fighter.Actor.Look;
                if (head == null || fighter.Died || Mathf.Abs(look) < 10f) return;
                var kept = head.rotation;
                var matrix = head.localToWorldMatrix;
                var axis = 0;
                var flattest = 0f;
                for (var i = 0; i < 3; i++)
                {
                    var flat = Level((Vector3)matrix.GetColumn(i)).magnitude;
                    if (flat <= flattest) continue;
                    flattest = flat;
                    axis = i;
                }

                var turned = Level((Vector3)matrix.GetColumn(axis));
                head.rotation = Quaternion.AngleAxis(-look, fighter.Brain.transform.up) * kept;
                var straight = Level((Vector3)head.localToWorldMatrix.GetColumn(axis));
                head.rotation = kept;
                if (turned.sqrMagnitude < 0.0001f || straight.sqrMagnitude < 0.0001f) return;
                fighter.LookAsked += Mathf.Abs(look);
                fighter.LookMade += Vector3.SignedAngle(straight, turned, Vector3.up) * Mathf.Sign(look);
                fighter.Looks++;
            }

            private static float Luma(Color colour) => 0.299f * colour.r + 0.587f * colour.g + 0.114f * colour.b;
            private static string Rgb(Color colour) => $"{colour.r:F2} {colour.g:F2} {colour.b:F2}";
            private static float Bluish(Color colour) => colour.b / Mathf.Max(colour.r, 0.01f);

            private static float Apart(Color a, Color b) =>
                Mathf.Sqrt((a.r - b.r) * (a.r - b.r) + (a.g - b.g) * (a.g - b.g) + (a.b - b.b) * (a.b - b.b));

            /// <summary>The free place in front of a troll, from which its face is seen.</summary>
            private bool Ahead(EnemyBrain troll, out Vector3 feet)
            {
                feet = default;
                var best = 0.75f;
                var found = false;
                foreach (var spot in _spots)
                {
                    var to = Level(spot.feet - troll.transform.position);
                    if (to.magnitude < 3.2f || to.magnitude > 7f) continue;
                    var facing = Vector3.Dot(troll.transform.forward, to.normalized);
                    if (facing <= best || !Sees(spot.feet + Vector3.up * 1.5f, troll.transform.position + Vector3.up * 2f)) continue;
                    best = facing;
                    feet = spot.feet;
                    found = true;
                }

                return found;
            }

            /// <summary>The hero on a point, looking a way, with the game's own camera behind him.</summary>
            private IEnumerator Stand(Vector3 feet, float yaw, float pitch)
            {
                _rig.enabled = true;
                _cam.fieldOfView = _fov;
                _hero.StandAt(feet, yaw);
                _rig.Face(yaw);
                // The view is turned the way a player turns it. One push at a time: what is asked now is only seen in the
                // next frame, and asking again before that would turn twice.
                for (var i = 0; i < 3; i++)
                {
                    PlayerInputReader.ScriptedLook = new Vector2(Mathf.DeltaAngle(_rig.Yaw, yaw), _rig.Pitch - pitch) / 1.6f;
                    yield return null;
                    PlayerInputReader.ScriptedLook = Vector2.zero;
                    yield return null;
                }
            }

            /// <summary>
            /// Where the capture's own eye hangs over a place the hero stands on: above his head and a step ahead of
            /// him, so that he stays out of the picture.
            /// </summary>
            private Vector3 Perch(Vector3 feet, Vector3 toward)
            {
                var ahead = toward - feet;
                ahead.y = 0f;
                ahead = ahead.sqrMagnitude > 0.01f ? ahead.normalized : Vector3.forward;
                foreach (var rise in new[] { 2.0f, 1.8f, 1.6f })
                foreach (var step in new[] { 0.9f, 0.6f, 0.3f })
                {
                    var eye = feet + ahead * step + Vector3.up * rise;
                    if (_cave.Air(eye) && _cave.Air(eye + Vector3.up * 0.25f)) return eye;
                }

                return feet + Vector3.up * 1.6f;
            }

            /// <summary>
            /// The capture's own eye inside the den, instead of the game's camera behind the hero: whoever stands on any
            /// of these points of the floor is whole in the picture, as large as they all fit. The game's camera comes
            /// back with the next <see cref="Stand"/>.
            /// </summary>
            private void Behold(Vector3 from, params Vector3[] feet)
            {
                _rig.enabled = false;
                var aim = Vector3.up * 1.15f;
                foreach (var point in feet) aim += point / feet.Length;
                var look = Quaternion.LookRotation(aim - from);
                float across = 0f, tall = 0f;
                foreach (var point in feet)
                foreach (var height in new[] { 0f, 2.6f })
                {
                    var to = Quaternion.Inverse(look) * (point + Vector3.up * height - from);
                    across = Mathf.Max(across, Mathf.Abs(Mathf.Atan2(to.x, to.z)) * Mathf.Rad2Deg);
                    tall = Mathf.Max(tall, Mathf.Abs(Mathf.Atan2(to.y, to.z)) * Mathf.Rad2Deg);
                }

                // Room on the sides for the shoulders, the club and a step or two; above, for the head.
                var wide = 2f * Mathf.Atan(Mathf.Tan(Mathf.Min(80f, across + 11f) * Mathf.Deg2Rad) / _cam.aspect) * Mathf.Rad2Deg;
                _cam.transform.SetPositionAndRotation(from, look);
                _cam.fieldOfView = Mathf.Clamp(Mathf.Max(wide, 2f * (tall + 4f)), 20f, 75f);
            }

            /// <summary>
            /// Turns the view to a bearing while things move. Less than the whole difference each frame, for the same reason:
            /// the answer comes a frame late, and the whole of it every frame would swing from side to side for ever.
            /// </summary>
            private void Swing(float yaw, float pitch) =>
                PlayerInputReader.ScriptedLook = new Vector2(Mathf.Clamp(Mathf.DeltaAngle(_rig.Yaw, yaw) * 0.4f, -4f, 4f), Mathf.Clamp((_rig.Pitch - pitch) * 0.4f, -2f, 2f)) / 1.6f;

            /// <summary>
            /// Where a player keeps the view in a fight: not straight over the hero at one of them, who would stand hidden
            /// behind him, but between the two, or a little to one side of a single one.
            /// </summary>
            private void Regard(Fighter watched, List<Fighter> fighters, float pitch)
            {
                var here = _hero.transform.position;
                if (Flat(watched.Brain.transform.position, here) < 0.5f)
                {
                    PlayerInputReader.ScriptedLook = Vector2.zero;
                    return;
                }

                var to = Bearing(watched.Brain.transform.position - here);
                var wanted = 0f;
                foreach (var other in fighters)
                {
                    if (other == watched || other.Died) continue;
                    var apart = Mathf.DeltaAngle(to, Bearing(other.Brain.transform.position - here));
                    if (Mathf.Abs(apart) > 100f) continue;
                    wanted = Mathf.Clamp(apart * 0.5f, -26f, 26f);
                    // The two may cross in front of him: the view does not swing over for a few degrees.
                    if (Mathf.Abs(apart) > 24f) _beside = Mathf.Sign(apart);
                }

                if (Mathf.Abs(wanted) < 16f || wanted * _beside < 0f) wanted = 16f * _beside;
                _aside += Mathf.Clamp(wanted - _aside, -1.2f, 1.2f);
                Swing(to + _aside, pitch);
            }

            /// <summary>
            /// Where a player turns the view to see something on the floor: to the side of the hero, not hidden behind him,
            /// with the most air for the lens at his back and no rock in between (degrees).
            /// </summary>
            private float Clearest(Vector3 point)
            {
                const float far = 5.2f;
                var head = _hero.transform.position + Vector3.up * 1.6f;
                var straight = Bearing(point - head);
                float best = straight, most = float.MinValue;
                for (var off = -90; off <= 90; off += 10)
                {
                    var turn = Quaternion.Euler(12f, straight + off, 0f);
                    var back = turn * Vector3.back;
                    var room = Physics.SphereCast(head, 0.3f, back, out var hit, far, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.distance : far;
                    var eye = head + back * room + turn * Vector3.right * 0.4f;
                    var to = point + Vector3.up * 0.3f - eye;
                    var side = Mathf.Abs(Mathf.DeltaAngle(straight + off, Bearing(to)));
                    if (side > 32f || !Sees(eye, point + Vector3.up * 0.5f)) continue;
                    var worth = room - Mathf.Abs(side - 14f) * 0.04f;
                    if (worth <= most) continue;
                    most = worth;
                    best = straight + off;
                }

                return best;
            }

            /// <summary>The stick pointed at a place: half way walks, all the way jogs, a touch only turns him.</summary>
            private void Steer(Vector3 to, float tilt)
            {
                var angle = Mathf.DeltaAngle(_rig.Yaw, Bearing(to - _hero.transform.position)) * Mathf.Deg2Rad;
                PlayerInputReader.ScriptedMove = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * tilt;
            }

            /// <summary>Where one of the den is on its way, what its body does and what its brain wants, in one line of the log.</summary>
            private string Trail(TrollWatch watch, int i, TrollActor actor) =>
                $"{watch.Trace(_trolls[i])}; troll_{TrollActor.FileOf(actor.Current)}, {(_trolls[i].IsSleeping ? "com sono" : "desperto")}"
                + $"{(_trolls[i].IsSettling ? ", assentando" : "")}{(_trolls[i].IsWaking ? ", levantando" : "")}, passo pedido {_trolls[i].Stride.magnitude:F2} m/s";

            private IEnumerator Den()
            {
                Hud(false);
                var watch = _cave.DenWatch;
                var life = _kaya.Health;
                var unseen = life.Untouchable;
                // None of this is an encounter: nobody sees or hears the hero, wherever the capture stands him.
                life.Untouchable = true;
                AtmosphereController.Current.Set(10f, WeatherKind.Clear);
                yield return Stand(_park, 0f, 10f);
                foreach (var troll in _trolls)
                {
                    Rest(troll);
                    troll.enabled = true;
                }

                // A moment for whoever keeps their day to see what time it is and give each of them its post.
                watch.Restart();
                yield return Frames(3);
                foreach (var troll in _trolls) Post(troll);
                Survey();
                var count = _trolls.Count;
                var actors = new List<TrollActor>();
                var places = new List<Vector3> { watch.WatchPost };
                foreach (var troll in _trolls)
                {
                    actors.Add(troll.GetComponent<TrollActor>());
                    places.Add(troll.Home);
                    places.Add(watch.FirePost(troll));
                }

                float Head(int i) => actors[i].Head != null ? actors[i].Head.position.y - _trolls[i].transform.position.y : float.NaN;
                Vector3[] Now() => new[] { _trolls[0].transform.position, _trolls[1].transform.position };
                var fire = _cave.DenFire;
                var found = Pick(DoorBearing, 9.5f, out var door) || Pick(DoorBearing, 9.5f, out door, 180f);
                Expect(found, "há na toca um lugar livre de onde olhar os dois trolls");
                if (!found)
                {
                    life.Untouchable = unseen;
                    yield break;
                }

                // One place from which all their places are seen at once; failing that, the fire and where they sleep.
                var seats = new[] { _trolls[0].Home, _trolls[1].Home };
                if (!Outlook(places.ToArray(), out var wide))
                {
                    if (Outlook(places.GetRange(1, places.Count - 1).ToArray(), out wide))
                        Warn("a vigia não cabe na mesma vista dos outros lugares: as sequências mostram o fogo e onde eles dormem");
                    else
                    {
                        Warn("não achei na toca um lugar de onde ver os lugares dos dois: as sequências são vistas da entrada");
                        wide = door;
                    }
                }

                if (!Outlook(seats, out var front, Facing(_trolls))) front = wide;
                Note($"toca: a chegada é vista de {Place(door)}, as sequências de {Place(wide)} e quem dorme, de frente, de {Place(front)}");

                // By day one of them keeps the way in and the other the fire. The game's camera, behind the hero as he
                // comes in by the corridor.
                yield return Stand(door, Bearing(fire - door), 7f);
                // The eye of the game takes a moment to get used to the dark of the cave.
                yield return Frames(Sec(2f));
                var day = true;
                var onWatch = -1;
                for (var i = 0; i < count; i++)
                {
                    var posted = Posted(_trolls[i], out var off, out var turned);
                    var keeps = watch.OnWatch == _trolls[i];
                    if (keeps) onWatch = i;
                    Note($"de dia, o troll {Who(i)} {(keeps ? "vigia a entrada" : "cuida do fogo")} em {Place(_trolls[i].transform.position)}, a {off:F2} m do posto e {turned:F0} graus fora do que guarda de lá; "
                         + $"está em troll_{TrollActor.FileOf(actors[i].Current)}, de cabeça a {Head(i):F2} m");
                    day &= posted && !_trolls[i].IsSleeping && (actors[i].Current == TrollActor.Motion.Idle || actors[i].Current == TrollActor.Motion.Fidget);
                }

                Expect(day && onWatch >= 0, "de dia os dois estão acordados e de pé: um de vigia, virado para a entrada, e o outro junto ao fogo, virado para ele");
                yield return Shot("toca-1");
                yield return Overlook(wide, Now());
                yield return Frames(Sec(1f));
                yield return Shot("toca-2");
                var old = Mathf.Max(0, onWatch);
                var next = old == 0 ? 1 : 0;
                if (Ahead(_trolls[next], out var near))
                {
                    yield return Overlook(near, _trolls[next].transform.position);
                    yield return Frames(Sec(1f));
                }
                else Warn("não achei um lugar de frente para quem cuida do fogo: toca-3 repete a vista de longe");

                yield return Shot("toca-3");

                // The watch changes hands: whoever kept it goes to the fire, and only then does the other leave for the
                // way in.
                yield return Overlook(wide, places.ToArray());
                yield return Frames(Sec(0.7f));
                var turning = new Turning[count];
                var skid = new float[count];
                var walked = new float[count];
                var was = new Vector3[count];
                for (var i = 0; i < count; i++)
                {
                    turning[i] = new Turning(_trolls[i].transform);
                    was[i] = _trolls[i].transform.position;
                }

                var album = new Album();
                float apart = float.MaxValue, began = Time.time, relievedAt = -1f, leftAt = -1f, swappedAt = -1f;
                watch.Relieve();
                for (var frame = 0; frame < Sec(70f) && (swappedAt < 0f || Time.time < swappedAt + 1.2f || album.Pending > 0); frame++)
                {
                    yield return null;
                    for (var i = 0; i < count; i++)
                    {
                        turning[i].Watch();
                        var at = _trolls[i].transform.position;
                        var stride = _trolls[i].Stride;
                        if (stride.sqrMagnitude > 0.01f) skid[i] = Mathf.Max(skid[i], Vector3.Angle(stride, _trolls[i].transform.forward));
                        walked[i] += Flat(at, was[i]);
                        was[i] = at;
                    }

                    apart = Mathf.Min(apart, Flat(was[0], was[1]));
                    if (Flat(was[old], watch.WatchPost) > 1.2f) album.Ask("troca-1", Time.time);
                    if (relievedAt < 0f && Flat(was[old], watch.FirePost(_trolls[old])) < 0.4f)
                    {
                        relievedAt = Time.time - began;
                        album.Ask("troca-2", Time.time + 0.3f);
                    }

                    if (leftAt < 0f && Flat(was[next], watch.FirePost(_trolls[next])) > 1.5f)
                    {
                        leftAt = Time.time - began;
                        album.Ask("troca-3", Time.time + 1.5f);
                    }

                    if (swappedAt < 0f && watch.OnWatch == _trolls[next] && Posted(_trolls[0], out _, out _) && Posted(_trolls[1], out _, out _))
                    {
                        swappedAt = Time.time;
                        album.Ask("troca-4", Time.time + 0.5f);
                    }

                    var due = album.Next();
                    if (due != null) yield return Shot(due);
                }

                Note($"troca da vigia: o troll {Who(old)} chegou ao fogo em {relievedAt:F1} s, o troll {Who(next)} saiu de lá em {leftAt:F1} s e a troca terminou em {(swappedAt >= 0f ? swappedAt - began : -1f):F1} s; "
                     + $"o mais perto que os dois passaram um do outro: {apart:F2} m");
                for (var i = 0; i < count; i++)
                    Note($"troca da vigia: o troll {Who(i)} andou {walked[i]:F1} m, virou no máximo a {turning[i].Fastest:F0} graus por segundo e pisou até {skid[i]:F0} graus fora de onde olhava");
                Expect(swappedAt >= 0f && relievedAt >= 0f && leftAt >= relievedAt - 0.05f,
                    "a vigia troca de mãos: quem vigiava vai para o fogo, só então o outro vai para a entrada, e cada um termina virado para o que guarda");
                Expect(apart >= 1.7f, $"na troca da vigia os dois não se esbarram (o mais perto que passaram um do outro: {apart:F2} m)");
                Expect(turning[0].Fastest <= TurnLimit && turning[1].Fastest <= TurnLimit && skid[0] <= 5f && skid[1] <= 5f,
                    "na troca da vigia eles andam sem girar nos calcanhares (viram no máximo a 150 graus por segundo) e só pisam para onde olham");

                // Night falls with one of them at the way in: both go back to where they sleep, turn to the fire and sit
                // down (the getting up, backwards), the second a while after the first.
                AtmosphereController.Current.Set(22f, WeatherKind.Clear);
                var folded = new bool[count];
                var sitAt = new float[count];
                var seatedAt = new float[count];
                var stood = new float[count];
                var before = new float[count];
                var drop = new float[count];
                var offHome = new float[count];
                var offFacing = new float[count];
                for (var i = 0; i < count; i++)
                {
                    stood[i] = before[i] = Head(i);
                    sitAt[i] = seatedAt[i] = -1f;
                }

                album = new Album();
                began = Time.time;
                var traceAt = began + 2f;
                album.Ask("sentar-1", began + 1.6f);
                var last = began;
                var settled = -1f;
                for (var frame = 0; frame < Sec(70f) && (settled < 0f || Time.time < settled + 1.5f || album.Pending > 0); frame++)
                {
                    yield return null;
                    var passed = Mathf.Max(0.001f, Time.time - last);
                    last = Time.time;
                    var all = true;
                    for (var i = 0; i < count; i++)
                    {
                        var head = Head(i);
                        if (sitAt[i] < 0f && actors[i].SatAt >= 0f)
                        {
                            sitAt[i] = actors[i].SatAt;
                            stood[i] = before[i];
                        }

                        // How fast the head comes down at its fastest while it sits: a body that sits does not drop.
                        if (sitAt[i] >= 0f && seatedAt[i] < 0f) drop[i] = Mathf.Max(drop[i], (before[i] - head) / passed);
                        before[i] = head;
                        folded[i] |= sitAt[i] >= 0f && actors[i].Current == TrollActor.Motion.Wake;
                        if (seatedAt[i] < 0f && sitAt[i] >= 0f && _trolls[i].IsSleeping && actors[i].Current == TrollActor.Motion.Sleep)
                        {
                            seatedAt[i] = Time.time;
                            offHome[i] = Mathf.Min(Flat(_trolls[i].transform.position, _trolls[i].Home), Flat(watch.FirePost(_trolls[i]), _trolls[i].Home) < 0.5f ? Flat(_trolls[i].transform.position, watch.FirePost(_trolls[i])) : 9f);
                            offFacing[i] = Quaternion.Angle(_trolls[i].transform.rotation, _trolls[i].HomeFacing);
                        }

                        all &= seatedAt[i] >= 0f;
                    }

                    if (Time.time >= traceAt)
                    {
                        // Where each one is on its way home, for whoever reads the log of a night that went wrong.
                        traceAt = Time.time + 4f;
                        for (var i = 0; i < count; i++) Note($"noite, {Time.time - began:F0} s: troll {Who(i)} {Trail(watch, i, actors[i])}");
                    }

                    var first = sitAt[0] >= 0f && (sitAt[1] < 0f || sitAt[0] <= sitAt[1]) ? 0 : sitAt[1] >= 0f ? 1 : -1;
                    if (first >= 0)
                    {
                        var second = first == 0 ? 1 : 0;
                        album.Ask("sentar-2", sitAt[first] + 0.9f);
                        album.Ask("sentar-3", sitAt[first] + 1.9f);
                        if (seatedAt[first] >= 0f) album.Ask("sentar-4", seatedAt[first] + 1.2f);
                        if (sitAt[second] >= 0f) album.Ask("sentar-5", sitAt[second] + 1.3f);
                        if (seatedAt[second] >= 0f) album.Ask("sentar-6", seatedAt[second] + 1.0f);
                    }

                    if (all && settled < 0f) settled = Time.time;
                    var due = album.Next();
                    if (due != null) yield return Shot(due);
                }

                bool asleep = true, sat = true;
                for (var i = 0; i < count; i++)
                {
                    Note($"de noite, o troll {Who(i)} começou a se sentar {sitAt[i] - began:F1} s depois de anoitecer e sentou em {seatedAt[i] - sitAt[i]:F2} s, de {stood[i]:F2} m para {Head(i):F2} m de cabeça; "
                         + $"ela desceu no máximo a {drop[i]:F2} m/s; ficou a {offHome[i]:F2} m de onde dorme e {offFacing[i]:F0} graus fora de como foi posto lá; está em troll_{TrollActor.FileOf(actors[i].Current)}");
                    asleep &= _trolls[i].IsSleeping && actors[i].Current == TrollActor.Motion.Sleep;
                    sat &= folded[i] && sitAt[i] >= 0f && seatedAt[i] - sitAt[i] > 1.8f && seatedAt[i] - sitAt[i] < 3.4f && drop[i] < 2.2f && offHome[i] < 0.3f && offFacing[i] < 8f;
                }

                var gap = Mathf.Abs(sitAt[0] - sitAt[1]);
                Expect(sat, "ao anoitecer cada um volta para onde dorme, vira para o fogo e se senta com o corpo (o levantar ao contrário, de 2 a 3 s), sem cair de uma vez");
                Expect(sitAt[0] >= 0f && sitAt[1] >= 0f && gap >= TrollWatch.SitGapFrom - 0.1f,
                    $"os dois não se sentam juntos: o segundo começou {gap:F1} s depois do primeiro (pelo menos 6 s)");
                Expect(asleep, "de noite os dois dormem sentados junto ao fogo");
                yield return Overlook(front, seats);
                yield return Frames(Sec(1f));
                yield return Shot("sono-1");

                // The same night as whoever plays sees it, with what the game writes over the head of a sleeper.
                Hud(true);
                var nearer = Flat(_trolls[0].Home, door) <= Flat(_trolls[1].Home, door) ? 0 : 1;
                if (!Ahead(_trolls[nearer], out var close)) close = door;
                yield return Stand(close, Bearing(_trolls[nearer].transform.position - close), 4f);
                yield return Frames(Sec(1.5f));
                var hung = 0f;
                for (var i = 0; i < count; i++)
                    if (actors[i].Head != null) hung = Mathf.Max(hung, Vector3.Distance(_trolls[i].BarPoint, actors[i].Head.position));
                yield return Shot("sono-2");
                Hud(false);
                Expect(hung <= 0.75f, $"dormindo sentados, o aviso de sono e a barra de vida ficam sobre a cabeça de cada um (o mais longe do osso da cabeça: {hung:F2} m)");

                // Morning: nobody woke them. One gets up and the other lies in a little longer; then each walks to its
                // post of the day and turns to what it keeps from there.
                yield return Overlook(wide, places.ToArray());
                yield return Frames(Sec(0.7f));
                var slept = new Vector3[count];
                var seated = new float[count];
                var wakeAt = new float[count];
                var upAt = new float[count];
                var postedAt = new float[count];
                var rose = new bool[count];
                var slid = new float[count];
                var rise = new float[count];
                var gone = new float[count];
                for (var i = 0; i < count; i++)
                {
                    slept[i] = was[i] = _trolls[i].transform.position;
                    seated[i] = before[i] = Head(i);
                    wakeAt[i] = upAt[i] = postedAt[i] = -1f;
                    skid[i] = walked[i] = 0f;
                    turning[i] = new Turning(_trolls[i].transform);
                }

                AtmosphereController.Current.Set(6f, WeatherKind.Clear);
                album = new Album();
                began = last = Time.time;
                traceAt = began + 2f;
                settled = -1f;
                for (var frame = 0; frame < Sec(70f) && (settled < 0f || Time.time < settled + 1.5f || album.Pending > 0); frame++)
                {
                    yield return null;
                    var passed = Mathf.Max(0.001f, Time.time - last);
                    last = Time.time;
                    var all = true;
                    for (var i = 0; i < count; i++)
                    {
                        var troll = _trolls[i];
                        var at = troll.transform.position;
                        var head = Head(i);
                        if (wakeAt[i] < 0f && troll.IsWaking) wakeAt[i] = Time.time;
                        if (troll.IsWaking)
                        {
                            // How fast the head goes up at its fastest: a body of that weight does not spring to its feet.
                            rise[i] = Mathf.Max(rise[i], (head - before[i]) / passed);
                            slid[i] = Mathf.Max(slid[i], Flat(at, slept[i]));
                            rose[i] |= actors[i].Current == TrollActor.Motion.Wake;
                        }

                        before[i] = head;
                        if (upAt[i] < 0f && wakeAt[i] >= 0f && head > seated[i] + 0.6f) upAt[i] = Time.time;
                        if (wakeAt[i] >= 0f && !troll.IsWaking)
                        {
                            // On its feet: from here on every step counts.
                            turning[i].Watch();
                            if (troll.Stride.sqrMagnitude > 0.01f) skid[i] = Mathf.Max(skid[i], Vector3.Angle(troll.Stride, troll.transform.forward));
                            walked[i] += Flat(at, was[i]);
                            gone[i] = Mathf.Max(gone[i], Flat(at, slept[i]));
                            // The one whose fire is a step from its bed has nowhere to walk to; the other crosses the den.
                            var beside = Flat(slept[i], watch.PostOf(troll, out _)) < 1f;
                            if (postedAt[i] < 0f && (beside ? Time.time > upAt[i] + 1f : gone[i] > 1f) && Posted(troll, out _, out _)) postedAt[i] = Time.time;
                        }

                        was[i] = at;
                        all &= postedAt[i] >= 0f;
                    }

                    if (Time.time >= traceAt)
                    {
                        traceAt = Time.time + 4f;
                        for (var i = 0; i < count; i++) Note($"manhã, {Time.time - began:F0} s: troll {Who(i)} {Trail(watch, i, actors[i])}");
                    }

                    var early = wakeAt[0] >= 0f && (wakeAt[1] < 0f || wakeAt[0] <= wakeAt[1]) ? 0 : wakeAt[1] >= 0f ? 1 : -1;
                    if (early >= 0)
                    {
                        var late = early == 0 ? 1 : 0;
                        album.Ask("aurora-1", wakeAt[early] + 0.7f);
                        album.Ask("aurora-2", wakeAt[early] + 1.6f);
                        if (upAt[early] >= 0f) album.Ask("passeio-1", upAt[early] + 2.8f);
                        if (wakeAt[late] >= 0f) album.Ask("aurora-3", wakeAt[late] + 0.8f);
                        if (wakeAt[late] >= 0f) album.Ask("aurora-4", wakeAt[late] + 1.7f);
                        if (upAt[late] >= 0f) album.Ask("passeio-2", upAt[late] + 2.5f);
                        if (postedAt[0] >= 0f || postedAt[1] >= 0f) album.Ask("passeio-3", Time.time + 0.4f);
                    }

                    if (all && settled < 0f)
                    {
                        settled = Time.time;
                        album.Ask("passeio-4", settled + 1f);
                    }

                    var due = album.Next();
                    if (due != null) yield return Shot(due);
                }

                bool morning = true, paced = true, went = true;
                for (var i = 0; i < count; i++)
                {
                    var took = upAt[i] - wakeAt[i];
                    Posted(_trolls[i], out var off, out var turned);
                    var keeps = watch.OnWatch == _trolls[i];
                    Note($"de manhã, o troll {Who(i)} começou a se levantar {wakeAt[i] - began:F1} s depois de amanhecer e ficou de pé em {took:F2} s (cabeça de {seated[i]:F2} m para {Head(i):F2} m, subindo no máximo a {rise[i]:F2} m/s), "
                         + $"saindo {slid[i]:F2} m do lugar enquanto se levantava; depois andou {walked[i]:F1} m, até {gone[i]:F2} m de onde dormiu, e {(postedAt[i] >= 0f ? $"chegou em {postedAt[i] - began:F1} s" : "não chegou")} ao posto "
                         + $"({(keeps ? "a vigia, virado para a entrada" : "o fogo, virado para ele")}; ficou a {off:F2} m dele e {turned:F0} graus fora); virou no máximo a {turning[i].Fastest:F0} graus por segundo e pisou até {skid[i]:F0} graus fora de onde olhava");
                    morning &= wakeAt[i] >= 0f && rose[i] && took > 0.6f && took < 2.2f && rise[i] < 2.2f && slid[i] < 0.05f && !_trolls[i].IsSleeping;
                    went &= postedAt[i] >= 0f && (gone[i] >= 2f || !keeps && Flat(slept[i], watch.FirePost(_trolls[i])) < 1f);
                    paced &= turning[i].Fastest <= TurnLimit && skid[i] <= 5f;
                }

                var lie = Mathf.Abs(wakeAt[0] - wakeAt[1]);
                Expect(morning, "ao amanhecer os dois se levantam sozinhos, com o corpo (sem saltar de pé), sem sair do lugar enquanto se levantam");
                Expect(wakeAt[0] >= 0f && wakeAt[1] >= 0f && lie >= TrollWatch.LieInFrom - 0.15f && lie <= TrollWatch.LieInTo + 0.5f,
                    $"os dois não se levantam juntos: o segundo começou {lie:F1} s depois do primeiro (de 4 a 7 s)");
                Expect(went, "de manhã cada um vai para o posto dele (quem vigia anda pelo menos 2 m; quem dorme junto ao posto do fogo dá só o passo até ele) e termina virado para o que guarda de lá");
                Expect(paced, "de manhã eles andam sem girar nos calcanhares (viram no máximo a 150 graus por segundo) e só pisam para onde olham");
                life.Untouchable = unseen;
                foreach (var troll in _trolls) Rest(troll);
            }

            // ------------------------------------------------------------ the hide under the two lights of the cave

            /// <summary>
            /// The hide of the four tiers under the cold light of the crystals, where the common troll must not pass for
            /// the blue one, and by the fire. The hero stands beside it, lit by the same light, and the log says what
            /// colour the picture shows on its belly, chest and face.
            /// </summary>
            private IEnumerator Light()
            {
                Hud(false);
                AtmosphereController.Current.Set(10f, WeatherKind.Clear);
                var life = _kaya.Health;
                var unseen = life.Untouchable;
                life.Untouchable = true;
                yield return Stand(_park, 0f, 10f);
                foreach (var troll in _trolls)
                {
                    if (troll.Health.IsDead) troll.Revive();
                    Rest(troll);
                }

                var watch = _cave.DenWatch;
                var model = _trolls[0];
                var actor = model.GetComponent<TrollActor>();
                // The other one waits outside: this is about one hide under two lights.
                Set(_trolls[1], _centre, Quaternion.identity);
                yield return Frames(2);
                Survey();
                var fire = _cave.DenFire;
                // The coldest light a troll can stand in, with room beside it for the hero and a few steps away for the eye.
                Vector3 cold = default, coldBeside = default, coldEye = default;
                var coldest = 0f;
                foreach (var spot in _spots)
                {
                    var chest = spot.feet + Vector3.up * 1.4f;
                    var glow = _cave.Glow(chest);
                    var blue = glow.b / Mathf.Max(glow.r, 0.001f) * _cave.Shelter(chest);
                    if (blue <= coldest || !TrollWatch.FitsAt(spot.feet) || !Scene(spot.feet, null, out var beside, out var eye)) continue;
                    coldest = blue;
                    cold = spot.feet;
                    coldBeside = beside;
                    coldEye = eye;
                }

                var warm = watch.FirePost(model);
                var fireside = Scene(warm, fire, out var warmBeside, out var warmEye);
                // Where the crystals light one side of it and a fire the other, seen from the side of the crystals: the
                // two together are no color at all, and yet that side of the body has only the cold one.
                Vector3 mixed = default, mixedBeside = default, mixedEye = default;
                var both = false;
                float Shared(Vector3 feet)
                {
                    var chest = feet + Vector3.up * 1.4f;
                    var parts = _cave.Baked(chest);
                    return Mathf.Min(parts.y * 2.4f, parts.z * 1.6f) * _cave.Shelter(chest);
                }

                var shares = new List<(float much, Vector3 feet)>();
                foreach (var spot in _spots) shares.Add((Shared(spot.feet), spot.feet));
                shares.Sort((a, b) => b.much.CompareTo(a.much));
                for (var i = 0; i < shares.Count && !both && shares[i].much > 0.05f; i++)
                {
                    var feet = shares[i].feet;
                    if (!TrollWatch.FitsAt(feet)) continue;
                    _cave.Lean(feet + Vector3.up * 1.4f, out _, out var shining);
                    if (Level(shining).magnitude < 0.3f || !Scene(feet, feet + Level(shining).normalized * 4f, out mixedBeside, out mixedEye)) continue;
                    both = Vector3.Angle(Level(mixedEye - feet), Level(shining)) < 60f;
                    mixed = feet;
                }

                Expect(coldest > 0f, "há na caverna um lugar sob a luz fria onde mostrar o troll com o herói ao lado");
                Expect(fireside, "há junto ao fogo um lugar onde mostrar o troll com o herói ao lado");
                Expect(both, "há entre o fogo e os cristais um lugar onde mostrar o troll com o herói ao lado");
                var tiers = (EnemyTier[])Enum.GetValues(typeof(EnemyTier));
                var places = new[] { ("frio", "sob a luz fria", coldest > 0f, cold, coldBeside, coldEye), ("fogo", "junto ao fogo", fireside, warm, warmBeside, warmEye),
                    ("misto", "entre o fogo e os cristais", both, mixed, mixedBeside, mixedEye) };
                var belly = new Color[places.Length, tiers.Length];
                for (var place = 0; place < places.Length; place++)
                {
                    var (name, _, there, at, hero, from) = places[place];
                    if (!there) continue;
                    Set(model, at + Vector3.up * 0.03f, Quaternion.Euler(0f, Bearing(from - at), 0f));
                    yield return Stand(hero, Bearing(from - hero), 5f);
                    Behold(Perch(from, at), at, hero);
                    for (var t = 0; t < tiers.Length; t++)
                    {
                        actor.Dye(tiers[t]);
                        actor.Held = (TrollActor.Motion.Idle, 0.15f);
                        // The hide follows the light of the place little by little: the first one waits for it.
                        yield return Frames(Sec(t == 0 ? 3f : 0.5f));
                        yield return new WaitForEndOfFrame();
                        var chest = actor.Chest != null ? actor.Chest.position : at + Vector3.up * 1.5f;
                        var hips = actor.Hips != null ? actor.Hips.position : at + Vector3.up * 1.0f;
                        // Half way down the trunk is the straw of the skirt, the same on every tier: the hide is read on
                        // the chest and on the face.
                        var straw = Seen(Vector3.Lerp(hips, chest, 0.55f), out _);
                        var breast = Seen(chest, out var pixel);
                        // The head bone sits behind the tusks: the hide of the face is read on the forehead.
                        var face = actor.Head != null ? Seen(actor.Head.position + Vector3.up * 0.28f, out _) : breast;
                        var him = Seen(_hero.transform.position + Vector3.up * 1.2f, out _);
                        var skin = Color.Lerp(breast, face, 0.5f);
                        belly[place, t] = skin;
                        ScreenCapture.CaptureScreenshot($"{_stem}-luz-{name}-{t + 1}.png");
                        yield return null;
                        var glow = _cave.Glow(at + Vector3.up * 1.4f);
                        var hide = actor.Hide;
                        var shade = actor.Shade;
                        Note($"luz {name}-{t + 1}, {EnemyStats.TierName(tiers[t])}, em {Place(at)}: luz da caverna {Rgb(glow)} (azul sobre vermelho {glow.b / Mathf.Max(glow.r, 0.001f):F2}), frio {actor.Cold:F2}, "
                             + $"tinta {Rgb(hide)} x {hide.a:F2}, sombra {Rgb(shade)}; na imagem, pele (peito e rosto) {Rgb(skin)} (azul sobre vermelho {Bluish(skin):F2}, claridade {Luma(skin):F2}), "
                             + $"peito em ({pixel.x:F0}, {pixel.y:F0}) {Rgb(breast)}, rosto {Rgb(face)}, saia {Rgb(straw)}, herói {Rgb(him)}");
                    }
                }

                actor.Dye(model.Tier);
                actor.Held = null;
                foreach (var troll in _trolls) Rest(troll);
                life.Untouchable = unseen;
                yield return Stand(_park, 0f, 10f);

                int red = Array.IndexOf(tiers, EnemyTier.Red), river = Array.IndexOf(tiers, EnemyTier.Blue), charred = Array.IndexOf(tiers, EnemyTier.Black);
                for (var place = 0; place < places.Length; place++)
                {
                    var (_, name, there, _, _, _) = places[place];
                    if (!there) continue;
                    var least = float.MaxValue;
                    for (var a = 0; a < tiers.Length; a++)
                    for (var b = a + 1; b < tiers.Length; b++)
                        least = Mathf.Min(least, Apart(belly[place, a], belly[place, b]));
                    Expect(least >= 0.05f, $"{name} os quatro tiers têm cores diferentes na imagem (os dois mais parecidos diferem em {least:F2})");
                    if (red < 0 || river < 0 || charred < 0) continue;
                    Expect(Bluish(belly[place, red]) <= Mathf.Min(1.25f, Bluish(belly[place, river]) * 0.8f),
                        $"{name} o troll comum não passa pelo azul (azul sobre vermelho na pele: {Bluish(belly[place, red]):F2} no comum, {Bluish(belly[place, river]):F2} no azul)");
                    Expect(Luma(belly[place, charred]) >= 0.05f && Luma(belly[place, charred]) <= Luma(belly[place, red]) * 0.85f,
                        $"{name} o troll carvão é mais escuro que o comum sem virar uma mancha preta (claridade da pele: {Luma(belly[place, charred]):F2} contra {Luma(belly[place, red]):F2})");
                }
            }

            // ------------------------------------------------------------ what it does with its club when it is not fighting

            /// <summary>
            /// The place an eye sees a troll from the side: it, and the point <paramref name="ahead"/> metres in front of
            /// it, both whole and in clear air.
            /// </summary>
            private bool Beside(Vector3 feet, Vector3 way, float ahead, bool leftHanded, out Vector3 eye)
            {
                eye = default;
                var best = float.MaxValue;
                var point = feet + way * ahead;
                var middle = Vector3.Lerp(feet, point, 0.5f);
                foreach (var spot in _spots)
                {
                    var to = Level(spot.feet - middle);
                    if (to.magnitude < 3.4f || to.magnitude > 6.5f) continue;
                    var from = Perch(spot.feet, middle);
                    if (!Sees(from, feet + Vector3.up * 2.2f) || !Sees(from, feet + Vector3.up * 0.4f) || !Sees(from, point + Vector3.up * 0.3f)) continue;
                    // A little ahead of its flank: the face is seen, and the club does not hide behind the body.
                    var cost = Mathf.Abs(Vector3.Angle(to, way) - 65f) / 15f + Mathf.Abs(to.magnitude - 4.2f);
                    // On the side of the club, or the body and the pot hide what it does.
                    if (Vector3.Cross(way, to).y > 0f == leftHanded) cost += 3f;
                    if (cost >= best) continue;
                    best = cost;
                    eye = spot.feet;
                }

                return best < float.MaxValue;
            }

            /// <summary>
            /// By day whoever keeps the fire stirs it, by itself, and then the other when the watch changes; a blow from
            /// above meets the floor under the cold light and by the fire; and one that waits for its turn defies the hero.
            /// Seen by an eye of the capture's own.
            /// </summary>
            private IEnumerator Gestures()
            {
                Hud(false);
                var watch = _cave.DenWatch;
                var life = _kaya.Health;
                var unseen = life.Untouchable;
                life.Untouchable = true;
                AtmosphereController.Current.Set(10f, WeatherKind.Clear);
                yield return Stand(_park, 0f, 10f);
                foreach (var troll in _trolls)
                {
                    if (troll.Health.IsDead) troll.Revive();
                    Rest(troll);
                    troll.enabled = true;
                }

                watch.Restart();
                yield return Frames(3);
                foreach (var troll in _trolls) Post(troll);
                Survey();
                for (var turn = 0; turn < _trolls.Count; turn++)
                {
                    if (turn > 0)
                    {
                        // The other one's turn at the fire: they change places the way they do by themselves.
                        var relieved = _trolls.IndexOf(watch.OnWatch);
                        watch.Relieve();
                        for (var frame = 0; frame < Sec(60f); frame++)
                        {
                            if (watch.OnWatch != null && watch.OnWatch != _trolls[Mathf.Max(0, relieved)] && Posted(_trolls[0], out _, out _) && Posted(_trolls[1], out _, out _)) break;
                            yield return null;
                        }
                    }

                    var keeper = _trolls[0] == watch.OnWatch ? 1 : 0;
                    var body = _trolls[keeper];
                    var actor = body.GetComponent<TrollActor>();
                    var name = $"atica-{Who(keeper).ToLowerInvariant()}";
                    var way = Level(watch.Fire - body.transform.position).normalized;
                    var seen = Beside(body.transform.position, way, 1.8f, actor.LeftHanded, out var side);
                    Expect(seen, $"há na toca um lugar de onde ver o troll {Who(keeper)} atiçar o fogo");
                    if (!seen) continue;
                    yield return Stand(side, Bearing(watch.Fire - side), 5f);
                    Behold(Perch(side, watch.Fire), body.transform.position, watch.Fire - way * 0.2f);
                    var asked = Time.time;
                    for (var frame = 0; frame < Sec(28f) && actor.BeganAt(TrollActor.Motion.Stoke) < asked; frame++) yield return null;
                    var began = actor.BeganAt(TrollActor.Motion.Stoke);
                    Expect(began >= asked, $"o troll {Who(keeper)}, que cuida do fogo, atiça as brasas sozinho");
                    if (began < asked) continue;
                    Note($"troll {Who(keeper)}: começou a atiçar o fogo {began - asked:F1} s depois de a câmera chegar, a {Flat(body.transform.position, watch.Fire):F2} m do meio dele");
                    var stirred = watch.Stirred;
                    var album = new Album();
                    var at = new[] { 0.75f, TrollActor.Pokes[0] + 0.03f, 1.35f, TrollActor.Pokes[1] + 0.10f, TrollActor.Pokes[2] + 0.10f, 2.62f, 3.15f, 3.65f };
                    for (var i = 0; i < at.Length; i++) album.Ask($"{name}-{i + 1}", began + at[i]);
                    float farthest = 0f, lowest = float.MaxValue, highest = 0f;
                    var was = 0f;
                    for (var frame = 0; frame < Sec(5.6f); frame++)
                    {
                        yield return null;
                        var now = Time.time - began;
                        foreach (var poke in TrollActor.Pokes)
                        {
                            if (was >= poke || now < poke) continue;
                            yield return new WaitForEndOfFrame();
                            var tip = actor.ClubHead.position;
                            farthest = Mathf.Max(farthest, Flat(tip, watch.Fire));
                            lowest = Mathf.Min(lowest, tip.y - watch.Fire.y);
                            highest = Mathf.Max(highest, tip.y - watch.Fire.y);
                        }

                        was = now;
                        var due = album.Next();
                        if (due != null) yield return Shot(due);
                    }

                    Note($"troll {Who(keeper)}: nas cutucadas a cabeça do porrete chegou a no máximo {farthest:F2} m do meio do fogo, entre {lowest:F2} e {highest:F2} m acima do chão; as fagulhas saltaram {watch.Stirred - stirred} vezes");
                    Expect(farthest <= 0.62f && lowest >= -0.05f && highest <= 0.45f && watch.Stirred - stirred >= 3,
                        $"o porrete do troll {Who(keeper)} entra nas brasas ({farthest:F2} m do meio do fogo, no máximo a {highest:F2} m do chão) e as fagulhas saltam");
                }

                // The rest is asked for: one troll alone, its brain still.
                var one = _trolls[0];
                var limbs = one.GetComponent<TrollActor>();
                foreach (var troll in _trolls) Rest(troll);
                Set(_trolls[1], _centre, Quaternion.identity);
                yield return Frames(2);
                Survey();
                foreach (var (name, warm) in new[] { ("frio", false), ("fogo", true) })
                {
                    // Where it stands, where the club comes down and where the eye is: the coldest and the warmest light with room for all.
                    Vector3 place = default, facing = default, eye = default;
                    var best = 0f;
                    foreach (var spot in _spots)
                    {
                        if (!TrollWatch.FitsAt(spot.feet)) continue;
                        var glow = _cave.Glow(spot.feet + Vector3.up * 0.6f);
                        var worth = warm ? glow.r : glow.b / Mathf.Max(glow.r, 0.001f);
                        if (worth <= best) continue;
                        for (var turn = 0f; turn < 360f; turn += 45f)
                        {
                            var way = Way(turn);
                            if (!Floor(spot.feet + way * 2.3f, out var struck) || Mathf.Abs(struck.y - spot.feet.y) > 0.12f || Flat(struck, _cave.DenFire) < 1.6f ||
                                !_cave.Air(struck + Vector3.up * 0.8f) || !Beside(spot.feet, way, 2.3f, false, out var from)) continue;
                            best = worth;
                            place = spot.feet;
                            facing = way;
                            eye = from;
                            break;
                        }
                    }

                    Expect(best > 0f, $"há na toca um lugar onde mostrar a pancada no chão ({name})");
                    if (best <= 0f) continue;
                    Set(one, place + Vector3.up * 0.03f, Quaternion.LookRotation(facing));
                    yield return Stand(eye, Bearing(place - eye), 5f);
                    Behold(Perch(eye, place + facing), place, place + facing * 2.3f);
                    yield return Frames(Sec(2.5f));
                    limbs.Show(TrollActor.Motion.Smash);
                    var began = Time.time;
                    var album = new Album();
                    var after = new[] { -0.03f, 0.04f, 0.11f, 0.20f, 0.33f, 0.52f, 0.80f, 1.25f };
                    for (var i = 0; i < after.Length; i++) album.Ask($"pancada-{name}-{i + 1}", began + TrollActor.Contact + after[i]);
                    for (var frame = 0; frame < Sec(4f) && album.Pending > 0; frame++)
                    {
                        yield return null;
                        var due = album.Next();
                        if (due != null) yield return Shot(due);
                    }

                    yield return Frames(Sec(1.2f));
                    if (warm) continue;
                    Behold(Perch(eye, place + facing * 0.5f), place, place + facing * 0.8f);
                    yield return Frames(Sec(0.5f));
                    limbs.Show(TrollActor.Motion.Taunt);
                    began = Time.time;
                    after = new[] { 0.31f, TrollActor.Knocks[0] + 0.05f, 0.73f, TrollActor.Knocks[1] + 0.08f, 1.40f, 1.62f };
                    for (var i = 0; i < after.Length; i++) album.Ask($"provoca-{i + 1}", began + after[i]);
                    for (var frame = 0; frame < Sec(4f) && album.Pending > 0; frame++)
                    {
                        yield return null;
                        var due = album.Next();
                        if (due != null) yield return Shot(due);
                    }

                    yield return Frames(Sec(1f));
                }

                foreach (var troll in _trolls) Rest(troll);
                life.Untouchable = unseen;
                yield return Stand(_park, 0f, 10f);
            }

            // ------------------------------------------------------------ killed where it slept

            /// <summary>
            /// Killed in its sleep, a troll does not stand up to die: it tumbles from where it sits, lies on the floor
            /// it fell on with the light of the fire on it, turns to dust and only then leaves its tusk. The hero is no
            /// part of this (nothing sees him, and the eye is the capture's own); what kills it is the capture.
            /// </summary>
            private IEnumerator Tumble()
            {
                Hud(false);
                AtmosphereController.Current.Set(22f, WeatherKind.Clear);
                yield return Stand(_park, 0f, 10f);
                var life = _kaya.Health;
                var unseen = life.Untouchable;
                life.Untouchable = true;
                foreach (var troll in _trolls)
                {
                    // After the encounter both are dust: they come back the way the Blood Moon brings them.
                    if (troll.Health.IsDead) troll.Revive();
                    Rest(troll);
                    troll.enabled = true;
                }

                yield return Frames(3);
                Survey();
                var seats = new[] { _trolls[0].Home, _trolls[1].Home };
                var found = Outlook(seats, out var feet, Facing(_trolls)) || Pick(DoorBearing, 9.5f, out feet) || Pick(DoorBearing, 9.5f, out feet, 180f);
                Expect(found, "há na toca um lugar livre de onde olhar o troll adormecido");
                if (!found)
                {
                    life.Untouchable = unseen;
                    yield break;
                }

                yield return Overlook(feet, seats);
                // Sound asleep first: sat down (the second a while after the first), and a while into the sleeping loop.
                var asleep = false;
                for (var frame = 0; frame < Sec(22f) && !asleep; frame++)
                {
                    yield return null;
                    asleep = true;
                    foreach (var troll in _trolls)
                        asleep &= troll.IsSleeping && troll.GetComponent<TrollActor>().Current == TrollActor.Motion.Sleep;
                }

                yield return Frames(Sec(2f));
                Expect(asleep, "os dois dormem sentados antes de um deles ser morto");
                // The one the eye sees better: the nearer of the two.
                EnemyBrain victim = _trolls[0], other = _trolls[1];
                if (Flat(other.transform.position, _cam.transform.position) < Flat(victim.transform.position, _cam.transform.position)) (victim, other) = (other, victim);
                var actor = victim.GetComponent<TrollActor>();
                // The whole of the fall in the picture: where it sits, where its head will come down, and the other one.
                Behold(_cam.transform.position, victim.transform.position, victim.transform.position - victim.transform.forward * 2.3f, other.transform.position);
                yield return Frames(Sec(0.5f));
                var known = new HashSet<MaterialPickup>();
                foreach (var pickup in MaterialPickup.Active)
                    if (pickup != null) known.Add(pickup);
                float Head() => actor.Head != null ? actor.Head.position.y - victim.transform.position.y : float.NaN;
                var seated = Head();
                // The club beside it: the hand opens and nothing takes it from there.
                Vector3 grip = actor.Club != null ? actor.Club.position : default, clubHead = actor.ClubHead != null ? actor.ClubHead.position : default;
                float slid = 0f, dropped = 0f;
                yield return new WaitForEndOfFrame();
                var lit = actor.Chest != null ? Luma(Seen(actor.Chest.position, out _)) : float.NaN;
                ScreenCapture.CaptureScreenshot(_stem + "-tomba-1.png");
                yield return null;
                victim.Health.TakeDamage(99999f, Element.None, true);
                var struck = Time.time;
                var gone = TrollActor.RestSeconds + TrollActor.DustSeconds;
                float peak = seated, downAt = -1f, lying = float.NaN, low = float.MaxValue, sunk = float.MaxValue, limb = float.MaxValue;
                float tuskAt = -1f, tuskOff = float.NaN, litDown = float.NaN;
                var middle = victim.transform.position;
                var album = new Album();
                album.Ask("tomba-2", struck + 0.13f);
                album.Ask("tomba-3", struck + 0.30f);
                album.Ask("tomba-4", struck + 0.50f);
                album.Ask("tomba-5", struck + 2.6f);
                album.Ask("tomba-6", struck + TrollActor.RestSeconds + TrollActor.DustSeconds * 0.45f);
                album.Ask("tomba-7", struck + gone + 0.8f);
                for (var frame = 0; frame < Sec(gone + 4f) && (album.Pending > 0 || Time.time < struck + gone + 1.2f); frame++)
                {
                    yield return null;
                    var dead = Time.time - struck;
                    var head = Head();
                    if (!float.IsNaN(head) && dead < TrollActor.RestSeconds)
                    {
                        peak = Mathf.Max(peak, head);
                        if (downAt < 0f && head < 0.7f) downAt = dead;
                    }

                    if (actor.Club != null && actor.ClubHead != null && dead < TrollActor.RestSeconds)
                    {
                        slid = Mathf.Max(slid, Mathf.Max(Flat(actor.Club.position, grip), Flat(actor.ClubHead.position, clubHead)));
                        dropped = grip.y - actor.Club.position.y;
                    }

                    // Down and still: how the body lies on the rock under it.
                    if (dead > 1.6f && dead < TrollActor.RestSeconds)
                    {
                        lying = head;
                        Lie(actor, ref low, ref sunk, ref limb);
                        if (actor.Hips != null) middle = actor.Hips.position;
                    }

                    foreach (var pickup in MaterialPickup.Active)
                    {
                        if (pickup == null || !known.Add(pickup) || pickup.Material == null || pickup.Material.Id != "presa_de_troll" || tuskAt >= 0f) continue;
                        tuskAt = dead;
                        tuskOff = Flat(pickup.transform.position, middle);
                    }

                    var due = album.Next();
                    if (due == null) continue;
                    yield return new WaitForEndOfFrame();
                    if (due == "tomba-5" && actor.Chest != null) litDown = Luma(Seen(actor.Chest.position, out _));
                    ScreenCapture.CaptureScreenshot($"{_stem}-{due}.png");
                    yield return null;
                }

                var otherActor = other.GetComponent<TrollActor>();
                Note($"morto onde dormia, o troll de {Place(victim.Home)} tinha a cabeça a {seated:F2} m, ela subiu no máximo a {peak:F2} m e passou abaixo de 0,70 m em {downAt:F2} s; "
                     + $"ficou a {lying:F2} m. O outro {(other.IsSleeping ? "continua dormindo" : other.IsWaking ? "está se levantando" : "está em troll_" + TrollActor.FileOf(otherActor.Current))}");
                Note($"corpo caído onde dormia: entre cabeça, peito e quadril, o mais baixo ficou {low:F2} m acima da rocha sob ele e no máximo {Mathf.Max(0f, -sunk):F2} m mais fundo do que a queda o deixa sobre chão plano; "
                     + $"a mão ou o pé mais baixo, {limb:F2} m acima da rocha; virou {actor.FallTurned:F0} graus para cair (pedia {actor.FallAsked:F0})");
                Note($"corpo caído onde dormia: na imagem o peito tinha claridade {lit:F2} sentado e {litDown:F2} deitado junto ao fogo; a presa apareceu {tuskAt:F2} s depois da morte, a {tuskOff:F2} m do quadril");
                Expect(victim.Health.IsDead && peak < seated + 0.25f && downAt > 0.15f && downAt < 1.5f,
                    "morto onde dormia, o troll tomba de onde está sentado, sem se levantar antes");
                Expect(slid <= 0.12f && dropped > 0f && dropped < 0.35f,
                    $"morto onde dormia, a mão se abre e o porrete fica onde estava (andou no máximo {slid:F2} m, e o cabo desceu {dropped:F2} m até o chão)");
                Expect(low >= 0.02f && sunk >= -0.08f, $"morto onde dormia, o corpo fica sobre o chão, sem afundar na rocha (entre cabeça, peito e quadril, o mais baixo a {low:F2} m dela)");
                Expect(limb >= -0.12f, $"morto onde dormia, as mãos e os pés não ficam dentro da pedra (o mais baixo a {limb:F2} m da rocha sob ele)");
                Expect(tuskAt >= TrollActor.RestSeconds + TrollActor.DustSeconds * 0.5f - 0.15f && tuskOff <= 1.6f,
                    $"a presa só aparece quando o corpo vira pó, onde ele estava (apareceu {tuskAt:F2} s depois da morte, a {tuskOff:F2} m do quadril)");
                Expect(float.IsNaN(lit) || float.IsNaN(litDown) || litDown >= lit * 0.55f,
                    $"o corpo caído junto ao fogo não perde a luz (claridade do peito na imagem: {lit:F2} sentado, {litDown:F2} deitado)");
                // One of the two lives in a mirror: the other falls as well, and its club stays too.
                if (!other.Health.IsDead && other.IsSleeping && otherActor.Club != null && otherActor.ClubHead != null)
                {
                    grip = otherActor.Club.position;
                    clubHead = otherActor.ClubHead.position;
                    slid = 0f;
                    other.Health.TakeDamage(99999f, Element.None, true);
                    for (var frame = 0; frame < Sec(1.4f); frame++)
                    {
                        yield return null;
                        slid = Mathf.Max(slid, Mathf.Max(Flat(otherActor.Club.position, grip), Flat(otherActor.ClubHead.position, clubHead)));
                        dropped = grip.y - otherActor.Club.position.y;
                    }

                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(_stem + "-tomba-8.png");
                    yield return null;
                    Expect(slid <= 0.12f && dropped > 0f && dropped < 0.35f,
                        $"o porrete do outro ({(otherActor.LeftHanded ? "canhoto" : "destro")}) também fica onde estava (andou no máximo {slid:F2} m, e o cabo desceu {dropped:F2} m)");
                }

                life.Untouchable = unseen;
            }

            // ------------------------------------------------------------ the encounter

            private IEnumerator Fight()
            {
                Hud(true);
                AtmosphereController.Current.Set(22f, WeatherKind.Clear);
                yield return Stand(_park, 0f, 10f);
                foreach (var troll in _trolls) Rest(troll);
                Survey();
                var found = Pick(DoorBearing, 9.5f, out var start) || Pick(DoorBearing, 9.5f, out start, 180f);
                Expect(found, "há na toca um lugar livre por onde o herói chega");
                if (!found) yield break;

                var health = _kaya.Health;
                // A blade that lasts the whole fight: the branch he starts with breaks long before a hide like this gives in.
                _kaya.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 2)), equip: true, silent: true);
                var attack = 0;
                foreach (var troll in _trolls) attack = Mathf.Max(attack, troll.Attack);
                // He keeps the life he really has, so that the orb shows what a blow costs. Only against trolls of a later
                // tier, that would kill him before the second blow, does the capture give him more.
                if (health.Max < attack * 3.3f)
                {
                    Warn($"a vida do herói subiu de {health.Max:F0} para {Mathf.Ceil(attack * 3.3f):F0}, para ele aguentar trolls de ataque {attack}");
                    health.SetMax(Mathf.Ceil(attack * 3.3f), true);
                }
                else health.HealFully();

                yield return Stand(start, Bearing(_cave.DenFire - start), 7f);
                var fighters = new List<Fighter>();
                for (var i = 0; i < _trolls.Count; i++)
                {
                    fighters.Add(new Fighter(_trolls[i], Who(i)));
                    _trolls[i].enabled = true;
                }

                // The brains were off and the bodies were only just set down at home: what each of them last did is its
                // own again after a step or two.
                yield return Frames(2);
                Note($"luta: o herói chega por {Place(start)} com {Life():F0} de vida e {(_kaya.Weapon != null ? _kaya.Weapon.Name : "as mãos vazias")}; cada troll tem {_trolls[0].Health.Max:F0} de vida e ataque {attack}");
                // Asleep by their own clock before he takes a step: one sits down, and the other a while after it.
                var down = false;
                for (var i = 0; i < Sec(22f) && !down; i++)
                {
                    down = true;
                    foreach (var fighter in fighters)
                    {
                        fighter.Watch(_hero.transform.position, 0f, _cave);
                        down &= fighter.Slept;
                    }

                    yield return null;
                }

                for (var i = 0; i < Sec(1.5f); i++)
                {
                    foreach (var fighter in fighters) fighter.Watch(_hero.transform.position, 0f, _cave);
                    yield return null;
                }

                var known = new HashSet<MaterialPickup>();
                foreach (var pickup in MaterialPickup.Active)
                    if (pickup != null) known.Add(pickup);
                var prey = fighters[0];
                foreach (var fighter in fighters)
                    if (Flat(fighter.Brain.transform.position, start) < Flat(prey.Brain.transform.position, start)) prey = fighter;
                Fighter lead = null, aimed = null, close = null;
                var landing = new List<Fighter>();
                var pushes = new List<(int due, Vector3 origin, string who)>();
                int phase = 0, since = 0, sinceShot = 100000, sinceFall = 100000, sinceTarget = 0, shot = 0, fallen = 0, hung = 0, loose = 0, settledFor = 0;
                int heals = 0, blows = 0, hits = 0, smashes = 0, sweeps = 0, firm = 0, firmHits = 0, dodged = 0, outside = 0, side = 0;
                int together = 0, huddled = 0, both = 0, flanked = 0, stray = 0, stuck = -1, tries = 0, streak = 0, longest = 0, handed = 0;
                Fighter struckLast = null, downed = null;
                var overlook = 0f;
                var settledView = false;
                float nearest = float.MaxValue, taken = 0f, indoors = 1f, apart = float.MaxValue, flank = 0f;
                float stuckAt = -1f, backedBefore = 0f, pressedAt = -1f, pressedBack = 0f;
                var pressedCornered = false;
                var nearestWhen = "";
                var life = Life();
                var heroWas = _hero.transform.position;
                bool done = false, reached = true;
                // Counted in frames of the capture, whatever their length.
                var last = Phases.Length - 1;
                for (var frame = 0; frame < Sec(200f) && !done; frame++)
                {
                    var hero = _hero.transform.position;
                    var stepped = Flat(hero, heroWas);
                    foreach (var fighter in fighters)
                    {
                        fighter.Watch(hero, stepped, _cave);
                        // Down and still: how the body lies on the rock under it.
                        if (!fighter.Died || fighter.Dust) continue;
                        var lain = Time.time - fighter.DiedAt;
                        if (lain >= TrollActor.FallAt + 0.4f && lain < TrollActor.RestSeconds) Lie(fighter.Actor, ref fighter.Low, ref fighter.Sunk, ref fighter.Limb);
                    }

                    indoors = Mathf.Min(indoors, _cave.Shelter(hero + Vector3.up * 0.15f), _cave.Shelter(hero + Vector3.up * 1.6f));
                    Fighter raising = null;
                    if (lead == null)
                        foreach (var fighter in fighters)
                            if (fighter.Noticed && (lead == null || Flat(fighter.Brain.transform.position, hero) < Flat(lead.Brain.transform.position, hero))) lead = fighter;

                    // The two of them: how near each other they come, how far round the hero from each other they
                    // stand, and whether both ever have a blow on its way at once.
                    if (fighters.Count == 2)
                    {
                        Fighter one = fighters[0], two = fighters[1];
                        if (!one.Died && !two.Died && one.StoodAt >= 0f && two.StoodAt >= 0f)
                        {
                            var between = Flat(one.Brain.transform.position, two.Brain.transform.position);
                            if (between < apart)
                            {
                                string Doing(Fighter f) =>
                                    $"o troll {f.Name} em {Place(f.Brain.transform.position)}, {(f.Brain.IsBackingOff ? "recuando" : f.Brain.IsWindingUp ? "de golpe armado" : f.Brain.Stride.sqrMagnitude > 0.01f ? $"andando a {f.Brain.Stride.magnitude:F1} m/s" : "parado")}, a {Flat(f.Brain.transform.position, hero):F2} m do herói";
                                nearestWhen = $"na fase \"{Phases[phase]}\", {Doing(one)}; {Doing(two)}";
                            }

                            apart = Mathf.Min(apart, between);
                            together++;
                            if (between < 2f) huddled++;
                            if (one.Brain.IsWindingUp && two.Brain.IsWindingUp) both++;
                            if (Flat(one.Brain.transform.position, hero) < 4.5f && Flat(two.Brain.transform.position, hero) < 4.5f)
                            {
                                flank += Vector3.Angle(Level(one.Brain.transform.position - hero), Level(two.Brain.transform.position - hero));
                                flanked++;
                            }
                        }
                    }

                    // What they leave: whose it is, how long after it fell and how far from where it lay.
                    foreach (var pickup in MaterialPickup.Active)
                    {
                        if (pickup == null || !known.Add(pickup) || pickup.Material == null || pickup.Material.Id != "presa_de_troll") continue;
                        Fighter owner = null;
                        foreach (var fighter in fighters)
                            if (fighter.Died && fighter.TuskAfter < 0f &&
                                (owner == null || Flat(pickup.transform.position, fighter.Middle) < Flat(pickup.transform.position, owner.Middle))) owner = fighter;
                        if (owner == null)
                        {
                            stray++;
                            continue;
                        }

                        owner.TuskAfter = Time.time - owner.DiedAt;
                        owner.TuskOff = Flat(pickup.transform.position, owner.Middle);
                    }

                    // The blows whose wind-up ended in this frame, and what they cost him.
                    var lost = life - Life();
                    landing.Clear();
                    foreach (var fighter in fighters)
                        if (fighter.Struck) landing.Add(fighter);
                    foreach (var fighter in landing)
                    {
                        blows++;
                        // Whose blow it was, with the other on its feet and near enough to have struck instead.
                        var waited = false;
                        foreach (var other in fighters)
                            waited |= other != fighter && !other.Died && other.RoaredAt >= 0f && Time.time > other.RoaredAt + 5f && !other.Brain.IsStunned && Flat(other.Brain.transform.position, hero) < 5f;
                        if (struckLast != null && struckLast != fighter) handed++;
                        streak = !waited ? 0 : struckLast == fighter ? streak + 1 : 1;
                        longest = Mathf.Max(longest, streak);
                        struckLast = fighter;
                        if (fighter.Kind == TrollActor.Motion.Smash) smashes++;
                        else if (fighter.Kind == TrollActor.Motion.Sweep) sweeps++;
                        // Where he was when the brain measured the blow: the push it gives him may already have begun.
                        var gap = Flat(fighter.Brain.transform.position, heroWas);
                        var moved = Flat(heroWas, fighter.HeroAtWindup);
                        var share = Mathf.Max(0f, lost) / landing.Count;
                        var still = moved < 0.6f;
                        // How far from straight ahead of the troll he was: each blow only reaches so far to either side.
                        var ahead = heroWas - fighter.Brain.transform.position;
                        ahead.y = 0f;
                        var off = Vector3.Angle(fighter.Brain.transform.forward, ahead);
                        var arc = fighter.Kind == TrollActor.Motion.Smash ? TrollActor.SmashArc : TrollActor.SweepArc;
                        // He may have run a step between the brain's reckoning and this one: a few degrees are his.
                        if (landing.Count == 1 && share > 0f && off > arc + 5f) outside++;
                        if (fighter.Kind == TrollActor.Motion.Smash && gap <= Reach && share <= 0f && off > arc) dodged++;
                        if (fighter.Kind == TrollActor.Motion.Smash && still && gap <= Reach)
                        {
                            firm++;
                            if (share > 0f) firmHits++;
                        }

                        if (share > 0f)
                        {
                            hits++;
                            taken += share;
                            pushes.Add((frame + Sec(1f), heroWas, fighter.Name));
                        }

                        Note($"golpe {blows}, troll {fighter.Name}, troll_{TrollActor.FileOf(fighter.Kind)}: armado com o herói a {fighter.ArmedAt:F2} m{(fighter.ArmedCornered ? " (sem espaço para recuar)" : "")}, "
                             + $"preparo de {Time.time - fighter.WindupAt:F2} s, troll a {gap:F2} m do herói " + (still ? "parado" : $"que andou {moved:F2} m no preparo")
                             + $" e estava a {off:F0} graus da frente dele, tirou {share:F0} de vida (ficou com {Life():F0})");
                    }

                    var dead = 0;
                    foreach (var fighter in fighters)
                        if (fighter.Died) dead++;
                    if (dead > fallen)
                    {
                        fallen = dead;
                        sinceFall = 0;
                        // Until now the blade was shared between the two: whoever is left gets the whole time again.
                        sinceTarget = 0;
                    }

                    switch (phase)
                    {
                        case 0:
                            // He walks up to the nearest sleeper: asleep it only hears him when he is almost on it.
                            nearest = Mathf.Min(nearest, Flat(prey.Brain.transform.position, hero));
                            Steer(prey.Brain.transform.position, 0.5f);
                            if (lead != null)
                            {
                                phase = 1;
                                since = 0;
                            }
                            else if (since > Sec(16f))
                            {
                                reached = false;
                                done = true;
                            }

                            break;
                        case 1:
                            // Back the way he came while it gets up, so that it has to walk to him.
                            Steer(start, 1f);
                            if (Flat(hero, lead.Brain.transform.position) >= 4.8f || Flat(hero, start) < 0.7f || since > Sec(5f))
                            {
                                phase = 2;
                                since = 0;
                            }

                            break;
                        case 2:
                            // He turns to it and stands there, hands down, until he has been hit from above and seen the sweep.
                            if (since < Sec(0.4f)) Steer(lead.Brain.transform.position, 0.06f);
                            else PlayerInputReader.ScriptedMove = Vector2.zero;
                            if (smashes > 0 && sweeps > 0 && firmHits > 0 || since > Sec(26f))
                            {
                                phase = 3;
                                since = 0;
                            }

                            break;
                        case 3:
                        {
                            // He steps out from under the club: while a blow from above is on its way he runs round
                            // whoever raised it, at arm's length, and stands still for everything else.
                            foreach (var fighter in fighters)
                                if (!fighter.Died && fighter.Brain.IsWindingUp && fighter.Actor.Current == TrollActor.Motion.Smash) raising = fighter;
                            if (raising == null)
                            {
                                PlayerInputReader.ScriptedMove = Vector2.zero;
                                side = 0;
                            }
                            else
                            {
                                var centre = raising.Brain.transform.position;
                                var from = hero - centre;
                                from.y = 0f;
                                if (side == 0)
                                {
                                    // Round by the side with more room: the den is small, and the other troll is in it.
                                    var room = new float[2];
                                    for (var i = 0; i < 2; i++)
                                    {
                                        var at = centre + Quaternion.Euler(0f, i == 0 ? -80f : 80f, 0f) * from;
                                        room[i] = _cave.Air(at + Vector3.up * 0.9f) && _cave.Air(at + Vector3.up * 1.8f) ? Flat(at, _cave.DenFire) : -1f;
                                        foreach (var fighter in fighters)
                                            if (!fighter.Died && fighter != raising) room[i] = Mathf.Min(room[i], Flat(at, fighter.Brain.transform.position));
                                    }

                                    side = room[1] >= room[0] ? 1 : -1;
                                }

                                Steer(centre + Quaternion.Euler(0f, 70f * side, 0f) * from, 1f);
                            }

                            if (dodged > 0 || since > Sec(18f))
                            {
                                phase = 4;
                                since = 0;
                            }

                            break;
                        }
                        case 4:
                        {
                            // Against its belly: he runs up to the nearest one and stops there. It has no room to swing,
                            // and takes a heavy step back before it raises the club.
                            if (close == null || close.Died)
                            {
                                close = null;
                                stuck = -1;
                                foreach (var fighter in fighters)
                                    if (!fighter.Died && (close == null || Flat(fighter.Brain.transform.position, hero) < Flat(close.Brain.transform.position, hero))) close = fighter;
                            }

                            var over = close == null || since > Sec(24f);
                            if (close != null)
                            {
                                var room = Flat(close.Brain.transform.position, hero);
                                if (stuck < 0)
                                {
                                    Steer(close.Brain.transform.position, 1f);
                                    if (room < 1.4f)
                                    {
                                        stuck = since;
                                        stuckAt = Time.time;
                                        backedBefore = close.Backed;
                                        tries++;
                                    }
                                }
                                else
                                {
                                    PlayerInputReader.ScriptedMove = Vector2.zero;
                                    if (close.WindupAt > stuckAt && pressedAt < 0f)
                                    {
                                        // The first blow it raises after he stopped against it.
                                        pressedAt = close.ArmedAt;
                                        pressedCornered = close.ArmedCornered;
                                        pressedBack = close.Backed - backedBefore;
                                    }

                                    if (pressedAt >= 0f && (landing.Contains(close) || !close.Brain.IsWindingUp))
                                    {
                                        // He had stopped at its side or its back, and it only came round to face him, or the
                                        // turn was the other's: he goes in again, until he sees one step back.
                                        if (pressedBack < 0.2f && !pressedCornered && pressedAt >= Room && tries < 5 && since < Sec(18f))
                                        {
                                            pressedAt = -1f;
                                            stuck = -1;
                                        }
                                        else over = true;
                                    }
                                    // Thrown away by the other one before this one raised anything: he goes in again.
                                    else if (pressedAt < 0f && room > 2.6f && tries < 4) stuck = -1;
                                    else if (since - stuck > Sec(9f)) over = true;
                                }
                            }

                            if (over)
                            {
                                phase = 5;
                                since = 0;
                            }

                            break;
                        }
                        case 5:
                        {
                            // He fights back: closes in, faces it and cuts, one troll at a time.
                            if (aimed == null || aimed.Died)
                            {
                                aimed = null;
                                sinceTarget = 0;
                                foreach (var fighter in fighters)
                                    if (!fighter.Died && (aimed == null || Flat(fighter.Brain.transform.position, hero) < Flat(aimed.Brain.transform.position, hero))) aimed = fighter;
                            }

                            if (aimed == null)
                            {
                                PlayerInputReader.ScriptedMove = Vector2.zero;
                                phase = 6;
                                since = 0;
                                // The last of them, where it is falling: the view turns to it and stays.
                                foreach (var fighter in fighters)
                                    if (downed == null || fighter.DiedAt > downed.DiedAt) downed = fighter;
                                overlook = Clearest(downed.Middle);
                                break;
                            }

                            var to = aimed.Brain.transform.position - hero;
                            to.y = 0f;
                            var off = Mathf.Abs(Mathf.DeltaAngle(_hero.transform.eulerAngles.y, Bearing(to)));
                            if (to.magnitude > 2.3f) Steer(aimed.Brain.transform.position, to.magnitude > 4.5f ? 1f : 0.5f);
                            else if (off > 20f) Steer(aimed.Brain.transform.position, 0.06f);
                            else
                            {
                                PlayerInputReader.ScriptedMove = Vector2.zero;
                                if (since % Mathf.Max(1, Sec(0.23f)) == 0) PlayerInputReader.ScriptedAttackPress = true;
                            }

                            if (++sinceTarget > Sec(28f))
                            {
                                // The fall and the dust still have to be seen: the capture ends what the sword did not.
                                Warn($"o herói não derrubou o troll {aimed.Name} em 28 s (restavam {aimed.Brain.Health.Current:F0} de vida): a captura deu o último golpe");
                                aimed.Finished = true;
                                aimed.Brain.Health.TakeDamage(99999f, Element.None, true, to);
                            }

                            break;
                        }
                        default:
                        {
                            // He stands over the last one until the dust takes it and what it leaves is on the floor.
                            PlayerInputReader.ScriptedMove = Vector2.zero;
                            var gone = true;
                            foreach (var fighter in fighters) gone &= fighter.Dust;
                            // The last pictures are of what the dust leaves on the floor.
                            settledFor = gone ? settledFor + 1 : 0;
                            if (settledFor > Sec(2.2f) || since > Sec(11f)) done = true;
                            break;
                        }
                    }

                    // Thrown against the rock with the stick pushed he grabs it, and would climb away from the fight
                    // to the end of it: he comes down and off it, and leaves the stick alone until he is on his feet.
                    if (_hero.Current == PlayerMotor.State.Climbing)
                    {
                        if (loose <= 0) hung++;
                        loose = Sec(1.2f);
                        PlayerInputReader.ScriptedMove = new Vector2(0f, -1f);
                    }
                    else if (loose > 0 || !_hero.IsGrounded)
                    {
                        if (loose > 0) loose--;
                        PlayerInputReader.ScriptedMove = Vector2.zero;
                    }

                    var watched = phase == 0 ? prey : phase <= 2 ? lead : phase == 3 ? raising ?? lead : phase == 4 ? close ?? lead : aimed ?? lead;
                    if (phase == last && downed != null)
                    {
                        // On its back it lies somewhere else than where it stood: once more when it is down.
                        if (!settledView && downed.Fell)
                        {
                            settledView = true;
                            overlook = Clearest(downed.Middle);
                        }

                        Swing(overlook, 12f);
                    }
                    else if (watched != null) Regard(watched, fighters, 9f);

                    // One picture every quarter of a second while something happens, fewer in between (in thirtieths of a second).
                    var thirtieths = phase == 0 ? 30
                        : phase == 1 ? 8
                        : phase == 2 ? (lead.Brain.IsWaking || lead.Actor.Current == TrollActor.Motion.Notice || lead.Brain.IsWindingUp && blows < 4 ? 8 : 24)
                        : phase == 3 ? (raising != null ? 6 : 30)
                        : phase == 4 ? (stuck < 0 ? 12 : tries > 1 ? 10 : 6)
                        : phase == 5 ? (sinceFall < Sec(2.7f) ? 8 : since < Sec(8f) ? 24 : 45)
                        // The last one falls in 2,2 s, lies for as long again and is dust a second and a half later.
                        : since < Sec(2.2f) ? 15 : since < Sec(4.2f) ? 30 : 11;
                    var every = Mathf.Max(1, Mathf.RoundToInt(thirtieths * _rate / 30f));
                    // The first blows are always shown as they land, and so is the one he steps out from under. The names
                    // keep two digits, and the last of them are kept for the fall and the dust.
                    var contact = landing.Count > 0 && (blows <= 8 || phase == 3) && shot < 99;
                    if (contact || sinceShot >= every && shot < (phase == last ? 99 : phase == 5 ? 88 : 72))
                    {
                        sinceShot = 0;
                        yield return new WaitForEndOfFrame();
                        ScreenCapture.CaptureScreenshot($"{_stem}-luta-{++shot:D2}.png");
                        var line = $"luta {shot:D2}: herói {Phases[phase]} com {Life():F0} de vida";
                        foreach (var fighter in fighters)
                        {
                            line += $"; troll {fighter.Name} {fighter.State} a {Flat(fighter.Brain.transform.position, _hero.transform.position):F1} m";
                            // Now the pose of this frame is on the bones: whether the head really came round to him.
                            Probe(fighter);
                        }

                        Note(line);
                        // Where the club is as the blow lands.
                        foreach (var fighter in landing)
                        {
                            if (fighter.Actor.ClubHead == null) continue;
                            var club = fighter.Actor.ClubHead.position;
                            Note($"golpe do troll {fighter.Name} no contato: ponta do porrete a {Flat(club, _hero.transform.position):F2} m do herói e {club.y - fighter.Brain.transform.position.y:F2} m acima do chão");
                        }
                    }

                    for (var i = pushes.Count - 1; i >= 0; i--)
                    {
                        if (pushes[i].due > frame) continue;
                        var thrown = Flat(_hero.transform.position, pushes[i].origin);
                        Note($"golpe do troll {pushes[i].who}: um segundo depois o herói está a {thrown:F2} m de onde apanhou");
                        if (thrown < 0.5f) Warn("o golpe quase não tirou o herói do lugar (a rocha atrás dele pode ter segurado)");
                        pushes.RemoveAt(i);
                    }

                    if (health.IsDead) done = true;
                    else if (Life() <= attack * 2.2f)
                    {
                        // Two trolls hit harder than one hero can take standing still: the capture keeps him on his feet.
                        health.HealFully();
                        heals++;
                    }

                    life = Life();
                    heroWas = _hero.transform.position;
                    since++;
                    sinceShot++;
                    sinceFall++;
                    yield return null;
                }

                PlayerInputReader.ScriptedMove = null;
                PlayerInputReader.ScriptedLook = Vector2.zero;
                var sword = 0f;
                var dusted = TrollActor.RestSeconds + TrollActor.DustSeconds * 0.5f - 0.15f;
                foreach (var fighter in fighters)
                {
                    sword += fighter.Sword;
                    Note($"troll {fighter.Name}: {fighter.StoodAt - fighter.NoticedAt:F2} s para se levantar, {fighter.WalkedAt - fighter.NoticedAt:F2} s até o primeiro passo; cabeça a {fighter.Seated:F2} m dormindo, "
                         + $"{fighter.Standing:F2} m de pé e {fighter.Lying:F2} m caído; {fighter.Smashes} golpes de cima e {fighter.Sweeps} varridas; a espada tirou {fighter.Sword:F0}");
                    Note($"troll {fighter.Name}: armou golpe com o herói no mínimo a {(fighter.Nearest < float.MaxValue ? fighter.Nearest.ToString("F2") : "-")} m tendo espaço para recuar, {fighter.Crowded} com ele colado e {fighter.Cornered} sem espaço; "
                         + $"recuou ao todo {fighter.Backed:F2} m em {fighter.BackedFor:F1} s; a barra de vida e os avisos ficaram no máximo a {fighter.BarFar:F2} m do osso da cabeça ({fighter.BarAsleep:F2} m dormindo)");
                    Note($"troll {fighter.Name} caído: virou {fighter.Actor.FallTurned:F0} graus para cair (pedia {fighter.Actor.FallAsked:F0}); entre cabeça, peito e quadril, o mais baixo ficou {fighter.Low:F2} m acima da rocha sob ele "
                         + $"e no máximo {Mathf.Max(0f, -fighter.Sunk):F2} m mais fundo do que a queda o deixa sobre chão plano; a mão ou o pé mais baixo, {fighter.Limb:F2} m; a presa apareceu {fighter.TuskAfter:F2} s depois da morte, a {fighter.TuskOff:F2} m do quadril");
                    Expect(fighter.Slept, $"o troll {fighter.Name} dorme sentado antes de o herói chegar");
                    Expect(fighter.Noticed && fighter.Woke && fighter.Rose && fighter.Standing > fighter.Seated + 0.3f,
                        $"o troll {fighter.Name} acorda e se levanta (cabeça de {fighter.Seated:F2} m para {fighter.Standing:F2} m)");
                    Expect(fighter.Roared, $"o troll {fighter.Name} urra depois de se levantar");
                    Expect(fighter.Died && fighter.Fell, $"o troll {fighter.Name} cai (cabeça a {fighter.Lying:F2} m do chão, de pé a {fighter.Standing:F2} m)");
                    Expect(fighter.Dust, $"o troll {fighter.Name} vira pó");
                    Expect(fighter.Follow <= FollowLimit,
                        $"com o golpe armado o troll {fighter.Name} acompanha o herói devagar (virou no máximo {fighter.Follow:F0} graus num preparo)");
                    Expect(fighter.Shelter >= 0.98f,
                        $"o troll {fighter.Name} fica dos pés à cabeça na luz da caverna, mesmo junto às paredes (o mais para fora que esteve: {fighter.Shelter:F2})");
                    Expect(fighter.Spin <= TurnLimit && fighter.Skid <= 5f,
                        $"o troll {fighter.Name} luta sem girar nos calcanhares (virou no máximo a {fighter.Spin:F0} graus por segundo e pisou até {fighter.Skid:F0} graus fora de onde olhava)");
                    Expect(fighter.Crowded == 0, $"o troll {fighter.Name} não arma golpe com o herói colado no corpo: recua antes ({fighter.Crowded} golpes armados a menos de {Room:F2} m tendo para onde recuar)");
                    Expect(fighter.BarAsleep <= 0.75f && fighter.BarFar <= 1.3f,
                        $"a barra de vida e os avisos do troll {fighter.Name} acompanham a cabeça dele (no máximo a {fighter.BarFar:F2} m do osso da cabeça; dormindo sentado, {fighter.BarAsleep:F2} m)");
                    Expect(fighter.Low >= 0.02f && fighter.Sunk >= -0.08f,
                        $"o corpo caído do troll {fighter.Name} fica sobre o chão, sem afundar na rocha nem desabar para dentro da parede (entre cabeça, peito e quadril, o mais baixo a {fighter.Low:F2} m da rocha sob ele)");
                    Expect(fighter.Limb >= -0.12f, $"as mãos e os pés do troll {fighter.Name} caído não ficam dentro da pedra (o mais baixo a {fighter.Limb:F2} m da rocha sob ele)");
                    Expect(fighter.TuskAfter >= dusted && fighter.TuskOff <= 1.6f,
                        $"a presa do troll {fighter.Name} só aparece quando o corpo vira pó, onde ele estava (apareceu {fighter.TuskAfter:F2} s depois da morte, a {fighter.TuskOff:F2} m do quadril)");
                    if (fighter.Looks < 5) Warn($"a cabeça do troll {fighter.Name} só foi medida {fighter.Looks} vezes virada para o herói: pouco para dizer se ela vira para o lado certo");
                    else
                    {
                        var made = fighter.LookMade / Mathf.Max(0.001f, fighter.LookAsked);
                        Expect(made > 0.7f && made < 1.3f,
                            $"a cabeça do troll {fighter.Name} vira para o lado em que o herói está ({made:F2} do giro pedido, em {fighter.Looks} medidas)");
                    }
                }

                if (fighters.Count == 2)
                {
                    Fighter one = fighters[0], two = fighters[1];
                    var share = together > 0 ? huddled * 100f / together : 0f;
                    var round = flanked > 0 ? flank / flanked : float.NaN;
                    Note($"luta: de pé ao mesmo tempo, os dois ficaram no mínimo a {apart:F2} m um do outro e {share:F0}% do tempo a menos de 2 m; com os dois a menos de 4,5 m do herói, ele os via separados por {round:F0} graus em média; "
                         + $"{both} quadros com os dois de golpe armado");
                    Note($"luta: o golpe passou de um troll ao outro {handed} vezes; com o outro à espera por perto, o mesmo troll golpeou no máximo {longest} vezes seguidas; "
                         + $"o troll {one.Name} provocou o herói {one.Taunts} vezes e o troll {two.Name}, {two.Taunts}");
                    Expect(longest <= 2 && one.Smashes + one.Sweeps > 0 && two.Smashes + two.Sweeps > 0,
                        $"os dois se revezam: nenhum golpeia três vezes seguidas com o outro à espera por perto (no máximo {longest}; {one.Smashes + one.Sweeps} golpes de um e {two.Smashes + two.Sweeps} do outro)");
                    Expect(one.Taunts + two.Taunts > 0, $"quem espera a vez provoca o herói ({one.Taunts + two.Taunts} vezes)");
                    Note($"luta: o troll {two.Name} notou o herói {two.NoticedAt - one.NoticedAt:F2} s depois do troll {one.Name} e urrou {two.RoaredAt - one.RoaredAt:F2} s depois");
                    if (nearestWhen.Length > 0) Note($"luta: o mais perto um do outro foi {nearestWhen}");
                    Expect(apart >= 1.75f && share <= 15f, $"os dois trolls não se amontoam na luta (no mínimo a {apart:F2} m um do outro; {share:F0}% do tempo a menos de 2 m)");
                    Expect(float.IsNaN(round) || round >= 30f, $"o segundo troll cerca o herói pelo lado em vez de vir pelo mesmo rumo (separados por {round:F0} graus em média, vistos por ele)");
                    Expect(both == 0, $"só um troll arma golpe por vez ({both} quadros com os dois de golpe armado)");
                    Expect(one.NoticedAt >= 0f && two.NoticedAt >= 0f && Mathf.Abs(two.NoticedAt - one.NoticedAt) >= 0.3f,
                        $"os dois não acordam no mesmo instante: o vizinho acorda com o urro do primeiro ({Mathf.Abs(two.NoticedAt - one.NoticedAt):F2} s entre um e outro)");
                    Expect(one.RoaredAt >= 0f && two.RoaredAt >= 0f && Mathf.Abs(two.RoaredAt - one.RoaredAt) >= TrollWatch.RoarApart - 0.05f,
                        $"os dois não urram em uníssono ({Mathf.Abs(two.RoaredAt - one.RoaredAt):F2} s entre o começo de um urro e o do outro)");
                }

                var tusks = 0;
                foreach (var pickup in MaterialPickup.Active)
                    if (pickup != null && pickup.Material != null && pickup.Material.Id == "presa_de_troll") tusks++;
                Note($"luta: {blows} golpes, {hits} acertaram e tiraram {taken:F0} de vida; a captura curou o herói {heals} vezes; {tusks} presas de troll no chão ({stray} sem dono)");
                Note($"luta: colado no troll ({tries} vezes), o herói viu o primeiro golpe ser armado a {pressedAt:F2} m, depois de o troll recuar {pressedBack:F2} m{(pressedCornered ? " (sem espaço para recuar)" : "")}");
                Expect(reached, $"o herói chega perto do troll adormecido (ficou a {nearest:F2} m; ele ouve este herói a {SleepingEar * health.Loudness:F2} m)");
                Expect(blows > 0 && smashes > 0 && sweeps > 0, $"os trolls golpeiam de cima e varrem ({smashes} golpes de cima, {sweeps} varridas)");
                Expect(firm > 0 && firmHits == firm, $"o golpe de cima tira vida do herói parado ao alcance ({firmHits} de {firm})");
                Expect(dodged > 0, $"quem sai de lado a tempo não apanha do golpe de cima ({dodged} caíram ao lado do herói, com ele ao alcance)");
                Expect(outside == 0, $"nenhum golpe acerta quem está fora do arco dele ({outside} acertaram)");
                // With rock behind it there is no step back to take: it swings from where it stands, and that is no fault.
                if (pressedCornered) Warn($"colado no troll, o herói o encontrou sem espaço para recuar: o golpe saiu de onde ele estava, a {pressedAt:F2} m, e o recuo não foi mostrado");
                // Whether it steps back is a rule with a test of its own; here it is a matter of luck where he ends up.
                else if (pressedAt >= Room && pressedBack < 0.2f)
                    Warn($"colado no troll {tries} vezes, o herói viu o espaço se abrir de outro jeito (o troll deu a volta para o encarar ou cedeu a vez): o golpe foi armado a {pressedAt:F2} m e o passo atrás não foi mostrado");
                else
                    Expect(pressedAt >= Room && pressedBack >= 0.2f,
                        $"com o herói colado e parado, o troll dá um passo atrás antes de armar o golpe (recuou {pressedBack:F2} m e armou a {pressedAt:F2} m)");
                if (hung > 0) Warn($"jogado contra a rocha, o herói se agarrou a ela {hung} vez(es) e a captura o fez descer e soltar");
                Note($"luta: o herói esteve sempre na luz da caverna (o mais para fora: {indoors:F2})");
                Expect(sword > 0f, $"a espada do herói tira vida dos trolls ({sword:F0})");
                Expect(!health.IsDead, "o herói sai vivo da toca");
            }

            /// <summary>The film of the capture: one picture of the window every so many frames, numbered from 1 for each part.</summary>
            private sealed class Reel : MonoBehaviour
            {
                private string _stem;
                private int _every, _frame, _shot;

                internal void Roll(string stem, int every)
                {
                    _stem = stem;
                    _every = every;
                    _frame = _shot = 0;
                }

                private IEnumerator Start()
                {
                    var end = new WaitForEndOfFrame();
                    while (true)
                    {
                        yield return end;
                        if (!enabled || _stem == null || _frame++ % _every != 0) continue;
                        var seen = ScreenCapture.CaptureScreenshotAsTexture();
                        System.IO.File.WriteAllBytes($"{_stem}-{++_shot:D5}.jpg", seen.EncodeToJPG(90));
                        UnityEngine.Object.Destroy(seen);
                    }
                }
            }

            /// <summary>
            /// Whether the feet slide: the ball of each foot, from when it takes the ground to when it leaves it, should stay
            /// where it is. Read after the pose of the frame is on the bones.
            /// </summary>
            [DefaultExecutionOrder(900)]
            private sealed class Soles : MonoBehaviour
            {
                private const float Off = 0.022f;
                private EnemyBrain _brain;
                private TrollActor _actor;
                private readonly Transform[] _balls = new Transform[2];
                private readonly List<Vector3>[] _where = { new List<Vector3>(), new List<Vector3>() };
                private readonly List<float>[] _high = { new List<float>(), new List<float>() };
                private readonly List<(float at, float speed, float turn, TrollActor.Motion motion)> _then = new List<(float, float, float, TrollActor.Motion)>();
                private Vector3 _last;
                private float _yaw;

                internal void Begin(EnemyBrain brain)
                {
                    enabled = true;
                    _brain = brain;
                    _actor = brain.GetComponent<TrollActor>();
                    foreach (var bone in _actor.GetComponentsInChildren<Transform>(true))
                        if (bone.name == "dedosp_E") _balls[0] = bone;
                        else if (bone.name == "dedosp_D") _balls[1] = bone;
                    for (var i = 0; i < 2; i++)
                    {
                        _where[i].Clear();
                        _high[i].Clear();
                    }

                    _then.Clear();
                    _last = transform.position;
                    _yaw = transform.eulerAngles.y;
                }

                private void LateUpdate()
                {
                    if (_actor == null || _balls[0] == null || _balls[1] == null || Time.deltaTime <= 0f) return;
                    var moved = transform.position - _last;
                    _last = transform.position;
                    var yaw = transform.eulerAngles.y;
                    var turned = Mathf.Abs(Mathf.DeltaAngle(_yaw, yaw));
                    _yaw = yaw;
                    moved.y = 0f;
                    var walking = _brain.Health.IsDead || moved.magnitude > 0.5f ? -1f : moved.magnitude / Time.deltaTime;
                    _then.Add((Time.time, walking, turned / Time.deltaTime, _actor.Current));
                    for (var i = 0; i < 2; i++)
                    {
                        _where[i].Add(_balls[i].position);
                        _high[i].Add(_balls[i].position.y - transform.position.y - _actor.FootRise(i));
                    }
                }

                /// <summary>For the walk, the run and what is in between, how far the ball of the foot slid in each step that carried it.</summary>
                internal string Tell(List<float> all)
                {
                    var parts = new List<string>();
                    foreach (var (name, from, to, most) in new[] { ("andando", 0.35f, 1.6f, 25f), ("correndo", 1.6f, 9f, 25f), ("andando e virando", 0.35f, 9f, 9999f) })
                    {
                        var slid = new List<float>();
                        var worst = new List<(float slip, string how)>();
                        for (var foot = 0; foot < 2; foot++)
                        {
                            var ground = new List<float>();
                            for (var k = 0; k < _then.Count; k++) if (_then[k].speed > 0.35f) ground.Add(_high[foot][k]);
                            if (ground.Count < 20) continue;
                            ground.Sort();
                            var rest = ground[ground.Count / 20];
                            var start = -1;
                            for (var k = 0; k <= _then.Count; k++)
                            {
                                var down = k < _then.Count && _then[k].speed > 0.2f && _high[foot][k] < rest + Off &&
                                           _then[k].motion is TrollActor.Motion.Walk or TrollActor.Motion.Run && k < _then.Count;
                                if (down && start < 0) start = k;
                                if (down || start < 0) continue;
                                var end = k - 1;
                                float speed = 0f, turn = 0f;
                                for (var j = start; j <= end; j++)
                                {
                                    speed += _then[j].speed;
                                    turn += _then[j].turn;
                                }

                                speed /= end - start + 1;
                                turn /= end - start + 1;
                                if (_then[end].at - _then[start].at >= 0.12f && speed >= from && speed < to && (most > 999f ? turn >= 25f : turn < most))
                                {
                                    var slip = Level(_where[foot][end] - _where[foot][start]).magnitude;
                                    slid.Add(slip);
                                    all.Add(slip);
                                    if (slip > 0.1f)
                                        worst.Add((slip, $"{slip * 100f:F0} cm no pé {(foot == 0 ? "E" : "D")} dos {_then[start].at:F2} aos {_then[end].at:F2} s, a {speed:F1} m/s e {turn:F0} graus por segundo, em {TrollActor.FileOf(_then[start].motion)}"));
                                }

                                start = -1;
                            }
                        }

                        if (slid.Count == 0) continue;
                        slid.Sort();
                        worst.Sort((a, b) => b.slip.CompareTo(a.slip));
                        parts.Add($"{name}, {slid.Count} apoios: a planta do pé andou {slid[slid.Count / 2] * 100f:F1} cm no meio da lista, {slid[Mathf.Min(slid.Count - 1, slid.Count * 9 / 10)] * 100f:F1} cm em 9 de cada 10 e {slid[slid.Count - 1] * 100f:F1} cm no pior{(worst.Count == 0 ? "" : " (" + string.Join("; ", worst.GetRange(0, Mathf.Min(4, worst.Count)).ConvertAll(w => w.how)) + ")")}");
                    }

                    return parts.Count == 0 ? "não andou" : string.Join("; ", parts);
                }
            }

            /// <summary>
            /// How fast a body comes round, over about half a second at a time: one frame says little, and the brain of a
            /// calm one far away does not beat in every frame.
            /// </summary>
            private sealed class Turning
            {
                private readonly Transform _body;
                private readonly Queue<(float time, float turned)> _past = new Queue<(float time, float turned)>();
                private float _yaw, _turned;
                /// <summary>Degrees a second.</summary>
                internal float Fastest;

                internal Turning(Transform body)
                {
                    _body = body;
                    _yaw = body.eulerAngles.y;
                }

                /// <summary>Once a frame.</summary>
                internal void Watch()
                {
                    var yaw = _body.eulerAngles.y;
                    _turned += Mathf.DeltaAngle(_yaw, yaw);
                    _yaw = yaw;
                    _past.Enqueue((Time.time, _turned));
                    while (_past.Count > 1 && Time.time - _past.Peek().time > 0.5f) _past.Dequeue();
                    var first = _past.Peek();
                    var span = Time.time - first.time;
                    if (span >= 0.4f) Fastest = Mathf.Max(Fastest, Mathf.Abs(_turned - first.turned) / span);
                }
            }

            /// <summary>What one troll of the den did during the encounter.</summary>
            private sealed class Fighter
            {
                internal readonly EnemyBrain Brain;
                internal readonly TrollActor Actor;
                internal readonly string Name;
                internal bool Slept, Noticed, Woke, Rose, Roared, Struck, Died, Fell, Dust;
                /// <summary>Ended by the capture: what it takes from now on is not the sword's doing.</summary>
                internal bool Finished;
                internal int Smashes, Sweeps;
                internal float NoticedAt = -1f, StoodAt = -1f, WalkedAt = -1f, WindupAt = -1f, DiedAt = -1f, RoaredAt = -1f, Sword;
                internal float Seated = float.NaN, Standing = float.NaN, Lying = float.NaN;
                /// <summary>The least the shaders took it to be under the rock, from its feet to its head (1 is all the way in).</summary>
                internal float Shelter = 1f;
                /// <summary>The most it came round with one blow on its way (degrees).</summary>
                internal float Follow;
                private float _raisedAt;
                /// <summary>The widest angle between the way it stepped and the way it faced (degrees); backing off, the way opposite to the one it faced.</summary>
                internal float Skid;
                internal Vector3 HeroAtWindup;
                internal TrollActor.Motion Kind;
                /// <summary>How far from it the hero was as it raised the club for the blow now on its way (m), and whether it had given up making room.</summary>
                internal float ArmedAt;
                internal bool ArmedCornered;
                /// <summary>
                /// The nearest the hero was as it raised the club with room to step back (m), how many blows it raised
                /// with him against its belly all the same, and how many with no room to step back.
                /// </summary>
                internal float Nearest = float.MaxValue;
                internal int Crowded, Cornered;
                /// <summary>How far it stepped back to make room for a blow (m), and for how long (s).</summary>
                internal float Backed, BackedFor;
                /// <summary>The farthest the life bar and the warnings hung from the bone of its head (m): at any time, and asleep.</summary>
                internal float BarFar, BarAsleep;
                /// <summary>How it lay on the rock once down: see <see cref="Session.Lie"/>.</summary>
                internal float Low = float.MaxValue, Sunk = float.MaxValue, Limb = float.MaxValue;
                /// <summary>What it left: how long after it died (s), and how far from the middle of the body, which is here (m).</summary>
                internal float TuskAfter = -1f, TuskOff = float.NaN;
                internal Vector3 Middle;
                /// <summary>The turn asked of its head and the turn the head made, summed over the times they were measured (degrees).</summary>
                internal float LookAsked, LookMade;
                internal int Looks;
                /// <summary>How many times it beat the floor and called the hero while it waited for its turn.</summary>
                internal int Taunts;
                private float _tauntAt = -1f;
                private readonly Turning _turning;
                private Vector3 _was;
                private bool _winding;

                /// <summary>The fastest it came round while it lived (degrees a second).</summary>
                internal float Spin => _turning.Fastest;

                internal Fighter(EnemyBrain brain, string name)
                {
                    Brain = brain;
                    Actor = brain.GetComponent<TrollActor>();
                    Name = name;
                    _turning = new Turning(brain.transform);
                    _tauntAt = Actor.BeganAt(TrollActor.Motion.Taunt);
                    _was = Middle = brain.transform.position;
                    brain.Noticed += () =>
                    {
                        if (Noticed) return;
                        Noticed = true;
                        NoticedAt = Time.time;
                    };
                    brain.Health.Damaged += (health, amount, element) =>
                    {
                        if (!Finished) Sword += amount;
                    };
                    brain.Health.Died += health =>
                    {
                        Died = true;
                        DiedAt = Time.time;
                        Middle = Brain.transform.position;
                    };
                }

                private float HeadUp => Actor.Head != null ? Actor.Head.position.y - Brain.transform.position.y : float.NaN;

                internal string State =>
                    Dust ? "virou pó" : Died ? "caído" : Brain.IsSleeping ? "dorme" : Brain.IsWaking ? "levanta" : Brain.IsBackingOff ? "recua" : "em troll_" + TrollActor.FileOf(Actor.Current);

                /// <summary>
                /// Once a frame, after the brains have run. <paramref name="stepped"/> is how far the hero moved in this
                /// frame: the brain may have measured him before he took that step.
                /// </summary>
                internal void Watch(Vector3 hero, float stepped, CaveWorld cave)
                {
                    Struck = false;
                    var motion = Actor.Current;
                    var feet = Brain.transform.position;
                    if (!Died)
                    {
                        Shelter = Mathf.Min(Shelter, cave.Shelter(feet + Vector3.up * 0.15f), cave.Shelter(feet + Vector3.up * 1.3f));
                        if (Actor.Head != null)
                        {
                            Shelter = Mathf.Min(Shelter, cave.Shelter(Actor.Head.position));
                            var hung = Vector3.Distance(Brain.BarPoint, Actor.Head.position);
                            BarFar = Mathf.Max(BarFar, hung);
                            if (Brain.IsSleeping && motion == TrollActor.Motion.Sleep) BarAsleep = Mathf.Max(BarAsleep, hung);
                        }

                        _turning.Watch();
                        // Making room for a blow it steps straight back, still facing whoever crowds it.
                        var ahead = Brain.IsBackingOff ? -Brain.transform.forward : Brain.transform.forward;
                        if (Brain.Stride.sqrMagnitude > 0.01f) Skid = Mathf.Max(Skid, Vector3.Angle(Brain.Stride, ahead));
                        if (Brain.IsBackingOff)
                        {
                            Backed += Flat(feet, _was);
                            BackedFor += Time.deltaTime;
                        }
                    }

                    _was = feet;
                    if (Died)
                    {
                        _winding = false;
                        var dead = Time.time - DiedAt;
                        // On the ground: after the fall and before the dust takes the body away.
                        if (dead >= TrollActor.FallAt + 0.4f && dead < TrollActor.RestSeconds && !float.IsNaN(HeadUp))
                        {
                            Lying = HeadUp;
                            Fell = Lying < Standing * 0.5f;
                            if (Actor.Hips != null) Middle = Actor.Hips.position;
                        }

                        Dust |= Actor.IsDust;
                        return;
                    }

                    if (!Noticed)
                    {
                        if (Brain.IsSleeping && motion == TrollActor.Motion.Sleep)
                        {
                            Slept = true;
                            Seated = HeadUp;
                        }

                        return;
                    }

                    if (Actor.BeganAt(TrollActor.Motion.Taunt) > _tauntAt)
                    {
                        _tauntAt = Actor.BeganAt(TrollActor.Motion.Taunt);
                        Taunts++;
                    }

                    Woke |= Brain.IsWaking;
                    Rose |= motion == TrollActor.Motion.Wake;
                    if (!Roared && motion == TrollActor.Motion.Notice)
                    {
                        Roared = true;
                        RoaredAt = Actor.BeganAt(TrollActor.Motion.Notice);
                    }

                    if (StoodAt < 0f && !Brain.IsWaking) StoodAt = Time.time;
                    if (WalkedAt < 0f && Brain.Stride.sqrMagnitude > 0.01f) WalkedAt = Time.time;
                    if (StoodAt >= 0f && Time.time - StoodAt > 0.3f)
                    {
                        var up = HeadUp;
                        if (!float.IsNaN(up) && (float.IsNaN(Standing) || up > Standing)) Standing = up;
                    }

                    if (Brain.IsWindingUp)
                    {
                        if (_winding) return;
                        _winding = true;
                        WindupAt = Time.time;
                        HeroAtWindup = hero;
                        _raisedAt = Brain.transform.eulerAngles.y;
                        ArmedAt = Flat(feet, hero);
                        ArmedCornered = Brain.BlowCornered;
                        if (ArmedCornered) Cornered++;
                        else
                        {
                            Nearest = Mathf.Min(Nearest, ArmedAt);
                            if (ArmedAt + stepped < Room) Crowded++;
                        }
                    }
                    else if (_winding)
                    {
                        // The wind-up is over and nothing cut it short: this is the frame in which the brain lands the blow.
                        _winding = false;
                        if (Brain.IsStunned) return;
                        Struck = true;
                        Kind = motion;
                        Follow = Mathf.Max(Follow, Mathf.Abs(Mathf.DeltaAngle(_raisedAt, Brain.transform.eulerAngles.y)));
                        if (motion == TrollActor.Motion.Smash) Smashes++;
                        else if (motion == TrollActor.Motion.Sweep) Sweeps++;
                    }
                }
            }
        }

        /// <summary>
        /// Three views of the same instant in one picture, the side on the left, three quarters ahead in the middle and three
        /// quarters behind on the right: a blow that reads well in profile can still pass beside whoever stands in front of
        /// it, and the back of the loincloth only shows from behind. Rendered by a copy of the game's camera after the pose
        /// of the frame is on the bones.
        /// </summary>
        private sealed class Sheet : IDisposable
        {
            private const int Width = 960, Height = 1080, Views = 3;
            private readonly RegionWorld _world;
            private readonly Camera _camera;
            private readonly RenderTexture _target;
            private readonly Texture2D _sheet;

            internal Sheet(RegionWorld world, Camera main)
            {
                _world = world;
                // A copy keeps the post-processing of the game camera without moving the player's view.
                _camera = UnityEngine.Object.Instantiate(main.gameObject).GetComponent<Camera>();
                _camera.name = "Câmera das folhas do troll";
                foreach (var behaviour in _camera.GetComponents<MonoBehaviour>())
                    if (behaviour.GetType().Name != "PostProcessLayer") UnityEngine.Object.Destroy(behaviour);
                foreach (var listener in _camera.GetComponents<AudioListener>()) UnityEngine.Object.Destroy(listener);
                // Off, it is also not the main camera, although it carries the same tag.
                _camera.enabled = false;
                _camera.nearClipPlane = 0.05f;
                _camera.rect = new Rect(0f, 0f, 1f, 1f);
                _target = new RenderTexture(Width, Height, 24);
                _sheet = new Texture2D(Width * Views, Height, TextureFormat.RGB24, false);
            }

            /// <summary>
            /// How near the edge of one view a point of the world is, as a share of the picture: 0 on the edge, 0.5 in the
            /// middle, negative outside it.
            /// </summary>
            internal float Edge(Vector3 world, Vector3 focus, float metres, float rise, float fov, float bearing)
            {
                var from = focus + Way(bearing) * metres + Vector3.up * rise;
                from.y = Mathf.Max(from.y, _world.GroundY(from) + 0.4f);
                _camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(focus - from));
                _camera.fieldOfView = fov;
                // The shape of the picture is the one of the sheet, not of the window.
                _camera.targetTexture = _target;
                var seen = _camera.WorldToViewportPoint(world);
                _camera.targetTexture = null;
                return seen.z <= 0f ? -1f : Mathf.Min(Mathf.Min(seen.x, 1f - seen.x), Mathf.Min(seen.y, 1f - seen.y));
            }

            /// <summary>Call after <see cref="WaitForEndOfFrame"/>. The bearings are where each eye stands, seen from the focus, left to right on the sheet.</summary>
            internal void Save(string file, Vector3 focus, float metres, float rise, float fov, float left, float middle, float right)
            {
                var active = RenderTexture.active;
                _camera.fieldOfView = fov;
                _camera.targetTexture = _target;
                for (var i = 0; i < Views; i++)
                {
                    var from = focus + Way(i == 0 ? left : i == 1 ? middle : right) * metres + Vector3.up * rise;
                    from.y = Mathf.Max(from.y, _world.GroundY(from) + 0.4f);
                    _camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(focus - from));
                    _world.RenderFor(_camera);
                    RenderTexture.active = _target;
                    _sheet.ReadPixels(new Rect(0, 0, Width, Height), i * Width, 0);
                }

                RenderTexture.active = active;
                _camera.targetTexture = null;
                System.IO.File.WriteAllBytes(file, _sheet.EncodeToPNG());
            }

            public void Dispose()
            {
                if (_camera != null) UnityEngine.Object.Destroy(_camera.gameObject);
                if (_sheet != null) UnityEngine.Object.Destroy(_sheet);
                if (_target != null) _target.Release();
            }
        }
    }
}
