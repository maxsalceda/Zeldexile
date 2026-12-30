using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Player;
using Pilot = Zeldexile.Player.PlayerInputReader;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot golpe.png -zxpesado": the heavy attack at a fixed 60 Hz, once standing and once pressed on the run.
    /// The camera goes along with the hero, on an open stretch of road. Every frame goes to golpe.csv (hips,
    /// right hand, the lowest point of each sole, head and blade); with "-zxtri", three matched views every other frame. "-zxcombo" strikes
    /// the three basic blows instead, and "-zxescudo" puts a shield on the arm, which is bare without it.
    /// </summary>
    internal static class HeavyBench
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxpesado", Sequence);

        private static readonly bool Combo = Array.IndexOf(Environment.GetCommandLineArgs(), "-zxcombo") >= 0;
        private static readonly bool Shield = Array.IndexOf(Environment.GetCommandLineArgs(), "-zxescudo") >= 0;
        private static readonly int Length = Combo ? 260 : 168;
        private static readonly TriView.View[] Views = { new(-90f, 3f, 5.6f), new(148f, 6f, 5.4f), new(0f, 8f, 5.4f) };

        private static IEnumerator Sequence(string path)
        {
            Time.captureFramerate = 60;
            Pilot.ScriptedMove = Vector2.zero;
            for (int i = 0; i < 90; i++) yield return null;
            var combat = UnityEngine.Object.FindAnyObjectByType<PlayerCombat>();
            var rig = combat != null ? combat.Rig : null;
            if (rig == null)
            {
                Debug.LogError("Heavy capture requires the hero.");
                Application.Quit(1);
                yield break;
            }
            var hud = UnityEngine.Object.FindAnyObjectByType<UI.GameHud>();
            if (hud != null) hud.enabled = false;
            combat.Character.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 2)), true, true);
            if (Shield) combat.Character.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Shield, 2)), true, true);
            else combat.Character.Unequip(GearKind.Shield);
            var presenter = UnityEngine.Object.FindAnyObjectByType<HeroPresenter>();
            var tri = TriView.Open();
            var stem = System.IO.Path.ChangeExtension(path, null);
            var csv = new StringBuilder("seg,frame,clip,x,y,z,hipx,hipy,hipz,handx,handy,handz,lx,ly,lz,rx,ry,rz,armx,army,armz,neckx,necky,neckz,headx,heady,headz,crownx,crowny,crownz,gripx,gripy,gripz,tipx,tipy,tipz,chestx,chesty,chestz\n");

            // The first press draws the sword and the blow follows; let that one pass.
            Pilot.ScriptedHeavyPress = true;
            for (int i = 0; i < 300; i++) yield return null;
            foreach (var other in Zeldexile.Combat.EnemyBrain.Active.ToArray()) other.enabled = false;
            var road = RegionWorld.Current;
            foreach (var moving in new[] { false, true })
            {
                var name = moving ? "correndo" : "parado";
                if (road != null)
                {
                    // The straight stretch of the main road east of the first camp (BuildCapture.WalkSequence).
                    combat.Motor.StandAt(road.WorldAt(574f, 164.7f), 50.6f);
                    combat.Motor.CameraRig.Face(50.6f);
                    for (int i = 0; i < 60; i++) yield return null;
                }
                if (moving)
                {
                    Pilot.ScriptedMove = new Vector2(0f, 1f);
                    for (int i = 0; i < 70; i++) yield return null;
                }
                var body = combat.transform;
                var focus = body.position + Vector3.up * 0.95f;
                var heading = body.eulerAngles.y;
                var origin = body.position;
                var turn = Quaternion.Inverse(Quaternion.Euler(0f, heading, 0f));
                if (!Combo) Pilot.ScriptedHeavyPress = true;
                for (int i = 0; i < Length; i++)
                {
                    // Pressed again in the middle of the first and of the second blow.
                    if (Combo && i is 0 or 30 or 85) Pilot.ScriptedAttackPress = true;
                    if (moving && i == 2) Pilot.ScriptedMove = Vector2.zero;
                    yield return new WaitForEndOfFrame();
                    void Put(Vector3 p)
                    {
                        p = turn * (p - origin);
                        csv.Append(string.Format(CultureInfo.InvariantCulture, ",{0:F4},{1:F4},{2:F4}", p.x, p.y, p.z));
                    }
                    csv.Append(name).Append(',').Append(i).Append(',').Append(combat.CurrentClip);
                    Put(body.position);
                    Put(rig.Hips.position);
                    Put(rig.WristR.position);
                    Put(Sole(rig, rig.AnkleL, rig.ToesL));
                    Put(Sole(rig, rig.AnkleR, rig.ToesR));
                    Put(rig.ArmR.position);
                    Put(rig.Neck.position);
                    Put(rig.Head.position);
                    Put(rig.Head.position + rig.Head.rotation * Vector3.up * 0.2f);
                    var blade = presenter != null ? presenter.EquippedMesh : null;
                    Put(blade != null ? blade.transform.position : Vector3.zero);
                    Put(blade != null ? blade.transform.TransformPoint(Vector3.forward * blade.sharedMesh.bounds.max.z) : Vector3.zero);
                    Put(rig.Chest.position);
                    csv.Append('\n');
                    focus = new Vector3(body.position.x, focus.y, body.position.z);
                    if (tri != null && i % 2 == 0) tri.Capture($"{stem}-{name}-{i:000}.jpg", focus, heading, Views, 34f);
                }
                for (int i = 0; i < 60; i++) yield return null;
            }
            System.IO.File.WriteAllText(stem + ".csv", csv.ToString());
            tri?.Dispose();
            Application.Quit();
        }

        private static Vector3 Sole(CharacterRig rig, Transform ankle, Transform toes)
        {
            var best = ankle.position;
            foreach (var (bone, local) in rig.Contacts)
            {
                if (bone != ankle && bone != toes) continue;
                var p = bone.TransformPoint(local);
                if (p.y < best.y) best = p;
            }
            return best;
        }
    }
}
