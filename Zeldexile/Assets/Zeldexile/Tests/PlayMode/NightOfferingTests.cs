using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;

namespace Zeldexile.Tests
{
    /// <summary>The offering at the crossroads comes with the night, its candles burning, and leaves nothing behind by day.</summary>
    public sealed class NightOfferingTests
    {
        private RegionWorld _world;
        private NightOffering _offering;

        [UnitySetUp]
        public IEnumerator LoadRegion()
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene("ValeInicial");
            yield return null;
            for (var i = 0; i < 5 && RegionWorld.Current == null; i++) yield return null;
            _world = RegionWorld.Current;
            _offering = NightOffering.Current;
            Assert.That(_offering, Is.Not.Null, "No offering at the crossroads.");
        }

        private IEnumerator At(float hour, float seconds)
        {
            AtmosphereController.Current.Set(hour, WeatherKind.Clear);
            for (var t = 0f; t < seconds; t += Time.deltaTime) yield return null;
        }

        private int Lights => _offering.GetComponentsInChildren<Light>().Count(l => l.enabled && l.intensity > 0.3f);
        private int Solids => _offering.GetComponentsInChildren<Collider>().Count(c => c.enabled);

        [UnityTest]
        public IEnumerator ItIsThereOnlyAtNightWithEveryCandleBurning()
        {
            var place = OfferingSite.Place;
            var at = _offering.transform.position;
            Assert.That(at.x, Is.EqualTo(WorldCoords.EngineX(place)).Within(0.01f));
            Assert.That(at.z, Is.EqualTo(WorldCoords.EngineZ(place)).Within(0.01f));
            Assert.That(at.y, Is.EqualTo(WorldCoords.EngineY(place.Z.Value)).Within(0.15f), "The ground is not where the owner stood.");
            Assert.That(Mathf.DeltaAngle(_offering.transform.eulerAngles.y, WorldCoords.EngineYaw(place.H.Value)), Is.Zero.Within(3f));

            _world.Motor.StandAt(at + new Vector3(0f, 0.1f, 4f), 180f);
            yield return At(12f, 6f);
            Assert.That((_offering.Here, _offering.Lit, Lights, Solids), Is.EqualTo((false, 0, 0, 0)), "Something of it is left by day.");

            yield return At(22f, 7f);
            Assert.That(_offering.Shown, Is.EqualTo(1f));
            Assert.That((_offering.Candles, _offering.Lit), Is.EqualTo((8, 8)));
            Assert.That((Lights, Solids), Is.EqualTo((2, 1)));

            yield return At(8f, 7f);
            Assert.That((_offering.Here, Lights, Solids), Is.EqualTo((false, 0, 0)), "It stayed after dawn.");
        }

        [UnityTest]
        public IEnumerator ItNeverComesUpUnderTheHero()
        {
            yield return At(12f, 6f);
            _world.Motor.StandAt(_offering.transform.position + Vector3.up * 0.05f, 0f);
            yield return At(22f, 3f);
            Assert.That(_offering.Here, Is.False);
            _world.Motor.StandAt(_offering.transform.position + new Vector3(0f, 0.1f, 3f), 0f);
            yield return At(22f, 7f);
            Assert.That(_offering.Lit, Is.EqualTo(8));
        }
    }
}
