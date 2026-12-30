using UnityEngine;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Zeldexile.Player;

namespace Zeldexile.World.Region
{
    /// <summary>The gate of the corral: it opens with the use key, away from whoever pushes it, waits for anyone in its way and
    /// shuts by itself when the hero is gone, so the herd stays in.</summary>
    internal sealed class CorralGate : Interactable
    {
        internal static CorralGate Current { get; private set; }

        private const float Seconds = 1.5f, Wide = 96f, Forgotten = 6.5f, Thick = 0.55f;

        internal bool Open { get; private set; }
        /// <summary>Degrees the leaf is turned: positive to the outside.</summary>
        internal float Angle { get; private set; }
        internal bool Still => Mathf.Approximately(Angle, _goal);
        internal Transform Leaf { get; private set; }

        private float _goal, _from, _way = 1f, _length;
        private bool _landed = true;
        private AudioSource _voice;
        private AudioClip _creak, _thud;

        public override string Prompt => Open ? "Fechar a porteira" : "Abrir a porteira";

        public override void Interact(PlayerCharacter player)
        {
            var outside = transform.InverseTransformPoint(player.transform.position).z > 0f;
            Swing(!Open, outside);
        }

        /// <summary>at: the middle of the way in; hinge and latch in the axes of the site.</summary>
        internal static CorralGate Hang(Transform parent, Vector3 hinge, Vector3 latch, System.Action<CampCraft, Transform> show)
        {
            var go = new GameObject("Porteira do curral");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = (hinge + latch) * 0.5f;
            var gate = go.AddComponent<CorralGate>();
            gate.Range = 2.3f;
            gate._length = Vector3.Distance(hinge, latch);
            gate.Leaf = new GameObject("Folha da porteira").transform;
            gate.Leaf.SetParent(go.transform, false);
            gate.Leaf.localPosition = hinge - go.transform.localPosition;
            var craft = new CampCraft(null, Vector3.zero, 977);
            craft.GateLeaf(gate._length);
            show(craft, gate.Leaf);
            var solid = gate.Leaf.gameObject.AddComponent<BoxCollider>();
            solid.center = new Vector3(gate._length * 0.5f, 0.70f, 0f);
            solid.size = new Vector3(gate._length - 0.16f, 1.36f, 0.12f);
            gate.Leaf.gameObject.AddComponent<NoHolds>();
            var body = gate.Leaf.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            gate._voice = go.AddComponent<AudioSource>();
            gate._voice.playOnAwake = false;
            gate._voice.spatialBlend = 0.9f;
            gate._voice.minDistance = 2.5f;
            gate._voice.maxDistance = 22f;
            gate._voice.dopplerLevel = 0f;
            gate._creak = RegionAssets.Own(go, HeroChest.Creak(1.35f, 0.55f, 0.9f, false));
            gate._thud = RegionAssets.Own(go, HeroChest.Thud());
            Current = gate;
            return gate;
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        internal void Swing(bool open, bool fromOutside)
        {
            if (Open == open) return;
            Open = open;
            _from = Angle;
            _goal = open ? (fromOutside ? -Wide : Wide) : 0f;
            _way = 0f;
            _landed = false;
            _voice.Stop();
            _voice.pitch = open ? 0.92f : 1f;
            _voice.PlayOneShot(_creak, 0.5f);
        }

        private void Update()
        {
            var world = RegionWorld.Current;
            var hero = world != null ? world.Player : null;
            if (Open && Still && hero != null && (hero.transform.position - transform.position).sqrMagnitude > Forgotten * Forgotten) Swing(false, false);
            if (_way >= 1f) return;
            var next = Mathf.Clamp01(_way + Time.deltaTime / Seconds);
            var angle = Mathf.Lerp(_from, _goal, next * next * (3f - 2f * next));
            // It does not sweep people or cattle away: it waits for them to step aside.
            if (hero != null && Hits(angle, hero.transform.position) || CorralHerd.InTheWay(p => Hits(angle, p))) return;
            _way = next;
            Angle = _way >= 1f ? _goal : angle;
            Leaf.localRotation = Quaternion.Euler(0f, -Angle, 0f);
            if (_landed || _way < 1f) return;
            _landed = true;
            _voice.pitch = Open ? 1.2f : 0.85f;
            _voice.PlayOneShot(_thud, Open ? 0.15f : 0.5f);
        }

        private bool Hits(float angle, Vector3 p)
        {
            var local = Quaternion.Euler(0f, angle, 0f) * (transform.InverseTransformPoint(p) - Leaf.localPosition);
            var before = Quaternion.Euler(0f, Angle, 0f) * (transform.InverseTransformPoint(p) - Leaf.localPosition);
            // Only what the leaf comes closer to stops it.
            return local.x > -0.1f && local.x < _length + 0.25f && Mathf.Abs(local.z) < Thick && Mathf.Abs(local.z) < Mathf.Abs(before.z);
        }
    }
}
