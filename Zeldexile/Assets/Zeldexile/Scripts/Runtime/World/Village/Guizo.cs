using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Zeldexile.Player;
using Zeldexile.World.Region;

namespace Zeldexile.World.Village
{
    /// <summary>One of the little bells Tico hid. It tinkles when somebody comes near, and glints a little.</summary>
    internal sealed class Guizo : Interactable
    {
        private static AudioClip _tinkle;
        private VillageLife _life;
        private Transform _hero;
        private AudioSource _voice;
        private float _next, _swing;
        internal bool Taken { get; private set; }
        private const string Title = "Guizo: ";
        /// <summary>Which of the five, for a saved journey.</summary>
        internal string Id => name.Substring(Title.Length);

        /// <summary>Found before the journey was saved.</summary>
        internal void StayFound()
        {
            Taken = true;
            _life.Found.Add(Id);
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        public override string Prompt => "Pegar o guizo";

        /// <summary>The five of the village, each where the rhyme of Tico says.</summary>
        internal static void Hide(VillageLife life, RegionWorld world, Transform root)
        {
            foreach (var site in ValleySites.Of(world.Data.id))
            {
                if (site.Kind == ValleySiteKind.Square) Place(life, world, root, "poço", OnSite(world, site, 0.86f, 0.62f), 0.95f);
                else if (site.Kind == ValleySiteKind.KitchenGarden) Place(life, world, root, "espantalho", OnSite(world, site, -1.05f, -1.35f), 0.18f);
                else if (site.Kind == ValleySiteKind.Market) Place(life, world, root, "carroça", OnSite(world, site, 8.7f, 2.6f), 0.14f);
            }

            foreach (var house in world.Houses)
            {
                if (house.Site.Id == "casao_da_jurema")
                {
                    var porch = house.Perches["varanda"].At;
                    Place(life, world, root, "varanda", house.transform.TransformPoint(porch + new Vector3(0.75f, 0f, -0.35f)), 0.07f);
                }
                else if (house.Site.Id == "taberna_do_tacho")
                    Place(life, world, root, "fundos", house.transform.TransformPoint(new Vector3(-house.Site.Width * 0.11f + 0.45f, 0f, -house.Site.Depth * 0.5f - 0.95f)), 0.07f);
            }
        }

        private static Vector3 OnSite(RegionWorld world, ValleySite site, float right, float front)
        {
            var a = site.Yaw * Mathf.Deg2Rad;
            return world.WorldAt(site.U + Mathf.Cos(a) * right + Mathf.Sin(a) * front, site.V - Mathf.Sin(a) * right + Mathf.Cos(a) * front);
        }

        private static void Place(VillageLife life, RegionWorld world, Transform root, string name, Vector3 at, float rise)
        {
            var go = new GameObject(Title + name) { layer = 2 };
            go.transform.SetParent(root, false);
            go.transform.position = at + Vector3.up * rise;
            var bell = go.AddComponent<Guizo>();
            bell._life = life;
            bell._hero = world.Player.transform;
            bell.Range = 2.1f;
            var look = new GameObject("Sininho") { layer = 2 };
            look.transform.SetParent(go.transform, false);
            look.transform.localScale = Vector3.one * 1.35f;
            look.transform.localRotation = Quaternion.Euler(0f, name.Length * 53f, 0f);
            look.AddComponent<MeshFilter>().sharedMesh = CampCraft.PropMesh(CampCraft.Prop.Bell);
            look.AddComponent<MeshRenderer>().sharedMaterial = VillageLife.PropPaint;
            var group = look.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(0.0045f, new[] { look.GetComponent<Renderer>() }) });
            life.Bells.Add(bell);
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            bell._voice = go.AddComponent<AudioSource>();
            bell._voice.playOnAwake = false;
            bell._voice.spatialBlend = 1f;
            bell._voice.rolloffMode = AudioRolloffMode.Linear;
            bell._voice.minDistance = 1.2f;
            bell._voice.maxDistance = 15f;
            bell._voice.volume = 0.34f;
        }

        public override void Interact(PlayerCharacter player)
        {
            if (Taken) return;
            Taken = true;
            enabled = false;
            Ring(1.15f);
            player.AddGuizos(1);
            _life.Found.Add(Id);
            _life.Quests.FoundBell();
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
            Destroy(gameObject, 2f);
        }

        private void Update()
        {
            var near = (_hero.position - transform.position).sqrMagnitude;
            _swing = Mathf.MoveTowards(_swing, 0f, Time.deltaTime * 0.8f);
            transform.GetChild(0).localPosition = Vector3.zero;
            var tilt = Mathf.Sin(Time.time * 17f) * 13f * _swing * _swing;
            transform.localRotation = Quaternion.Euler(tilt, 0f, tilt * 0.6f);
            if (near > 14f * 14f || Time.time < _next) return;
            // The closer, the more often: warm, warmer, hot.
            _next = Time.time + Mathf.Lerp(1.5f, 4.2f, Mathf.InverseLerp(3f, 14f, Mathf.Sqrt(near)));
            Ring(UnityEngine.Random.Range(0.97f, 1.05f));
        }

        private void Ring(float pitch)
        {
            _swing = 1f;
            if (_voice == null) return;
            if (_tinkle == null) _tinkle = Synthesize();
            _voice.pitch = pitch;
            _voice.PlayOneShot(_tinkle);
        }

        /// <summary>A seed of iron rolling in a brass shell: a handful of quick, uneven strokes on inharmonic partials.</summary>
        private static AudioClip Synthesize()
        {
            const int rate = 24000;
            var data = new float[(int)(rate * 0.85f)];
            var dice = new System.Random(41);
            var strokes = new List<(float at, float force)>();
            var t = 0.005f;
            for (var i = 0; i < 9; i++)
            {
                strokes.Add((t, (1f - i * 0.085f) * (0.6f + 0.4f * (float)dice.NextDouble())));
                t += 0.038f + 0.030f * (float)dice.NextDouble();
            }

            foreach (var (hertz, level, fall) in new[] { (2350f, 0.5f, 17f), (3120f, 0.4f, 21f), (4480f, 0.30f, 27f), (6050f, 0.18f, 36f) })
                foreach (var (at, force) in strokes)
                {
                    var bend = 1f + 0.012f * ((float)dice.NextDouble() - 0.5f);
                    for (var i = (int)(at * rate); i < data.Length; i++)
                    {
                        var s = (float)i / rate - at;
                        if (s > 0.35f) break;
                        data[i] += force * level * Mathf.Sin(2f * Mathf.PI * hertz * bend * s) * Mathf.Exp(-fall * s) * Mathf.Min(1f, s * 2500f);
                    }
                }

            var peak = 0.001f;
            foreach (var x in data) peak = Mathf.Max(peak, Mathf.Abs(x));
            for (var i = 0; i < data.Length; i++) data[i] = (float)Math.Tanh(data[i] / peak * 1.2f) * 0.7f;
            var clip = AudioClip.Create("Guizo", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
