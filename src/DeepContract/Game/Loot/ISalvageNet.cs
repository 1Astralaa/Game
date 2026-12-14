using Microsoft.Xna.Framework;

namespace DeepContract.Game.Loot
{
    /// <summary>
    /// Co-op: how the salvage system reaches the host. Items, money, the shop and the basket
    /// belong to the host, so a crew member's actions become requests; on the host the same
    /// calls apply straight away (for slot <see cref="SalvageSystem.MySlot"/>) and the crew
    /// hears about the result.
    /// </summary>
    public interface ISalvageNet
    {
        /// <summary>True on the host: requests are applied here.</summary>
        bool Authority { get; }
        void PickUp(int itemId);
        void Deposit(int[] ids, int count);
        void Drop(WorldItem item, Vector3 at, float yaw);
        void Consume(WorldItem item);
        void BasketTake();
        void BasketPlace(Vector3 at, float yaw);
        void BasketLoad(int[] ids, int count);
        void BasketSend();
        void Flare(Vector3 from, Vector3 velocity);
        void NoiseMaker(Vector3 at);
        void Harpoon(Vector3 from, Vector3 dir);
        void Noise(Vector3 at, float loudness, float range);
        /// <summary>Returns the terminal's message (a crew member gets "Ordering..." and a reply later).</summary>
        string Buy(int index, bool handsFree);
        /// <summary>Host: tells the whole crew (deliveries, quota met).</summary>
        void Announce(string text);
        /// <summary>Host: shows a delivery receipt to the diver in <paramref name="slot"/>, or the whole crew (-1).</summary>
        void SendReceipt(Core.Receipt receipt, int slot);
    }
}
