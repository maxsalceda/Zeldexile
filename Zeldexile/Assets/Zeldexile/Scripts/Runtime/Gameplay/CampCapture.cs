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
    /// camp-pegar-1..2 one of them untouched beside the hero until the use key, camp-noite the night.
    /// "-zxequip": the inventory. equip-1 the starting kit, equip-2 a bag with dropped items, equip-3 one of them compared
    /// with the one in use, equip-4 two one-handed weapons and every place filled, equip-5 a two-handed one closing the
    /// second hand, equip-6 closed again at night. Then the two weapons on the body: equip-cintura-1..3 sheathed,
    /// equip-maos-1..3 drawn, equip-golpe-1..8 the first blows. "-zxparte mouse" only opens the screen and waits, writing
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
            int Left() => World.Interactable.Active.FindAll(x => x is World.WeaponPickup or World.ArmorPickup).Count;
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
            Time.captureFramerate = 0;
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit(aware >= 5 && arrows > 0 && swings > 0 && hurt && most <= 3 && waited && took ? 0 : 1);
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

            float life = hero.Health.Max;
            hud.ShowGear(true);
            yield return Shot("1");
            var table = new ItemDropTable(new System.Random(8));
            for (var i = 0; i < 16; i++)
            {
                var item = table.Create(i % 4, i % ItemDropTable.Places, (ItemRarity)(i / 2 % 4));
                if (item.Weapon != null) hero.GiveWeapon(item.Weapon, silent: true);
                else hero.GiveArmor(item.Armor);
            }

            foreach (WeaponClass cls in System.Enum.GetValues(typeof(WeaponClass)))
                hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(cls, 3)), silent: true);
            foreach (var set in new[] { ArmorCatalog.Basic, ArmorCatalog.Cowhand })
                foreach (var slot in Armor.Slots) hero.GiveArmor(new ArmorPiece(set, slot));
            yield return Shot("2");
            hud.ShowGear(true, 1);
            yield return Shot("3");
            foreach (var slot in Armor.Slots)
            {
                ArmorPiece best = null;
                foreach (var piece in hero.Wardrobe)
                    if (piece.Slot == slot && (best == null || piece.Rarity > best.Rarity)) best = piece;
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
                Check(item.Weapon != null ? !hero.Raise(item.Weapon) : !hero.Raise(item.Armor), $"{one.Name} foi melhorado");
            }
            hero.RemoveWeapon(blade);
            var only = Uniques.Find("fome_do_corpo_seco").Forge().Weapon;
            Check(hero.GiveWeapon(only, silent: true), "o único não coube");
            hud.ShowGear(true, hud.GearCell(only));
            yield return Shot("unico");
            hero.RemoveWeapon(only);

            WeaponInstance first = Forge(WeaponClass.OneHanded, 3), second = Forge(WeaponClass.OneHanded, 2);
            WeaponInstance great = Forge(WeaponClass.TwoHanded, 3), shield = Forge(WeaponClass.Shield, 2), bow = Forge(WeaponClass.Bow, 2);
            Check(hud.GearPut(hud.GearCell(great), 5) && hero.Weapon == great && hero.BothHandsTaken, "a arma de duas mãos não ocupou as duas");
            Check(!hud.GearPut(hud.GearCell(shield), 5), "o escudo entrou no lugar da arma");
            Check(!hud.GearPut(hud.GearCell(bow), 6) && hud.GearPut(hud.GearCell(bow), 7) && hero.Bow == bow, "o arco não foi para as costas");
            hud.ShowGear(true);
            yield return Shot("5");
            Check(hud.GearPut(hud.GearCell(first), 5) && hero.Weapon == first && !hero.BothHandsTaken, "a espada não substituiu a arma de duas mãos");
            Check(!hud.GearPut(hud.GearCell(great), 6), "uma arma de duas mãos entrou na segunda mão");
            Check(hud.GearPut(hud.GearCell(second), 6) && hero.SecondWeapon == second && hero.Weapon == first, "a segunda espada não ficou ao lado da primeira");
            hud.ShowGear(true, 12);
            yield return Shot("4");
            Debug.Log($"Equipamento: vida {life}->{hero.Health.Max}, mana {hero.Mana.Max}, defesa {hero.Defense}, escudo de energia {hero.Health.Ward.Max}");
            Check(hero.Health.Ward.Max == 0f, "apareceu escudo de energia");
            hud.ShowGear(false);

            yield return OnTheBody(hero, hud, stem);

            var sky = World.Atmosphere.AtmosphereController.Current;
            if (sky != null) sky.Clock.SetHour(23f);
            yield return new WaitForSecondsRealtime(2f);
            yield return Shot("6");
            foreach (var line in wrong) Debug.LogError("Equipamento: " + line);
            Application.Quit(wrong.Count == 0 ? 0 : 1);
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
                now += $" | mochila {hero.Wardrobe.Count} roupas, {hero.Gear.Items(GearKind.Weapon).Count} armas";
                foreach (var weapon in hero.Gear.Items(GearKind.Weapon)) now += $" | {weapon.Name} ({ItemTraits.RarityName(weapon.Rarity)}, {weapon.Traits?.Rolled.Count ?? 0})";
                if (now != before) Debug.Log("Mouse: " + (before = now));
                yield return null;
            }

            Application.Quit(0);
        }
    }
}
