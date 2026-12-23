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
        private string _interstitialAdUnitId;
        private LevelPlayInterstitialAd _interstitial;
        private bool _loadingInterstitial;
        private bool _showingInterstitial;
        private int _interstitialLoadFailures;

        public static event Action<AdImpression> Impression;
        public static event Action<AdLoadError> LoadFailed;

        public bool IsInitialized => _initialized;
        public AdLoadError? RewardedError { get; private set; }
        public AdLoadError? InterstitialError { get; private set; }
        public bool IsRewardedReady => _rewarded != null && _rewarded.IsAdReady();
        public bool IsInterstitialReady => _interstitial != null && _interstitial.IsAdReady();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _initStarted = false;
            _initialized = false;
            Impression = null;
            LoadFailed = null;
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
                CreateInterstitial();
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

        public async UniTask<bool> WaitForRewarded(float timeout, CancellationToken cancellationToken)
        {
            if (IsRewardedReady)
                return true;
            Load();
            await UniTask.WaitUntil(() => IsRewardedReady, cancellationToken: cancellationToken)
                .TimeoutWithoutException(TimeSpan.FromSeconds(timeout), DelayType.Realtime);
            cancellationToken.ThrowIfCancellationRequested();
            return IsRewardedReady;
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

        public void EnableInterstitial(string adUnitId)
        {
            _interstitialAdUnitId = adUnitId;
            if (_initialized)
                CreateInterstitial();
        }

        public async UniTask<bool> ShowInterstitial(CancellationToken cancellationToken)
        {
            if (_interstitial == null || _showingInterstitial)
                return false;
            if (!_interstitial.IsAdReady())
            {
                LoadInterstitial();
                return false;
            }

            var ad = _interstitial;
            var shown = true;
            var closed = new UniTaskCompletionSource();
            Action<LevelPlayAdInfo> onClosed = _ => closed.TrySetResult();
            Action<LevelPlayAdInfo, LevelPlayAdError> onDisplayFailed = (_, error) =>
            {
                Debug.LogWarning($"Interstitial ad failed to display: {error}");
                shown = false;
                closed.TrySetResult();
            };
            ad.OnAdClosed += onClosed;
            ad.OnAdDisplayFailed += onDisplayFailed;
            _showingInterstitial = true;
            try
            {
                ad.ShowAd();
                await closed.Task.AttachExternalCancellation(cancellationToken);
            }
            finally
            {
                ad.OnAdClosed -= onClosed;
                ad.OnAdDisplayFailed -= onDisplayFailed;
                _showingInterstitial = false;
                if (_interstitial == ad)
                    LoadInterstitial();
            }
            return shown;
        }

        private void StartInit()
        {
            _initStarted = true;
            LevelPlay.Init(_appKey);
        }

        private void OnInitSuccess(LevelPlayConfiguration configuration)
        {
            _initialized = true;
            RewardedError = null;
            Debug.Log("LevelPlay SDK initialized successfully");
            if (_testSuite)
                LevelPlay.LaunchTestSuite();
            CreateRewarded();
            CreateInterstitial();
        }

        private void OnInitFailed(LevelPlayInitError error)
        {
            Debug.LogWarning($"LevelPlay initialization failed: {error.ErrorCode} {error.ErrorMessage}");
            RewardedError = Report(RewardedError, new AdLoadError("init", error.ErrorCode, error.ErrorMessage));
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
            RewardedError = null;
        }

        private void OnRewardedLoadFailed(LevelPlayAdError error)
        {
            _loading = false;
            Debug.LogWarning($"Rewarded ad failed to load: {error}");
            RewardedError = Report(RewardedError, new AdLoadError("rewarded_video", error.ErrorCode, error.ErrorMessage));
            RetryLoad().Forget();
        }

        private async UniTaskVoid RetryLoad()
        {
            var delay = RetryDelays[Mathf.Min(_loadFailures++, RetryDelays.Length - 1)];
            if (await UniTask.Delay(TimeSpan.FromSeconds(delay), DelayType.Realtime, cancellationToken: destroyCancellationToken).SuppressCancellationThrow())
                return;
            Load();
        }

        private void CreateInterstitial()
        {
            if (_interstitial != null || string.IsNullOrEmpty(_interstitialAdUnitId))
                return;
            _interstitial = new LevelPlayInterstitialAd(_interstitialAdUnitId);
            _interstitial.OnAdLoaded += OnInterstitialLoaded;
            _interstitial.OnAdLoadFailed += OnInterstitialLoadFailed;
            _interstitial.OnAdImpressionDataReady += OnImpressionDataReady;
            LoadInterstitial();
        }

        private void LoadInterstitial()
        {
            if (_interstitial == null || _loadingInterstitial || _showingInterstitial || _interstitial.IsAdReady())
                return;
            _loadingInterstitial = true;
            _interstitial.LoadAd();
        }

        private void OnInterstitialLoaded(LevelPlayAdInfo info)
        {
            _loadingInterstitial = false;
            _interstitialLoadFailures = 0;
            InterstitialError = null;
        }

        private void OnInterstitialLoadFailed(LevelPlayAdError error)
        {
            _loadingInterstitial = false;
            Debug.LogWarning($"Interstitial ad failed to load: {error}");
            InterstitialError = Report(InterstitialError, new AdLoadError("interstitial", error.ErrorCode, error.ErrorMessage));
            RetryLoadInterstitial().Forget();
        }

        private async UniTaskVoid RetryLoadInterstitial()
        {
            var delay = RetryDelays[Mathf.Min(_interstitialLoadFailures++, RetryDelays.Length - 1)];
            if (await UniTask.Delay(TimeSpan.FromSeconds(delay), DelayType.Realtime, cancellationToken: destroyCancellationToken).SuppressCancellationThrow())
                return;
            LoadInterstitial();
        }

        private static AdLoadError Report(AdLoadError? previous, AdLoadError error)
        {
            if (previous?.Format != error.Format || previous?.Code != error.Code)
                LoadFailed?.Invoke(error);
            return error;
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
            if (_interstitial != null)
            {
                _interstitial.OnAdLoaded -= OnInterstitialLoaded;
                _interstitial.OnAdLoadFailed -= OnInterstitialLoadFailed;
                _interstitial.OnAdImpressionDataReady -= OnImpressionDataReady;
                _interstitial.DestroyAd();
                _interstitial = null;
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
