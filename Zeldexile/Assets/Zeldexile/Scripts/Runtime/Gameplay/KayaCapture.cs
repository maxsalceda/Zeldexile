using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Pilot = Zeldexile.Player.PlayerInputReader;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot dir/kaya.png -zxkaya": the hero on a stage above the valley, shot by a lens of its own. Saves
    /// kaya-vestido (all round), kaya-sem-&lt;peça&gt; (each piece of clothing off), kaya-nu, kaya-rosto, kaya-mao-&lt;dobra&gt;
    /// (both hands from open to fist), kaya-pes, kaya-pegada (sword and shield in hand) and kaya-encaixes (every
    /// socket gear can hang on). "-zxparte rosto,mao" runs only those parts ("corpo", "roupa", "rosto", "expressao", "mao", "pes", "costuras",
    /// "socos", "pegada", "encaixes", "couro", "extremos": the gloves and the boots of each set). Leaves with code 1 if the hero is not Kaya, bones, sockets or textures are missing, the
    /// clothes do not hide the skin under them, or the bare body has a hole.
    /// </summary>
    internal static class KayaCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxkaya", path => new Session(path).Run());

        private sealed class Session
        {
            private static readonly int SunDirId = Shader.PropertyToID("_ZxSunDir");
            private readonly string _stem;
            private readonly List<string> _errors = new List<string>();
            private RegionWorld _world;
            private Zeldexile.Player.PlayerMotor _motor;
            private CharacterAnimator _animator;
            private CharacterRig _rig;
            private KayaRig _kaya;
            private Camera _lens;
            private Light _sun;
            private int _images;
            private float _floor;

            public Session(string path) => _stem = Path.ChangeExtension(path, null);

            private static bool Wanted(string part)
            {
                var args = Environment.GetCommandLineArgs();
                var at = Array.IndexOf(args, "-zxparte");
                return at < 0 || at + 1 >= args.Length || Array.IndexOf(args[at + 1].Split(','), part) >= 0;
            }

            public IEnumerator Run()
            {
                Time.captureFramerate = 30;
                Pilot.ScriptedMove = Vector2.zero;
                for (var i = 0; i < 72; i++) yield return null;
                if (!Prepare())
                {
                    Finish();
                    yield break;
                }

                Check();
                var player = _world.Player;
                player.Unequip(GearKind.Weapon);
                player.Unequip(GearKind.Shield);
                player.Unequip(GearKind.Bow);
                yield return Settle(50);
                if (Wanted("corpo")) Round("vestido");
                if (Wanted("rosto")) Face();
                if (Wanted("expressao")) yield return Acting();
                if (Wanted("pes")) Feet("pes");
                if (Wanted("costuras")) Seams("costuras");
                if (Wanted("roupa")) yield return Wardrobe();
                if (Wanted("couro")) yield return Leather();
                if (Wanted("extremos")) yield return Extremes();
                if (Wanted("socos")) yield return Blows();
                if (Wanted("encaixes")) yield return Sockets();
                if (Wanted("mao")) yield return Hands();
                if (Wanted("pegada")) yield return Grips();
                Finish();
            }

            private bool Prepare()
            {
                _world = RegionWorld.Current;
                _motor = _world != null ? _world.Motor : null;
                _animator = _motor != null ? _motor.GetComponent<CharacterAnimator>() : null;
                _rig = _animator != null ? _animator.Rig : null;
                _kaya = _rig != null ? _rig.GetComponent<KayaRig>() : null;
                var main = Camera.main;
                var sky = World.Atmosphere.AtmosphereController.Current;
                _sun = sky != null ? sky.Sun : null;
                if (_kaya == null || main == null || _sun == null || _world.Player == null)
                {
                    _errors.Add("a captura precisa do Kaya no Vale, da câmera principal e do sol");
                    return false;
                }

                sky.Set(10f, WeatherKind.Clear);
                if (_motor.CameraRig != null) _motor.CameraRig.enabled = false;
                var hud = UnityEngine.Object.FindAnyObjectByType<UI.GameHud>();
                if (hud != null) hud.enabled = false;

                // Beside the valley road, 30 m up, like the body bench: nothing of the world in the frame or its shadows.
                var place = _world.WorldAt(500f, 112f) + new Vector3(-22f, 0f, 38f).normalized * 8f;
                var floorY = place.y + 30f;
                _floor = floorY;
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.name = "Piso da captura";
                floor.transform.localScale = new Vector3(26f, 1f, 26f);
                floor.transform.position = new Vector3(place.x, floorY - 0.5f, place.z);
                Physics.SyncTransforms();
                BodyBench.Seat(_motor, new Vector3(place.x, floorY, place.z), Quaternion.identity);
                main.transform.SetPositionAndRotation(_motor.transform.position + new Vector3(0f, 0.9f, 6f), Quaternion.Euler(0f, 180f, 0f));

                var copy = UnityEngine.Object.Instantiate(main.gameObject);
                copy.name = "Câmera da captura";
                copy.tag = "Untagged";
                foreach (Transform child in copy.transform) UnityEngine.Object.Destroy(child.gameObject);
                foreach (var behaviour in copy.GetComponents<MonoBehaviour>())
                    if (behaviour.GetType().Name != "PostProcessLayer") UnityEngine.Object.Destroy(behaviour);
                foreach (var listener in copy.GetComponents<AudioListener>()) UnityEngine.Object.Destroy(listener);
                _lens = copy.GetComponent<Camera>();
                _lens.enabled = false;
                _lens.rect = new Rect(0f, 0f, 1f, 1f);
                _lens.farClipPlane = 60f;
                _lens.nearClipPlane = 0.05f;
                _lens.clearFlags = CameraClearFlags.SolidColor;
                _lens.backgroundColor = new Color(0.62f, 0.64f, 0.66f);
                return true;
            }

            private void Check()
            {
                var data = KayaBody.Data();
                if (_kaya.SkeletonBones < data.ossos) _errors.Add("faltam ossos: " + _kaya.SkeletonBones + " de " + data.ossos);
                foreach (var socket in data.encaixes)
                    if (_kaya.Socket(socket.nome) == null) _errors.Add("falta o encaixe " + socket.nome);
                foreach (var piece in data.pecas)
                {
                    var skin = _kaya.Renderer(piece.id);
                    if (skin == null)
                    {
                        _errors.Add("falta a malha de " + piece.id);
                        continue;
                    }

                    var names = new List<string>();
                    foreach (var m in skin.sharedMaterials)
                    {
                        names.Add(m != null && m.mainTexture != null ? m.mainTexture.name : "?");
                        if (m == null || m.mainTexture == null) _errors.Add("material sem textura em " + piece.id);
                    }

                    // A material past the parts of the mesh draws the last of them once more (her eyes under the fringe): it is no part.
                    var parts = Mathf.Min(names.Count, skin.sharedMesh.subMeshCount);
                    if (parts != piece.materiais.Length) _errors.Add(piece.id + " tem " + parts + " partes e devia ter " + piece.materiais.Length);
                    Debug.Log("Kaya peça " + piece.id + ": " + skin.sharedMesh.vertexCount + " vértices, " + string.Join(" ", names) + ", cobre " + (piece.cobre?.Length ?? 0) + " zonas");
                }

                Debug.Log("Kaya: " + _kaya.SkeletonBones + " ossos, " + _kaya.TwistBones + " de torção, " + _kaya.HalfJoints + " meias-juntas, " +
                          _kaya.Sockets.Count + " encaixes; pele escondida pela roupa " + _kaya.HiddenTriangles + " triângulos; sola " + (_kaya.Sole * 1000f).ToString("0.0") + " mm");
                if (_kaya.HiddenTriangles == 0) _errors.Add("vestido, nenhuma pele está escondida sob a roupa");
            }

            // ------------------------------------------------------------ parts

            private void Round(string name)
            {
                var focus = At(0.90f);
                using var sheet = new Sheet(this, 4, 1, 520, 1000);
                float[] turns = { 0f, 35f, 90f, 180f };
                for (var i = 0; i < 4; i++) sheet.Shot(i, 0, focus, Yaw(turns[i], 3f), Vector3.up, 1.98f);
                sheet.Save(name);
            }

            /// <summary>Over the middle of him, a height above the floor he stands on (his origin floats a little over it).</summary>
            private Vector3 At(float height)
            {
                var p = _motor.transform.position;
                return new Vector3(p.x, _floor + height, p.z);
            }

            /// <summary>Hems, waistband and collar from near: where cloth ends and skin begins.</summary>
            private void Seams(string name)
            {
                using var sheet = new Sheet(this, 4, 2, 560, 560);
                sheet.Shot(0, 0, At(1.40f), Yaw(12f, 18f), Vector3.up, 0.40f);
                sheet.Shot(1, 0, At(1.42f), Yaw(180f, 25f), Vector3.up, 0.40f);
                sheet.Shot(2, 0, At(0.99f), Yaw(-15f, 6f), Vector3.up, 0.42f);
                sheet.Shot(3, 0, At(0.99f), Yaw(165f, 6f), Vector3.up, 0.42f);
                sheet.Shot(0, 1, At(1.24f) + _rig.transform.right * 0.2f, Yaw(60f, -8f), Vector3.up, 0.40f);
                sheet.Shot(1, 1, At(1.24f) - _rig.transform.right * 0.2f, Yaw(-125f, 6f), Vector3.up, 0.40f);
                sheet.Shot(2, 1, At(0.38f), Yaw(25f, 0f), Vector3.up, 0.42f);
                sheet.Shot(3, 1, At(0.70f), Yaw(-60f, 2f), Vector3.up, 0.50f);
                sheet.Save(name);
            }

            private void Face()
            {
                var focus = _rig.Head.position + Vector3.up * 0.075f + _rig.transform.forward * 0.03f;
                using var sheet = new Sheet(this, 3, 2, 700, 700);
                sheet.Shot(0, 0, focus, Yaw(0f, 2f), Vector3.up, 0.42f);
                sheet.Shot(1, 0, focus, Yaw(38f, 2f), Vector3.up, 0.42f);
                sheet.Shot(2, 0, focus, Yaw(90f, 2f), Vector3.up, 0.42f);
                sheet.Shot(0, 1, focus, Yaw(180f, 8f), Vector3.up, 0.42f);
                sheet.Shot(1, 1, focus, Yaw(-28f, -22f), Vector3.up, 0.42f);
                sheet.Shot(2, 1, focus - Vector3.up * 0.13f, Yaw(15f, 5f), Vector3.up, 0.42f);
                sheet.Save("rosto");
            }

            /// <summary>The face's shader and jaw held in eight expressions, then the hair at rest and in wind from four sides.</summary>
            private IEnumerator Acting()
            {
                var face = _rig.GetComponentInChildren<HeroExpression>();
                var hair = _rig.GetComponentInChildren<KayaHair>();
                // Long hair hangs in chains instead.
                var chains = _rig.GetComponentInChildren<KayaRig>()?.Hair;
                var locks = hair != null ? hair.Count : chains != null ? chains.Count : 0;
                if (face == null) _errors.Add("o rosto não tem expressão");
                if (locks < 8) _errors.Add("faltam mechas com balanço");
                if (face == null || locks == 0) yield break;
                (Vector4, Vector4)[] looks =
                {
                    (new Vector4(0f, 0f, 0f, -0.6f), Vector4.zero),
                    (new Vector4(0.5f, 0f, 0f, -0.6f), Vector4.zero),
                    (new Vector4(1f, 0f, 0f, -0.6f), Vector4.zero),
                    (new Vector4(0f, 0.9f, 0f, -0.4f), Vector4.zero),
                    (new Vector4(0f, -0.9f, 0f, -0.4f), Vector4.zero),
                    (new Vector4(0f, 0f, 0.9f, -0.4f), new Vector4(0f, 0.8f, 0f, 0f)),
                    (new Vector4(0f, 0f, 0f, 0.9f), new Vector4(0.9f, 0f, 0f, 0.8f)),
                    (new Vector4(0f, 0f, 0f, 1f), new Vector4(0.45f, 0f, 1f, 0.4f)),
                };
                using (var sheet = new Sheet(this, 4, 2, 560, 560))
                {
                    for (var i = 0; i < looks.Length; i++)
                    {
                        face.Held = looks[i];
                        yield return Settle(4);
                        sheet.Shot(i % 4, i / 4, _rig.Head.position + Vector3.up * 0.055f + _rig.transform.forward * 0.03f, Yaw(-14f, -2f), Vector3.up, 0.27f);
                    }

                    sheet.Save("expressao");
                }

                face.Held = null;
                var side = _rig.transform.right;
                var ahead = _rig.transform.forward;
                Vector3[] winds = { Vector3.zero, side * 14f, -side * 14f, ahead * 14f, -ahead * 14f };
                using (var sheet = new Sheet(this, 5, 2, 460, 460))
                {
                    var widest = 0f;
                    for (var i = 0; i < winds.Length; i++)
                    {
                        if (hair != null) hair.Blow = winds[i];
                        else chains.Blow = winds[i];
                        yield return Settle(24);
                        widest = Mathf.Max(widest, hair != null ? hair.Swing : chains.Swing);
                        var focus = _rig.Head.position + Vector3.up * 0.075f;
                        sheet.Shot(i, 0, focus, Yaw(20f, 4f), Vector3.up, 0.42f);
                        sheet.Shot(i, 1, focus, Yaw(150f, 4f), Vector3.up, 0.42f);
                    }

                    sheet.Save("cabelo");
                    Debug.Log("Kaya cabelo: " + locks + " mechas, balanço de até " + widest.ToString("0.0") + " graus no vento de 14 m/s");
                    if (widest < 3f) _errors.Add("o cabelo não se mexe no vento");
                }

                if (hair != null) hair.Blow = Vector3.zero;
                else chains.Blow = Vector3.zero;
            }

            private void Feet(string name)
            {
                using var sheet = new Sheet(this, 4, 1, 600, 600);
                var focus = At(0.07f) + _rig.transform.forward * 0.04f;
                sheet.Shot(0, 0, focus, Yaw(20f, 22f), Vector3.up, 0.52f);
                sheet.Shot(1, 0, focus, Yaw(90f, 6f), Vector3.up, 0.52f);
                sheet.Shot(2, 0, focus, Yaw(160f, 18f), Vector3.up, 0.52f);
                sheet.Shot(3, 0, focus, Yaw(0f, 70f), _rig.transform.forward, 0.52f);
                sheet.Save(name);
            }

            private IEnumerator Wardrobe()
            {
                var clothes = new List<string>();
                foreach (var piece in KayaBody.Data().pecas)
                    if (piece.lugar != "corpo" && piece.lugar != "cabelo" && piece.lugar != "rosto" && piece.lugar != "olhos" && !piece.guardada) clothes.Add(piece.id);
                foreach (var id in clothes)
                {
                    _kaya.Wear(id, false);
                    yield return Settle(6);
                    Round("sem-" + id);
                    _kaya.Wear(id, true);
                }

                foreach (var id in clothes) _kaya.Wear(id, false);
                yield return Settle(20);
                if (_kaya.HiddenTriangles != 0) _errors.Add("sem roupa ainda há pele escondida: " + _kaya.HiddenTriangles + " triângulos");
                Round("nu");
                Feet("pes-nus");
                Seams("costuras-nu");
                foreach (var id in clothes) _kaya.Wear(id, true);
                yield return Settle(20);
                if (_kaya.HiddenTriangles == 0) _errors.Add("vestido de novo, nenhuma pele foi escondida");
            }

            /// <summary>The cowhand's leather put on and taken off as the player does it: whole, each piece alone, and under arms.</summary>
            private IEnumerator Leather()
            {
                var hero = _world.Player;
                // In his own clothes first, whatever -zxroupa or another part left on him.
                hero.TakeOff(ArmorSlot.Head);
                hero.Wear(new ArmorPiece(ArmorCatalog.OldClothes, ArmorSlot.Body));
                hero.Wear(new ArmorPiece(ArmorCatalog.OldClothes, ArmorSlot.Legs));
                yield return Settle(20);
                ArmorPiece[] before = { hero.Head, hero.Body, hero.Legs };
                Swings("couro-golpes-basico");
                var set = new ArmorPiece[3];
                for (var slot = 0; slot < 3; slot++) hero.GiveArmor(set[slot] = new ArmorPiece(ArmorCatalog.Cowhand, (ArmorSlot)slot), wear: true);
                yield return Settle(20);
                foreach (var id in new[] { "vaqueiro_chapeu", "vaqueiro_gibao", "vaqueiro_perneira" })
                    if (!_kaya.IsWorn(id)) _errors.Add("equipado, " + id + " não apareceu no corpo");
                if (_kaya.IsWorn(KayaBody.Shirt) || _kaya.IsWorn(KayaBody.Trousers)) _errors.Add("a roupa básica continuou por baixo do couro");
                Debug.Log("Kaya de couro: pele escondida " + _kaya.HiddenTriangles + " triângulos");
                Round("couro");
                Seams("couro-costuras");
                Feet("couro-pes");
                using (var sheet = new Sheet(this, 4, 2, 620, 620))
                {
                    var focus = _rig.Head.position + Vector3.up * 0.075f;
                    float[] turns = { 0f, 40f, 90f, 180f };
                    for (var i = 0; i < 4; i++) sheet.Shot(i, 0, focus, Yaw(turns[i], 3f), Vector3.up, 0.48f);
                    sheet.Shot(0, 1, focus, Yaw(25f, 40f), Vector3.up, 0.48f);
                    sheet.Shot(1, 1, focus, Yaw(-35f, -20f), Vector3.up, 0.48f);
                    sheet.Shot(2, 1, At(1.18f), Yaw(0f, 4f), Vector3.up, 0.55f);
                    sheet.Shot(3, 1, At(1.18f), Yaw(180f, 4f), Vector3.up, 0.55f);
                    sheet.Save("couro-perto");
                }

                Swings("couro-golpes");
                foreach (var weapon in new[] { WeaponClass.OneHanded, WeaponClass.Shield, WeaponClass.Bow })
                    hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(weapon, 2)), equip: true, silent: true);
                yield return Settle(40);
                Round("couro-armado");
                hero.Unequip(GearKind.Weapon);
                hero.Unequip(GearKind.Shield);
                hero.Unequip(GearKind.Bow);
                // Each piece alone over his own clothes.
                for (var alone = 0; alone < 3; alone++)
                {
                    for (var slot = 0; slot < 3; slot++)
                        if (slot == alone) hero.Wear(set[slot]);
                        else if (before[slot] != null) hero.Wear(before[slot]);
                        else hero.TakeOff((ArmorSlot)slot);
                    yield return Settle(20);
                    Round("couro-so-" + new[] { "chapeu", "gibao", "perneira" }[alone]);
                }

                for (var slot = 0; slot < 3; slot++)
                    if (before[slot] != null) hero.Wear(before[slot]);
                    else hero.TakeOff((ArmorSlot)slot);
                yield return Settle(20);
                if (!_kaya.IsWorn(KayaBody.Shirt) || !_kaya.IsWorn(KayaBody.Trousers) || _kaya.IsWorn("vaqueiro_chapeu")) _errors.Add("a roupa básica não voltou depois do couro");
            }

            /// <summary>The gloves and the boots of each set over his basic clothes and over the leather, from near, in his hands' and feet's work.</summary>
            private IEnumerator Extremes()
            {
                var hero = _world.Player;
                hero.TakeOff(ArmorSlot.Head);
                hero.TakeOff(ArmorSlot.Hands);
                hero.TakeOff(ArmorSlot.Feet);
                hero.Wear(new ArmorPiece(ArmorCatalog.OldClothes, ArmorSlot.Body));
                hero.Wear(new ArmorPiece(ArmorCatalog.OldClothes, ArmorSlot.Legs));
                yield return Settle(20);
                if (!_kaya.IsWorn(KayaBody.Sandals)) _errors.Add("sem botas, as alpercatas não estão nos pés");
                var bare = _kaya.HiddenTriangles;
                foreach (var set in new[] { ArmorCatalog.Cowhand, ArmorCatalog.Basic, ArmorCatalog.Cold })
                {
                    ArmorPiece gloves = new ArmorPiece(set, ArmorSlot.Hands), boots = new ArmorPiece(set, ArmorSlot.Feet);
                    hero.Wear(gloves);
                    hero.Wear(boots);
                    yield return Settle(20);
                    if (!_kaya.IsWorn(set.Id + "_luvas") || !_kaya.IsWorn(set.Id + "_botas")) _errors.Add("equipadas, as luvas ou as botas de " + set.Id + " não apareceram no corpo");
                    if (_kaya.IsWorn(KayaBody.Sandals)) _errors.Add("as alpercatas continuaram dentro das botas de " + set.Id);
                    if (_kaya.HiddenTriangles <= bare) _errors.Add("as luvas e as botas de " + set.Id + " não escondem pele");
                    Debug.Log("Kaya de luvas e botas (" + set.Id + "): pele escondida " + _kaya.HiddenTriangles + " triângulos; sola " + (_kaya.Sole * 1000f).ToString("0.0") + " mm");
                    Round("extremos-" + set.Id);
                    HandSheet("extremos-" + set.Id + "-maos", 0.40f);
                    Feet("extremos-" + set.Id + "-pes");
                    Swings("extremos-" + set.Id + "-golpes");
                    _animator.PreviewClip = MotionClip.Still(HandBench.Held(-95));
                    _animator.PreviewTime = 0f;
                    yield return Settle(40);
                    HandSheet("extremos-" + set.Id + "-punho", 0.40f);
                    _animator.PreviewClip = null;
                    hero.Wear(new ArmorPiece(ArmorCatalog.Cowhand, ArmorSlot.Body));
                    hero.Wear(new ArmorPiece(ArmorCatalog.Cowhand, ArmorSlot.Legs));
                    yield return Settle(40);
                    Round("extremos-" + set.Id + "-couro");
                    HandSheet("extremos-" + set.Id + "-couro-maos", 0.40f);
                    Feet("extremos-" + set.Id + "-couro-pes");
                    hero.Wear(new ArmorPiece(ArmorCatalog.OldClothes, ArmorSlot.Body));
                    hero.Wear(new ArmorPiece(ArmorCatalog.OldClothes, ArmorSlot.Legs));
                }

                hero.TakeOff(ArmorSlot.Hands);
                hero.TakeOff(ArmorSlot.Feet);
                yield return Settle(20);
                if (!_kaya.IsWorn(KayaBody.Sandals) || _kaya.HiddenTriangles != bare) _errors.Add("as mãos nuas ou as alpercatas não voltaram");
            }

            /// <summary>The frames of the run and of the cuts where cloth and leather part the most (KayaOutfitTests), close, from three sides.</summary>
            private void Swings(string name)
            {
                var skeleton = _rig.Direct.Skeleton;
                var kept = new Quaternion[skeleton.Bones.Count];
                var pose = new Quaternion[kept.Length];
                for (var b = 0; b < kept.Length; b++) kept[b] = skeleton.Bones[b].localRotation;
                var moments = new[] { (_rig.Sprint, 0.12f), (_rig.Sprint, 0.62f), (_rig.BasicAttack1, 0.5f), (_rig.BasicAttack2, 0.5f), (_rig.BasicAttack3, 0.5f), (_rig.LeapAttack, 0.42f), (_rig.LeapAttack, 0.7f), (_rig.HeavyAttack, 0.33f) };
                using var sheet = new Sheet(this, moments.Length, 3, 430, 560);
                // Several poses in one frame: Unity skins once a frame unless told otherwise.
                foreach (var id in _kaya.Pieces) _kaya.Renderer(id).forceMatrixRecalculationPerRender = true;
                for (var m = 0; m < moments.Length; m++)
                {
                    var (clip, share) = moments[m];
                    kept.CopyTo(pose, 0);
                    clip.Sample(clip.Duration * share, false, pose, out _);
                    for (var b = 0; b < pose.Length; b++) skeleton.Bones[b].localRotation = pose[b];
                    _kaya.Solve();
                    var focus = _rig.Hips.position + Vector3.up * 0.12f;
                    var turn = Vector3.SignedAngle(_rig.transform.forward, Vector3.ProjectOnPlane(_rig.Hips.forward, Vector3.up), Vector3.up);
                    for (var view = 0; view < 3; view++) sheet.Shot(m, view, focus, Yaw(turn + new[] { 60f, -60f, 180f }[view], 4f), Vector3.up, 0.85f);
                }

                for (var b = 0; b < kept.Length; b++) skeleton.Bones[b].localRotation = kept[b];
                _kaya.Solve();
                foreach (var id in _kaya.Pieces) _kaya.Renderer(id).forceMatrixRecalculationPerRender = false;
                sheet.Save(name);
            }

            /// <summary>Every socket as a small cross of its own axes (X red, Y green, Z blue) over the body.</summary>
            private IEnumerator Sockets()
            {
                var marks = new List<GameObject>();
                var shader = Shader.Find("Sprites/Default");
                foreach (var pair in _kaya.Sockets)
                    for (var axis = 0; axis < 3; axis++)
                    {
                        var stick = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        UnityEngine.Object.Destroy(stick.GetComponent<Collider>());
                        stick.name = pair.Key;
                        stick.transform.SetParent(pair.Value, false);
                        var dir = axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward;
                        stick.transform.localPosition = dir * 0.025f;
                        stick.transform.localScale = Vector3.one * 0.005f + dir * 0.045f;
                        stick.GetComponent<Renderer>().material = new Material(shader)
                        {
                            color = axis == 0 ? new Color(0.95f, 0.15f, 0.1f) : axis == 1 ? new Color(0.1f, 0.75f, 0.15f) : new Color(0.1f, 0.3f, 1f),
                            renderQueue = 4000
                        };
                        marks.Add(stick);
                    }

                yield return Settle(2);
                Round("encaixes");
                foreach (var mark in marks) UnityEngine.Object.Destroy(mark);
            }

            private IEnumerator Hands()
            {
                foreach (var fold in new[] { -8, 18, 45, 75, 95 })
                {
                    _animator.PreviewClip = MotionClip.Still(HandBench.Held(-fold));
                    _animator.PreviewTime = 0f;
                    yield return Settle(40);
                    HandSheet(fold < 0 ? "mao-esticada" : "mao-" + fold.ToString("00"), 0.26f);
                }

                _animator.PreviewClip = null;
                yield return Settle(40);
            }

            private void HandSheet(string name, float width)
            {
                using var sheet = new Sheet(this, 4, 2, 560, 560);
                for (var side = 0; side < 2; side++)
                {
                    var socket = _kaya.Socket(side == 0 ? "Encaixe_MaoE" : "Encaixe_MaoD");
                    if (socket == null) continue;
                    var wrist = _kaya.Bones[side == 0 ? "LeftHand" : "RightHand"].position;
                    Vector3 thumb = socket.up, tips = socket.forward, palm = Vector3.ProjectOnPlane(socket.position - wrist, tips);
                    palm = (palm - thumb * Vector3.Dot(palm, thumb)).normalized;
                    var focus = wrist + tips * 0.075f;
                    sheet.Shot(0, side, focus, palm, tips, width);
                    sheet.Shot(1, side, focus, -palm, tips, width);
                    sheet.Shot(2, side, focus, (thumb + palm * 0.35f).normalized, tips, width);
                    sheet.Shot(3, side, focus, (tips + palm * 0.5f).normalized, -palm, width);
                }

                sheet.Save(name);
            }

            /// <summary>The bare-handed combo from its own button: a right, a left and the kick, each from its start to its end.</summary>
            private IEnumerator Blows()
            {
                Time.captureFramerate = 60;
                var combat = _motor.GetComponent<Zeldexile.Player.PlayerCombat>();
                var moments = new[] { 0.08f, 0.2f, 0.34f, 0.5f, 0.7f, 0.9f };
                for (var blow = 0; blow < 3; blow++)
                {
                    var landed = -1f;
                    var before = combat.PendingHits;
                    Pilot.ScriptedAttackPress = true;
                    for (var i = 0; i < 4 && !_animator.ActionPlaying; i++) yield return null;
                    var expected = blow == 2 ? ActionKind.Kick : ActionKind.Punch;
                    if (!_animator.ActionPlaying || _animator.CurrentAction != expected)
                    {
                        _errors.Add("golpe " + (blow + 1) + " sem arma saiu como " + _animator.CurrentAction);
                        yield break;
                    }

                    using var sheet = new Sheet(this, moments.Length, 2, 420, 700);
                    var next = 0;
                    var reach = float.NegativeInfinity;
                    var reachAt = 0f;
                    while (_animator.ActionPlaying)
                    {
                        yield return new WaitForEndOfFrame();
                        var t = _animator.ActionProgress;
                        if (landed < 0f && combat.PendingHits <= before) landed = t;
                        foreach (var limb in new[] { "LeftHand", "RightHand", "RightFoot", "LeftFoot" })
                        {
                            if ((blow == 2) != limb.EndsWith("Foot")) continue;
                            var ahead = Vector3.Dot(_kaya.Bones[limb].position - _motor.transform.position, _motor.transform.forward);
                            if (ahead > reach) (reach, reachAt) = (ahead, t);
                        }

                        if (next < moments.Length && t >= moments[next])
                        {
                            var focus = At(0.90f);
                            sheet.Shot(next, 0, focus, Yaw(90f, 0f), Vector3.up, 2.05f);
                            sheet.Shot(next, 1, focus, Yaw(0f, 0f), Vector3.up, 2.05f);
                            next++;
                        }

                        yield return null;
                    }

                    sheet.Save("soco-" + (blow + 1));
                    Debug.Log($"Kaya: golpe {blow + 1} ({expected}): dano em {landed:F2} do golpe, membro mais à frente em {reachAt:F2} ({reach:F2} m).");
                    if (Mathf.Abs(landed - reachAt) > 0.14f) _errors.Add($"o dano do golpe {blow + 1} sai em {landed:F2} e o membro chega em {reachAt:F2}");
                }

                Time.captureFramerate = 30;
            }

            /// <summary>Sword and shield drawn, standing on guard: how the hand holds them.</summary>
            private IEnumerator Grips()
            {
                var player = _world.Player;
                player.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 0)), equip: true, silent: true);
                player.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Shield, 0)), equip: true, silent: true);
                yield return Settle(30);
                Round("equipado");
                Seams("costuras-equipado");
                Pilot.ScriptedAttackPress = true;
                for (var i = 0; i < 150; i++) yield return null;
                yield return Settle(4);
                Round("armado");
                HandSheet("pegada", 0.34f);
            }

            // ------------------------------------------------------------ lens

            private static Vector3 Yaw(float turn, float pitch) => Quaternion.Euler(-pitch, turn, 0f) * Vector3.forward;

            private IEnumerator Settle(int frames)
            {
                for (var i = 0; i < frames; i++) yield return null;
                yield return new WaitForEndOfFrame();
            }

            private sealed class Sheet : IDisposable
            {
                private readonly Session _s;
                private readonly Texture2D _sheet;
                private readonly RenderTexture _target;
                private readonly int _w, _h, _rows;

                public Sheet(Session s, int columns, int rows, int w, int h)
                {
                    _s = s;
                    _w = w;
                    _h = h;
                    _rows = rows;
                    _sheet = new Texture2D(columns * w, rows * h, TextureFormat.RGB24, false);
                    _target = new RenderTexture(w, h, 24);
                }

                /// <summary>One view: the lens on <paramref name="toward"/> from the focus, far away, framing <paramref name="size"/> metres up.</summary>
                public void Shot(int column, int row, Vector3 focus, Vector3 toward, Vector3 up, float size)
                {
                    const float distance = 5f;
                    var lens = _s._lens;
                    toward = toward.normalized;
                    var rotation = Quaternion.LookRotation(-toward, up);
                    lens.transform.SetPositionAndRotation(focus + toward * distance, rotation);
                    lens.fieldOfView = 2f * Mathf.Rad2Deg * Mathf.Atan(size * 0.5f / distance);
                    lens.nearClipPlane = Mathf.Max(0.05f, distance - 1.4f);

                    // The light follows the lens, from its upper left, so every view reads the form.
                    var was = _s._sun.transform.rotation;
                    var wasDir = Shader.GetGlobalVector(SunDirId);
                    var toSun = (toward * 0.75f + rotation * Vector3.up * 0.5f - rotation * Vector3.right * 0.45f).normalized;
                    _s._sun.transform.rotation = Quaternion.LookRotation(-toSun, Vector3.up);
                    Shader.SetGlobalVector(SunDirId, new Vector4(toSun.x, toSun.y, toSun.z, wasDir.w));

                    var active = RenderTexture.active;
                    lens.targetTexture = _target;
                    lens.Render();
                    RenderTexture.active = _target;
                    _sheet.ReadPixels(new Rect(0, 0, _w, _h), column * _w, (_rows - 1 - row) * _h);
                    RenderTexture.active = active;
                    lens.targetTexture = null;
                    _s._sun.transform.rotation = was;
                    Shader.SetGlobalVector(SunDirId, wasDir);
                }

                public void Save(string name)
                {
                    File.WriteAllBytes(_s._stem + "-" + name + ".jpg", _sheet.EncodeToJPG(92));
                    _s._images++;
                }

                public void Dispose()
                {
                    UnityEngine.Object.Destroy(_sheet);
                    _target.Release();
                }
            }

            private void Finish()
            {
                Pilot.ScriptedMove = null;
                Time.captureFramerate = 0;
                foreach (var error in _errors) Debug.LogError("Kaya: " + error);
                Debug.Log("Kaya: captura com " + _images + " imagens e " + _errors.Count + " erros.");
                Application.Quit(_errors.Count == 0 && _images > 0 ? 0 : 1);
            }
        }
    }
}
