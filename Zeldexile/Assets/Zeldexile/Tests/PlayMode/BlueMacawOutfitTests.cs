using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    /// <summary>The Traje da Arara-azul on Anahí (Tools/Anahi/arara): a jumpsuit that closes the chest and the legs, a coat to wear without it, high heels that pitch the feet, and the staff that strikes no blow.</summary>
    public sealed class BlueMacawOutfitTests
    {
        [UnityTest]
        public IEnumerator TheJumpsuitDressesTheChestAndTheHeelsPitchTheFeet() => HeroRunway.Run(0f, false, OnAndOff, 500, HeroRunway.Anahi);

        private static IEnumerator OnAndOff(PlayerMotor motor, CharacterRig rig)
        {
            var hero = motor.Character;
            var kaya = rig.GetComponent<KayaRig>();
            for (var i = 0; i < 60; i++) yield return null;
            string[] Drawn() => kaya.Pieces.Where(id => kaya.Renderer(id).enabled && (id.StartsWith("araraazul") || id == KayaBody.Shirt || id == KayaBody.Trousers || id.StartsWith("jacaranda"))).OrderBy(id => id).ToArray();
            Transform ankle = kaya.Bones["LeftFoot"], toes = kaya.Bones["LeftToeBase"];
            float falls = 0f, ball = 0f;
            Vector3 lies = Vector3.zero;
            IEnumerator Read()
            {
                while (true)
                {
                    var way = toes.position - ankle.position;
                    falls = Mathf.Asin(-way.normalized.y) * Mathf.Rad2Deg;
                    ball = toes.position.y - motor.transform.position.y;
                    lies = toes.rotation * Vector3.up;
                    yield return null;
                }
            }

            rig.gameObject.AddComponent<MovementPoseSampler>().Frames = Read();
            for (var i = 0; i < 2; i++) yield return null;
            float flat = falls, low = ball;
            var lay = lies;

            hero.Wear(new ArmorPiece(ArmorCatalog.Jacaranda, ArmorSlot.Body));
            hero.Wear(new ArmorPiece(ArmorCatalog.BlueMacaw, ArmorSlot.Legs));
            for (var i = 0; i < 3; i++) yield return null;
            Assert.That(Drawn(), Is.EqualTo(new[] { "araraazul_macacao" }), "Another set's bodice does not show over the jumpsuit.");

            foreach (var slot in ArmorCatalog.SlotsOf(ArmorCatalog.BlueMacaw)) hero.Wear(new ArmorPiece(ArmorCatalog.BlueMacaw, slot));
            for (var i = 0; i < 60; i++) yield return null;
            Assert.That(Drawn(), Is.EqualTo(new[] { "araraazul_botas", "araraazul_luvas", "araraazul_macacao" }), "The coat goes to the bag; the strap only comes with a shield.");
            foreach (var id in Drawn())
            {
                var skin = kaya.Renderer(id);
                Assert.That(skin.bones.All(b => b != null && kaya.Bones[b.name] == b), Is.True, id + " hangs on the hero's own bones.");
                Assert.That(skin.sharedMaterials.All(m => m != null && m.mainTexture != null), Is.True, id + " has its texture.");
            }

            var heel = kaya.Heel;
            Assert.That(heel, Is.InRange(25f, 45f));
            Assert.That(falls - flat, Is.EqualTo(heel).Within(4f), "The foot stands on its toes.");
            Assert.That(ball, Is.EqualTo(low).Within(0.02f), "The ball of the foot stays on the ground.");
            Assert.That(Vector3.Angle(lies, lay), Is.LessThan(6f), "The toes lie flat.");
            foreach (var kind in new[] { "Abas", "Capa" }) Assert.That(kaya.Bones.ContainsKey(kind + "09_4"), Is.True, kind);
            Assert.That(rig.GetComponents<PetalSkirt>().Count(skirt => skirt.Worn), Is.EqualTo(1), "The sashes move.");

            hero.Wear(new ArmorPiece(ArmorCatalog.BlueMacaw, ArmorSlot.Body));
            hero.Wear(new ArmorPiece(ArmorCatalog.Basic, ArmorSlot.Legs));
            for (var i = 0; i < 3; i++) yield return null;
            Assert.That(Drawn(), Does.Contain("araraazul_jaqueta").And.Not.Contain("araraazul_macacao"), "The coat over other trousers.");
            Assert.That(rig.GetComponents<PetalSkirt>().Count(skirt => skirt.Worn), Is.EqualTo(1), "The tails move.");

            hero.Wear(new ArmorPiece(ArmorCatalog.Basic, ArmorSlot.Feet));
            for (var i = 0; i < 30; i++) yield return null;
            Assert.That(kaya.Heel, Is.Zero);
            Assert.That(falls, Is.EqualTo(flat).Within(4f), "In flat soles the foot is flat again.");
        }

        /// <summary>Her catwalk was recorded in heels: only shoes that have one may lift hers off the ground.</summary>
        [UnityTest]
        public IEnumerator SheWalksOnFlatSolesUnlessTheShoeHasAHeel() => HeroRunway.Run(0.5f, false, Walks, 700, HeroRunway.Anahi);

        private static IEnumerator Walks(PlayerMotor motor, CharacterRig rig)
        {
            var hero = motor.Character;
            var kaya = rig.GetComponent<KayaRig>();
            var rest = Falls(kaya);
            Assert.That(rig.Direct.Walk.Clip.Tiptoe, Is.InRange(20f, 40f), "What the clip was recorded with.");
            var seen = new System.Collections.Generic.List<float>();
            IEnumerator Read()
            {
                while (true)
                {
                    seen.Add(Falls(kaya));
                    yield return null;
                }
            }

            rig.gameObject.AddComponent<MovementPoseSampler>().Frames = Read();
            foreach (var set in new[] { ArmorCatalog.Basic, ArmorCatalog.CoralTree, ArmorCatalog.BlueMacaw })
            {
                hero.Wear(new ArmorPiece(set, ArmorSlot.Feet));
                for (var i = 0; i < 60; i++) yield return null;
                seen.Clear();
                for (var i = 0; i < 130; i++) yield return null;
                var middle = seen.OrderBy(x => x).ElementAt(seen.Count / 2);
                Debug.Log("[salto] " + set.Id + ": pé de apoio " + (middle - rest).ToString("0.0") + " graus além da sola reta; salto " + kaya.Heel.ToString("0.0"));
                Assert.That(middle - rest, Is.EqualTo(kaya.Heel).Within(7f), set.Id);
            }
        }

        private static float Falls(KayaRig kaya)
        {
            var way = kaya.Bones["LeftToeBase"].position - kaya.Bones["LeftFoot"].position;
            return Mathf.Asin(-way.normalized.y) * Mathf.Rad2Deg;
        }

        /// <summary>Her underclothes are painted on her skin: nothing of them may show through the cuts of a garment, and an open coat must not bare her.</summary>
        [UnityTest]
        public IEnumerator UnderclothesOnlyShowWithNothingOverThem() => HeroRunway.Run(0f, false, Underneath, 300, HeroRunway.Anahi);

        private static IEnumerator Underneath(PlayerMotor motor, CharacterRig rig)
        {
            var hero = motor.Character;
            var kaya = rig.GetComponent<KayaRig>();
            for (var i = 0; i < 10; i++) yield return null;
            string Skin() => kaya.Renderer("corpo").sharedMaterials.Select(m => m.mainTexture.name).Single(n => n.StartsWith("anahi_corpo"));
            foreach (var set in new[] { ArmorCatalog.Basic, ArmorCatalog.CoralTree, ArmorCatalog.Jacaranda, ArmorCatalog.Find("vaqueiro") })
            {
                foreach (var slot in new[] { ArmorSlot.Body, ArmorSlot.Legs }) hero.Wear(new ArmorPiece(set, slot));
                for (var i = 0; i < 3; i++) yield return null;
                Assert.That(Skin(), Is.EqualTo("anahi_corpo_lisa_cor"), set.Id);
            }

            hero.Wear(new ArmorPiece(ArmorCatalog.Basic, ArmorSlot.Body));
            hero.Wear(new ArmorPiece(ArmorCatalog.BlueMacaw, ArmorSlot.Legs));
            for (var i = 0; i < 3; i++) yield return null;
            Assert.That(Skin(), Is.EqualTo("anahi_corpo_lisa_cor"), "The jumpsuit alone closes everything.");

            hero.Wear(new ArmorPiece(ArmorCatalog.BlueMacaw, ArmorSlot.Body));
            hero.Wear(new ArmorPiece(ArmorCatalog.Basic, ArmorSlot.Legs));
            for (var i = 0; i < 3; i++) yield return null;
            Assert.That(Skin(), Is.EqualTo("anahi_corpo_sembaixo_cor"), "The coat is open in front: without the jumpsuit she keeps the top.");
        }

        /// <summary>The horse tail starts high on the head: it falls outside the collar. A hat takes the arch of it away and holds what is left under its brim.</summary>
        [UnityTest]
        public IEnumerator HerHorseTailFallsOutsideTheCoatAndComesOutUnderAHat() => HeroRunway.Run(0f, false, Tail, 500, HeroRunway.Anahi);

        private static IEnumerator Tail(PlayerMotor motor, CharacterRig rig)
        {
            var hero = motor.Character;
            var kaya = rig.GetComponent<KayaRig>();
            var hair = rig.GetComponentInChildren<HairChains>();
            for (var i = 0; i < 10; i++) yield return null;
            string[] Hair() => kaya.Pieces.Where(id => id.Contains("cabelo") && kaya.Renderer(id).enabled).ToArray();
            Assert.That(Hair(), Is.EqualTo(new[] { "cabelo" }));
            Assert.That(kaya.TailHeld, Is.Zero);

            hero.Wear(new ArmorPiece(ArmorCatalog.BlueMacaw, ArmorSlot.Body));
            for (var i = 0; i < 3; i++) yield return null;
            Assert.That(Hair(), Is.EqualTo(new[] { "cabelo" }), "Over the collar, whole.");

            foreach (var (set, piece) in new[] { (ArmorCatalog.Jacaranda, "jacaranda_cabelo"), (ArmorCatalog.Find("vaqueiro"), "vaqueiro_cabelo") })
            {
                hair.Blow = Vector3.zero;
                hero.Wear(new ArmorPiece(set, ArmorSlot.Head));
                for (var i = 0; i < 30; i++) yield return null;
                Assert.That(Hair(), Is.EqualTo(new[] { piece }));
                Assert.That(kaya.TailHeld, Is.InRange(0.2f, 0.6f), piece);
                var (first, count) = hair.Chain(Enumerable.Range(0, hair.Chains).First(c => hair.PlaceOf(c) == HairSim.Place.Tail));
                // The bone of a stretch the hat holds keeps its turn on the bone above it; the tip leaves the way it hangs.
                var held = kaya.Bones[hair.NameOf(first + 1)];
                Vector3 Hangs() => hair.Point(first + count - 1) - hair.Point(first + 1);
                Quaternion arch = held.localRotation;
                var tip = Hangs();
                // The air of a fall, not the weather's: of that hardly anything reaches her hair.
                hair.Blow = motor.transform.forward * (-14f / HairSim.TailWind);
                float gave = 0f, swung = 0f, rose = float.NegativeInfinity;
                for (var i = 0; i < 60; i++)
                {
                    yield return null;
                    gave = Mathf.Max(gave, Quaternion.Angle(arch, held.localRotation));
                    swung = Mathf.Max(swung, (Hangs() - tip).magnitude);
                    rose = Mathf.Max(rose, Hangs().y);
                }

                Assert.That(gave, Is.LessThan(0.5f), piece + ": what the hat holds goes with the head.");
                Assert.That(swung, Is.GreaterThan(0.05f), piece + ": the rest swings.");
                Assert.That(rose, Is.LessThan(0f), piece + ": below the brim.");
            }

            hair.Blow = Vector3.zero;
            hero.Wear(new ArmorPiece(ArmorCatalog.Basic, ArmorSlot.Head));
            for (var i = 0; i < 3; i++) yield return null;
            Assert.That(Hair(), Is.EqualTo(new[] { "cabelo" }));
            Assert.That(kaya.TailHeld, Is.Zero, "Without the hat the tail is whole again.");
        }

        [UnityTest]
        public IEnumerator TheStaffComesToTheHandAndStrikesNoBlow() => HeroRunway.Run(0f, false, Staff, 400, HeroRunway.Anahi);

        private static IEnumerator Staff(PlayerMotor motor, CharacterRig rig)
        {
            var hero = motor.Character;
            var presenter = motor.GetComponentInChildren<HeroPresenter>();
            var combat = motor.GetComponent<PlayerCombat>();
            var staff = new WeaponInstance(WeaponCatalog.MacawStaff);
            Assert.That(hero.GiveWeapon(staff, true, true), Is.True);
            for (var i = 0; i < 40; i++) yield return null;
            Assert.That(presenter.Staff, Is.Not.Null, "It lies on the back.");
            Assert.That(presenter.StaffReach, Is.Zero);
            Assert.That(combat.Channels, Is.True);
            combat.KeepStance();
            for (var i = 0; i < 80; i++) yield return null;
            Assert.That(presenter.StaffReach, Is.EqualTo(1f), "The attack brings it to the hand.");
            Assert.That(combat.ClipRunning || combat.PendingHits > 0, Is.False);
            Assert.That(Vector3.Dot(presenter.Staff.forward, Vector3.up), Is.GreaterThan(0.95f), "Carried upright.");
            var palm = rig.WristR.TransformPoint(rig.HoldR.Value.position);
            Assert.That(Vector3.Cross(presenter.Staff.forward, palm - presenter.Staff.position).magnitude, Is.LessThan(0.02f), "In the fist.");
            Assert.That(staff.Strike().Damage + staff.Throw().Damage, Is.Zero);
            Assert.That(staff.IsUsable, Is.True);
        }

        /// <summary>The owner, 29 December 2026: the staff looked fixed. Its foot stands on the ground while the body goes past it, and comes through the air.</summary>
        [UnityTest]
        public IEnumerator TheStaffWalksWithTheHero([Values(HeroRunway.Kaya, HeroRunway.Anahi)] string who) => HeroRunway.Run(0.5f, false, StaffWalks, 700, who);

        private static IEnumerator StaffWalks(PlayerMotor motor, CharacterRig rig)
        {
            var presenter = motor.GetComponentInChildren<HeroPresenter>();
            Assert.That(motor.Character.GiveWeapon(new WeaponInstance(WeaponCatalog.MacawStaff), true, true), Is.True);
            for (var i = 0; i < 20; i++) yield return null;
            motor.GetComponent<PlayerCombat>().KeepStance();
            for (var i = 0; i < 110; i++) yield return null;
            Assert.That(presenter.StaffReach, Is.EqualTo(1f));
            var last = Vector3.zero;
            float least = 90f, most = -90f, low = 1f, high = -1f, off = 0f;
            var stood = 0;
            const int frames = 150;
            for (var i = 0; i < frames; i++)
            {
                yield return null;
                var staff = presenter.Staff;
                var butt = staff.position + staff.forward * staff.GetComponent<MeshFilter>().sharedMesh.bounds.min.z;
                var slant = Mathf.Asin(Vector3.Dot(staff.forward, motor.transform.forward)) * Mathf.Rad2Deg;
                (least, most) = (Mathf.Min(least, slant), Mathf.Max(most, slant));
                // From the ground itself: the motor's own origin is some centimetres above it.
                Assert.That(Physics.Raycast(butt + Vector3.up * 0.5f, Vector3.down, out var ground, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), Is.True);
                var height = butt.y - ground.point.y;
                (low, high) = (Mathf.Min(low, height), Mathf.Max(high, height));
                off = Mathf.Max(off, Vector3.Cross(staff.forward, rig.WristR.TransformPoint(rig.HoldR.Value.position) - staff.position).magnitude);
                if (i > 0 && (butt - last).magnitude < 0.004f) stood++;
                last = butt;
            }

            Assert.That(most - least, Is.InRange(18f, 60f), "It leans back and forth as he goes past it.");
            Assert.That(stood / (float)frames, Is.InRange(0.35f, 0.7f), "Half of the stride its foot stands still on the ground.");
            Assert.That(low, Is.InRange(-0.01f, 0.01f), "On the ground, not over it and not in it.");
            Assert.That(high, Is.InRange(0.04f, 0.15f), "And it is lifted to come forward.");
            Assert.That(off, Is.LessThan(0.02f), "In the fist.");
        }

        [UnityTest]
        public IEnumerator TheStaffIsThrustAheadByKaya() => HeroRunway.Run(0f, false, Thrust, 700);

        [UnityTest]
        public IEnumerator TheStaffIsThrustAheadByAnahi() => HeroRunway.Run(0f, false, Thrust, 700, HeroRunway.Anahi);

        /// <summary>The gesture of the attack button: over the shoulder, then at what is ahead, both hands on the shaft; no harm in it.</summary>
        private static IEnumerator Thrust(PlayerMotor motor, CharacterRig rig)
        {
            var hero = motor.Character;
            var presenter = motor.GetComponentInChildren<HeroPresenter>();
            var combat = motor.GetComponent<PlayerCombat>();
            Assert.That(rig.StaffCast, Is.Not.Null);
            Assert.That(rig.StaffWay, Is.Not.Null);
            Assert.That(hero.GiveWeapon(new WeaponInstance(WeaponCatalog.MacawStaff), true, true), Is.True);
            for (var i = 0; i < 20; i++) yield return null;
            var mana = hero.Mana.Current;

            // From the back: the button takes it up, and the thrust follows by itself.
            PlayerInputReader.ScriptedAttackPress = true;
            var wait = 0;
            for (; wait < 60 && combat.CurrentClip != PlayerCombat.ClipAction.Cast; wait++) yield return null;
            Assert.That(wait, Is.InRange(20, 45), "It follows the staff into the hand.");
            var from = motor.transform.position;
            float back = 1f, gap = 0f, slide = 0f, reached = -1f;
            Vector3 ankle = Vector3.zero, last = presenter.Staff.forward;
            var fastest = 0f;
            while (combat.CurrentClip == PlayerCombat.ClipAction.Cast)
            {
                yield return null;
                if (presenter.Staff == null) break;
                var time = Time.time - combat.ClipStart;
                var way = presenter.Staff.forward;
                fastest = Mathf.Max(fastest, Vector3.Angle(last, way));
                last = way;
                var ahead = Vector3.Dot(way, rig.transform.forward);
                back = Mathf.Min(back, ahead);
                if (ahead > 0.98f && reached < 0f) reached = time;
                Assert.That(combat.PendingHits, Is.Zero, "No blow comes of it.");
                if (time < 0.62f || time > 0.95f) continue;
                Assert.That(ahead, Is.GreaterThan(0.95f), $"Held on its mark at {time:F2} s.");
                Assert.That(rig.Head.position.y - rig.Hips.position.y, Is.InRange(0.45f, 0.75f), "On his feet, leaning into it.");
                Assert.That(Vector3.Dot(rig.AnkleR.position - rig.AnkleL.position, rig.transform.forward), Is.GreaterThan(0.5f), "A long step.");
                var shaft = presenter.Staff.position;
                float Off(Vector3 hand) => Vector3.Cross(way, hand - shaft).magnitude;
                gap = Mathf.Max(gap, Off(rig.WristR.TransformPoint(rig.HoldR.Value.position)), Off(rig.WristL.TransformPoint(rig.HoldL.Value.position)));
                if (ankle != Vector3.zero) slide = Mathf.Max(slide, Vector3.ProjectOnPlane(rig.AnkleR.position - ankle, Vector3.up).magnitude);
                else ankle = rig.AnkleR.position;
            }

            Assert.That(back, Is.LessThan(-0.6f), "Wound up over the shoulder.");
            Assert.That(reached, Is.InRange(0.5f, 0.6f), "The strike.");
            Assert.That(gap, Is.LessThan(0.02f), "Both hands on the shaft.");
            Assert.That(slide, Is.LessThan(0.02f), "The front foot holds.");
            Assert.That(fastest, Is.LessThan(75f), "It never jumps from one line to another.");
            Assert.That(Vector3.Distance(from, motor.transform.position), Is.LessThan(0.05f));
            Assert.That(hero.Mana.Current, Is.GreaterThanOrEqualTo(mana), "It costs nothing.");
            for (var i = 0; i < 30; i++) yield return null;
            Assert.That(Vector3.Dot(presenter.Staff.forward, Vector3.up), Is.GreaterThan(0.95f), "Upright again.");

            // In hand already it answers at once, and a jump drops it.
            PlayerInputReader.ScriptedAttackPress = true;
            for (var i = 0; i < 3; i++) yield return null;
            Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.Cast));
            for (var i = 0; i < 25; i++) yield return null;
            PlayerInputReader.ScriptedJump = true;
            for (var i = 0; i < 6; i++) yield return null;
            Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.None), "Off the ground nothing is thrust.");
        }

        [UnityTest]
        public IEnumerator TheStaffIsThrustFromARutByKaya() => HeroRunway.Run(0f, false, (motor, rig) => FromARut(motor, rig), 400);

        [UnityTest]
        public IEnumerator TheStaffIsThrustFromARutByAnahi() => HeroRunway.Run(0f, false, (motor, rig) => FromARut(motor, rig), 400, HeroRunway.Anahi);

        [UnityTest]
        public IEnumerator TheStaffIsThrustFromARutInHighHeels() => HeroRunway.Run(0f, false, (motor, rig) =>
        {
            var flat = rig.GetComponent<KayaRig>().Sole;
            motor.Character.Wear(new ArmorPiece(ArmorCatalog.BlueMacaw, ArmorSlot.Feet));
            return FromARut(motor, rig, flat);
        }, 400, HeroRunway.Anahi);

        /// <summary>The ground is ten centimetres lower under the left foot: each sole stands on what is under it, all through the thrust.</summary>
        private static IEnumerator FromARut(PlayerMotor motor, CharacterRig rig, float flat = -1f)
        {
            const float depth = 0.1f;
            var combat = motor.GetComponent<PlayerCombat>();
            var runway = motor.transform.parent.GetComponent<BoxCollider>();
            var top = runway.transform.position.y;
            runway.center = new Vector3(3.92f, -0.5f, 10f); // from x = -0.08
            var rut = runway.gameObject.AddComponent<BoxCollider>();
            rut.center = new Vector3(-4.08f, -0.5f - depth, 10f);
            rut.size = runway.size;
            Physics.SyncTransforms();
            Assert.That(motor.Character.GiveWeapon(new WeaponInstance(WeaponCatalog.MacawStaff), true, true), Is.True);
            for (var i = 0; i < 20; i++) yield return null;
            PlayerInputReader.ScriptedAttackPress = true;
            for (var i = 0; i < 60 && combat.CurrentClip != PlayerCombat.ClipAction.Cast; i++) yield return null;
            Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.Cast));

            float Low(Transform ankle, Transform toes) => rig.Contacts.Where(c => c.bone == ankle || c.bone == toes).Min(c => c.bone.TransformPoint(c.local).y) - top;
            // The shoe is under the foot, and in heels its ball is as high in every pose as in the guard.
            var kaya = rig.GetComponent<KayaRig>();
            var shoe = flat < 0f ? 0f : kaya.Sole - flat;
            // Whose feet go by the drawn shoe is measured by it.
            var soles = rig.Bearing.FitsSoles ? new Zeldexile.Gameplay.SoleGauge(kaya) : null;
            soles?.Look();
            float BallL() => kaya.Bones["LeftToeBase"].position.y - top + depth;
            float BallR() => kaya.Bones["RightToeBase"].position.y - top;
            float left = 0f, right = 0f, under = 0f, jump = 0f, lowBall = 1f, highBall = 0f;
            var hips = float.NaN;
            var read = 0;
            // To the end, and into the guard again.
            for (var i = 0; i < 130; i++)
            {
                yield return null;
                if (!float.IsNaN(hips)) jump = Mathf.Max(jump, Mathf.Abs(rig.Hips.position.y - hips));
                hips = rig.Hips.position.y;
                float l = Low(rig.AnkleL, rig.ToesL) + depth - shoe, r = Low(rig.AnkleR, rig.ToesR) - shoe;
                if (soles != null)
                {
                    var drawn = soles.Read();
                    (l, r) = (drawn[0].Lowest, drawn[1].Lowest);
                }

                under = Mathf.Min(under, Mathf.Min(l, r));
                var time = Time.time - combat.ClipStart;
                if (combat.CurrentClip != PlayerCombat.ClipAction.Cast || time < 0.65f || time > 0.95f) continue;
                read++;
                lowBall = Mathf.Min(lowBall, Mathf.Min(BallL(), BallR()));
                highBall = Mathf.Max(highBall, Mathf.Max(BallL(), BallR()));
                left = Mathf.Max(left, Mathf.Abs(l));
                right = Mathf.Max(right, Mathf.Abs(r));
            }

            Debug.Log($"[cajado] sulco: esquerdo {left:F3} direito {right:F3} abaixo {under:F3} bacia {jump:F3} bolas {lowBall:F3}..{highBall:F3}");
            Assert.That(read, Is.GreaterThan(10));
            Assert.That(left, Is.LessThan(0.006f), "The foot in the rut.");
            Assert.That(right, Is.LessThan(0.006f), "The foot out of it.");
            Assert.That(highBall - lowBall, Is.LessThan(0.012f), "Both balls are down, also the one with its heel up.");
            Assert.That(under, Is.GreaterThan(-0.04f), "Neither goes through the ground on the way.");
            Assert.That(jump, Is.LessThan(0.035f), "The hips never jump.");
        }

        /// <summary>The coat lies over whatever she has on her legs, and her hands hang beside it: neither the trousers nor a glove comes out through the cloth while she stands.</summary>
        [UnityTest]
        public IEnumerator TheCoatLiesOverEveryPairOfTrousersAndUnderHerHands() => HeroRunway.Run(0f, false, Lies, 900, HeroRunway.Anahi);

        private static IEnumerator Lies(PlayerMotor motor, CharacterRig rig)
        {
            var hero = motor.Character;
            var kaya = rig.GetComponent<KayaRig>();
            hero.Wear(new ArmorPiece(ArmorCatalog.BlueMacaw, ArmorSlot.Body));
            for (var i = 0; i < 10; i++) yield return null;
            var gauge = new Zeldexile.Gameplay.CoatCapture.Gauge(kaya);
            var frame = 0;
            IEnumerator Read()
            {
                while (true)
                {
                    if (frame++ % 10 == 0) gauge.Measure(frame);
                    yield return null;
                }
            }

            rig.gameObject.AddComponent<MovementPoseSampler>().Frames = Read();
            foreach (var set in new[] { ArmorCatalog.Basic, ArmorCatalog.Find("vaqueiro"), ArmorCatalog.CoralTree, ArmorCatalog.Jacaranda, ArmorCatalog.BlueMacaw })
            {
                foreach (var slot in new[] { ArmorSlot.Legs, ArmorSlot.Hands }) hero.Wear(new ArmorPiece(set == ArmorCatalog.BlueMacaw && slot == ArmorSlot.Legs ? ArmorCatalog.Basic : set, slot));
                for (var i = 0; i < 40; i++) yield return null;
                gauge.Clear();
                for (var i = 0; i < 100; i++) yield return null;
                Debug.Log($"[jaqueta] {set.Id}: mão {gauge.HandShare * 100f:F1}%, calça {gauge.LegShare * 100f:F1}%");
                Assert.That(gauge.HandShare, Is.LessThan(0.08f), set.Id + ": hand in the cloth, " + gauge.HandAt);
                Assert.That(gauge.LegShare, Is.LessThan(set == ArmorCatalog.CoralTree || set == ArmorCatalog.Jacaranda ? 0.2f : 0.02f), set.Id + ": trousers through the cloth, " + gauge.LegAt);
            }

            // With no trousers the mesh under the coat is her whole body: her arms are not to push the cloth from within.
            hero.TakeOff(ArmorSlot.Legs);
            for (var i = 0; i < 40; i++) yield return null;
            gauge.Clear();
            for (var i = 0; i < 100; i++) yield return null;
            Assert.That(gauge.HandShare, Is.LessThan(0.08f), "Bare legs: hand in the cloth, " + gauge.HandAt);
        }
    }
}
