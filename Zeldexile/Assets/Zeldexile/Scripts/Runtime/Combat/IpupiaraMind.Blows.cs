using System;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;

namespace Zeldexile.Combat
{
    /// <summary>What reaches the hero: the ground that bursts, teeth and tail where they really pass, and the weight of the body.</summary>
    public sealed partial class IpupiaraMind
    {
        private const float MouthRadius = 0.62f, TailRadius = 0.30f, ChestRadius = 0.95f;
        /// <summary>How fast the body pushes him out of itself (m/s).</summary>
        private const float Shoves = 6.5f;
        private const int Slices = 6;

        private readonly Vector3[] _tailWas = new Vector3[IpupiaraActor.TailPoints + 1];
        private Vector3 _mouthWas;
        private bool _hasWas;
        private float _struckAt = -9f, _swept;
        private float _ring = -1f;
        private bool _ringHit;
        private Vector3 _ringFrom;

        private void Unstrike()
        {
            _struckAt = -9f;
            _hasWas = false;
        }

        // ---------------------------------------------------------------- the ground

        /// <summary>The sand goes up with the beast in it, and with the hero, if he is over it.</summary>
        private void Erupt(float force, bool catches)
        {
            _hole.y = Floor(_hole);
            SandBlast.Burst(_hole, _leap, force);
            _actor.Voice.Noise(IpupiaraVoice.Line.Burst, _hole, 1f);
            _actor.Solid = true;
            var away = Feet - _hole;
            away.y = 0f;
            GameFeel.AddTrauma(Mathf.Lerp(0.35f, 0.95f, Mathf.Clamp01(1.25f - away.magnitude / 22f)) * force);
            if (!catches || _life == null || _life.IsDead || away.magnitude > IpupiaraFight.BurstReach || Feet.y - _hole.y > 2.6f) return;
            if (!Hit("explosão", IpupiaraFight.BurstPower, _hole + Vector3.down, Vector3.zero)) return;
            // Up with the sand, and to the side of the leap: it lands past him, with its tail toward him.
            var side = Vector3.Cross(Vector3.up, _leap);
            side *= Vector3.Dot(away, side) < 0f ? -1f : 1f;
            Fling(Vector3.up * IpupiaraFight.ThrowUp + side * (IpupiaraFight.ThrowOn * 0.72f) - _leap * 1.2f);
            GameFeel.HitStop(0.07f);
        }

        /// <summary>Tons of it come down. The great leap sends a ring of sand along the ground, that a jump clears.</summary>
        private void Land(bool wave)
        {
            Thud(wave ? 0.85f : 0.5f, wave ? 1.5f : 1.05f);
            _actor.Voice.Noise(IpupiaraVoice.Line.Slam, transform.position, 1f);
            if (_life != null && !_life.IsDead && Feet.y - Floor(Feet) < 0.9f)
                for (var i = 0; i < _actor.Parts; i++)
                {
                    if (!_actor.Body(i, out var a, out var b, out var radius)) continue;
                    a.y = b.y = 0f;
                    var at = new Vector3(Feet.x, 0f, Feet.z);
                    if (PrismBeams.Gap(a, b, at, at) > radius + HeroRadius + 0.15f) continue;
                    var off = Feet - transform.position;
                    off.y = 0f;
                    var way = Vector3.Project(off, transform.right);
                    if (Hit("queda", IpupiaraFight.CrushPower, transform.position, Vector3.zero)) Fling((way.sqrMagnitude > 0.01f ? way.normalized : transform.right) * 7f + Vector3.up * 5f);
                    break;
                }

            if (!wave) return;
            _ring = 1.6f;
            _ringFrom = transform.position;
            _ringHit = false;
        }

        private void Thud(float trauma, float force)
        {
            GameFeel.AddTrauma(trauma * _actor.Near(34f));
            for (var i = 0; i < 4; i++)
            {
                var side = i % 2 == 0 ? 1f : -1f;
                SandBlast.Gush(transform.position + transform.forward * (i < 2 ? 2.4f : -0.7f) + transform.right * (1.6f * side), transform.right * (2.6f * side * force) + transform.forward * 0.8f, force, 10, 7);
            }
        }

        private void RunRing()
        {
            if (_ring < 0f) return;
            var was = _ring;
            _ring += IpupiaraFight.RingSpeed * Time.deltaTime;
            // Sand along the wave, so that the eye can time the jump.
            if (Mathf.FloorToInt(was / 0.75f) != Mathf.FloorToInt(_ring / 0.75f)) SandBlast.Ring(_ringFrom, _ring, IpupiaraFight.RingSpeed);
            var to = Feet - _ringFrom;
            var drop = Mathf.Abs(to.y);
            to.y = 0f;
            var gap = to.magnitude;
            if (!_ringHit && _life != null && !_life.IsDead && gap >= was - 0.35f && gap <= _ring + 0.35f && (_motor == null || _motor.IsGrounded) && drop < 2.2f)
            {
                _ringHit = true;
                Hit("onda", IpupiaraFight.WavePower, _ringFrom, to.normalized * 8f);
            }

            if (_ring > IpupiaraFight.RingReach) _ring = -1f;
        }

        // ---------------------------------------------------------------- teeth and tail

        private void LateUpdate()
        {
            if (_brain == null || _brain.Target == null || _actor == null || _life == null) return;
            if (Now != Stage.Tunnel && Now != Stage.Tremble && Now != Stage.Away) _actor.Voice.Rumble(0f);
            RunRing();
            if (_brain.Health.IsDead || !_actor.Shown || Buried) return;
            Shove();
            if (Now != Stage.Blow) return;
            Vector3 low = Feet + Vector3.up * 0.3f, high = Feet + Vector3.up * 1.55f, mouth = _actor.Mouth;
            var live = _clock >= _blow.From && _clock <= _blow.To && !_life.IsDead;
            if (_blow.Move == DeepMove.Bite || _blow.Move == DeepMove.Lunge)
            {
                if (live && _struckAt < 0f)
                {
                    var caught = PrismBeams.Gap(_hasWas ? _mouthWas : mouth, mouth, low, high) < MouthRadius + HeroRadius;
                    // The lunge is the whole body: whoever is not in the jaws is under the chest.
                    if (!caught && _blow.Move == DeepMove.Lunge && _actor.Body(2, out var a, out var b, out _)) caught = PrismBeams.Gap(a, b, low, high) < ChestRadius + HeroRadius;
                    if (caught)
                    {
                        _struckAt = _clock;
                        var way = transform.forward * 0.9f + transform.right * (Vector3.Dot(Feet - mouth, transform.right) < 0f ? -0.5f : 0.5f);
                        if (Hit(_blow.Move == DeepMove.Bite ? "mordida" : "bote", _blow.Power, transform.position, Vector3.zero))
                        {
                            Fling(way.normalized * (_blow.Move == DeepMove.Bite ? 7f : 8f) + Vector3.up * 4.4f);
                            GameFeel.HitStop(0.08f);
                        }
                    }
                }
            }
            else Sweep(low, high, live);

            _mouthWas = mouth;
            _hasWas = true;
        }

        /// <summary>The tail crosses metres between two frames: walk through what it swept.</summary>
        private void Sweep(Vector3 low, Vector3 high, bool live)
        {
            // The second turn strikes again whoever stayed.
            if (live && _clock - _struckAt > 0.38f)
                for (var k = _hasWas ? 1 : Slices; k <= Slices; k++)
                {
                    var t = k / (float)Slices;
                    Vector3 At(int i) => Vector3.Lerp(_hasWas ? _tailWas[i] : TailPoint(i), TailPoint(i), t);
                    var hit = PrismBeams.Gap(At(IpupiaraActor.TailPoints - 1), At(IpupiaraActor.TailPoints), low, high) < TailRadius + HeroRadius;
                    for (var i = 0; i + 1 < IpupiaraActor.TailPoints && !hit; i++) hit = PrismBeams.Gap(At(i), At(i + 1), low, high) < TailRadius + HeroRadius;
                    if (!hit) continue;
                    _struckAt = _clock;
                    var tip = TailPoint(5);
                    var run = _hasWas ? tip - _tailWas[5] : Vector3.zero;
                    run.y = 0f;
                    var off = Feet - transform.position;
                    off.y = 0f;
                    var way = (run.normalized * 0.8f + off.normalized).normalized;
                    if (Hit("rabada", _blow.Power, transform.position, Vector3.zero))
                    {
                        Fling(way * 9f + Vector3.up * 5.2f);
                        GameFeel.HitStop(0.06f);
                    }

                    break;
                }

            for (var i = 0; i <= IpupiaraActor.TailPoints; i++) _tailWas[i] = TailPoint(i);
            if (!live) return;
            // The fan drags a skirt of sand with it.
            _swept += Time.deltaTime;
            if (_swept < 0.028f) return;
            _swept = 0f;
            var fan = _actor.FanLow;
            var spin = Vector3.Cross(Vector3.up, fan - transform.position).normalized;
            if (Vector3.Dot(spin, fan - _tailWas[IpupiaraActor.TailPoints]) < 0f) spin = -spin;
            SandBlast.Gush(fan, spin * 4.5f, 0.62f, 5, 3);
        }

        private Vector3 TailPoint(int i) => i < IpupiaraActor.TailPoints ? _actor.TailAt(i) : _actor.FanLow;

        // ---------------------------------------------------------------- the hero

        /// <summary>Damage to the hero, through his shield first. True when it reached his body. A perfect guard shakes the beast.</summary>
        private bool Hit(string what, float power, Vector3 from, Vector3 push)
        {
            var attack = IpupiaraFight.Strength(_brain.Attack, power);
            var guarded = false;
            if (_shield != null && _shield.TryIntercept(attack, from, out var through, out var perfect))
            {
                guarded = true;
                attack = through;
                if (perfect) Shake(IpupiaraFight.GuardShakes);
            }

            var before = _life.Current + _life.Temporary + _life.Ward.Current;
            var way = _brain.Target.position - from;
            way.y = 0f;
            way = way.sqrMagnitude > 0.01f ? way.normalized : transform.forward;
            if (attack > 0) _life.TakeDamage(attack, Element.None, direction: way);
            var hurt = _life.Current + _life.Temporary + _life.Ward.Current < before;
            if (!hurt && !guarded) return false;
            if (_motor != null) _motor.AddImpulse(guarded ? way * 6f : push);
            if (hurt) GameFeel.AddTrauma(0.35f);
            Reached?.Invoke(what, guarded);
            return hurt && !guarded;
        }

        private void Fling(Vector3 speed)
        {
            if (_motor == null || _life.IsDead) return;
            // Its blows keep him on the beach: what would carry him into the trees or out to sea carries him along the sand.
            var flat = new Vector3(speed.x, 0f, speed.z);
            if (!Good(Feet + flat * (speed.y / 12f + 0.3f), 4f))
            {
                var back = Spot(IpupiaraFight.ArenaU, IpupiaraFight.ArenaV) - Feet;
                back.y = 0f;
                if (back.sqrMagnitude > 1f)
                {
                    back.Normalize();
                    var along = Vector3.Cross(Vector3.up, back);
                    var way = (along * (Vector3.Dot(along, flat) < 0f ? -0.9f : 0.9f) + back * 0.42f).normalized;
                    speed = way * (flat.magnitude * 0.8f) + Vector3.up * speed.y;
                }
            }

            _motor.Throw(speed);
        }

        /// <summary>Nobody stands inside it: legs, chest and head push him out, smoothly, wherever they come from.</summary>
        private void Shove()
        {
            if (_heroBody == null || !_heroBody.enabled || _motor == null || !_motor.enabled || _life.IsDead) return;
            Vector3 low = Feet + Vector3.up * 0.3f, high = Feet + Vector3.up * 1.5f, push = Vector3.zero;
            for (var i = 0; i < _actor.Parts; i++)
            {
                if (!_actor.Body(i, out var a, out var b, out var radius) && Now == Stage.Blow) continue;
                Nearest(a, b, low, high, out var on, out var him);
                var gap = Vector3.Distance(on, him);
                var deep = radius * 0.92f + HeroRadius - gap;
                if (deep <= 0f) continue;
                var way = him - on;
                way.y = 0f;
                if (way.sqrMagnitude < 0.0004f) way = Vector3.Project(him - transform.position, transform.right);
                if (way.sqrMagnitude < 0.0004f) way = transform.right;
                way = way.normalized * deep;
                if (way.sqrMagnitude > push.sqrMagnitude) push = way;
            }

            if (push == Vector3.zero) return;
            _heroBody.Move(Vector3.ClampMagnitude(push, Shoves * Time.deltaTime));
        }

        private static void Nearest(Vector3 a, Vector3 b, Vector3 c, Vector3 d, out Vector3 p, out Vector3 q)
        {
            Vector3 u = b - a, v = d - c, w = a - c;
            float uu = Vector3.Dot(u, u), uv = Vector3.Dot(u, v), vv = Vector3.Dot(v, v), uw = Vector3.Dot(u, w), vw = Vector3.Dot(v, w);
            var det = uu * vv - uv * uv;
            var s = det > 1e-6f ? Mathf.Clamp01((uv * vw - vv * uw) / det) : 0f;
            var t = vv > 1e-6f ? Mathf.Clamp01((uv * s + vw) / vv) : 0f;
            s = uu > 1e-6f ? Mathf.Clamp01((uv * t - uw) / uu) : 0f;
            p = a + u * s;
            q = c + v * t;
        }

        // ---------------------------------------------------------------- its own life

        /// <summary>Things that stun others only add up on it, until it goes down.</summary>
        internal override bool Staggers(ref float seconds)
        {
            Shake(seconds * 12f);
            return false;
        }

        private void Shake(float amount)
        {
            if (Now != Stage.Fight && Now != Stage.Blow && Now != Stage.Burst || Now == Stage.Burst && _clock < IpupiaraFight.BurstLands) return;
            _poise += amount;
            if (_poise < IpupiaraFight.Poise) return;
            _poise = 0f;
            _next = null;
            Go(Stage.Down);
            Ground(transform.position, transform.rotation);
            _actor.Hold(IpupiaraActor.Motion.Stun, 0.24f);
            _brain.Daze(IpupiaraFight.DazedSeconds);
            Thud(0.4f, 0.9f);
        }

        private void OnHurt(Health health, float amount, Element element)
        {
            if (health.IsDead || health.Current <= 0f) return;
            _hurry = 6f;
            Shake(1.5f + amount * 0.22f);
        }

        private void OnDied(Health _)
        {
            _ring = -1f;
            _actor.Voice.Rumble(0f);
            _actor.Afloat = 0f;
            _actor.Solid = false;
            var at = transform.position;
            at.y = Floor(at);
            transform.position = at;
            Now = Stage.Down;
        }
    }
}
