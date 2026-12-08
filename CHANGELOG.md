# com.jlyt.hwsdk

- Initial release skeleton. Unified C# API `Jlyt.HwAds`.
- Baseline alignment targets:
  - Android: upstream hwads **9.8.82** (jar + maven dependency manifest, minSdk 24).
  - iOS: upstream HwAds **9.8.83** (framework bundle imported out-of-band).

## Upstream version log (module changelog template)

### 0.12.1 — 2026-12-08
- Android diagnostics check Manifest permissions and application metadata by XML name and location. Gradle template sync installs the Crashlytics plugin for the root and launcher and preserves an existing version.
- iOS export checks framework links on UnityFramework and checks dynamic framework copies and CodeSignOnCopy on the main app. Confirmed static archives only need a link.
- Rewarded and interstitial presentation requests finish once. Structured results distinguish unavailable, failure, and close, and include native error details when available.
- Android retains at most one listener per format and releases its business callback on completion. iOS tags native messages with a request ID and drains late close callbacks after playback failure before accepting another request of the same format.
- Added Android/iOS Firebase experiment lookup via `GetFirebaseABTestValue()`. Unsupported platforms or an unset experiment return null.
- Removed raw purchase, Adjust, Firebase event parameters, and user IDs from bridge logs.
- Reinstall the native bridges when testing this checkout. The managed and native bridge files must be updated together.

### 0.12.0 — 2026-12-07
- iOS 出包自动化补齐官方文档 §6.2/§6.3/§6.4：
  - 确保主 Target 与 UnityFramework 的 `OTHER_LDFLAGS` 含 `-ObjC`；
  - 补 §6.3 系统库：`AdServices` / `AdSupport` / `StoreKit` / `CoreTelephony` / `WebKit` /
    `AppTrackingTransparency` / `MobileCoreServices` / `MessageUI` / `SafariServices`，以及
    `libbz2` / `libresolv.9` / `libc++abi` / `libsqlite3` / `libz.tbd`；已存在则跳过；
  - 校验 §6.4 动态库是否在 `Embed Frameworks`，缺失只告警（不改工程）；
  - `HwAdsIosConfig.json` 新增 `ensureObjCLinkerFlag` / `addSystemFrameworks` / `verifyEmbeddedFrameworks` 开关与窗口 UI。
- 仍未做：§7 Swift 桥接、§2.3 dSYM 上传、§5.3 ATT 多语言文案。

### 0.11.1 — 2026-12-07
- 修复：`HwAdsIosConfig.json` 的读写改用 `Application.dataPath` 绝对路径（不再依赖出包时的工作目录）。
- 配置窗口改用 `HwIosBuildConfig.Exists` / `FullPath`，避免相对路径在 `RevealInFinder`/存在性判断上的歧义。

### 0.11.0 — 2026-12-07
- 新增 iOS 出包自动化（可选，opt-in）：`Editor/HwIosPostProcessBuild.cs`（`IPostprocessBuildWithReport`，callbackOrder 300）
  按 `Assets/Editor/HwAdsIosConfig.json` 在导出 Xcode 后写入 Info.plist（ATS / GADApplicationIdentifier /
  GADIsAdManagerApp / ATT 文案 / 四个 GA 默认同意 / SKAdNetworkItems）并把
  `GoogleService-Info.plist`、`AppLovin-Settings.plist`、`hw-services.plist` 拷入工程主 Target。
- 内置 258 条 SKAdNetwork 标识（来源：官方 iOS 接入文档），配置可追加，合并去重、幂等。
- 新增 `Window/JLYTSDK → iOS 出包配置…` 窗口（`HwIosBuildConfigWindow`），诊断增加配置/plist 缺失检查。
- 说明：`-ObjC`、§6.3 系统库、§7 Swift 桥接仍不在本模块自动处理范围内。
- 发布 tag 改为语义化版本 `v0.11.0`（此前 `hw-9.8.82` 仍指 0.10.0）。

### 0.10.0 — 2026-12-02
- Android 基线 9.8.68 → **9.8.82**：替换 `hwads_9.8.82.jar`（minSdk 24 不变）；依赖清单按官方 9.8.82 demo 更新
  （applovin 13.7.0、bidmachine 3.8.0.1、chartboost 9.14.1.1、fyber 8.5.1.0、google 25.5.0.0、facebook 6.22.0.1、
  ironsource 9.7.0.0.0、moloco 4.14.0.0、mintegral 17.2.21.0、bytedance 8.4.0.5.0、unityads 4.21.0.1、vungle 7.7.9.1、
  inmobi 11.5.1.0、bigo 6.1.0.0、adsurge 2.0.1.1、adjust 5.8.1、Firebase BOM 34.18.0；新增 pubmatic 5.4.1.0）；
  仓库新增 tapjoy / pubmatic；AppLovin Quality 插件 5.12.14。
- Android 桥接修复：监听接口自 9.8.68 起就有抽象方法 `onAdRevenuePaid(double)`，代理类未实现会在收益回调时抛
  `AbstractMethodError`；本次补齐，并接入 9.8.82 的 `onRewardedVideoLoadFailure(int,string)` 错误码回调。
- iOS 基线 9.8.75 → **9.8.83**：`initHwSDK` 增加 `isFirebase/isABTestOpen/isMerge` 三参；delegate 改为带错误码的
  `hwAdsRewardedVideoLoadFailWithErrorCode:` / `hwAdsRewardedVideoPlayFailWithErrorCode:` /
  `hwAdsInterstitialFailToShowWithErrorCode:`；新增激励/插屏收益回调。
- 新增统一 C# 事件 `HwAdsSdk.Instance.AdRevenuePaid` / `AdFailed`（load/show/playback + error code）；
  `HwAdsSdkConfig` 新增 `useFirebase` / `abTestOpen` / `isMergeProduct`（iOS 初始化用）。
- 检测/一键更新/导入工具的版本常量与窗口文案同步到 9.8.82（tag `hw-9.8.82`）/ iOS 9.8.83。
- Gradle 托管段兼容：begin 标记改为按前缀匹配，升级后工程里旧的 `(upstream 9.8.68)` 标记仍能被识别并重写；
  修复 legacy `//hwads need add ... //hwads need add end` 区域被误判（end 行也包含 begin 子串）导致迁移失败。
- iOS 导入工具会删除 `Assets/Plugins/iOS/HwAdsNative/V*` 里的旧版本目录，避免 Unity 同时链接两版 framework。

### 0.9.9 — 2026-09-03
- 依赖清单按官方接入文档(9.8.68 change)修正：facebook-adapter 6.22.0.0、moloco-adapter 4.11.0.0、unityads-adapter 4.20.0.0、adjust-android/Google-lvl 5.8.0。
- baseProjectTemplate 的插件 classpath(AppLovin Quality 5.12.11 / google-services 4.4.0)纳入模块托管段：Sync/一键更新/自动同步都会写入；诊断校验托管段与版本。
- IsLand 模板同步更新（mainTemplate 托管段 + baseProject 托管段）。
### 0.9.8 — 2026-09-03
- 修复 git 依赖编译：补提交 `Editor/HwAdmobIdWindow.cs.meta` 与 `Editor/HwAppLovinKeyWindow.cs.meta`。缺失 .meta 会使 Unity 2022.3 将这两个 Editor 源排除出程序集编译，导致 `HwSdkWindow.cs` 引用报 CS0103（git 形态新接入工程必现）。

### 0.9.9 — 2026-09-03
- 依赖清单按官方接入文档(9.8.68 change)修正：facebook-adapter 6.22.0.0、moloco-adapter 4.11.0.0、unityads-adapter 4.20.0.0、adjust-android/Google-lvl 5.8.0。
- baseProjectTemplate 的插件 classpath(AppLovin Quality 5.12.11 / google-services 4.4.0)纳入模块托管段：Sync/一键更新/自动同步都会写入；诊断校验托管段与版本。
- IsLand 模板同步更新（mainTemplate 托管段 + baseProject 托管段）。
### 0.9.8 — 2026-09-03
- 依赖清单对齐官方 9.8.68 文档：`dependencies` 补齐 `implementation 'com.google.firebase:firebase-analytics'`（随 BOM 34.9.0，与 firebase-crashlytics 并列）；IsLand mainTemplate 托管段同步更新。
### 0.9.7 — 2026-09-03
- 新增 Android 工具“设置 AppLovin Key”：把每工程自己的 Key 写入 launcherTemplate.gradle 的 applovin{apiKey}（显示时脱敏）。
- 检测新增“launcherTemplate · AppLovin Key（每工程）”行：读取/校验/脱敏展示，行内可直接“设置”。

### 0.9.6 — 2026-09-03
- 新增 Android 工具“设置 AdMob / Ad Manager App ID”：把每工程自己的 `ca-app-pub-…~…` 写入 `AndroidManifest.xml` 的 `com.google.android.gms.ads.APPLICATION_ID`。
- 检测新增“AndroidManifest · AdMob APP_ID（每工程）”行：显示当前值并校验格式，行内可直接“设置”。

### 0.9.5 — 2026-09-03
- 修复“始终提示可更新”：本地 UPM 短哈希与 GitHub 完整 SHA 的比较改为前 8 位前缀匹配；file:/Local 开发引用不再误报，检测/一键更新仅对 git 引用生效并给出提示。
- 一键更新健壮性：git 模式且有新版时才执行，先清旧缓存与 lock 再 Resolve，由自动同步在重载后重写文件。
- 窗口布局优化：工具改为两列紧凑卡片；检测分组可折叠；行内“状态文字/修复按钮”；顶部平台徽章与更新卡片；缺失/建议逐项高亮与处理提示。

### 0.9.4 — 2026-09-03
- 自动同步：域加载后比较“上次已同步的模块版本”与当前解析版本，变化时自动重装三份桥源并同步 gradle 托管段（模块即唯一权威，生成文件直接覆盖）。
- 更新检测：窗口新增“检测更新 / 一键更新”。
  - 检测：本地模块提交 vs 远端标签 hw-9.8.68；上游 artwl Android/iOS 官方最新 vs 模块基线。
  - 一键更新：有新版时清除旧包缓存并重新解析，编辑器重载后由自动同步完成桥源/托管段重写。
- 桥源误报修复：比较改为忽略 CRLF/LF 与 BOM；检测按当前平台只看本平台文件（Android 只看 java，iOS 只看 h/m）。
- 窗口：检测行支持内联“修复”按钮；信息展示优化。

### 0.9.3 — 2026-09-03
- 菜单迁移：`Window → JLYTSDK` 打开统一管理窗口（替代原 `Tools/Jlyt/HwSDK` 子菜单）。
- 窗口按当前构建平台只显示对应工具（Android/iOS），并展示操作说明；
- 打开窗口自动执行“SDK 所需内容检测”，缺失/建议项以红/黄标记并给出修复提示（含 AndroidManifest 必填项、配置文件、minSdk、托管段、桥源、iOS framework、JDK/NDK 建议）；
- 文档入口点击直达浏览器（GitHub README 与接入升级 SOP）。

### 0.9.2 — 2026-09-03
- Unity 兼容策略明确并写入 README/SOP/Diagnostics：支持 **2022.3 LTS 与 Unity 6000+**；2022.3 以下不支持（package.json `unity: 2022.3`）。
- Diagnostics 输出编辑器版本 + 支持矩阵（`Editor: Unity xxxx (supported / NOT SUPPORTED below Unity 2022.3)`）。
- README 增加兼容矩阵与「升级到 Unity 6000 核对清单」。

### hw-9.8.68 / 0.9.1
- First module baseline. Migrated from in-project integration (IsLand).
- Unified API replaces per-platform `HwAdsBridge` (Android) / `HwAdsBridge`+`HwAdsInterface` (iOS).
- Known upstream deltas vs 9.8.59 folded into the manifest:
  - jar `hwads_9.8.68.jar`, minSdk 24
  - `com.applovin:applovin-sdk:13.6.3`, various adapter bumps, `adjust-android:5.7.0` (+ google-lvl)
  - init SDK call carries the 6-argument form (see Java bridge).

## Migration notes for consumers
- Old global classes (`HwAdsBridge`, `HwInterListener`, `HwRewardListener`) are gone; use `Jlyt.HwAds.HwAdsSdk.Instance`.
- Event tables (TA / Adjust tokens, business events) stay in the game project.
