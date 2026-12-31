using System;
using UnityEngine;

namespace com.Plapamaru.Shared.Utilities
{
    public class ProcessExit
    {
        public string Reason { get; private set; }
        public string Detail { get; private set; }
        public int Status { get; private set; }
        public bool Foreground { get; private set; }
        public int MemoryMb { get; private set; }

        public static ProcessExit FirstAfter(DateTime utc)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var version = new AndroidJavaClass("android.os.Build$VERSION");
                if (version.GetStatic<int>("SDK_INT") < 30)
                    return null;
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var manager = activity.Call<AndroidJavaObject>("getSystemService", "activity");
                using var exits = manager.Call<AndroidJavaObject>("getHistoricalProcessExitReasons", Application.identifier, 0, 0);
                var after = new DateTimeOffset(utc).ToUnixTimeMilliseconds();
                for (var i = exits.Call<int>("size") - 1; i >= 0; i--)
                {
                    using var exit = exits.Call<AndroidJavaObject>("get", i);
                    if (exit.Call<long>("getTimestamp") >= after && exit.Call<string>("getProcessName") == Application.identifier)
                        return From(exit);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Process exit not read: {e.Message}");
            }
#endif
            return null;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private const int ForegroundImportance = 100;

        private static readonly string[] Reasons =
        {
            "unknown", "exit_self", "signaled", "low_memory", "crash", "crash_native", "anr", "initialization_failure", "permission_change",
            "excessive_resources", "user_requested", "user_stopped", "dependency_died", "other", "freezer", "package_state_change", "package_updated"
        };

        private static ProcessExit From(AndroidJavaObject exit)
        {
            var reason = exit.Call<int>("getReason");
            var detail = exit.Call<string>("getDescription");
            return new ProcessExit
            {
                Reason = reason >= 0 && reason < Reasons.Length ? Reasons[reason] : $"reason_{reason}",
                Detail = string.IsNullOrEmpty(detail) ? null : detail,
                Status = exit.Call<int>("getStatus"),
                Foreground = exit.Call<int>("getImportance") <= ForegroundImportance,
                MemoryMb = (int)(exit.Call<long>("getRss") / 1024)
            };
        }
#endif
    }
}
