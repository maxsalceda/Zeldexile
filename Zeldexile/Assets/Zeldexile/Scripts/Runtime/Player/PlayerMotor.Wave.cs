using System;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.World;

namespace Zeldexile.Player
{
    public sealed partial class PlayerMotor
    {
        /// <summary>The whole outfit that turns her run into a wave is on.</summary>
        public Func<bool> WaveKit;
        public bool Waving { get; private set; }
        public float WaveSeconds { get; private set; }
        /// <summary>The run button was let go: the wave breaks here, after this many seconds of running.</summary>
        public event Action<float> WaveBroke;

        /// <summary>The soles stay just over the plane of the water; the drawn ripples barely reach them.</summary>
        private const float WaveLift = 0.03f, WaveRise = 5f, WaveFloorHalf = 1.2f, WaveHold = 0.95f, WaveRooted = 0.5f;
        private BoxCollider _waveFloor;
        private float _waveHold, _waveStill;
        private bool _waveSpent;

        /// <summary>Water under the soles, from a little below them to where a fall would reach.</summary>
        private WaterVolume WaterUnderfoot()
        {
            var feet = Feet;
            return WaterVolume.At(feet + Vector3.down * 0.08f) ?? WaterVolume.At(feet + Vector3.down * 0.6f);
        }

        /// <summary>Returns where she may go: while the body comes back out of the water she stands.</summary>
        private Vector3 TickWave(Vector3 moveDir, float dt)
        {
            if (!Input.Sprint) _waveSpent = false;
            _waveHold = Mathf.Max(0f, _waveHold - dt);
            if (Waving)
            {
                WaveSeconds += dt;
                _waveStill = moveDir.sqrMagnitude > 0.01f ? 0f : _waveStill + dt;
                if (Current is State.Climbing or State.Gliding || Diving || Character.Health.IsDead || WaveKit == null || !WaveKit() || Input.GameplayBlocked) EndWave(false);
                else if (!Input.Sprint) EndWave(true);
                else if (_waveStill > 0.25f) EndWave(true);
                else if (!Character.Mana.Spend(WaveRun.ManaPerSecond * dt))
                {
                    _waveSpent = true;
                    EndWave(false);
                }
            }
            else if (!_waveSpent && Input.Sprint && !Input.GameplayBlocked && moveDir.sqrMagnitude > 0.01f && WaveKit != null && WaveKit() && !Character.Health.IsDead
                     && (IsGrounded && Sprinting || Current == State.Swimming && !Diving && Pace == Pace.Run || Current == State.Airborne && _velocity.y < 0f && !Dodging && WaterUnderfoot() != null)
                     && Character.Mana.Spend(WaveRun.ManaToRise))
            {
                Waving = true;
                WaveSeconds = _waveStill = 0f;
            }

            HoldOverWater(dt);
            return !Waving && _waveHold > WaveHold - WaveRooted ? Vector3.zero : moveDir;
        }

        private void EndWave(bool breaks)
        {
            Waving = false;
            if (!breaks || !WaveRun.Breaks(WaveSeconds)) return;
            // The water carries her while it breaks, then lets her in.
            _waveHold = WaveHold;
            _velocity = new Vector3(_velocity.x * 0.35f, _velocity.y, _velocity.z * 0.35f);
            WaveBroke?.Invoke(WaveSeconds);
        }

        /// <summary>A small floor that goes with her on the plane of the water. Coming from under it she is lifted first.</summary>
        private void HoldOverWater(float dt)
        {
            var water = Waving || _waveHold > 0f ? WaterUnderfoot() : null;
            WaveWater = water != null ? water.SurfaceY : null;
            if (water == null || Current is State.Climbing or State.Gliding)
            {
                if (_waveFloor != null) _waveFloor.enabled = false;
                return;
            }

            if (_waveFloor == null)
            {
                _waveFloor = new GameObject("Dorso da onda").AddComponent<BoxCollider>();
                _waveFloor.size = new Vector3(WaveFloorHalf * 2f, 0.2f, WaveFloorHalf * 2f);
            }

            var top = water.SurfaceY + WaveLift;
            var below = top - Feet.y;
            if (below > 0.005f)
            {
                _waveFloor.enabled = false;
                var y = transform.position.y;
                _controller.Move(Vector3.up * Mathf.Min(below, WaveRise * dt));
                _lastY += transform.position.y - y;
                if (Current == State.Swimming) Current = State.Grounded;
                _velocity.y = 0f;
            }

            // Water takes any fall.
            _fallTracked = false;
            var ahead = new Vector3(_velocity.x, 0f, _velocity.z) * dt;
            _waveFloor.transform.position = new Vector3(transform.position.x, Mathf.Min(top, Feet.y) - 0.1f, transform.position.z) + ahead;
            _waveFloor.enabled = true;
            Physics.SyncTransforms();
        }

        /// <summary>The plane of the water she runs on, or nothing on dry ground: for the wave that is drawn.</summary>
        internal float? WaveWater { get; private set; }

        private bool OverWater => (Waving || _waveHold > 0f) && _waveFloor != null && _waveFloor.enabled;

        private void OnDestroy()
        {
            if (_waveFloor != null) Destroy(_waveFloor.gameObject);
        }
    }
}
