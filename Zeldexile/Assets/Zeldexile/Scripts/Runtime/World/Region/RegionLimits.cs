using UnityEngine;
using Zeldexile.Gameplay;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The edge of a region while its neighbors do not exist yet: tall invisible walls (built by RegionWorld) stop
    /// the player, a short message says the way goes on later, and anyone who somehow falls below the world is
    /// put back at the entrance instead of falling forever.
    /// </summary>
    public sealed class RegionLimits : MonoBehaviour
    {
        public RegionWorld World;

        [SerializeField] private float warnDistance = 10f;
        [SerializeField] private float warnEverySeconds = 25f;
        private float _nextWarning;

        private void Update()
        {
            if (World == null || World.Player == null || World.Motor == null) return;
            // The free camera keeps itself inside.
            if (!World.Motor.enabled) return;
            var p = World.Player.transform.position - World.Origin;
            var data = World.Data;

            if (p.y < -60f || p.x < -20f || p.z < -20f || p.x > data.sizeU + 20f || p.z > data.sizeV + 20f)
            {
                World.Motor.SetSpawn(World.SpawnPoint);
                World.Motor.Respawn();
                World.Player.AddLog("Você voltou à entrada do vale.");
                return;
            }

            var edge = Mathf.Min(Mathf.Min(p.x, data.sizeU - p.x), Mathf.Min(p.z, data.sizeV - p.z));
            if (edge < warnDistance && Time.time >= _nextWarning)
            {
                _nextWarning = Time.time + warnEverySeconds;
                World.Player.AddLog("O caminho segue além daqui, mas ainda não está aberto.");
            }
        }
    }

    /// <summary>The material every soft particle shares (dust, rain, spray, fire).</summary>
    public static class WaterSpray
    {
        private static Material _material;

        /// <summary>Soft round particles (no texture needed).</summary>
        public static Material SoftMaterial(Color color)
        {
            if (_material == null)
            {
                var shader = Shader.Find("Zeldexile/SoftParticle");
                _material = shader != null ? new Material(shader) : Palette.Glow(color);
            }

            return _material;
        }
    }
}
