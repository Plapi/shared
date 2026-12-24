using System;
using System.Collections.Generic;
using UnityEngine;

namespace com.Plapamaru.Shared.Attribution
{
    public enum InstallReferrerState
    {
        Idle,
        Working,
        Done,
        Failed
    }

    public static class InstallReferrer
    {
        private static volatile InstallReferrerState _state;
        private static volatile string _value;

        public static bool IsSupported => Application.platform == RuntimePlatform.Android;
        public static InstallReferrerState State => _state;
        public static string Value => _state == InstallReferrerState.Done ? _value : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _state = InstallReferrerState.Idle;
            _value = null;
#if UNITY_ANDROID && !UNITY_EDITOR
            _client = null;
#endif
        }

        public static void Read()
        {
            if (_state is InstallReferrerState.Working or InstallReferrerState.Done)
                return;
            if (!IsSupported)
            {
                _state = InstallReferrerState.Failed;
                return;
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                _state = InstallReferrerState.Working;
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var clientClass = new AndroidJavaClass("com.android.installreferrer.api.InstallReferrerClient");
                using var builder = clientClass.CallStatic<AndroidJavaObject>("newBuilder", activity);
                _client = builder.Call<AndroidJavaObject>("build");
                _client.Call("startConnection", new StateListener());
            }
            catch (Exception e)
            {
                Fail(e.Message);
            }
#endif
        }

        public static Dictionary<string, string> Parse(string referrer)
        {
            var values = new Dictionary<string, string>();
            foreach (var pair in (referrer ?? "").Split('&'))
            {
                var split = pair.IndexOf('=');
                if (split > 0)
                    values[Uri.UnescapeDataString(pair.Substring(0, split))] = Uri.UnescapeDataString(pair.Substring(split + 1));
            }
            return values;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private const int ResponseOk = 0;

        private static AndroidJavaObject _client;

        private static void Fail(string reason)
        {
            Debug.LogWarning($"Install referrer: {reason}");
            _state = InstallReferrerState.Failed;
            Close();
        }

        private static void Close()
        {
            var client = _client;
            _client = null;
            if (client == null)
                return;
            try
            {
                client.Call("endConnection");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Install referrer: close failed: {e.Message}");
            }
            client.Dispose();
        }

        private sealed class StateListener : AndroidJavaProxy
        {
            public StateListener() : base("com.android.installreferrer.api.InstallReferrerStateListener")
            {
            }

            public void onInstallReferrerSetupFinished(int responseCode)
            {
                if (_state != InstallReferrerState.Working || _client == null)
                    return;
                if (responseCode != ResponseOk)
                {
                    Fail($"response {responseCode}");
                    return;
                }
                try
                {
                    using var details = _client.Call<AndroidJavaObject>("getInstallReferrer");
                    _value = details.Call<string>("getInstallReferrer") ?? "";
                    _state = InstallReferrerState.Done;
                    Close();
                }
                catch (Exception e)
                {
                    Fail(e.Message);
                }
            }

            public void onInstallReferrerServiceDisconnected()
            {
                if (_state == InstallReferrerState.Working)
                    Fail("disconnected");
            }
        }
#endif
    }
}
