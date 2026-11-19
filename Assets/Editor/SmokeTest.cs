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
    /// its CharacterController, memory objects raise the threat, a key opens a locked door, resources restore
    /// sanity, the creature chases and catches the player (checkpoint respawn), then an ending.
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
            ("subir la escalera principal (PB → PP)", new Vector3(20f, 0.1f, 2.2f), 1, 3.6f),
            ("subir la escalera de servicio (sótano → PB)", new Vector3(21.75f, -3.8f, 13.5f), 1, -0.3f),
            ("subir la escalera de servicio (PB → PP)", new Vector3(21.75f, 0.1f, 13.5f), 1, 3.6f),
            ("subir la escalera de servicio (PP → ático)", new Vector3(21.75f, 4.0f, 13.5f), 1, 7.5f),
            ("bajar la escalera principal (PP → PB)", new Vector3(20f, 4.0f, 9.7f), -1, 0.3f),
            ("bajar la escalera de servicio (PB → sótano)", new Vector3(21.75f, 0.1f, 19.3f), -1, -3.6f),
            ("bajar la escalera de servicio (PP → PB)", new Vector3(21.75f, 4.0f, 19.3f), -1, 0.3f),
            ("bajar la escalera de servicio (ático → PP)", new Vector3(21.75f, 7.9f, 19.3f), -1, 4.2f),
        };

        static readonly List<string> Failures = new List<string>();
        static readonly List<string> Errors = new List<string>();
        static int step, climb, climbStarted = -1;
        static double stepStart, lastTick;
        static float fallSpeed;
        static string shotDir;
        static bool chaseShot, docsDone, photoChecked;
        static int capturesBefore;

        [MenuItem("TheLastNight/Prueba automática (Play Mode)")]
        public static void Run()
        {
            SaveManager.DeleteSave();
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
            chaseShot = docsDone = photoChecked = false;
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

        static void Scenario()
        {
            var ui = UIManager.Instance;
            var state = GameState.Instance;
            switch (step)
            {
                case 0:   // the title screen comes first; start a new game from it
                    if (Elapsed < 3) return;
                    Check(GameManager.Instance.Phase == GamePhase.Menu && MenuManager.Instance.IsOpen, "el juego abre en el menú principal");
                    Check(GameManager.IsBusy && !Player.Controller.enabled, "en el menú el jugador no se mueve");
                    Shot("smoke_menu.png", GameManager.Instance.menuCamera);
                    GameManager.Instance.StartGame(false);
                    Check(GameManager.Instance.Phase == GamePhase.Playing, "«Nueva partida» empieza el juego");
                    Check(ui != null && ui.IsReading, "la introducción se muestra al empezar");
                    Check(ThreatManager.Instance.Level == 0, "amenaza inicial 0");
                    Check(MonsterSpawnManager.Instance.points.Count > 50, "puntos de aparición cargados");
                    ui.CloseReading();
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
                    Next();
                    break;

                case 2:   // pick up the six memories one by one
                    if (Elapsed < 0.3) return;
                    var item = Object.FindObjectsByType<StoryItem>().FirstOrDefault(i => StoryDatabase.Get(i.id)?.tipo == "objeto");
                    if (item != null)
                    {
                        item.Interact(Player);
                        Check(ui.IsReading, $"tomar «{StoryDatabase.Get(item.id).titulo}» abre la vista previa");
                        ui.CloseReading();
                        stepStart = EditorApplication.timeSinceStartup;
                        return;
                    }
                    Next();
                    break;

                case 3:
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

                case 4:   // a key opens its locked door
                    if (Elapsed < 0.5) return;
                    Check(state.Documents.Count == state.TotalDocuments, $"documentos {state.Documents.Count}/{state.TotalDocuments}");
                    var key = Object.FindObjectsByType<KeyPickup>().First(k => k.keyId == "Despacho");
                    key.Interact(Player);
                    var door = Door.All.First(d => d.keyId == "Despacho");
                    door.Interact(Player);
                    Check(!door.Locked && door.IsOpen, "la llave del despacho abre su puerta");
                    Check(state.UnlockedDoors.Contains(door.name), "la puerta desbloqueada queda en el progreso");
                    Check(File.Exists(SaveManager.SavePath), "se guardó un punto de control");
                    Next();
                    break;

                case 5:   // sanity resources: medicine now, Lucía's photo carried and taken out with a key
                    var sanity = SanitySystem.Instance;
                    sanity.Value = 40f;
                    Object.FindObjectsByType<ResourcePickup>().First(r => r.type == ResourceType.Medicamento).Interact(Player);
                    Check(sanity.Value >= 69f, $"el medicamento sube la cordura (40 → {sanity.Value:0})");
                    var photo = Object.FindObjectsByType<ResourcePickup>().First(r => r.type == ResourceType.Fotografia);
                    photo.Interact(Player);
                    Check(PhotoController.Instance.Charges == 1, "la foto de Lucía se guarda (no se usa al recogerla)");
                    sanity.Value = 30f;
                    PhotoController.Instance.TakeOut();
                    Next();
                    break;

                case 6:
                    if (!photoChecked)
                    {
                        if (Elapsed < PhotoController.Instance.lookSeconds + 1.5) return;
                        photoChecked = true;
                        // +15 from the photo; ambient events at threat 6 may take a few points meanwhile
                        Check(SanitySystem.Instance.Value >= 38f, $"mirar la foto sube la cordura (30 → {SanitySystem.Instance.Value:0})");
                        Check(PhotoController.Instance.Charges == 0, "mirar la foto gasta su uso");
                        PhotoController.Instance.PutAway();
                        capturesBefore = GameManager.Instance.Captures;
                        SanitySystem.Instance.Value = 0f;   // the mind gives out
                        return;
                    }
                    if ((GameManager.Instance.Captures == capturesBefore || GameManager.IsBusy) && Elapsed < 20) return;
                    Check(GameManager.Instance.Captures == capturesBefore + 1, "con la cordura en 0 el jugador colapsa");
                    Check(SanitySystem.Instance.Value >= 50f, $"tras colapsar vuelves al punto de control con cordura ({SanitySystem.Instance.Value:0})");
                    Next();
                    break;

                case 7:   // the creature appears close and hunts the player down
                    capturesBefore = GameManager.Instance.Captures;
                    var monster = MonsterSpawnManager.Instance.monster;
                    Player.Controller.Teleport(Climbs[0].start, 0f);
                    var p = Player.transform.position;
                    if (!MonsterSpawnManager.Instance.TryFindPoint(p, 4f, 15f, false, out var spawn))
                        spawn = p + Player.transform.forward * 6f;
                    monster.Appear(MonsterState.Siguiendo, spawn);
                    Check(monster.IsVisible, "el monstruo aparece");
                    Next();
                    break;

                case 8:
                    if (Elapsed > 2 && !chaseShot)
                    {
                        chaseShot = true;
                        Shot("smoke_persecucion.png");
                    }
                    if (GameManager.Instance.Captures == capturesBefore && Elapsed < 25) return;
                    Check(GameManager.Instance.Captures > capturesBefore, "el monstruo persigue y atrapa al jugador");
                    Next();
                    break;

                case 9:   // capture sequence ends back at the checkpoint, progress kept
                    if (GameManager.IsBusy && Elapsed < 10) return;
                    Check(!GameManager.IsBusy, "termina la secuencia de captura");
                    Check(state.Objects.Count == 6 && state.Keys.Contains("Despacho"), "el progreso se conserva tras la captura");
                    EndingManager.Instance.Escape();
                    Next();
                    break;

                case 10:
                    if (Elapsed < 1) return;
                    Check(ui.ShownEnding == "final_verdad", $"con todo reunido, escapar da «La verdad» ({ui.ShownEnding})");
                    Finish();
                    break;
            }
        }

        /// <summary>Walks the player along a flight (north = up, south = down) with its own CharacterController.</summary>
        static bool ClimbStep((string name, Vector3 start, int dir, float reach) c)
        {
            Vector3 heading = Vector3.forward * c.dir;
            bool Arrived(float y) => c.dir > 0 ? y >= c.reach : y <= c.reach;
            var player = Player;
            var cc = player.GetComponent<CharacterController>();
            double now = EditorApplication.timeSinceStartup;
            if (climbStarted != climb)
            {
                climbStarted = climb;
                player.Controller.Teleport(c.start, c.dir > 0 ? 0f : 180f);
                fallSpeed = 0f;
                lastTick = now;
                stepStart = now;
                return false;
            }
            float dt = Mathf.Min((float)(now - lastTick), 0.05f);
            lastTick = now;
            fallSpeed = cc.isGrounded ? -FirstPersonController.GroundSnap : fallSpeed - 15f * dt;   // same as the player
            cc.Move((heading * player.Controller.walkSpeed + Vector3.up * fallSpeed) * dt);
            if ((int)(Elapsed * 2) != (int)((Elapsed - dt) * 2))
            {
                var pos = player.transform.position;
                string blocker = Physics.CapsuleCast(pos + Vector3.up * 0.35f, pos + Vector3.up * 1.4f, 0.3f, heading, out var hit, 0.4f)
                    ? $" choca con «{hit.collider.name}» en {hit.point}" : "";
                string over = Physics.Raycast(pos + Vector3.up * 0.2f, Vector3.down, out var down, 3f) ? $" pisa «{down.collider.name}»" : "";
                Debug.Log($"[SmokeTest] trazo {c.name}: {pos} suelo={cc.isGrounded}{over}{blocker}");
            }
            if (!Arrived(player.transform.position.y) && Elapsed < 9)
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
