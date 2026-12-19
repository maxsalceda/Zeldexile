using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Video;
using Zeldexile.Gameplay;

namespace Zeldexile.UI
{
    public sealed class ExzelTitle : MonoBehaviour
    {
        static readonly string[] Labels = { "Jogar", "Rever abertura", "Sair" };
        static readonly Color Gold = new(1f, .84f, .49f);
        VideoPlayer film;
        Texture2D still, strip, spark, diamond;
        Font font;
        GUIStyle style;
        float started, opened, leaving;
        bool menu, loading;
        int selected;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => BuildCapture.Register("-zxmenu", Capture);

        static IEnumerator Capture(string path)
        {
            yield return new WaitForSecondsRealtime(2);
            ScreenCapture.CaptureScreenshot(Path.ChangeExtension(path, null) + "-intro.png");
            yield return new WaitForSecondsRealtime(6);
            ScreenCapture.CaptureScreenshot(path);
            yield return new WaitForSecondsRealtime(1);
            var title = FindAnyObjectByType<ExzelTitle>();
            title.Choose(1);
            yield return new WaitForSecondsRealtime(2);
            ScreenCapture.CaptureScreenshot(Path.ChangeExtension(path, null) + "-replay.png");
            yield return new WaitForSecondsRealtime(.5f);
            title.Open();
            yield return new WaitForSecondsRealtime(1);
            title.Choose(0);
            yield return new WaitForSecondsRealtime(6);
            ScreenCapture.CaptureScreenshot(Path.ChangeExtension(path, null) + "-vale.png");
            yield return new WaitForSecondsRealtime(1);
            Application.Quit();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (SceneManager.GetActiveScene().name != "Abertura") return;
            var args = Environment.GetCommandLineArgs();
            foreach (var flag in new[] { "-ilha", "-vale", "-vitrine", "-zxbench" })
                if (Array.IndexOf(args, flag) >= 0) return;
            if (Array.IndexOf(args, "-zxshot") >= 0 && Array.IndexOf(args, "-zxmenu") < 0) return;
            new GameObject("EXZEL").AddComponent<ExzelTitle>();
        }

        void Awake()
        {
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
            film = gameObject.AddComponent<VideoPlayer>();
            film.playOnAwake = false;
            film.renderMode = VideoRenderMode.APIOnly;
            film.audioOutputMode = VideoAudioOutputMode.Direct;
            film.url = Path.Combine(Application.streamingAssetsPath, "Exzel.mp4");
            film.loopPointReached += _ => Open();
            film.errorReceived += (_, error) => { Debug.LogWarning(error); Open(); };
            Play();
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
            selected = 0;
            film.Stop();
        }

        void Choose(int index)
        {
            if (index == 1) { Play(); return; }
            if (index == 2) { Application.Quit(); return; }
            leaving = Time.unscaledTime;
            loading = true;
        }

        float Scale => Mathf.Min(Screen.width/1600f, Screen.height/900f);
        static Rect Row(int i) => new(600, 561 + 78*i, 400, 68);

        void Update()
        {
            if (loading)
            {
                if (Time.unscaledTime-leaving > .45f)
                {
                    enabled = false;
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
            if (!menu)
            {
                if (ok || click || kb?.escapeKey.wasPressedThisFrame == true ||
                    pad?.startButton.wasPressedThisFrame == true || Time.unscaledTime-started > 10) Open();
                return;
            }
            if (Time.unscaledTime-opened < .18f) return;
            if (mouse != null && (click || mouse.delta.ReadValue().sqrMagnitude > 0))
            {
                var pos = mouse.position.ReadValue();
                pos = new Vector2(800+(pos.x-Screen.width*.5f)/Scale,450+(Screen.height*.5f-pos.y)/Scale);
                for (int i=0; i<3; i++)
                    if (Row(i).Contains(pos)) { selected = i; ok |= click; }
            }
            if (kb?.upArrowKey.wasPressedThisFrame == true || kb?.wKey.wasPressedThisFrame == true ||
                pad?.dpad.up.wasPressedThisFrame == true || pad?.leftStick.up.wasPressedThisFrame == true)
                selected = (selected+2)%3;
            if (kb?.downArrowKey.wasPressedThisFrame == true || kb?.sKey.wasPressedThisFrame == true ||
                pad?.dpad.down.wasPressedThisFrame == true || pad?.leftStick.down.wasPressedThisFrame == true)
                selected = (selected+1)%3;
            if (ok) Choose(selected);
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
            GUI.DrawTexture(new Rect(0,0,1600,900),still);
            float alpha = Mathf.SmoothStep(0,1,(t-opened)*1.8f);
            for (int i=1; i<=62; i++)
            {
                float age = Mathf.Repeat(t*.08f+i*.618f,1);
                float x = Mathf.Repeat(i*379,1600)+28*Mathf.Sin(t*.7f+i);
                float y = 940-820*age;
                var tint = i%2==0 ? Gold : new Color(.24f,1,1);
                GUI.color = new Color(tint.r,tint.g,tint.b,alpha*Mathf.Sin(age*Mathf.PI));
                GUI.DrawTexture(new Rect(x-20,y-20,40,40),spark);
                GUI.DrawTexture(new Rect(x-4,y-4,8,8),spark);
            }
            style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, font = font,
                padding = new RectOffset(), normal = { textColor = Color.white } };
            for (int i=0; i<3; i++)
            {
                var row = Row(i);
                bool active = selected == i;
                GUI.color = new Color(.01f,active ? .18f : .065f,active ? .22f : .12f,alpha*.93f);
                GUI.DrawTexture(new Rect(530,row.y,540,68),strip);
                GUI.color = new Color(1,.84f,.49f,alpha*(active ? 1 : .5f));
                GUI.DrawTexture(new Rect(544,row.y,512,active ? 2 : 1),strip);
                GUI.DrawTexture(new Rect(544,row.yMax-1,512,active ? 2 : 1),strip);
                if (active)
                {
                    GUI.color = new Color(1,1,1,alpha);
                    for (int side=-1; side<=1; side+=2)
                    {
                        var center = row.center+Vector2.right*side*(145+4*Mathf.Sin(t*3));
                        GUI.DrawTexture(new Rect(center.x-10,center.y-10,20,20),diamond);
                    }
                }
                style.fontSize = active ? 36 : 31;
                GUI.color = active ? new Color(1,.87f,.57f,alpha) : new Color(1,.97f,.88f,alpha);
                GUI.Label(row,Labels[i],style);
            }
            if (loading)
            {
                GUI.color = new Color(0,0,0,Mathf.Clamp01((t-leaving)*3));
                GUI.DrawTexture(new Rect(0,0,1600,900),Texture2D.whiteTexture);
            }
        }

        void OnDestroy()
        {
            Destroy(strip);
            Destroy(spark);
            Destroy(diamond);
            Destroy(font);
            Resources.UnloadAsset(still);
        }
    }
}
