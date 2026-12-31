using System;
using UnityEngine;

namespace com.Plapamaru.Shared.Review
{
    public enum InAppReviewState
    {
        Idle,
        Working,
        Done,
        Failed
    }

    public static class InAppReview
    {
        private static volatile InAppReviewState _prepareState;
        private static volatile InAppReviewState _launchState;

        public static bool IsSupported => Application.platform is RuntimePlatform.Android or RuntimePlatform.IPhonePlayer;
        public static InAppReviewState PrepareState => _prepareState;
        public static InAppReviewState LaunchState => _launchState;

        public static string AppStoreId { get; set; }

#if UNITY_IOS
        public static string StoreUrl => string.IsNullOrEmpty(AppStoreId) ? null : $"itms-apps://apps.apple.com/app/id{AppStoreId}";
        public static string WebStoreUrl => string.IsNullOrEmpty(AppStoreId) ? null : $"https://apps.apple.com/app/id{AppStoreId}";
#else
        public static string StoreUrl => $"market://details?id={Application.identifier}";
        public static string WebStoreUrl => $"https://play.google.com/store/apps/details?id={Application.identifier}";
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _prepareState = InAppReviewState.Idle;
            _launchState = InAppReviewState.Idle;
#if UNITY_ANDROID && !UNITY_EDITOR
            _manager = null;
            _info = null;
#endif
        }

        public static void Prepare()
        {
            if (_prepareState is InAppReviewState.Working or InAppReviewState.Done)
                return;
            if (!IsSupported)
            {
                _prepareState = InAppReviewState.Failed;
                return;
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                _prepareState = InAppReviewState.Working;
                _manager ??= CreateManager();
                using var task = _manager.Call<AndroidJavaObject>("requestReviewFlow");
                Listen(task, OnPrepared);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"In-app review: prepare failed: {e.Message}");
                _prepareState = InAppReviewState.Failed;
            }
#elif UNITY_IOS && !UNITY_EDITOR
            _prepareState = InAppReviewState.Done;
#endif
        }

        public static bool Launch()
        {
            if (_prepareState != InAppReviewState.Done)
                return false;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                _launchState = InAppReviewState.Working;
                var info = _info;
                _info = null;
                _prepareState = InAppReviewState.Idle;
                using var activity = CurrentActivity();
                using var task = _manager.Call<AndroidJavaObject>("launchReviewFlow", activity, info);
                info.Dispose();
                Listen(task, OnLaunched);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"In-app review: launch failed: {e.Message}");
                _launchState = InAppReviewState.Failed;
                return false;
            }
#elif UNITY_IOS && !UNITY_EDITOR
            _prepareState = InAppReviewState.Idle;
            var asked = UnityEngine.iOS.Device.RequestStoreReview();
            _launchState = asked ? InAppReviewState.Done : InAppReviewState.Failed;
            return asked;
#else
            return false;
#endif
        }

        public static void OpenStore()
        {
            var url = Application.isMobilePlatform ? StoreUrl : WebStoreUrl;
            if (string.IsNullOrEmpty(url))
            {
                Debug.LogWarning("Store page not opened: AppStoreId is not set");
                return;
            }
            Application.OpenURL(url);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject _manager;
        private static AndroidJavaObject _info;

        private static AndroidJavaObject CurrentActivity()
        {
            using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            return unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
        }

        private static AndroidJavaObject CreateManager()
        {
            using var activity = CurrentActivity();
            using var factory = new AndroidJavaClass("com.google.android.play.core.review.ReviewManagerFactory");
            return factory.CallStatic<AndroidJavaObject>("create", activity);
        }

        private static void Listen(AndroidJavaObject task, Action<AndroidJavaObject> complete)
        {
            using var _ = task.Call<AndroidJavaObject>("addOnCompleteListener", new CompleteListener(complete));
        }

        private static void OnPrepared(AndroidJavaObject task)
        {
            try
            {
                if (task.Call<bool>("isSuccessful"))
                {
                    _info = task.Call<AndroidJavaObject>("getResult");
                    _prepareState = InAppReviewState.Done;
                    return;
                }
                Debug.LogWarning($"In-app review: request failed: {Error(task)}");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"In-app review: request failed: {e.Message}");
            }
            _prepareState = InAppReviewState.Failed;
        }

        private static void OnLaunched(AndroidJavaObject task)
        {
            try
            {
                if (task.Call<bool>("isSuccessful"))
                {
                    _launchState = InAppReviewState.Done;
                    return;
                }
                Debug.LogWarning($"In-app review: flow failed: {Error(task)}");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"In-app review: flow failed: {e.Message}");
            }
            _launchState = InAppReviewState.Failed;
        }

        private static string Error(AndroidJavaObject task)
        {
            using var exception = task.Call<AndroidJavaObject>("getException");
            return exception != null ? exception.Call<string>("toString") : "unknown";
        }

        private sealed class CompleteListener : AndroidJavaProxy
        {
            private readonly Action<AndroidJavaObject> _complete;

            public CompleteListener(Action<AndroidJavaObject> complete) : base("com.google.android.gms.tasks.OnCompleteListener")
            {
                _complete = complete;
            }

            public void onComplete(AndroidJavaObject task)
            {
                _complete(task);
            }
        }
#endif
    }
}
