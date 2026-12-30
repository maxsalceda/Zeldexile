using System;
using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.World.Region
{
    internal sealed partial class CampCraft
    {
        private sealed partial class Stuffed
        {
            // From the neck up: height over the neck and radius. Everything of the face is laid on this outline.
            private (float, float, float)[] _outline;
            private Color _skin;
            private float _tall, _eyes, _mouth, _apart, _ribs, _dents;
            /// <summary>Where the hat sits, over the neck.</summary>
            internal float Brow { get; private set; }

            private void Shape()
            {
                switch (_look.Head)
                {
                    case ScarecrowHead.Gourd:
                        _outline = Rows((0f, 0.052f), (0.03f, 0.112f), (0.09f, 0.160f), (0.16f, 0.176f), (0.23f, 0.157f), (0.29f, 0.118f), (0.34f, 0.104f), (0.39f, 0.106f), (0.43f, 0.082f), (0.452f, 0f));
                        _skin = new Color(0.80f, 0.64f, 0.29f, 0.3f);
                        (_eyes, _mouth, _apart, Brow, _dents) = (0.205f, 0.108f, 0.062f, 0.285f, 0.012f);
                        break;
                    case ScarecrowHead.Pumpkin:
                        _outline = Rows((0f, 0.060f), (0.02f, 0.125f), (0.07f, 0.188f), (0.15f, 0.212f), (0.23f, 0.196f), (0.29f, 0.135f), (0.312f, 0.070f), (0.300f, 0f));
                        _skin = new Color(0.94f, 0.43f, 0.10f, 0.3f);
                        (_eyes, _mouth, _apart, Brow, _ribs) = (0.195f, 0.096f, 0.072f, 0.262f, 0.075f);
                        break;
                    case ScarecrowHead.Pot:
                        _outline = Rows((0f, 0.128f), (0.022f, 0.142f), (0.045f, 0.124f), (0.075f, 0.122f), (0.13f, 0.162f), (0.21f, 0.184f), (0.29f, 0.160f), (0.345f, 0.112f), (0.350f, 0f));
                        _skin = Tint(Clay, 1.05f);
                        (_eyes, _mouth, _apart, Brow) = (0.220f, 0.128f, 0.062f, 0.290f);
                        break;
                    case ScarecrowHead.Bucket:
                        _outline = Rows((0f, 0.176f), (0.012f, 0.183f), (0.024f, 0.176f), (0.10f, 0.168f), (0.20f, 0.156f), (0.30f, 0.143f), (0.325f, 0.147f), (0.340f, 0.138f), (0.342f, 0f));
                        _skin = Tint(Tin, 0.94f);
                        (_eyes, _mouth, _apart, Brow) = (0.205f, 0.112f, 0.058f, 0.285f);
                        break;
                    case ScarecrowHead.Straw:
                        _outline = Rows((0f, 0.070f), (0.04f, 0.115f), (0.11f, 0.162f), (0.19f, 0.174f), (0.27f, 0.154f), (0.34f, 0.105f), (0.385f, 0.055f), (0.395f, 0f));
                        _skin = Plait;
                        (_eyes, _mouth, _apart, Brow, _dents) = (0.215f, 0.122f, 0.060f, 0.272f, 0.020f);
                        break;
                    default:
                        _outline = Rows((0f, 0.066f), (0.03f, 0.086f), (0.08f, 0.136f), (0.16f, 0.171f), (0.24f, 0.177f), (0.32f, 0.150f), (0.38f, 0.095f), (0.402f, 0f));
                        _skin = Tint(Sack, 1.10f);
                        (_eyes, _mouth, _apart, Brow, _dents) = (0.222f, 0.130f, 0.062f, 0.282f, 0.022f);
                        break;
                }
                _tall = _outline[_outline.Length - 1].Item2;

                static (float, float, float)[] Rows(params (float y, float r)[] rows)
                {
                    // By the length of the outline, so a flat lid gets its share of the cloth.
                    var all = new (float, float, float)[rows.Length];
                    float far = 0f, sum = 0f;
                    for (int i = 1; i < rows.Length; i++) sum += new Vector2(rows[i].y - rows[i - 1].y, rows[i].r - rows[i - 1].r).magnitude;
                    for (int i = 0; i < rows.Length; i++)
                    {
                        if (i > 0) far += new Vector2(rows[i].y - rows[i - 1].y, rows[i].r - rows[i - 1].r).magnitude;
                        all[i] = (far / sum, rows[i].y, rows[i].r);
                    }
                    return all;
                }
            }

            private float Wide(float y)
            {
                // The outline as radius over height; the lid bends back, so the first crossing is the one.
                for (int k = 0; k < 40; k++)
                {
                    Vector2 a = Along(_outline, k / 40f), b = Along(_outline, (k + 1) / 40f);
                    if (y <= b.x || k == 39) return Mathf.Max(0f, Mathf.Lerp(a.y, b.y, Mathf.InverseLerp(a.x, b.x, y)));
                }
                return 0f;
            }

            private Vector3 Skull(float u, float v)
            {
                float a = Angle(u);
                var row = Along(_outline, v);
                float r = row.y * (1f + _dents * (Mathf.Sin(a * 3f + _phase + v * 5f) + 0.6f * Mathf.Sin(a * 5f - _phase + v * 9f)) - _ribs * Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 5f)), 5f));
                float sag = _ribs > 0f ? 0.02f * Mathf.Sin(v * Mathf.PI) * _ribs : 0f;
                return V(Mathf.Cos(a) * r, NeckHeight + row.x - sag, Mathf.Sin(a) * r * 0.97f);
            }

            /// <summary>A point of the face: metres to its left and over the neck, and how far off the skin.</summary>
            private Vector3 Face(float x, float y, float lift)
            {
                float r = Wide(y) * (_ribs > 0f ? 0.985f : 1f);
                x = Mathf.Clamp(x, -r * 0.96f, r * 0.96f);
                float a = Mathf.Acos(Mathf.Clamp(x / Mathf.Max(0.001f, r), -1f, 1f));
                float dent = 1f + _dents * (Mathf.Sin(a * 3f + _phase + 2.4f) + 0.6f * Mathf.Sin(a * 5f - _phase + 4.3f)) * 0.8f - _ribs * Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 5f)), 5f);
                var n = Look(x, y);
                return V(Mathf.Cos(a) * r * dent, NeckHeight + y, Mathf.Sin(a) * r * 0.97f * dent) + n * lift;
            }

            private Vector3 Look(float x, float y)
            {
                float r = Mathf.Max(0.02f, Wide(y)), slope = (Wide(y + 0.01f) - Wide(y - 0.01f)) / 0.02f;
                x = Mathf.Clamp(x, -r * 0.96f, r * 0.96f);
                return V(x / r, -slope, Mathf.Sqrt(Mathf.Max(0f, 1f - x * x / (r * r)))).normalized;
            }

            private void Trace(Func<float, Vector2> path, float r, Color dye, int steps = 10, float lift = 0.002f, int sides = 5) =>
                _c.Bend(t =>
                {
                    var p = path(t);
                    return Face(p.x, p.y, lift);
                }, V(0.31f, 0.12f, 1f).normalized, r, dye, steps, sides);

            internal void Shard(int k)
            {
                // The upside-down jar in six pieces, from lid to rim.
                var rows = new (float, float, Color)[_outline.Length - 1];
                for (int i = 0; i < rows.Length; i++) rows[i] = (NeckHeight + _outline[i].Item2, _outline[i].Item3, _skin);
                _c.Shell(rows, k * Tau / 6f + 0.3f, (k + 1) * Tau / 6f + 0.3f, 0.013f, 0.12f, Tint(Clay, 0.7f), Tint(Clay, 1.25f));
            }

            internal void Head()
            {
                int across = _ribs > 0f ? 60 : 32, down = 18;
                _c.Woven(Skull, across, down, (i, j) => _skin, (u, v) => Y * (NeckHeight + _tall * 0.45f), null, 0, int.MaxValue, 0, int.MaxValue, 0.45f);
                switch (_look.Head)
                {
                    case ScarecrowHead.Sack:
                        // Gathered and tied under the chin; the mouth of the sack flares below the cord.
                        _c.Lash(Y * (NeckHeight + 0.012f), Y, 0.072f, 3, 0.0095f);
                        _c.Woven((u, v) =>
                        {
                            float a = Angle(u), r = Mathf.Lerp(0.066f, 0.135f, v) * (1f + 0.13f * v * Mathf.Sin(a * 11f + _phase));
                            return V(Mathf.Cos(a) * r, NeckHeight + 0.008f - 0.062f * v + 0.012f * v * Mathf.Sin(a * 7f), Mathf.Sin(a) * r);
                        }, 44, 3, (i, j) => _skin, (u, v) => Y * (NeckHeight - 0.03f));
                        for (int k = 0; k < 9; k++)
                        {
                            // The seam up the side of the head.
                            float y = 0.075f + k * 0.027f, x = -_look.Side * Wide(y) * 0.86f;
                            _c.Rod(Face(x - 0.009f, y, 0.003f), Face(x + 0.013f, y + 0.012f, 0.003f), 0.0026f, Thread, -1f, 4);
                        }
                        Patch(Skull, (u, v) => Y * (NeckHeight + 0.18f), 0.5f + _look.Side * 0.20f, 0.62f, 0.045f, 0.055f, 0.3f, _trim);
                        break;
                    case ScarecrowHead.Gourd:
                    case ScarecrowHead.Pumpkin:
                        float top = NeckHeight + _tall;
                        _c.Bend(t => V(0.018f * t * t, top - 0.012f + 0.062f * t, 0.012f * t), X, _ribs > 0f ? 0.017f : 0.012f, Tint(Leafy, 0.8f), 5, 8);
                        for (int i = 0; i < 5; i++)
                        {
                            var d = Radial(i * Tau / 5f);
                            _c.Rod(V(0f, top + 0.004f, 0f), d * 0.050f + Y * (top - 0.006f), 0.013f, Finish(Tint(Leafy, 0.8f), 0.3f), 0.004f, 6);
                        }
                        break;
                    case ScarecrowHead.Pot:
                        for (int k = 0; k < 2; k++) _c.Ring(Y * (NeckHeight + 0.245f + k * 0.022f), Y, Wide(0.245f + k * 0.022f) + 0.001f, 0.0045f, Tint(Chalk, 0.9f), 34);
                        break;
                    case ScarecrowHead.Bucket:
                        foreach (var y in new[] { 0.050f, 0.262f }) _c.Ring(Y * (NeckHeight + y), Y, Wide(y) + 0.002f, 0.0065f, Tint(Iron, 1.2f), 34);
                        for (int s = -1; s <= 1; s += 2)
                        {
                            _c.Rod(V(s * Wide(0.03f), NeckHeight + 0.034f, 0f), V(s * (Wide(0.03f) + 0.020f), NeckHeight + 0.034f, 0f), 0.013f, Iron, 0.011f, 10);
                            for (int k = 0; k < 6; k++) _c.Rod(Face(s * 0.004f + _apart * 0f + Wide(0.2f) * 0.98f * s, 0.075f + k * 0.030f, -0.002f), Face(Wide(0.2f) * 0.98f * s, 0.075f + k * 0.030f, 0.004f), 0.0055f, Iron, 0.004f, 8);
                        }
                        // Its handle hangs under the chin.
                        _c.Bend(t => V(Mathf.Cos(t * Mathf.PI) * (Wide(0.03f) + 0.012f), NeckHeight + 0.030f - 0.105f * Mathf.Sin(t * Mathf.PI), 0.125f * Mathf.Sin(t * Mathf.PI)), V(0f, 0.7f, 0.7f), 0.0065f, Iron, 20, 7);
                        break;
                    case ScarecrowHead.Straw:
                        foreach (var y in new[] { 0.030f, 0.080f, 0.300f }) _c.Ring(Y * (NeckHeight + y), Y, Wide(y) + 0.004f, 0.0085f, Rope, 30);
                        for (int i = 0; i < 150; i++)
                        {
                            // Bristles, everywhere but on the face.
                            float a = _c.Roll(0f, Tau), y = _c.Roll(0.03f, _tall - 0.02f);
                            if (Mathf.Sin(a) > 0.35f && y > 0.06f && y < 0.29f) continue;
                            var d = Radial(a);
                            float r = Wide(y);
                            _c.Strand(d * (r - 0.01f) + Y * (NeckHeight + y), (d + V(_c.Roll(-0.6f, 0.6f), (y < 0.12f ? -1.1f : 0.6f) + _c.Roll(-0.4f, 0.4f), _c.Roll(-0.6f, 0.6f))).normalized, _c.Roll(0.04f, 0.11f), 0.015f, 0.0045f);
                        }
                        break;
                }
                Features();
            }

            // ------------------------------------------------------------ the face

            private void Features()
            {
                bool painted = _look.Head == ScarecrowHead.Pot || _look.Head == ScarecrowHead.Bucket;
                var ink = painted ? new Color(0.13f, 0.09f, 0.09f, 0.3f) : Thread;
                if (_look.Has(ScarecrowExtras.Cheeks))
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float x = s * (_apart + 0.026f), y = Mathf.Lerp(_mouth, _eyes, 0.36f), side = s;
                        _c.Woven((u, v) => Face(x + 0.021f * v * Mathf.Cos(u * Tau), y + 0.019f * v * Mathf.Sin(u * Tau), 0.0030f), 16, 1, (i, j) => Finish(Tint(Rose, 0.95f), 0.1f), (u, v) => Y * (NeckHeight + 0.18f));
                    }
                for (int s = -1; s <= 1; s += 2) Eye(s, ink);
                Brows(ink);
                Nose();
                Mouth(ink, painted);
            }

            private void Eye(int s, Color ink)
            {
                float x = s * _apart, y = _eyes;
                var kind = _look.Eyes;
                if (kind == ScarecrowEyes.Odd) kind = s == _look.Side ? ScarecrowEyes.Buttons : ScarecrowEyes.Crosses;
                switch (kind)
                {
                    case ScarecrowEyes.Buttons:
                        Button(Face(x, y, 0.005f), Look(x, y), _look.Eyes == ScarecrowEyes.Odd ? 0.031f : 0.026f, s == _look.Side ? Tint(_look.Main == 6 ? _trim : _main, 0.9f) : _look.Eyes == ScarecrowEyes.Odd ? _trim : Tint(_look.Main == 6 ? _trim : _main, 0.9f));
                        break;
                    case ScarecrowEyes.Crosses:
                        for (int d = -1; d <= 1; d += 2)
                        {
                            float slant = d;
                            Trace(t => new Vector2(x + (t - 0.5f) * 0.046f, y + (t - 0.5f) * 0.046f * slant), 0.0058f, ink, 5, 0.003f, 7);
                        }
                        break;
                    case ScarecrowEyes.Closed:
                        Trace(t => new Vector2(x + (t - 0.5f) * 0.058f, y - 0.013f * Mathf.Sin(t * Mathf.PI)), 0.0050f, ink, 9, 0.003f, 7);
                        for (int k = 0; k < 3; k++)
                        {
                            float at = x + (k - 1) * 0.019f, low = y - 0.013f * Mathf.Sin((k * 0.33f + 0.17f) * Mathf.PI);
                            Trace(t => new Vector2(at + (k - 1) * 0.006f * t, low - 0.013f * t), 0.0028f, ink, 2, 0.003f);
                        }
                        break;
                    default:
                        var n = Look(x, y);
                        var p = Face(x, y, -0.002f);
                        _c.Rod(p, p + n * 0.0070f, 0.0215f, Tint(ink, 0.75f), 0.0165f, 16);
                        // The light in it.
                        var glint = Face(x - 0.006f, y + 0.007f, 0.004f);
                        _c.Rod(glint, glint + n * 0.0022f, 0.0050f, Chalk, 0.0035f, 8);
                        break;
                }
            }

            private void Brows(Color ink)
            {
                if (_look.Mouth == ScarecrowMouth.Smile || _look.Mouth == ScarecrowMouth.Stitched) return;
                float slope = _look.Mouth == ScarecrowMouth.Grumpy ? -0.42f : _look.Mouth == ScarecrowMouth.Round ? 0.35f : 0.12f;
                bool bushy = _look.Mouth == ScarecrowMouth.Moustache || _look.Mouth == ScarecrowMouth.Grumpy;
                for (int s = -1; s <= 1; s += 2)
                {
                    float x = s * _apart, side = s, y = _eyes + 0.038f;
                    if (!bushy)
                    {
                        Trace(t => new Vector2(x + side * (t - 0.5f) * 0.050f, y - slope * (t - 0.5f) * 0.050f + 0.008f * Mathf.Sin(t * Mathf.PI)), 0.0045f, ink, 6, 0.003f, 6);
                        continue;
                    }
                    for (int i = 0; i < 11; i++)
                    {
                        float t = i / 10f;
                        var from = Face(x + side * (t - 0.5f) * 0.050f, y - slope * (t - 0.5f) * 0.050f, 0.001f);
                        _c.Strand(from, (Look(x, y) * 0.8f + V(side * 0.75f, 0.35f, 0f)).normalized, _c.Roll(0.022f, 0.032f), 0.004f, 0.0042f, Tint(Walnut, 0.9f));
                    }
                }
            }

            private void Nose()
            {
                float y = Mathf.Lerp(_mouth, _eyes, 0.55f);
                var at = Face(0f, y, -0.004f);
                var n = Look(0f, y);
                switch (_look.Nose)
                {
                    case ScarecrowNose.Patch:
                        _c.Woven((u, v) => Face((u - 0.5f) * 0.050f * (1f - v * 0.96f), y - 0.020f + 0.044f * v, 0.0065f), 4, 4, (i, j) => _second, (u, v) => Y * (NeckHeight + 0.18f));
                        for (int k = 0; k < 6; k++)
                        {
                            float t = k % 3 / 2f, side = k < 3 ? -1f : 1f;
                            var a = new Vector2(side * 0.025f * (1f - t * 0.75f), y - 0.016f + 0.030f * t);
                            _c.Rod(Face(a.x * 0.74f, a.y, 0.009f), Face(a.x * 1.24f, a.y + 0.004f, 0.004f), 0.0022f, Thread, -1f, 4);
                        }
                        break;
                    case ScarecrowNose.Cob:
                        Cob(at, (n + Y * -0.14f).normalized, 0.120f, 0.0205f);
                        break;
                    case ScarecrowNose.Cork:
                        _c.Lump(at + n * 0.013f, V(0.024f, 0.022f, 0.021f), Finish(_look.Head == ScarecrowHead.Pumpkin ? Tint(Leafy, 0.9f) : Brick, 0.3f), 0f, 0.02f, 14);
                        break;
                }
            }

            private void Mouth(Color ink, bool painted)
            {
                float y = _mouth, half = _apart + 0.020f;
                float Bow(float t, float deep) => deep * (4f * (t - 0.5f) * (t - 0.5f) - 1f);
                void Ends(float at)
                {
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float side = s;
                        Trace(t => new Vector2(side * (half + 0.004f - 0.012f * Mathf.Sin(t * Mathf.PI) * 0.3f), at - 0.011f + 0.022f * t), 0.0042f, ink, 3, 0.003f);
                    }
                }
                switch (_look.Mouth)
                {
                    case ScarecrowMouth.Stitched:
                        Trace(t => new Vector2((t - 0.5f) * 2f * half, y + 0.006f * Mathf.Sin(t * 7f + _phase)), 0.0045f, ink, 14, 0.003f, 6);
                        for (int k = 0; k < 8; k++)
                        {
                            float x = ((k + 0.5f) / 8f - 0.5f) * 2f * half, long_ = k % 2 == 0 ? 0.017f : 0.013f;
                            Trace(t => new Vector2(x + 0.003f * (t - 0.5f), y - long_ + 2f * long_ * t), 0.0038f, ink, 3, 0.004f);
                        }
                        break;
                    case ScarecrowMouth.Grin:
                        // A wide open smile with a few teeth missing.
                        Vector3 Inside(float u, float v, float lift) => Face((u - 0.5f) * 2f * half, y + 0.012f + Bow(u, Mathf.Lerp(0.008f, 0.052f, v)), lift);
                        _c.Woven((u, v) => Inside(u, v, 0.0030f), 16, 3, (i, j) => new Color(0.16f, 0.06f, 0.06f, 0.1f), (u, v) => Y * (NeckHeight + 0.18f));
                        int missing = 2 + (_look.Seed >> 6 & 3);
                        for (int k = 1; k < 7; k++)
                        {
                            if (k == missing) continue;
                            float a = k / 8f + 0.066f, b = a + 0.106f;
                            _c.Woven((u, v) => Inside(Mathf.Lerp(a, b, u), v * 0.50f, 0.0062f), 2, 2, (i, j) => Chalk, (u, v) => Y * (NeckHeight + 0.18f));
                        }
                        Trace(t => new Vector2((t - 0.5f) * 2f * half, y + 0.012f + Bow(t, 0.052f)), 0.0040f, ink, 14, 0.003f, 6);
                        Trace(t => new Vector2((t - 0.5f) * 2f * half, y + 0.012f + Bow(t, 0.008f)), 0.0040f, ink, 14, 0.003f, 6);
                        break;
                    case ScarecrowMouth.Round:
                        _c.Woven((u, v) => Face(0.021f * v * Mathf.Cos(u * Tau), y + 0.004f + 0.024f * v * Mathf.Sin(u * Tau), 0.0030f), 18, 1, (i, j) => new Color(0.16f, 0.06f, 0.06f, 0.1f), (u, v) => Y * (NeckHeight + 0.18f));
                        Trace(t => new Vector2(0.022f * Mathf.Cos(t * Tau), y + 0.004f + 0.025f * Mathf.Sin(t * Tau)), 0.0050f, ink, 20, 0.003f, 6);
                        break;
                    case ScarecrowMouth.Moustache:
                        for (int s = -1; s <= 1; s += 2)
                        for (int i = 0; i < 26; i++)
                        {
                            float t = i / 25f;
                            var from = Face(s * (0.004f + 0.042f * t), y + 0.022f + 0.004f * Mathf.Sin(t * 3f), 0.002f);
                            _c.Strand(from, (V(s * (0.55f + 0.7f * t), -0.85f + 0.75f * t, 0f) + Look(s * 0.03f, y) * 0.42f).normalized, Mathf.Lerp(0.034f, 0.056f, t), 0.004f, 0.0058f, _look.Head == ScarecrowHead.Straw ? Tint(Walnut, 1.1f) : i % 2 == 0 ? Straw : Tint(Split, 0.9f));
                        }
                        Trace(t => new Vector2((t - 0.5f) * 0.066f, y - 0.014f + Bow(t, 0.010f)), 0.0045f, ink, 8, 0.003f, 6);
                        break;
                    case ScarecrowMouth.Grumpy:
                        Trace(t => new Vector2((t - 0.5f) * 1.7f * half, y - 0.012f - Bow(t, 0.026f)), 0.0056f, ink, 12, 0.003f, 7);
                        break;
                    default:
                        // The smile everybody draws: one long thread, held by short stitches.
                        Trace(t => new Vector2((t - 0.5f) * 2f * half, y + 0.018f + Bow(t, 0.040f)), 0.0050f, ink, 16, 0.003f, 7);
                        for (int k = 1; k < 8 && !painted; k++)
                        {
                            float t0 = k / 8f, x = (t0 - 0.5f) * 2f * half, low = y + 0.018f + Bow(t0, 0.040f);
                            Trace(t => new Vector2(x, low - 0.010f + 0.020f * t), 0.0030f, ink, 2, 0.004f);
                        }
                        Ends(y + 0.018f);
                        break;
                }
            }

            // ------------------------------------------------------------ the hat

            /// <summary>The hat has a brim or a band for a flower.</summary>
            private bool HatBears => _look.Hat == ScarecrowHat.WideStraw || _look.Hat == ScarecrowHat.TallStraw || _look.Hat == ScarecrowHat.Felt;

            internal void Hat()
            {
                float y = NeckHeight + Brow, r = Wide(Brow) * (_ribs > 0f ? 0.98f : 1.04f) + 0.006f, room = Mathf.Max(0.135f, _tall - Brow + (_ribs > 0f || _look.Head == ScarecrowHead.Gourd ? 0.050f : 0.025f));
                switch (_look.Hat)
                {
                    case ScarecrowHat.Kerchief: Kerchief(); return;
                    case ScarecrowHat.Hair: Hair(); return;
                    case ScarecrowHat.Leather: LeatherHat(y, r, room); break;
                    case ScarecrowHat.Felt: Felt(y, r, room); break;
                    case ScarecrowHat.Basket: OldBasket(y, r, room); break;
                    case ScarecrowHat.TallStraw: StrawHat(y, r, Mathf.Max(0.30f, room + 0.12f), 0.300f, true); break;
                    default: StrawHat(y, r, Mathf.Max(0.150f, room), 0.395f, false); break;
                }
                if (_look.Has(ScarecrowExtras.Sunflower) && HatBears)
                {
                    float a = Mathf.PI * 0.5f - _look.Side * 0.75f;
                    var d = Radial(a);
                    Sunflower(d * (r * 1.02f + 0.012f) + Y * (y + 0.052f), (d + Y * 0.35f).normalized, 0.078f);
                }
                // Straw stuffed under the hat so that it stays on.
                for (int i = 0; i < 30; i++)
                {
                    var d = Radial(Mathf.PI * 0.5f + (i - 14.5f) / 30f * Tau + 0.1f);
                    if (d.z > 0.86f) continue;
                    _c.Strand(d * (r - 0.018f) + Y * (y + 0.005f), (d * 0.42f - Y).normalized, _c.Roll(0.05f, 0.13f), 0f, 0.0050f);
                }
            }

            private void StrawHat(float y, float r, float high, float reach, bool tall)
            {
                float Wave(float a, float t) => t * t * (0.030f * Mathf.Sin(a * 2f + _phase) + 0.016f * Mathf.Sin(a * 5f - _phase)) + (tall ? -0.055f : -0.030f) * t * t + 0.020f * t;
                Vector3 Brim(float u, float v)
                {
                    float a = Angle(u), wide = Mathf.Lerp(r, reach * (1f + 0.018f * Mathf.Sin(a * 9f + _phase)), v);
                    return V(Mathf.Cos(a) * wide, y + Wave(a, v), Mathf.Sin(a) * wide);
                }
                _c.Woven(Brim, 48, 7, (i, j) => Tint(Plait, j == 6 ? 0.86f : 1f), (u, v) => Brim(u, v) - Y, null, 0, int.MaxValue, 0, int.MaxValue, 0.66f);
                // The plaits it is sewn from, round after round.
                for (int k = 1; k <= 5; k++)
                {
                    float v = k / 5f;
                    _c.Bend(t => Brim(t, v * 0.995f) + Y * 0.0015f, Y, k == 5 ? 0.0085f : 0.0042f, Tint(Plait, k == 5 ? 0.90f : 0.80f), 48, 5);
                }
                Vector3 Crown(float u, float v)
                {
                    float a = Angle(u);
                    float narrow = tall ? Mathf.Lerp(1f, 0.10f, Mathf.Pow(v, 0.92f)) : v < 0.72f ? Mathf.Lerp(1f, 0.80f, v / 0.72f) : Mathf.Lerp(0.80f, 0f, Mathf.Pow((v - 0.72f) / 0.28f, 1.4f));
                    float up = tall ? v * high : v < 0.72f ? v / 0.72f * high * 0.88f : high * (0.88f + 0.12f * Mathf.Sin((v - 0.72f) / 0.28f * Mathf.PI * 0.62f));
                    var bent = tall ? V(_look.Side * 0.085f * v * v * v, -0.030f * v * v * v, -0.030f * v * v) : Vector3.zero;
                    float dent = 1f + 0.022f * Mathf.Sin(a * 3f + v * 6f + _phase);
                    return V(Mathf.Cos(a) * r * narrow * dent, y + up, Mathf.Sin(a) * r * narrow * dent) + bent;
                }
                _c.Woven(Crown, 40, 14, (i, j) => Plait, (u, v) => Y * (y + high * 0.4f), null, 0, int.MaxValue, 0, int.MaxValue, 0.6f);
                int rounds = tall ? 9 : 6;
                for (int k = 1; k < rounds; k++)
                {
                    float v = k / (float)rounds;
                    _c.Bend(t => Crown(t, v), Y, 0.0040f, Tint(Plait, 0.80f), 36, 5);
                }
                Band(Crown, tall ? 0.03f : 0.05f, tall ? 0.17f : 0.27f, y);
                for (int i = 0; i < 40; i++)
                {
                    // Loose ends at the rim.
                    float u = _c.Roll(0f, 1f), a = Angle(u);
                    _c.Strand(Brim(u, 0.97f), (Radial(a) + V(_c.Roll(-0.5f, 0.5f), _c.Roll(-0.5f, 0.35f), _c.Roll(-0.5f, 0.5f))).normalized, _c.Roll(0.022f, 0.075f), 0.008f, 0.0042f, Plait);
                }
                if (tall) for (int i = 0; i < 12; i++) _c.Strand(Crown(0.1f, 0.985f), (Y + V(_c.Roll(-0.8f, 0.8f), 0f, _c.Roll(-0.8f, 0.8f))).normalized, _c.Roll(0.05f, 0.09f), 0.02f, 0.0050f);
            }

            private void Band(Func<float, float, Vector3> crown, float low, float high, float y)
            {
                Vector3 Tape(float u, float v)
                {
                    var p = crown(u, Mathf.Lerp(low, high, v));
                    return p + V(p.x, 0f, p.z).normalized * 0.0055f;
                }
                _c.Woven(Tape, 40, 2, (i, j) => Finish(_trim, 0.1f), (u, v) => Y * (y + 0.05f));
                // Its two ends hang behind.
                var knot = Tape(0f, 0.5f);
                _c.Lump(knot + V(0f, 0f, -0.010f), V(0.020f, 0.017f, 0.014f), Finish(_trim, 0.1f), 0f, 0.04f, 10);
                for (int s = -1; s <= 1; s += 2)
                {
                    float side = s;
                    Vector3 Tail(float u, float v) => knot + V(side * (0.012f + 0.050f * v) + (u - 0.5f) * 0.030f, 0.004f - 0.035f * v - 0.10f * v * v, -0.016f - Mathf.Min(0.235f, 0.30f * v));
                    _c.Woven(Tail, 1, 7, (i, j) => _trim, (u, v) => Tail(u, v) - Y, (u, v) => Wind(0.7f * v));
                }
            }

            private void LeatherHat(float y, float r, float room)
            {
                // The cowhand's hat of the backlands: a round crown and a brim folded up in front, with brass on it.
                var hide = _upright ? Tint(Leather, 1.22f) : Tint(new Color(0.60f, 0.36f, 0.18f, 0.3f), 1f);
                float high = Mathf.Max(0.150f, room);
                Vector3 Crown(float u, float v)
                {
                    float a = Angle(u), t = v * Mathf.PI * 0.5f;
                    return V(Mathf.Cos(a) * r * Mathf.Cos(t) * 1.02f, y + high * Mathf.Sin(t), Mathf.Sin(a) * r * Mathf.Cos(t) * 1.02f);
                }
                Vector3 Brim(float u, float v)
                {
                    float a = Angle(u), front = Mathf.Pow(Mathf.Clamp01(Mathf.Sin(a)), 0.8f), back = Mathf.Pow(Mathf.Clamp01(-Mathf.Sin(a)), 1.2f);
                    float fold = Mathf.Lerp(12f, 98f, front) + 42f * back, wide = 0.085f + 0.070f * front + 0.030f * back;
                    float bend = fold * Mathf.Deg2Rad * Mathf.Min(1f, v * 2.2f);
                    float outward = r + 0.004f + wide * v * Mathf.Cos(bend * 0.92f) + 0.016f * Mathf.Sin(Mathf.Min(1f, v * 2f) * Mathf.PI * 0.5f);
                    return V(Mathf.Cos(a) * outward, y + wide * v * Mathf.Sin(bend * 0.92f), Mathf.Sin(a) * outward);
                }
                _c.Woven(Crown, 40, 9, (i, j) => hide, (u, v) => Y * y, null, 0, int.MaxValue, 0, int.MaxValue, 0.6f);
                _c.Woven(Brim, 48, 7, (i, j) => Tint(hide, 0.92f), (u, v) => Y * (y + 0.05f), null, 0, int.MaxValue, 0, int.MaxValue, 0.86f);
                _c.Bend(t => Brim(t, 0.995f), Y, 0.0062f, Tint(hide, 0.66f), 48, 6);
                _c.Bend(t => Crown(t, 0.06f) + V(Mathf.Cos(Angle(t)), 0f, Mathf.Sin(Angle(t))) * 0.004f, Y, 0.0082f, Tint(hide, 0.62f), 40, 6);
                for (int k = 0; k < 4; k++)
                {
                    // The four gores of the crown, laced.
                    float u = k * 0.25f + 0.125f;
                    _c.Bend(t => Crown(u, 0.05f + t * 0.92f) + Y * 0.001f, Radial(Angle(u) + 1.57f), 0.0034f, Tint(hide, 0.62f), 12, 5);
                }
                var front_ = Brim(0.5f, 0.66f);
                Star(front_ + Vector3.forward * 0.006f, (Vector3.forward + Y * -0.12f).normalized, 0.036f);
                for (int s = -1; s <= 1; s += 2)
                for (int k = 1; k <= 2; k++)
                {
                    float u = 0.5f + s * 0.062f * k;
                    var p = Brim(u, 0.66f);
                    var n = V(Mathf.Cos(Angle(u)), -0.1f, Mathf.Sin(Angle(u)));
                    _c.Rod(p - n * 0.002f, p + n * 0.0075f, 0.0125f, Brass, 0.007f, 12);
                }
            }

            private void Star(Vector3 at, Vector3 n, float size)
            {
                var a = Vector3.Cross(Y, n).normalized;
                var b = Vector3.Cross(n, a);
                for (int k = 0; k < 6; k++)
                {
                    float t = k * Tau / 6f + Mathf.PI * 0.5f;
                    var d = a * Mathf.Cos(t) + b * Mathf.Sin(t);
                    _c.Rod(at + n * 0.002f, at + d * size + n * 0.001f, size * 0.23f, Brass, 0.0012f, 6);
                }
                _c.Rod(at - n * 0.002f, at + n * 0.009f, size * 0.30f, Tint(Brass, 1.1f), size * 0.18f, 12);
            }

            private void Felt(float y, float r, float room)
            {
                var cloth = Finish(Tint(_look.Main == 6 ? _second : _main, 0.62f), 0.1f);
                float high = Mathf.Max(0.170f, room);
                Vector3 Crown(float u, float v)
                {
                    float a = Angle(u), side = Mathf.Abs(Mathf.Cos(a));
                    float narrow = v < 0.70f ? Mathf.Lerp(1.02f, 0.86f, v / 0.70f) : Mathf.Lerp(0.86f, 0f, Mathf.Pow((v - 0.70f) / 0.30f, 1.3f));
                    // Pinched in front and creased along the top.
                    float up = v < 0.70f ? v / 0.70f * high : high * (1f - 0.30f * Mathf.Sin((v - 0.70f) / 0.30f * Mathf.PI * 0.5f));
                    float pinch = 1f - 0.13f * Mathf.Clamp01(v * 1.4f) * Mathf.Clamp01(Mathf.Sin(a)) * side;
                    return V(Mathf.Cos(a) * r * narrow * pinch, y + up - 0.030f * v * Mathf.Clamp01(Mathf.Sin(a)), Mathf.Sin(a) * r * narrow * 1.04f);
                }
                Vector3 Brim(float u, float v)
                {
                    float a = Angle(u), wide = Mathf.Lerp(r * 1.01f, 0.315f + 0.012f * Mathf.Sin(a * 4f), v);
                    return V(Mathf.Cos(a) * wide, y + v * v * (0.052f * Mathf.Sin(a * 2f + _phase) + 0.022f * Mathf.Sin(a * 3f) - 0.045f), Mathf.Sin(a) * wide);
                }
                _c.Woven(Brim, 44, 6, (i, j) => cloth, (u, v) => Brim(u, v) - Y);
                _c.Bend(t => Brim(t, 0.995f), Y, 0.0050f, Tint(cloth, 0.72f), 44, 5);
                _c.Woven(Crown, 40, 14, (i, j) => cloth, (u, v) => Y * (y + high * 0.4f));
                Patch(Crown, (u, v) => Y * (y + 0.05f), 0.5f - _look.Side * 0.13f, 0.44f, 0.055f, 0.13f, 0.25f, _second);
                Band(Crown, 0.03f, 0.22f, y);
                // A feather in the band.
                float at = 0.5f - _look.Side * 0.22f;
                var root = Crown(at, 0.10f);
                Petal(root + V(root.x, 0f, root.z).normalized * 0.010f, (Y * 1.1f + V(-_look.Side * 0.25f, 0f, -0.75f)).normalized, V(root.x, 0f, root.z).normalized, 0.235f, 0.021f, _trim, 0.10f);
            }

            private void OldBasket(float y, float r, float room)
            {
                float high = Mathf.Max(0.165f, room);
                Vector3 Side(float u, float v)
                {
                    float a = Angle(u), narrow = v < 0.80f ? Mathf.Lerp(1.16f, 0.84f, v / 0.80f) : Mathf.Lerp(0.84f, 0f, (v - 0.80f) / 0.20f);
                    return V(Mathf.Cos(a) * r * narrow, y - 0.010f + Mathf.Min(1f, v / 0.80f) * high, Mathf.Sin(a) * r * narrow);
                }
                _c.Woven(Side, 40, 10, (i, j) => Wicker, (u, v) => Y * (y + high * 0.4f), null, 0, int.MaxValue, 0, int.MaxValue, 0.5f);
                for (int k = 0; k < 8; k++)
                {
                    // Over one stake and under the next.
                    float v = 0.05f + k * 0.098f, turn = k % 2 * Mathf.PI;
                    _c.Bend(t =>
                    {
                        var p = Side(t, v);
                        return p + V(p.x, 0f, p.z).normalized * (0.004f + 0.0040f * Mathf.Sin(t * Tau * 13f + turn));
                    }, Y, 0.0066f, Tint(Wicker, k % 2 == 0 ? 0.82f : 1.10f), 78, 5);
                }
                _c.Bend(t => Side(t, 0f), Y, 0.0125f, Tint(Wicker, 0.86f), 40, 7);
                _c.Ring(Y * (y - 0.010f + high), Y, r * 0.84f, 0.009f, Tint(Wicker, 0.9f), 34);
                _c.Bend(t => V(-_look.Side * (r * 1.12f + 0.055f * Mathf.Sin(t * Mathf.PI)), y + 0.055f + 0.010f * t, Mathf.Lerp(-0.060f, 0.060f, t)), Y, 0.0085f, Walnut, 12, 6);
            }

            private void Kerchief()
            {
                // Tied under the chin, the point behind.
                Vector3 Cap(float u, float v)
                {
                    float a = Angle(u), front = Mathf.Clamp01(Mathf.Sin(a));
                    float low = Mathf.Lerp(0.075f, Brow - 0.008f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.10f, 0.55f, Mathf.Sin(a))));
                    float at = Mathf.Lerp(low, _tall + 0.012f, v);
                    float r = v > 0.985f ? 0f : (at < _tall ? Wide(at) : 0f) + 0.012f + 0.004f * Mathf.Sin(a * 7f + v * 6f) * (1f - v);
                    return V(Mathf.Cos(a) * r, NeckHeight + at + 0.010f * front * (1f - v), Mathf.Sin(a) * r * 0.99f);
                }
                _c.Woven(Cap, 44, 14, (i, j) => j == 0 ? _second : _trim, (u, v) => Y * (NeckHeight + 0.18f));
                for (int i = 0; i < 46; i++)
                {
                    float u = Mathf.Repeat(i * 0.618f, 1f), v = 0.14f + 0.72f * ((i + 0.5f) / 46f);
                    var n = Out(Cap, u, v, Y * (NeckHeight + 0.18f));
                    var p = Cap(u, v);
                    _c.Rod(p, p + n * 0.0022f, 0.0085f, Chalk, 0.0070f, 9);
                }
                for (int s = -1; s <= 1; s += 2)
                {
                    float side = s;
                    // Along the cheeks to the knot, and the two ends of it.
                    Vector3 Strip(float u, float v)
                    {
                        float at = Mathf.Lerp(0.115f, 0.004f, v), a = Mathf.Lerp(0.12f, 1.35f, v);
                        float r = Wide(Mathf.Max(0.004f, at)) + 0.013f;
                        return V(side * Mathf.Cos(a) * r, NeckHeight + at + (u - 0.5f) * Mathf.Lerp(0.075f, 0.022f, v), Mathf.Sin(a) * r);
                    }
                    _c.Woven(Strip, 2, 9, (i, j) => _trim, (u, v) => Y * (NeckHeight + 0.06f));
                    Vector3 End(float u, float v) => V(side * (0.010f + 0.055f * v) + (u - 0.5f) * 0.034f * (1f + v), NeckHeight - 0.012f - 0.085f * v, Wide(0.004f) + 0.020f + 0.045f * Mathf.Sqrt(v));
                    _c.Woven(End, 2, 5, (i, j) => _trim, (u, v) => End(u, v) - Vector3.forward, (u, v) => Wind(0.4f * v));
                }
                _c.Lump(V(0f, NeckHeight - 0.004f, Wide(0.004f) + 0.018f), V(0.021f, 0.018f, 0.016f), _trim, 0f, 0.04f, 10);
                Vector3 Point(float u, float v) => V((u - 0.5f) * 0.27f * (1f - v * 0.94f), NeckHeight + 0.100f - 0.20f * v, -Wide(0.10f) - 0.014f - 0.075f * Mathf.Sin(v * 1.8f));
                _c.Woven(Point, 6, 7, (i, j) => j == 6 ? _second : _trim, (u, v) => Point(u, v) + Vector3.forward, (u, v) => Wind(0.45f * v));
            }

            private void Hair()
            {
                var dye = _upright ? Straw : new Color(0.68f, 0.36f, 0.16f, 0f);
                for (int i = 0; i < 230; i++)
                {
                    float a = _c.Roll(0f, Tau), front = Mathf.Sin(a);
                    var d = Radial(a);
                    float at = _c.Roll(0.80f, 0.99f) * _tall;
                    var root = d * (Wide(at) * 0.92f) + Y * (NeckHeight + at);
                    // A fringe in front, and long at the sides and the back.
                    float length = front > 0.45f ? _c.Roll(0.07f, 0.12f) : _c.Roll(0.20f, 0.34f);
                    _c.Strand(root, (d + Y * _c.Roll(-0.35f, 0.25f)).normalized, length, front > 0.45f ? 0.055f : length * 0.95f, 0.0074f, dye);
                }
                for (int s = -1; s <= 1; s += 2)
                {
                    // Two bunches tied with ribbon.
                    var at = V(s * (Wide(0.25f) + 0.012f), NeckHeight + 0.255f, -0.02f);
                    for (int i = 0; i < 46; i++)
                    {
                        float a = i * 2.39996f, r = Mathf.Sqrt((i + 0.5f) / 46f);
                        _c.Strand(at + V(s * 0.012f, Mathf.Cos(a) * r * 0.018f, Mathf.Sin(a) * r * 0.018f), V(s, 0.15f + Mathf.Cos(a) * r * 0.55f, Mathf.Sin(a) * r * 0.55f).normalized, _c.Roll(0.16f, 0.23f), 0.15f, 0.0068f, dye);
                    }
                    _c.Ring(at + X * (s * 0.030f), X, 0.025f, 0.0095f, Finish(_trim, 0.1f), 14);
                    for (int k = -1; k <= 1; k += 2) Petal(at + X * (s * 0.032f) + Y * 0.018f, V(s * 0.25f, 0.45f, k).normalized, X * s, 0.082f, 0.024f, _trim, 0.10f);
                }
            }
        }
    }
}
