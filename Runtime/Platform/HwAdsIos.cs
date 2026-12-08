#if UNITY_IOS && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;

namespace Jlyt.HwAds.Platform
{
    /// <summary>
    /// iOS implementation. [DllImport("__Internal")] forwards to HwAdsInterface.m which drives
    /// HwAdsFramework (HwAds singleton). Native close callbacks arrive through UnitySendMessage
    /// on the "HwAdsBridge" GameObject handled by <see cref="HwAdsIosHost"/>.
    /// </summary>
    internal sealed class HwAdsIos : IHwAdsPlatform
    {
        // ---------- native entry points (must match HwAdsInterface.m) ----------

        [DllImport("__Internal")] static extern void initHwSDK(int serverURL, bool isFirebase, bool isABTestOpen, bool isMerge);
        [DllImport("__Internal")] static extern int tryShowHwInterRequest(long requestId);
        [DllImport("__Internal")] [return: MarshalAs(UnmanagedType.I1)] static extern bool isHwInterAdLoaded();
        [DllImport("__Internal")] static extern int tryShowHwRewardRequest(string rewardTag, long requestId);
        [DllImport("__Internal")] [return: MarshalAs(UnmanagedType.I1)] static extern bool isHwRewardAdLoaded();
        [DllImport("__Internal")] static extern IntPtr copyHwFirebaseABTestValue();
        [DllImport("__Internal")] static extern void freeHwFirebaseABTestValue(IntPtr value);
        [DllImport("__Internal")] static extern void hwAnalyticsPurchase(string dollars, string currency, string productId, string productName, int purchaseType, string orderId, string purchaseToken);
        [DllImport("__Internal")] static extern void adJustEvent(string token);
        [DllImport("__Internal")] static extern void adJustEventWithParam(string token, string stamp, string session, string version);
        [DllImport("__Internal")] static extern void firebaseEvent(string eventName, string eventKey, string eventValue);
        [DllImport("__Internal")] static extern void addTaId(string id);
        [DllImport("__Internal")] static extern void setRemoveAdsStatus(bool value);
        [DllImport("__Internal")] static extern void trackRewardButtonClick(string value);

        public void Init(HwAdsSdkConfig cfg)
        {
            HwAdsIosHost.EnsureCreated();
            initHwSDK(cfg.gameBrainIdIos, cfg.useFirebase, cfg.abTestOpen, cfg.isMergeProduct);
        }

        public void SetUserId(string userId)
        {
            // Not wired through the native bridge on iOS; kept as a semantic no-op.
        }

        // ---------- rewarded -------------------------------------------------

        public bool IsRewardReady => isHwRewardAdLoaded();

        public void ShowReward(string placement, Action<HwAdsShowResult> completed) =>
            HwAdsIosHost.EnsureCreated().Show(HwAdsAdType.Rewarded, placement,
                id => tryShowHwRewardRequest(placement, id), completed);

        public bool IsInterstitialReady => isHwInterAdLoaded();

        public void ShowInterstitial(Action<HwAdsShowResult> completed) =>
            HwAdsIosHost.EnsureCreated().Show(HwAdsAdType.Interstitial, string.Empty,
                tryShowHwInterRequest, completed);

        public string GetFirebaseABTestValue()
        {
            IntPtr nativeValue = copyHwFirebaseABTestValue();
            if (nativeValue == IntPtr.Zero)
                return null;

            try
            {
                string value = Marshal.PtrToStringUTF8(nativeValue);
                return string.IsNullOrWhiteSpace(value) ? null : value;
            }
            finally
            {
                freeHwFirebaseABTestValue(nativeValue);
            }
        }

        // ---------- tracking / reporting --------------------------------------

        public void TrackRewardButtonClick(string slot) => trackRewardButtonClick(slot);
        public void SetAdsRemoved(bool removed) => setRemoveAdsStatus(removed);

        public void ReportPurchase(HwAdsPurchase p)
        {
            hwAnalyticsPurchase(p.number ?? "", p.currency ?? "", p.productId ?? "",
                p.productName ?? "", p.purchaseType, p.orderId ?? "", p.purchaseToken ?? "");
        }

        public void TrackAdjust(string token, string category, string action, string label)
        {
            adJustEvent(token);
        }

        public void TrackAdjustWithParams(string token, string timestamp, string session, string version)
        {
            adJustEventWithParam(token, timestamp, session, version);
        }

        public void TrackFirebase(string eventName, string key, string value)
        {
            firebaseEvent(eventName, key, value);
        }

        public void LinkThinkingAnalyticsId(string distinctId)
        {
            addTaId(distinctId);
        }
    }
}
#endif
