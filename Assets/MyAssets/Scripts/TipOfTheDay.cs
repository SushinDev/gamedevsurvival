using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// A new game starts with the player holding the First Note, a letter saying what they're there to do. Every morning
    /// after, a note with a tip on it turns up by the door. The tip goes by the day: the second day gets the first tip in the
    /// list, the next morning the second, and so on, so the order of the list is the order they're read in. Drag the tips up
    /// and down in the list to reorder them. With no First Note, the tips start on the first day. Put it on the Master, next
    /// to the DayCycle.
    /// Overnight every tip note is tidied away, and in the morning one note for each tip given so far is laid out on the
    /// Shelf (each tip once, from the last day it was given), with today's new one by the door.
    /// </summary>
    public class TipOfTheDay : MonoBehaviour
    {
        [Tooltip("The note that's left, like the Bill. Its first TextMeshPro gets the tip. Needs a TipNote")]
        public GameObject TipPrefab;
        [Tooltip("Where the note appears. Put it just inside the door")]
        public Transform SpawnPoint;
        [Tooltip("The days. Found on this object, or in the scene, if left empty")]
        public DayCycle Days;
        [Tooltip("Optional. Where the old tips are laid out each morning")]
        public TipShelf Shelf;
        [Tooltip("The word banks a tip's *Noun*, *Person* and so on are picked from, the same as reviews. Taken from the computer's Game Dev App if left empty")]
        public ReviewDatabase WordBanks;

        [Header("First note")]
        [Tooltip("The first day's note, in place of a tip. Word bank tokens are picked once for each new game and kept in the save")]
        [TextArea(8, 20)] public string FirstNote =
            "Hey you,\n\nSo you got your own place! You're <b>renting</b>, so <b>rent is due every day</b>.\n\n" +
            "Want that to stop? <b>Buy the apartment</b>. The piggy bank by your bed keeps track of the price, and any rent " +
            "you miss gets added to it.\n\nTo get the money, <b>make games</b> on your computer.\n\n" +
            "I believe in you. Mostly.\n\nYour *person*, *Name*";
        [Tooltip("The first note's name, shown when it's looked at")]
        public string FirstNoteName = "Letter";
        [Tooltip("A new game starts with the first note in the player's hand. Off, it's left by the door like a tip")]
        public bool HoldFirstNote = true;

        [Header("Tips")]
        [Tooltip("In the order they're given, one a morning. Drag the handles on the left to reorder. Word bank tokens like *Noun*, *a Person* or *Name 2* are " +
                 "filled in the same way as reviews, and the same day's tip always gets the same words. ** is a real star")]
        [TextArea(2, 5)] public List<string> Tips = new List<string>();
        [Tooltip("After the last tip, start again from the first. Off, the notes stop once every tip has been given")]
        public bool StartOverWhenDone = true;
        [Tooltip("The note's text. {tip} is the tip, {number} is which tip it is, {day} is today's day number")]
        [TextArea(3, 8)] public string Format = "<b>TIP OF THE DAY</b>\n<size=70%>Day {day}</size>\n\n{tip}";
        [Tooltip("The note's name, shown when it's looked at. {day} is the day it was left, {number} is which tip it is")]
        public string NoteName = "Tip #{day}";

        [Header("Sounds")]
        [Tooltip("Played where the note appears")]
        public SoundEvent DropSound = new SoundEvent();

        [System.Serializable]
        private class SaveData
        {
            public string FirstNote;
        }

        private const string SaveKey = "firstNote";

        // the first note with its tokens filled in, so it's signed by the same person every time it's laid out
        private string _firstNote;

        private bool HasFirstNote => !string.IsNullOrWhiteSpace(FirstNote);

        private void Awake()
        {
            SaveGame.Register(SaveKey, Capture);
            SaveData data = SaveGame.Read<SaveData>(SaveKey);
            if (data != null) _firstNote = data.FirstNote;
        }

        private SaveData Capture() => new SaveData { FirstNote = _firstNote };

        private void Start()
        {
            if (Days == null) Days = GetComponent<DayCycle>();
            if (Days == null) Days = FindFirstObjectByType<DayCycle>();

            if (Days == null)
            {
                Debug.LogWarning("TipOfTheDay: no DayCycle found, so there are no mornings to leave tips on.", this);
                return;
            }

            Days.OnNewDay += StartDay;

            // a brand new game has no morning to start it, so the first day's note is left as it begins
            if (Days.IsContinuing) return;
            if (HasFirstNote && HoldFirstNote) StartCoroutine(HandOverFirstNote());
            else LeaveTip(Days.DaysPassed);
        }

        // a frame later, once the player's hand is set up
        private System.Collections.IEnumerator HandOverFirstNote()
        {
            yield return null;

            PlayerInteraction player = FindFirstObjectByType<PlayerInteraction>();
            if (player == null)
            {
                LeaveTip(Days.DaysPassed);
                yield break;
            }

            GameObject note = MakeNote(Days.DaysPassed, player.transform.position + Vector3.up, player.transform.rotation);
            if (note != null && note.TryGetComponent(out Item item)) player.GiveItem(item);
            SaveGame.RequestSave();
        }

        private void OnDestroy()
        {
            SaveGame.Unregister(SaveKey, Capture);
            if (Days != null) Days.OnNewDay -= StartDay;
        }

        /// <summary>
        /// The tip for a day, by days passed: the first day of a new game (0 days passed) gets the First Note, the next the
        /// first tip. Empty if there's none.
        /// </summary>
        public string TipFor(int daysPassed)
        {
            if (daysPassed < 0) return "";
            if (HasFirstNote && daysPassed == 0) return FirstNote;
            if (Tips.Count == 0) return "";

            int index = HasFirstNote ? daysPassed - 1 : daysPassed;
            if (index >= Tips.Count)
            {
                if (!StartOverWhenDone) return "";
                index %= Tips.Count;
            }

            return Tips[index];
        }

        /// <summary>
        /// Leaves a one off letter where the tips go, on the same paper, with its word bank tokens filled in. It stays until
        /// the player gets rid of it. False if there's no Tip Prefab or Spawn Point.
        /// </summary>
        public bool LeaveLetter(string letter, string letterName)
        {
            if (TipPrefab == null || SpawnPoint == null) return false;

            // a little above the spot, so it doesn't appear inside the morning's tip
            GameObject note = Instantiate(TipPrefab, SpawnPoint.position + Vector3.up * 0.15f, SpawnPoint.rotation);
            note.name = TipPrefab.name;

            TMP_Text text = note.GetComponentInChildren<TMP_Text>(true);
            if (text != null) text.text = FillFirstNote(letter);

            TipNote tipNote = note.GetComponent<TipNote>();
            if (tipNote != null) tipNote.Set(Days != null ? Days.DaysPassed + 1 : 1, letterName, true);
            return true;
        }

        // the player has slept: yesterday's notes are tidied away, the old tips go on the shelf and today's is left
        private void StartDay(int daysPassed)
        {
            ClearNotes();
            LayOutOldTips(daysPassed);
            LeaveTip(daysPassed);
            SaveGame.RequestSave();
        }

        private void LeaveTip(int daysPassed)
        {
            if (string.IsNullOrWhiteSpace(TipFor(daysPassed))) return;

            if (SpawnPoint == null)
            {
                Debug.LogWarning("TipOfTheDay: no Spawn Point set, so the tip can't be left.", this);
                return;
            }

            if (MakeNote(daysPassed, SpawnPoint.position, SpawnPoint.rotation) == null) return;
            SoundManager.PlayAt(DropSound, SpawnPoint.position, SoundGroup.Items, this, "Tip Drop Sound");
        }

        // one note for each tip given before today, from the last day it was given, oldest first
        private void LayOutOldTips(int daysPassed)
        {
            if (Shelf == null || (Tips.Count == 0 && !HasFirstNote)) return;

            // when the tips start over, only the last round of days: earlier days' tips have come round again since
            int firstDay = StartOverWhenDone ? Mathf.Max(0, daysPassed - Tips.Count) : 0;
            List<Item> notes = new List<Item>();
            for (int day = firstDay; day < daysPassed; day++)
            {
                GameObject note = MakeNote(day, Shelf.transform.position, Quaternion.identity);
                if (note != null) notes.Add(note.GetComponent<Item>());
            }

            Shelf.LayOut(notes);
        }

        // a note with a day's tip on it, named for the day. Null if that day has no tip
        private GameObject MakeNote(int daysPassed, Vector3 position, Quaternion rotation)
        {
            string tip = TipFor(daysPassed);
            if (string.IsNullOrWhiteSpace(tip)) return null;
            bool first = HasFirstNote && daysPassed == 0;
            if (!first) tip = FillWords(tip, daysPassed);
            else
            {
                if (string.IsNullOrEmpty(_firstNote))
                {
                    _firstNote = FillFirstNote(tip);
                    SaveGame.RequestSave();
                }
                tip = _firstNote;
            }

            if (TipPrefab == null)
            {
                Debug.LogWarning("TipOfTheDay: no Tip Prefab set, so the tip can't be left.", this);
                return null;
            }

            GameObject note = Instantiate(TipPrefab, position, rotation);
            note.name = TipPrefab.name;

            int number = Mathf.Max(0, daysPassed - (HasFirstNote ? 1 : 0)) % Mathf.Max(1, Tips.Count) + 1;
            string day = (daysPassed + 1).ToString();
            TMP_Text text = note.GetComponentInChildren<TMP_Text>(true);
            if (text != null)
            {
                // the first note is a letter, so it goes on without the tip's heading
                text.text = first ? tip : Format
                    .Replace("{tip}", tip)
                    .Replace("{number}", number.ToString())
                    .Replace("{day}", day);
            }

            string noteName = first ? FirstNoteName : NoteName.Replace("{day}", day).Replace("{number}", number.ToString());
            TipNote tipNote = note.GetComponent<TipNote>();
            if (tipNote != null) tipNote.Set(daysPassed + 1, noteName);
            else if (note.TryGetComponent(out Item item)) item.ItemName = noteName;

            return note;
        }

        // the first note's tokens aren't seeded by the day, so each new game can be signed by someone else
        private string FillFirstNote(string note)
        {
            if (note.IndexOf('*') < 0 || !FindWordBanks()) return note;
            // some words are kept with their article, like "a dad", which would read "Your a dad"
            return WordBanks.Write(note, (key, capital) => "[" + key + "]").Replace("Your a ", "Your ").Replace("Your an ", "Your ");
        }

        private bool FindWordBanks()
        {
            if (WordBanks == null)
            {
                GameDevApp app = FindFirstObjectByType<GameDevApp>(FindObjectsInactive.Include);
                if (app != null) WordBanks = app.Reviews;
            }

            if (WordBanks != null) return true;
            Debug.LogWarning("TipOfTheDay: no Word Banks set and no Game Dev App to take them from, so tokens in tips can't be filled in.", this);
            return false;
        }

        // fills in the tip's word bank tokens. The picks are seeded by the day, so a tip laid out on the shelf again the next
        // morning reads the same as when it was left. Tokens about the player's game (*Game Noun* and so on) have no game to
        // come from, so they're left in brackets
        private string FillWords(string tip, int daysPassed)
        {
            if (tip.IndexOf('*') < 0 || !FindWordBanks()) return tip;

            Random.State before = Random.state;
            Random.InitState(unchecked(daysPassed * 7919 + 17));
            try
            {
                return WordBanks.Write(tip, (key, capital) => "[" + key + "]");
            }
            finally
            {
                Random.state = before;
            }
        }

        // every tip note in the world goes: lying about, in a crate or in the player's hand
        private static void ClearNotes()
        {
            PlayerInteraction hand = FindFirstObjectByType<PlayerInteraction>();
            foreach (TipNote note in FindObjectsByType<TipNote>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (note == null || note.Keep) continue;
                Item item = note.GetComponent<Item>();
                if (hand != null && item != null && hand.HeldItem == item)
                {
                    hand.ReplaceHeldItem(null);
                    continue;
                }

                note.gameObject.SetActive(false);
                Destroy(note.gameObject);
            }
        }
    }
}
