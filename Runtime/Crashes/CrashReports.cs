using System;
using System.Collections.Generic;
using Firebase;
using Firebase.Crashlytics;
using Firebase.Extensions;
using UnityEngine;

namespace com.Plapamaru.Shared.Crashes
{
    public static class CrashReports
    {
        public enum StartState { Idle, Working, Ready, Failed }

        private const int EarlyLogLimit = 50;

        private static readonly Dictionary<string, string> Keys = new Dictionary<string, string>();
        private static readonly Queue<string> EarlyLogs = new Queue<string>();
        private static string _userId;

        public static StartState State { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            State = StartState.Idle;
            Keys.Clear();
            EarlyLogs.Clear();
            _userId = null;
        }

        public static void Start(bool exceptionsAreFatal = false)
        {
            if (State != StartState.Idle)
                return;
            State = StartState.Working;
            FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.IsCanceled || task.Result != DependencyStatus.Available)
                {
                    Fail(task.IsFaulted ? task.Exception?.GetBaseException().Message : task.IsCanceled ? "cancelled" : task.Result.ToString());
                    return;
                }
                try
                {
                    if (FirebaseApp.DefaultInstance == null)
                    {
                        Fail("no Firebase app");
                        return;
                    }
                    Crashlytics.ReportUncaughtExceptionsAsFatal = exceptionsAreFatal;
                    Crashlytics.IsCrashlyticsCollectionEnabled = true;
                    State = StartState.Ready;
                    if (_userId != null)
                        Crashlytics.SetUserId(_userId);
                    foreach (var pair in Keys)
                        Crashlytics.SetCustomKey(pair.Key, pair.Value);
                    while (EarlyLogs.Count > 0)
                        Crashlytics.Log(EarlyLogs.Dequeue());
                }
                catch (Exception exception)
                {
                    Fail(exception.Message);
                }
            });
        }

        public static void SetUser(string userId)
        {
            if (string.IsNullOrEmpty(userId) || userId == _userId)
                return;
            _userId = userId;
            if (State == StartState.Ready)
                Crashlytics.SetUserId(userId);
        }

        public static void SetKey(string key, string value)
        {
            if (string.IsNullOrEmpty(key) || value == null || Keys.TryGetValue(key, out var current) && current == value)
                return;
            Keys[key] = value;
            if (State == StartState.Ready)
                Crashlytics.SetCustomKey(key, value);
        }

        public static void Log(string message)
        {
            if (string.IsNullOrEmpty(message) || State == StartState.Failed)
                return;
            if (State == StartState.Ready)
            {
                Crashlytics.Log(message);
                return;
            }
            EarlyLogs.Enqueue(message);
            if (EarlyLogs.Count > EarlyLogLimit)
                EarlyLogs.Dequeue();
        }

        public static void Report(Exception exception)
        {
            if (exception != null && State == StartState.Ready)
                Crashlytics.LogException(exception);
        }

        private static void Fail(string reason)
        {
            State = StartState.Failed;
            EarlyLogs.Clear();
            Debug.LogWarning($"CrashReports: Crashlytics is off ({reason})");
        }
    }
}
