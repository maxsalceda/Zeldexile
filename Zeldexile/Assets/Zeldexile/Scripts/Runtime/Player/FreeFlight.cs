using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Combat;
using Zeldexile.Gameplay;
using Zeldexile.World;
using Zeldexile.World.Region;

namespace Zeldexile.Player
{
    /// <summary>
    /// Developer free camera ("nc" in the console, as FiveM's noclip): the hero is hidden and untouchable, and the
    /// view flies through everything, anywhere in the region. The hidden hero travels with the view, so grass, rain,
    /// lamps and coordinates follow it; leaving stands the hero on the first surface under the view.
    /// </summary>
    public sealed class FreeFlight : MonoBehaviour
    {
        /// <summary>Meters per second, and how many times that with Shift.</summary>
        public const float Speed = 14f, Boost = 5f;
        private const float Sensitivity = 1.6f, EyeHeight = 1.7f, Ceiling = 450f, Clearance = 0.35f, Waterline = 0.24f;

        private PlayerInputReader _input;
        private PlayerMotor _motor;
        private ThirdPersonCamera _rig;
        private Camera _view;
        private Health _health;
        private readonly List<Renderer> _hidden = new List<Renderer>(), _parts = new List<Renderer>();
        private readonly List<Behaviour> _paused = new List<Behaviour>();
        private Vector3 _eye, _velocity;
        private float _yaw, _pitch, _fov;

        public bool Active { get; private set; }

        private void Awake()
        {
            _input = GetComponent<PlayerInputReader>();
            _motor = GetComponent<PlayerMotor>();
            _health = GetComponent<Health>();
        }

        public void Begin()
        {
            if (Active || _motor.CameraRig == null) return;
            _rig = _motor.CameraRig;
            _view = _rig.GetComponent<Camera>();
            Active = true;
            _eye = _rig.transform.position;
            var angles = _rig.transform.eulerAngles;
            _yaw = angles.y;
            _pitch = Mathf.DeltaAngle(0f, angles.x);
            _velocity = Vector3.zero;
            _fov = _view.fieldOfView;

            Hide();

            // At rest and in the air: no footprints, splashes, body heat or prompts while hidden.
            _motor.StandAt(_motor.Feet, _yaw);
            foreach (var part in new Behaviour[]
                     { _motor, _rig, GetComponent<PlayerClimate>(), GetComponent<PlayerInteractor>(), GetComponent<FoliageRustle>() })
            {
                if (part == null || !part.enabled) continue;
                part.enabled = false;
                _paused.Add(part);
            }

            _motor.Solid = false;
            _health.Untouchable = _input.Flying = true;
        }

        /// <summary>What he puts on during the flight is hidden with him, and comes back with him.</summary>
        private void Hide()
        {
            GetComponentsInChildren(true, _parts);
            foreach (var part in _parts)
            {
                if (part.forceRenderingOff) continue;
                part.forceRenderingOff = true;
                _hidden.Add(part);
            }
        }

        /// <summary>The hero is back, standing on the first surface below the view.</summary>
        public void End()
        {
            if (!Active) return;
            Active = false;
            _motor.Solid = true;
            _motor.StandAt(Landing(), _yaw);
            foreach (var part in _paused) if (part != null) part.enabled = true;
            foreach (var part in _hidden) if (part != null) part.forceRenderingOff = false;
            _paused.Clear();
            _hidden.Clear();
            _health.Untouchable = _input.Flying = false;
            _view.fieldOfView = _fov;
            _rig.Face(_yaw);
        }

        /// <summary>Puts the view somewhere else, looking level along an engine yaw.</summary>
        public void MoveTo(Vector3 eye, float yaw)
        {
            _eye = Kept(eye);
            _yaw = yaw;
            _pitch = 0f;
            _velocity = Vector3.zero;
            Apply();
        }

        private void OnDisable()
        {
            if (Active && gameObject.scene.isLoaded && _rig != null) End();
        }

        private void LateUpdate()
        {
            if (!Active) return;
            Hide();
            var dt = PlayerInputReader.PresentationDelta;
            Cursor.lockState = _input.GameplayBlocked ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = _input.GameplayBlocked;
            _yaw = Mathf.Repeat(_yaw + _input.Look.x * Sensitivity, 360f);
            _pitch = Mathf.Clamp(_pitch - _input.Look.y * Sensitivity, -89f, 89f);
            var move = Quaternion.Euler(_pitch, _yaw, 0f) * new Vector3(_input.Move.x, 0f, _input.Move.y) + Vector3.up * _input.Lift;
            var wanted = Vector3.ClampMagnitude(move, 1f) * (Speed * (_input.Sprint ? Boost : 1f));
            _velocity = Vector3.Lerp(_velocity, wanted, 1f - Mathf.Exp(-10f * dt));
            _eye = Kept(_eye + _velocity * dt);
            Apply();
        }

        private void Apply()
        {
            _rig.transform.SetPositionAndRotation(_eye, Quaternion.Euler(_pitch, _yaw, 0f));
            _motor.Carry(_eye, _yaw);
        }

        /// <summary>Objects and water never stop the view; the region's edge and its ground do.</summary>
        private Vector3 Kept(Vector3 eye)
        {
            var world = RegionWorld.Current;
            if (world == null) return eye;
            const float edge = 1f;
            eye.x = Mathf.Clamp(eye.x, world.Origin.x + edge, world.Origin.x + world.Data.sizeU - edge);
            eye.z = Mathf.Clamp(eye.z, world.Origin.z + edge, world.Origin.z + world.Data.sizeV - edge);
            var cave = World.Region.CaveWorld.Current;
            if (cave != null)
            {
                // Under the hill the view may roam the cave, but not leave through its rock.
                if (cave.Air(eye)) return eye;
                if (cave.Air(_eye) && world.GroundY(eye) + Clearance > eye.y) return _eye;
            }

            eye.y = Mathf.Clamp(eye.y, world.GroundY(eye) + Clearance, world.Origin.y + Ceiling);
            // Under the surface or over it, never with the lens cut in two by the waves.
            var water = WaterVolume.At(new Vector3(eye.x, eye.y - 0.3f, eye.z));
            if (water == null) return eye;
            var off = eye.y - water.SurfaceY;
            if (Mathf.Abs(off) >= Waterline) return eye;
            var down = _velocity.y < -0.01f || Mathf.Abs(_velocity.y) <= 0.01f && _eye.y < water.SurfaceY;
            down &= world.GroundY(eye) + Clearance < water.SurfaceY - Waterline;
            eye.y = water.SurfaceY + (down ? -Waterline : Waterline);
            return eye;
        }

        private Vector3 Landing()
        {
            // Inside a trunk or a wall, the nearest free spot around it.
            for (var ring = 0; ring <= 6; ring++)
                for (var k = 0; k < (ring == 0 ? 1 : 8); k++)
                {
                    var spot = Below(Kept(_eye + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * (ring * 0.8f)));
                    if (_motor.FitsAt(spot)) return spot;
                }
            return Below(_eye);
        }

        private static Vector3 Below(Vector3 eye)
        {
            var ground = RegionWorld.Current != null ? RegionWorld.Current.GroundY(eye) : float.NegativeInfinity;
            var best = ground;
            foreach (var hit in Physics.RaycastAll(eye, Vector3.down, 1000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!(hit.collider is CharacterController) && hit.collider.attachedRigidbody == null) best = Mathf.Max(best, hit.point.y);
            if (float.IsInfinity(best)) best = eye.y - EyeHeight;
            var feet = new Vector3(eye.x, best, eye.z);
            var water = WaterVolume.At(feet + Vector3.up * 0.1f);
            if (water != null) feet.y = Mathf.Max(feet.y, water.SurfaceY);
            return feet;
        }
    }
}
