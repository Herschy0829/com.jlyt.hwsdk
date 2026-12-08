using System;
using UnityEngine;

namespace Jlyt.HwAds.Platform
{
    /// <summary>Editor / unsupported platform: no native SDK, keep behavior quiet and safe (same as old #if UNITY_EDITOR branches).</summary>
    internal sealed class HwAdsEditorStub : IHwAdsPlatform
    {
        void Log(string s) => Debug.Log("[Jlyt.HwAds][Editor] " + s);

        public void Init(HwAdsSdkConfig cfg) => Log($"Init(cfg) editor stub; gbA={cfg.gameBrainIdAndroid} gbI={cfg.gameBrainIdIos}");
        public void SetUserId(string userId) => Log("SetUserId");
        public string GetFirebaseABTestValue() => null;
        public bool IsRewardReady => false;
        public void ShowReward(string placement, Action<HwAdsShowResult> completed)
        {
            Log($"ShowReward({placement}) editor stub");
            completed?.Invoke(HwAdsShowResult.Completed(placement));
        }
        public bool IsInterstitialReady => false;
        public void ShowInterstitial(Action<HwAdsShowResult> closed)
        {
            Log("ShowInterstitial editor stub");
            closed?.Invoke(HwAdsShowResult.InterstitialCompleted());
        }
        public void TrackRewardButtonClick(string slot) => Log("TrackRewardButtonClick");
        public void SetAdsRemoved(bool removed) => Log("SetAdsRemoved");
        public void ReportPurchase(HwAdsPurchase p) => Log("ReportPurchase");
        public void TrackAdjust(string token, string category, string action, string label) => Log("TrackAdjust");
        public void TrackAdjustWithParams(string token, string timestamp, string session, string version) => Log("TrackAdjustWithParams");
        public void TrackFirebase(string eventName, string key, string value) => Log("TrackFirebase");
        public void LinkThinkingAnalyticsId(string distinctId) => Log("LinkThinkingAnalyticsId");
    }
}
