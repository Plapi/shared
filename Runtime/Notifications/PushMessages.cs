using System;
using UnityEngine;

namespace com.Plapamaru.Shared.Notifications
{
    public enum PushState
    {
        Idle,
        Working,
        Done,
        Failed
    }

    public static class PushMessages
    {
        private static volatile PushState _state;
        private static volatile string _token;

        public static bool IsSupported => Application.platform == RuntimePlatform.Android;
        public static PushState State => _state;
        public static string Token => _state == PushState.Done ? _token : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _state = PushState.Idle;
            _token = null;
        }

        public static void RequestToken()
        {
            if (_state != PushState.Idle)
                return;
            if (!IsSupported)
            {
                _state = PushState.Failed;
                return;
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                _state = PushState.Working;
                using var messagingClass = new AndroidJavaClass("com.google.firebase.messaging.FirebaseMessaging");
                using var messaging = messagingClass.CallStatic<AndroidJavaObject>("getInstance");
                using var task = messaging.Call<AndroidJavaObject>("getToken");
                using var _ = task.Call<AndroidJavaObject>("addOnCompleteListener", new TokenListener());
            }
            catch (Exception e)
            {
                Fail(e.Message);
            }
#endif
        }

        public static bool TryGetOpened(string key, out string id, out string value)
        {
            id = null;
            value = null;
#if UNITY_ANDROID && !UNITY_EDITOR
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using var intent = activity.Call<AndroidJavaObject>("getIntent");
            if (intent == null)
                return false;
            id = intent.Call<string>("getStringExtra", MessageId);
            value = intent.Call<string>("getStringExtra", key);
#endif
            return !string.IsNullOrEmpty(id);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private const string MessageId = "google.message_id";

        private static void Fail(string reason)
        {
            Debug.LogWarning($"Push messages: no token: {reason}");
            _state = PushState.Failed;
        }

        private sealed class TokenListener : AndroidJavaProxy
        {
            public TokenListener() : base("com.google.android.gms.tasks.OnCompleteListener")
            {
            }

            public void onComplete(AndroidJavaObject task)
            {
                try
                {
                    if (task.Call<bool>("isSuccessful"))
                    {
                        _token = task.Call<string>("getResult");
                        _state = PushState.Done;
                        return;
                    }
                    using var exception = task.Call<AndroidJavaObject>("getException");
                    Fail(exception?.Call<string>("toString"));
                }
                catch (Exception e)
                {
                    Fail(e.Message);
                }
            }
        }
#endif
    }
}
