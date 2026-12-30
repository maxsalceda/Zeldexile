using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>The four ceramic jars of the first camp: one sheet of paint and one material for all of them. They stand, fall
    /// and roll as <see cref="LooseProp"/>. The models are Art/Jarros/jarros.glb through Tools/Jarros/refaz.sh. Only on the main thread.</summary>
    internal static class JarModels
    {
        internal sealed class Jar
        {
            public Mesh Mesh;
            /// <summary>From foot to lid: the height, the radius of the wall and the radius with the handles (metres).</summary>
            public (float height, float wall, float reach)[] Rings;
            /// <summary>The glaze seen from afar, for the pieces and the dust.</summary>
            public Color Glaze;
            public Vector3 Size => Mesh.bounds.size;

            private (float height, float wall, float reach) Belly
            {
                get
                {
                    var widest = Rings[0];
                    foreach (var ring in Rings) if (ring.wall > widest.wall) widest = ring;
                    return widest;
                }
            }

            /// <summary>Height of the weight: level with the widest ring. Lower, a fallen jar would stand up again by itself;
            /// one as wide as it is tall keeps it a little lower, or it would end up on its lid.</summary>
            public float Weight => Belly.height * (Size.y < Belly.wall * 2.4f ? 0.9f : 1f);
            /// <summary>Radius it rolls on.</summary>
            public float Girth => Belly.wall;

            /// <summary>What touches the world. Between foot and belly it is fuller than the wall: lying on its true foot a jar
            /// could only turn round and round on the spot.</summary>
            public (float height, float radius)[] Outline
            {
                get
                {
                    var belly = Belly;
                    var outline = new (float, float)[Rings.Length];
                    for (var i = 0; i < outline.Length; i++)
                    {
                        var (height, _, reach) = Rings[i];
                        if (i > 0 && height < belly.height) reach = Mathf.Max(reach, belly.reach * Mathf.Lerp(0.82f, 1f, height / belly.height));
                        outline[i] = (height, reach);
                    }
                    return outline;
                }
            }
        }

        // In the order of the file.
        private static readonly (string id, Color glaze)[] Names =
        {
            ("laranja", new Color(0.79f, 0.27f, 0.09f, 0.3f)), ("branco", new Color(0.85f, 0.87f, 0.89f, 0.3f)),
            ("azul", new Color(0.05f, 0.15f, 0.51f, 0.3f)), ("escuro", new Color(0.29f, 0.11f, 0.05f, 0.3f))
        };

        private static Dictionary<string, Jar> _all;
        private static Material _skin;

        internal static Material Skin
        {
            get
            {
                if (_skin == null)
                    _skin = new Material(Shader.Find("Zeldexile/PaintedProp")) { name = "Jarros", mainTexture = Resources.Load<Texture2D>("Models/Props/jarros_cor"), enableInstancing = true };
                return _skin;
            }
        }

        internal static bool TryFind(string id, out Jar jar)
        {
            // The editor drops the meshes between two runs without a new domain.
            if (_all == null || _all.TryGetValue(id, out jar) && jar.Mesh == null) Load();
            return _all.TryGetValue(id, out jar);
        }

        private static void Load()
        {
            _all = new Dictionary<string, Jar>();
            if (!PaintedModel.Load("jarros", "Tools/Jarros/refaz.sh", out var file, out _)) return;
            var data = file.bytes;
            var at = 0;
            foreach (var (id, glaze) in Names)
            {
                var mesh = PaintedModel.Shape("Jarro " + id, data, ref at);
                var rings = new (float, float, float)[BitConverter.ToInt32(data, at)];
                at += 4;
                for (var i = 0; i < rings.Length; i++, at += 12)
                    rings[i] = (BitConverter.ToSingle(data, at), BitConverter.ToSingle(data, at + 4), BitConverter.ToSingle(data, at + 8));
                _all[id] = new Jar { Mesh = mesh, Rings = rings, Glaze = glaze };
            }
            Resources.UnloadAsset(file);
        }
    }
}
