using System.Collections.Generic;

namespace Jlyt.HwAds.Editor
{
    /// <summary>
    /// Single source of truth for the supported upstream version:
    /// jar name, minSdk, gradle dependency block, maven repositories.
    /// Bump these when upgrading the SDK (keep data aligned with the official release's build.gradle).
    /// </summary>
    public static class HwSdkVersions
    {
        public const string PackageName = "com.jlyt.hwsdk";

        // ---- upstream -----------------------------------------------------
        public const string UpstreamVersion = "9.8.82";
        public const string JarFileName = "hwads_9.8.82.jar";
        public const int MinSdkVersion = 24;

        // ---- gradle markers (content between markers is module-managed) ------
        public const string BeginMarkerPrefix = "// ==== com.jlyt.hwsdk managed begin";
        public const string BeginMarker = BeginMarkerPrefix + " (upstream " + UpstreamVersion + ") ====";
        public const string EndMarker = "// ==== com.jlyt.hwsdk managed end ====";
        public const string LegacyBegin = "//hwads need add";
        public const string LegacyEnd = "//hwads need add end";
        public const string LegacyEndAlt = "//end";

        /// <summary>Lines injected inside the dependencies {} block of mainTemplate.gradle.</summary>
        public static readonly string[] MainDependencyLines =
        {
            "coreLibraryDesugaring \"com.android.tools:desugar_jdk_libs:2.0.4\"",
            "implementation 'androidx.appcompat:appcompat:1.4.1'",
            "implementation 'androidx.constraintlayout:constraintlayout:2.1.3'",
            "implementation 'androidx.annotation:annotation:1.6.0'",
            "implementation 'com.applovin:applovin-sdk:13.7.0'",
            "implementation 'com.applovin.mediation:bidmachine-adapter:3.8.0.1'",
            "implementation 'com.applovin.mediation:chartboost-adapter:9.14.1.1'",
            "implementation 'com.google.android.gms:play-services-base:16.1.0'",
            "implementation 'com.applovin.mediation:fyber-adapter:8.5.1.0'",
            "implementation 'com.applovin.mediation:google-adapter:25.5.0.0'",
            "implementation 'com.applovin.mediation:google-ad-manager-adapter:25.5.0.0'",
            "implementation 'com.applovin.mediation:facebook-adapter:6.22.0.1'",
            "implementation 'com.squareup.picasso:picasso:2.8'",
            "implementation 'androidx.recyclerview:recyclerview:1.1.0'",
            "implementation 'com.applovin.mediation:ironsource-adapter:9.7.0.0.0'",
            "implementation 'com.applovin.mediation:moloco-adapter:4.14.0.0'",
            "implementation 'com.applovin.mediation:mintegral-adapter:17.2.21.0'",
            "implementation 'com.applovin.mediation:bytedance-adapter:8.4.0.5.0'",
            "implementation 'com.applovin.mediation:unityads-adapter:4.21.0.1'",
            "implementation 'com.applovin.mediation:vungle-adapter:7.7.9.1'",
            "implementation 'com.applovin.mediation:inmobi-adapter:11.5.1.0'",
            "implementation 'com.applovin.mediation:bigoads-adapter:6.1.0.0'",
            "implementation 'com.hyprmx.android:HyprMX-Max:6.4.6.0'",
            "implementation 'com.hyprmx.android:HyprMX-SDK:6.4.6'",
            "implementation 'com.adsurge.sdk:adapter-for-max:2.0.1.1'",
            "implementation 'com.applovin.mediation:pubmatic-adapter:5.4.1.0'",
            "implementation 'com.adjust.sdk:adjust-android:5.8.1'",
            "implementation 'com.adjust.sdk:adjust-android-google-lvl:5.8.1'",
            "implementation 'com.google.android.gms:play-services-analytics:18.0.2'",
            "implementation 'com.android.installreferrer:installreferrer:2.2'",
            "implementation 'com.android.support:multidex:1.0.3'",
            "implementation platform('com.google.firebase:firebase-bom:34.18.0')",
            "implementation 'com.google.firebase:firebase-crashlytics'",
            "implementation 'com.google.firebase:firebase-analytics'",
        };

        /// <summary>Lines injected inside every maven repositories {} block that carries the legacy hwads markers.</summary>
        public static readonly string[] RepositoryLines =
        {
            "maven { url 'https://artifactory.bidmachine.io/bidmachine' }",
            "maven { url 'https://cboost.jfrog.io/artifactory/chartboost-ads/' }",
            "maven { url 'https://android-sdk.is.com' }",
            "maven { url 'https://artifact.bytedance.com/repository/pangle' }",
            "maven { url 'https://s3.amazonaws.com/smaato-sdk-releases/' }",
            "maven { url 'https://dl-maven-android.mintegral.com/repository/mbridge_android_sdk_oversea' }",
            "maven { url 'https://sdk.tapjoy.com' }",
            "maven { url 'https://repo.pubmatic.com/artifactory/public-repos' }",
        };

        public static IEnumerable<string> MainDependenciesBlock()
        {
            yield return BeginMarker;
            foreach (var line in MainDependencyLines)
            {
                yield return line;
            }
            yield return EndMarker;
        }

        /// <summary>Marker-wrapped canonical maven repository block for settingsTemplate.gradle.</summary>
        public static IEnumerable<string> SettingsBlockLines()
        {
            yield return BeginMarker;
            foreach (var line in RepositoryLines)
            {
                yield return line;
            }
            yield return EndMarker;
        }
        /// <summary>Plugin classpath versions written into baseProjectTemplate.gradle (upstream versioned).</summary>
        public const string AppLovinQualityPluginClasspath = "com.applovin.quality:AppLovinQualityServiceGradlePlugin:5.12.14";
        public const string GoogleServicesPluginClasspath = "com.google.gms:google-services:4.4.0";

        public static IEnumerable<string> BaseClasspathBlock()
        {
            yield return BeginMarker;
            yield return "classpath \"" + AppLovinQualityPluginClasspath + "\"";
            yield return "classpath '" + GoogleServicesPluginClasspath + "'";
            yield return EndMarker;
        }

    }
}
