using System;
#if UNITY_ANDROID && !UNITY_EDITOR
using Unity.Notifications.Android;
#endif

namespace com.Plapamaru.Shared.Notifications
{
    public enum NotificationPermission
    {
        NotAsked,
        Pending,
        Allowed,
        Denied,
        Blocked
    }

    public static class LocalNotifications
    {
        private static string _channelId;
#if UNITY_ANDROID && !UNITY_EDITOR
        private static PermissionRequest _request;
#endif

        public static bool IsSupported
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        public static void Init(string channelId, string channelName, string channelDescription)
        {
            _channelId = channelId;
#if UNITY_ANDROID && !UNITY_EDITOR
            AndroidNotificationCenter.RegisterNotificationChannel(new AndroidNotificationChannel(channelId, channelName, channelDescription, Importance.Default));
#endif
        }

        public static NotificationPermission Permission
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                if (_request != null && _request.Status == PermissionStatus.RequestPending)
                    return NotificationPermission.Pending;
                return AndroidNotificationCenter.UserPermissionToPost switch
                {
                    PermissionStatus.Allowed => NotificationPermission.Allowed,
                    PermissionStatus.NotRequested => NotificationPermission.NotAsked,
                    PermissionStatus.RequestPending => NotificationPermission.Pending,
                    PermissionStatus.NotificationsBlockedForApp => NotificationPermission.Blocked,
                    _ => NotificationPermission.Denied
                };
#else
                return NotificationPermission.Allowed;
#endif
            }
        }

        public static bool CanAskAgain
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return AndroidNotificationCenter.ShouldShowPermissionToPostRationale;
#else
                return false;
#endif
            }
        }

        public static void RequestPermission()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_request == null || _request.Status != PermissionStatus.RequestPending)
                _request = new PermissionRequest();
#endif
        }

        public static void OpenSettings()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            AndroidNotificationCenter.OpenNotificationSettings();
#endif
        }

        public static void Schedule(string title, string text, DateTime fireTimeUtc, string smallIcon = null, string largeIcon = null, string data = null)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            var notification = new AndroidNotification(title, text, DateTime.SpecifyKind(fireTimeUtc, DateTimeKind.Utc))
            {
                SmallIcon = string.IsNullOrEmpty(smallIcon) ? null : smallIcon,
                LargeIcon = string.IsNullOrEmpty(largeIcon) ? null : largeIcon,
                ShowTimestamp = true,
                IntentData = data ?? string.Empty
            };
            AndroidNotificationCenter.SendNotification(notification, _channelId);
#endif
        }

        public static bool TryGetOpened(out int id, out string data)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            var opened = AndroidNotificationCenter.GetLastNotificationIntent();
            id = opened?.Id ?? 0;
            data = opened?.Notification.IntentData;
            return opened != null;
#else
            id = 0;
            data = null;
            return false;
#endif
        }

        public static void CancelAll()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            AndroidNotificationCenter.CancelAllNotifications();
#endif
        }
    }
}
