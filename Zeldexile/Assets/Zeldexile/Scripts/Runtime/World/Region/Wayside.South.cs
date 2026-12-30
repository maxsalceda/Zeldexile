using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;

namespace Zeldexile.World.Region
{
    // The places of Mata da Juçara (SouthSites): the rest below the gorge, the fishing ranch, the hill of shells, the wreck,
    // the chapel the tide takes, the shrine of the river and the king of the forest.
    internal static partial class Wayside
    {
        private sealed partial class Place
        {
            private static readonly Color Acai = new Color(0.17f, 0.09f, 0.20f, 0.3f);
            private static readonly Color PaintBlue = new Color(0.13f, 0.34f, 0.50f, 0f), PaintRed = new Color(0.70f, 0.22f, 0.12f, 0f);
            private static readonly Color PaintTeal = new Color(0.10f, 0.38f, 0.40f, 0f), PaintWhite = new Color(0.88f, 0.84f, 0.74f, 0f), PaintGold = new Color(0.86f, 0.60f, 0.18f, 0f);

            /// <summary>Pieces too small to be seen from afar: a mesh of their own that leaves early.</summary>
            private CampCraft _small;

            private static string SouthName(ValleySiteKind kind)
            {
                switch (kind)
                {
                    case ValleySiteKind.GorgeRest: return "Pouso da Garganta";
                    case ValleySiteKind.ForestKing: return "Jequitibá-Rei";
                    case ValleySiteKind.ShellMound: return "Sambaqui Grande";
                    case ValleySiteKind.FishingRanch: return "Rancho de pesca";
                    case ValleySiteKind.BastiaoBoat: return "Barco de Bastião";
                    case ValleySiteKind.Shipwreck: return "Barco encalhado";
                    case ValleySiteKind.IslandLookout: return "Mirante da Ilha";
                    case ValleySiteKind.TideChapel: return "Capela da Maré";
                    case ValleySiteKind.JungleShrine: return "Santuário do Remanso";
                    case ValleySiteKind.HiddenHollow: return "Recanto da mata";
                    case ValleySiteKind.GathererCamp: return "Pouso dos coletores";
                    case ValleySiteKind.SwallowedWall: return "Muro engolido";
                    case ValleySiteKind.WaysideSeat: return "Banco da trilha";
                    case ValleySiteKind.BeachedCanoe: return "Canoa na areia";
                    default: return null;
                }
            }

            /// <summary>A piece of a ruin with creepers on it. Its foot is sunk where the ground falls away.</summary>
            private void Ruin(string name, float x, float z, float yaw, float scale = 1f, float sink = 0.05f, float ivy = 0f, Quaternion? tilt = null)
            {
                var at = _craft.Spot(x, z, -sink);
                var turn = Quaternion.Euler(0f, _site.Yaw + yaw, 0f);
                var figure = name == "guardia" || name == "onca" || name == "capivara" || name == "coruja" || name == "cabeca" || name == "mao";
                var stone = Sculptures.Place(name, _root, figure ? _kit.Carved : _kit.Stone, _root.position + at, turn * (tilt ?? Quaternion.identity), scale);
                if (stone == null) return;
                var far = Sculptures.Get(name).far;
                var size = far.bounds.size * scale;
                float length = Mathf.Max(size.x, size.z), breadth = Mathf.Min(size.x, size.z);
                var along = turn * (size.x >= size.z ? Vector3.right : Vector3.forward);
                var count = Mathf.Max(1, Mathf.RoundToInt((length - breadth) / 1.8f));
                for (var i = 0; i < count && name != "lajes"; i++)
                {
                    var p = along * (count == 1 ? 0f : ((float)i / (count - 1) - 0.5f) * (length - breadth));
                    _world.AddContact(_site.U + at.x + p.x, _site.V + at.z + p.z, Mathf.Clamp(breadth * 0.75f, 0.9f, 3f), 0.5f);
                }
                if (ivy > 0f) CliffGarden.Drape(_world, stone, far, ivy);
            }

            private bool BuildSouth()
            {
                if (SouthName(_site.Kind) == null) return false;
                var c = _craft;
                _small = new CampCraft(_world, _root.position, Mathf.RoundToInt(_site.U + _site.V));
                _small.Face(_site.Yaw);
                switch (_site.Kind)
                {
                    case ValleySiteKind.GorgeRest:
                        // The road passes to the west, in front; the forest opens to the south, on the left hand.
                        Fire(0f, 0.4f);
                        c.Put(4.6f, -2.4f, -24f, () => c.Awning(4.4f, 3.2f, CloudWhite, BrickRed), 2.6f);
                        c.Put(4.5f, -2.6f, -24f, () => c.Table(1.9f), 0f);
                        c.Put(3.6f, -1.5f, 0f, c.Stool, 0.4f);
                        c.Put(5.9f, -1.9f, 0f, c.Stool, 0.4f);
                        c.Put(-1.6f, -5.6f, 6f, () => c.RidgeTent(DeepTeal, Gold), 2.2f);
                        c.Put(7.4f, 3.0f, 112f, () => c.Cart(true), 2.2f);
                        c.Put(-2.2f, 1.9f, 58f, c.Bench, 1.1f);
                        c.Put(1.0f, -2.1f, 14f, c.Bench, 1.1f);
                        c.Put(7.2f, -4.4f, 0f, () => c.Barrel(true), 0.8f);
                        c.Put(6.6f, -5.2f, 40f, () => c.SackPile(3, Nut), 1f);
                        c.Put(2.4f, -5.0f, 20f, c.Pots, 0.9f);
                        c.Put(3.0f, 6.0f, 176f, c.HitchingRail, 1.2f);
                        c.Put(5.2f, 5.6f, 30f, () => c.Hay(2), 1.3f);
                        c.Put(-4.0f, 5.4f, 0f, () => c.Mast(3.9f, true), 0.6f);
                        c.Put(-6.6f, 0.4f, -96f, c.Bench, 1.1f);
                        c.Put(-7.9f, 2.0f, -98f, c.Spyglass, 0.8f);
                        break;

                    case ValleySiteKind.ForestKing:
                        King();
                        break;

                    case ValleySiteKind.ShellMound:
                        // The side towards the trail and the sea is the one that fell.
                        const float bank = 13.6f;
                        var foot = c.Spot(0f, bank).y;
                        c.Put(0f, bank, 0f, () => c.ShellBank(13f, 3.3f, (x, z) => c.Spot(x, bank + z).y - foot), 0f);
                        c.Put(-9.6f, 13.0f, 20f, () => c.ShellHeap(1.15f, 0.62f), 1.4f, 0.5f);
                        c.Put(8.6f, 14.0f, 70f, () => c.ShellHeap(0.85f, 0.45f), 1.1f, 0.5f);
                        c.Put(1.6f, 17.0f, -30f, () => c.ShellHeap(0.7f, 0.34f), 0.9f, 0.5f);
                        _small.Strew(0f, 0f, 17.5f, 15.5f, 1500);
                        _small.Strew(0f, 16.4f, 9f, 2.8f, 420, 0.08f, 0.22f);
                        break;

                    case ValleySiteKind.FishingRanch:
                        Ranch();
                        break;

                    case ValleySiteKind.BastiaoBoat:
                        c.Put(-1.4f, -3.2f, 24f, c.AnchorStump, 2.2f, 0.4f);
                        c.Put(1.5f, 2.3f, 206f, () => c.Skiff(PaintBlue, PaintWhite), 0f, 0.9f, 1f, -0.05f);
                        c.Mooring(c.Spot(-0.5f, -2.5f, 0.95f), c.Spot(0.7f, 0.55f, 0.66f), 0.42f);
                        c.Put(3.6f, -0.6f, 30f, () => c.Driftwood(2.4f), 0f, 0.6f);
                        c.Put(-3.4f, 0.8f, 12f, () => c.Crate(Orange, 0.55f, 0.4f, 0.28f, false), 0.6f, 0.8f);
                        _small.Strew(0f, 2f, 5.5f, 4f, 130, 0.05f, 0.13f);
                        break;

                    case ValleySiteKind.Shipwreck:
                        c.Put(0f, 0f, 0f, c.WreckAshore, 0f);
                        c.Put(-5.6f, -2.2f, 38f, () => c.Barrel(), 0.8f, 0.8f);
                        c.Put(-6.4f, 1.4f, 70f, () => c.Crate(Orange, 0.62f, 0.44f, 0.3f, false), 0.8f, 0.8f);
                        c.Put(-5.2f, 5.0f, 120f, () => c.Driftwood(3.0f), 0f, 0.7f);
                        c.Put(5.6f, 3.4f, 20f, () => c.Driftwood(2.2f), 0f, 0.7f);
                        c.Put(-4.4f, -6.4f, -20f, () => c.Driftwood(1.8f), 0f, 0.7f);
                        _small.Strew(0f, 0f, 9f, 11f, 260, 0.05f, 0.14f);
                        break;

                    case ValleySiteKind.IslandLookout:
                        c.Put(0.5f, 2.9f, 0f, c.Spyglass, 0.8f);
                        c.Put(-1.9f, 0.9f, 12f, c.Bench, 1.1f);
                        c.Put(2.7f, 1.2f, -14f, c.Bench, 1.1f);
                        c.Put(3.6f, -2.4f, 0f, () => c.Mast(4.4f, true), 0.6f);
                        Carve("coruja", -3.6f, -1.6f, 16f, 1.05f, 0.05f, 1.3f);
                        break;

                    case ValleySiteKind.TideChapel:
                        Chapel();
                        break;

                    case ValleySiteKind.JungleShrine:
                        Ruin("lajes", 0f, 4.4f, 12f, 0.95f, 0.04f);
                        Ruin("escadaria", 0f, -1.4f, 0f, 0.86f, 0.10f, 0.4f);
                        Ruin("cabeca", 0f, -3.9f, 4f, 2.75f, 0.6f, 0.7f, Quaternion.Euler(13f, 0f, -22f));
                        Ruin("coluna", -5.2f, -3.8f, 20f, 1.25f, 0.12f, 0.6f);
                        Ruin("coluna", 5.4f, -3.2f, 200f, 1.05f, 0.2f, 0.7f, Quaternion.Euler(4f, 0f, -7f));
                        Ruin("onca", -4.5f, 2.2f, 14f, 0.82f, 0.06f);
                        Ruin("onca", 4.5f, 2.2f, -14f, 0.82f, 0.06f);
                        Ruin("tambor", 6.4f, 0.6f, 60f, 0.95f, 0.25f, 0.5f, Quaternion.Euler(82f, 0f, 0f));
                        Ruin("muro", -7.2f, -6.6f, 38f, 1f, 0.25f, 0.9f);
                        c.Put(0f, 1.7f, 0f, c.Offerings, 1f);
                        break;

                    case ValleySiteKind.HiddenHollow:
                        Ruin("megalito", -1.7f, -2.6f, 14f, 1.15f, 0.2f, 1.2f, Quaternion.Euler(5f, 0f, -9f));
                        Ruin("megalito", 1.9f, -2.3f, -20f, 1.0f, 0.25f, 1.2f, Quaternion.Euler(4f, 0f, 12f));
                        Ruin("megalito", -3.7f, -0.3f, 60f, 0.72f, 0.3f, 1f, Quaternion.Euler(0f, 0f, -14f));
                        Ruin("tambor", 3.4f, 0.4f, 30f, 0.8f, 0.3f, 0.6f);
                        // The jungle closes around it; only from the side of the cleft does one see in.
                        foreach (var (x, z, model, yaw, size) in new[]
                        {
                            (-5.8f, -5.4f, "figueira_0", 40f, 0.92f), (0.6f, -8.0f, "jequitiba_0", 130f, 0.95f), (6.6f, -5.2f, "arvore_copa_1", 250f, 1.05f),
                            (-8.0f, 1.2f, "arvore_copa_2", 310f, 1.0f), (8.2f, 1.6f, "sapucaia_0", 80f, 0.95f), (-4.9f, 6.6f, "arvore_copa_0", 15f, 0.9f), (5.6f, 7.6f, "figueira_0", 200f, 0.78f)
                        })
                        {
                            var trunk = c.Spot(x, z);
                            _world.PlantTree(model, _site.U + trunk.x, _site.V + trunk.z, yaw, size);
                        }
                        foreach (var (x, z, size) in new[] { (-2.9f, 1.9f, 1.25f), (3.1f, 2.4f, 1.1f), (-4.6f, -2.2f, 1.4f), (4.4f, -1.6f, 1.3f), (-1.3f, 4.4f, 1.0f), (0.3f, -4.2f, 1.5f), (5.6f, 4.2f, 1.2f), (-6.4f, 3.8f, 1.35f) })
                        {
                            var fern = c.Spot(x, z);
                            _world.Nature.Add(_world.Kind("samambaia_1"), Matrix4x4.TRS(_root.position + fern, Quaternion.Euler(0f, x * 131f, 0f), Vector3.one * size), size);
                        }
                        TrialChest.Place(_root, _root.position + c.Spot(0.1f, -1.2f), _site.Yaw + 4f, "Recanto da mata", WeaponClass.TwoHanded, 3, "topazio");
                        break;

                    case ValleySiteKind.GathererCamp:
                        Fire(0.4f, 1.0f);
                        c.Put(-2.8f, -2.6f, 16f, c.PalmShelter, 2.2f);
                        c.Put(3.6f, -2.0f, -32f, () => c.HarvestTray(Acai), 1.4f, 0.6f);
                        c.Put(3.4f, 1.6f, -70f, c.Bench, 1.1f, 0.6f);
                        c.Put(1.5f, -3.6f, 0f, () => c.Basket(Acai), 0.7f, 0.7f);
                        c.Put(2.3f, -3.9f, 40f, () => c.Basket(Acai), 0.7f, 0.7f);
                        c.Put(4.9f, -0.4f, 30f, () => c.Basket(Nut), 0.7f, 0.7f);
                        c.Put(-2.4f, 2.6f, 74f, c.LogPile, 1.4f, 0.6f, 0.62f);
                        c.Put(-5.2f, 0.4f, 100f, () => c.Ladder(2.7f), 0.8f);
                        break;

                    case ValleySiteKind.SwallowedWall:
                        Ruin("muralha", 0.4f, -2.6f, 4f, 1f, 0.35f, 1.3f, Quaternion.Euler(-3f, 0f, 1.5f));
                        Ruin("muro", -6.0f, 0.4f, 66f, 0.95f, 0.4f, 1.2f);
                        Ruin("coluna", 4.8f, 1.2f, 40f, 1f, 0.3f, 0.8f, Quaternion.Euler(0f, 0f, 11f));
                        Ruin("tambor", 2.2f, 2.4f, 76f, 0.9f, 0.3f, 0.5f, Quaternion.Euler(84f, 0f, 0f));
                        break;

                    case ValleySiteKind.WaysideSeat:
                        c.Put(0f, 0f, 0f, c.Bench, 1.1f);
                        Ruin("coluna", -2.0f, -0.8f, 30f, 0.8f, 0.15f, 0.8f);
                        c.Put(1.9f, -0.5f, 24f, () => c.Ribbons(2.5f, 13), 0.6f);
                        break;

                    case ValleySiteKind.BeachedCanoe:
                        // On the west trail a canoe and nets; on the southern one, the fish of the day.
                        if (_site.U < 400f)
                        {
                            c.Put(0.6f, 0.6f, 24f, () => c.Canoe(PaintGold), 1.6f, 0.9f);
                            c.Put(-2.6f, -1.6f, 18f, () => c.NetFrame(2.6f), 1.2f, 0.4f);
                            c.Put(3.0f, -1.8f, 0f, () => c.Basket(Nut, false), 0.6f, 0.7f);
                        }
                        else
                        {
                            c.Put(0.4f, 1.2f, -62f, () => c.Skiff(PaintTeal, PaintGold), 1.4f, 0.9f);
                            c.Put(-2.4f, -1.8f, 24f, c.FishRack, 1.2f, 0.4f);
                            c.Put(3.2f, -1.4f, 70f, () => c.Driftwood(2.6f), 0f, 0.6f);
                        }
                        _small.Strew(0f, 0f, 4.6f, 4.2f, 90, 0.05f, 0.13f);
                        break;
                }

                Mount(_root, _small.Solid, _kit.Wood, "Conchas", 0.22f, false);
                return true;
            }

            /// <summary>The tallest tree of the forest, standing on walls of its own wood.</summary>
            private void King()
            {
                const float scale = 2.05f, trunk = 1.64f;
                _world.PlantGiant("jequitiba_1", _site.U, _site.V, 205f, scale);
                var foot = _root.position;
                float Soil(float x, float z) => _world.Origin.y + _world.Field.Height(foot.x + x - _world.Origin.x, foot.z + z - _world.Origin.z) - foot.y;
                var walls = new List<StylizedTree.ButtressWall>();
                // The trail comes from the northeast.
                var mesh = RegionAssets.Own(_root.gameObject, StylizedTree.Buttresses("raizes_do_rei", trunk, Mathf.Atan2(5f, 7f), 12, Soil, walls));
                var kind = _world.Nature.AddKind(new InstancedNature.Kind { Name = "raizes_do_rei", Near = mesh, Painted = true, Outline = false, WindStrength = 0f, DrawDistance = 340f });
                _world.Nature.Add(kind, Matrix4x4.Translate(foot), 9f);
                var solids = new GameObject("Raízes").transform;
                solids.SetParent(_root, false);
                foreach (var wall in walls)
                {
                    var box = new GameObject("Raiz").AddComponent<BoxCollider>();
                    box.transform.SetParent(solids, false);
                    box.transform.localPosition = wall.Middle;
                    box.transform.localRotation = wall.Turn;
                    box.size = wall.Size;
                    box.gameObject.isStatic = true;
                }
                for (var i = 0; i < 9; i++)
                {
                    var a = i * 0.698f + 0.2f;
                    _world.AddContact(_site.U + Mathf.Cos(a) * 3.6f, _site.V + Mathf.Sin(a) * 3.6f, 2.6f, 0.5f);
                }
            }

            /// <summary>The yard of the people of the boats, between their house and the sea.</summary>
            private void Ranch()
            {
                var c = _craft;
                Fire(-1.0f, -3.4f);
                c.Put(-3.6f, -2.6f, 72f, c.Bench, 1.1f, 0.6f);
                c.Put(0.6f, -5.9f, -8f, c.Bench, 1.1f, 0.6f);
                c.Put(-7.2f, -7.4f, 14f, () => c.Awning(4.6f, 3.4f, DeepTeal, CloudWhite), 2.4f);
                c.Put(-7.2f, -7.6f, 14f, () => c.Table(2.0f), 0f);
                c.Put(-6.2f, -6.4f, 0f, c.Stool, 0.4f);
                c.Put(-8.7f, -6.2f, 0f, c.Stool, 0.4f);
                c.Put(6.2f, -8.0f, -18f, () => c.RidgeTent(BrickRed, CloudWhite), 2.2f, 0.5f);
                c.Put(10.6f, -5.2f, -44f, () => c.RidgeTent(CloudWhite, DeepTeal), 2.2f, 0.5f);
                c.Put(6.4f, 1.4f, 8f, c.FishRack, 1.3f, 0.4f);
                c.Put(9.8f, 2.4f, -22f, c.FishRack, 1.3f, 0.4f);
                c.Put(-8.0f, 1.6f, 14f, () => c.NetFrame(3.4f), 1.4f, 0.4f);
                c.Put(-12.0f, -0.6f, 40f, () => c.NetFrame(2.8f), 1.3f, 0.4f);
                c.Put(6.0f, 8.4f, 24f, () => c.Canoe(PaintTeal), 1.5f, 0.9f);
                c.Put(8.9f, 7.8f, 38f, () => c.Canoe(PaintGold), 1.5f, 0.9f);
                c.Put(-6.4f, 7.8f, -14f, () => c.Skiff(PaintWhite, PaintRed), 1.5f, 0.9f);
                c.Put(3.0f, -8.8f, 0f, () => c.Barrel(true), 0.8f);
                c.Put(3.7f, -8.2f, 0f, () => c.Barrel(), 0.8f);
                c.Put(-3.9f, 2.9f, 20f, () => c.Basket(Nut, false), 0.6f, 0.7f);
                c.Put(-4.7f, 3.3f, 0f, () => c.Basket(Nut, false), 0.6f, 0.7f);
                c.Put(3.7f, 3.0f, 34f, () => c.Crate(Orange, 0.62f, 0.44f, 0.3f, false), 0.8f, 0.7f);
                c.Put(-1.6f, 9.4f, 0f, () => c.Mast(4.4f, true), 0.6f);
                c.Put(-11.4f, -9.6f, 62f, () => c.Washing(4.4f), 0.8f);
                c.Put(11.6f, 8.6f, 70f, () => c.Driftwood(2.8f), 0f, 0.6f);
                // The pier starts on firm sand and ends where a boat floats.
                const float shore = 13.5f, length = 27f;
                var foot = c.Spot(1.2f, shore).y;
                var deck = LakeLevel + 0.85f - foot;
                c.Put(1.2f, shore, 0f, () => c.Pier(length, deck, (x, z) => c.Spot(1.2f + x, shore + z).y - foot), 0f);
                Moored(3.2f, shore + 21.5f, 5f, PaintRed);
                Moored(-0.9f, shore + 18.0f, -4f, PaintBlue, true);
                Moored(9.5f, shore + 14.5f, 62f, PaintTeal);
                _small.Strew(0f, 6f, 13f, 9f, 320, 0.05f, 0.14f);
            }

            /// <summary>A house of the Order between the jungle and the tide: arches under creepers, a bell that fell and never
            /// rang again, and the tower standing in the sea.</summary>
            private void Chapel()
            {
                Ruin("lajes", 0f, -5.4f, 40f, 0.96f, 0.05f);
                Ruin("lajes", 0.2f, 4.0f, 12f, 0.94f, 0.06f);
                Ruin("nave", -5.4f, -3.0f, 90f, 0.92f, 0.10f, 1.1f);
                Ruin("nave", 5.5f, -3.6f, -90f, 0.92f, 0.16f, 1.3f);
                Ruin("muralha", 0f, -10.6f, 0f, 1.08f, 0.10f, 1.3f);
                Ruin("altar", 0f, -7.6f, 10f, 1f, 0.06f);
                Ruin("arcada", 0f, 6.6f, 0f, 1.25f, 0.16f, 0.9f);
                Ruin("muro", 9.8f, 4.6f, 64f, 1.1f, 0.3f, 0.9f);
                Ruin("muro", -10.4f, 6.4f, -40f, 1.05f, 0.45f, 0.6f);
                Ruin("sinocaido", 3.3f, 13.2f, 34f, 1.05f, 0.42f, 0f, Quaternion.Euler(6f, 0f, -8f));
                // The nave went on towards the sea; the sand has more of it each year.
                Ruin("coluna", -4.6f, 13.0f, 20f, 1.25f, 0.35f, 0.4f);
                Ruin("coluna", 5.0f, 18.6f, 140f, 1.2f, 0.75f, 0f, Quaternion.Euler(0f, 0f, 9f));
                Ruin("coluna", -4.4f, 21.6f, 70f, 1.2f, 1.0f, 0f, Quaternion.Euler(-8f, 0f, 5f));
                Ruin("coluna", 4.4f, 28.4f, 10f, 1.25f, 1.3f, 0f, Quaternion.Euler(6f, 0f, 12f));
                Ruin("tambor", 0.8f, 24.6f, 30f, 1.1f, 0.4f, 0f, Quaternion.Euler(83f, 0f, 10f));
                Ruin("tambor", -6.6f, 30.0f, 70f, 1.05f, 0.35f);
                Ruin("torre", -8.5f, 47.0f, 200f, 1f, 2.4f, 0.5f, Quaternion.Euler(4f, 0f, -6f));
                _small.Strew(0f, 22f, 9f, 9f, 200, 0.05f, 0.14f);
            }
        }
    }
}
