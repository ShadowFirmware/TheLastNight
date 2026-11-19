using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace TheLastNight
{
    /// <summary>
    /// Hinged door leaf (pivot at the hinge). Swings away from whoever opens it; unlocked doors open by
    /// themselves when the monster reaches them. Locked doors carve the NavMesh until unlocked.
    /// An exit door (the main gate) ends the game when opened.
    /// </summary>
    public class Door : MonoBehaviour, IInteractable
    {
        public string keyId;
        public bool isExit;
        public float openAngle = 100f;
        public float swingSpeed = 220f;
        public float monsterOpenDistance = 2.2f;

        public static readonly List<Door> All = new List<Door>();

        public bool IsOpen { get; private set; }
        public bool Locked => !string.IsNullOrEmpty(keyId);

        Quaternion closedRotation;
        Quaternion targetRotation;
        Vector3 leafDirection;
        NavMeshObstacle obstacle;
        bool slamming;

        void Awake()
        {
            closedRotation = transform.rotation;
            targetRotation = closedRotation;
            var leaf = GetComponentInChildren<Renderer>();
            leafDirection = leaf != null ? leaf.bounds.center - transform.position : transform.right;
            leafDirection.y = 0f;
            obstacle = GetComponent<NavMeshObstacle>();
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public string Prompt(PlayerInteractor player)
        {
            if (Locked)
                return player.HasKey(keyId) ? $"E - Abrir con la {KeyNames.Get(keyId)}" : $"Cerrada con llave (necesitas la {KeyNames.Get(keyId)})";
            return IsOpen ? "E - Cerrar" : "E - Abrir";
        }

        public void Interact(PlayerInteractor player)
        {
            if (Locked)
            {
                if (!player.HasKey(keyId))
                {
                    player.Message("Está cerrada con llave.");
                    return;
                }
                player.Message($"Usaste la {KeyNames.Get(keyId)}.");
                Unlock();
                GameState.Instance.MarkUnlocked(name);
            }
            if (IsOpen) Close();
            else Open(player.transform.position);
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
            if (obstacle != null)
                obstacle.enabled = false;
        }

        /// <summary>Unlock without a key (loading a saved run).</summary>
        public void ForceUnlock()
        {
            if (Locked)
                Unlock();
        }

        /// <summary>Shuts by itself with a bang (environment events, hallucinations).</summary>
        public void Slam()
        {
            if (!IsOpen)
                return;
            Close();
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
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlayAt(Sound.Rechinido, transform.position, 0.35f);
            if (isExit && EndingManager.Instance != null)
                EndingManager.Instance.Escape();
        }

        public void Close()
        {
            targetRotation = closedRotation;
            IsOpen = false;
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
