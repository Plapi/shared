using UnityEngine.Purchasing;

namespace com.Plapamaru.Shared.Purchasing
{
    public enum PurchaseStatus
    {
        Purchased,
        Cancelled,
        Deferred,
        Failed,
        Unavailable
    }

    public class StorePurchase
    {
        internal PendingOrder Order { get; }

        public string ProductId { get; }
        public string TransactionId { get; }

        internal StorePurchase(PendingOrder order)
        {
            Order = order;
            var items = order.CartOrdered?.Items();
            ProductId = items != null && items.Count > 0 ? items[0].Product?.definition?.id : null;
            TransactionId = order.Info?.TransactionID;
        }
    }

    public readonly struct PurchaseResult
    {
        public PurchaseStatus Status { get; }
        public StorePurchase Purchase { get; }
        public string Message { get; }

        public PurchaseResult(PurchaseStatus status, StorePurchase purchase = null, string message = null)
        {
            Status = status;
            Purchase = purchase;
            Message = message;
        }
    }
}
