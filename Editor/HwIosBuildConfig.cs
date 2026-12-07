using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Jlyt.HwAds.Editor
{
    /// <summary>
    /// Per-project iOS build configuration consumed by <see cref="HwIosPostProcessBuild"/>.
    /// Stored as plain JSON at <see cref="AssetPath"/> so it can be reviewed/committed per game.
    /// The post-build step only runs when this file exists (opt-in): projects that already handle
    /// these Xcode settings in their own pipeline are left untouched.
    /// </summary>
    [Serializable]
    public sealed class HwIosBuildConfig
    {
        public const string AssetPath = "Assets/Editor/HwAdsIosConfig.json";
        public const string DefaultAttDescription =
            "This only uses device info for less annoying, more relevant ads.";

        /// <summary>Absolute path (Unity's current directory is not guaranteed inside post-build code).</summary>
        public static string FullPath => Path.Combine(Application.dataPath, "Editor", "HwAdsIosConfig.json");

        public static bool Exists => File.Exists(FullPath);

        /// <summary>Per-project plists copied into the Xcode project by the post-build step.</summary>
        public static readonly string[] PerProjectPlistNames =
        {
            "GoogleService-Info.plist",
            "AppLovin-Settings.plist",
            "hw-services.plist",
        };

        public bool enabled = true;

        [Tooltip("AdMob iOS App ID: ca-app-pub-XXXXXXXXX~XXXXXXXXX (from the operator).")]
        public string gadApplicationIdentifier = "";

        [Tooltip("NSUserTrackingUsageDescription text (iOS 14.5+ ATT prompt).")]
        public string attDescription = DefaultAttDescription;

        [Tooltip("Writes NSAppTransportSecurity/NSAllowsArbitraryLoads = true.")]
        public bool allowArbitraryLoads = true;

        [Tooltip("Writes the four GOOGLE_ANALYTICS_DEFAULT_ALLOW_* consent defaults.")]
        public bool setGoogleAnalyticsDefaults = true;

        public bool allowAnalyticsStorage = true;
        public bool allowAdStorage = true;
        public bool allowAdUserData = true;
        public bool allowAdPersonalizationSignals = true;

        [Tooltip("Copies GoogleService-Info.plist / AppLovin-Settings.plist / hw-services.plist into the Xcode project.")]
        public bool copyPerProjectPlists = true;

        [Tooltip("Ensures OTHER_LDFLAGS contains -ObjC on the app and UnityFramework targets.")]
        public bool ensureObjCLinkerFlag = true;

        [Tooltip("Adds the system frameworks / .tbd libraries required by the official iOS integration doc.")]
        public bool addSystemFrameworks = true;

        [Tooltip("Logs a warning when one of the documented dynamic frameworks is not in the Embed Frameworks phase.")]
        public bool verifyEmbeddedFrameworks = true;

        [Tooltip("Additional SKAdNetwork identifiers, merged with the module's bundled list.")]
        public string[] extraSkAdNetworkIdentifiers = new string[0];

        public static HwIosBuildConfig Load()
        {
            if (!Exists)
            {
                return null;
            }

            try
            {
                string json = File.ReadAllText(FullPath, Encoding.UTF8);
                var cfg = JsonUtility.FromJson<HwIosBuildConfig>(json);
                if (cfg == null)
                {
                    Debug.LogError("[Jlyt.HwAds] iOS build config is empty/invalid: " + AssetPath);
                    return null;
                }

                if (cfg.extraSkAdNetworkIdentifiers == null)
                {
                    cfg.extraSkAdNetworkIdentifiers = new string[0];
                }

                return cfg;
            }
            catch (Exception e)
            {
                Debug.LogError("[Jlyt.HwAds] failed to read iOS build config " + AssetPath + ": " + e.Message);
                return null;
            }
        }

        public static void Save(HwIosBuildConfig cfg)
        {
            if (cfg == null)
            {
                return;
            }

            EnsureFolder(Path.GetDirectoryName(AssetPath));
            File.WriteAllText(FullPath, JsonUtility.ToJson(cfg, true), new UTF8Encoding(false));
            AssetDatabase.ImportAsset(AssetPath, ImportAssetOptions.ForceUpdate);
            Debug.Log("[Jlyt.HwAds] saved iOS build config: " + AssetPath);
        }

        /// <summary>Creates the config with defaults when missing; returns false when it already existed.</summary>
        public static bool CreateTemplate()
        {
            if (Exists)
            {
                return false;
            }

            Save(new HwIosBuildConfig());
            return true;
        }

        static void EnsureFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            string parent = Path.GetDirectoryName(folder);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }

            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
