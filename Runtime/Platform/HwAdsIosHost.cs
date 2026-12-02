#if UNITY_IOS && !UNITY_EDITOR
using System;
using System.Globalization;
using UnityEngine;

namespace Jlyt.HwAds.Platform
{
    /// <summary>
    /// UnitySendMessage receiver host. The ObjC bridge (HwAdsInterface.m) sends
    /// UnitySendMessage("HwAdsBridge","RewardCallBack"/"InterCallBack",...) — so the host GameObject
    /// must keep the exact name "HwAdsBridge" and expose those two method names.
    /// </summary>
    internal sealed class HwAdsIosHost : MonoBehaviour
    {
        static Action<bool> s_RewardCallback;
        static Action<bool> s_InterCallback;

        public static HwAdsIosHost EnsureCreated()
        {
            var go = GameObject.Find("HwAdsBridge");
            HwAdsIosHost host = go != null ? go.GetComponent<HwAdsIosHost>() : null;
            if (host == null)
            {
                go = new GameObject("HwAdsBridge");
                host = go.AddComponent<HwAdsIosHost>();
                DontDestroyOnLoad(go);
            }

            return host;
        }

        public static void SetRewardCallback(Action<bool> callback) => s_RewardCallback = callback;
        public static void SetInterCallback(Action<bool> callback) => s_InterCallback = callback;

        public void RewardCallBack(string msg)
        {
            Debug.Log("[Jlyt.HwAds] receive reward callback msg:" + msg);
            bool ok = string.Equals(msg, "true", StringComparison.Ordinal);
            Action<bool> cb = s_RewardCallback;
            s_RewardCallback = null;
            cb?.Invoke(ok);
        }

        public void InterCallBack(string msg)
        {
            Debug.Log("[Jlyt.HwAds] receive inter callback msg:" + msg);
            bool ok = !string.Equals(msg, "false", StringComparison.OrdinalIgnoreCase);
            Action<bool> cb = s_InterCallback;
            s_InterCallback = null;
            cb?.Invoke(ok);
        }

        // ---------- 9.8.83 native diagnostics (impression revenue / error codes) ----------

        public void RewardRevenue(string msg) => ReportRevenue(HwAdsAdType.Rewarded, msg);
        public void InterRevenue(string msg) => ReportRevenue(HwAdsAdType.Interstitial, msg);
        public void RewardFail(string msg) => ReportFailure(HwAdsAdType.Rewarded, msg);
        public void InterFail(string msg) => ReportFailure(HwAdsAdType.Interstitial, msg);

        static void ReportRevenue(HwAdsAdType adType, string msg)
        {
            if (double.TryParse(msg, NumberStyles.Float, CultureInfo.InvariantCulture, out double revenue))
            {
                HwAdsSdk.Instance.ReportAdRevenue(adType, revenue);
            }
            else
            {
                Debug.LogWarning("[Jlyt.HwAds] unparseable revenue payload: " + msg);
            }
        }

        static void ReportFailure(HwAdsAdType adType, string msg)
        {
            HwAdsAdStage stage = HwAdsAdStage.Load;
            int code = -1;
            string[] parts = (msg ?? string.Empty).Split('|');
            if (parts.Length > 0)
            {
                switch (parts[0])
                {
                    case "show": stage = HwAdsAdStage.Show; break;
                    case "playback": stage = HwAdsAdStage.Playback; break;
                    default: stage = HwAdsAdStage.Load; break;
                }
            }

            if (parts.Length > 1)
            {
                int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out code);
            }

            HwAdsSdk.Instance.ReportAdFailure(adType, stage, code, "native error code " + code);
        }

        void OnDestroy()
        {
            s_RewardCallback = null;
            s_InterCallback = null;
        }
    }
}
#endif
