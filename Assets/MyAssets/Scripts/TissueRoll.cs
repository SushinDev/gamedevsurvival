using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Put this next to Item on the tissue roll. Using it cleans the decals (poop, pee, vomit, blood...) where the player is looking.
    /// It counts down from UsesBeforeReward each time something is cleaned. At 0 it spawns RewardPrefab and starts the count again.
    /// Using it while looking at nothing dirty does nothing, costs no use and makes no sound.
    /// Every successful clean gives the player Motivation Per Clean.
    /// The roll itself runs out: each used paper towel it drops is one tick of its UsageMeter, which shrinks the paper on it
    /// and swaps it for the empty roll once the last one is gone.
    /// </summary>
    [RequireComponent(typeof(Item))]
    public class TissueRoll : MonoBehaviour, IUsable, IUseCanMiss, IUsedOnAimedThing, ISaveState
    {
        [Tooltip("How far away the player can clean")]
        public float CleanDistance = 3.0f;
        [Tooltip("Decals within this distance of where the player is looking are cleaned")]
        public float CleanRadius = 0.4f;
        [Tooltip("Motivation the player gets each time they actually clean something. Nothing for missing")]
        public float MotivationPerClean = 3.0f;

        [Header("Uses")]
        [Tooltip("Cleanings before the reward spawns. The count then resets to this")]
        public int UsesBeforeReward = 5;
        [Tooltip("Spawned when the uses run out. Poop for now")]
        public GameObject RewardPrefab;
        [Tooltip("Where the reward appears. Uses the tissue roll's own position if left empty")]
        public Transform SpawnPoint;

        /// <summary>Uses left before the reward.</summary>
        public int UsesLeft { get; private set; }

        /// <summary>Whether the last use cleaned anything.</summary>
        public bool LastUseWorked { get; private set; }

        /// <summary>Where the last clean was, and which way that surface faces. For the wipe in the player's hand.</summary>
        public Vector3 LastCleanPoint { get; private set; }
        public Vector3 LastCleanNormal { get; private set; }

        private void Awake()
        {
            UsesLeft = UsesBeforeReward;
        }

        string ISaveState.SaveState() => UsesLeft.ToString();

        void ISaveState.LoadState(string state)
        {
            if (int.TryParse(state, out int left)) UsesLeft = Mathf.Clamp(left, 1, Mathf.Max(1, UsesBeforeReward));
        }

        /// <summary>Whether it's aimed at something it could clean right now.</summary>
        public bool CanUseNow => AimedSurface(out RaycastHit hit) && DecalAnchor.AnyNear(hit.point, hit.normal, CleanRadius);

        // the surface the player is looking at. decals have no colliders, so they're looked for near that point
        private bool AimedSurface(out RaycastHit hit)
        {
            hit = default;
            Camera cam = Camera.main;
            if (cam == null) return false;

            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            return Physics.Raycast(ray, out hit, CleanDistance, ~0, QueryTriggerInteraction.Ignore);
        }

        public void OnUse(PlayerStats user)
        {
            LastUseWorked = false;
            if (!AimedSurface(out RaycastHit hit)) return;

            if (DecalAnchor.CleanNear(hit.point, hit.normal, CleanRadius) == 0) return;

            LastUseWorked = true;
            Item tool = GetComponent<Item>();
            PlaytestLog.Count("Cleaned stains with " + (tool != null ? tool.ItemName : name));
            LastCleanPoint = hit.point;
            LastCleanNormal = hit.normal;
            if (user != null && MotivationPerClean != 0.0f) user.AddMotivation(MotivationPerClean);

            UsesLeft--;

            if (UsesLeft <= 0)
            {
                UsesLeft = UsesBeforeReward;

                if (RewardPrefab != null)
                {
                    Transform point = SpawnPoint != null ? SpawnPoint : transform;
                    Instantiate(RewardPrefab, point.position, point.rotation);
                }

                // one paper towel used up off the roll. the last one turns it into the empty roll
                UsageMeter roll = GetComponent<UsageMeter>();
                if (roll != null) roll.Tick();
            }
        }
    }
}
