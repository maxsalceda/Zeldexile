using System;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain.Regions;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.World.Region
{
    /// <summary>The camp around the first fire: the tent of the witch, the forge, the wagon of valuables, the stump by the
    /// fire and the corner of the fruit.</summary>
    internal static partial class Wayside
    {
        private sealed partial class Place
        {
            private int _raised;

            /// <summary>One piece of the camp as an object of its own, so each is drawn and lit by itself.</summary>
            private Transform Raise(string name, Encampment.Piece piece, Action<CampCraft> build, CampAir air, float near = 0.13f, float reach = 7.5f)
            {
                var root = new GameObject(name).transform;
                root.SetParent(_root, false);
                var craft = new CampCraft(_world, _root.position, 700 + 31 * ++_raised) { Loosens = true, Wear = _craft.Wear };
                craft.Put(piece.East, piece.North, piece.Yaw, () => build(craft), 0f);
                Finish(root, craft, name, near, air, reach);
                return root;
            }

            private void Finish(Transform root, CampCraft craft, string name, float near, CampAir air, float reach)
            {
                Solidify(root, craft, _root.position);
                var (far, fine) = craft.Sift();
                Mount(root, far, _kit.Wood, name, 0.007f, true);
                Mount(root, fine, _kit.Wood, name + " (miudezas)", near, true);
                Mount(root, craft.Haze, _kit.Air, "Sombra de contato", 0.11f, false);
                Mount(root, craft.Halos, _kit.Air, "Halos", 0.006f, false);
                Mount(root, craft.Flames, FireLook.Flames, "Labaredas", 0.02f, false);
                foreach (var lamp in craft.Lamps) Light(lamp, reach);
                foreach (var flue in craft.Chimneys) air.Smoke.Add(FireLook.Chimney(root, flue));
            }

            /// <summary>A point of a piece in the axes of the site, at a height over its floor.</summary>
            private Vector3 Of(Encampment.Piece piece, float right, float height, float front)
            {
                var (east, north) = piece.Out(right, front);
                return new Vector3(east, _craft.Spot(piece.East, piece.North).y + height, north);
            }

            private Light Glow(string name, Vector3 at, Color colour, float range)
            {
                var light = new GameObject(name).AddComponent<Light>();
                light.transform.SetParent(_root, false);
                light.transform.localPosition = at;
                light.type = LightType.Point;
                light.color = colour;
                light.range = range;
                light.intensity = 0f;
                light.shadows = LightShadows.None;
                return light;
            }

            private void Camp()
            {
                var c = _craft;
                var air = _root.gameObject.AddComponent<CampAir>();
                air.Eye = _kit.Night.Eye;

                Raise("Tenda da Matinta", Encampment.Witch, craft => craft.GreatTent(), air);
                DoorCurtain.Hang(_root, Of(Encampment.Witch, 0f, 0f, CampCraft.DoorRail.z), Encampment.Witch.Yaw, _kit.Wood);
                Raise("Ferraria do Jorge", Encampment.Forge, craft => craft.Smithy(), air);
                AtabaqueDrum.Stand(_root, Of(Encampment.Forge, CampCraft.DrumAt.x, CampCraft.DrumAt.y, CampCraft.DrumAt.z), Encampment.Forge.Yaw);
                Raise("Carroça da Carmem", Encampment.Wagon, craft => craft.TreasureWagon(), air, 0.10f, 4.4f);
                Raise("Toco do Pai Justino", Encampment.Stump, craft => craft.ElderStump(), air);
                Raise("Frutas do Cosme", Encampment.Fruit, craft => craft.FruitCorner(), air, 0.05f);
                Raise("Barraca do Justino e do Cosme", Encampment.Family, craft => craft.FamilyTent(), air);
                Raise("Barraca da Carmem", Encampment.Solo, craft => craft.SoloTent(), air);
                Raise("Tenda do herói", Encampment.Hero, craft => craft.HeroTent(), air, 0.10f, 6f);
                var chest = CampCraft.HeroChestAt;
                HeroChest.Stand(_root, Of(Encampment.Hero, chest.x, CampCraft.HeroFloor, chest.z), Encampment.Hero.Yaw + CampCraft.HeroChestYaw);
                var bed = new GameObject("Cama do herói").AddComponent<RestSpot>();
                bed.transform.SetParent(_root, false);
                bed.transform.localPosition = Of(Encampment.Hero, CampCraft.HeroBedside.x, 0f, CampCraft.HeroBedside.z);
                bed.Range = 1.35f;
                bed.House = Encampment.HeroBed;

                Raise("Coisas da Chiquinha", Encampment.Braider, craft => craft.BraiderGoods(), air, 0.10f, 5.5f);
                BraiderTent.Stand(_root, Of(Encampment.Braider, 0f, 0f, 0f), Encampment.Braider.Yaw);
                Raise("Canto do Sereno", Encampment.Den, craft => craft.DogCorner(), air, 0.05f);

                // The steam of the potion rises straight; the light of the brew and of the coals breathes.
                var brew = Of(Encampment.Witch, 0f, 0.86f, 0.10f);
                air.Brew = Glow("Luz do caldeirão", brew + Vector3.up * 0.42f, new Color(0.35f, 1f, 0.72f), 4.6f);
                var steam = CampfireLook.Plume(_root, true);
                steam.name = "Vapor da poção";
                steam.transform.localPosition = brew;
                var main = steam.main;
                main.startColor = new Color(0.62f, 1f, 0.84f, 0.85f);
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
                var shape = steam.shape;
                shape.radius = 0.25f;
                air.Coals = Glow("Luz da forja", Of(Encampment.Forge, CampCraft.ForgeCoals.x + 0.25f, 1.28f, CampCraft.ForgeCoals.z + 0.35f), new Color(1f, 0.47f, 0.15f), 6.4f);

                Indoors.Add(new Indoors.Room
                {
                    Floor = _root.position + Of(Encampment.Witch, 0f, 0f, 0f), Yaw = Encampment.Witch.Yaw,
                    Half = new Vector3(2.50f, 2.05f, 2.50f), Rise = 2.0f, Daylight = 0.95f, Warmth = 0.85f
                });
                Indoors.Add(new Indoors.Room
                {
                    Floor = _root.position + Of(Encampment.Forge, 0f, 0f, 0f), Yaw = Encampment.Forge.Yaw,
                    Half = new Vector3(CampCraft.ForgeWide - 0.05f, 2.34f, CampCraft.ForgeDeep), Rise = 1.30f, AlongWidth = true, Daylight = 0.74f, Warmth = 1f
                });

                Indoors.Add(new Indoors.Room
                {
                    Floor = _root.position + Of(Encampment.Hero, 0f, 0f, 0f), Yaw = Encampment.Hero.Yaw,
                    Half = new Vector3(CampCraft.HeroWide, CampCraft.HeroWall, CampCraft.HeroDeep), Rise = CampCraft.HeroRidge - CampCraft.HeroWall, Daylight = 1.15f, Warmth = 0.9f
                });

                Indoors.Add(new Indoors.Room
                {
                    Floor = _root.position + Of(Encampment.Braider, 0f, 0f, 0f), Yaw = Encampment.Braider.Yaw,
                    Half = new Vector3(CampCraft.BraidWide, CampCraft.BraidWall, CampCraft.BraidDeep), Rise = CampCraft.BraidRidge - CampCraft.BraidWall, AlongWidth = true, Daylight = 1.15f, Warmth = 0.9f
                });

                // Little flags from mast to mast, lanterns by the ways in, wood and hay for whoever arrives.
                var masts = new[] { (-4.5f, 8.4f), (3.9f, 9.4f), (6.3f, 2.6f) };
                foreach (var (x, z) in masts) c.Put(x, z, 0f, () => c.Mast(4.4f), 0.5f);
                Vector3 Top(int k) => c.Spot(masts[k].Item1, masts[k].Item2, 4.25f);
                c.Flags(Top(0), Top(1), 0.60f);
                c.Flags(Top(1), Top(2), 0.55f);
                foreach (var lamp in Encampment.Lamps) c.Put(lamp.East, lamp.North, lamp.Yaw, c.LampPost, 0.6f);
                c.Put(4.9f, 11.4f, 74f, c.LogPile, 1.4f, 0.4f, 0.78f);
                c.Put(-2.6f, 15.4f, 20f, () => c.Hay(3), 1.4f, 0.4f);
                c.Put(-3.2f, 9.6f, 0f, () => c.Barrel(true), 0.8f);
                c.Put(5.2f, 5.2f, 34f, () => c.Barrel(), 0.8f);
                c.Put(11.9f, 6.0f, 20f, () => c.Crate(new Color(0.83f, 0.78f, 0.25f, 0.3f)), 0.8f);
                c.Put(-10.4f, 9.9f, 10f, c.Pots, 0.9f);
                // By the door of the hero: flowers, and wood under the eave.
                var (flowerEast, flowerNorth) = Encampment.Hero.Out(1.72f, 2.84f);
                c.Put(flowerEast, flowerNorth, 0f, () => c.FlowerBox(0f, true), 0.6f);
                var (woodEast, woodNorth) = Encampment.Hero.Out(3.02f, 0.9f);
                c.Put(woodEast, woodNorth, Encampment.Hero.Yaw + 90f, c.LogPile, 1.2f, 0f, 0.62f);
                foreach (var (model, at, scale) in Encampment.Jars) c.Put(at.East, at.North, at.Yaw, () => c.Jar(model), 0f, 0f, scale);
            }
        }

        /// <summary>Keeps the camp breathing: the light of the coals and of the potion, and smoke that follows the wind.</summary>
        internal sealed class CampAir : MonoBehaviour
        {
            internal Transform Eye;
            internal Light Brew, Coals;
            internal readonly List<ParticleSystem> Smoke = new List<ParticleSystem>();
            /// <summary>0..1, raised by each blow of the hammer or breath of the bellows.</summary>
            internal float Stoked;

            private void Update()
            {
                foreach (var column in Smoke) FireLook.Blow(column);
                var sky = AtmosphereController.Current;
                var night = sky == null ? 0f : Mathf.InverseLerp(0.26f, -0.07f, sky.SunHeight);
                var near = Eye == null ? 1f : Mathf.InverseLerp(62f, 42f, Vector3.Distance(Eye.position, transform.position));
                Coals.enabled = Brew.enabled = near > 0.002f;
                if (near <= 0.002f) return;
                Stoked = Mathf.MoveTowards(Stoked, 0f, Time.deltaTime * 0.8f);
                var pulse = Mathf.PerlinNoise(Time.time * 3.7f, 0.71f);
                Coals.intensity = near * Mathf.Lerp(0.85f, 1.75f, night) * (0.82f + 0.36f * pulse + 0.35f * Stoked);
                // Green to violet and back, too slowly to catch the eye.
                var turn = 0.5f + 0.5f * Mathf.Sin(Time.time * 0.21f);
                Brew.color = Color.Lerp(new Color(0.30f, 1f, 0.70f), new Color(0.62f, 0.50f, 1f), turn * 0.7f);
                Brew.intensity = near * Mathf.Lerp(0.75f, 1.30f, night) * (0.90f + 0.16f * Mathf.PerlinNoise(Time.time * 1.6f, 3.3f));
            }
        }
    }
}
