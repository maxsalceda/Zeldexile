using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The sword the Mapinguari guards, stuck in a stone behind him. Whoever pulls at it while he lives dies by a single ray of his
    /// eye; with him dead it comes out, and the stone stays empty for good. Nothing else tells what it is: no beam, no sound, no mark.
    /// </summary>
    internal sealed class StoneSword : Interactable
    {
        private enum Act { Still, Step, Reach, Refused, Pull, Back }

        internal static StoneSword Current { get; private set; }

        /// <summary>Seconds of the two moments of the pull (it gives a little, then comes) and metres it gives and comes.</summary>
        private const float Give = 0.34f, Wait = 0.22f, Come = 0.62f, GiveWay = 0.035f, Out = SwordInStone.Buried + 0.05f;
        private const float Grip = 0.0f, SecondGrip = -0.098f, Tremble = 0.95f, Reach = 1.45f;

        /// <summary>Whoever guards it; null where nobody does.</summary>
        internal EnemyBrain Guardian;
        /// <summary>It was taken in this journey.</summary>
        internal bool Drawn { get; private set; }
        internal bool Busy => _act != Act.Still;
        internal bool Guarded => Guardian != null && !Guardian.Health.IsDead;
        /// <summary>The sword in the stone; null once it was taken.</summary>
        internal Transform Blade => _blade;
        internal Transform Stone { get; private set; }

        private Transform _blade, _art;
        private Vector3 _home, _along, _mouth;
        private Quaternion _turn;
        private Act _act;
        private float _since, _raised, _from;
        private bool _asked, _slid;
        private PlayerCharacter _hero;
        private PlayerMotor _motor;
        private CharacterAnimator _actor;
        private PlayerCombat _combat;
        private AudioSource _voice;
        private AudioClip _scrape, _ring;

        public override string Prompt => "Puxar a espada";

        // ---------------------------------------------------------------- the place

        internal static void Build(Zeldexile.Gameplay.RegionWorld world, Transform root)
        {
            if (world.Player == null || world.Data.id != "vale_inicial") return;
            var front = Quaternion.Euler(0f, SwordInStone.Yaw, 0f);
            var kind = world.Kind("rocha_3");
            if (kind.Near == null)
            {
                Debug.LogError("Pedra da jura: falta a malha da pedra.");
                return;
            }

            var stone = new GameObject("Pedra da jura").transform;
            stone.SetParent(root, false);
            stone.SetPositionAndRotation(world.WorldAt(SwordInStone.U, SwordInStone.V, -0.07f), front);
            world.Nature.Add(kind, stone.localToWorldMatrix, 1.8f);
            var solid = stone.gameObject.AddComponent<MeshCollider>();
            solid.sharedMesh = kind.Near;
            world.AddContact(SwordInStone.U, SwordInStone.V, 1.9f, 0.6f);

            // Chips that the blade broke off, and two older stones the grass has half taken.
            void Chip(string model, float x, float z, float yaw, float scale, float sink)
            {
                var p = stone.position + front * new Vector3(x, 0f, z);
                var at = world.WorldAt(p.x - world.Origin.x, p.z - world.Origin.z, -sink);
                world.Nature.Add(world.Kind(model), Matrix4x4.TRS(at, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale), scale);
            }

            Chip("seixo_0", 0.62f, 0.46f, 20f, 0.42f, 0.01f);
            Chip("seixo_1", -0.74f, 0.38f, 130f, 0.38f, 0.01f);
            Chip("seixo_0", -0.36f, 0.98f, 250f, 0.26f, 0f);
            Chip("rocha_1", 1.55f, -0.62f, 74f, 0.42f, 0.10f);
            Chip("rocha_0", -1.52f, -0.30f, 205f, 0.36f, 0.09f);

            Physics.SyncTransforms();
            var sky = new Ray(stone.position + Vector3.up * 4f, Vector3.down);
            var mouth = solid.Raycast(sky, out var hit, 6f) ? hit.point : stone.position + Vector3.up * 0.5f;

            var go = new GameObject("Espada na pedra");
            go.transform.SetParent(root, false);
            var all = go.AddComponent<StoneSword>();
            all.Settle(world, stone, solid, mouth);
        }

        private void Settle(Zeldexile.Gameplay.RegionWorld world, Transform stone, Collider solid, Vector3 mouth)
        {
            Current = this;
            Stone = stone;
            _mouth = mouth;
            // Where his feet go to pull it: right in front.
            var spot = stone.position + stone.forward * 0.70f;
            transform.SetPositionAndRotation(world.WorldAt(spot.x - world.Origin.x, spot.z - world.Origin.z), Quaternion.LookRotation(-stone.forward));
            Range = Reach;

            // It leans to him and a little to one side, its flat to whoever comes.
            _along = (Quaternion.AngleAxis(14f, stone.right) * Quaternion.AngleAxis(4f, stone.forward) * Vector3.up).normalized;
            var length = TravelGear.For(WeaponCatalog.SunOath).hand.bounds.max.z;
            _blade = new GameObject("Jura de Guaraci").transform;
            _blade.SetParent(transform, false);
            _home = mouth + _along * (length - SwordInStone.Buried);
            _turn = Quaternion.LookRotation(-_along, Quaternion.AngleAxis(-9f, Vector3.up) * stone.forward);
            _blade.SetPositionAndRotation(_home, _turn);
            var piece = TravelGear.Piece("Espada", _blade, Vector3.zero, Quaternion.identity, true);
            piece.sharedMesh = TravelGear.For(WeaponCatalog.SunOath).hand;
            _art = piece.transform;
            var lod = _blade.gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.006f, new Renderer[] { piece.GetComponent<MeshRenderer>() }) });
            lod.RecalculateBounds();
            Crack(solid);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            if (_scrape != null) Destroy(_scrape);
            if (_ring != null) Destroy(_ring);
        }

        /// <summary>The slot of the blade and the cracks that run from it, laid on the stone. They stay when the sword is gone.</summary>
        private void Crack(Collider stone)
        {
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var tints = new List<Color>();
            var faces = new List<int>();
            var middle = _mouth;
            // The alpha is the finish of the Camp shader: stone.
            var dark = new Color(0.10f, 0.095f, 0.085f, 0.40f);
            var worn = new Color(0.37f, 0.36f, 0.27f, 0.40f);
            bool On(Vector3 at, float lift, out Vector3 point, out Vector3 normal)
            {
                var found = stone.Raycast(new Ray(at + Vector3.up * 0.7f, Vector3.down), out var hit, 1.6f);
                (point, normal) = found ? (hit.point + hit.normal * lift - middle, hit.normal) : (Vector3.zero, Vector3.up);
                return found;
            }

            // A strip along a path, wide in the middle of its run or at its root, that follows the stone.
            void Strip(List<Vector3> path, System.Func<float, float> half, Color tint, float lift, Vector3 shift)
            {
                var first = points.Count;
                var rows = 0;
                for (var i = 0; i < path.Count; i++)
                {
                    var run = path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)];
                    var side = Vector3.Cross(Vector3.up, run).normalized * half(i / (path.Count - 1f));
                    if (!On(path[i] + shift - side, lift, out var a, out var na) || !On(path[i] + shift + side, lift, out var b, out var nb)) break;
                    points.Add(a);
                    points.Add(b);
                    normals.Add(na);
                    normals.Add(nb);
                    tints.Add(tint);
                    tints.Add(tint);
                    if (++rows < 2) continue;
                    var k = first + (rows - 2) * 2;
                    faces.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
                }
            }

            var dice = new System.Random(8123);
            float Roll(float lo, float hi) => Mathf.Lerp(lo, hi, (float)dice.NextDouble());
            var wide = Vector3.ProjectOnPlane(_blade.right, Vector3.up).normalized;
            var deep = Vector3.Cross(Vector3.up, wide);
            void Line(List<Vector3> path, System.Func<float, float> half)
            {
                // A pale worn lip on the side of the light, and the dark of the crack over it.
                Strip(path, t => half(t) * 1.15f + 0.0015f, worn, 0.0022f, new Vector3(0.002f, 0f, 0.002f));
                Strip(path, half, dark, 0.0042f, Vector3.zero);
            }

            var slot = new List<Vector3>();
            for (var i = 0; i <= 12; i++) slot.Add(middle + wide * Mathf.Lerp(-0.074f, 0.074f, i / 12f));
            Line(slot, t => 0.026f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.04f, 0.96f, t)), 0.55f));
            foreach (var (angle, reach) in new[] { (6f, 0.40f), (58f, 0.17f), (171f, 0.44f), (222f, 0.21f), (298f, 0.31f) })
            {
                List<Vector3> Run(Vector3 from, float heading, float length, out Vector3 half, out float bent)
                {
                    var path = new List<Vector3> { from };
                    var steps = Mathf.Max(5, Mathf.RoundToInt(length / 0.035f));
                    (half, bent) = (from, heading);
                    for (var i = 1; i <= steps; i++)
                    {
                        heading += Roll(-26f, 26f);
                        from += (wide * Mathf.Cos(heading * Mathf.Deg2Rad) + deep * Mathf.Sin(heading * Mathf.Deg2Rad)) * (length / steps);
                        path.Add(from);
                        if (i == steps / 2) (half, bent) = (from, heading);
                    }
                    return path;
                }

                var a = angle * Mathf.Deg2Rad;
                var root = middle + wide * (Mathf.Cos(a) * 0.066f) + deep * (Mathf.Sin(a) * 0.018f);
                Line(Run(root, angle, reach, out var fork, out var bend), t => Mathf.Lerp(0.0062f, 0.0006f, t));
                if (reach > 0.32f) Line(Run(fork, bend + (dice.Next(2) == 0 ? 48f : -48f), reach * 0.4f, out _, out _), t => Mathf.Lerp(0.0034f, 0.0005f, t));
            }

            var view = new GameObject("Rachaduras") { layer = 2 }.AddComponent<MeshRenderer>();
            view.transform.SetParent(transform, false);
            view.transform.SetPositionAndRotation(middle, Quaternion.identity);
            view.shadowCastingMode = ShadowCastingMode.Off;
            view.sharedMaterial = RegionAssets.Own(gameObject, new Material(Shader.Find("Zeldexile/Camp")) { name = "Rachaduras da pedra" });
            view.sharedMaterial.SetFloat("_Hearth", 0f);
            var mesh = RegionAssets.Own(gameObject, new Mesh { name = "Rachaduras" });
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetColors(tints);
            mesh.SetTriangles(faces, 0);
            view.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var lod = view.gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.02f, new Renderer[] { view }) });
            lod.RecalculateBounds();
        }

        /// <summary>Whether a body this wide would run into the stone on its way.</summary>
        internal static bool InTheWay(Vector3 from, Vector3 way, float room)
        {
            if (Current == null || Current.Stone == null) return false;
            var to = Current.Stone.position - from;
            to.y = way.y = 0f;
            // Already beside it: any step away is good.
            if (to.magnitude < room) return Vector3.Dot(to, way) > 0f;
            var along = Mathf.Clamp01(Vector3.Dot(to, way) / Mathf.Max(0.01f, way.sqrMagnitude));
            return (to - way * along).magnitude < room;
        }

        /// <summary>It was taken before the journey was saved.</summary>
        internal void StayEmpty()
        {
            Drawn = true;
            _act = Act.Still;
            if (_blade != null) Destroy(_blade.gameObject);
            _blade = _art = null;
            enabled = false;
        }

        // ---------------------------------------------------------------- the pull

        public override void Interact(PlayerCharacter player)
        {
            if (Drawn || Busy || _blade == null || player == null || player.Health.IsDead) return;
            // With him alive nobody gets as far as the bag.
            if (!Guarded && player.Gear.IsFull(GearKind.Weapon))
            {
                player.AddLog("Sem lugar para mais uma arma.");
                return;
            }

            _hero = player;
            _motor = player.GetComponent<PlayerMotor>();
            _actor = player.GetComponent<CharacterAnimator>();
            _combat = player.GetComponent<PlayerCombat>();
            if (_motor == null || _motor.Input == null) return;
            _hero.Health.Died += Fell;
            _motor.Input.Led = Vector2.zero;
            _asked = _slid = false;
            Go(Act.Step);
        }

        private void Go(Act act)
        {
            _act = act;
            // Nothing to ask for while he is at it.
            Range = act == Act.Still ? Reach : -1f;
            _since = 0f;
            _from = _raised;
        }

        private void Fell(Health _) => Free();

        /// <summary>He has his hands and his feet back.</summary>
        private void Free()
        {
            if (_hero != null) _hero.Health.Died -= Fell;
            if (_motor != null && _motor.Input != null)
            {
                _motor.Input.Led = null;
                _motor.Input.LedSheathe = false;
            }

            if (_actor != null)
            {
                _actor.Gathering.Strain = 0f;
                _actor.Gathering.LetGo();
            }

            _hero = null;
            if (_act != Act.Still) Go(_raised > 0f && _blade != null ? Act.Back : Act.Still);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (_hero != null) Free();
        }

        private Vector3 Hand(float along) => _blade.TransformPoint(0f, 0f, along);

        private void Update()
        {
            if (_act == Act.Still || _blade == null) return;
            var dt = Time.deltaTime;
            _since += dt;
            if (_hero != null)
            {
                var off = transform.position - _motor.Feet;
                // Thrown away from it, or taken elsewhere.
                if (off.magnitude > 2.6f)
                {
                    if (_act <= Act.Reach && Guarded) Punish();
                    Free();
                    return;
                }

                if (_act != Act.Step) Face(dt);
            }

            switch (_act)
            {
                case Act.Step: Step(dt); break;
                case Act.Reach:
                    if (_since < (_actor != null && _actor.Gathering.Active ? _actor.Gathering.Contact : 0.35f)) break;
                    if (Guarded) Punish();
                    else
                    {
                        Sound(_scrape, 0.55f, 0.92f);
                        Grit(5);
                        Go(Act.Pull);
                    }
                    break;
                case Act.Refused: Refuse(); break;
                case Act.Pull: Pull(); break;
                case Act.Back:
                    _raised = Mathf.Lerp(_from, 0f, Mathf.SmoothStep(0f, 1f, _since / 0.3f));
                    if (_since >= 0.3f) Go(Act.Still);
                    break;
            }

            if (_blade == null) return;
            var shake = _act == Act.Refused ? Mathf.Clamp01(1f - _since / Tremble) : _act == Act.Pull && _since < Give + Wait ? 0.45f : 0f;
            var t = Time.time * 47f;
            var tilt = Quaternion.AngleAxis(0.75f * shake * Mathf.Sin(t), Stone.right) * Quaternion.AngleAxis(0.6f * shake * Mathf.Sin(t * 1.31f + 1f), Stone.forward);
            // It turns about the mouth of the stone, not about the hilt.
            _blade.SetPositionAndRotation(_mouth + tilt * (_home + _along * _raised - _mouth), tilt * _turn);
            if (_hero != null && _actor != null) _actor.Gathering.Follow(Hand(Grip), Hand(SecondGrip));
        }

        /// <summary>He walks the last steps to it, puts away what he holds and turns to it.</summary>
        private void Step(float dt)
        {
            var off = transform.position - _motor.Feet;
            off.y = 0f;
            var near = off.magnitude < 0.07f;
            var yaw = _motor.CameraRig != null ? _motor.CameraRig.Yaw : 0f;
            var way = Quaternion.Euler(0f, -yaw, 0f) * off.normalized * Mathf.Clamp(off.magnitude * 1.6f, 0.16f, 0.5f);
            _motor.Input.Led = near ? Vector2.zero : new Vector2(way.x, way.z);
            var armed = _combat != null && (_combat.Sword != PlayerCombat.SwordState.Sheathed || _combat.ClipRunning) || _actor != null && (_actor.Armed || _actor.ShieldInHand);
            _motor.Input.LedSheathe = armed;
            var turned = !near || Face(dt);
            if ((!near || armed || !turned) && _since < 2.8f) return;
            _motor.Input.Led = Vector2.zero;
            _motor.Input.LedSheathe = false;
            if (off.magnitude > 0.6f && !Guarded)
            {
                Free();
                return;
            }

            if (_actor != null) _actor.Gathering.Grasp(_actor, Hand(Grip), Hand(SecondGrip), Guarded ? Tremble + 0.4f : Give + Wait + Come + 0.1f);
            Go(Act.Reach);
        }

        /// <summary>Turns him to the sword; true once he looks at it.</summary>
        private bool Face(float dt)
        {
            var to = _mouth - _motor.transform.position;
            to.y = 0f;
            var goal = Quaternion.LookRotation(to);
            _motor.transform.rotation = Quaternion.RotateTowards(_motor.transform.rotation, goal, 420f * dt);
            return Quaternion.Angle(_motor.transform.rotation, goal) < 4f;
        }

        private void Punish()
        {
            if (!_asked)
            {
                _asked = true;
                Sound(_scrape, 0.4f, 1.15f);
                Grit(7);
                if (Guardian.TryGetComponent<MapinguariMind>(out var mind)) mind.Condemn();
            }

            Go(Act.Refused);
        }

        private void Refuse()
        {
            if (_actor != null) _actor.Gathering.Strain = Mathf.SmoothStep(0f, 1f, _since / 0.18f);
            // The ray sets him free (Fell). If nothing came, he gives up by himself.
            if (_since > 1.8f) Free();
        }

        private void Pull()
        {
            var t = _since;
            if (t < Give) _raised = GiveWay * Mathf.SmoothStep(0f, 1f, t / Give);
            else
            {
                var k = Mathf.Clamp01((t - Give - Wait) / Come);
                if (k > 0f && !_slid)
                {
                    _slid = true;
                    Sound(_scrape, 0.8f, 0.8f);
                    Sound(_ring, 0.5f, 1f);
                    Grit(16);
                }

                // Hard at first and then all at once, as a thing that was stuck.
                _raised = Mathf.Lerp(GiveWay, Out, k * k * (2.2f - 1.2f * k));
            }

            if (_actor != null) _actor.Gathering.Strain = Mathf.SmoothStep(0f, 1f, t / 0.16f) * (1f - Mathf.SmoothStep(0f, 1f, (t - Give - Wait - Come * 0.45f) / 0.25f));
            if (t < Give + Wait + Come) return;
            if (!_hero.GiveWeapon(Uniques.Find(SwordInStone.Id).Forge().Weapon))
            {
                Free();
                return;
            }

            Drawn = true;
            Grit(8);
            var hero = _hero;
            var blade = _blade;
            _raised = 0f;
            _blade = _art = null;
            blade.SetParent(transform.parent, true);
            Free();
            _act = Act.Still;
            enabled = false;
            PickupFlight.Lift(blade, hero, true, false);
        }

        // ---------------------------------------------------------------- dust and noise

        private void Grit(int count) => LooseProps.Puff(_mouth + Vector3.up * 0.03f, new Color(0.62f, 0.59f, 0.53f, 0.55f), 0.5f, count);

        private void Sound(AudioClip clip, float strength, float pitch)
        {
            if (clip == null) return;
            _voice.pitch = pitch;
            _voice.PlayOneShot(clip, strength);
        }

        private void Awake()
        {
            _voice = gameObject.AddComponent<AudioSource>();
            _voice.playOnAwake = false;
            _voice.spatialBlend = 1f;
            _voice.minDistance = 2.5f;
            _voice.maxDistance = 30f;
            _voice.rolloffMode = AudioRolloffMode.Linear;
            _scrape = Sampled("Aço na pedra", 0.7f, false);
            _ring = Sampled("Aço livre", 1.9f, true);
        }

        private static AudioClip Sampled(string name, float seconds, bool rings)
        {
            const int rate = 32000;
            var dice = new System.Random(rings ? 6151 : 6143);
            var data = new float[(int)(rate * seconds)];
            float low = 0f, mid = 0f, slip = 0f, peak = 0.001f;
            var tones = new[] { 1180f, 1874f, 2913f, 4127f, 5390f };
            for (var i = 0; i < data.Length; i++)
            {
                var t = i / (float)rate;
                var noise = (float)dice.NextDouble() * 2f - 1f;
                if (rings)
                {
                    var sum = 0f;
                    for (var k = 0; k < tones.Length; k++) sum += Mathf.Sin(6.28318f * tones[k] * t) * Mathf.Exp(-t * (2.4f + k * 1.5f)) / (1.4f + k);
                    data[i] = sum * Mathf.Clamp01(t / 0.03f);
                }
                else
                {
                    // Grains that catch and let go, under a fall of pressure.
                    if (dice.NextDouble() < 0.006) slip = 0.4f + (float)dice.NextDouble() * 0.6f;
                    slip *= 0.9975f;
                    low += (noise - low) * 0.11f;
                    mid += (noise - mid) * 0.45f;
                    data[i] = (low * 1.6f + (mid - low) * 0.9f) * (0.25f + slip) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / seconds));
                }

                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }

            for (var i = 0; i < data.Length; i++) data[i] *= 0.7f / peak;
            var clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
