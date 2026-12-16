using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StarterAssets
{
    /// <summary>One thing for sale in the store.</summary>
    [Serializable]
    public class StoreItem
    {
        public string Name = "Item";
        [Min(0.0f)] public float Price = 10.0f;
        [Tooltip("A line or two about it, shown under the name")]
        [TextArea(1, 3)] public string Blurb = "";
        [Tooltip("Shown on the left of its row. Leave empty for the placeholder")]
        public Sprite Picture;
        [Tooltip("What arrives at the Delivery Point")]
        public GameObject Prefab;
        [Tooltip("Optional. If the Prefab is a crate, it arrives filled with this many of these")]
        public GameObject ContentsPrefab;
        [Min(0)] public int ContentsCount;
    }

    /// <summary>A heading in the shop list, shown above an item and starting a new row.</summary>
    [Serializable]
    public class StoreHeader
    {
        [Tooltip("What the heading says, e.g. Groceries")]
        public string Title = "Category";
        [Tooltip("The Name of the item the heading goes above. Everything after it in the Items list sits under this heading, " +
                 "until the next heading. So keep each category's items together in the Items list")]
        public string FirstItem = "";
    }

    /// <summary>
    /// A one time upgrade to the house, bought from the Home Improvement screen. Buying it switches objects on and off
    /// and runs On Bought. Owned upgrades are kept in the save file and put back in place every time the game loads.
    /// </summary>
    [Serializable]
    public class HomeImprovement
    {
        [Tooltip("Also how it's remembered in the save file, so renaming it after it's been bought forgets it was bought")]
        public string Name = "Improvement";
        [Min(0.0f)] public float Price = 100.0f;
        [Tooltip("A line or two about it, shown under the name")]
        [TextArea(1, 3)] public string Blurb = "";
        [Tooltip("Shown on the left of its row. Leave empty for the placeholder")]
        public Sprite Picture;
        [Tooltip("Switched on once it's bought, like the new bathroom. Switched off when the game starts until then, " +
                 "even if they're left on in the scene")]
        public GameObject[] Enable = new GameObject[0];
        [Tooltip("Switched off once it's bought, like the old bathroom or the wall in the way. Switched on when the game " +
                 "starts until then, even if they're left off in the scene")]
        public GameObject[] Disable = new GameObject[0];
        [Tooltip("Anything else to do once it's bought. Runs when it's bought, and again each time the game loads with it owned, " +
                 "so it should set things up rather than give one-off rewards")]
        public UnityEvent OnBought = new UnityEvent();
    }

    /// <summary>One scrolling list screen on the phone: the shop, or home improvement.</summary>
    [Serializable]
    public class StoreListScreen
    {
        public GameObject Panel;
        [Tooltip("Back to the phone's home screen")]
        public Button BackButton;
        [Tooltip("The masked area the list scrolls inside. Needs a RectMask2D so rows outside it are hidden and can't be clicked")]
        public RectTransform Viewport;
        [Tooltip("Holds the rows and moves up and down to scroll. Anchored to the top of the Viewport")]
        public RectTransform Content;
        [Tooltip("One row, laid out with children named Picture, Name, Price, Blurb and Button_Buy. It is copied for each entry and hidden itself")]
        public RectTransform RowTemplate;
        [Tooltip("Height of a row plus the gap under it")]
        [Min(1.0f)] public float RowSpacing = 70.0f;
        [Tooltip("Entries side by side in each row. 1 is a plain list, more makes a grid, filled left to right then down")]
        [Min(1)] public int Columns = 1;
        [Tooltip("Width of an entry plus the gap beside it, when there's more than one column. The columns are centred on the template's spot")]
        [Min(1.0f)] public float ColumnSpacing = 140.0f;
        public Button ScrollUpButton;
        public Button ScrollDownButton;

        [NonSerialized] public float Scroll;
        [NonSerialized] public readonly List<float> Stops = new List<float>(); // where each row or heading starts
        [NonSerialized] public int Count;
        [NonSerialized] public int Column;   // entries in the row being filled
        [NonSerialized] public float Top;    // how far down the row being filled starts
        [NonSerialized] public float Height; // how tall the whole list is
        [NonSerialized] public readonly List<RectTransform> Built = new List<RectTransform>();
    }

    /// <summary>
    /// The phone's apps. Goes next to the phone's ComputerTerminal, which does the sitting down, cursor and clicking, just
    /// like the computer. Home screen -> Shopping, a scrolling grid of Items, or Home Improvement, a list of one time upgrades.
    /// Buying an item takes the money straight away and it turns up at the Delivery Point after Delivery Delay seconds.
    /// Buying an improvement takes the money and applies it straight away. Lists scroll with the mouse wheel or Up and Down.
    /// </summary>
    public class StoreApp : MonoBehaviour, IControllerScreen
    {
        [Tooltip("The phone's terminal. Found on this object if left empty")]
        public ComputerTerminal Terminal;

        [Header("Home Screen")]
        public GameObject HomePanel;
        [Tooltip("Opens the shop")]
        public Button ShopButton;
        [Tooltip("Opens home improvement")]
        public Button ImprovementButton;
        [Tooltip("Optional. Shows how much money the player has, on every screen")]
        public TMP_Text MoneyText;
        public string MoneyFormat = "${0:0}";
        [Tooltip("Shown in place of a picture when an entry has none")]
        public Sprite PlaceholderPicture;
        public string PriceFormat = "${0:0}";

        [Tooltip("Optional. Shown on the home screen while there's a home improvement the player has the money to buy")]
        public GameObject ImprovementBadge;

        [Header("Shop Screen")]
        public GameObject ShopPanel;
        [Tooltip("Shop screen button back to the home screen")]
        public Button BackButton;
        public RectTransform Viewport;
        public RectTransform Content;
        public RectTransform RowTemplate;
        [Tooltip("Height of a row of tiles plus the gap under it. Scrolling moves one row at a time")]
        [Min(1.0f)] public float RowSpacing = 90.0f;
        [Tooltip("Tiles side by side in each row")]
        [Min(1)] public int Columns = 3;
        [Tooltip("Width of a tile plus the gap beside it")]
        [Min(1.0f)] public float ColumnSpacing = 138.0f;
        public Button ScrollUpButton;
        public Button ScrollDownButton;

        [Tooltip("Optional. A heading, laid out with a text on it or on a child named Title. It is copied for each of the Headers " +
                 "and hidden itself. Put it at the top of the list, where the first heading should go")]
        public RectTransform HeaderTemplate;
        [Tooltip("Height of a heading plus the gap under it")]
        [Min(0.0f)] public float HeaderSpacing = 28.0f;

        [Header("Items")]
        public List<StoreItem> Items = new List<StoreItem>();
        [Tooltip("Headings that split the shop into categories. Each goes above the item it names and starts a new row")]
        public List<StoreHeader> Headers = new List<StoreHeader>();

        [Header("Delivery")]
        [Tooltip("Where bought items appear")]
        public Transform DeliveryPoint;
        [Tooltip("Seconds between the last order and the delivery turning up. Every order restarts the countdown, and everything ordered arrives together")]
        [Min(0.0f)] public float DeliveryDelay = 5.0f;
        [Tooltip("Things in one delivery are stacked this far apart upwards, so they don't appear inside each other. Crates go at the bottom")]
        [Min(0.0f)] public float StackHeight = 0.7f;
        [Tooltip("How far each delivered thing can be nudged sideways at random, in metres, so they don't land perfectly on top of each other")]
        [Min(0.0f)] public float DeliveryPositionJitter = 0.1f;
        [Tooltip("How far each delivered thing can be turned at random, in degrees either way")]
        [Range(0.0f, 180.0f)] public float DeliveryRotationJitter = 20.0f;

        [Header("Home Improvement")]
        public StoreListScreen ImprovementScreen = new StoreListScreen();
        public List<HomeImprovement> Improvements = new List<HomeImprovement>();
        [Tooltip("What an owned improvement's button says")]
        public string OwnedText = "Owned";
        [Tooltip("Names of the improvements bought so far. Kept in the save file")]
        public List<string> OwnedImprovements = new List<string>();

        [Header("Messages")]
        [Tooltip("Seconds a message like 'Bought Apple' stays up before it goes away")]
        [Min(0.5f)] public float MessageTime = 2.5f;

        [Header("Sounds")]
        [Tooltip("Played on the phone when something is bought")]
        public SoundEvent BuySound = new SoundEvent();
        [Tooltip("Played on the phone when the player can't afford something")]
        public SoundEvent CantAffordSound = new SoundEvent();
        [Tooltip("Played at the Delivery Sound Point when something arrives")]
        public SoundEvent DeliverySound = new SoundEvent();
        [Tooltip("Where the Delivery Sound comes from, like the front door. Uses the Delivery Point if left empty")]
        public Transform DeliverySoundPoint;
        [Tooltip("Played on the phone when a home improvement is bought. Falls back to Buy Sound if empty")]
        public SoundEvent ImprovementSound = new SoundEvent();

        [Serializable]
        private class StoreSaveData
        {
            public List<string> OwnedImprovements = new List<string>();
            // paid for but not delivered yet when the game was saved. they arrive soon after it loads
            public List<string> PendingDeliveries = new List<string>();
        }

        private readonly List<string> _pending = new List<string>();

        private StoreListScreen _shop;

        // every row's buy button, so each can be disabled while it can't be bought. Improvement is null for shop items
        private readonly List<(Button Button, float Price, HomeImprovement Improvement)> _buyButtons = new List<(Button, float, HomeImprovement)>();
        private readonly List<StoreItem> _batch = new List<StoreItem>(); // ordered, arriving together when the timer runs out
        private float _deliveryTimer;
        private float _messageTimer;

        private void Awake()
        {
            if (Terminal == null) Terminal = GetComponent<ComputerTerminal>();
            // getting up goes back to the home screen, so the next visit starts there and every app gets seen
            if (Terminal != null) Terminal.OnExited += OpenHome;

            // the shop's settings were here before home improvement existed, so they're wrapped up to work the same way
            _shop = new StoreListScreen
            {
                Panel = ShopPanel, BackButton = BackButton, Viewport = Viewport, Content = Content, RowTemplate = RowTemplate,
                RowSpacing = RowSpacing, Columns = Columns, ColumnSpacing = ColumnSpacing, ScrollUpButton = ScrollUpButton, ScrollDownButton = ScrollDownButton,
            };

            if (ShopButton != null) ShopButton.onClick.AddListener(() => Open(_shop));
            if (ImprovementButton != null) ImprovementButton.onClick.AddListener(() => Open(ImprovementScreen));

            foreach (StoreListScreen screen in Screens())
            {
                StoreListScreen list = screen;
                if (list.BackButton != null) list.BackButton.onClick.AddListener(OpenHome);
                if (list.ScrollUpButton != null) list.ScrollUpButton.onClick.AddListener(() => ScrollBy(list, -1));
                if (list.ScrollDownButton != null) list.ScrollDownButton.onClick.AddListener(() => ScrollBy(list, 1));
            }

            BuildShopRows();
            Load();
            BuildImprovementRows();

            // every upgrade's objects are set by whether it's owned, whatever they were left as in the scene: ones not
            // bought yet are put back to how the house starts, then owned ones go back in place (after, so they win
            // if two upgrades share an object)
            foreach (HomeImprovement improvement in Improvements)
            {
                if (!IsOwned(improvement)) Unapply(improvement);
            }

            foreach (HomeImprovement improvement in Improvements)
            {
                if (IsOwned(improvement)) Apply(improvement);
            }

            OpenHome();
        }

        private IEnumerable<StoreListScreen> Screens()
        {
            yield return _shop;
            yield return ImprovementScreen;
        }

        // -------------------------------------
        // Screens

        public void OpenHome()
        {
            if (HomePanel != null) HomePanel.SetActive(true);
            foreach (StoreListScreen screen in Screens()) SetPanel(screen, false);
            Message("");
        }

        public void OpenShop() => Open(_shop);
        public void OpenImprovements() => Open(ImprovementScreen);

        private void Open(StoreListScreen screen)
        {
            if (HomePanel != null) HomePanel.SetActive(false);
            foreach (StoreListScreen other in Screens()) SetPanel(other, other == screen);
            screen.Scroll = 0.0f;
            ApplyScroll(screen);
            Message("");
        }

        private static void SetPanel(StoreListScreen screen, bool on)
        {
            if (screen != null && screen.Panel != null) screen.Panel.SetActive(on);
        }

        private void Update()
        {
            if (_batch.Count > 0)
            {
                _deliveryTimer -= Time.deltaTime;
                if (_deliveryTimer <= 0.0f) DeliverBatch();
            }

            if (_messageTimer > 0.0f)
            {
                _messageTimer -= Time.deltaTime;
                if (_messageTimer <= 0.0f) Message("");
            }

            if (MoneyText != null)
            {
                PlayerStats stats = GetStats();
                MoneyText.text = stats != null ? PlayerStats.WholeDollars(stats.Money, MoneyFormat) : "";
            }

            UpdateImprovementBadge();
            UpdateBuyButtons();

            // the wheel or right stick scrolls the open list a row at a time, while the player is using the phone
            if (Terminal == null || Terminal.User == null || PauseMenu.IsPaused) return;

            float wheel = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0.0f;
            if (Mathf.Abs(wheel) < 0.01f) wheel = StickScroll();
            if (Mathf.Abs(wheel) < 0.01f) return;

            foreach (StoreListScreen screen in Screens())
            {
                if (screen.Panel != null && screen.Panel.activeInHierarchy) ScrollBy(screen, wheel > 0.0f ? -1 : 1);
            }
        }

        // a buy button can only be pressed with the money for it, and never again once an improvement is owned
        private void UpdateBuyButtons()
        {
            PlayerStats stats = GetStats();
            if (stats == null) return;

            foreach ((Button button, float price, HomeImprovement improvement) in _buyButtons)
            {
                if (button != null) button.interactable = stats.Money >= price && !IsOwned(improvement);
            }
        }

        private float _nextStickScroll;

        // one step as the right stick is pushed up or down, repeating while it's held
        private float StickScroll()
        {
            float push = Gamepad.current != null ? Gamepad.current.rightStick.ReadValue().y : 0.0f;
            if (Mathf.Abs(push) < 0.5f)
            {
                _nextStickScroll = 0.0f;
                return 0.0f;
            }

            if (Time.unscaledTime < _nextStickScroll) return 0.0f;
            _nextStickScroll = Time.unscaledTime + 0.18f;
            return Mathf.Sign(push);
        }

        public bool GoBack()
        {
            foreach (StoreListScreen screen in Screens())
            {
                if (screen.Panel == null || !screen.Panel.activeSelf) continue;
                OpenHome();
                return true;
            }
            return false;
        }

        // the lists scroll to follow the controller, so it has no use for the arrows
        public bool Skips(Selectable item)
        {
            foreach (StoreListScreen screen in Screens())
            {
                if (item == screen.ScrollUpButton || item == screen.ScrollDownButton) return true;
            }
            return false;
        }

        // with nothing left to pick that way, like a list of things too dear to buy, still move down it for a look
        public void Nudge(int direction)
        {
            foreach (StoreListScreen screen in Screens())
            {
                if (screen.Panel != null && screen.Panel.activeInHierarchy) ScrollBy(screen, direction);
            }
        }

        // the controller moved to a row that's scrolled out of sight: bring it into view
        public void ScrollTo(RectTransform item)
        {
            foreach (StoreListScreen screen in Screens())
            {
                if (screen.Content == null || screen.Viewport == null || !item.IsChildOf(screen.Content)) continue;

                Bounds seen = RectTransformUtility.CalculateRelativeRectTransformBounds(screen.Viewport, item);
                Rect view = screen.Viewport.rect;
                if (seen.max.y > view.yMax) screen.Scroll -= seen.max.y - view.yMax;
                else if (seen.min.y < view.yMin) screen.Scroll += view.yMin - seen.min.y;
                else return;

                screen.Scroll = Mathf.Clamp(screen.Scroll, 0.0f, MaxScroll(screen));
                ApplyScroll(screen);
            }
        }

        private void UpdateImprovementBadge()
        {
            if (ImprovementBadge == null) return;

            bool show = CanAffordImprovement();
            if (ImprovementBadge.activeSelf != show) ImprovementBadge.SetActive(show);
        }

        /// <summary>True while there's a home improvement not owned yet that the player has the money for.</summary>
        public bool CanAffordImprovement()
        {
            PlayerStats stats = GetStats();
            if (stats == null) return false;

            foreach (HomeImprovement improvement in Improvements)
            {
                if (improvement != null && !IsOwned(improvement) && stats.Money >= improvement.Price) return true;
            }
            return false;
        }

        // -------------------------------------
        // Lists

        private void BuildShopRows()
        {
            ClearRows(_shop);
            if (HeaderTemplate != null) HeaderTemplate.gameObject.SetActive(false);

            List<StoreHeader> unused = new List<StoreHeader>(Headers);
            for (int i = 0; i < Items.Count; i++)
            {
                StoreItem item = Items[i];
                int index = i;

                foreach (StoreHeader header in Headers)
                {
                    if (header == null || header.FirstItem != item.Name || !unused.Contains(header)) continue;
                    AddHeader(_shop, header.Title);
                    unused.Remove(header);
                }

                RectTransform row = AddRow(_shop, item.Name, item.Price, item.Blurb, item.Picture, () => Buy(index));
                Button button = row != null ? BuyButton(row) : null;
                if (button != null) _buyButtons.Add((button, item.Price, null));
            }

            foreach (StoreHeader header in unused)
            {
                if (header != null) Debug.LogWarning("StoreApp: the heading '" + header.Title + "' is for '" + header.FirstItem + "', but no item has that Name, so it isn't shown.", this);
            }
            FinishRows(_shop);
        }

        // a heading across the whole list. it starts a new row, and the items after it go underneath
        private void AddHeader(StoreListScreen screen, string title)
        {
            if (HeaderTemplate == null || screen.Content == null)
            {
                Debug.LogWarning("StoreApp: there are Headers but no Header Template, so they aren't shown.", this);
                return;
            }

            NewLine(screen);
            screen.Stops.Add(screen.Top);

            RectTransform header = Instantiate(HeaderTemplate, screen.Content);
            header.name = "Header " + title;
            header.gameObject.SetActive(true);
            header.anchoredPosition = HeaderTemplate.anchoredPosition - new Vector2(0.0f, screen.Top);

            Transform titleObject = header.Find("Title");
            TMP_Text label = titleObject != null ? titleObject.GetComponent<TMP_Text>() : header.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = title;

            screen.Built.Add(header);
            screen.Top += HeaderSpacing;
            screen.Height = screen.Top;
        }

        // drops to a fresh row if the current one has anything in it
        private static void NewLine(StoreListScreen screen)
        {
            if (screen.Column == 0) return;
            screen.Column = 0;
            screen.Top += screen.RowSpacing;
        }

        private void BuildImprovementRows()
        {
            ClearRows(ImprovementScreen);
            for (int i = 0; i < Improvements.Count; i++)
            {
                HomeImprovement improvement = Improvements[i];
                int index = i;
                RectTransform row = AddRow(ImprovementScreen, improvement.Name, improvement.Price, improvement.Blurb, improvement.Picture, () => BuyImprovement(index));
                if (row == null) continue;

                ShowOwned(row, IsOwned(improvement));
                Button button = BuyButton(row);
                if (button != null) _buyButtons.Add((button, improvement.Price, improvement));
            }
            FinishRows(ImprovementScreen);
        }

        private static void ClearRows(StoreListScreen screen)
        {
            foreach (RectTransform row in screen.Built)
            {
                if (row != null) Destroy(row.gameObject);
            }
            screen.Built.Clear();
            screen.Stops.Clear();
            screen.Count = 0;
            screen.Column = 0;
            screen.Top = 0.0f;
            screen.Height = 0.0f;
            if (screen.RowTemplate != null) screen.RowTemplate.gameObject.SetActive(false);
        }

        private RectTransform AddRow(StoreListScreen screen, string name, float price, string blurb, Sprite picture, UnityAction buy)
        {
            if (screen.RowTemplate == null || screen.Content == null) return null;

            RectTransform template = screen.RowTemplate;
            RectTransform row = Instantiate(template, screen.Content);
            row.name = "Row " + name;
            row.gameObject.SetActive(true);

            // left to right, then down to the next row. the columns are centred on where the template sits
            int columns = Mathf.Max(1, screen.Columns);
            if (screen.Column >= columns) NewLine(screen);
            float x = template.anchoredPosition.x + (screen.Column - (columns - 1) * 0.5f) * screen.ColumnSpacing;
            row.anchoredPosition = new Vector2(x, template.anchoredPosition.y - screen.Top);

            // the first row under a heading scrolls with it, so it doesn't get a stop of its own
            bool underHeader = screen.Stops.Count > 0 && Mathf.Approximately(screen.Top - screen.Stops[screen.Stops.Count - 1], HeaderSpacing);
            if (screen.Column == 0 && !underHeader) screen.Stops.Add(screen.Top);

            SetText(row, "Name", name);
            SetText(row, "Price", PlayerStats.WholeDollars(price, PriceFormat));
            SetText(row, "Blurb", blurb);

            Transform pictureObject = row.Find("Picture");
            Image image = pictureObject != null ? pictureObject.GetComponent<Image>() : null;
            if (image != null) image.sprite = picture != null ? picture : PlaceholderPicture;

            Button button = BuyButton(row);
            if (button != null)
            {
                button.onClick.AddListener(buy);
                // the terminal gives every button the press squash when it wakes, which may be before these rows exist
                if (button.GetComponent<PressScale>() == null) button.gameObject.AddComponent<PressScale>();
            }

            screen.Built.Add(row);
            screen.Count++;
            screen.Column++;
            screen.Height = screen.Top + screen.RowSpacing;
            return row;
        }

        private static void FinishRows(StoreListScreen screen)
        {
            if (screen.Content != null) screen.Content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, screen.Height);
            ApplyScroll(screen);
        }

        private static Button BuyButton(Transform row)
        {
            Transform buy = row.Find("Button_Buy");
            return buy != null ? buy.GetComponent<Button>() : null;
        }

        private static void SetText(Transform row, string child, string text)
        {
            Transform target = row.Find(child);
            TMP_Text label = target != null ? target.GetComponent<TMP_Text>() : null;
            if (label != null) label.text = text;
        }

        private static float MaxScroll(StoreListScreen screen)
        {
            if (screen.Viewport == null) return 0.0f;
            return Mathf.Max(0.0f, screen.Height - screen.Viewport.rect.height);
        }

        // moves to the next row or heading, so the list always comes to rest with one at the top
        private static void ScrollBy(StoreListScreen screen, int direction)
        {
            float target = direction > 0 ? MaxScroll(screen) : 0.0f;
            foreach (float stop in screen.Stops)
            {
                if (direction > 0 && stop > screen.Scroll + 0.5f) { target = stop; break; }
                if (direction < 0 && stop < screen.Scroll - 0.5f) target = stop;
            }
            screen.Scroll = Mathf.Clamp(target, 0.0f, MaxScroll(screen));
            ApplyScroll(screen);
        }

        private static void ApplyScroll(StoreListScreen screen)
        {
            if (screen.Content != null) screen.Content.anchoredPosition = new Vector2(screen.Content.anchoredPosition.x, screen.Scroll);
            if (screen.ScrollUpButton != null) screen.ScrollUpButton.interactable = screen.Scroll > 0.0f;
            if (screen.ScrollDownButton != null) screen.ScrollDownButton.interactable = screen.Scroll < MaxScroll(screen) - 0.01f;
        }

        // -------------------------------------
        // Buying items

        public void Buy(int index)
        {
            if (index < 0 || index >= Items.Count) return;

            StoreItem item = Items[index];
            if (!Pay(item.Name, item.Price, BuySound)) return;

            Message("Ordered " + item.Name + ". It'll arrive in " + DeliveryDelay.ToString("0") + " seconds.");
            _pending.Add(item.Name);
            Save();
            QueueDelivery(item);
        }

        // takes the money, or says it can't be afforded
        private bool Pay(string name, float price, SoundEvent sound)
        {
            PlayerStats stats = GetStats();
            if (stats == null) return false;

            // the money has to be there up front: buying never puts the player in debt
            if (stats.Money < price)
            {
                PlaytestLog.Blocked("Couldn't afford " + name);
                Message("You can't afford " + name + ".");
                PlaySound(CantAffordSound, "Cant Afford Sound");
                return false;
            }

            PlaytestLog.Snapshot unpaid = PlaytestLog.Now();
            stats.AddMoney(-price);
            PlaytestLog.Event("BOUGHT " + name + " for $" + price.ToString("0"), unpaid);
            PlaytestLog.First("purchase");
            PlaySound(sound, sound == ImprovementSound ? "Improvement Sound" : "Buy Sound");
            return true;
        }

        // adds an order to the next delivery and restarts the countdown, so things ordered close together arrive together
        private void QueueDelivery(StoreItem item)
        {
            _batch.Add(item);
            _deliveryTimer = DeliveryDelay;
        }

        private void DeliverBatch()
        {
            List<StoreItem> batch = new List<StoreItem>(_batch);
            _batch.Clear();

            if (DeliveryPoint == null)
            {
                Debug.LogError("StoreApp: there's no Delivery Point, so the order can't be delivered.", this);
                return;
            }

            // crates first, so they stack at the bottom and everything else lands on top. otherwise in the order bought
            List<StoreItem> ordered = new List<StoreItem>();
            foreach (StoreItem item in batch) if (IsCrate(item)) ordered.Add(item);
            foreach (StoreItem item in batch) if (!IsCrate(item)) ordered.Add(item);

            int slot = 0;
            foreach (StoreItem item in ordered)
            {
                _pending.Remove(item.Name);

                if (item.Prefab == null)
                {
                    Debug.LogError("StoreApp: " + item.Name + " can't be delivered, it has no Prefab.", this);
                    continue;
                }

                // stacked upwards so nothing appears inside anything else, nudged and turned a little so they don't line up perfectly
                Vector2 nudge = UnityEngine.Random.insideUnitCircle * DeliveryPositionJitter;
                Vector3 position = DeliveryPoint.position + Vector3.up * (StackHeight * slot)
                                 + DeliveryPoint.right * nudge.x + DeliveryPoint.forward * nudge.y;
                Quaternion rotation = Quaternion.AngleAxis(UnityEngine.Random.Range(-DeliveryRotationJitter, DeliveryRotationJitter), Vector3.up) * DeliveryPoint.rotation;

                GameObject delivered = Instantiate(item.Prefab, position, rotation);
                Fill(delivered, item);
                slot++;
            }

            Save();
            Vector3 soundAt = DeliverySoundPoint != null ? DeliverySoundPoint.position : DeliveryPoint.position;
            if (slot > 0) SoundManager.PlayAt(DeliverySound, soundAt, SoundGroup.Items, this, "Delivery Sound");
        }

        private static bool IsCrate(StoreItem item) => item.Prefab != null && item.Prefab.GetComponent<Crate>() != null;

        // a crate arrives with its contents already inside
        private void Fill(GameObject delivered, StoreItem item)
        {
            if (item.ContentsPrefab == null || item.ContentsCount <= 0) return;

            Crate crate = delivered.GetComponent<Crate>();
            if (crate == null)
            {
                Debug.LogError("StoreApp: " + item.Name + " has contents but its Prefab isn't a crate.", this);
                return;
            }

            for (int i = 0; i < item.ContentsCount; i++)
            {
                GameObject made = Instantiate(item.ContentsPrefab, delivered.transform.position + Vector3.up * 0.5f, Quaternion.identity);
                Item thing = made.GetComponent<Item>();
                if (thing == null || !crate.Store(thing))
                {
                    Destroy(made);
                    break;
                }
            }
        }

        // -------------------------------------
        // Home improvement

        public bool IsOwned(HomeImprovement improvement) => improvement != null && OwnedImprovements.Contains(improvement.Name);

        public void BuyImprovement(int index)
        {
            if (index < 0 || index >= Improvements.Count) return;

            HomeImprovement improvement = Improvements[index];
            if (IsOwned(improvement))
            {
                Message("You already have " + improvement.Name + ".");
                return;
            }

            SoundEvent sound = ImprovementSound != null && ImprovementSound.IsSet ? ImprovementSound : BuySound;
            if (!Pay(improvement.Name, improvement.Price, sound)) return;

            OwnedImprovements.Add(improvement.Name);
            Apply(improvement);
            Save();

            if (index < ImprovementScreen.Built.Count) ShowOwned(ImprovementScreen.Built[index], true);
            Message("Bought " + improvement.Name + ".");
        }

        private void Apply(HomeImprovement improvement)
        {
            foreach (GameObject thing in improvement.Enable)
            {
                if (thing != null) thing.SetActive(true);
            }

            foreach (GameObject thing in improvement.Disable)
            {
                if (thing != null) thing.SetActive(false);
            }

            improvement.OnBought?.Invoke();
        }

        // the house as it is before the upgrade is bought: its Enable objects off, its Disable objects on
        private static void Unapply(HomeImprovement improvement)
        {
            foreach (GameObject thing in improvement.Enable)
            {
                if (thing != null) thing.SetActive(false);
            }

            foreach (GameObject thing in improvement.Disable)
            {
                if (thing != null) thing.SetActive(true);
            }
        }

        // an owned improvement's button says so and can't be pressed again
        private void ShowOwned(RectTransform row, bool owned)
        {
            Button button = BuyButton(row);
            if (button == null || !owned) return;

            button.interactable = false;
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = OwnedText;
        }

        // -------------------------------------
        // Saving

        private const string SaveKey = "store";

        public void Save() => SaveGame.RequestSave();

        private StoreSaveData Capture() => new StoreSaveData
        {
            OwnedImprovements = new List<string>(OwnedImprovements),
            PendingDeliveries = new List<string>(_pending),
        };

        private void Load()
        {
            SaveGame.Register(SaveKey, Capture);

            StoreSaveData data = SaveGame.Read<StoreSaveData>(SaveKey);
            if (data == null) return;
            if (data.OwnedImprovements != null) OwnedImprovements = data.OwnedImprovements;

            // anything still on its way when the game was saved is sent again
            if (data.PendingDeliveries == null) return;
            foreach (string name in data.PendingDeliveries)
            {
                StoreItem item = Items.Find(i => i != null && i.Name == name);
                if (item == null) continue;
                _pending.Add(name);
                QueueDelivery(item);
            }
        }

        private void OnDestroy()
        {
            SaveGame.Unregister(SaveKey, Capture);
            if (Terminal != null) Terminal.OnExited -= OpenHome;
        }

        // -------------------------------------

        private void Message(string message)
        {
            if (Terminal != null) Terminal.ShowMessage(message);
            _messageTimer = string.IsNullOrEmpty(message) ? 0.0f : MessageTime;
        }

        private void PlaySound(SoundEvent sound, string label)
        {
            if (Terminal != null) Terminal.PlaySound(sound, label);
        }

        private PlayerStats GetStats()
        {
            if (Terminal != null && Terminal.User != null) return Terminal.User.GetComponent<PlayerStats>();
            return FindFirstObjectByType<PlayerStats>();
        }
    }
}
