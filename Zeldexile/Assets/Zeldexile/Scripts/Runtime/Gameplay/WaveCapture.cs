using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.World;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot onda.png -zxheroi anahi -zxonda": the power of the whole Traje do Jacarandá, with the real run button. Saves onda-terra-N (the
    /// game's camera), -lado-N, -lago-N, -longe-N, -estouro-01..10 and -emerge-N; exits with code 1 if she runs as a wave without the whole outfit,
    /// sinks while the button is held, does not swim after it, or if the breaking wave misses at 2.5 m or reaches 4.5 m.
    /// </summary>
    internal static class WaveCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxonda", Sequence);

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(4f);
            var world = RegionWorld.Current;
            var cam = Camera.main;
            var hero = world != null ? world.Motor : null;
            if (hero == null || cam == null || hero.CameraRig == null)
            {
                Debug.LogError("Onda: faltam o vale, a heroína ou a câmera.");
                Application.Quit(1);
                yield break;
            }

            var player = world.Player;
            var rig = hero.CameraRig;
            var failures = 0;
            void Check(bool ok, string what)
            {
                Debug.Log((ok ? "Onda: " : "ERRO: onda: ") + what);
                if (!ok) failures++;
            }

            foreach (var other in new List<EnemyBrain>(EnemyBrain.Active)) other.enabled = false;
            World.Atmosphere.AtmosphereController.Current.Set(10.5f, WeatherKind.Clear);
            Time.captureFramerate = 60;
            var end = new WaitForEndOfFrame();

            // A lens of its own when "from" is given, seen from her: right, up, ahead.
            IEnumerator Shot(string name, Vector3? from = null)
            {
                yield return end;
                if (from.HasValue)
                {
                    var t = hero.transform;
                    var eye = t.position + t.right * from.Value.x + Vector3.up * from.Value.y + t.forward * from.Value.z;
                    var held = (cam.transform.position, cam.transform.rotation, cam.fieldOfView);
                    cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(t.position + Vector3.up * 0.8f - eye));
                    cam.fieldOfView = 45f;
                    var texture = new RenderTexture(Screen.width, Screen.height, 24);
                    cam.targetTexture = texture;
                    cam.Render();
                    RenderTexture.active = texture;
                    var picture = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
                    picture.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
                    cam.targetTexture = null;
                    RenderTexture.active = null;
                    (cam.transform.position, cam.transform.rotation, cam.fieldOfView) = held;
                    System.IO.File.WriteAllBytes(stem + "-" + name + ".png", picture.EncodeToPNG());
                    Object.Destroy(texture);
                    Object.Destroy(picture);
                }
                else ScreenCapture.CaptureScreenshot(stem + "-" + name + ".png");
                yield return null;
            }

            IEnumerator Aim(float yaw)
            {
                for (var i = 0; i < 6; i++)
                {
                    PlayerInputReader.ScriptedLook = new Vector2(Mathf.DeltaAngle(rig.Yaw, yaw), rig.Pitch - 14f) / 1.6f;
                    yield return null;
                    PlayerInputReader.ScriptedLook = Vector2.zero;
                    yield return null;
                }
            }

            void Run(bool on)
            {
                PlayerInputReader.ScriptedMove = on ? Vector2.up : Vector2.zero;
                PlayerInputReader.ScriptedSprint = on;
            }

            IEnumerator Frames(int n)
            {
                for (var i = 0; i < n; i++) yield return null;
            }

            // From the middle of the lake to the west, the first dry ground; from there she runs east over the deepest water.
            const float V = 446f;
            var shore = 840f;
            while (shore > 200f && world.WorldAt(shore, V).y < world.Origin.y + 0.35f) shore -= 1f;
            shore -= 7f;
            Vector3 start = world.WorldAt(shore, V, 0.05f);
            Debug.Log($"Onda: margem em u {shore:F0}, a {start.y - world.Origin.y:F1} m do lago");

            hero.StandAt(start, 90f);
            yield return Aim(90f);
            yield return Frames(30);
            foreach (var slot in Armor.Slots)
                if (slot != ArmorSlot.Hands) player.Wear(new ArmorPiece(ArmorCatalog.Jacaranda, slot));
            yield return Frames(5);
            Run(true);
            var early = false;
            for (var i = 0; i < 25; i++)
            {
                yield return null;
                early |= hero.Waving;
            }

            Run(false);
            Check(!early, "com quatro peças ela só corre");
            player.Wear(new ArmorPiece(ArmorCatalog.Jacaranda, ArmorSlot.Hands));
            player.Mana.Refill();
            hero.StandAt(start, 90f);
            yield return Frames(40);

            var before = player.Mana.Current;
            Run(true);
            for (var i = 1; i <= 6; i++)
            {
                yield return Frames(4);
                yield return Shot("vira-" + i, new Vector3(3.6f, 1.5f, 1.6f));
            }

            Check(hero.Waving, "com as cinco peças a corrida vira onda");
            yield return Frames(20);
            var seen = 0;
            foreach (var part in hero.GetComponentsInChildren<SkinnedMeshRenderer>()) if (part.enabled && !part.forceRenderingOff) seen++;
            Check(seen == 0, $"o corpo dela virou a onda ({seen} peças ainda à vista)");
            yield return Shot("terra-1");
            yield return Shot("lado-1", new Vector3(4.6f, 1.5f, 1.2f));
            int swam = 0, over = 0;
            float low = 9f, high = -9f, fastest = 0f;
            for (var i = 0; i < 330; i++)
            {
                yield return null;
                if (i % 60 == 20 && i > 60) yield return Shot("lago-" + i / 60);
                if (i == 150) yield return Shot("lado-2", new Vector3(4.6f, 1.5f, 1.2f));
                if (i == 190) yield return Shot("lado-3", new Vector3(-2.2f, 1.3f, 4.4f));
                if (i == 230) yield return Shot("longe-1", new Vector3(9f, 5f, -7f));
                var bed = world.GroundY(hero.transform.position);
                if (bed > world.Origin.y - 1.6f) continue;
                over++;
                if (hero.Current == PlayerMotor.State.Swimming) swam++;
                if (i < 60) continue;
                var off = hero.Feet.y - world.Origin.y;
                low = Mathf.Min(low, off);
                high = Mathf.Max(high, off);
                fastest = Mathf.Max(fastest, new Vector3(hero.Velocity.x, 0f, hero.Velocity.z).magnitude);
            }

            Check(over > 120 && swam == 0, $"{over} quadros sobre água funda, {swam} nadando");
            Check(low > -0.12f && high < 0.2f, $"os pés ficam de {low * 100f:F0} a {high * 100f:F0} cm do espelho d'água");
            Check(player.Mana.Current < before - 10f, $"a onda gastou {before - player.Mana.Current:F0} de mana; {fastest:F1} m/s");
            var broke = 0f;
            void Heard(float seconds) => broke = seconds;
            hero.WaveBroke += Heard;
            yield return Shot("rastro-lago", new Vector3(1.5f, 3.2f, -14f));
            Run(false);
            yield return Frames(6);
            Check(broke > 1f, "ao soltar o botão a onda estoura");
            yield return Shot("lago-estouro-1");
            yield return Frames(8);
            yield return Shot("lago-estouro-2", new Vector3(4f, 3f, -5f));
            yield return Frames(120);
            Check(hero.Current == PlayerMotor.State.Swimming, "depois do estouro ela nada");

            player.Mana.Refill();
            Run(true);
            for (var i = 1; i <= 4; i++)
            {
                yield return Frames(6);
                yield return Shot("emerge-" + i, new Vector3(4f, 1.2f, 1f));
            }

            yield return Frames(20);
            Check(hero.Waving && hero.IsGrounded && hero.Feet.y > world.Origin.y - 0.15f, "nadando, o botão a põe de pé sobre a água");
            var left = player.Mana.Current;
            player.Mana.Spend(left - 1f);
            broke = 0f;
            yield return Frames(120);
            Check(!hero.Waving && broke == 0f, "sem mana a onda some sem estourar");
            Run(false);
            yield return Frames(10);

            // The blow, on dry ground: one goblin inside the ring and one outside it.
            player.Mana.Refill();
            hero.StandAt(start, 270f);
            yield return Aim(270f);
            yield return Frames(30);
            Run(true);
            yield return Frames(70);
            var ahead = hero.transform;
            EnemyBrain Stand(float away, float turn)
            {
                var spot = ahead.position + ahead.forward * 0.9f + Quaternion.Euler(0f, turn, 0f) * ahead.right * away;
                var goblin = GoblinCamp.Spawn(world.transform, world.WorldAt(spot.x - world.Origin.x, spot.z - world.Origin.z, 0.03f), 0f, null, EnemyTier.Blue);
                goblin.enabled = false;
                return goblin;
            }

            yield return Shot("rastro-terra", new Vector3(1.2f, 2.6f, -9f));
            EnemyBrain near = Stand(2.2f, 0f), behind = Stand(2.2f, 200f), far = Stand(5.2f, 25f);
            yield return Frames(2);
            float Life(EnemyBrain e) => e == null ? 0f : e.GetComponent<Health>().Current;
            float nearLife = Life(near), behindLife = Life(behind), farLife = Life(far);
            var ring = Vector3.zero;
            void Where(float _) => ring = hero.Feet;
            hero.WaveBroke += Where;
            Run(false);
            for (var i = 1; i <= 16; i++)
            {
                yield return Frames(3);
                yield return Shot("estouro-" + i.ToString("00"), new Vector3(3.0f, 2.4f, 5.2f));
            }

            var whole = true;
            yield return Frames(20);
            foreach (var part in hero.GetComponentsInChildren<SkinnedMeshRenderer>())
                whole &= !part.forceRenderingOff && (part.sharedMaterials.Length == 0 || part.sharedMaterials[0] == null || part.sharedMaterials[0].shader.name != "Zeldexile/WaterBody");
            Check(whole, "o corpo voltou inteiro da água");
            yield return Shot("voltou", new Vector3(1.6f, 1.4f, 2.6f));

            float Away(EnemyBrain e) => e == null ? 0f : Vector3.Distance(new Vector3(e.transform.position.x, ring.y, e.transform.position.z), ring);
            Check(Life(near) < nearLife && Life(behind) < behindLife, $"o estouro tirou {nearLife - Life(near):F0} e {behindLife - Life(behind):F0} de vida de quem estava perto");
            Check(Life(far) >= farLife, $"quem estava a {Away(far):F1} m não foi atingido");
            yield return Shot("rastro-seca", new Vector3(1.2f, 2.6f, -9f));
            foreach (var hour in new[] { 17.6f, 22f })
            {
                World.Atmosphere.AtmosphereController.Current.Set(hour, WeatherKind.Clear);
                player.Mana.Refill();
                hero.StandAt(start, 90f);
                yield return Aim(90f);
                yield return Frames(20);
                Run(true);
                yield return Frames(150);
                yield return Shot("hora-" + (int)hour);
                yield return Shot("hora-" + (int)hour + "-lado", new Vector3(4.6f, 1.5f, 1.2f));
                Run(false);
                yield return Frames(60);
            }

            World.Atmosphere.AtmosphereController.Current.Set(10.5f, WeatherKind.Clear);
            hero.WaveBroke -= Where;
            hero.WaveBroke -= Heard;
            // One breath, with the whole outfit and without one piece of it.
            hero.StandAt(world.Origin + new Vector3(shore + 75f, 0.3f, V), 90f);
            yield return Frames(60);
            PlayerInputReader.ScriptedLift = -1f;
            yield return Frames(90);
            var full = hero.Breath.Air;
            yield return Frames(120);
            var spent = full - hero.Breath.Air;
            player.TakeOff(ArmorSlot.Hands);
            full = hero.Breath.Air;
            yield return Frames(120);
            var plain = full - hero.Breath.Air;
            Check(hero.Diving && spent > 0f && Mathf.Abs(plain / spent - WaveRun.BreathFactor) < 0.5f, $"com o traje o fôlego dura {plain / Mathf.Max(1e-5f, spent):F1} vezes mais");
            Application.Quit(failures == 0 ? 0 : 1);
        }
    }
}
