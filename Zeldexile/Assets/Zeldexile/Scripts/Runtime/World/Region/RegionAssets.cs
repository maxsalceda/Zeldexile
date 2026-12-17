using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>Owns resources created for exactly one part of a generated region.
    /// Never register library assets, cached meshes or a palette fallback.</summary>
    internal sealed class RegionAssets : MonoBehaviour
    {
        private readonly List<Object> _owned = new();

        internal static T Own<T>(GameObject root, T asset) where T : Object
        {
            if (!root.TryGetComponent<RegionAssets>(out var group)) group = root.AddComponent<RegionAssets>();
            group._owned.Add(asset);
            return asset;
        }

        private void OnDestroy()
        {
            foreach (var asset in _owned)
            {
                if (asset == null) continue;
                if (Application.isPlaying) Destroy(asset);
                else DestroyImmediate(asset);
            }
            _owned.Clear();
        }
    }
}
