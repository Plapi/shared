using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Purchasing;

namespace com.Plapamaru.Shared.Purchasing
{
    public class UnityIAPStore : MonoBehaviour
    {
        private static readonly float[] RetryDelays = { 2f, 4f, 8f, 16f, 32f, 64f };
        private const float BuyLoadTimeout = 5f;
        private const float RestoreFetchTimeout = 10f;

        private readonly List<StorePurchase> _unclaimed = new List<StorePurchase>();
        private readonly HashSet<string> _owned = new HashSet<string>();
        private StoreController _store;
        private List<ProductDefinition> _definitions;
        private UniTaskCompletionSource<PurchaseResult> _buying;
        private string _buyingId;
        private UniTaskCompletionSource _fetching;
        private UniTaskCompletionSource _purchasesFetched;
        private int _fetchFailures;
        private bool _fetchRetryWaiting;

        public bool IsReady { get; private set; }
        public bool HasUnclaimed => _unclaimed.Count > 0;

        public event Action ProductsChanged;
        public event Action Unclaimed;
        public event Action OwnedChanged;

        public void Init(IReadOnlyList<string> consumableIds, IReadOnlyList<string> nonConsumableIds = null)
        {
            if (_store != null)
                return;
            _definitions = new List<ProductDefinition>();
            var seen = new HashSet<string>();
            AddDefinitions(consumableIds, ProductType.Consumable, seen);
            if (nonConsumableIds != null)
                AddDefinitions(nonConsumableIds, ProductType.NonConsumable, seen);
            _store = UnityIAPServices.StoreController();
            _store.OnStoreConnected += OnStoreConnected;
            _store.OnStoreDisconnected += OnStoreDisconnected;
            _store.OnProductsFetched += OnProductsFetched;
            _store.OnProductsFetchFailed += OnProductsFetchFailed;
            _store.OnPurchasesFetched += OnPurchasesFetched;
            _store.OnPurchasesFetchFailed += OnPurchasesFetchFailed;
            _store.OnPurchasePending += OnPurchasePending;
            _store.OnPurchaseConfirmed += OnPurchaseConfirmed;
            _store.OnPurchaseFailed += OnPurchaseFailed;
            _store.OnPurchaseDeferred += OnPurchaseDeferred;
            _store.SetStoreReconnectionRetryPolicyOnDisconnection(new ExponentialBackOffRetryPolicy());
            Connect(destroyCancellationToken).Forget();
        }

        public bool Owns(string productId)
        {
            return !string.IsNullOrEmpty(productId) && _owned.Contains(productId);
        }

        public string Price(string productId)
        {
            var product = FindProduct(productId);
            return product != null && product.availableToPurchase ? product.metadata?.localizedPriceString : null;
        }

        public decimal? PriceValue(string productId)
        {
            var product = FindProduct(productId);
            return product != null && product.availableToPurchase ? product.metadata?.localizedPrice : null;
        }

        public async UniTask<PurchaseResult> Buy(string productId, CancellationToken cancellationToken)
        {
            var product = FindProduct(productId);
            if (product is not { availableToPurchase: true })
            {
                await FetchMissingProducts(cancellationToken);
                product = FindProduct(productId);
            }
            if (product is not { availableToPurchase: true })
                return new PurchaseResult(PurchaseStatus.Unavailable, message: $"Product {productId} is not available");
            if (_buying != null)
                return new PurchaseResult(PurchaseStatus.Failed, message: "Another purchase is in progress");
            var buying = new UniTaskCompletionSource<PurchaseResult>();
            _buying = buying;
            _buyingId = productId;
            try
            {
                _store.PurchaseProduct(product);
                return await buying.Task.AttachExternalCancellation(cancellationToken);
            }
            finally
            {
                if (_buying == buying)
                    _buying = null;
            }
        }

        public async UniTask<bool> Restore(CancellationToken cancellationToken)
        {
            if (!IsReady)
                await FetchMissingProducts(cancellationToken);
            if (!IsReady)
                return false;
            var fetched = new UniTaskCompletionSource();
            var restored = new UniTaskCompletionSource<bool>();
            _purchasesFetched = fetched;
            _store.RestoreTransactions((success, error) =>
            {
                if (!success)
                    Debug.LogWarning($"Store restore failed: {error}");
                restored.TrySetResult(success);
            });
            if (!await restored.Task.AttachExternalCancellation(cancellationToken))
                return false;
            var timeout = UniTask.Delay(TimeSpan.FromSeconds(RestoreFetchTimeout), DelayType.Realtime, cancellationToken: cancellationToken);
            await UniTask.WhenAny(fetched.Task, timeout);
            return true;
        }

        public bool TryTakeUnclaimed(out StorePurchase purchase)
        {
            purchase = _unclaimed.Count > 0 ? _unclaimed[0] : null;
            if (purchase != null)
                _unclaimed.RemoveAt(0);
            return purchase != null;
        }

        public void Confirm(StorePurchase purchase)
        {
            if (_store != null && purchase != null)
                _store.ConfirmPurchase(purchase.Order);
        }

        private void AddDefinitions(IReadOnlyList<string> ids, ProductType type, HashSet<string> seen)
        {
            foreach (var id in ids)
            {
                if (!string.IsNullOrEmpty(id) && seen.Add(id))
                    _definitions.Add(new ProductDefinition(id, type));
            }
        }

        private Product FindProduct(string productId)
        {
            return IsReady && !string.IsNullOrEmpty(productId) ? _store.GetProductById(productId) : null;
        }

        private async UniTaskVoid Connect(CancellationToken cancellationToken)
        {
            var failures = 0;
            while (!cancellationToken.IsCancellationRequested)
            {
                await _store.Connect().AsUniTask();
                if (cancellationToken.IsCancellationRequested || _store.GetConnectionState() == ConnectionState.Connected)
                    return;
                var delay = RetryDelays[Mathf.Min(failures++, RetryDelays.Length - 1)];
                if (await UniTask.Delay(TimeSpan.FromSeconds(delay), DelayType.Realtime, cancellationToken: cancellationToken).SuppressCancellationThrow())
                    return;
            }
        }

        private UniTask FetchProducts()
        {
            if (_fetching != null)
                return _fetching.Task;
            if (_definitions.Count == 0 || _store.GetConnectionState() != ConnectionState.Connected)
                return UniTask.CompletedTask;
            var fetching = new UniTaskCompletionSource();
            _fetching = fetching;
            _store.FetchProducts(_definitions, new NoRetriesPolicy());
            return fetching.Task;
        }

        private void FinishFetch()
        {
            var fetching = _fetching;
            _fetching = null;
            fetching?.TrySetResult();
        }

        private async UniTask FetchMissingProducts(CancellationToken cancellationToken)
        {
            if (_store == null || Application.internetReachability == NetworkReachability.NotReachable)
                return;
            var timeout = UniTask.Delay(TimeSpan.FromSeconds(BuyLoadTimeout), DelayType.Realtime, cancellationToken: cancellationToken);
            await UniTask.WhenAny(FetchProducts(), timeout);
        }

        private async UniTaskVoid RetryFetch(CancellationToken cancellationToken)
        {
            if (_fetchRetryWaiting)
                return;
            _fetchRetryWaiting = true;
            var delay = RetryDelays[Mathf.Min(_fetchFailures++, RetryDelays.Length - 1)];
            var cancelled = await UniTask.Delay(TimeSpan.FromSeconds(delay), DelayType.Realtime, cancellationToken: cancellationToken).SuppressCancellationThrow();
            _fetchRetryWaiting = false;
            if (!cancelled && !IsReady)
                FetchProducts().Forget();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused && _store != null && !IsReady)
                FetchProducts().Forget();
        }

        private void OnStoreConnected()
        {
            FetchProducts().Forget();
        }

        private void OnStoreDisconnected(StoreConnectionFailureDescription failure)
        {
            Debug.LogWarning($"Store disconnected: {failure.Message}");
            FinishFetch();
        }

        private void OnProductsFetched(List<Product> products)
        {
            IsReady = true;
            ProductsChanged?.Invoke();
            _store.FetchPurchases();
            FinishFetch();
        }

        private void OnProductsFetchFailed(ProductFetchFailed failure)
        {
            Debug.LogWarning($"Store products fetch failed ({failure.FailedFetchProducts.Count}): {failure.FailureReason}");
            FinishFetch();
            if (!IsReady)
                RetryFetch(destroyCancellationToken).Forget();
        }

        private void OnPurchasesFetched(Orders orders)
        {
            var changed = false;
            foreach (var order in orders.ConfirmedOrders)
            {
                foreach (var item in order.CartOrdered.Items())
                {
                    var definition = item.Product?.definition;
                    if (definition != null && definition.type == ProductType.NonConsumable)
                        changed |= _owned.Add(definition.id);
                }
            }
            if (changed)
                OwnedChanged?.Invoke();
            _purchasesFetched?.TrySetResult();
        }

        private void OnPurchasesFetchFailed(PurchasesFetchFailureDescription failure)
        {
            Debug.LogWarning($"Store purchases fetch failed: {failure.Message}");
            _purchasesFetched?.TrySetResult();
        }

        private void OnPurchasePending(PendingOrder order)
        {
            var purchase = new StorePurchase(order);
            if (_buying != null && purchase.ProductId == _buyingId)
            {
                var buying = _buying;
                _buying = null;
                buying.TrySetResult(new PurchaseResult(PurchaseStatus.Purchased, purchase));
                return;
            }
            if (_unclaimed.Exists(other => other.TransactionId == purchase.TransactionId))
                return;
            _unclaimed.Add(purchase);
            Unclaimed?.Invoke();
        }

        private void OnPurchaseConfirmed(Order order)
        {
            if (order is FailedOrder failed)
                Debug.LogWarning($"Store confirm failed: {failed.FailureReason} {failed.Details}");
        }

        private void OnPurchaseFailed(FailedOrder order)
        {
            Debug.LogWarning($"Store purchase failed: {order.FailureReason} {order.Details}");
            if (IsBuying(order))
                Finish(order.FailureReason == PurchaseFailureReason.UserCancelled ? PurchaseStatus.Cancelled : PurchaseStatus.Failed, order.Details);
        }

        private void OnPurchaseDeferred(DeferredOrder order)
        {
            if (IsBuying(order))
                Finish(PurchaseStatus.Deferred, null);
        }

        private bool IsBuying(Order order)
        {
            if (_buying == null)
                return false;
            var items = order.CartOrdered?.Items();
            return items == null || items.Count == 0 || items[0].Product?.definition?.id == _buyingId;
        }

        private void Finish(PurchaseStatus status, string message)
        {
            var buying = _buying;
            _buying = null;
            buying?.TrySetResult(new PurchaseResult(status, message: message));
        }

        private void OnDestroy()
        {
            Finish(PurchaseStatus.Failed, "Store closed");
            FinishFetch();
            if (_store == null)
                return;
            _store.OnStoreConnected -= OnStoreConnected;
            _store.OnStoreDisconnected -= OnStoreDisconnected;
            _store.OnProductsFetched -= OnProductsFetched;
            _store.OnProductsFetchFailed -= OnProductsFetchFailed;
            _store.OnPurchasesFetched -= OnPurchasesFetched;
            _store.OnPurchasesFetchFailed -= OnPurchasesFetchFailed;
            _store.OnPurchasePending -= OnPurchasePending;
            _store.OnPurchaseConfirmed -= OnPurchaseConfirmed;
            _store.OnPurchaseFailed -= OnPurchaseFailed;
            _store.OnPurchaseDeferred -= OnPurchaseDeferred;
        }
    }
}
