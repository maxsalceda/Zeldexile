using UnityEngine;
using Zeldexile.Gameplay;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The edge of the world while its neighbors do not exist yet: tall invisible walls (built by RegionWorld) stop
    /// the player, a short message says the way goes on later (at sea, that the current goes no further), and anyone who somehow falls below the world is
    /// put back at the entrance instead of falling forever.
    /// </summary>
    public sealed class RegionLimits : MonoBehaviour
    {
        public RegionWorld World;

        [SerializeField] private float warnDistance = 10f;
        [SerializeField] private float warnEverySeconds = 25f;
        private float _nextWarning;

        private RegionWorld _greeted;

        /// <summary>
        /// Says the name of a region once he has really come into it. A range between two regions belongs to neither: turning
        /// back inside a cleft says nothing.
        /// </summary>
        private void Greet(RegionWorld here, Vector3 at)
        {
            if (here == _greeted) return;
            const float inside = 8f;
            var land = here.Land;
            if (_greeted != null)
            {
                foreach (var range in here.Data.ranges)
                foreach (var p in range.points)
                    if (at.z > here.Origin.z + p.v - range.footSouth * 0.9f) return;
                if (_greeted.Land.yMin >= land.yMax ? at.z > land.yMax - inside : at.z < land.yMin + inside) return;
                World.Player.Announce(here.Data.name);
            }

            // Whoever wakes up in a region already knows where he is. Whoever falls in it comes back to its own entrance.
            _greeted = here;
            World.Motor.SetSpawn(here.SpawnPoint);
        }

        private void Update()
        {
            if (World == null || World.Player == null || World.Motor == null) return;
            // The free camera keeps itself inside.
            if (!World.Motor.enabled) return;
            var at = World.Player.transform.position;
            var here = RegionWorld.At(at);
            var land = here.Land;

            if (at.y < here.Origin.y - 60f || at.x < land.xMin - 20f || at.z < land.yMin - 20f || at.x > land.xMax + 20f || at.z > land.yMax + 20f)
            {
                World.Motor.Respawn();
                World.Player.AddLog(_greeted != null && _greeted.IsGuest ? "Você voltou à entrada da mata." : "Você voltou à entrada do vale.");
                return;
            }

            Greet(here, at);
            if (Time.time < _nextWarning) return;
            // The side shared with a neighbour is not an edge. At sea the current turns him round before the wall does.
            var closed = SeaCurrent.Hold > 0.45f;
            for (var k = 0; k < 4; k++)
                closed |= RegionWorld.Holding(at + new Vector3(k == 0 ? 1f : k == 1 ? -1f : 0f, 0f, k == 2 ? 1f : k == 3 ? -1f : 0f) * warnDistance) == null;
            if (closed)
            {
                _nextWarning = Time.time + warnEverySeconds;
                var water = here.Data.lake != null && here.Data.lake.sea && here.Field.Nearest(at.x - here.Origin.x, at.z - here.Origin.z).LakeDistance < 0f;
                World.Player.AddLog(water ? "O mapa do rei acaba aqui. A corrente não deixa ir mais longe." : "O caminho segue além daqui, mas ainda não está aberto.");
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
