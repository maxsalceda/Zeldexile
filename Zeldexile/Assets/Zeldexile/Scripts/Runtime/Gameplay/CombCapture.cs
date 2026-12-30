using System.Collections;
using System.Linq;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.Player;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Village;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot path.png -zxpente": Chiquinha changes the hair of the hero, as a player would do it: the answers (path-01-pedido), each
    /// hairstyle of the hero from the front, the side and the back (path-02-(id)-1..3), and the hero back in the talk
    /// (path-03-fica). Leaves with code 1 when an answer is missing, when the head does not show what was picked, when the picture
    /// loses the hero, when what was only tried is kept or saved, when what was kept is lost, or when a hero without a choice is
    /// taken to the mirror.
    /// </summary>
    internal static class CombCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => BuildCapture.Register("-zxpente", Sequence);

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(4f);
            var world = RegionWorld.Current;
            var life = VillageLife.Current;
            var who = life != null ? life.Find("chiquinha") : null;
            var faults = 0;
            if (who == null)
            {
                Debug.LogError("ZXPENTE: falta a Chiquinha no vale.");
                Application.Quit(1);
                yield break;
            }

            Time.captureFramerate = 60;
            var hero = world.Player;
            var rig = world.Motor.GetComponent<CharacterAnimator>().Rig.GetComponent<KayaRig>();
            var cam = Camera.main;

            void Check(bool fine, string what)
            {
                Debug.Log($"ZXPENTE {(fine ? "ok" : "FALHA")}: {what}");
                if (!fine) faults++;
            }
            IEnumerator Frames(int count) { for (var i = 0; i < count; i++) yield return null; }
            IEnumerator Shot(string name)
            {
                ScreenCapture.CaptureScreenshot($"{stem}-{name}.png");
                yield return Frames(2);
            }
            string Worn() => string.Join("+", rig.Pieces.Where(id => id.Contains("cabelo") && rig.Renderer(id).enabled));
            string Saved()
            {
                var kept = new SavedHero();
                hero.Save(kept);
                return kept.hair;
            }
            IEnumerator Say(string label)
            {
                for (var i = 0; i < 900 && life.Talk != null && (!life.Talk.Complete || life.Blinking || life.Talk.Choices.Count == 0); i++) yield return null;
                var k = life.Talk != null ? life.Talk.Choices.FindIndex(c => c.label.StartsWith(label)) : -1;
                Check(k >= 0, $"a conversa oferece “{label}”");
                if (k < 0) yield break;
                life.Talk.Choose(k);
                yield return Frames(80);
            }
            IEnumerator Meet()
            {
                var (u, v, _) = Encampment.Braider.At(0.35f, 1.45f);
                world.Motor.StandAt(world.WorldAt(u, v, 0.06f), Encampment.Braider.Yaw + 180f);
                yield return Frames(40);
                life.Meet(who, hero);
                yield return Frames(80);
            }
            void Seen(string style)
            {
                var head = cam.WorldToViewportPoint(rig.Bones["Head"].position + Vector3.up * 0.1f);
                var hips = cam.WorldToViewportPoint(rig.Bones["Hips"].position);
                Check(head.z > 0f && head.x > 0.12f && head.x < 0.60f && head.y > 0.5f && head.y < 0.97f && hips.y > -0.05f, $"{style}: ela está no quadro, à esquerda do painel ({head.x:F2} {head.y:F2}, quadril {hips.y:F2})");
                var from = cam.transform.position;
                var to = rig.Bones["Head"].position + Vector3.up * 0.08f - from;
                Check(!Physics.Raycast(from, to.normalized, out var hit, to.magnitude - 0.25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), $"{style}: nada entre a câmera e o rosto ({(hit.collider != null ? hit.collider.name : "livre")})");
            }

            AtmosphereController.Current.Set(10f, WeatherKind.Clear);
            yield return Frames(60);
            yield return Meet();
            for (var i = 0; i < 900 && !life.Talk.Complete; i++) yield return null;
            yield return Shot("01-pedido");
            yield return Say("Quero mudar o cabelo");
            if (!Hairstyles.HasChoice(Heroes.Current))
            {
                Check(life.Talk != null && !life.Talk.Styling, "quem só tem um penteado fica na conversa");
                yield return Shot("02-sem-escolha");
                Finish();
                yield break;
            }

            Check(life.Talk.Styling && HairShot.On, "o herói vai para o lado do espelho");
            var first = hero.Hair;
            var second = Hairstyles.Of(Heroes.Current).First(s => s != first);
            foreach (var style in new[] { first, second })
            {
                yield return Say(style.Name);
                for (var i = 0; i < 900 && !life.Talk.Complete; i++) yield return null;
                Check(rig.HairStyle == style.Id && Worn().Length > 0 && Worn().Contains("+") == false && Worn().Contains("solto") == (style.File != null), $"a cabeça mostra {style.Name} ({Worn()})");
                Check(rig.Hair != null && rig.Hair.enabled && rig.GetComponents<HairChains>().Count(h => h.enabled) == 1, "só um cabelo se move");
                Check(Saved() == first.Id, "o que só foi experimentado não vai para a jornada");
                var way = style == first ? 1f : -1f;
                for (var shot = 1; shot <= 3; shot++)
                {
                    Seen(style.Name);
                    yield return Shot($"02-{style.Id}-{shot}");
                    for (var i = 0; i < 52; i++)
                    {
                        HairShot.Circle(way, 1f / 60f);
                        yield return null;
                    }
                    yield return Frames(40);
                }
            }

            life.Talk.Rise(false);
            yield return Frames(120);
            Check(hero.Hair == first && rig.HairStyle == first.Id && !life.Talk.Styling && !HairShot.On, "voltar deixa o cabelo como estava");
            yield return Say("Quero mudar o cabelo");
            yield return Say(second.Name);
            life.Leave();
            yield return Frames(30);
            Check(hero.Hair == first && rig.HairStyle == first.Id && !HairShot.On, "ir embora no meio deixa o cabelo como estava");

            yield return Meet();
            yield return Say("Quero mudar o cabelo");
            yield return Say(second.Name);
            yield return Say("Ficar assim");
            Check(hero.Hair == second && rig.HairStyle == second.Id && Saved() == second.Id, "o escolhido fica e vai para a jornada");
            Check(life.Talk != null && !life.Talk.Styling && life.Talk.Choices.Count > 0, "a conversa continua");
            yield return Frames(70);
            yield return Shot("03-fica");
            life.Leave();
            yield return Frames(70);
            yield return Shot("04-depois");

            var back = new SavedHero();
            hero.Save(back);
            back.hair = "";
            hero.Restore(back);
            yield return Frames(4);
            Check(hero.Hair == first && rig.HairStyle == first.Id, "jornada antiga, sem penteado, começa com o de sempre");
            back.hair = second.Id;
            hero.Restore(back);
            yield return Frames(4);
            Check(hero.Hair == second && rig.HairStyle == second.Id, "a jornada devolve o penteado");
            Finish();

            void Finish()
            {
                Debug.Log($"ZXPENTE: {faults} falha(s).");
                Application.Quit(faults == 0 ? 0 : 1);
            }
        }
    }
}
