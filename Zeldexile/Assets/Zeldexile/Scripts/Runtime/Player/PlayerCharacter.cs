using System;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Combat;
using Zeldexile.Domain;

namespace Zeldexile.Player
{
    /// <summary>
    /// Everything the character carries and is: hearts, stamina wheels, the weapon/bow/shield pouches,
    /// worn armor, materials, cooked food, Spirit Orbs, solares, guizos and the four runes.
    /// Progression is horizontal: more options, never a level.
    /// </summary>
    public sealed partial class PlayerCharacter : MonoBehaviour
    {
        public Health Health;

        public LifeModel Life { get; } = new LifeModel();
        public StaminaModel Stamina { get; } = new StaminaModel();
        public ManaModel Mana { get; } = new ManaModel();
        /// <summary>Q by default: gives back most of the life over a moment.</summary>
        public FlaskModel LifeFlask { get; } = new FlaskModel(0.6f, 1.5f);
        /// <summary>E by default: gives back most of the mana over a moment.</summary>
        public FlaskModel ManaFlask { get; } = new FlaskModel(0.7f, 1.5f);
        public StatBlock Stats { get; } = new StatBlock();
        public GearInventory Gear { get; } = new GearInventory();
        public WorldLevel World { get; } = new WorldLevel();

        public WeaponInstance Weapon { get; private set; }
        public WeaponInstance Bow { get; private set; }
        /// <summary>
        /// The left hand: a shield or a second one-handed weapon. It holds nothing beside a weapon that takes both hands.
        /// </summary>
        public WeaponInstance OffHand { get; private set; }
        public WeaponInstance Shield => OffHand != null && OffHand.Kind == GearKind.Shield ? OffHand : null;
        public WeaponInstance SecondWeapon => OffHand != null && OffHand.Kind == GearKind.Weapon ? OffHand : null;
        /// <summary>The weapon in hand needs both of them, so the second place is closed.</summary>
        public bool BothHandsTaken => Weapon != null && Weapon.Hands > 1;
        public ArmorPiece Head { get; private set; }
        public ArmorPiece Body { get; private set; }
        public ArmorPiece Legs { get; private set; }
        public ArmorPiece Hands { get; private set; }
        public ArmorPiece Feet { get; private set; }
        public List<ArmorPiece> Wardrobe { get; } = new List<ArmorPiece>();
        public Dictionary<MaterialDefinition, int> Materials { get; } = new Dictionary<MaterialDefinition, int>();
        public List<CookedDish> Food { get; } = new List<CookedDish>();

        /// <summary>The coin of Tekoa: buys armour, arrows and a bed, never weapons or healing.</summary>
        public int Solares { get; private set; }
        /// <summary>The little bells Tico hides around the world: they pay for room in the bags.</summary>
        public int Guizos { get; private set; }
        public int SpiritOrbs { get; private set; }
        public int Arrows { get; private set; }

        public FoodEffect ActiveEffect { get; private set; }
        public int ActiveEffectLevel { get; private set; }
        public float EffectRemaining => Mathf.Max(0f, _effectUntil - Time.time);

        public IReadOnlyList<RuneDefinition> Runes => RuneCatalog.Actives;
        public int Defense { get; private set; }

        /// <summary>Short log of recent events for the HUD.</summary>
        public List<string> Log { get; } = new List<string>();

        public event Action Changed;
        /// <summary>Raised with a message worth a banner (weapon broke, blood moon).</summary>
        public event Action<string> Announced;
        /// <summary>Raised with a title and a text the hero stops to read (signposts, notes, echoes).</summary>
        public event Action<string, string> Told;

        private float _counterUntil;
        private float _effectUntil;

        /// <summary>Short window after a perfect dodge (unscaled time, so slow motion does not stretch it).</summary>
        public bool CounterActive => Time.unscaledTime < _counterUntil;

        public void StartCounter(float seconds) => _counterUntil = Time.unscaledTime + seconds;

        /// <summary>Metal in hand or on the body attracts lightning.</summary>
        public bool CarriesMetal =>
            (Weapon != null && Weapon.Definition.IsMetal) || (OffHand != null && OffHand.Definition.IsMetal) ||
            (Head != null && Head.Set.IsMetal) || (Body != null && Body.Set.IsMetal) || (Legs != null && Legs.Set.IsMetal) ||
            (Hands != null && Hands.Set.IsMetal) || (Feet != null && Feet.Set.IsMetal);

        private void Awake()
        {
            if (Health == null) Health = GetComponent<Health>();

            // Starting kit: old clothes, nothing in hand or on the back, and in the bag a stick, a pot lid and a few
            // things to cook. What he wears and wields is found, or chosen, during the journey.
            GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 0)), silent: true);
            GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Shield, 0)), silent: true);
            Weapon = null;
            OffHand = null;
            Body = new ArmorPiece(ArmorCatalog.OldClothes, ArmorSlot.Body);
            Legs = new ArmorPiece(ArmorCatalog.OldClothes, ArmorSlot.Legs);
            AddMaterial(MaterialCatalog.Find("maca"), 3, silent: true);
            AddMaterial(MaterialCatalog.Find("cogumelo"), 2, silent: true);
            AddMaterial(MaterialCatalog.Find("lenha"), 1, silent: true);
            AddMaterial(MaterialCatalog.Find("pederneira"), 1, silent: true);
            Arrows = 10;

            Recalculate(refill: true);
        }

        private void OnEnable() => EnemyBrain.Killed += OnEnemyKilled;
        private void OnDisable() => EnemyBrain.Killed -= OnEnemyKilled;

        private void OnEnemyKilled(EnemyBrain _)
        {
            LifeFlask.Gain(FlaskModel.KillCharge);
            ManaFlask.Gain(FlaskModel.KillCharge);
            if (Health != null) Health.Heal(Stats.Get(StatId.LifeOnKill));
        }

        /// <summary>Drinks from the life flask. False when it is empty, still acting or there is nothing to heal.</summary>
        public bool DrinkLife()
        {
            if (Health == null || Health.IsDead || Health.Current >= Health.Max) return false;
            return LifeFlask.Use();
        }

        public bool DrinkMana() => !Mana.IsFull && (Health == null || !Health.IsDead) && ManaFlask.Use();

        /// <summary>A statue or a cooking fire fills both flasks.</summary>
        public void RefillFlasks()
        {
            if (LifeFlask.Charges >= FlaskModel.MaxCharges && ManaFlask.Charges >= FlaskModel.MaxCharges) return;
            LifeFlask.Refill();
            ManaFlask.Refill();
            AddLog("Frascos reabastecidos.");
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            Mana.Tick(dt);
            var sip = LifeFlask.Tick(dt);
            if (sip > 0f && Health != null) Health.Heal(sip * Health.Max * Stats.Multiplier(StatId.FlaskLifePercent));
            sip = ManaFlask.Tick(dt);
            if (sip > 0f) Mana.Restore(sip * Mana.Max);

            if (ActiveEffect != FoodEffect.None && Time.time >= _effectUntil)
            {
                ActiveEffect = FoodEffect.None;
                ActiveEffectLevel = 0;
                AddLog("O efeito da comida passou.");
                Recalculate();
            }

            foreach (var kind in new[] { GearKind.Weapon, GearKind.Bow, GearKind.Shield })
                foreach (var w in Gear.Items(kind))
                    w.TickRecharge(Time.deltaTime);
        }

        public void Recalculate(bool refill = false)
        {
            Stats.Clear();
            Armor.AddStats(Stats, Head, Body, Legs, Hands, Feet);
            Stats.Add(Weapon);
            Stats.Add(Bow);
            Stats.Add(OffHand);
            AddFoodStats();

            Defense = Mathf.Max(0, Armor.TotalDefense(Head, Body, Legs, Hands, Feet) + (int)Stats.Get(StatId.DefenseBonus));
            if (Health != null)
            {
                Health.SetMax(Life.Max + Stats.Get(StatId.LifeBonus), refill);
                Health.Defense = Defense;
                Health.Loudness = Stats.CostFactor(StatId.NoiseReduction);
                Health.Fireproof = Stats.Get(StatId.Fireproof) > 0f;
                Health.Unfreezable = Stats.Get(StatId.Unfreezable) > 0f;
                // Nobody is born with an energy shield: only items and passives will give one.
                Health.Ward.SetMax(Stats.Get(StatId.EnergyShield), refill);
            }

            Mana.SetMax(ManaModel.BaseMax + Stats.Get(StatId.ManaBonus), refill);
            Mana.RegenPerSecond = ManaModel.BaseRegen * Stats.Multiplier(StatId.ManaRegen);
            if (refill) Stamina.Refill();
            Changed?.Invoke();
        }

        /// <summary>Percent over the attack of the next blow, with a weapon (or bow) or with bare hands.</summary>
        public float AttackPercent(bool armed) => Stats.AttackPercent(armed, Health != null ? Health.Current / Health.Max : 1f);

        private void AddFoodStats()
        {
            var level = ActiveEffectLevel;
            switch (ActiveEffect)
            {
                case FoodEffect.Spicy: Stats.Add(StatId.ColdResistance, level); break;
                case FoodEffect.Chilly: Stats.Add(StatId.HeatResistance, level); break;
                case FoodEffect.Electro: Stats.Add(StatId.ShockResistance, level); break;
                case FoodEffect.Fireproof: Stats.Add(StatId.Fireproof, 1f); break;
                case FoodEffect.Hasty: Stats.Add(StatId.MoveSpeedPercent, DamageRules.HastyPercent(level)); break;
                case FoodEffect.Sneaky: Stats.Add(StatId.NoiseReduction, DamageRules.SneakyNoiseReduction(level)); break;
                case FoodEffect.Mighty: Stats.Add(StatId.AttackPercent, DamageRules.MightyPercent(level)); break;
                case FoodEffect.Tough: Stats.Add(StatId.DefenseBonus, DamageRules.ToughBonus(level)); break;
            }
        }

        // ---------- Gear ----------

        /// <summary>Puts a weapon in its pouch. Returns false when the pouch is full.</summary>
        public bool GiveWeapon(WeaponInstance weapon, bool equip = false, bool silent = false)
        {
            if (!Gear.TryAdd(weapon))
            {
                if (!silent) AddLog($"Bolsa de {GearInventory.KindName(weapon.Kind).ToLowerInvariant()} cheia.");
                return false;
            }

            if (weapon.Traits?.Unique != null) UniquesFound.Add(weapon.Traits.Unique.Id);
            if (!silent) AddLog($"Pegou: {weapon.Name}" + (weapon.Modifier != WeaponModifier.None ? $" ({weapon.ModifierText})" : "") + Summary(weapon.Traits));
            // Found things go to a free place by themselves, but push nothing out of the hands.
            if (equip || SlotFor(weapon.Kind) == null && Fits(weapon)) Equip(weapon);
            else Changed?.Invoke();
            return true;
        }

        /// <summary>It can be taken up without putting away what the other hand holds.</summary>
        private bool Fits(WeaponInstance item) =>
            item.Kind == GearKind.Bow || (item.Kind == GearKind.Shield ? OffHand == null && WeaponInstance.Pair(Weapon, item) : WeaponInstance.Pair(item, OffHand));

        public WeaponInstance SlotFor(GearKind kind) => kind == GearKind.Bow ? Bow : kind == GearKind.Shield ? Shield : Weapon;

        /// <summary>
        /// Takes something up. A shield goes to the left hand, and so does a one-handed weapon when asked to; whatever
        /// cannot stay beside it goes back to the bag.
        /// </summary>
        public void Equip(WeaponInstance weapon, bool left = false)
        {
            if (weapon == null || !Gear.Contains(weapon)) return;
            if (weapon.Kind == GearKind.Bow) Bow = weapon;
            else if (weapon == Weapon || weapon == OffHand)
            {
                // Already in a hand: two weapons trade places when it is asked for in the other one.
                if (SecondWeapon != null && left == (weapon == Weapon)) (Weapon, OffHand) = (OffHand, Weapon);
            }
            else if (weapon.Kind == GearKind.Shield || left && weapon.Hands == 1)
            {
                OffHand = weapon;
                if (!WeaponInstance.Pair(Weapon, OffHand)) Weapon = null;
                Promote();
            }
            else
            {
                Weapon = weapon;
                if (!WeaponInstance.Pair(Weapon, OffHand)) OffHand = null;
            }

            Recalculate();
        }

        public void Unequip(GearKind kind)
        {
            switch (kind)
            {
                case GearKind.Bow: Bow = null; break;
                case GearKind.Shield: if (Shield != null) OffHand = null; break;
                default: Weapon = null; Promote(); break;
            }

            Recalculate();
        }

        /// <summary>Puts one thing back in the bag, whatever place it is in.</summary>
        public void Unequip(WeaponInstance item)
        {
            if (item == null) return;
            if (item == OffHand) OffHand = null;
            else if (item == Bow) Bow = null;
            else if (item == Weapon)
            {
                Weapon = null;
                Promote();
            }
            else return;
            Recalculate();
        }

        /// <summary>With the right hand empty, a weapon in the left one passes over: every swing starts from the right.</summary>
        private void Promote()
        {
            if (Weapon != null || SecondWeapon == null) return;
            Weapon = OffHand;
            OffHand = null;
        }

        /// <summary>Fills every empty hand with the first usable thing of its kind in the bag.</summary>
        public void TakeUpArms()
        {
            foreach (var kind in new[] { GearKind.Weapon, GearKind.Shield, GearKind.Bow })
            {
                if (SlotFor(kind) != null) continue;
                var next = NextUsable(kind);
                if (next != null && Fits(next)) Equip(next);
            }
        }

        /// <summary>Removes a weapon from the pouch (broken, thrown or dropped) and hands the next one if it was in use.</summary>
        public void RemoveWeapon(WeaponInstance weapon, string reason = null)
        {
            if (!Gear.Remove(weapon)) return;
            if (reason != null) AddLog(reason);
            if (Weapon == weapon)
            {
                Weapon = null;
                Promote();
                if (Weapon == null) Weapon = NextUsable(GearKind.Weapon);
            }
            if (Bow == weapon) Bow = NextUsable(GearKind.Bow);
            if (OffHand == weapon) OffHand = NextUsable(weapon.Kind);
            Recalculate();
        }

        /// <summary>The first thing of a kind in the bag that works, is not in use and leaves the other hand as it is.</summary>
        private WeaponInstance NextUsable(GearKind kind)
        {
            foreach (var w in Gear.Items(kind))
                if (w.IsUsable && w != Weapon && w != OffHand && (kind == GearKind.Bow || NextFits(w))) return w;
            return null;
        }

        private bool NextFits(WeaponInstance item) =>
            item.Kind == GearKind.Shield ? WeaponInstance.Pair(Weapon, item) : Weapon == null ? WeaponInstance.Pair(item, OffHand) : WeaponInstance.Pair(Weapon, item);

        public void OnWeaponBroke(WeaponInstance weapon)
        {
            Announced?.Invoke($"{weapon.Name} quebrou!");
            RemoveWeapon(weapon, $"{weapon.Name} quebrou.");
        }

        public bool UpgradePouch(GearKind kind)
        {
            var bells = Guizos;
            if (!Gear.Upgrade(kind, ref bells)) return false;
            Guizos = bells;
            AddLog($"Bolsa de {GearInventory.KindName(kind).ToLowerInvariant()}: +1 espaço.");
            Changed?.Invoke();
            return true;
        }

        public void AddArrows(int count)
        {
            Arrows += count;
            AddLog($"+{count} flecha(s)");
            Changed?.Invoke();
        }

        public bool SpendArrow()
        {
            if (Arrows <= 0) return false;
            Arrows--;
            return true;
        }

        // ---------- Armor ----------

        public void GiveArmor(ArmorPiece piece, bool wear = false)
        {
            Wardrobe.Add(piece);
            if (piece.Traits?.Unique != null) UniquesFound.Add(piece.Traits.Unique.Id);
            AddLog($"Pegou: {piece.Name}" + Summary(piece.Traits));
            if (wear) Wear(piece);
            else Changed?.Invoke();
        }

        private static string Summary(ItemTraits traits)
        {
            if (traits == null || traits.Rolled.Count == 0) return "";
            var first = traits.Rolled[0];
            var more = traits.Rolled.Count > 1 ? $" e mais {traits.Rolled.Count - 1}" : "";
            return $" ({StatBlock.Describe(first.Stat, first.Value)}{more})";
        }

        /// <summary>Takes a piece out of the wardrobe for good.</summary>
        public bool DiscardArmor(ArmorPiece piece)
        {
            if (!Wardrobe.Remove(piece)) return false;
            AddLog($"Largou {piece.Name}.");
            Changed?.Invoke();
            return true;
        }

        // ---------- Raising items ----------

        /// <summary>Ids of the unique items that already came into this journey.</summary>
        public HashSet<string> UniquesFound { get; } = new HashSet<string>();
        private readonly System.Random _forge = new System.Random();

        /// <summary>The materials for this step are in the bag.</summary>
        public bool CanPay(ItemRarity to, int power)
        {
            foreach (var (id, count) in ItemCraft.Cost(to, power))
                if (Count(MaterialCatalog.Find(id)) < count) return false;
            return true;
        }

        /// <summary>Common to magic, magic to rare. False when it goes no further (rare, unique) or something is missing.</summary>
        public bool Raise(WeaponInstance weapon)
        {
            var power = ItemCraft.PowerOf(weapon);
            return Pay(weapon.Rarity, power, to => ItemForge.Raise(weapon, to, _forge, power), () => weapon.Name);
        }

        public bool Raise(ArmorPiece piece)
        {
            var power = ItemCraft.PowerOf(piece);
            return Pay(piece.Rarity, power, to => ItemForge.Raise(piece, to, _forge, power), () => piece.Name);
        }

        private bool Pay(ItemRarity from, int power, Func<ItemRarity, bool> raise, Func<string> after)
        {
            if (!(ItemCraft.Next(from) is ItemRarity to) || !CanPay(to, power) || !raise(to)) return false;
            foreach (var (id, count) in ItemCraft.Cost(to, power)) TakeMaterial(MaterialCatalog.Find(id), count);
            AddLog($"{ItemTraits.RarityName(to)}: {after()}");
            Recalculate();
            return true;
        }

        public ArmorPiece Worn(ArmorSlot slot) => slot == ArmorSlot.Head ? Head : slot == ArmorSlot.Body ? Body
            : slot == ArmorSlot.Hands ? Hands : slot == ArmorSlot.Feet ? Feet : Legs;

        private void Put(ArmorSlot slot, ArmorPiece piece)
        {
            switch (slot)
            {
                case ArmorSlot.Head: Head = piece; break;
                case ArmorSlot.Body: Body = piece; break;
                case ArmorSlot.Hands: Hands = piece; break;
                case ArmorSlot.Feet: Feet = piece; break;
                default: Legs = piece; break;
            }
        }

        public void Wear(ArmorPiece piece)
        {
            if (piece == null) return;
            var current = Worn(piece.Slot);
            if (current != null && !Wardrobe.Contains(current)) Wardrobe.Add(current);
            Wardrobe.Remove(piece);
            Put(piece.Slot, piece);
            Recalculate();
        }

        public void TakeOff(ArmorSlot slot)
        {
            var current = Worn(slot);
            if (current == null) return;
            Wardrobe.Add(current);
            Put(slot, null);
            Recalculate();
        }

        // ---------- Materials, cooking and eating ----------

        public int Count(MaterialDefinition material) => Materials.TryGetValue(material, out var c) ? c : 0;

        public void AddMaterial(MaterialDefinition material, int amount, bool silent = false)
        {
            if (material == null || amount <= 0) return;
            Materials[material] = Count(material) + amount;
            if (!silent) AddLog($"+{amount} {material.Name}");
            Changed?.Invoke();
        }

        public bool TakeMaterial(MaterialDefinition material, int amount)
        {
            if (Count(material) < amount) return false;
            Materials[material] -= amount;
            if (Materials[material] <= 0) Materials.Remove(material);
            return true;
        }

        /// <summary>Cooks the chosen materials (consumed) and stores the dish.</summary>
        public CookedDish Cook(IReadOnlyList<MaterialDefinition> ingredients, bool critical)
        {
            var dish = Cooking.Cook(ingredients, critical);
            if (dish == null) return null;
            foreach (var m in ingredients)
                if (!TakeMaterial(m, 1))
                    return null;
            Food.Add(dish);
            AddLog($"Cozinhou: {dish.Name}" + (critical ? " (sucesso crítico!)" : ""));
            Changed?.Invoke();
            return dish;
        }

        public void Eat(CookedDish dish)
        {
            if (dish == null || !Food.Remove(dish)) return;
            if (dish.HealPoints < 0) Health.HealFully();
            else Health.Heal(dish.HealPoints);
            if (dish.TemporaryHeartPoints > 0) Health.AddTemporary(dish.TemporaryHeartPoints);
            if (dish.StaminaRestoreUnits > 0f) Stamina.Restore(dish.StaminaRestoreUnits);
            if (dish.TemporaryStaminaUnits > 0f) Stamina.AddTemporary(dish.TemporaryStaminaUnits);
            if (dish.DurationSeconds > 0 && dish.Effect != FoodEffect.None)
            {
                ActiveEffect = dish.Effect;
                ActiveEffectLevel = dish.Level;
                _effectUntil = Time.time + dish.DurationSeconds;
            }

            AddLog($"Comeu: {dish.Name}");
            Recalculate();
        }

        // ---------- Progression ----------

        public void AddSpiritOrb()
        {
            SpiritOrbs++;
            AddLog("Recebeu um Orbe Espiritual.");
            Changed?.Invoke();
        }

        public bool CanPray => SpiritOrbs >= LifeModel.OrbsPerUpgrade;

        /// <summary>Goddess statue: 4 orbs for a Heart Container or a Stamina Vessel.</summary>
        public bool Pray(bool heart)
        {
            if (!CanPray) return false;
            var ok = heart ? Life.AddContainer() : Stamina.AddVessel();
            if (!ok) return false;
            SpiritOrbs -= LifeModel.OrbsPerUpgrade;
            AddLog(heart ? "Sua vida máxima cresceu." : "A roda de stamina cresceu.");
            Recalculate(refill: true);
            return true;
        }

        public void AddGuizos(int amount)
        {
            Guizos += amount;
            AddLog(amount == 1 ? "+1 guizo" : $"+{amount} guizos");
            Changed?.Invoke();
        }

        public void AddSolares(int amount)
        {
            Solares = Mathf.Max(0, Solares + amount);
            AddLog(amount >= 0 ? $"+{amount} solares" : $"−{-amount} solares");
            Changed?.Invoke();
        }

        public void AddLog(string line)
        {
            Log.Add(line);
            if (Log.Count > 6) Log.RemoveAt(0);
        }

        public void Announce(string message) => Announced?.Invoke(message);
        public void Tell(string title, string text) => Told?.Invoke(title, Heroes.Fit(text));
    }
}
