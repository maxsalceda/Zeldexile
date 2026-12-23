using UnityEngine;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.World;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// What creatures leave behind: the weapon they carried (with a modifier once the world has hardened)
    /// fixed parts by family and tier and, at a low chance, one item with attributes of its own. Kills also feed
    /// the difficulty scale.
    /// </summary>
    public sealed class LootDropper : MonoBehaviour
    {
        public PlayerCharacter Player;

        private readonly System.Random _random = new System.Random();
        private ItemDropTable _items;
        /// <summary>The dice of the item drops; a capture or a test may bring its own.</summary>
        public ItemDropTable Items { get => _items ??= new ItemDropTable(_random); set => _items = value; }

        /// <summary>Leaves an item in the world: weapons as weapons, clothes as clothes.</summary>
        public static void Place(DroppedItem item, Vector3 at)
        {
            if (item.Weapon != null) WeaponPickup.Spawn(item.Weapon, at);
            else ArmorPickup.Spawn(item.Armor, at);
        }

        private void OnEnable() => EnemyBrain.Killed += OnKilled;
        private void OnDisable() => EnemyBrain.Killed -= OnKilled;

        private void OnKilled(EnemyBrain enemy)
        {
            if (Player == null) return;
            Player.World.RegisterKill(enemy.Family);
            var at = enemy.transform.position;

            Items.Found = Player.UniquesFound;
            var item = Items.Roll(enemy.Family, enemy.Tier);
            // The guardian never falls for nothing: what it leaves is good and rare at least.
            if (enemy.Family == EnemyFamily.Mapinguari) item = Items.Create(2, -1, ItemRarity.Rare);
            if (item != null)
            {
                Place(item, at - Vector3.right * 0.8f);
                Player.AddLog($"Caiu um item {ItemTraits.RarityName(item.Rarity).ToLowerInvariant()}: {item.Name}.");
            }

            // An archer leaves what was left in its quiver.
            if (enemy.Weapon != null && enemy.Weapon.Class == WeaponClass.Bow) Player.AddArrows(_random.Next(3, 6));

            if (enemy.Weapon != null && !enemy.Weapon.IsBroken)
            {
                if (Player.World.ModifiersUnlocked && enemy.Weapon.Modifier == WeaponModifier.None && _random.NextDouble() < 0.5)
                    WeaponCatalog.RollModifier(enemy.Weapon, _random, Player.World.YellowModifiersUnlocked);
                WeaponPickup.Spawn(enemy.Weapon, at + Vector3.right * 0.7f);
                enemy.Weapon = null;
            }

            foreach (var part in PartsFor(enemy.Family, enemy.Tier))
                MaterialPickup.Spawn(part, at + new Vector3((float)_random.NextDouble() - 0.5f, 0f, (float)_random.NextDouble() - 0.5f));
        }

        private System.Collections.Generic.IEnumerable<MaterialDefinition> PartsFor(EnemyFamily family, EnemyTier tier)
        {
            switch (family)
            {
                case EnemyFamily.Grunt:
                    yield return MaterialCatalog.Find("chifre_cascudo");
                    if (tier >= EnemyTier.Blue && _random.NextDouble() < 0.6) yield return MaterialCatalog.Find("presa_cascudo");
                    if (tier >= EnemyTier.Black && _random.NextDouble() < 0.4) yield return MaterialCatalog.Find("visceras_cascudo");
                    break;
                case EnemyFamily.Goblin:
                    yield return MaterialCatalog.Find("ourico_castanha");
                    if (tier >= EnemyTier.Blue || _random.NextDouble() < 0.25) yield return MaterialCatalog.Find("lasca_ferrugem");
                    break;
                case EnemyFamily.Bugio:
                    yield return MaterialCatalog.Find("pinha_araucaria");
                    if (_random.NextDouble() < 0.6) yield return MaterialCatalog.Find("barba_de_velho");
                    if (tier >= EnemyTier.Blue || _random.NextDouble() < 0.25) yield return MaterialCatalog.Find("lasca_ferrugem");
                    break;
                case EnemyFamily.Slime:
                    yield return MaterialCatalog.Find("gota_de_geleca");
                    if (tier >= EnemyTier.Blue || _random.NextDouble() < 0.35) yield return MaterialCatalog.Find("flor_de_aguape");
                    break;
                case EnemyFamily.Brute:
                    yield return MaterialCatalog.Find("chifre_brutamontes");
                    if (tier >= EnemyTier.Blue) yield return MaterialCatalog.Find("chifre_brutamontes");
                    break;
                case EnemyFamily.Agile:
                    yield return MaterialCatalog.Find("cauda_lagartao");
                    break;
                case EnemyFamily.Elite:
                    yield return MaterialCatalog.Find("casco_elite");
                    yield return MaterialCatalog.Find("casco_elite");
                    break;
                case EnemyFamily.Mapinguari:
                    for (var i = 0; i < 4; i++) yield return MaterialCatalog.Find("ambar");
                    yield return MaterialCatalog.Find("nucleo_ancestral");
                    break;
                case EnemyFamily.Sentinel:
                case EnemyFamily.Scout:
                    yield return MaterialCatalog.Find("parafuso_ancestral");
                    if (_random.NextDouble() < 0.3) yield return MaterialCatalog.Find("nucleo_ancestral");
                    break;
                default:
                    yield return MaterialCatalog.Find("ambar");
                    break;
            }
        }
    }

    /// <summary>
    /// Reward at the end of a Trial: a Spirit Orb (the shrine reward), a weapon of the trial's tier and
    /// a material. Opened with the interact button.
    /// </summary>
    public sealed class TrialChest : Interactable
    {
        public PlayerCharacter Player;
        public string TrialName = "Prova";
        public int WeaponTier = 2;
        public WeaponClass WeaponClass = WeaponClass.OneHanded;
        public string MaterialId = "ambar";
        /// <summary>Whether it closes a trial and gives a Spirit Orb; the others only hold something useful.</summary>
        public bool Orb = true;
        /// <summary>Something with attributes of its own under the rest.</summary>
        public DroppedItem Item;

        public bool Opened { get; private set; }
        /// <summary>Its lock already looks where it was asked to.</summary>
        internal bool Faced { get; private set; }
        private TrialCoffer _art;
        private const float Squash = 0.4f;

        /// <summary>Raised when the hero opens one.</summary>
        internal static event System.Action<TrialChest> Emptied;

        /// <summary>Opened before the journey was saved: the cover is up and there is nothing inside.</summary>
        internal void StayOpen()
        {
            if (Opened) return;
            Opened = true;
            _art = TrialCoffer.Dress(this);
            Flatten();
            if (_art != null) _art.StandOpen(Squash);
            enabled = false;
        }

        /// <summary>The body of an open chest is lower: arrows and feet pass over it.</summary>
        private void Flatten() => transform.localScale = new Vector3(transform.localScale.x, transform.localScale.y * Squash, transform.localScale.z);

        /// <summary>Stands a chest whose lock looks to yaw (degrees clockwise from north).</summary>
        internal static TrialChest Place(Transform parent, Vector3 at, float yaw, string name, WeaponClass weapon, int tier, string material, bool orb = false, DroppedItem item = null)
        {
            var go = new GameObject("Baú — " + name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at + Vector3.up * 0.4f, Quaternion.Euler(0f, yaw + 180f, 0f));
            go.AddComponent<BoxCollider>().size = new Vector3(1.2f, 0.8f, 0.8f);
            new GameObject("Forma").transform.SetParent(go.transform, false);
            var chest = go.AddComponent<TrialChest>();
            chest.TrialName = name;
            chest.Faced = true;
            chest.WeaponClass = weapon;
            chest.WeaponTier = tier;
            chest.MaterialId = material;
            chest.Orb = orb;
            chest.Item = item;
            return chest;
        }

        private void Start()
        {
            if (!Opened) _art = TrialCoffer.Dress(this);
        }

        public override string Prompt => Opened ? "" : Orb ? $"Abrir baú ({TrialName})" : "Abrir baú";

        public override void Interact(PlayerCharacter player)
        {
            if (Opened) return;
            Opened = true;
            if (Orb)
            {
                player.AddLog($"{TrialName} concluída!");
                player.AddSpiritOrb();
            }
            var weapon = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass, WeaponTier));
            if (!player.GiveWeapon(weapon)) WeaponPickup.Spawn(weapon, transform.position + Vector3.forward * 1.2f);
            var material = MaterialCatalog.Find(MaterialId);
            if (material != null) player.AddMaterial(material, 2);
            if (Item != null)
            {
                if (Item.Armor != null) player.GiveArmor(Item.Armor);
                else if (!player.GiveWeapon(Item.Weapon)) WeaponPickup.Spawn(Item.Weapon, transform.position - transform.forward * 1.2f);
                player.AddLog($"No fundo do baú: {Item.Name} ({ItemTraits.RarityName(Item.Rarity).ToLowerInvariant()}).");
            }

            if (_art == null) _art = TrialCoffer.Dress(this);
            var delay = 0f;
            if (_art != null && player.TryGetComponent<Characters.CharacterAnimator>(out var actor)
                && (_art.Latch - player.transform.position).sqrMagnitude < 2.1f
                && actor.Gathering.Begin(actor, _art.Latch))
                delay = Mathf.Max(0f, actor.Gathering.Contact - 0.11f);
            Flatten();
            if (_art != null) _art.Reveal(Squash, delay);
            enabled = false;
            Emptied?.Invoke(this);
        }
    }
}
