using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Jlyt.HwAds.Editor
{
    internal static class HwAndroidManifestChecks
    {
        static readonly XNamespace Android = "http://schemas.android.com/apk/res/android";
        static readonly XNamespace Tools = "http://schemas.android.com/tools";
        const string PhoneState = "android.permission.READ_PHONE_STATE";
        internal const string ManifestPath = "Assets/Plugins/Android/AndroidManifest.xml";

        internal static List<string> CollectIssues(string path, bool merged = false)
        {
            var issues = new List<string>();
            if (!File.Exists(path))
            {
                issues.Add("Manifest file is missing: " + path);
                return issues;
            }

            XElement manifest;
            try
            {
                using var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
                manifest = XDocument.Load(reader).Root;
            }
            catch (XmlException exception)
            {
                issues.Add("Invalid AndroidManifest.xml at line " + exception.LineNumber + ".");
                return issues;
            }

            if (manifest?.Name != "manifest")
            {
                issues.Add("AndroidManifest.xml must have a <manifest> root.");
                return issues;
            }

            var permissions = manifest.Elements().Where(element =>
                element.Name == "uses-permission" || element.Name == "uses-permission-sdk-23").ToList();
            foreach (string name in new[] { "android.permission.INTERNET", "android.permission.ACCESS_NETWORK_STATE",
                         "com.google.android.gms.permission.AD_ID" })
            {
                if (!permissions.Any(element => (string)element.Attribute(Android + "name") == name && !IsRemoved(element)))
                    issues.Add("Missing active permission " + name + ".");
            }

            var phone = permissions.Where(element => (string)element.Attribute(Android + "name") == PhoneState).ToList();
            if (phone.Any(element => !IsRemoved(element)))
                issues.Add(PhoneState + " is declared. The HWSDK integration calls for its removal.");
            if (!merged && !phone.Any(element => element.Name == "uses-permission" &&
                    (string)element.Attribute(Tools + "node") == "remove" && element.Attribute(Tools + "selector") == null))
                issues.Add("Add a <uses-permission> entry for " + PhoneState + " with tools:node=\"remove\".");

            var app = manifest.Element("application");
            if (app == null)
            {
                issues.Add("Missing <application> in AndroidManifest.xml.");
                return issues;
            }

            if ((string)app.Attribute(Android + "networkSecurityConfig") != "@xml/network_security_config")
                issues.Add("Set application android:networkSecurityConfig to @xml/network_security_config.");

            CheckMeta(app, "com.google.android.gms.version",
                value => value == "@integer/google_play_services_version" ||
                         (merged && int.TryParse(value, out int version) && version > 0), issues);
            CheckMeta(app, "com.google.android.gms.ads.APPLICATION_ID",
                value => value != null && Regex.IsMatch(value, @"^ca-app-pub-[0-9]+~[0-9]+$"), issues);
            CheckMeta(app, "com.google.android.gms.ads.AD_MANAGER_APP", value => value == "true", issues);

            foreach (string suffix in new[] { "analytics_storage", "ad_storage", "ad_user_data", "ad_personalization_signals" })
            {
                CheckMeta(app, "google_analytics_default_allow_" + suffix,
                    value => value == "true" || value == "false", issues);
            }
            return issues;
        }

        static bool IsRemoved(XElement element) => (string)element.Attribute(Tools + "node") == "remove";

        static void CheckMeta(XElement app, string name, System.Func<string, bool> isValid, List<string> issues)
        {
            var entries = app.Elements("meta-data")
                .Where(element => (string)element.Attribute(Android + "name") == name && !IsRemoved(element)).ToList();
            if (entries.Count != 1 || !isValid((string)entries[0].Attribute(Android + "value")))
                issues.Add("Expected one application <meta-data> entry with a valid android:value for " + name + ".");
        }
    }
}
