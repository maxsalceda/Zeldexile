using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.UI;
using Zeldexile.World.Region;
using Zeldexile.World.Village;
using Object = UnityEngine.Object;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot path.png -zxitens": the picture of every item, as the inventory shows it, and the list of their names, for
    /// Docs/Itens-do-jogo (Tools/Itens/refaz.sh). Saves path-foto-(name)[-(hero)].png, path-lista.json, path-console,
    /// path-exclusivo and path-mochila. Every name is then typed in the console. Leaves with code 1 if a picture is missing
    /// or empty, if an item does not reach the bag, if a set said to be of one hero has models for both (or
    /// the opposite), if clothes have no model or if
    /// two weapons have the same one.
    /// </summary>
    internal static class ItemsCapture
    {
        [Serializable]
        private sealed class Photo
        {
            public string heroi, arquivo;
        }

        [Serializable]
        private sealed class Line
        {
            public string secao, drop, outro, nome, nome_kaya, nome_anahi, exclusivo;
            public List<Photo> fotos = new List<Photo>();
        }

        [Serializable]
        private sealed class Sheet
        {
            public string assinatura = ItemDirectory.Signature;
            public List<Line> itens = new List<Line>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxitens", Run);

        private static IEnumerator Run(string path)
        {
            var stem = Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(5f);
            var player = Object.FindAnyObjectByType<PlayerCharacter>();
            var console = Object.FindAnyObjectByType<DevConsole>();
            var hud = Object.FindAnyObjectByType<GameHud>();
            PlayerCharacter.Bottomless = true;
            var faults = 0;
            void Fault(string what)
            {
                faults++;
                Debug.LogError("[itens] " + what);
            }

            if (player == null || console == null || hud == null)
            {
                Debug.LogError("[itens] a captura precisa do vale e do herói.");
                Application.Quit(1);
                yield break;
            }

            foreach (var set in ArmorCatalog.All)
            {
                bool his = KayaBody.Outfit(HeroModel.Kaya, set.Id) != null, hers = KayaBody.Outfit(HeroModel.Anahi, set.Id) != null;
                var only = his == hers ? null : his ? Heroes.Kaya : Heroes.Anahi;
                if (only != ItemDirectory.OnlyFor(set)) Fault($"{set.Name}: há modelo para {(only == null ? "os dois ou nenhum" : only.Name)}, e a lista diz outra coisa (ItemDirectory.OnlyFor).");
            }

            // One weapon for each model: with the same one, only the attributes change.
            var shapes = WeaponCatalog.All.Where(w => w.Class != WeaponClass.Bow && w.Class != WeaponClass.Shield).ToDictionary(w => w, w => TravelGear.For(w).hand.vertices);
            foreach (var (one, points) in shapes)
                foreach (var (other, others) in shapes)
                    if (one != other && string.CompareOrdinal(one.Id, other.Id) < 0 && points.SequenceEqual(others)) Fault($"{one.Name} e {other.Name} têm o mesmo modelo.");
            foreach (var cls in new[] { WeaponClass.Bow, WeaponClass.Shield })
                if (WeaponCatalog.All.Count(w => w.Class == cls) > 1) Fault($"{WeaponCatalog.ClassName(cls)}: só há um modelo, e a lista tem mais de uma arma.");
            foreach (var one in Uniques.All)
                if (one.Weapon != null && WeaponCatalog.All.Contains(one.Weapon)) Fault($"{one.Name}: arma única com o modelo de {one.Weapon.Name}; ela precisa de um próprio.");

            var sheet = new Sheet();
            var studio = new GearStudio();
            var playing = Heroes.Current;
            foreach (var entry in ItemDirectory.All)
            {
                var line = new Line
                {
                    secao = entry.Shelf, drop = entry.Drop, outro = entry.OtherDrop ?? "", exclusivo = entry.Only?.Name ?? "", nome = entry.NameFor(entry.Only ?? Heroes.Kaya),
                    nome_kaya = entry.NameFor(Heroes.Kaya), nome_anahi = entry.NameFor(Heroes.Anahi)
                };
                sheet.itens.Add(line);
                var thing = entry.Make();
                // Clothes are cut for whoever wears them; the rest is the same in any hand.
                foreach (var hero in thing?.Armor != null ? Heroes.All : new[] { playing })
                {
                    if (entry.Only != null && entry.Only != hero) continue;
                    if (thing?.Armor != null && !Modelled(hero, thing.Armor)) Fault($"{entry.Drop} ({hero.Name}): roupa sem modelo; tire-a do catálogo (o nome nulo em ArmorCatalog) até ela ter um.");
                    var file = $"{Path.GetFileName(stem)}-foto-{entry.Drop}{(thing?.Armor != null ? "-" + hero.Id : "")}.png";
                    float covered;
                    // The hero changes and comes back within the same frame: nothing else in the game sees it.
                    Heroes.Pick(hero.Id);
                    try
                    {
                        covered = Save(Picture(studio, entry, thing), Path.Combine(Path.GetDirectoryName(stem), file));
                    }
                    catch (Exception e)
                    {
                        Debug.LogException(e);
                        covered = -1f;
                    }
                    finally { Heroes.Pick(playing.Id); }

                    if (covered < 0.01f) Fault($"{entry.Drop} ({hero.Name}): foto vazia ({covered:0.000}).");
                    line.fotos.Add(new Photo { heroi = thing?.Armor != null ? hero.Name : "", arquivo = file });
                }

                yield return null;
            }

            studio.Dispose();
            File.WriteAllText(stem + "-lista.json", JsonUtility.ToJson(sheet, true));
            Debug.Log($"[itens] {sheet.itens.Count} itens, {sheet.itens.Sum(l => l.fotos.Count)} fotos.");

            IEnumerator Shot(string name)
            {
                yield return new WaitForSecondsRealtime(0.4f);
                ScreenCapture.CaptureScreenshot($"{stem}-{name}.png");
                yield return new WaitForSecondsRealtime(0.4f);
            }

            // What the owner of the game types, seen on the screen.
            console.Toggle();
            foreach (var typed in new[] { "item macacao_arara_azul_anahi 1", "item espada 2", "item maca_silvestre 15", "item arco 6", "item machado", "item camisa_velha", "item raro 2" })
                console.Submit(typed);
            yield return Shot("console");
            console.Toggle();
            hud.ShowGear(true);
            yield return new WaitForSecondsRealtime(2.5f);
            yield return Shot("mochila");
            hud.ShowGear(false);

            // Every name, one by one.
            foreach (var entry in ItemDirectory.All)
            {
                foreach (var kind in new[] { GearKind.Weapon, GearKind.Bow, GearKind.Shield })
                    foreach (var carried in player.Gear.Items(kind).ToList()) player.RemoveWeapon(carried);
                var before = Carried(player, entry);
                console.Submit($"item {entry.Drop} 2");
                var came = Carried(player, entry) - before;
                if (came != 2) Fault($"item {entry.Drop} 2: chegaram {came}.");
                if (Time.frameCount % 8 == 0) yield return null;
            }

            var swords = player.Gear.Items(GearKind.Weapon).Count;
            int Laid() => Object.FindObjectsByType<World.WeaponPickup>().Count(p => p.Weapon != null && p.Weapon.Definition.Id == "espada_1");
            var laid = -Laid();
            console.Submit("item espada 9");
            var pouch = player.Gear.Slots(GearKind.Weapon);
            laid += Laid();
            if (player.Gear.Items(GearKind.Weapon).Count != pouch || laid != 9 - (pouch - swords)) Fault($"bolsa cheia: {laid} espadas no chão, bolsa com {player.Gear.Items(GearKind.Weapon).Count} de {pouch}.");
            Debug.Log($"[itens] {(faults == 0 ? "tudo certo" : faults + " falha(s)")}.");
            Application.Quit(faults == 0 ? 0 : 1);
        }

        /// <summary>There is a mesh of this very piece for the hero: clothes come into the game with their model.</summary>
        private static bool Modelled(HeroDefinition hero, ArmorPiece piece)
        {
            var table = new GameObject("Mesa de prova").transform;
            try { return KayaBody.LayOut(hero == Heroes.Anahi ? HeroModel.Anahi : HeroModel.Kaya, table, piece); }
            finally { Object.DestroyImmediate(table.gameObject); }
        }

        private static RenderTexture Picture(GearStudio studio, ItemEntry entry, DroppedItem thing)
        {
            if (entry.Kind == ItemKind.Arrows)
                return studio.Portrait(table => TravelGear.Piece("Flecha", table, Vector3.zero, Quaternion.identity).sharedMesh = TravelGear.Arrow(), Quaternion.Euler(0f, -42f, 0f) * Vector3.forward);
            if (entry.Kind == ItemKind.Bells)
                return studio.Portrait(table =>
                {
                    var bell = new GameObject("Guizo").transform;
                    bell.SetParent(table, false);
                    bell.localRotation = Quaternion.Euler(70f, 0f, 0f);
                    bell.gameObject.AddComponent<MeshFilter>().sharedMesh = CampCraft.PropMesh(CampCraft.Prop.Bell);
                    bell.gameObject.AddComponent<MeshRenderer>().sharedMaterial = VillageLife.PropPaint;
                }, Vector3.forward);
            Texture Ask() => studio.Icon(thing?.Weapon, thing?.Armor, thing?.Flask, entry.Goods);
            if (Ask() == null) studio.Develop(99);
            return Ask() as RenderTexture;
        }

        /// <summary>Writes the picture with its transparent ground and says how much of it is covered.</summary>
        private static float Save(RenderTexture picture, string file)
        {
            if (picture == null) return -1f;
            var flat = RenderTexture.GetTemporary(picture.width, picture.height, 0);
            var before = RenderTexture.active;
            Graphics.Blit(picture, flat);
            RenderTexture.active = flat;
            var read = new Texture2D(flat.width, flat.height, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0f, 0f, flat.width, flat.height), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(flat);
            var pixels = read.GetPixels32();
            File.WriteAllBytes(file, read.EncodeToPNG());
            Object.Destroy(read);
            return (float)pixels.Count(p => p.a > 128) / pixels.Length;
        }

        private static int Carried(PlayerCharacter player, ItemEntry entry)
        {
            if (entry.Kind == ItemKind.Arrows) return player.Arrows;
            if (entry.Kind == ItemKind.Bells) return player.Guizos;
            if (entry.Goods != null) return player.Count(entry.Goods);
            var one = entry.Make();
            if (one.Weapon != null) return player.Gear.Items(one.Weapon.Kind).Count(w => w.Definition == one.Weapon.Definition && w.Traits?.Unique == one.Weapon.Traits?.Unique);
            if (one.Flask != null)
                return player.Flasks.Concat(new[] { player.Belt(0), player.Belt(1) }).Count(f => f != null && f.Definition == one.Flask.Definition && f.Traits?.Unique == one.Flask.Traits?.Unique);
            return player.Wardrobe.Count(p => p.Set == one.Armor.Set && p.Slot == one.Armor.Slot && p.Traits?.Unique == one.Armor.Traits?.Unique);
        }
    }
}
