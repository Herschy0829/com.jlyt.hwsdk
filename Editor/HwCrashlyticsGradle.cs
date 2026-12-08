using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Jlyt.HwAds.Editor
{
    internal static class HwCrashlyticsGradle
    {
        internal const string BasePath = "Assets/Plugins/Android/baseProjectTemplate.gradle";
        internal const string LauncherPath = "Assets/Plugins/Android/launcherTemplate.gradle";
        const string Plugin = "com.google.firebase.crashlytics";
        const string Version = "3.0.7";
        const string PluginId = @"['""]com\.google\.firebase\.crashlytics['""]";
        const string AndroidApp = @"['""]com\.android\.application['""]";
        const string Id = @"\bid\s*\(?\s*";
        const string Apply = @"\bapply\s+plugin\s*:\s*";

        // Preserve offsets and quoted URLs while removing commented-out declarations.
        static string ActiveText(string text) => Regex.Replace(text,
            @"'[^'\r\n]*'|""[^""\r\n]*""|//[^\r\n]*|/\*[\s\S]*?\*/",
            match => match.Value.StartsWith("/", StringComparison.Ordinal)
                ? Regex.Replace(match.Value, @"[^\r\n]", " ") : match.Value);

        internal static bool HasRootPlugin(string text) =>
            Regex.IsMatch(ActiveText(text), Id + PluginId + @"\s*\)?\s+version\b") ||
            Regex.IsMatch(ActiveText(text), @"\bclasspath\s*\(?\s*['""]com\.google\.firebase:firebase-crashlytics-gradle:");

        internal static bool HasLauncherPlugin(string text) =>
            Regex.IsMatch(ActiveText(text), Apply + PluginId) ||
            Regex.IsMatch(ActiveText(text), Id + PluginId +
                @"(?!(?:\s|\))*(?:version\s*['""][^'""\r\n]+['""]\s*)?apply\s+false\b)");

        internal static string EnsureRootPlugin(string text)
        {
            if (HasRootPlugin(text))
                return text;

            string newline = text.Contains("\r\n") ? "\r\n" : "\n";
            Match plugins = Regex.Match(ActiveText(text), @"(?m)^\s*plugins\s*\{");
            if (plugins.Success)
                return text.Insert(plugins.Index + plugins.Length, newline + "    id '" + Plugin + "' version '" + Version + "' apply false");

            return "buildscript {" + newline +
                   "    repositories { google(); mavenCentral() }" + newline +
                   "    dependencies { classpath 'com.google.firebase:firebase-crashlytics-gradle:" + Version + "' }" + newline +
                   "}" + newline + newline + text;
        }

        internal static string EnsureLauncherPlugin(string text)
        {
            if (HasLauncherPlugin(text))
                return text;

            string newline = text.Contains("\r\n") ? "\r\n" : "\n";
            string code = ActiveText(text);
            Match android = Regex.Match(code, @"(?m)^[ \t]*" + Apply + AndroidApp + @"[^\r\n]*");
            if (android.Success)
                return text.Insert(android.Index + android.Length, newline + "apply plugin: '" + Plugin + "'");

            if (Regex.IsMatch(code, Id + PluginId))
                return text + newline + "apply plugin: '" + Plugin + "'" + newline;

            Match plugins = Regex.Match(code, @"(?m)^\s*plugins\s*\{");
            if (plugins.Success && Regex.IsMatch(code, Id + AndroidApp))
                return text.Insert(plugins.Index + plugins.Length, newline + "    id '" + Plugin + "'");

            return null;
        }

        internal static List<string> CollectIssues(string root = BasePath, string launcher = LauncherPath)
        {
            var issues = new List<string>();
            if (!File.Exists(root) || !HasRootPlugin(File.ReadAllText(root)))
                issues.Add("Crashlytics Gradle plugin is not declared with a version on the root build.");
            if (!File.Exists(launcher) || !HasLauncherPlugin(File.ReadAllText(launcher)))
                issues.Add("Crashlytics Gradle plugin is not applied in launcher.");
            return issues;
        }
    }
}
