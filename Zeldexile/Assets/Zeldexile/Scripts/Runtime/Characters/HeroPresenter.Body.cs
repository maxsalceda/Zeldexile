using System;
using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.Characters
{
    public sealed partial class HeroPresenter
    {
        /// <summary>"-zxsemfolga" with any launch: the hands as the animation leaves them, to compare.</summary>
        internal static bool BareArms = Array.IndexOf(Environment.GetCommandLineArgs(), "-zxsemfolga") >= 0;

        private readonly BodyClearance _bodyL = new BodyClearance(), _bodyR = new BodyClearance();
        private BodyOutline _outline;
        private float _ownL, _ownR;

        /// <summary>How far each hand is carried out of the body now, metres: left, right.</summary>
        internal (float left, float right) HandsCarried => (_bodyL.Push, _bodyR.Push);

        /// <summary>
        /// The hands that go free beside the body, standing, at any pace and in the figure of the inventory, stay out of it and of
        /// what he wears. In a blow, a climb, on a bow, a shield or a shaft they are where they have to be.
        /// </summary>
        private void ClearBody()
        {
            if (_kaya == null || Rig == null || BareArms) return;
            _outline ??= new BodyOutline(_kaya);
            _outline.Dress();
            var source = Animator != null ? Animator.Source : null;
            var direct = Rig.Direct;
            var free = source != null && source.Locomotion == Locomotion.Grounded && !Animator.ActionPlaying && !Animator.Gathering.Active && !Animator.Aiming
                && Animator.KneeLoad <= 0f && (Combat == null || !Combat.ClipRunning) && (_bow == null || _bow.Reach <= 0f) && _staffReach <= 0f && (direct == null || direct.TwinArm <= 0f)
                && !(Animator.Armed && Character.Weapon != null && Character.Weapon.Definition.Class is (WeaponClass.TwoHanded or WeaponClass.Spear));
            var posed = Animator != null && Animator.Posed;
            // Let go before a blow or the draw has the whole arm.
            float Own(float now, bool his) => posed && his ? 1f : Mathf.MoveTowards(now, his ? 1f : 0f, Time.deltaTime / (his ? 0.2f : 0.1f));
            _ownL = Own(_ownL, free && _reach <= 0f);
            _ownR = Own(_ownR, free);
            // Down on the haunches the thighs have their own guard (ClearThighs).
            var up = 1f - _thighs;
            var coat = _kaya.OpenCoat;
            var moved = _bodyL.Apply(Rig, _kaya, _outline, coat, true, Mathf.SmoothStep(0f, 1f, _ownL) * up, posed, Time.deltaTime);
            moved |= _bodyR.Apply(Rig, _kaya, _outline, coat, false, Mathf.SmoothStep(0f, 1f, _ownR) * up, posed, Time.deltaTime);
            if (!moved) return;
            if (_driver == null) _driver = Rig.GetComponent<SkinnedRigDriver>();
            if (_driver == null) return;
            _driver.Apply(Rig.ArmL);
            _driver.Apply(Rig.ElbowL);
            _driver.Apply(Rig.WristL);
            _driver.Apply(Rig.ArmR);
            _driver.Apply(Rig.ElbowR);
            _driver.Apply(Rig.WristR);
        }
    }
}
