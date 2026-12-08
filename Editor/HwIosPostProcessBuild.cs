#if UNITY_IOS
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;
using UnityEngine;

namespace Jlyt.HwAds.Editor
{
    /// <summary>
    /// iOS Xcode post-build integration for the settings listed in the official "iOS SDK 接入步骤
    /// (Unity2019 后)" document: Info.plist keys, SKAdNetworkItems, and copying the per-project
    /// GoogleService-Info.plist / AppLovin-Settings.plist / hw-services.plist into the Xcode project.
    ///
    /// Opt-in: only runs when <see cref="HwIosBuildConfig.AssetPath"/> exists in the host project.
    /// callbackOrder 300 runs after game-side post-processors (e.g. EazyGF IOSetting uses 100), so the
    /// values written here win when both are present.
    /// </summary>
    public sealed class HwIosPostProcessBuild : IPostprocessBuildWithReport
    {
        public int callbackOrder => 300;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS)
            {
                return;
            }

            var cfg = HwIosBuildConfig.Load();
            if (cfg == null)
            {
                Debug.Log("[Jlyt.HwAds] iOS build config not found (" + HwIosBuildConfig.AssetPath +
                          "): Info.plist automation / per-project plist copy skipped.");
                return;
            }

            if (!cfg.enabled)
            {
                Debug.Log("[Jlyt.HwAds] iOS build config disabled: Info.plist automation / plist copy skipped.");
                return;
            }

            HwIosBuildApplier.Apply(report.summary.outputPath, cfg);
        }
    }

    /// <summary>Pure(ish) Xcode project mutations, exposed separately so they can be exercised by tests.</summary>
    public static class HwIosBuildApplier
    {
        static readonly string[] PerProjectPlists = HwIosBuildConfig.PerProjectPlistNames;

        /// <summary>System frameworks required by the official iOS integration doc §6.3.</summary>
        static readonly string[] SystemFrameworks =
        {
            "AdServices.framework",
            "AdSupport.framework",
            "StoreKit.framework",
            "CoreTelephony.framework",
            "WebKit.framework",
            "AppTrackingTransparency.framework",
            "CoreGraphics.framework",
            "Foundation.framework",
            "UIKit.framework",
            "QuartzCore.framework",
            "MobileCoreServices.framework",
            "AVFoundation.framework",
            "AudioToolbox.framework",
            "CoreMedia.framework",
            "CoreMotion.framework",
            "MessageUI.framework",
            "SystemConfiguration.framework",
            "SafariServices.framework",
        };

        /// <summary>System libraries required by the official iOS integration doc §6.3.</summary>
        static readonly string[] SystemLibraries =
        {
            "libbz2.tbd",
            "libresolv.9.tbd",
            "libc++abi.tbd",
            "libsqlite3.tbd",
            "libz.tbd",
        };

        /// <summary>Dynamic frameworks the doc asks to set to Embed &amp; Sign (§6.4).</summary>
        static readonly string[] DocumentedDynamicFrameworks =
        {
            "AdSurgeSDK.framework",
            "ALAdSurgeCustomAdapter.framework",
            "AdjustOdmPlugin.framework",
            "AdjustSdk.framework",
            "AdjustSigSdk.framework",
            "AppLovinSDK.framework",
            "HyprMX.framework",
            "InMobiSDK.framework",
            "MolocoSDK.framework",
            "OMSDK_Pubmatic.framework",
            "OpenWrapSDK.framework",
            "OMSDK_Appodeal.framework",
        };

        public static void Apply(string projectPath, HwIosBuildConfig cfg)
        {
            if (cfg == null)
            {
                throw new ArgumentNullException(nameof(cfg));
            }

            if (string.IsNullOrEmpty(projectPath) || !Directory.Exists(projectPath))
            {
                Debug.LogError("[Jlyt.HwAds] iOS post-build: Xcode project folder not found: " + projectPath);
                return;
            }

            var log = new List<string>();
            string infoPlist = Path.Combine(projectPath, "Info.plist");
            ApplyInfoPlist(infoPlist, cfg, log);

            if (cfg.copyPerProjectPlists)
            {
                CopyPerProjectPlists(projectPath, log);
            }

            ApplyXcodeSettings(projectPath, cfg, log);

            if (cfg.verifyEmbeddedFrameworks)
            {
                VerifyTargetPhases(projectPath, cfg.addSystemFrameworks, log);
            }

            Debug.Log("[Jlyt.HwAds] iOS post-build applied (" + cfg.GetType().Name + "):\n" + string.Join("\n", log.ToArray()));
        }

        static void ApplyXcodeSettings(string projectPath, HwIosBuildConfig cfg, List<string> log)
        {
            string pbxPath = PBXProject.GetPBXProjectPath(projectPath);
            if (!File.Exists(pbxPath))
            {
                Debug.LogError("[Jlyt.HwAds] iOS post-build: project.pbxproj not found: " + pbxPath);
                return;
            }

            var project = new PBXProject();
            project.ReadFromFile(pbxPath);
            string mainTarget = project.GetUnityMainTargetGuid();
            string frameworkTarget = project.GetUnityFrameworkTargetGuid();

            bool changed = false;
            if (cfg.ensureObjCLinkerFlag)
            {
                bool mainChanged = EnsureObjC(project, mainTarget);
                bool frameworkChanged = EnsureObjC(project, frameworkTarget);
                if (mainChanged || frameworkChanged)
                {
                    log.Add("Xcode: ensured -ObjC linker flag");
                }

                changed |= mainChanged || frameworkChanged;
            }

            if (cfg.addSystemFrameworks)
            {
                int added = AddMissingSystemLibraries(project, frameworkTarget, log);
                changed |= added > 0;
            }

            if (changed)
            {
                project.WriteToFile(pbxPath);
            }
        }

        static bool EnsureObjC(PBXProject project, string targetGuid)
        {
            if (string.IsNullOrEmpty(targetGuid))
            {
                return false;
            }

            string flags = project.GetBuildPropertyForAnyConfig(targetGuid, "OTHER_LDFLAGS");
            if (!string.IsNullOrEmpty(flags) && flags.Contains("-ObjC"))
            {
                return false;
            }

            project.AddBuildProperty(targetGuid, "OTHER_LDFLAGS", "-ObjC");
            return true;
        }

        static int AddMissingSystemLibraries(PBXProject project, string targetGuid, List<string> log)
        {
            if (string.IsNullOrEmpty(targetGuid))
            {
                return 0;
            }

            var phases = new HwXcodeBuildPhases(project);
            int added = 0;
            foreach (string name in SystemFrameworks)
            {
                if (phases.IsLinked(targetGuid, name))
                {
                    continue;
                }

                project.AddFrameworkToProject(targetGuid, name, IsWeakFramework(name));
                log.Add("Xcode: linked " + name + (IsWeakFramework(name) ? " (weak)" : ""));
                added++;
            }

            foreach (string name in SystemLibraries)
            {
                if (phases.IsLinked(targetGuid, name))
                {
                    continue;
                }

                string sdkPath = "usr/lib/" + name;
                string guid = project.FindFileGuidByRealPath(sdkPath, PBXSourceTree.Sdk);
                if (string.IsNullOrEmpty(guid))
                    guid = project.AddFile(sdkPath, "Frameworks/" + name, PBXSourceTree.Sdk);
                project.AddFileToBuild(targetGuid, guid);
                log.Add("Xcode: linked " + name);
                added++;
            }

            if (added == 0)
            {
                log.Add("Xcode: system frameworks already linked");
            }

            return added;
        }

        static bool IsWeakFramework(string name)
        {
            // Introduced after Unity's default iOS deployment target, so weak-link them.
            return name == "AdServices.framework" ||
                   name == "AdSupport.framework" ||
                   name == "AppTrackingTransparency.framework";
        }

        static void VerifyTargetPhases(string projectPath, bool checkSystemLinks, List<string> log)
        {
            string pbxPath = PBXProject.GetPBXProjectPath(projectPath);
            if (!File.Exists(pbxPath))
                return;

            var issues = CollectTargetPhaseIssues(pbxPath, checkSystemLinks);
            foreach (string issue in issues)
            {
                log.Add("WARNING: " + issue);
                Debug.LogWarning("[Jlyt.HwAds] " + issue);
            }

            if (issues.Count == 0)
                log.Add("Xcode: target Link / Embed & Sign checks passed for present HWSDK frameworks");
        }

        public static List<string> CollectTargetPhaseIssues(string pbxPath, bool checkSystemLinks = true)
        {
            var project = new PBXProject();
            project.ReadFromFile(pbxPath);
            var phases = new HwXcodeBuildPhases(project);
            string app = project.GetUnityMainTargetGuid();
            string unity = project.GetUnityFrameworkTargetGuid();
            var issues = new List<string>();
            string exportRoot = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(pbxPath)));
            var sourcePaths = project.GetRealPathsOfAllFiles(PBXSourceTree.Source);

            if (checkSystemLinks)
            {
                foreach (string name in SystemFrameworks.Concat(SystemLibraries))
                {
                    if (!phases.IsLinked(unity, name))
                        issues.Add("UnityFramework does not link " + name + ".");
                }
            }

            foreach (string name in DocumentedDynamicFrameworks.Where(phases.HasReference))
            {
                if (!phases.IsLinked(unity, name))
                    issues.Add("UnityFramework does not link " + name + ".");

                // Some releases ship a static variant of a documented framework.
                var paths = sourcePaths.Where(path => Path.GetFileName(path) == name).ToArray();
                if (paths.Length > 0 && paths.All(path => IsStaticFramework(Path.Combine(exportRoot, path))))
                    continue;

                bool[] signed = phases.EmbeddedSignFlags(app, name).ToArray();
                if (signed.Length == 0)
                    issues.Add("Unity-iPhone does not embed " + name + " in its Frameworks destination.");
                else if (signed.Length != 1 || !signed[0])
                    issues.Add("Unity-iPhone must embed " + name + " once with CodeSignOnCopy.");
            }
            return issues;
        }

        static bool IsStaticFramework(string folder)
        {
            string binary = Path.Combine(folder, Path.GetFileNameWithoutExtension(folder));
            if (!File.Exists(binary))
                return false;

            try
            {
                using var reader = new BinaryReader(File.OpenRead(binary));
                if (IsArchive(reader, 0))
                    return true;

                // A universal static framework contains an ar archive in every slice.
                reader.BaseStream.Position = 0;
                uint magic = ReadBigEndian(reader);
                if (magic != 0xcafebabe && magic != 0xcafebabf)
                    return false;

                bool fat64 = magic == 0xcafebabf;
                uint count = ReadBigEndian(reader);
                int entrySize = fat64 ? 32 : 20;
                if (count == 0 || count > (reader.BaseStream.Length - 8) / entrySize)
                    return false;

                for (int i = 0; i < count; i++)
                {
                    reader.BaseStream.Position = 16L + i * (long)entrySize;
                    long offset = ReadBigEndian(reader);
                    if (fat64)
                        offset = (offset << 32) | ReadBigEndian(reader);
                    if (!IsArchive(reader, offset))
                        return false;
                }
                return true;
            }
            catch (IOException)
            {
                return false;
            }
        }

        static uint ReadBigEndian(BinaryReader reader) =>
            ((uint)reader.ReadByte() << 24) | ((uint)reader.ReadByte() << 16) |
            ((uint)reader.ReadByte() << 8) | reader.ReadByte();

        static bool IsArchive(BinaryReader reader, long offset)
        {
            if (offset < 0 || offset > reader.BaseStream.Length - 8)
                return false;
            reader.BaseStream.Position = offset;
            return Encoding.ASCII.GetString(reader.ReadBytes(8)) == "!<arch>\n";
        }

        /// <summary>Info.plist only, used by the post-build step and by tests.</summary>
        public static void ApplyInfoPlist(string infoPlistPath, HwIosBuildConfig cfg)
        {
            ApplyInfoPlist(infoPlistPath, cfg, new List<string>());
        }

        static void ApplyInfoPlist(string infoPlistPath, HwIosBuildConfig cfg, List<string> log)
        {
            if (!File.Exists(infoPlistPath))
            {
                Debug.LogError("[Jlyt.HwAds] iOS post-build: Info.plist not found: " + infoPlistPath);
                return;
            }

            var plist = new PlistDocument();
            plist.ReadFromString(File.ReadAllText(infoPlistPath, Encoding.UTF8));
            PlistElementDict root = plist.root;
            if (root == null)
            {
                Debug.LogError("[Jlyt.HwAds] iOS post-build: Info.plist root is not a dictionary.");
                return;
            }

            if (cfg.allowArbitraryLoads)
            {
                PlistElementDict ats;
                if (root.values.TryGetValue("NSAppTransportSecurity", out PlistElement existing) &&
                    existing is PlistElementDict existingDict)
                {
                    ats = existingDict;
                }
                else
                {
                    ats = root.CreateDict("NSAppTransportSecurity");
                }

                ats.SetBoolean("NSAllowsArbitraryLoads", true);
                log.Add("Info.plist: NSAppTransportSecurity.NSAllowsArbitraryLoads = true");
            }

            if (!string.IsNullOrEmpty(cfg.gadApplicationIdentifier))
            {
                root.SetString("GADApplicationIdentifier", cfg.gadApplicationIdentifier.Trim());
                log.Add("Info.plist: GADApplicationIdentifier = " + cfg.gadApplicationIdentifier.Trim());
            }
            else
            {
                Debug.LogWarning("[Jlyt.HwAds] iOS post-build: GADApplicationIdentifier is empty in " +
                                 HwIosBuildConfig.AssetPath + "; AdMob may fail to initialize.");
            }

            root.SetBoolean("GADIsAdManagerApp", true);

            if (!string.IsNullOrEmpty(cfg.attDescription))
            {
                root.SetString("NSUserTrackingUsageDescription", cfg.attDescription);
                log.Add("Info.plist: NSUserTrackingUsageDescription set");
            }

            if (cfg.setGoogleAnalyticsDefaults)
            {
                root.SetBoolean("GOOGLE_ANALYTICS_DEFAULT_ALLOW_ANALYTICS_STORAGE", cfg.allowAnalyticsStorage);
                root.SetBoolean("GOOGLE_ANALYTICS_DEFAULT_ALLOW_AD_STORAGE", cfg.allowAdStorage);
                root.SetBoolean("GOOGLE_ANALYTICS_DEFAULT_ALLOW_AD_USER_DATA", cfg.allowAdUserData);
                root.SetBoolean("GOOGLE_ANALYTICS_DEFAULT_ALLOW_AD_PERSONALIZATION_SIGNALS",
                    cfg.allowAdPersonalizationSignals);
                log.Add("Info.plist: GOOGLE_ANALYTICS_DEFAULT_ALLOW_* consent defaults written");
            }

            int added = MergeSkAdNetwork(root, cfg.extraSkAdNetworkIdentifiers);
            log.Add("Info.plist: SKAdNetworkItems +" + added + " (module list " +
                    HwSdkSkAdNetworkItems.Ids.Length + ")");

            File.WriteAllText(infoPlistPath, plist.WriteToString(), new UTF8Encoding(false));
        }

        static int MergeSkAdNetwork(PlistElementDict root, IEnumerable<string> extraIds)
        {
            PlistElementArray array;
            if (root.values.TryGetValue("SKAdNetworkItems", out PlistElement existing) &&
                existing is PlistElementArray existingArray)
            {
                array = existingArray;
            }
            else
            {
                array = root.CreateArray("SKAdNetworkItems");
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (PlistElement element in array.values)
            {
                if (element is PlistElementDict dict &&
                    dict.values.TryGetValue("SKAdNetworkIdentifier", out PlistElement idValue) &&
                    idValue is PlistElementString idString)
                {
                    seen.Add(idString.value);
                }
                else if (element is PlistElementString plain)
                {
                    seen.Add(plain.value);
                }
            }

            int added = 0;
            foreach (string raw in EnumerateIds(extraIds))
            {
                string id = Normalize(raw);
                if (id == null || !seen.Add(id))
                {
                    continue;
                }

                PlistElementDict entry = array.AddDict();
                entry.SetString("SKAdNetworkIdentifier", id);
                added++;
            }

            return added;
        }

        static IEnumerable<string> EnumerateIds(IEnumerable<string> extraIds)
        {
            foreach (string id in HwSdkSkAdNetworkItems.Ids)
            {
                yield return id;
            }

            if (extraIds == null)
            {
                yield break;
            }

            foreach (string id in extraIds)
            {
                yield return id;
            }
        }

        static string Normalize(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }

            string id = raw.Trim();
            return id.IndexOf('.') >= 0 ? id : id + ".skadnetwork";
        }

        static void CopyPerProjectPlists(string projectPath, List<string> log)
        {
            var copied = new List<string>();
            foreach (string name in PerProjectPlists)
            {
                string src = FindProjectFile(name);
                if (src == null)
                {
                    log.Add("plist: missing " + name + " (expected Assets/" + name +
                            " or Assets/Plugins/iOS/" + name + ")");
                    continue;
                }

                string dst = Path.Combine(projectPath, name);
                if (!File.Exists(dst))
                {
                    File.Copy(src, dst);
                    log.Add("plist: copied " + name);
                }
                else
                {
                    log.Add("plist: already present " + name);
                }

                copied.Add(name);
            }

            if (copied.Count == 0)
            {
                return;
            }

            string pbxPath = PBXProject.GetPBXProjectPath(projectPath);
            if (!File.Exists(pbxPath))
            {
                Debug.LogError("[Jlyt.HwAds] iOS post-build: project.pbxproj not found: " + pbxPath);
                return;
            }

            var project = new PBXProject();
            project.ReadFromFile(pbxPath);
            string mainTarget = project.GetUnityMainTargetGuid();

            bool changed = false;
            foreach (string name in copied)
            {
                string guid = project.FindFileGuidByProjectPath(name);
                if (!string.IsNullOrEmpty(guid))
                {
                    continue;
                }

                guid = project.AddFile(name, name, PBXSourceTree.Source);
                project.AddFileToBuild(mainTarget, guid);
                changed = true;
                log.Add("Xcode: added " + name + " to the main target");
            }

            if (changed)
            {
                project.WriteToFile(pbxPath);
            }
        }

        static string FindProjectFile(string name)
        {
            string[] candidates =
            {
                Path.Combine(Application.dataPath, name),
                Path.Combine(Application.dataPath, "Plugins/iOS", name),
            };

            foreach (string path in candidates)
            {
                if (File.Exists(path))
                {
                    return path;
                }
            }

            return null;
        }
    }
}
#endif
