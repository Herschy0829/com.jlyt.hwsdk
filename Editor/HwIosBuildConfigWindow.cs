using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Jlyt.HwAds.Editor
{
    /// <summary>Editor UI for <see cref="HwIosBuildConfig"/> (Info.plist keys + per-project plist copy).</summary>
    public sealed class HwIosBuildConfigWindow : EditorWindow
    {
        HwIosBuildConfig _cfg;
        string _extraText = "";
        string _status = "";
        Vector2 _scroll;

        public static void Open()
        {
            var win = GetWindow<HwIosBuildConfigWindow>(true, "HWSDK · iOS 构建配置", true);
            win.minSize = new Vector2(540, 600);
            win.Reload();
        }

        void OnEnable()
        {
            Reload();
        }

        void Reload()
        {
            _cfg = HwIosBuildConfig.Load();
            if (_cfg == null)
            {
                _cfg = new HwIosBuildConfig();
                _status = "尚未创建配置；点击“保存”后启用 iOS 出包自动化。";
            }
            else
            {
                _status = "已加载 " + HwIosBuildConfig.AssetPath;
            }

            _extraText = string.Join("\n", _cfg.extraSkAdNetworkIdentifiers ?? new string[0]);
        }

        void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            EditorGUILayout.HelpBox(
                "iOS 出包时由 HwIosPostProcessBuild 自动执行：\n" +
                "• 写 Info.plist：ATS、GADApplicationIdentifier、GADIsAdManagerApp、ATT 描述、GA 默认同意、SKAdNetworkItems（内置 258 条 + 追加）\n" +
                "• 拷贝 GoogleService-Info.plist / AppLovin-Settings.plist / hw-services.plist 到 Xcode 工程并加入主 Target\n\n" +
                "仅当 " + HwIosBuildConfig.AssetPath + " 存在且 enabled=true 时执行；已有自研 iOS 后处理的工程可先不创建。",
                MessageType.Info);

            EditorGUILayout.Space();
            _cfg.enabled = EditorGUILayout.ToggleLeft("启用 iOS 出包自动化", _cfg.enabled);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Info.plist", EditorStyles.boldLabel);
            _cfg.gadApplicationIdentifier = EditorGUILayout.TextField(
                new GUIContent("GADApplicationIdentifier", "ca-app-pub-XXXXXXXXX~XXXXXXXXX（找运营要，每工程不同）"),
                _cfg.gadApplicationIdentifier ?? "");

            EditorGUILayout.LabelField("NSUserTrackingUsageDescription（ATT 文案）");
            _cfg.attDescription = EditorGUILayout.TextArea(_cfg.attDescription ?? "", GUILayout.Height(48));

            _cfg.allowArbitraryLoads = EditorGUILayout.ToggleLeft(
                "ATS：NSAllowsArbitraryLoads = true", _cfg.allowArbitraryLoads);

            EditorGUILayout.Space();
            _cfg.setGoogleAnalyticsDefaults = EditorGUILayout.ToggleLeft(
                "写入 GA 默认同意（GOOGLE_ANALYTICS_DEFAULT_ALLOW_*）", _cfg.setGoogleAnalyticsDefaults);
            using (new EditorGUI.DisabledScope(!_cfg.setGoogleAnalyticsDefaults))
            {
                EditorGUI.indentLevel++;
                _cfg.allowAnalyticsStorage = EditorGUILayout.ToggleLeft("ANALYTICS_STORAGE", _cfg.allowAnalyticsStorage);
                _cfg.allowAdStorage = EditorGUILayout.ToggleLeft("AD_STORAGE", _cfg.allowAdStorage);
                _cfg.allowAdUserData = EditorGUILayout.ToggleLeft("AD_USER_DATA", _cfg.allowAdUserData);
                _cfg.allowAdPersonalizationSignals = EditorGUILayout.ToggleLeft(
                    "AD_PERSONALIZATION_SIGNALS", _cfg.allowAdPersonalizationSignals);
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Xcode 构建设置", EditorStyles.boldLabel);
            _cfg.ensureObjCLinkerFlag = EditorGUILayout.ToggleLeft(
                "确保 -ObjC（UnityFramework / 主 Target）", _cfg.ensureObjCLinkerFlag);
            _cfg.addSystemFrameworks = EditorGUILayout.ToggleLeft(
                "补 §6.3 系统库（AdServices/AdSupport/StoreKit 等 + .tbd）", _cfg.addSystemFrameworks);
            _cfg.verifyEmbeddedFrameworks = EditorGUILayout.ToggleLeft(
                "校验动态库的 UnityFramework 链接，以及主 App 的 Embed & Sign（仅告警）", _cfg.verifyEmbeddedFrameworks);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("每工程 plist 拷贝", EditorStyles.boldLabel);
            _cfg.copyPerProjectPlists = EditorGUILayout.ToggleLeft(
                "拷贝 3 个 plist 到 Xcode 工程", _cfg.copyPerProjectPlists);
            EditorGUILayout.HelpBox(
                "源文件查找顺序：Assets/<文件名> → Assets/Plugins/iOS/<文件名>。\n" +
                "缺失时只在构建日志里告警，不会中断出包。", MessageType.None);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("追加 SKAdNetwork（每行一条，可省略 .skadnetwork 后缀）", EditorStyles.boldLabel);
            _extraText = EditorGUILayout.TextArea(_extraText, GUILayout.Height(72));
            EditorGUILayout.LabelField(
                "内置 " + HwSdkSkAdNetworkItems.Ids.Length + " 条；此处仅用于补充新渠道。",
                EditorStyles.miniLabel);

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("保存", GUILayout.Height(28)))
                {
                    Save();
                }

                if (GUILayout.Button("重新加载", GUILayout.Height(28)))
                {
                    Reload();
                }

                if (!HwIosBuildConfig.Exists && GUILayout.Button("创建默认配置", GUILayout.Height(28)))
                {
                    HwIosBuildConfig.CreateTemplate();
                    Reload();
                }
            }

            if (HwIosBuildConfig.Exists && GUILayout.Button("在文件夹中显示配置"))
            {
                EditorUtility.RevealInFinder(HwIosBuildConfig.FullPath);
            }

            EditorGUILayout.Space();
            if (!string.IsNullOrEmpty(_status))
            {
                EditorGUILayout.HelpBox(_status, MessageType.None);
            }

            EditorGUILayout.EndScrollView();
        }

        void Save()
        {
            _cfg.extraSkAdNetworkIdentifiers = (_extraText ?? "")
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => s.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            HwIosBuildConfig.Save(_cfg);
            _status = "已保存 " + HwIosBuildConfig.AssetPath + "（下次 iOS 出包生效）";
        }
    }
}
