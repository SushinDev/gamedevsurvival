using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Put this on the toilet (or a parent of its collider). Looking at it with empty hands and pressing the pickup key flushes it:
    ///   1. the flush sound and Flush Effect play
    ///   2. Flush Delay later it always goes down: the flushed sound plays, flushable items in the Bowl Zone (Item > Flushable:
    ///      poop, rat poop, dirty tissues) are destroyed, each poop giving Motivation Per Poop, and every stain in the Clean Zone is washed away. Anything else in the
    ///      bowl is swallowed too, but only for now: it's hidden away.
    ///   3. if anything was swallowed, Clog Delay later it clogs: the clog sound and Clog Spray play, and exactly the things
    ///      that didn't belong shoot back out of the bowl, so it's clear what caused it.
    ///   4. Ready Delay later, it can be flushed again.
    /// Both zones are boxes set in the Inspector, relative to the toilet, drawn when it's selected (blue: bowl, green: clean).
    /// Poop that lands in the bowl zone shrinks to fit the bowl. A player pooping within Catch Distance of the bowl poops
    /// straight into it (PlayerActions asks Toilet.Near). Flushable things left loose in the Catch Zone (yellow), thrown or
    /// dropped on the seat, rim or tank, arc into the bowl on their own.
    /// </summary>
    public class Toilet : MonoBehaviour, IInteractable
    {
        /// <summary>Every toilet in the scene.</summary>
        public static readonly List<Toilet> All = new List<Toilet>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { All.Clear(); }

        public string Name = "Toilet";
        [Tooltip("Shown next to the pickup key while it can be flushed")]
        public string FlushPrompt = "Flush";
        [Tooltip("Motivation given for each poop (rat poop too) a flush gets rid of")]
        [Min(0.0f)] public float MotivationPerPoop = 2.5f;

        [Header("Timing")]
        [Tooltip("Seconds from pressing flush until it goes down")]
        [Min(0.0f)] public float FlushDelay = 1.0f;
        [Tooltip("Seconds after it goes down before anything that didn't belong shoots back out")]
        [Min(0.0f)] public float ClogDelay = 1.0f;
        [Tooltip("Seconds after that (or after it goes down, if nothing clogged it) before it can be flushed again")]
        [Min(0.0f)] public float ReadyDelay = 1.0f;

        [Header("Bowl Zone")]
        [Tooltip("Middle of the box over the bowl, relative to the toilet. Items in here are flushed, or clog it")]
        public Vector3 BowlCenter = new Vector3(0.0f, 0.45f, 0.0f);
        [Tooltip("Size of the box over the bowl")]
        public Vector3 BowlSize = new Vector3(0.4f, 0.6f, 0.6f);

        [Header("Clean Zone")]
        [Tooltip("Middle of the box around the toilet, relative to the toilet. Stains in here are washed away by a flush that goes down")]
        public Vector3 CleanCenter = new Vector3(0.0f, 0.5f, 0.0f);
        [Tooltip("Size of the box around the toilet. Should be bigger than the bowl zone")]
        public Vector3 CleanSize = new Vector3(1.4f, 1.2f, 1.4f);

        [Header("Pooping In")]
        [Tooltip("A poop made within this distance of the Bowl Point (measured flat, ignoring height) drops into the bowl instead")]
        [Min(0.0f)] public float CatchDistance = 1.0f;
        [Tooltip("Poop in the bowl zone shrinks until its biggest side is this long, in metres, so it fits the bowl. Smaller poop is left alone")]
        [Min(0.01f)] public float PoopFitSize = 0.2f;
        [Tooltip("Seconds a poop takes to shrink once it lands in the bowl zone")]
        [Min(0.0f)] public float ShrinkTime = 0.2f;

        [Header("Catching")]
        [Tooltip("Flushable things (poop, rat poop, dirty tissues) that end up loose in the Catch Zone, thrown, dropped or " +
                 "rolled in, arc into the bowl on their own")]
        public bool CatchFlushables = true;
        [Tooltip("Middle of the box around the toilet that catches flushable things, relative to the toilet")]
        public Vector3 CatchCenter = new Vector3(0.0f, 0.6f, -0.1f);
        [Tooltip("Size of the catch box. Should be bigger than the bowl zone, covering the seat, rim and tank")]
        public Vector3 CatchSize = new Vector3(0.8f, 1.2f, 1.0f);
        [Tooltip("How high the arc bulges up on its way to the bowl, in metres")]
        [Min(0.0f)] public float CatchArcHeight = 0.3f;
        [Tooltip("Seconds the arc into the bowl takes")]
        [Min(0.05f)] public float CatchArcTime = 0.45f;

        [Header("Effects")]
        [Tooltip("Optional. Plays as the flush starts")]
        public ParticleSystem FlushEffect;
        [Tooltip("Optional. Left where each flushed item was, as it goes (the DestroyedItem puff)")]
        public GameObject DestroyedPrefab;
        [Tooltip("Optional. Sprays out of the bowl when it clogs, like pee or vomit. Plays for Clog Spray Time")]
        public ParticleSystem ClogSpray;
        [Tooltip("Seconds the clog spray keeps spraying")]
        [Min(0.0f)] public float ClogSprayTime = 0.6f;

        [Header("Clogging")]
        [Tooltip("Just above the bowl: where poops drop in from, and where things shoot out from. The middle of the bowl zone if left empty")]
        [UnityEngine.Serialization.FormerlySerializedAs("ShootPoint")]
        public Transform BowlPoint;
        [Tooltip("How fast things shoot up out of the bowl")]
        [Min(0.0f)] public float ShootUpSpeed = 4.0f;
        [Tooltip("How fast things shoot out sideways, in a random direction")]
        [Min(0.0f)] public float ShootOutSpeed = 1.5f;

        [Header("Sounds")]
        [Tooltip("Plays the sounds here. Plays from the pool at the toilet if left empty")]
        public AudioSource Audio;
        [Tooltip("As the flush starts")]
        public SoundEvent FlushSound = new SoundEvent();
        [Tooltip("When it goes down")]
        public SoundEvent FlushedSound = new SoundEvent();
        [Tooltip("When it clogs")]
        public SoundEvent ClogSound = new SoundEvent();

        /// <summary>True from pressing flush until it can be flushed again.</summary>
        public bool IsFlushing { get; private set; }

        public string InteractName => Name;

        // hidden mid-flush, so it's clear it can't be flushed again yet
        public string InteractPrompt => IsFlushing ? "" : FlushPrompt;

        private readonly List<Item> _inBowl = new List<Item>();

        // poops already shrunk, so they aren't shrunk again
        private readonly HashSet<Item> _shrunk = new HashSet<Item>();
        // things just shot out by a clog. left full size until they've left the bowl zone
        private readonly HashSet<Item> _ejected = new HashSet<Item>();
        private readonly List<Item> _gone = new List<Item>();
        // things already sent arcing into the bowl. not sent again until they've left the catch zone
        private readonly HashSet<Item> _caught = new HashSet<Item>();

        private Vector3 BowlPosition => BowlPoint != null ? BowlPoint.position : transform.TransformPoint(BowlCenter);

        private void OnEnable() { All.Add(this); }
        private void OnDisable()
        {
            All.Remove(this);
            ReleaseAll();
        }

        private void Start()
        {
            if (Audio != null) SoundManager.Route(Audio, SoundGroup.Items);
        }

        /// <summary>The toilet whose bowl is within Catch Distance of this point, or null.</summary>
        public static Toilet Near(Vector3 point)
        {
            Toilet best = null;
            float bestDistance = float.MaxValue;

            for (int i = 0; i < All.Count; i++)
            {
                Toilet toilet = All[i];
                if (toilet == null) continue;

                Vector3 flat = toilet.BowlPosition - point;
                flat.y = 0.0f;
                float distance = flat.magnitude;
                if (distance <= toilet.CatchDistance && distance < bestDistance)
                {
                    best = toilet;
                    bestDistance = distance;
                }
            }

            return best;
        }

        /// <summary>Puts a freshly made poop just above the bowl, already shrunk to fit, to drop straight in.</summary>
        public void DropIn(GameObject poop)
        {
            if (poop == null) return;

            // a little apart, so several in a row don't start inside each other
            Vector2 jitter = Random.insideUnitCircle * 0.04f;
            Vector3 spot = BowlPosition + new Vector3(jitter.x, 0.0f, jitter.y);
            poop.transform.position = spot;

            Item item = poop.GetComponent<Item>();
            if (item != null) ShrinkNow(item);

            // the body has to be moved too, or physics puts it back where it was made
            Rigidbody body = poop.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.position = spot;
                if (!body.isKinematic) body.linearVelocity = Vector3.zero;
            }
        }

        // poop that lands in the bowl shrinks to fit it
        private void Update()
        {
            // forget anything destroyed, and let things shot out be shrunk again once they're clear of the bowl
            _gone.Clear();
            foreach (Item item in _ejected)
            {
                if (item == null || !InBowlZone(item)) _gone.Add(item);
            }
            for (int i = 0; i < _gone.Count; i++) _ejected.Remove(_gone[i]);
            _shrunk.RemoveWhere(item => item == null);

            for (int i = 0; i < Item.All.Count; i++)
            {
                Item item = Item.All[i];
                if (!IsPoop(item) || _shrunk.Contains(item) || _ejected.Contains(item)) continue;
                if (item.IsHeld || item.InContainer || !item.isActiveAndEnabled) continue;
                if (!InBowlZone(item)) continue;

                _shrunk.Add(item);
                float scale = FitScale(item);
                if (scale < 1.0f) StartCoroutine(Shrink(item, scale));
            }

            CatchFlushablesNearby();
        }

        // flushable things loose around the toilet (on the seat, the rim, the tank, the floor right by it) arc into the bowl
        private void CatchFlushablesNearby()
        {
            _caught.RemoveWhere(item => item == null || !InZone(item, CatchCenter, CatchSize));
            if (!CatchFlushables) return;

            for (int i = 0; i < Item.All.Count; i++)
            {
                Item item = Item.All[i];
                if (item == null || !item.Flushable || _caught.Contains(item) || _ejected.Contains(item)) continue;
                if (item.IsHeld || item.InContainer || !item.isActiveAndEnabled) continue;

                Rigidbody body = item.GetComponent<Rigidbody>();
                if (body == null || body.isKinematic) continue;
                if (!InZone(item, CatchCenter, CatchSize) || InBowlZone(item)) continue;

                _caught.Add(item);
                StartCoroutine(ArcIntoBowl(item, body));
            }
        }

        // glides it along an arc to just over the bowl, then lets it drop in. it's carried (kinematic) on the way, so nothing
        // can knock it off course and it can't bounce back out
        private IEnumerator ArcIntoBowl(Item item, Rigidbody body)
        {
            Vector3 start = body.worldCenterOfMass;
            // a little apart, so several in a row don't land inside each other
            Vector2 jitter = Random.insideUnitCircle * 0.04f;
            Vector3 target = BowlPosition + new Vector3(jitter.x, 0.0f, jitter.y);

            // carried through the air touching nothing, so it can't shove other things on the way
            body.isKinematic = true;
            body.detectCollisions = false;

            // a slow tumble on the way
            Vector3 spinAxis = Random.onUnitSphere;
            float spinSpeed = Random.Range(180.0f, 360.0f);
            float duration = Mathf.Max(0.05f, CatchArcTime);

            for (float t = 0.0f; t < duration; t += Time.deltaTime)
            {
                // picked up on the way: the hand has it now
                if (item == null || body == null || item.IsHeld || item.InContainer)
                {
                    if (body != null) body.detectCollisions = true;
                    yield break;
                }

                float s = t / duration;
                Vector3 middle = Vector3.Lerp(start, target, s) + Vector3.up * (CatchArcHeight * 4.0f * s * (1.0f - s));
                MoveCenterTo(item.transform, body, middle, spinAxis, spinSpeed * Time.deltaTime);
                yield return null;
            }

            if (body != null) body.detectCollisions = true;
            if (item == null || body == null || item.IsHeld || item.InContainer) yield break;

            // over the bowl: let go, already falling a little
            MoveCenterTo(item.transform, body, target, spinAxis, 0.0f);
            body.isKinematic = false;
            body.linearVelocity = Vector3.down;
            body.angularVelocity = Vector3.zero;
        }

        // turns it about its middle, then moves it so its middle is at the point
        private static void MoveCenterTo(Transform item, Rigidbody body, Vector3 point, Vector3 spinAxis, float spinDegrees)
        {
            // worked out from the transform, as the body's own pose lags behind it until physics catches up
            if (spinDegrees != 0.0f) item.RotateAround(item.position + item.rotation * body.centerOfMass, spinAxis, spinDegrees);
            item.position += point - (item.position + item.rotation * body.centerOfMass);
            body.position = item.position;
            body.rotation = item.rotation;
        }

        // poop and rat poop: flushable things that leave stains as they land
        private static bool IsPoop(Item item)
        {
            return item != null && item.Flushable && item.GetComponent<PoopDecalSpawner>() != null;
        }

        // how much to scale it by so its biggest side is Poop Fit Size. 1 if it already fits
        private float FitScale(Item item)
        {
            Vector3 size = item.GetVisualBounds().size; // already at world scale
            float biggest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            return biggest > PoopFitSize ? PoopFitSize / biggest : 1.0f;
        }

        private void ShrinkNow(Item item)
        {
            if (!IsPoop(item)) return;

            _shrunk.Add(item);
            float scale = FitScale(item);
            if (scale < 1.0f) item.transform.localScale *= scale;
        }

        private IEnumerator Shrink(Item item, float scale)
        {
            Vector3 from = item.transform.localScale;
            Vector3 to = from * scale;

            for (float t = 0.0f; t < ShrinkTime; t += Time.deltaTime)
            {
                // picked up partway: it finishes shrinking in the hand, which is fine
                if (item == null) yield break;
                item.transform.localScale = Vector3.Lerp(from, to, t / ShrinkTime);
                yield return null;
            }

            if (item != null) item.transform.localScale = to;
        }

        private bool InBowlZone(Item item) => InZone(item, BowlCenter, BowlSize);

        // whether the middle of the item is inside a box given relative to the toilet
        private bool InZone(Item item, Vector3 center, Vector3 size)
        {
            Bounds bounds = item.GetVisualBounds();
            Vector3 middle = item.transform.position + item.transform.rotation * bounds.center;
            Vector3 local = transform.InverseTransformPoint(middle) - center;
            Vector3 half = size * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        public void Interact(PlayerInteraction player)
        {
            if (IsFlushing) return;
            StartCoroutine(Flush(player != null ? player.GetComponent<PlayerStats>() : null));
        }

        private IEnumerator Flush(PlayerStats stats)
        {
            IsFlushing = true;

            PlaySound(FlushSound, "Flush Sound");
            if (FlushEffect != null) FlushEffect.Play(true);

            yield return new WaitForSeconds(FlushDelay);

            // it always goes down: flushable things are gone, anything else is swallowed for now
            FindInBowl();
            PlaySound(FlushedSound, "Flushed Sound");
            PlaytestLog.Count("Flushed the toilet");
            int poops = 0;
            for (int i = 0; i < _inBowl.Count; i++)
            {
                Item item = _inBowl[i];
                if (item.Flushable)
                {
                    if (IsPoop(item)) poops++;
                    LeaveDestroyedEffect(item);

                    // switched off first so nothing else deals with it in the frame before it's gone
                    item.gameObject.SetActive(false);
                    Destroy(item.gameObject);
                }
                else
                {
                    Swallow(item);
                }
            }
            _inBowl.Clear();
            RewardPoops(stats, poops);

            DecalAnchor.CleanInside(transform, CleanCenter, CleanSize);

            if (_swallowed.Count > 0)
            {
                yield return new WaitForSeconds(ClogDelay);

                PlaySound(ClogSound, "Clog Sound");
                Clog();
            }

            yield return new WaitForSeconds(ReadyDelay);

            IsFlushing = false;
        }

        // one popup for everything that went down
        private void RewardPoops(PlayerStats stats, int poops)
        {
            PlaytestLog.Count("Poops flushed", poops);
            if (stats == null || poops <= 0) return;

            float before = stats.Motivation;
            stats.Motivation += MotivationPerPoop * poops;
            StatChangePopup.ShowSince(stats, StatType.Motivation, before, true, false, true);
        }

        // the puff left behind where a flushed item was, facing the way the prefab was made (it cleans itself up)
        private void LeaveDestroyedEffect(Item item)
        {
            if (DestroyedPrefab == null) return;

            Bounds bounds = item.GetVisualBounds();
            Vector3 middle = item.transform.position + item.transform.rotation * bounds.center;
            GameObject effect = Instantiate(DestroyedPrefab, middle, DestroyedPrefab.transform.rotation);
            effect.name = DestroyedPrefab.name;
        }

        // every loose item in the bowl zone: not held, and not inside a crate (the crate itself counts)
        private void FindInBowl()
        {
            _inBowl.Clear();

            for (int i = 0; i < Item.All.Count; i++)
            {
                Item item = Item.All[i];
                if (item == null || !item.isActiveAndEnabled || item.IsHeld || item.InContainer) continue;
                if (InBowlZone(item)) _inBowl.Add(item);
            }
        }

        // something that shouldn't have gone down: out of sight and out of reach until it clogs.
        // it stays switched on, so a save in the meantime still keeps it (in the bowl)
        private class Swallowed
        {
            public Item Item;
            public readonly List<Renderer> Renderers = new List<Renderer>();
            public readonly List<Collider> Colliders = new List<Collider>();
            public Rigidbody Body;
            public bool WasKinematic;
        }

        private readonly List<Swallowed> _swallowed = new List<Swallowed>();

        private void Swallow(Item item)
        {
            Swallowed s = new Swallowed { Item = item };

            foreach (Renderer r in item.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                r.enabled = false;
                s.Renderers.Add(r);
            }
            foreach (Collider c in item.GetComponentsInChildren<Collider>())
            {
                if (!c.enabled) continue;
                c.enabled = false;
                s.Colliders.Add(c);
            }

            s.Body = item.GetComponent<Rigidbody>();
            if (s.Body != null)
            {
                s.WasKinematic = s.Body.isKinematic;
                if (!s.Body.isKinematic) s.Body.linearVelocity = Vector3.zero;
                s.Body.isKinematic = true;
                s.Body.position = BowlPosition;
            }
            item.transform.position = BowlPosition;

            _swallowed.Add(s);
        }

        // puts it back as it was, at the bowl. false if it's gone in the meantime
        private bool Release(Swallowed s, Vector3 spot)
        {
            if (s.Item == null) return false;

            s.Item.transform.position = spot;
            for (int i = 0; i < s.Renderers.Count; i++) if (s.Renderers[i] != null) s.Renderers[i].enabled = true;
            for (int i = 0; i < s.Colliders.Count; i++) if (s.Colliders[i] != null) s.Colliders[i].enabled = true;
            if (s.Body != null)
            {
                s.Body.position = spot;
                s.Body.isKinematic = s.WasKinematic;
            }
            return true;
        }

        // it backs up: a spray, and exactly the things that didn't belong come shooting back out
        private void Clog()
        {
            if (ClogSpray != null) StartCoroutine(Spray());

            for (int i = 0; i < _swallowed.Count; i++)
            {
                Swallowed s = _swallowed[i];
                // spread out a little so they don't all start inside each other
                Vector3 spot = BowlPosition + Random.insideUnitSphere * 0.08f;
                if (!Release(s, spot)) continue;

                // full size on the way out, and not caught again until it's clear of the bowl
                _ejected.Add(s.Item);
                if (s.Body != null && !s.Body.isKinematic) s.Body.linearVelocity = ShootVelocity();
            }

            _swallowed.Clear();
        }

        // switched off or removed mid-flush: give back anything it was holding on to, so nothing is lost
        private void ReleaseAll()
        {
            for (int i = 0; i < _swallowed.Count; i++) Release(_swallowed[i], BowlPosition);
            _swallowed.Clear();
            IsFlushing = false;
        }

        private Vector3 ShootVelocity()
        {
            Vector2 side = Random.insideUnitCircle.normalized * ShootOutSpeed * Random.Range(0.5f, 1.0f);
            return Vector3.up * ShootUpSpeed * Random.Range(0.8f, 1.1f) + new Vector3(side.x, 0.0f, side.y);
        }

        private IEnumerator Spray()
        {
            ClogSpray.Play(true);
            yield return new WaitForSeconds(ClogSprayTime);
            ClogSpray.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private void PlaySound(SoundEvent sound, string label)
        {
            if (Audio != null) SoundManager.Play(Audio, sound, this, label);
            else SoundManager.PlayAt(sound, transform.TransformPoint(BowlCenter), SoundGroup.Items, this, label);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.3f, 0.8f, 1.0f, 0.9f);
            Gizmos.DrawWireCube(BowlCenter, BowlSize);
            Gizmos.color = new Color(0.4f, 1.0f, 0.4f, 0.7f);
            Gizmos.DrawWireCube(CleanCenter, CleanSize);
            if (CatchFlushables)
            {
                Gizmos.color = new Color(1.0f, 0.85f, 0.2f, 0.8f);
                Gizmos.DrawWireCube(CatchCenter, CatchSize);
            }

            // where pooping drops it in the bowl
            Gizmos.matrix = Matrix4x4.identity;
            Gizmos.color = new Color(0.6f, 0.4f, 0.2f, 0.8f);
            Vector3 bowl = BowlPosition;
            const int steps = 32;
            for (int i = 0; i < steps; i++)
            {
                float a = i * Mathf.PI * 2.0f / steps, b = (i + 1) * Mathf.PI * 2.0f / steps;
                Gizmos.DrawLine(bowl + new Vector3(Mathf.Cos(a), 0.0f, Mathf.Sin(a)) * CatchDistance,
                                bowl + new Vector3(Mathf.Cos(b), 0.0f, Mathf.Sin(b)) * CatchDistance);
            }
        }
    }
}
