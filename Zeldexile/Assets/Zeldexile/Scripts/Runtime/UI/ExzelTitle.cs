using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.Video;
using Zeldexile.Domain;
using Zeldexile.Gameplay;

namespace Zeldexile.UI
{
    public sealed class ExzelTitle : MonoBehaviour
    {
        enum Entry { Continue, New, Video, Replay, Quit, Back, Restart, Setting }
        static readonly Color Gold = new(1f, .84f, .49f);
        VideoPlayer film;
        Texture2D still, strip, spark, diamond, halo, ring, fall;
        /// <summary>The art out of focus, behind the heroes.</summary>
        RenderTexture soft;
        Font font;
        GUIStyle style;
        float started, opened, turned, leaving;
        bool menu, loading;
        /// <summary>Asking whether to leave the kept journey for a new one.</summary>
        bool asking;
        /// <summary>On the page of the screen: resolution, quality, frame rate.</summary>
        bool tuning;
        /// <summary>Choosing who is played. Nothing of the kept journey is touched before that is settled.</summary>
        bool choosing;
        int selected;
        /// <summary>The hero in the light of the choice page, and whether "Voltar" is what would be pressed there.</summary>
        int who;
        bool turning;
        /// <summary>How near the meadow the view is: 0 on the menu, 1 on the choice page.</summary>
        float near;
        float[] lit, seen;
        HeroStage stage;
        JourneyData journey;
        JourneyState kept;
        string note, warning;
        readonly List<(Entry what, string label)> rows = new();
        readonly GUIContent words = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => BuildCapture.Register("-zxmenu", Capture);

        /// <summary>
        /// "-zxshot path.png -zxmenu": the opening (path-intro), the menu (path), the opening again (path-replay), then the
        /// choice page with each hero in the light (path-escolha-(id)) and "Voltar" (path-escolha-voltar), worked with a
        /// keyboard and a mouse of its own; the hero of "-zxheroi", or the last one, goes to the valley (path-vale). Leaves
        /// with code 1 if a key or the mouse did not do its part, if giving up touched the journey or if another body came.
        /// </summary>
        static IEnumerator Capture(string path)
        {
            var stem = Path.ChangeExtension(path, null);
            var wrong = new List<string>();
            IEnumerator Shot(string name)
            {
                ScreenCapture.CaptureScreenshot(stem + name + ".png");
                yield return new WaitForSecondsRealtime(.5f);
            }
            yield return new WaitForSecondsRealtime(2);
            yield return Shot("-intro");
            yield return new WaitForSecondsRealtime(5.5f);
            yield return Shot("");
            yield return new WaitForSecondsRealtime(.5f);
            var title = FindAnyObjectByType<ExzelTitle>();
            title.Choose(Entry.Replay);
            yield return new WaitForSecondsRealtime(2);
            yield return Shot("-replay");
            title.Open();
            yield return new WaitForSecondsRealtime(1);
            title.Choose(Entry.Video);
            yield return new WaitForSecondsRealtime(.5f);
            if (title.rows.Count != DisplaySettings.Rows.Length+1) wrong.Add("a página de vídeo não abriu");
            yield return Shot("-video");
            title.Choose(Entry.Back);
            if (title.tuning) wrong.Add("Voltar não saiu da página de vídeo");

            var keys = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            IEnumerator Press(Key key)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(key));
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return null;
                yield return null;
            }
            IEnumerator Enter()
            {
                // An earlier capture left a journey of its own behind: then there is a question first.
                title.Choose(Entry.New);
                if (title.Asking) title.Choose(Entry.Restart);
                yield return BuildCapture.Until(() => title.Choosing, 60);
                if (!title.Choosing) wrong.Add("a página de escolha não ficou pronta em 60 s");
            }

            bool kept = File.Exists(JourneyFile.FilePath);
            yield return Enter();
            yield return Press(Key.Escape);
            yield return BuildCapture.Until(() => title.near <= 0, 5);
            if (title.choosing || title.near > 0) wrong.Add("Esc não voltou ao menu");
            if (File.Exists(JourneyFile.FilePath) != kept) wrong.Add("desistir da escolha tirou a jornada do lugar");
            yield return Enter();
            for (int i=0; i<Heroes.All.Count; i++) yield return Press(Key.LeftArrow);
            for (int i=0; i<Heroes.All.Count; i++)
            {
                if (i > 0) yield return Press(Key.RightArrow);
                if (title.who != i) wrong.Add("a seta não chegou a " + Heroes.All[i].Name);
                if (title.stage.Missing(i)) wrong.Add(Heroes.All[i].Name + " não tem modelo e apareceu só pelo nome");
                yield return new WaitForSecondsRealtime(1.4f);
                yield return Shot("-escolha-" + Heroes.All[i].Id);
                if (Cut(title.stage.Picture(i) as RenderTexture) is string cut) wrong.Add(Heroes.All[i].Name + ": " + cut);
            }
            yield return Press(Key.DownArrow);
            if (!title.turning) wrong.Add("a seta para baixo não chegou a Voltar");
            yield return Shot("-escolha-voltar");
            InputSystem.QueueStateEvent(mouse, new MouseState { position = title.Spot(0), delta = Vector2.one });
            yield return null;
            yield return null;
            if (title.who != 0 || title.turning) wrong.Add("o mouse sobre " + Heroes.All[0].Name + " não o destacou");

            int wanted = BuildCapture.Hero != null ? Index(Heroes.Find(BuildCapture.Hero).Id) : Heroes.All.Count-1;
            for (int i=0; i<wanted; i++) yield return Press(Key.RightArrow);
            yield return Press(Key.Enter);
            yield return BuildCapture.Until(() => RegionWorld.Current != null, 120);
            var world = RegionWorld.Current;
            if (world == null) wrong.Add("Enter não abriu o vale em 120 s");
            else
            {
                var hero = Heroes.All[wanted];
                if (Heroes.Current != hero) wrong.Add($"escolhi {hero.Name} e quem joga é {Heroes.Current.Name}");
                if (JourneyProof.Body(world) != hero.Id) wrong.Add($"escolhi {hero.Id} e o corpo no vale é {JourneyProof.Body(world)}");
                yield return new WaitForSecondsRealtime(6);
                yield return Shot("-vale");
            }
            foreach (var line in wrong) Debug.LogError("Abertura: " + line);
            Debug.Log($"Abertura: captura completa, {wrong.Count} problema(s)");
            Application.Quit(wrong.Count == 0 ? 0 : 1);
        }

        /// <summary>What is wrong with how somebody stands in their picture, or null: feet, hair and hands have to be inside it.</summary>
        static string Cut(RenderTexture picture)
        {
            if (picture == null) return null;
            var before = RenderTexture.active;
            RenderTexture.active = picture;
            var read = new Texture2D(picture.width, picture.height, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0,0,picture.width,picture.height),0,0);
            RenderTexture.active = before;
            var pixels = read.GetPixels32();
            Destroy(read);
            int w = picture.width, h = picture.height, left = w, right = -1, low = h, high = -1;
            for (int k=0; k<pixels.Length; k++)
            {
                if (pixels[k].a < 128) continue;
                left = Mathf.Min(left,k%w);
                right = Mathf.Max(right,k%w);
                low = Mathf.Min(low,k/w);
                high = Mathf.Max(high,k/w);
            }
            if (right < 0) return "não aparece na página de escolha";
            Debug.Log($"Abertura: {picture.name} ocupa {100*left/w}% a {100*right/w}% da largura e {100*low/h}% a {100*high/h}% da altura do quadro");
            return left < 3 || right > w-4 || low < 3 || high > h-4 ? "cortado pela borda do próprio quadro" : null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (SceneManager.GetActiveScene().name != "Abertura") return;
            var args = Environment.GetCommandLineArgs();
            foreach (var flag in new[] { "-ilha", "-vale", "-vitrine", "-zxbench" })
                if (Array.IndexOf(args, flag) >= 0) return;
            if (Array.IndexOf(args, "-zxshot") >= 0 && !BuildCapture.StartsAtTitle(args)) return;
            new GameObject("EXZEL").AddComponent<ExzelTitle>();
        }

        void Awake()
        {
            Current = this;
            var cam = gameObject.AddComponent<Camera>();
            cam.cullingMask = 0;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            still = Resources.Load<Texture2D>("Exzel");
            font = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Times New Roman" }, 36);
            strip = new Texture2D(256, 1);
            for (int i = 0; i < 256; i++)
                strip.SetPixel(i, 0, new Color(1, 1, 1, Mathf.Clamp01((127.5f - Mathf.Abs(i-127.5f))/60)));
            strip.Apply();
            spark = new Texture2D(64, 64);
            for (int y=0; y<64; y++)
            for (int x=0; x<64; x++)
            {
                float d = Vector2.Distance(new Vector2(x,y), new Vector2(31.5f,31.5f));
                spark.SetPixel(x,y,new Color(1,1,1,Mathf.Exp(-d*.18f)));
            }
            spark.Apply();
            diamond = new Texture2D(32, 32);
            for (int y=0; y<32; y++)
            for (int x=0; x<32; x++)
            {
                float d = Mathf.Abs(x-15.5f) + Mathf.Abs(y-15.5f);
                diamond.SetPixel(x,y,d > 15 ? Color.clear : d > 8 ? Gold : Color.cyan);
            }
            diamond.Apply();
            halo = Paint(128, 128, (x, y) => Mathf.SmoothStep(0, 1, 1-Mathf.Sqrt(x*x+y*y)));
            ring = Paint(256, 256, Ring);
            fall = Paint(1, 64, (_, y) => Mathf.SmoothStep(0, 1, (1-y)*.5f));
            soft = Soften(still);
            journey = JourneyFile.Read(out kept);
            if (journey != null) note = $"{Heroes.Find(journey.hero.body).Name}  ·  {journey.Played} de jogo  ·  {journey.Moment}  ·  {journey.place}";
            if (kept == JourneyState.Recovered) warning = "O último salvamento estava danificado. Esta jornada veio da cópia anterior a ele.";
            else if (kept == JourneyState.Unreadable) warning = "Não consegui ler a jornada guardada. O arquivo não será apagado.";
            else if (kept == JourneyState.Newer) warning = "A jornada guardada é de uma versão mais nova do jogo.";
            Arrange();
            lit = new float[Heroes.All.Count];
            seen = new float[Heroes.All.Count];
            who = Mathf.Max(0, Index(Heroes.Current.Id));
            stage = HeroStage.Open(journey != null ? Heroes.Find(journey.hero.body) : Heroes.Current);
            film = gameObject.AddComponent<VideoPlayer>();
            film.playOnAwake = false;
            film.renderMode = VideoRenderMode.APIOnly;
            film.audioOutputMode = VideoAudioOutputMode.Direct;
            film.url = Path.Combine(Application.streamingAssetsPath, "Exzel.mp4");
            film.loopPointReached += _ => Open();
            film.errorReceived += (_, error) => { Debug.LogWarning(error); Open(); };
            Play();
        }

        static int Index(string hero)
        {
            for (int i=0; i<Heroes.All.Count; i++)
                if (Heroes.All[i].Id == hero) return i;
            return -1;
        }

        /// <summary>A white picture whose alpha is given from -1 to 1 across and up it.</summary>
        static Texture2D Paint(int w, int h, Func<float, float, float> alpha)
        {
            var made = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y=0; y<h; y++)
            for (int x=0; x<w; x++)
                made.SetPixel(x, y, new Color(1,1,1,Mathf.Clamp01(alpha(w > 1 ? 2f*x/(w-1)-1 : 0, 2f*y/(h-1)-1))));
            made.Apply();
            return made;
        }

        /// <summary>The picture out of focus: halved three times, each step mixing neighbours, and brought back up twice.</summary>
        static RenderTexture Soften(Texture2D sharp)
        {
            // A blit leaves its picture as the one being drawn on: the splash screen would paint over it.
            var before = RenderTexture.active;
            RenderTexture made = null;
            foreach (int part in new[] { 2, 4, 8, 4, 2 })
            {
                var next = new RenderTexture(sharp.width/part, sharp.height/part, 0) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                Graphics.Blit(made != null ? made : sharp, next);
                if (made != null) { made.Release(); Destroy(made); }
                made = next;
            }
            RenderTexture.active = before;
            return made;
        }

        /// <summary>The circle of the emblem, laid on the ground: two lines, marks between them and four points of a compass.</summary>
        static float Ring(float x, float y)
        {
            float d = Mathf.Sqrt(x*x+y*y), turn = Mathf.Atan2(y,x)/(2*Mathf.PI);
            float line = Mathf.Max(1-Mathf.Abs(d-.80f)/.012f, 1-Mathf.Abs(d-.66f)/.009f);
            float mark = Mathf.Repeat(turn*24,1);
            if (d > .695f && d < .765f && mark > .36f && mark < .64f && Mathf.Repeat(turn*24,3) > 1) line = Mathf.Max(line,.75f);
            float a = Mathf.Abs(Mathf.Repeat(turn*4+.5f,1)-.5f)/4*2*Mathf.PI*d;
            line = Mathf.Max(line, (1-(Mathf.Abs(d-.80f)/.17f+a/.035f))*3);
            return line + .16f*Mathf.Clamp01(1-Mathf.Abs(d-.73f)/.16f);
        }

        void Play()
        {
            menu = false;
            started = Time.unscaledTime;
            film.Play();
        }

        void Open()
        {
            if (menu) return;
            menu = true;
            opened = Time.unscaledTime;
            asking = choosing = tuning = false;
            near = 0;
            Arrange();
            film.Stop();
        }

        /// <summary>The rows of the page on the screen. The first one is the safe choice.</summary>
        void Arrange()
        {
            rows.Clear();
            selected = 0;
            if (asking)
            {
                rows.Add((Entry.Back, "Voltar"));
                rows.Add((Entry.Restart, "Começar de novo"));
                return;
            }
            if (tuning)
            {
                foreach (var row in DisplaySettings.Rows) rows.Add((Entry.Setting, DisplaySettings.Name(row)));
                rows.Add((Entry.Back, "Voltar"));
                return;
            }
            if (journey != null) rows.Add((Entry.Continue, "Continuar"));
            rows.Add((Entry.New, "Novo jogo"));
            rows.Add((Entry.Video, "Vídeo"));
            rows.Add((Entry.Replay, "Rever abertura"));
            rows.Add((Entry.Quit, "Sair"));
        }

        /// <summary>The title on the screen, or null.</summary>
        internal static ExzelTitle Current { get; private set; }
        /// <summary>Its film has a picture, or the menu is open.</summary>
        internal bool Showing => menu || film != null && film.texture != null && film.frame > 0;
        internal bool Ready => menu && !loading;
        internal bool Asking => asking && !choosing;
        internal bool CanContinue => journey != null;
        /// <summary>The choice page is on the screen, whole, with everyone who has a model standing on it.</summary>
        internal bool Choosing
        {
            get
            {
                if (!choosing || near < 1) return false;
                for (int i=0; i<seen.Length; i++)
                    if (seen[i] < 1 && !stage.Missing(i)) return false;
                return true;
            }
        }
        /// <summary>Captures: skips the opening.</summary>
        internal void Skip() => Open();
        /// <summary>Captures: the first row, "Continuar" when there is a journey.</summary>
        internal void ChooseContinue() => Choose(Entry.Continue);
        internal void ChooseNew() => Choose(asking ? Entry.Restart : Entry.New);
        internal void ChooseBack() => Choose(Entry.Back);
        internal void ChooseHero(string id) => Depart(Heroes.Find(id));
        /// <summary>Where a hero of the choice page is on the screen, in pixels from its lower left corner, for the mouse of a capture.</summary>
        Vector2 Spot(int hero)
        {
            var at = Card(hero).center;
            return new Vector2(Screen.width*.5f+(at.x-800)*Scale,Screen.height*.5f-(at.y-450)*Scale);
        }

        void Choose(Entry what)
        {
            switch (what)
            {
                case Entry.Replay: Play(); return;
                case Entry.Quit: Application.Quit(); return;
                case Entry.Video:
                    tuning = true;
                    Arrange();
                    return;
                case Entry.Setting:
                    DisplaySettings.Change(DisplaySettings.Rows[selected], 1);
                    return;
                case Entry.Back when tuning:
                    tuning = false;
                    Arrange();
                    selected = rows.FindIndex(r => r.what == Entry.Video);
                    return;
                case Entry.Back:
                    asking = false;
                    Arrange();
                    // Back from the heroes, on the row that led to them.
                    if (choosing) selected = rows.FindIndex(r => r.what == Entry.New);
                    choosing = false;
                    return;
                case Entry.New when kept != JourneyState.None && !asking:
                    asking = true;
                    Arrange();
                    return;
                case Entry.New:
                case Entry.Restart:
                    // The rows stay as they are, fading while the view comes down to the meadow.
                    choosing = true;
                    turning = false;
                    turned = Time.unscaledTime;
                    return;
            }
            Leave(journey, null);
        }

        /// <summary>Somebody was chosen: only now does the old journey go to the shelf.</summary>
        void Depart(HeroDefinition hero)
        {
            if (kept != JourneyState.None && !JourneyFile.Shelve())
            {
                warning = "Não consegui guardar a jornada antiga, então nada mudou. Tente outra vez.";
                Choose(Entry.Back);
                return;
            }
            Leave(null, hero.Id);
        }

        void Leave(JourneyData which, string hero)
        {
            JourneyKeeper.Begin(which, hero);
            leaving = Time.unscaledTime;
            loading = true;
            LoadingMark.Begin("vale", () => RegionWorld.Current != null);
        }

        float Scale => Mathf.Min(Screen.width/1600f, Screen.height/900f);
        /// <summary>The whole screen in the units of the page, whatever its shape: the 1600 x 900 of the art lie in the middle.</summary>
        Rect Sight => new(800-Screen.width/Scale*.5f, 450-Screen.height/Scale*.5f, Screen.width/Scale, Screen.height/Scale);
        Rect Row(int i) => asking ? new(600, 690 + 78*i, 400, 68) : rows.Count > 4 ? new(600, 526 + 69*i, 400, 62) : rows.Count > 3 ? new(600, 540 + 78*i, 400, 68) : new(600, 561 + 78*i, 400, 68);

        // The choice page, from the bottom up: "Voltar", what the hero is like, the name, the ground, the hero, the question.
        float Feet => Sight.yMax-216;
        float Tall => Mathf.Min(Feet-Sight.y-126, 780);
        /// <summary>A metre of the heroes' world: the tallest hair fits in the height there is.</summary>
        float Metre => Tall/1.80f;
        Rect Card(int i)
        {
            float half = Mathf.Clamp(Sight.width*.17f,272,350);
            return new(800+(2*i-Heroes.All.Count)*half, Feet-Tall, 2*half, Tall+148);
        }
        Rect Return => new(690, Sight.yMax-58, 220, 42);

        void Update()
        {
            // Whoever only continues does not wait for two bodies to be built.
            stage.Wanted = menu && !loading && (journey == null || asking || choosing);
            if (stage.Waited) LoadingMark.Begin("heróis", () => stage == null || !stage.Waited, .12f);
            // The long frames fall before the menu starts to show, where nothing is moving yet.
            if (stage.Step() && Time.unscaledTime-opened < .3f) opened = Time.unscaledTime;
            float step = Mathf.Min(Time.unscaledDeltaTime,1/30f);
            near = Mathf.MoveTowards(near, choosing ? 1 : 0, step*(choosing ? 1.35f : 2.2f));
            stage.Show(near > 0);
            if (near > 0)
            {
                stage.Size(HeroStage.Tall*Metre*Scale);
                for (int i=0; i<lit.Length; i++)
                {
                    lit[i] = Mathf.Lerp(lit[i], who == i ? 1 : 0, 1-Mathf.Exp(-9*step));
                    seen[i] = stage.Here(i) ? Mathf.MoveTowards(seen[i], 1, step*(near > .45f ? 2.4f : 0)) : 0;
                }
            }
            else Array.Clear(seen, 0, seen.Length);
            if (loading)
            {
                if (Time.unscaledTime-leaving > .45f)
                {
                    enabled = false;
                    // The bodies, their pictures and their light end with the page.
                    Destroy(stage.gameObject);
                    SceneManager.LoadScene("ValeInicial");
                }
                return;
            }
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            var mouse = Mouse.current;
            bool ok = kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
                      || pad != null && pad.buttonSouth.wasPressedThisFrame;
            bool click = mouse != null && mouse.leftButton.wasPressedThisFrame;
            bool escape = kb?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true;
            if (!menu)
            {
                if (ok || click || kb?.escapeKey.wasPressedThisFrame == true ||
                    pad?.startButton.wasPressedThisFrame == true || Time.unscaledTime-started > 10) Open();
                return;
            }
            if (Time.unscaledTime-Mathf.Max(opened,turned) < .18f) return;
            Vector2? point = null;
            if (mouse != null && (click || mouse.delta.ReadValue().sqrMagnitude > 0))
            {
                var pos = mouse.position.ReadValue();
                point = new Vector2(800+(pos.x-Screen.width*.5f)/Scale,450+(Screen.height*.5f-pos.y)/Scale);
            }
            if (choosing)
            {
                Decide(kb,pad,point,ok,click,escape);
                return;
            }
            if (point != null)
                for (int i=0; i<rows.Count; i++)
                    if (Row(i).Contains(point.Value)) { selected = i; ok |= click; }
            if ((asking || tuning) && escape)
            {
                Choose(Entry.Back);
                return;
            }
            if (kb?.upArrowKey.wasPressedThisFrame == true || kb?.wKey.wasPressedThisFrame == true ||
                pad?.dpad.up.wasPressedThisFrame == true || pad?.leftStick.up.wasPressedThisFrame == true)
                selected = (selected+rows.Count-1)%rows.Count;
            if (kb?.downArrowKey.wasPressedThisFrame == true || kb?.sKey.wasPressedThisFrame == true ||
                pad?.dpad.down.wasPressedThisFrame == true || pad?.leftStick.down.wasPressedThisFrame == true)
                selected = (selected+1)%rows.Count;
            if (rows[selected].what == Entry.Setting)
            {
                if (kb?.leftArrowKey.wasPressedThisFrame == true || kb?.aKey.wasPressedThisFrame == true ||
                    pad?.dpad.left.wasPressedThisFrame == true || pad?.leftStick.left.wasPressedThisFrame == true)
                    DisplaySettings.Change(DisplaySettings.Rows[selected], -1);
                else if (kb?.rightArrowKey.wasPressedThisFrame == true || kb?.dKey.wasPressedThisFrame == true ||
                    pad?.dpad.right.wasPressedThisFrame == true || pad?.leftStick.right.wasPressedThisFrame == true)
                    DisplaySettings.Change(DisplaySettings.Rows[selected], 1);
            }
            if (ok) Choose(rows[selected].what);
        }

        void Decide(Keyboard kb, Gamepad pad, Vector2? point, bool ok, bool click, bool escape)
        {
            int before = who;
            if (point != null)
            {
                if (Return.Contains(point.Value)) { turning = true; ok |= click; }
                else for (int i=0; i<Heroes.All.Count; i++)
                    if (Card(i).Contains(point.Value)) { who = i; turning = false; ok |= click; }
            }
            if (kb?.leftArrowKey.wasPressedThisFrame == true || kb?.aKey.wasPressedThisFrame == true ||
                pad?.dpad.left.wasPressedThisFrame == true || pad?.leftStick.left.wasPressedThisFrame == true)
                { who = Mathf.Max(0,who-1); turning = false; }
            if (kb?.rightArrowKey.wasPressedThisFrame == true || kb?.dKey.wasPressedThisFrame == true ||
                pad?.dpad.right.wasPressedThisFrame == true || pad?.leftStick.right.wasPressedThisFrame == true)
                { who = Mathf.Min(Heroes.All.Count-1,who+1); turning = false; }
            if (kb?.downArrowKey.wasPressedThisFrame == true || kb?.sKey.wasPressedThisFrame == true ||
                pad?.dpad.down.wasPressedThisFrame == true || pad?.leftStick.down.wasPressedThisFrame == true) turning = true;
            if (kb?.upArrowKey.wasPressedThisFrame == true || kb?.wKey.wasPressedThisFrame == true ||
                pad?.dpad.up.wasPressedThisFrame == true || pad?.leftStick.up.wasPressedThisFrame == true) turning = false;
            if (who != before) stage.Gust();
            if (escape || ok && turning) Choose(Entry.Back);
            // Not before the page is there: a second press on "Novo jogo" would choose without having seen anybody.
            else if (ok && near >= 1) Depart(Heroes.All[who]);
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            float t = Time.unscaledTime;
            GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width*.5f-800*Scale,Screen.height*.5f-450*Scale,0),
                                        Quaternion.identity,Vector3.one*Scale);
            if (!menu)
            {
                if (film.texture) GUI.DrawTexture(new Rect(0,0,1600,900),film.texture);
                return;
            }
            float come = Mathf.SmoothStep(0,1,near);
            Backdrop(come);
            float alpha = Mathf.SmoothStep(0,1,(t-opened)*1.8f);
            var sight = Sight;
            for (int i=1; i<=62; i++)
            {
                float age = Mathf.Repeat(t*.08f+i*.618f,1);
                float x = Mathf.Repeat(i*379,1600)+28*Mathf.Sin(t*.7f+i);
                float y = 940-820*age;
                // On the choice page they rise all over the screen, not only over the art.
                x = 800+(x-800)*Mathf.Lerp(1,sight.width/1600,come);
                y = 450+(y-450)*Mathf.Lerp(1,sight.height/900,come);
                var tint = i%2==0 ? Gold : new Color(.24f,1,1);
                GUI.color = new Color(tint.r,tint.g,tint.b,alpha*Mathf.Sin(age*Mathf.PI));
                GUI.DrawTexture(new Rect(x-20,y-20,40,40),spark);
                GUI.DrawTexture(new Rect(x-4,y-4,8,8),spark);
            }
            style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, font = font,
                padding = new RectOffset(), normal = { textColor = Color.white } };
            if (near > 0) Choice(Mathf.SmoothStep(0,1,near*1.9f-.9f),t);
            alpha *= 1-Mathf.SmoothStep(0,1,near*2.4f);
            if (alpha > 0) Menu(alpha,t);
            if (loading)
            {
                GUI.color = new Color(0,0,0,Mathf.Clamp01((t-leaving)*3));
                GUI.DrawTexture(sight,Texture2D.whiteTexture);
            }
        }

        void Menu(float alpha, float t)
        {
            if (asking) Question(alpha);
            for (int i=0; i<rows.Count; i++)
            {
                var row = Row(i);
                bool active = selected == i;
                // The journey says where it stopped, under its own row.
                bool told = rows[i].what == Entry.Continue;
                // Whose it is, for how long, when and where: a longer line than a name, on a wider strip.
                bool setting = rows[i].what == Entry.Setting;
                float half = told ? 340 : setting ? 420 : 270;
                GUI.color = new Color(.01f,active ? .18f : .065f,active ? .22f : .12f,alpha*.93f);
                GUI.DrawTexture(new Rect(800-half,row.y,2*half,row.height),strip);
                GUI.color = new Color(1,.84f,.49f,alpha*(active ? 1 : .5f));
                GUI.DrawTexture(new Rect(814-half,row.y,2*half-28,active ? 2 : 1),strip);
                GUI.DrawTexture(new Rect(814-half,row.yMax-1,2*half-28,active ? 2 : 1),strip);
                if (active) Diamonds(row.center+Vector2.up*(told ? -11 : setting ? -9 : 0),(setting ? 300 : 145)+4*Mathf.Sin(t*3),alpha);
                if (setting)
                {
                    var hue = active ? new Color(1,.87f,.57f,alpha) : new Color(1,.97f,.88f,alpha);
                    Line(new Rect(row.x,row.y+3,row.width,34),rows[i].label+":  "+DisplaySettings.Value(DisplaySettings.Rows[i]),active ? 26 : 24,hue,wide: 560);
                    Line(new Rect(row.x,row.y+35,row.width,23),DisplaySettings.About(DisplaySettings.Rows[i]),17,new Color(.86f,.97f,.95f,alpha*(active ? 1 : .88f)),wide: 700);
                    continue;
                }
                style.fontSize = active ? 36 : 31;
                GUI.color = active ? new Color(1,.87f,.57f,alpha) : new Color(1,.97f,.88f,alpha);
                GUI.Label(told ? new Rect(row.x,row.y-1,row.width,46) : row,rows[i].label,style);
                if (told) Line(new Rect(525,row.y+42,550,22),note,17,new Color(.80f,.95f,.93f,alpha*(active ? .95f : .7f)));
            }
            if (warning != null && !asking && !tuning)
                Line(new Rect(300,Row(rows.Count-1).yMax+7,1000,26),warning,18,new Color(1,.90f,.70f,alpha));
        }

        /// <summary>The art, and the way down from it to its own meadow, out of focus, where the heroes stand and there is no emblem.</summary>
        void Backdrop(float come)
        {
            GUI.color = Color.white;
            var whole = new Rect(0,0,1600,900);
            if (come <= 0)
            {
                GUI.DrawTexture(whole,still);
                return;
            }
            var sight = Sight;
            float high = 380, wide = Mathf.Min(1600,high*sight.width/sight.height);
            var meadow = new Rect(Mathf.Clamp(890-wide*.5f,0,1600-wide),900-high,wide,high);
            var where = Between(whole,sight,come);
            var from = Between(whole,meadow,come);
            var part = new Rect(from.x/1600,1-from.yMax/900,from.width/1600,from.height/900);
            GUI.DrawTextureWithTexCoords(where,still,part);
            if (soft == null) return;
            GUI.color = new Color(1,1,1,Mathf.Clamp01(come*1.2f));
            GUI.DrawTextureWithTexCoords(where,soft,part);
            GUI.color = new Color(.01f,.05f,.09f,.34f*come);
            GUI.DrawTexture(where,Texture2D.whiteTexture);
            GUI.color = new Color(0,.03f,.055f,.86f*come);
            GUI.DrawTexture(new Rect(where.x,where.yMax-430,where.width,430),fall);
            GUI.color = new Color(0,.03f,.055f,.60f*come);
            GUI.DrawTextureWithTexCoords(new Rect(where.x,where.y,where.width,260),fall,new Rect(0,1,1,-1));
        }

        static Rect Between(Rect a, Rect b, float k) =>
            new(Mathf.Lerp(a.x,b.x,k),Mathf.Lerp(a.y,b.y,k),Mathf.Lerp(a.width,b.width,k),Mathf.Lerp(a.height,b.height,k));

        void Choice(float alpha, float t)
        {
            var sight = Sight;
            var page = GUI.matrix;
            for (int i=0; i<Heroes.All.Count; i++)
            {
                var hero = Heroes.All[i];
                var card = Card(i);
                float x = card.center.x, feet = Feet, on = lit[i], there = Mathf.SmoothStep(0,1,seen[i]);
                bool active = who == i && !turning;
                float half = Mathf.Min(250,card.width*.5f-14);

                // A door of dark glass between two gold lines, warmer for whoever is in the light.
                GUI.color = new Color(.01f,Mathf.Lerp(.055f,.13f,on),Mathf.Lerp(.10f,.18f,on),alpha*Mathf.Lerp(.34f,.60f,on));
                GUI.DrawTexture(new Rect(x-half,card.y,half*2,feet+28-card.y),strip);
                GUI.color = new Color(1,.84f,.49f,alpha*Mathf.Lerp(.22f,.85f,on));
                GUI.DrawTexture(new Rect(x-half+12,card.y,half*2-24,on > .5f ? 2 : 1),strip);
                // The light of the river behind whoever is chosen.
                GUI.color = new Color(.34f,.80f,.82f,alpha*on*.34f);
                GUI.DrawTexture(new Rect(x-Tall*.46f,feet-Tall*.98f,Tall*.92f,Tall*1.04f),halo);

                // The circle of the emblem on the grass, turning slowly, and the shade of the feet over it.
                float wide = Mathf.Min(Metre*.80f,card.width*.46f);
                GUI.matrix = page*Matrix4x4.TRS(new Vector3(x,feet,0),Quaternion.identity,new Vector3(1,.25f,1))
                    *Matrix4x4.Rotate(Quaternion.Euler(0,0,t*(i%2 == 0 ? 5 : -5)));
                var line = Color.Lerp(new Color(.24f,.80f,.86f),new Color(.45f,1,.94f),on);
                GUI.color = new Color(line.r,line.g,line.b,alpha*Mathf.Lerp(.16f,.80f,on));
                GUI.DrawTexture(new Rect(-wide,-wide,2*wide,2*wide),ring);
                GUI.matrix = page;
                GUI.color = new Color(0,.02f,.04f,alpha*there*.75f);
                GUI.DrawTexture(new Rect(x-Metre*.42f,feet-Metre*.10f,Metre*.84f,Metre*.20f),halo);
                if (there > 0)
                {
                    float size = Metre*Mathf.Lerp(.955f,1,on);
                    float high = HeroStage.Tall*size, across = HeroStage.Wide*size;
                    var tint = Color.Lerp(new Color(.40f,.50f,.60f),Color.white,on);
                    GUI.color = new Color(tint.r,tint.g,tint.b,alpha*there);
                    GUI.DrawTexture(new Rect(x-across*.5f+(1-there)*(i*2 < Heroes.All.Count ? -22 : 22),feet-high*(1-stage.Ground),across,high),stage.Picture(i));
                }

                var name = new Rect(x-half,feet+28,half*2,56);
                GUI.color = new Color(.01f,Mathf.Lerp(.065f,.18f,on),Mathf.Lerp(.12f,.22f,on),alpha*.93f);
                GUI.DrawTexture(name,strip);
                GUI.color = new Color(1,.84f,.49f,alpha*Mathf.Lerp(.5f,1,on));
                GUI.DrawTexture(new Rect(name.x+12,name.y,name.width-24,active ? 2 : 1),strip);
                GUI.DrawTexture(new Rect(name.x+12,name.yMax-1,name.width-24,active ? 2 : 1),strip);
                if (active) Diamonds(name.center,125+4*Mathf.Sin(t*3),alpha);
                Line(name,hero.Name,active ? 36 : 31,Color.Lerp(new Color(1,.97f,.88f,alpha*.72f),new Color(1,.87f,.57f,alpha),on));
                Line(new Rect(x-half+6,name.yMax+8,half*2-12,54),hero.About,20,new Color(1,.97f,.88f,alpha*Mathf.Lerp(.55f,1,on)),true);
            }

            var top = new Rect(400,sight.y+34,800,70);
            GUI.color = new Color(.01f,.065f,.12f,alpha*.80f);
            GUI.DrawTexture(top,strip);
            GUI.color = new Color(1,.84f,.49f,alpha*.75f);
            GUI.DrawTexture(new Rect(top.x+40,top.y,top.width-80,1),strip);
            GUI.DrawTexture(new Rect(top.x+40,top.yMax-1,top.width-80,1),strip);
            Line(top,"Quem vai atravessar o mar?",38,new Color(1,.87f,.57f,alpha));

            GUI.color = new Color(.01f,turning ? .18f : .065f,turning ? .22f : .12f,alpha*.85f);
            GUI.DrawTexture(Return,strip);
            GUI.color = new Color(1,.84f,.49f,alpha*(turning ? 1 : .4f));
            GUI.DrawTexture(new Rect(Return.x+8,Return.y,Return.width-16,1),strip);
            GUI.DrawTexture(new Rect(Return.x+8,Return.yMax-1,Return.width-16,1),strip);
            if (turning) Diamonds(Return.center,72+3*Mathf.Sin(t*3),alpha);
            Line(Return,"Voltar",turning ? 25 : 22,turning ? new Color(1,.87f,.57f,alpha) : new Color(1,.97f,.88f,alpha*.85f));
        }

        void Diamonds(Vector2 center, float apart, float alpha)
        {
            GUI.color = new Color(1,1,1,alpha);
            for (int side=-1; side<=1; side+=2)
                GUI.DrawTexture(new Rect(center.x+side*apart-10,center.y-10,20,20),diamond);
        }

        void Question(float alpha)
        {
            GUI.color = new Color(.01f,.065f,.12f,alpha*.93f);
            GUI.DrawTexture(new Rect(380,556,840,112),strip);
            Line(new Rect(300,566,1000,48),"Começar uma jornada nova?",34,new Color(1,.87f,.57f,alpha));
            Line(new Rect(300,616,1000,34),journey != null ? $"A de {Heroes.Find(journey.hero.body).Name} ({journey.Moment}, {journey.place}) fica guardada em uma cópia."
                : "O arquivo da jornada antiga fica guardado em uma cópia.",20,new Color(1,.97f,.88f,alpha));
        }

        /// <summary>A text in its place; a long one gets smaller instead of leaving it.</summary>
        void Line(Rect where, string text, int size, Color ink, bool wrap = false, float wide = 0)
        {
            if (wide > 0) where = new Rect(where.center.x-wide*.5f,where.y,wide,where.height);
            style.fontSize = size;
            style.wordWrap = wrap;
            words.text = text;
            for (; style.fontSize > 9; style.fontSize--)
                if (wrap ? style.CalcHeight(words,where.width) <= where.height : style.CalcSize(words).x <= where.width) break;
            GUI.color = new Color(0,0,0,ink.a*.75f);
            GUI.Label(new Rect(where.x+1.5f,where.y+1.5f,where.width,where.height),text,style);
            GUI.color = ink;
            GUI.Label(where,text,style);
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            Destroy(strip);
            Destroy(spark);
            Destroy(diamond);
            Destroy(halo);
            Destroy(ring);
            Destroy(fall);
            if (soft != null) soft.Release();
            Destroy(soft);
            Destroy(font);
            Resources.UnloadAsset(still);
        }
    }
}
