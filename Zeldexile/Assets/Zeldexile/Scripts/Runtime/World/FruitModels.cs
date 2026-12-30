using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Zeldexile.World
{
    /// <summary>The ten fruits, each in its own size: one sheet of paint and one material for all of them. The model is
    /// Art/Frutas/frutas.glb through Tools/Frutas/refaz.sh.</summary>
    internal static class FruitModels
    {
        internal sealed class Fruit
        {
            public Mesh Mesh;
            /// <summary>Height of the middle of the flesh over the ground, in metres: the radius with which it rolls.</summary>
            public float Middle;
            /// <summary>It lies on the ground (a pepper, a carrot) instead of sitting on it.</summary>
            public bool Lies => Mesh.bounds.size.y < 0.6f * Spread;
            public float Spread => Mathf.Max(Mesh.bounds.size.x, Mesh.bounds.size.z);
        }

        /// <summary>One fruit as bare numbers, to be laid by the dozen into the single mesh of a crate or a stall.</summary>
        internal sealed class Cut
        {
            public Vector3[] Points, Normals;
            public Vector2[] Marks;
            public int[] Triangles;
            /// <summary>Height of the middle of the flesh over the ground, in metres.</summary>
            public float Middle;
        }

        private static readonly int HeapPaint = Shader.PropertyToID("_ZxFruitPaint");
        private static Dictionary<string, Fruit> _all;
        private static Dictionary<string, Cut> _heaped;
        private static Material _skin;
        private static Texture2D _paint;

        private static Texture2D Paint => _paint != null ? _paint : _paint = Resources.Load<Texture2D>("Models/Props/frutas_cor");

        internal static Material Skin
        {
            get
            {
                if (_skin == null)
                    _skin = new Material(Shader.Find("Zeldexile/PaintedProp")) { name = "Frutas", mainTexture = Paint };
                return _skin;
            }
        }

        internal static bool TryFind(string id, out Fruit fruit)
        {
            if (_all == null) Load();
            if (!_all.TryGetValue(id, out fruit)) return false;
            if (fruit.Mesh != null) return true;
            // The editor drops the meshes between two runs without a new domain.
            Load();
            return _all.TryGetValue(id, out fruit);
        }

        /// <summary>Reads the light cuts and hands their paint to Camp.shader. Only on the main thread, before the houses
        /// are furnished: that is done on others, which may only look the cuts up.</summary>
        internal static void ReadyHeaps()
        {
            if (_heaped == null)
            {
                var all = new Dictionary<string, Cut>();
                foreach (var (name, one) in Read("frutas_monte")) all[name] = one;
                _heaped = all;
            }
            Shader.SetGlobalTexture(HeapPaint, Paint);
        }

        /// <summary>The light cut of a fruit for heaps. Camp.shader paints it from the same sheet, by the finish 0.12.</summary>
        internal static bool TryHeap(string id, out Cut cut)
        {
            if (_heaped == null) ReadyHeaps();
            return _heaped.TryGetValue(id, out cut);
        }

        private static void Load()
        {
            _all = new Dictionary<string, Fruit>();
            foreach (var (id, cut) in Read("frutas"))
            {
                var mesh = new Mesh { name = "Fruta " + id, vertices = cut.Points, normals = cut.Normals, uv = cut.Marks, triangles = cut.Triangles };
                mesh.RecalculateBounds();
                _all[id] = new Fruit { Mesh = mesh, Middle = cut.Middle };
            }
        }

        private static List<(string id, Cut cut)> Read(string name)
        {
            var all = new List<(string, Cut)>();
            var file = Resources.Load<TextAsset>("Models/Props/" + name);
            if (file == null)
            {
                Debug.LogError("Faltam os modelos das frutas (Tools/Frutas/refaz.sh).");
                return all;
            }
            using var data = new BinaryReader(new MemoryStream(file.bytes));
            for (var left = data.ReadInt32(); left > 0; left--)
            {
                var id = Encoding.ASCII.GetString(data.ReadBytes(data.ReadByte()));
                var middle = data.ReadSingle();
                var place = new Vector3[data.ReadInt32()];
                var normals = new Vector3[place.Length];
                var uv = new Vector2[place.Length];
                var triangles = new int[data.ReadInt32() * 3];
                for (var i = 0; i < place.Length; i++) place[i] = new Vector3(data.ReadSingle(), data.ReadSingle(), data.ReadSingle());
                for (var i = 0; i < place.Length; i++) normals[i] = new Vector3(data.ReadSingle(), data.ReadSingle(), data.ReadSingle());
                for (var i = 0; i < place.Length; i++) uv[i] = new Vector2(data.ReadSingle(), data.ReadSingle());
                for (var i = 0; i < triangles.Length; i++) triangles[i] = data.ReadInt32();
                all.Add((id, new Cut { Points = place, Normals = normals, Marks = uv, Triangles = triangles, Middle = middle }));
            }
            Resources.UnloadAsset(file);
            return all;
        }
    }
}
