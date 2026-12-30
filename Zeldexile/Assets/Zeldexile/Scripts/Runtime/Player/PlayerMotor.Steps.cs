using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;

namespace Zeldexile.Player
{
    public sealed partial class PlayerMotor
    {
        /// <summary>The hero's own way of setting off, stopping and turning at a walk, or null: then speed and bearing alone.</summary>
        internal OwnSteps OwnSteps;

        /// <summary>A frame in which a step of the hero's own carries and turns the body. False: the usual rules go on.</summary>
        private bool StepsOwnWay(Vector3 wanted, float target, float own, bool busy, float dt, ref Vector3 horizontal)
        {
            if (OwnSteps == null) return false;
            if (busy || own <= 0f || _sidestep || Pace != Pace.Walk || Waving || Crouching || CrouchWeight > 0f || RestAt != null)
            {
                OwnSteps.Cancel();
                return false;
            }

            var turn = target > 0f ? Vector3.SignedAngle(Flat(transform.forward), wanted, Vector3.up) : 0f;
            var wish = new OwnSteps.Wish { Bearing = transform.eulerAngles.y, Velocity = horizontal, Turn = turn, Speed = target };
            if (!OwnSteps.Drive(wish, dt, out var travel, out var turned)) return false;
            // Nobody holds the stick any more: these steps are not worth a fall.
            if (target <= 0f && travel.sqrMagnitude > 1e-8f && !FloorAhead(travel.normalized))
            {
                OwnSteps.Cancel();
                horizontal = Vector3.zero;
                return false;
            }

            transform.Rotate(Vector3.up, turned, Space.World);
            TurnRequest = turn - turned;
            horizontal = travel / dt;
            return true;
        }

        private bool FloorAhead(Vector3 way) =>
            Physics.Raycast(transform.position + Vector3.up * 0.5f + way * (_controller.radius * 1.2f), Vector3.down, 1.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }
}
