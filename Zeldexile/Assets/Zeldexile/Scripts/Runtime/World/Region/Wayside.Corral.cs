using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>The pasture beside the tent of the hero: fence, gate, trough, the manger of the horse, the saddle on its trestle and the
    /// tent of the drover. The animals are of <see cref="Gameplay.CorralHerd"/>, the mud of PathRibbonBuilder.</summary>
    internal static partial class Wayside
    {
        private sealed partial class Place
        {
            private void Pasture()
            {
                var c = _craft;
                var corners = new (float x, float z)[Corral.Fence.Length];
                for (var i = 0; i < corners.Length; i++) corners[i] = (Corral.Fence[i].u, Corral.Fence[i].v);
                var feet = Run(corners);
                Raise("Cerca do curral", default, craft => craft.CattleFence(feet), null, 0.10f);
                CorralGate.Hang(_root, c.Spot(Corral.Hinge.u, Corral.Hinge.v), c.Spot(Corral.Latch.u, Corral.Latch.v), (craft, leaf) => Show(leaf, craft, "Tábuas da porteira"));

                Raise("Cocho do gado", Corral.Trough, craft => craft.CattleTrough(), null);
                var manger = Manger;
                Raise("Manjedoura e palanque", manger, craft => craft.HorseManger(), null);
                Raise("Cavalete da sela", Corral.Trestle, craft => craft.SaddleTrestle(), null);
                Saddle();
                Raise("Barraca do Rosalino", Corral.Tent, craft => craft.DroverTent(), null);

                c.Put(Corral.Bench.x, Corral.Bench.z, Corral.Bench.yaw, c.Bench, 0.9f);
                c.Put(3.7f, 9.1f, 40f, () => c.Barrel(true), 0.8f);
                c.Put(8.3f, 8.3f, 28f, () => c.Hay(3), 1.4f, 0.4f);
                c.Put(-2.5f, 6.75f, 10f, c.LampPost, 0.6f);
            }

            /// <summary>In front of the horse, looking as it does.</summary>
            private static Encampment.Piece Manger
            {
                get
                {
                    var (east, north) = Corral.Horse.Out(0f, Corral.Manger);
                    return new Encampment.Piece(east, north, Corral.Horse.Yaw);
                }
            }

            private void Saddle()
            {
                if (!PaintedModel.Load("sela_boiadeiro", "Tools/Curral/refaz.sh", out var file, out var paint)) return;
                var go = new GameObject("Sela do Rosalino");
                go.transform.SetParent(_root, false);
                // The lining of the saddle rests on the two poles; the stirrups hang beside them.
                go.transform.localPosition = Of(Corral.Trestle, 0f, CampCraft.TrestleTall + 0.047f - 0.235f, 0f);
                go.transform.localRotation = Quaternion.Euler(0f, Corral.Trestle.Yaw, 0f);
                var from = 0;
                var view = PaintedModel.Part("Couro da sela", go.transform, file.bytes, ref from, paint);
                Resources.UnloadAsset(file);
                var lod = go.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.012f, new Renderer[] { view }) });
                lod.RecalculateBounds();
            }
        }
    }
}
