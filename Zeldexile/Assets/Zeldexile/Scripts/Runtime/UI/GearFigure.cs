using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Gameplay;
using Zeldexile.Player;

namespace Zeldexile.UI
{
    /// <summary>
    /// The hero of the inventory: a body of its own that only stands and breathes, always the same way, whatever the one in the
    /// world was doing when the screen opened. It wears and carries what the hero does, with every weapon put away. It lives
    /// high over the valley, where there is no wind, no rain and no lamp, and exists for nobody but the studio's camera; with
    /// the screen closed it is switched off and costs nothing.
    /// </summary>
    [DefaultExecutionOrder(1395)] // After everything that shapes a body in a frame: the picture is of the finished pose.
    internal sealed class GearFigure : MonoBehaviour, IAnimationSource
    {
        private static readonly Vector3 Place = new Vector3(0f, World.Atmosphere.WindField.Still + 100f, 0f);

        private PlayerCharacter _character;
        private CharacterAnimator _animator;
        private GearStudio _studio;
        private KayaRig _clothes;
        private HeroExpression _face;
        private bool _open;
        private float _settling;
        private float _shotAt, _shotYaw;
        private HairChains Hair => _clothes != null ? _clothes.Hair : null;
        private bool _due;
        private int _frames;

        /// <summary>Degrees the player has turned the figure; it faces the camera when the screen opens.</summary>
        internal float Yaw;
        internal CharacterRig Rig { get; private set; }

        public Locomotion Locomotion => Locomotion.Grounded;
        public Vector3 Velocity => Vector3.zero;
        public float MaxGroundSpeed => 7f;

        /// <summary>Builds the body and lets it settle into its stance for a moment. Null when the hero has no model.</summary>
        internal static GearFigure Build(PlayerCharacter character, GearStudio studio)
        {
            if (!character.TryGetComponent<PlayerInputReader>(out var input)) return null;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var root = new GameObject("Figura do inventário");
            var rig = CharacterRig.Build(root.transform, PrototypeWorld.HeroStyle());
            if (rig == null)
            {
                Destroy(root);
                return null;
            }

            root.transform.position = Place;
            var figure = root.AddComponent<GearFigure>();
            figure._character = character;
            figure._studio = studio;
            figure.Rig = rig;
            figure._clothes = rig.GetComponent<KayaRig>();
            var animator = figure._animator = root.AddComponent<CharacterAnimator>();
            animator.Rig = rig;
            animator.Source = figure;
            animator.Rewind();
            // The sheaths are hung on the body as it was modelled: until they are, it does not move.
            animator.enabled = false;
            // Never runs: it is here to say that the sword lives in its sheath and that nothing is being done with it.
            var combat = root.AddComponent<PlayerCombat>();
            combat.enabled = false;
            combat.Input = input;
            combat.Character = character;
            combat.Rig = rig;
            var presenter = root.AddComponent<HeroPresenter>();
            presenter.Character = character;
            presenter.Combat = combat;
            presenter.Animator = animator;
            presenter.Rig = rig;
            SecondBlade.Attach(presenter);
            figure._face = rig.GetComponentInChildren<HeroExpression>(true);
            if (figure.Hair != null) figure.Hair.Calm = true;
            Debug.Log($"Inventário: figura de {Heroes.Current.Name} montada em {watch.ElapsedMilliseconds} ms");
            return figure;
        }

        /// <summary>The screen opened or closed. It always starts from the same breath, the same look and hair at rest.</summary>
        internal void Show(bool open)
        {
            if (_open == open) return;
            _open = open;
            if (!open)
            {
                gameObject.SetActive(false);
                return;
            }

            Yaw = 0f;
            _shotAt = -1f;
            // Off and on again: the hair and the cloth hang anew.
            gameObject.SetActive(false);
            _animator.Rewind();
            if (Rig.Direct != null) Rig.Direct.Pose();
            if (_face != null) _face.Rewind();
            if (_clothes != null) _clothes.Match(_character.Head, _character.Body, _character.Legs, _character.Hands, _character.Feet);
            if (_clothes != null) _clothes.WearHair(_character.Hair);
            if (Hair != null) Hair.Restart();
            gameObject.SetActive(true);
        }

        private void Update()
        {
            _animator.enabled = true;
            // Breathing moves it a fraction of a pixel in a frame: thirty pictures a second or a little more show all of it.
            // Turned by the player, it takes one in every frame.
            _due = !_open || Yaw != _shotYaw || Time.time - _shotAt > 0.024f || _shotAt < 0f;
            // Hair and skirts rest while they are not drawn.
            _studio.Reveal(transform, true);
        }

        private void LateUpdate()
        {
            if (_open && _due)
            {
                // The hair moves for the picture only, by all the time since the last one.
                if (Hair != null)
                {
                    Hair.enabled = false;
                    Hair.Tick(_shotAt < 0f ? Time.deltaTime : Time.time - _shotAt);
                }

                (_shotAt, _shotYaw) = (Time.time, Yaw);
                _studio.ShootHero(transform, Yaw + Rig.Bearing.Looks, Rig.Bearing.Aside);
            }

            // Nor does any other camera find it up there.
            _studio.Reveal(transform, false);
            if (_open) return;
            _settling += Time.deltaTime;
            if (++_frames > 30 && _settling > 1f) gameObject.SetActive(false);
        }
    }
}
