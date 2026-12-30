using System.Collections.Generic;
using UnityEngine;
using Zeldexile.World;

namespace Zeldexile.Characters
{
    /// <summary>
    /// A skinned model with a Mixamo skeleton (the Meshy hero) driven by the procedural <see cref="CharacterAnimator"/>.
    /// The rig gets the usual identity-rest joints at the bone positions; <see cref="SkinnedRigDriver"/> copies each
    /// joint's rotation onto its bone every frame, so every pose (walk, run, swings, climb, glide...) works unchanged.
    /// </summary>
    public static class SkinnedHero
    {
        /// <summary>Height of the hero from sole to top of the hair, in meters (the controller is 1.8 m).</summary>
        public const float TargetHeight = 1.75f;

        /// <summary>Rig joint and the bone it drives, by its canonical (Mixamo) name; see <see cref="CanonicalBones"/>.</summary>
        private static readonly (string joint, string bone)[] Map =
        {
            ("Quadril", "Hips"), ("Tronco", "Spine"), ("Tórax", "Spine2"), ("Pescoço", "Neck"), ("Cabeça", "Head"),
            ("Clavícula E", "LeftShoulder"), ("Braço E", "LeftArm"), ("Cotovelo E", "LeftForeArm"), ("Pulso E", "LeftHand"),
            ("Clavícula D", "RightShoulder"), ("Braço D", "RightArm"), ("Cotovelo D", "RightForeArm"), ("Pulso D", "RightHand"),
            ("Perna E", "LeftUpLeg"), ("Joelho E", "LeftLeg"), ("Tornozelo E", "LeftFoot"), ("Ponta do pé E", "LeftToeBase"),
            ("Perna D", "RightUpLeg"), ("Joelho D", "RightLeg"), ("Tornozelo D", "RightFoot"), ("Ponta do pé D", "RightToeBase"),
        };

        public static CharacterRig Build(Transform parent, RigStyle style)
        {
            // The heroes are authored for the game (size, stance, bind pose, clothes as separate meshes): none of the
            // repairs below apply to them.
            var hero = HeroModel.Of(style.SkinnedModel);
            if (hero != null) return KayaBody.Build(hero, parent, style);
            var prefab = ModelLibrary.Load("Skinned/" + style.SkinnedModel);
            if (prefab == null)
            {
                Debug.LogError("Exzel: não achei o modelo Models/Skinned/" + style.SkinnedModel + ".");
                return null;
            }

            var root = new GameObject("Visual");
            root.transform.SetParent(parent, false);
            root.transform.localScale = Vector3.one * style.Scale;
            // The model comes in 1.6 cm tall and is rebuilt from its bind matrices partly in world space: far from
            // the world's origin float precision bends its smallest bones (built 600 m up, the finger joints came out
            // up to 3 mm off), so the fitted hands depended on where the hero was built. It is fitted at the origin
            // and then put back in place.
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var model = Object.Instantiate(prefab, root.transform, false);
            model.name = prefab.name;
            foreach (var animator in model.GetComponentsInChildren<Animator>(true)) Object.Destroy(animator);

            var bones = CanonicalBones(model.transform);
            // The skeleton as imported (rest pose, before it is straightened below), for the bone-for-bone clips.
            var skeleton = HeroSkeleton.Read(model.transform, "Models/Skinned/" + style.SkinnedModel + "_repouso");

            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (skins.Length == 0 || !bones.ContainsKey("Hips") || !bones.ContainsKey("LeftArm") || !bones.ContainsKey("Head"))
            {
                Debug.LogError("Exzel: o modelo Models/Skinned/" + style.SkinnedModel + " não tem malha com pele ou faltam os ossos Hips, LeftArm ou Head.");
                Object.Destroy(root);
                return null;
            }

            // Bind pose (repaired), then face +Z (the character's left on -X), straighten the skeleton into a standing
            // rest pose, and stand the soles on y = 0 at the target height with the hips over the origin.
            var names = new Dictionary<Transform, string>();
            foreach (var pair in bones) names[pair.Value] = pair.Key;
            foreach (var skin in skins)
            {
                RepairBindposes(skin, names);
                ToBindPose(skin);
            }

            var r = root.transform;
            Vector3 P(string bone) => r.InverseTransformPoint(bones[bone].position);
            var feet = bones.ContainsKey("LeftFoot") && bones.ContainsKey("RightFoot") ? (P("LeftFoot") + P("RightFoot")) * 0.5f : P("Hips");
            var up = P("Head") - feet;
            var right = Vector3.ProjectOnPlane(bones.ContainsKey("RightUpLeg") && bones.ContainsKey("LeftUpLeg")
                ? P("RightUpLeg") - P("LeftUpLeg") : P("RightArm") - P("LeftArm"), up);
            var frame = Quaternion.LookRotation(Vector3.Cross(right, up), up);
            model.transform.localRotation = Quaternion.Inverse(frame) * model.transform.localRotation;
            StandUp(bones, r);

            var (low, high) = VerticalExtent(bones, r);
            model.transform.localScale *= TargetHeight / Mathf.Max(0.01f, high - low);
            (low, _) = VerticalExtent(bones, r);
            var hips = P("Hips");
            model.transform.localPosition -= new Vector3(hips.x, low, hips.z);

            var strideScale = style.SkinnedModel == "heroi_meshy" ? HeroAnatomy.Fit(r, bones, skins, skeleton) : 1f;
            // Finger bend axes come from each hand's own shape, so they are read once the joints are in place.
            var hands = new List<(string side, List<FingerChain> fingers)>();
            foreach (var side in new[] { "Left", "Right" }) hands.Add((side, FingerChains(bones, side)));
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            var material = TexturedMaterial(style.SkinnedModel);
            foreach (var skin in skins)
            {
                var materials = skin.sharedMaterials;
                for (var i = 0; i < materials.Length; i++) materials[i] = material;
                skin.sharedMaterials = materials;
                skin.updateWhenOffscreen = true;
            }

            var rig = root.AddComponent<CharacterRig>();
            rig.StrideScale = strideScale;
            var driver = root.AddComponent<SkinnedRigDriver>();
            BuildJoints(rig, driver, bones, r);
            BuildHands(rig, driver, hands);

            rig.Wing = WindGlider.Build(r);
            rig.Glider = rig.Wing.transform;
            BorrowGear(rig, style);
            if (style.SkinnedModel == "heroi_meshy")
            {
                HeroSatchel.Attach(rig);
                foreach (var skin in skins)
                {
                    HeroExpression.Fit(rig, skin);
                    HeroLocks.Fit(rig, skin);
                    HeroInk.Bake(skin);
                }
            }
            rig.HipsHeight = rig.Hips.localPosition.y;
            rig.FindContacts(0f);
            LoadClips(root, rig, style, skeleton, driver);
            return rig;
        }

        /// <summary>The rig's identity-rest joints at the bone positions, each driving its bone (see <see cref="Map"/>).</summary>
        internal static void BuildJoints(CharacterRig rig, SkinnedRigDriver driver, Dictionary<string, Transform> bones, Transform r)
        {
            if (bones.TryGetValue("Spine1", out var midSpine)) driver.SetIntermediateSpine(midSpine);
            Transform Joint(string name, Transform jointParent)
            {
                var index = System.Array.FindIndex(Map, m => m.joint == name);
                if (jointParent == null || index < 0 || !bones.TryGetValue(Map[index].bone, out var bone)) return null;
                var joint = new GameObject(name).transform;
                joint.SetParent(jointParent, false);
                joint.position = bone.position;
                joint.localRotation = Quaternion.identity;
                driver.Add(joint, bone);
                return joint;
            }

            rig.Hips = Joint("Quadril", r);
            rig.Torso = Joint("Tronco", rig.Hips);
            rig.Chest = Joint("Tórax", rig.Torso);
            var upper = rig.Chest != null ? rig.Chest : rig.Torso;
            rig.Neck = Joint("Pescoço", upper);
            rig.Head = Joint("Cabeça", rig.Neck != null ? rig.Neck : upper);
            rig.ClavicleL = Joint("Clavícula E", upper);
            rig.ClavicleR = Joint("Clavícula D", upper);
            rig.ArmL = Joint("Braço E", rig.ClavicleL != null ? rig.ClavicleL : upper);
            rig.ArmR = Joint("Braço D", rig.ClavicleR != null ? rig.ClavicleR : upper);
            rig.ElbowL = Joint("Cotovelo E", rig.ArmL);
            rig.ElbowR = Joint("Cotovelo D", rig.ArmR);
            rig.WristL = Joint("Pulso E", rig.ElbowL);
            rig.WristR = Joint("Pulso D", rig.ElbowR);
            rig.LegL = Joint("Perna E", rig.Hips);
            rig.LegR = Joint("Perna D", rig.Hips);
            rig.KneeL = Joint("Joelho E", rig.LegL);
            rig.KneeR = Joint("Joelho D", rig.LegR);
            rig.AnkleL = Joint("Tornozelo E", rig.KneeL);
            rig.AnkleR = Joint("Tornozelo D", rig.KneeR);
            rig.ToesL = Joint("Ponta do pé E", rig.AnkleL);
            rig.ToesR = Joint("Ponta do pé D", rig.AnkleR);
        }

        /// <summary>One "Dedos" joint a hand: the animator's finger pose folds every finger of it.</summary>
        internal static void BuildHands(CharacterRig rig, SkinnedRigDriver driver, List<(string side, List<FingerChain> fingers)> hands)
        {
            foreach (var (side, fingers) in hands)
            {
                if (fingers.Count == 0) continue;
                var wrist = side == "Left" ? rig.WristL : rig.WristR;
                if (wrist == null) continue;
                var curl = new GameObject(side == "Left" ? "Dedos E" : "Dedos D").transform;
                curl.SetParent(wrist, false);
                if (side == "Left") rig.FingersL = curl;
                else rig.FingersR = curl;
                driver.AddHand(curl, fingers);
            }
        }

        /// <summary>The captured clips: the ones turned into poses and, with a skeleton, the bone-for-bone ones.</summary>
        internal static void LoadClips(GameObject root, CharacterRig rig, RigStyle style, HeroSkeleton skeleton, SkinnedRigDriver driver)
        {
            rig.Idle = MotionClip.Load(style.IdleClip);
            rig.Walk = MotionClip.Load(style.WalkClip);
            rig.Run = MotionClip.Load(style.RunClip);
            rig.Slash = MotionClip.Load(style.SlashClip, 0.35f);
            rig.StartWalk = MotionClip.Load(style.StartWalkClip);
            rig.StopWalk = MotionClip.Load(style.StopWalkClip);
            rig.TurnLeft = MotionClip.Load(style.TurnLeftClip);
            rig.TurnAround = MotionClip.Load(style.TurnAroundClip);
            rig.CrouchWalk = MotionClip.Load(style.CrouchWalkClip);
            rig.Jump = MotionClip.Load(style.JumpClip);
            rig.RunningJump = MotionClip.Load(style.RunningJumpClip);
            rig.Vault = MotionClip.Load(style.VaultClip);
            rig.Kick = MotionClip.Load(style.KickClip, kick: true);
            rig.Climb = MotionClip.Load(style.ClimbClip);
            if (skeleton == null) return;
            var direct = root.AddComponent<DirectLayer>();
            direct.Skeleton = skeleton;
            direct.Driver = driver;
            direct.Body = rig;
            rig.Direct = direct;
            rig.Sprint = direct.Load(style.SprintClip);
            if (rig.Sprint != null) direct.Run = new Gait(rig.Sprint, true, 0.35f);
            var jog = direct.Load(style.JogClip);
            if (jog != null)
            {
                // Where the capture closes its loop the left foot stops in mid air for a frame.
                jog.Mend(1f / 30f, 4f / 30f, "LeftUpLeg", "LeftLeg", "LeftFoot", "LeftToe");
                direct.Jog = new Gait(jog, true, 0.62f);
            }

            var walk = rig.Bearing.WalkClip != null ? direct.Load(rig.Bearing.WalkClip) : null;
            // Her catwalk was recorded in high heels: in flat shoes she walked on her toes.
            walk?.FlatSoles();
            if (walk != null) direct.Walk = new Gait(walk, false, 0.62f);
            var stand = rig.Bearing.StandClip != null ? direct.Load(rig.Bearing.StandClip) : null;
            stand?.FlatSoles();
            if (stand != null) direct.Stand = new Gait(stand, false, 0f);
            if (direct.Walk != null && direct.Stand != null) direct.Steps = StepSet.Load(direct, rig.Bearing.Steps);
            direct.HangArms();
            rig.BasicAttack1 = direct.Load(style.BasicAttack1Clip, ClipCut.HighCut);
            rig.BasicAttack2 = direct.Load(style.BasicAttack2Clip, ClipCut.Spin);
            rig.BasicAttack3 = direct.Load(style.BasicAttack3Clip, ClipCut.LowSpin);
            rig.LeapAttack = direct.Load(style.LeapAttackClip, ClipCut.Leap);
            rig.HeavyAttack = direct.Load(style.SlashClip, ClipCut.Heavy);
            rig.DrawSword = direct.Load(style.DrawSwordClip);
            rig.SheatheSword = direct.Load(style.SheatheSwordClip);
            rig.StaffCast = direct.Load(style.StaffCastClip);
            if (rig.StaffCast == null) return;
            rig.StaffWay = StaffLine.Load(style.StaffCastClip);
            rig.StaffCast.PlacesFeet = true;
        }

        /// <summary>The bone names the rest of this class uses (Mixamo's), each with the spellings other exports use.</summary>
        private static readonly string[][] BoneNames =
        {
            new[] { "Hips" }, new[] { "Neck" }, new[] { "Head" }, new[] { "HeadTop_End", "head_end", "HeadEnd" },
            new[] { "LeftShoulder" }, new[] { "LeftArm" }, new[] { "LeftForeArm" }, new[] { "LeftHand" },
            new[] { "RightShoulder" }, new[] { "RightArm" }, new[] { "RightForeArm" }, new[] { "RightHand" },
            new[] { "LeftUpLeg" }, new[] { "LeftLeg" }, new[] { "LeftFoot" }, new[] { "LeftToeBase" }, new[] { "LeftToe_End" },
            new[] { "RightUpLeg" }, new[] { "RightLeg" }, new[] { "RightFoot" }, new[] { "RightToeBase" }, new[] { "RightToe_End" },
        };

        /// <summary>Mixamo's finger bones: thumb to pinky, phalanges 1 to 3 (4 is the tip end).</summary>
        internal static readonly string[] Fingers = { "Thumb", "Index", "Middle", "Ring", "Pinky" };

        /// <summary>
        /// The phalanges of one finger, each with the axis (in its own local space) about which it folds toward the
        /// palm, and its rest rotation.
        /// </summary>
        internal sealed class FingerChain
        {
            public Transform[] Bones;
            public Vector3[] Axes;
            public Quaternion[] Rest;
            public bool Thumb;
            public float RelaxedCurl;
            /// <summary>
            /// The share of a full fist's fold at which this finger's pad meets the palm (see HeroHands): the driver
            /// eases the fold to a stop there instead of scaling every fold by it. For the thumb, its fold in a full
            /// fist over 95: it follows 0.45 of the hand's fold while the hand is open and reaches this as it closes.
            /// </summary>
            public float Fist = 1f;
            /// <summary>
            /// The hero's thumb (see HeroHands): each bone's turn in a closed fist about its own axis, and the share of
            /// that pose it takes at each 5 degrees of the hand's fold, never less as the hand closes.
            /// </summary>
            public float[] Angles, Progress;
            /// <summary>The finger's own share of its fold at each joint (see HeroHands.Shares), or null for the driver's.</summary>
            public float[] Share;
            /// <summary>
            /// Kaya's fingers: each bone's turn from rest at every <see cref="KeyStep"/> degrees of the hand's fold, from
            /// 0 on (Tools/Kaya/kaya_punho.py finds them on the sculpted hand, where no finger may enter another or the
            /// palm). When given, nothing else above is used.
            /// </summary>
            public Quaternion[][] Keys;
            public float KeyStep = 5f;

            /// <summary>A bone's turn at this fold; below 0 (fingers stretched back) it goes on the way it came.</summary>
            public Quaternion KeyAt(int bone, float fold)
            {
                var keys = Keys[bone];
                var x = fold / KeyStep;
                var i = Mathf.Clamp((int)x, 0, keys.Length - 2);
                return Quaternion.SlerpUnclamped(keys[i], keys[i + 1], Mathf.Min(x - i, 1f));
            }
        }

        /// <summary>A relaxed hand curls more towards the little finger, in degrees added at a light fold.</summary>
        internal static float RelaxedCurlOf(string finger) => finger == "Index" ? -5f : finger == "Ring" ? 4f : finger == "Pinky" ? 8f : 0f;

        /// <summary>
        /// One hand's fingers. The palm is read from the hand itself, so any pose of the arms will do: the Meshy bind
        /// is an A-pose with the palms turned in, where "down" is far from the palm. Each finger folds all its
        /// phalanges about one axis, the normal of the plane that holds the finger and the palm normal, so the
        /// fingertip stays in that plane; the thumb folds across the palm toward the little finger's knuckle, or as
        /// HeroHands found for the hero.
        /// </summary>
        internal static List<FingerChain> FingerChains(Dictionary<string, Transform> bones, string side)
        {
            var chains = new List<FingerChain>();
            if (!bones.TryGetValue(side + "Hand", out var hand) || !bones.TryGetValue(side + "HandIndex1", out var index) ||
                !bones.TryGetValue(side + "HandPinky1", out var little))
                return chains;
            // Left and right hands are mirror images, so the knuckle line turns the opposite way about the palm.
            var palm = Vector3.Cross(index.position - hand.position, little.position - hand.position).normalized;
            if (side == "Right") palm = -palm;
            foreach (var finger in Fingers)
            {
                var chain = new List<Transform>();
                for (var i = 1; i <= 3; i++)
                    if (bones.TryGetValue(side + "Hand" + finger + i, out var b)) chain.Add(b);
                if (chain.Count < 2) continue;
                bones.TryGetValue(side + "Hand" + finger + "4", out var tip);
                var end = tip != null ? tip.position : 2f * chain[^1].position - chain[^2].position;
                Vector3 along, toward;
                if (finger == "Thumb")
                {
                    along = end - chain[0].position;
                    var width = Vector3.Distance(index.position, little.position);
                    toward = little.position + palm * (0.4f * width) - chain[0].position;
                }
                else
                {
                    // From the middle joint, which the knuckle's placement does not tilt.
                    along = Vector3.ProjectOnPlane(end - chain[1].position, palm);
                    toward = palm;
                }

                var axis = Vector3.Cross(along, finger == "Thumb" ? toward : palm).normalized;
                if (Vector3.Dot(Quaternion.AngleAxis(30f, axis) * along, toward) < Vector3.Dot(along, toward)) axis = -axis;
                // The hero's thumb turns toward the backs of the curled index and middle fingers, as far as they
                // leave it room (see HeroHands).
                float[] share = null;
                var fist = finger == "Thumb" ? 0.45f : HeroHands.TakeFist(chain[0], out share);
                float[] angles = null, progress = null;
                Vector3[] turns = null;
                if (finger == "Thumb" && HeroHands.TakeThumb(chain[0], out turns, out angles, out progress) && turns.Length < chain.Count)
                    turns = null;
                var axes = new Vector3[chain.Count];
                var rest = new Quaternion[chain.Count];
                for (var i = 0; i < chain.Count; i++)
                {
                    axes[i] = Quaternion.Inverse(chain[i].rotation) * (turns != null ? turns[i] : axis);
                    rest[i] = chain[i].localRotation;
                }

                // A relaxed hand curls more towards the little finger. The
                // progression disappears at full extension and on a tight grip.
                float ease = RelaxedCurlOf(finger);
                chains.Add(new FingerChain
                {
                    Bones = chain.ToArray(), Axes = axes, Rest = rest, Thumb = finger == "Thumb", RelaxedCurl = ease,
                    Fist = fist, Angles = turns != null ? angles : null, Progress = turns != null ? progress : null, Share = share
                });
            }

            return chains;
        }

        /// <summary>
        /// The model's bones under Mixamo's names, whatever the export called them: no "mixamorig:" prefix, any
        /// letter case. The spine is named by position, not by name: Meshy's own rig counts it top-down (Spine02,
        /// Spine01, Spine under the neck) where Mixamo counts bottom-up. The bone above the hips becomes "Spine",
        /// the one carrying the neck and shoulders "Spine2", one in between "Spine1".
        /// </summary>
        internal static Dictionary<string, Transform> CanonicalBones(Transform model)
        {
            var raw = new Dictionary<string, Transform>(System.StringComparer.OrdinalIgnoreCase);
            var names = new List<string[]>(BoneNames);
            foreach (var side in new[] { "Left", "Right" })
                foreach (var finger in Fingers)
                    for (var i = 1; i <= 4; i++)
                        names.Add(new[] { side + "Hand" + finger + i });
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                var colon = t.name.LastIndexOf(':');
                var bare = colon < 0 ? t.name : t.name.Substring(colon + 1);
                if (!raw.ContainsKey(bare)) raw[bare] = t;
            }

            var bones = new Dictionary<string, Transform>();
            foreach (var spellings in names)
                foreach (var spelling in spellings)
                    if (raw.TryGetValue(spelling, out var t))
                    {
                        bones[spellings[0]] = t;
                        break;
                    }

            if (bones.TryGetValue("Hips", out var hips) && bones.TryGetValue("Neck", out var neck))
            {
                var chain = new List<Transform>();
                for (var t = neck.parent; t != null && t != hips; t = t.parent) chain.Insert(0, t);
                if (chain.Count > 0 && chain[0].parent == hips)
                {
                    bones["Spine"] = chain[0];
                    if (chain.Count > 1) bones["Spine2"] = chain[chain.Count - 1];
                    if (chain.Count > 2) bones["Spine1"] = chain[1];
                }
            }

            return bones;
        }

        /// <summary>Bone segments used to fit the skeleton onto the mesh: each one against the vertices it moves most.</summary>
        private static readonly (string bone, string child)[] FitSegments =
        {
            ("Hips", "Spine"), ("Spine1", "Spine2"), ("Head", "HeadTop_End"),
            ("LeftArm", "LeftForeArm"), ("LeftForeArm", "LeftHand"), ("RightArm", "RightForeArm"), ("RightForeArm", "RightHand"),
            ("LeftUpLeg", "LeftLeg"), ("LeftLeg", "LeftFoot"), ("RightUpLeg", "RightLeg"), ("RightLeg", "RightFoot"),
        };

        /// <summary>Imported mesh and its copy with repaired bindposes (null when it needed none), shared by every hero.</summary>
        private static readonly Dictionary<Mesh, Mesh> Repaired = new Dictionary<Mesh, Mesh>();

        /// <summary>
        /// Meshy's FBX binds the skin to a skeleton that does not sit on the mesh (same size, but turned 90 degrees and
        /// moved away), so the skin flies off the bones. Fits the skeleton back onto the mesh, comparing each segment's
        /// middle with the centroid of the vertices it drives, and gives the renderer a copy of the mesh with the
        /// corrected bindposes. A model whose skeleton already lies inside its mesh is left alone.
        /// </summary>
        private static void RepairBindposes(SkinnedMeshRenderer skin, Dictionary<Transform, string> names)
        {
            var mesh = skin.sharedMesh;
            if (mesh == null) return;
            if (Repaired.TryGetValue(mesh, out var done))
            {
                if (done != null) skin.sharedMesh = done;
                return;
            }

            Repaired[mesh] = null;
            if (!mesh.isReadable) return;
            var bindposes = mesh.bindposes;
            var bones = skin.bones;
            if (bindposes.Length != bones.Length) return;
            var index = new Dictionary<string, int>();
            for (var i = 0; i < bones.Length; i++)
                if (bones[i] != null && names.TryGetValue(bones[i], out var name))
                    index[name] = i;

            Vector3 Bind(int i) => bindposes[i].inverse.GetColumn(3);
            if (!index.TryGetValue("Hips", out var hipsIndex) || !index.TryGetValue("Head", out var headIndex)) return;
            var area = mesh.bounds;
            area.Expand(area.size.magnitude * 0.25f);
            if (area.Contains(Bind(hipsIndex)) && area.Contains(Bind(headIndex))) return;

            var sums = new Vector3[bones.Length];
            var counts = new int[bones.Length];
            var vertices = mesh.vertices;
            var weights = mesh.boneWeights;
            for (var v = 0; v < vertices.Length && v < weights.Length; v++)
            {
                if (weights[v].weight0 < 0.5f) continue;
                sums[weights[v].boneIndex0] += vertices[v];
                counts[weights[v].boneIndex0]++;
            }

            var skeleton = new Dictionary<string, Vector3>();
            var flesh = new Dictionary<string, Vector3>();
            foreach (var (bone, child) in FitSegments)
            {
                if (!index.TryGetValue(bone, out var b) || !index.TryGetValue(child, out var c) || counts[b] < 20) continue;
                skeleton[bone] = (Bind(b) + Bind(c)) * 0.5f;
                flesh[bone] = sums[b] / counts[b];
            }

            if (!skeleton.ContainsKey("Head") || !skeleton.ContainsKey("LeftUpLeg") || !skeleton.ContainsKey("RightUpLeg")) return;
            Vector3 Legs(Dictionary<string, Vector3> d) => (d["LeftUpLeg"] + d["RightUpLeg"]) * 0.5f;
            var upS = skeleton["Head"] - Legs(skeleton);
            var upM = flesh["Head"] - Legs(flesh);
            var rightS = skeleton["RightUpLeg"] - skeleton["LeftUpLeg"];
            var rightM = flesh["RightUpLeg"] - flesh["LeftUpLeg"];
            var turn = Quaternion.LookRotation(Vector3.Cross(rightM, upM), upM)
                       * Quaternion.Inverse(Quaternion.LookRotation(Vector3.Cross(rightS, upS), upS));
            var scale = upM.magnitude / Mathf.Max(1e-9f, upS.magnitude);
            Vector3 meanS = Vector3.zero, meanM = Vector3.zero;
            foreach (var key in skeleton.Keys)
            {
                meanS += skeleton[key];
                meanM += flesh[key];
            }

            meanS /= skeleton.Count;
            meanM /= skeleton.Count;
            var fit = Matrix4x4.TRS(meanM - turn * (meanS * scale), turn, Vector3.one * scale);
            var unfit = fit.inverse;
            for (var i = 0; i < bindposes.Length; i++) bindposes[i] = bindposes[i] * unfit;
            var repaired = Object.Instantiate(mesh);
            repaired.name = mesh.name;
            repaired.bindposes = bindposes;
            Repaired[mesh] = repaired;
            skin.sharedMesh = repaired;
        }

        /// <summary>Puts every bone where the mesh was bound to it (position and rotation), parents first.</summary>
        private static void ToBindPose(SkinnedMeshRenderer skin)
        {
            var bindposes = skin.sharedMesh != null ? skin.sharedMesh.bindposes : null;
            var bones = skin.bones;
            if (bindposes == null || bindposes.Length != bones.Length) return;
            var order = new List<int>();
            for (var i = 0; i < bones.Length; i++) if (bones[i] != null) order.Add(i);
            order.Sort((x, y) => Depth(bones[x]).CompareTo(Depth(bones[y])));
            var slot = new Dictionary<Transform, int>();
            foreach (var i in order) slot[bones[i]] = i;
            foreach (var i in order)
            {
                // A digit's bone straight from its parent's bind matrix: through world space the player (not the
                // editor) moved them by up to 1e-5 model units, 1 to 2 mm on the finished hero's 20 mm phalanges, so
                // the hands the game fitted were not the ones the tests measure.
                if (IsDigit(bones[i]) && bones[i].parent != null && slot.TryGetValue(bones[i].parent, out var up))
                {
                    var local = bindposes[up] * bindposes[i].inverse;
                    bones[i].localPosition = local.GetColumn(3);
                    bones[i].localRotation = local.rotation;
                    continue;
                }

                var world = skin.transform.localToWorldMatrix * bindposes[i].inverse;
                bones[i].SetPositionAndRotation(world.GetColumn(3), world.rotation);
            }
        }

        private static bool IsDigit(Transform t)
        {
            foreach (var finger in Fingers)
                if (t.name.Contains("Hand" + finger)) return true;
            return false;
        }

        private static int Depth(Transform t)
        {
            var depth = 0;
            for (; t != null; t = t.parent) depth++;
            return depth;
        }

        /// <summary>Each bone of a chain, parent first, and the direction its child should lie in at rest.</summary>
        private static readonly (string bone, string child, Vector3 dir)[] Rest =
        {
            ("Hips", "Spine", Vector3.up), ("Spine", "Spine1", Vector3.up), ("Spine1", "Spine2", Vector3.up),
            ("Spine2", "Neck", Vector3.up), ("Neck", "Head", Vector3.up), ("Head", "HeadTop_End", Vector3.up),
            ("LeftUpLeg", "LeftLeg", Vector3.down), ("LeftLeg", "LeftFoot", Vector3.down),
            ("LeftFoot", "LeftToeBase", new Vector3(0f, -0.45f, 1f)), ("LeftToeBase", "LeftToe_End", Vector3.forward),
            ("RightUpLeg", "RightLeg", Vector3.down), ("RightLeg", "RightFoot", Vector3.down),
            ("RightFoot", "RightToeBase", new Vector3(0f, -0.45f, 1f)), ("RightToeBase", "RightToe_End", Vector3.forward),
            ("LeftShoulder", "LeftArm", Vector3.left), ("LeftArm", "LeftForeArm", new Vector3(-0.12f, -1f, 0f)),
            ("LeftForeArm", "LeftHand", new Vector3(-0.08f, -1f, 0.08f)),
            ("RightShoulder", "RightArm", Vector3.right), ("RightArm", "RightForeArm", new Vector3(0.12f, -1f, 0f)),
            ("RightForeArm", "RightHand", new Vector3(0.08f, -1f, 0.08f)),
        };

        /// <summary>
        /// The bind pose holds the arms out (A-pose). Rotates each bone so the next one lies where a hero standing
        /// with arms down has it (the animator's identity pose), keeping each bone's twist.
        /// </summary>
        private static void StandUp(Dictionary<string, Transform> bones, Transform root)
        {
            foreach (var (name, childName, dir) in Rest)
            {
                if (!bones.TryGetValue(name, out var bone) || !bones.TryGetValue(childName, out var child)) continue;
                var current = child.position - bone.position;
                if (current.sqrMagnitude < 1e-12f) continue;
                bone.rotation = Quaternion.FromToRotation(current, root.TransformDirection(dir)) * bone.rotation;
            }
        }

        /// <summary>
        /// Sole and top of the hair in the root's space, from the bones (the Meshy export nests scales that make the
        /// mesh bounds unreliable): the toe base sits just above the sole, the head-top end just under the hair.
        /// </summary>
        private static (float low, float high) VerticalExtent(Dictionary<string, Transform> bones, Transform root)
        {
            float Y(string bone) => bones.TryGetValue(bone, out var t) ? root.InverseTransformPoint(t.position).y : float.NaN;
            var toe = Mathf.Min(Y("LeftToeBase"), Y("RightToeBase"));
            if (float.IsNaN(toe)) toe = Mathf.Min(Y("LeftFoot"), Y("RightFoot"));
            var top = bones.ContainsKey("HeadTop_End") ? Y("HeadTop_End") : Y("Head");
            if (float.IsNaN(toe) || float.IsNaN(top) || top <= toe) return (0f, 1f);
            var span = top - toe;
            return (toe - span * 0.02f, top + span * 0.03f);
        }

        /// <summary>Joints the skinned rig lacks, and the joint their meshes ride on instead.</summary>
        private static readonly Dictionary<string, string> GearFallback = new Dictionary<string, string>
        {
            { "Dedos E", "Pulso E" }, { "Dedos D", "Pulso D" }, { "Bolsa", "Tronco" }, { "Mandíbula", "Cabeça" },
        };

        /// <summary>
        /// The Meshy hero has no gear of its own. Takes the sword, shield and bow meshes (in hand and stowed) of the
        /// Blender hero (<see cref="RigStyle.Model"/>) and hangs each on the same joint here, at the same offset from
        /// it; HeroPresenter then shows and hides them as usual.
        /// </summary>
        internal static void BorrowGear(CharacterRig rig, RigStyle style)
        {
            if (string.IsNullOrEmpty(style.Model)) return;
            // Before spawning the source: its joint empties carry the same names.
            var joints = new Dictionary<string, Transform>();
            foreach (var t in rig.GetComponentsInChildren<Transform>(true)) joints[t.name] = t;
            var source = ModelLibrary.Spawn("Characters/" + style.Model, rig.transform, style.ColorFor);
            if (source == null) return;
            var m = source.transform;
            foreach (var renderer in source.GetComponentsInChildren<Renderer>(true))
            {
                var part = CharacterRig.Classify(renderer.name);
                if (part == GearPart.None) continue;
                var name = renderer.name.Substring(0, renderer.name.IndexOf('~'));
                if (!joints.ContainsKey(name) && GearFallback.TryGetValue(name, out var fallback)) name = fallback;
                var anchor = m.Find(name);
                if (!joints.TryGetValue(name, out var joint) || anchor == null) continue;
                // Both rigs have identity-rotation joints under the Visual root, so the offset carries over as is.
                var offset = rig.transform.InverseTransformVector(renderer.transform.position - anchor.position);
                // The borrowed rib cage starts much lower than Spine2 on the skinned skeleton.
                // Lower the whole assembly together, including the straps, to clear the hair.
                if (part == GearPart.ShieldBack) offset += new Vector3(-0.03f, -0.26f, 0.015f);
                if (part == GearPart.BowBack || part == GearPart.SwordBack) offset.y -= 0.23f;
                if (part == GearPart.ShieldBack || part == GearPart.ShieldHand)
                    EnamelShield(renderer);
                var rotation = Quaternion.Inverse(rig.transform.rotation) * renderer.transform.rotation;
                var scale = renderer.transform.lossyScale;
                renderer.transform.SetParent(joint, false);
                renderer.transform.localPosition = offset;
                renderer.transform.localRotation = rotation;
                renderer.transform.localScale = new Vector3(scale.x / joint.lossyScale.x, scale.y / joint.lossyScale.y, scale.z / joint.lossyScale.z);
                if (part == GearPart.ShieldBack && renderer.name.Contains("Aro"))
                    ShieldPennant.Attach(joint, offset, rig.transform);
            }

            Object.Destroy(source);
            CharacterRig.HideHandGear(rig);
        }

        private static void EnamelShield(Renderer piece)
        {
            if (piece.name.Contains("Umbo") || piece.name.Contains("Rebite"))
                piece.sharedMaterial = Palette.SmoothToon(new Color(1f, 0.73f, 0.32f), false, false, false);
            else if (piece.name.Contains("Aro"))
                piece.sharedMaterial = Palette.SmoothToon(new Color(0.28f, 0.34f, 0.42f), true, false, false);
            else if (piece.name.Contains("Tábuas"))
            {
                const string key = "Escudo Solar";
                if (!Materials.TryGetValue(key, out var enamel) || enamel == null)
                {
                    var shader = Shader.Find("Zeldexile/ToonOutlineTextured");
                    if (shader == null) return;
                    enamel = new Material(shader) { name = key };
                    enamel.EnableKeyword("ZX_ENAMEL");
                    enamel.SetFloat("_OutlineWidth", 0f);
                    Materials[key] = enamel;
                }
                // The two exported copies have different axes. Project on the two broadest
                // dimensions of the local mesh so the painted compass turns with the wrist.
                var bounds = piece.localBounds;
                var e = bounds.extents;
                var x = e.x <= Mathf.Min(e.y, e.z) ? Vector3.up : Vector3.right;
                var y = e.z <= Mathf.Min(e.x, e.y) ? Vector3.up : Vector3.forward;
                var block = new MaterialPropertyBlock();
                block.SetVector("_DiscCenter", bounds.center);
                block.SetVector("_DiscU", x / Mathf.Max(0.0001f, Vector3.Dot(e, x)));
                block.SetVector("_DiscV", y / Mathf.Max(0.0001f, Vector3.Dot(e, y)));
                piece.sharedMaterial = enamel;
                piece.SetPropertyBlock(block);
            }
        }

        internal static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

        private static Material TexturedMaterial(string model)
        {
            if (Materials.TryGetValue(model, out var m) && m != null) return m;
            var shader = Shader.Find("Zeldexile/ToonOutlineTextured");
            if (shader == null) shader = Shader.Find("Standard");
            m = new Material(shader) { mainTexture = Resources.Load<Texture2D>("Models/Skinned/" + model + "_cor") };
            if (model == "heroi_meshy") m.EnableKeyword("ZX_HERO");
            Materials[model] = m;
            return m;
        }
    }

    /// <summary>
    /// Runs after <see cref="CharacterAnimator"/>: each bone takes its joint's rotation times the bind offset between
    /// them, and the hips bone follows the hips joint's position (the animator moves the hips up and down).
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class SkinnedRigDriver : MonoBehaviour
    {
        private readonly List<(Transform joint, Transform bone, Quaternion offset)> _pairs = new List<(Transform, Transform, Quaternion)>();
        private Transform _hipsJoint;
        private Transform _hipsBone;
        private Transform _midSpine;
        private Quaternion _midRest;

        // The procedural rig has two spine joints. Clips write to all three.
        // Reset the otherwise undriven middle link before blending each frame.
        internal void SetIntermediateSpine(Transform bone)
        {
            _midSpine = bone;
            _midRest = bone.localRotation;
        }

        public void Add(Transform joint, Transform bone)
        {
            _pairs.Add((joint, bone, Quaternion.Inverse(joint.rotation) * bone.rotation));
            if (_hipsJoint == null)
            {
                _hipsJoint = joint;
                _hipsBone = bone;
            }
        }

        private readonly List<(Transform curl, List<SkinnedHero.FingerChain> fingers)> _hands =
            new List<(Transform, List<SkinnedHero.FingerChain>)>();

        /// <summary>
        /// A hand whose fingers follow <paramref name="curl"/>, the rig's "Dedos" joint: the animator's finger pose
        /// (-X closes the hand) folds every phalanx toward the palm, the thumb half as much.
        /// </summary>
        internal void AddHand(Transform curl, List<SkinnedHero.FingerChain> fingers) => _hands.Add((curl, fingers));

        internal static readonly float[] PhalanxShare = { 0.85f, 1.1f, 0.75f };

        /// <summary>
        /// A finger's fold eased into its stop on the palm: unchanged up to 2 * contact - 95, then slowing to rest at
        /// <paramref name="contact"/> when the hand is fully closed (95). A short finger thus folds like the others
        /// until it nears the palm, instead of folding less all the way.
        /// </summary>
        internal static float Seat(float fold, float contact)
        {
            if (contact >= 95f) return fold;
            var start = 2f * contact - 95f;
            if (fold <= start) return fold;
            var t = Mathf.Min(fold, 95f) - start;
            return start + t - t * t / (4f * (95f - contact));
        }

        /// <summary>A finger's fold for the hand's: the relaxed curl at light folds, eased into its stop on the palm.</summary>
        internal static float Bend(float fold, float relaxedCurl, float fist)
        {
            float ease = Mathf.Clamp01(fold / 22f) * Mathf.Clamp01((56f - fold) / 30f);
            return Seat(fold + relaxedCurl * ease, fist * 95f);
        }

        /// <summary>
        /// The thumb's fold for the hand's: 0.45 of it while the hand is open, reaching <paramref name="fist"/> * 95 as
        /// the hand closes, so the thumb closes last, over the curled fingers.
        /// </summary>
        internal static float ThumbBend(float fold, float fist) => fold * Mathf.Lerp(0.45f, fist, Mathf.SmoothStep(0f, 1f, (fold - 30f) / 65f));

        /// <summary>The share of the thumb's fist pose at this hand fold: read between the 5 degree steps, none while open.</summary>
        internal static float ThumbShare(float fold, float[] progress)
        {
            if (progress == null || progress.Length < 2 || fold <= 0f) return 0f;
            var x = fold / 5f;
            var i = Mathf.Min((int)x, progress.Length - 2);
            return Mathf.Lerp(progress[i], progress[i + 1], Mathf.Min(1f, x - i));
        }

        private readonly List<Vector3> _jointRest = new List<Vector3>();
        private bool _followed;

        /// <summary>
        /// The other way round, for <see cref="DirectLayer"/>: every joint takes its bone's position and rotation, so
        /// the gear hung on the joints stays in the clip's hands. Undone before the next frame's procedural pose.
        /// </summary>
        public void FollowBones()
        {
            if (_jointRest.Count != _pairs.Count)
            {
                _jointRest.Clear();
                foreach (var (joint, _, _) in _pairs) _jointRest.Add(joint.localPosition);
            }

            foreach (var (joint, bone, offset) in _pairs)
                joint.SetPositionAndRotation(bone.position, bone.rotation * Quaternion.Inverse(offset));
            _followed = true;
        }

        /// <summary>
        /// The chest and what hangs from it take the turns of their bones, and nothing below them moves: the feet have already
        /// found the ground.
        /// </summary>
        internal void FollowChest(Transform chest)
        {
            if (chest == null) return;
            // Parents come first in the list.
            foreach (var (joint, bone, offset) in _pairs)
                if (joint.IsChildOf(chest)) joint.rotation = bone.rotation * Quaternion.Inverse(offset);
        }

        /// <summary>Turns one leg's bones to its joints after a late correction on the joints.</summary>
        public void ApplyLeg(Transform thigh, Transform knee, Transform ankle)
        {
            foreach (var (joint, bone, offset) in _pairs)
                if (joint == thigh || joint == knee || joint == ankle)
                    bone.rotation = joint.rotation * offset;
        }

        /// <summary>Turns one joint's bone to it after a late correction on the joint.</summary>
        public void Apply(Transform moved)
        {
            foreach (var (joint, bone, offset) in _pairs)
                if (joint == moved)
                    bone.rotation = joint.rotation * offset;
        }

        private readonly List<Quaternion> _kept = new List<Quaternion>();
        private bool _keeps;

        /// <summary>
        /// The turns the joints have now come back before the next frame's procedural pose: that pose starts from the last one,
        /// and whatever is laid on top of it from here on would add up frame by frame.
        /// </summary>
        internal void KeepJoints()
        {
            // The first to ask has the pose nothing was laid on yet.
            if (_keeps) return;
            _kept.Clear();
            foreach (var (joint, _, _) in _pairs) _kept.Add(joint.localRotation);
            _keeps = true;
        }

        // Restore immediately before the next animation pass, not in Update. Gameplay
        // and contact measurements must see the actual last rendered pose, including hips.
        public void RestoreJointOffsets()
        {
            if (_followed)
                for (var i = 0; i < _pairs.Count && i < _jointRest.Count; i++) _pairs[i].joint.localPosition = _jointRest[i];
            _followed = false;
            if (!_keeps) return;
            _keeps = false;
            for (var i = 0; i < _pairs.Count && i < _kept.Count; i++) _pairs[i].joint.localRotation = _kept[i];
        }

        private void LateUpdate()
        {
            if (_hipsBone != null) _hipsBone.position = _hipsJoint.position;
            if (_midSpine != null) _midSpine.localRotation = _midRest;
            foreach (var (joint, bone, offset) in _pairs)
                bone.rotation = joint.rotation * offset;

            foreach (var (curl, fingers) in _hands)
            {
                // The turn about X read from where it takes the forward axis: Euler angles fold back past 90 degrees,
                // which read a -95 degree fist as -85.
                var ahead = curl.localRotation * Vector3.forward;
                var fold = Mathf.Clamp(Mathf.Atan2(ahead.y, ahead.z) * Mathf.Rad2Deg, -10f, 95f);
                foreach (var finger in fingers)
                {
                    if (finger.Keys != null)
                    {
                        for (var i = 0; i < finger.Bones.Length; i++)
                            finger.Bones[i].localRotation = finger.Rest[i] * finger.KeyAt(i, fold);
                        continue;
                    }

                    if (finger.Angles != null)
                    {
                        // The hero's thumb: its own pose, as far along as the hand's fold allows (see HeroHands).
                        var share = ThumbShare(fold, finger.Progress);
                        for (var i = 0; i < finger.Bones.Length; i++)
                            finger.Bones[i].localRotation = finger.Rest[i] * Quaternion.AngleAxis(share * finger.Angles[i], finger.Axes[i]);
                        continue;
                    }
                    var bend = finger.Thumb ? ThumbBend(fold, finger.Fist) : Bend(fold, finger.RelaxedCurl, finger.Fist);
                    var shares = finger.Share ?? PhalanxShare;
                    for (var i = 0; i < finger.Bones.Length; i++)
                    {
                        var angle = bend * shares[Mathf.Min(i, shares.Length - 1)];
                        finger.Bones[i].localRotation = finger.Rest[i] * Quaternion.AngleAxis(angle, finger.Axes[i]);
                    }
                }
            }
        }
    }
}
