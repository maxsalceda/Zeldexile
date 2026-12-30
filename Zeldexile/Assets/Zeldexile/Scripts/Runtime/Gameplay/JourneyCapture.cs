using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.UI;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot path.png -zxsalvar -zxparte guardar": starts a journey from the title, changes a bit of everything, saves
    /// and leaves. The same with "-zxparte voltar", in another run of the game, continues it and compares. Saves
    /// path-menu, path-escolha, path-antes, path-aviso, path-mochila, then path-continuar, path-pergunta, path-desiste,
    /// path-depois, path-bau and path-renasce; leaves with code 1 if anything did not come back. The journey lives in the
    /// folder path-jornada, never in the player's own. "-zxheroi anahi" in the first run chooses her; the second one goes
    /// without it, so whoever stands in the valley came from the file.
    /// </summary>
    internal static class JourneyCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxsalvar", Run);

        private static IEnumerator Run(string path)
        {
            var stem = Path.ChangeExtension(path, null);
            var expected = stem + "-esperado.json";
            var args = Environment.GetCommandLineArgs();
            var at = Array.IndexOf(args, "-zxparte");
            var back = at >= 0 && at + 1 < args.Length && args[at + 1] == "voltar";

            IEnumerator Shot(string name)
            {
                yield return null;
                ScreenCapture.CaptureScreenshot($"{stem}-{name}.png");
                yield return new WaitForSecondsRealtime(0.4f);
            }

            var wrong = new List<string>();
            var hero = BuildCapture.Hero ?? Heroes.Kaya.Id;
            yield return new WaitForSecondsRealtime(1f);
            var title = UnityEngine.Object.FindAnyObjectByType<ExzelTitle>();
            title.Skip();
            yield return new WaitForSecondsRealtime(1.5f);
            if (!back)
            {
                yield return Shot("menu");
                title.ChooseNew();
                if (title.Asking) title.ChooseNew();
                yield return BuildCapture.Until(() => title.Choosing, 60f);
                if (!title.Choosing) wrong.Add("a página de escolha do herói não ficou pronta em 60 s");
                yield return Shot("escolha");
                title.ChooseHero(hero);
            }
            else
            {
                yield return Shot("continuar");
                if (!title.CanContinue) wrong.Add("o menu não ofereceu Continuar");
                title.ChooseNew();
                yield return new WaitForSecondsRealtime(0.3f);
                yield return Shot("pergunta");
                // As far as the heroes, and back: nothing of the journey may have moved.
                title.ChooseNew();
                yield return BuildCapture.Until(() => title.Choosing, 60f);
                if (!title.Choosing) wrong.Add("a página de escolha do herói não ficou pronta em 60 s");
                yield return Shot("desiste");
                title.ChooseBack();
                yield return new WaitForSecondsRealtime(0.7f);
                if (!File.Exists(JourneyFile.FilePath)) wrong.Add("desistir de um jogo novo tirou a jornada do lugar");
                title.ChooseContinue();
            }

            yield return BuildCapture.Until(() => RegionWorld.Current != null, 120f);
            var world = RegionWorld.Current;
            if (world == null || world.Player == null || world.Journey == null)
            {
                foreach (var line in wrong) Debug.LogError("Salvamento: " + line);
                Debug.LogError("Salvamento: o vale não abriu em 120 s");
                Application.Quit(1);
                yield break;
            }

            if (!back)
            {
                yield return new WaitForSecondsRealtime(3f);
                if (JourneyProof.Body(world) != hero) wrong.Add($"escolhi {hero} e o corpo no vale é {JourneyProof.Body(world)}");
                yield return JourneyProof.Live(world);
                yield return new WaitForSecondsRealtime(3f);
                yield return Shot("antes");
                // What the frame pays; the disk is written on another thread.
                var watch = System.Diagnostics.Stopwatch.StartNew();
                world.Journey.Write();
                Debug.Log($"Salvamento: o quadro parou {watch.Elapsed.TotalMilliseconds:0.0} ms na primeira vez");
                yield return new WaitForSecondsRealtime(0.5f);
                watch.Restart();
                world.Journey.Write();
                Debug.Log($"Salvamento: o quadro parou {watch.Elapsed.TotalMilliseconds:0.0} ms nas seguintes");
                yield return new WaitForSecondsRealtime(1.1f);
                yield return Shot("aviso");
                UnityEngine.Object.FindAnyObjectByType<GameHud>().ShowPouch(true);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot("mochila");
                if (world.Journey.Trouble != null || float.IsNegativeInfinity(world.Journey.SavedAt)) wrong.Add("não salvou: " + world.Journey.Trouble);
                File.WriteAllText(expected, JsonUtility.ToJson(world.Journey.Collect(), true));
            }
            else
            {
                var before = JsonUtility.FromJson<JourneyData>(File.ReadAllText(expected));
                wrong.AddRange(JourneyProof.Differences(before, world.Journey.Collect()).Select(d => "ao abrir: " + d));
                hero = before.hero.body;
                if (JourneyProof.Body(world) != hero) wrong.Add($"a jornada é de {hero} e o corpo no vale é {JourneyProof.Body(world)}");
                yield return new WaitForSecondsRealtime(4f);
                yield return Shot("depois");
                wrong.AddRange(JourneyProof.Differences(before, world.Journey.Collect()).Select(d => "4 s depois: " + d));

                // The chest stands open and empty.
                var chest = UnityEngine.Object.FindObjectsByType<TrialChest>().FirstOrDefault(c => c.Opened);
                if (chest == null) wrong.Add("nenhum baú ficou aberto");
                else
                {
                    var lens = new GameObject("Olho do baú").AddComponent<Camera>();
                    lens.CopyFrom(Camera.main);
                    lens.depth = 50;
                    lens.fieldOfView = 42f;
                    lens.nearClipPlane = 0.05f;
                    var spot = chest.transform.position;
                    var front = -chest.transform.forward;
                    world.Motor.StandAt(spot + front * 2.6f + chest.transform.right * 1.6f, 0f);
                    lens.transform.position = spot + front * 2.1f + chest.transform.right * 0.7f + Vector3.up * 1.2f;
                    lens.transform.LookAt(spot + Vector3.up * 0.15f);
                    var hud = UnityEngine.Object.FindAnyObjectByType<GameHud>();
                    hud.CaptureWithoutUI = true;
                    yield return new WaitForSecondsRealtime(1.2f);
                    yield return Shot("bau");
                    hud.CaptureWithoutUI = false;
                    UnityEngine.Object.Destroy(lens.gameObject);
                }

                // The Blood Moon still brings back creatures, fruit and firewood; chests and little bells stay as they are.
                var sky = AtmosphereController.Current;
                sky.Sleep((float)(BloodMoon.PeriodDays * 24.0 * (Math.Floor(sky.Clock.TotalHours / (BloodMoon.PeriodDays * 24.0)) + 1) - sky.Clock.TotalHours) + 10f);
                yield return new WaitForSecondsRealtime(2f);
                var after = world.Journey.Collect();
                if (after.fallen.Count > 0) wrong.Add($"{after.fallen.Count} criatura(s) não voltaram na Lua de Sangue");
                if (after.gathered.Count > 0) wrong.Add($"{after.gathered.Count} coleta(s) não renasceram na Lua de Sangue");
                if (after.chests.Count != before.chests.Count || after.bells.Count != before.bells.Count) wrong.Add("baús ou guizos mudaram na Lua de Sangue");
                if (after.hidden.Count != before.hidden.Count || before.hidden.Count == 0) wrong.Add("as peças escondidas mudaram na Lua de Sangue");
                var fruit = MaterialPickup.Active.Where(p => p != null && before.gathered.Contains(p.name)).OrderBy(p => p.name, StringComparer.Ordinal).FirstOrDefault();
                if (fruit != null)
                {
                    world.Motor.StandAt(fruit.transform.position + new Vector3(0.9f, 0.1f, 0.9f), 225f);
                    UnityEngine.Object.FindAnyObjectByType<ThirdPersonCamera>().Face(225f);
                    yield return new WaitForSecondsRealtime(2f);
                    yield return Shot("renasce");
                }
                else wrong.Add("a fruta colhida não voltou");
            }

            foreach (var line in wrong) Debug.LogError("Salvamento: " + line);
            Debug.Log($"Salvamento: {(back ? "voltar" : "guardar")}, {Heroes.Find(hero).Name}{(back && BuildCapture.Hero != null ? " (pedido na linha de comando, não prova o arquivo)" : "")}, {wrong.Count} diferença(s), arquivo de {new FileInfo(JourneyFile.FilePath).Length / 1024f:0.0} KB");
            Application.Quit(wrong.Count == 0 ? 0 : 1);
        }
    }

    /// <summary>A short life for a journey to keep, and the comparison of two journeys, for the capture and the tests.</summary>
    internal static class JourneyProof
    {
        /// <summary>Picks, fights, opens, meets, buys, eats and gets hurt, and ends inside a house, by a bed.</summary>
        internal static IEnumerator Live(RegionWorld world)
        {
            var hero = world.Player;
            var motor = world.Motor;
            var village = world.Village;
            var dice = new System.Random(7);
            var items = new ItemDropTable(dice);

            // Things in the bag, with attributes of their own.
            hero.AddSolares(137);
            hero.AddArrows(12);
            hero.AddGuizos(1);
            hero.UpgradePouch(GearKind.Weapon);
            for (var i = 0; i < 4; i++) hero.AddSpiritOrb();
            hero.Pray(true);
            var bow = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Bow, 2));
            ItemForge.Raise(bow, ItemRarity.Rare, dice, 3);
            hero.GiveWeapon(bow, equip: true);
            var spear = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Spear, 1));
            WeaponCatalog.RollModifier(spear, dice, true);
            hero.GiveWeapon(spear, equip: true);
            spear.Worn(spear.MaxDurability * 0.43f, 0f);
            // One weapon in each hand.
            var sword = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 3));
            ItemForge.Raise(sword, ItemRarity.Magic, dice, 3);
            hero.GiveWeapon(sword, equip: true);
            hero.GiveArmor(Uniques.Find("gibao_do_misterioso").Forge().Armor);
            var second = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 1));
            hero.GiveWeapon(second);
            hero.Equip(second, true);
            foreach (var slot in new[] { ArmorSlot.Head, ArmorSlot.Body, ArmorSlot.Hands, ArmorSlot.Feet })
            {
                var piece = new ArmorPiece(ArmorCatalog.Cowhand, slot, 1);
                ItemForge.Raise(piece, slot == ArmorSlot.Head ? ItemRarity.Magic : ItemRarity.Rare, dice, 2);
                hero.GiveArmor(piece, wear: slot != ArmorSlot.Body);
            }
            // In one garment, with the place of the legs closed.
            if (Heroes.Current == Heroes.Anahi) hero.GiveArmor(new ArmorPiece(ArmorCatalog.BlueMacaw, ArmorSlot.Legs, 1), wear: true);
            // One flask of another kind in use, the other place empty, and one left on the ground.
            var gourd = new FlaskItem(FlaskCatalog.Find("cabaca_mel"), 2);
            ItemForge.Raise(gourd, ItemRarity.Rare, dice, 2);
            hero.GiveFlask(gourd);
            hero.Fasten(gourd, 0);
            hero.Cook(new[] { MaterialCatalog.Find("maca"), MaterialCatalog.Find("cogumelo") }, true);
            hero.Food.Add(new CookedDish { Name = "Paçoca do tropeiro", Kind = DishKind.Food, HealPoints = 8, Effect = FoodEffect.Mighty, Level = 2, DurationSeconds = 300 });
            hero.Eat(hero.Food[hero.Food.Count - 1]);

            // Fruit from the ground.
            var fruit = MaterialPickup.Active.Where(p => p != null && world.IsHarvest(p)).OrderBy(p => p.name, StringComparer.Ordinal).Take(3).ToArray();
            foreach (var one in fruit)
            {
                motor.StandAt(one.transform.position + Vector3.up * 0.1f, 0f);
                MaterialPickup.CollectAround(hero, 1.8f);
                yield return null;
            }

            // The village: somebody met, something asked, a little bell found.
            if (village != null)
            {
                village.People[0].Met = true;
                village.People[2].Forgot = true;
                village.Quests.Accept(QuestCatalog.All[0]);
                village.Quests.Witnessed(QuestCatalog.Bell);
                village.Bells[1].Interact(hero);
                village.Bells.RemoveAt(1);
            }

            // Two of the hidden pieces.
            if (HiddenOutfit.Current != null)
                foreach (var id in new[] { HiddenSites.OnRock, HiddenSites.InHand })
                {
                    var piece = HiddenOutfit.Current.Pieces.First(p => p.Site.Id == id);
                    motor.StandAt(piece.transform.position + Vector3.up * 0.2f, 0f);
                    piece.Interact(hero);
                    yield return null;
                }

            // The guardian falls and the sword leaves its stone.
            if (StoneSword.Current != null && StoneSword.Current.Blade != null)
            {
                var oath = StoneSword.Current;
                oath.Guardian.Health.TakeDamage(999999f, Element.None, true);
                motor.StandAt(oath.transform.position + Vector3.up * 0.1f, oath.transform.eulerAngles.y);
                yield return null;
                oath.Interact(hero);
                for (var t = 0f; t < 8f && oath.Busy; t += Time.deltaTime) yield return null;
            }

            // Two creatures fall and leave things behind.
            foreach (var family in new[] { EnemyFamily.Goblin, EnemyFamily.Slime })
            {
                var enemy = EnemyBrain.Active.First(e => e.Family == family && !e.Health.IsDead);
                motor.StandAt(enemy.transform.position + new Vector3(1.5f, 0.3f, 1.5f), 0f);
                enemy.Health.TakeDamage(9999f, Element.None, true);
                yield return null;
            }
            LootDropper.Place(items.Create(2, 3, ItemRarity.Rare), motor.Feet + Vector3.up * 0.4f);
            LootDropper.Place(items.Create(1, ItemDropTable.FlaskPlace, ItemRarity.Magic), motor.Feet + new Vector3(0.8f, 0.4f, 0f));

            // One scarecrow in pieces, and another that has just let go of its moon rust.
            var figures = Scarecrow.All.OrderBy(f => f.State.Seed).ToArray();
            figures[0].Struck(Vector3.forward, figures[0].transform.position + Vector3.up, true, true, 1f);
            figures[1].Struck(Vector3.forward, figures[1].transform.position + Vector3.up, true, false, 1f);

            // A chest, and a rest until the evening.
            var house = world.Houses.First(h => h.Chests.Count > 0 && h.Beds.Count > 0);
            var chest = house.Chests[0];
            motor.StandAt(chest.transform.position - chest.transform.forward * 1.1f, 0f);
            chest.Interact(hero);
            AtmosphereController.Current.Sleep(8.6f);

            hero.Health.TakeDamage(9f, Element.None, true);
            hero.Drink(0);
            hero.Loosen(1);
            // Out of order and with holes, as a player leaves them.
            hero.MoveInBag(MaterialCatalog.Find("lenha"), 47);
            hero.MoveInBag(hero.Wardrobe[0], 30);
            // By the bed, on whatever floor it stands.
            var bed = house.Beds[0].transform.position;
            var feet = bed;
            for (var i = 0; i < 40; i++)
            {
                var a = i * 2.4f;
                feet = bed + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * (0.9f + i * 0.04f);
                if (Physics.Raycast(feet + Vector3.up * 0.6f, Vector3.down, out var floor, 1.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) feet.y = floor.point.y;
                if (motor.FitsAt(feet)) break;
            }
            motor.StandAt(feet, 200f);
            var view = UnityEngine.Object.FindAnyObjectByType<ThirdPersonCamera>();
            if (view != null) view.Face(200f);
        }

        /// <summary>Whose meshes the player is made of, by the names in the model's own file.</summary>
        internal static string Body(RegionWorld world)
        {
            foreach (var skin in world.Player.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var model in HeroModel.All)
                    if (skin.name.StartsWith(model.Meshes + "_", StringComparison.Ordinal)) return model.Id;
            return "de outro modelo";
        }

        /// <summary>What the body recovers and the clock spends between the two readings may differ by this much.</summary>
        private static readonly Dictionary<string, double> Slack = new Dictionary<string, double>
        {
            { "playedSeconds", 60 }, { "totalHours", 1 }, { "wetness", 1 }, { "effectSeconds", 60 }, { "life", 40 }, { "mana", 40 }, { "stored", 0.6 },
            { "x", 0.15 }, { "y", 0.15 }, { "z", 0.15 }, { "heading", 1 }
        };

        /// <summary>Every field that is not the same in both, in words.</summary>
        internal static List<string> Differences(JourneyData a, JourneyData b)
        {
            var found = new List<string>();
            Compare(a, b, "", null, found);
            return found;
        }

        private static void Compare(object a, object b, string path, string field, List<string> found)
        {
            if (field == "savedAt") return;
            if (a == null || b == null)
            {
                if (a != b) found.Add($"{path}: {a ?? "nada"} / {b ?? "nada"}");
                return;
            }

            switch (a)
            {
                case string text:
                    if (text != (string)b) found.Add($"{path}: \"{a}\" / \"{b}\"");
                    return;
                case IList list:
                    var other = (IList)b;
                    if (list.Count != other.Count) found.Add($"{path}: {list.Count} itens / {other.Count} itens");
                    for (var i = 0; i < Math.Min(list.Count, other.Count); i++) Compare(list[i], other[i], $"{path}[{i}]", null, found);
                    return;
            }

            var type = a.GetType();
            if (type.IsPrimitive)
            {
                double x = Convert.ToDouble(a), y = Convert.ToDouble(b);
                if (Math.Abs(x - y) > (field != null && Slack.TryGetValue(field, out var slack) ? slack : 0.02)) found.Add($"{path}: {a} / {b}");
                return;
            }

            foreach (var part in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
                Compare(part.GetValue(a), part.GetValue(b), path.Length == 0 ? part.Name : path + "." + part.Name, part.Name, found);
        }
    }
}
