using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;

namespace Zeldexile.Tests
{
    /// <summary>
    /// The hero's body contour (the hull pass of Zeldexile/ToonOutlineTextured). Before the fix it read the flipped
    /// projection of a render texture as negative, so it stayed at 1.2 px, pushed its vertical half into the body and
    /// drew no line above or below a horizontal arm; it was also pushed along the split normals of the import and
    /// opened at 6 572 body vertices. Numbers measured in the build (-zxink, arms out, play camera at 1080p): edge
    /// coverage 46 % -> 94 %, horizontal edges 2.5 % -> 96 %, median line 1.0 -> 2.0 px, 4 px up close.
    /// </summary>
    public sealed class HeroInkTests
    {
        private const float RestNeck = 1388f;

        [Test]
        public void HullDirectionIsSharedByEveryCopyOfABodyVertex()
        {
            var holder = new GameObject("Contorno");
            try
            {
                CharacterRig.Build(holder.transform, HeroRunway.Style(HeroRunway.Meshy));
                var skin = holder.GetComponentInChildren<HeroLocks>().GetComponent<SkinnedMeshRenderer>();
                var mesh = skin.sharedMesh;
                var points = mesh.vertices;
                var normals = mesh.normals;
                var tangents = mesh.tangents;
                var rest = new List<Vector3>();
                mesh.GetUVs(2, rest);
                Assert.That(tangents.Length, Is.EqualTo(points.Length), "HeroInk bakes the hull direction in the tangents");
                Assert.That(rest.Count, Is.EqualTo(points.Length));

                var first = new Dictionary<Vector3, int>(points.Length);
                int body = 0, shared = 0, open = 0, against = 0;
                for (var i = 0; i < points.Length; i++)
                {
                    if (rest[i].y >= RestNeck) continue;
                    body++;
                    var push = (Vector3)tangents[i];
                    Assert.That(push.magnitude, Is.EqualTo(1f).Within(0.01f));
                    if (Vector3.Dot(push, normals[i]) < -0.2f) against++;
                    if (!first.TryGetValue(points[i], out var head)) { first.Add(points[i], i); continue; }
                    shared++;
                    if (Vector3.Angle(push, tangents[head]) > 0.5f) open++;
                }
                Debug.Log($"Hull directions: body vertices={body} copies={shared} open={open} against own normal={against}");
                Assert.That(shared, Is.GreaterThan(5000), "the body keeps its seams; they are what the weld closes");
                Assert.That(open, Is.EqualTo(0), "copies of a position must push the hull the same way (6 572 opened before)");
                Assert.That(against, Is.LessThan(body / 500), "the welded direction stays on the side the surface faces");

                // Thinner line on the fingers, full weight on the trunk and legs.
                var weights = mesh.boneWeights;
                var bones = skin.bones;
                int fingers = 0, thin = 0, trunk = 0, full = 0;
                for (var i = 0; i < points.Length; i++)
                {
                    if (rest[i].y >= RestNeck || weights[i].weight0 < 0.9f) continue;
                    var name = bones[weights[i].boneIndex0].name;
                    if (name.Contains("HandIndex") || name.Contains("HandMiddle") || name.Contains("HandRing"))
                    {
                        fingers++;
                        if (tangents[i].w < 0.7f) thin++;
                    }
                    else if (name.EndsWith("Spine") || name.EndsWith("UpLeg"))
                    {
                        trunk++;
                        if (Mathf.Approximately(tangents[i].w, 1f)) full++;
                    }
                }
                Assert.That(fingers, Is.GreaterThan(100));
                Assert.That(thin, Is.EqualTo(fingers), "finger lines are thinner");
                Assert.That(full, Is.EqualTo(trunk), "body lines keep the full width");
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        [UnityTest]
        public IEnumerator BodyLineHoldsAroundTheArmsAtEveryDistance()
        {
            const int width = 1920, height = 1080;
            var holder = new GameObject("Contorno na tela");
            holder.transform.position = new Vector3(0f, 800f, 0f);
            Camera camera = null;
            RenderTexture target = null;
            Texture2D read = null;
            // Plain, light-independent line colors: no fog and the daylight shade multiplier.
            var ambient = Shader.GetGlobalVector("_ZxAmbient");
            var fog = Shader.GetGlobalVector("_ZxFogParams");
            Shader.SetGlobalVector("_ZxAmbient", Vector4.one);
            Shader.SetGlobalVector("_ZxFogParams", Vector4.zero);
            try
            {
                var rig = CharacterRig.Build(holder.transform, HeroRunway.Style(HeroRunway.Meshy));
                var skin = holder.GetComponentInChildren<HeroLocks>().GetComponent<SkinnedMeshRenderer>();
                foreach (var renderer in holder.GetComponentsInChildren<Renderer>(true))
                    if (renderer != skin) renderer.enabled = false;
                skin.gameObject.layer = 31;
                // Arms out, a little below horizontal: long silhouettes facing up and down.
                rig.ArmL.localRotation = Quaternion.Euler(0f, 0f, -84f);
                rig.ArmR.localRotation = Quaternion.Euler(0f, 0f, 84f);
                yield return null;
                yield return null;

                camera = new GameObject("Câmera do teste de contorno").AddComponent<Camera>();
                camera.cullingMask = 1 << 31;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(1f, 0f, 1f, 1f);
                camera.allowHDR = false;
                camera.allowMSAA = false;
                camera.fieldOfView = 60f;
                camera.nearClipPlane = 0.05f;
                camera.farClipPlane = 100f;
                camera.enabled = false;
                target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                read = new Texture2D(width, height, TextureFormat.RGBA32, false);
                camera.targetTexture = target;
                var hide = new MaterialPropertyBlock();

                Color32[] Shoot()
                {
                    camera.Render();
                    var active = RenderTexture.active;
                    RenderTexture.active = target;
                    read.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    RenderTexture.active = active;
                    return read.GetPixels32();
                }

                var root = holder.transform;
                var results = new Dictionary<string, Line>();
                // The play camera's depth to the hips (5.49 m), its closest zoom and its farthest.
                foreach (var (label, distance, aim) in new[] { ("jogo", 5.49f, 0.95f), ("perto", 1.34f, 1.25f), ("longe", 12.14f, 0.95f) })
                {
                    var focus = root.position + Vector3.up * aim;
                    camera.transform.SetPositionAndRotation(focus + root.forward * distance, Quaternion.LookRotation(-root.forward));
                    skin.SetPropertyBlock(null);
                    var lit = Shoot();
                    hide.SetFloat("_OutlineWidth", 0f);
                    skin.SetPropertyBlock(hide);
                    var bare = Shoot();
                    skin.SetPropertyBlock(null);
                    var neck = camera.WorldToScreenPoint(rig.Neck.position).y;
                    var line = Measure(lit, bare, width, height, neck);
                    results[label] = line;
                    Debug.Log($"Body line {label}: edges={line.Edges} covered={line.Covered:P1} horizontal={line.Horizontal:P1} " +
                              $"median={line.Median:F2} px warmest R/B={line.Warm:F2} darkest={line.Darkest:F0}");
                }

                var play = results["jogo"];
                Assert.That(play.Edges, Is.GreaterThan(500));
                Assert.That(play.Covered, Is.GreaterThan(0.9f), "line all around the body (46 % before)");
                Assert.That(play.Horizontal, Is.GreaterThan(0.85f), "line above and below the arms (2.5 % before)");
                Assert.That(play.Median, Is.InRange(1.5f, 2.5f), "about 2 px at the play distance in 1080p");
                Assert.That(play.Warm, Is.GreaterThan(1.8f), "a warm line on the skin, from its albedo (one near black color before)");
                Assert.That(play.Darkest, Is.LessThan(45f), "a near black line on the navy cloth");
                Assert.That(results["perto"].Covered, Is.GreaterThan(0.9f), "the line holds at the closest zoom");
                Assert.That(results["perto"].Median, Is.InRange(3f, 4.5f), "bolder up close, but not past about 4 px");
                Assert.That(results["longe"].Covered, Is.GreaterThan(0.8f), "the line does not vanish far away");
                Assert.That(results["longe"].Median, Is.InRange(1f, 2f));
            }
            finally
            {
                Shader.SetGlobalVector("_ZxAmbient", ambient);
                Shader.SetGlobalVector("_ZxFogParams", fog);
                if (camera != null) { camera.targetTexture = null; Object.Destroy(camera.gameObject); }
                if (target != null) target.Release();
                if (read != null) Object.Destroy(read);
                Object.Destroy(holder);
            }
        }

        // The first body line blended into the head's over rest y 1388..1420 mm, so the underside of the jaw took the
        // wider body hull: a new dark line under the chin in the face portraits (rosto 60 px, perfil 177 px of new ink
        // on that band). Skin and hair keep the head's own line from 1388 mm up; only the collar takes the body's.
        // Here the body line is made 6 px wide: nothing on the face, the chin or the line around them may move.
        [UnityTest]
        public IEnumerator ChinAndNeckKeepTheHeadsOwnLine()
        {
            const int width = 1600, height = 900;
            var holder = new GameObject("Contorno do rosto");
            holder.transform.position = new Vector3(0f, 800f, 0f);
            Camera camera = null;
            RenderTexture target = null;
            Texture2D read = null;
            Material probe = null;
            try
            {
                CharacterRig.Build(holder.transform, HeroRunway.Style(HeroRunway.Meshy));
                var skin = holder.GetComponentInChildren<HeroLocks>().GetComponent<SkinnedMeshRenderer>();
                foreach (var renderer in holder.GetComponentsInChildren<Renderer>(true))
                    if (renderer != skin) renderer.enabled = false;
                skin.gameObject.layer = 31;
                probe = new Material(Shader.Find("Hidden/Zeldexile/HeroInkProbe"));
                probe.SetTexture("_MainTex", skin.sharedMaterial.GetTexture("_MainTex"));
                yield return null;
                yield return null;

                camera = new GameObject("Câmera do teste do rosto").AddComponent<Camera>();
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

                Color32[] Shoot()
                {
                    camera.Render();
                    var active = RenderTexture.active;
                    RenderTexture.active = target;
                    read.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    RenderTexture.active = active;
                    return read.GetPixels32();
                }

                var wide = new MaterialPropertyBlock();
                wide.SetFloat("_InkPx", 6f);
                wide.SetFloat("_InkMinPx", 6f);
                wide.SetFloat("_InkMaxPx", 6f);
                wide.SetFloat("_InkTone", 1f);
                var root = holder.transform;
                // The face portraits of -zxhero: front and three-quarter, the lens aimed at the chin.
                foreach (var (label, yaw, aim, distance) in new[] { ("rosto", 0f, 1.48f, 0.97f), ("perfil", -46f, 1.46f, 1.05f) })
                {
                    var turn = Quaternion.Euler(1f, root.eulerAngles.y + 180f + yaw, 0f);
                    var focus = root.position + Vector3.up * aim;
                    camera.transform.SetPositionAndRotation(focus - turn * Vector3.forward * distance, turn);
                    skin.SetPropertyBlock(null);
                    var usual = Shoot();
                    skin.SetPropertyBlock(wide);
                    var bold = Shoot();
                    skin.SetPropertyBlock(null);
                    var materials = skin.sharedMaterials;
                    var probes = new Material[materials.Length];
                    for (var i = 0; i < probes.Length; i++) probes[i] = probe;
                    skin.sharedMaterials = probes;
                    probe.SetFloat("_ProbeMode", 0f);
                    var restY = Shoot();
                    probe.SetFloat("_ProbeMode", 1f);
                    var kept = Shoot();
                    skin.sharedMaterials = materials;

                    var count = usual.Length;
                    var body = new bool[count];
                    var collar = new bool[count];
                    var head = new bool[count];
                    int region = 0, moved = 0, movedAnywhere = 0, faceLosesHeadLine = 0;
                    for (var i = 0; i < count; i++)
                    {
                        var p = restY[i];
                        body[i] = !(p.r == 255 && p.g == 0 && p.b == 255);
                        if (!body[i]) continue;
                        // Probe B: rest y over 1280..1480 mm (138 = 1388 mm, 158 = 1404 mm, 107 = 1364 mm). Mode 1:
                        // R = the share of the head's line, B = rest z over -160..+90 mm (159 = -5 mm, the face side).
                        head[i] = p.b >= 138;
                        collar[i] = p.b >= 107 && kept[i].r < 255;
                        if (p.b >= 158 && kept[i].b >= 159 && kept[i].r < 255) faceLosesHeadLine++;
                    }
                    // The collar's own line is 6 px wide here: leave 8 px around it to the transition.
                    var nearCollar = Grow(collar, width, height, 8);
                    var aroundHead = Grow(head, width, height, 4);
                    for (var i = 0; i < count; i++)
                    {
                        var changed = usual[i].r != bold[i].r || usual[i].g != bold[i].g || usual[i].b != bold[i].b;
                        if (changed) movedAnywhere++;
                        if (!(head[i] || (aroundHead[i] && !body[i])) || nearCollar[i]) continue;
                        region++;
                        if (changed) moved++;
                    }
                    Debug.Log($"Head line {label}: face and its rim={region} px, moved with the body line={moved}, " +
                              $"moved anywhere={movedAnywhere}, chin and face vertices off the head line={faceLosesHeadLine}");
                    Assert.That(region, Is.GreaterThan(20000), label + ": the face fills the portrait");
                    Assert.That(movedAnywhere, Is.GreaterThan(500), label + ": the collar and shoulders do take the body line");
                    Assert.That(faceLosesHeadLine, Is.Zero, label + ": the jaw and the chin keep the head's line");
                    Assert.That(moved, Is.Zero, label + ": the chin, the jaw and the face line stay as reviewed");
                }
            }
            finally
            {
                if (camera != null) { camera.targetTexture = null; Object.Destroy(camera.gameObject); }
                if (target != null) target.Release();
                if (read != null) Object.Destroy(read);
                if (probe != null) Object.Destroy(probe);
                Object.Destroy(holder);
            }
        }

        // ToonOutlineTextured without the hero keyword (Kaya and Anahí): _OutlineWidth is a width in metres at the play
        // distance, and ZxHeroLine (HeroLine.cginc) thins it more slowly than the figure, also above and below the shape. Before, the flipped projection pinned it at 1.2 px on the sides
        // and left the top and bottom bare.
        [UnityTest]
        public IEnumerator OtherMaterialsKeepTheirWidthInMetres()
        {
            const int width = 1920, height = 1080;
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "Esfera do contorno";
            ball.transform.position = new Vector3(0f, 800f, 0f);
            ball.layer = 31;
            Object.DestroyImmediate(ball.GetComponent<Collider>());
            var paint = new Material(Shader.Find("Zeldexile/ToonOutlineTextured"));
            ball.GetComponent<Renderer>().sharedMaterial = paint;
            Camera camera = null;
            RenderTexture target = null;
            Texture2D read = null;
            try
            {
                yield return null;
                camera = new GameObject("Câmera do teste da esfera").AddComponent<Camera>();
                camera.cullingMask = 1 << 31;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(1f, 0f, 1f, 1f);
                camera.allowHDR = false;
                camera.allowMSAA = false;
                camera.fieldOfView = 60f;
                camera.enabled = false;
                target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                read = new Texture2D(width, height, TextureFormat.RGBA32, false);
                camera.targetTexture = target;
                camera.transform.SetPositionAndRotation(ball.transform.position + Vector3.back * 5f, Quaternion.identity);

                Color32[] Shoot(float metres)
                {
                    paint.SetFloat("_OutlineWidth", metres);
                    camera.Render();
                    var active = RenderTexture.active;
                    RenderTexture.active = target;
                    read.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    RenderTexture.active = active;
                    return read.GetPixels32();
                }

                var bare = Shoot(0f);
                // By ZxHeroLine, 0.008 m at 5 m in 1080p with a 60 degree lens is 1.46 px, and 0.016 m is twice that.
                var thin = Measure(Shoot(0.008f), bare, width, height, height);
                var thick = Measure(Shoot(0.016f), bare, width, height, height);
                Debug.Log($"Other materials: 8 mm covered={thin.Covered:P1} horizontal={thin.Horizontal:P1} median={thin.Median:F2} px; " +
                          $"16 mm covered={thick.Covered:P1} horizontal={thick.Horizontal:P1} median={thick.Median:F2} px");
                Assert.That(thin.Covered, Is.GreaterThan(0.95f));
                Assert.That(thin.Horizontal, Is.GreaterThan(0.9f), "line above and below the shape");
                Assert.That(thin.Median, Is.InRange(1f, 2f), "8 mm reads as about 1.5 px at 5 m");
                Assert.That(thick.Covered, Is.GreaterThan(0.95f));
                Assert.That(thick.Horizontal, Is.GreaterThan(0.9f));
                Assert.That(thick.Median, Is.InRange(2.5f, 3.5f), "twice the metres, twice the pixels");
            }
            finally
            {
                if (camera != null) { camera.targetTexture = null; Object.Destroy(camera.gameObject); }
                if (target != null) target.Release();
                if (read != null) Object.Destroy(read);
                Object.Destroy(paint);
                Object.Destroy(ball);
            }
        }

        // Square growth of a mask by the given radius, through an integral image.
        private static bool[] Grow(bool[] mask, int width, int height, int radius)
        {
            var sum = new int[(width + 1) * (height + 1)];
            for (var y = 0; y < height; y++)
            {
                var row = 0;
                for (var x = 0; x < width; x++)
                {
                    row += mask[y * width + x] ? 1 : 0;
                    sum[(y + 1) * (width + 1) + x + 1] = sum[y * (width + 1) + x + 1] + row;
                }
            }
            var grown = new bool[mask.Length];
            for (var y = 0; y < height; y++)
            {
                int y0 = Mathf.Max(0, y - radius), y1 = Mathf.Min(height, y + radius + 1);
                for (var x = 0; x < width; x++)
                {
                    int x0 = Mathf.Max(0, x - radius), x1 = Mathf.Min(width, x + radius + 1);
                    grown[y * width + x] = sum[y1 * (width + 1) + x1] - sum[y0 * (width + 1) + x1]
                        - sum[y1 * (width + 1) + x0] + sum[y0 * (width + 1) + x0] > 0;
                }
            }
            return grown;
        }

        private struct Line
        {
            public int Edges;
            public float Covered, Horizontal, Median, Warm, Darkest;
        }

        // Walks out of every silhouette pixel of the body (below the neck, above the soles) along the outward normal
        // and counts the hull pixels touching it, as the build's ink capture does.
        private static Line Measure(Color32[] lit, Color32[] bare, int width, int height, float neckRow)
        {
            static bool Same(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b;
            var background = new Color32(255, 0, 255, 255);
            var body = new bool[lit.Length];
            var ink = new bool[lit.Length];
            int top = -1, bottom = height;
            for (var i = 0; i < lit.Length; i++)
            {
                body[i] = !Same(bare[i], background);
                ink[i] = !body[i] && !Same(lit[i], bare[i]);
                if (!body[i]) continue;
                var y = i / width;
                top = Mathf.Max(top, y);
                bottom = Mathf.Min(bottom, y);
            }
            // Blurred mask for the outward direction (7 x 7 box over an integral image).
            var sum = new int[(width + 1) * (height + 1)];
            for (var y = 0; y < height; y++)
            {
                var row = 0;
                for (var x = 0; x < width; x++)
                {
                    row += body[y * width + x] ? 1 : 0;
                    sum[(y + 1) * (width + 1) + x + 1] = sum[y * (width + 1) + x + 1] + row;
                }
            }
            float Box(int x, int y)
            {
                int x0 = Mathf.Clamp(x - 3, 0, width), x1 = Mathf.Clamp(x + 4, 0, width);
                int y0 = Mathf.Clamp(y - 3, 0, height), y1 = Mathf.Clamp(y + 4, 0, height);
                return sum[y1 * (width + 1) + x1] - sum[y0 * (width + 1) + x1] - sum[y1 * (width + 1) + x0] + sum[y0 * (width + 1) + x0];
            }
            bool Body(int x, int y) => x >= 0 && y >= 0 && x < width && y < height && body[y * width + x];
            bool Ink(int x, int y) => x >= 0 && y >= 0 && x < width && y < height && ink[y * width + x];

            var feet = bottom + 0.05f * (top - bottom);
            var runs = new List<float>();
            int edges = 0, covered = 0, flat = 0, flatCovered = 0;
            float warm = 0f, darkest = 255f;
            for (var y = 1; y < height - 1; y++)
            {
                if (y >= neckRow || y <= feet) continue;
                for (var x = 1; x < width - 1; x++)
                {
                    if (!body[y * width + x]) continue;
                    if (Body(x - 1, y) && Body(x + 1, y) && Body(x, y - 1) && Body(x, y + 1)) continue;
                    var nx = Box(x - 1, y) - Box(x + 1, y);
                    var ny = Box(x, y - 1) - Box(x, y + 1);
                    var length = Mathf.Sqrt(nx * nx + ny * ny);
                    if (length < 1f) continue;
                    nx /= length;
                    ny /= length;
                    var run = 0f;
                    var started = false;
                    for (var t = 0.75f; t <= 6.01f; t += 0.5f)
                    {
                        int px = Mathf.RoundToInt(x + nx * t), py = Mathf.RoundToInt(y + ny * t);
                        var hit = Ink(px, py);
                        if (!started && hit && t <= 2.01f) started = true;
                        if (started && !hit) break;
                        if (!started && t > 2.01f) break;
                        if (!hit) continue;
                        run += 0.5f;
                        var c = lit[py * width + px];
                        warm = Mathf.Max(warm, c.r >= 25 ? c.r / Mathf.Max(1f, c.b) : 0f);
                        darkest = Mathf.Min(darkest, 0.3f * c.r + 0.59f * c.g + 0.11f * c.b);
                    }
                    edges++;
                    var horizontal = Mathf.Abs(ny) >= 0.866f;
                    if (horizontal) flat++;
                    if (run < 0.5f) continue;
                    covered++;
                    if (horizontal) flatCovered++;
                    runs.Add(run);
                }
            }
            runs.Sort();
            return new Line
            {
                Edges = edges,
                Covered = edges > 0 ? (float)covered / edges : 0f,
                Horizontal = flat > 0 ? (float)flatCovered / flat : 0f,
                Median = runs.Count > 0 ? runs[runs.Count / 2] : 0f,
                Warm = warm,
                Darkest = darkest,
            };
        }
    }
}
