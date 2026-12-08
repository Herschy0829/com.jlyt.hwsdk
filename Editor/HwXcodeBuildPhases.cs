#if UNITY_IOS
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor.iOS.Xcode;

namespace Jlyt.HwAds.Editor
{
    // Unity exposes target/phase GUIDs, but not build-file membership or copy attributes.
    // Inspect Unity's normalized serialization and follow the GUIDs instead of PBX comments.
    internal sealed class HwXcodeBuildPhases
    {
        const string GuidPattern = "[0-9A-Fa-f]{24}";
        static readonly Regex Objects = new Regex(
            @"(?m)^\t\t(?<id>" + GuidPattern + @")[ \t]*(?:/\*[^\r\n]*?\*/[ \t]*)?=[ \t]*\{(?<body>[^\r\n]*?)\};[ \t]*\r?$|" +
            @"(?ms)^\t\t(?<id>" + GuidPattern + @")[ \t]*(?:/\*[^\r\n]*?\*/[ \t]*)?=[ \t]*\{\r?\n(?<body>.*?)^\t\t\};[ \t]*\r?$");

        readonly PBXProject _project;
        readonly Dictionary<string, string> _objects;
        readonly Dictionary<string, string> _fileNames = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<string, string> _buildFiles = new Dictionary<string, string>(StringComparer.Ordinal);

        internal HwXcodeBuildPhases(PBXProject project)
        {
            _project = project;
            _objects = Objects.Matches(project.WriteToString()).Cast<Match>()
                .ToDictionary(match => match.Groups["id"].Value, match => match.Groups["body"].Value, StringComparer.Ordinal);

            foreach (var entry in _objects)
            {
                string type = Property(entry.Value, "isa");
                if (type == "PBXFileReference")
                    _fileNames[entry.Key] = Path.GetFileName(Property(entry.Value, "path"));
                else if (type == "PBXBuildFile")
                    _buildFiles[entry.Key] = Property(entry.Value, "fileRef");
            }
        }

        internal bool HasReference(string name) => _fileNames.Values.Contains(name, StringComparer.Ordinal);

        internal bool IsLinked(string target, string name) =>
            Entries(target, "PBXFrameworksBuildPhase", name).Any();

        internal IEnumerable<bool> EmbeddedSignFlags(string target, string name) =>
            Entries(target, "PBXCopyFilesBuildPhase", name).Select(body =>
                Regex.IsMatch(body, @"\bATTRIBUTES\s*=\s*\([^)]*\bCodeSignOnCopy\b"));

        IEnumerable<string> Entries(string target, string type, string name)
        {
            if (string.IsNullOrEmpty(target))
                yield break;

            foreach (string phaseId in _project.GetAllBuildPhasesForTarget(target))
            {
                if (!_objects.TryGetValue(phaseId, out string phase) || Property(phase, "isa") != type)
                    continue;

                // Xcode dstSubfolderSpec 10 is the Frameworks directory of the app bundle.
                if (type == "PBXCopyFilesBuildPhase" &&
                    (Property(phase, "dstSubfolderSpec") != "10" || Property(phase, "dstPath") != string.Empty))
                    continue;

                var files = Regex.Match(phase, @"\bfiles\s*=\s*\((?<ids>[^)]*)\);");
                string ids = Regex.Replace(files.Groups["ids"].Value, @"/\*[\s\S]*?\*/", "");
                foreach (Match id in Regex.Matches(ids, GuidPattern))
                {
                    if (_buildFiles.TryGetValue(id.Value, out string fileId) &&
                        _fileNames.TryGetValue(fileId, out string fileName) && fileName == name)
                        yield return _objects[id.Value];
                }
            }
        }

        static string Property(string body, string name)
        {
            var match = Regex.Match(body, @"\b" + name + @"\s*=\s*(?:""(?<value>[^""]*)""|(?<value>[^\s;]+))");
            return match.Groups["value"].Value;
        }
    }
}
#endif
