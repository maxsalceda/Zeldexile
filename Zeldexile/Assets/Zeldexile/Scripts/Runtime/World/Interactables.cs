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

        protected virtual void OnEnable() => Active.Add(this);
        protected virtual void OnDisable() => Active.Remove(this);

        public static Interactable Nearest(Vector3 position)
        {
            Interactable best = null;
            var bestDistance = float.MaxValue;
            foreach (var i in Active)
            {
                if (i == null || !i.isActiveAndEnabled) continue;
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
            PickupFlight.Lift(transform, player, true, Respawns);
        }

        /// <summary>Blood moon: the world weapon is back, fresh.</summary>
        public void Respawn()
        {
            if (!Respawns || !Taken || _original == null) return;
            Weapon = new WeaponInstance(_original.Definition) { Modifier = _original.Modifier, ModifierValue = _original.ModifierValue };
            Taken = false;
            if (TryGetComponent<PickupFlight>(out var flight)) flight.ReturnToGround();
            if (_collider != null) _collider.enabled = true;
            enabled = true;
        }
    }

    /// <summary>A material on the ground. Picked up by walking over it.</summary>
    public sealed class MaterialPickup : MonoBehaviour
    {
        public MaterialDefinition Material;
        public int Amount = 1;

        private static readonly List<MaterialPickup> Active = new List<MaterialPickup>();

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

        /// <summary>Called by the player each frame: collects everything within reach.</summary>
        public static void CollectAround(PlayerCharacter player, float radius) => CollectAround(player, radius, null);

        internal static void CollectAround(PlayerCharacter player, float radius, PickupCue cue)
        {
            var at = player.transform.position;
            for (var i = Active.Count - 1; i >= 0; i--)
            {
                var p = Active[i];
                if (p == null) continue;
                var point = p.transform.position;
                var distance = (point - at).sqrMagnitude;
                if (distance > radius * radius)
                {
                    if (distance < 256f && cue != null) cue.Glint(point, distance, false);
                    continue;
                }
                p.Taken = true;
                p.enabled = false; // Removes just this entry before inventory callbacks.
                player.AddMaterial(p.Material, p.Amount);
                PickupFlight.Lift(p.transform, player, false, false);
            }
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

    /// <summary>A sleeping spot: skips to morning or night (and lets the clock pass).</summary>
    public sealed class RestSpot : Interactable
    {
        public static event Action<RestSpot> Opened;

        public override string Prompt => "Descansar";

        public override void Interact(PlayerCharacter player) => Opened?.Invoke(this);
    }

    /// <summary>Finds the nearest interactable each frame, shows its prompt and uses it on the button.</summary>
    public sealed class PlayerInteractor : MonoBehaviour
    {
        public PlayerInputReader Input;
        public PlayerCharacter Character;

        public Interactable Current { get; private set; }

        /// <summary>Raised when the player uses something (drives the pick-up animation).</summary>
        public event Action Interacted;
        internal PickupCue Cue { get; private set; }

        private void Awake() => Cue = PickupCue.Attach(transform);

        private void Update()
        {
            if (Character == null) return;
            MaterialPickup.CollectAround(Character, 1.3f, Cue);
            var position = transform.position;
            foreach (var item in Interactable.Active)
            {
                if (item is not WeaponPickup gear || gear.Taken) continue;
                var point = gear.transform.position;
                Cue.Glint(point, (point - position).sqrMagnitude, true);
            }
            Current = Interactable.Nearest(position);
            if (Current != null && Input != null && Input.InteractPressed)
            {
                Current.Interact(Character);
                if (Current is not WeaponPickup pickup || pickup.Taken) Interacted?.Invoke();
            }
        }
    }
}
