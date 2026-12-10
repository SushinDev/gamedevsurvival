using System;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>The things an item can make a sound for.</summary>
    public enum ItemSound
    {
        None = -1,
        PickUp = 0,
        Drop = 1,
        Throw = 2,
        Use = 3,
        Impact = 4,
        Consuming = 5,
        Consumed = 6,
    }

    /// <summary>
    /// A reusable set of item sounds, made with Create > Game > Item Sound Set. Items point at one (e.g. "Squishy Sounds"
    /// for poop and rats), and many items can share it.
    ///
    /// When an item needs a sound, it looks, in order:
    ///   1. at the slot in the item's own set,
    ///   2. at the slot that slot's "If Empty Use" points to (Throw and Drop point to Pick Up to begin with),
    ///   3. at the same two steps in the Default Item Sounds set on the Master's Sound Manager.
    /// If all of that is empty, it reports a missing sound error.
    /// </summary>
    [CreateAssetMenu(fileName = "ItemSounds", menuName = "Game/Item Sound Set")]
    public class ItemSoundSet : ScriptableObject
    {
        [Serializable]
        public class Slot
        {
            public SoundEvent Sound = new SoundEvent();
            [Tooltip("When this slot has no clips, use this other slot of the set instead")]
            public ItemSound IfEmptyUse = ItemSound.None;
        }

        [Tooltip("Picked up by the player")]
        public Slot PickUp = new Slot();
        [Tooltip("Dropped by the player")]
        public Slot Drop = new Slot { IfEmptyUse = ItemSound.PickUp };
        [Tooltip("Thrown by the player")]
        public Slot Throw = new Slot { IfEmptyUse = ItemSound.PickUp };
        [Tooltip("Used by the player (the use button, for items that aren't eaten over time)")]
        public Slot Use = new Slot();
        [Tooltip("Hits something hard enough (see Impact settings below)")]
        public Slot Impact = new Slot();
        [Tooltip("Loops while the player is eating or drinking it")]
        public Slot Consuming = new Slot();
        [Tooltip("Plays once when the player finishes eating or drinking it")]
        public Slot Consumed = new Slot();

        [Header("Impact")]
        [Tooltip("Hits slower than this (m/s) make no sound")]
        [Min(0.0f)] public float ImpactMinSpeed = 1.5f;
        [Tooltip("Hits at this speed or faster play at full volume. In between it scales up from a quiet tap")]
        [Min(0.0f)] public float ImpactFullVolumeSpeed = 6.0f;
        [Tooltip("Shortest time between impact sounds from one item, so a rolling or bouncing item doesn't machine-gun")]
        [Min(0.0f)] public float ImpactCooldown = 0.12f;

        public Slot GetSlot(ItemSound sound)
        {
            switch (sound)
            {
                case ItemSound.PickUp: return PickUp;
                case ItemSound.Drop: return Drop;
                case ItemSound.Throw: return Throw;
                case ItemSound.Use: return Use;
                case ItemSound.Impact: return Impact;
                case ItemSound.Consuming: return Consuming;
                case ItemSound.Consumed: return Consumed;
                default: return null;
            }
        }

        /// <summary>The sound for this slot, following the set's own "If Empty Use" links. Null if none of them has clips.</summary>
        public SoundEvent Find(ItemSound sound)
        {
            // a few hops at most, so a loop like Drop -> Throw -> Drop can't hang
            for (int hops = 0; hops < 8 && sound != ItemSound.None; hops++)
            {
                Slot slot = GetSlot(sound);
                if (slot == null) return null;
                if (slot.Sound != null && slot.Sound.IsSet) return slot.Sound;
                sound = slot.IfEmptyUse;
            }

            return null;
        }
    }
}
