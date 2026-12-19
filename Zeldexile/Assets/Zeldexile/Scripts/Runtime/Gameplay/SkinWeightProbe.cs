using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using Zeldexile.Characters;
using Pilot = Zeldexile.Player.PlayerInputReader;
using Pose = Zeldexile.Characters.CharacterAnimator.Pose;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot dir/pesos.png -zxpesos": the valley hero, bare, on a flat stage 30 m above the terrain. Holds a set of
    /// leg, hip, neck and foot poses through the animator (and then walks and runs), and for each one writes the
    /// baked body mesh and the bone matrices in the hero's frame (pesos-pose-NAME.bin), plus the mesh itself, its
    /// weights, bindposes and blend shapes (pesos-malha.bin, pesos.json). Offline scripts measure skin weights on
    /// exactly what the player renders. Also saves a few views of each pose (pesos-NAME-VIEW.png).
    /// </summary>
    internal static class SkinWeightProbe
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxpesos", path => Run(path));

        private delegate void Shape(ref Pose pose);

        private static Quaternion X(float degrees) => Quaternion.AngleAxis(degrees, Vector3.right);
        private static Quaternion Y(float degrees) => Quaternion.AngleAxis(degrees, Vector3.up);
        private static Quaternion Z(float degrees) => Quaternion.AngleAxis(degrees, Vector3.forward);

        // Same anatomical stance as the body bench, so both read the same pose.
        private static Pose Neutral() => new Pose
        {
            Hips = Quaternion.identity, Torso = Quaternion.identity, Head = Quaternion.identity, Jaw = Quaternion.identity,
            ArmL = Z(-8f), ArmR = Z(8f),
            ElbowL = X(-10f), ElbowR = X(-10f),
            WristL = Quaternion.identity, WristR = Quaternion.identity,
            FingersL = X(-18f), FingersR = X(-18f),
            LegL = Z(-2f), LegR = Z(2f),
            KneeL = X(3f), KneeR = X(3f),
            AnkleL = Y(-6f), AnkleR = Y(6f),
            ToesL = Quaternion.identity, ToesR = Quaternion.identity
        };

        // Views: (name, azimuth clockwise from the front, pitch, focus height above the floor, frame height).
        private static readonly (string view, float azimuth, float pitch, float height, float frame)[] Hip =
        {
            ("frente", 0f, 0f, 0.85f, 0.9f), ("lado", 90f, 0f, 0.85f, 0.9f), ("tras", 180f, 0f, 0.85f, 0.9f), ("outro", 270f, 0f, 0.85f, 0.9f)
        };
        private static readonly (string view, float azimuth, float pitch, float height, float frame)[] Neck =
        {
            ("tras", 180f, 8f, 1.40f, 0.5f), ("lado", 90f, 3f, 1.40f, 0.5f), ("tres-quartos", 225f, 8f, 1.40f, 0.5f), ("frente", 0f, 3f, 1.40f, 0.5f)
        };
        private static readonly (string view, float azimuth, float pitch, float height, float frame)[] Foot =
        {
            ("lado", 90f, 3f, 0.25f, 0.6f), ("lado-alto", 60f, 20f, 0.25f, 0.6f)
        };

        private static List<(string name, Shape shape, (string, float, float, float, float)[] views)> Suite()
        {
            var list = new List<(string, Shape, (string, float, float, float, float)[])>
            {
                ("neutra", (ref Pose p) => { }, Hip),
                ("joelho-alto-esq", (ref Pose p) => { p.LegL = X(-90f); p.KneeL = X(90f); p.AnkleL = X(15f); p.FootFreeL = 1f; }, Hip),
                ("joelho-alto-dir", (ref Pose p) => { p.LegR = X(-90f); p.KneeR = X(90f); p.AnkleR = X(15f); p.FootFreeR = 1f; }, Hip),
                ("abducao-45-esq", (ref Pose p) => { p.LegL = Z(-45f); p.KneeL = X(2f); p.AnkleL = Quaternion.identity; p.FootFreeL = 1f; }, Hip),
                ("abducao-45-dir", (ref Pose p) => { p.LegR = Z(45f); p.KneeR = X(2f); p.AnkleR = Quaternion.identity; p.FootFreeR = 1f; }, Hip),
                ("coxa-tras-20-esq", (ref Pose p) => { p.LegL = X(20f); p.KneeL = X(30f); p.FootFreeL = 1f; }, Hip),
                ("coxa-frente-40-esq", (ref Pose p) => { p.LegL = X(-40f); p.KneeL = X(40f); p.FootFreeL = 1f; }, Hip),
                ("agachamento", (ref Pose p) =>
                {
                    p.Hips = X(25f);
                    p.HipsOffsetZ = -0.1f;
                    p.LegL = Y(-12f) * X(-110f); p.LegR = Y(12f) * X(-110f);
                    p.KneeL = p.KneeR = X(130f);
                    p.AnkleL = Y(-10f); p.AnkleR = Y(10f);
                    p.Torso = X(20f);
                    p.Head = X(-30f);
                    p.ArmL = X(-125f) * Z(-6f); p.ArmR = X(-125f) * Z(6f);
                    p.ElbowL = p.ElbowR = X(-15f);
                }, Hip),
                ("pescoco-60-dir", (ref Pose p) => { p.Head = Y(60f); }, Neck),
                ("pescoco-60-esq", (ref Pose p) => { p.Head = Y(-60f); }, Neck),
                ("pescoco-flexao-40", (ref Pose p) => { p.Head = X(40f); }, Neck),
                ("pe-plantiflexao-40-dedos-40", (ref Pose p) =>
                {
                    p.LegR = X(-55f); p.KneeR = X(80f); p.FootFreeR = 1f; p.AnkleR = X(40f); p.ToesR = X(-40f);
                }, Foot),
                ("pe-dedos-baixo-30", (ref Pose p) =>
                {
                    p.LegR = X(-55f); p.KneeR = X(80f); p.FootFreeR = 1f; p.AnkleR = X(10f); p.ToesR = X(30f);
                }, Foot),
                ("ponta-dos-pes", (ref Pose p) =>
                {
                    p.AnkleL = X(40f) * Y(-6f); p.AnkleR = X(40f) * Y(6f);
                    p.ToesL = p.ToesR = X(-40f);
                }, Foot),
            };
            return list;
        }

        private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

        private static void Shoot(Camera cam, GameObject lens, RenderTexture target, Texture2D image, Light sun, Transform hero,
            Vector3 focus, float azimuth, float pitch, float frame, string file)
        {
            var rotation = Quaternion.Euler(pitch, hero.eulerAngles.y + 180f + azimuth, 0f);
            cam.fieldOfView = 12f;
            var distance = frame * 0.5f / Mathf.Tan(6f * Mathf.Deg2Rad);
            lens.transform.SetPositionAndRotation(focus - rotation * Vector3.forward * distance, rotation);
            if (sun != null) sun.transform.rotation = Quaternion.Euler(40f, rotation.eulerAngles.y + 35f, 0f);
            cam.targetTexture = target;
            cam.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 640, 800), 0, 0);
            RenderTexture.active = null;
            cam.targetTexture = null;
            File.WriteAllBytes(file, image.EncodeToPNG());
        }

        private static IEnumerator Run(string path)
        {
            var stem = Path.ChangeExtension(path, null);
            Time.captureFramerate = 30;
            Pilot.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 72; i++) yield return null;
            var world = RegionWorld.Current;
            var motor = world != null ? world.Motor : null;
            var animator = motor != null ? motor.GetComponent<CharacterAnimator>() : null;
            var rig = animator != null ? animator.Rig : null;
            var main = Camera.main;
            if (rig == null || main == null)
            {
                Debug.LogError("Skin probe: hero or camera missing");
                Application.Quit(1);
                yield break;
            }

            if (motor.CameraRig != null) motor.CameraRig.enabled = false;
            var hud = UnityEngine.Object.FindAnyObjectByType<Zeldexile.UI.GameHud>();
            if (hud != null) hud.enabled = false;
            Zeldexile.World.Atmosphere.AtmosphereController.Current?.Set(10f, Zeldexile.Domain.WeatherKind.Clear);

            var place = world.WorldAt(500f, 112f) + new Vector3(-22f, 0f, 38f).normalized * 8f;
            var floorY = place.y + 30f;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Piso da sonda de pesos";
            floor.transform.localScale = new Vector3(90f, 1f, 90f);
            floor.transform.position = new Vector3(place.x, floorY - 0.5f, place.z);
            floor.GetComponent<Renderer>().enabled = false;
            Physics.SyncTransforms();
            var control = motor.GetComponent<CharacterController>();
            control.enabled = false;
            motor.transform.SetPositionAndRotation(new Vector3(place.x, floorY + 0.06f, place.z), Quaternion.identity);
            control.enabled = true;
            for (var i = 0; i < 45; i++) yield return null;

            var player = world.Player;
            player.Unequip(Zeldexile.Domain.GearKind.Weapon);
            player.Unequip(Zeldexile.Domain.GearKind.Shield);
            player.Unequip(Zeldexile.Domain.GearKind.Bow);
            if (rig.Bag != null)
                foreach (var r in rig.Bag.parent.GetComponentsInChildren<Renderer>(true)) r.enabled = false;

            SkinnedMeshRenderer body = null;
            foreach (var skin in motor.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (skin.sharedMesh != null && (body == null || skin.sharedMesh.vertexCount > body.sharedMesh.vertexCount)) body = skin;
            var mesh = body.sharedMesh;
            WriteMesh(stem, body, rig);

            var lens = UnityEngine.Object.Instantiate(main.gameObject);
            lens.name = "Camera da sonda";
            lens.tag = "Untagged";
            foreach (Transform child in lens.transform) UnityEngine.Object.Destroy(child.gameObject);
            foreach (var behaviour in lens.GetComponents<MonoBehaviour>())
                if (behaviour.GetType().Name != "PostProcessLayer") UnityEngine.Object.Destroy(behaviour);
            foreach (var listener in lens.GetComponents<AudioListener>()) UnityEngine.Object.Destroy(listener);
            var cam = lens.GetComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.47f, 0.47f, 0.46f);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;
            var target = new RenderTexture(640, 800, 24);
            var image = new Texture2D(640, 800, TextureFormat.RGB24, false);
            var sun = Zeldexile.World.Atmosphere.AtmosphereController.Current?.Sun;

            // The rest pose the skin was fitted in: every joint at identity, the hips at their rest height. The
            // animator is paused for these frames, so the driver copies exactly that onto the bones.
            var names = new List<string>();
            animator.enabled = false;
            var hipsRest = rig.Hips.localPosition;
            for (var i = 0; i < 3; i++)
            {
                foreach (var joint in new[] { rig.Hips, rig.Torso, rig.Chest, rig.Neck, rig.Head, rig.ClavicleL, rig.ClavicleR,
                             rig.ArmL, rig.ArmR, rig.ElbowL, rig.ElbowR, rig.WristL, rig.WristR, rig.FingersL, rig.FingersR,
                             rig.LegL, rig.LegR, rig.KneeL, rig.KneeR, rig.AnkleL, rig.AnkleR, rig.ToesL, rig.ToesR })
                    if (joint != null) joint.localRotation = Quaternion.identity;
                rig.Hips.localPosition = new Vector3(0f, rig.HipsHeight, 0f);
                yield return new WaitForEndOfFrame();
                if (i < 2) yield return null;
            }
            WritePose(stem, "repouso", body, motor.transform, rig);
            names.Add("repouso");
            rig.Hips.localPosition = hipsRest;
            animator.enabled = true;
            var visual = motor.transform.worldToLocalMatrix * rig.transform.localToWorldMatrix;

            foreach (var (name, shape, views) in Suite())
            {
                var p = Neutral();
                shape(ref p);
                animator.PreviewClip = MotionClip.Still(p);
                animator.PreviewTime = 0f;
                for (var i = 0; i < 40; i++) yield return null;
                yield return new WaitForEndOfFrame();
                WritePose(stem, name, body, motor.transform, rig);
                names.Add(name);
                foreach (var (view, azimuth, pitch, height, frame) in views)
                {
                    var focus = motor.transform.position + Vector3.up * (floorY - motor.transform.position.y + height);
                    // Hip views follow the pelvis down in the squat.
                    if (views == Hip) focus.y = Mathf.Min(focus.y, rig.Hips.position.y - 0.04f);
                    if (views == Foot) focus = (rig.AnkleR.position + rig.ToesR.position) * 0.5f;
                    Shoot(cam, lens, target, image, sun, motor.transform, focus, azimuth, pitch, frame, stem + "-" + name + "-" + view + ".png");
                }
            }

            // Gait: the motion the hem follows most of the time.
            animator.PreviewClip = null;
            foreach (var (gait, speed, sprint, frames, step) in new[] { ("andar", 0.5f, false, 10, 3), ("correr", 1f, false, 10, 2), ("disparada", 1f, true, 10, 2) })
            {
                Pilot.ScriptedMove = Vector2.up * speed;
                Pilot.ScriptedSprint = sprint;
                for (var i = 0; i < 75; i++) yield return null;
                for (var k = 0; k < frames; k++)
                {
                    for (var i = 0; i < step; i++) yield return null;
                    yield return new WaitForEndOfFrame();
                    var name = gait + "-" + k;
                    WritePose(stem, name, body, motor.transform, rig);
                    names.Add(name);
                    if (k % 2 == 0)
                        foreach (var (view, azimuth) in new[] { ("lado", 90f), ("tras", 180f) })
                            Shoot(cam, lens, target, image, sun, motor.transform, rig.Hips.position + Vector3.down * 0.04f,
                                azimuth, 0f, 0.9f, stem + "-" + name + "-" + view + ".png");
                }
                Pilot.ScriptedMove = Vector2.zero;
                Pilot.ScriptedSprint = false;
                for (var i = 0; i < 40; i++) yield return null;
            }

            var json = new StringBuilder();
            json.Append("{\"poses\":[");
            for (var i = 0; i < names.Count; i++) json.Append(i > 0 ? "," : "").Append('"').Append(names[i]).Append('"');
            json.Append("],\"ossos\":[");
            var bones = body.bones;
            for (var i = 0; i < bones.Length; i++) json.Append(i > 0 ? "," : "").Append('"').Append(bones[i] != null ? bones[i].name : "").Append('"');
            json.Append("],\"formas\":[");
            for (var i = 0; i < mesh.blendShapeCount; i++) json.Append(i > 0 ? "," : "").Append('"').Append(mesh.GetBlendShapeName(i)).Append('"');
            json.Append("],\"vertices\":").Append(mesh.vertexCount);
            json.Append(",\"piso\":").Append((floorY - motor.transform.position.y).ToString("F4", CultureInfo.InvariantCulture));
            json.Append(",\"visual\":[");
            for (var k = 0; k < 16; k++) json.Append(k > 0 ? "," : "").Append(visual[k / 4, k % 4].ToString("R", CultureInfo.InvariantCulture));
            json.Append("]}");
            File.WriteAllText(stem + "-pesos.json", json.ToString());
            Pilot.ScriptedMove = null;
            Time.captureFramerate = 0;
            Debug.Log("Skin probe: " + names.Count + " poses");
            Application.Quit(0);
        }

        private static void Matrix(BinaryWriter w, Matrix4x4 m)
        {
            for (var r = 0; r < 4; r++)
                for (var c = 0; c < 4; c++)
                    w.Write(m[r, c]);
        }

        private static void WriteMesh(string stem, SkinnedMeshRenderer body, CharacterRig rig)
        {
            var mesh = body.sharedMesh;
            using var w = new BinaryWriter(File.Create(stem + "-malha.bin"));
            var vertices = mesh.vertices;
            var uv = mesh.uv;
            var triangles = mesh.triangles;
            var weights = mesh.boneWeights;
            var binds = mesh.bindposes;
            w.Write(vertices.Length);
            w.Write(triangles.Length);
            w.Write(binds.Length);
            w.Write(mesh.blendShapeCount);
            foreach (var v in vertices) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
            for (var i = 0; i < vertices.Length; i++) { var t = i < uv.Length ? uv[i] : Vector2.zero; w.Write(t.x); w.Write(t.y); }
            foreach (var t in triangles) w.Write(t);
            foreach (var b in weights)
            {
                w.Write(b.boneIndex0); w.Write(b.boneIndex1); w.Write(b.boneIndex2); w.Write(b.boneIndex3);
                w.Write(b.weight0); w.Write(b.weight1); w.Write(b.weight2); w.Write(b.weight3);
            }
            foreach (var m in binds) Matrix(w, m);
            var dv = new Vector3[vertices.Length];
            for (var s = 0; s < mesh.blendShapeCount; s++)
            {
                var frame = mesh.GetBlendShapeFrameCount(s) - 1;
                w.Write(mesh.GetBlendShapeFrameWeight(s, frame));
                mesh.GetBlendShapeFrameVertices(s, frame, dv, null, null);
                foreach (var d in dv) { w.Write(d.x); w.Write(d.y); w.Write(d.z); }
            }
            // The texture colour each vertex reads in the game (compressed), as the weight rules classify it.
            var colours = HeroSkinWeights.Colours(mesh);
            if (colours == null) return;
            using var c = new BinaryWriter(File.Create(stem + "-cor.bin"));
            foreach (var colour in colours) { c.Write(colour.r); c.Write(colour.g); c.Write(colour.b); }
        }

        private static void WritePose(string stem, string name, SkinnedMeshRenderer body, Transform hero, CharacterRig rig)
        {
            var baked = new Mesh();
            body.BakeMesh(baked, false);
            var toHero = hero.worldToLocalMatrix * Matrix4x4.TRS(body.transform.position, body.transform.rotation, Vector3.one);
            using var w = new BinaryWriter(File.Create(stem + "-pose-" + name + ".bin"));
            var vertices = baked.vertices;
            w.Write(vertices.Length);
            foreach (var v in vertices)
            {
                var p = toHero.MultiplyPoint3x4(v);
                w.Write(p.x); w.Write(p.y); w.Write(p.z);
            }
            var bones = body.bones;
            w.Write(bones.Length);
            foreach (var b in bones) Matrix(w, b != null ? hero.worldToLocalMatrix * b.localToWorldMatrix : Matrix4x4.identity);
            var mesh = body.sharedMesh;
            w.Write(mesh.blendShapeCount);
            for (var s = 0; s < mesh.blendShapeCount; s++) w.Write(body.GetBlendShapeWeight(s));
            UnityEngine.Object.Destroy(baked);
        }
    }
}
