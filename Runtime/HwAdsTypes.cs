namespace Jlyt.HwAds
{
    public enum HwAdsShowResultCode
    {
        ShownCompleted = 0,
        NotReady = 1,
        Failed = 2,
        ClosedWithoutReward = 3,
    }

    public enum HwAdsAdType
    {
        Unknown = 0,
        Rewarded = 1,
        Interstitial = 2,
    }

    /// <summary>Stage at which a native ad callback reported a failure.</summary>
    public enum HwAdsAdStage
    {
        Load = 0,
        Show = 1,
        Playback = 2,
    }

    /// <summary>Revenue paid callback (impression-level, forwarded as-is by the native SDK).</summary>
    public readonly struct HwAdsAdRevenue
    {
        public readonly HwAdsAdType adType;
        public readonly double revenue;

        public HwAdsAdRevenue(HwAdsAdType adType, double revenue)
        {
            this.adType = adType;
            this.revenue = revenue;
        }
    }

    /// <summary>Structured failure reported by the native SDK (error codes are SDK-defined).</summary>
    public readonly struct HwAdsAdError
    {
        public readonly HwAdsAdType adType;
        public readonly HwAdsAdStage stage;
        public readonly int errorCode;
        public readonly string message;

        public HwAdsAdError(HwAdsAdType adType, HwAdsAdStage stage, int errorCode, string message)
        {
            this.adType = adType;
            this.stage = stage;
            this.errorCode = errorCode;
            this.message = message ?? string.Empty;
        }
    }

    /// <summary>
    /// Uniform show result for rewarded/interstitial. `rewarded` means the ad was watched to the end
    /// (reward should be granted on the "completed" semantics of the underlying SDK).
    /// </summary>
    public readonly struct HwAdsShowResult
    {
        public readonly HwAdsShowResultCode code;
        public readonly bool rewarded;
        public readonly string placement;
        public readonly HwAdsAdError? error;

        public HwAdsShowResult(HwAdsShowResultCode code, bool rewarded, string placement)
            : this(code, rewarded, placement, null)
        {
        }

        HwAdsShowResult(HwAdsShowResultCode code, bool rewarded, string placement, HwAdsAdError? error)
        {
            this.error = error;
            this.code = code;
            this.rewarded = rewarded;
            this.placement = placement;
        }

        public static HwAdsShowResult Completed(string placement) => new HwAdsShowResult(HwAdsShowResultCode.ShownCompleted, true, placement);
        public static HwAdsShowResult ClosedNoReward(string placement) => new HwAdsShowResult(HwAdsShowResultCode.ClosedWithoutReward, false, placement);
        public static HwAdsShowResult NotReady(string placement) => new HwAdsShowResult(HwAdsShowResultCode.NotReady, false, placement);
        internal static HwAdsShowResult InterstitialCompleted() => new HwAdsShowResult(HwAdsShowResultCode.ShownCompleted, false, string.Empty);
        internal static HwAdsShowResult Failed(string placement, HwAdsAdError error) => new HwAdsShowResult(HwAdsShowResultCode.Failed, false, placement, error);
        public static HwAdsShowResult Failed(string placement) => new HwAdsShowResult(HwAdsShowResultCode.Failed, false, placement);
    }
}
