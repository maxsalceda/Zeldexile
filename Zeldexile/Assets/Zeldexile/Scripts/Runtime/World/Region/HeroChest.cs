using System;
using UnityEngine;
using Zeldexile.Gameplay;
using Zeldexile.Player;

namespace Zeldexile.World.Region
{
    /// <summary>The chest in the tent of the hero: the lid turns on its own hinges with the use key, up and down. It keeps nothing
    /// yet. The model is Art/Bau/bau_do_heroi.glb through Tools/Bau/refaz.sh.</summary>
    internal sealed class HeroChest : Interactable
    {
        internal static HeroChest Current { get; private set; }

        private const float Raise = 0.95f, Drop = 0.62f, Settle = 0.34f, Forgotten = 5f;

        internal bool Open { get; private set; }
        /// <summary>Degrees the lid is up now and when it is all the way open.</summary>
        internal float Angle { get; private set; }
        internal float Wide { get; private set; }
        internal bool Still => _since >= (Open ? Raise : Drop) + Settle;
        internal Transform Lid { get; private set; }

        private float _from, _since = 99f;
        private bool _landed = true;
        private AudioSource _voice;
        private AudioClip _creak, _close, _thud;

        public override string Prompt => Open ? "Fechar o baú" : "Abrir o baú";

        public override void Interact(PlayerCharacter player) => Swing(!Open);

        internal static HeroChest Stand(Transform parent, Vector3 at, float yaw)
        {
            if (!PaintedModel.Load("bau_do_heroi", "Tools/Bau/refaz.sh", out var file, out var paint)) return null;

            var go = new GameObject("Baú do herói");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var chest = go.AddComponent<HeroChest>();
            chest.Range = 1.7f;
            var data = file.bytes;
            var from = 12;
            var hinge = new Vector3(0f, BitConverter.ToSingle(data, 0), BitConverter.ToSingle(data, 4));
            chest.Wide = BitConverter.ToSingle(data, 8);
            var body = PaintedModel.Part("Corpo do baú", go.transform, data, ref from, paint, 1f);
            chest.Lid = new GameObject("Tampa do baú").transform;
            chest.Lid.SetParent(go.transform, false);
            chest.Lid.localPosition = hinge;
            var lid = PaintedModel.Part("Tábuas da tampa", chest.Lid, data, ref from, paint);
            Resources.UnloadAsset(file);
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.012f, new Renderer[] { body, lid }) });
            lod.RecalculateBounds();

            var solid = go.AddComponent<BoxCollider>();
            solid.center = new Vector3(0f, 0.27f, 0f);
            solid.size = new Vector3(1.02f, 0.54f, 0.52f);
            go.AddComponent<NoHolds>();
            chest._voice = go.AddComponent<AudioSource>();
            chest._voice.playOnAwake = false;
            chest._voice.spatialBlend = 0.85f;
            chest._voice.minDistance = 2f;
            chest._voice.maxDistance = 16f;
            chest._voice.dopplerLevel = 0f;
            chest._creak = RegionAssets.Own(go, Creak(0.95f, 0.8f, 1.25f, true));
            chest._close = RegionAssets.Own(go, Creak(0.60f, 1.2f, 0.85f, false));
            chest._thud = RegionAssets.Own(go, Thud());
            Current = chest;
            return chest;
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        internal void Swing(bool open)
        {
            if (Open == open) return;
            Open = open;
            _from = Angle;
            _since = 0f;
            _landed = false;
            _voice.Stop();
            _voice.pitch = 1f;
            _voice.PlayOneShot(open ? _creak : _close, open ? 0.55f : 0.40f);
        }

        /// <summary>0..1 of the way after so many seconds, and the little it gives when it stops. Up: the hand frees the clasp, lifts,
        /// and the lid leans on its hinges. Down: let go, it falls faster and faster.</summary>
        internal static float Way(bool open, float t)
        {
            if (open)
            {
                var x = Mathf.Clamp01(t / Raise);
                // Slow to leave the brim; still moving when the hinges stop it.
                var way = x < 1f ? Mathf.Pow(x, 1.7f) * (1f + 0.55f * (1f - x)) : 1f;
                var after = Mathf.Clamp01((t - Raise) / Settle);
                return Mathf.Min(1f, way) - 0.034f * Mathf.Sin(Mathf.PI * Mathf.Sqrt(after)) * (1f - after);
            }
            var y = Mathf.Clamp01(t / Drop);
            var rest = Mathf.Clamp01((t - Drop) / Settle);
            return y * y * (0.62f + 0.38f * y) - 0.022f * Mathf.Sin(Mathf.PI * Mathf.Sqrt(rest)) * (1f - rest);
        }

        private void Update()
        {
            if (Open)
            {
                var hero = RegionWorld.Current != null ? RegionWorld.Current.Player : null;
                if (hero != null && (hero.transform.position - transform.position).sqrMagnitude > Forgotten * Forgotten) Swing(false);
            }
            if (Still) return;
            _since += Time.deltaTime;
            Angle = Mathf.LerpUnclamped(_from, Open ? Wide : 0f, Still ? 1f : Way(Open, _since));
            Lid.localRotation = Quaternion.Euler(-Angle, 0f, 0f);
            if (_landed || _since < (Open ? Raise : Drop)) return;
            _landed = true;
            _voice.pitch = Open ? 1.35f : 1f;
            _voice.PlayOneShot(_thud, Open ? 0.22f : 0.70f);
        }

        /// <summary>Dry wood on iron pins: grains that stick and slip, slower and lower at the ends, and the clasp at first.</summary>
        internal static AudioClip Creak(float length, float low, float high, bool clasp)
        {
            const int rate = 32000;
            var data = new float[(int)(rate * length)];
            var dice = new System.Random(clasp ? 7411 : 2903);
            float next = 0.05f, a = 0f, b = 0f, peak = 0.001f;
            for (var i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate, x = t / length, push = 0f;
                if (t >= next)
                {
                    push = 0.6f + 0.4f * (float)dice.NextDouble();
                    var pace = Mathf.Lerp(low, high, Mathf.Sin(Mathf.PI * x)) * 74f;
                    next = t + (0.75f + 0.5f * (float)dice.NextDouble()) / pace;
                }
                // Two boards that ring for a moment at each slip.
                a = a * 0.9935f + push;
                b = b * 0.9890f + push * 0.7f;
                var voice = a * Mathf.Sin(t * 6.2832f * Mathf.Lerp(410f, 520f, x)) + b * Mathf.Sin(t * 6.2832f * 1130f);
                voice *= Mathf.Sin(Mathf.PI * Mathf.Clamp01(x * 0.96f + 0.02f));
                if (clasp)
                    foreach (var (at, pitch) in new[] { (0.004f, 2350f), (0.062f, 1750f) })
                        if (t > at) voice += 1.5f * Mathf.Exp(-(t - at) * 95f) * Mathf.Sin((t - at) * 6.2832f * pitch);
                data[i] = voice;
                peak = Mathf.Max(peak, Mathf.Abs(voice));
            }
            return Clip(clasp ? "Baú abrindo" : "Baú fechando", data, 0.7f / peak, rate);
        }

        /// <summary>The lid meets the brim: a low knock in an empty box and the clasp that rattles.</summary>
        internal static AudioClip Thud()
        {
            const int rate = 32000;
            var data = new float[(int)(rate * 0.42f)];
            var dice = new System.Random(511);
            float dull = 0f, peak = 0.001f;
            for (var i = 0; i < data.Length; i++)
            {
                var t = i / (float)rate;
                dull += ((float)dice.NextDouble() * 2f - 1f - dull) * 0.11f;
                var v = 1.1f * Mathf.Exp(-t * 21f) * Mathf.Sin(t * 6.2832f * (92f + 40f * Mathf.Exp(-t * 60f))) + 0.45f * Mathf.Exp(-t * 34f) * Mathf.Sin(t * 6.2832f * 236f)
                    + 1.6f * dull * Mathf.Exp(-t * 48f) + (t > 0.035f ? 0.10f * Mathf.Exp(-(t - 0.035f) * 60f) * Mathf.Sin(t * 6.2832f * 2100f) : 0f);
                data[i] = v * Mathf.Clamp01(t * 900f);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            return Clip("Tampa do baú", data, 0.85f / peak, rate);
        }

        private static AudioClip Clip(string name, float[] data, float gain, int rate)
        {
            for (var i = 0; i < data.Length; i++) data[i] *= gain * Mathf.Clamp01((data.Length - i) / 600f);
            var clip = AudioClip.Create(name, data.Length, 1, rate, false);
            if (clip != null) clip.SetData(data, 0);
            return clip;
        }
    }
}
