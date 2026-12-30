using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Domain;
using Zeldexile.Gameplay;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;

namespace Zeldexile.Tests
{
    /// <summary>A scarecrow shakes at a stick and goes to pieces at a blade; a ladder falls to whoever runs into it, and is cut by a blade.</summary>
    public sealed class ScarecrowFlowTests
    {
        [UnitySetUp]
        public IEnumerator LoadRegion()
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene("ValeInicial");
            yield return null;
            for (var i = 0; i < 5 && RegionWorld.Current == null; i++) yield return null;
            Assert.That(RegionWorld.Current, Is.Not.Null, "RegionWorld did not start.");
            yield return null;
        }

        /// <summary>One broken vertex is enough for the engine to stop drawing the whole part.</summary>
        [Test]
        public void EveryPartIsSoundAndDyed()
        {
            for (var seed = 1; seed <= 90; seed++)
            {
                var look = ScarecrowLook.Of(seed * 7919);
                Assert.That(look.Main != look.Second);
                var parts = CampCraft.ScarecrowParts(look);
                Assert.That(parts.Select(p => p.Joint), Is.SupersetOf(new[] { ScarecrowJoint.Post, ScarecrowJoint.Trunk, ScarecrowJoint.Head, ScarecrowJoint.LeftArm, ScarecrowJoint.RightArm }));
                foreach (var part in parts) Sound(part.Shape, $"{part.Joint} of {seed * 7919}");
                foreach (var piece in CampCraft.ScarecrowPieces(look)) Sound(piece.Shape, $"piece of {seed * 7919}");
                Sound(CampCraft.ScarecrowRemains(look), $"remains of {seed * 7919}");
            }
        }

        private static void Sound(StylizedTree.Builder shape, string name)
        {
            Assert.That(shape.Vertices.Count, Is.GreaterThan(8), name);
            Assert.That(shape.Colors.Count, Is.EqualTo(shape.Vertices.Count), name);
            foreach (var v in shape.Vertices) if (!(v.sqrMagnitude < 16f)) Assert.Fail($"{name}: a vertex at {v}");
            foreach (var n in shape.Normals) if (!(n.sqrMagnitude > 0.5f && n.sqrMagnitude < 1.5f)) Assert.Fail($"{name}: a normal of {n}");
            foreach (var c in shape.Colors) if (!(c.r + c.g + c.b > 0.02f)) Assert.Fail($"{name}: an undyed part, {c}");
            foreach (var t in shape.Triangles) if (t < 0 || t >= shape.Vertices.Count) Assert.Fail($"{name}: triangle {t}");
        }

        private static int Rust(Vector3 near) => LooseProps.Current.GetComponentsInChildren<MaterialPickup>()
            .Count(p => p.Material.Id == "lasca_ferrugem" && (p.transform.position - near).sqrMagnitude < 16f);

        private static int Swing(Scarecrow at, bool armed, bool cuts)
        {
            Vector3 way = at.transform.forward, chest = at.transform.position - way * 0.9f + Vector3.up * 1.2f;
            return LooseProp.Swing(chest, way, chest + way * 0.6f, 0.7f, armed, 1f, cuts);
        }

        [UnityTest]
        public IEnumerator AStickShakesItAndLoosensTwoChipsOnce()
        {
            var figure = Scarecrow.All[0];
            var foot = figure.transform.position;
            RegionWorld.Current.Motor.StandAt(foot - figure.transform.forward * 6f + Vector3.up, 0f);
            yield return null;
            Assert.That(Swing(figure, false, false), Is.EqualTo(1), "the fist missed");
            yield return new WaitForSeconds(0.12f);
            Assert.That(figure.Lean, Is.GreaterThan(1f), "A fist should shake it a little.");
            Assert.That(Rust(foot), Is.Zero, "Only a weapon loosens the rust.");
            var most = 0f;
            Swing(figure, true, false);
            for (var t = 0f; t < 0.8f; t += Time.deltaTime)
            {
                most = Mathf.Max(most, figure.Lean);
                yield return null;
            }
            Assert.That(most, Is.InRange(3f, 16f), "how far it swings");
            Assert.That(figure.State.Standing, "A stick must not break it.");
            yield return new WaitForSeconds(0.8f);
            Assert.That(Rust(foot), Is.EqualTo(2));
            foreach (var chip in LooseProps.Current.GetComponentsInChildren<MaterialPickup>().Where(p => p.Material.Id == "lasca_ferrugem"))
            {
                Assert.That(chip.Amount, Is.EqualTo(1));
                Assert.That(chip.transform.position.y - foot.y, Is.InRange(-0.6f, 0.6f), "It hangs in the air or went into the ground.");
            }
            for (var i = 0; i < 4; i++) Swing(figure, true, false);
            yield return new WaitForSeconds(1f);
            Assert.That(Rust(foot), Is.EqualTo(2), "Nothing more until two hours have been played.");
            yield return new WaitForSeconds(5f);
            Assert.That(figure.Lean, Is.LessThan(1.5f), "It never comes to rest.");
        }

        [UnityTest]
        public IEnumerator ABladeCutsItAndAnotherComesInSevenDays()
        {
            var figure = Scarecrow.All[0];
            var before = figure.Look;
            var hero = RegionWorld.Current.Motor;
            var pieces = LooseProps.Current.Pieces;
            Swing(figure, true, true);
            yield return null;
            Assert.That(figure.State.Standing, Is.False);
            Assert.That(figure.Solid.enabled, Is.False, "The hero would stop at nothing.");
            Assert.That(LooseProps.Current.Pieces - pieces, Is.GreaterThan(12));
            Assert.That(Rust(figure.transform.position), Is.Zero, "A blade loosens no rust.");
            Assert.That(Swing(figure, true, true), Is.Zero, "There is nothing left to strike.");

            hero.StandAt(figure.transform.position + new Vector3(3f, 1f, 0f), 0f);
            AtmosphereController.Current.Sleep(8f * 24f);
            yield return new WaitForSeconds(1.6f);
            Assert.That(figure.State.Standing, Is.False, "It must not spring up before the hero's eyes.");
            hero.StandAt(RegionWorld.Current.SpawnPoint + Vector3.up, 0f);
            yield return new WaitForSeconds(2.2f);
            Assert.That(figure.State.Standing, "Eight days later and out of sight there should be another.");
            Assert.That(figure.Solid.enabled);
            Assert.That(figure.Look.Unlike(before));
        }

        private static ElementalImpact Thrown(Vector3 at, Vector3 way, WeaponDefinition weapon) =>
            new ElementalImpact { Position = at, Radius = 0.4f, Damage = 5f, Force = 3f, Direction = way, Weapon = weapon };

        [UnityTest]
        public IEnumerator AThrownSwordCutsAndAnArrowOnlyShakes()
        {
            Scarecrow first = Scarecrow.All[0], second = Scarecrow.All[1];
            var way = first.transform.forward;
            // Far from the camera it does not sway.
            RegionWorld.Current.Motor.StandAt(first.transform.position - way * 6f + Vector3.up, 0f);
            yield return new WaitForSeconds(0.2f);
            ImpactResolver.Resolve(Thrown(first.transform.position + Vector3.up * 1.2f - way * 0.2f, way, null));
            yield return new WaitForSeconds(0.12f);
            Assert.That(first.State.Standing);
            Assert.That(first.Lean, Is.GreaterThan(0.4f));
            Assert.That(Rust(first.transform.position), Is.Zero, "An arrow loosens no rust.");
            ImpactResolver.Resolve(Thrown(first.transform.position + Vector3.up * 1.2f - way * 0.2f, way, WeaponCatalog.ForTier(WeaponClass.OneHanded, 2)));
            Assert.That(first.State.Standing, Is.False);

            way = second.transform.forward;
            ImpactResolver.Resolve(Thrown(second.transform.position + Vector3.up * 1.2f - way * 0.2f, way, WeaponCatalog.ForTier(WeaponClass.OneHanded, 0)));
            Assert.That(second.State.Standing, "A stick does not cut, not even thrown.");
            Assert.That(Rust(second.transform.position), Is.EqualTo(2));

            var ladder = FruitLadder.All[0];
            way = ladder.transform.forward;
            var at = ladder.Solid.ClosestPoint(ladder.transform.position + Vector3.up * 1.2f - way * 3f);
            ImpactResolver.Resolve(Thrown(at, way, WeaponCatalog.ForTier(WeaponClass.Spear, 2)));
            Assert.That(ladder.Frames.Any(f => f.Cut), "A thrown spear should cut it.");
        }

        private static IEnumerator Run(FruitLadder ladder, float speed, float seconds)
        {
            var world = RegionWorld.Current;
            var way = ladder.transform.forward;
            var from = ladder.transform.position - way * 3.2f;
            from.y = world.Origin.y + world.Field.Height(from.x - world.Origin.x, from.z - world.Origin.z) + 0.05f;
            world.Motor.StandAt(from, Quaternion.LookRotation(way).eulerAngles.y);
            world.Motor.CameraRig.Face(Quaternion.LookRotation(way).eulerAngles.y);
            yield return new WaitForSeconds(0.3f);
            Zeldexile.Player.PlayerInputReader.ScriptedMove = new Vector2(0f, speed);
            yield return new WaitForSeconds(seconds);
            Zeldexile.Player.PlayerInputReader.ScriptedMove = Vector2.zero;
        }

        /// <summary>One whose way in is open, from three metres off.</summary>
        private static FruitLadder Reachable() => FruitLadder.All.First(l =>
        {
            var from = l.transform.position - l.transform.forward * 3.2f + Vector3.up * 0.9f;
            return !Physics.Raycast(l.transform.position + Vector3.up * 3.4f, Vector3.up, 9f) && !Physics.CheckSphere(from, 0.4f)
                && Physics.SphereCast(from, 0.3f, l.transform.forward, out var hit, 3.2f) && hit.collider == l.Solid;
        });

        [UnityTest]
        public IEnumerator WalkingStopsAtTheLadderAndRunningTakesItDown()
        {
            var ladder = Reachable();
            yield return Run(ladder, 0.45f, 3.2f);
            Assert.That(ladder.Standing, "It fell to a walk.");
            Assert.That(Vector3.ProjectOnPlane(RegionWorld.Current.Motor.transform.position - ladder.transform.position, Vector3.up).magnitude, Is.InRange(0.5f, 1.8f), "He should have come to a stop against it.");
            yield return Run(ladder, 1f, 1.6f);
            Assert.That(ladder.Standing, Is.False, "It stood in the way of a run.");
            yield return new WaitForSeconds(2.5f);
            foreach (var frame in ladder.Frames)
            {
                Assert.That(frame.Rises, Is.LessThan(0.6f), "It leans on nothing.");
                Assert.That(frame.Body.worldCenterOfMass.y - ladder.transform.position.y, Is.InRange(-0.5f, 1.2f));
            }
        }

        [UnityTest]
        public IEnumerator ABladeCutsAPieceOfTheLadder()
        {
            var ladder = FruitLadder.All[0];
            Vector3 way = ladder.transform.forward, chest = ladder.transform.position - way * 1.3f + Vector3.up * 1.2f;
            var length = ladder.Frames.Sum(f => f.Staves.Sum(s => s.Length));
            Assert.That(LooseProp.Swing(chest, way, chest + way * 0.8f, 0.8f, true, 1f, true), Is.EqualTo(1));
            yield return null;
            Assert.That(ladder.Standing, Is.False);
            Assert.That(ladder.Frames.Count, Is.GreaterThanOrEqualTo(3), "Nothing came off.");
            Assert.That(ladder.Frames.Any(f => f.Staves.Any(s => s.CutA || s.CutB)));
            Assert.That(ladder.Frames.Sum(f => f.Staves.Sum(s => s.Length)), Is.InRange(length * 0.85f, length + 0.01f), "Wood appeared or vanished.");
            // Every other one too, wherever it stands: by a wall the top once landed on its cut ends and stood there.
            foreach (var other in FruitLadder.All.Skip(1).ToArray())
            {
                way = other.transform.forward;
                chest = other.transform.position - way * 1.3f + Vector3.up * 1.2f;
                if (LooseProp.Swing(chest, way, chest + way * 0.8f, 0.8f, true, 1f, true) == 0) other.Struck(way, chest, chest + way * 0.8f, 0.8f, true, true, 1f);
            }
            yield return new WaitForSeconds(5f);
            foreach (var one in FruitLadder.All)
            foreach (var frame in one.Frames.Where(f => f.Cut))
                Assert.That(frame.Rises, Is.LessThan(0.75f), $"A cut piece still stands at {one.transform.position}");
            foreach (var frame in ladder.Frames) Assert.That(frame.Body.worldCenterOfMass.y - ladder.transform.position.y, Is.InRange(-0.5f, 1.6f));
        }

        /// <summary>Chopped again and again, from any side, nothing of it stays on its feet: not by a wall either.</summary>
        [UnityTest]
        public IEnumerator ChoppedToPiecesNoneStaysOnItsFeet([Values(0f, 60f, 120f, 180f, 240f, 300f)] float side)
        {
            var ladders = FruitLadder.All.ToArray();
            for (var blow = 0; blow < 7; blow++)
            {
                foreach (var one in ladders)
                {
                    var way = Quaternion.Euler(0f, side + blow * 9f, 0f) * one.transform.forward;
                    var at = one.Frames.Where(f => f != null).OrderByDescending(f => f.Rises).First().Body.worldCenterOfMass;
                    LooseProp.Swing(at - way * 0.9f, way, at, 0.8f, true, 1f, true);
                }
                yield return new WaitForSeconds(0.45f);
            }
            yield return new WaitForSeconds(4f);
            foreach (var one in ladders)
            {
                Assert.That(one.Standing, Is.False);
                foreach (var frame in one.Frames.Where(f => f != null))
                {
                    Assert.That(frame.Rises, Is.LessThan(0.75f), $"A piece still stands at {one.transform.position}, struck from {side}");
                    var middle = frame.Body.worldCenterOfMass;
                    var world = RegionWorld.Current;
                    var ground = world.Origin.y + world.Field.Height(middle.x - world.Origin.x, middle.z - world.Origin.z);
                    Assert.That(middle.y - ground, Is.InRange(-0.12f, 1.4f), $"Sunk or in the air at {middle}");
                }
            }
        }

        [UnityTest]
        public IEnumerator AStickRattlesTheLadderAndThenTopplesIt()
        {
            var ladder = FruitLadder.All[0];
            Vector3 way = ladder.transform.forward, chest = ladder.transform.position - way * 1.3f + Vector3.up * 1.2f;
            LooseProp.Swing(chest, way, chest + way * 0.8f, 0.8f, true, 1f);
            yield return new WaitForSeconds(0.2f);
            Assert.That(ladder.Standing, "One blow of a stick only shakes it.");
            Assert.That(ladder.Frames.Count, Is.EqualTo(2));
            for (var i = 0; i < 3; i++) LooseProp.Swing(chest, way, chest + way * 0.8f, 0.8f, true, 1f);
            Assert.That(ladder.Standing, Is.False, "Struck again and again, it goes over.");
            Assert.That(ladder.Frames.All(f => !f.Cut));
        }
    }
}
