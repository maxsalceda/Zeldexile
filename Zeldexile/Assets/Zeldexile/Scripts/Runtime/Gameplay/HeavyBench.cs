using System;
using System.Collections;
using System.Globalization;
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
    /// The camera stays where the blow started, so a foot that slides shows. Every frame goes to golpe.csv (hips,
    /// right hand and the lowest point of each sole); with "-zxtri", three matched views every other frame.
    /// </summary>
    internal static class HeavyBench
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxpesado", Sequence);

        private const int Length = 168;
        private static readonly TriView.View[] Views = { new(-90f, 3f, 4.6f), new(148f, 6f, 4.4f), new(0f, 8f, 4.4f) };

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
            var tri = TriView.Open();
            var stem = System.IO.Path.ChangeExtension(path, null);
            var csv = new StringBuilder("seg,frame,clip,x,y,z,hipx,hipy,hipz,handx,handy,handz,lx,ly,lz,rx,ry,rz\n");

            // The first press draws the sword and the blow follows; let that one pass.
            Pilot.ScriptedHeavyPress = Pilot.ScriptedHeavyRelease = true;
            for (int i = 0; i < 420; i++) yield return null;
            foreach (var moving in new[] { false, true })
            {
                var name = moving ? "correndo" : "parado";
                if (moving)
                {
                    Pilot.ScriptedMove = new Vector2(0f, 1f);
                    for (int i = 0; i < 70; i++) yield return null;
                }
                var body = combat.transform;
                var focus = body.position + Vector3.up * 0.95f + body.forward * (moving ? 0.6f : 0.3f);
                var heading = body.eulerAngles.y;
                var origin = body.position;
                var turn = Quaternion.Inverse(Quaternion.Euler(0f, heading, 0f));
                Pilot.ScriptedHeavyPress = Pilot.ScriptedHeavyRelease = true;
                for (int i = 0; i < Length; i++)
                {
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
                    csv.Append('\n');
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
