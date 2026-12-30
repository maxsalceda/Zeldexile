using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.UI;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Village;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot base.png -zxcorpobase": the two base bodies among the people of the valley. base-corpo-1..4 (all around),
    /// base-cabeca-1..3, base-mao, base-anda-01..12 (both walk by), base-tarefa-(duty)-1..2 (what a person does), base-roupa-(set)-1..3
    /// (every set modelled for their shape, front, back and walking), base-longe-0..3 (each level of distance, seen from close by) and
    /// base-cor (six skins). Leaves with code 1 when a bone, a muscle, a level or a piece is missing, when a muscle stands still in a
    /// step, when the soles float or sink, or when the skin under the clothes is still drawn. "-zxparte corpo,anda,tarefa,roupa,longe,cor".
    /// </summary>
    internal static class HumanBaseCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => BuildCapture.Register("-zxcorpobase", Sequence);

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            var args = System.Environment.GetCommandLineArgs();
            var k = System.Array.IndexOf(args, "-zxparte");
            var only = k >= 0 && k + 1 < args.Length ? args[k + 1].Split(',') : null;
            bool Wants(string part) => only == null || only.Contains(part);
            yield return new WaitForSecondsRealtime(4f);
            var world = RegionWorld.Current;
            var life = VillageLife.Current;
            if (world == null || life == null)
            {
                Debug.LogError("ZXCORPOBASE: precisa do vale.");
                Application.Quit(1);
                yield break;
            }

            foreach (var other in new List<EnemyBrain>(EnemyBrain.Active)) other.enabled = false;
            for (var i = 0; i < 1200 && !life.Paths.AllReady; i++) yield return null;
            var motor = world.Motor;
            motor.CameraRig.enabled = false;
            var cam = Camera.main;
            cam.nearClipPlane = 0.03f;
            var hud = Object.FindAnyObjectByType<GameHud>();
            if (hud != null) hud.CaptureWithoutUI = true;
            AtmosphereController.Current.Set(10f, WeatherKind.Clear);
            Time.captureFramerate = 60;
            var faults = 0;

            void Check(bool fine, string what)
            {
                Debug.Log($"ZXCORPOBASE {(fine ? "ok" : "FALHA")}: {what}");
                if (!fine) faults++;
            }
            IEnumerator Frames(int count) { for (var i = 0; i < count; i++) yield return null; }
            IEnumerator Shot(string name)
            {
                ScreenCapture.CaptureScreenshot($"{stem}-{name}.jpg");
                yield return null;
                yield return null;
            }
            void Eye(Vector3 from, Vector3 to, float fov)
            {
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
                cam.fieldOfView = fov;
            }

            // A clear lawn by the first camp, found by its colliders: nothing within reach of the camera; they look to the south-west, with the sun on the side.
            Vector3 On(float right, float front) => world.WorldAt(Domain.Regions.Encampment.U + right, Domain.Regions.Encampment.V + front);
            const float yaw = 200f;
            var ahead = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            var side = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            var middle = On(2.6f, 1.0f);
            var clear = 0f;
            for (var u = -44f; u <= 44f; u += 2f)
                for (var v = -44f; v <= 44f; v += 2f)
                {
                    Vector3 at = On(u, v), far = On(u, v) + ahead * 6f;
                    if (!NavMesh.SamplePosition(at, out var near, 0.4f, NavMesh.AllAreas) || !NavMesh.SamplePosition(far, out var there, 0.4f, NavMesh.AllAreas) || Mathf.Abs(near.position.y - there.position.y) > 0.5f) continue;
                    if (NavMesh.Raycast(near.position, there.position, out _, NavMesh.AllAreas)) continue;
                    var room = 7f;
                    foreach (var c in Physics.OverlapCapsule(at + ahead * 2.5f + Vector3.up * 7.45f, at + ahead * 2.5f + Vector3.up * 12f, 7f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    {
                        if (c is TerrainCollider) continue;
                        var b = c.bounds;
                        room = Mathf.Min(room, Vector3.Distance(b.ClosestPoint(at + ahead * 2.5f + Vector3.up * 1.2f), at + ahead * 2.5f + Vector3.up * 1.2f));
                    }

                    room -= new Vector2(u, v).magnitude * 0.02f;
                    if (room > clear) (clear, middle) = (room, near.position);
                }

            Debug.Log($"ZXCORPOBASE: lugar com {clear:0.0} m livres em {middle}");
            motor.StandAt(On(9f, -9f), 0f);

            VillagerActor her = null, him = null;
            IEnumerator Pair(VillagerGarment[] hers, VillagerGarment[] his, float[] skin = null)
            {
                BaseTrial.Clear();
                her = BaseTrial.Stand(new VillagerLook(VillagerLook.Woman, skin, null, hers), middle + side * 0.55f, yaw);
                him = BaseTrial.Stand(new VillagerLook(VillagerLook.Man, skin, null, his), middle - side * 0.55f, yaw);
                Eye(middle + ahead * 3.2f + Vector3.up * 1.1f, middle + Vector3.up * 0.9f, 40f);
                yield return Frames(50);
            }

            // A piece may show in another version: boots grow short under leather leggings.
            bool Shows(KayaRig rig, string piece) => rig.IsWorn(piece) && rig.Pieces.Any(id => id.StartsWith(piece) && rig.PlaceOf(id) == rig.PlaceOf(piece) && rig.Renderer(id).enabled);

            yield return Pair(null, null);
            foreach (var (who, name) in new[] { (her, "mulher"), (him, "homem") })
            {
                var rig = who != null && who.Base != null ? who.Base.Rig : null;
                Check(rig != null, name + " de pé");
                if (rig == null) { Application.Quit(1); yield break; }
                Check(rig.SkeletonBones == 463, $"{name}: {rig.SkeletonBones} ossos");
                Check(Mathf.Abs(who.Shrug) < 9f, $"{name}: ombros a {who.Shrug:0} graus da linha esculpida");
                Check(rig.Muscles != null, name + ": músculos ligados");
                foreach (var id in rig.Pieces) Check(rig.Levels(id).Count() == 4, $"{name}: {id} com {rig.Levels(id).Count()} níveis de distância");
                Check(rig.HiddenTriangles > 3000, $"{name}: {rig.HiddenTriangles} triângulos de pele escondidos sob a roupa de baixo");
                Check(Mathf.Abs(who.Hover(0)) < 0.02f && Mathf.Abs(who.Hover(1)) < 0.02f, $"{name}: pés no chão ({who.Hover(0) * 1000f:0} e {who.Hover(1) * 1000f:0} mm)");
            }

            if (Wants("corpo"))
            {
                for (var i = 0; i < 4; i++)
                {
                    var way = Quaternion.Euler(0f, yaw + new[] { 0f, 42f, 90f, 180f }[i], 0f) * Vector3.forward;
                    Eye(middle + way * 3.3f + Vector3.up * 1.0f, middle + Vector3.up * 0.88f, 40f);
                    yield return Frames(4);
                    yield return Shot("corpo-" + (i + 1));
                }

                for (var i = 0; i < 3; i++)
                {
                    var way = Quaternion.Euler(0f, yaw + new[] { 0f, 50f, 150f }[i], 0f) * Vector3.forward;
                    Eye(middle + way * 1.9f + Vector3.up * 1.55f, middle + Vector3.up * 1.5f, 40f);
                    yield return Frames(4);
                    yield return Shot("cabeca-" + (i + 1));
                }

                for (var i = 0; i < 2; i++)
                {
                    var hand = (i == 0 ? her : him).Base.Rig.Bones["LeftHandMiddle1"].position;
                    Eye(hand + ahead * 0.42f - side * 0.25f + Vector3.up * 0.05f, hand, 40f);
                    yield return Frames(4);
                    yield return Shot("mao-" + (i + 1));
                }
            }

            if (Wants("anda"))
            {
                // The small bones have to move with a step: how far each goes in the space of the bone it hangs from.
                var low = new Dictionary<Transform, (Vector3 min, Vector3 max)>();
                // Beside them walks one of the older bodies: the step has to be the same.
                var old = BaseTrial.Stand("cida", "Corpo antigo", null, middle - side * 1.65f, yaw);
                yield return Frames(20);
                (HumanBodyBones, HumanBodyBones)[] thighs = { (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg), (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg) };
                float Knee(VillagerActor who)
                {
                    var body = who.GetComponentInChildren<Animator>();
                    return thighs.Max(b => Vector3.Angle(Vector3.down, body.GetBoneTransform(b.Item2).position - body.GetBoneTransform(b.Item1).position));
                }

                foreach (var who in new[] { her, him, old })
                    BaseTrial.Move(who, who.transform.position + ahead * 6f, yaw, Duty.Stand);
                float before = 0f, worst = 0f, knee = 0f;
                var moved = 0f;
                var start = her.transform.position;
                for (var i = 0; i < 300; i++)
                {
                    var at = (her.transform.position + him.transform.position) * 0.5f;
                    Eye(at + side * 2.7f + ahead * 1.2f + Vector3.up * 1.0f, at + Vector3.up * 0.88f, 40f);
                    yield return new WaitForEndOfFrame();
                    if (old.Step == VillagerActor.Phase.Walking) before = Mathf.Max(before, Knee(old));
                    foreach (var who in new[] { her, him })
                    {
                        if (who.Step != VillagerActor.Phase.Walking) continue;
                        knee = Mathf.Max(knee, Knee(who));
                        worst = Mathf.Max(worst, -Mathf.Min(who.Hover(0), who.Hover(1)));
                        foreach (var bone in who.Base.Rig.Bones.Values)
                        {
                            if (!bone.name.Contains("Calf") && !bone.name.Contains("Glute") && !bone.name.Contains("Quad")) continue;
                            var p = bone.localPosition;
                            low[bone] = low.TryGetValue(bone, out var b) ? (Vector3.Min(b.min, p), Vector3.Max(b.max, p)) : (p, p);
                        }
                    }
                    if (i >= 40 && i < 88 && i % 4 == 0) yield return Shot($"anda-{(i - 40) / 4 + 1:00}");
                }

                foreach (var b in low.Values) moved = Mathf.Max(moved, Vector3.Distance(b.min, b.max));
                Check(Vector3.Distance(start, her.transform.position) > 4f && her.Lost + him.Lost == 0, $"os dois andaram ({Vector3.Distance(start, her.transform.position):0.0} m)");
                Check(moved > 0.0005f, $"os músculos se mexem no passo (até {moved * 1000f:0.0} mm em {low.Count} ossos)");
                Check(knee < before + 6f, $"a coxa sobe até {knee:0} graus no passo, e a de um corpo antigo, {before:0}");
                Check(worst < 0.05f, $"a sola não afunda no passo ({worst * 1000f:0} mm)");
            }

            if (Wants("tarefa"))
            {
                yield return Pair(null, null);
                foreach (var duty in new[] { Duty.Chat, Duty.Sweep, Duty.Weed, Duty.Stir, Duty.Pick })
                {
                    foreach (var who in new[] { her, him }) BaseTrial.Move(who, who.transform.position, yaw, duty);
                    Eye(middle + ahead * 3.2f + side * 1.3f + Vector3.up * 1.3f, middle + Vector3.up * 0.85f, 42f);
                    yield return Frames(80);
                    yield return Shot($"tarefa-{duty}-1");
                    yield return Frames(35);
                    yield return Shot($"tarefa-{duty}-2");
                }
            }

            if (Wants("roupa"))
                foreach (var set in new[] { "basica" }.Concat(BaseTrial.Outfits(VillagerLook.Woman).Union(BaseTrial.Outfits(VillagerLook.Man))).ToArray())
                {
                    VillagerGarment[] hers = BaseTrial.Outfit(VillagerLook.Woman, set), his = BaseTrial.Outfit(VillagerLook.Man, set);
                    yield return Pair(hers, his);
                    foreach (var (who, wears) in new[] { (her, hers), (him, his) })
                        foreach (var garment in wears ?? new VillagerGarment[0])
                            Check(Shows(who.Base.Rig, garment.Piece), $"{who.Definition.Body} veste {garment.Piece}");
                    foreach (var who in new[] { her, him })
                        Check(Mathf.Abs(who.Hover(0)) < 0.02f && Mathf.Abs(who.Hover(1)) < 0.02f, $"{set}: solas de {who.Definition.Body} no chão ({who.Hover(0) * 1000f:0} e {who.Hover(1) * 1000f:0} mm)");
                    yield return Shot($"roupa-{set}-1");
                    Eye(middle - ahead * 3.2f + Vector3.up * 1.1f, middle + Vector3.up * 0.9f, 40f);
                    yield return Frames(4);
                    yield return Shot($"roupa-{set}-2");
                    foreach (var who in new[] { her, him }) BaseTrial.Move(who, who.transform.position + ahead * 6f, yaw, Duty.Stand);
                    for (var i = 0; i < 90; i++)
                    {
                        var at = (her.transform.position + him.transform.position) * 0.5f;
                        Eye(at + side * 2.0f + ahead * 2.4f + Vector3.up * 1.1f, at + Vector3.up * 0.88f, 40f);
                        yield return null;
                    }
                    yield return Shot($"roupa-{set}-3");
                }

            if (Wants("longe"))
            {
                yield return Pair(null, null);
                for (var i = 0; i < 4; i++)
                {
                    foreach (var who in new[] { her, him }) who.Base.Distances.ForceLOD(i);
                    yield return Frames(4);
                    yield return Shot("longe-" + i);
                }
            }

            if (Wants("cor"))
            {
                // Tones asked for by hand: the same body is six people before any of them has a face.
                BaseTrial.Clear();
                var tones = new[] { new[] { .96f, .80f, .70f }, new[] { .90f, .69f, .55f }, new[] { .78f, .55f, .40f }, new[] { .62f, .41f, .29f }, new[] { .46f, .30f, .22f }, new[] { .33f, .21f, .16f } };
                for (var i = 0; i < 6; i++)
                    BaseTrial.Stand(new VillagerLook(i % 2 == 0 ? VillagerLook.Woman : VillagerLook.Man, tones[i], null, BaseTrial.Outfit(i % 2 == 0 ? VillagerLook.Woman : VillagerLook.Man, "basica")), middle + side * (i - 2.5f) * 0.75f, yaw);
                Eye(middle + ahead * 4.4f + Vector3.up * 1.2f, middle + Vector3.up * 0.95f, 40f);
                yield return Frames(50);
                yield return Shot("cor");
            }

            BaseTrial.Clear();
            Debug.Log($"ZXCORPOBASE: {faults} falha(s)");
            yield return Frames(10);
            Application.Quit(faults > 0 ? 1 : 0);
        }
    }
}
