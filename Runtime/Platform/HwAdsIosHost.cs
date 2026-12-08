#if UNITY_IOS && !UNITY_EDITOR
using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.Scripting;

namespace Jlyt.HwAds.Platform
{
    /// <summary>Receives tagged UnitySendMessage callbacks from the native bridge.</summary>
    internal sealed class HwAdsIosHost : MonoBehaviour
    {
        sealed class Request
        {
            public long Id;
            public string Placement;
            public Action<HwAdsShowResult> Complete;
        }

        static long s_NextId;
        Request _reward;
        Request _interstitial;

        public static HwAdsIosHost EnsureCreated()
        {
            var go = GameObject.Find("HwAdsBridge");
            if (go == null)
                go = new GameObject("HwAdsBridge");

            var host = go.GetComponent<HwAdsIosHost>();
            if (host == null)
                host = go.AddComponent<HwAdsIosHost>();
            DontDestroyOnLoad(go);
            return host;
        }

        public void Show(HwAdsAdType type, string placement, Func<long, int> start, Action<HwAdsShowResult> complete)
        {
            ref Request slot = ref GetSlot(type);
            if (slot != null)
            {
                complete(HwAdsShowResult.NotReady(placement));
                return;
            }

            var request = new Request { Id = ++s_NextId, Placement = placement, Complete = complete };
            slot = request;
            int accepted;
            try
            {
                accepted = start(request.Id);
            }
            catch
            {
                if (slot == request)
                    slot = null;
                throw;
            }

            if (accepted == 0 && slot == request)
            {
                slot = null;
                complete(HwAdsShowResult.NotReady(placement));
            }
        }

        ref Request GetSlot(HwAdsAdType type)
        {
            if (type == HwAdsAdType.Rewarded)
                return ref _reward;
            return ref _interstitial;
        }

        Request TakeRequest(HwAdsAdType type, long id)
        {
            ref Request slot = ref GetSlot(type);
            if (slot == null || slot.Id != id)
                return null;

            var request = slot;
            slot = null;
            return request;
        }

        static bool TryReadId(string[] fields, int expectedFields, out long id)
        {
            id = 0;
            return fields.Length == expectedFields &&
                long.TryParse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture, out id) &&
                id > 0;
        }

        [Preserve]
        public void RewardCallBack(string msg)
        {
            var fields = (msg ?? string.Empty).Split('|');
            if (!TryReadId(fields, 2, out long id) || !bool.TryParse(fields[1], out bool rewarded))
                return;

            var request = TakeRequest(HwAdsAdType.Rewarded, id);
            if (request != null)
                request.Complete(rewarded ? HwAdsShowResult.Completed(request.Placement)
                    : HwAdsShowResult.ClosedNoReward(request.Placement));
        }

        [Preserve]
        public void InterCallBack(string msg)
        {
            var fields = (msg ?? string.Empty).Split('|');
            if (TryReadId(fields, 2, out long id) && fields[1] == "close")
                TakeRequest(HwAdsAdType.Interstitial, id)?.Complete(HwAdsShowResult.InterstitialCompleted());
        }

        [Preserve]
        public void RewardRevenue(string msg) => ReportRevenue(HwAdsAdType.Rewarded, msg);
        [Preserve]
        public void InterRevenue(string msg) => ReportRevenue(HwAdsAdType.Interstitial, msg);
        [Preserve]
        public void RewardFail(string msg) => ReportFailure(HwAdsAdType.Rewarded, msg);
        [Preserve]
        public void InterFail(string msg) => ReportFailure(HwAdsAdType.Interstitial, msg);

        static void ReportRevenue(HwAdsAdType type, string msg)
        {
            if (double.TryParse(msg, NumberStyles.Float, CultureInfo.InvariantCulture, out double revenue))
                HwAdsSdk.Instance.ReportAdRevenue(type, revenue);
        }

        void ReportFailure(HwAdsAdType type, string msg)
        {
            var fields = (msg ?? string.Empty).Split('|');
            HwAdsAdStage stage;
            Request request = null;

            if (fields.Length == 2 && fields[0] == "load")
            {
                stage = HwAdsAdStage.Load;
            }
            else if (TryReadId(fields, 3, out long id) && (fields[1] == "show" || fields[1] == "playback"))
            {
                stage = fields[1] == "show" ? HwAdsAdStage.Show : HwAdsAdStage.Playback;
                request = TakeRequest(type, id);
                if (request == null)
                    return;
            }
            else
            {
                return;
            }

            if (!int.TryParse(fields[fields.Length - 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int code))
                code = -1;

            const string description = "native ad failure";
            HwAdsSdk.Instance.ReportAdFailure(type, stage, code, description);
            if (request != null)
            {
                var error = new HwAdsAdError(type, stage, code, description);
                request.Complete(HwAdsShowResult.Failed(request.Placement, error));
            }
        }

        void OnDestroy()
        {
            var reward = _reward;
            var interstitial = _interstitial;
            _reward = null;
            _interstitial = null;
            reward?.Complete(HwAdsShowResult.Failed(reward.Placement));
            interstitial?.Complete(HwAdsShowResult.Failed(interstitial.Placement));
        }
    }
}
#endif
