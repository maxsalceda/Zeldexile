using NUnit.Framework;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.World.Terrain;

namespace Zeldexile.Tests
{
    /// <summary>
    /// The trials rely on the terrain being out of reach with one stamina wheel.
    /// Numbers match PlayerMotor defaults: 1000 units, climb 2.0 m/s at 114/s. Water is no wall: a tired swimmer floats until he can go on.
    /// </summary>
    public sealed class TerrainRulesTests
    {
        private const float BaseClimbReach = StaminaModel.WheelUnits / 114f * 2.0f;

        [Test]
        public void MesaIsTallerThanBaseClimbReach()
        {
            var top = IslandShape.Height(IslandShape.Mesa.center.x, IslandShape.Mesa.center.y);
            var foot = IslandShape.Height(IslandShape.Mesa.center.x, IslandShape.Mesa.yMax + 3f);
            Assert.That(top - foot, Is.GreaterThan(BaseClimbReach + 2f));
        }

        [Test]
        public void PenhascoIsClimbable()
        {
            var r = IslandShape.Penhasco;
            var top = IslandShape.Height(r.center.x, r.center.y);
            Assert.That(top, Is.LessThan(BaseClimbReach));
        }
    }
}
