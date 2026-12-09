using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Unity.Services.LevelPlay;
using UnityEngine;

namespace com.Plapamaru.Shared.Ads
{
    public class LevelPlayAds : MonoBehaviour
    {
        private static readonly float[] RetryDelays = { 2f, 4f, 8f, 16f, 32f, 64f };
        private const float LateRewardWait = 1f;

        private static bool _initStarted;
        private static bool _initialized;

        private string _appKey;
        private string _rewardedAdUnitId;
        private bool _testSuite;
        private bool _listening;
        private LevelPlayRewardedAd _rewarded;
        private bool _loading;
        private bool _showing;
        private int _loadFailures;
        private int _initFailures;

        public static event Action<AdImpression> Impression;

        public bool IsInitialized => _initialized;
        public bool IsRewardedReady => _rewarded != null && _rewarded.IsAdReady();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _initStarted = false;
            _initialized = false;
            Impression = null;
        }

        public static void SetPrivacy(AdsPrivacy privacy)
        {
            if (privacy.GdprConsent.HasValue)
                LevelPlayPrivacySettings.SetGDPRConsent(privacy.GdprConsent.Value);
            if (privacy.CcpaOptOut.HasValue)
                LevelPlayPrivacySettings.SetCCPA(privacy.CcpaOptOut.Value);
            LevelPlayPrivacySettings.SetCOPPA(privacy.ChildDirected);
        }

        public void Init(string appKey, string rewardedAdUnitId, AdsPrivacy privacy, bool testSuite = false)
        {
            _appKey = appKey;
            _rewardedAdUnitId = rewardedAdUnitId;
            _testSuite = testSuite;
            if (_initialized)
            {
                CreateRewarded();
                return;
            }
            if (!_listening)
            {
                _listening = true;
                LevelPlay.OnInitSuccess += OnInitSuccess;
                LevelPlay.OnInitFailed += OnInitFailed;
            }
            if (_initStarted)
                return;
            SetPrivacy(privacy);
            if (_testSuite)
                LevelPlay.SetMetaData("is_test_suite", "enable");
            StartInit();
        }

        public async UniTask<bool> ShowRewarded(float readyTimeout, CancellationToken cancellationToken)
        {
            if (_rewarded == null || _showing)
                return false;
            if (!_rewarded.IsAdReady())
            {
                Load();
                var timedOut = await UniTask.WaitUntil(() => IsRewardedReady, cancellationToken: cancellationToken)
                    .TimeoutWithoutException(TimeSpan.FromSeconds(readyTimeout), DelayType.Realtime);
                cancellationToken.ThrowIfCancellationRequested();
                if (timedOut || _rewarded == null)
                {
                    Debug.LogWarning("Rewarded ad not ready");
                    return false;
                }
            }

            var ad = _rewarded;
            var rewarded = false;
            var closed = new UniTaskCompletionSource();
            Action<LevelPlayAdInfo, LevelPlayReward> onRewarded = (_, _) => rewarded = true;
            Action<LevelPlayAdInfo> onClosed = _ => closed.TrySetResult();
            Action<LevelPlayAdInfo, LevelPlayAdError> onDisplayFailed = (_, error) =>
            {
                Debug.LogWarning($"Rewarded ad failed to display: {error}");
                closed.TrySetResult();
            };
            ad.OnAdRewarded += onRewarded;
            ad.OnAdClosed += onClosed;
            ad.OnAdDisplayFailed += onDisplayFailed;
            _showing = true;
            try
            {
                ad.ShowAd();
                await closed.Task.AttachExternalCancellation(cancellationToken);
                if (!rewarded)
                    await UniTask.WaitUntil(() => rewarded, cancellationToken: cancellationToken)
                        .TimeoutWithoutException(TimeSpan.FromSeconds(LateRewardWait), DelayType.Realtime);
            }
            finally
            {
                ad.OnAdRewarded -= onRewarded;
                ad.OnAdClosed -= onClosed;
                ad.OnAdDisplayFailed -= onDisplayFailed;
                _showing = false;
                if (_rewarded == ad)
                    Load();
            }
            return rewarded;
        }

        private void StartInit()
        {
            _initStarted = true;
            LevelPlay.Init(_appKey);
        }

        private void OnInitSuccess(LevelPlayConfiguration configuration)
        {
            _initialized = true;
            Debug.Log("LevelPlay SDK initialized successfully");
            if (_testSuite)
                LevelPlay.LaunchTestSuite();
            CreateRewarded();
        }

        private void OnInitFailed(LevelPlayInitError error)
        {
            Debug.LogWarning($"LevelPlay initialization failed: {error.ErrorCode} {error.ErrorMessage}");
            RetryInit().Forget();
        }

        private async UniTaskVoid RetryInit()
        {
            var delay = RetryDelays[Mathf.Min(_initFailures++, RetryDelays.Length - 1)];
            if (await UniTask.Delay(TimeSpan.FromSeconds(delay), DelayType.Realtime, cancellationToken: destroyCancellationToken).SuppressCancellationThrow())
                return;
            if (!_initialized)
                StartInit();
        }

        private void CreateRewarded()
        {
            if (_rewarded != null || string.IsNullOrEmpty(_rewardedAdUnitId))
                return;
            _rewarded = new LevelPlayRewardedAd(_rewardedAdUnitId);
            _rewarded.OnAdLoaded += OnRewardedLoaded;
            _rewarded.OnAdLoadFailed += OnRewardedLoadFailed;
            _rewarded.OnAdImpressionDataReady += OnImpressionDataReady;
            Load();
        }

        private void Load()
        {
            if (_rewarded == null || _loading || _showing || _rewarded.IsAdReady())
                return;
            _loading = true;
            _rewarded.LoadAd();
        }

        private void OnRewardedLoaded(LevelPlayAdInfo info)
        {
            _loading = false;
            _loadFailures = 0;
        }

        private void OnRewardedLoadFailed(LevelPlayAdError error)
        {
            _loading = false;
            Debug.LogWarning($"Rewarded ad failed to load: {error}");
            RetryLoad().Forget();
        }

        private async UniTaskVoid RetryLoad()
        {
            var delay = RetryDelays[Mathf.Min(_loadFailures++, RetryDelays.Length - 1)];
            if (await UniTask.Delay(TimeSpan.FromSeconds(delay), DelayType.Realtime, cancellationToken: destroyCancellationToken).SuppressCancellationThrow())
                return;
            Load();
        }

        private static void OnImpressionDataReady(LevelPlayImpressionData data)
        {
            if (data == null)
                return;
            Debug.Log($"Ad revenue: {data.AdNetwork} {data.AdFormat} {data.Revenue}");
            var impression = new AdImpression(data.AdNetwork, data.AdFormat, data.Revenue ?? 0d, data.Precision, data.Country);
            UniTask.Post(() => Impression?.Invoke(impression));
        }

        private void OnDestroy()
        {
            if (_listening)
            {
                LevelPlay.OnInitSuccess -= OnInitSuccess;
                LevelPlay.OnInitFailed -= OnInitFailed;
            }
            if (_rewarded == null)
                return;
            _rewarded.OnAdLoaded -= OnRewardedLoaded;
            _rewarded.OnAdLoadFailed -= OnRewardedLoadFailed;
            _rewarded.OnAdImpressionDataReady -= OnImpressionDataReady;
            _rewarded.DestroyAd();
            _rewarded = null;
        }
    }
}
