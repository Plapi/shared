using System;
using System.Globalization;
using System.Runtime.InteropServices;
using UnityEngine;

namespace com.Plapamaru.Shared.Region
{
    public static class DeviceRegion
    {
        private static readonly string[] MilesPerHourCountries =
        {
            "US", "PR", "GU", "VI", "AS", "MP", "UM",
            "GB", "IM", "JE", "GG",
            "AI", "AG", "BS", "BZ", "VG", "KY", "DM", "FK", "GD", "MS", "KN", "LC", "VC", "SH", "TC",
            "LR", "MH", "FM", "PW", "WS"
        };

        private static readonly string[] PrivacyConsentCountries =
        {
            "AT", "BE", "BG", "HR", "CY", "CZ", "DK", "EE", "FI", "FR", "DE", "GR", "HU", "IE", "IT", "LV", "LT", "LU",
            "MT", "NL", "PL", "PT", "RO", "SK", "SI", "ES", "SE",
            "IS", "LI", "NO",
            "GB", "IM", "JE", "GG", "GI",
            "CH"
        };

        private static readonly string[] LeftHandTrafficCountries =
        {
            "GB", "IE", "IM", "JE", "GG", "MT", "CY",
            "IN", "PK", "BD", "LK", "NP", "BT", "MV", "JP", "TH", "MY", "SG", "BN", "ID", "TL", "HK", "MO",
            "AU", "NZ", "PG", "FJ", "SB", "TO", "WS", "KI", "NR", "TV", "CK", "NU", "NF", "CX", "CC", "PN", "TK",
            "ZA", "NA", "BW", "ZW", "ZM", "MW", "MZ", "TZ", "KE", "UG", "LS", "SZ", "MU", "SC", "SH",
            "JM", "BB", "TT", "BS", "GY", "SR", "AG", "DM", "GD", "KN", "LC", "VC", "AI", "BM", "KY", "MS", "TC", "VG", "VI", "FK"
        };

        private static string _countryCode;

        public static string CountryCode => _countryCode ??= Detect() ?? string.Empty;

        public static bool UsesMilesPerHour => UsesMilesPerHourIn(CountryCode);

        public static bool NeedsPrivacyConsent => NeedsPrivacyConsentIn(CountryCode);

        public static bool IsUnitedStates => IsUnitedStatesIn(CountryCode);

        public static bool DrivesOnLeft => DrivesOnLeftIn(CountryCode);

        public static bool UsesMilesPerHourIn(string countryCode)
        {
            return !string.IsNullOrEmpty(countryCode) && Array.IndexOf(MilesPerHourCountries, countryCode.ToUpperInvariant()) >= 0;
        }

        public static bool NeedsPrivacyConsentIn(string countryCode)
        {
            return string.IsNullOrEmpty(countryCode) || Array.IndexOf(PrivacyConsentCountries, countryCode.ToUpperInvariant()) >= 0;
        }

        public static bool DrivesOnLeftIn(string countryCode)
        {
            return !string.IsNullOrEmpty(countryCode) && Array.IndexOf(LeftHandTrafficCountries, countryCode.ToUpperInvariant()) >= 0;
        }

        public static bool IsUnitedStatesIn(string countryCode)
        {
            return string.Equals(countryCode, "US", StringComparison.OrdinalIgnoreCase);
        }

        private static string Detect()
        {
#if UNITY_IOS && !UNITY_EDITOR
            string native = Normalize(PlapamaruRegion_CountryCode());
            if (native != null)
                return native;
#elif UNITY_ANDROID && !UNITY_EDITOR
            string native = Android.CountryCode();
            if (native != null)
                return native;
#elif UNITY_EDITOR_OSX
            string native = MacLocale.CountryCode();
            if (native != null)
                return native;
#endif
            return FromCulture();
        }

        private static string FromCulture()
        {
            try
            {
                string name = CultureInfo.CurrentCulture.Name;
                return string.IsNullOrEmpty(name) ? null : Normalize(new RegionInfo(name).TwoLetterISORegionName);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private static string Normalize(string code)
        {
            code = code?.Trim();
            return code is { Length: 2 } && char.IsLetter(code[0]) && char.IsLetter(code[1]) ? code.ToUpperInvariant() : null;
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern string PlapamaruRegion_CountryCode();
#endif

#if UNITY_EDITOR_OSX
        private static class MacLocale
        {
            public static string CountryCode()
            {
                try
                {
                    using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("defaults", "read -g AppleLocale")
                    {
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    });
                    string locale = process.StandardOutput.ReadToEnd().Trim();
                    process.WaitForExit(1000);
                    return Parse(locale);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"macOS region unavailable: {e.Message}");
                    return null;
                }
            }

            private static string Parse(string locale)
            {
                int region = locale.IndexOf("rg=", StringComparison.Ordinal);
                if (region >= 0 && locale.Length >= region + 5)
                    return Normalize(locale.Substring(region + 3, 2));

                int separator = locale.IndexOf('_');
                return separator >= 0 && locale.Length >= separator + 3 ? Normalize(locale.Substring(separator + 1, 2)) : null;
            }
        }
#endif

#if UNITY_ANDROID && !UNITY_EDITOR
        private static class Android
        {
            public static string CountryCode()
            {
                try
                {
                    using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                    using var telephony = activity.Call<AndroidJavaObject>("getSystemService", "phone");
                    if (telephony != null)
                    {
                        string code = Normalize(telephony.Call<string>("getSimCountryIso")) ?? Normalize(telephony.Call<string>("getNetworkCountryIso"));
                        if (code != null)
                            return code;
                    }

                    using var localeClass = new AndroidJavaClass("java.util.Locale");
                    using var locale = localeClass.CallStatic<AndroidJavaObject>("getDefault");
                    return Normalize(locale.Call<string>("getCountry"));
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"Device region unavailable: {e.Message}");
                    return null;
                }
            }
        }
#endif
    }
}
