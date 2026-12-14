using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Put this on the mailbox (or a parent of its collider). It's fixed in place, like the bed. Holding an inspiration
    /// letter with a word written in and pressing the pickup key on it mails the letter: the word is kept with the player's
    /// words (for the Review Database), and the player gains Inspiration. It takes nothing else.
    /// </summary>
    public class Mailbox : MonoBehaviour, IInteractable, IHeldItemReceiver
    {
        public string Name = "Mailbox";
        [Tooltip("Shown while holding a letter")]
        public string MailPrompt = "Mail letter";
        [Tooltip("Shown, greyed out, while holding a letter with nothing written in yet")]
        public string BlankPrompt = "Write in the letter first";

        [Header("Reward")]
        [Tooltip("Inspiration gained for each letter mailed")]
        public float InspirationReward = 40.0f;
        [Tooltip("Pops up the Inspiration gained beside its bar (needs a StatChangePopup on the HUD)")]
        public bool ShowPopup = true;

        [Header("Sounds")]
        [Tooltip("Plays the mail sound here. Plays from the pool at the mailbox if left empty")]
        public AudioSource Audio;
        public SoundEvent MailSound = new SoundEvent();

        public string InteractName => Name;

        // nothing to do with empty hands, so no prompt. the name still shows
        public string InteractPrompt => "";

        public void Interact(PlayerInteraction player) { }

        public string ReceivePrompt(Item held)
        {
            InspirationLetter letter = held != null ? held.GetComponent<InspirationLetter>() : null;
            if (letter == null) return "";
            return letter.IsFilled ? MailPrompt : BlankPrompt;
        }

        public bool CanReceive(Item held)
        {
            InspirationLetter letter = held != null ? held.GetComponent<InspirationLetter>() : null;
            return letter != null && letter.IsFilled && !LetterWriter.IsOpen;
        }

        public void Receive(PlayerInteraction player, Item held)
        {
            InspirationLetter letter = held != null ? held.GetComponent<InspirationLetter>() : null;
            Mail(letter, player != null ? player.GetComponent<PlayerStats>() : null);
        }

        /// <summary>
        /// Mails a filled-in letter: files the word, gives the Inspiration with its popup and plays the mail sound. Doesn't
        /// get rid of the letter. Used by the mailbox itself, and by the writing prompt, which mails the letter on Submit.
        /// </summary>
        public void Mail(InspirationLetter letter, PlayerStats stats)
        {
            if (letter == null || !letter.IsFilled) return;
            PlaytestLog.Count("Mailed an inspiration letter");
            PlaytestLog.First("letter mailed");

            // a word the database already has isn't kept again
            if (letter.Reviews != null) letter.Reviews.KeepWord(letter.Bank, letter.Answer);
            else PlayerWords.Add(letter.Bank, letter.Answer);

            if (stats != null && InspirationReward != 0.0f)
            {
                float before = stats.Inspiration;
                stats.Inspiration += InspirationReward;
                if (ShowPopup) StatChangePopup.ShowSince(stats, StatType.Inspiration, before);
            }

            if (Audio != null) SoundManager.Play(Audio, MailSound, this, "Mail Sound");
            else SoundManager.PlayAt(MailSound, transform.position, SoundGroup.Items, this, "Mail Sound");
        }

        private void Start()
        {
            if (Audio != null) SoundManager.Route(Audio, SoundGroup.Items);
        }
    }
}
