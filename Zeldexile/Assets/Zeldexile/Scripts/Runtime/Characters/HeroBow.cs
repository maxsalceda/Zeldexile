using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Player;
using Zeldexile.World;

namespace Zeldexile.Characters
{
    /// <summary>Recurved bow. He carries none: it takes shape out of light in the left hand when he aims, and goes back into it
    /// there when he is done. It flexes with the two wrists after the final skeletal pose has been applied.</summary>
    [DefaultExecutionOrder(1180)]
    public sealed class HeroBow : MonoBehaviour
    {
        private static readonly Color Yew = new Color32(94, 46, 31, 12);
        private static readonly Color Heartwood = new Color32(162, 87, 43, 15);
        private static readonly Color Binding = new Color32(49, 32, 36, 10);
        private static readonly Color Teal = new Color32(21, 158, 155, 164);
        private static readonly Color Brass = new Color32(242, 174, 74, 255);
        private static readonly Color Cord = new Color32(249, 211, 150, 14);
        private const float Brace = 0.165f;
        private const float FullDraw = 0.72f;

        private static Mesh _rest;
        private static Vector3[] _braced, _drawn;
        private CharacterRig _rig;
        private PlayerCombat _combat;
        private MeshRenderer _display;
        private Mesh _dynamic;
        private Vector3[] _points;
        private float _lastShot = -10f;
        private float _weight;
        private Transform _arrow;
        private float _loosed;
        private static HeroBow _shooter;
        private static float _shotAt = -10f;
        /// <summary>How far the bow is made: 0 there is none, 1 it is whole. HeroPresenter moves it.</summary>
        public float Reach { get; set; } = 1f;
        /// <summary>He wants it in his hand; false while it goes.</summary>
        internal bool Called { get; set; } = true;
        /// <summary>The light is out and the bow is drawn like all he carries.</summary>
        internal bool Settled => _display != null && _display.sharedMaterial == TravelGear.Inked;
        internal BowMagic Magic { get; private set; }

        /// <summary>Seconds it takes to come, to go, and to go when the hand is needed for something else.</summary>
        internal const float Comes = 0.23f, Goes = 0.30f, Flees = 0.13f;
        // Places along the making (BowMagic.shader): the limbs up to here, then the cord from the tips to its middle, and the arrow with it.
        private const float LimbsMade = 0.62f, ArrowFrom = 0.55f, PastWhole = 1.36f;
        private const float Afterglow = 0.4f;
        private static readonly int FormId = Shader.PropertyToID("_Form"), HeatId = Shader.PropertyToID("_Heat");
        private static Vector2[] _places;
        private Material _light;
        private MeshRenderer _arrowDisplay;
        private Mesh _arrowMesh;
        private float _heat, _made, _owed;
        private bool _was;

        /// <summary>Shared, braced bow for equipment on the ground and other hands.</summary>
        internal static Mesh RestMesh()
        {
            if (_rest == null)
            {
                var shape = new Bowyer();
                _rest = shape.Finish();
                _braced = shape.Braced.ToArray();
                _drawn = shape.Drawn.ToArray();
                _places = shape.Places.ToArray();
            }
            return _rest;
        }

        /// <summary>The two ends of the flex, vertex by vertex, for a bow in other hands.</summary>
        internal static (Vector3[] braced, Vector3[] drawn) Flex()
        {
            RestMesh();
            return (_braced, _drawn);
        }

        /// <summary>The bow of the left hand, in place of the model's own.</summary>
        public static List<Renderer> Fit(CharacterRig rig, List<Renderer> originals)
        {
            if (rig == null || rig.WristL == null) return originals;
            Discard(originals);
            var rest = RestMesh();
            var socket = TravelGear.Piece("Pulso E~Arco@wood", rig.WristL, Vector3.zero, Quaternion.identity, true);
            var display = socket.GetComponent<MeshRenderer>();
            display.enabled = false;
            var bow = socket.gameObject.AddComponent<HeroBow>();
            var arrow = TravelGear.Piece("Flecha", socket.transform, Vector3.zero, Quaternion.identity, true);
            bow._arrowMesh = Instantiate(TravelGear.Arrow());
            var shaft = bow._arrowMesh.vertices;
            var length = bow._arrowMesh.bounds.max.z;
            var places = new Vector2[shaft.Length];
            for (var i = 0; i < places.Length; i++) places[i].x = Mathf.Lerp(ArrowFrom, 1f, shaft[i].z / length);
            bow._arrowMesh.uv = places;
            arrow.sharedMesh = bow._arrowMesh;
            bow._arrow = arrow.transform;
            bow._arrowDisplay = arrow.GetComponent<MeshRenderer>();
            bow._arrow.gameObject.SetActive(false);
            bow._rig = rig;
            bow._display = display;
            bow._points = new Vector3[_braced.Length];
            bow._dynamic = Instantiate(rest);
            bow._dynamic.uv = _places;
            bow._dynamic.MarkDynamic();
            socket.sharedMesh = bow._dynamic;
            bow._light = new Material(Shader.Find("Zeldexile/BowMagic")) { name = "Arco em luz" };
            bow.Magic = BowMagic.Create(socket.transform);
            bow._combat = rig.GetComponentInParent<PlayerCombat>();
            if (bow._combat != null) bow._combat.Acted += bow.OnAction;
            return new List<Renderer> { display };
        }

        /// <summary>The model's own bows, in the hand and on the back, are never seen.</summary>
        internal static void Discard(List<Renderer> originals)
        {
            if (originals == null) return;
            foreach (var part in originals)
                if (part != null) part.enabled = false;
        }

        // Preserve the physical projectile and its hit point. The fletching trails
        // the tip, with a short streak so the shaft remains legible across frames.
        public static void Flight(Transform projectile)
        {
            projectile.localScale = Vector3.one;
            projectile.GetComponent<Renderer>().enabled = false;
            var arrow = Fletch(projectile);
            arrow.GetComponent<MeshRenderer>().sharedMaterial = TravelGear.Inked;
            // The shot is cast from the hero's axis; the arrow anyone sees leaves the string and joins it on the way.
            if (_shooter != null && _shotAt == Time.time)
                ArrowFlight.Follow(arrow, projectile, _shooter.transform, BowPose.Shelf + Vector3.back * _shooter._loosed);
        }

        /// <summary>The shaft behind a flying point, with its short streak.</summary>
        internal static Transform Fletch(Transform projectile)
        {
            var arrow = TravelGear.Piece("Flecha em voo", projectile, Vector3.back * 0.80f, Quaternion.identity);
            arrow.sharedMesh = TravelGear.Arrow();
            var streak = arrow.gameObject.AddComponent<TrailRenderer>();
            streak.sharedMaterial = Palette.Glow(Color.white);
            streak.startColor = new Color(1f, 0.92f, 0.71f, 0.79f);
            streak.endColor = new Color(1f, 0.82f, 0.56f, 0f);
            streak.startWidth = 0.025f;
            streak.endWidth = 0.003f;
            streak.time = 0.055f;
            streak.minVertexDistance = 0.04f;
            streak.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            streak.receiveShadows = false;
            return arrow.transform;
        }

        private void OnAction(ActionKind kind)
        {
            if (kind != ActionKind.Shoot) return;
            _lastShot = _shotAt = Time.time;
            _loosed = Mathf.Lerp(Brace, FullDraw, _weight);
            _shooter = _display.enabled ? this : null;
            // An arrow shot before the bow was whole leaves a whole bow.
            if (Reach > 0f) Reach = 1f;
        }

        private void OnDestroy()
        {
            if (_combat != null) _combat.Acted -= OnAction;
            if (_dynamic != null) Destroy(_dynamic);
            if (_arrowMesh != null) Destroy(_arrowMesh);
            if (_light != null) Destroy(_light);
            if (Magic != null) Destroy(Magic.gameObject);
        }

        private void LateUpdate()
        {
            if (!_display.enabled)
            {
                _weight = _heat = _made = 0f;
                _was = false;
                if (_arrow.gameObject.activeSelf) _arrow.gameObject.SetActive(false);
                Magic.Draw(transform, !_display.forceRenderingOff, Time.deltaTime);
                return;
            }
            var body = _rig.transform;
            var grip = _rig.WristL.TransformPoint(_rig.BowGrip);
            var camera = _combat != null && _combat.Motor != null ? _combat.Motor.CameraRig : null;
            var pitch = camera != null ? Mathf.Clamp(camera.Pitch, BowPose.Highest, BowPose.Lowest) : 0f;
            var bow = body.rotation * Quaternion.Euler(pitch, 0f, 0f);
            var sight = bow * Vector3.forward;
            var shelf = grip + bow * BowPose.Shelf;
            var depth = _rig.WristR != null ? Vector3.Dot(shelf - _rig.WristR.TransformPoint(_rig.BowHook), sight) : Brace;
            // The fist holds it on the way up and down; once both hands are at it, the line of sight has it.
            var align = Mathf.InverseLerp(0.06f, 0.31f, depth);
            var held = _rig.WristL.rotation * Quaternion.Inverse(_rig.BowHand);
            var orientation = Quaternion.Slerp(held, bow, align);
            transform.SetPositionAndRotation(grip, orientation);
            var elapsed = Time.time - _lastShot;
            var reload = Mathf.SmoothStep(0f, 1f, (elapsed - 0.07f) / 0.18f);
            var target = Called ? Mathf.InverseLerp(Brace, FullDraw, depth) * align * reload : 0f;
            // The cord is born in the fingers that pull it, and leaves them as they open.
            _weight = Called && Reach < 1f && elapsed > 0.3f ? target
                : Mathf.MoveTowards(_weight, target, Time.deltaTime * (elapsed < 0.08f ? 24f : Called ? 6f : 9f));
            for (var i = 0; i < _points.Length; i++)
                _points[i] = Vector3.LerpUnclamped(_braced[i], _drawn[i], _weight);
            // One that he never shot goes with the bow.
            bool loaded = _combat != null && _combat.Character.Arrows > 0 &&
                (Called ? reload > 0.75f && (Reach < 1f || align > 0.4f) : _arrow.gameObject.activeSelf);
            if (_arrow.gameObject.activeSelf != loaded) _arrow.gameObject.SetActive(loaded);
            _arrow.localPosition = BowPose.Shelf + Vector3.back * Mathf.Lerp(Brace, FullDraw, _weight);
            _dynamic.vertices = _points;
            _dynamic.RecalculateNormals();
            _dynamic.RecalculateBounds();
            Shine(Time.deltaTime);
        }

        /// <summary>The making and the unmaking: how far the light has gone along the bow, and the slivers it gathers and lets go.</summary>
        private void Shine(float dt)
        {
            var made = Reach * PastWhole;
            var magical = Reach < 1f;
            _heat = magical ? Mathf.MoveTowards(_heat, 1f, dt * 9f) : Mathf.MoveTowards(_heat, 0f, dt / Afterglow);
            var skin = magical || _heat > 0f ? _light : TravelGear.Inked;
            if (_display.sharedMaterial != skin) _display.sharedMaterial = _arrowDisplay.sharedMaterial = skin;
            if (skin == _light)
            {
                _light.SetFloat(FormId, made);
                _light.SetFloat(HeatId, _heat);
            }

            if (Called && !_was)
            {
                // Called, or called back on its way out: what is still to be made draws the light in.
                for (var i = 0; i < 12; i++)
                {
                    var at = Mathf.Lerp(made, 1f, (i + 0.5f) / 12f);
                    if (PointAt(at, out var p)) Magic.Gather(p, Mathf.Max(0.09f, (at * 0.92f + 0.08f - made) / PastWhole * Comes));
                }
            }
            else if (!Called && made < _made)
            {
                _owed += (Mathf.Min(_made, 1f) - Mathf.Min(made, 1f)) * 18f;
                while (_owed >= 1f)
                {
                    _owed -= 1f;
                    if (!PointAt(BowMagic.Between(made, Mathf.Min(1f, _made)), out var p)) continue;
                    var body = _combat != null && _combat.Motor != null ? _combat.Motor.Velocity : Vector3.zero;
                    Magic.Release(transform.TransformPoint(p), body * 0.6f + BowMagic.Around() * BowMagic.Between(0.1f, 0.5f));
                }
            }

            _was = Called;
            _made = made;
            Magic.Draw(transform, !_display.forceRenderingOff, dt);
        }

        /// <summary>A point of the bow as it stands now, near a place along the making.</summary>
        private bool PointAt(float place, out Vector3 point)
        {
            point = Vector3.zero;
            var near = float.MaxValue;
            for (var i = 0; i < 48; i++)
            {
                var k = Mathf.Min(_places.Length - 1, (int)BowMagic.Between(0f, _places.Length));
                var off = Mathf.Abs(_places[k].x - place);
                if (off >= near) continue;
                near = off;
                point = _points[k];
            }

            return near < 0.12f;
        }

        // Two synchronized profiles in millimetres. The grip and brass collars stay
        // rigid. Each nock folds toward the archer, shortening the span of the tips.
        private sealed class Bowyer
        {
            public readonly List<Vector3> Braced = new();
            public readonly List<Vector3> Drawn = new();
            /// <summary>Where each point comes along the making: the limbs from the grip to the tips, then the cord back from them.</summary>
            public readonly List<Vector2> Places = new();
            private readonly List<Color32> _colors = new();
            private readonly List<int> _faces = new();
            private readonly List<float> _lines = new();
            private float _line = 1f;

            private void Tri(int a, int b, int c)
            {
                _faces.Add(a);
                _faces.Add(b);
                _faces.Add(c);
            }

            private void Ring(int sign, float height, float depth, float width, float thick,
                Color tint, bool first = false, bool last = false, bool stringPoint = false, bool joined = true)
            {
                const int sides = 16;
                var baseIndex = Braced.Count;
                var t = Mathf.Clamp01((height - 130f) / 410f);
                var flex = t * t;
                var point = new Vector3(0, sign * height, depth);
                var pull = point + new Vector3(0, -sign * flex * 135f, -flex * 197f);
                if (stringPoint)
                {
                    point = (BowPose.Shelf + Vector3.back * Brace) * 1000f;
                    pull = (BowPose.Shelf + Vector3.back * FullDraw) * 1000f;
                }
                for (int j = 0; j < sides; j++)
                {
                    var angle = j * (Mathf.PI * 2f / sides);
                    var section = new Vector3(Mathf.Cos(angle) * width, 0, -sign * Mathf.Sin(angle) * thick);
                    Braced.Add((point + section) * 0.001f);
                    Drawn.Add((pull + section) * 0.001f);
                    _colors.Add(tint == Yew && (j == 0 || j == sides / 2) ? Heartwood : tint);
                    _lines.Add(_line);
                    Places.Add(new Vector2(_line > 0f ? height / 567f * LimbsMade : Mathf.Lerp(1f, LimbsMade - 0.06f, height / 540f), 0f));
                    if (first || !joined) continue;
                    var a = baseIndex + j;
                    var b = baseIndex + (j + 1) % sides;
                    Tri(a - sides, b - sides, a);
                    Tri(a, b - sides, b);
                }
                if (!first && !last) return;
                for (int j = 1; j < sides - 1; j++)
                {
                    if (first) Tri(baseIndex, baseIndex + j + 1, baseIndex + j);
                    else Tri(baseIndex, baseIndex + j, baseIndex + j + 1);
                }
            }

            // The limb as cut: height, depth, half width, half thickness and what covers it from there on.
            private static readonly (float h, float d, float w, float t, Color tint)[] Profile =
            {
                // Wrapped grip, swept shoulders with an enamel inlay and gold ferrules.
                (66, 0, 16, 18, Brass), (73, 0, 18, 21, Brass), (76, 0, 17, 20, Binding), (92, 4, 17, 22, Yew),
                (116, 10, 18, 25, Brass), (122, 11, 18, 25, Brass), (125, 11, 17, 23, Teal), (158, 12, 16, 20, Teal),
                (162, 12, 17, 21, Brass), (167, 11, 17, 21, Brass), (174, 10, 15.5f, 18, Yew), (211, 1, 15, 15, Yew),
                (252, -14, 14, 13, Yew), (295, -37, 13, 12, Yew), (336, -66, 12, 11, Yew), (379, -103, 11, 10, Yew),
                (410, -129, 11, 10, Brass), (415, -133, 12, 11, Brass), (423, -140, 12, 11, Teal), (455, -161, 11, 10, Teal),
                (461, -164, 11, 10, Brass), (466, -166, 11, 10, Brass), (490, -172, 10, 9, Yew), (511, -172, 9, 9, Yew),
                (529, -168, 9, 8, Binding), (537, -166, 10, 10, Brass), (543, -164, 10, 10, Brass), (558, -156, 6, 7, Teal),
                (567, -149, 2, 3, Brass),
            };

            private void Limb(int s)
            {
                _line = 1f;
                Ring(s, 0, 0, 14, 17, Binding, true);
                for (var i = 1; i < 19; i++)
                    Ring(s, i * 3.5f, 0, i % 4 == 0 ? 13.6f : 15f, 17, i % 4 == 0 ? Binding : Yew);
                var tint = Yew;
                for (var i = 0; i < Profile.Length; i++)
                {
                    var b = Profile[i];
                    if (i > 0)
                    {
                        // A smooth sweep between the cuts; the short steps of a ferrule stay straight.
                        var a = Profile[i - 1];
                        var span = b.h - a.h;
                        var steps = Mathf.CeilToInt(span / 11f);
                        var leave = Slope(Mathf.Max(0, i - 2), i) * span;
                        var arrive = Slope(i - 1, Mathf.Min(Profile.Length - 1, i + 1)) * span;
                        for (var k = 1; k < steps; k++)
                        {
                            float t = k / (float)steps, t2 = t * t, t3 = t2 * t;
                            var depth = a.d * (2f * t3 - 3f * t2 + 1f) + leave * (t3 - 2f * t2 + t) + b.d * (3f * t2 - 2f * t3) + arrive * (t3 - t2);
                            var ease = t2 * (3f - 2f * t);
                            Ring(s, Mathf.Lerp(a.h, b.h, t), depth, Mathf.Lerp(a.w, b.w, ease), Mathf.Lerp(a.t, b.t, ease), tint);
                        }
                    }

                    // The covering ends in a clean edge: the section twice, once in each colour.
                    if (b.tint != tint)
                    {
                        Ring(s, b.h, b.d, b.w, b.t, tint);
                        Ring(s, b.h, b.d, b.w, b.t, b.tint, joined: false);
                        tint = b.tint;
                    }
                    else Ring(s, b.h, b.d, b.w, b.t, tint, last: i == Profile.Length - 1);
                }

                // The same tip deformation drives both the cord and the limb.
                _line = 0f;
                Ring(s, 0, -Brace * 1000, 1.7f, 1.7f, Cord, first: true, stringPoint: true);
                Ring(s, 540, -Brace * 1000, 1.7f, 1.7f, Cord, last: true);
            }

            private static float Slope(int a, int b) => (Profile[b].d - Profile[a].d) / (Profile[b].h - Profile[a].h);

            public Mesh Finish()
            {
                Limb(-1);
                Limb(1);
                var mesh = new Mesh { name = "Arco de teixo e esmalte" };
                mesh.SetVertices(Braced);
                mesh.SetColors(_colors);
                mesh.SetTriangles(_faces, 0);
                mesh.RecalculateNormals();
                mesh.tangents = TravelGear.Hull(Braced, _faces, _lines);
                return mesh;
            }
        }
    }
}
