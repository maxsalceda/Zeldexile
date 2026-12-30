using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Zeldexile.World.Region;

namespace Zeldexile.Characters
{
    /// <summary>The body of an animal that fights nobody: model, clips mixed in one Playables graph, and a neck that turns to what it
    /// looks at. Whoever owns it says each frame how much it wants of each clip. Models of Tools/Curral.</summary>
    [DefaultExecutionOrder(40)]
    internal sealed class TameAnimal : MonoBehaviour
    {
        private static readonly int SkinTint = Shader.PropertyToID("_SkinTint");
        private const float Seen = 85f;

        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private AnimationClipPlayable[] _inputs;
        private AnimationClip[] _clips;
        private float[] _goal, _weights, _times;
        // From the withers to the head: two bones and the head in a cow, four and the head in the horse.
        private Transform[] _neck;
        private readonly Transform[] _ears = new Transform[2];
        private Material _skin;
        private float _look, _lookGoal;
        // The long neck: what each bone turns, the speed of the head, and what the ears do.
        private float[] _turns;
        private float _spin, _ear, _earGoal, _heed;
        private Vector3 _nose;
        private bool _watches, _listens;

        internal Transform Head => _neck[_neck.Length - 1];
        internal Transform Model { get; private set; }
        /// <summary>Drawn near enough to be worth a pose.</summary>
        internal bool Awake { get; private set; } = true;
        /// <summary>Seconds for one weight to give way to another.</summary>
        internal float Fade = 0.5f;
        /// <summary>Weights that set off and arrive gently and take Fade seconds, no more: for clips that begin in the pose the last one ends in.</summary>
        internal bool Eased;

        internal static TameAnimal Stand(string model, string[] files, GameObject go)
        {
            var prefab = Resources.Load<GameObject>("Models/Skinned/" + model);
            if (prefab == null) { Debug.LogError($"Falta o modelo {model} (Tools/Curral/refaz.sh)."); return null; }
            var body = Instantiate(prefab, go.transform, false).transform;
            body.name = model;
            var animal = go.AddComponent<TameAnimal>();
            return animal.Setup(model, files, body) ? animal : null;
        }

        private bool Setup(string model, string[] files, Transform body)
        {
            Model = body;
            _skin = RegionAssets.Own(gameObject, new Material(Shader.Find("Zeldexile/Goblin")) { name = model, mainTexture = Resources.Load<Texture2D>("Models/Skinned/" + model + "_cor") });
            Renderer near = null, far = null;
            foreach (var r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                r.sharedMaterial = _skin;
                var box = r.localBounds;
                box.Expand(box.size.magnitude * 0.4f);
                r.localBounds = box;
                if (r.name.EndsWith("_lod")) far = r; else near = r;
            }
            if (near != null && far != null)
            {
                var lod = body.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.13f, new[] { near }), new LOD(0.006f, new[] { far }) });
                lod.RecalculateBounds();
            }
            var neck = new List<Transform>();
            Transform head = null;
            foreach (var t in body.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("pescoco")) neck.Add(t);
                else if (t.name == "cabeca") head = t;
                else if (t.name == "orelhaE") _ears[0] = t;
                else if (t.name == "orelhaD") _ears[1] = t;
            }
            neck.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            neck.Add(head);
            _neck = neck.ToArray();
            _turns = new float[_neck.Length];
            // The model stands looking ahead: from here on, this is where the nose points.
            if (head != null) _nose = Quaternion.Inverse(head.rotation) * transform.forward;

            var rig = body.Find(model + "_rig");
            if (rig == null || near == null || head == null || _neck.Length < 3) { Debug.LogError($"{model}: faltam a malha ou os ossos."); return false; }
            if (body.TryGetComponent<Animator>(out var imported)) DestroyImmediate(imported);
            var animator = rig.gameObject.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _graph = PlayableGraph.Create(model);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            _mixer = AnimationMixerPlayable.Create(_graph, files.Length);
            _clips = new AnimationClip[files.Length];
            _inputs = new AnimationClipPlayable[files.Length];
            _goal = new float[files.Length];
            _weights = new float[files.Length];
            _times = new float[files.Length];
            for (var i = 0; i < files.Length; i++)
            {
                foreach (var clip in Resources.LoadAll<AnimationClip>($"Models/Skinned/Animacoes/{model}_{files[i]}"))
                    if (!clip.name.StartsWith("__preview")) _clips[i] = clip;
                if (_clips[i] == null) { Debug.LogError($"{model}: clipe ausente {files[i]}."); return false; }
                _inputs[i] = AnimationClipPlayable.Create(_graph, _clips[i]);
                _inputs[i].SetApplyFootIK(false);
                _inputs[i].SetSpeed(0);
                _graph.Connect(_inputs[i], 0, _mixer, i);
            }
            AnimationPlayableOutput.Create(_graph, "Corpo", animator).SetSourcePlayable(_mixer);
            _graph.Play();
            return true;
        }

        private void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }

        /// <summary>The colour of the part of the coat that takes one (a: how much).</summary>
        internal void Dye(Color coat) => _skin.SetColor(SkinTint, coat);

        internal float Length(int clip) => _clips[clip].length;
        internal float Weight(int clip) => _weights[clip];

        internal void Rest() => Array.Clear(_goal, 0, _goal.Length);
        internal void Want(int clip, float weight) => _goal[clip] = weight;
        /// <summary>At this instant of a clip (s).</summary>
        internal void At(int clip, float seconds) => _times[clip] = Mathf.Clamp(seconds, 0f, _clips[clip].length - 0.0005f);
        internal void Loop(int clip, float seconds) => _times[clip] = Mathf.Repeat(_times[clip] + seconds, _clips[clip].length);
        /// <summary>Shows what is wanted now, without going through what was.</summary>
        internal void Snap() => Array.Copy(_goal, _weights, _goal.Length);

        /// <summary>Degrees the head turns, to its right.</summary>
        internal void Look(float yaw) => _lookGoal = yaw;

        /// <summary>For a long neck: the head goes to look there (degrees to its right, whatever the clip does with it) and the neck comes after,
        /// down to the withers. The ears turn to a sound before it, and also when the head does not go.</summary>
        internal void Attend(bool watches, float gaze, bool listens, float sound)
        {
            _watches = watches;
            _listens = listens;
            _lookGoal = gaze;
            _earGoal = sound;
        }

        /// <summary>Degrees from the front of the body to a point.</summary>
        internal float Bearing(Vector3 point)
        {
            var local = transform.InverseTransformPoint(point);
            return Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
        }

        /// <summary>After the owner has said what it wants.</summary>
        internal void Show(float dt, Transform eye)
        {
            Awake = eye == null || (eye.position - transform.position).sqrMagnitude < Seen * Seen;
            if (Awake != _graph.IsPlaying())
            {
                if (Awake) _graph.Play();
                else _graph.Stop();
            }
            var step = 1f - Mathf.Exp(-dt * 3.2f / Mathf.Max(0.0001f, Fade));
            var total = 0f;
            for (var i = 0; i < _weights.Length; i++)
            {
                _weights[i] = Eased ? Mathf.MoveTowards(_weights[i], _goal[i], dt / Mathf.Max(0.0001f, Fade)) : Mathf.Lerp(_weights[i], _goal[i], step);
                if (_weights[i] < 0.002f && _goal[i] <= 0f) _weights[i] = 0f;
                total += Shown(i);
            }
            if (!Awake) return;
            for (var i = 0; i < _weights.Length; i++)
            {
                _mixer.SetInputWeight(i, Shown(i) / Mathf.Max(0.0001f, total));
                _inputs[i].SetTime(_times[i]);
            }
        }

        private float Shown(int i) => Eased ? Mathf.SmoothStep(0f, 1f, _weights[i]) : _weights[i];

        private void LateUpdate()
        {
            if (!Awake) return;
            if (_neck.Length > 3) { Follow(Time.deltaTime); return; }
            _look = Mathf.Lerp(_look, _lookGoal, 1f - Mathf.Exp(-2.4f * Time.deltaTime));
            if (Mathf.Abs(_look) < 0.05f) return;
            // The turn runs up the neck.
            foreach (var bone in _neck) bone.rotation = Quaternion.AngleAxis(_look / 3f, transform.up) * bone.rotation;
        }

        // The head leads, setting off and arriving gently, and each bone below it comes later: never all of them at once.
        private void Follow(float dt)
        {
            if (dt <= 0f) return;
            var last = _neck.Length - 1;
            var up = transform.up;
            var nose = transform.InverseTransformDirection(_neck[last].rotation * _nose);
            var shown = Mathf.Atan2(nose.x, nose.z) * Mathf.Rad2Deg;
            var want = _watches ? _lookGoal - shown : 0f;
            _turns[last] = Mathf.SmoothDamp(_turns[last], want, ref _spin, _watches ? 0.26f : 0.55f, 160f, dt);
            for (var i = last - 1; i >= 0; i--) _turns[i] = Mathf.Lerp(_turns[i], _turns[i + 1], 1f - Mathf.Exp(-7.5f * dt));
            // The base turns least. Shares add up to one.
            var sum = 0f;
            for (var i = 0; i <= last; i++) sum += 1f + 0.35f * i;
            for (var i = 0; i <= last; i++) _neck[i].rotation = Quaternion.AngleAxis(_turns[i] * (1f + 0.35f * i) / sum, up) * _neck[i].rotation;

            _heed = Mathf.MoveTowards(_heed, _listens ? 1f : 0f, dt / 0.22f);
            if (_heed <= 0f) return;
            // One ear stays on the sound; the other lags and only goes half way.
            var off = Mathf.Clamp(Mathf.DeltaAngle(shown + _turns[last], _earGoal), -60f, 60f);
            _ear = Mathf.Lerp(_ear, off, 1f - Mathf.Exp(-11f * dt));
            var heed = Mathf.SmoothStep(0f, 1f, _heed);
            for (var i = 0; i < 2; i++)
            {
                if (_ears[i] == null) continue;
                var near = i == 0 ? _ear < 0f : _ear >= 0f;
                _ears[i].rotation = Quaternion.AngleAxis(_ear * heed * (near ? 0.62f : 0.30f), up) * _ears[i].rotation;
            }
        }
    }
}
