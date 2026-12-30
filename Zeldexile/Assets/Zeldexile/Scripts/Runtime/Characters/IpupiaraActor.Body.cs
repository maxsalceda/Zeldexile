using UnityEngine;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.World.Region;

namespace Zeldexile.Characters
{
    /// <summary>What is worked out over the clips, once the pose of the frame is known; and where each part of the body is.</summary>
    public sealed partial class IpupiaraActor
    {
        private sealed class Paw
        {
            internal Transform Upper, Lower, Foot, Joint, ToeIn, ToeOut;
            /// <summary>Height of the wrist or of the hock over the ground when the paw is flat on it (m).</summary>
            internal float Rest;
            internal float Shift;
            internal bool Down = true;
            internal Vector3 Sole => (ToeIn.position + ToeOut.position) * 0.5f;
        }

        private struct Spike
        {
            internal Transform Bone;
            internal Vector3 Axis;
            internal float Most;
        }

        /// <summary>One stretch of the body, from bone to bone: what a blow lands on and what the hero cannot walk through.</summary>
        private struct Part
        {
            internal Transform From, To;
            internal Vector3 FromAt, ToAt;
            internal float Radius;
            internal bool Tail;
            internal CapsuleCollider Skin;
        }

        /// <summary>Spike bones that rise less than the others: they have no room.</summary>
        private const float Bristles = 24f, BristlesLess = 10f;
        /// <summary>Seconds each bone of the tail comes after the one before it.</summary>
        private const float TailLag = 0.045f;
        private const int Memory = 64;

        private Transform _head, _jaw, _chest;
        private Vector3 _snout, _chin, _tailEnd;
        private readonly Transform[] _tail = new Transform[9], _neck = new Transform[4];
        private readonly Paw[] _paws = new Paw[4];
        private Spike[] _spikes;
        private Part[] _parts;
        private readonly float[] _sways = new float[Memory], _swayAt = new float[Memory];
        private int _swayNext;
        private float _sway, _swaySpeed, _lastYaw, _bend, _bendSpeed, _lastPitch;
        private float _look, _tilt, _lift, _bristle, _soaked;
        private Vector3 _normal = Vector3.up;
        private bool _snap = true;
        private float _spray;

        /// <summary>Between the jaws.</summary>
        public Vector3 Mouth => (_head.TransformPoint(_snout) + _jaw.TransformPoint(_chin)) * 0.5f;
        public Vector3 Head => _head.position;
        public Vector3 Fin => _bones["dorsal3"].position + _visual.up * 0.3f;
        /// <summary>Points of the tail that cuts the air, from its root to its tip.</summary>
        internal const int TailPoints = 8;
        internal Vector3 TailAt(int i) => i < 7 ? _tail[2 + i].position : _tail[8].TransformPoint(_tailEnd);
        /// <summary>The lower lobe of the fan hangs to the height of a man's knee.</summary>
        internal Vector3 FanLow => _bones["leque_baixo3"].position;
        /// <summary>How deep it stands or swims now (m of water over the ground under it).</summary>
        internal float Soaked => _soaked;

        /// <summary>From the drawing of Tools/Ipupiara (x to its left, y to its back, z up) to the body as it stands in the game.</summary>
        private Vector3 Place(float x, float y, float z) => _visual.TransformPoint(new Vector3(-x, z, -y));

        private void FindBody()
        {
            Transform B(string name)
            {
                if (_bones.TryGetValue(name, out var bone)) return bone;
                Debug.LogError("Ipupiara: osso ausente " + name);
                return _visual;
            }

            _head = B("cabeca");
            _jaw = B("mandibula");
            _chest = B("torax2");
            var off = Vector3.Distance(_head.position, Place(0.31f, -3.0f, 2.17f));
            if (off > 0.05f) Debug.LogError($"Ipupiara: a cabeça está a {off:F2} m de onde devia; confira os eixos do FBX.");
            for (var i = 0; i < 9; i++) _tail[i] = B("cauda" + (i + 1));
            _neck[0] = B("torax3");
            _neck[1] = B("pescoco1");
            _neck[2] = B("pescoco2");
            _neck[3] = _head;
            _snout = _head.InverseTransformPoint(Place(0.80f, -4.30f, 1.98f));
            _chin = _jaw.InverseTransformPoint(Place(0.62f, -3.85f, 1.35f));
            _tailEnd = _tail[8].InverseTransformPoint(Place(-0.1f, 3.95f, 1.77f));
            for (var i = 0; i < 4; i++)
            {
                var side = i % 2 == 0 ? "_E" : "_D";
                var front = i < 2;
                _paws[i] = new Paw
                {
                    Upper = B((front ? "braco" : "coxa") + side), Lower = B((front ? "antebraco" : "canela") + side), Foot = B((front ? "mao" : "pe") + side),
                    Joint = B((front ? "cotovelo" : "joelho") + side), ToeIn = B((front ? "dedo2" : "artelho2") + side), ToeOut = B((front ? "dedo3" : "artelho3") + side)
                };
                _paws[i].Rest = _visual.InverseTransformPoint(_paws[i].Foot.position).y;
            }

            var spikes = new System.Collections.Generic.List<Spike>();
            foreach (var pair in _bones)
            {
                var name = pair.Key;
                var known = false;
                foreach (var kind in new[] { "crista", "nuca", "bochecha", "gola", "lombo", "asa", "anca", "rabo", "flanco", "gancho", "codeira" }) known |= name.StartsWith(kind);
                if (!known) continue;
                // Bones run along their own Y. Each spike rises toward the back, those of the flanks outward too.
                var bone = pair.Value;
                var toward = name.EndsWith("_E") ? new Vector3(-1f, 0.7f, 0f) : name.EndsWith("_D") ? new Vector3(1f, 0.7f, 0f) : Vector3.up;
                var axis = Vector3.Cross(bone.up, _visual.TransformDirection(toward.normalized)).normalized;
                spikes.Add(new Spike { Bone = bone, Axis = bone.InverseTransformDirection(axis), Most = name.StartsWith("codeira") || name.StartsWith("bochecha") ? BristlesLess : Bristles });
            }

            _spikes = spikes.ToArray();
            Part Of(string from, Vector3 a, string to, Vector3 b, float radius, bool tail = false)
            {
                Transform f = B(from), t = B(to);
                return new Part { From = f, To = t, FromAt = f.InverseTransformPoint(Place(a.x, a.y, a.z)), ToAt = t.InverseTransformPoint(Place(b.x, b.y, b.z)), Radius = radius, Tail = tail };
            }

            Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
            _parts = new[]
            {
                Of("cabeca", V(0.45f, -3.35f, 2.05f), "cabeca", V(0.72f, -4.1f, 1.95f), 0.46f),
                Of("pescoco1", V(0.15f, -2.35f, 2.1f), "cabeca", V(0.4f, -3.2f, 2.05f), 0.62f),
                Of("torax1", V(0f, -0.7f, 2.0f), "torax3", V(0f, -1.95f, 2.0f), 0.98f),
                Of("bacia", V(0f, 0.75f, 2.0f), "torax1", V(0f, -0.4f, 2.0f), 0.82f),
                Of("cauda1", V(0f, 0.95f, 2.0f), "cauda5", V(0f, 2.35f, 1.8f), 0.45f, true),
                Of("cauda5", V(0f, 2.4f, 1.8f), "cauda9", V(-0.1f, 3.9f, 1.77f), 0.32f, true),
                Of("cauda9", V(-0.1f, 3.9f, 1.77f), "leque_alto3", V(-0.14f, 4.3f, 3.0f), 0.24f, true),
                Of("cauda9", V(-0.1f, 3.9f, 1.77f), "leque_baixo3", V(-0.08f, 4.2f, 0.65f), 0.24f, true),
                Of("braco_E", V(1.0f, -1.7f, 1.8f), "antebraco_E", V(1.35f, -1.7f, 1.0f), 0.32f), Of("antebraco_E", V(1.35f, -1.7f, 1.0f), "mao_E", V(1.6f, -2.6f, 0.3f), 0.26f),
                Of("braco_D", V(-1.0f, -1.8f, 1.8f), "antebraco_D", V(-1.4f, -1.9f, 1.0f), 0.32f), Of("antebraco_D", V(-1.4f, -1.9f, 1.0f), "mao_D", V(-1.58f, -2.62f, 0.3f), 0.26f),
                Of("coxa_E", V(0.65f, 0.42f, 1.8f), "canela_E", V(1.05f, 0.3f, 1.2f), 0.36f), Of("canela_E", V(1.05f, 0.3f, 1.2f), "pe_E", V(1.6f, 0.8f, 0.3f), 0.26f),
                Of("coxa_D", V(-0.65f, 0.42f, 1.8f), "canela_D", V(-1.02f, 0.3f, 1.2f), 0.36f), Of("canela_D", V(-1.02f, 0.3f, 1.2f), "pe_D", V(-1.45f, 0.65f, 0.3f), 0.26f)
            };
            // Blows and arrows land on these. Triggers: nothing walks into them, and the lens passes through.
            for (var i = 0; i < _parts.Length; i++)
            {
                var skin = new GameObject("Couro " + (i + 1)).AddComponent<CapsuleCollider>();
                skin.gameObject.AddComponent<NoHolds>();
                skin.transform.SetParent(transform, false);
                skin.isTrigger = true;
                skin.direction = 2;
                skin.radius = _parts[i].Radius;
                _parts[i].Skin = skin;
            }
        }

        internal int Parts => _parts.Length;

        /// <summary>Where a stretch of the body is now, and how thick it is. False for the tail.</summary>
        internal bool Body(int i, out Vector3 from, out Vector3 to, out float radius)
        {
            var part = _parts[i];
            from = part.From.TransformPoint(part.FromAt);
            to = part.To.TransformPoint(part.ToAt);
            radius = part.Radius;
            return !part.Tail;
        }

        /// <summary>The body can be struck, or it cannot (under the ground, not there).</summary>
        internal bool Solid
        {
            set
            {
                foreach (var part in _parts) if (part.Skin.enabled != value) part.Skin.enabled = value;
            }
        }

        /// <summary>It was put somewhere else: nothing eases from where it was.</summary>
        public void Snap()
        {
            _snap = true;
            _sway = _swaySpeed = _bend = _bendSpeed = 0f;
        }

        private float Floor(Vector3 at) => _world.GroundY(at);

        private void LateUpdate()
        {
            if (_head == null || _brain == null || !Shown || !_brain.Beat(out var dt)) return;
            Settle(dt);
            if (!_brain.IsFar)
            {
                Trail(dt);
                if (_deadFor < 0f) Look(dt);
                Bristle(dt);
                Tread(dt);
            }

            foreach (var part in _parts)
            {
                if (!part.Skin.enabled) continue;
                Vector3 a = part.From.TransformPoint(part.FromAt), b = part.To.TransformPoint(part.ToAt);
                var along = b - a;
                part.Skin.transform.SetPositionAndRotation((a + b) * 0.5f, along.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(along) : Quaternion.identity);
                part.Skin.height = along.magnitude + 2f * part.Radius;
            }

            _snap = false;
        }

        /// <summary>Four metres from paw to paw: it lies along the slope and rests on it, instead of standing on one point.</summary>
        private void Settle(float dt)
        {
            Vector3 at = transform.position, ahead = transform.forward, right = transform.right;
            var ground = 1f - Mathf.Clamp01(Afloat);
            float front = 0f, back = 0f, left = 0f, starboard = 0f;
            for (var s = -1; s <= 1; s += 2)
            {
                float f = Floor(at + ahead * 2.4f + right * (1.4f * s)), b = Floor(at - ahead * 0.9f + right * (1.3f * s));
                front += f * 0.5f;
                back += b * 0.5f;
                if (s < 0) left = (f + b) * 0.5f;
                else starboard = (f + b) * 0.5f;
            }

            var along = (ahead * 3.3f + Vector3.up * (front - back)).normalized;
            var across = (right * 2.7f + Vector3.up * (starboard - left)).normalized;
            var normal = Vector3.Slerp(Vector3.up, Vector3.Cross(along, across), ground);
            // The plane of the four, read under the middle of the body.
            var lift = (Mathf.Lerp(back, front, 0.9f / 3.3f) - at.y) * ground;
            var ease = _snap ? 1f : 1f - Mathf.Exp(-9f * dt);
            _normal = Vector3.Slerp(_normal, normal, ease).normalized;
            _lift = Mathf.Lerp(_lift, Mathf.Clamp(lift, -0.9f, 0.9f), ease);
            _visual.SetPositionAndRotation(at + Vector3.up * _lift, Quaternion.FromToRotation(Vector3.up, _normal) * transform.rotation);
            _soaked = SandBlast.DepthAt(new Vector3(at.x, Floor(at), at.z), out var surface);
            _surface = surface;
        }

        private float _surface;

        /// <summary>The tail is heavy: it comes after every turn, and rises after every fall, one bone behind the other.</summary>
        private void Trail(float dt)
        {
            var yaw = transform.eulerAngles.y;
            var pitch = _visual.position.y;
            if (_snap)
            {
                _lastYaw = yaw;
                _lastPitch = pitch;
                System.Array.Clear(_sways, 0, Memory);
            }

            if (dt > 0f)
            {
                var turn = Mathf.Clamp(Mathf.DeltaAngle(_lastYaw, yaw) / dt, -160f, 160f);
                var rise = Mathf.Clamp((pitch - _lastPitch) / dt, -5f, 5f);
                _lastYaw = yaw;
                _lastPitch = pitch;
                // A spring a little short of critical: it passes its place once and comes back.
                _swaySpeed += ((-turn * 0.055f - _sway) * 46f - _swaySpeed * 8.5f) * dt;
                _sway += _swaySpeed * dt;
                _bendSpeed += ((-rise * 1.1f - _bend) * 60f - _bendSpeed * 9f) * dt;
                _bend += _bendSpeed * dt;
                _swayNext = (_swayNext + 1) % Memory;
                _sways[_swayNext] = _sway;
                _swayAt[_swayNext] = Time.time;
            }

            var busy = _shot == Motion.Tail || _shot == Motion.TailTwice ? 0.3f : 1f;
            var up = _visual.up;
            for (var i = 0; i < 9; i++)
                _tail[i].rotation = Quaternion.AngleAxis(Past(i * TailLag) * busy, up) * Quaternion.AngleAxis(_bend * 0.8f * busy, _visual.right) * _tail[i].rotation;
        }

        private float Past(float seconds)
        {
            var then = Time.time - seconds;
            for (var k = 0; k < Memory - 1; k++)
            {
                int i = (_swayNext - k + Memory) % Memory, j = (i - 1 + Memory) % Memory;
                if (_swayAt[j] > then && _swayAt[j] < _swayAt[i]) continue;
                return _swayAt[j] >= _swayAt[i] ? _sways[i] : Mathf.Lerp(_sways[j], _sways[i], Mathf.InverseLerp(_swayAt[j], _swayAt[i], then));
            }

            return _sway;
        }

        /// <summary>The look runs through chest, neck and head. In the middle of a blow the clip leads.</summary>
        private void Look(float dt)
        {
            float yaw = 0f, pitch = 0f;
            var free = Regard.HasValue && !Held.HasValue && _hold != Motion.Stun && Afloat < 0.5f;
            if (free)
            {
                var strength = !_shot.HasValue ? 1f : _shot == Motion.Roar ? 0.7f : _shot == Motion.Bite || _shot == Motion.Lunge || _shot == Motion.Hurt ? 0.35f : 0f;
                var local = _visual.InverseTransformPoint(Regard.Value) - new Vector3(-0.2f, 2.1f, 2.6f);
                if (local.z > -1.5f || Mathf.Abs(local.x) > 1f)
                {
                    yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -72f, 72f) * strength;
                    pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -42f, 24f) * strength;
                }
            }

            var ease = 1f - Mathf.Exp(-5.5f * dt);
            _look = Mathf.Lerp(_look, yaw, ease);
            _tilt = Mathf.Lerp(_tilt, pitch, ease);
            if (Mathf.Abs(_look) + Mathf.Abs(_tilt) < 0.05f) return;
            Vector3 up = _visual.up, side = _visual.right;
            for (var i = 0; i < 4; i++)
            {
                float turn = i == 0 ? 0.14f : i == 3 ? 0.36f : 0.25f, nod = i == 0 ? 0.05f : i == 3 ? 0.55f : 0.2f;
                _neck[i].rotation = Quaternion.AngleAxis(_look * turn, up) * Quaternion.AngleAxis(_tilt * nod, Quaternion.AngleAxis(_look * 0.6f, up) * side) * _neck[i].rotation;
            }
        }

        private void Bristle(float dt)
        {
            var goal = _deadFor >= 0f ? 0f : Fury * 0.75f;
            _bristle = Mathf.MoveTowards(_bristle, Mathf.Max(goal, _flash * 0.7f), dt * 3f);
            if (_bristle < 0.01f) return;
            // Not quite still: they shiver, each on its own.
            for (var i = 0; i < _spikes.Length; i++)
            {
                var shiver = 1f + 0.16f * Mathf.Sin(Time.time * 17f + i * 2.4f) * _bristle;
                _spikes[i].Bone.localRotation *= Quaternion.AngleAxis(_spikes[i].Most * _bristle * shiver, _spikes[i].Axis);
            }
        }

        /// <summary>
        /// Each paw goes to the ground that is really under it (the plane of the body passes over a hollow and through a bump),
        /// and tells when it lands: print, sand or water, sound, tremor.
        /// </summary>
        private void Tread(float dt)
        {
            var ground = 1f - Mathf.Clamp01(Afloat);
            Vector3 up = _visual.up, foot = _visual.position;
            for (var i = 0; i < 4; i++)
            {
                var paw = _paws[i];
                var at = paw.Foot.position;
                var over = Vector3.Dot(at - foot, up) - paw.Rest;
                var plane = foot.y - (up.x * (at.x - foot.x) + up.z * (at.z - foot.z)) / Mathf.Max(0.2f, up.y);
                var near = over < -0.6f ? 0f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.9f, over));
                var gap = Mathf.Clamp(Floor(at) - plane, -0.5f, 0.5f) * near * ground;
                paw.Shift = _snap ? gap : Mathf.Lerp(paw.Shift, gap, 1f - Mathf.Exp(-16f * dt));
                if (Mathf.Abs(paw.Shift) > 0.004f) Reach(paw, at + Vector3.up * paw.Shift);
                if (over > 0.16f) paw.Down = false;
                else if (over < 0.05f && over > -0.5f && !paw.Down)
                {
                    paw.Down = true;
                    if (ground > 0.5f && !_snap && !Held.HasValue) Landed(paw, i);
                }
            }
        }

        private static void Reach(Paw paw, Vector3 goal)
        {
            Vector3 a = paw.Upper.position, b = paw.Lower.position, c = paw.Foot.position;
            float ab = Vector3.Distance(a, b), bc = Vector3.Distance(b, c), at = Mathf.Clamp(Vector3.Distance(a, goal), Mathf.Abs(ab - bc) + 0.02f, ab + bc - 0.01f);
            var axis = Vector3.Cross(c - a, b - a);
            if (axis.sqrMagnitude < 1e-6f) return;
            axis.Normalize();
            var kept = paw.Foot.rotation;
            var joint = paw.Joint.rotation;
            var open = Mathf.Acos(Mathf.Clamp((ab * ab + at * at - bc * bc) / (2f * ab * at), -1f, 1f)) * Mathf.Rad2Deg - Vector3.Angle(c - a, b - a);
            var knee = Mathf.Acos(Mathf.Clamp((ab * ab + bc * bc - at * at) / (2f * ab * bc), -1f, 1f)) * Mathf.Rad2Deg - Vector3.Angle(a - b, c - b);
            var first = Quaternion.AngleAxis(open, axis);
            var aim = Quaternion.FromToRotation(first * Quaternion.AngleAxis(knee, axis) * (c - b) + first * (b - a), goal - a);
            paw.Upper.rotation = aim * first * paw.Upper.rotation;
            paw.Lower.rotation = aim * first * Quaternion.AngleAxis(knee, axis) * Quaternion.Inverse(aim * first) * paw.Lower.rotation;
            // The knob of the joint shares the bend between the two bones.
            paw.Joint.rotation = aim * first * Quaternion.AngleAxis(knee * 0.5f, axis) * joint;
            paw.Foot.rotation = kept;
        }

        private void Landed(Paw paw, int i)
        {
            var sole = paw.Sole;
            var run = Mathf.InverseLerp(IpupiaraFight.WalkSpeed, IpupiaraFight.RunSpeed, _speed);
            var floor = Floor(sole);
            sole.y = floor;
            var deep = SandBlast.DepthAt(sole, out var surface);
            var ahead = Vector3.ProjectOnPlane(paw.Sole - paw.Foot.position, Vector3.up);
            if (deep < 0.06f)
            {
                SandBlast.Print(sole, Quaternion.LookRotation(ahead.sqrMagnitude > 1e-4f ? ahead : transform.forward).eulerAngles.y, i < 2 ? 1.1f : 0.95f);
                SandBlast.Gush(sole, -transform.forward * (_speed * 0.32f), 0.42f + 0.4f * run, 5 + (int)(5f * run), 2 + (int)(5f * run));
                _voice.Noise(IpupiaraVoice.Line.Step, sole, 0.42f + 0.35f * run);
            }
            else
            {
                SandBlast.Spray(sole, surface, 16 + (int)(30f * run), 1.6f + 1.5f * run, 1.0f, 3);
                _voice.Noise(IpupiaraVoice.Line.Splash, sole, 0.4f + 0.3f * run);
            }

            GameFeel.AddTrauma((0.07f + 0.09f * run) * Near(20f));
        }

        // ---------------------------------------------------------------- in the water

        /// <summary>Asked for by the mind each frame it swims or wades: what its body does to the surface it breaks.</summary>
        internal void Break(float speed, float dt)
        {
            if (!Shown || dt <= 0f) return;
            _spray += dt * Mathf.Clamp(speed, 0.6f, 8f);
            if (_spray < 0.55f) return;
            _spray = 0f;
            var way = transform.forward;
            void Cut(Vector3 at, float force, int drops, float girth, int mist)
            {
                if (at.y < _surface - 0.4f || at.y > _surface + 2.4f) return;
                SandBlast.Spray(at + way * 0.3f, _surface, drops, force, girth, mist);
            }

            var fast = Mathf.InverseLerp(1f, IpupiaraFight.SwimSpeed, speed);
            // The fin cuts, the shoulders push, the fan of the tail throws.
            Cut(Fin, 0.9f + 1.5f * fast, 5 + (int)(9f * fast), 0.35f, 1);
            Cut(_chest.position + _visual.right * 0.9f + Vector3.up * 0.5f, 0.8f + 1.2f * fast, 4 + (int)(7f * fast), 0.6f, fast > 0.3f ? 1 : 0);
            Cut(_chest.position - _visual.right * 0.9f + Vector3.up * 0.5f, 0.8f + 1.2f * fast, 4 + (int)(7f * fast), 0.6f, fast > 0.3f ? 1 : 0);
            Cut(_bones["leque_alto3"].position, 0.9f + 1.6f * fast, 6 + (int)(9f * fast), 0.4f, 1);
        }

        /// <summary>The sand it brought up slides off its back and tail.</summary>
        private void Shed()
        {
            var bone = UnityEngine.Random.value < 0.45f ? _chest : _tail[UnityEngine.Random.Range(0, 9)];
            SandBlast.Shed(bone.position + _visual.right * UnityEngine.Random.Range(-1f, 1f) + _visual.forward * UnityEngine.Random.Range(-1.2f, 1.2f) + Vector3.up * UnityEngine.Random.Range(0f, 0.8f), Mathf.InverseLerp(0.4f, 1f, Sand));
        }

        /// <summary>It comes out streaming: water falls off its back and jaws for a few seconds.</summary>
        internal void Drip(float strength)
        {
            if (!Shown || strength <= 0f) return;
            for (var i = 0; i < 3; i++)
            {
                var bone = i == 0 ? _head : i == 1 ? _chest : _tail[UnityEngine.Random.Range(0, 9)];
                var at = bone.position + _visual.right * UnityEngine.Random.Range(-0.9f, 0.9f) + Vector3.up * UnityEngine.Random.Range(-0.4f, 0.3f);
                SandBlast.Spray(at, at.y, Mathf.CeilToInt(5f * strength), 0.5f, 0.6f);
            }
        }
    }
}
