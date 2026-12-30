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

        /// <summary>Leaves an item in the world: weapons as weapons, clothes as clothes, flasks as flasks.</summary>
        public static void Place(DroppedItem item, Vector3 at)
        {
            if (item.Weapon != null) WeaponPickup.Spawn(item.Weapon, at);
            else if (item.Flask != null) FlaskPickup.Spawn(item.Flask, at);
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
            // Nor does the terror of the beach.
            if (enemy.Family == EnemyFamily.Ipupiara) item = Items.Create(1, -1, ItemRarity.Rare);
            void Drop(Vector3 where)
            {
                if (item == null) return;
                Place(item, where - Vector3.right * 0.8f);
                Player.AddLog($"Caiu um item {ItemTraits.RarityName(item.Rarity).ToLowerInvariant()}: {item.Name}.");
            }

            // A body that keeps what it leaves until it is gone lays the item with the rest, then and there.
            if (enemy.Spoils == null) Drop(at);

            // An archer leaves what was left in its quiver.
            if (enemy.Weapon != null && enemy.Weapon.Class == WeaponClass.Bow) Player.AddArrows(_random.Next(3, 6));

            if (enemy.Weapon != null && !enemy.Weapon.IsBroken)
            {
                if (Player.World.ModifiersUnlocked && enemy.Weapon.Modifier == WeaponModifier.None && _random.NextDouble() < 0.5)
                    WeaponCatalog.RollModifier(enemy.Weapon, _random, Player.World.YellowModifiersUnlocked);
                WeaponPickup.Spawn(enemy.Weapon, at + Vector3.right * 0.7f);
                enemy.Weapon = null;
            }

            // The dice are thrown now, whatever happens to the body afterwards.
            var parts = new System.Collections.Generic.List<MaterialDefinition>(PartsFor(enemy.Family, enemy.Tier));
            void Lay(Vector3 where)
            {
                foreach (var part in parts)
                    MaterialPickup.Spawn(part, where + new Vector3((float)_random.NextDouble() - 0.5f, 0f, (float)_random.NextDouble() - 0.5f));
            }

            // A body that keeps what it leaves until it is gone (the Troll da Lapa) says when and where; the others
            // leave it where they died, as they die.
            if (enemy.Spoils != null)
                enemy.Spoils(where =>
                {
                    Lay(where);
                    Drop(where);
                });
            else Lay(at);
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
                case EnemyFamily.Flamirubu:
                    yield return MaterialCatalog.Find("pena_de_flamirubu");
                    if (_random.NextDouble() < 0.4) yield return MaterialCatalog.Find("pena_de_flamirubu");
                    if (tier >= EnemyTier.Blue || _random.NextDouble() < 0.25) yield return MaterialCatalog.Find("bico_de_gancho");
                    break;
                case EnemyFamily.Troll:
                    // Always a tusk. It keeps a fire going in its den: half the time the flint is left too; the older
                    // ones carry amber from the deep rock.
                    yield return MaterialCatalog.Find("presa_de_troll");
                    if (_random.NextDouble() < 0.5) yield return MaterialCatalog.Find("pederneira");
                    if (tier >= EnemyTier.Blue || _random.NextDouble() < 0.2) yield return MaterialCatalog.Find("ambar");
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
                case EnemyFamily.Ipupiara:
                    for (var i = 0; i < 3; i++) yield return MaterialCatalog.Find("garra_de_ipupiara");
                    yield return MaterialCatalog.Find("ambar");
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

        /// <summary>The valley's chests that hold a flask, by name: one of each kind that the hero does not start with.</summary>
        internal static readonly System.Collections.Generic.IReadOnlyDictionary<string, string> Flasks = new System.Collections.Generic.Dictionary<string, string>
        {
            { "Casão da Fazenda", "cabaca_mel" }, { "Casão dos Barqueiros", "cabaca_jenipapo" }, { "Paiol da Fazenda", "garrafada_raizes" },
            { "Torreão dos sinos", "garrafada_luar" }, { "Lapa da Mãe-d'Água", "frasco_guarana" }
        };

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
            if (item == null && Flasks.TryGetValue(name, out var flask)) item = new DroppedItem { Flask = new FlaskItem(FlaskCatalog.Find(flask), 1) };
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
            if (material != null && !player.AddMaterial(material, 2)) player.LeaveAhead(material, 2, 0.6f);
            if (Item != null)
            {
                if (Item.Armor != null)
                {
                    if (!player.GiveArmor(Item.Armor)) player.LeaveAhead(Item.Armor, 1, -0.6f);
                }
                else if (Item.Flask != null)
                {
                    if (!player.GiveFlask(Item.Flask)) player.LeaveAhead(Item.Flask, 1, -0.6f);
                }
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
