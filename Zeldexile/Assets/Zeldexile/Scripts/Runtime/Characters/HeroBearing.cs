namespace Zeldexile.Characters
{
    /// <summary>
    /// How a hero carries the same captured movement, in degrees and metres over the shared poses (the owner's words,
    /// 27 December 2026). Kaya is manly, confident, a warrior: a broad base, an open chest, the arms off the body and
    /// shoulders that roll with the step. Anahí is feminine and delicate: the weight on one leg, a light swing of the
    /// hips, the arms close and soft hands. With a weapon in hand, crouched or in a fight nothing here applies.
    /// </summary>
    internal sealed class HeroBearing
    {
        /// <summary>Bodies that are nobody's: the poses as they are.</summary>
        internal static readonly HeroBearing Plain = new HeroBearing();

        /// <summary>Standing: how far each foot goes out (or in, below zero), and how much more the free knee bends.</summary>
        internal float Base, FreeKnee;
        /// <summary>Standing: the pelvis rises over the leg that carries the weight and moves above it.</summary>
        internal float Hip, Shift;
        /// <summary>How long a side keeps the weight, and how much of it is ever given back.</summary>
        internal float Settle = 12f, Ease = 0.5f;
        /// <summary>The breastbone up, and the head to one side.</summary>
        internal float Chest, HeadTilt;
        /// <summary>The upper arms off the body, the elbows' bend and the closing of the hands.</summary>
        internal float ArmsOut, Elbow, Fist, Wrist;
        /// <summary>Walking: the pelvis drops and turns more with each step, the shoulders roll, the arms open.</summary>
        internal float Swing, Turn, Shoulders, WalkArms;
        /// <summary>
        /// A walk of the hero's own, played bone for bone with free hands, and the pace it asks for (m/s; the shared walk is
        /// 1.6). Without one, the shared walk with the angles above.
        /// </summary>
        internal string WalkClip;
        internal float WalkSpeed;
        /// <summary>A way of standing of the hero's own, played bone for bone with free hands. Without one, the shared stance with the angles above.</summary>
        internal string StandClip;
        /// <summary>Setting off, stopping and turning the hero's own way, between that stance and that walk. Without them, the shared ones.</summary>
        internal StepNames Steps;
        /// <summary>Degrees to the hero's right that this stance looks: from there the picture of the inventory is taken, and the face meets the player.</summary>
        internal float Looks;
        /// <summary>Metres that picture is taken to the side of the hero: the weapon at the hip stands far out on one of them.</summary>
        internal float Aside;
        /// <summary>The feet stand on the shoe that is drawn, whichever it is (<see cref="SoleFit"/>), and not only on the height it declares.</summary>
        internal bool FitsSoles;

        /// <summary>How the arms hang and swing at a walk, a trot and a run (<see cref="LooseLimbs"/>): these reach the recorded gaits too.</summary>
        internal LimbManner Arms = new LimbManner();

        private static readonly HeroBearing Kaya = new HeroBearing
        {
            Base = 3.2f, FreeKnee = 0f, Hip = 1.0f, Shift = 0.006f, Settle = 15f, Ease = 0.6f,
            Chest = 4f, HeadTilt = 0f, ArmsOut = 5f, Elbow = 7f, Fist = 14f, Wrist = 0f,
            Swing = -0.6f, Turn = 0f, Shoulders = 2.6f, WalkArms = 3.5f,
            // Heavy arms off the body, the sword arm a little quieter than the other, and shoulders that work.
            Arms = new LimbManner { SwingL = 1.05f, SwingR = 0.94f, OpenRun = 2.5f, FoldRun = -2f, RollRun = 2f, Loose = 1f, Hand = 0.8f, Fist = 1.05f, FistRun = 0.88f },
        };

        private static readonly HeroBearing Anahi = new HeroBearing
        {
            Base = -6.2f, FreeKnee = 12f, Hip = 7f, Shift = 0.042f, Settle = 10f, Ease = 0.4f,
            Chest = 1.5f, HeadTilt = 4.5f, ArmsOut = -1.2f, Elbow = 3f, Fist = -9f, Wrist = 9f,
            Swing = 5.2f, Turn = 3.6f, Shoulders = -0.8f, WalkArms = -0.8f,
            // The owner's choice (27 December 2026): Mixamo's Catwalk Walk Forward, recorded at 1 m/s.
            WalkClip = "anahi_andar", WalkSpeed = 1.3f,
            // His too (28 December 2026): Catwalk Idle Twist R, the body turned to her right and the eyes back towards the front.
            StandClip = "anahi_parada", Looks = 29f, Aside = 0.05f, FitsSoles = true,
            // Made for her from those two (29 December 2026): Tools/Anahi/passos.
            Steps = new StepNames
            {
                Starts = new[]
                {
                    (0f, "anahi_arrancar_0"), (45f, "anahi_arrancar_d45"), (90f, "anahi_arrancar_d90"), (135f, "anahi_arrancar_d135"), (180f, "anahi_arrancar_d180"),
                    (-45f, "anahi_arrancar_e45"), (-90f, "anahi_arrancar_e90"), (-135f, "anahi_arrancar_e135"), (-180f, "anahi_arrancar_e180"),
                },
                StopLeft = "anahi_parar_e", StopRight = "anahi_parar_d", BackLeft = "anahi_voltar_d", BackRight = "anahi_voltar_e",
            },
            // Light arms close to the body, soft elbows, and hands that go last.
            Arms = new LimbManner { SwingL = 1.04f, SwingR = 0.97f, SwingWalk = 1.5f, OpenRun = -1f, Fold = 1.5f, FoldRun = 3f, RollRun = -0.8f, Loose = 1.15f, Hand = 1.5f, Fist = 0.85f, FistRun = 0.7f,
                // The owner (29 December 2026): at the trot her elbows moved too much. In beside the ribs, and nearly quiet.
                Trot = new TrotArms { Reach = 0.62f, ReachAt = -17f, Out = 0.35f, OutAt = 17f, Bend = 0.4f, BendAt = 84f, Across = 0.3f, AcrossAt = 14f } },
        };

        internal static HeroBearing Of(HeroModel hero) =>
            hero == HeroModel.Kaya ? Kaya : hero == HeroModel.Anahi ? Anahi : Plain;
    }
}
