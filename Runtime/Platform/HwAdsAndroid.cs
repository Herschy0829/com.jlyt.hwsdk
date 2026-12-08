#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using Jlyt.HwAds.Internal;
using UnityEngine;

namespace Jlyt.HwAds.Platform
{
    /// <summary>
    /// Android implementation. Talks to com.unity3d.player.HWAdsBridge (Java) which forwards
    /// to com.hw.hwadssdk.HwAdsInterface inside hwads_<version>.jar.
    /// At most one registered listener per format is retained for native diagnostics.
    /// </summary>
    internal sealed class HwAdsAndroid : IHwAdsPlatform
    {
        const string BridgeClass = "com.unity3d.player.HWAdsBridge";

        AndroidJavaObject _bridge;
        HwAndroidRewardProxy _rewardListener;
        HwAndroidInterstitialProxy _interListener;
        AndroidJavaObject _context;

        AndroidJavaObject Bridge => _bridge ?? (_bridge =
            new AndroidJavaClass(BridgeClass).CallStatic<AndroidJavaObject>("getInstance"));

        AndroidJavaObject Context => _context ?? (_context =
            new AndroidJavaClass("com.unity3d.player.UnityPlayer").GetStatic<AndroidJavaObject>("currentActivity"));

        public void Init(HwAdsSdkConfig cfg)
        {
            Bridge.Call("initSdk", Context, cfg.gameBrainIdAndroid, cfg.appToken);
        }

        public void SetUserId(string userId)
        {
            if (string.IsNullOrEmpty(userId))
            {
                return;
            }

            Bridge.Call("setUserId", userId);
        }

        // ---------- rewarded -------------------------------------------------

        public bool IsRewardReady => Bridge.Call<bool>("isRewardLoaded");

        public void ShowReward(string placement, Action<HwAdsShowResult> completed)
        {
            if (!IsRewardReady)
            {
                completed(HwAdsShowResult.NotReady(placement));
                return;
            }

            var listener = new HwAndroidRewardProxy(placement, completed);
            _rewardListener = listener;
            try
            {
                Bridge.Call("showRewardRequest", placement, listener);
            }
            catch
            {
                listener.Clear();
                throw;
            }
        }

        public bool IsInterstitialReady => Bridge.Call<bool>("isInterLoaded");

        public void ShowInterstitial(Action<HwAdsShowResult> completed)
        {
            if (!IsInterstitialReady)
            {
                completed(HwAdsShowResult.NotReady(string.Empty));
                return;
            }

            var listener = new HwAndroidInterstitialProxy(completed);
            _interListener = listener;
            try
            {
                Bridge.Call("showInterstitialRequest", listener);
            }
            catch
            {
                listener.Clear();
                throw;
            }
        }

        public string GetFirebaseABTestValue()
        {
            using (var sdk = new AndroidJavaClass("com.hw.hwadssdk.HwAdsInterface"))
            {
                string value = sdk.CallStatic<string>("HwFirebaseABTestValue");
                return string.IsNullOrWhiteSpace(value) ? null : value;
            }
        }

        // ---------- tracking / reporting --------------------------------------

        public void TrackRewardButtonClick(string slot) => Bridge.Call("TrackRewardButtonClick", slot);
        public void SetAdsRemoved(bool removed) => Bridge.Call("SetRemoveAdsStatus", removed);

        public void ReportPurchase(HwAdsPurchase p)
        {
            Bridge.Call("purchaseEvent", p.number ?? "", p.currency ?? "", p.purchaseToken ?? "",
                p.productId ?? "", p.purchaseType, p.orderId ?? "", p.adjustToken ?? "");
        }

        public void TrackAdjust(string token, string category, string action, string label)
        {
            Bridge.Call("adJustEvent", token ?? "", category ?? "", action ?? "", label ?? "");
        }

        public void TrackAdjustWithParams(string token, string timestamp, string session, string version)
        {
            // Android bridge has no 4-extra-param variant; fall back to the plain event.
            Debug.LogWarning("[Jlyt.HwAds] Android is using an Adjust event without extra parameters.");
            TrackAdjust(token, string.Empty, string.Empty, string.Empty);
        }

        public void TrackFirebase(string eventName, string key, string value)
        {
            Bridge.Call("firebaseEvent", eventName ?? "", key ?? "", value ?? "");
        }

        public void LinkThinkingAnalyticsId(string distinctId)
        {
            Bridge.Call("hwAdjustAddTA", distinctId ?? "", "");
        }

        // ---------- native listeners -------------------------------------------

        const string RewardJavaInterface = "com.hw.hwadssdk.HwAdsRewardVideoListener";
        const string InterJavaInterface = "com.hw.hwadssdk.HwAdsInterstitialListener";

        abstract class HwAndroidAdProxy : AndroidJavaProxy
        {
            readonly HwAdsAdType _type;
            protected readonly string Placement;
            Action<HwAdsShowResult> _completed;

            protected HwAndroidAdProxy(string javaInterface, HwAdsAdType type, string placement,
                Action<HwAdsShowResult> completed) : base(javaInterface)
            {
                _type = type;
                Placement = placement;
                _completed = completed;
            }

            protected bool IsPending => _completed != null;

            public void Clear() => _completed = null;

            protected void Finish(HwAdsShowResult result)
            {
                var callback = _completed;
                Clear();
                callback?.Invoke(result);
            }

            protected void ReportFailure(HwAdsAdStage stage, int code, string message)
            {
                if (stage != HwAdsAdStage.Load && !IsPending)
                    return;

                var error = new HwAdsAdError(_type, stage, code, message);
                HwAdsSdk.Instance.ReportAdFailure(_type, stage, code, message);
                if (stage != HwAdsAdStage.Load)
                    Finish(HwAdsShowResult.Failed(Placement, error));
            }

            protected void ReportRevenue(double revenue) =>
                HwAdsMainThread.Post(() => HwAdsSdk.Instance.ReportAdRevenue(_type, revenue));
        }

        sealed class HwAndroidRewardProxy : HwAndroidAdProxy
        {
            bool _hasReward;

            public HwAndroidRewardProxy(string placement, Action<HwAdsShowResult> completed)
                : base(RewardJavaInterface, HwAdsAdType.Rewarded, placement, completed) { }

            public void onRewardedVideoLoadSuccess() { }

            public void onRewardedVideoLoadFailure() => onRewardedVideoLoadFailure(-1, null);

            public void onRewardedVideoLoadFailure(int errorCode, string errorMessage) =>
                HwAdsMainThread.Post(() => ReportFailure(HwAdsAdStage.Load, errorCode, "rewarded load failed"));

            public void onRewardedVideoStarted() { }

            public void onRewardedVideoPlaybackError() =>
                HwAdsMainThread.Post(() => ReportFailure(HwAdsAdStage.Playback, -1, "rewarded playback failed"));

            public void onRewardedVideoClicked() { }

            public void onRewardedVideoClosed() => HwAdsMainThread.Post(() => Finish(_hasReward
                ? HwAdsShowResult.Completed(Placement)
                : HwAdsShowResult.ClosedNoReward(Placement)));

            public void onRewardedVideoCompleted() => HwAdsMainThread.Post(() => _hasReward = IsPending);

            public void onAdRevenuePaid(double revenue) => ReportRevenue(revenue);
        }

        sealed class HwAndroidInterstitialProxy : HwAndroidAdProxy
        {
            bool _shown;

            public HwAndroidInterstitialProxy(Action<HwAdsShowResult> closed)
                : base(InterJavaInterface, HwAdsAdType.Interstitial, string.Empty, closed) { }

            public void onInterstitialLoaded() { }
            public void onInterstitialShown() => HwAdsMainThread.Post(() => _shown = true);
            public void onInterstitialClicked() { }

            public void onInterstitialFailed() => HwAdsMainThread.Post(() =>
            {
                // 9.8.82 shares this callback between loading and displaying.
                var stage = IsPending && !_shown ? HwAdsAdStage.Show : HwAdsAdStage.Load;
                ReportFailure(stage, -1, "interstitial failed");
            });

            public void onInterstitialDismissed(bool isFborAdmob) =>
                HwAdsMainThread.Post(() => Finish(HwAdsShowResult.InterstitialCompleted()));

            public void onAdRevenuePaid(double revenue) => ReportRevenue(revenue);
        }
    }
}
#endif
