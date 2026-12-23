using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Pilot = Zeldexile.Player.PlayerInputReader;
using Pose = Zeldexile.Characters.CharacterAnimator.Pose;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot dir/bancada.png -zxcorpo": the valley hero, with the game's own motor, animator, skin driver, hinge
    /// correctives and presenter, on a flat stage 30 m above the terrain, shot through a long lens against a neutral
    /// panel ruled every 0.25 m (bold at 1.75 m). Each set runs with gear (sword, shield and bow) and without:
    /// "giro" turns around the standing idle in 12 steps at a pinned idle instant and adds an exact front and profile
    /// with a plumb line, "closes" frames hands, forearm, elbow, shoulder, torso, belt, knee, boot and nape, "poses"
    /// holds a rig range of motion suite in three views. "-zxcorposet giro|closes|poses" (comma list) and
    /// "-zxcorpopose a,b" choose which images are written; the run itself is always the same frames, so an image
    /// is identical whichever subset produced it. Writes JPGs, bancada-corpo.csv and quits; the exit code is 1 only
    /// when the bench itself failed (unknown name, hero missing, moved or hurt, gear shown in the wrong set).
    /// </summary>
    public static class BodyBench
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxcorpo", path => new Session(path).Run());

        private delegate void Shape(ref Pose pose);

        private static Quaternion X(float degrees) => Quaternion.AngleAxis(degrees, Vector3.right);
        private static Quaternion Y(float degrees) => Quaternion.AngleAxis(degrees, Vector3.up);
        private static Quaternion Z(float degrees) => Quaternion.AngleAxis(degrees, Vector3.forward);

        /// <summary>
        /// Anatomical standing pose in the animator's convention: arms hang 8 degrees out with soft elbows, palms
        /// toward the thighs, knees nearly straight, feet flat and turned out 6 degrees.
        /// </summary>
        public static Pose Neutral() => new Pose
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

        /// <summary>Arms away from the trunk so the closes see the armpit, the flanks and the hips.</summary>
        public static Pose Stance()
        {
            var p = Neutral();
            p.ArmL = Z(-30f);
            p.ArmR = Z(30f);
            p.ElbowL = p.ElbowR = X(-12f);
            return p;
        }

        /// <summary>Both forearms held forward, level, turned palm up (supinated) or palm down.</summary>
        private static Pose Present(bool palmUp, float fingers)
        {
            var p = Neutral();
            p.ArmL = X(-12f) * Z(-12f);
            p.ArmR = X(-12f) * Z(12f);
            // The twist comes first, about the forearm's own axis; right supination is +Y, left is -Y.
            var turn = palmUp ? 90f : -90f;
            p.ElbowL = X(-90f) * Y(-turn);
            p.ElbowR = X(-90f) * Y(turn);
            p.FingersL = p.FingersR = X(fingers);
            return p;
        }

        private sealed class BenchPose
        {
            public string Name, Applied, Detail;
            public float Third;
            public bool Gear;
            public Shape Shape;
        }

        private static readonly List<BenchPose> Suite = BuildSuite();

        private static List<BenchPose> BuildSuite()
        {
            var list = new List<BenchPose>();
            void Add(string name, string applied, float third, string detail, bool gear, Shape shape) =>
                list.Add(new BenchPose { Name = name, Applied = applied, Third = third, Detail = detail, Gear = gear, Shape = shape });

            Add("neutra", "bracos 8 fora; cotovelos 10; joelhos 3; pes 6 para fora", 135f, null, true, (ref Pose p) => { });
            Add("bracos-t", "ombros abducao 90; cotovelos 2", 135f, "ombros", true, (ref Pose p) =>
            {
                p.ArmL = Z(-90f); p.ArmR = Z(90f);
                p.ElbowL = p.ElbowR = X(-2f);
                p.FingersL = p.FingersR = X(-8f);
            });
            Add("bracos-acima-170", "ombros abducao 170 com rotacao externa 90; cotovelos 5", 135f, "ombros", true, (ref Pose p) =>
            {
                p.ArmL = Z(-170f) * Y(-90f); p.ArmR = Z(170f) * Y(90f);
                p.ElbowL = p.ElbowR = X(-5f);
                p.FingersL = p.FingersR = X(-8f);
            });
            Add("bracos-frente-90", "ombros flexao 90; cotovelos 3", 45f, "ombros", true, (ref Pose p) =>
            {
                p.ArmL = p.ArmR = X(-90f);
                p.ElbowL = p.ElbowR = X(-3f);
                p.FingersL = p.FingersR = X(-10f);
            });
            Add("bracos-cruzados", "ombros flexao 30-36 com rotacao interna 75; cotovelos 105-112; antebraco direito por fora", 45f, "ombros", true, (ref Pose p) =>
            {
                // The humerus turns in, so the elbow bend folds the forearm across the chest; the right one rides higher.
                p.ArmR = Z(16f) * X(-36f) * Y(-75f);
                p.ArmL = Z(-12f) * X(-30f) * Y(75f);
                p.ElbowR = X(-105f);
                p.ElbowL = X(-112f);
                p.FingersL = p.FingersR = X(-30f);
            });
            Add("mao-nuca", "direito: ombro abducao 130 com rotacao externa 80, cotovelo 140; cabeca 8 para baixo", 135f, "ombros", true, (ref Pose p) =>
            {
                p.ArmR = Z(130f) * Y(80f);
                p.ElbowR = X(-140f);
                p.WristR = Z(-10f);
                p.FingersR = X(-12f);
                p.Head = X(8f);
            });
            Add("cotovelo-90-pronacao", "cotovelos 90; antebracos pronados 90 (palmas para baixo)", 45f, "antebraco-dir", true, (ref Pose p) =>
            {
                p.ElbowL = X(-90f) * Y(90f); p.ElbowR = X(-90f) * Y(-90f);
            });
            Add("cotovelo-90-supinacao", "cotovelos 90; antebracos supinados 90 (palmas para cima)", 45f, "antebraco-dir", true, (ref Pose p) =>
            {
                p.ElbowL = X(-90f) * Y(-90f); p.ElbowR = X(-90f) * Y(90f);
            });
            Add("umero-rotacao-interna-70", "cotovelos 90; umeros em rotacao interna 70", 45f, "ombros", true, (ref Pose p) =>
            {
                p.ArmL = Z(-8f) * Y(70f); p.ArmR = Z(8f) * Y(-70f);
                p.ElbowL = p.ElbowR = X(-90f);
            });
            Add("umero-rotacao-externa-70", "cotovelos 90; umeros em rotacao externa 70", 45f, "ombros", true, (ref Pose p) =>
            {
                p.ArmL = Z(-8f) * Y(-70f); p.ArmR = Z(8f) * Y(70f);
                p.ElbowL = p.ElbowR = X(-90f);
            });
            Add("cotovelo-140", "cotovelos 140", 45f, "cotovelo-dir", true, (ref Pose p) =>
            {
                p.ElbowL = p.ElbowR = X(-140f);
            });
            Add("agachamento", "quadris flexao 110 (pelve 25 a frente), joelhos 130, pes no chao; tronco 20; bracos a frente", 45f, "joelho", true, (ref Pose p) =>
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
            });
            Add("joelho-alto-esq", "esquerdo: quadril flexao 90, joelho 90, pe livre", 315f, "quadril", false, (ref Pose p) =>
            {
                p.LegL = X(-90f); p.KneeL = X(90f); p.AnkleL = X(15f); p.FootFreeL = 1f;
            });
            Add("joelho-alto-dir", "direito: quadril flexao 90, joelho 90, pe livre", 45f, "quadril", false, (ref Pose p) =>
            {
                p.LegR = X(-90f); p.KneeR = X(90f); p.AnkleR = X(15f); p.FootFreeR = 1f;
            });
            Add("abducao-quadril-45", "direito: quadril abducao 45, pe livre", 135f, "pernas", false, (ref Pose p) =>
            {
                p.LegR = Z(45f); p.KneeR = X(2f); p.AnkleR = Quaternion.identity; p.FootFreeR = 1f;
            });
            Add("coxa-rotacao-externa-45", "direito: coxa em rotacao externa 45, pe apoiado acompanhando", 45f, "pernas", false, (ref Pose p) =>
            {
                p.LegR = Y(45f) * Z(2f); p.AnkleR = Y(45f);
            });
            Add("coxa-rotacao-interna-45", "direito: coxa em rotacao interna 45, pe apoiado acompanhando", 45f, "pernas", false, (ref Pose p) =>
            {
                p.LegR = Y(-45f) * Z(2f); p.AnkleR = Y(-45f);
            });
            Add("tronco-fletido-40", "tronco flexao 40; bracos pendentes", 135f, "tronco", true, (ref Pose p) =>
            {
                p.Torso = X(40f);
                p.ArmL = X(-40f) * Z(-8f); p.ArmR = X(-40f) * Z(8f);
            });
            Add("tronco-torcido-40", "tronco rotacao 40 para a direita", 135f, "tronco", true, (ref Pose p) =>
            {
                p.Torso = Y(40f);
            });
            Add("tronco-inclinado-dir-25", "tronco inclinacao lateral 25 para a direita; bracos pendentes", 180f, "tronco", true, (ref Pose p) =>
            {
                p.Torso = Z(-25f);
                p.ArmL = Z(17f); p.ArmR = Z(33f);
            });
            Add("punho-flexao-60", "cotovelos 90 pronados; punhos flexao 60", 45f, "mao-dir", false, (ref Pose p) =>
            {
                p.ElbowL = X(-90f) * Y(90f); p.ElbowR = X(-90f) * Y(-90f);
                p.WristL = Z(60f); p.WristR = Z(-60f);
                p.FingersL = p.FingersR = X(-12f);
            });
            Add("punho-extensao-60", "cotovelos 90 pronados; punhos extensao 60", 45f, "mao-dir", false, (ref Pose p) =>
            {
                p.ElbowL = X(-90f) * Y(90f); p.ElbowR = X(-90f) * Y(-90f);
                p.WristL = Z(-60f); p.WristR = Z(60f);
                p.FingersL = p.FingersR = X(-12f);
            });
            Add("punho-desvio-radial-20", "cotovelos 90 neutros (polegar para cima); punhos desvio radial 20", 45f, "mao-dir", false, (ref Pose p) =>
            {
                p.ElbowL = p.ElbowR = X(-90f);
                p.WristL = p.WristR = X(-20f);
            });
            Add("punho-desvio-ulnar-30", "cotovelos 90 neutros (polegar para cima); punhos desvio ulnar 30", 45f, "mao-dir", false, (ref Pose p) =>
            {
                p.ElbowL = p.ElbowR = X(-90f);
                p.WristL = p.WristR = X(30f);
            });
            foreach (var (name, fingers) in new[] { ("mao-aberta", 8f), ("mao-relaxada", -18f), ("punho-fechado", -95f), ("pegada-cabo", -75f) })
            {
                var curl = fingers;
                Add(name, "cotovelos 90 supinados; dedos " + curl.ToString("0", CultureInfo.InvariantCulture) + " (negativo fecha)", 45f, "mao-dir", false, (ref Pose p) =>
                {
                    p.ElbowL = X(-90f) * Y(-90f); p.ElbowR = X(-90f) * Y(90f);
                    p.FingersL = p.FingersR = X(curl);
                });
            }
            Add("tornozelo-plantiflexao-40", "direito: quadril 55, joelho 80, pe livre; tornozelo plantiflexao 40", 45f, "pe-dir", false, (ref Pose p) =>
            {
                p.LegR = X(-55f); p.KneeR = X(80f); p.FootFreeR = 1f;
                p.AnkleR = X(40f);
            });
            Add("tornozelo-dorsiflexao-20", "direito: quadril 55, joelho 80, pe livre; tornozelo dorsiflexao 20, dedos 40 para cima", 45f, "pe-dir", false, (ref Pose p) =>
            {
                p.LegR = X(-55f); p.KneeR = X(80f); p.FootFreeR = 1f;
                p.AnkleR = X(-20f); p.ToesR = X(-40f);
            });
            Add("ponta-dos-pes", "pes apoiados: tornozelos plantiflexao 40, dedos 40 para cima (calcanhares no ar)", 135f, "pes", false, (ref Pose p) =>
            {
                p.AnkleL = X(40f) * Y(-6f); p.AnkleR = X(40f) * Y(6f);
                p.ToesL = p.ToesR = X(-40f);
            });
            Add("pescoco-girado-60", "cabeca girada 60 para a direita (40% pescoco, 60% cabeca)", 180f, "pescoco", false, (ref Pose p) =>
            {
                p.Head = Y(60f);
            });
            return list;
        }

        /// <summary>Every pose of the suite, in the order the bench shoots them.</summary>
        public static IReadOnlyList<string> PoseNames => Suite.ConvertAll(p => p.Name);

        /// <summary>The bench pose by name (the neutral stance plus the pose's own changes).</summary>
        public static bool TryGetPose(string name, out Pose pose)
        {
            foreach (var entry in Suite)
            {
                if (entry.Name != name) continue;
                pose = Neutral();
                entry.Shape(ref pose);
                return true;
            }

            pose = default;
            return false;
        }

        /// <summary>
        /// Knee and elbow bends between segments, thigh flexion and abduction against the pelvis, thigh turn about its
        /// own axis, in degrees. Abduction is the thigh's angle off the sagittal plane, so it stays meaningful with the
        /// hip flexed. Wrists are signed: flexion +, extension -; ulnar deviation +, radial -.
        /// </summary>
        public struct LimbAngles
        {
            public float KneeL, KneeR, ElbowL, ElbowR, ThighFlexL, ThighFlexR, ThighAbdL, ThighAbdR, ThighTurnL, ThighTurnR;
            public float WristFlexL, WristFlexR, WristDevL, WristDevR;
        }

        /// <summary>What the requested rotations give on this rig's rest geometry, comparable with <see cref="Measured"/>.</summary>
        public static LimbAngles Requested(CharacterRig rig, Pose p)
        {
            float Bend(Vector3 upper, Quaternion hinge, Vector3 lower) => Vector3.Angle(upper, CharacterAnimator.N(hinge) * lower);
            var thighL = CharacterAnimator.N(p.LegL) * rig.KneeL.localPosition;
            var thighR = CharacterAnimator.N(p.LegR) * rig.KneeR.localPosition;
            var wristL = WristBend(CharacterAnimator.N(p.WristL), rig.WristL.localPosition, -1f);
            var wristR = WristBend(CharacterAnimator.N(p.WristR), rig.WristR.localPosition, 1f);
            return new LimbAngles
            {
                KneeL = Bend(rig.KneeL.localPosition, p.KneeL, rig.AnkleL.localPosition),
                KneeR = Bend(rig.KneeR.localPosition, p.KneeR, rig.AnkleR.localPosition),
                ElbowL = Bend(rig.ElbowL.localPosition, p.ElbowL, rig.WristL.localPosition),
                ElbowR = Bend(rig.ElbowR.localPosition, p.ElbowR, rig.WristR.localPosition),
                ThighFlexL = Flexion(thighL), ThighFlexR = Flexion(thighR),
                ThighAbdL = Abduction(thighL, -1f), ThighAbdR = Abduction(thighR, 1f),
                ThighTurnL = Twist(CharacterAnimator.N(p.LegL), Vector3.up), ThighTurnR = Twist(CharacterAnimator.N(p.LegR), Vector3.up),
                WristFlexL = wristL.x, WristFlexR = wristR.x, WristDevL = wristL.y, WristDevR = wristR.y
            };
        }

        /// <summary>The same angles read on the final joints.</summary>
        public static LimbAngles Measured(CharacterRig rig)
        {
            var hips = rig.Hips;
            float Bend(Transform a, Transform b, Transform c) => Vector3.Angle(b.position - a.position, c.position - b.position);
            var thighL = hips.InverseTransformDirection(rig.KneeL.position - rig.LegL.position);
            var thighR = hips.InverseTransformDirection(rig.KneeR.position - rig.LegR.position);
            var wristL = WristBend(rig.WristL.localRotation, rig.WristL.localPosition, -1f);
            var wristR = WristBend(rig.WristR.localRotation, rig.WristR.localPosition, 1f);
            return new LimbAngles
            {
                KneeL = Bend(rig.LegL, rig.KneeL, rig.AnkleL), KneeR = Bend(rig.LegR, rig.KneeR, rig.AnkleR),
                ElbowL = Bend(rig.ArmL, rig.ElbowL, rig.WristL), ElbowR = Bend(rig.ArmR, rig.ElbowR, rig.WristR),
                ThighFlexL = Flexion(thighL), ThighFlexR = Flexion(thighR),
                ThighAbdL = Abduction(thighL, -1f), ThighAbdR = Abduction(thighR, 1f),
                ThighTurnL = Twist(rig.LegL.localRotation, Vector3.up), ThighTurnR = Twist(rig.LegR.localRotation, Vector3.up),
                WristFlexL = wristL.x, WristFlexR = wristR.x, WristDevL = wristL.y, WristDevR = wristR.y
            };
        }

        /// <summary>
        /// Wrist flexion (x) and ulnar deviation (y) from the wrist's turn against the forearm, which carries the
        /// forearm's twist. The hand rests on the forearm's line, palm toward the body: flexion turns it about the
        /// forearm frame's forward axis (mirrored on the left), deviation about its lateral axis (same sign both sides).
        /// </summary>
        private static Vector2 WristBend(Quaternion local, Vector3 forearm, float side)
        {
            var rest = forearm.normalized;
            var hand = local * rest;
            // Both axes square to the forearm's own line (it hangs a little off vertical), so a pure flexion reads no
            // deviation and the other way round.
            var flexAxis = Vector3.ProjectOnPlane(Vector3.forward, rest).normalized;
            var devAxis = Vector3.Cross(flexAxis, rest).normalized;
            float About(Vector3 axis) => Vector3.SignedAngle(rest, Vector3.ProjectOnPlane(hand, axis), axis);
            return new Vector2(-side * About(flexAxis), About(devAxis));
        }

        /// <summary>
        /// Puts the hero over a floor point the way the game's own stages do: from 0.13 m up, so the controller falls
        /// onto its skin and rests where <see cref="Zeldexile.Player.PlayerMotor.VisualOffsetY"/> expects. A capsule
        /// placed inside the skin (under 0.08 m) neither rises nor falls, and the drawn body would sink by the rest.
        /// </summary>
        public static void Seat(Zeldexile.Player.PlayerMotor motor, Vector3 floor, Quaternion facing, float drop = 0.13f)
        {
            var control = motor.GetComponent<CharacterController>();
            control.enabled = false;
            motor.transform.SetPositionAndRotation(floor + Vector3.up * drop, facing);
            control.enabled = true;
        }

        /// <summary>The rig's ground plane (where the animator puts the soles) above the floor, in metres; negative is under it.</summary>
        public static float SupportGap(CharacterRig rig, float floorY) =>
            rig.transform.TransformPoint(new Vector3(0f, rig.GroundY, 0f)).y - floorY;

        /// <summary>Points the camera at the focus from a bearing around the hero (0 in front, 90 on his right).</summary>
        private static (Vector3 position, Quaternion rotation) Aim(Camera camera, Lens lens, float heading, float azimuth, float pitch, Vector3 focus)
        {
            var rotation = Quaternion.Euler(pitch, heading + 180f + azimuth, 0f);
            var position = focus - rotation * Vector3.forward * lens.Distance;
            camera.fieldOfView = lens.Fov;
            camera.aspect = (float)lens.Width / lens.Pixels;
            camera.transform.SetPositionAndRotation(position, rotation);
            return (position, rotation);
        }

        /// <summary>How far the points stay inside the frame (fraction of the frame; negative is outside).</summary>
        private static float Margin(Camera camera, IEnumerable<Vector3> keep)
        {
            var margin = 1f;
            foreach (var point in keep)
            {
                var v = camera.WorldToViewportPoint(point);
                margin = Mathf.Min(margin, v.z <= 0f ? -1f : Mathf.Min(Mathf.Min(v.x, 1f - v.x), Mathf.Min(v.y, 1f - v.y)));
            }
            return margin;
        }

        /// <summary>
        /// Every close framing (with <paramref name="details"/>, every pose detail) on the hero as he stands now: the
        /// smallest margin of the points each view keeps whole, through the given camera, without rendering.
        /// </summary>
        public static List<(string group, string view, float margin)> Framings(CharacterRig rig, Camera camera, float heading, bool details)
        {
            var body = new Body(rig);
            var list = new List<(string, string, float)>();
            var groups = new List<Group>();
            if (details) groups.AddRange(Details.Values);
            else foreach (var (group, _) in Closes) groups.Add(group);
            foreach (var group in groups)
            foreach (var view in group.Views)
            {
                var keep = view.Keep ?? group.Keep;
                if (keep == null) continue;
                Aim(camera, group.Lens, heading, view.Azimuth, view.Pitch, (view.Focus ?? group.Focus)(body));
                list.Add((group.Name, view.Name, Margin(camera, keep(body))));
            }
            return list;
        }

        /// <summary>Thigh forward of the pelvis' down axis, in the pelvis frame (z forward, y up).</summary>
        private static float Flexion(Vector3 thigh) => Mathf.Atan2(thigh.z, -thigh.y) * Mathf.Rad2Deg;

        /// <summary>Thigh out of the sagittal plane toward its own side.</summary>
        private static float Abduction(Vector3 thigh, float side) =>
            Mathf.Asin(Mathf.Clamp(thigh.normalized.x * side, -1f, 1f)) * Mathf.Rad2Deg;

        /// <summary>Signed rotation about an axis (swing-twist split), in degrees.</summary>
        private static float Twist(Quaternion q, Vector3 axis)
        {
            var along = Vector3.Dot(new Vector3(q.x, q.y, q.z), axis);
            var angle = 2f * Mathf.Atan2(along, q.w) * Mathf.Rad2Deg;
            return Mathf.DeltaAngle(0f, angle);
        }

        /// <summary>One shot through the lens: where it looks from, around a focus, in the hero's frame.</summary>
        private readonly struct View
        {
            public readonly string Name;
            /// <summary>Camera bearing around the focus, clockwise from above: 0 in front, 90 on the hero's right.</summary>
            public readonly float Azimuth;
            /// <summary>Degrees above the focus (positive looks down).</summary>
            public readonly float Pitch;
            public readonly Func<Body, Vector3> Focus;
            /// <summary>Points this view must keep in frame, instead of the group's (a side view of one boot).</summary>
            public readonly Func<Body, IEnumerable<Vector3>> Keep;

            public View(string name, float azimuth, float pitch, Func<Body, Vector3> focus = null, Func<Body, IEnumerable<Vector3>> keep = null)
            {
                Name = name;
                Azimuth = azimuth;
                Pitch = pitch;
                Focus = focus;
                Keep = keep;
            }
        }

        private readonly struct Lens
        {
            public readonly float Height, Fov, Distance;
            public readonly int Width, Pixels;

            private Lens(float height, float fov, float distance, int width, int pixels)
            {
                Height = height;
                Fov = fov;
                Distance = distance;
                Width = width;
                Pixels = pixels;
            }

            /// <summary>15 m away, nearly orthographic: proportions read the same across the body's depth.</summary>
            public static Lens Far(float height, int width, int pixels) =>
                new Lens(height, 2f * Mathf.Atan(height * 0.5f / 15f) * Mathf.Rad2Deg, 15f, width, pixels);

            /// <summary>A 12 degree lens moved in until the region fills the frame.</summary>
            public static Lens Near(float height, int width = 720, int pixels = 720) =>
                new Lens(height, 12f, height * 0.5f / Mathf.Tan(6f * Mathf.Deg2Rad), width, pixels);
        }

        private readonly struct Group
        {
            public readonly string Name;
            public readonly Lens Lens;
            public readonly Func<Body, Vector3> Focus;
            /// <summary>Points that must stay inside every view of the group (null: not checked).</summary>
            public readonly Func<Body, IEnumerable<Vector3>> Keep;
            public readonly View[] Views;

            public Group(string name, Lens lens, Func<Body, Vector3> focus, Func<Body, IEnumerable<Vector3>> keep, params View[] views)
            {
                Name = name;
                Lens = lens;
                Focus = focus;
                Keep = keep;
                Views = views;
            }
        }

        /// <summary>
        /// The hero's landmarks for framing. The rig's finger joint sits on the wrist pivot, so the hands come from the
        /// skin's own finger bones (Mixamo names), tips included.
        /// </summary>
        private sealed class Body
        {
            public readonly CharacterRig Rig;
            private readonly Transform[] _handL, _handR;
            private readonly List<Transform> _ends = new List<Transform>();
            private readonly Transform _toeEndL, _toeEndR;

            public Body(CharacterRig rig)
            {
                Rig = rig;
                var bones = SkinnedHero.CanonicalBones(rig.transform);
                _handL = HandBones(bones, "Left");
                _handR = HandBones(bones, "Right");
                foreach (var end in new[] { "HeadTop_End", "LeftToe_End", "RightToe_End" })
                    if (bones.TryGetValue(end, out var t)) _ends.Add(t);
                bones.TryGetValue("LeftToe_End", out _toeEndL);
                bones.TryGetValue("RightToe_End", out _toeEndR);
            }

            /// <summary>
            /// Heel and ball contacts, ankle, toes and toe end, and a point 60% up the shin, above the folded cuff:
            /// the whole boot and the seam where the trousers meet it.
            /// </summary>
            public IEnumerable<Vector3> Boot(bool right)
            {
                var ankle = right ? Rig.AnkleR : Rig.AnkleL;
                var toes = right ? Rig.ToesR : Rig.ToesL;
                var end = right ? _toeEndR : _toeEndL;
                yield return ankle.position;
                yield return toes.position;
                if (end != null) yield return end.position;
                foreach (var (bone, local) in Rig.Contacts)
                    if (bone == ankle || bone == toes) yield return bone.TransformPoint(local);
                yield return Vector3.Lerp(ankle.position, (right ? Rig.KneeR : Rig.KneeL).position, 0.6f);
            }

            public IEnumerable<Vector3> Boots()
            {
                foreach (var p in Boot(false)) yield return p;
                foreach (var p in Boot(true)) yield return p;
            }

            /// <summary>Middle of the points' box: the frame centers on the whole region, cuff top to sole.</summary>
            public static Vector3 Center(IEnumerable<Vector3> points)
            {
                Bounds? box = null;
                foreach (var p in points)
                {
                    if (box == null) box = new Bounds(p, Vector3.zero);
                    else
                    {
                        var b = box.Value;
                        b.Encapsulate(p);
                        box = b;
                    }
                }
                return box?.center ?? Vector3.zero;
            }

            /// <summary>A joint with the points a given fraction toward its neighbours: the region around a hinge.</summary>
            public static IEnumerable<Vector3> Around(Transform joint, float reach, params Transform[] neighbours)
            {
                yield return joint.position;
                foreach (var n in neighbours)
                    if (n != null) yield return Vector3.Lerp(joint.position, n.position, reach);
            }

            public bool Complete => _handL.Length > 10 && _handR.Length > 10 && _ends.Count == 3;

            private static Transform[] HandBones(Dictionary<string, Transform> bones, string side)
            {
                var list = new List<Transform>();
                if (bones.TryGetValue(side + "Hand", out var wrist)) list.Add(wrist);
                foreach (var finger in SkinnedHero.Fingers)
                    for (var i = 1; i <= 4; i++)
                        if (bones.TryGetValue(side + "Hand" + finger + i, out var bone)) list.Add(bone);
                return list.ToArray();
            }

            private Transform[] Bones(bool right) => right ? _handR : _handL;

            /// <summary>Middle of the hand's bones, fingertips included: a fist pulls it back toward the palm.</summary>
            public Vector3 Hand(bool right)
            {
                var bones = Bones(right);
                if (bones.Length == 0) return (right ? Rig.WristR : Rig.WristL).position;
                var box = new Bounds(bones[0].position, Vector3.zero);
                foreach (var b in bones) box.Encapsulate(b.position);
                return box.center;
            }

            /// <summary>The hand bone farthest from the elbow: where a forearm close has to end.</summary>
            public Vector3 Reach(bool right)
            {
                var elbow = (right ? Rig.ElbowR : Rig.ElbowL).position;
                var far = (right ? Rig.WristR : Rig.WristL).position;
                foreach (var b in Bones(right))
                    if ((b.position - elbow).sqrMagnitude > (far - elbow).sqrMagnitude) far = b.position;
                return far;
            }

            public IEnumerable<Vector3> HandPoints(bool right)
            {
                yield return (right ? Rig.WristR : Rig.WristL).position;
                foreach (var b in Bones(right)) yield return b.position;
            }

            public IEnumerable<Vector3> Forearm(bool right)
            {
                yield return (right ? Rig.ElbowR : Rig.ElbowL).position;
                foreach (var p in HandPoints(right)) yield return p;
            }

            /// <summary>Every joint, the head top, the toe ends and the finger bones: the whole figure.</summary>
            public IEnumerable<Vector3> Whole()
            {
                var r = Rig;
                foreach (var t in new[] { r.Head, r.Neck, r.Chest, r.Hips, r.ArmL, r.ArmR, r.ElbowL, r.ElbowR, r.WristL, r.WristR,
                             r.LegL, r.LegR, r.KneeL, r.KneeR, r.AnkleL, r.AnkleR, r.ToesL, r.ToesR })
                    if (t != null) yield return t.position;
                foreach (var t in _ends) yield return t.position;
                foreach (var b in _handL) yield return b.position;
                foreach (var b in _handR) yield return b.position;
            }
        }

        private static Vector3 Mid(Transform a, Transform b) => (a.position + b.position) * 0.5f;

        // Regions every framing keeps whole (checked against the frame edge on every shot).
        private static IEnumerable<Vector3> Shoulder(Body b, bool right) =>
            right ? Body.Around(b.Rig.ArmR, 0.3f, b.Rig.ElbowR) : Body.Around(b.Rig.ArmL, 0.3f, b.Rig.ElbowL);
        private static IEnumerable<Vector3> Shoulders(Body b) => Join(Shoulder(b, false), Shoulder(b, true));
        private static IEnumerable<Vector3> Elbow(Body b, bool right) =>
            right ? Body.Around(b.Rig.ElbowR, 0.3f, b.Rig.ArmR, b.Rig.WristR) : Body.Around(b.Rig.ElbowL, 0.3f, b.Rig.ArmL, b.Rig.WristL);
        private static IEnumerable<Vector3> Knee(Body b, bool right) =>
            right ? Body.Around(b.Rig.KneeR, 0.25f, b.Rig.LegR, b.Rig.AnkleR) : Body.Around(b.Rig.KneeL, 0.25f, b.Rig.LegL, b.Rig.AnkleL);
        private static IEnumerable<Vector3> Knees(Body b) => Join(Knee(b, false), Knee(b, true));
        private static IEnumerable<Vector3> Pelvis(Body b) => Body.Around(b.Rig.Hips, 1f, b.Rig.LegL, b.Rig.LegR, b.Rig.Torso);
        private static IEnumerable<Vector3> Thighs(Body b) => Body.Around(b.Rig.Hips, 1f, b.Rig.Torso, b.Rig.LegL, b.Rig.LegR, b.Rig.KneeL, b.Rig.KneeR);
        private static IEnumerable<Vector3> Legs(Body b) => Join(Body.Around(b.Rig.LegL, 1f, b.Rig.LegR, b.Rig.KneeL, b.Rig.KneeR), b.Boots());
        private static IEnumerable<Vector3> Chest(Body b) => Body.Around(b.Rig.Torso, 1f, b.Rig.Chest, b.Rig.Neck, b.Rig.ArmL, b.Rig.ArmR);
        private static IEnumerable<Vector3> Nape(Body b) => Join(Body.Around(b.Rig.Neck, 0.5f, b.Rig.ArmL, b.Rig.ArmR), new[] { b.Rig.Head.position });

        private static IEnumerable<Vector3> Join(IEnumerable<Vector3> a, IEnumerable<Vector3> b)
        {
            foreach (var p in a) yield return p;
            foreach (var p in b) yield return p;
        }

        private static readonly Dictionary<string, Group> Details = new Dictionary<string, Group>
        {
            ["ombros"] = new Group("ombros", Lens.Near(0.8f), b => Mid(b.Rig.ArmL, b.Rig.ArmR) + Vector3.down * 0.08f, Shoulders,
                new View("frente", 0f, 0f), new View("costas", 180f, 0f),
                new View("axila-dir", 70f, -25f, b => b.Rig.ArmR.position, b => Shoulder(b, true)),
                new View("axila-esq", 290f, -25f, b => b.Rig.ArmL.position, b => Shoulder(b, false))),
            ["antebraco-dir"] = new Group("antebraco-dir", Lens.Near(0.58f), b => Vector3.Lerp(b.Rig.ElbowR.position, b.Reach(true), 0.5f),
                b => b.Forearm(true), new View("lado", 90f, 0f), new View("cima", 20f, 45f), new View("frente", 0f, 0f)),
            ["cotovelo-dir"] = new Group("cotovelo-dir", Lens.Near(0.4f), b => b.Rig.ElbowR.position, b => Elbow(b, true),
                new View("lado", 90f, 0f), new View("tras", 170f, 5f), new View("frente", 15f, 5f)),
            ["mao-dir"] = new Group("mao-dir", Lens.Near(0.32f), b => b.Hand(true), b => b.HandPoints(true),
                new View("lado", 90f, 0f), new View("cima", 25f, 55f), new View("frente", 0f, 8f)),
            ["joelho"] = new Group("joelho", Lens.Near(0.6f), b => b.Rig.KneeR.position, Knees,
                new View("lado-dir", 90f, 0f, null, b => Knee(b, true)), new View("frente", 0f, 8f, b => Mid(b.Rig.KneeL, b.Rig.KneeR)),
                new View("tras", 180f, 5f, b => Mid(b.Rig.KneeL, b.Rig.KneeR))),
            // Belt to both knees: the hip crease and a raised thigh stay whole.
            ["quadril"] = new Group("quadril", Lens.Near(1f), b => Body.Center(Thighs(b)), Thighs,
                new View("frente", 0f, 0f), new View("lado-dir", 90f, 0f), new View("tras", 180f, 0f), new View("lado-esq", 270f, 0f)),
            // Centered on hips, knees and boots: a leg out to the side stays whole.
            ["pernas"] = new Group("pernas", Lens.Near(1.15f), b => Body.Center(Legs(b)), Legs,
                new View("frente", 0f, 0f), new View("lado-dir", 90f, 0f), new View("frente-alto", 0f, 40f)),
            ["tronco"] = new Group("tronco", Lens.Near(0.85f), b => Mid(b.Rig.Torso, b.Rig.Neck), Chest,
                new View("frente", 0f, 0f), new View("lado-dir", 90f, 0f), new View("tras", 180f, 0f)),
            ["pe-dir"] = new Group("pe-dir", Lens.Near(0.56f), b => Body.Center(b.Boot(true)), b => b.Boot(true),
                new View("lado", 90f, 3f), new View("frente", 15f, 12f), new View("tras", 165f, 12f)),
            ["pes"] = new Group("pes", Lens.Near(0.56f), b => Body.Center(b.Boots()), b => b.Boots(),
                new View("lado-dir", 90f, 3f), new View("tras", 180f, 10f), new View("frente", 0f, 10f)),
            ["pescoco"] = new Group("pescoco", Lens.Near(0.5f), b => b.Rig.Neck.position, Nape,
                new View("tras", 180f, 8f), new View("lado-dir", 90f, 3f), new View("tres-quartos-esq", 225f, 8f))
        };

        /// <summary>Regions seen in the open stance. With gear only those the kit covers or touches.</summary>
        private static readonly (Group group, bool gear)[] Closes =
        {
            (new Group("antebraco-punho-dir", Lens.Near(0.62f), b => Vector3.Lerp(b.Rig.ElbowR.position, b.Reach(true), 0.5f), b => b.Forearm(true),
                new View("lado", 90f, 0f), new View("frente", 0f, 0f), new View("tras", 180f, 0f)), false),
            (new Group("antebraco-punho-esq", Lens.Near(0.62f), b => Vector3.Lerp(b.Rig.ElbowL.position, b.Reach(false), 0.5f), b => b.Forearm(false),
                new View("lado", 270f, 0f), new View("frente", 0f, 0f), new View("tras", 180f, 0f)), false),
            (new Group("cotovelo-dir", Lens.Near(0.3f), b => b.Rig.ElbowR.position, b => Elbow(b, true),
                new View("lado", 90f, 0f), new View("tras", 180f, 0f), new View("frente", 0f, 0f)), false),
            (new Group("cotovelo-esq", Lens.Near(0.3f), b => b.Rig.ElbowL.position, b => Elbow(b, false),
                new View("lado", 270f, 0f), new View("tras", 180f, 0f), new View("frente", 0f, 0f)), false),
            (new Group("ombro-axila-dir", Lens.Near(0.42f), b => b.Rig.ArmR.position + Vector3.down * 0.05f, b => Shoulder(b, true),
                new View("frente", 20f, 0f), new View("costas", 160f, 0f), new View("lado", 90f, 0f)), true),
            (new Group("ombro-axila-esq", Lens.Near(0.42f), b => b.Rig.ArmL.position + Vector3.down * 0.05f, b => Shoulder(b, false),
                new View("frente", 340f, 0f), new View("costas", 200f, 0f), new View("lado", 270f, 0f)), true),
            (new Group("tronco", Lens.Near(0.78f), b => Mid(b.Rig.Torso, b.Rig.Neck), Chest,
                new View("frente", 0f, 0f), new View("costas", 180f, 0f), new View("lado-dir", 90f, 0f), new View("lado-esq", 270f, 0f)), true),
            (new Group("cinto-quadril", Lens.Near(0.58f), b => b.Rig.Hips.position, Pelvis,
                new View("frente", 0f, 0f), new View("lado-dir", 90f, 0f), new View("costas", 180f, 0f), new View("lado-esq", 270f, 0f)), true),
            (new Group("joelho-joelheira", Lens.Near(0.46f), b => Mid(b.Rig.KneeL, b.Rig.KneeR), Knees,
                new View("frente", 0f, 0f), new View("lado-dir", 90f, 0f, b => b.Rig.KneeR.position, b => Knee(b, true)),
                new View("lado-esq", 270f, 0f, b => b.Rig.KneeL.position, b => Knee(b, false))), false),
            // Sole to the trouser seam above the folded cuff: the frame centers on the boot's own box.
            (new Group("bota", Lens.Near(0.5f), b => Body.Center(b.Boots()), b => b.Boots(),
                new View("lado-dir", 90f, 3f, b => Body.Center(b.Boot(true)), b => b.Boot(true)), new View("frente", 0f, 8f), new View("tras", 180f, 8f),
                new View("lado-esq", 270f, 3f, b => Body.Center(b.Boot(false)), b => b.Boot(false))), false),
            (new Group("nuca-gola", Lens.Near(0.42f), b => b.Rig.Neck.position, Nape,
                new View("costas", 180f, 10f), new View("tres-quartos-dir", 150f, 10f), new View("tres-quartos-esq", 210f, 10f)), true)
        };

        /// <summary>Real-time limit for a bench that stopped advancing (an exception inside the coroutine).</summary>
        private sealed class Watchdog : MonoBehaviour
        {
            public float Deadline;

            private void Update()
            {
                if (Time.realtimeSinceStartup < Deadline) return;
                Debug.LogError("Body bench: watchdog stopped a bench that did not finish.");
                enabled = false;
                Application.Quit(2);
            }
        }

        private sealed class Session
        {
            private const float Behind = 1.6f;
            // The key light keeps one bearing to the lens in every view: from the upper left, behind the camera.
            private const float LightTurn = 35f;
            private const int Gap = 6;
            // Frames each bench pose is held before its shot. Fixed, so the run's timeline (and with it every idle,
            // blink and hair state) never depends on how fast a pose settles or on which images were asked for.
            private const int HoldFrames = 45;
            // The idle clock at the giro shot. CharacterAnimator's idle glance rests from about 31.0 to 32.9 s; the
            // bench checks that rest by measurement (no eye lead) and warns if the animator changed.
            private const float IdleShot = 32.4f;
            // Shorter than the quiet stretch after a blink (HeroExpression's shortest gap leaves about 2 s).
            private const int Preroll = 54;
            private const float Open = 0.003f;
            private const float HandMargin = 0.035f;
            // The game rests the capsule within a few millimetres of its skin (0.072 to 0.082 m in the valley).
            private const float SupportTolerance = 0.003f;
            private const float FigureMargin = 0.02f;
            private static readonly string[] AllSets = { "giro", "closes", "poses" };
            private static readonly int SunDirId = Shader.PropertyToID("_ZxSunDir");
            private static readonly int FaceId = Shader.PropertyToID("_ZxFace");
            private static readonly int CloudId = Shader.PropertyToID("_ZxCloudParams");
            // The animator's idle clock has no setter; the bench pins it so both giros show the same instant.
            private static readonly FieldInfo IdleClock =
                typeof(CharacterAnimator).GetField("_idleTime", BindingFlags.Instance | BindingFlags.NonPublic);
            private static readonly Lens Turn = Lens.Far(2.2f, 720, 1080);
            private static readonly Lens Full = Lens.Far(2.7f, 720, 960);

            private readonly string _stem, _csv;
            private readonly string[] _sets, _only;
            private readonly StringBuilder _report = new StringBuilder();
            private readonly List<string> _errors = new List<string>();
            private readonly List<string> _warnings = new List<string>();
            private readonly List<string> _deviations = new List<string>();
            private readonly Dictionary<long, RenderTexture> _targets = new Dictionary<long, RenderTexture>();
            private readonly Dictionary<long, Texture2D> _sheets = new Dictionary<long, Texture2D>();
            private readonly List<Transform> _lines = new List<Transform>();
            private readonly Vector3[] _rest = new Vector3[16], _now = new Vector3[16];
            private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
            private RegionWorld _world;
            private Zeldexile.Player.PlayerMotor _motor;
            private CharacterAnimator _animator;
            private CharacterRig _rig;
            private BodyBenchLegs _legs;
            private Body _body;
            private Renderer _face;
            private Camera _lens;
            private MonoBehaviour _post;
            private FieldInfo _dither;
            private Light _sun;
            private float _sunPitch, _floorY;
            private Vector3 _home;
            private Transform _panel, _plumb;
            private Renderer[] _satchel = Array.Empty<Renderer>();
            private bool _gear;
            private int _start, _images, _hurt, _pending;
            private Quaternion _sunRotation;

            public Session(string path)
            {
                _stem = Path.ChangeExtension(path, null);
                _csv = _stem + "-corpo.csv";
                var args = Environment.GetCommandLineArgs();
                string Arg(string flag)
                {
                    var i = Array.IndexOf(args, flag);
                    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
                }
                _only = Arg("-zxcorpopose")?.Split(',');
                _sets = _only != null ? new[] { "poses" } : Arg("-zxcorposet")?.Split(',') ?? AllSets;
                foreach (var set in _sets)
                    if (Array.IndexOf(AllSets, set) < 0) _errors.Add("conjunto desconhecido: " + set + " (validos: " + string.Join(", ", AllSets) + ")");
                var unknown = false;
                if (_only != null)
                    foreach (var name in _only)
                        if (!TryGetPose(name, out _))
                        {
                            _errors.Add("pose desconhecida: " + name);
                            unknown = true;
                        }
                if (unknown) _errors.Add("poses validas: " + string.Join(", ", PoseNames));

                foreach (var gear in new[] { true, false })
                {
                    if (Wants("giro")) _pending++;
                    if (Wants("closes")) _pending++;
                    foreach (var pose in Suite)
                        if ((!gear || pose.Gear) && WantsPose(pose.Name)) _pending++;
                }
            }

            private bool Wants(string set) => Array.IndexOf(_sets, set) >= 0;
            private bool WantsPose(string name) => Wants("poses") && (_only == null || Array.IndexOf(_only, name) >= 0);

            public IEnumerator Run()
            {
                Time.captureFramerate = 30;
                Pilot.ScriptedMove = Vector2.zero;
                var dog = new GameObject("Vigia da bancada").AddComponent<Watchdog>();
                dog.Deadline = Time.realtimeSinceStartup + 300f;
                UnityEngine.Object.DontDestroyOnLoad(dog.gameObject);
                for (var i = 0; i < 72; i++) yield return null;
                _start = Time.frameCount;
                if (_pending == 0 && _errors.Count == 0) _errors.Add("nenhuma imagem pedida");
                if (_errors.Count > 0 || !Prepare())
                {
                    Finish();
                    yield break;
                }

                for (var i = 0; i < 45; i++) yield return null;
                // Landed on the skin by now (the drift check stays horizontal).
                _home.y = _motor.transform.position.y;
                // Every slot filled: the game's sword and shield plus a bow.
                _world.Player.TakeUpArms();
                _world.Player.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Bow, 1)), equip: true, silent: true);
                // Always the same frames, whatever was asked: a subset only skips writing images, and stops after its last one.
                foreach (var gear in new[] { true, false })
                {
                    yield return Dress(gear);
                    yield return Turntable();
                    if (_pending > 0) yield return CloseUps();
                    if (_pending > 0) yield return Poses();
                    if (_pending == 0) break;
                }

                Finish();
            }

            private bool Prepare()
            {
                _world = RegionWorld.Current;
                _motor = _world != null ? _world.Motor : null;
                _animator = _motor != null ? _motor.GetComponent<CharacterAnimator>() : null;
                _rig = _animator != null ? _animator.Rig : null;
                var main = Camera.main;
                var sky = Zeldexile.World.Atmosphere.AtmosphereController.Current;
                _sun = sky != null ? sky.Sun : null;
                if (_rig == null || main == null || _sun == null || _world.Player == null || _rig.Chest == null || _rig.Neck == null ||
                    _rig.FingersL == null || _rig.FingersR == null || _rig.ToesL == null || _rig.ToesR == null)
                {
                    _errors.Add("a bancada precisa do heroi do Vale, da camera principal e do sol");
                    return false;
                }

                sky.Set(10f, WeatherKind.Clear);
                if (_motor.CameraRig != null) _motor.CameraRig.enabled = false;
                var hud = UnityEngine.Object.FindAnyObjectByType<Zeldexile.UI.GameHud>();
                if (hud != null) hud.enabled = false;
                var health = _motor.GetComponent<Zeldexile.Combat.Health>();
                if (health != null) health.Damaged += (_, amount, _) => _hurt++;

                // Beside the valley road, 30 m up: no grass, tree, rock or creature reaches the frame or its shadows.
                var place = _world.WorldAt(500f, 112f) + new Vector3(-22f, 0f, 38f).normalized * 8f;
                _floorY = place.y + 30f;
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.name = "Piso de bancada";
                floor.transform.localScale = new Vector3(26f, 1f, 26f);
                floor.transform.position = new Vector3(place.x, _floorY - 0.5f, place.z);
                var shade = Shader.Find("Zeldexile/ToonOutlineTextured");
                if (shade != null)
                {
                    var plain = new Texture2D(4, 4, TextureFormat.RGB24, false);
                    var gray = new Color32[16];
                    for (var i = 0; i < gray.Length; i++) gray[i] = new Color32(168, 166, 162, 255);
                    plain.SetPixels32(gray);
                    plain.Apply();
                    var paint = new Material(shade) { mainTexture = plain };
                    paint.SetFloat("_OutlineWidth", 0f);
                    paint.SetFloat("_OutlineMinPx", 0f);
                    paint.SetFloat("_OutlineMaxPx", 0f);
                    floor.GetComponent<Renderer>().material = paint;
                }
                floor.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Physics.SyncTransforms();

                // Dropped from above like the game's stages: the capsule settles on its skin during the wait that follows.
                Seat(_motor, new Vector3(place.x, _floorY, place.z), Quaternion.identity);
                _home = _motor.transform.position;
                main.transform.SetPositionAndRotation(_home + new Vector3(0f, 0.9f, 6f), Quaternion.Euler(0f, 180f, 0f));
                main.fieldOfView = 25f;

                // A copy of the game camera keeps its post-processing; children (weather effects) stay behind.
                var copy = UnityEngine.Object.Instantiate(main.gameObject);
                copy.name = "Camera da bancada";
                copy.tag = "Untagged";
                foreach (Transform child in copy.transform) UnityEngine.Object.Destroy(child.gameObject);
                foreach (var behaviour in copy.GetComponents<MonoBehaviour>())
                    if (behaviour.GetType().Name != "PostProcessLayer") UnityEngine.Object.Destroy(behaviour);
                foreach (var listener in copy.GetComponents<AudioListener>()) UnityEngine.Object.Destroy(listener);
                _lens = copy.GetComponent<Camera>();
                foreach (var behaviour in copy.GetComponents<MonoBehaviour>())
                    if (behaviour.GetType().Name == "PostProcessLayer") _post = behaviour;
                _dither = _post != null ? _post.GetType().GetField("dithering", BindingFlags.Instance | BindingFlags.NonPublic) : null;
                if (_post != null && _dither == null)
                    _warnings.Add("pontilhado do pos-processamento nao encontrado: imagens de um subconjunto podem diferir em ruido da rodada completa");
                _lens.enabled = false;
                _lens.nearClipPlane = 0.05f;
                _lens.farClipPlane = 120f;
                _lens.rect = new Rect(0f, 0f, 1f, 1f);

                BuildPanel();
                var kit = new List<Renderer>();
                if (_rig.Bag != null) kit.AddRange(_rig.Bag.parent.GetComponentsInChildren<Renderer>(true));
                _satchel = kit.ToArray();

                _legs = _motor.gameObject.AddComponent<BodyBenchLegs>();
                _legs.Rig = _rig;
                _legs.FloorY = _floorY;
                _body = new Body(_rig);
                if (!_body.Complete) _warnings.Add("ossos dos dedos, do topo da cabeca ou das pontas dos pes nao encontrados: enquadramento e bordas menos exatos");
                var face = _motor.GetComponentInChildren<HeroExpression>();
                _face = face != null ? face.GetComponent<Renderer>() : null;
                if (_face == null) _warnings.Add("rosto nao encontrado: o piscar nao e controlado");
                if (IdleClock == null || IdleClock.FieldType != typeof(float))
                    _warnings.Add("relogio do idle (CharacterAnimator._idleTime) nao encontrado: a fase do giro nao e fixada");

                _report.AppendLine(Invariant($"palco: piso em y={_floorY:F2} (terreno {place.y:F2} + 30 m) em x={place.x:F1} z={place.z:F1}"));
                var climate = _motor.GetComponent<Zeldexile.Player.PlayerClimate>();
                if (climate != null) _report.AppendLine(Invariant($"temperatura no palco: {climate.Celsius:F1} C (frio {climate.ColdLevel}, calor {climate.HeatLevel})"));
                _report.AppendLine("pernas: nas poses e closes a bancada segura as pernas pedidas depois do animador (BodyBenchLegs, ordem 990) e assenta a pelve nos apoios sobre o piso; no giro as pernas sao as do jogo. As colunas joelhoAnim*/quadrilAnimY guardam o que o animador deu antes disso.");
                File.WriteAllText(_csv, Header() + "\n");
                return true;
            }

            private void BuildPanel()
            {
                var shader = Shader.Find("Sprites/Default");
                // Fixed queues after the opaque body and before its transparent layers: sprites sort by distance,
                // which would put the far rules behind the panel.
                Material Flat(Color color, int queue) => new Material(shader) { color = color, renderQueue = queue };
                var quad = new Mesh { name = "Quadro de bancada" };
                quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
                quad.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
                quad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
                quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
                quad.RecalculateNormals();
                quad.RecalculateBounds();
                Transform Sheet(string name, Material material, Transform parent)
                {
                    var go = new GameObject(name);
                    if (parent != null) go.transform.SetParent(parent, false);
                    go.AddComponent<MeshFilter>().sharedMesh = quad;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = material;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    return go.transform;
                }

                // Unlit middle gray, ruled every 0.25 m; the bold rule marks the hero's 1.75 m.
                _panel = Sheet("Painel de bancada", Flat(new Color(0.47f, 0.47f, 0.46f), 2996), null);
                var rule = Flat(new Color(0.36f, 0.36f, 0.35f), 2997);
                var bold = Flat(new Color(0.12f, 0.12f, 0.14f), 2997);
                for (var k = 0; k <= 12; k++)
                    _lines.Add(Sheet("Linha " + (k * 0.25f).ToString("0.00", CultureInfo.InvariantCulture) + " m", k == 7 ? bold : rule, null));
                _plumb = Sheet("Prumo", Flat(new Color(0.85f, 0.08f, 0.06f, 0.85f), 2998), null);
                _panel.gameObject.SetActive(false);
                foreach (var line in _lines) line.gameObject.SetActive(false);
                _plumb.gameObject.SetActive(false);
            }

            private IEnumerator Dress(bool gear)
            {
                _gear = gear;
                var player = _world.Player;
                if (!gear)
                {
                    player.Unequip(GearKind.Weapon);
                    player.Unequip(GearKind.Shield);
                    player.Unequip(GearKind.Bow);
                }
                // The satchel hangs on the belt whatever the slots hold: hide it too, so the hip reads bare.
                foreach (var r in _satchel) r.enabled = gear;
                Release();
                for (var i = 0; i < 40; i++) yield return null;
                var shown = VisibleKit();
                _report.AppendLine((gear ? "com equipamento" : "sem equipamento") + ", pecas visiveis: " + (shown.Count == 0 ? "nenhuma" : string.Join(", ", shown)));
                if (gear)
                {
                    foreach (var (label, test) in new (string, Func<string, bool>)[]
                             {
                                 ("escudo", n => CharacterRig.Classify(n) == GearPart.ShieldBack),
                                 ("bainha", n => n == "Bainha"),
                                 ("espada", n => n == "Arma equipada"),
                                 ("arco", n => CharacterRig.Classify(n) == GearPart.BowBack),
                                 ("bolsa", n => n == "Bolsa")
                             })
                        // The first hero carried a satchel of his own; Kaya starts with no accessory.
                        if (!shown.Exists(n => test(n)) && (label != "bolsa" || _rig.Bag != null)) _errors.Add("com equipamento falta " + label);
                }
                else if (shown.Count > 0) _errors.Add("sem equipamento ainda aparecem: " + string.Join(", ", shown));

                // Where the controller leaves the rig: the animator lifts both boots by the gap between the rig's
                // ground plane and the floor it probes, so a stage that sinks the capsule bends every standing knee.
                var control = _motor.GetComponent<CharacterController>();
                var bottom = _motor.transform.TransformPoint(control.center).y - control.height * 0.5f;
                var gap = SupportGap(_rig, _floorY);
                _report.AppendLine(Invariant($"apoio ({Kit}): base da capsula {bottom - _floorY:F4} m acima do piso, skinWidth {control.skinWidth:F3} m, ") +
                                   Invariant($"VisualOffsetY {_motor.VisualOffsetY:F4} m; plano de apoio do rig {gap:F4} m em relacao ao piso (negativo: abaixo)"));
                if (Mathf.Abs(gap) > SupportTolerance)
                    _errors.Add(Invariant($"apoio ({Kit}): o plano de apoio do rig esta a {gap * 1000f:F1} mm do piso (tolerancia {SupportTolerance * 1000f:F0} mm): o palco nao assentou o heroi como o jogo"));
            }

            private List<string> VisibleKit()
            {
                var shown = new List<string>();
                foreach (var r in _motor.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                    var n = r.name;
                    if (CharacterRig.Classify(n) != GearPart.None || n == "Arma equipada" || n == "Bainha" || n == "Suspensão" ||
                        n == "Suporte dorsal" || n == "Medalhão solar" || n.StartsWith("Flecha") || n == "Bolsa" || n == "Passadores da bolsa")
                        shown.Add(n);
                }
                shown.Sort(StringComparer.Ordinal);
                return shown;
            }

            private string Suffix => _gear ? "-com" : "";
            private string Kit => _gear ? "com" : "sem";

            private void Hold(Pose pose)
            {
                _animator.PreviewClip = MotionClip.Still(pose);
                _animator.PreviewTime = 0f;
                _legs.Held = pose;
            }

            private void Release()
            {
                _animator.PreviewClip = null;
                _legs.Held = null;
            }

            /// <summary>
            /// The standing idle as the player sees it, all 12 bearings drawn in one frame. Both kits get the same
            /// history: the neutral stance held while a blink passes, then the idle clock pinned and the stance let go,
            /// so the animator plants the boots the same way and the giros differ only by the gear.
            /// </summary>
            private IEnumerator Turntable()
            {
                var render = Wants("giro");
                Hold(Neutral());
                for (var i = 0; i < 30; i++) yield return null;
                yield return AfterBlink();
                var pinned = PinIdle(IdleShot - Preroll * Time.captureDeltaTime);
                Release();
                var lead = 0f;
                for (var i = 0; i < Preroll; i++)
                {
                    yield return null;
                    // The eyes lead a glance by 0.18 s: no lead over the last second means the head is at rest.
                    if (i >= Preroll - 30) lead = Mathf.Max(lead, _animator.EyeLead.magnitude);
                }

                yield return Frame();
                var blink = Blink();
                var yaw = HeadYaw();
                if (blink > Open) _warnings.Add(Invariant($"giro {Kit}: olhos piscando ({blink:F2}) no instante fixo"));
                if (lead > 1e-4f) _warnings.Add(Invariant($"giro {Kit}: o olhar ocioso nao estava em repouso (olhos guiando {lead:F3}); mude IdleShot"));
                // Measured, not a copy of the animator's glance clock: the idle keeps the head within a few degrees of the chest.
                if (Mathf.Abs(yaw) > 4f) _warnings.Add(Invariant($"giro {Kit}: cabeca girada {yaw:F1} graus em relacao ao torax no instante fixo; mude IdleShot"));
                if (!render) yield break;

                // Lens at mid-body height, level: the frame runs from 0.225 m under the soles to 1.975 m.
                var focus = _home;
                focus.y = _floorY + 0.875f;
                var joints = Measure(null);
                var applied = Invariant($"idle t={_animator.IdleTime:F3} s{(pinned ? " (fixado)" : "")}; cabeca {yaw:F1} graus");
                _report.AppendLine(Invariant($"giro {Kit}: idle t={_animator.IdleTime:F3} s{(pinned ? " fixado" : " NAO fixado")}, cabeca {yaw:F1} graus, piscar {blink:F2}, olhos guiando {lead:F4}"));
                Begin();
                for (var a = 0; a < 360; a += 30)
                {
                    var sheet = Sheet(Turn, 1);
                    var file = _stem + $"-giro-{Kit}-{a:000}.jpg";
                    var margin = Shoot(sheet, 0, Turn, a, 0f, focus, null, _body.Whole());
                    Edge(file, a.ToString("000"), margin, FigureMargin);
                    Save(sheet, file);
                    Row(file, "giro", a.ToString("000"), "", a, 0f, Turn, focus, applied, margin, joints);
                }

                // Exact front and right profile with a plumb line: between the ankles, then through the right ankle.
                foreach (var (view, azimuth, foot) in new[] { ("prumo-frente", 0f, Mid(_rig.AnkleL, _rig.AnkleR)), ("prumo-perfil", 90f, _rig.AnkleR.position) })
                {
                    var sheet = Sheet(Turn, 1);
                    var file = _stem + $"-giro-{Kit}-{view}.jpg";
                    var margin = Shoot(sheet, 0, Turn, azimuth, 0f, focus, foot, _body.Whole());
                    Edge(file, view, margin, FigureMargin);
                    Save(sheet, file);
                    Row(file, "giro", view, "", azimuth, 0f, Turn, focus, applied, margin, joints);
                }
                End();
                Plumb();
                _pending--;
            }

            /// <summary>Joint positions in the hero's frame (x right, y above the floor, z forward) and the skinned height.</summary>
            private void Plumb()
            {
                var root = _motor.transform;
                var sb = new StringBuilder();
                sb.AppendLine($"# prumo {Kit}: juntas no referencial do heroi (x direita, y acima do piso, z frente), metros");
                foreach (var (name, joint) in new (string, Transform)[]
                         {
                             ("cabeca", _rig.Head), ("pescoco", _rig.Neck), ("torax", _rig.Chest), ("lombar", _rig.Torso), ("quadril", _rig.Hips),
                             ("ombroE", _rig.ArmL), ("ombroD", _rig.ArmR), ("cotoveloE", _rig.ElbowL), ("cotoveloD", _rig.ElbowR),
                             ("punhoE", _rig.WristL), ("punhoD", _rig.WristR), ("maoE", null), ("maoD", null),
                             ("coxaE", _rig.LegL), ("coxaD", _rig.LegR), ("joelhoE", _rig.KneeL), ("joelhoD", _rig.KneeR),
                             ("tornozeloE", _rig.AnkleL), ("tornozeloD", _rig.AnkleR), ("pontaE", _rig.ToesL), ("pontaD", _rig.ToesR)
                         })
                {
                    // The hands are the middle of the skin's hand bones (the rig's finger joint sits on the wrist).
                    var at = joint != null ? joint.position : _body.Hand(name == "maoD");
                    var d = at - root.position;
                    sb.AppendLine(Invariant($"{name},{Vector3.Dot(d, root.right):F4},{at.y - _floorY:F4},{Vector3.Dot(d, root.forward):F4}"));
                }

                // Each segment's up axis against the vertical, as the rest pose holds it upright: the posture in profile
                // (forward +) and from the front (toward the hero's right +).
                float Tilt(Transform t, Vector3 toward) =>
                    Mathf.Atan2(Vector3.Dot(t.up, toward), Vector3.Dot(t.up, Vector3.up)) * Mathf.Rad2Deg;
                sb.AppendLine("# inclinacao: eixo para cima do segmento em relacao a vertical, graus (frente +, direita +)");
                var tilts = new StringBuilder();
                foreach (var (name, joint) in new[] { ("pelve", _rig.Hips), ("lombar", _rig.Torso), ("torax", _rig.Chest), ("cabeca", _rig.Head) })
                {
                    sb.AppendLine(Invariant($"inclinacao_{name},{Tilt(joint, root.forward):F1},{Tilt(joint, root.right):F1}"));
                    tilts.Append(Invariant($"{(tilts.Length > 0 ? ", " : "")}{name} {Tilt(joint, root.forward):F1}"));
                }
                _report.AppendLine($"postura ({Kit}): inclinacao para a frente em graus: {tilts}");

                // The body is the largest skinned mesh. Its renderer sits under a scaled model; the unscaled bake comes
                // out in world units, relative to the renderer's position and rotation.
                SkinnedMeshRenderer body = null;
                foreach (var skin in _motor.GetComponentsInChildren<SkinnedMeshRenderer>())
                    if (skin.sharedMesh != null && (body == null || skin.sharedMesh.vertexCount > body.sharedMesh.vertexCount)) body = skin;
                if (body != null)
                {
                    var baked = new Mesh();
                    body.BakeMesh(baked, false);
                    var frame = Matrix4x4.TRS(body.transform.position, body.transform.rotation, Vector3.one);
                    float low = float.MaxValue, top = float.MinValue;
                    foreach (var v in baked.vertices)
                    {
                        var y = frame.MultiplyPoint3x4(v).y;
                        low = Mathf.Min(low, y);
                        top = Mathf.Max(top, y);
                    }
                    UnityEngine.Object.Destroy(baked);
                    sb.AppendLine(Invariant($"sola_mais_baixa,{low - _floorY:F4}"));
                    sb.AppendLine(Invariant($"topo_da_superficie,{top - _floorY:F4}"));
                    _report.AppendLine(Invariant($"corpo ({Kit}): sola mais baixa {low - _floorY:F3} m, topo {top - _floorY:F3} m"));
                }
                File.WriteAllText(_stem + $"-prumo-{Kit}.csv", sb.ToString());
            }

            private IEnumerator CloseUps()
            {
                var render = Wants("closes");
                var stance = Stance();
                Hold(stance);
                yield return Settle(HoldFrames);
                yield return Pin();
                if (render)
                {
                    var joints = Measure(stance);
                    Begin();
                    foreach (var (group, gear) in Closes)
                        if (!_gear || gear)
                            Shoot(group, _stem + $"-close-{group.Name}{Suffix}.jpg", "closes", "postura aberta: bracos 30 fora, cotovelos 12", joints);
                    End();
                }

                if (!_gear)
                {
                    // Hands held forward: palm up seen from above, palm down from above and from the side.
                    var lens = Lens.Near(0.32f);
                    foreach (var (state, curl) in new[] { ("relaxada", -18f), ("punho", -95f) })
                    {
                        // Filled over two poses, so each hand keeps its own sheet.
                        var right = render ? Blank(lens, 3) : null;
                        var left = render ? Blank(lens, 3) : null;
                        foreach (var palmUp in new[] { true, false })
                        {
                            var pose = Present(palmUp, curl);
                            Hold(pose);
                            yield return Settle(HoldFrames);
                            yield return Pin();
                            if (!render) continue;
                            var joints = Measure(pose);
                            var applied = (palmUp ? "antebracos a frente supinados" : "antebracos a frente pronados") + Invariant($"; dedos {curl:F0}");
                            Begin();
                            foreach (var (sheet, side) in new[] { (right, 1f), (left, -1f) })
                            {
                                var isRight = side > 0f;
                                var focus = _body.Hand(isRight);
                                var name = $"mao-{(isRight ? "dir" : "esq")}-{state}";
                                var file = _stem + $"-close-{name}.jpg";
                                foreach (var (slot, view, azimuth, pitch) in palmUp
                                             ? new[] { (0, "palma", 25f * side, 55f) }
                                             : new[] { (1, "dorso", 25f * side, 55f), (2, "lado", 90f * side, 0f) })
                                {
                                    var margin = Shoot(sheet, slot, lens, azimuth, pitch, focus, null, _body.HandPoints(isRight));
                                    Edge(file, view, margin, HandMargin);
                                    Row(file, "closes", name, view, azimuth, pitch, lens, focus, applied, margin, joints);
                                }
                            }
                            End();
                        }

                        if (!render) continue;
                        Save(right, _stem + $"-close-mao-dir-{state}.jpg");
                        Save(left, _stem + $"-close-mao-esq-{state}.jpg");
                        UnityEngine.Object.Destroy(right);
                        UnityEngine.Object.Destroy(left);
                    }
                }

                Release();
                if (render) _pending--;
            }

            private IEnumerator Poses()
            {
                foreach (var pose in Suite)
                {
                    if (_gear && !pose.Gear) continue;
                    var render = WantsPose(pose.Name);
                    var p = Neutral();
                    pose.Shape(ref p);
                    Hold(p);
                    yield return Settle(HoldFrames);
                    yield return Pin();
                    if (!render) continue;

                    var joints = Measure(p);
                    var held = Measured(_rig);
                    var miss = Deviations(Requested(_rig, p), held);
                    if (miss.Length > 0) _deviations.Add($"{pose.Name} ({Kit}): {miss}");
                    // How much the leg lock changes what the animator gave: near zero means the lock only pins angles.
                    var knee = Mathf.Max(Mathf.Abs(held.KneeL - _legs.AnimatorKneeL), Mathf.Abs(held.KneeR - _legs.AnimatorKneeR));
                    var pelvis = Mathf.Abs(_rig.Hips.position.y - _floorY - _legs.AnimatorHipsY);
                    if (knee > _lockKnee.max) _lockKnee = (_lockKnee.count, knee, $"{pose.Name} {Kit}");
                    if (pelvis > _lockHips.max) _lockHips = (_lockHips.count, pelvis, $"{pose.Name} {Kit}");
                    _lockKnee.count++;
                    if (pose.Name == "neutra")
                    {
                        _report.AppendLine(Invariant($"neutra ({Kit}): o animador sozinho deixa os joelhos em {_legs.AnimatorKneeL:F1}/{_legs.AnimatorKneeR:F1} graus e o quadril a {_legs.AnimatorHipsY:F3} m; ") +
                                           Invariant($"com as pernas seguradas, {held.KneeL:F1}/{held.KneeR:F1} graus e {_rig.Hips.position.y - _floorY:F3} m"));
                    }

                    var focus = _home;
                    focus.y = _floorY + 1.05f;
                    Begin();
                    var sheet = Sheet(Full, 3);
                    var file = _stem + $"-pose-{pose.Name}{Suffix}.jpg";
                    var views = new[] { ("frente", 0f), ("perfil-dir", 90f), ("revela", pose.Third) };
                    for (var i = 0; i < views.Length; i++)
                    {
                        var margin = Shoot(sheet, i, Full, views[i].Item2, 0f, focus, null, _body.Whole());
                        Edge(file, views[i].Item1, margin, FigureMargin);
                        Row(file, "poses", pose.Name, views[i].Item1, views[i].Item2, 0f, Full, focus, pose.Applied, margin, joints);
                    }
                    Save(sheet, file);
                    if (pose.Detail != null && Details.TryGetValue(pose.Detail, out var detail))
                        Shoot(detail, _stem + $"-pose-{pose.Name}{Suffix}-detalhe.jpg", "poses", pose.Applied, joints, pose.Name);
                    End();
                    if (--_pending == 0) break;
                }

                Release();
            }

            /// <summary>
            /// Holds for a fixed number of frames, then reports a body still moving (relative to the root, over the
            /// last 3 frames): the count never adapts, so the run is the same frames whatever a pose does.
            /// </summary>
            private IEnumerator Settle(int frames)
            {
                for (var i = 0; i < frames; i++)
                {
                    yield return null;
                    if (i == frames - 4) Track(_rest);
                }

                Track(_now);
                var worst = 0f;
                for (var k = 0; k < _now.Length; k++) worst = Mathf.Max(worst, (_now[k] - _rest[k]).magnitude);
                if (worst > 0.0005f) _warnings.Add(Invariant($"quadro {Time.frameCount - _start}: o corpo ainda se movia {worst * 1000f:F2} mm em 3 quadros"));
            }

            private void Track(Vector3[] into)
            {
                var root = _motor.transform.position;
                var joints = new[] { _rig.Hips, _rig.Chest, _rig.Head, _rig.ElbowL, _rig.ElbowR, _rig.WristL, _rig.WristR, _rig.FingersL,
                    _rig.FingersR, _rig.KneeL, _rig.KneeR, _rig.AnkleL, _rig.AnkleR, _rig.ToesL, _rig.ToesR, _rig.Neck };
                for (var k = 0; k < into.Length; k++) into[k] = joints[k].position - root;
            }

            /// <summary>Holds the hour at 10 h, then waits for the end of the frame (pose final).</summary>
            private IEnumerator Frame()
            {
                Zeldexile.World.Atmosphere.AtmosphereController.Current?.Set(10f, WeatherKind.Clear);
                yield return null;
                yield return new WaitForEndOfFrame();
            }

            /// <summary>A final frame with the eyes open: a blink in progress is let through first.</summary>
            private IEnumerator Pin()
            {
                for (var i = 0; ; i++)
                {
                    yield return Frame();
                    if (Blink() < Open) yield break;
                    if (i < 40) continue;
                    _warnings.Add(Invariant($"quadro {Time.frameCount - _start}: os olhos nao abriram em 40 quadros"));
                    yield break;
                }
            }

            /// <summary>
            /// Waits for a blink and then half a second of open eyes: a double blink has passed too, and the next one
            /// is about 2 s away (HeroExpression's shortest gap).
            /// </summary>
            private IEnumerator AfterBlink()
            {
                for (var i = 0; i < 210 && Blink() < 0.01f; i++) yield return null;
                for (int i = 0, open = 0; i < 120 && open < 15; i++)
                {
                    yield return null;
                    open = Blink() < Open ? open + 1 : 0;
                }
            }

            /// <summary>The eyelids' weight the face drew this frame (0 open, 1 shut), from its property block.</summary>
            private float Blink()
            {
                if (_face == null) return 0f;
                _face.GetPropertyBlock(_block);
                return _block.GetVector(FaceId).x;
            }

            private bool PinIdle(float seconds)
            {
                if (IdleClock == null || IdleClock.FieldType != typeof(float)) return false;
                IdleClock.SetValue(_animator, seconds);
                return true;
            }

            /// <summary>Head turn against the chest (the idle's own stance twists the chest a little).</summary>
            private float HeadYaw()
            {
                var chest = _rig.Chest;
                var f = Vector3.ProjectOnPlane(_rig.Head.forward, chest.up);
                return Vector3.SignedAngle(Vector3.ProjectOnPlane(chest.forward, chest.up), f, chest.up);
            }

            private void Begin()
            {
                _sunRotation = _sun.transform.rotation;
                // The elevation of the 10 h sun, kept; only its bearing follows the lens.
                _sunPitch = Mathf.Asin(Mathf.Clamp(-(_sunRotation * Vector3.forward).y, -1f, 1f)) * Mathf.Rad2Deg;
                _sunDir = Shader.GetGlobalVector(SunDirId);
                // Cloud shadows drift over the stage (and the hero) with the wind: every shot is in full sun.
                _cloud = Shader.GetGlobalVector(CloudId);
                Shader.SetGlobalVector(CloudId, new Vector4(_cloud.x, _cloud.y, _cloud.z, 0f));
                _shadow = QualitySettings.shadowDistance;
                _active = RenderTexture.active;
                _panel.gameObject.SetActive(true);
            }

            private float _shadow;
            private Vector4 _sunDir, _cloud;
            private RenderTexture _active;

            private void End()
            {
                _sun.transform.rotation = _sunRotation;
                Shader.SetGlobalVector(SunDirId, _sunDir);
                Shader.SetGlobalVector(CloudId, _cloud);
                QualitySettings.shadowDistance = _shadow;
                RenderTexture.active = _active;
                _panel.gameObject.SetActive(false);
                foreach (var line in _lines) line.gameObject.SetActive(false);
                _plumb.gameObject.SetActive(false);
            }

            private void Shoot(Group group, string file, string set, string applied, string joints, string name = null)
            {
                var sheet = Sheet(group.Lens, group.Views.Length);
                for (var i = 0; i < group.Views.Length; i++)
                {
                    var view = group.Views[i];
                    var focus = (view.Focus ?? group.Focus)(_body);
                    var margin = Shoot(sheet, i, group.Lens, view.Azimuth, view.Pitch, focus, null, (view.Keep ?? group.Keep)?.Invoke(_body));
                    Edge(file, view.Name, margin, HandMargin);
                    Row(file, set, name != null ? name + "/" + group.Name : group.Name, view.Name, view.Azimuth, view.Pitch, group.Lens, focus, applied, margin, joints);
                }
                Save(sheet, file);
            }

            /// <summary>
            /// Renders one view into a slot of the sheet. The panel stands square to the lens behind the focus, its
            /// rules placed so each reads its height on the vertical plane of the focus; the sun turns with the lens.
            /// Returns how far the kept points stay inside the frame (fraction of the frame; negative is outside).
            /// </summary>
            private float Shoot(Texture2D sheet, int slot, Lens lens, float azimuth, float pitch, Vector3 focus, Vector3? plumb,
                IEnumerable<Vector3> keep)
            {
                var (position, rotation) = Aim(_lens, lens, _motor.transform.eulerAngles.y, azimuth, pitch, focus);
                var margin = keep != null ? Margin(_lens, keep) : float.NaN;

                var forward = rotation * Vector3.forward;
                var up = rotation * Vector3.up;
                var depth = Vector3.Dot(focus - position, forward) + Behind;
                var center = position + forward * depth;
                var tall = 2f * depth * Mathf.Tan(lens.Fov * 0.5f * Mathf.Deg2Rad);
                var wide = tall * lens.Width / lens.Pixels;
                _panel.SetPositionAndRotation(center, rotation);
                _panel.localScale = new Vector3(wide * 1.3f, tall * 1.3f, 1f);
                var pixel = tall / lens.Pixels;
                for (var k = 0; k < _lines.Count; k++)
                {
                    var line = _lines[k];
                    var mark = new Vector3(focus.x, _floorY + k * 0.25f, focus.z);
                    var ray = mark - position;
                    var along = Vector3.Dot(ray, forward);
                    var shown = along > 0.01f;
                    if (shown)
                    {
                        var hit = position + ray * (depth / along);
                        var height = Vector3.Dot(hit - center, up);
                        shown = Mathf.Abs(height) < tall * 0.62f;
                        line.SetPositionAndRotation(center + up * height - forward * 0.004f, rotation);
                        line.localScale = new Vector3(wide * 1.3f, pixel * (k == 7 ? 3.2f : 1.5f), 1f);
                    }
                    line.gameObject.SetActive(shown);
                }

                _plumb.gameObject.SetActive(plumb.HasValue);
                if (plumb.HasValue)
                {
                    // Pitch 0 keeps world verticals vertical: any point on the lens ray through the ankle lies on its column.
                    var flat = plumb.Value - position;
                    flat.y = 0f;
                    var reach = flat.magnitude;
                    var dir = flat / reach;
                    var at = position + dir * (reach - 1f);
                    at.y = _floorY + 1.0f;
                    var size = 2f * (reach - 1f) * Mathf.Tan(lens.Fov * 0.5f * Mathf.Deg2Rad) / lens.Pixels;
                    _plumb.SetPositionAndRotation(at, Quaternion.LookRotation(dir, Vector3.up));
                    _plumb.localScale = new Vector3(size * 1.6f, 2.1f, 1f);
                }

                _sun.transform.rotation = Quaternion.Euler(_sunPitch, rotation.eulerAngles.y + LightTurn, 0f);
                var toSun = -(_sun.transform.forward);
                Shader.SetGlobalVector(SunDirId, new Vector4(toSun.x, toSun.y, toSun.z, _sunDir.w));
                QualitySettings.shadowDistance = lens.Distance + 8f;
                // The post stack's dithering steps its noise on every render: a fresh one per shot keeps each image
                // independent of the shots before it, so a subset writes the same bytes as the full run.
                if (_dither != null) _dither.SetValue(_post, Activator.CreateInstance(_dither.FieldType, true));
                var target = Target(lens.Width, lens.Pixels);
                _lens.targetTexture = target;
                _lens.Render();
                RenderTexture.active = target;
                sheet.ReadPixels(new Rect(0, 0, lens.Width, lens.Pixels), slot * (lens.Width + Gap), 0);
                _lens.targetTexture = null;
                return margin;
            }

            private void Edge(string file, string view, float margin, float wanted)
            {
                var name = Path.GetFileNameWithoutExtension(file);
                var kind = name.Contains("-giro-") ? "giro" : name.Contains("-close-mao-") ? "maos" : name.Contains("-close-") ? "closes"
                    : name.EndsWith("-detalhe", StringComparison.Ordinal) ? "detalhes de pose" : "poses";
                if (float.IsNaN(margin))
                {
                    _unchecked.Add(name + " (" + view + ")");
                    return;
                }

                var seen = _edges.TryGetValue(kind, out var e) ? e : (count: 0, min: float.MaxValue, where: "");
                _edges[kind] = margin < seen.min ? (seen.count + 1, margin, name + " (" + view + ")") : (seen.count + 1, seen.min, seen.where);
                if (margin >= wanted) return;
                _warnings.Add(Invariant($"{Path.GetFileName(file)} ({view}): regiao a {margin:F3} do quadro da borda (minimo {wanted:F3})"));
            }

            private (int count, float max, string where) _lockKnee = (0, -1f, ""), _lockHips = (0, -1f, "");
            private readonly SortedDictionary<string, (int count, float min, string where)> _edges =
                new SortedDictionary<string, (int, float, string)>(StringComparer.Ordinal);
            private readonly List<string> _unchecked = new List<string>();

            private RenderTexture Target(int width, int height)
            {
                var key = ((long)width << 32) | (uint)height;
                if (!_targets.TryGetValue(key, out var target))
                    _targets[key] = target = new RenderTexture(width, height, 24) { name = "Bancada " + width + "x" + height };
                return target;
            }

            private Texture2D Sheet(Lens lens, int count)
            {
                var key = ((long)lens.Width << 40) | ((long)lens.Pixels << 8) | (uint)count;
                if (!_sheets.TryGetValue(key, out var sheet)) _sheets[key] = sheet = Blank(lens, count);
                return sheet;
            }

            /// <summary>Views side by side, split by a dark gap.</summary>
            private static Texture2D Blank(Lens lens, int count)
            {
                var sheet = new Texture2D(count * lens.Width + (count - 1) * Gap, lens.Pixels, TextureFormat.RGB24, false);
                var dark = new Color32[sheet.width * sheet.height];
                for (var i = 0; i < dark.Length; i++) dark[i] = new Color32(24, 24, 24, 255);
                sheet.SetPixels32(dark);
                return sheet;
            }

            private void Save(Texture2D sheet, string file)
            {
                File.WriteAllBytes(file, sheet.EncodeToJPG(92));
                _images++;
            }

            private static string Header() =>
                "arquivo,conjunto,nome,vista,equipamento,azimute,pitch,distancia_m,fov,foco_x,foco_y,foco_z,quadro,aplicado,margem,pernas,piscar," +
                "quadrilY,joelhoE,joelhoD,cotoveloE,cotoveloD,punhoFlexE,punhoFlexD,punhoDesvE,punhoDesvD,tornozeloE,tornozeloD,dedosPeE,dedosPeD,dedosMaoE,dedosMaoD," +
                "torcaoAntebracoE,torcaoAntebracoD,torcaoUmeroE,torcaoUmeroD,elevBracoE,elevBracoD,coxaFlexE,coxaFlexD,coxaAbdE,coxaAbdD," +
                "rotCoxaE,rotCoxaD,troncoFlex,troncoLat,troncoTorcao,pescocoGiro,solaE,solaD,deriva,joelhoAnimE,joelhoAnimD,quadrilAnimY,desvios";

            private void Row(string file, string set, string name, string view, float azimuth, float pitch, Lens lens, Vector3 focus,
                string applied, float margin, string joints)
            {
                var edge = float.IsNaN(margin) ? "" : margin.ToString("F3", CultureInfo.InvariantCulture);
                var line = Invariant($"{Path.GetFileName(file)},{set},{name},{view},{Kit},{azimuth:F0},{pitch:F0},{lens.Distance:F2},{lens.Fov:F2},") +
                           Invariant($"{focus.x - _home.x:F3},{focus.y - _floorY:F3},{focus.z - _home.z:F3},{Time.frameCount - _start},\"{applied}\",{edge},{joints}");
                File.AppendAllText(_csv, line + "\n");
            }

            /// <summary>Requested against measured, beyond 5 degrees: "joelhoD 25.7 (pedido 3.2)".</summary>
            private static string Deviations(LimbAngles want, LimbAngles got)
            {
                var sb = new StringBuilder();
                foreach (var (label, asked, read) in new[]
                         {
                             ("joelhoE", want.KneeL, got.KneeL), ("joelhoD", want.KneeR, got.KneeR),
                             ("cotoveloE", want.ElbowL, got.ElbowL), ("cotoveloD", want.ElbowR, got.ElbowR),
                             ("coxaFlexE", want.ThighFlexL, got.ThighFlexL), ("coxaFlexD", want.ThighFlexR, got.ThighFlexR),
                             ("coxaAbdE", want.ThighAbdL, got.ThighAbdL), ("coxaAbdD", want.ThighAbdR, got.ThighAbdR),
                             ("rotCoxaE", want.ThighTurnL, got.ThighTurnL), ("rotCoxaD", want.ThighTurnR, got.ThighTurnR),
                             ("punhoFlexE", want.WristFlexL, got.WristFlexL), ("punhoFlexD", want.WristFlexR, got.WristFlexR),
                             ("punhoDesvE", want.WristDevL, got.WristDevL), ("punhoDesvD", want.WristDevR, got.WristDevR)
                         })
                {
                    if (Mathf.Abs(Mathf.DeltaAngle(asked, read)) <= 5f) continue;
                    if (sb.Length > 0) sb.Append("; ");
                    sb.Append(Invariant($"{label} {read:F1} (pedido {asked:F1})"));
                }
                return sb.ToString();
            }

            /// <summary>
            /// Angles measured on the final joints (not the requested ones): hinges between segments, twists about the
            /// bone's own axis, and the lowest heel, ball or toe contact of each boot above the floor. With a requested
            /// pose, the last column lists what strays more than 5 degrees from it.
            /// </summary>
            private string Measure(Pose? requested)
            {
                float Raise(Transform arm, Transform elbow) => Vector3.Angle(elbow.position - arm.position, -_rig.Chest.up);
                float Sole(Transform ankle, Transform toes)
                {
                    var low = float.MaxValue;
                    foreach (var (bone, local) in _rig.Contacts)
                        if (bone == ankle || bone == toes) low = Mathf.Min(low, bone.TransformPoint(local).y - _floorY);
                    return low == float.MaxValue ? float.NaN : low;
                }
                var hips = _rig.Hips;
                var chestUp = _rig.Chest.up;
                var flex = Mathf.Atan2(Vector3.Dot(chestUp, hips.forward), Vector3.Dot(chestUp, hips.up)) * Mathf.Rad2Deg;
                var lean = Mathf.Atan2(Vector3.Dot(chestUp, hips.right), Vector3.Dot(chestUp, hips.up)) * Mathf.Rad2Deg;
                var twist = Vector3.SignedAngle(Vector3.ProjectOnPlane(hips.forward, hips.up), Vector3.ProjectOnPlane(_rig.Chest.forward, hips.up), hips.up);
                var neck = Vector3.SignedAngle(Vector3.ProjectOnPlane(_rig.Chest.forward, _rig.Chest.up), Vector3.ProjectOnPlane(_rig.Head.forward, _rig.Chest.up), _rig.Chest.up);
                var drift = _motor.transform.position - _home;
                drift.y = 0f;
                // Each failure is reported once, at the first frame it shows.
                void Problem(bool bad, string text)
                {
                    if (!bad || _errors.Exists(e => e.EndsWith(text, StringComparison.Ordinal))) return;
                    _errors.Add(Invariant($"quadro {Time.frameCount - _start}: ") + text);
                }
                Problem(drift.magnitude > 0.01f, "o heroi saiu do lugar (mais de 1 cm)");
                Problem(!_motor.IsGrounded, "o heroi nao esta apoiado no piso");
                Problem(_hurt > 0, "o heroi levou dano");
                var m = Measured(_rig);
                var soleL = Sole(_rig.AnkleL, _rig.ToesL);
                var soleR = Sole(_rig.AnkleR, _rig.ToesR);
                var miss = requested.HasValue ? Deviations(Requested(_rig, requested.Value), m) : "";
                return Invariant($"{(_legs.Held.HasValue ? "bancada" : "animador")},{Blink():F3},") +
                       Invariant($"{hips.position.y - _floorY:F4},{m.KneeL:F1},{m.KneeR:F1},{m.ElbowL:F1},{m.ElbowR:F1},") +
                       Invariant($"{m.WristFlexL:F1},{m.WristFlexR:F1},{m.WristDevL:F1},{m.WristDevR:F1},") +
                       Invariant($"{Twist(_rig.AnkleL.localRotation, Vector3.right):F1},{Twist(_rig.AnkleR.localRotation, Vector3.right):F1},") +
                       Invariant($"{Twist(_rig.ToesL.localRotation, Vector3.right):F1},{Twist(_rig.ToesR.localRotation, Vector3.right):F1},") +
                       Invariant($"{Twist(_rig.FingersL.localRotation, Vector3.right):F1},{Twist(_rig.FingersR.localRotation, Vector3.right):F1},") +
                       Invariant($"{Twist(_rig.ElbowL.localRotation, Vector3.up):F1},{Twist(_rig.ElbowR.localRotation, Vector3.up):F1},") +
                       Invariant($"{Twist(_rig.ArmL.localRotation, Vector3.up):F1},{Twist(_rig.ArmR.localRotation, Vector3.up):F1},") +
                       Invariant($"{Raise(_rig.ArmL, _rig.ElbowL):F1},{Raise(_rig.ArmR, _rig.ElbowR):F1},") +
                       Invariant($"{m.ThighFlexL:F1},{m.ThighFlexR:F1},{m.ThighAbdL:F1},{m.ThighAbdR:F1},{m.ThighTurnL:F1},{m.ThighTurnR:F1},") +
                       Invariant($"{flex:F1},{lean:F1},{twist:F1},{neck:F1},{soleL:F4},{soleR:F4},{drift.magnitude:F4},") +
                       Invariant($"{_legs.AnimatorKneeL:F1},{_legs.AnimatorKneeR:F1},{_legs.AnimatorHipsY:F4},\"{miss}\"");
            }

            private void Finish()
            {
                _report.AppendLine(Invariant($"imagens: {_images}; quadros da bancada: {Time.frameCount - _start}; tempo de jogo {Time.time:F1} s"));
                foreach (var pair in _edges)
                    _report.AppendLine(Invariant($"bordas ({pair.Key}): {pair.Value.count} vistas verificadas, menor margem {pair.Value.min:F3} em {pair.Value.where}"));
                if (_unchecked.Count > 0) _report.AppendLine("vistas sem verificacao de borda: " + string.Join(", ", _unchecked));
                if (_lockKnee.count > 0)
                    _report.AppendLine(Invariant($"trava das pernas: em {_lockKnee.count} poses, a maior diferenca entre o joelho do animador e o segurado foi {_lockKnee.max:F1} graus ({_lockKnee.where}); ") +
                                       Invariant($"pelve {_lockHips.max * 1000f:F1} mm ({_lockHips.where})"));
                _report.AppendLine("convencoes do CSV: punhoFlex + flexao, - extensao; punhoDesv + ulnar, - radial; coxaAbd + abducao; rotCoxa e o giro em Y local (+ externa no direito, + interna no esquerdo)");
                if (_deviations.Count == 0) _report.AppendLine("desvios entre pedido e medido acima de 5 graus: nenhum");
                foreach (var d in _deviations) _report.AppendLine("desvio: " + d);
                foreach (var w in _warnings) _report.AppendLine("aviso: " + w);
                foreach (var e in _errors) _report.AppendLine("ERRO: " + e);
                try
                {
                    File.WriteAllText(_stem + "-corpo-resumo.txt", _report.ToString());
                }
                catch (Exception e)
                {
                    Debug.LogError("Body bench: " + e.Message);
                }

                var text = "Body bench: " + _report.ToString().Replace('\n', ' ');
                if (_errors.Count > 0) Debug.LogError(text);
                else Debug.Log(text);
                Pilot.ScriptedMove = null;
                Time.captureFramerate = 0;
                Application.Quit(_errors.Count == 0 && _images > 0 ? 0 : 1);
            }

            private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
        }
    }
}
