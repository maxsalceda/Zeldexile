using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.Player
{
    /// <summary>
    /// The two places of the belt, on Q and E by default. Any flask goes in any of them, and either may be empty: then its
    /// key does nothing.
    /// </summary>
    public sealed partial class PlayerCharacter
    {
        public const int BeltPlaces = 2;
        private readonly FlaskItem[] _belt = new FlaskItem[BeltPlaces];
        private readonly bool[] _lingering = new bool[BeltPlaces];

        /// <summary>The flask in a place, or null.</summary>
        public FlaskItem Belt(int place) => _belt[place];

        /// <summary>Where a flask is in use, or -1 when it is in the bag.</summary>
        public int BeltPlaceOf(FlaskItem flask) => flask == null ? -1 : System.Array.IndexOf(_belt, flask);

        /// <summary>A flask found on the way goes to an empty place by itself, but takes nobody else's. False with the bag full.</summary>
        public bool GiveFlask(FlaskItem flask, bool silent = false)
        {
            if (!Room(System.Array.IndexOf(_belt, null) >= 0 ? 0 : 1, silent)) return false;
            Flasks.Add(flask);
            if (flask.Traits?.Unique != null) UniquesFound.Add(flask.Traits.Unique.Id);
            if (!silent) AddLog($"Pegou: {flask.Name}" + Summary(flask.Traits));
            var free = System.Array.IndexOf(_belt, null);
            if (free >= 0) Fasten(flask, free);
            else Changed?.Invoke();
            return true;
        }

        /// <summary>Puts a carried flask in a place. What was there goes to the bag, or to the place this one came from.</summary>
        public void Fasten(FlaskItem flask, int place)
        {
            var from = BeltPlaceOf(flask);
            if (flask == null || from == place || from < 0 && !Flasks.Remove(flask)) return;
            _vacated = _bag.IndexOf(flask);
            var other = _belt[place];
            _belt[place] = flask;
            if (from >= 0) _belt[from] = other;
            else if (other != null) PutAway(other);
            Recalculate();
        }

        public void Loosen(int place)
        {
            var flask = _belt[place];
            if (flask == null || !Room(1)) return;
            _belt[place] = null;
            PutAway(flask);
            Recalculate();
        }

        private void PutAway(FlaskItem flask)
        {
            flask.Stop();
            Flasks.Add(flask);
        }

        /// <summary>Takes a flask out of the bag or of the belt for good.</summary>
        public bool DiscardFlask(FlaskItem flask)
        {
            var place = BeltPlaceOf(flask);
            if (place >= 0)
            {
                _belt[place] = null;
                flask.Stop();
                Recalculate();
            }
            else if (!Flasks.Remove(flask)) return false;
            AddLog($"Largou {flask.Name}.");
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Drinks from one place. False when there is no flask, it is empty or still acting, or a sip would do nothing.
        /// </summary>
        public bool Drink(int place)
        {
            var flask = _belt[place];
            if (flask == null || Health == null || Health.IsDead) return false;
            var useful = flask.LifeShare > 0f && Health.Current < Health.Max || flask.ManaShare > 0f && !Mana.IsFull || flask.WorthAnytime;
            return useful && flask.Use();
        }

        /// <summary>What one defeated creature gives to the flasks in use.</summary>
        public void GainFlasks()
        {
            foreach (var flask in _belt) flask?.Gain(flask.KillGain);
        }

        /// <summary>A statue or a cooking fire fills the flasks in use.</summary>
        public void RefillFlasks()
        {
            var filled = false;
            foreach (var flask in _belt)
            {
                if (flask == null || flask.Full) continue;
                flask.Refill();
                filled = true;
            }
            if (filled) AddLog("Frascos reabastecidos.");
        }

        /// <summary>Points of life, or of mana, that a whole sip gives back to this hero as he is now.</summary>
        public float LifeFrom(FlaskItem flask) => flask.LifeShare * (Health != null ? Health.Max : 0f) * Stats.Multiplier(StatId.FlaskLifePercent);
        public float ManaFrom(FlaskItem flask) => flask.ManaShare * Mana.Max;

        private void TickFlasks(float dt)
        {
            var changed = false;
            for (var i = 0; i < BeltPlaces; i++)
            {
                var flask = _belt[i];
                if (flask != null)
                {
                    var sip = flask.Tick(dt);
                    if (sip > 0f && flask.LifeShare > 0f && Health != null) Health.Heal(sip * LifeFrom(flask));
                    if (sip > 0f && flask.ManaShare > 0f) Mana.Restore(sip * ManaFrom(flask));
                }

                var lingers = flask != null && flask.Lingers;
                changed |= lingers != _lingering[i];
                _lingering[i] = lingers;
            }

            if (changed) Recalculate();
        }

        /// <summary>What the last sips still give.</summary>
        private void AddFlaskStats()
        {
            foreach (var flask in _belt)
            {
                if (flask == null || !flask.Lingers) continue;
                Stats.Add(StatId.MoveSpeedPercent, flask.Haste);
                Stats.Add(StatId.DefenseBonus, flask.Guard);
            }
        }
    }
}
