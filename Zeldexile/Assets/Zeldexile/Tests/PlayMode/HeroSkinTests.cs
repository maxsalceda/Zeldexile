using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;

namespace Zeldexile.Tests
{
    /// <summary>
    /// The shade of the body's bare skin (neck, chest, forearms, fingers) against the face's. Before the fix the body
    /// skin, facing up, took the sky's blue under the cool shadow tint and read mauve beside the peach face, and the
    /// neck stepped where the head's warm tone began (rest y 1388 mm). Measured in the build (-zxinkretrato, day, no
    /// post), hue and saturation in shadow: face 10.1 / 0.342; neck 350.8 / 0.277 -> 9.5 / 0.353, chest 348.9 / 0.269
    /// -> 9.3 / 0.353, hands 355.0 / 0.285 -> 7.6 / 0.342. The seam, 24 mm a side on the front portrait: 7.1 -> 2.1
    /// levels. Lit hue: face 30.7, neck 28.0 -> 32.7, chest 28.0 -> 31.8 (37.9 and 39.1 with the head's whole warm
    /// tone, which read cream). Here, under the same day fill with the sun behind the hero: face H 11.3 S 0.333; neck
    /// 346.7 / 0.255 -> 10.7 / 0.359, chest 347.0 / 0.261 -> 10.7 / 0.359, hands 355.7 / 0.288 -> 9.6 / 0.359; the
    /// seam at most 2.0 levels; lit, face 34.5 and body 35.4.
    /// </summary>
    public sealed class HeroSkinTests
    {
        private const float Seam = 1388f;

        private struct Shot
        {
            public Color32[] Color;
            public Color32[] Light;
            public Color32[] Rest;
        }

        [UnityTest]
        public IEnumerator BodySkinShadeMatchesTheFace()
        {
            const int width = 1600, height = 900;
            var holder = new GameObject("Pele do corpo");
            holder.transform.position = new Vector3(0f, 800f, 0f);
            Camera camera = null;
            RenderTexture target = null;
            Texture2D read = null;
            Material probe = null;
            Light sun = null;
            var others = new List<Light>();
            // The day's world fill, as the build sets it at 10 h; no fog, clouds, night fill or wet coat.
            var names = new[] { "_ZxAmbient", "_ZxHemiSky", "_ZxHemiGround", "_ZxFogParams", "_ZxKeyLight", "_ZxCloudParams", "_ZxSkyHorizon" };
            var saved = new Vector4[names.Length];
            for (var i = 0; i < names.Length; i++) saved[i] = Shader.GetGlobalVector(names[i]);
            var wetness = Shader.GetGlobalFloat("_ZxWetness");
            Shader.SetGlobalVector("_ZxAmbient", Vector4.one);
            Shader.SetGlobalVector("_ZxHemiSky", new Vector4(0.825f, 0.953f, 1.132f, 1f));
            Shader.SetGlobalVector("_ZxHemiGround", new Vector4(0.97f, 0.969f, 0.816f, 1f));
            Shader.SetGlobalVector("_ZxFogParams", Vector4.zero);
            Shader.SetGlobalVector("_ZxKeyLight", Vector4.zero);
            Shader.SetGlobalVector("_ZxCloudParams", Vector4.zero);
            Shader.SetGlobalVector("_ZxSkyHorizon", Vector4.zero);
            Shader.SetGlobalFloat("_ZxWetness", 0f);
            try
            {
                foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (light.enabled) { light.enabled = false; others.Add(light); }
                CharacterRig.Build(holder.transform, HeroRunway.Style(HeroRunway.Meshy));
                var skin = holder.GetComponentInChildren<HeroLocks>().GetComponent<SkinnedMeshRenderer>();
                foreach (var renderer in holder.GetComponentsInChildren<Renderer>(true))
                    if (renderer != skin) renderer.enabled = false;
                skin.gameObject.layer = 31;
                var paint = skin.sharedMaterial;
                probe = new Material(Shader.Find("Hidden/Zeldexile/HeroLightProbe"));
                probe.SetTexture("_MainTex", paint.GetTexture("_MainTex"));
                probe.SetFloat("_BandOffset", paint.GetFloat("_BandOffset"));
                probe.SetFloat("_BandSoftness", paint.GetFloat("_BandSoftness"));

                sun = new GameObject("Sol do teste de pele").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.shadows = LightShadows.None;
                sun.color = new Color(1f, 0.98f, 0.932f);
                sun.intensity = 1.059f;
                yield return null;
                yield return null;

                camera = new GameObject("Câmera do teste de pele").AddComponent<Camera>();
                camera.cullingMask = 1 << 31;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(1f, 0f, 1f, 1f);
                camera.allowHDR = false;
                camera.allowMSAA = false;
                camera.fieldOfView = 30f;
                camera.nearClipPlane = 0.035f;
                camera.enabled = false;
                target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                read = new Texture2D(width, height, TextureFormat.RGBA32, false);
                camera.targetTexture = target;

                Color32[] Render()
                {
                    camera.Render();
                    var active = RenderTexture.active;
                    RenderTexture.active = target;
                    read.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    RenderTexture.active = active;
                    return read.GetPixels32();
                }

                Shot Shoot()
                {
                    var shot = new Shot { Color = Render() };
                    var materials = skin.sharedMaterials;
                    var probes = new Material[materials.Length];
                    for (var i = 0; i < probes.Length; i++) probes[i] = probe;
                    skin.sharedMaterials = probes;
                    probe.SetFloat("_ProbeMode", 0f);
                    shot.Light = Render();
                    probe.SetFloat("_ProbeMode", 2f);
                    shot.Rest = Render();
                    skin.sharedMaterials = materials;
                    return shot;
                }

                var root = holder.transform;
                void Aim(float aim, float distance)
                {
                    var turn = Quaternion.Euler(1f, root.eulerAngles.y + 180f, 0f);
                    var focus = root.position + Vector3.up * aim;
                    camera.transform.SetPositionAndRotation(focus - turn * Vector3.forward * distance, turn);
                }

                // Shade: the sun behind the hero, so all the skin the lens sees is on the shadow side. Light: the sun
                // above the lens.
                var behind = Quaternion.LookRotation(root.forward + Vector3.down * 0.3f);
                var front = Quaternion.LookRotation(-root.forward + Vector3.down * 0.6f);
                // The face portrait of -zxhero (face, neck, chest) and the front of the body down to the hands.
                Aim(1.48f, 0.97f);
                sun.transform.rotation = behind;
                var faceShade = Shoot();
                sun.transform.rotation = front;
                var faceLit = Shoot();
                Aim(1.0f, 2.3f);
                sun.transform.rotation = behind;
                var bodyShade = Shoot();

                var face = Region(faceShade, false, (x, y, w) => y >= 1412f && y < 1462f && Mathf.Abs(x) <= 48f);
                var neck = Region(faceShade, false, (x, y, w) => w > 0.9f && y >= 1330f && y < Seam);
                var chest = Region(faceShade, false, (x, y, w) => w > 0.9f && y >= 1240f && y < 1330f);
                var hands = Region(bodyShade, false, (x, y, w) => w > 0.9f && y < 1240f);
                var faceLight = Region(faceLit, true, (x, y, w) => y >= 1412f && y < 1462f && Mathf.Abs(x) <= 48f);
                var neckLight = Region(faceLit, true, (x, y, w) => w > 0.9f && y >= 1240f && y < Seam);
                Debug.Log($"Skin in shade: face {face}; neck {neck}; chest {chest}; hands {hands}");
                Debug.Log($"Skin in light: face {faceLight}; neck and chest {neckLight}");

                Assert.That(face.Count, Is.GreaterThan(2000), "the face fills the portrait");
                foreach (var (label, part) in new[] { ("neck", neck), ("chest", chest), ("hands", hands) })
                {
                    Assert.That(part.Count, Is.GreaterThan(500), label + ": bare skin on the shadow side");
                    Assert.That(Mathf.Abs(Mathf.DeltaAngle(part.Hue, face.Hue)), Is.LessThan(6f),
                        label + ": the face's warm hue in shade (16 to 25 degrees cooler, mauve, before)");
                    Assert.That(part.Saturation, Is.GreaterThan(face.Saturation - 0.03f),
                        label + ": as saturated as the face in shade (0.05 to 0.08 greyer before)");
                }
                Assert.That(neckLight.Count, Is.GreaterThan(500), "lit neck and chest");
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(neckLight.Hue, faceLight.Hue)), Is.LessThan(4f),
                    "lit body skin stays peach like the face (7 to 8 degrees yellower with the head's whole warm tone)");

                // Both sides of the seam under one light: 24 mm (10 px of the far front portrait) and 6 mm (10 px of
                // this close one). Up to 7 levels apart before.
                foreach (var band in new[] { 24f, 6f })
                {
                    var above = Region(faceShade, false, (x, y, w) => Mathf.Abs(x) < 70f && y >= Seam && y < Seam + band);
                    var below = Region(faceShade, false, (x, y, w) => Mathf.Abs(x) < 70f && y < Seam && y >= Seam - band);
                    var step = above.Mean - below.Mean;
                    Debug.Log($"Neck seam {band} mm: above {above.Mean} ({above.Count} px), below {below.Mean} ({below.Count} px)");
                    Assert.That(above.Count, Is.GreaterThan(200));
                    Assert.That(below.Count, Is.GreaterThan(200));
                    Assert.That(Mathf.Max(Mathf.Abs(step.x), Mathf.Abs(step.y), Mathf.Abs(step.z)), Is.LessThanOrEqualTo(3f),
                        $"no step in the neck at {band} mm a side: at most 3 levels a channel");
                }

                // The skin weight stays off cloth, leather and metal: what it marks renders as skin. Pixels within
                // 3 px of its edge are left out, where the contour's ink lies over the skin.
                var mask = new bool[bodyShade.Light.Length];
                for (var i = 0; i < mask.Length; i++)
                    mask[i] = !IsBackground(bodyShade.Light[i]) && bodyShade.Light[i].a >= 26;
                int marked = 0, foreign = 0;
                for (var row = 3; row < height - 3; row++)
                for (var col = 3; col < width - 3; col++)
                {
                    var i = row * width + col;
                    if (!mask[i] || !mask[i - 3] || !mask[i + 3] || !mask[i - 3 * width] || !mask[i + 3 * width]) continue;
                    marked++;
                    if (!Skinlike(bodyShade.Color[i])) foreign++;
                }
                Debug.Log($"Skin weight: marked={marked} px, not skin colored={foreign}");
                Assert.That(marked, Is.GreaterThan(1000));
                Assert.That(foreign, Is.LessThan(marked / 50), "the skin weight does not reach cloth, leather or metal");
            }
            finally
            {
                for (var i = 0; i < names.Length; i++) Shader.SetGlobalVector(names[i], saved[i]);
                Shader.SetGlobalFloat("_ZxWetness", wetness);
                foreach (var light in others) if (light != null) light.enabled = true;
                if (sun != null) Object.Destroy(sun.gameObject);
                if (camera != null) { camera.targetTexture = null; Object.Destroy(camera.gameObject); }
                if (target != null) target.Release();
                if (read != null) Object.Destroy(read);
                if (probe != null) Object.Destroy(probe);
                Object.Destroy(holder);
            }
        }

        private readonly struct Sample
        {
            public readonly int Count;
            public readonly Vector3 Mean;
            public readonly float Hue, Saturation, Value;

            public Sample(int count, Vector3 mean, Vector3 median)
            {
                Count = count;
                Mean = mean;
                Color.RGBToHSV(new Color(median.x / 255f, median.y / 255f, median.z / 255f), out var h, out var s, out var v);
                Hue = h * 360f;
                Saturation = s;
                Value = v;
            }

            public override string ToString() => $"n={Count} mean=({Mean.x:F1},{Mean.y:F1},{Mean.z:F1}) H={Hue:F1} S={Saturation:F3} V={Value:F3}";
        }

        // Skin colored pixels of the surface, lit (band over 0.9) or in shade (under 0.1), whose rest position and body
        // skin weight pass the filter. Medians for the tone, so ink lines and the brows do not pull it.
        private static Sample Region(Shot shot, bool lit, System.Func<float, float, float, bool> keep)
        {
            var r = new List<float>();
            var g = new List<float>();
            var b = new List<float>();
            var sum = Vector3.zero;
            for (var i = 0; i < shot.Color.Length; i++)
            {
                var c = shot.Color[i];
                if (IsBackground(shot.Light[i]) || !Skinlike(c)) continue;
                var band = shot.Light[i].r / 255f;
                if (lit ? band < 0.9f : band > 0.1f) continue;
                var p = shot.Rest[i];
                var x = (p.r * 256 + p.g) / 65535f * 1024f - 512f;
                var y = (p.b * 256 + p.a) / 65535f * 1700f;
                if (!keep(x, y, shot.Light[i].a / 255f)) continue;
                r.Add(c.r); g.Add(c.g); b.Add(c.b);
                sum += new Vector3(c.r, c.g, c.b);
            }
            if (r.Count == 0) return new Sample(0, Vector3.zero, Vector3.zero);
            return new Sample(r.Count, sum / r.Count, new Vector3(Median(r), Median(g), Median(b)));
        }

        private static float Median(List<float> values)
        {
            values.Sort();
            return values[values.Count / 2];
        }

        // The clear color; the light probe never writes it on the surface, whose cast shade (G) is 1 without shadows.
        private static bool IsBackground(Color32 c) => c.r == 255 && c.g == 0 && c.b == 255;

        // Peach to mauve, not grey, hair red, cloth or ink: the hue band both the old and the new skin shade fall in.
        private static bool Skinlike(Color32 c)
        {
            Color.RGBToHSV(c, out var h, out var s, out var v);
            var hue = h * 360f;
            return (hue >= 320f || hue <= 45f) && s >= 0.12f && s <= 0.6f && v >= 0.3f;
        }
    }
}
