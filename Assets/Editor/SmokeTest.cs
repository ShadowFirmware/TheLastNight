using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TheLastNight.EditorTools
{
    /// <summary>
    /// Plays Mansion.unity in the editor and drives a scripted run: the player walks up every staircase with
    /// its CharacterController, memory objects raise the threat once (they stay and can be looked at again),
    /// a key opens a locked door, resources go to the 4-slot inventory and restore sanity when used from it,
    /// objects can be picked up from close by without precise aim, and every way a run ends: escaping
    /// ("La verdad"), sanity at zero and being caught ("La mansión", each in a fresh run after the previous ending).
    /// Logs PASS/FAIL per step and exits with 0/1.
    /// Batch: Unity -batchmode -projectPath . -executeMethod TheLastNight.EditorTools.SmokeTest.Run [-shotDir dir]
    /// (no -quit: the test exits by itself). Deletes the saved run before and after.
    /// </summary>
    public static class SmokeTest
    {
        const string Flag = "TLN_SmokeTest";

        /// <summary>
        /// Stair walks: start (Unity coordinates: Blender x, z, y), heading (+1 north = up the flight,
        /// -1 south = down it) and the height that must be passed.
        /// </summary>
        static readonly (string name, Vector3 start, int dir, float reach)[] Climbs =
        {
            ("subir la escalera principal (PB → PP)", new Vector3(20.5f, 0.1f, 1.5f), 1, 3.6f),
            ("subir la escalera de servicio (sótano → PB)", new Vector3(21.95f, -3.8f, 13.8f), 1, -0.3f),
            ("subir la escalera de servicio (PB → PP)", new Vector3(21.95f, 0.1f, 13.8f), 1, 3.6f),
            ("subir la escalera de servicio (PP → ático)", new Vector3(21.95f, 4.0f, 13.8f), 1, 7.5f),
            ("bajar la escalera principal (PP → PB)", new Vector3(20.5f, 4.0f, 9.3f), -1, 0.3f),
            ("bajar la escalera de servicio (PB → sótano)", new Vector3(21.95f, 0.1f, 20.2f), -1, -3.6f),
            ("bajar la escalera de servicio (PP → PB)", new Vector3(21.95f, 4.0f, 20.2f), -1, 0.3f),
            ("bajar la escalera de servicio (ático → PP)", new Vector3(21.95f, 7.9f, 20.2f), -1, 4.2f),
            ("bajar al subterráneo desde el mausoleo (tramo 1)", new Vector3(55.55f, -0.5f, 25.3f), 1, -2.4f),
            ("bajar al subterráneo desde el mausoleo (tramo 2)", new Vector3(56.95f, -2.4f, 28.9f), -1, -4.3f),
            ("subir del subterráneo al mausoleo (tramo 2)", new Vector3(56.95f, -4.3f, 25.3f), 1, -2.6f),
            ("subir del subterráneo al mausoleo (tramo 1)", new Vector3(55.55f, -2.4f, 28.9f), -1, -0.7f),
        };

        static readonly List<string> Failures = new List<string>();
        static readonly List<string> Errors = new List<string>();
        static int step, climb, climbStarted = -1;
        static double stepStart, lastTick;
        static float fallSpeed, walked;
        static string shotDir;
        static bool chaseShot, docsDone, photoChecked, reexamined, candleChecked, killChecked, biteShot, stareLogged;
        static double killSeen = -1;
        static int photosBefore;


        [MenuItem("TheLastNight/Prueba automática (Play Mode)")]
        public static void Run()
        {
            Edition.ForceDemo = false;
            demoRun = false;
            Start();
        }

        static void Start()
        {
            SaveManager.DeleteSave();
            Loc.Force = "es";   // the checks read the Spanish texts
            ItemShuffle.ForceSeed = 7;   // things are shuffled, the same way every test
            Loc.Use("es");
            EditorSceneManager.OpenScene("Assets/Scenes/Mansion.unity");
            SessionState.SetBool(Flag, true);
            SessionState.SetString(Flag + "_shots", Arg("-shotDir") ?? "");
            EditorApplication.playModeStateChanged += OnPlayMode;   // no domain reload in this project
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Hook()
        {
            // projects that do reload the domain on play lose the subscription above
            if (SessionState.GetBool(Flag, false))
                EditorApplication.playModeStateChanged += OnPlayMode;
        }

        static void OnPlayMode(PlayModeStateChange s)
        {
            if (s != PlayModeStateChange.EnteredPlayMode)
                return;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            shotDir = SessionState.GetString(Flag + "_shots", "");
            Application.logMessageReceived += OnLog;
            step = 0;
            climb = 0;
            climbStarted = -1;
            chaseShot = docsDone = photoChecked = reexamined = candleChecked = killChecked = biteShot = stareLogged = false;
            killSeen = -1;
            Failures.Clear();
            Errors.Clear();
            stepStart = lastTick = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
        }

        static void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error)
                Errors.Add(message + "\n" + stack);
        }

        static void Check(bool ok, string what)
        {
            Debug.Log($"[SmokeTest] {(ok ? "PASS" : "FAIL")} {what}");
            if (!ok) Failures.Add(what);
        }

        static double Elapsed => EditorApplication.timeSinceStartup - stepStart;
        static void Next() { step++; stepStart = EditorApplication.timeSinceStartup; }

        static PlayerInteractor Player => Object.FindAnyObjectByType<PlayerInteractor>();

        static void Tick()
        {
            try { Scenario(); }
            catch (Exception e) { Errors.Add(e.ToString()); Finish(); }
        }

        // ------------------------------------------------------------------ the demo
        static bool demoRun;

        /// <summary>
        /// The demo build's rules, inside the editor (Edition.ForceDemo): the headphones notice, what the demo asks
        /// for (the memories and documents of the ground and first floors), the basement and mausoleum doors and the
        /// attic boards really stop the player, the basement key is gone, and finding everything ends the demo.
        /// Batch: Unity -batchmode -projectPath . -executeMethod TheLastNight.EditorTools.SmokeTest.RunDemo
        /// </summary>
        [MenuItem("TheLastNight/Prueba automática de la DEMO (Play Mode)")]
        public static void RunDemo()
        {
            Edition.ForceDemo = true;   // statics survive entering Play Mode here (no domain reload)
            demoRun = true;
            Start();
        }

        static readonly string[] DemoItems = { "carta", "dibujo", "foto", "internado", "periodico", "receta", "renuncia", "vhs" };

        /// <summary>Walk straight for a while with the real CharacterController (60 fps steps); where it ends up.</summary>
        static Vector3 Walk(Vector3 start, Vector3 heading, float seconds)
        {
            var player = Player;
            player.Controller.Teleport(start, Quaternion.LookRotation(heading).eulerAngles.y);
            Physics.SyncTransforms();
            var cc = player.GetComponent<CharacterController>();
            float fall = 0f;
            const float dt = 1f / 60f;
            for (int i = 0; i < seconds * 60f; i++)
            {
                fall = cc.isGrounded ? -FirstPersonController.GroundSnap : fall - 15f * dt;
                cc.Move((heading * player.Controller.walkSpeed + Vector3.up * fall) * dt);
            }
            return player.transform.position;
        }

        static void DemoScenario()
        {
            var ui = UIManager.Instance;
            switch (step)
            {
                case 0:
                    if (Elapsed < 3) return;
                    Check(Edition.IsDemo, "el editor está en modo demo");
                    Check(MenuManager.Instance.ShowingNotice, "al abrir el juego se pide usar audífonos");
                    MenuManager.Instance.CloseNotice();
                    Check(!MenuManager.Instance.ShowingNotice && MenuManager.Instance.IsOpen, "el aviso da paso al menú principal");
                    GameManager.Instance.StartGame(false);
                    ui.CloseAll();
                    Next();
                    break;

                case 1:
                {
                    if (Elapsed < 1) return;
                    var demo = DemoMode.Instance;
                    Check(demo != null && demo.Required.SequenceEqual(DemoItems),
                        $"la demo pide los recuerdos y documentos de la planta baja y el primer piso ({(demo != null ? string.Join(", ", demo.Required) : "-")})");
                    Check(demo != null && demo.TotalOf("objeto") == 4 && demo.TotalOf("documento") == 4, "el HUD de la demo cuenta 4 recuerdos y 4 documentos");
                    var bars = Object.FindObjectsByType<DemoBarrier>();
                    Check(bars.Length == 2, $"el ático está tapiado ({bars.Length} barreras)");
                    var closed = Door.All.Where(d => d.DemoClosed).ToList();
                    Check(closed.Count(d => d.demoArea == "sotano") == 2 && closed.Any(d => d.demoArea == "cripta"),
                        $"las puertas del sótano y del mausoleo están cerradas ({string.Join(", ", closed.Select(d => d.name))})");
                    foreach (var d in closed)
                        d.Interact(Player);
                    Check(closed.All(d => !d.IsOpen && d.Locked), "las puertas cerradas de la demo no se abren");
                    Check(closed.Count > 0 && closed[0].Prompt(Player).Contains("juego completo") && bars.All(b => b.Prompt(Player).Contains("juego completo")),
                        "avisan que esa zona está en el juego completo");
                    Loc.Use("en");   // the same things, read in English
                    Check(closed.Count > 0 && closed[0].Prompt(Player).Contains("full game") && bars.All(b => b.Prompt(Player).Contains("full game"))
                          && Guide.Objective().StartsWith("Find") && StoryDatabase.Get("final_demo").titulo == "END OF THE DEMO",
                        "en inglés, los avisos, el objetivo y la historia cambian de idioma");
                    Loc.Use("es");
                    Check(!Object.FindObjectsByType<KeyPickup>().Any(k => k.keyId == "Sotano"), "la llave del sótano no está en la demo");
                    Check(LuciaVoices.Instance != null && LuciaVoices.Instance.ClipCount == 0 && LuciaVoices.Instance.Say("jugar") == null, "la demo no tiene la voz de Lucía");
                    // the player really can't get through (the real CharacterController against the colliders)
                    var south = Walk(new Vector3(23.95f, 7.9f, 14.3f), Vector3.back, 2.5f);
                    Check(south.z > 12.6f, $"no se puede cruzar al ático oeste (se queda en z={south.z:0.00})");
                    var east = Walk(new Vector3(24.0f, 7.9f, 14.6f), Vector3.right, 2.5f);
                    Check(east.x < 25.3f, $"no se puede cruzar al ático este (se queda en x={east.x:0.00})");
                    var cellar = Walk(new Vector3(23.95f, -3.8f, 14.3f), Vector3.back, 2.5f);
                    Check(cellar.z > 12.6f, $"no se puede pasar al pasillo del sótano (se queda en z={cellar.z:0.00})");
                    Check((Guide.Objective() ?? "").Contains("/8"), $"el objetivo cuenta lo de la demo ({Guide.Objective()})");
                    Player.Controller.Teleport(new Vector3(20f, 0.1f, 5f), 0f);
                    Next();
                    break;
                }

                case 2:
                {
                    var demo = DemoMode.Instance;
                    foreach (var id in demo.Required)
                    {
                        var item = Object.FindObjectsByType<StoryItem>().FirstOrDefault(s => s.id == id);
                        if (item != null)
                            item.Interact(Player);
                        ui.CloseAll();
                    }
                    Check(demo.Complete, $"todo lo de la demo reunido ({demo.Found}/{demo.Required.Count})");
                    Next();
                    break;
                }

                case 3:
                    if (ui.ShownEnding == null && Elapsed < 10) return;
                    Check(ui.ShownEnding == "final_demo", $"al reunirlo todo aparece «FIN DE LA DEMO» ({ui.ShownEnding})");
                    Check(GameManager.IsOver && !SaveManager.HasSave, "la demo termina la partida");
                    Finish();
                    break;
            }
        }

        static void Scenario()
        {
            if (demoRun)
            {
                DemoScenario();
                return;
            }
            var ui = UIManager.Instance;
            var state = GameState.Instance;
            switch (step)
            {
                case 0:   // the title screen comes first; start a new game from it
                    if (Elapsed < 3) return;
                    Check(GameManager.Instance.Phase == GamePhase.Menu && MenuManager.Instance.IsOpen, "el juego abre en el menú principal");
                    // co-op groundwork: one local player, its own systems, the creature hunting it, time may stop
                    var local = Players.Local;
                    Check(local != null && Players.All.Count == 1 && local.IsLocal && local == Player, "hay un solo jugador registrado y es el local");
                    Check(local != null && Inventory.Instance == local.Inventory && SanitySystem.Instance == local.Sanity
                          && PhotoController.Instance == local.Photo && FlashlightController.Instance == local.Flashlight
                          && FirstPersonController.View == local.Controller.Eye,
                        "inventario, cordura, foto, linterna y cámara son los del jugador local");
                    Check(!Session.IsOnline && Session.PausesWorld, "una partida sola puede pausar el mundo");
                    Check(MonsterAI.All.All(m => m.target == local.transform), "la criatura persigue al jugador");
                    Check(MenuManager.Instance.ShowingNotice, "al abrir el juego se pide usar audífonos");
                    MenuManager.Instance.CloseNotice();
                    Check(!Edition.IsDemo && Object.FindObjectsByType<DemoBarrier>().Length == 0 && !Door.All.Any(d => d.DemoClosed),
                        "en el juego completo no hay nada cerrado por la demo");
                    Check(GameManager.IsBusy && !Player.Controller.enabled, "en el menú el jugador no se mueve");
                    {
                        var saved = Controls.Snapshot();
                        Controls.ResetAll();
                        Controls.Set(GameAction.Interactuar, UnityEngine.InputSystem.Key.F);
                        Controls.Set(GameAction.FotoLucia, UnityEngine.InputSystem.Key.F);   // taken: the two swap
                        Check(Controls.Get(GameAction.FotoLucia) == UnityEngine.InputSystem.Key.F && Controls.Get(GameAction.Interactuar) == UnityEngine.InputSystem.Key.Q,
                            "cambiar una tecla ya usada intercambia las dos");
                        Check(Controls.Localize("E - Abrir") == "Q - Abrir", "los avisos muestran la tecla elegida");
                        Controls.ResetAll();
                        Check(Controls.IsDefault && Controls.Get(GameAction.Interactuar) == UnityEngine.InputSystem.Key.E, "restablecer vuelve a los controles predeterminados");
                        Controls.Restore(saved);
                    }
                    Shot("smoke_menu.png", GameManager.Instance.menuCamera);
                    // things lie somewhere else every new run (ItemShuffle), in the same set of places
                    var spotsBefore = Object.FindObjectsByType<StoryItem>().Cast<Component>().Concat(Object.FindObjectsByType<ResourcePickup>())
                        .ToDictionary(c => c, c => c.transform.position);
                    GameManager.Instance.StartGame(false);
                    int moved = spotsBefore.Count(kv => (kv.Key.transform.position - kv.Value).sqrMagnitude > 0.01f);
                    var julian = spotsBefore.Keys.OfType<StoryItem>().First(s => s.id == "nota_julian");
                    int levels = spotsBefore.Keys.Select(c => Mathf.FloorToInt(c.transform.position.y / 3f)).Distinct().Count();
                    Check(ItemShuffle.Seed == 7 && moved > spotsBefore.Count / 2 && levels >= 4,
                        $"recuerdos, documentos y recursos cambian de lugar en cada partida, por toda la casa ({moved}/{spotsBefore.Count}, {levels} alturas)");
                    Check((julian.transform.position - spotsBefore[julian]).sqrMagnitude < 0.0001f, "la nota de Julián sigue en la mano del esqueleto");
                    Check(Object.FindObjectsByType<StoryItem>().First(x => x.id == "nota_julian").transform.position == spotsBefore.First(kv => kv.Key is StoryItem si && si.id == "nota_julian").Value,
                        "la nota de Julián sigue en la mano del esqueleto");
                    Check(GameManager.Instance.Phase == GamePhase.Playing, "«Nueva partida» empieza el juego");
                    Check(ui != null && ui.IsReading, "la introducción se muestra al empezar");
                    Check(ui.Typing, "la introducción se escribe a máquina");
                    Check(ThreatManager.Instance.Level == 0, "amenaza inicial 0");
                    Check(MonsterSpawnManager.Instance.points.Count > 50, "puntos de aparición cargados");
                    // the TTS placeholders have no clear license: until real recordings exist the full game, like the demo, has no voice
                    // (when they are added to Resources/Voces/Lucia, check here that they load and that Say() plays them)
                    Check(LuciaVoices.Instance != null && LuciaVoices.Instance.ClipCount == 0 && LuciaVoices.Instance.Say("jugar") == null,
                        $"el juego completo no trae las voces provisionales de Lucía ({(LuciaVoices.Instance != null ? LuciaVoices.Instance.ClipCount : -1)})");
                    ui.CloseReading();
                    Check(ui.IsReading && !ui.Typing, "después de la introducción se explica cómo jugar");
                    ui.CloseAll();
                    Check(!ui.IsReading && !string.IsNullOrEmpty(Guide.Objective()), $"hay un objetivo a la vista ({Guide.Objective()})");
                    Check(MirrorScares.Instance != null && MirrorScares.Instance.Count >= 8, $"espejos con susto ({(MirrorScares.Instance != null ? MirrorScares.Instance.Count : 0)})");
                    {
                        var g = SurfaceTags.Under(new Vector3(10f, -0.6f, -20f));
                        var v = SurfaceTags.Under(new Vector3(23.5f, 0f, 4f));
                        var s = SurfaceTags.Under(new Vector3(2.5f, 0f, 2.5f));
                        Check(g == Surface.Hierba && v == Surface.Piedra && s == Surface.Madera, $"los pasos saben qué pisan (jardín {g}, vestíbulo {v}, sala {s})");
                    }
                    MirrorScares.Instance.Trigger(0);
                    Check(MirrorScares.Instance.Scaring, "mirar un espejo dispara el susto");
                    Shot("smoke_inicio.png");
                    Next();
                    break;

                case 1:   // the player can walk up every staircase
                    if (climb == 0 && climbStarted == -1)
                    {
                        GameManager.Instance.Pause();
                        Check(GameManager.Instance.Phase == GamePhase.Paused && Time.timeScale == 0f, "pausa detiene el juego");
                        GameManager.Instance.Resume();
                        Check(GameManager.Instance.Phase == GamePhase.Playing && Time.timeScale == 1f, "reanudar continúa el juego");
                    }
                    if (climb < Climbs.Length)
                    {
                        if (ClimbStep(Climbs[climb]))
                            climb++;
                        return;
                    }
                    {
                        // control for the demo test: in the full game the same walks DO go through the attic doorways
                        var south = Walk(new Vector3(23.95f, 7.9f, 14.3f), Vector3.back, 2.5f);
                        var east = Walk(new Vector3(24.0f, 7.9f, 14.6f), Vector3.right, 2.5f);
                        Check(south.z < 12.4f && east.x > 25.6f, $"en el juego completo se entra al ático por sus dos vanos (z={south.z:0.00}, x={east.x:0.00})");
                    }
                    Next();
                    break;

                case 2:   // interaction up close: standing next to each pickup and pointing roughly at it is enough
                {
                    var pickups = Object.FindObjectsByType<StoryItem>().Cast<MonoBehaviour>()
                        .Concat(Object.FindObjectsByType<KeyPickup>().Where(k => !k.keyId.StartsWith("Celda")))   // cell keys: co-op only, out of reach until needed
                        .Concat(Object.FindObjectsByType<ResourcePickup>())
                        .Concat(Object.FindObjectsByType<MusicBox>()).Concat(Object.FindObjectsByType<Piano>()).ToList();
                    var missed = new List<string>();
                    foreach (var pickup in pickups)
                    {
                        var at = pickup.transform.position;
                        if (!UnityEngine.AI.NavMesh.SamplePosition(at + Vector3.down * 0.75f, out var floor, 1.6f, UnityEngine.AI.NavMesh.AllAreas))
                        {
                            missed.Add(pickup.name + " (sin suelo cerca)");
                            continue;
                        }
                        var eye = floor.position + Vector3.up * 1.6f;
                        int ok = 0;
                        foreach (var aim in new[] { 0.0f, 0.2f, -0.12f })   // dead on, a bit above, a bit below (the table)
                        {
                            var target = pickup.GetComponent<Collider>().bounds.center + Vector3.up * aim;
                            var hit = Player.FindTarget(new Ray(eye, (target - eye).normalized));
                            if (ReferenceEquals(hit, pickup)) ok++;
                        }
                        if (ok < 3) missed.Add($"{pickup.name} ({ok}/3, a {Vector3.Distance(eye, at):0.0} m)");
                    }
                    foreach (var m in missed.Take(8))
                        Debug.Log("[SmokeTest] interacción fallida: " + m);
                    Check(missed.Count == 0, $"cada objeto se puede tomar de cerca apuntando aproximado ({pickups.Count - missed.Count}/{pickups.Count})");
                    var piano = Object.FindAnyObjectByType<Piano>();
                    Check(piano != null && piano.Prompt(Player) == Loc.T("piano.play"), "el piano del salón de música se puede tocar");
                    if (piano != null)
                    {
                        piano.Interact(Player);
                        Check(piano.IsPlaying && piano.Prompt(Player) == Loc.T("piano.playing"), "al tocarlo suena la canción de cuna (desafinada)");
                    }
                    Next();
                    break;
                }

                case 3:   // examine the six memories one by one; they stay, and a second look changes nothing
                    if (Elapsed < 0.3) return;
                    if (state.Objects.Count == 1 && !reexamined)
                    {
                        reexamined = true;
                        var seen = Object.FindObjectsByType<StoryItem>().FirstOrDefault(i => i.Seen);
                        Check(seen != null && seen.gameObject.activeInHierarchy, "el recuerdo no desaparece al examinarlo");
                        Check(ThreatManager.Instance.Level == 1, "el primer recuerdo sube la amenaza a 1");
                        if (seen == null) return;
                        seen.Interact(Player);
                        Check(ui.IsReading, "volver a examinar un recuerdo muestra su historia otra vez");
                        ui.CloseReading();
                        Check(seen.Prompt(Player).StartsWith("E - Volver a ver"), "el aviso indica que ya lo viste");
                        stepStart = EditorApplication.timeSinceStartup;
                        return;
                    }
                    if (reexamined && state.Objects.Count == 1)
                        Check(ThreatManager.Instance.Level == 1, "volver a examinarlo no cuenta de nuevo ni altera al monstruo");
                    var item = Object.FindObjectsByType<StoryItem>().FirstOrDefault(i => StoryDatabase.Get(i.id)?.tipo == "objeto" && !i.Seen);
                    if (item != null)
                    {
                        item.Interact(Player);
                        Check(ui.IsReading, $"examinar «{StoryDatabase.Get(item.id).titulo}» abre la vista previa");
                        ui.CloseReading();
                        stepStart = EditorApplication.timeSinceStartup;
                        return;
                    }
                    Next();
                    break;

                case 4:
                    if (Elapsed < 0.5) return;
                    if (!docsDone)
                    {
                        docsDone = true;
                        Check(state.Objects.Count == 6, $"6 recuerdos recogidos ({state.Objects.Count})");
                        Check(ThreatManager.Instance.Level == 6 && ThreatManager.Instance.FinalEvent, "amenaza 6: evento final");
                        var screamClip = AudioManager.Instance.Get(Sound.Grito);
                        Check(screamClip != null && screamClip.length > 2f, "el grito del monstruo existe");
                        foreach (var doc in Object.FindObjectsByType<StoryItem>())
                        {
                            doc.Interact(Player);
                            ui.CloseReading();
                        }
                    }
                    // the last memory provoked it: after the scream it comes within seconds
                    var provoked = MonsterSpawnManager.Instance.monster;
                    if (!provoked.IsVisible && Elapsed < 15) return;
                    Check(provoked.IsVisible, "tras tomar un recuerdo el monstruo grita y aparece");
                    provoked.Vanish();
                    MonsterSpawnManager.Instance.Cooldown(600f);   // keep it away from the next steps
                    Next();
                    break;

                case 5:   // a key opens its locked door
                    if (Elapsed < 0.5) return;
                    Check(state.Documents.Count == state.TotalDocuments, $"documentos {state.Documents.Count}/{state.TotalDocuments}");
                    var key = Object.FindObjectsByType<KeyPickup>().First(k => k.keyId == "Despacho");
                    key.Interact(Player);
                    var door = Door.All.First(d => d.keyId == "Despacho");
                    door.Interact(Player);
                    Check(!door.Locked && door.IsOpen, "la llave del despacho abre su puerta");
                    foreach (var snd in new[] { Sound.PuertaAbrir, Sound.PuertaCerrar, Sound.PuertaTrabada, Sound.Portazo })
                        Check(AudioManager.Instance.Get(snd).name == snd.ToString(), $"la puerta usa la grabación {snd} (Resources/Sonidos)");
                    Check(door.GetComponent<AudioSource>() != null && door.GetComponent<AudioSource>().clip == AudioManager.Instance.Get(Sound.PuertaAbrir), "al abrirse suena la puerta misma (bisagras)");
                    Check(state.UnlockedDoors.Contains(door.name), "la puerta desbloqueada queda en el progreso");
                    Check(File.Exists(SaveManager.SavePath), "se guardó un punto de control");
                    Next();
                    break;

                case 6:   // sanity resources go to the 4-slot inventory and are used from the selected slot
                {
                    var sanity = SanitySystem.Instance;
                    var inv = Inventory.Instance;
                    var pickups = Object.FindObjectsByType<ResourcePickup>().ToList();
                    sanity.Value = 40f;
                    pickups.First(r => r.type == ResourceType.Medicamento).Interact(Player);
                    Check(inv.Count(ResourceType.Medicamento) == 1 && sanity.Value < 41f, "el medicamento se guarda en el inventario sin usarse");
                    inv.Select(-1);
                    Check(!inv.UseSelected() && inv.Count(ResourceType.Medicamento) == 1, "sin espacio elegido no se usa nada");
                    inv.Select(Enumerable.Range(0, Inventory.Size).First(i => inv[i] == ResourceType.Medicamento));
                    Check(inv.UseSelected() && sanity.Value >= 69f && inv.Count(ResourceType.Medicamento) == 0,
                        $"usar el medicamento desde su espacio sube la cordura (40 → {sanity.Value:0})");

                    var photo = pickups.First(r => r.type == ResourceType.Fotografia);
                    photo.Interact(Player);
                    Check(PhotoController.Instance.Charges == 1, "la foto de Lucía se guarda (no se usa al recogerla)");
                    var extra = pickups.Where(r => r != null && r != photo && r.type != ResourceType.Medicamento).Take(4).ToList();
                    foreach (var r in extra.Take(3)) r.Interact(Player);
                    Check(inv.IsFull, "caben 4 objetos en el inventario");
                    extra[3].Interact(Player);
                    Check(extra[3] != null && extra[3].gameObject.activeInHierarchy, "con el inventario lleno el objeto se queda en su lugar");

                    sanity.Value = 30f;
                    inv.Select(Enumerable.Range(0, Inventory.Size).First(i => inv[i] == ResourceType.Fotografia));
                    photosBefore = PhotoController.Instance.Charges;
                    Check(inv.UseSelected() && PhotoController.Instance.IsOut, "usar la foto desde su espacio la saca");
                    Next();
                    break;
                }

                case 7:
                    if (!photoChecked)
                    {
                        if (Elapsed < PhotoController.Instance.lookSeconds + 1.5) return;
                        photoChecked = true;
                        // +15 from the photo; ambient events at threat 6 may take a few points meanwhile
                        Check(SanitySystem.Instance.Value >= 38f, $"mirar la foto sube la cordura (30 → {SanitySystem.Instance.Value:0})");
                        Check(PhotoController.Instance.Charges == photosBefore - 1 && !Inventory.Instance.IsFull, "mirar la foto la gasta y libera su espacio");

                        // a candle lit from the inventory restores sanity, also from inside a hiding place
                        var inv = Inventory.Instance;
                        if (inv.Count(ResourceType.Vela) == 0)
                            Object.FindObjectsByType<ResourcePickup>().First(r => r.type == ResourceType.Vela).Interact(Player);
                        inv.Select(Enumerable.Range(0, Inventory.Size).First(i => inv[i] == ResourceType.Vela));
                        Check(inv.UseSelected() && SanitySystem.Instance.CandleActive, "la vela se enciende desde el inventario");
                        Player.Controller.Hide(Object.FindObjectsByType<HidingSpot>().First());
                        MonsterSpawnManager.Instance.monster.Vanish();
                        SanitySystem.Instance.Value = 20f;
                        stepStart = EditorApplication.timeSinceStartup;
                        return;
                    }
                    if (!candleChecked)
                    {
                        if (Elapsed < 4) return;
                        candleChecked = true;
                        Check(Player.Controller.IsHidden && SanitySystem.Instance.Value > 21f,
                            $"escondido con la vela encendida se recupera cordura (20 → {SanitySystem.Instance.Value:0.0})");
                        Player.Controller.Unhide();
                        EndingManager.Instance.Escape();
                        stepStart = EditorApplication.timeSinceStartup;
                        return;
                    }
                    if (Elapsed < 1) return;
                    Check(ui.ShownEnding == "final_verdad", $"con todo reunido, escapar da «La verdad» ({ui.ShownEnding})");
                    Check(GameManager.IsOver && !SaveManager.HasSave, "el final termina la partida y borra el guardado");
                    GameManager.Instance.QuitToMenu();
                    Next();
                    break;

                case 8:   // new run: sanity at zero ends the game
                    if (!NewRun()) return;
                    SanitySystem.Instance.Value = 0f;
                    Next();
                    break;

                case 9:
                    if (!GameManager.IsOver && Elapsed < 15) return;
                    Check(ui.ShownEnding == "final_mansion_locura", $"con la cordura en 0 el juego termina en «La mansión» ({ui.ShownEnding})");
                    GameManager.Instance.QuitToMenu();
                    Next();
                    break;

                case 10:   // new run: the creature hunts the player down and the game ends
                {
                    if (!NewRun()) return;
                    var monster = MonsterSpawnManager.Instance.monster;
                    Player.Controller.Teleport(Climbs[0].start, 0f);
                    var p = Player.transform.position;
                    if (!MonsterSpawnManager.Instance.TryFindPoint(p, 4f, 15f, false, out var spawn))
                        spawn = p + Player.transform.forward * 6f;
                    monster.Appear(MonsterState.Persiguiendo, spawn);
                    monster.HuntFor(60f);
                    Check(monster.IsVisible, "el monstruo aparece");
                    Next();
                    break;
                }

                case 11:
                    if (Elapsed > 2 && !chaseShot)
                    {
                        chaseShot = true;
                        Shot("smoke_persecucion.png");
                    }
                    if (GameManager.Instance.Phase == GamePhase.Capture)
                    {
                        if (killSeen < 0) killSeen = EditorApplication.timeSinceStartup;
                        double k = EditorApplication.timeSinceStartup - killSeen;
                        var killer = MonsterSpawnManager.Instance.monster;
                        if (!killChecked && k > 1.2)
                        {
                            killChecked = true;
                            var anim = killer.GetComponentInChildren<Animator>();
                            Check(anim.GetCurrentAnimatorStateInfo(0).IsName("Matar") || anim.GetNextAnimatorStateInfo(0).IsName("Matar"),
                                "al atraparte el monstruo hace la animación de matar");
                            Check(Vector3.Distance(killer.transform.position, Player.transform.position) < killer.KillDistance + 0.3f,
                                "el monstruo se planta frente al jugador");
                            Shot("smoke_muerte_garra.png");
                            {
                                var st = anim.GetCurrentAnimatorStateInfo(0);
                                var tr = killer.transform;
                                Debug.Log($"[SmokeTest] muerte: estado Matar={st.IsName("Matar")} t={st.normalizedTime * st.length:0.00}s mano={tr.InverseTransformPoint(killer.Hand.position)} boca={tr.InverseTransformPoint(killer.Mouth)} camara={tr.InverseTransformPoint(FirstPersonController.View.transform.position)} escalaModelo={anim.transform.lossyScale}");
                            }
                            foreach (var snd in new[] { Sound.Desgarro, Sound.Mordida, Sound.GritoAgonia, Sound.Ahogo })
                                Check(AudioManager.Instance.Get(snd) != null && AudioManager.Instance.Get(snd).length > 0.8f, $"existe el sonido {snd}");
                            Check(AudioManager.Instance.Get(Sound.GritoAgonia).name == "GritoAgonia", "el grito del jugador al morir es la grabación (Resources/Sonidos)");
                        }
                        if (!stareLogged && killer.KillClock > 46f / 24f)
                        {
                            stareLogged = true;
                            var trS = killer.transform;
                            Transform Bone(string n) => killer.GetComponentsInChildren<Transform>().First(b => b.name == n);
                            Debug.Log($"[SmokeTest] mirada: t={killer.KillClock:0.00}s cara={trS.InverseTransformPoint(killer.Face)} cabeza={trS.InverseTransformPoint(Bone("Head").position)} mandibula={trS.InverseTransformPoint(Bone("Jaw").position)} camara={trS.InverseTransformPoint(FirstPersonController.View.transform.position)}");
                        }
                        if (!biteShot && k > MonsterAI.BiteTime - 0.25)
                        {
                            biteShot = true;
                            var trB = killer.transform;
                            Debug.Log($"[SmokeTest] mordida: t={killer.KillClock:0.00}s boca={trB.InverseTransformPoint(killer.Mouth)} camara={trB.InverseTransformPoint(FirstPersonController.View.transform.position)}");
                            Shot("smoke_muerte_mordida.png");
                        }
                    }
                    if (!GameManager.IsOver && Elapsed < 50) return;
                    Check(killChecked, "se vio la secuencia de muerte");
                    Check(GameManager.Instance.Captures == 1, "el monstruo persigue y atrapa al jugador");
                    Check(ui.ShownEnding == "final_mansion_muerte", $"si el monstruo te atrapa el juego termina en «La mansión» ({ui.ShownEnding})");
                    Finish();
                    break;
            }
        }

        /// <summary>After an ending: wait for the reloaded title screen, then start a new game.</summary>
        static bool NewRun()
        {
            if (Elapsed < 3 || GameManager.Instance == null || GameManager.Instance.Phase != GamePhase.Menu)
                return false;
            GameManager.Instance.StartGame(false);
            UIManager.Instance.CloseAll();
            Check(GameManager.Instance.Phase == GamePhase.Playing && GameState.Instance.Objects.Count == 0, "nueva partida desde cero tras el final");
            return true;
        }

        /// <summary>Walks the player along a flight (north = up, south = down) with its own CharacterController.</summary>
        static bool ClimbStep((string name, Vector3 start, int dir, float reach) c)
        {
            Vector3 heading = Vector3.forward * c.dir;
            bool Arrived(float y) => c.reach > c.start.y ? y >= c.reach : y <= c.reach;   // up or down, whichever way it runs
            var player = Player;
            var cc = player.GetComponent<CharacterController>();
            double now = EditorApplication.timeSinceStartup;
            if (climbStarted != climb)
            {
                climbStarted = climb;
                player.Controller.Teleport(c.start, c.dir > 0 ? 0f : 180f);
                fallSpeed = 0f;
                walked = 0f;
                lastTick = now;
                stepStart = now;
                return false;
            }
            // fixed 60 fps steps (like the game), as many as the editor's wall clock allows, so results don't depend on its tick rate
            int steps = Mathf.Clamp((int)((now - lastTick) * 60.0), 0, 6);
            if (steps == 0)
                return false;
            lastTick += steps / 60.0;
            if (now - lastTick > 0.2) lastTick = now;
            const float dt = 1f / 60f;
            for (int s = 0; s < steps; s++)
            {
                walked += dt;
                fallSpeed = cc.isGrounded ? -FirstPersonController.GroundSnap : fallSpeed - 15f * dt;   // same as the player
                cc.Move((heading * player.Controller.walkSpeed + Vector3.up * fallSpeed) * dt);
            }
            if ((int)(Elapsed * 2) != (int)((Elapsed - dt) * 2))
            {
                var pos = player.transform.position;
                string blocker = Physics.CapsuleCast(pos + Vector3.up * 0.35f, pos + Vector3.up * 1.4f, 0.3f, heading, out var hit, 0.4f)
                    ? $" choca con «{hit.collider.name}» en {hit.point}" : "";
                string over = Physics.Raycast(pos + Vector3.up * 0.2f, Vector3.down, out var down, 3f) ? $" pisa «{down.collider.name}»" : "";
                Debug.Log($"[SmokeTest] trazo {c.name}: {pos} suelo={cc.isGrounded}{over}{blocker}");
            }
            if (!Arrived(player.transform.position.y) && walked < 9f && Elapsed < 90)   // 9 s of walking, however slow the editor ticks
                return false;
            Check(Arrived(player.transform.position.y), $"se puede {c.name} (llega a y={player.transform.position.y:0.00})");
            stepStart = EditorApplication.timeSinceStartup;
            return true;
        }

        static void Shot(string file, Camera camera = null)
        {
            if (string.IsNullOrEmpty(shotDir))
                return;
            var cam = camera != null ? camera : FirstPersonController.View;
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            Directory.CreateDirectory(shotDir);
            File.WriteAllBytes(Path.Combine(shotDir, file), tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            Object.Destroy(rt);
            Object.Destroy(tex);
        }

        static void Finish()
        {
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            SessionState.SetBool(Flag, false);
            SaveManager.DeleteSave();
            foreach (var e in Errors.Distinct().Take(10))
                Debug.Log("[SmokeTest] ERROR " + e);
            Edition.ForceDemo = false;
            demoRun = false;
            Loc.Force = null;
            ItemShuffle.ForceSeed = null;
            bool ok = Failures.Count == 0 && Errors.Count == 0;
            Debug.Log($"[SmokeTest] RESULTADO: {(ok ? "OK" : "FALLÓ")} — {Failures.Count} fallos, {Errors.Count} errores");
            if (Application.isBatchMode)
                EditorApplication.Exit(ok ? 0 : 1);
            else
                EditorApplication.ExitPlaymode();
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
