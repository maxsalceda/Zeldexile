using System.Collections;
using System.Linq;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.Player;
using Zeldexile.UI;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;
using Doing = Zeldexile.Domain.DogMind.Doing;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot path.png -zxsereno": the dog of the camp. path-canto-1..5 (his corner, by day and by night), path-rosto-1..6 (the face and the tail),
    /// path-clipe-(name)-1..6 (every clip), path-passo-(gait)-1..8, path-festa-01..12 (the hero comes back), path-carinho-01..10 (the use key and the hand
    /// on his head), path-graveto-01..24 (thrown, fetched, brought back), path-dia-01..40 (as he likes, four seconds apart), path-noite-1..3, path-chuva-1..3.
    /// Leaves with code 1 when he is missing, when a place of his cannot be reached, when a foot goes under the ground or slides, when he does not come to
    /// whoever returns, sit for a caress or bring the stick, when he goes into somebody or does not sleep at night. "-zxparte canto,clipes,festa,carinho,graveto,dia,noite".
    /// </summary>
    internal static class DogCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => BuildCapture.Register("-zxsereno", Sequence);

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            var args = System.Environment.GetCommandLineArgs();
            var k = System.Array.IndexOf(args, "-zxparte");
            var only = k >= 0 && k + 1 < args.Length ? args[k + 1].Split(',') : null;
            bool Wants(string part) => only == null || only.Contains(part);
            yield return new WaitForSecondsRealtime(4f);
            var world = RegionWorld.Current;
            var motor = world != null ? world.Motor : null;
            var dog = CampDog.Current;
            if (motor == null || dog == null)
            {
                Debug.LogError("ZXSERENO: precisa do vale e do Sereno.");
                Application.Quit(1);
                yield break;
            }

            var sky = AtmosphereController.Current;
            sky.Set(9.5f, WeatherKind.Clear);
            var rig = motor.CameraRig;
            var cam = Camera.main;
            var use = motor.GetComponentInChildren<PlayerInteractor>();
            var hud = Object.FindAnyObjectByType<GameHud>();
            var faults = 0;
            Time.captureFramerate = 60;
            if (hud != null) hud.CaptureWithoutUI = true;
            var t = dog.transform;

            void Check(bool fine, string what)
            {
                Debug.Log($"ZXSERENO {(fine ? "ok" : "FALHA")}: {what}");
                if (!fine) faults++;
            }
            IEnumerator Frames(int count) { for (var i = 0; i < count; i++) yield return null; }
            IEnumerator Shot(string name)
            {
                ScreenCapture.CaptureScreenshot($"{stem}-{name}.jpg");
                yield return null;
                yield return null;
            }
            Vector3 Of(float east, float up, float north) => world.WorldAt(Encampment.U + east, Encampment.V + north, up);
            void Eye(Vector3 from, Vector3 to, float fov)
            {
                rig.enabled = false;
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
                cam.fieldOfView = fov;
            }
            // Beside him: metres to his right, up, and ahead.
            void Beside(float right, float high, float ahead, float look, float fov, float forward = 0f) =>
                Eye(t.position + t.right * right + t.forward * ahead + Vector3.up * high, t.position + Vector3.up * look + t.forward * forward, fov);
            // The corner, seen from so many metres to its right, up and before it.
            void Corner(float right, float high, float front, float fov)
            {
                var (e, n) = Encampment.Den.Out(right, front);
                Eye(Of(e, high, n), Of(Encampment.Den.East, 0.6f, Encampment.Den.North), fov);
            }
            void Hero(float east, float north, float yaw)
            {
                PlayerInputReader.ScriptedMove = Vector2.zero;
                motor.StandAt(Of(east, 0.06f, north), yaw);
            }

            // Beside him as he lies, a step nearer than where the hand only just gets.
            IEnumerator Bedside()
            {
                var (east, north) = Encampment.Den.Out(0.45f, 1.18f);
                Hero(east, north, Encampment.Den.Yaw - 146f);
                yield return Frames(20);
                var way = Vector3.ProjectOnPlane(dog.Touch - motor.transform.position, Vector3.up);
                var step = way.magnitude - 0.74f;
                if (step > 0f) motor.StandAt(motor.transform.position + way.normalized * step + Vector3.up * 0.04f, Quaternion.LookRotation(way).eulerAngles.y);
                yield return Frames(20);
                Debug.Log($"ZXSERENO: ao lado dele, a {Vector3.ProjectOnPlane(dog.Touch - motor.transform.position, Vector3.up).magnitude:F2} m da cabeça");
            }

            yield return BuildCapture.Until(() => world.Village.Paths.ReadyAt(Of(0f, 0f, 0f)), 60f);
            Hero(-16f, -9f, 90f);
            yield return Frames(20);
            Check(world.Village.Paths.ReadyAt(Of(0f, 0f, 0f)), "o chão do acampamento está pronto");
            var here = new P2(Encampment.Den.East, Encampment.Den.North);
            foreach (var place in DogMind.Places)
            {
                var free = dog.Stand(place, 0.35f, out var at);
                var way = dog.Length(here, place);
                Check(free && P2.Distance(at, place) < 0.35f && way >= 0f && P2.Distance(at, here) < 0.4f || free && way > 0f, $"alcança ({place.u:F1}, {place.v:F1}): {way:F1} m");
            }

            if (Wants("canto"))
            {
                Eye(Of(-0.6f, 13f, -9.5f), Of(0.2f, 0f, 0.5f), 62f);
                yield return Frames(20);
                yield return Shot("canto-1");
                Corner(2.3f, 1.6f, 3.0f, 52f);
                yield return Frames(20);
                yield return Shot("canto-2");
                Corner(-1.9f, 0.9f, 2.6f, 50f);
                yield return Frames(10);
                yield return Shot("canto-3");
                Corner(-1.9f, 1.8f, -2.8f, 50f);
                yield return Frames(10);
                yield return Shot("canto-4");
                Eye(Of(-6.2f, 1.75f, -3.4f), Of(-1.6f, 0.7f, 4.6f), 58f);
                yield return Frames(10);
                yield return Shot("canto-5");
                // From beside the fire, and from the door of Matinta.
                Eye(Of(1.5f, 1.7f, -0.4f), Of(-2.5f, 0.7f, 6.9f), 55f);
                yield return Frames(10);
                yield return Shot("canto-6");
                Eye(Of(-5.7f, 1.7f, 4.4f), Of(-2.5f, 0.7f, 6.9f), 58f);
                yield return Frames(10);
                yield return Shot("canto-7");
            }

            if (Wants("clipes"))
            {
                var open = new P2(-2.2f, -3.6f);
                dog.Stand(open, 1f, out open);
                foreach (var what in System.Enum.GetValues(typeof(Doing)).Cast<Doing>())
                {
                    dog.Held = -1;
                    dog.Put(open, 100f);
                    dog.Held = (int)what;
                    yield return Frames(30);
                    var count = dog.Mind.Moves ? 8 : 6;
                    var gap = Mathf.Max(1, Mathf.RoundToInt(dog.Body.Length((int)what) * (dog.Mind.Moves ? 60f / count : 60f / count)) - 2);
                    var lowest = 9f;
                    for (var i = 1; i <= count; i++)
                    {
                        Beside(i % 2 == 1 || dog.Mind.Moves ? 2.5f : -1.3f, 0.95f, i % 2 == 1 || dog.Mind.Moves ? 0.35f : 2.1f, 0.48f, 44f);
                        yield return Shot($"clipe-{CampDog.Files[(int)what]}-{i}");
                        for (var g = 0; g < gap; g++) { yield return null; lowest = Mathf.Min(lowest, Lowest(dog)); }
                    }
                    Check(lowest > -0.12f, $"{CampDog.Files[(int)what]}: osso mais baixo a {lowest * 100f:F1} cm do chão");
                }
                dog.Held = -1;
                dog.Put(open, 100f);
                Hero(open.u + 1.7f, open.v - 0.6f, 280f);
                yield return Frames(20);
                dog.Put(open, 105f);
                yield return Frames(50);
                for (var i = 1; i <= 6; i++)
                {
                    if (i <= 3) Beside(0.55f - 0.5f * i, 0.95f, 1.35f, 0.88f, 36f, 0.5f);
                    else Beside(-1.6f, 1.0f, -1.7f, 0.65f, 40f, -0.4f);
                    yield return Shot("rosto-" + i);
                    yield return Frames(16);
                }
                Hero(-16f, -9f, 90f);
            }

            if (Wants("festa"))
            {
                sky.Set(9.5f, WeatherKind.Clear);
                Hero(-30f, -18f, 90f);
                yield return Frames(60 * 64);
                Hero(0.8f, -4.8f, 70f);
                Check(P2.Distance(dog.Mind.At, new P2(0.8f, -4.8f)) < 20f, "está no acampamento quando o herói volta");
                rig.enabled = true;
                rig.Face(70f);
                var greeted = false;
                for (var i = 1; i <= 16; i++)
                {
                    yield return Shot($"festa-{i:D2}");
                    for (var g = 0; g < 30; g++) { yield return null; greeted |= dog.Mind.Now == Doing.Leap; }
                    if (i == 5) { var back = motor.transform.position; Eye(back + new Vector3(-1.4f, 1.8f, -2.6f), back + new Vector3(0.9f, 0.6f, 0.6f), 58f); }
                }
                var gapNow = P2.Distance(dog.Mind.At, dog.Local(motor.transform.position));
                Check(greeted, "recebe o herói com pulos");
                Check(gapNow < 2.6f, $"fica ao lado dele ({gapNow:F2} m)");
            }

            if (Wants("carinho"))
            {
                sky.Set(9.5f, WeatherKind.Clear);
                // An hour that jumps puts him where that hour finds him: only then is he called here.
                yield return Frames(10);
                var open = new P2(-2.2f, -3.6f);
                dog.Stand(open, 1f, out open);
                Hero(open.u + 1.1f, open.v - 0.9f, 310f);
                dog.Put(open, 60f);
                yield return Frames(40);
                Check(use.Current == dog, $"o aviso é do carinho ({use.Prompt})");
                if (hud != null) hud.CaptureWithoutUI = false;
                rig.enabled = true;
                rig.Face(310f);
                yield return Frames(30);
                yield return Shot("carinho-aviso");
                if (hud != null) hud.CaptureWithoutUI = true;
                PlayerInputReader.ScriptedInteractPress = true;
                bool stroked = false, sat = false;
                var near = 9f;
                for (var i = 1; i <= 14; i++)
                {
                    var side = Vector3.Cross(Vector3.up, (t.position - motor.transform.position).normalized);
                    var mid = (t.position + motor.transform.position) * 0.5f;
                    Eye(mid + side * 2.6f + Vector3.up * 1.35f, mid + Vector3.up * 0.85f, 44f);
                    yield return Shot($"carinho-{i:D2}");
                    for (var g = 0; g < 26; g++)
                    {
                        yield return null;
                        stroked |= dog.Stroked;
                        sat |= dog.Mind.Now == Doing.Caress;
                        if (dog.Stroked) near = Mathf.Min(near, Hand(motor, dog));
                    }
                }
                Check(sat, "senta para o carinho");
                Check(stroked && near < 0.14f, $"a mão chega à cabeça ({near:F2} m)");
                // Asleep he takes it without waking.
                sky.Set(23f, WeatherKind.Clear);
                yield return Frames(60);
                yield return Bedside();
                Check(use.Current == dog, $"o aviso aparece ao lado dele dormindo ({(use.Current != null ? use.Current.Prompt : "nenhum")})");
                yield return Shot("sono-tecla");
                PlayerInputReader.ScriptedInteractPress = true;
                yield return null;
                var drowsy = 9f;
                for (var i = 1; i <= 4; i++)
                {
                    Beside(-1.9f, 1.2f, 1.9f, 0.5f, 46f, 0.7f);
                    yield return Frames(24);
                    if (dog.Stroked) drowsy = Mathf.Min(drowsy, Hand(motor, dog));
                    yield return Shot($"sono-{i}");
                }
                Check(drowsy < 0.22f, $"a mão chega a ele dormindo ({drowsy:F2} m)");
                Check(dog.Mind.Asleep, "o carinho não o acorda");
                Hero(-16f, -9f, 90f);
            }

            if (Wants("mao"))
            {
                // The hand from near by, from both sides, sitting and asleep, and measured in every frame of the gesture.
                var gathering = motor.GetComponent<Characters.CharacterAnimator>().Gathering;
                var kaya = motor.GetComponentInChildren<Characters.KayaRig>();
                var end = new WaitForEndOfFrame();
                foreach (var asleep in new[] { false, true })
                {
                    sky.Set(asleep ? 23f : 9.5f, WeatherKind.Clear);
                    yield return Frames(60);
                    if (asleep)
                    {
                        yield return Bedside();
                    }
                    else
                    {
                        var open = new P2(-2.2f, -3.6f);
                        dog.Stand(open, 1f, out open);
                        Hero(open.u + 1.1f, open.v - 0.9f, 310f);
                        dog.Put(open, 60f);
                    }
                    yield return Frames(30);
                    dog.Interact(world.Player);
                    for (var i = 0; i < 600 && !dog.Stroked; i++) yield return null;
                    var name = asleep ? "dormindo" : "sentado";
                    var gauge = new FurGauge(kaya, dog.Body.Model, gathering.Left);
                    FurGauge.Reading worst = default;
                    float sleeve = 0f, air = 0f;
                    int frame = 0, shot = 0, laid = 0, touching = 0;
                    var log = new System.Text.StringBuilder();
                    for (; dog.Stroked && frame < 900; frame++)
                    {
                        yield return end;
                        var now = gauge.Read();
                        if (now.Deep > worst.Deep) worst = now;
                        sleeve = Mathf.Max(sleeve, now.Sleeve);
                        if (gathering.Laying.drop > 0.999f)
                        {
                            air = Mathf.Max(air, now.Air);
                            laid++;
                            if (now.Air < 0.005f) touching++;
                        }
                        if (frame % 6 == 0) log.Append($"{frame}:{gathering.Laying.reach:F2}/{gathering.Laying.drop:F2} {now.Deep * 1000f:F0}mm {now.Where} braço {now.Sleeve * 1000f:F0} ar {now.Air * 1000f:F0}; ");
                        if (frame % 18 != 0) continue;
                        shot++;
                        // A photograph asked for at the end of a frame still has the eye of that frame.
                        yield return null;
                        var way = Vector3.ProjectOnPlane(dog.Touch - motor.transform.position, Vector3.up).normalized;
                        foreach (var from in new[] { -1f, 1f })
                        {
                            var side = Vector3.Cross(Vector3.up, way) * from;
                            Eye(dog.Touch + side * 0.95f + Vector3.up * 0.42f - way * 0.10f, dog.Touch, 34f);
                            yield return Shot($"mao-{name}-{shot:D2}{(from < 0f ? "a" : "b")}");
                        }
                    }
                    Debug.Log($"ZXSERENO: mão, {name}: {log}");
                    Check(frame > 30, $"{name}: faz o carinho ({frame} quadros)");
                    Check(worst.Deep < 0.005f, $"{name}: a mão não entra no pelo ({worst.Deep * 1000f:F1} mm, {worst.Where})");
                    Check(sleeve < 0.004f, $"{name}: nem o braço ({sleeve * 1000f:F1} mm)");
                    // To and fro over a fold of the neck it lifts a little at the ends.
                    Check(touching > laid * 0.55f && air < 0.012f, $"{name}: e a palma encosta (em {touching * 100f / Mathf.Max(1, laid):F0}% do tempo, ar de até {air * 1000f:F1} mm)");
                    Hero(-16f, -9f, 90f);
                    yield return Frames(30);
                }
            }

            if (Wants("graveto"))
            {
                sky.Set(10f, WeatherKind.Clear);
                yield return Frames(30);
                Hero(2.0f, -2.2f, 200f);
                yield return Frames(60);
                for (var round = 1; round <= 2; round++)
                {
                    // The stick at the feet of the hero, as if he had just brought it.
                    if (round == 1)
                    {
                        dog.Put(new P2(1.0f, -3.4f), 40f);
                        dog.Mind.Landed(dog.Local(motor.transform.position + motor.transform.forward * 0.6f));
                        yield return Frames(20);
                    }
                    rig.enabled = true;
                    rig.Face(round == 1 ? 262f : 60f);
                    yield return Frames(20);
                    Check(use.Current == dog.Stick, $"o aviso é do graveto ({use.Prompt})");
                    PlayerInputReader.ScriptedInteractPress = true;
                    bool flew = false, took = false, back = false;
                    var worst = 9f;
                    for (var i = 1; i <= 48 && !back; i++)
                    {
                        if (i > 3 && !dog.Stick.OnGround || took) Beside(2.2f, 1.2f, 1.3f, 0.5f, 52f, 0.3f);
                        yield return Shot($"graveto-{round}-{i:D2}");
                        for (var g = 0; g < 22; g++)
                        {
                            yield return null;
                            flew |= dog.Stick.Flying;
                            took |= dog.Mind.Carrying;
                            back |= took && dog.Mind.Expects;
                            if (dog.Mind.Moves) worst = Mathf.Min(worst, dog.Mind.Reach(dog.Local(motor.transform.position)));
                        }
                    }
                    Check(flew, "o graveto voa");
                    Check(took, "ele o pega");
                    var far = dog.Mind.Stick.HasValue ? P2.Distance(dog.Mind.Stick.Value, dog.Local(motor.transform.position)) : 99f;
                    Check(back && far < 1.7f, $"e o devolve aos pés do herói ({far:F2} m)");
                    Check(worst > 0.28f, $"sem passar por dentro dele ({worst:F2} m)");
                    yield return Frames(200);
                    rig.enabled = true;
                    yield return Shot($"graveto-{round}-espera");
                }
                Hero(-16f, -9f, 90f);
            }

            if (Wants("dia"))
            {
                sky.Set(8f, WeatherKind.Clear);
                Hero(-5.5f, 1.2f, 90f);
                var did = new System.Collections.Generic.HashSet<Doing>();
                float slip = 0f, inside = 9f;
                var when = "";
                int walked = 0, slid = 0, row = 0, longest = 0;
                var was = dog.transform.position;
                var yaw = dog.transform.eulerAngles.y;
                var feet = Feet(dog);
                var last = feet.Select(f => f.position).ToArray();
                for (var i = 1; i <= 60; i++)
                {
                    Beside(2.6f, 1.5f, 2.2f, 0.5f, 52f, 0.2f);
                    yield return Shot($"dia-{i:D2}");
                    // The picture took frames of its own.
                    for (var f = 0; f < feet.Length; f++) last[f] = feet[f].position;
                    (was, yaw) = (dog.transform.position, dog.transform.eulerAngles.y);
                    for (var g = 0; g < 238; g++)
                    {
                        yield return null;
                        did.Add(dog.Mind.Now);
                        // The slowest foot of a steady gait is one that stands on the ground.
                        var slow = 9f;
                        for (var f = 0; f < feet.Length; f++)
                        {
                            var step = feet[f].position - last[f];
                            step.y = 0f;
                            slow = Mathf.Min(slow, step.magnitude * 60f);
                            last[f] = feet[f].position;
                        }
                        var steady = dog.Mind.Now == Doing.Walk && dog.Mind.Speed > 0.8f && dog.Body.Weight((int)Doing.Walk) > 0.99f;
                        if (steady) walked++;
                        // Where and how, for whoever has to find out why.
                        var went = (dog.transform.position - was) * 60f;
                        var turned = Mathf.DeltaAngle(yaw, dog.transform.eulerAngles.y) * 60f;
                        (was, yaw) = (dog.transform.position, dog.transform.eulerAngles.y);
                        if (steady && slow > 0.42f)
                        {
                            slid++;
                            longest = Mathf.Max(longest, ++row);
                            if (slid < 90)
                            {
                                var nearest = 9f;
                                foreach (var person in world.Village.People)
                                    if (person != null && person.isActiveAndEnabled) nearest = Mathf.Min(nearest, dog.Mind.Reach(dog.Local(person.transform.position)));
                                Debug.Log($"ZXSERENO: pé {slow:F2} m/s, foto {i} quadro {g}: anda a {dog.Mind.Speed:F2}, foi {new Vector2(went.x, went.z).magnitude:F2} (de lado {Vector3.Dot(went, dog.transform.right):F2}), girou {turned:F0}/s, passo {dog.Mind.Stride:F2}, em {dog.Mind.At.u:F1} {dog.Mind.At.v:F1}, gente a {nearest:F2}, herói a {dog.Mind.Reach(dog.Local(motor.transform.position)):F2}");
                            }
                        }
                        else row = 0;
                        if (steady && slow > slip)
                        {
                            slip = slow;
                            when = $"foto {i}, a {dog.Mind.Speed:F2} m/s";
                        }
                        foreach (var person in world.Village.People)
                            if (dog.Mind.Moves && person != null && person.isActiveAndEnabled) inside = Mathf.Min(inside, dog.Mind.Reach(dog.Local(person.transform.position)));
                    }
                }
                Debug.Log("ZXSERENO: em quatro minutos ele fez " + string.Join(", ", did.Select(d => CampDog.Files[(int)d])));
                Check(did.Count >= 9, $"varia o que faz ({did.Count})");
                // A tenth of a second as he comes down from the trot in a turn is not seen; a foot that drags is.
                Check(slid < walked * 0.03f && longest <= 6, $"o pé de apoio não escorrega (no máximo {slip:F2} m/s, {when}; acima de 0,42 em {slid} de {walked} quadros, {longest} seguidos)");
                Check(inside > 0.2f, $"não atravessa ninguém ({inside:F2} m)");
            }

            if (Wants("noite"))
            {
                Hero(3.6f, -3.6f, 290f);
                sky.Set(20.5f, WeatherKind.Clear);
                yield return Frames(60);
                Corner(-1.4f, 1.8f, 3.6f, 56f);
                yield return Frames(20);
                yield return Shot("noite-1");
                sky.Set(23f, WeatherKind.Clear);
                yield return Frames(200);
                Check(dog.Mind.Asleep, "de noite dorme");
                yield return Shot("noite-2");
                Beside(1.7f, 0.9f, 1.7f, 0.35f, 46f, 0.3f);
                yield return Frames(8);
                yield return Shot("noite-3");
                sky.Set(5.5f, WeatherKind.Clear);
                var woke = false;
                for (var i = 1; i <= 14; i++)
                {
                    yield return Shot($"acorda-{i:D2}");
                    for (var g = 0; g < 58; g++) { yield return null; woke |= dog.Mind.Now == Doing.Wake; }
                }
                Check(woke, "de manhã acorda e se espreguiça");
                sky.Set(11f, WeatherKind.Clear);
                yield return Frames(1500);
                sky.Set(11.1f, WeatherKind.Rain);
                yield return Frames(60 * 95);
                Check(P2.Distance(dog.Mind.At, here) < 1.2f, "na chuva vai para o canto dele");
                Corner(2.3f, 1.6f, 3.0f, 52f);
                yield return Frames(20);
                yield return Shot("chuva-1");
            }

            Time.captureFramerate = 0;
            Debug.Log($"ZXSERENO: {faults} falha(s).");
            Application.Quit(faults == 0 ? 0 : 1);
        }

        private static float Lowest(CampDog dog)
        {
            var low = 9f;
            foreach (var bone in dog.Body.Model.GetComponentsInChildren<Transform>())
                if (bone.name != "raiz" && bone.childCount + bone.GetComponents<Component>().Length > 1) low = Mathf.Min(low, bone.position.y - dog.transform.position.y);
            return low;
        }

        private static Transform[] Feet(CampDog dog) => dog.Body.Model.GetComponentsInChildren<Transform>().Where(b => b.name.StartsWith("pata")).ToArray();

        private static float Hand(PlayerMotor motor, CampDog dog)
        {
            var bones = motor.GetComponentInChildren<Characters.KayaRig>().Bones;
            // From the middle of the palm.
            float From(string side) => Vector3.Distance(Vector3.Lerp(bones[side].position, bones[side + "Middle1"].position, 0.62f), dog.Touch);
            return Mathf.Min(From("LeftHand"), From("RightHand"));
        }
    }
}
