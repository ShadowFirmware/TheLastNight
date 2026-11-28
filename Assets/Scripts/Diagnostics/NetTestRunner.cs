using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// Co-op check with two copies of the built game on one computer (direct connection, no internet):
    ///   TheLastNight.exe -pruebaRed anfitrion &lt;folder&gt;     makes the room, waits for the guest, starts the run
    ///   TheLastNight.exe -pruebaRed invitado &lt;folder&gt;      joins 127.0.0.1 and waits for the start
    /// Then each stands three metres from the other, facing them: each must see the other's avatar where that
    /// player really is. Logs "[PruebaRed] PASS/FAIL ..." and "RESULTADO", saves a screenshot each and quits.
    /// Does nothing without the argument.
    /// </summary>
    public class NetTestRunner : MonoBehaviour
    {
        string role, folder, scenario = "base", savedName;
        int failures;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-pruebaRed");
            if (i < 0 || i + 2 >= args.Length)
                return;
            Application.runInBackground = true;   // two windows: the one without focus must keep running
            var runner = new GameObject("NetTestRunner").AddComponent<NetTestRunner>();
            runner.role = args[i + 1];
            runner.folder = args[i + 2];
            if (i + 3 < args.Length && !args[i + 3].StartsWith("-"))
                runner.scenario = args[i + 3];   // base | guardar | continuar | fase4
            DontDestroyOnLoad(runner.gameObject);
        }

        void Check(bool ok, string what)
        {
            Debug.Log($"[PruebaRed] {(ok ? "PASS" : "FAIL")} ({role}) {what}");
            if (!ok) failures++;
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            bool host = role == "anfitrion";
            yield return new WaitForSeconds(2f);
            if (MenuManager.Instance != null)
                MenuManager.Instance.CloseNotice();
            savedName = Settings.PlayerName;   // the player's own name comes back at the end
            Settings.PlayerName = host ? "Ana" : "Beto";
            var coop = CoopNetwork.Ensure();
            bool internet = scenario == "internet";   // a real room over Unity Relay, joined with its code
            if (!internet)
                coop.UseDirect();
            coop.ContinueSaved = host && scenario == "continuar";
            string codeFile = Path.Combine(folder, "codigo.txt");
            if (host)
            {
                if (File.Exists(codeFile)) File.Delete(codeFile);
                coop.Host();
            }
            else if (internet)
            {
                float wait = 0f;   // the host writes the room code once its room exists
                while (!File.Exists(codeFile) && wait < 90f) { wait += Time.unscaledDeltaTime; yield return null; }
                string code = File.Exists(codeFile) ? File.ReadAllText(codeFile).Trim() : "";
                Check(code.Length == 6, $"el invitado recibe el código de la sala ({code})");
                coop.Join(code);
            }
            else coop.Join("");
            // (Finish leaves the room and waits for the network to stop before quitting)

            float t = 0f;
            while (coop.Status != CoopNetwork.State.InRoom && coop.Status != CoopNetwork.State.Failed && t < 30f) { t += Time.unscaledDeltaTime; yield return null; }
            Check(coop.Status == CoopNetwork.State.InRoom, host ? $"la sala se crea {coop.Code} {coop.Error}" : $"el invitado entra a la sala {coop.Code} {coop.Error}");
            if (host && internet && coop.Status == CoopNetwork.State.InRoom)
            {
                Check(coop.Code.Length == 6, $"la sala por internet tiene su código de 6 letras ({coop.Code})");
                File.WriteAllText(codeFile, coop.Code);
            }
            if (coop.Status != CoopNetwork.State.InRoom) { Finish(); yield break; }

            t = 0f;
            while (NetAvatar.All.Count < 2 && t < 60f) { t += Time.unscaledDeltaTime; yield return null; }
            Check(NetAvatar.All.Count == 2, $"los dos jugadores están en la sala ({NetAvatar.All.Count})");
            Check(NetAvatar.All.Count(a => a.IsOwner) == 1, "cada equipo controla un solo avatar");
            if (host)
            {
                MenuManager.Instance?.OpenOnline(true);   // the room as the players see it
                yield return new WaitForSeconds(2.5f);
                yield return Shot("red_sala");
                coop.StartRun();
            }
            t = 0f;
            while (GameManager.Instance.Phase != GamePhase.Playing && t < 30f) { t += Time.unscaledDeltaTime; yield return null; }
            Check(GameManager.Instance.Phase == GamePhase.Playing && Session.IsOnline, "la partida empieza para los dos");
            Check(Session.IsHost == host, host ? "este equipo es el anfitrión" : "este equipo es invitado");
            Check(!Session.PausesWorld, "en red, leer no detiene el mundo");
            // where things lie this night: the same on both computers (logged: both sides compare the same list)
            var layout = string.Join(";", FindObjectsByType<StoryItem>().Cast<Component>().Concat(FindObjectsByType<ResourcePickup>())
                .OrderBy(c => c.name).ThenBy(c => c.transform.position.x).Select(c => c.name + "@" + Vector3Int.RoundToInt(c.transform.position * 10f)));
            Debug.Log($"[PruebaRed] REPARTO ({role}) semilla {ItemShuffle.Seed} huella {layout.GetHashCode()}");
            Check(ItemShuffle.Seed != 0, $"los objetos se reparten al azar (semilla {ItemShuffle.Seed})");
            var beast = MonsterNet.Tracked;
            Check(beast != null && beast.IsPuppet != host, host ? "la criatura vive en el anfitrión" : "el invitado ve una copia de la criatura que maneja el anfitrión");
            Check(MonsterSpawnManager.Instance != null && MonsterSpawnManager.Instance.enabled == host, "solo el anfitrión decide cuándo aparece");
            Check(Mathf.Approximately(ThreatManager.Aggression, 2f) && ThreatManager.Instance.Current.appearInterval.x < ThreatManager.Instance.levels[ThreatManager.Instance.Level].appearInterval.x,
                $"con 2 jugadores la criatura es el doble de agresiva (aparece cada {ThreatManager.Instance.Current.appearInterval.x:0}-{ThreatManager.Instance.Current.appearInterval.y:0} s)");
            if (host)
                MonsterSpawnManager.Instance.enabled = false;   // the test calls the creature itself, when it needs it
            UIManager.Instance.CloseAll();
            if (scenario != "base")
            {
                yield return Extra(host);
                yield break;
            }

            // stand face to face, three metres apart, in the garden in front of the house
            var me = Players.LocalController;
            Vector3 a = new Vector3(20f, 0.1f, -14f), b = a + Vector3.forward * 3f;
            Vector3 mine = host ? a : b, theirs = host ? b : a;
            me.Teleport(mine, Quaternion.LookRotation(theirs - mine).eulerAngles.y, 0f);
            // the shared house (phase 2): pick, on both computers, the same things before anyone touches them
            Check(HouseSync.Count > 20, $"la casa compartida tiene sus cosas ({HouseSync.Count})");
            var door = Door.All.Where(d => !d.Locked && !d.IsOpen && !d.isExit).OrderBy(d => Vector3.Distance(d.transform.position, a)).First();
            var key = FindObjectsByType<KeyPickup>().OrderBy(k => k.keyId).First();
            string keyId = key.keyId;
            var memory = FindObjectsByType<StoryItem>().First(x => x.id == "foto");
            var candle = FindObjectsByType<ResourcePickup>().Where(r => r.type == ResourceType.Vela).OrderBy(r => r.name).ThenBy(r => r.transform.position.x).First();
            yield return new WaitForSeconds(4f);
            var other = NetAvatar.All.FirstOrDefault(x => !x.IsOwner);
            float off = other != null ? Vector3.Distance(Flat(other.transform.position), Flat(theirs)) : 99f;
            Check(other != null && off < 0.6f, $"el otro jugador se ve donde está ({off:0.00} m)");
            var own = NetAvatar.All.FirstOrDefault(x => x.IsOwner);
            Check(own != null && own.GetComponentsInChildren<Renderer>().All(r => !r.enabled), "tu propio cuerpo no te tapa la vista");
            Check(other != null && other.GetComponentsInChildren<Renderer>().Any(r => r.enabled), "el cuerpo del otro se ve");
            Check(other != null && other.DisplayName == (host ? "Beto" : "Ana"), $"cada quien ve el nombre del otro ({(other != null ? other.DisplayName : "-")})");
            Check(HouseSync.PlayerName(1) == "Ana" && HouseSync.PlayerName(2) == "Beto", "los avisos usan los nombres");
            Check(other != null && other.PingMs > 0 && other.PingMs < 2000, $"se ve la conexión del otro ({(other != null ? other.PingMs : -1)} ms)");
            yield return Shot(host ? "red_anfitrion" : "red_invitado");

            // the guest walks across in front of the host: the host must see it walking, not sliding
            if (host)
            {
                yield return new WaitForSeconds(1.5f);
                // the legs must really move: the left foot swings back and forth relative to the body
                var foot = other != null && other.animator != null ? other.animator.GetBoneTransform(HumanBodyBones.LeftFoot) : null;
                float lo = 99f, hi = -99f;
                for (float w = 0f; w < 1.5f && foot != null; w += Time.deltaTime)
                {
                    float z = other.transform.InverseTransformPoint(foot.position).z;
                    lo = Mathf.Min(lo, z); hi = Mathf.Max(hi, z);
                    yield return null;
                }
                var clips = other != null ? string.Join(",", other.animator.GetCurrentAnimatorClipInfo(0).Select(c => $"{c.clip.name}:{c.weight:0.0}")) : "-";
                Debug.Log($"[PruebaRed] animación del otro: {clips} Speed={other.animator.GetFloat("Speed"):0.0} pie {lo:0.00}..{hi:0.00}");
                Check(other != null && other.ShownSpeed > 1.2f && hi - lo > 0.15f,
                    $"el otro jugador camina moviendo las piernas ({(other != null ? other.ShownSpeed : 0f):0.0} m/s, pie {hi - lo:0.00} m)");
                yield return Shot("red_anfitrion_caminando");
                yield return new WaitForSeconds(4f);   // the host stays until the guest is done
            }
            else
            {
                yield return new WaitForSeconds(0.5f);
                Vector3 from = b + Vector3.left * 2.5f;
                me.Teleport(from, 90f, 0f);
                // a real walk: W held down on the keyboard, the player's own controller moves (like a person playing)
                var keyboard = UnityEngine.InputSystem.Keyboard.current;
                // two copies on one screen: this window may not have the focus, the keys must still count
                UnityEngine.InputSystem.InputSystem.settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
                var body = me.GetComponent<CharacterController>();
                bool keys = true;
                for (float w = 0f; w < 4f; w += Time.deltaTime)
                {
                    if (keys && w > 0.6f && Vector3.Distance(me.transform.position, from) < 0.3f)
                    {
                        keys = false;   // the game ignores the keyboard without the focus: walk the controller instead
                        Debug.Log("[PruebaRed] sin foco: el invitado camina moviendo su cuerpo");
                    }
                    if (keys)
                        UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.W));
                    else
                        body.Move(Vector3.right * 2.2f * Time.deltaTime + Vector3.down * 0.05f);
                    yield return null;
                }
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                Debug.Log($"[PruebaRed] el invitado caminó con W hasta {me.transform.position}");
            }

            // 1. the guest opens a door: it opens for the host too
            if (!host)
            {
                Interactions.Use(Players.Local, door);
                yield return new WaitForSeconds(1f);
                Check(door.IsOpen, "abrir una puerta la abre");
            }
            else
            {
                t = 0f;
                while (!door.IsOpen && t < 25f) { t += Time.deltaTime; yield return null; }
                Check(door.IsOpen, $"la puerta que abrió el invitado también se abre aquí ({door.name})");
            }

            // 2. the host takes a key: the guest has it too, and it is gone from the house
            double raceAt;
            if (host)
            {
                yield return new WaitForSeconds(1f);
                Interactions.Use(Players.Local, key);
                yield return null;
                Check(GameState.Instance.HasKey(keyId) && !key.gameObject.activeInHierarchy && KeyRing.Holds(1, keyId), $"el anfitrión toma la {keyId} (queda en su bolsillo)");
                raceAt = Unity.Netcode.NetworkManager.Singleton.ServerTime.Time + 8.0;
            }
            else
            {
                t = 0f;
                while (!(KeyRing.HolderOf(keyId) == 1 && !key.gameObject.activeInHierarchy) && t < 25f) { t += Time.deltaTime; yield return null; }
                Check(KeyRing.HolderOf(keyId) == 1 && !key.gameObject.activeInHierarchy && !GameState.Instance.HasKey(keyId),
                    $"la llave que tomó el anfitrión desaparece de la casa y es solo suya ({keyId})");
                var lockedDoor = Door.All.FirstOrDefault(d => d.keyId == keyId);
                if (lockedDoor != null)
                {
                    Interactions.Use(Players.Local, lockedDoor);
                    yield return new WaitForSeconds(1f);
                    Check(lockedDoor.Locked && !lockedDoor.IsOpen, "sin la llave, el invitado no puede abrir esa puerta");
                }
                raceAt = Unity.Netcode.NetworkManager.Singleton.ServerTime.Time + 8.0;
            }

            // 3. the guest finds a memory: progress and threat go up for the group
            if (!host)
            {
                yield return new WaitForSeconds(1f);
                Interactions.Use(Players.Local, memory);
                yield return new WaitForSeconds(0.5f);
                Check(UIManager.Instance.IsReading, "quien encuentra el recuerdo lo lee");
                UIManager.Instance.CloseAll();
                Check(GameState.Instance.Objects.Contains("foto"), "el recuerdo cuenta para el progreso");
            }
            else
            {
                t = 0f;
                while (!GameState.Instance.Objects.Contains("foto") && t < 25f) { t += Time.deltaTime; yield return null; }
                yield return null;
                Check(GameState.Instance.Objects.Contains("foto") && !UIManager.Instance.IsReading,
                    "el recuerdo que encontró el invitado cuenta también aquí (sin abrirle la lectura)");
                Check(ThreatManager.Instance.Level == 1, $"la amenaza sube para todo el grupo ({ThreatManager.Instance.Level})");
            }

            // 4. both grab the same candle at the same moment: only one gets it
            while (Unity.Netcode.NetworkManager.Singleton.ServerTime.Time < raceAt) yield return null;
            int before = Inventory.Instance.Count(ResourceType.Vela);
            Interactions.Use(Players.Local, candle);
            yield return new WaitForSeconds(2f);
            int got = Inventory.Instance.Count(ResourceType.Vela) - before;
            Check(candle == null, "la vela desaparece de la casa para todos");
            Debug.Log($"[PruebaRed] VELA ({role}) {got}");
            yield return new WaitForSeconds(2f);

            // 5. the creature catches the guest: their death through their own eyes, the attack from outside for the
            //    host; then the guest is locked in cell 2 and its key turns up somewhere in the house
            var guestAvatar = NetAvatar.All.FirstOrDefault(x => x.OwnerClientId != Unity.Netcode.NetworkManager.ServerClientId);
            var cellKey = FindObjectsByType<KeyPickup>(FindObjectsInactive.Include).First(k => k.keyId == "Celda2");
            var cellDoor = CoopCapture.CellDoor(2);
            var cellMarker = CoopCapture.Cell(2);
            Check(cellKey != null && cellDoor != null && cellMarker != null && cellDoor.Locked, "existen la celda 2, su puerta cerrada y su llave");
            if (host)
            {
                float ground = guestAvatar.transform.position.y, lift = 0f;
                CoopCapture.HostCatch(beast, guestAvatar);
                bool shot = false, biteShot = false;
                for (float w = 0f; w < MonsterAI.BiteTime + 1.5f; w += Time.deltaTime)
                {
                    lift = Mathf.Max(lift, guestAvatar.ShownBodyPosition.y - ground);
                    if (!biteShot && beast.KillClock >= MonsterAI.BiteTime + 0.25f)
                    {
                        biteShot = true;
                        yield return Shot("red_anfitrion_mordida");
                    }
                    if (!shot && beast.KillClock > MonsterAI.StareTime + 0.6f)
                    {
                        shot = true;
                        yield return Shot("red_anfitrion_ataque");
                    }
                    yield return null;
                }
                Check(beast.State == MonsterState.Atacando, "el anfitrión ve a la criatura atacar al invitado");
                Check(guestAvatar.CaptureStage == 1 && lift > 0.2f, $"desde fuera, la garra levanta el cuerpo del invitado ({lift:0.00} m)");
                float hipsUp = guestAvatar.HipsPosition.y - ground;
                Check(guestAvatar.Headless && hipsUp < 0.45f && hipsUp > -0.3f, $"después de la mordida el cuerpo cae al suelo, sin cabeza (cadera a {hipsUp:0.00} m)");
                Vector3 toBody = guestAvatar.HipsPosition - me.transform.position;   // look at it, for the picture
                me.Teleport(me.transform.position, Mathf.Atan2(toBody.x, toBody.z) * Mathf.Rad2Deg, 30f);
                yield return new WaitForSeconds(0.6f);
                yield return Shot("red_anfitrion_caido");
                t = 0f;
                while (!(cellKey.gameObject.activeInHierarchy && cellKey.transform.position.y > -20f) && t < 20f) { t += Time.deltaTime; yield return null; }
                Check(cellKey.gameObject.activeInHierarchy && cellKey.transform.position.y > -20f, $"la llave de la celda 2 aparece en la casa ({cellKey.transform.position})");
                Check(cellDoor.Locked && !cellDoor.IsOpen, "la celda 2 queda cerrada");
                t = 0f;
                while (!(guestAvatar.Caught && Vector3.Distance(Flat(guestAvatar.transform.position), Flat(cellMarker.position)) < 1.5f) && t < 20f) { t += Time.deltaTime; yield return null; }
                Check(guestAvatar.Caught && Vector3.Distance(Flat(guestAvatar.transform.position), Flat(cellMarker.position)) < 1.5f, "el invitado aparece encerrado en su celda");
                Check(beast.enabled && beast.State == MonsterState.Oculto, "después del ataque la criatura vuelve a cazar");
                Check(!Prey.All.Contains(guestAvatar), "la criatura deja en paz al que está encerrado");

                // 6. the host rescues them: takes the key, opens the cell
                yield return new WaitForSeconds(1f);
                Interactions.Use(Players.Local, cellKey);
                yield return null;
                Check(GameState.Instance.HasKey("Celda2") && !cellKey.gameObject.activeSelf, "el anfitrión toma la llave de la celda 2");
                Interactions.Use(Players.Local, cellDoor);
                yield return null;
                Check(cellDoor.IsOpen, "la celda se abre con su llave");
                t = 0f;
                while (guestAvatar.Caught && t < 10f) { t += Time.deltaTime; yield return null; }
                Check(!guestAvatar.Caught && Prey.All.Contains(guestAvatar), "el invitado queda libre y vuelve al juego");

                // 7. everyone caught: the run ends for all
                yield return new WaitForSeconds(2f);
                CoopCapture.HostCatch(beast, guestAvatar);
                yield return new WaitForSeconds(MonsterAI.KillLength + 2.5f);
                Check(cellDoor.Locked, "si lo vuelve a atrapar, su celda se cierra otra vez");
                CoopCapture.HostCatch(beast, Players.LocalController);
                t = 0f;
                while (UIManager.Instance.ShownEnding == null && t < 30f) { t += Time.deltaTime; yield return null; }
                Check(UIManager.Instance.ShownEnding == "final_mansion_muerte", $"si atrapa a todos, la partida termina ({UIManager.Instance.ShownEnding})");
                yield return new WaitForSeconds(2f);
            }
            else
            {
                t = 0f;
                while (GameManager.Instance.Phase != GamePhase.Capture && t < 20f) { t += Time.deltaTime; yield return null; }
                Check(GameManager.Instance.Phase == GamePhase.Capture, "el invitado ve su propia muerte");
                yield return new WaitForSeconds(1.6f);
                yield return Shot("red_invitado_muerte");
                t = 0f;
                while (!(Players.LocalController.Caught && GameManager.Instance.Phase == GamePhase.Playing) && t < 25f) { t += Time.deltaTime; yield return null; }
                Check(Players.LocalController.Caught && GameManager.Instance.Phase == GamePhase.Playing, "el invitado despierta encerrado y sigue jugando");
                Check(Vector3.Distance(Flat(Players.LocalTransform.position), Flat(cellMarker.position)) < 1f, "despierta en la celda 2, bajo la cripta");
                yield return new WaitForSeconds(2.5f);
                yield return Shot("red_invitado_celda");
                t = 0f;
                while (Players.LocalController.Caught && t < 30f) { t += Time.deltaTime; yield return null; }
                Check(!Players.LocalController.Caught && cellDoor.IsOpen, "el anfitrión lo rescata: la celda se abre");
                t = 0f;   // later the host is caught too: the key in their pocket falls to the floor
                while (!(key.gameObject.activeInHierarchy && KeyRing.HolderOf(keyId) == 0) && t < 40f) { t += Time.deltaTime; yield return null; }
                Check(key.gameObject.activeInHierarchy && KeyRing.HolderOf(keyId) == 0 && key.transform.position.y > -20f,
                    $"si atrapan a quien tiene la llave, la suelta en el piso ({key.transform.position})");
                t = 0f;
                while (UIManager.Instance.ShownEnding == null && t < 60f) { t += Time.deltaTime; yield return null; }
                Check(UIManager.Instance.ShownEnding == "final_mansion_muerte", $"si atrapa a todos, la partida termina también aquí ({UIManager.Instance.ShownEnding})");
                yield return new WaitForSeconds(1f);
            }
            Finish();
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>
        /// Phase 4 scenarios: "guardar" (the host keeps the group's progress, the single-player save is left alone),
        /// "continuar" (a new session starts from it), "fase4" (a pause that stops nobody, the gate waits for the
        /// whole group, whoever is left in a cell gets "Abandonado").
        /// </summary>
        IEnumerator Extra(bool host)
        {
            float t;
            var key = FindObjectsByType<KeyPickup>().Where(k => !k.keyId.StartsWith("Celda") && k.keyId != "Reja").OrderBy(k => k.keyId).First();
            string keyId = key.keyId;
            if (host && MonsterSpawnManager.Instance != null)
                MonsterSpawnManager.Instance.enabled = false;   // the creature only comes when the test calls it

            if (scenario == "internet")
            {
                float v = 0f;
                while (VoiceChat.Instance != null && VoiceChat.Instance.Status == VoiceChat.State.Connecting && v < 30f) { v += Time.unscaledDeltaTime; yield return null; }
                Check(VoiceChat.Instance != null && VoiceChat.Instance.Status == VoiceChat.State.On, $"el chat de voz se conecta ({(VoiceChat.Instance != null ? VoiceChat.Instance.Status.ToString() : "-")})");
                Players.LocalController.Teleport(host ? new Vector3(20f, 0.1f, -14f) : new Vector3(20f, 0.1f, -11f), host ? 0f : 180f, 0f);
                yield return new WaitForSeconds(4f);
                var other = NetAvatar.All.FirstOrDefault(x => !x.IsOwner);
                Vector3 expected = host ? new Vector3(20f, 0f, -11f) : new Vector3(20f, 0f, -14f);
                float off = other != null ? Vector3.Distance(Flat(other.transform.position), Flat(expected)) : 99f;
                Check(other != null && off < 0.6f, $"por internet, el otro jugador se ve donde está ({off:0.00} m)");
                yield return Shot(host ? "internet_anfitrion" : "internet_invitado");
                yield return new WaitForSeconds(host ? 6f : 2f);
                Finish();
                yield break;
            }

            if (scenario == "revancha")
            {
                // both escape through the gate...
                var exit = Door.All.First(d => d.isExit);
                UnityEngine.AI.NavMesh.SamplePosition(exit.transform.position, out var atGate, 4f, UnityEngine.AI.NavMesh.AllAreas);
                Players.LocalController.Teleport(atGate.position + (host ? Vector3.zero : Vector3.right * 0.8f), 0f);
                yield return new WaitForSeconds(2f);
                if (host)
                {
                    var exitKey = FindObjectsByType<KeyPickup>().FirstOrDefault(k => k.keyId == exit.keyId);
                    if (exitKey != null) Interactions.Use(Players.Local, exitKey);
                    yield return new WaitForSeconds(0.5f);
                    Interactions.Use(Players.Local, exit);
                }
                t = 0f;
                while (UIManager.Instance.ShownEnding == null && t < 20f) { t += Time.deltaTime; yield return null; }
                Check(UIManager.Instance.ShownEnding != null, $"la noche termina para los dos ({UIManager.Instance.ShownEnding})");
                // ...and the host takes everyone back to the room, without leaving it
                yield return new WaitForSeconds(4f);
                if (host)
                    GameManager.Instance.ReturnToRoom();
                t = 0f;
                while (!(MenuManager.Instance != null && MenuManager.Instance.ShowingRoom && GameManager.Instance.Phase == GamePhase.Menu) && t < 20f) { t += Time.unscaledDeltaTime; yield return null; }
                Check(MenuManager.Instance.ShowingRoom && GameManager.Instance.Phase == GamePhase.Menu, "de vuelta en la sala, sin salir al menú");
                var room = CoopNetwork.Instance;
                Check(room != null && room.Status == CoopNetwork.State.InRoom && NetAvatar.All.Count == 2 && !room.InRun, $"la misma sala, con los dos ({NetAvatar.All.Count})");
                Check(GameState.Instance.Keys.Count == 0 && GameState.Instance.Objects.Count == 0, "la casa empieza de nuevo");
                yield return Shot(host ? "sala_anfitrion" : "sala_invitado");
                // another night
                if (host)
                {
                    yield return new WaitForSeconds(2f);
                    room.StartRun();
                }
                t = 0f;
                while (GameManager.Instance.Phase != GamePhase.Playing && t < 20f) { t += Time.unscaledDeltaTime; yield return null; }
                Check(GameManager.Instance.Phase == GamePhase.Playing && Session.IsOnline && HouseSync.Count > 20, "empieza otra partida en la misma sala");
                UIManager.Instance.CloseAll();
                Players.LocalController.Teleport(host ? new Vector3(20f, 0.1f, -14f) : new Vector3(20f, 0.1f, -11f), host ? 0f : 180f, 0f);
                yield return new WaitForSeconds(4f);
                var buddy = NetAvatar.All.FirstOrDefault(x => !x.IsOwner);
                Vector3 there = host ? new Vector3(20f, 0f, -11f) : new Vector3(20f, 0f, -14f);
                Check(buddy != null && Vector3.Distance(Flat(buddy.transform.position), Flat(there)) < 0.6f, "en la nueva partida se siguen viendo");
                yield return new WaitForSeconds(host ? 4f : 1f);
                Finish();
                yield break;
            }

            if (scenario == "guardar")
            {
                if (!host)
                {
                    yield return new WaitForSeconds(1f);
                    Interactions.Use(Players.Local, key);
                    Interactions.Use(Players.Local, FindObjectsByType<StoryItem>().First(x => x.id == "dibujo"));
                    yield return new WaitForSeconds(0.5f);
                    UIManager.Instance.CloseAll();
                    yield return new WaitForSeconds(3f);
                }
                else
                {
                    t = 0f;
                    while (!(GameState.Instance.HasKey(keyId) && GameState.Instance.Objects.Contains("dibujo")) && t < 20f) { t += Time.deltaTime; yield return null; }
                    yield return new WaitForSeconds(0.5f);
                    string saved = CoopSave.Read();
                    Check(CoopSave.Exists && saved.Contains(keyId) && saved.Contains("dibujo"), $"el anfitrión guarda el progreso del grupo ({keyId}, dibujo)");
                    Check(!SaveManager.HasSave, "la partida de un jugador no se toca");
                    yield return new WaitForSeconds(2f);
                }
                Finish();
                yield break;
            }

            if (scenario == "continuar")
            {
                yield return new WaitForSeconds(2f);
                string savedKey = KeyRing.AllHeld.FirstOrDefault();   // the key taken in the saved session
                Check(KeyRing.AllHeld.Count() == 1 && KeyRing.HolderOf(savedKey) == 1 && GameState.Instance.HasKey(savedKey) == host
                      && GameState.Instance.Objects.Contains("dibujo"), $"la partida continúa con el progreso del grupo; la llave la tiene el anfitrión ({savedKey}, dibujo)");
                Check(savedKey != null && !FindObjectsByType<KeyPickup>().Any(k => k.keyId == savedKey), "lo que ya tomaron no vuelve a aparecer");
                Check(ThreatManager.Instance.Level == 1, $"la amenaza sigue donde iba ({ThreatManager.Instance.Level})");
                yield return new WaitForSeconds(host ? 3f : 1f);
                Finish();
                yield break;
            }

            // ---- fase4
            var me = Players.LocalController;
            var gate = Door.All.First(d => d.isExit);
            var guestAvatar = NetAvatar.All.FirstOrDefault(x => x.OwnerClientId != Unity.Netcode.NetworkManager.ServerClientId);
            if (host)
            {
                // a pause that stops nobody
                GameManager.Instance.Pause();
                yield return null;
                yield return null;
                Check(GameManager.Instance.LocalMenu && GameManager.Instance.Phase == GamePhase.Playing && Time.timeScale == 1f
                      && MenuManager.Instance.IsOpen && UIManager.Instance.BlocksInput, "en red, la pausa abre el menú sin detener la partida");
                yield return Shot("red_pausa");
                GameManager.Instance.Resume();
                yield return null;
                yield return null;
                Check(!GameManager.Instance.LocalMenu && !MenuManager.Instance.IsOpen && !UIManager.Instance.BlocksInput, "reanudar vuelve al juego");

                // the gate waits for everyone
                var gateKey = FindObjectsByType<KeyPickup>().FirstOrDefault(k => k.keyId == gate.keyId);
                if (gateKey != null)
                    Interactions.Use(Players.Local, gateKey);
                UnityEngine.AI.NavMesh.SamplePosition(gate.transform.position, out var nearGate, 4f, UnityEngine.AI.NavMesh.AllAreas);
                me.Teleport(nearGate.position, 0f);
                yield return new WaitForSeconds(1f);
                Check(Vector3.Distance(guestAvatar.transform.position, gate.transform.position) > 7f, "el invitado está lejos de la reja");
                Interactions.Use(Players.Local, gate);
                yield return new WaitForSeconds(0.5f);
                Check(!gate.IsOpen && UIManager.Instance.ShownEnding == null, "la reja no se abre mientras falta alguien");

                // the guest is caught: the host, the only one free, may leave
                CoopCapture.HostCatch(MonsterNet.Tracked, guestAvatar);
                t = 0f;
                while (!guestAvatar.Caught && t < 20f) { t += Time.deltaTime; yield return null; }
                yield return new WaitForSeconds(MonsterAI.KillLength + 1.5f);
                me.Teleport(nearGate.position, 0f);
                Interactions.Use(Players.Local, gate);
                t = 0f;
                while (UIManager.Instance.ShownEnding == null && t < 10f) { t += Time.deltaTime; yield return null; }
                Check(UIManager.Instance.ShownEnding == "final_escape", $"con todos los libres en la reja, escapan ({UIManager.Instance.ShownEnding})");
                Check(!CoopSave.Exists, "terminar la noche borra la partida en grupo");
                yield return new WaitForSeconds(4f);
            }
            else
            {
                me.Teleport(new Vector3(20f, 0.1f, -14f), 0f);
                t = 0f;
                while (UIManager.Instance.ShownEnding == null && t < 90f) { t += Time.deltaTime; yield return null; }
                Check(UIManager.Instance.ShownEnding == "final_abandonado", $"el que quedó encerrado recibe el final «Abandonado» ({UIManager.Instance.ShownEnding})");
                yield return new WaitForSeconds(7f);
                Check(GameManager.Instance.Phase == GamePhase.Ending && UIManager.Instance.ShownEnding == "final_abandonado", "el final sigue en pantalla aunque el anfitrión cierre la sala");
                yield return Shot("red_abandonado");
            }
            Finish();
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            Destroy(tex);
        }

        async void Finish()
        {
            if (savedName != null)
                Settings.PlayerName = savedName;
            Debug.Log($"[PruebaRed] RESULTADO ({role}): {(failures == 0 ? "OK" : "FALLÓ")} — {failures} fallos");
            if (CoopNetwork.Instance != null)
                await CoopNetwork.Instance.LeaveAsync();
            Debug.Log("[PruebaRed] red cerrada");
            Application.Quit(failures == 0 ? 0 : 1);
        }
    }
}
