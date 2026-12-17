using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarterAssets
{
    /// <summary>
    /// Put this on the player. When Health hits 0 the player passes out:
    ///   1. They lose all control, drop what they're holding, and their stats stop changing.
    ///   2. Their knees buckle: the view sinks to knee height and tilts over, wherever they are, even in the air.
    ///   3. The screen fades to black, and everything with a Dirt component is cleaned away.
    ///   4. They wake up in bed with the Wake Up stats, holding a bill for the cleaning and resuscitation,
    ///      which takes a share of their money. The DayCycle charges rent first (On Out Before Bill), so the bill takes its
    ///      share of what's left.
    /// It also handles going to sleep in the bed on purpose (Sleep, called by the Bed): fade out, lie in bed with the
    /// Sleep stats, fade back in and get up. Both count as a new day for the DayCycle.
    /// </summary>
    [RequireComponent(typeof(PlayerStats))]
    [DefaultExecutionOrder(-50)] // clears the inputs before the controller, actions and interaction read them
    public class PassOut : MonoBehaviour
    {
        [Serializable]
        public class BillLine
        {
            public string Label = "Service";
            [Tooltip("This line's share of the total. Shares are compared with each other, so they don't need to add up to 100")]
            [Min(0.0f)] public float Share = 1.0f;
        }

        [Header("Bed")]
        [Tooltip("The bed. The player wakes up standing on top of it, facing the same way it does, unless a Wake Point is set")]
        public Transform Bed;
        [Tooltip("Optional. Exactly where the player's feet go on waking, and which way they face. Overrides the bed")]
        public Transform WakePoint;

        [Header("Falling")]
        [Tooltip("The player's camera target, normally PlayerCameraRoot. Found on the First Person Controller if left empty")]
        public Transform CameraRoot;
        [Tooltip("Seconds the knees take to buckle")]
        [Min(0.05f)] public float FallDuration = 0.9f;
        [Tooltip("How high the view ends up above the player's feet, in meters. Knee height")]
        [Min(0.05f)] public float KneeHeight = 0.5f;
        [Tooltip("How far the view tilts over as they collapse, in degrees. Leans left or right at random")]
        [Range(0.0f, 90.0f)] public float DutchAngle = 25.0f;
        [Tooltip("Little bounce when the knees hit the floor, in meters")]
        [Min(0.0f)] public float LandBounce = 0.06f;

        [Header("Fading")]
        [Tooltip("Seconds lying there before the screen starts to go dark")]
        [Min(0.0f)] public float LieTime = 0.4f;
        [Tooltip("Seconds the screen takes to go black")]
        [Min(0.01f)] public float FadeOutTime = 1.2f;
        [Tooltip("Seconds the screen stays black")]
        [Min(0.0f)] public float BlackTime = 1.5f;
        [Tooltip("Seconds the screen takes to come back")]
        [Min(0.01f)] public float FadeInTime = 1.5f;
        [Tooltip("Seconds it takes to sit up in bed, from knee height back to standing. Starts as the screen comes back")]
        [Min(0.01f)] public float GetUpTime = 1.2f;
        public Color FadeColor = Color.black;

        [Header("Wake Up Stats")]
        [Range(PlayerStats.MinValue, PlayerStats.MaxValue)] public float WakeHealth = 50.0f;
        [Range(PlayerStats.MinValue, PlayerStats.MaxValue)] public float WakeRest = 100.0f;
        [Range(PlayerStats.MinValue, PlayerStats.MaxValue)] public float WakeHunger = 50.0f;
        [Range(PlayerStats.MinValue, PlayerStats.MaxValue)] public float WakeThirst = 50.0f;
        [Range(PlayerStats.MinValue, PlayerStats.MaxValue)] public float WakeMotivation = 25.0f;
        [Range(PlayerStats.MinValue, PlayerStats.MaxValue)] public float WakePoopNeed = 0.0f;
        [Range(PlayerStats.MinValue, PlayerStats.MaxValue)] public float WakePeeNeed = 0.0f;
        [Range(PlayerStats.MinValue, PlayerStats.MaxValue)] public float WakeSickness = 0.0f;
        [Tooltip("Inspiration gained from passing out when Health hits 0 (not from exhaustion or sleeping), with a popup. " +
                 "Given the moment they collapse, as the fall starts")]
        public float PassOutInspiration = 100.0f;

        [Header("Bill")]
        [Tooltip("The bill item put in the player's hand on waking. It needs an Item and a TextMeshPro text somewhere on it")]
        public GameObject BillPrefab;
        [Tooltip("Percent of the player's money the bill takes. Rounded to the dollar")]
        [Range(0.0f, 100.0f)] public float BillPercent = 50.0f;
        [Tooltip("The bill's itemized charges. The total is split between them by their shares")]
        public List<BillLine> BillLines = new List<BillLine>
        {
            new BillLine { Label = "Resuscitation", Share = 40.0f },
            new BillLine { Label = "Biohazard removal", Share = 30.0f },
            new BillLine { Label = "Pest control", Share = 20.0f },
            new BillLine { Label = "Carrying you to bed", Share = 10.0f },
        };
        [Tooltip("Where each line's amount lines up, as a percentage across the bill")]
        [Range(0.0f, 100.0f)] public float AmountColumn = 68.0f;
        [Tooltip("The bill's text. {lines} is the itemized charges, {total} the amount taken, {before} and {left} the money " +
                 "before and after, {percent} the Bill Percent. Rich text tags like <b> work")]
        [TextArea(6, 20)] public string BillText =
            "<size=150%><b>INVOICE</b></size>\n" +
            "<size=90%>Emergency Cleaning & Resuscitation Services</size>\n\n" +
            "You were found unconscious, face down in your own filth. Our team revived you, " +
            "scraped your home clean of everything you left lying around (and everything that was eating it), " +
            "and tucked you into bed.\n\n" +
            "{lines}\n" +
            "<b>TOTAL DUE<pos={column}%>{total}</b>\n\n" +
            "This has been taken from your account automatically ({percent}% of your {before}). " +
            "You have <b>{left}</b> left.\n\n" +
            "<size=85%><i>Please eat, drink and look after yourself. We would rather not meet again.</i></size>";
        [Tooltip("The first time the player passes out in a game, nothing is taken")]
        public bool FirstOneFree = true;
        [Tooltip("The label of the bill line that takes the whole total off, on the free first bill")]
        public string FreeLineLabel = "On the house";
        [Tooltip("The free first bill's text. The same tags as Bill Text: {lines} still lists what it would have cost, with the " +
                 "Free Line taking it all off, {total} is what it would have been, and {zero} is $0")]
        [TextArea(6, 20)] public string FirstBillText =
            "<size=150%><b>INVOICE</b></size>\n" +
            "<size=90%>Emergency Cleaning & Resuscitation Services</size>\n\n" +
            "You were found unconscious, face down in your own filth. Our team revived you, " +
            "scraped your home clean of everything you left lying around (and everything that was eating it), " +
            "and tucked you into bed.\n\n" +
            "{lines}\n" +
            "<b>TOTAL DUE<pos={column}%>{zero}</b>\n\n" +
            "<b>First one is on the house.</b> Next time, {percent}% of your money will be taken from your account automatically. " +
            "You still have <b>{left}</b>.\n\n" +
            "<size=85%><i>Please eat, drink and look after yourself. We would rather not meet again.</i></size>";

        [Header("Sounds")]
        [Tooltip("Plays the pass out sounds. The player's Body Audio is used if left empty")]
        public AudioSource Audio;
        [Tooltip("Plays as the knees buckle")]
        public SoundEvent PassOutSound = new SoundEvent();
        [Tooltip("Plays as the screen comes back in bed")]
        public SoundEvent WakeUpSound = new SoundEvent();

        [Header("Exhaustion")]
        [Tooltip("The player also passes out when Rest reaches 0, the same as when Health does: bill, cleanup, waking in bed")]
        public bool PassOutWhenExhausted = true;

        [Header("Sleeping")]
        [Tooltip("The bed only lets the player sleep while Rest is at or below this. 100 means any time")]
        [Range(PlayerStats.MinValue, PlayerStats.MaxValue)] public float MaxRestToSleep = 100.0f;
        [Tooltip("With Health below this the bed lets the player sleep however rested they are. 0 turns it off")]
        [Range(PlayerStats.MinValue, PlayerStats.MaxValue)] public float SleepBelowHealth = 20.0f;
        [Tooltip("Rest after a night's sleep")]
        [Range(PlayerStats.MinValue, PlayerStats.MaxValue)] public float SleepRest = 100.0f;
        [Tooltip("Added to each stat by a night's sleep (negative takes away). A night is long, so they wake up hungry and thirsty, " +
                 "and the food and drink used up overnight turns into poop and pee need, so they wake needing the toilet too")]
        public float SleepHungerChange = -15.0f;
        public float SleepThirstChange = -20.0f;
        public float SleepMotivationChange = 25.0f;
        [Tooltip("Health a night's sleep gives back, out of 100. 50 is half of full health")]
        public float SleepHealthRestore = 50.0f;
        [Tooltip("Sickness a night's sleep takes away, out of 100. 50 is half the bar")]
        public float SleepSicknessReduction = 50.0f;
        [Min(0.01f)] public float SleepFadeOutTime = 1.0f;
        [Min(0.0f)] public float SleepBlackTime = 1.0f;
        [Tooltip("Plays as the screen goes dark when going to sleep")]
        public SoundEvent SleepSound = new SoundEvent();

        /// <summary>True from the moment Health hits 0 until the player is back on their feet in bed.</summary>
        public bool IsPassedOut { get; private set; }

        /// <summary>True from lying down in bed until back on their feet in the morning.</summary>
        public bool IsAsleep { get; private set; }

        /// <summary>True while a letter's writing prompt is open: the player stands still and their stats wait.</summary>
        public bool IsWriting { get; private set; }

        /// <summary>Passed out, asleep or writing: the player has no control and their stats are frozen.</summary>
        public bool IsOut => IsPassedOut || IsAsleep || IsWriting;

        /// <summary>
        /// Holds the player still with their stats frozen while a writing prompt is open, or lets them go again.
        /// The mouse is freed for the prompt while writing.
        /// </summary>
        public void SetWriting(bool writing)
        {
            if (writing == IsWriting) return;

            IsWriting = writing;
            ClearInputs();
            if (_controller != null) _controller.enabled = !writing;
            if (_stats != null) _stats.Frozen = writing || IsPassedOut || IsAsleep;

            UnityEngine.Cursor.lockState = writing || (_input != null && !_input.cursorLocked) ? CursorLockMode.None : CursorLockMode.Locked;
            UnityEngine.Cursor.visible = true;
        }

        /// <summary>Whether the bed will let the player sleep now.</summary>
        public bool CanSleep => !IsOut && _stats != null && (_stats.Rest <= MaxRestToSleep || _stats.Health < SleepBelowHealth);

        public event Action OnPassedOut;
        public event Action OnWokeUp;
        /// <summary>Fires while the screen is dark after passing out, once the player is in bed, just before the bill takes its share of the money.</summary>
        public event Action OnOutBeforeBill;
        /// <summary>Fires while the screen is dark after going to sleep, once the player is in bed.</summary>
        public event Action OnSlept;
        /// <summary>Fires once the player is back on their feet after sleeping.</summary>
        public event Action OnWokeFromSleep;

        private PlayerStats _stats;
        private PlayerActions _actions;
        private PlayerInteraction _interaction;
        private StarterAssetsInputs _input;
        private FirstPersonController _controller;
        private CharacterController _body;

        private Vector3 _rootPosition;
        private Quaternion _rootRotation;
        private CanvasGroup _fade;
        private bool _passedOutBefore;   // the free first bill has been given in this game

        private void Awake()
        {
            _stats = GetComponent<PlayerStats>();
            _actions = GetComponent<PlayerActions>();
            _interaction = GetComponent<PlayerInteraction>();
            _input = GetComponent<StarterAssetsInputs>();
            _controller = GetComponent<FirstPersonController>();
            _body = GetComponent<CharacterController>();

            if (CameraRoot == null && _controller != null && _controller.CinemachineCameraTarget != null)
                CameraRoot = _controller.CinemachineCameraTarget.transform;
            if (Audio == null && _actions != null) Audio = _actions.BodyAudio;
            LoadSave();
        }

        private void Start()
        {
            if (Bed == null && WakePoint == null) Debug.LogWarning("PassOut: no Bed or Wake Point set, so the player will wake up where they fell.", this);
            if (BillPrefab == null) Debug.LogWarning("PassOut: no Bill Prefab set, so there will be no bill to hold (the money is still taken).", this);
            if (CameraRoot == null) Debug.LogWarning("PassOut: no Camera Root found, so the view can't fall.", this);
        }

        private void OnEnable()
        {
            if (_stats == null) return;
            _stats.OnHealthChanged += HealthChanged;
            _stats.OnRestChanged += RestChanged;
        }

        private void OnDisable()
        {
            if (_stats == null) return;
            _stats.OnHealthChanged -= HealthChanged;
            _stats.OnRestChanged -= RestChanged;
        }

        private void HealthChanged(float health)
        {
            if (health <= PlayerStats.MinValue && !IsPassedOut) Begin(true);
        }

        // too tired to stay up: they collapse just the same
        private void RestChanged(float rest)
        {
            if (PassOutWhenExhausted && rest <= PlayerStats.MinValue && !IsPassedOut) Begin();
        }

        /// <summary>Passes the player out now, whatever their health. Does nothing if they already are.</summary>
        public void Begin() => Begin(false);

        // fromHealth: Health ran out (not Rest), which is the only kind of passing out that gives Pass Out Inspiration
        private void Begin(bool fromHealth)
        {
            if (IsPassedOut) return;

            // passing out while asleep can't really happen, but the sleep is cut short if it does
            if (IsAsleep)
            {
                StopAllCoroutines();
                IsAsleep = false;
            }

            StartCoroutine(PassOutRoutine());

            // a near-death experience is inspiring. given as they collapse, so the popup shows while they fall
            if (fromHealth && PassOutInspiration != 0.0f)
            {
                float before = _stats.Inspiration;
                _stats.AddInspiration(PassOutInspiration);
                StatChangePopup.ShowSince(_stats, StatType.Inspiration, before, true);
            }
        }

        /// <summary>Goes to sleep in the bed until morning. Does nothing if the player is already out or not tired enough.</summary>
        public void Sleep()
        {
            if (!CanSleep) return;
            StartCoroutine(SleepRoutine());
        }

        private IEnumerator SleepRoutine()
        {
            IsAsleep = true;
            _stats.Frozen = true;
            ClearInputs();

            if (_interaction != null && _interaction.UsingComputer != null) _interaction.UsingComputer.Exit();
            if (_actions != null) _actions.StopEverything();
            SoundManager.Play(Audio, SleepSound, this, "Sleep Sound");

            if (CameraRoot != null)
            {
                _rootPosition = CameraRoot.localPosition;
                _rootRotation = CameraRoot.localRotation;
            }

            CanvasGroup fade = GetFade();
            yield return FadeTo(fade, 1.0f, SleepFadeOutTime);

            // ---- the night ----
            MoveToBed();
            _stats.Rest = SleepRest;
            _stats.ChangeHunger(SleepHungerChange);
            _stats.ChangeThirst(SleepThirstChange);
            _stats.AddHealth(SleepHealthRestore);
            _stats.AddSickness(-SleepSicknessReduction);
            _stats.AddMotivation(SleepMotivationChange);
            OnSlept?.Invoke();

            // lying down in bed, ready to sit up
            if (CameraRoot != null)
            {
                CameraRoot.localPosition = new Vector3(_rootPosition.x, KneeHeight, _rootPosition.z);
                CameraRoot.localRotation = Quaternion.identity;
            }

            if (SleepBlackTime > 0.0f) yield return new WaitForSeconds(SleepBlackTime);

            // ---- morning ----
            SoundManager.Play(Audio, WakeUpSound, this, "Wake Up Sound");
            StartCoroutine(FadeTo(fade, 0.0f, FadeInTime));
            yield return GetUp();

            _stats.Frozen = false;
            IsAsleep = false;
            OnWokeFromSleep?.Invoke();
        }

        // sits up from lying in bed back to standing height
        private IEnumerator GetUp()
        {
            if (CameraRoot == null) yield break;

            Vector3 lying = CameraRoot.localPosition;
            for (float t = 0.0f; t < GetUpTime; t += Time.deltaTime)
            {
                CameraRoot.localPosition = Vector3.Lerp(lying, _rootPosition, Mathf.SmoothStep(0.0f, 1.0f, t / GetUpTime));
                yield return null;
            }

            CameraRoot.localPosition = _rootPosition;
        }

        private void Update()
        {
            if (IsOut) ClearInputs();
        }

        // nothing the player presses does anything while they're out. presses are cleared rather than saved up
        private void ClearInputs()
        {
            if (_input == null) return;

            _input.move = Vector2.zero;
            _input.look = Vector2.zero;
            _input.jump = false;
            _input.sprint = false;
            _input.pee = false;
            _input.poop = false;
            _input.pickup = false;
            _input.use = false;
            _input.throwItem = false;
        }

        private IEnumerator PassOutRoutine()
        {
            IsPassedOut = true;
            _stats.Frozen = true;
            ClearInputs();

            if (_interaction != null)
            {
                if (_interaction.UsingComputer != null) _interaction.UsingComputer.Exit();
                _interaction.ForceDrop();
            }

            if (_actions != null) _actions.StopEverything();
            OnPassedOut?.Invoke();
            SoundManager.Play(Audio, PassOutSound, this, "Pass Out Sound");

            // ---- knees buckle ----
            if (CameraRoot != null)
            {
                _rootPosition = CameraRoot.localPosition;
                _rootRotation = CameraRoot.localRotation;

                float side = UnityEngine.Random.value < 0.5f ? -1.0f : 1.0f;
                Quaternion tilted = _rootRotation * Quaternion.Euler(0.0f, 0.0f, DutchAngle * side);
                Vector3 knees = new Vector3(_rootPosition.x, KneeHeight, _rootPosition.z);

                for (float t = 0.0f; t < FallDuration; t += Time.deltaTime)
                {
                    float k = t / FallDuration;
                    // drops slowly then gives way, with a small bounce as the knees hit the floor
                    float drop = k * k;
                    float bounce = Mathf.Sin(Mathf.Clamp01((k - 0.75f) / 0.25f) * Mathf.PI) * LandBounce;
                    CameraRoot.localPosition = Vector3.LerpUnclamped(_rootPosition, knees, drop) + Vector3.up * bounce;
                    // the tilt leads the drop a little, like losing balance
                    CameraRoot.localRotation = Quaternion.Slerp(_rootRotation, tilted, Mathf.SmoothStep(0.0f, 1.0f, Mathf.Clamp01(k * 1.3f)));
                    yield return null;
                }

                CameraRoot.localPosition = knees;
                CameraRoot.localRotation = tilted;
            }

            if (LieTime > 0.0f) yield return new WaitForSeconds(LieTime);

            // ---- fade out ----
            CanvasGroup fade = GetFade();
            yield return FadeTo(fade, 1.0f, FadeOutTime);

            // ---- while it's dark ----
            CleanDirt();
            MoveToBed();
            SetWakeStats();
            OnOutBeforeBill?.Invoke();
            bool free = FirstOneFree && !_passedOutBefore;
            _passedOutBefore = true;
            SaveGame.RequestSave();
            ChargeBill(free, out float before, out float total, out float left);
            GiveBill(before, total, left, free);

            // lying down in bed, ready to sit up
            if (CameraRoot != null)
            {
                CameraRoot.localPosition = new Vector3(_rootPosition.x, KneeHeight, _rootPosition.z);
                CameraRoot.localRotation = Quaternion.identity;
            }

            if (BlackTime > 0.0f) yield return new WaitForSeconds(BlackTime);

            // ---- wake up ----
            SoundManager.Play(Audio, WakeUpSound, this, "Wake Up Sound");
            StartCoroutine(FadeTo(fade, 0.0f, FadeInTime));
            yield return GetUp();

            // control comes back once they're up, even if the screen is still clearing
            _stats.Frozen = false;
            IsPassedOut = false;
            OnWokeUp?.Invoke();
        }

        // ---------- the steps ----------

        // everything that makes the place dirty: poop, rats alive and dead, stains, tissues, old bills.
        // a trash bag that isn't full yet stays, so the player can keep filling it
        private static void CleanDirt()
        {
            Dirt[] dirt = FindObjectsByType<Dirt>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < dirt.Length; i++)
            {
                if (dirt[i] == null || dirt[i].GetComponent<TrashBag>() != null) continue;
                // the landlord's letter stays too: it only comes once
                if (dirt[i].TryGetComponent(out TipNote note) && note.Keep) continue;
                Destroy(dirt[i].gameObject);
            }

            if (GameMaster.Debugging) Debug.Log("[PassOut] Cleaned up " + dirt.Length + " dirty things.");
        }

        private void MoveToBed()
        {
            Vector3 position;
            Vector3 facing;

            if (WakePoint != null)
            {
                position = WakePoint.position;
                facing = WakePoint.forward;
            }
            else if (Bed != null)
            {
                // standing on top of the bed
                Bounds bounds = BedBounds();
                position = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
                facing = Bed.forward;
            }
            else
            {
                return;
            }

            // the character controller would undo a direct move, so switch it off for a moment
            if (_body != null) _body.enabled = false;
            transform.position = position;
            facing = Vector3.ProjectOnPlane(facing, Vector3.up);
            if (facing.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(facing);
            if (_body != null) _body.enabled = true;

            // looking straight ahead
            if (_controller != null) _controller.SetPitch(0.0f);
        }

        private Bounds BedBounds()
        {
            Collider[] colliders = Bed.GetComponentsInChildren<Collider>();
            bool found = false;
            Bounds bounds = new Bounds(Bed.position, Vector3.zero);

            foreach (Collider c in colliders)
            {
                if (c.isTrigger) continue;
                if (!found) { bounds = c.bounds; found = true; }
                else bounds.Encapsulate(c.bounds);
            }

            return bounds;
        }

        private void SetWakeStats()
        {
            _stats.Health = WakeHealth;
            _stats.Rest = WakeRest;
            _stats.Hunger = WakeHunger;
            _stats.Thirst = WakeThirst;
            _stats.Motivation = WakeMotivation;
            _stats.PoopNeed = WakePoopNeed;
            _stats.PeeNeed = WakePeeNeed;
            _stats.Sickness = WakeSickness;
        }

        // free: works out what it would cost, but takes nothing
        private void ChargeBill(bool free, out float before, out float total, out float left)
        {
            before = _stats.Money;
            total = Mathf.Round(before * BillPercent / 100.0f);   // percent of it, in whole dollars
            // a share of nothing is nothing: a player already in debt isn't charged (or paid) by the bill
            total = Mathf.Clamp(total, 0.0f, Mathf.Floor(Mathf.Max(0.0f, before)));
            if (!free) _stats.Money = before - total;
            left = _stats.Money;
        }

        private void GiveBill(float before, float total, float left, bool free = false)
        {
            if (BillPrefab == null || _interaction == null) return;

            GameObject bill = Instantiate(BillPrefab, transform.position + Vector3.up, transform.rotation);
            bill.name = BillPrefab.name;

            TMP_Text text = bill.GetComponentInChildren<TMP_Text>(true);
            if (text != null) text.text = WriteBill(before, total, left, free);

            Item item = bill.GetComponent<Item>();
            if (item != null) _interaction.GiveItem(item);
        }

        /// <summary>The bill's text for these amounts. free writes the first, free bill: total is what it would have cost.</summary>
        public string WriteBill(float before, float total, float left, bool free = false)
        {
            string column = AmountColumn.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            string lines = "";

            // split the total by share, in whole dollars, with the last line taking whatever rounding left over
            float shares = 0.0f;
            foreach (BillLine line in BillLines) shares += Mathf.Max(0.0f, line.Share);

            long dollars = (long)Mathf.Round(total);
            long given = 0;

            for (int i = 0; i < BillLines.Count; i++)
            {
                BillLine line = BillLines[i];
                long part = i == BillLines.Count - 1
                    ? dollars - given
                    : shares > 0.0f ? (long)Mathf.Round(dollars * Mathf.Max(0.0f, line.Share) / shares) : 0;
                part = Math.Max(0, Math.Min(part, dollars - given));
                given += part;

                lines += (i > 0 ? "\n" : "") + line.Label + "<pos=" + column + "%>" + Dollars(part);
            }

            if (free) lines += (lines.Length > 0 ? "\n" : "") + FreeLineLabel + "<pos=" + column + "%>-" + Dollars(total);

            return (free ? FirstBillText : BillText)
                .Replace("{zero}", Dollars(0.0f))
                .Replace("{lines}", lines)
                .Replace("{column}", column)
                .Replace("{total}", Dollars(total))
                .Replace("{before}", Dollars(before))
                .Replace("{left}", Dollars(left))
                .Replace("{percent}", BillPercent.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
        }

        private static string Dollars(float amount)
        {
            return PlayerStats.WholeDollars(amount);
        }

        // ---------- the fade ----------

        private CanvasGroup GetFade()
        {
            if (_fade != null) return _fade;

            // a black screen over everything else
            var canvasObject = new GameObject("Pass Out Fade", typeof(Canvas), typeof(CanvasGroup));
            DontDestroyOnLoad(canvasObject);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;

            var imageObject = new GameObject("Black", typeof(RectTransform), typeof(Image));
            imageObject.transform.SetParent(canvasObject.transform, false);
            RectTransform rect = (RectTransform)imageObject.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            Image image = imageObject.GetComponent<Image>();
            image.color = FadeColor;
            image.raycastTarget = false;

            _fade = canvasObject.GetComponent<CanvasGroup>();
            _fade.alpha = 0.0f;
            _fade.blocksRaycasts = false;
            _fade.interactable = false;
            return _fade;
        }

        private static IEnumerator FadeTo(CanvasGroup fade, float alpha, float seconds)
        {
            float from = fade.alpha;
            for (float t = 0.0f; t < seconds; t += Time.deltaTime)
            {
                fade.alpha = Mathf.Lerp(from, alpha, t / seconds);
                yield return null;
            }

            fade.alpha = alpha;
        }

        private void OnDestroy()
        {
            SaveGame.Unregister(SaveKey, CaptureSave);
            if (_fade != null) Destroy(_fade.gameObject);
        }

        // ---------- saving ----------

        [Serializable]
        private class PassOutSaveData
        {
            public bool PassedOutBefore;
        }

        private const string SaveKey = "passout";

        // remembers the free first bill has been used, so reloading doesn't give another
        private PassOutSaveData CaptureSave() => new PassOutSaveData { PassedOutBefore = _passedOutBefore };

        private void LoadSave()
        {
            SaveGame.Register(SaveKey, CaptureSave);

            PassOutSaveData data = SaveGame.Read<PassOutSaveData>(SaveKey);
            if (data != null) _passedOutBefore = data.PassedOutBefore;
        }
    }
}
