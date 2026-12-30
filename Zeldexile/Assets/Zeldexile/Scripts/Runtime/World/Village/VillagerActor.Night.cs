using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;

namespace Zeldexile.World.Village
{
    /// <summary>
    /// The end of the day of two of the first camp. The smith hangs up armour and sword and sits on the edge of the bed, in
    /// plain clothes, with whatever he thinks about; the boy climbs on top of his in pyjamas and crosses his legs. They
    /// change behind a curtain, and again in the morning.
    /// </summary>
    public sealed partial class VillagerActor
    {
        /// <summary>In the clothes of the night.</summary>
        private bool _night;
        /// <summary>From seated on the edge of the bed to seated on top of it with the legs crossed.</summary>
        private float _cross;
        private readonly float[] _spread = new float[2], _open = new float[2];
        private readonly Quaternion[] _footFrame = new Quaternion[2];

        private DressingCorner _corner;
        private bool _changes;
        private float _veil, _behind;

        private LODGroup _levels;
        private readonly SkinnedMeshRenderer[][] _outfits = { new SkinnedMeshRenderer[3], null };
        private readonly Texture2D[] _colours = new Texture2D[2];
        private Material _rackPaint;
        private Transform _rack;
        private float _girth = 1f;

        /// <summary>What belongs to the last hours before sleep and to sleep itself.</summary>
        internal static bool ByNight(Duty duty) => duty == Duty.Muse || duty == Duty.Cross || duty == Duty.Sleep;
        private bool Abiding => Goal != null && _joints != null && (Goal.Duty == Duty.Muse || Goal.Duty == Duty.Cross);
        /// <summary>Under a breastplate, with the sword on the back.</summary>
        private bool Plated => _blade != null && !_night;
        internal bool Night => _night;
        /// <summary>The curtain is around him.</summary>
        internal bool Veiled => _veil > 0.35f;
        /// <summary>On the way to the curtain or behind it.</summary>
        internal bool Changing => _veil > 0f || Goal != null && ReferenceEquals(Goal, Definition.Nook);

        // ------------------------------------------------------------------------------------------------ the clothes

        /// <summary>Reads the clothes of the night and ties them to the same bones.</summary>
        private void Wardrobe(Texture2D day)
        {
            if (Definition.Nook == null || _joints == null) return;
            // Night clothes are a second one-piece body; on a base they would be pieces, which nobody has asked for yet.
            if (_base != null) { Debug.LogError(Definition.Name + ": quem está num corpo base ainda não troca de roupa à noite (Nook)."); return; }
            const string folder = "Models/Skinned/Moradores/";
            var prefab = Resources.Load<GameObject>(folder + Definition.Body + "_noite");
            var colours = Resources.Load<Texture2D>(folder + Definition.Body + "_noite_cor");
            if (prefab == null || colours == null) { Debug.LogError("Morador sem roupa de noite: " + Definition.Body); return; }
            _colours[0] = day;
            _colours[1] = colours;
            _girth = _joints.Girth;
            foreach (var skin in _skins)
                if (skin is SkinnedMeshRenderer s) _outfits[0][Level(s.name)] = s;
            var bones = new Dictionary<string, Transform>();
            foreach (var bone in _body.GetComponentsInChildren<Transform>(true)) bones[bone.name] = bone;

            var worn = Instantiate(prefab, _body.parent, false);
            _outfits[1] = new SkinnedMeshRenderer[3];
            foreach (var skin in worn.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var own = skin.bones;
                for (var i = 0; i < own.Length; i++)
                {
                    if (own[i] != null && bones.TryGetValue(own[i].name, out var same)) { own[i] = same; continue; }
                    Debug.LogError($"Roupa de noite de {Definition.Name}: falta o osso {(own[i] != null ? own[i].name : "?")}");
                    own[i] = _hips;
                }
                skin.bones = own;
                skin.rootBone = skin.rootBone != null && bones.TryGetValue(skin.rootBone.name, out var root) ? root : _hips;
                skin.transform.SetParent(_body, false);
                skin.gameObject.layer = 2;
                skin.sharedMaterial = _paint;
                var box = skin.localBounds;
                box.Expand(box.size.magnitude * 0.7f);
                skin.localBounds = box;
                skin.enabled = false;
                _outfits[1][Level(skin.name)] = skin;
                _skins.Add(skin);
            }
            // What he takes off stays in sight by night: a piece of the same file.
            foreach (var piece in worn.GetComponentsInChildren<MeshFilter>(true))
            {
                _rackPaint = new Material(_paint) { name = Definition.Name + " (guardado)", mainTexture = colours };
                _rack = new GameObject("Guardado de " + Definition.Name) { layer = 2 }.transform;
                _rack.gameObject.AddComponent<MeshFilter>().sharedMesh = piece.sharedMesh;
                var renderer = _rack.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _rackPaint;
                _rack.gameObject.AddComponent<LODGroup>().SetLODs(new[] { new LOD(0.012f, new Renderer[] { renderer }) });
                _rack.localScale = piece.transform.lossyScale;
                _rack.localRotation = Quaternion.Inverse(worn.transform.rotation) * piece.transform.rotation;
                _rack.gameObject.SetActive(false);
                break;
            }
            foreach (var t in worn.GetComponentsInChildren<Renderer>(true)) t.enabled = false;
            Destroy(worn);
        }

        private static int Level(string name) => name.EndsWith("_lod2") ? 2 : name.EndsWith("_lod1") ? 1 : 0;

        /// <summary>The curtain, the pegs and what hangs there by night.</summary>
        internal void Hang(Spot nook, Transform root)
        {
            var smith = _blade != null;
            _corner = DressingCorner.Build(nook, smith, root);
            if (_rack == null) return;
            _rack.SetParent(_corner.transform, false);
            // The armour stands against the wall; the cap hangs from the ring.
            if (smith) _rack.localPosition = new Vector3(-0.09f, 0f, -0.38f);
            else _corner.Keep(_rack, new Vector3(0.24f, 1.50f, -0.12f));
        }

        /// <summary>Puts on the clothes of the night or of the day at once.</summary>
        internal void Dress(bool night)
        {
            if (_veil > 0f) { _veil = _behind = 0f; _corner?.Set(0f, 0f, 1f); }
            if (Definition.Nook == null || _joints == null || night == _night) return;
            _night = night;
            if (_outfits[1] == null) return;
            int now = night ? 1 : 0;
            for (var set = 0; set < 2; set++) foreach (var skin in _outfits[set]) if (skin != null) skin.enabled = set == now;
            var worn = _outfits[now];
            if (_levels != null) _levels.SetLODs(new[] { new LOD(0.105f, new Renderer[] { worn[0] }), new LOD(0.040f, new Renderer[] { worn[1] }), new LOD(0.004f, new Renderer[] { worn[2] }) });
            _near = worn[0];
            _paint.mainTexture = _colours[now];
            _face.Wear(_near);
            _joints.Girth = night ? Mathf.Lerp(1f, _girth, 0.45f) : _girth;
            if (_rack != null) _rack.gameObject.SetActive(night);
        }

        /// <summary>True while he has to be behind the curtain before anything else.</summary>
        internal bool MustChange(bool night)
        {
            _changes = _corner != null && night != _night;
            return _changes || _veil > 0f;
        }

        /// <summary>The curtain runs around him, he changes, it runs back.</summary>
        private void Change(float dt)
        {
            if (_corner == null) return;
            var here = Step == Phase.Settled && ReferenceEquals(Goal, Definition.Nook) && _listener == null;
            if (here && (_changes || _behind > 0f && _behind < 3.4f))
            {
                if (_veil < 1f) _veil = Mathf.Min(1f, _veil + dt / (_blade != null ? 1.7f : 2.4f));
                else
                {
                    _behind += dt;
                    if (_changes && _behind > 1.7f)
                    {
                        float veil = _veil, behind = _behind;
                        // Dress alone would throw the curtain open.
                        _veil = 0f;
                        Dress(!_night);
                        (_veil, _behind, _changes) = (veil, behind, false);
                    }
                }
            }
            else if (_veil > 0f)
            {
                _veil = Mathf.Max(0f, _veil - dt / (_blade != null ? 1.6f : 2.3f));
                if (_veil <= 0f) _behind = 0f;
            }
            _corner.Set(Glided(_veil), _veil >= 1f ? Mathf.Clamp01(_behind * 2f) * Mathf.Clamp01((3.4f - _behind) * 2f) : 0f, dt, _veil > 0.2f ? Limbs() : null);
        }

        private readonly Vector3[] _limbs = new Vector3[8];

        /// <summary>What may touch the curtain from inside.</summary>
        private Vector3[] Limbs()
        {
            var n = 0;
            foreach (var arm in new[] { _right, _left })
            {
                Vector3 elbow = arm.Lower.position, wrist = arm.Hand.position;
                _limbs[n++] = arm.Upper.position;
                _limbs[n++] = elbow;
                _limbs[n++] = (elbow + wrist) * 0.5f;
                _limbs[n++] = wrist + (wrist - elbow).normalized * (0.07f * _scale);
            }
            return _limbs;
        }

        // ------------------------------------------------------------------------------------------------ legs crossed

        /// <summary>
        /// One leg comes up over the edge with the knee bent, the other is tucked in behind it, and only then the first one folds in front:
        /// folded at once, the second would have to pass through it. Lying down they stretch again.
        /// </summary>
        private void Tailor()
        {
            _spread[0] = _spread[1] = 0f;
            if (_cross <= 0f) return;
            var top = _floor + _seatTop;
            // The pyjamas were cut in this very pose (Tools/Moradores/noite/cosme_noite.py), in metres of his body: the left leg behind, the right
            // one in front, each foot under the other knee and on its outer edge. Other angles crumple the cloth behind the knee.
            var down = Rise(_cross, 0.10f, 0.85f) * (1f - Rise(_abed, 0f, 0.55f));
            _hips.position += Vector3.up * ((top + 0.136f - _hips.position.y) * down);
            var middle = _hips.position;
            for (var i = 0; i < 2; i++)
            {
                float o = i == 0 ? -1f : 1f, w = i == 1 ? Rise(_cross, 0.02f, 0.42f) * (1f - Rise(_abed, 0.24f, 0.70f)) : Rise(_cross, 0.18f, 0.70f) * (1f - Rise(_abed, 0.14f, 0.60f));
                var fold = i == 1 ? Rise(_cross, 0.66f, 1f) * (1f - Rise(_abed, 0f, 0.26f)) : 1f;
                if (w <= 0f) continue;
                var behind = i == 0;
                var goal = middle + (behind ? Way(-o * 0.050f, 0f, 0.152f) : Way(-o * 0.082f, 0f, 0.279f));
                goal.y = top + (behind ? 0.021f : 0.013f);
                var turn = (behind ? Quaternion.LookRotation(Way(-o * 0.552f, -0.074f, 0.830f), Way(o * 0.372f, -0.120f, 0.920f))
                                   : Quaternion.LookRotation(Way(-o * 0.972f, -0.054f, 0.227f), Way(-o * 0.052f, -0.125f, 0.991f))) * _footFrame[i];
                if (fold < 1f)
                {
                    // The sole on the quilt, well ahead and to its own side.
                    var stands = middle + Way(o * 0.115f, 0f, 0.330f);
                    stands.y = top + _ankle + 0.016f;
                    goal = Vector3.Lerp(stands, goal, fold) + Vector3.up * (0.035f * Mathf.Sin(fold * Mathf.PI));
                    turn = Quaternion.Slerp(Quaternion.LookRotation(Way(o * 0.25f, 0.05f, 1f), Vector3.up) * _footFrame[i], turn, fold);
                }
                // Up first and then in, clear of the edge of the mattress.
                var at = Vector3.Lerp(_foot[i].position, goal, Rise(w, 0.05f, 1f));
                at.y = Mathf.Lerp(_foot[i].position.y, goal.y, Rise(w, 0f, 0.80f)) + (_abed > 0f ? 0.05f : behind ? 0.12f : 0.06f) * Mathf.Sin(Rise(w, 0.05f, 1f) * Mathf.PI);
                _open[i] = fold;
                _spread[i] = w;
                turn = Quaternion.Slerp(_foot[i].rotation, turn, w);
                // Heel and toes stay out of the quilt until the foot lies down on its edge.
                var sunk = _seatTop + 0.010f - Clear(i, at, turn);
                if (sunk > 0f) at.y += sunk * (_abed > 0f ? Rise(w, 0f, 0.3f) : Rise(w, 0.40f, 0.65f)) * (1f - Rise(Mathf.Min(w, fold), 0.65f, 1f));
                if (_abed <= 0f)
                {
                    Vector3 heel = turn * _heel[i], ball = turn * _ball[i], tip = ball + (ball - heel).normalized * (0.045f * _scale);
                    at.y += Mathf.Max(Sunk(at + heel), Mathf.Max(Sunk(at + ball), Sunk(at + tip))) * Rise(w, 0f, 0.40f) * (1f - Rise(Mathf.Min(w, fold), 0.65f, 1f));
                    at += Beside(at) * (Rise(w, 0f, 0.20f) * (1f - Rise(w, 0.70f, 0.95f)));
                }
                Fold(i, at, turn);
            }
        }

        /// <summary>
        /// Takes a foot to its place in the crossed legs. The knee goes around the line from the hip to the foot, from where the clip has it to
        /// where it lies open, and always over the top: reckoned from the old line of the leg, it came out behind the back.
        /// </summary>
        private void Fold(int i, Vector3 goal, Quaternion turn, bool keeps = false)
        {
            Transform thigh = _thigh[i], shin = _shin[i], foot = _foot[i];
            Vector3 a = thigh.position, had = shin.position - a, below = foot.position - shin.position, was = (had + below).normalized, line = goal - a;
            float o = i == 0 ? -1f : 1f, upper = had.magnitude, lower = below.magnitude;
            var reach = Mathf.Clamp(line.magnitude, Mathf.Abs(upper - lower) + 0.01f, upper + lower - 0.006f);
            line.Normalize();
            var top = Way(o * 0.15f, 1f, 0.35f);
            Vector3 wasOver = Vector3.ProjectOnPlane(top, was).normalized, over = Vector3.ProjectOnPlane(top, line).normalized, own = Vector3.ProjectOnPlane(had, was);
            var open = Vector3.ProjectOnPlane(Vector3.Lerp(Way(o * 0.30f, 1f, 0.45f), i == 0 ? Way(-0.645f, 0.47f, 0.605f) : Way(0.70f, 0.555f, 0.45f), _open[i]), line);
            var from = Vector3.SignedAngle(wasOver, own, was) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.010f, 0.045f, own.magnitude / _scale));
            var knee = Quaternion.AngleAxis(Mathf.Lerp(from, Vector3.SignedAngle(over, open, line), keeps ? 0f : _spread[i]), line) * over;
            Vector3 hinge = Vector3.Cross(line, knee), wasHinge = Vector3.Cross(was, Quaternion.AngleAxis(from, was) * wasOver);
            var cos = Mathf.Clamp((upper * upper + reach * reach - lower * lower) / (2f * upper * reach), -1f, 1f);
            var joint = (line * cos + knee * Mathf.Sqrt(1f - cos * cos)) * upper;
            // Whole frames, not the shortest turn between two directions: that one is lost when they are almost opposite.
            var calf = Quaternion.LookRotation(line * reach - joint, hinge) * Quaternion.Inverse(Quaternion.LookRotation(below, wasHinge)) * shin.rotation;
            thigh.rotation = Quaternion.LookRotation(joint, hinge) * Quaternion.Inverse(Quaternion.LookRotation(had, wasHinge)) * thigh.rotation;
            shin.rotation = calf;
            foot.rotation = turn;
            if (keeps) return;
            _crossing = true;
            Unroll(i, hinge);
            Untwist(i);
            _crossing = false;
            foot.rotation = turn;
        }

        // ------------------------------------------------------------------------------------------------ what they do there

        /// <summary>0 upright, 1 bent over the knees.</summary>
        private float _brood;
        /// <summary>While the legs are being crossed, over what the clip and the bed made of them.</summary>
        private bool _crossing;

        private void Evening(float dt)
        {
            var f = Glided(_free);
            _brood = 0f;
            if (Goal.Duty == Duty.Cross && _seated >= 1f)
            {
                // He cannot keep still: rocks from side to side, bends to the feet, and sleep comes in a yawn.
                var t = Mathf.Repeat(_act, 19f);
                var yawn = Yawn(t) * f;
                _brisk = 0.42f;
                _bear.Lean = f * (9f + 5f * Mathf.Sin(_act * 0.53f)) * (1f - 0.8f * yawn);
                _bear.Tilt = f * 4.2f * Mathf.Sin(_act * 1.35f) * (0.35f + 0.65f * Mathf.Clamp01(Mathf.Sin(_act * 0.21f) * 2f)) * (1f - yawn);
                _bear.Air = 1.1f * Span(t, 12.4f, 13.7f, 13.9f, 15.4f) * f;
                _mouth = new Mouthing { Open = 0.92f * yawn, Squint = 0.95f * Span(t, 12.9f, 13.6f, 14.8f, 15.5f) * f, Chin = 9f * yawn, Smile = 0.35f * Span(t, 15.6f, 16.4f, 17.5f, 18.6f) * f };
            }
            else if (Goal.Duty == Duty.Muse && _seated >= 1f)
            {
                // Long looks at the floor between the feet; then a deep breath, the back comes up and the eyes go far.
                var t = Mathf.Repeat(_act, 27f);
                _brood = f * (1f - Span(t, 17f, 19.2f, 23.8f, 26.2f));
                _brisk = 0.60f;
                _bear.Lean = 28f * _brood + 2.6f * Mathf.Sin(_act * 0.37f) * _brood;
                _bear.Tilt = 2.8f * Mathf.Sin(_act * 0.29f) * _brood;
                _bear.Air = (1.5f * Span(t, 17.2f, 19.0f, 19.3f, 21.6f) + 0.7f * Span(t, 7.5f, 8.7f, 8.9f, 10.6f)) * f;
                _work = _brood > 0.5f ? Here(0.05f + 0.10f * Mathf.Sin(_act * 0.19f), 0f, 0.98f) : _head.position + Way(-0.55f, 0.10f, 1f) * 6f;
            }
        }

        private static float Yawn(float t) => Span(t, 12.6f, 13.7f, 14.7f, 15.6f);

        /// <summary>Where the hands of somebody in the clothes of the night go once they are seated.</summary>
        private void Resting(Arm arm, ref Vector3 at, ref Quaternion turn, ref Vector3 pole)
        {
            var i = arm == _right ? 1 : 0;
            var o = i == 1 ? 1f : -1f;
            if (_cross > 0f)
            {
                // On the thigh, just before the knee; one of them covers the yawn.
                var k = Rise(_cross, 0.74f, 1f);
                var lies = i == 0 ? Turned(Way(0.749f, -0.029f, -0.074f), Way(0.072f, -0.477f, 0.918f)) : Turned(Way(-1.192f, 0.234f, -0.285f), Way(-0.338f, -0.443f, 1.050f));
                var wrist = _shin[i].position + (i == 0 ? Way(0.031f, 0.076f, -0.057f) : Way(-0.014f, 0.084f, -0.051f));
                at = Vector3.Lerp(at, wrist + lies * Quaternion.Inverse(arm.Hold) * arm.Fist, k) + Vector3.up * (0.05f * Mathf.Sin(k * Mathf.PI));
                turn = Quaternion.Slerp(turn, lies, k);
                pole = Vector3.Lerp(pole, Way(o, -0.90f, -0.50f), k);
                if (o < 0f || Goal.Duty != Duty.Cross || _listener != null) return;
                var t = Mathf.Repeat(_act, 19f);
                var up = Span(t, 12.2f, 13.3f, 15.2f, 16.6f) * Glided(_free);
                if (up <= 0f) return;
                var face = Facing;
                at = Vector3.Lerp(at, Lips + face * new Vector3(0.004f, -0.010f, 0.040f), up) + Way(0.05f, 0f, 0.05f) * Mathf.Sin(up * Mathf.PI);
                turn = Quaternion.Slerp(turn, Turned(face * new Vector3(0.10f, 0.96f, -0.10f), face * new Vector3(-0.96f, 0.16f, -0.10f)), up);
                pole = Vector3.Lerp(pole, Way(0.75f, -0.9f, 0.1f), up);
                return;
            }
            if (_brood <= 0f) return;
            // The forearms on the thighs, the hands loose one in the other between the knees; a thumb goes over the knuckles.
            var knees = (_shin[0].position + _shin[1].position) * 0.5f;
            var joined = knees + Way(o * 0.030f, 0.030f, 0.015f + (o > 0f ? 0.012f : -0.012f)) * _scale + Way(0f, 0.004f * Mathf.Sin(_act * 1.7f) * o, 0f);
            at = Vector3.Lerp(at, joined, _brood) + Vector3.up * (0.05f * Mathf.Sin(_brood * Mathf.PI));
            turn = Quaternion.Slerp(turn, Turned(Way(-o * 0.30f, 0.90f, 0.30f), Way(-o * 0.62f, -0.42f, 0.66f)), _brood);
            pole = Vector3.Lerp(pole, Way(o * 1f, -0.25f, -0.20f), _brood);
        }
    }
}
