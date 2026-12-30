using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;
using Debug = UnityEngine.Debug;
using Pilot = Zeldexile.Player.PlayerInputReader;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot teaser.png -zxteaser script.txt -zxffmpeg ffmpeg.exe": films the scenes of a text script, one video each
    /// (teaser-[scene].mp4, 60 pictures for each second), with a camera on keys. "-zxparte a,b" films only those scenes and
    /// "-zxcine" films as a cutscene: 24 pictures a second, each one twelve exposures over half its time, 2.39 wide, through a lens
    /// that focuses (the "cine" line). "-zxmix" also saves the sound of each. The script is described in Tools/Teaser/LEIA.md. Exits with code 1 if a line is wrong.
    /// </summary>
    internal static class TeaserCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            BuildCapture.Register("-zxteaser", path => new Run(path).All());
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-zxteaser") < 0) return;
            // The sound is mixed in whole blocks. A picture lasts 800 samples, less than the usual block of 1024, and the
            // recording would wait for ever for its first one. No source plays yet, so nothing is cut by the change.
            var sound = AudioSettings.GetConfiguration();
            sound.dspBufferSize = 256;
            if (!AudioSettings.Reset(sound)) Debug.LogWarning("Teaser: o bloco de som não mudou.");
        }

        private struct Key
        {
            public float T, Fov, Roll, Focus;
            public Vector3 Eye, At;
        }

        private sealed class Scene
        {
            public string Name;
            public float Length;
            public readonly List<string[]> Setup = new();
            public readonly List<Key> Keys = new();
            public readonly List<(float t, string[] w)> Events = new();
        }

        private sealed class Run
        {
            private const int Rate = 60;
            private readonly string _stem;
            private RegionWorld _world;
            private PlayerMotor _hero;
            private PlayerCharacter _kaya;
            private Camera _cam;
            private UI.GameHud _hud;
            private Keyboard _keys;
            private Gamepad _pad;
            private bool _guard, _aim, _loose, _dive, _rise;
            private int _faults;
            // The camera's anchor: "mundo", "heroi" (fixed heading), "segue" (turns with the hero), "alvo" or "duelo".
            private string _space;
            private float _heading, _soft;
            private EnemyBrain _mark;
            private Vector3 _anchor;
            private bool _anchored;
            // What the hero does by himself.
            private Vector3? _way, _goal;
            private bool _chase;
            private float _strikeEvery, _nextStrike;
            private readonly List<EnemyBrain> _cast = new();
            // "-zx4k": the camera paints 3840x2160 whatever the monitor is; the window itself stays dark.
            private RenderTexture _film;
            private Texture2D _sheet;
            // "-zxcine".
            private int _exposures = 12;
            private string _costume, _partnerCostume;
            private bool _cine;
            private CineLens _lens;
            private RenderTexture _light, _print;
            private float _tempo = 1f, _aperture, _hand, _shake;
            private HeroExpression _face;
            private Vector4 _look0, _look1, _act0, _act1;
            private float _faceAt = -1f, _faceFor;
            private Partner _mate;
            private Vector3? _beside;
            private float _march, _pace, _marched;
            private Dormideira _plant;
            private readonly List<(EnemyBrain who, int motion, float from, float to, float seconds, float at)> _parts = new();

            /// <summary>The other hero, in the same shot.</summary>
            private sealed class Partner : IAnimationSource
            {
                public Transform Root;
                public CharacterAnimator Animator;
                public Vector3 Walk;
                public Locomotion Locomotion => Locomotion.Grounded;
                public Vector3 Velocity => Walk;
                public float MaxGroundSpeed => 7f;
            }


            internal Run(string path) => _stem = System.IO.Path.ChangeExtension(path, null);

            private static float N(string s) => float.Parse(s, CultureInfo.InvariantCulture);

            private static string Arg(string flag)
            {
                var args = System.Environment.GetCommandLineArgs();
                var i = System.Array.IndexOf(args, flag);
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
            }

            private static List<Scene> Read(string file)
            {
                var scenes = new List<Scene>();
                foreach (var line in System.IO.File.ReadAllLines(file))
                {
                    var w = line.Split('#')[0].Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);
                    if (w.Length == 0) continue;
                    var now = scenes.Count > 0 ? scenes[^1] : null;
                    if (w[0] == "cena") scenes.Add(new Scene { Name = w[1], Length = N(w[2]) });
                    else if (w[0] == "e") now.Events.Add((N(w[1]), w[2..]));
                    else now.Setup.Add(w);
                }

                return scenes;
            }

            private Vector3 Point(string u, string h, string v)
            {
                float x = N(u), z = N(v);
                return _world.Origin + new Vector3(x, h[0] == '~' ? _world.Field.Height(x, z) + N(h.Substring(1)) : N(h), z);
            }

            internal IEnumerator All()
            {
                yield return new WaitForSecondsRealtime(4f);
                _world = RegionWorld.Current;
                _cam = Camera.main;
                var file = Arg("-zxteaser");
                if (_world == null || _world.Motor == null || _cam == null || !System.IO.File.Exists(file))
                {
                    Debug.LogError("Teaser: a captura precisa do vale e do roteiro.");
                    Application.Quit(1);
                    yield break;
                }

                _hero = _world.Motor;
                _kaya = _world.Player;
                _hud = Object.FindAnyObjectByType<UI.GameHud>();
                _keys = InputSystem.AddDevice<Keyboard>();
                _pad = InputSystem.AddDevice<Gamepad>();
                _cine = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-zxcine") >= 0;
                if (_cine)
                {
                    if (int.TryParse(Arg("-zxexposicoes"), out var count)) _exposures = Mathf.Clamp(count, 1, 24);
                    var wide = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-zx4k") >= 0 ? 3840 : 1280;
                    var tall = wide == 3840 ? 1608 : 536;
                    _film = new RenderTexture(wide, tall, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    _light = new RenderTexture(wide, tall, 0, RenderTextureFormat.ARGBFloat);
                    _print = new RenderTexture(wide, tall, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    _sheet = new Texture2D(wide, tall, TextureFormat.RGBA32, false);
                    _cam.targetTexture = _film;
                    if (_cam.TryGetComponent<World.Atmosphere.FarBlur>(out var far)) far.enabled = false;
                    _lens = _cam.gameObject.AddComponent<CineLens>();
                    _face = _hero.GetComponentInChildren<HeroExpression>();
                }
                else if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-zx4k") >= 0)
                {
                    _film = new RenderTexture(3840, 2160, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    _sheet = new Texture2D(3840, 2160, TextureFormat.RGBA32, false);
                    _cam.targetTexture = _film;
                }

                var wanted = Arg("-zxparte")?.Split(',');
                foreach (var scene in Read(file))
                {
                    if (wanted != null && System.Array.IndexOf(wanted, scene.Name) < 0) continue;
                    yield return Film(scene);
                }

                Time.captureFramerate = 0;
                Debug.Log($"Teaser: {_faults} problemas.");
                yield return new WaitForSecondsRealtime(0.5f);
                Application.Quit(_faults == 0 ? 0 : 1);
            }

            /// <summary>Awake or not: a creature that is put to sleep leaves the list of the active ones.</summary>
            private static EnemyBrain[] Everyone() => Object.FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None);

            private void Fault(string what)
            {
                _faults++;
                Debug.LogError("Teaser: " + what);
            }

            private void Reset()
            {
                if (_lens != null) _lens.ClearCostumes();
                _costume = _partnerCostume = null;
                foreach (var one in _cast) if (one != null) Object.Destroy(one.gameObject);
                _cast.Clear();
                foreach (var other in Everyone()) other.enabled = false;
                AndiraSwarm.Quiet = true;
                Dormideira.Quiet = true;
                _way = _goal = null;
                _chase = false;
                _strikeEvery = 0f;
                _guard = _aim = _loose = _dive = _rise = false;
                _space = "mundo";
                _plant = null;
                _mark = null;
                _anchored = false;
                if (_cine) Dress(null);
                _soft = 0f;
                _tempo = 1f;
                _aperture = _hand = _shake = 0f;
                _faceAt = -1f;
                if (_face != null) { _face.Held = null; _face.HeldFace = null; }
                if (_mate != null) Object.Destroy(_mate.Root.gameObject);
                _mate = null;
                _beside = null;
                _march = _marched = 0f;
                _parts.Clear();
                Pilot.ScriptedMove = Vector2.zero;
                Pilot.ScriptedSprint = Pilot.ScriptedJump = false;
                Pilot.ScriptedLook = Vector2.zero;
                _hero.CameraRig.enabled = false;
                _hud.enabled = false;
                _kaya.Health.SetMax(400f, true);
                if (_cine) Time.captureDeltaTime = 1f / 60f;
                else Time.captureFramerate = Rate;
            }

            private EnemyBrain Nearest(float reach = 60f)
            {
                EnemyBrain best = null;
                foreach (var e in EnemyBrain.Active)
                {
                    if (!e.enabled || e.Health.IsDead) continue;
                    var d = Vector3.Distance(e.transform.position, _hero.transform.position);
                    if (d >= reach) continue;
                    reach = d;
                    best = e;
                }

                return best;
            }

            private void Prepare(Scene scene)
            {
                foreach (var w in scene.Setup)
                    switch (w[0])
                    {
                        case "hora":
                            AtmosphereController.Current.Set(N(w[1]), w.Length > 2 ? (WeatherKind)System.Enum.Parse(typeof(WeatherKind), w[2]) : WeatherKind.Clear);
                            break;
                        case "lua":
                            // The last minutes of a night of the Blood Moon.
                            AtmosphereController.Current.Clock.Set(BloodMoon.PeriodDays - 1, N(w[1]));
                            AtmosphereController.Current.Set(null, WeatherKind.Clear);
                            break;
                        case "heroi":
                            _hero.StandAt(Point(w[1], w[2], w[3]), N(w[4]));
                            _hero.CameraRig.Face(N(w[4]));
                            _heading = N(w[4]);
                            break;
                        case "roupa":
                            Dress(w[1]);
                            break;
                        case "figurino":
                        case "parfigurino":
                            // These combinations and their dyes belong to the film, never to the saved wardrobe.
                            if (!_cine || w[1] != "guara" && w[1] != "aguape")
                            {
                                Fault($"{scene.Name}: figurino de cinema inválido");
                                break;
                            }
                            Domain.ArmorPiece Costume(Domain.ArmorSlot slot)
                            {
                                var leather = w[1] == "guara" ? slot == Domain.ArmorSlot.Body || slot == Domain.ArmorSlot.Feet : slot == Domain.ArmorSlot.Head;
                                return new Domain.ArmorPiece(leather ? ArmorCatalog.Cowhand : ArmorCatalog.CoralTree, slot);
                            }
                            if (w[0] == "figurino")
                            {
                                _costume = w[1];
                                foreach (var slot in Domain.Armor.Slots) _kaya.Wear(Costume(slot));
                            }
                            else if (_mate != null)
                            {
                                _partnerCostume = w[1];
                                _mate.Root.GetComponentInChildren<KayaRig>().Match(Costume(ArmorSlot.Head), Costume(ArmorSlot.Body),
                                    Costume(ArmorSlot.Legs), Costume(ArmorSlot.Hands), Costume(ArmorSlot.Feet));
                            }
                            else Fault($"{scene.Name}: falta o par");
                            break;
                        case "parroupa":
                            var suit = Domain.ArmorCatalog.Find(w[1]);
                            Domain.ArmorPiece Of(Domain.ArmorSlot slot) => new Domain.ArmorPiece(suit, slot);
                            _mate.Root.GetComponentInChildren<KayaRig>().Match(Of(Domain.ArmorSlot.Head), Of(Domain.ArmorSlot.Body), Of(Domain.ArmorSlot.Legs), Of(Domain.ArmorSlot.Hands), Of(Domain.ArmorSlot.Feet));
                            break;
                        case "arma":
                            for (var i = 1; i < w.Length; i++)
                            {
                                var kind = WeaponCatalog.Find(w[i]);
                                if (kind == null) Fault($"{scene.Name}: não há arma {w[i]}");
                                else _kaya.GiveWeapon(new WeaponInstance(kind), true, true);
                            }
                            break;
                        case "toca":
                            // Put a fresh opponent in the passage, on the floor of the cave, clear of the campfire.
                            var spotInDen = _world.Cave.DenFire + Quaternion.Euler(0f, 120f, 0f) * Vector3.forward * N(w[1]);
                            spotInDen.y = _world.Cave.FloorY(spotInDen) + 0.05f;
                            var opponent = TrollDen.Spawn(null, spotInDen, 120f, _hero.transform, EnemyTier.Red);
                            if (opponent == null) { Fault(scene.Name + ": falta o troll"); break; }
                            opponent.enabled = false;
                            _cast.Add(opponent);
                            _mark = opponent;
                            break;
                        case "bugio":
                        case "arqueiro":
                        case "gigante":
                        case "flamirubu":
                        case "geleca":
                        case "goblin":
                            var position = _world.WorldAt(N(w[1]), N(w[2]), 0.05f);
                            var yaw = N(w[3]);
                            var tier = (EnemyTier)(int)N(w[4]);
                            var brain = w[0] switch
                            {
                                "bugio" => BugioTroop.Spawn(null, position, yaw, _hero.transform, tier),
                                "arqueiro" => GoblinCamp.Spawn(null, position, yaw, _hero.transform, tier, 0, WeaponClass.Bow),
                                "gigante" => MapinguariLair.Spawn(_world, null, position, yaw, _hero.transform),
                                "geleca" => GelecaPools.Spawn(null, position, yaw, _hero.transform, tier),
                                "flamirubu" => FlamirubuFlock.Spawn(null, position, yaw, _hero.transform, tier),
                                _ => GoblinCamp.Spawn(null, position, yaw, _hero.transform, tier)
                            };
                            if (w[0] == "flamirubu") brain.GetComponent<FlamirubuActor>().Schedule(yaw, w.Length > 5 ? N(w[5]) : 0f);
                            brain.enabled = false;
                            _cast.Add(brain);
                            break;
                        case "planta":
                            var here = _world.WorldAt(N(w[1]), N(w[2]));
                            foreach (var plant in Dormideira.All)
                                if (plant != null && (_plant == null || (plant.transform.position - here).sqrMagnitude < (_plant.transform.position - here).sqrMagnitude)) _plant = plant;
                            if (_plant == null) { Fault(scene.Name + ": não há dormideira"); break; }
                            _heading = N(w[3]);
                            var start = _plant.transform.position - Quaternion.Euler(0, _heading, 0) * Vector3.forward * N(w[4]);
                            start.y = _world.GroundY(start) + 0.04f;
                            _hero.StandAt(start, _heading);
                            _hero.CameraRig.Face(_heading);
                            break;
                        case "horda":
                            // Rows of a host around a place, all facing one way, none in step: u v many width heading.
                            var dice = new System.Random(5);
                            var many = (int)N(w[3]);
                            var columns = w.Length > 6 ? Mathf.Max(2, (int)N(w[6])) : 6;
                            for (var i = 0; i < many; i++)
                            {
                                var row = i / columns;
                                var aside = ((i % columns - 0.5f * (columns - 1) + (float)(dice.NextDouble() - 0.5) * 0.6f) / (columns - 1)) * N(w[4]) + (row % 2) * 0.8f;
                                var spot = Quaternion.Euler(0f, N(w[5]), 0f) * new Vector3(aside, 0f, -row * 1.9f + (float)(dice.NextDouble() - 0.5) * 1.1f);
                                var turn = w.Length > 6 ? dice.Next(-3, 4) : dice.Next(-9, 10);
                                var one2 = GoblinCamp.Spawn(null, _world.WorldAt(N(w[1]) + spot.x, N(w[2]) + spot.z, 0.05f), N(w[5]) + turn, _hero.transform, (EnemyTier)(i % 7 == 3 ? 2 : i % 3 == 1 ? 1 : 0));
                                one2.enabled = false;
                                _cast.Add(one2);
                            }

                            break;
                        case "cine":
                            _aperture = N(w[1]);
                            _hand = w.Length > 2 ? N(w[2]) : 0f;
                            break;
                        case "par":
                            Pair(w);
                            break;
                        case "vivos":
                            foreach (var e in Everyone())
                                if (Vector3.Distance(e.transform.position, _hero.transform.position) < N(w[1])) e.enabled = true;
                            break;
                        case "alvo":
                            if (int.TryParse(w[1], out var index))
                            {
                                if (index >= 0 && index < _cast.Count) _mark = _cast[index];
                                else Fault($"{scene.Name}: alvo {index} fora do elenco");
                                break;
                            }
                            foreach (var e in Everyone())
                                if (e.Family.ToString() == w[1] && (_mark == null || Vector3.Distance(e.transform.position, _hero.transform.position) < Vector3.Distance(_mark.transform.position, _hero.transform.position))) _mark = e;
                            if (_mark == null) Fault($"{scene.Name}: não há {w[1]}");
                            else Debug.Log($"Teaser {scene.Name}: {w[1]} em {_mark.transform.position - _world.Origin} rumo {_mark.transform.eulerAngles.y:F0}");
                            break;
                        case "junto":
                            // In front of the mark, some way off and turned aside from its nose, looking at it.
                            if (_mark == null) break;
                            var side = _mark.transform.position + Quaternion.Euler(0f, _mark.transform.eulerAngles.y + N(w[2]), 0f) * Vector3.forward * N(w[1]);
                            side.y = _mark.Family == EnemyFamily.Troll ? _world.Cave.FloorY(side) : _world.GroundY(side);
                            var look = _mark.transform.position - side;
                            _heading = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
                            _hero.StandAt(side + Vector3.up * 0.05f, _heading);
                            _hero.CameraRig.Face(_heading);
                            break;
                        case "cam":
                            _space = w[1];
                            _soft = w.Length > 2 ? N(w[2]) : 0f;
                            if (w.Length > 3) _heading = w[3] == "dele" && _mark != null ? _mark.transform.eulerAngles.y : N(w[3]);
                            break;
                        case "k":
                            var free = _space == "mundo";
                            scene.Keys.Add(new Key
                            {
                                T = N(w[1]), Fov = N(w[8]),
                                Eye = free ? Point(w[2], w[3], w[4]) : new Vector3(N(w[2]), N(w[3]), N(w[4])),
                                At = free ? Point(w[5], w[6], w[7]) : new Vector3(N(w[5]), N(w[6]), N(w[7])),
                                Roll = w.Length > 9 ? N(w[9]) : 0f, Focus = w.Length > 10 ? N(w[10]) : 0f
                            });
                            break;
                        case "espera":
                            break;
                        default:
                            Fault($"{scene.Name}: \"{w[0]}\"");
                            break;
                    }
            }

            private void Do(string scene, string[] w)
            {
                var on = w.Length < 2 || w[1] != "0";
                switch (w[0])
                {
                    case "anda": _goal = null; _chase = false; _way = Quaternion.Euler(0f, N(w[1]), 0f) * Vector3.forward * (w.Length > 2 ? N(w[2]) : 1f); break;
                    case "ate": _way = null; _chase = false; _goal = _world.WorldAt(N(w[1]), N(w[2])); break;
                    case "persegue": _way = _goal = null; _chase = on; break;
                    case "para": _way = _goal = null; _chase = false; break;
                    case "corre": Pilot.ScriptedSprint = on; break;
                    case "pula": Pilot.ScriptedJump = true; break;
                    case "golpe": Pilot.ScriptedAttackPress = true; break;
                    case "golpes": _strikeEvery = N(w[1]); break;
                    case "pesado": Pilot.ScriptedHeavyPress = true; break;
                    case "guarda": _guard = on; break;
                    // On-screen takes only. The HUD is drawn by OnGUI after the camera.
                    case "hud":
                        if (on && _film != null) Fault(scene + ": para filmar a HUD use a janela, sem -zxcine ou -zx4k");
                        else
                        {
                            // Omit the capture's equipment setup and the introductory keyboard guide.
                            if (on)
                            {
                                _kaya.Log.Clear();
                                _hud.ShowControls(false);
                            }
                            _hud.enabled = on;
                        }
                        break;
                    case "mira": _aim = on; break;
                    case "solta": _loose = true; break;
                    case "mergulha": _dive = on; break;
                    case "sobe": _rise = on; break;
                    case "hora": AtmosphereController.Current.Clock.SetHour(N(w[1])); break;
                    case "elenco": foreach (var actor in _cast) actor.enabled = on; break;
                    case "acorda": foreach (var e in Everyone()) if (Vector3.Distance(e.transform.position, _hero.transform.position) < N(w[1])) e.enabled = true; break;
                    case "bando": AndiraSwarm.Quiet = !on; break;
                    case "morde": Dormideira.Quiet = !on; break;
                    case "duelar":
                        if (_mark == null) { Fault(scene + ": falta o adversário"); break; }
                        _parts.RemoveAll(p => p.who == _mark);
                        if (_mark.GetComponentInChildren<TrollActor>() is { } rival) rival.Held = null;
                        _mark.enabled = on;
                        break;
                    case "espada":
                    case "raio":
                        if (_mark == null || !_mark.TryGetComponent<MapinguariMind>(out var mind))
                        { Fault(scene + ": falta o gigante"); break; }
                        _kaya.Health.SetMax(20000f, true);
                        _mark.enabled = true;
                        mind.Obeying = true;
                        if (w[0] == "raio") mind.Ask(System.Enum.Parse<PrismDance>(w[1]));
                        else mind.Ask(System.Enum.Parse<GiantMove>(w[1]));
                        break;
                    case "tempo": _tempo = N(w[1]); if (!_cine) Time.captureDeltaTime = _tempo / Rate; break;
                    case "treme": _shake = N(w[1]); break;
                    case "lente": _aperture = N(w[1]); break;
                    // blink, look right, look up, effort, mouth, brow, squeeze, flush, seconds to get there
                    case "rosto":
                        _look0 = _look1; _act0 = _act1;
                        _look1 = new Vector4(N(w[1]), N(w[2]), N(w[3]), N(w[4]));
                        _act1 = new Vector4(N(w[5]), N(w[6]), N(w[7]), N(w[8]));
                        if (_faceAt < 0f) { _look0 = _look1; _act0 = _act1; }
                        _faceAt = 0f;
                        _faceFor = w.Length > 9 ? N(w[9]) : 0.12f;
                        break;
                    case "solto": _faceAt = -1f; _face.Held = null; break;
                    // who (alvo, todos, or a number in the cast), motion, seconds, from, to
                    case "atua":
                        foreach (var who in Everyone())
                        {
                            var place = _cast.IndexOf(who);
                            if (!(w[1] == "alvo" ? who == _mark : w[1] == "todos" ? place >= 0 : place == (int)N(w[1]))) continue;
                            _parts.RemoveAll(p => p.who == who);
                            var motion = who.Family switch
                            {
                                EnemyFamily.Troll => (int)System.Enum.Parse<TrollActor.Motion>(w[2]),
                                EnemyFamily.Mapinguari => (int)System.Enum.Parse<MapinguariActor.Motion>(w[2]),
                                EnemyFamily.Bugio => (int)System.Enum.Parse<BugioActor.Motion>(w[2]),
                                EnemyFamily.Flamirubu => (int)System.Enum.Parse<FlamirubuActor.Motion>(w[2]),
                                EnemyFamily.Slime => (int)System.Enum.Parse<GelecaActor.Motion>(w[2]),
                                _ => (int)System.Enum.Parse<GoblinActor.Motion>(w[2])
                            };
                            _parts.Add((who, motion, w.Length > 4 ? N(w[4]) : 0f, w.Length > 5 ? N(w[5]) : 1f, N(w[3]), w[1] == "todos" ? -0.06f * (place % 5) : 0f));
                        }

                        break;
                    case "parfaz": _mate.Animator.Play(System.Enum.Parse<ActionKind>(w[1]), w.Length > 2 ? N(w[2]) : -1f); break;
                    case "paranda": _mate.Walk = Quaternion.Euler(0f, N(w[1]), 0f) * Vector3.forward * N(w[2]); break;
                    case "parsegue": _beside = _mate.Root.position - _hero.transform.position; break;
                    // The whole cast runs the way it faces: metres a second, seconds of one stride of the clip.
                    case "marcha": _march = N(w[1]); _pace = w.Length > 2 ? N(w[2]) : 0.62f; break;
                    case "parguarda": _mate.Animator.Guarding = on; break;
                    case "derruba": var near = Nearest(); if (near != null) near.Health.TakeDamage(9999f, Element.None, direction: _hero.transform.forward); break;
                    case "vira": _hero.transform.rotation = Quaternion.Euler(0f, N(w[1]), 0f); break;
                    case "vista": _hero.CameraRig.Face(N(w[1])); break;
                    default: Fault($"{scene}: ação \"{w[0]}\""); break;
                }
            }

            /// <summary>The hero in a whole set, or in the clothes of the first day.</summary>
            private void Dress(string id)
            {
                foreach (var slot in new[] { Domain.ArmorSlot.Head, Domain.ArmorSlot.Hands, Domain.ArmorSlot.Feet }) _kaya.TakeOff(slot);
                foreach (var slot in new[] { Domain.ArmorSlot.Body, Domain.ArmorSlot.Legs }) _kaya.Wear(new Domain.ArmorPiece(Domain.ArmorCatalog.OldClothes, slot));
                if (id == null) return;
                var set = Domain.ArmorCatalog.Find(id);
                if (set == null) { Fault("não há roupa " + id); return; }
                foreach (var slot in Domain.Armor.Slots) _kaya.GiveArmor(new Domain.ArmorPiece(set, slot), wear: true);
            }

            private void Pair(string[] w)
            {
                // who, where, heading, then the pieces of gear in sight
                var root = new GameObject("Par").transform;
                root.SetPositionAndRotation(Point(w[2], w[3], w[4]), Quaternion.Euler(0f, N(w[5]), 0f));
                var style = RigStyle.Hero;
                style.SkinnedModel = w[1];
                var rig = CharacterRig.Build(root, style);
                if (rig == null) { Fault("par: não montei " + w[1]); return; }
                _mate = new Partner { Root = root, Animator = root.gameObject.AddComponent<CharacterAnimator>() };
                _mate.Animator.Rig = rig;
                _mate.Animator.Source = _mate;
                foreach (var part in rig.GetComponentsInChildren<Renderer>(true))
                {
                    var kind = CharacterRig.Classify(part.name);
                    if (kind == GearPart.None) continue;
                    part.enabled = System.Array.IndexOf(w, kind.ToString()) >= 0;
                }

                _mate.Animator.Armed = System.Array.IndexOf(w, "SwordHand") >= 0;
                _mate.Animator.ShieldInHand = System.Array.IndexOf(w, "ShieldHand") >= 0;
            }

            /// <summary>What the actors do between two exposures: faces, motions that were asked for, the walk of the other hero.</summary>
            private void Act(float world)
            {
                if (_faceAt >= 0f && _face != null)
                {
                    _faceAt += world;
                    var k = Mathf.SmoothStep(0f, 1f, _faceAt / Mathf.Max(0.001f, _faceFor));
                    _face.Held = (Vector4.Lerp(_look0, _look1, k), Vector4.Lerp(_act0, _act1, k));
                }

                for (var i = 0; i < _parts.Count; i++)
                {
                    var p = _parts[i];
                    if (p.who == null) continue;
                    p.at += world;
                    _parts[i] = p;
                    var share = Mathf.Lerp(p.from, p.to, Mathf.Clamp01(p.at / p.seconds));
                    var troll = p.who.GetComponentInChildren<TrollActor>();
                    if (troll != null) troll.Held = ((TrollActor.Motion)p.motion, share);
                    else if (p.who.TryGetComponent<MapinguariActor>(out var giant)) giant.Held = ((MapinguariActor.Motion)p.motion, share);
                    else if (p.who.GetComponentInChildren<GoblinActor>() is { } goblin) goblin.Held = ((GoblinActor.Motion)p.motion, share);
                    else if (p.who.TryGetComponent<BugioActor>(out var bugio)) bugio.Held = ((BugioActor.Motion)p.motion, share);
                    else if (p.who.TryGetComponent<FlamirubuActor>(out var bird)) bird.Held = ((FlamirubuActor.Motion)p.motion, share);
                    else if (p.who.TryGetComponent<GelecaActor>(out var gel)) gel.Held = ((GelecaActor.Motion)p.motion, share);
                }

                if (_march > 0f)
                {
                    _marched += world;
                    for (var i = 0; i < _cast.Count; i++)
                    {
                        if (_cast[i] == null || _cast[i].GetComponentInChildren<GoblinActor>() is not { } runner) continue;
                        var body = _cast[i].transform;
                        var speed = _march * (1f + 0.12f * Mathf.Sin(i * 2.7f));
                        var to = body.position + body.forward * (speed * world);
                        to.y = _world.GroundY(to);
                        if (_parts.Exists(p => p.who == _cast[i])) continue;
                        body.position = to;
                        runner.Held = (GoblinActor.Motion.Run, Mathf.Repeat(_marched / _pace * speed / _march + i * 0.37f, 1f));
                    }
                }

                if (_mate != null && _beside is { } beside)
                {
                    var spot = _hero.transform.position + beside;
                    spot.y = _world.GroundY(spot);
                    _mate.Walk = world > 0.00001f ? Vector3.Lerp(_mate.Walk, Vector3.ProjectOnPlane(spot - _mate.Root.position, Vector3.up) / world, 0.2f) : _mate.Walk;
                    _mate.Root.position = spot;
                }
                else if (_mate != null && _mate.Walk != Vector3.zero)
                {
                    var at = _mate.Root.position + _mate.Walk * world;
                    at.y = _world.GroundY(at);
                    _mate.Root.position = at;
                }
            }

            /// <summary>The stick, in the terms of the play camera, which stands still while the film camera moves.</summary>
            private void Steer()
            {
                var here = _hero.transform.position;
                var step = _way ?? Vector3.zero;
                var foe = Nearest();
                if (_goal is { } goal)
                {
                    step = goal - here;
                    step.y = 0f;
                    step = step.magnitude < 0.3f ? Vector3.zero : step.normalized;
                }
                else if (_chase && foe != null)
                {
                    step = foe.transform.position - here;
                    step.y = 0f;
                    var far = step.magnitude;
                    step = far > 1.5f ? step.normalized : Vector3.zero;
                    if (far < 2.4f && far > 0.05f) _hero.transform.rotation = Quaternion.RotateTowards(_hero.transform.rotation, Quaternion.LookRotation(foe.transform.position - here - Vector3.up * (foe.transform.position.y - here.y)), 720f * Time.deltaTime);
                }

                var local = Quaternion.Euler(0f, -_hero.CameraRig.Yaw, 0f) * step;
                Pilot.ScriptedMove = new Vector2(local.x, local.z);
                if (_strikeEvery > 0f && Time.time >= _nextStrike && (foe == null || Vector3.Distance(foe.transform.position, here) < 2.6f))
                {
                    _nextStrike = Time.time + _strikeEvery;
                    Pilot.ScriptedAttackPress = true;
                }

                var held = new List<UnityEngine.InputSystem.Key>();
                if (_guard) held.Add(Pilot.GuardKey);
                Pilot.ScriptedLift = _dive ? -1f : _rise ? 1f : 0f;
                InputSystem.QueueStateEvent(_keys, new KeyboardState(held.ToArray()));
                var pad = new GamepadState { rightTrigger = _aim ? 1f : 0f };
                if (_loose) pad = pad.WithButton(GamepadButton.West);
                _loose = false;
                InputSystem.QueueStateEvent(_pad, pad);
            }

            private static float Smooth(float a, float b, float c, float d, float ta, float tb, float tc, float td, float t)
            {
                // A cubic through the keys, with the slope each neighbour asks for: the camera never stops at a key.
                var span = tc - tb;
                var s = (t - tb) / span;
                var m0 = tc > ta ? (c - a) / (tc - ta) * span : 0f;
                var m1 = td > tb ? (d - b) / (td - tb) * span : 0f;
                float s2 = s * s, s3 = s2 * s;
                return (2f * s3 - 3f * s2 + 1f) * b + (s3 - 2f * s2 + s) * m0 + (-2f * s3 + 3f * s2) * c + (s3 - s2) * m1;
            }

            private void Aim(Scene scene, float t, float dt)
            {
                var k = scene.Keys;
                if (k.Count == 0) return;
                var i = 0;
                while (i < k.Count - 2 && t > k[i + 1].T) i++;
                Key b = k[i], c = k[Mathf.Min(i + 1, k.Count - 1)], a = k[Mathf.Max(i - 1, 0)], d = k[Mathf.Min(i + 2, k.Count - 1)];
                Vector3 eye = b.Eye, at = b.At;
                float fov = b.Fov, roll = b.Roll, focus = b.Focus;
                if (c.T > b.T)
                {
                    float Mix(float p, float q, float r, float s) => Smooth(p, q, r, s, a.T, b.T, c.T, d.T, Mathf.Clamp(t, b.T, c.T));
                    Vector3 Blend(Vector3 p, Vector3 q, Vector3 r, Vector3 s) => new(Mix(p.x, q.x, r.x, s.x), Mix(p.y, q.y, r.y, s.y), Mix(p.z, q.z, r.z, s.z));
                    eye = Blend(a.Eye, b.Eye, c.Eye, d.Eye);
                    at = Blend(a.At, b.At, c.At, d.At);
                    fov = Mix(a.Fov, b.Fov, c.Fov, d.Fov);
                    roll = Mix(a.Roll, b.Roll, c.Roll, d.Roll);
                    focus = Mix(a.Focus, b.Focus, c.Focus, d.Focus);
                }

                if (_space != "mundo")
                {
                    var where = _hero.transform.position;
                    if (_space == "alvo" && _mark != null) where = _mark.transform.position;
                    if (_space == "planta" && _plant != null) where = _plant.transform.position;
                    if (_space == "rosto") where = _hero.GetComponentInChildren<CharacterRig>().Head.position;
                    if (_space == "par" && _mate != null) where = _mate.Animator.Rig.Head.position;
                    if (_space == "cabeca" && _mark != null)
                    {
                        if (_mark.TryGetComponent<BugioActor>(out var bugio)) where = bugio.Head.position;
                        else if (_mark.TryGetComponent<MapinguariActor>(out var giant)) where = giant.Eye.position;
                        else if (_mark.TryGetComponent<FlamirubuActor>(out var bird)) where = bird.Head.position;
                        else if (_mark.GetComponentInChildren<TrollActor>() is { } troll) where = troll.Head.position;
                        else if (_mark.GetComponentInChildren<GoblinActor>() is { } goblin) where = goblin.Head.position;
                        else where = _mark.transform.position;
                    }
                    if (_space == "duelo")
                    {
                        var foe = _mark != null ? _mark : _mark = Nearest();
                        if (foe != null) where = Vector3.Lerp(where, foe.transform.position, 0.5f);
                    }

                    if (_space == "segue") _heading = Mathf.LerpAngle(_heading, _hero.transform.eulerAngles.y, _anchored ? 1f - Mathf.Exp(-3f * dt) : 1f);
                    _anchor = !_anchored || _soft <= 0f ? where : Vector3.Lerp(_anchor, where, 1f - Mathf.Exp(-dt / _soft));
                    _anchored = true;
                    var turn = Quaternion.Euler(0f, _heading, 0f);
                    eye = _anchor + turn * eye;
                    at = _anchor + turn * at;
                }

                var turned = Quaternion.LookRotation(at - eye) * Quaternion.Euler(0f, 0f, roll);
                if (_cine)
                {
                    // A hand under the camera, and the ground when something heavy meets it.
                    float Sway(float speed, float row) => Mathf.PerlinNoise(t * speed + 11.3f, row) * 2f - 1f;
                    _shake *= Mathf.Exp(-5.5f * dt);
                    var narrow = fov / 45f;
                    turned *= Quaternion.Euler((_hand * Sway(0.9f, 1.7f) * 0.8f + _shake * Sway(17f, 5.1f)) * narrow, (_hand * Sway(0.8f, 3.3f) * 0.8f + _shake * Sway(15f, 7.7f)) * narrow, (_hand * 0.4f * Sway(0.6f, 9.1f) + _shake * 0.8f * Sway(13f, 2.9f)) * narrow);
                    _lens.Focus = focus > 0f ? focus : Vector3.Distance(at, eye);
                    _lens.Aperture = _aperture;
                }

                _cam.transform.SetPositionAndRotation(eye, turned);
                _cam.fieldOfView = fov;
            }

            /// <summary>The camera of a cutscene: 24 pictures a second, the shutter open for half of each.</summary>
            private IEnumerator Shoot(Scene scene)
            {
                Reset();
                Prepare(scene);
                scene.Events.Sort((a, b) => a.t.CompareTo(b.t));
                var lead = 1.5f;
                foreach (var (at, _) in scene.Events) lead = Mathf.Max(lead, 0.5f - at);
                var end = new WaitForEndOfFrame();
                Process coder = null;
                System.IO.Stream pipe = null;
                byte[] bytes = null;
                var next = 0;
                var t = -lead;
                var manual = false;
                var pictures = Mathf.RoundToInt(scene.Length * 24f);
                var shot = 0;
                var slice = 1f / (48 * _exposures);
                var fitting = true;
                while (shot < pictures * _exposures)
                {
                    var step = t < -0.0001f ? Mathf.Min(1f / 60f, -t) : shot == 0 ? 0f : shot % _exposures == 0 ? 1f / 48f + slice : slice;
                    t += step;
                    if (t > -0.0001f && t < 0f) t = 0f;
                    Pilot.ScriptedJump = false;
                    while (next < scene.Events.Count && scene.Events[next].t <= t + 0.0001f) Do(scene.Name, scene.Events[next++].w);
                    Steer();
                    var world = Mathf.Max(step, 0.0001f) * _tempo;
                    Time.captureDeltaTime = world;
                    yield return null;
                    if (fitting && t >= -0.6f)
                    {
                        fitting = false;
                        if (_costume != null && !_lens.Dye(_hero.transform, _costume)) Fault(scene.Name + ": falta o figurino");
                        if (_partnerCostume != null && !_lens.Dye(_mate.Root, _partnerCostume)) Fault(scene.Name + ": falta o figurino do par");
                    }
                    Act(world);
                    Aim(scene, Mathf.Max(t, 0f), step);
                    yield return end;
                    // A hidden player may skip every camera even with runInBackground.
                    if (t >= -0.15f && _lens.LastFrame != Time.frameCount)
                    {
                        if (!manual) Debug.Log("Teaser: janela oculta, renderização direta.");
                        manual = true;
                        _cam.Render();
                    }
                    if (t < 0f) continue;
                    if (shot % _exposures == 0) { RenderTexture.active = _light; GL.Clear(false, true, Color.clear); }
                    _lens.Expose(_film, _light, 1f / _exposures);
                    shot++;
                    if (shot % _exposures != 0) continue;
                    Graphics.Blit(_light, _print);
                    RenderTexture.active = _print;
                    _sheet.ReadPixels(new Rect(0, 0, _print.width, _print.height), 0, 0);
                    RenderTexture.active = null;
                    var data = _sheet.GetRawTextureData<byte>();
                    if (coder == null)
                    {
                        coder = Process.Start(new ProcessStartInfo(Arg("-zxffmpeg") ?? "ffmpeg",
                            $"-loglevel error -y -f rawvideo -pix_fmt rgba -s {_print.width}x{_print.height} -r 24 -i - -vf vflip,scale=out_color_matrix=bt709:out_range=tv -colorspace bt709 -color_primaries bt709 -color_trc bt709 -c:v h264_nvenc -preset p5 -rc constqp -qp 11 -pix_fmt yuv420p \"{_stem}-{scene.Name}.mp4\"")
                            { UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true });
                        pipe = coder.StandardInput.BaseStream;
                        bytes = new byte[data.Length];
                    }

                    data.CopyTo(bytes);
                    pipe.Write(bytes, 0, bytes.Length);
                }

                pipe.Close();
                coder.WaitForExit();
                _lens.ClearCostumes();
                if (coder.ExitCode != 0) Fault($"{scene.Name}: ffmpeg saiu com {coder.ExitCode}");
                Debug.Log($"Teaser: {scene.Name}, herói em {_hero.transform.position - _world.Origin}, {_hero.Current}, luz de {Shader.GetGlobalVector("_ZxSunDir")}");
            }

            private IEnumerator Film(Scene scene)
            {
                if (_cine)
                {
                    yield return Shoot(scene);
                    yield break;
                }


                Reset();
                Prepare(scene);
                scene.Events.Sort((a, b) => a.t.CompareTo(b.t));
                // The scenery around a new place needs a moment; events with negative times happen in it.
                var lead = 1.5f;
                foreach (var (t, _) in scene.Events) lead = Mathf.Max(lead, 0.5f - t);
                var end = new WaitForEndOfFrame();
                Process coder = null;
                System.IO.Stream pipe = null;
                byte[] bytes = null;
                var next = 0;
                var soundOnly = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-zxsomenteaudio") >= 0;
                // Like the cinematic lens, a render target in a hidden window needs an explicit draw.
                var direct = _film != null && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-zxdireto") >= 0;
                var state = _hero.Current;
                using var mix = new CaptureMix(_stem + "-" + scene.Name);
                for (var i = -Mathf.CeilToInt(lead * Rate); i < Mathf.RoundToInt(scene.Length * Rate); i++)
                {
                    var t = i / (float)Rate;
                    Pilot.ScriptedJump = false;
                    while (next < scene.Events.Count && scene.Events[next].t <= t) Do(scene.Name, scene.Events[next++].w);
                    Steer();
                    yield return null;
                    Aim(scene, Mathf.Max(t, 0f), Time.deltaTime);
                    yield return end;
                    if (state != _hero.Current)
                    {
                        state = _hero.Current;
                        Debug.Log($"Teaser: {scene.Name} quadro {i}, {state} em {_hero.transform.position - _world.Origin}");
                    }
                    mix.Render(i >= 0);
                    if (i < 0 || soundOnly) continue;
                    Texture2D seen;
                    if (_film == null) seen = ScreenCapture.CaptureScreenshotAsTexture();
                    else
                    {
                        var active = RenderTexture.active;
                        if (direct) _cam.Render();
                        RenderTexture.active = _film;
                        seen = _sheet;
                        seen.ReadPixels(new Rect(0, 0, _film.width, _film.height), 0, 0);
                        RenderTexture.active = active;
                    }

                    var data = seen.GetRawTextureData<byte>();
                    if (coder == null)
                    {
                        var depth = data.Length / (seen.width * seen.height);
                        coder = Process.Start(new ProcessStartInfo(Arg("-zxffmpeg") ?? "ffmpeg",
                            $"-loglevel error -y -f rawvideo -pix_fmt {(depth == 4 ? seen.format == TextureFormat.BGRA32 ? "bgra" : seen.format == TextureFormat.ARGB32 ? "argb" : "rgba" : "rgb24")} -s {seen.width}x{seen.height} -r {Rate} -i - -vf vflip,scale=out_color_matrix=bt709:out_range=tv -colorspace bt709 -color_primaries bt709 -color_trc bt709 -c:v h264_nvenc -preset p5 -rc constqp -qp 13 -pix_fmt yuv420p \"{_stem}-{scene.Name}.mp4\"")
                            { UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true });
                        pipe = coder.StandardInput.BaseStream;
                        bytes = new byte[data.Length];
                    }

                    data.CopyTo(bytes);
                    pipe.Write(bytes, 0, bytes.Length);
                    if (_film == null) Object.Destroy(seen);
                }

                if (pipe != null)
                {
                    pipe.Close();
                    coder.WaitForExit();
                    if (coder.ExitCode != 0) Fault($"{scene.Name}: ffmpeg saiu com {coder.ExitCode}");
                }

                Debug.Log($"Teaser: {scene.Name}, herói em {_hero.transform.position - _world.Origin}, {_hero.Current}, luz de {Shader.GetGlobalVector("_ZxSunDir")}");
            }
        }
    }
}
