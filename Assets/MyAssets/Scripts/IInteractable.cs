namespace StarterAssets
{
    /// <summary>
    /// Something in the world the player can use with the pickup key without picking it up, like a computer.
    /// Put a script that implements this on the object (or a parent of its collider). PlayerInteraction finds it with the pickup ray.
    /// </summary>
    public interface IInteractable
    {
        /// <summary>Shown as the name of the thing being looked at.</summary>
        string InteractName { get; }

        /// <summary>Shown next to the pickup key, e.g. "Use". Empty hides the prompt.</summary>
        string InteractPrompt { get; }

        /// <summary>Called when the player presses the pickup key while looking at it.</summary>
        void Interact(PlayerInteraction player);
    }

    /// <summary>
    /// Optional, next to IInteractable, for something that can't be used right now, like a bed while the player isn't tired.
    /// While CanInteractNow is false the prompt is greyed out.
    /// </summary>
    public interface IInteractableNow
    {
        bool CanInteractNow { get; }
    }
}

namespace StarterAssets
{
    /// <summary>
    /// Something fixed in the world that takes the item the player is holding, like a mailbox taking a letter.
    /// Put a script that implements this on the object (or a parent of its collider). While holding something and looking
    /// at it, the pickup key hands the item over instead of dropping it.
    /// </summary>
    public interface IHeldItemReceiver
    {
        /// <summary>Shown next to the pickup key while holding this item and looking here, e.g. "Mail letter". Empty means it doesn't take this item at all.</summary>
        string ReceivePrompt(Item held);

        /// <summary>Whether it would take the item right now. When not, the prompt is greyed out and the pickup key does nothing.</summary>
        bool CanReceive(Item held);

        /// <summary>Takes the item. The player's hands are emptied and the item destroyed straight after.</summary>
        void Receive(PlayerInteraction player, Item held);
    }
}
