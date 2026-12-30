using System;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// The day of the Trolls da Lapa that share a den. One keeps the fire and the other keeps watch at the way in; they
    /// change places from time to time and go back to where they sleep when night falls. Whoever keeps the fire stirs it
    /// now and then. They are two, not one troll twice: one sits down, gets up, roars or scratches a while before the other, never in the same breath. It also
    /// knows the floor of the den: a body of that size goes round the fire, the pillars and the other troll along ways
    /// measured in the rock, instead of straight through them.
    /// </summary>
    public sealed class TrollWatch : MonoBehaviour
    {
        /// <summary>How near its place counts as there, and how near a point of its way before it heads for the next (m).</summary>
        internal const float Arrive = 0.25f, Pass = 0.7f;
        /// <summary>By the fire it stands where the point of its club falls in the embers, and not a hand farther (m).</summary>
        internal const float ByFire = 0.12f;
        /// <summary>A bed this near its place by the fire is the same place: it does not turn its back on the fire for one step (m).</summary>
        private const float SamePlace = 0.5f;
        /// <summary>Round the fire the ways have this many points, this far from its middle (m): clear of the stones of the fire and of the pillars.</summary>
        private const int RingPoints = 12;
        private const float Ring = 1.7f;
        /// <summary>The longest stretch between two points of a way, how far apart its floor is felt, and the tallest step in it (m).</summary>
        private const float Longest = 7.5f, Stride = 0.3f, Ledge = 0.35f;
        /// <summary>
        /// How far the stones of the fire reach from its middle (m). No way of theirs passes nearer the middle than
        /// <see cref="Hearth"/>: the floor climbs north of the fire, and a body felt from the waist up would find
        /// nothing in its way there and walk into the flames.
        /// </summary>
        internal const float HearthStones = 0.55f;
        internal static float Hearth => HearthStones + TrollDen.Radius + 0.05f;
        /// <summary>A turn of watch lasts between these (s), and the one that takes over waits at most this long for the other to come off it.</summary>
        internal const float ShiftFrom = 45f, ShiftTo = 75f, Handover = 16f;
        /// <summary>Night falls: the second only begins to sit this long after the first began. Morning: it stays down this much longer (s).</summary>
        internal const float SitGapFrom = 6f, SitGapTo = 10f, LieInFrom = 4f, LieInTo = 7f;
        /// <summary>
        /// On its feet it takes this long to turn to what alarmed the other. Asleep it is the other's roar that wakes it,
        /// this long after the mouth opens; a fight with no roar in it, a little later; and if nothing was heard at all,
        /// after <see cref="Unheard"/> (s).
        /// </summary>
        internal const float ReactFrom = 0.5f, ReactTo = 0.9f, RoarLagFrom = 0.35f, RoarLagTo = 0.7f, NoiseFrom = 1.2f, NoiseTo = 1.8f, Unheard = 5.6f;
        /// <summary>The two never begin the same roar nearer than this in time, nor the same scratch, nor to stir the fire, nor to defy the hero (s).</summary>
        internal const float RoarApart = 0.6f, FidgetApart = 1.5f, StokeApart = 7f, TauntApart = 3f;
        /// <summary>Held up by the other for this long, the first of the two goes ahead anyway (s).</summary>
        private const float Patience = 3f;

        private sealed class Keeper
        {
            internal EnemyBrain Brain;
            internal TrollActor Actor;
            /// <summary>Points of the ways: where it sleeps, where it stands by the fire, the last one it walked past.</summary>
            internal int Seat, Fire, At = -1;
            internal readonly List<int> Way = new List<int>();
            internal int Leg, Goal = -1;
            /// <summary>It was keeping the fire a step from its bed: if night falls now, it sleeps where it stands.</summary>
            internal bool ByBed;
            internal float PlanAt, WaitingSince = -1f;
            internal bool Gone => Brain == null || Brain.Health.IsDead;
        }

        private readonly List<Keeper> _keepers = new List<Keeper>();
        private readonly List<Vector3> _nodes = new List<Vector3>();
        private static readonly Collider[] Hits = new Collider[24];
        private bool[,] _open;
        private float[] _cost;
        private int[] _from;
        private bool[] _done;
        private Func<Vector3, float> _floor;
        private Vector3 _fire, _mouth;
        private int _watch, _onWatch = -1, _leaving = -1, _next = -1, _firstUp;
        private float _shiftAt, _handoverAt, _sitGap = SitGapFrom, _dawnAt = -100f;
        private bool _built, _night, _known;

        /// <summary>Every place of theirs can be walked to from every other; false, with <see cref="Trouble"/>, where the rock shuts one off.</summary>
        internal bool Sound { get; private set; } = true;
        internal string Trouble { get; private set; } = "";
        /// <summary>Where the one on watch stands, and what it looks at from there.</summary>
        internal Vector3 WatchPost => _nodes[_watch];
        internal Vector3 Mouth => _mouth;
        internal Vector3 Fire => _fire;
        /// <summary>The sparks of the fire they keep: some more of them fly when one stirs it.</summary>
        internal ParticleSystem Embers { get; set; }
        /// <summary>How many times the fire was stirred (the capture reads it).</summary>
        internal int Stirred { get; private set; }
        /// <summary>Who is on watch now; null by night, and while they change places.</summary>
        internal EnemyBrain OnWatch => _onWatch >= 0 ? _keepers[_onWatch].Brain : null;
        /// <summary>How long after the first the second sat down, or will, this night (s).</summary>
        internal float SitGap => _sitGap;
        /// <summary>The watch is changing hands: whoever kept it is on its way back to the fire, and the other has not left yet.</summary>
        internal bool Changing => _next >= 0;
        /// <summary>How many stretches of floor between two of their places a troll can walk.</summary>
        internal int Ways { get; private set; }

        /// <summary>Measures the ways of the den now, if they were not yet. False where the rock shuts a place off.</summary>
        internal bool Ready()
        {
            if (!_built) Build();
            return Sound;
        }

        /// <summary>The hour is looked at again, as if the day (or the night) had just begun: the first watch is whoever sleeps nearer the way in.</summary>
        internal void Restart() => _known = false;

        /// <summary>A troll standing here touches no rock, nor the stones of a fire.</summary>
        internal static bool FitsAt(Vector3 feet) => Fits(feet);

        /// <summary>
        /// How near a point of the floor is to the nearest stretch they may walk (m): somebody standing farther from all
        /// of them than a body is wide is in nobody's way.
        /// </summary>
        internal float Clearance(Vector3 point)
        {
            if (!_built) Build();
            var least = float.MaxValue;
            for (var i = 0; i < _nodes.Count; i++)
                for (var j = i + 1; j < _nodes.Count; j++)
                    if (_open[i, j]) least = Mathf.Min(least, Near(point, _nodes[i], _nodes[j]));
            return least;
        }

        /// <summary>
        /// A den with its fire at <paramref name="fire"/>, the watch kept at <paramref name="watch"/> looking towards
        /// <paramref name="mouth"/>. <paramref name="floor"/> gives the height of the ground under a point.
        /// </summary>
        internal static TrollWatch Keep(Transform parent, Vector3 fire, Vector3 watch, Vector3 mouth, Func<Vector3, float> floor)
        {
            var go = new GameObject("Vigia da toca");
            go.transform.SetParent(parent, false);
            var keep = go.AddComponent<TrollWatch>();
            keep._fire = fire;
            keep._mouth = mouth;
            keep._floor = floor;
            keep._watch = keep.Node(watch);
            for (var i = 0; i < RingPoints; i++)
            {
                var a = i * (360f / RingPoints) * Mathf.Deg2Rad;
                keep.Node(fire + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * Ring);
            }

            return keep;
        }

        /// <summary>One of the den: it sleeps where it was set down and stands at <paramref name="byFire"/> when the fire is its to keep.</summary>
        internal void Add(EnemyBrain brain, Vector3 byFire)
        {
            var keeper = new Keeper { Brain = brain, Actor = brain.GetComponent<TrollActor>(), Seat = Node(brain.Home), Fire = Node(byFire) };
            keeper.At = keeper.Seat;
            _keepers.Add(keeper);
            brain.Errand = sleeping => Errand(keeper, sleeping);
            brain.Reaction = caller => Reaction(keeper, caller);
            brain.LieIn = () => LieIn(keeper);
            // In a fight too it goes round the fire instead of through it.
            brain.KeepOut = (_fire, Hearth);
            if (keeper.Actor != null) keeper.Actor.Den = this;
            _built = false;
        }

        private int Node(Vector3 at)
        {
            at.y = _floor(at);
            _nodes.Add(at);
            return _nodes.Count - 1;
        }

        private Keeper Of(EnemyBrain brain)
        {
            foreach (var keeper in _keepers)
                if (keeper.Brain == brain) return keeper;
            return null;
        }

        private Keeper Of(TrollActor actor)
        {
            foreach (var keeper in _keepers)
                if (keeper.Actor == actor) return keeper;
            return null;
        }

        /// <summary>Where this one stands when the fire is its to keep.</summary>
        internal Vector3 FirePost(EnemyBrain brain) => Of(brain) is { } keeper ? _nodes[keeper.Fire] : _fire;

        /// <summary>Where the day wants this one now, and what it looks at from there.</summary>
        internal Vector3 PostOf(EnemyBrain brain, out Vector3 faces)
        {
            var keeper = Of(brain);
            var post = keeper == null ? _watch : Wanted(keeper);
            faces = post == _watch ? _mouth : _fire;
            return _nodes[post];
        }

        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// <summary>For the log of a capture: where this one is going, by where, and what holds it up.</summary>
        internal string Trace(EnemyBrain brain)
        {
            var who = Of(brain);
            if (who == null) return "fora da vigia";
            var here = brain.transform.position;
            var text = $"em {here.x:F2}, {here.z:F2}";
            if (who.Goal >= 0) text += $", vai para {_nodes[who.Goal].x:F2}, {_nodes[who.Goal].z:F2} (a {Flat(here, _nodes[who.Goal]):F2} m)";
            if (who.Way.Count == 0) text += ", sem caminho";
            else
            {
                var point = who.Way[Mathf.Min(who.Leg, who.Way.Count - 1)];
                text += $", por {who.Way.Count - who.Leg} pontos, o próximo em {_nodes[point].x:F2}, {_nodes[point].z:F2} (a {Flat(here, _nodes[point]):F2} m"
                        + (Shut(who, here, _nodes[point]) ? ", fechado pelo outro)" : ")");
            }

            if (who.WaitingSince >= 0f) text += $", esperando há {Time.time - who.WaitingSince:F1} s";
            return text;
        }

        /// <summary>How near a point comes to the stretch from a to b, on the floor.</summary>
        private static float Near(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector2 at = new Vector2(p.x - a.x, p.z - a.z), along = new Vector2(b.x - a.x, b.z - a.z);
            var length = along.sqrMagnitude;
            var t = length > 0.0001f ? Mathf.Clamp01(Vector2.Dot(at, along) / length) : 0f;
            return (at - along * t).magnitude;
        }

        // ---------------------------------------------------------------- the ways of the den

        /// <summary>A troll standing here touches no rock, nor the stones of the fire. Creatures and the hero do not count.</summary>
        private static bool Fits(Vector3 feet)
        {
            float r = TrollDen.Radius, h = TrollDen.Height;
            // From above what it steps over without noticing.
            var count = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * (r + 0.5f), feet + Vector3.up * (h - r), r, Hits,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var hit = Hits[i];
                if (hit is CharacterController || hit.GetComponentInParent<EnemyBrain>() != null) continue;
                return false;
            }

            return true;
        }

        /// <summary>The floor from a to b has no ledge in it and room for the body all the way.</summary>
        private bool Line(Vector3 a, Vector3 b)
        {
            if (Near(_fire, a, b) < Hearth) return false;
            var steps = Mathf.Max(1, Mathf.CeilToInt(Flat(a, b) / Stride));
            var last = a.y;
            for (var i = 0; i <= steps; i++)
            {
                var p = Vector3.Lerp(a, b, i / (float)steps);
                p.y = last;
                p.y = _floor(p);
                if (Mathf.Abs(p.y - last) > Ledge || !Fits(p)) return false;
                last = p.y;
            }

            return true;
        }

        private void Build()
        {
            _built = true;
            Physics.SyncTransforms();
            var n = _nodes.Count;
            _open = new bool[n, n];
            _cost = new float[n];
            _from = new int[n];
            _done = new bool[n];
            var fits = new bool[n];
            for (var i = 0; i < n; i++) fits[i] = Flat(_nodes[i], _fire) >= Hearth && Fits(_nodes[i]);
            Ways = 0;
            for (var i = 0; i < n; i++)
                for (var j = i + 1; j < n; j++)
                {
                    _open[i, j] = _open[j, i] = fits[i] && fits[j] && Flat(_nodes[i], _nodes[j]) <= Longest && Line(_nodes[i], _nodes[j]);
                    if (_open[i, j]) Ways++;
                }

            // Every place of theirs has to be within walking of the others.
            Sound = true;
            Trouble = "";
            foreach (var keeper in _keepers)
            {
                Spread(keeper.Seat, null);
                foreach (var place in new[] { keeper.Fire, _watch })
                {
                    if (!float.IsPositiveInfinity(_cost[place])) continue;
                    Sound = false;
                    Trouble += $"de {_nodes[keeper.Seat]} não se chega a {_nodes[place]}; ";
                }
            }

            if (!Sound) Debug.LogWarning("[troll] caminhos da toca cortados pela rocha: " + Trouble);
        }

        /// <summary>The cost of walking from one point of the ways to every other (m), round whatever is in the way of <paramref name="who"/>.</summary>
        private void Spread(int start, Keeper who)
        {
            for (var i = 0; i < _cost.Length; i++)
            {
                _cost[i] = float.PositiveInfinity;
                _from[i] = -1;
                _done[i] = false;
            }

            _cost[start] = 0f;
            Relax(who);
        }

        private void Relax(Keeper who)
        {
            var n = _cost.Length;
            for (;;)
            {
                var best = -1;
                for (var i = 0; i < n; i++)
                    if (!_done[i] && !float.IsPositiveInfinity(_cost[i]) && (best < 0 || _cost[i] < _cost[best])) best = i;
                if (best < 0) return;
                _done[best] = true;
                for (var j = 0; j < n; j++)
                {
                    if (_done[j] || !_open[best, j]) continue;
                    var far = _cost[best] + Flat(_nodes[best], _nodes[j]);
                    if (far >= _cost[j] || who != null && Shut(who, _nodes[best], _nodes[j])) continue;
                    _cost[j] = far;
                    _from[j] = best;
                }
            }
        }

        /// <summary>No way of one passes nearer the other than this (m): two bodies and a little air.</summary>
        private static float Clear => TrollDen.Radius * 2f + 0.15f;

        /// <summary>The stretch from a to b runs into the other troll: where it stands, where it is going, or where it lies.</summary>
        private bool Shut(Keeper who, Vector3 a, Vector3 b)
        {
            // Held up for too long, the first of them stops waiting for the other to make way.
            if (who.WaitingSince >= 0f && Time.time - who.WaitingSince > Patience && _keepers.IndexOf(who) == 0) return false;
            foreach (var other in _keepers)
            {
                if (other == who || other.Brain == null) continue;
                if (other.Brain.Health.IsDead)
                {
                    if (other.Brain.LiesOver > 0f && Near(other.Brain.LiesAt, a, b) < other.Brain.LiesOver + TrollDen.Radius) return true;
                    continue;
                }

                var at = other.Brain.transform.position;
                // Already almost touching: any step that takes it away is good.
                if (Flat(at, a) < Clear && Flat(at, b) > Flat(at, a)) continue;
                if (Near(at, a, b) < Clear) return true;
                if (other.Goal >= 0 && !other.Brain.IsAware && Near(_nodes[other.Goal], a, b) < Clear) return true;
            }

            return false;
        }

        private void Plan(Keeper who, int goal)
        {
            var here = who.Brain.transform.position;
            int ahead = who.Leg < who.Way.Count ? who.Way[who.Leg] : -1, behind = who.At;
            who.Goal = goal;
            who.PlanAt = Time.time + 1f;
            who.Way.Clear();
            who.Leg = 0;
            for (var i = 0; i < _cost.Length; i++)
            {
                _cost[i] = float.PositiveInfinity;
                _from[i] = -1;
                _done[i] = false;
            }

            var nearest = 0;
            for (var i = 1; i < _nodes.Count; i++)
                if (Flat(here, _nodes[i]) < Flat(here, _nodes[nearest])) nearest = i;
            var any = false;
            if (Flat(here, _nodes[nearest]) <= 0.3f)
            {
                // Standing on a point of the ways.
                _cost[nearest] = 0f;
                any = true;
            }
            else if (ahead >= 0 && behind >= 0 && ahead != behind && _open[ahead, behind] && Near(here, _nodes[behind], _nodes[ahead]) < 0.9f)
            {
                // Half way along a stretch of the ways: on to its end, or back to where it came from.
                foreach (var end in new[] { ahead, behind })
                {
                    if (Shut(who, here, _nodes[end])) continue;
                    _cost[end] = Flat(here, _nodes[end]);
                    any = true;
                }

                // The other troll shuts both ends: it waits where it is.
                if (!any) return;
            }
            else
            {
                // Anywhere else (after a fight): every point it can walk straight to from here.
                for (var i = 0; i < _nodes.Count; i++)
                {
                    var far = Flat(here, _nodes[i]);
                    if (far > Longest || !Line(here, _nodes[i]) || Shut(who, here, _nodes[i])) continue;
                    _cost[i] = far;
                    any = true;
                }
            }

            if (!any)
            {
                // Somewhere the ways do not reach (it chased the hero out of the den): straight to the nearest point of them.
                if (!Shut(who, here, _nodes[nearest])) who.Way.Add(nearest);
                who.PlanAt = Time.time + 0.3f;
                return;
            }

            Relax(who);
            if (float.IsPositiveInfinity(_cost[goal])) return;
            for (var at = goal; at >= 0; at = _from[at]) who.Way.Insert(0, at);
        }

        private EnemyBrain.Step Errand(Keeper who, bool sleeping)
        {
            if (!_built) Build();
            var goal = sleeping ? who.Seat : Wanted(who);
            var here = who.Brain.transform.position;
            var to = _nodes[goal];
            var within = goal == who.Fire ? ByFire : Arrive;
            if (!sleeping) who.ByBed = goal == who.Fire && Flat(here, to) <= Arrive && Flat(to, _nodes[who.Seat]) < SamePlace;
            if (Flat(here, to) <= within || sleeping && who.ByBed && Flat(here, _nodes[who.Fire]) <= Arrive)
            {
                who.Way.Clear();
                who.Leg = 0;
                who.Goal = who.At = goal;
                who.WaitingSince = -1f;
                // Where it sleeps it sits the way it was set down; anywhere else it looks at what it is there for.
                return new EnemyBrain.Step { To = to, Within = SamePlace + Arrive, Face = goal == who.Seat ? (Vector3?)null : goal == _watch ? _mouth : _fire };
            }

            if (who.Goal != goal || who.Way.Count == 0 || Time.time >= who.PlanAt) Plan(who, goal);
            if (who.Way.Count > 0)
            {
                while (who.Leg < who.Way.Count - 1)
                {
                    var left = Flat(here, _nodes[who.Way[who.Leg]]);
                    // It cuts a corner only where the short cut does not take it over the stones of the fire.
                    var cuts = left < Pass && Near(_fire, here, _nodes[who.Way[who.Leg + 1]]) >= Hearth - 0.05f;
                    if (!cuts && left >= Arrive) break;
                    who.At = who.Way[who.Leg];
                    who.Leg++;
                }

                var point = who.Way[who.Leg];
                var next = _nodes[point];
                if (!Shut(who, here, next))
                {
                    who.WaitingSince = -1f;
                    // Only its own place is somewhere to stop: any other point of the way is walked through.
                    return new EnemyBrain.Step { To = next, Within = point == goal ? within : 0.05f };
                }
            }

            // The other is in the way: it stands and looks again in a moment.
            if (who.WaitingSince < 0f) who.WaitingSince = Time.time;
            who.PlanAt = Mathf.Min(who.PlanAt, Time.time + 0.3f);
            return new EnemyBrain.Step { To = here, Within = 1f, Waits = true };
        }

        // ---------------------------------------------------------------- the day

        private int Wanted(Keeper who) => _onWatch >= 0 && _keepers[_onWatch] == who ? _watch : who.Fire;

        private void Update()
        {
            var sky = AtmosphereController.Current;
            var night = sky != null && sky.Clock.IsCreatureNight;
            if (!_known || night != _night)
            {
                _known = true;
                _night = night;
                _leaving = _next = -1;
                _onWatch = -1;
                if (!night)
                {
                    // A new day: whoever sleeps nearer the way in takes the first watch.
                    for (var i = 0; i < _keepers.Count; i++)
                        if (!_keepers[i].Gone && (_onWatch < 0 || Flat(_nodes[_keepers[i].Seat], WatchPost) < Flat(_nodes[_keepers[_onWatch].Seat], WatchPost))) _onWatch = i;
                    _shiftAt = Time.time + UnityEngine.Random.Range(ShiftFrom, ShiftTo);
                }
            }

            if (night) return;
            if (_onWatch >= 0 && _keepers[_onWatch].Gone) _onWatch = -1;
            foreach (var keeper in _keepers)
            {
                // With somebody to fight, the watch waits.
                if (keeper.Gone || !keeper.Brain.IsAware) continue;
                _shiftAt = Mathf.Max(_shiftAt, Time.time + 12f);
                return;
            }

            if (_next >= 0)
            {
                // The one that came off watch is back by the fire, or is taking too long: now the other goes.
                var old = _leaving >= 0 ? _keepers[_leaving] : null;
                if (old != null && !old.Gone && Flat(old.Brain.transform.position, _nodes[old.Fire]) > Arrive + 0.1f && Time.time < _handoverAt) return;
                _onWatch = _keepers[_next].Gone ? -1 : _next;
                _leaving = _next = -1;
                _shiftAt = Time.time + UnityEngine.Random.Range(ShiftFrom, ShiftTo);
                return;
            }

            if (Time.time >= _shiftAt) Relieve();
        }

        /// <summary>The watch changes now: whoever kept it goes to the fire, and then the other takes its place.</summary>
        internal void Relieve()
        {
            if (_night || _next >= 0) return;
            var other = -1;
            for (var i = 0; i < _keepers.Count; i++)
                if (i != _onWatch && !_keepers[i].Gone) other = i;
            _shiftAt = Time.time + UnityEngine.Random.Range(ShiftFrom, ShiftTo);
            if (other < 0)
            {
                // Alone, it goes from one place to the other by itself.
                var alone = -1;
                for (var i = 0; i < _keepers.Count; i++)
                    if (!_keepers[i].Gone) alone = i;
                _onWatch = _onWatch >= 0 ? -1 : alone;
                return;
            }

            if (_onWatch < 0)
            {
                _onWatch = other;
                return;
            }

            _leaving = _onWatch;
            _next = other;
            _onWatch = -1;
            _handoverAt = Time.time + Handover;
        }

        /// <summary>Day breaks: one of the two gets up at once and the other stays down a little longer.</summary>
        private float LieIn(Keeper who)
        {
            if (Time.time - _dawnAt > 30f)
            {
                _dawnAt = Time.time;
                _firstUp = UnityEngine.Random.value < 0.5f ? 0 : _keepers.Count - 1;
                if (_keepers[_firstUp].Gone || !_keepers[_firstUp].Brain.IsSleeping) _firstUp = _keepers.IndexOf(who);
            }

            return _keepers.IndexOf(who) == _firstUp ? 0f : UnityEngine.Random.Range(LieInFrom, LieInTo);
        }

        // ---------------------------------------------------------------- the fire

        /// <summary>The fire is this one's to keep now: it stands at its place, turned to it, and is not about to be sent to the watch.</summary>
        internal bool Tends(TrollActor actor)
        {
            var who = Of(actor);
            if (who == null || who.Gone || _night || who.Goal != who.Fire || Wanted(who) != who.Fire || _next >= 0 && _keepers[_next] == who) return false;
            var body = who.Brain.transform;
            var to = _fire - body.position;
            to.y = 0f;
            return Flat(body.position, _nodes[who.Fire]) <= ByFire + 0.05f && Vector3.Angle(body.forward, to) < 10f;
        }

        /// <summary>The point of a club goes into the embers here, or is blown on: sparks fly from it.</summary>
        internal void Stir(Vector3 at, int sparks, Vector3 blown = default)
        {
            Stirred++;
            if (Embers == null) return;
            for (var i = 0; i < sparks; i++)
            {
                var off = UnityEngine.Random.insideUnitSphere;
                Embers.Emit(new ParticleSystem.EmitParams
                {
                    applyShapeToPosition = false, position = at + off * 0.11f,
                    velocity = new Vector3(off.x * 0.9f, UnityEngine.Random.Range(1.0f, 2.5f), off.z * 0.9f) + blown,
                    startColor = new Color(1f, UnityEngine.Random.Range(0.42f, 0.66f), 0.14f, 1f), startSize = UnityEngine.Random.Range(0.020f, 0.044f), startLifetime = UnityEngine.Random.Range(0.6f, 1.3f)
                }, 1);
            }
        }

        // ---------------------------------------------------------------- never the two at once

        /// <summary>How long this one takes to react to the alarm of the other.</summary>
        private float Reaction(Keeper who, EnemyBrain caller)
        {
            if (!who.Brain.IsSleeping) return UnityEngine.Random.Range(ReactFrom, ReactTo);
            // Asleep, it is the roar that wakes it (the body of whoever roars says when); a fight without one, the noise of it.
            var other = Of(caller);
            return other != null && other.Actor != null && other.Actor.WillRoar ? Unheard : UnityEngine.Random.Range(NoiseFrom, NoiseTo);
        }

        /// <summary>One of them begins its roar: the other, if it still knows nothing, hears it when the mouth opens.</summary>
        internal void Roared(TrollActor actor)
        {
            foreach (var keeper in _keepers)
                if (keeper.Actor != actor && !keeper.Gone) keeper.Brain.Alert(TrollActor.RoarAt + UnityEngine.Random.Range(RoarLagFrom, RoarLagTo));
        }

        /// <summary>One of them goes down in a fight: the other, if it is in it too, roars at whoever did it.</summary>
        internal void Fell(TrollActor actor)
        {
            foreach (var keeper in _keepers)
                if (keeper.Actor != actor && keeper.Actor != null && !keeper.Gone) keeper.Actor.Rage();
        }

        /// <summary>The other did not begin the same motion less than <paramref name="apart"/> seconds ago.</summary>
        internal bool MayBegin(TrollActor actor, TrollActor.Motion motion, float apart)
        {
            foreach (var keeper in _keepers)
                if (keeper.Actor != actor && keeper.Actor != null && !keeper.Gone && Time.time - keeper.Actor.BeganAt(motion) < apart) return false;
            return true;
        }

        /// <summary>Whether this one may begin to sit down now: the first to be ready does, and the other only a while after it.</summary>
        internal bool MaySit(TrollActor actor)
        {
            var first = true;
            foreach (var keeper in _keepers)
            {
                if (keeper.Actor == actor || keeper.Actor == null || keeper.Gone || keeper.Actor.SatAt < 0f) continue;
                first = false;
                if (Time.time < keeper.Actor.SatAt + _sitGap) return false;
            }

            if (first) _sitGap = UnityEngine.Random.Range(SitGapFrom, SitGapTo);
            return true;
        }
    }
}
