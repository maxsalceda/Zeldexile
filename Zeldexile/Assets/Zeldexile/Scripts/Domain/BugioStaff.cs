using System;
using System.Collections.Generic;

namespace Zeldexile.Domain
{
    /// <summary>The forms a Bugio Ruivo knows with its staff. None: on guard, or not fighting.</summary>
    public enum StaffForm { None, Slam, Swipe, Thrust, Combo, Vault, Flip, Taunt }

    /// <summary>The instant a form strikes: how far it reaches, how wide, and its share of the creature's attack.</summary>
    public readonly struct StaffContact
    {
        /// <summary>Seconds from the start of the form.</summary>
        public readonly float At;
        /// <summary>Metres from the middle of the Bugio, flat.</summary>
        public readonly float Reach;
        /// <summary>Degrees to either side of straight ahead.</summary>
        public readonly float Arc;
        public readonly float Force;
        /// <summary>The staff meets the ground.</summary>
        public readonly bool Grounded;

        public StaffContact(float at, float reach, float arc, float force, bool grounded = false)
        {
            At = at;
            Reach = reach;
            Arc = arc;
            Force = force;
            Grounded = grounded;
        }
    }

    /// <summary>One form, in time and ground. Its clip (Tools/Bugio/bug_anima.py) was drawn on these same numbers.</summary>
    public sealed class StaffMove
    {
        public StaffForm Form { get; }
        /// <summary>Length of the clip (s).</summary>
        public float Seconds { get; }
        public IReadOnlyList<StaffContact> Contacts { get; }
        private readonly (float from, float to, float metres)[] _steps;

        internal StaffMove(StaffForm form, float seconds, (float, float, float)[] steps, params StaffContact[] contacts)
        {
            Form = form;
            Seconds = seconds;
            _steps = steps;
            Contacts = contacts;
        }

        /// <summary>How far ahead of where it began the body is after <paramref name="time"/> seconds (m; negative is back).</summary>
        public float Advance(float time)
        {
            var sum = 0f;
            foreach (var (from, to, metres) in _steps)
            {
                var k = Math.Max(0f, Math.Min(1f, (time - from) / (to - from)));
                sum += k * k * (3f - 2f * k) * metres;
            }

            return sum * BugioStaff.Scale;
        }

        /// <summary>The whole way (m).</summary>
        public float Travel => Advance(Seconds);
    }

    /// <summary>
    /// How the Bugio Ruivo fights: a staff of hard root, learned from the wind in the canopy. Every form warns before it
    /// strikes, and the ground each one covers is the ground its feet cover in the clip.
    /// </summary>
    public static class BugioStaff
    {
        /// <summary>The Bugio in the game against its model.</summary>
        public const float Scale = 1.2f;
        /// <summary>Paces its clips were drawn for (m/s in the world).</summary>
        public const float RunPace = 3.6f * Scale, StepPace = 1.5f * Scale;
        /// <summary>For the last of a wind-up it no longer follows its target (s).</summary>
        public const float Commit = 0.16f;
        /// <summary>Where the vault wants to come down from its target, and how nearly the other forms close in (m).</summary>
        public const float LandsAt = 1.85f, Closest = 1.65f;
        /// <summary>The vault stretches or shortens its flight between these.</summary>
        public const float ShortVault = 0.5f, LongVault = 1.15f;

        private static readonly (float, float, float)[] Still = new (float, float, float)[0];

        private static readonly StaffMove[] Moves =
        {
            // Round over the head and down on the ground.
            new StaffMove(StaffForm.Slam, 1.40f, new[] { (0.22f, 0.62f, 0.55f) }, new StaffContact(0.62f, 2.5f, 26f, 1f, true)),
            // A low, wide circle: there is no side to step to.
            new StaffMove(StaffForm.Swipe, 1.45f, new[] { (0.40f, 0.95f, 0.25f) }, new StaffContact(0.60f, 2.5f, 110f, 0.9f)),
            new StaffMove(StaffForm.Thrust, 1.25f, new[] { (0.34f, 0.56f, 0.95f) }, new StaffContact(0.54f, 2.4f, 18f, 1f)),
            new StaffMove(StaffForm.Combo, 2.30f, new[] { (0.34f, 0.58f, 0.35f), (0.80f, 0.98f, 0.35f), (1.14f, 1.54f, 0.55f) },
                new StaffContact(0.58f, 2.3f, 45f, 0.55f), new StaffContact(0.98f, 2.0f, 60f, 0.55f), new StaffContact(1.54f, 2.5f, 26f, 0.8f, true)),
            // The staff planted, the whole body over it.
            new StaffMove(StaffForm.Vault, 1.80f, new[] { (0.12f, 1.02f, 2.60f) }, new StaffContact(1.04f, 2.5f, 26f, 1.15f, true)),
            new StaffMove(StaffForm.Flip, 0.85f, new[] { (0.14f, 0.62f, -1.90f) }),
            new StaffMove(StaffForm.Taunt, 2.00f, Still)
        };

        public static IReadOnlyList<StaffMove> All => Moves;

        public static StaffMove Of(StaffForm form)
        {
            foreach (var move in Moves) if (move.Form == form) return move;
            return null;
        }

        /// <summary>Whether a form makes sense against somebody this far away (m).</summary>
        public static bool Suits(StaffForm form, float distance)
        {
            switch (form)
            {
                case StaffForm.Slam: return distance <= 2.9f;
                case StaffForm.Combo: return distance <= 2.7f;
                case StaffForm.Swipe: return distance <= 2.4f;
                case StaffForm.Thrust: return distance >= 1.9f && distance <= 3.3f;
                case StaffForm.Vault: return distance >= 3.3f && distance <= 5.1f;
                default: return false;
            }
        }

        /// <summary>How far this vault goes against the one of the clip, to come down in front of the target.</summary>
        public static float VaultShare(float distance)
        {
            var share = (distance - LandsAt) / Of(StaffForm.Vault).Travel;
            return Math.Max(ShortVault, Math.Min(LongVault, share));
        }

        /// <summary>Whether a step or two nearer is all this form asks for. The vault begins from where it stands, over an open way.</summary>
        public static bool Within(StaffForm form, float distance, bool open)
        {
            if (form == StaffForm.Vault) return open && Suits(form, distance);
            return Of(form).Contacts.Count > 0 && distance <= 5.1f && (form != StaffForm.Thrust || distance >= 1.9f);
        }

        /// <summary>
        /// The form it makes up its mind for, before walking to where it suits: neither of the two it has just done. None:
        /// too far, it comes nearer first. <paramref name="roll"/> from 0 to 1.
        /// </summary>
        public static StaffForm Choose(float distance, StaffForm last, StaffForm before, bool open, float roll)
        {
            Span<StaffForm> fit = stackalloc StaffForm[8];
            var count = 0;
            foreach (var move in Moves)
                if (move.Form != last && move.Form != before && Within(move.Form, distance, open)) fit[count++] = move.Form;

            return count == 0 ? StaffForm.None : fit[Math.Min(count - 1, (int)(roll * count))];
        }
    }
}
