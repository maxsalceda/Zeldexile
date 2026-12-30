using UnityEngine;
using Zeldexile.Player;

namespace Zeldexile.Characters
{
    /// <summary>Facial acting of the hero. The jaw has its own deformation (a shape or a bone), while the eyelids,
    /// brows, irises and lips are drawn by the face's shader (HeroExpression.cginc, KayaFace.cginc).</summary>
    [DefaultExecutionOrder(1210)]
    public sealed class HeroExpression : MonoBehaviour
    {
        private static readonly int Face = Shader.PropertyToID("_ZxFace");
        private static readonly int Acting = Shader.PropertyToID("_ZxActing");
        private static readonly int Flash = Shader.PropertyToID("_ZxFlash");
        private static readonly int Exposure = Shader.PropertyToID("_ZxExposure");
        private const string JawShape = "JawOpen";
        private int _jaw = -1;
        /// <summary>The jaw as a bone (Kaya), when the mesh has no jaw shape: where it rests and what it turns about.</summary>
        private Transform _jawBone;
        private Quaternion _jawRest;
        private Vector3 _jawAxis;
        private const float JawTurn = 5.3f;
        private float _breath, _flush, _opening, _squeeze, _arch;
        private MaterialPropertyBlock _properties;
        private SkinnedMeshRenderer _skin;
        private CharacterAnimator _actor;
        private PlayerTargeting _targeting;
        private Transform _head;
        private Vector2 _look, _focus;
        private float _t, _nextBlink = 2.36f, _lastBlink = -1f, _nextLook = 0.67f, _effort;
        private int _cycle;
        private bool _flinching;
        private float _prayer;

        /// <summary>An expression held still for a photograph (blink, look x, look y, effort) and (mouth, brow, squeeze, flush); null acts.</summary>
        internal (Vector4 Face, Vector4 Acting)? Held;

        /// <summary>The other output: a face with shapes and eyeballs of its own. Null where the shader draws it.</summary>
        private ModelledFace _modelled;
        private BodyMuscles _muscles;
        /// <summary>When the next swallow begins, by the clock of the face.</summary>
        private float _nextSwallow = 5.3f;
        internal ModelledFace Modelled => _modelled;
        /// <summary>A modelled face held still for a photograph, shape by shape; null acts.</summary>
        internal FaceHold HeldFace;

        /// <summary>A mood that crosses a modelled face and passes, half a smile at 0.5. A drawn face has none.</summary>
        public void Feel(Domain.Mood mood, float seconds, float share = 1f) => _modelled?.Feel(mood, seconds, share);

        public static void Fit(CharacterRig rig, SkinnedMeshRenderer skin)
        {
            if (rig.Head == null) return;
            var face = skin.gameObject.AddComponent<HeroExpression>();
            face._head = rig.Head;
            face._skin = skin;
        }

        /// <summary>A face whose jaw is a bone. Call at the bind pose, with the visual standing at the origin.</summary>
        internal static void Fit(CharacterRig rig, SkinnedMeshRenderer skin, Transform jaw)
        {
            Fit(rig, skin);
            var face = skin.GetComponent<HeroExpression>();
            if (face == null || jaw == null) return;
            face._jawBone = jaw;
            face._jawRest = jaw.localRotation;
            face._jawAxis = jaw.parent.InverseTransformDirection(rig.transform.right).normalized;
        }

        /// <summary>A modelled face: shapes for the lids, the brows and the mouth, bones for the eyeballs. Call at the bind pose, with the visual standing at the origin.</summary>
        internal static void FitModelled(CharacterRig rig, SkinnedMeshRenderer skin, KayaRig bones, EyeData[] eyes, KayaBody.RigData data = null)
        {
            Fit(rig, skin);
            var face = skin.GetComponent<HeroExpression>();
            if (face == null) return;
            face._modelled = ModelledFace.Fit(rig.transform, skin, bones.Renderer(KayaBody.Eyes), bones.Bones, eyes, data?.rostoOssos, data?.rostoFormas);
            face._muscles = bones.Muscles;
            if (face._modelled == null) Debug.LogError("Rosto: a malha " + skin.name + " veio sem o osso Head; ele fica parado.");
            else if (!face._modelled.HasEyes) Debug.LogError("Rosto: faltam os ossos LeftEye e RightEye; os olhos ficam parados.");
            else if (face._modelled.Missing.Count > 0) Debug.LogWarning("Rosto: a malha " + skin.name + " veio sem as formas " + string.Join(", ", face._modelled.Missing) + ".");
        }

        // Called on the per-actor copy while its bind-space portrait is available.
        // Hinge under the ears. Displace the chin down and back, fading to zero
        // at the upper lip, the neck and the outer corners. Coincident vertices
        // receive the same movement across the seam under the lower lip.
        internal static void FitJaw(Mesh copy, Vector3[] portrait, float metersPerUnit)
        {
            var delta = new Vector3[portrait.Length];
            var hinge = new Vector3(0f, 1466f, -27f);
            var turn = Quaternion.AngleAxis(5.3f, Vector3.right);
            for (int i = 0; i < portrait.Length; i++)
            {
                var p = portrait[i];
                if (p.y < 1397f || p.y > 1432f || p.z <= 0f || Mathf.Abs(p.x) > 40f) continue;
                float mask = Smooth(1432f, 1422f, p.y) * Smooth(0f, 16f, p.z) * Smooth(40f, 12f, Mathf.Abs(p.x));
                var radius = p - hinge;
                delta[i] = (turn * radius - radius) * (mask * 0.001f / metersPerUnit);
            }
            copy.AddBlendShapeFrame(JawShape, 100f, delta, null, null);
        }

        private static float Smooth(float a, float b, float value) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, value));

        private const float SwallowTime = 0.55f;

        /// <summary>The same looks and the same blinks again, from the first.</summary>
        internal void Rewind()
        {
            _t = _breath = 0f;
            _nextBlink = 2.36f;
            _lastBlink = -1f;
            _nextLook = 0.67f;
            _nextSwallow = 5.3f;
            _cycle = 0;
            _look = _focus = Vector2.zero;
        }

        private void Start()
        {
            _properties = new MaterialPropertyBlock();
            if (_skin != null && _skin.sharedMesh != null)
                _jaw = _skin.sharedMesh.GetBlendShapeIndex(JawShape);
            _actor = GetComponentInParent<CharacterAnimator>();
            _targeting = GetComponentInParent<PlayerTargeting>();
        }

        private void LateUpdate()
        {
            if (_head == null || _skin == null) return;
            if (_modelled != null && (HeldFace != null || Held.HasValue))
            {
                _modelled.Hold(HeldFace ?? Translate(Held.Value.Face, Held.Value.Acting));
                return;
            }

            if (Held.HasValue)
            {
                Open(Held.Value.Acting.x);
                Show(Held.Value.Face, Held.Value.Acting);
                return;
            }

            var dt = Mathf.Min(0.1f, Time.deltaTime);
            _t += dt;
            var active = _actor != null;
            var posed = active && _actor.Posed;
            var rain = posed ? 0f : Shader.GetGlobalFloat(Exposure);
            var hurt = active && (_actor.Impacts.Flinching || _actor.ActionPlaying && _actor.CurrentAction == ActionKind.Hurt);
            var aiming = active && _actor.Aiming;
            var intent = active && (aiming || _actor.Guarding || _actor.Tracking || _actor.Armed);
            var motion = active ? _actor.Source : null;
            var velocity = motion != null ? motion.Velocity : Vector3.zero;
            // The motor uses a small downward velocity to stay on the ground.
            if (motion != null && motion.Locomotion == Locomotion.Grounded) velocity.y = 0f;
            var speed = velocity.magnitude;
            var effort = Mathf.Lerp(-0.64f + 0.19f * Mathf.Sin(_t * 1.77f), 0.74f, Mathf.InverseLerp(0.15f, 6.9f, speed));
            if (intent) effort = Mathf.Max(effort, aiming ? 0.98f : 0.54f);
            if (active && _actor.Crouching) effort = Mathf.Max(effort, 0.27f);
            if (hurt || active && _actor.ActionPlaying && _actor.CurrentAction != ActionKind.Pickup) effort = 1f;
            if (rain > 0.25f) effort = Mathf.Max(effort, rain * 0.48f);
            _effort = Mathf.Lerp(_effort, effort, 1f - Mathf.Exp((effort > _effort ? -10f : -3f) * dt));

            // Saccades settle faster than a change of pose. A target takes precedence
            // over the brief peripheral glances that lead the idle head turns.
            if (_t >= _nextLook)
            {
                _focus = new Vector2(Mathf.Sin(3.26f * _t) * 0.49f, Mathf.Cos(1.7f * _t) * 0.33f);
                _nextLook = _t + 1.24f + Mathf.Sin(4.4f * _t) * 0.59f;
            }
            var goal = _focus * (intent ? 0.08f : Mathf.Lerp(1f, 0.23f, speed / 4f));
            if (active) goal += _actor.EyeLead;
            if (_targeting != null && _targeting.Target != null)
            {
                var delta = PlayerTargeting.Chest(_targeting.Target) + Vector3.up * 0.18f - _head.position;
                var dir = _head.InverseTransformDirection(delta.normalized);
                goal = new Vector2(dir.x * 3.25f, dir.y * 3.2f);
            }
            else if (aiming)
            {
                var ray = _actor.transform.TransformDirection(Quaternion.Euler(_actor.AimPitch, 0f, 0f) * Vector3.forward);
                var dir = _head.InverseTransformDirection(ray);
                goal = new Vector2(dir.x * 3.25f, dir.y * 3.2f);
            }
            else if (active && _actor.Gathering.Active)
            {
                var dir = _head.InverseTransformDirection((_actor.Gathering.Focus - _head.position).normalized);
                goal = new Vector2(dir.x * 1.6f, dir.y * 2.1f);
            }
            _look = Vector2.Lerp(_look, Vector2.ClampMagnitude(goal, 1f), 1f - Mathf.Exp(-31f * dt));

            // Local clocks avoid changing the random sequence used for gameplay.
            if (_t >= _nextBlink || hurt && !_flinching ||
                rain > 0.3f && Shader.GetGlobalFloat(Flash) > 0.58f && _t - _lastBlink > 0.55f)
            {
                _lastBlink = _t;
                var gap = 3.94f + Mathf.Cos(++_cycle * 2.11f) * 1.14f;
                if (aiming) gap += 1.8f;
                if (_cycle % 7 == 3 && !intent) gap = 0.34f;
                _nextBlink = _t + gap * (1f - 0.27f * rain);
            }
            _flinching = hurt;
            var age = _t - _lastBlink;
            var blink = Mathf.SmoothStep(0f, 1f, age / 0.070f) *
                        (1f - Mathf.SmoothStep(0f, 1f, (age - (hurt ? 0.16f : 0.106f)) / 0.13f));
            bool bow = active && _actor.Praying && _actor.KneeLoad > 0.33f;
            _prayer = Mathf.MoveTowards(_prayer, bow ? 1f : 0f, dt * (bow ? 6f : 8f));
            blink = Mathf.Max(blink, Mathf.SmoothStep(0f, 1f, _prayer));
            // The face can be concentrated without gasping. Breathing follows
            // sustained physical exertion and recovers after the legs stop.
            var state = motion != null ? motion.Locomotion : Locomotion.Grounded;
            var exercise = state switch
            {
                Locomotion.Climbing => Mathf.Lerp(0.24f, 0.86f, speed / 1.9f),
                Locomotion.Swimming => Mathf.Lerp(0.16f, 0.64f, speed / 2.5f),
                Locomotion.Grounded => Smooth(2.3f, 7f, speed),
                _ => 0f
            };
            _flush = Mathf.Lerp(_flush, exercise, 1f - Mathf.Exp((exercise > _flush ? -1.85f : -0.67f) * dt));
            _breath += dt * Mathf.Lerp(1.77f, 5.45f, _flush);
            var inhale = 0.5f - 0.5f * Mathf.Cos(_breath);
            float opening = _flush * (0.20f + 0.48f * inhale);
            if (active && _actor.ActionPlaying && _actor.CurrentAction is ActionKind.SlashHeavy
                or ActionKind.SlashLight or ActionKind.Punch or ActionKind.Thrust or ActionKind.Kick or ActionKind.ClimbJump)
            {
                float progress = _actor.ActionProgress;
                opening = Mathf.Max(opening, 0.84f * Smooth(0.18f, 0.47f, progress) * Smooth(0.87f, 0.49f, progress));
            }
            if (aiming || state == Locomotion.Swimming) opening *= 0.20f;
            if (hurt) opening = Mathf.Max(opening, 0.67f);
            _opening = Mathf.Lerp(_opening, opening * (1f - _prayer), 1f - Mathf.Exp(-18f * dt));
            if (_modelled != null)
            {
                var acting = active && _actor.ActionPlaying && !hurt;
                var cue = new FaceCue
                {
                    Dt = dt, Time = _t, BlinkAge = age, Hurt = hurt, Aiming = aiming, Guarding = active && _actor.Guarding, Intent = intent,
                    Diving = motion is PlayerMotor { Diving: true }, Acting = acting, Action = acting ? _actor.CurrentAction : ActionKind.None,
                    Progress = acting ? _actor.ActionProgress : 0f, State = state, Rise = velocity.y, Effort = _effort, Flush = _flush, Inhale = inhale,
                    Opening = _opening, Rain = rain, Prayer = Mathf.SmoothStep(0f, 1f, _prayer),
                    Flash = rain > 0.3f && Shader.GetGlobalFloat(Flash) > 0.58f,
                    Restful = !posed && !hurt && !intent && !acting && speed < 0.3f && rain < 0.25f && state == Locomotion.Grounded,
                    Cosy = active && !intent && (_actor.WarmingHands || _actor.Kneeling && !_actor.Praying),
                    Glance = _focus, Stray = intent ? 0.08f : Mathf.Lerp(1f, 0.23f, speed / 4f), Lead = active ? _actor.EyeLead : Vector2.zero,
                };
                if (_muscles != null)
                {
                    // At rest the chest barely moves; out of breath it heaves. Under water it is held.
                    var held = cue.Diving ? 0.55f : inhale * Mathf.Lerp(0.55f, 1f, _flush);
                    _muscles.Breath = Mathf.Lerp(_muscles.Breath, held, 1f - Mathf.Exp(-12f * dt));
                    if (_t > _nextSwallow + SwallowTime) _nextSwallow = _t + 9f + 8f * Mathf.PerlinNoise(_t * 0.37f, 0.5f);
                    _muscles.Swallow = Mathf.Sin(Mathf.PI * Mathf.Clamp01((_t - _nextSwallow) / SwallowTime));
                }

                Attend(ref cue);
                _modelled.Act(cue);
                if (_modelled.Leapt && !aiming && age > 1.2f) _nextBlink = _t;
                return;
            }

            Open(_opening);

            float tension = hurt ? 1f : Mathf.Max(aiming ? 0.44f : 0f, rain * 0.78f);
            _squeeze = Mathf.Lerp(_squeeze, tension, 1f - Mathf.Exp(-14f * dt));
            // Mild asymmetry follows the observer's attention. Level the brows
            // during prayer and while concentrating on the bow's sightline.
            float lift = (_look.x * 0.91f + 0.16f * Mathf.Sin(_t * 1.41f)) * (1f - _prayer);
            _arch = Mathf.Lerp(_arch, aiming ? 0.16f : lift, 1f - Mathf.Exp(-6.3f * dt));
            Show(new Vector4(blink, _look.x, _look.y, _effort), new Vector4(_opening, _arch, _squeeze, _flush));
        }

        /// <summary>What the eyes of a modelled face hold on to, in the order the drawn one looks: who she is locked on, the arrow's aim, what she picks up; then who is talking to her.</summary>
        private void Attend(ref FaceCue cue)
        {
            if (_targeting != null && _targeting.Target != null) cue.Point = PlayerTargeting.Chest(_targeting.Target) + Vector3.up * 0.18f;
            else if (cue.Aiming) cue.Point = _head.position + _actor.transform.TransformDirection(Quaternion.Euler(_actor.AimPitch, 0f, 0f) * Vector3.forward) * 20f;
            else if (_actor != null && _actor.Gathering.Active) cue.Point = _actor.Gathering.Focus;
            else
            {
                var village = _targeting != null ? World.Village.VillageLife.Current : null;
                var other = village != null && village.Talk != null && !village.Talk.Styling ? village.Talk.Who : null;
                if (other == null || other.Head == null) return;
                cue.Point = other.Head.position + Vector3.up * 0.07f;
                cue.Listening = true;
                cue.Heard = other.Face != null ? other.Face.Showing : Domain.Mood.Calm;
            }

            cue.Fixed = true;
        }

        /// <summary>The nearest a modelled face comes to a drawn one held still.</summary>
        private static FaceHold Translate(Vector4 face, Vector4 acting)
        {
            float effort = Mathf.Max(0f, face.w), ease = Mathf.Max(0f, -face.w);
            var hold = new FaceHold { Look = new Vector2(18f * face.y, 14f * face.z), Flush = acting.w };
            foreach (var side in new[] { "Left", "Right" })
                hold.With("eyeBlink" + side, face.x).With("eyeSquint" + side, Mathf.Clamp01(0.75f * acting.z + 0.15f * effort)).With("browDown" + side, Mathf.Clamp01(0.45f * effort + 0.35f * acting.z))
                    .With("mouthSmile" + side, 0.2f * ease).With("browOuterUp" + side, Mathf.Clamp01(side == "Left" ? -acting.y : acting.y) * 0.5f);
            return hold.With("jawOpen", 0.42f * acting.x);
        }

        private void Open(float mouth)
        {
            if (_jaw >= 0) _skin.SetBlendShapeWeight(_jaw, 100f * mouth);
            else if (_jawBone != null) _jawBone.localRotation = Quaternion.AngleAxis(JawTurn * mouth, _jawAxis) * _jawRest;
        }

        private void Show(Vector4 face, Vector4 acting)
        {
            _skin.GetPropertyBlock(_properties);
            _properties.SetVector(Face, face);
            _properties.SetVector(Acting, acting);
            _skin.SetPropertyBlock(_properties);
        }
    }
}
