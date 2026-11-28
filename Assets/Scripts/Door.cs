using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace TheLastNight
{
    /// <summary>
    /// Hinged door leaf (pivot at the hinge). Swings away from whoever opens it; unlocked doors open by
    /// themselves when the monster reaches them. Locked doors carve the NavMesh until unlocked.
    /// An exit door (the main gate) ends the game when opened.
    /// Sounds (the team's recording, Tools/Audio/puertas.py) come from the door itself: the handle and the hinges
    /// when it opens; when it closes, the hinges started early enough that the latch hits as the leaf shuts;
    /// a rattling handle when it is locked.
    /// </summary>
    public class Door : MonoBehaviour, ISharedInteractable
    {
        public string keyId;
        public bool isExit;
        [Tooltip("In the demo this door stays shut: what is behind it (\"El sótano\") is for the full game")]
        public string demoArea;
        public float openAngle = 100f;
        public float swingSpeed = 220f;
        public float monsterOpenDistance = 2.2f;

        public static readonly List<Door> All = new List<Door>();

        public bool IsOpen { get; private set; }
        public bool Locked => !string.IsNullOrEmpty(keyId) || DemoClosed;
        /// <summary>Closed for the demo (Edition.IsDemo): no key opens it, the creature doesn't either.</summary>
        public bool DemoClosed => Edition.IsDemo && !string.IsNullOrEmpty(demoArea);

        Quaternion closedRotation;
        Quaternion targetRotation;
        Vector3 leafDirection;
        NavMeshObstacle obstacle;
        bool slamming;
        AudioSource voice;

        /// <summary>Where the latch hits the frame in the PuertaCerrar recording, seconds.</summary>
        const float LatchAt = 1.70f;

        /// <summary>The key it was made with (a cell locks again with it, co-op).</summary>
        string originalKey;

        void Awake()
        {
            originalKey = keyId;
            closedRotation = transform.rotation;
            targetRotation = closedRotation;
            var leaf = GetComponentInChildren<Renderer>();
            leafDirection = leaf != null ? leaf.bounds.center - transform.position : transform.right;
            leafDirection.y = 0f;
            obstacle = GetComponent<NavMeshObstacle>();
            if (DemoClosed && obstacle != null)
                obstacle.enabled = true;   // the creature's paths go round it too
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public string Prompt(PlayerInteractor player)
        {
            if (DemoClosed)
                return Loc.F("door.demo", Loc.T("area." + demoArea));
            if (Locked)
                return player.HasKey(keyId) ? Loc.F("door.openWith", KeyNames.Get(keyId)) : Loc.F("door.locked", KeyNames.Get(keyId));
            return IsOpen ? Loc.T("door.close") : Loc.T("door.open");
        }

        public void Interact(PlayerInteractor player)
        {
            if (DemoClosed)
            {
                player.Message(Loc.F("door.demoMsg", Loc.T("area." + demoArea)), 4f);
                PlaySound(Sound.PuertaTrabada, 0.7f);
                return;
            }
            if (isExit && Session.IsOnline && (!Locked || player.HasKey(keyId)) && !GroupAtGate(out int here, out int free))
            {
                player.Message(Loc.F("net.gateWait", here, free), 4f);   // nobody leaves alone
                return;
            }
            if (Locked)
            {
                if (!player.HasKey(keyId))
                {
                    player.Message(Loc.T("door.lockedMsg"));
                    PlaySound(Sound.PuertaTrabada, 0.7f);   // the handle rattles, it won't give
                    return;
                }
            }
            Use(true, player.transform.position);
        }

        // ------------------------------------------------------------------ co-op (HouseSync)
        /// <summary>A rattle on a locked door (no key) or the demo's closed doors stay on this computer.</summary>
        public bool IsShared(PlayerInteractor player) => !DemoClosed && (!Locked || player.HasKey(keyId))
                                                         && (!isExit || GroupAtGate(out _, out _));

        /// <summary>The group has its key (keys are shared), or it isn't locked.</summary>
        public bool HostAllows(int byPlayer) => !DemoClosed
                                    && (!Locked || (Session.IsOnline ? KeyRing.Holds(byPlayer, keyId)   // co-op: their own key
                                                                     : GameState.Instance != null && GameState.Instance.HasKey(keyId)))
                                    && (!isExit || GroupAtGate(out _, out _));

        /// <summary>
        /// Co-op, the way out: everyone who is not locked in a cell must be at the gate (within 7 m) for it to open.
        /// <paramref name="here"/> of <paramref name="free"/> are there now.
        /// </summary>
        bool GroupAtGate(out int here, out int free)
        {
            here = free = 0;
            const float radius = 7f;
            var me = Players.LocalController;
            if (me != null && !me.Caught)
            {
                free++;
                if (Vector3.Distance(me.transform.position, transform.position) < radius) here++;
            }
            foreach (var a in NetAvatar.All)
            {
                if (a == null || a.IsOwner || a.Caught)
                    continue;
                free++;
                if (Vector3.Distance(a.transform.position, transform.position) < radius) here++;
            }
            return free > 0 && here >= free;
        }

        public void ApplyShared(int byPlayer, bool mine, Vector3 at) => Use(mine, at);

        /// <summary>Unlock it if needed, then open or close it (swinging away from <paramref name="from"/>).</summary>
        void Use(bool mine, Vector3 from)
        {
            if (Locked)
            {
                if (mine && UIManager.Instance != null)
                    UIManager.Instance.Message(Loc.F("door.used", KeyNames.Get(keyId)));
                string door = name;
                Unlock();
                GameState.Instance.MarkUnlocked(door);
            }
            if (IsOpen) Close();
            else
            {
                Open(from);
                if (Session.IsOnline)
                    CoopCapture.CellOpened(this);   // a cell: its prisoner walks out
            }
        }

        /// <summary>Co-op: someone was locked in this cell again: shut it with its own key.</summary>
        public void Relock()
        {
            if (string.IsNullOrEmpty(originalKey))
                return;
            keyId = originalKey;
            Close(false);
            transform.rotation = closedRotation;
            if (obstacle != null)
                obstacle.enabled = true;
        }

        void Unlock()
        {
            string id = keyId;
            foreach (var door in All)   // both leaves of a double door share the lock
                if (door.keyId == id && Vector3.Distance(door.transform.position, transform.position) < 4f)
                    door.ReleaseLock();
        }

        void ReleaseLock()
        {
            keyId = null;
            if (obstacle != null && !DemoClosed)
                obstacle.enabled = false;
        }

        /// <summary>Unlock without a key (loading a saved run).</summary>
        public void ForceUnlock()
        {
            if (!string.IsNullOrEmpty(keyId))
                Unlock();
        }

        /// <summary>Shuts by itself with a bang (environment events, hallucinations).</summary>
        public void Slam()
        {
            if (!IsOpen)
                return;
            Close(false);
            slamming = true;
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlayAt(Sound.Portazo, transform.position, 1f);
        }

        public void Open(Vector3 from)
        {
            if (Locked)
                return;
            Vector3 away = from - transform.position;
            away.y = 0f;
            // pick the swing direction whose open leaf points away from whoever opened it
            Vector3 plus = Quaternion.AngleAxis(openAngle, Vector3.up) * leafDirection;
            float sign = Vector3.Dot(plus, away) < 0f ? 1f : -1f;
            targetRotation = Quaternion.AngleAxis(sign * openAngle, Vector3.up) * closedRotation;
            IsOpen = true;
            PlaySound(Sound.PuertaAbrir, 0.75f);
            if (isExit && EndingManager.Instance != null)
                EndingManager.Instance.Escape();
        }

        public void Close() => Close(true);

        void Close(bool withSound)
        {
            targetRotation = closedRotation;
            IsOpen = false;
            if (!withSound)
                return;
            // start the recording so that its latch lands when the leaf reaches the frame
            float swing = SwingSeconds(Quaternion.Angle(transform.rotation, closedRotation));
            var src = PlaySound(Sound.PuertaCerrar, 0.75f);
            if (src != null && src.clip != null)
                src.time = Mathf.Clamp(LatchAt - swing * src.pitch, 0f, src.clip.length - 0.05f);   // pitch plays it faster or slower
        }

        /// <summary>How long the eased swing (see Update) takes to cover <paramref name="angle"/> degrees.</summary>
        float SwingSeconds(float angle)
        {
            float t = 0f;
            const float dt = 1f / 60f;
            while (angle > 0.01f && t < 5f)
            {
                angle -= Mathf.Max(25f, Mathf.Min(swingSpeed, angle * 4f)) * dt;
                t += dt;
            }
            return t;
        }

        /// <summary>Play a door sound from the door, cutting whatever it was playing.</summary>
        AudioSource PlaySound(Sound sound, float volume)
        {
            if (AudioManager.Instance == null)
                return null;
            if (voice == null)
            {
                voice = gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.spatialBlend = 1f;
                voice.rolloffMode = AudioRolloffMode.Linear;
                voice.minDistance = 1.5f;
                voice.maxDistance = 22f;
                voice.dopplerLevel = 0f;
            }
            voice.Stop();
            voice.clip = AudioManager.Instance.Get(sound);
            voice.volume = volume;
            voice.pitch = Random.Range(0.94f, 1.06f);   // no two doors (or two openings) sound the same
            voice.time = 0f;
            voice.Play();
            return voice;
        }

        void Update()
        {
            // eased swing: fast at first, slowing as it reaches the end (a slam stays fast)
            float remaining = Quaternion.Angle(transform.rotation, targetRotation);
            float speed = slamming ? swingSpeed * 4f : Mathf.Max(25f, Mathf.Min(swingSpeed, remaining * 4f));
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, speed * Time.deltaTime);
            if (slamming && transform.rotation == targetRotation)
                slamming = false;
            if (IsOpen || Locked)
                return;
            Vector3 middle = transform.position + leafDirection * 0.5f;
            foreach (var monster in MonsterAI.All)
                if (monster.IsVisible && Vector3.Distance(monster.transform.position, middle) < monsterOpenDistance)
                {
                    Open(monster.transform.position);
                    break;
                }
        }
    }
}
