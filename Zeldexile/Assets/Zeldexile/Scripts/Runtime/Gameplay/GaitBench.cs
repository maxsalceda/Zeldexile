using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Pilot = Zeldexile.Player.PlayerInputReader;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot gait.png -zxgait": the game's own hero on a level synthetic runway above the valley. He walks,
    /// trots and runs at the three steady paces of the stick, stops, follows a speed ramp up and down, then holds
    /// 2 and 2.4 m/s, inside the blend from the walking arms to the runner's, and ends with steps of the stick.
    /// Every frame (60 Hz) writes the joint angles of arms, legs, pelvis and chest to gait.csv; with "-zxtri"
    /// the steady gaits also save three matched views per sampled frame (gait-run-0123.jpg). "-zxset b"
    /// swaps the views (right profile, front, left profile) for back, front-right and front-left; "-zxarmado"
    /// draws the sword first and "-zxsemescudo" unequips the shield.
    /// </summary>
    internal static class GaitBench
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxgait", Sequence);

        private readonly struct Segment
        {
            public readonly string Name;
            public readonly int Frames;
            public readonly float From, To;
            /// <summary>Save a view every this many frames (0 = never), over the last <see cref="Shots"/> frames.</summary>
            public readonly int Every, Shots;
            public Segment(string name, int frames, float from, float to, int every = 0, int shots = 0)
            {
                Name = name; Frames = frames; From = from; To = to; Every = every; Shots = shots;
            }
        }

        // Speeds in m/s. The stick tilt that asks for them is derived below.
        private static readonly Segment[] Program =
        {
            new("settle", 45, 0f, 0f),
            new("walk", 270, 1.6f, 1.6f, 2, 62),
            new("trot", 240, 2.8f, 2.8f, 2, 48),
            new("run", 240, 4f, 4f, 2, 44),
            new("stop", 75, 0f, 0f),
            new("hold", 60, 1.2f, 1.2f),
            new("rampup", 360, 1.2f, 4f, 6, 360),
            new("top", 30, 4f, 4f),
            new("rampdown", 240, 4f, 1.2f, 6, 240),
            new("tail", 30, 1.2f, 1.2f),
            // Steady paces inside the blend from the walking arms to the runner's.
            new("mix", 240, 2f, 2f, 4, 48),
            new("mid", 240, 2.4f, 2.4f, 4, 48),
            new("end", 45, 0f, 0f),
            // Steps of the stick, seen from their first frame: walk to trot, trot to a stop, a start from rest
            // straight into the run, and the run to a stop. The slab has room for little more.
            new("andar2", 90, 1.6f, 1.6f),
            new("trote2", 45, 2.8f, 2.8f, 3, 45),
            new("parar2", 40, 0f, 0f, 3, 40),
            new("arranque", 54, 4f, 4f, 3, 54),
            new("parar3", 45, 0f, 0f, 3, 45),
            new("sprint", 66, 7f, 7f, 2, 34),
        };

        private static readonly TriView.View[] Sides = { new(-90f, 3f, 3.5f), new(180f, 4f, 3.5f), new(90f, 3f, 3.5f) };
        private static readonly TriView.View[] Around = { new(0f, 8f, 3.6f), new(-148f, 4f, 3.5f), new(148f, 4f, 3.5f) };

        // Walk up to half tilt, then the jog blends in up to the full stick (PlayerMotor).
        private static float Tilt(float speed) => speed <= 1.6f ? speed / 3.2f : Mathf.Min(1f, 0.5f + (speed - 1.6f) / 4.8f);

        private sealed class Gear
        {
            public string Group, Name;
            public Transform Frame;
            public Bounds Box;
            public bool Disc;
            /// <summary>Vertices of a readable mesh: the guard of a sword makes its box far wider than the blade.</summary>
            public Vector3[] Points;

            public float Distance(Vector3 world) => Distance(world, out _);

            public float Distance(Vector3 world, out Vector3 closest)
            {
                var p = Frame.InverseTransformPoint(world);
                Vector3 near;
                if (Points != null)
                {
                    float best = float.PositiveInfinity;
                    near = p;
                    foreach (var v in Points)
                    {
                        float d = (v - p).sqrMagnitude;
                        if (d >= best) continue;
                        best = d;
                        near = v;
                    }
                }
                else if (Disc)
                {
                    // A round shield: clamp to the plate, not to the corners of its box.
                    var e = Box.extents;
                    int axis = e.x <= e.y && e.x <= e.z ? 0 : e.y <= e.z ? 1 : 2;
                    var d = p - Box.center;
                    float along = Mathf.Clamp(d[axis], -e[axis], e[axis]);
                    d[axis] = 0f;
                    float radius = Mathf.Max(e[(axis + 1) % 3], e[(axis + 2) % 3]);
                    d = Vector3.ClampMagnitude(d, radius);
                    d[axis] = along;
                    near = Box.center + d;
                }
                else near = Box.ClosestPoint(p);
                closest = Frame.TransformPoint(near);
                return Vector3.Distance(closest, world);
            }
        }

        private static string GearGroup(Transform t, Transform root)
        {
            // Cloth and straps have loose boxes: list them, but keep them out of the rigid groups.
            if (t.name.Contains("Fita")) return "ribbon";
            if (t.name.Contains("Suspens")) return "sling";
            for (var node = t; node != null && node != root; node = node.parent)
            {
                var n = node.name;
                if (n.Contains("Bolsa") || n.Contains("Passadores")) return "bag";
                if (n.Contains("Bainha")) return "sheath";
                var part = CharacterRig.Classify(n);
                if (part == GearPart.SwordBack) return "sheath";
                if (part == GearPart.ShieldBack || n.Contains("Escudo") || n.Contains("Medalh")) return "shield";
                if (part == GearPart.BowBack || n.Contains("Arco")) return "bow";
            }
            return null;
        }

        private static IEnumerator Sequence(string path)
        {
            Time.captureFramerate = 60;
            Pilot.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 90; i++) yield return null;
            var world = RegionWorld.Current;
            var motor = world != null ? world.Motor : UnityEngine.Object.FindAnyObjectByType<Player.PlayerMotor>();
            var animator = motor != null ? motor.GetComponent<CharacterAnimator>() : null;
            var rig = animator != null ? animator.Rig : null;
            var cam = Camera.main;
            if (rig == null || cam == null)
            {
                Debug.LogError("Gait bench requires the hero and a camera.");
                Application.Quit(1);
                yield break;
            }

            // A level slab clear of every hill and tree along its length: the gait is judged without slope.
            const float length = 108f, width = 12f, heading = 0f;
            var facing = Quaternion.Euler(0f, heading, 0f);
            var front = facing * Vector3.forward;
            var right = facing * Vector3.right;
            var start = motor.transform.position;
            float top = start.y;
            for (float z = -6f; z <= length; z += 2f)
            for (float x = -width; x <= width; x += 4f)
                if (Physics.Raycast(start + front * z + right * x + Vector3.up * 400f, Vector3.down, out var hit, 800f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    top = Mathf.Max(top, hit.point.y);
            float floorY = top + 14f;
            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = "Pista de marcha";
            slab.transform.rotation = facing;
            slab.transform.localScale = new Vector3(width, 1f, length + 12f);
            slab.transform.position = new Vector3(start.x, floorY - 0.5f, start.z) + front * (length * 0.5f - 6f);
            var shade = Shader.Find("Zeldexile/ToonOutlineTextured");
            if (shade != null)
            {
                // Half-metre squares: a planted boot stays on its square and a stride is read off the floor.
                const int cell = 16;
                int columns = Mathf.RoundToInt(width * 2f), rows = Mathf.RoundToInt((length + 12f) * 2f);
                var grid = new Texture2D(cell * columns, cell * rows, TextureFormat.RGB24, true);
                var pixels = new Color32[grid.width * grid.height];
                for (var y = 0; y < grid.height; y++)
                for (var x = 0; x < grid.width; x++)
                {
                    var line = x % cell == 0 || y % cell == 0;
                    var metre = x % (cell * 2) == 0 || y % (cell * 2) == 0;
                    var dark = (x / cell + y / cell) % 2 == 0;
                    pixels[y * grid.width + x] = line ? (metre ? new Color32(78, 80, 86, 255) : new Color32(112, 114, 120, 255))
                        : dark ? new Color32(146, 148, 152, 255) : new Color32(158, 160, 164, 255);
                }
                grid.SetPixels32(pixels);
                grid.Apply(true);
                var paint = new Material(shade) { mainTexture = grid };
                paint.SetFloat("_OutlineWidth", 0f);
                paint.SetFloat("_OutlineMinPx", 0f);
                paint.SetFloat("_OutlineMaxPx", 0f);
                slab.GetComponent<Renderer>().material = paint;
            }
            Physics.SyncTransforms();

            var control = motor.GetComponent<CharacterController>();
            control.enabled = false;
            motor.transform.SetPositionAndRotation(new Vector3(start.x, floorY + 0.13f, start.z), facing);
            control.enabled = true;
            var steer = Quaternion.Euler(0f, heading - (motor.CameraRig != null ? motor.CameraRig.Yaw : 0f), 0f) * Vector3.forward;
            var forward = new Vector2(steer.x, steer.z);
            if (motor.CameraRig != null) motor.CameraRig.enabled = false;
            var hud = UnityEngine.Object.FindAnyObjectByType<Zeldexile.UI.GameHud>();
            if (hud != null) hud.enabled = false;
            Zeldexile.World.Atmosphere.AtmosphereController.Current?.Set(10f, WeatherKind.Clear);
            cam.fieldOfView = 40f;
            var stem = System.IO.Path.ChangeExtension(path, null);
            var args = Environment.GetCommandLineArgs();
            var setIndex = Array.IndexOf(args, "-zxset");
            var views = setIndex >= 0 && setIndex + 1 < args.Length && args[setIndex + 1] == "b" ? Around : Sides;
            // "-zxarmado": the same program with the sword in hand. One press draws it and swings once; moving
            // keeps it drawn. "-zxsemescudo" puts the shield away first, so the left fist stays free.
            if (Array.IndexOf(args, "-zxsemescudo") >= 0)
                UnityEngine.Object.FindAnyObjectByType<Player.PlayerCombat>()?.Character?.Unequip(GearKind.Shield);
            if (Array.IndexOf(args, "-zxarmado") >= 0)
            {
                Pilot.ScriptedAttackPress = true;
                for (var i = 0; i < 180; i++) yield return null;
            }
            var tri = TriView.Open();

            // Knuckle and fingertip of each hand come from the skinned bones: the rig has one joint per hand.
            Transform Bone(params string[] names)
            {
                var skeleton = rig.Direct != null ? rig.Direct.Skeleton : null;
                if (skeleton == null) return null;
                foreach (var n in names)
                {
                    int index = skeleton.IndexOf(n);
                    if (index >= 0) return skeleton.Bones[index];
                }
                return null;
            }
            var knuckleL = Bone("LeftHandMiddle1", "LeftHandIndex1");
            var knuckleR = Bone("RightHandMiddle1", "RightHandIndex1");
            var tipL = Bone("LeftHandMiddle4", "LeftHandMiddle3", "LeftHandIndex4", "LeftHandIndex3");
            var tipR = Bone("RightHandMiddle4", "RightHandMiddle3", "RightHandIndex4", "RightHandIndex3");

            var inv = CultureInfo.InvariantCulture;
            var gear = new List<Gear>();
            var listing = new StringBuilder("Gait bench gear:");
            foreach (var filter in rig.GetComponentsInChildren<MeshFilter>(false))
            {
                var renderer = filter.GetComponent<Renderer>();
                if (renderer == null || !renderer.enabled || filter.sharedMesh == null) continue;
                var group = GearGroup(filter.transform, rig.transform);
                if (group == null) continue;
                var box = filter.sharedMesh.bounds;
                var mesh = filter.sharedMesh;
                var points = mesh.isReadable && mesh.vertexCount <= 6000 && group != "shield" ? mesh.vertices : null;
                gear.Add(new Gear { Group = group, Name = filter.name, Frame = filter.transform, Box = box, Disc = group == "shield", Points = points });
                var size = Vector3.Scale(box.size, filter.transform.lossyScale);
                listing.Append(FormattableString.Invariant(
                    $"\n  {group}: {filter.name} under {filter.transform.parent.name} size=({size.x:F3},{size.y:F3},{size.z:F3}) vertices={(points != null ? points.Length : 0)}"));
            }
            // Where each piece sits around the standing body: x right, y above the feet, z ahead.
            foreach (var item in gear)
            {
                var box = item.Box;
                int axis = box.size.x >= box.size.y && box.size.x >= box.size.z ? 0 : box.size.y >= box.size.z ? 1 : 2;
                var half = Vector3.zero;
                half[axis] = box.extents[axis];
                var a = motor.transform.InverseTransformPoint(item.Frame.TransformPoint(box.center - half));
                var b = motor.transform.InverseTransformPoint(item.Frame.TransformPoint(box.center + half));
                listing.Append(FormattableString.Invariant(
                    $"\n  {item.Group}/{item.Name} long axis from ({a.x:F3},{a.y:F3},{a.z:F3}) to ({b.x:F3},{b.y:F3},{b.z:F3})"));
            }
            Debug.Log(listing.ToString());
            float Span(Transform a, Transform b) => a != null && b != null ? Vector3.Distance(a.position, b.position) : 0f;
            Debug.Log(string.Format(inv,
                "Gait bench rig: upper arm {0:F3}/{1:F3} forearm {2:F3}/{3:F3} hand {4:F3} shoulders {5:F3} hips {6:F3}" +
                " thigh {7:F3} shin {8:F3} shoulder above hip {9:F3} hip height {10:F3}",
                Span(rig.ArmL, rig.ElbowL), Span(rig.ArmR, rig.ElbowR), Span(rig.ElbowL, rig.WristL), Span(rig.ElbowR, rig.WristR),
                Span(rig.WristL, tipL), Span(rig.ArmL, rig.ArmR), Span(rig.LegL, rig.LegR), Span(rig.LegL, rig.KneeL),
                Span(rig.KneeL, rig.AnkleL), rig.ArmL.position.y - rig.LegL.position.y, rig.LegL.position.y - motor.transform.position.y));
            // The hip gear as points around the pelvis, to test other hand paths against it offline.
            var cloud = new StringBuilder("group,name,x,y,z\n");
            foreach (var item in gear)
            {
                if (item.Points == null || item.Group == "shield" || item.Group == "ribbon") continue;
                foreach (var v in item.Points)
                {
                    var q = rig.Hips.InverseTransformPoint(item.Frame.TransformPoint(v));
                    cloud.Append(item.Group).Append(',').Append(item.Name).Append(',')
                        .Append(q.x.ToString("F4", inv)).Append(',').Append(q.y.ToString("F4", inv)).Append(',').Append(q.z.ToString("F4", inv)).Append('\n');
                }
            }
            System.IO.File.WriteAllText(stem + "-gear.csv", cloud.ToString());
            float Nearest(string group, params Vector3[] points)
            {
                float best = float.PositiveInfinity;
                foreach (var item in gear)
                {
                    if (item.Group != group) continue;
                    foreach (var p in points) best = Mathf.Min(best, item.Distance(p));
                }
                return float.IsPositiveInfinity(best) ? -1f : best;
            }

            var csv = new StringBuilder(1 << 20);
            csv.Append("frame,seg,k,want,speed,phase,runBlend,direct,rootY,hipsY,hipsLat,headY");
            csv.Append(",pelvisYaw,pelvisPitch,pelvisRoll,chestYaw,chestPitch,chestRoll,shoulderLine,hipLine");
            foreach (var s in new[] { "L", "R" })
                csv.Append($",arm{s},armOut{s},armChest{s},elbow{s},forearm{s},clavYaw{s},clavRoll{s}" +
                           $",wristFwd{s},wristLat{s},wristUp{s},wristPelvis{s},mid{s},trunk{s}" +
                           $",shFwd{s},shUp{s},elbowSpine{s},elbowLat{s},hull{s}" +
                           $",hip{s},knee{s},ankle{s},sole{s},heel{s},toe{s}" +
                           $",jClav{s},jArm{s},jElbow{s},jWrist{s}");
            csv.Append(",bagR,bagL,sheathL,sheathR,bowL,bowR,shieldElbowL,shieldElbowR,shieldHandL,shieldHandR");
            // From the closest point of the gear to the hand: x to the hero's right, y up, z ahead; then which joint
            // of the hand it was (0 wrist, 1 knuckle, 2 fingertip).
            csv.Append(",bagRx,bagRy,bagRz,bagRj,sheathLx,sheathLy,sheathLz,sheathLj");
            // Elbow, wrist, knuckle and fingertip of each hand in the frame of the pelvis, where the hip gear hangs.
            foreach (var s in new[] { "L", "R" })
                foreach (var j in new[] { "E", "W", "K", "T" })
                    csv.Append($",p{j}{s}x,p{j}{s}y,p{j}{s}z");
            csv.AppendLine(",armed,shieldInHand");

            var joints = new[] { rig.ClavicleL, rig.ArmL, rig.ElbowL, rig.WristL, rig.ClavicleR, rig.ArmR, rig.ElbowR, rig.WristR };
            var last = new Quaternion[joints.Length];
            var known = false;
            var end = new WaitForEndOfFrame();
            int frame = 0, shots = 0;
            foreach (var segment in Program)
            {
                for (int k = 0; k < segment.Frames; k++, frame++)
                {
                    float want = Mathf.Lerp(segment.From, segment.To, segment.Frames > 1 ? k / (segment.Frames - 1f) : 0f);
                    Pilot.ScriptedMove = forward * Tilt(want);
                    Pilot.ScriptedSprint = want > 4.5f;
                    yield return null;
                    var body = motor.transform;
                    var root = body.position;
                    var back = Quaternion.Euler(8f, body.eulerAngles.y, 0f);
                    cam.transform.SetPositionAndRotation(root + Vector3.up * 0.9f - back * Vector3.forward * 4.2f, back);
                    yield return end;
                    bool shot = tri != null && segment.Every > 0 && k >= segment.Frames - segment.Shots
                        && (k - (segment.Frames - segment.Shots)) % segment.Every == 0;
                    if (shot)
                    {
                        tri.Capture($"{stem}-{segment.Name}-{frame:D4}.jpg", root + Vector3.up * 0.80f, body.eulerAngles.y, views);
                        shots++;
                    }

                    // Everything below is in the heading frame of the capsule: z ahead, x to the hero's right.
                    var fwd = Vector3.ProjectOnPlane(body.forward, Vector3.up).normalized;
                    var side = Vector3.Cross(Vector3.up, fwd);
                    float Sagittal(Vector3 v) => Mathf.Atan2(Vector3.Dot(v, fwd), -v.y) * Mathf.Rad2Deg;
                    float Turn(Transform t) => Mathf.DeltaAngle(0f, (Quaternion.Inverse(body.rotation) * t.rotation).eulerAngles.y);
                    float Nod(Transform t) => Mathf.DeltaAngle(0f, (Quaternion.Inverse(body.rotation) * t.rotation).eulerAngles.x);
                    float Bank(Transform t) => Mathf.DeltaAngle(0f, (Quaternion.Inverse(body.rotation) * t.rotation).eulerAngles.z);
                    float Line(Vector3 d) => Mathf.Atan2(Vector3.Dot(d, fwd), Vector3.Dot(d, side)) * Mathf.Rad2Deg;
                    var v3 = motor.Velocity;
                    csv.Append(frame).Append(',').Append(segment.Name).Append(',').Append(k);
                    void F(float value, string format = "F4") => csv.Append(',').Append(value.ToString(format, inv));
                    F(want, "F3");
                    F(new Vector2(v3.x, v3.z).magnitude);
                    F(animator.GaitPhase, "F5");
                    F(animator.RunBlend);
                    F(rig.Direct != null ? rig.Direct.Weight : 0f, "F3");
                    F(root.y - floorY);
                    F(rig.Hips.position.y - floorY);
                    F(Vector3.Dot(rig.Hips.position - root, side));
                    F(rig.Head.position.y - floorY);
                    F(Turn(rig.Hips), "F2"); F(Nod(rig.Hips), "F2"); F(Bank(rig.Hips), "F2");
                    F(Turn(rig.Chest), "F2"); F(Nod(rig.Chest), "F2"); F(Bank(rig.Chest), "F2");
                    // Positive when the right shoulder (or right hip joint) leads.
                    F(Line(rig.ArmR.position - rig.ArmL.position), "F2");
                    F(Line(rig.LegR.position - rig.LegL.position), "F2");
                    var shoulders = (rig.ArmL.position + rig.ArmR.position) * 0.5f;
                    var pelvis = rig.Hips.position;
                    for (int s = 0; s < 2; s++)
                    {
                        float sign = s == 0 ? -1f : 1f;
                        var clavicle = s == 0 ? rig.ClavicleL : rig.ClavicleR;
                        var arm = s == 0 ? rig.ArmL : rig.ArmR;
                        var elbow = s == 0 ? rig.ElbowL : rig.ElbowR;
                        var wrist = s == 0 ? rig.WristL : rig.WristR;
                        var leg = s == 0 ? rig.LegL : rig.LegR;
                        var knee = s == 0 ? rig.KneeL : rig.KneeR;
                        var ankle = s == 0 ? rig.AnkleL : rig.AnkleR;
                        var toes = s == 0 ? rig.ToesL : rig.ToesR;
                        var knuckle = s == 0 ? knuckleL : knuckleR;
                        var tip = s == 0 ? tipL : tipR;
                        var upper = elbow.position - arm.position;
                        var lower = wrist.position - elbow.position;
                        F(Sagittal(upper), "F2");
                        F(Mathf.Atan2(Vector3.Dot(upper, side) * sign, -upper.y) * Mathf.Rad2Deg, "F2");
                        // The same swing as the ribcage sees it, without the turn and lean of the chest.
                        F(Mathf.Atan2(Vector3.Dot(upper, rig.Chest.forward), -Vector3.Dot(upper, rig.Chest.up)) * Mathf.Rad2Deg, "F2");
                        F(Vector3.Angle(upper, lower), "F2");
                        F(Sagittal(lower), "F2");
                        F(Mathf.DeltaAngle(0f, clavicle.localEulerAngles.y), "F2");
                        F(Mathf.DeltaAngle(0f, clavicle.localEulerAngles.z), "F2");
                        var reach = wrist.position - leg.position;
                        F(Vector3.Dot(reach, fwd));
                        F(Vector3.Dot(reach, side) * sign);
                        F(reach.y);
                        F(Vector3.Dot(wrist.position - pelvis, fwd));
                        // Distance of the hand from the body's midline, measured on its own side: negative = crossed.
                        float Own(Vector3 p)
                        {
                            float h = Mathf.InverseLerp(pelvis.y, shoulders.y, p.y);
                            return Vector3.Dot(p - Vector3.LerpUnclamped(pelvis, shoulders, h), side) * sign;
                        }
                        float own = Own(wrist.position);
                        if (knuckle != null) own = Mathf.Min(own, Own(knuckle.position));
                        if (tip != null) own = Mathf.Min(own, Own(tip.position));
                        F(own);
                        // Wrist to the line of the spine: the trunk is about 0.11 m deep and 0.16 m wide around it.
                        var spine = rig.Neck.position - pelvis;
                        float along = Mathf.Clamp01(Vector3.Dot(wrist.position - pelvis, spine) / spine.sqrMagnitude);
                        F(Vector3.Distance(wrist.position, pelvis + spine * along));
                        F(Vector3.Dot(arm.position - leg.position, fwd));
                        F(arm.position.y - leg.position.y);
                        // Where a point sits around the spine at its own height: x to its own side, z ahead.
                        Vector2 Around(Vector3 p)
                        {
                            float h = Vector3.Dot(p - pelvis, spine) / spine.sqrMagnitude;
                            var d = p - (pelvis + spine * h);
                            return new Vector2(Vector3.Dot(d, side) * sign, Vector3.Dot(d, fwd));
                        }
                        var elbowAt = Around(elbow.position);
                        F(elbowAt.y);
                        F(elbowAt.x);
                        // The trunk as an ellipse about 0.32 m wide and 0.23 m deep: below 1 the hand is inside it.
                        float Hull(Vector3 p)
                        {
                            var at = Around(p);
                            return Mathf.Sqrt(at.x * at.x / (0.16f * 0.16f) + at.y * at.y / (0.115f * 0.115f));
                        }
                        float hull = Hull(wrist.position);
                        if (knuckle != null) hull = Mathf.Min(hull, Hull(knuckle.position));
                        if (tip != null) hull = Mathf.Min(hull, Hull(tip.position));
                        F(hull, "F3");
                        var thigh = knee.position - leg.position;
                        var shin = ankle.position - knee.position;
                        F(Sagittal(thigh), "F2");
                        F(Vector3.Angle(thigh, shin), "F2");
                        F(90f - Vector3.Angle(shin, ankle.forward), "F2");
                        float sole = float.PositiveInfinity, heel = float.NaN, toe = float.NaN;
                        foreach (var (joint, local) in rig.Contacts)
                        {
                            if (joint != ankle && joint != toes) continue;
                            float y = joint.TransformPoint(local).y - floorY;
                            sole = Mathf.Min(sole, y);
                            if (joint == ankle && float.IsNaN(heel)) heel = y;
                            if (joint == toes) toe = y;
                        }
                        F(sole); F(heel); F(toe);
                        for (int j = 0; j < 4; j++)
                        {
                            int index = s * 4 + j;
                            var now = joints[index].localRotation;
                            F(known ? Quaternion.Angle(last[index], now) : 0f, "F2");
                            last[index] = now;
                        }
                    }
                    known = true;

                    Vector3[] Hand(Transform wrist, Transform knuckle, Transform tip)
                    {
                        var list = new List<Vector3> { wrist.position };
                        if (knuckle != null) list.Add(knuckle.position);
                        if (tip != null) list.Add(tip.position);
                        return list.ToArray();
                    }
                    var handL = Hand(rig.WristL, knuckleL, tipL);
                    var handR = Hand(rig.WristR, knuckleR, tipR);
                    F(Nearest("bag", handR)); F(Nearest("bag", handL));
                    F(Nearest("sheath", handL)); F(Nearest("sheath", handR));
                    F(Nearest("bow", handL)); F(Nearest("bow", handR));
                    F(Nearest("shield", rig.ElbowL.position)); F(Nearest("shield", rig.ElbowR.position));
                    F(Nearest("shield", handL)); F(Nearest("shield", handR));
                    void Gap(string group, Vector3[] points)
                    {
                        float best = float.PositiveInfinity;
                        var offset = Vector3.zero;
                        int joint = -1;
                        foreach (var item in gear)
                        {
                            if (item.Group != group) continue;
                            for (int j = 0; j < points.Length; j++)
                            {
                                float d = item.Distance(points[j], out var closest);
                                if (d >= best) continue;
                                best = d;
                                offset = points[j] - closest;
                                joint = j;
                            }
                        }
                        F(Vector3.Dot(offset, side)); F(offset.y); F(Vector3.Dot(offset, fwd));
                        csv.Append(',').Append(joint);
                    }
                    Gap("bag", handR);
                    Gap("sheath", handL);
                    void Local(Transform t)
                    {
                        if (t == null) { csv.Append(",,,"); return; }
                        var q = rig.Hips.InverseTransformPoint(t.position);
                        F(q.x); F(q.y); F(q.z);
                    }
                    Local(rig.ElbowL); Local(rig.WristL); Local(knuckleL); Local(tipL);
                    Local(rig.ElbowR); Local(rig.WristR); Local(knuckleR); Local(tipR);
                    csv.Append(animator.Armed ? ",1" : ",0").AppendLine(animator.ShieldInHand ? ",1" : ",0");
                }
            }

            System.IO.File.WriteAllText(stem + ".csv", csv.ToString());
            Pilot.ScriptedMove = null;
            tri?.Dispose();
            Time.captureFramerate = 0;
            Debug.Log($"Gait bench: {frame} frames, {shots} views, floor at {floorY:F2}.");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(0);
        }
    }
}
