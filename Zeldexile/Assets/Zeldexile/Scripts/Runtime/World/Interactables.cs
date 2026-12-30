using System;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.World
{
    /// <summary>Something the player can use with the interact button when close enough.</summary>
    public abstract class Interactable : MonoBehaviour
    {
        public static readonly List<Interactable> Active = new List<Interactable>();

        public float Range = 2.6f;

        public abstract string Prompt { get; }
        public abstract void Interact(PlayerCharacter player);

        /// <summary>People: being near is not enough, the dot in the middle of the view has to be on them.</summary>
        internal virtual bool ByAim => false;
        /// <summary>Metres between the line of sight and the body (0 on it), and how far along the line that is.</summary>
        internal virtual float Miss(Ray sight, out float depth)
        {
            depth = 0f;
            return float.MaxValue;
        }

        protected virtual void OnEnable() => Active.Add(this);
        protected virtual void OnDisable() => Active.Remove(this);

        /// <summary>Whoever is within reach and under the middle of the view: the best aimed at, and of two in line the one in front.
        /// <paramref name="last"/> is kept a little past its edge, so the choice does not flicker between two who stand together.</summary>
        internal static Interactable Pointed(Vector3 position, Ray sight, Interactable last)
        {
            const float slack = 0.10f, hold = 0.08f;
            Interactable best = null;
            float bestMiss = float.MaxValue, bestDepth = float.MaxValue;
            foreach (var i in Active)
            {
                if (i == null || !i.ByAim || !i.isActiveAndEnabled || Vector3.Distance(position, i.transform.position) > i.Range) continue;
                var miss = Mathf.Max(0f, i.Miss(sight, out var depth) - (i == last ? hold : 0f));
                if (miss > slack || miss > bestMiss || miss == bestMiss && depth >= bestDepth) continue;
                best = i;
                bestMiss = miss;
                bestDepth = depth;
            }

            return best;
        }

        /// <summary>The closest thing within reach. People are left out: see <see cref="Pointed"/>.</summary>
        public static Interactable Nearest(Vector3 position)
        {
            Interactable best = null;
            var bestDistance = float.MaxValue;
            foreach (var i in Active)
            {
                if (i == null || i.ByAim || !i.isActiveAndEnabled) continue;
                var d = Vector3.Distance(position, i.transform.position);
                if (d > i.Range || d >= bestDistance) continue;
                bestDistance = d;
                best = i;
            }

            return best;
        }
    }

    /// <summary>A weapon, bow or shield lying in the world. Blood moons bring back the ones that were taken.</summary>
    public sealed class WeaponPickup : Interactable
    {
        public WeaponInstance Weapon;
        /// <summary>Set for weapons placed by the world (not drops), so a blood moon can respawn them.</summary>
        public bool Respawns;

        private WeaponInstance _original;
        private Atmosphere.AtmosphereController _sky;
        private Collider _collider;

        public bool Taken { get; private set; }

        public override string Prompt => Weapon == null ? "" : $"Pegar {Weapon.Name}";

        public static WeaponPickup Spawn(WeaponInstance weapon, Vector3 position, bool respawns = false)
        {
            var go = new GameObject("Arma: " + weapon.Name);
            go.transform.position = position;
            DroppedGear.Build(go.transform, weapon);
            var col = go.AddComponent<SphereCollider>();
            col.radius = 0.6f;
            col.isTrigger = true;
            var pickup = go.AddComponent<WeaponPickup>();
            pickup.Weapon = weapon;
            pickup._collider = col;
            pickup.Respawns = respawns;
            if (respawns)
            {
                pickup._original = weapon;
                pickup._sky = Atmosphere.AtmosphereController.Current;
                if (pickup._sky != null) pickup._sky.BloodMoonRose += pickup.Respawn;
            }
            pickup.Range = 2.4f;
            if (weapon.Rarity != ItemRarity.Common) LootBeam.Attach(go.transform, weapon.Rarity);
            GroundDrop.Settle(go.transform);
            return pickup;
        }

        private void OnDestroy()
        {
            if (_sky != null) _sky.BloodMoonRose -= Respawn;
        }

        public override void Interact(PlayerCharacter player)
        {
            if (Taken || Weapon == null) return;
            if (!player.GiveWeapon(Weapon)) return;
            Taken = true;
            enabled = false;
            if (_collider != null) _collider.enabled = false;
            var beam = GetComponentInChildren<LootBeam>();
            if (beam != null) Destroy(beam.gameObject);
            PickupFlight.Lift(transform, player, true, Respawns);
        }

        /// <summary>Blood moon: the world weapon is back, fresh.</summary>
        public void Respawn()
        {
            if (!Respawns || !Taken || _original == null) return;
            Weapon = new WeaponInstance(_original.Definition) { Modifier = _original.Modifier, ModifierValue = _original.ModifierValue, Traits = _original.Traits };
            Taken = false;
            if (TryGetComponent<PickupFlight>(out var flight)) flight.ReturnToGround();
            if (_collider != null) _collider.enabled = true;
            enabled = true;
        }
    }

    /// <summary>A material on the ground. One press of the use key takes every one in reach.</summary>
    public sealed class MaterialPickup : MonoBehaviour
    {
        public MaterialDefinition Material;
        public int Amount = 1;

        internal static readonly List<MaterialPickup> Active = new List<MaterialPickup>();

        public static MaterialPickup Spawn(MaterialDefinition material, Vector3 position, int amount = 1)
        {
            var pickup = Create(material, position, amount);
            GatheredGoods.Build(pickup.transform, material);
            GroundDrop.Settle(pickup.transform);
            return pickup;
        }

        public bool Taken { get; private set; }

        // The valley supplies its own fruit and branches from the region library.
        internal static MaterialPickup Create(MaterialDefinition material, Vector3 position, int amount = 1)
        {
            var go = new GameObject("Material: " + material.Name);
            go.transform.position = position;
            var pickup = go.AddComponent<MaterialPickup>();
            pickup.Material = material;
            pickup.Amount = amount;
            return pickup;
        }

        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);

        /// <summary>The closest material within reach and how many there are. Those nearby glint.</summary>
        internal static MaterialPickup Nearest(Vector3 at, float radius, PickupCue cue, out int count)
        {
            MaterialPickup best = null;
            var bestDistance = radius * radius;
            count = 0;
            foreach (var p in Active)
            {
                if (p == null) continue;
                var point = p.transform.position;
                var distance = (point - at).sqrMagnitude;
                if (distance < 256f && cue != null) cue.Glint(point, distance, false);
                if (distance > radius * radius) continue;
                count += p.Amount;
                if (distance > bestDistance) continue;
                bestDistance = distance;
                best = p;
            }
            return best;
        }

        /// <summary>Called when the player presses the use key: collects everything within reach.</summary>
        public static void CollectAround(PlayerCharacter player, float radius)
        {
            var at = player.transform.position;
            var full = false;
            for (var i = Active.Count - 1; i >= 0; i--)
            {
                var p = Active[i];
                if (p == null) continue;
                if ((p.transform.position - at).sqrMagnitude > radius * radius) continue;
                if (!player.HasRoom(p.Material))
                {
                    full = true;
                    continue;
                }

                p.Taken = true;
                p.enabled = false; // Removes just this entry before inventory callbacks.
                player.AddMaterial(p.Material, p.Amount);
                PickupFlight.Lift(p.transform, player, false, false);
            }

            if (full) player.AddLog("Mochila cheia.");
        }
    }

    /// <summary>A lit fire: warms the air around it and, with a pot, lets the player cook.</summary>
    public sealed class Campfire : MonoBehaviour
    {
        public bool IsLit = true;
        public bool HasPot = true;
    }

    /// <summary>Cooking pot over a fire. Opens the cooking screen.</summary>
    public sealed class CookingPot : Interactable
    {
        /// <summary>The pot of the first camp, where the journey starts; other rests have their own.</summary>
        public static CookingPot AtEntrance
        {
            get
            {
                var first = GameObject.Find("Fogueira da entrada");
                return first != null && first.TryGetComponent<CookingPot>(out var pot) ? pot : FindAnyObjectByType<CookingPot>();
            }
        }

        public static event Action<CookingPot> Opened;

        public override string Prompt => "Cozinhar";

        public override void Interact(PlayerCharacter player) => Opened?.Invoke(this);
    }

    /// <summary>Goddess statue: trades 4 Spirit Orbs for a Heart Container or a Stamina Vessel.</summary>
    public sealed class GoddessStatue : Interactable
    {
        public static event Action<GoddessStatue> Opened;

        public override string Prompt => "Rezar";

        public override void Interact(PlayerCharacter player) => Opened?.Invoke(this);
    }

    /// <summary>A sleeping spot: skips to morning, noon or night and heals.</summary>
    public sealed class RestSpot : Interactable
    {
        public static event Action<RestSpot> Opened;

        /// <summary>The building the bed stands in, or null.</summary>
        internal string House;
        /// <summary>Name of the villager who is sleeping in it, or null.</summary>
        internal string Sleeper;

        public override string Prompt => Sleeper != null ? "Cama ocupada" : "Descansar";

        public override void Interact(PlayerCharacter player)
        {
            if (Sleeper != null) player.Tell(Sleeper, "Dorme pesado. Melhor procurar outra cama.");
            else Opened?.Invoke(this);
        }
    }

    /// <summary>Finds what is in reach each frame, shows its prompt and, only on the button, uses it or takes it.
    /// Nothing is collected by walking over it. Whoever is under the dot in the middle of the view comes first, then the closest thing.</summary>
    public sealed class PlayerInteractor : MonoBehaviour
    {
        public PlayerInputReader Input;
        public PlayerCharacter Character;
        public Camera ViewCamera;

        private const float MaterialReach = 1.8f;

        /// <summary>The person aimed at, or the nearest pot, statue, chest, weapon or piece of clothing.</summary>
        public Interactable Current { get; private set; }
        /// <summary>Nearest material on the ground.</summary>
        public MaterialPickup Goods { get; private set; }

        /// <summary>What the use key does now, or null.</summary>
        public string Prompt
        {
            get
            {
                if (!GoodsFirst) return Current != null ? Current.Prompt : null;
                if (_promptFor != Goods || _promptCount != _goodsCount)
                {
                    _promptFor = Goods;
                    _promptCount = _goodsCount;
                    _prompt = "Pegar " + Goods.Material.Name + (_goodsCount > 1 ? $" e mais {_goodsCount - 1}" : "");
                }
                return _prompt;
            }
        }

        private bool GoodsFirst => Goods != null && (Current == null || !Current.ByAim && Distance(Goods) < Distance(Current));
        private float Distance(Component thing) => Vector3.Distance(transform.position, thing.transform.position);
        private MaterialPickup _promptFor;
        private int _goodsCount, _promptCount;
        private string _prompt;

        /// <summary>Raised when the player uses something or takes gear (drives the pick-up animation).</summary>
        public event Action Interacted;
        internal PickupCue Cue { get; private set; }

        private void Awake() => Cue = PickupCue.Attach(transform);

        private void Update()
        {
            if (Character == null) return;
            var position = transform.position;
            Goods = MaterialPickup.Nearest(position, MaterialReach, Cue, out _goodsCount);
            foreach (var item in Interactable.Active)
            {
                if (item is not WeaponPickup gear || gear.Taken) continue;
                var point = gear.transform.position;
                Cue.Glint(point, (point - position).sqrMagnitude, true);
            }
            Interactable person = null;
            if (ViewCamera != null)
            {
                var view = ViewCamera.transform;
                person = Interactable.Pointed(position, new Ray(view.position, view.forward), Current);
            }
            Current = person != null ? person : Interactable.Nearest(position);
            if (Input == null || !Input.InteractPressed) return;
            if (!GoodsFirst && Current != null)
            {
                Current.Interact(Character);
                if (Current is not WeaponPickup pickup || pickup.Taken)
                {
                    Interacted?.Invoke();
                    return;
                }
                // The bag has no room for this weapon: the materials around it can still be taken.
            }
            if (Goods != null) MaterialPickup.CollectAround(Character, MaterialReach);
        }
    }
}
