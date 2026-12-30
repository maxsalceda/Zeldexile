using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot camp.png -zxcamp": the goblin camps and what creatures leave. camp-vista-1..3 are the three camps,
    /// camp-lado-1..2 the first one from closer, camp-arco-1..6 and camp-perfil-1..6 the white archer's shot,
    /// camp-luta-01.. the whole first camp against the hero, camp-itens six items on the ground,
    /// camp-pegar-1..2 one of them untouched beside the hero until the use key, camp-noite the night. Last, the archer's
    /// arrow against the hero (<see cref="ArrowCapture"/>); "-zxparte flecha" runs only that.
    /// "-zxequip": the inventory. equip-1 the starting kit, equip-2 a bag with dropped items, equip-3 one of them compared
    /// with the one in use, equip-4 two one-handed weapons and every place filled, equip-5 a two-handed one closing the
    /// second hand, equip-6 closed again at night. Then the two weapons on the body: equip-cintura-1..3 sheathed,
    /// equip-maos-1..3 drawn, equip-golpe-1..8 the first blows. Then what four creatures leave: equip-despojos-1 on the
    /// ground, -2 taken with the use key and in the bag, -3 the card of one, -4 one of every material there is. "-zxparte mouse" only opens the screen and waits, writing
    /// to the log what changes, for a mouse driven from outside.
    /// </summary>
    internal static class CampCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            BuildCapture.Register("-zxcamp", Camps);
            BuildCapture.Register("-zxequip", Equipment);
        }

        private static IEnumerator Camps(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(5f);
            var world = RegionWorld.Current;
            var cam = Camera.main;
            var hero = world != null ? world.Motor : null;
            if (hero == null || cam == null)
            {
                Debug.LogError("Camp capture requires the valley and the hero.");
                Application.Quit(1);
                yield break;
            }

            var hud = Object.FindAnyObjectByType<UI.GameHud>();
            var all = new List<EnemyBrain>(EnemyBrain.Active);
            foreach (var goblin in all) goblin.enabled = false;
            hud.enabled = false;
            hero.CameraRig.enabled = false;
            var body = hero.GetComponent<CharacterController>();
            var end = new WaitForEndOfFrame();
            var sites = GoblinCampSites.Of(world.Data.id);

            var wrong = 0;
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "flecha") >= 0)
            {
                yield return ArrowCapture.Run(stem, hero, cam, all.Find(goblin => goblin.IsArcher && goblin.Group == 1), faults => wrong = faults);
                yield return new WaitForSecondsRealtime(1f);
                Application.Quit(wrong == 0 ? 0 : 1);
                yield break;
            }

            IEnumerator Shot(string name)
            {
                yield return end;
                ScreenCapture.CaptureScreenshot($"{stem}-{name}.png");
                yield return null;
            }

            Vector3 At(CampSite site, float angle, float radius, float lift)
            {
                var turn = (site.Yaw + angle) * Mathf.Deg2Rad;
                return world.WorldAt(site.U + Mathf.Sin(turn) * radius, site.V + Mathf.Cos(turn) * radius, lift);
            }

            void Stand(Vector3 at, Vector3 facing)
            {
                body.enabled = false;
                facing.y = 0f;
                hero.transform.SetPositionAndRotation(at, Quaternion.LookRotation(facing));
                body.enabled = true;
            }

            void Look(Vector3 eye, Vector3 target, float fov)
            {
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
                cam.fieldOfView = fov;
            }

            var lens = cam.fieldOfView;
            for (var i = 0; i < sites.Count; i++)
            {
                var site = sites[i];
                var fire = world.WorldAt(site.U, site.V);
                var by = At(site, 12f, 13f, 0.05f);
                Stand(by, fire - by);
                Look(At(site, -6f, 17f, 4.2f), fire + Vector3.up * 0.6f, 46f);
                yield return new WaitForSecondsRealtime(2.5f);
                yield return Shot("vista-" + (i + 1));
            }

            var first = sites[0];
            var hearth = world.WorldAt(first.U, first.V);
            Stand(At(first, 0f, 30f, 0.05f), Vector3.forward);
            Look(At(first, 60f, 10f, 1.7f), hearth + Vector3.up * 0.7f, 50f);
            yield return new WaitForSecondsRealtime(2f);
            yield return Shot("lado-1");
            Look(At(first, -150f, 12.5f, 2.2f), hearth + Vector3.up * 0.7f, 50f);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("lado-2");

            // The archer alone.
            Time.captureFramerate = 30;
            EnemyBrain archer = null;
            foreach (var goblin in all)
                if (goblin.IsArcher && goblin.Group == 1) archer = goblin;
            if (archer == null)
            {
                Debug.LogError("No archer in the first camp.");
                Application.Quit(1);
                yield break;
            }

            var actor = archer.GetComponent<GoblinActor>();
            var white = archer.transform;
            var marks = new[] { 0.05f, 0.2f, 0.32f, 0.5f, 0.64f, 0.75f };
            for (var view = 0; view < 2; view++)
            for (var i = 0; i < 6; i++)
            {
                actor.Held = (GoblinActor.Motion.Bow, marks[i]);
                var turn = Quaternion.Euler(0f, white.eulerAngles.y + (view == 0 ? 42f : 95f), 0f);
                Look(white.position + turn * Vector3.forward * 3.3f + Vector3.up, white.position + Vector3.up * 0.72f, 34f);
                yield return null;
                yield return Shot((view == 0 ? "arco-" : "perfil-") + (i + 1));
            }

            actor.Held = (GoblinActor.Motion.Idle, 0.2f);
            yield return null;
            yield return Shot("arqueiro");
            actor.Held = null;

            // The whole camp against a hero who only stands there.
            cam.fieldOfView = lens;
            hud.enabled = true;
            var stand = At(first, 0f, 12f, 0.05f);
            Stand(stand, hearth - stand);
            hero.CameraRig.enabled = true;
            hero.CameraRig.Face(Quaternion.LookRotation(hearth - stand).eulerAngles.y);
            foreach (var goblin in all) goblin.enabled = goblin.Group == 1;
            var life = hero.GetComponent<PlayerCharacter>().Health;
            var start = life.Current;
            var lowest = start;
            int arrows = 0, most = 0, swings = 0, shots = 0, aware = 0;
            archer.Loosed += () => arrows++;
            foreach (var goblin in all) goblin.Attacked += () => swings++;
            for (var i = 0; i < 360; i++)
            {
                int now = 0, knows = 0;
                foreach (var goblin in all)
                {
                    if (!goblin.enabled) continue;
                    if (goblin.IsWindingUp && !goblin.IsArcher) now++;
                    if (goblin.IsAware) knows++;
                }

                most = Mathf.Max(most, now);
                aware = Mathf.Max(aware, knows);
                yield return end;
                if (i % 15 == 0)
                {
                    ScreenCapture.CaptureScreenshot($"{stem}-luta-{++shots:D2}.png");
                    Debug.Log($"Acampamento {shots:D2}: cientes={knows} golpeando={now} flechas={arrows} herói={life.Current:0}/{life.Max:0}");
                }

                yield return null;
                lowest = Mathf.Min(lowest, life.Current);
                if (life.IsDead) break;
            }

            var hurt = lowest < start;
            Debug.Log($"Acampamento: cientes={aware} golpes={swings} juntos={most} flechas={arrows} vida {start:0}->{lowest:0}");

            // What creatures leave behind.
            foreach (var goblin in all) goblin.enabled = false;
            life.MakeInvulnerable(60f);
            hud.enabled = false;
            hero.CameraRig.enabled = false;
            var table = new ItemDropTable(new System.Random(5));
            for (var i = 0; i < 6; i++)
                LootDropper.Place(table.Create(i % 3, i, (ItemRarity)(i % 4)), At(first, -8f + i * 3.2f, 20f, 0.3f));
            // One flask of each shape, nearer to the view.
            var shapes = new[] { "frasco_vida", "cabaca_mel", "garrafada_luar" };
            for (var i = 0; i < shapes.Length; i++)
                World.FlaskPickup.Spawn(new FlaskItem(FlaskCatalog.Find(shapes[i])), At(first, -1.2f + i * 1.2f, 22.3f, 0.3f));
            Stand(At(first, 60f, 24f, 0.05f), Vector3.forward);
            Look(At(first, 0f, 24.2f, 1.9f), At(first, 0f, 20f, 0.2f), 50f);
            for (var i = 0; i < 60; i++) yield return null;
            yield return Shot("itens");

            // Nothing goes to the bag by itself: only the key takes it.
            var item = At(first, -8f, 20f, 0f);
            var apple = MaterialCatalog.Find("maca");
            World.MaterialPickup.Spawn(apple, At(first, -6f, 20.5f, 0.03f));
            Stand(At(first, -8f, 20.9f, 0.05f), item - At(first, -8f, 20.9f, 0f));
            Look(At(first, -1f, 24.5f, 1.7f), item + Vector3.up * 0.6f, 50f);
            hud.enabled = true;
            hud.CaptureWithoutUI = false;
            int Left() => World.Interactable.Active.FindAll(x => x is World.WeaponPickup or World.ArmorPickup or World.FlaskPickup).Count;
            int apples = hero.Character.Count(apple), loot = Left();
            for (var i = 0; i < 60; i++) yield return null;
            yield return Shot("pegar-1");
            var waited = hero.Character.Count(apple) == apples && Left() == loot;
            for (var press = 0; press < 2; press++)
            {
                PlayerInputReader.ScriptedInteractPress = true;
                for (var i = 0; i < 40; i++) yield return null;
            }
            yield return Shot("pegar-2");
            var took = hero.Character.Count(apple) == apples + 1 && Left() == loot - 1;
            Debug.Log($"Acampamento: item esperou a tecla={waited} foi pego com a tecla={took}");
            hud.enabled = false;
            World.Atmosphere.AtmosphereController.Current.Clock.SetHour(21.5f);
            Look(At(first, 25f, 13f, 2.4f), hearth + Vector3.up * 0.7f, 50f);
            for (var i = 0; i < 90; i++) yield return null;
            yield return Shot("noite");
            // The hero was untouchable for the items.
            World.Atmosphere.AtmosphereController.Current.Clock.SetHour(10f);
            yield return BuildCapture.Until(() => !life.IsInvulnerable, 70f);
            yield return ArrowCapture.Run(stem, hero, cam, archer, faults => wrong = faults);
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit(aware >= 5 && arrows > 0 && swings > 0 && hurt && most <= 3 && waited && took && wrong == 0 ? 0 : 1);
        }

        private static IEnumerator Equipment(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(5.5f);
            var hero = Object.FindAnyObjectByType<PlayerCharacter>();
            var hud = Object.FindAnyObjectByType<UI.GameHud>();
            if (hero == null || hud == null)
            {
                Debug.LogError("Equipment capture requires the hero and the HUD.");
                Application.Quit(1);
                yield break;
            }

            IEnumerator Shot(string name)
            {
                yield return new WaitForSecondsRealtime(0.7f);
                ScreenCapture.CaptureScreenshot($"{stem}-{name}.png");
                yield return new WaitForSecondsRealtime(0.4f);
            }

            if (System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a == "mouse" || a == "tecla"))
            {
                yield return ByHand(hero, hud);
                yield break;
            }

            var wrong = new List<string>();
            void Check(bool right, string what)
            {
                if (!right) wrong.Add(what);
            }

            // The first seconds load the valley: count frames, not time.
            for (var i = 0; i < 240; i++) yield return null;
            float life = hero.Health.Max;
            hud.ShowGear(true);
            yield return null;
            yield return null;
            Debug.Log($"Inventário aberto: faltam {hud.PicturesMissing} figuras.");
            Check(hud.PicturesMissing == 0, "faltavam figuras ao abrir");
            yield return Shot("1");
            PlayerCharacter.Bottomless = true;
            var table = new ItemDropTable(new System.Random(8));
            for (var i = 0; i < 16; i++)
            {
                var item = table.Create(i % 4, i % ItemDropTable.Places, (ItemRarity)(i / 2 % 4));
                if (item.Weapon != null) hero.GiveWeapon(item.Weapon, silent: true);
                else if (item.Flask != null) hero.GiveFlask(item.Flask);
                else hero.GiveArmor(item.Armor);
            }

            foreach (WeaponClass cls in System.Enum.GetValues(typeof(WeaponClass)))
                hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(cls, 3)), silent: true);
            foreach (var set in new[] { ArmorCatalog.Basic, ArmorCatalog.Cowhand })
                foreach (var slot in ArmorCatalog.SlotsOf(set)) hero.GiveArmor(new ArmorPiece(set, slot));
            yield return Shot("2");
            hud.ShowGear(true, 1);
            yield return Shot("3");
            foreach (var slot in Armor.Slots)
            {
                ArmorPiece best = null;
                foreach (var piece in hero.Wardrobe)
                    if (piece.Place == slot && !piece.IsJumpsuit && (best == null || piece.Rarity > best.Rarity)) best = piece;
                Check(best != null && !hud.GearPut(hud.GearCell(best), 5), $"{slot}: uma roupa entrou na mão");
                Check(best != null && hud.GearPut(hud.GearCell(best), (int)slot) && hero.Worn(slot) == best, $"{slot}: a roupa não foi para o lugar dela");
            }

            // Two swords, one in each hand; then a two-handed weapon, which leaves no hand for the second.
            WeaponInstance Forge(WeaponClass cls, int tier)
            {
                var made = new WeaponInstance(WeaponCatalog.ForTier(cls, tier));
                Check(hero.GiveWeapon(made, silent: true), $"não coube na bolsa: {made.Name}");
                return made;
            }

            // Room in the pouches first.
            for (var kind = 0; kind < 3; kind++)
                foreach (var weapon in new List<WeaponInstance>(hero.Gear.Items((GearKind)kind)))
                    if (weapon != hero.Weapon && weapon != hero.OffHand && weapon != hero.Bow && !weapon.Definition.Anchor) hero.RemoveWeapon(weapon);
            // One card of each rarity, and the way up: common, magic, rare and no further; a unique item never changes.
            var blade = Forge(WeaponClass.OneHanded, 3);
            foreach (var id in new[] { ItemCraft.Rust, ItemCraft.Amber }) hero.AddMaterial(MaterialCatalog.Find(id), 1, silent: true);
            Check(blade.Rarity == ItemRarity.Common && blade.Traits == null, "a espada nova não é comum");
            Check(!hero.Raise(blade), "melhorou sem os materiais");
            hud.ShowGear(true, hud.GearCell(blade));
            yield return Shot("comum");
            foreach (var id in new[] { ItemCraft.Rust, ItemCraft.Amber }) hero.AddMaterial(MaterialCatalog.Find(id), 20, silent: true);
            var had = hero.Count(MaterialCatalog.Find(ItemCraft.Rust));
            Check(hero.Raise(blade) && blade.Rarity == ItemRarity.Magic && blade.Traits.Rolled.Count <= 2, "comum não virou mágico");
            Check(hero.Count(MaterialCatalog.Find(ItemCraft.Rust)) == had - 4, "a melhoria não cobrou 4 lascas");
            yield return Shot("magico");
            Check(hero.Raise(blade) && blade.Rarity == ItemRarity.Rare && blade.Traits.Rolled.Count >= 4 && blade.Traits.Rolled.Count <= 6, "mágico não virou raro");
            Check(!hero.Raise(blade), "um raro foi melhorado");
            yield return Shot("raro");
            foreach (var one in Uniques.All)
            {
                var item = one.Forge();
                Check(item.Weapon != null ? !hero.Raise(item.Weapon) : item.Flask != null ? !hero.Raise(item.Flask) : !hero.Raise(item.Armor), $"{one.Name} foi melhorado");
            }
            hero.RemoveWeapon(blade);
            var only = Uniques.Find("punhos_de_besouro").Forge().Armor;
            hero.GiveArmor(only);
            hud.ShowGear(true, hud.GearCell(only));
            yield return Shot("unico");
            hero.Wardrobe.Remove(only);

            WeaponInstance first = Forge(WeaponClass.OneHanded, 3), second = Forge(WeaponClass.OneHanded, 2);
            WeaponInstance great = Forge(WeaponClass.TwoHanded, 3), shield = Forge(WeaponClass.Shield, 2), bow = Forge(WeaponClass.Bow, 2);
            Check(hud.GearPut(hud.GearCell(great), 5) && hero.Weapon == great && hero.BothHandsTaken, "a arma de duas mãos não ocupou as duas");
            Check(!hud.GearPut(hud.GearCell(shield), 5), "o escudo entrou no lugar da arma");
            Check(!hud.GearPut(hud.GearCell(bow), 6) && hud.GearPut(hud.GearCell(bow), 7) && hero.Bow == bow, "o arco não foi para o lugar dele");
            hud.ShowGear(true);
            yield return Shot("arco");
            hud.GearTab(false);
            yield return Shot("5");
            Check(hud.GearPut(hud.GearCell(first), 5) && hero.Weapon == first && !hero.BothHandsTaken, "a espada não substituiu a arma de duas mãos");
            Check(!hud.GearPut(hud.GearCell(great), 6), "uma arma de duas mãos entrou na segunda mão");
            Check(hud.GearPut(hud.GearCell(second), 6) && hero.SecondWeapon == second && hero.Weapon == first, "a segunda espada não ficou ao lado da primeira");
            hud.ShowGear(true, 12);
            yield return Shot("4");
            Debug.Log($"Equipamento: vida {life}->{hero.Health.Max}, mana {hero.Mana.Max}, defesa {hero.Defense}, escudo de energia {hero.Health.Ward.Max}");
            Check(hero.Health.Ward.Max == 0f, "apareceu escudo de energia");
            hud.ShowGear(false);

            yield return InItsCell(hero, hud, Shot, Check);
            if (Heroes.Current == Heroes.Anahi) yield return InOnePiece(hero, hud, Shot, Check);
            yield return OnTheBelt(hero, hud, Shot, Check);
            yield return OnTheBody(hero, hud, stem);
            yield return FromTheGround(hero, hud, Shot, Check);

            var sky = World.Atmosphere.AtmosphereController.Current;
            if (sky != null) sky.Clock.SetHour(23f);
            yield return new WaitForSecondsRealtime(2f);
            yield return Shot("6");
            foreach (var line in wrong) Debug.LogError("Equipamento: " + line);
            Application.Quit(wrong.Count == 0 ? 0 : 1);
        }

        /// <summary>Things stay in the cell where they are let go; only what comes from the ground looks for the first empty one.</summary>
        private static IEnumerator InItsCell(PlayerCharacter hero, UI.GameHud hud, System.Func<string, IEnumerator> shot, System.Action<bool, string> check)
        {
            MaterialDefinition fruit = MaterialCatalog.Find("maca"), wood = MaterialCatalog.Find("lenha");
            foreach (var goods in new[] { fruit, wood }) hero.AddMaterial(goods, 1, silent: true);
            int old = hud.GearCell(fruit), other = hud.GearCell(wood);
            hud.GearLay(fruit, 40);
            check(hud.GearCell(fruit) == 40 && hud.GearCell(wood) == other, "o item não ficou no espaço em que foi solto, ou outro andou");
            hud.GearLay(wood, 40);
            check(hud.GearCell(wood) == 40 && hud.GearCell(fruit) == other, "os dois itens não trocaram de espaço");
            hud.GearLay(wood, 49);
            hud.GearLay(fruit, 48);
            // The sword goes from the hand to an empty cell, and back to the hand.
            var sword = hero.Weapon;
            hud.GearLay(sword, 45);
            check(hero.Weapon != sword && hud.GearCell(sword) == 45, "a arma tirada da mão não ficou no espaço em que foi solta");
            hud.GearPut(45, 5);
            check(hero.Weapon == sword && hud.GearCell(sword) < 0, "a arma não voltou do espaço para a mão");

            var free = 0;
            while (hero.BagCells[free] != null) free++;
            var found = new ArmorPiece(ArmorCatalog.Cowhand, ArmorSlot.Head);
            hero.GiveArmor(found);
            check(hud.GearCell(found) == free, $"o que veio do chão foi para {hud.GearCell(found)}, e o primeiro livre era {free}");
            check(hud.GearCell(wood) == 49 && hud.GearCell(fruit) == 48, "pegar um item mexeu nos outros");
            Debug.Log($"Espaços: fruta de {old} para {hud.GearCell(fruit)}, lenha em {hud.GearCell(wood)}, achado em {free}");
            hud.ShowGear(true);
            yield return shot("espacos");
            hud.ShowGear(false);
        }

        /// <summary>
        /// A jumpsuit takes the place of the chest and closes the one of the legs: "macacao-1" its card in the bag, "-2" worn, with
        /// the closed place, "-3" the card of trousers that would take it off, "-4" the trousers back on.
        /// </summary>
        private static IEnumerator InOnePiece(PlayerCharacter hero, UI.GameHud hud, System.Func<string, IEnumerator> shot, System.Action<bool, string> check)
        {
            const int chest = (int)ArmorSlot.Body, legs = (int)ArmorSlot.Legs;
            ArmorPiece shirt = new ArmorPiece(ArmorCatalog.Cowhand, ArmorSlot.Body), trousers = new ArmorPiece(ArmorCatalog.Cowhand, ArmorSlot.Legs);
            ArmorPiece suit = new ArmorPiece(ArmorCatalog.BlueMacaw, ArmorSlot.Legs), coat = new ArmorPiece(ArmorCatalog.BlueMacaw, ArmorSlot.Body);
            foreach (var piece in new[] { shirt, trousers }) hero.GiveArmor(piece, wear: true);
            foreach (var piece in new[] { suit, coat }) hero.GiveArmor(piece);
            var total = hero.Wardrobe.Count;
            bool Bag(params ArmorPiece[] pieces) => System.Array.TrueForAll(pieces, p => hud.GearCell(p) >= 0 && hero.Wardrobe.FindAll(w => w == p).Count == 1);

            hud.ShowGear(true, hud.GearCell(suit));
            yield return shot("macacao-1");
            check(!hud.GearPut(hud.GearCell(suit), legs), "o macacão entrou no lugar da calça");
            check(hud.GearPut(hud.GearCell(suit), chest) && hero.Body == suit && hero.Legs == null && hero.LegsTaken, "o macacão não ocupou a blusa e a calça");
            check(Bag(shirt, trousers) && hero.Wardrobe.Count == total + 1, "a blusa e a calça não voltaram à mochila, uma vez cada");
            hud.ShowGear(true);
            yield return shot("macacao-2");
            hud.ShowGear(true, hud.GearCell(trousers));
            yield return shot("macacao-3");
            check(hud.GearPut(hud.GearCell(trousers), legs) && hero.Legs == trousers && hero.Body == null && Bag(suit), "a calça não tirou o macacão");
            check(hud.GearPut(hud.GearCell(suit), chest) && hud.GearPut(hud.GearCell(coat), chest) && hero.Body == coat && !hero.LegsTaken && Bag(suit), "a jaqueta não tirou o macacão");
            check(hud.GearPut(hud.GearCell(shirt), chest) && hud.GearPut(hud.GearCell(trousers), legs) && Bag(suit, coat) && hero.Wardrobe.Count == total, "sobrou ou faltou roupa na mochila");
            hud.ShowGear(true);
            yield return shot("macacao-4");
            hud.ShowGear(false);
        }

        /// <summary>
        /// Flasks as items: "frascos-1" with one of each kind in the bag and the card of a common one, "-2" with a rare one
        /// beside the one it would replace, "-3" with both places empty, "-4" the unique one in use.
        /// </summary>
        private static IEnumerator OnTheBelt(PlayerCharacter hero, UI.GameHud hud, System.Func<string, IEnumerator> shot, System.Action<bool, string> check)
        {
            const int left = 8, right = 9;
            foreach (var one in new List<FlaskItem>(hero.Flasks)) hero.DiscardFlask(one);
            foreach (var piece in new List<ArmorPiece>(hero.Wardrobe)) hero.DiscardArmor(piece);
            var all = new List<FlaskItem>();
            foreach (var kind in FlaskCatalog.All) all.Add(new FlaskItem(kind));
            foreach (var one in all) hero.GiveFlask(one, silent: true);
            hud.ShowGear(true, hud.GearCell(all[2]));
            yield return shot("frascos-1");
            check(!hud.GearPut(hud.GearCell(all[2]), 5) && !hud.GearPut(hud.GearCell(all[2]), 0), "um frasco entrou no lugar de arma ou de roupa");
            foreach (var id in new[] { ItemCraft.Rust, ItemCraft.Amber }) hero.AddMaterial(MaterialCatalog.Find(id), 20, silent: true);
            check(hero.Raise(all[4]) && hero.Raise(all[4]) && all[4].Rarity == ItemRarity.Rare && !hero.Raise(all[4]), "o frasco não foi de comum a raro");
            hud.ShowGear(true, hud.GearCell(all[4]));
            yield return shot("frascos-2");
            check(hud.GearPut(hud.GearCell(all[4]), left) && hero.Belt(0) == all[4], "o frasco não foi para a esquerda");
            check(hud.GearPut(hud.GearCell(all[2]), right) && hero.Belt(1) == all[2], "o frasco não foi para a direita");
            hero.Fasten(all[2], 0);
            check(hero.Belt(0) == all[2] && hero.Belt(1) == all[4], "os dois frascos não trocaram de lugar");
            hero.Loosen(0);
            hero.Loosen(1);
            check(hero.Belt(0) == null && hero.Belt(1) == null && hero.Flasks.Count == all.Count + 2, "os frascos tirados não voltaram à mochila");
            check(!hero.Drink(0) && !hero.Drink(1), "bebeu sem frasco");
            hud.ShowGear(true);
            yield return shot("frascos-3");
            var saci = Uniques.Find("garrafa_do_saci").Forge().Flask;
            hero.GiveFlask(saci, silent: true);
            check(hero.Belt(0) == saci, "o frasco achado não foi para o lugar vazio");
            hero.Loosen(0);
            hero.Fasten(all[0], 0);
            hud.ShowGear(true, hud.GearCell(saci));
            yield return shot("frascos-4");
            hud.ShowGear(false);
        }

        /// <summary>Four creatures die beside the hero: whatever they leave, once taken, must be an item of the bag.</summary>
        private static IEnumerator FromTheGround(PlayerCharacter hero, UI.GameHud hud, System.Func<string, IEnumerator> shot, System.Action<bool, string> check)
        {
            hud.ShowGear(false);
            foreach (var kind in new[] { GearKind.Weapon, GearKind.Bow, GearKind.Shield })
                foreach (var spare in new List<WeaponInstance>(hero.Gear.Items(kind)))
                    if (spare != hero.Weapon && spare != hero.OffHand && spare != hero.Bow) hero.RemoveWeapon(spare, null);
            foreach (var goods in new List<MaterialDefinition>(hero.Materials.Keys)) hero.TakeMaterial(goods, hero.Count(goods));

            var body = hero.transform;
            var ahead = body.position + body.forward * 1.1f;
            var dying = new[]
            {
                GoblinCamp.Spawn(null, ahead, 0f, body, EnemyTier.Blue), BugioTroop.Spawn(null, ahead + body.right * 0.5f, 0f, body, EnemyTier.Blue),
                GelecaPools.Spawn(null, ahead - body.right * 0.5f, 0f, body, EnemyTier.Blue), FlamirubuFlock.Spawn(null, ahead, 0f, body, EnemyTier.Blue)
            };
            yield return null;
            foreach (var creature in dying) creature.GetComponent<Health>().TakeDamage(9999f, Element.None, fixedDamage: true);
            yield return new WaitForSecondsRealtime(2.5f);
            yield return shot("despojos-1");

            var left = new List<World.MaterialPickup>();
            foreach (var goods in World.MaterialPickup.Active)
                if (goods != null && (goods.transform.position - body.position).magnitude < 4f) left.Add(goods);
            var arms = World.Interactable.Active.FindAll(x => x is World.WeaponPickup && (x.transform.position - body.position).magnitude < 4f);
            check(left.Count >= 6 && arms.Count > 0, $"os bichos deixaram só {left.Count} materiais e {arms.Count} armas");
            var expected = new Dictionary<MaterialDefinition, int>();
            foreach (var goods in left) expected[goods.Material] = (expected.TryGetValue(goods.Material, out var n) ? n : 0) + goods.Amount;
            // Beside each thing, the key; never by walking over it.
            var walker = hero.GetComponent<CharacterController>();
            foreach (var goods in left)
            {
                if (goods == null || goods.Taken) continue;
                yield return Reach(goods.transform.position);
            }

            foreach (var arm in arms)
                if (arm != null && !((World.WeaponPickup)arm).Taken) yield return Reach(arm.transform.position);

            IEnumerator Reach(Vector3 at)
            {
                walker.enabled = false;
                body.position = new Vector3(at.x, body.position.y + 0.05f, at.z);
                walker.enabled = true;
                for (var press = 0; press < 3; press++)
                {
                    yield return null;
                    PlayerInputReader.ScriptedInteractPress = true;
                    yield return new WaitForSecondsRealtime(0.5f);
                }
            }

            hud.ShowGear(true);
            yield return shot("despojos-2");
            foreach (var pair in expected)
            {
                check(hero.Count(pair.Key) == pair.Value, $"{pair.Key.Name}: {hero.Count(pair.Key)} na mochila, {pair.Value} no chão");
                check(hud.GearCell(pair.Key) >= 0, $"{pair.Key.Name} não virou item da mochila");
            }

            foreach (var arm in arms) check(hud.GearCell(((World.WeaponPickup)arm).Weapon) >= 0, "a arma do bicho não virou item da mochila");
            Debug.Log($"Despojos: {left.Count} materiais de {expected.Count} tipos e {arms.Count} armas do chão para a mochila");

            var plume = MaterialCatalog.Find("pena_de_flamirubu");
            hero.AddMaterial(plume, 3, silent: true);
            hud.ShowGear(true, hud.GearCell(plume));
            yield return shot("despojos-3");
            int had = hero.Count(plume), lying = World.MaterialPickup.Active.Count;
            hud.GearDrop(hud.GearCell(plume), false);
            check(hero.Count(plume) == had - 1 && World.MaterialPickup.Active.Count == lying + 1, "largar uma pena não a pôs no chão");
            hud.GearDrop(hud.GearCell(plume), true);
            check(hero.Count(plume) == 0 && hud.GearCell(plume) < 0, "largar todas as penas deixou alguma na mochila");
            var down = 0;
            foreach (var goods in World.MaterialPickup.Active) if (goods.Material == plume) down += goods.Amount;
            check(down >= had, $"das {had} penas largadas, só {down} estão no chão");

            foreach (var goods in MaterialCatalog.All) hero.AddMaterial(goods, 1, silent: true);
            hud.ShowGear(true);
            foreach (var goods in MaterialCatalog.All) hud.GoodsPicture(goods);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return shot("despojos-4");
            foreach (var goods in MaterialCatalog.All)
                check(hud.GoodsPicture(goods) > 0.03f, $"{goods.Name} está sem figura ({hud.GoodsPicture(goods):P1})");
            hud.ShowGear(false);
        }

        /// <summary>The two weapons as others see them: at the hips, in the hands and in the first blows.</summary>
        private static IEnumerator OnTheBody(PlayerCharacter hero, UI.GameHud hud, string stem)
        {
            var cam = Camera.main;
            var motor = hero.GetComponent<PlayerMotor>();
            var body = hero.transform;
            var end = new WaitForEndOfFrame();
            hud.enabled = false;
            if (motor.CameraRig != null) motor.CameraRig.enabled = false;
            var angle = 0f;
            var far = 2.9f;
            void Look(Camera view)
            {
                if (view != cam) return;
                var middle = body.position + Vector3.up * 0.95f;
                var from = middle + Quaternion.Euler(0f, body.eulerAngles.y + angle, 0f) * new Vector3(0f, 0.15f, far);
                view.transform.SetPositionAndRotation(from, Quaternion.LookRotation(middle - from));
                view.fieldOfView = 42f;
            }

            Camera.onPreCull += Look;
            try
            {
                IEnumerator Around(string name)
                {
                    float[] sides = { 0f, 75f, -75f };
                    for (var i = 0; i < 3; i++)
                    {
                        angle = sides[i];
                        yield return new WaitForSecondsRealtime(0.25f);
                        yield return end;
                        ScreenCapture.CaptureScreenshot($"{stem}-{name}-{i + 1}.png");
                    }

                    yield return new WaitForSecondsRealtime(0.2f);
                }

                yield return new WaitForSecondsRealtime(0.8f);
                yield return Around("cintura");
                PlayerInputReader.ScriptedAttackPress = true;
                yield return null;
                PlayerInputReader.ScriptedAttackPress = false;
                yield return new WaitForSecondsRealtime(1.6f);
                yield return Around("maos");
                angle = 28f;
                far = 3.4f;
                PlayerInputReader.ScriptedAttackPress = true;
                yield return null;
                for (var i = 0; i < 8; i++)
                {
                    PlayerInputReader.ScriptedAttackPress = i == 3;
                    yield return end;
                    ScreenCapture.CaptureScreenshot($"{stem}-golpe-{i + 1}.png");
                    yield return new WaitForSecondsRealtime(0.11f);
                }

                PlayerInputReader.ScriptedAttackPress = false;
                yield return new WaitForSecondsRealtime(1.2f);
            }
            finally
            {
                Camera.onPreCull -= Look;
                hud.enabled = true;
                if (motor.CameraRig != null) motor.CameraRig.enabled = true;
            }
        }

        /// <summary>The screen open over a known bag, for forty seconds, writing down every change of what he wears.</summary>
        private static IEnumerator ByHand(PlayerCharacter hero, UI.GameHud hud)
        {
            hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 3)), silent: true);
            hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 2)), silent: true);
            hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.TwoHanded, 2)), silent: true);
            foreach (var slot in Armor.Slots) hero.GiveArmor(new ArmorPiece(ArmorCatalog.Cowhand, slot));
            foreach (var kind in FlaskCatalog.All) hero.GiveFlask(new FlaskItem(kind), silent: true);
            // "-zxparte tecla": as if the mouse were over the first sword of the bag, to try the C key alone.
            var keys = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "tecla") >= 0;
            foreach (var id in new[] { ItemCraft.Rust, ItemCraft.Amber }) hero.AddMaterial(MaterialCatalog.Find(id), 30, silent: true);
            hud.ShowGear(true, keys ? 0 : -1);
            Debug.Log("Mouse: pronto");
            var before = "";
            for (var until = Time.realtimeSinceStartup + 40f; Time.realtimeSinceStartup < until;)
            {
                var now = $"arma {hero.Weapon?.Name ?? "-"} | segunda {hero.OffHand?.Name ?? "-"} | arco {hero.Bow?.Name ?? "-"}";
                foreach (var slot in Armor.Slots) now += $" | {Armor.SlotName(slot)} {hero.Worn(slot)?.Name ?? "-"}";
                now += $" | frascos {hero.Belt(0)?.Name ?? "-"} / {hero.Belt(1)?.Name ?? "-"}, {hero.Flasks.Count} na mochila";
                now += $" | mochila {hero.Wardrobe.Count} roupas, {hero.Gear.Items(GearKind.Weapon).Count} armas";
                for (var i = 0; i < hero.BagCells.Count; i++) if (hero.BagCells[i] is MaterialDefinition goods) now += $" | {goods.Id} em {i}";
                foreach (var weapon in hero.Gear.Items(GearKind.Weapon)) now += $" | {weapon.Name} ({ItemTraits.RarityName(weapon.Rarity)}, {weapon.Traits?.Rolled.Count ?? 0})";
                if (now != before) Debug.Log("Mouse: " + (before = now));
                yield return null;
            }

            Application.Quit(0);
        }
    }
}
