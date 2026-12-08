//
//  HwAdsInterface.m
//  iOS_SDK_V9.2.0
//
//  Created by cuili qi on 2022/4/28.
//

#import "HwAdsInterface.h"
#import <dispatch/dispatch.h>
#include <stdbool.h>
#include <stddef.h>
#include <stdlib.h>
#include <string.h>
#import <FirebaseAnalytics/FirebaseAnalytics.h>
#import "AdjustSdk/ADJEvent.h"
#import "AdjustSdk/Adjust.h"

extern void UnitySendMessage(const char *obj, const char *method, const char *msg);

typedef struct {
    int64_t requestId;
    BOOL appeared;
    BOOL rewarded;
    BOOL failed;
} HwAdsPresentation;

static void SendPresentationResult(const char *method, int64_t requestId, NSString *result)
{
    NSString *payload = requestId < 0 ? result :
        [NSString stringWithFormat:@"%lld|%@", (long long)requestId, result];
    UnitySendMessage("HwAdsBridge", method, payload.UTF8String);
}

static void FailPresentation(HwAdsPresentation *state, const char *method, NSString *stage, NSInteger code, BOOL awaitClose)
{
    if (state->requestId == 0 || state->failed)
        return;

    int64_t requestId = state->requestId;
    BOOL shouldDrain = awaitClose || state->appeared;
    state->failed = YES;
    state->rewarded = NO;
    // A playback failure can still be followed by close. Keep its native slot
    // occupied until that close is consumed, since HwAds callbacks have no ad identity.
    if (!shouldDrain)
        *state = (HwAdsPresentation){0};
    SendPresentationResult(method, requestId, [NSString stringWithFormat:@"%@|%ld", stage, (long)code]);
}

@interface HwAdsInterface ()
- (BOOL)beginReward:(int64_t)requestId;
- (BOOL)beginInterstitial:(int64_t)requestId;
- (BOOL)canShowReward;
- (BOOL)canShowInterstitial;
@end

@implementation HwAdsInterface
{
    HwAdsPresentation _reward;
    HwAdsPresentation _interstitial;
}

+ (id)sharedInstance
{
    static HwAdsInterface *instance;
    static dispatch_once_t once;
    dispatch_once(&once, ^{ instance = [[self alloc] init]; });
    return instance;
}

- (BOOL)canShowReward
{
    @synchronized (self) { return _reward.requestId == 0; }
}

- (BOOL)canShowInterstitial
{
    @synchronized (self) { return _interstitial.requestId == 0; }
}

- (BOOL)beginReward:(int64_t)requestId
{
    @synchronized (self) {
        if (_reward.requestId != 0 || requestId == 0)
            return NO;
        _reward = (HwAdsPresentation){ .requestId = requestId };
        return YES;
    }
}

- (BOOL)beginInterstitial:(int64_t)requestId
{
    @synchronized (self) {
        if (_interstitial.requestId != 0 || requestId == 0)
            return NO;
        _interstitial = (HwAdsPresentation){ .requestId = requestId };
        return YES;
    }
}

- (void)hwAdsRewardedVideoLoadSuccess {}
- (void)hwAdsRewardedVideoLoadFailWithErrorCode:(NSInteger)errorCode
{
    NSString *payload = [NSString stringWithFormat:@"load|%ld", (long)errorCode];
    UnitySendMessage("HwAdsBridge", "RewardFail", payload.UTF8String);
}

- (void)hwAdsRewardedVideoPlayFailWithErrorCode:(NSInteger)errorCode
{
    @synchronized (self) { FailPresentation(&_reward, "RewardFail", @"playback", errorCode, YES); }
}

- (void)hwAdsRewardedVideoDidAppear
{
    @synchronized (self) {
        if (_reward.requestId != 0 && !_reward.failed)
            _reward.appeared = YES;
    }
}

- (void)hwAdsRewardedVideoWillAppear {}
- (void)hwAdsRewardedVideoClick {}

- (void)hwAdsRewardedVideoGiveReward
{
    @synchronized (self) {
        if (_reward.appeared && !_reward.failed)
            _reward.rewarded = YES;
    }
}

- (void)hwAdsRewardedVideoClose
{
    @synchronized (self) {
        // A close before this request appeared may belong to a prior presentation.
        if (!_reward.appeared && !_reward.failed)
            return;

        HwAdsPresentation presentation = _reward;
        _reward = (HwAdsPresentation){0};
        if (!presentation.failed)
            SendPresentationResult("RewardCallBack", presentation.requestId, presentation.rewarded ? @"true" : @"false");
    }
}

- (void)hwAdsInterstitialLoadSuccess {}
- (void)hwAdsInterstitialLoadFail
{
    UnitySendMessage("HwAdsBridge", "InterFail", "load|-1");
}

- (void)hwAdsInterstitialClick {}
- (void)hwAdsInterstitialShow
{
    @synchronized (self) {
        if (_interstitial.requestId != 0 && !_interstitial.failed)
            _interstitial.appeared = YES;
    }
}

- (void)hwAdsInterstitialClose
{
    @synchronized (self) {
        if (!_interstitial.appeared)
            return;

        HwAdsPresentation presentation = _interstitial;
        _interstitial = (HwAdsPresentation){0};
        if (!presentation.failed)
            SendPresentationResult("InterCallBack", presentation.requestId, @"close");
    }
}

- (void)hwAdsInterstitialFailToShowWithErrorCode:(NSInteger)errorCode
{
    @synchronized (self) { FailPresentation(&_interstitial, "InterFail", @"show", errorCode, NO); }
}

- (void)hwAdsRewardedVideoPayRevenueForAd:(double)revenue
{
    NSString *payload = [NSString stringWithFormat:@"%.6f", revenue];
    UnitySendMessage("HwAdsBridge", "RewardRevenue", payload.UTF8String);
}

- (void)hwAdsInterstitialPayRevenueForAd:(double)revenue
{
    NSString *payload = [NSString stringWithFormat:@"%.6f", revenue];
    UnitySendMessage("HwAdsBridge", "InterRevenue", payload.UTF8String);
}

- (void)hwAdsBannerLoadSuccess {}
@end

void initHwSDK(int serverURL, BOOL isFirebase, BOOL isABTestOpen, BOOL isMerge){

    HwAdsInterface* hwAdsInterface = [HwAdsInterface sharedInstance];
    //9.8.83: 初始化新增 isMerge 参数（Merge 类产品传 YES）
    [[HwAds instance] initSDK:serverURL isFirebase:isFirebase isABTestOpen:isABTestOpen isMerge:isMerge];
    //关联回调的代码
    HwAds* hwads = [HwAds instance];
    hwads.hwAdsDelegate = hwAdsInterface;
    hwads.hwAdsInterDelegate = hwAdsInterface;
    hwads.hwAdsBannerDelegate = hwAdsInterface;
}

//banner
void showHwBannerAd(){
    [[HwAds instance] showBanner];
    
}
void hideHwBannerAd(){
    [[HwAds instance] hideBanner];
    
}
BOOL isHwBannerAdLoaded(){
    return [[HwAds instance] isBannerLoad];
}
BOOL isHwInterAdLoaded()
{
    return [[HwAdsInterface sharedInstance] canShowInterstitial] && [[HwAds instance] isInterLoad];
}

int tryShowHwInterRequest(int64_t requestId)
{
    if (!isHwInterAdLoaded() || ![[HwAdsInterface sharedInstance] beginInterstitial:requestId])
        return 0;
    [[HwAds instance] showInter];
    return 1;
}

void showHwInterAd()
{
    tryShowHwInterRequest(-1);
}

BOOL isHwRewardAdLoaded()
{
    return [[HwAdsInterface sharedInstance] canShowReward] && [[HwAds instance] isRewardLoad];
}

int tryShowHwRewardRequest(const char *tag, int64_t requestId)
{
    if (!tag || !isHwRewardAdLoaded() || ![[HwAdsInterface sharedInstance] beginReward:requestId])
        return 0;
    [[HwAds instance] showReward:[NSString stringWithUTF8String:tag]];
    return 1;
}

void showHwRewardAd(char *tag)
{
    tryShowHwRewardRequest(tag, -1);
}

char *copyHwFirebaseABTestValue(void)
{
    HwAds *sdk = [HwAds instance];
    if (![sdk respondsToSelector:@selector(getFirebaseAbTestGroup)])
        return NULL;

    NSString *value = [sdk getFirebaseAbTestGroup];
    return value.length > 0 ? strdup(value.UTF8String) : NULL;
}

void freeHwFirebaseABTestValue(char *value)
{
    free(value);
}

//内购打点
void hwAnalyticsPurchase(char * dollers,char * currency,char *productId,char *productName,int purchaseType,char * orderId,char *purchaseToken){
    
    [[HwAds instance] hwAnalyticsPurchaseByNumberOfDollars:([NSString stringWithUTF8String:dollers]) currency:([NSString stringWithUTF8String:currency]) productId:([NSString stringWithUTF8String:productId]) productName:([NSString stringWithUTF8String:productName]) purchaseType:(purchaseType) orderId:([NSString stringWithUTF8String:orderId]) purchaseToken:([NSString stringWithUTF8String:purchaseToken])];
    
   // [[HwAds instance] hwAnalyticsPurchaseByNumberOfDollars:[NSString stringWithUTF8String:dollers]currency:[NSString stringWithUTF8String:currency]productId:[NSString stringWithUTF8String:productId] purchaseType:purchaseType orderId:[NSString stringWithUTF8String:orderId] purchaseToken:[NSString stringWithUTF8String:purchaseToken]];
    
}

void adJustEvent(char * token){
    [[HwAds instance] hwAdjustEventToken:[NSString stringWithUTF8String:token]];
}

void adJustEventWithParam(char * token,char * timestap,char * session,char * version){
    
    ADJEvent *event = [[ADJEvent alloc] initWithEventToken:[NSString stringWithUTF8String:token]];
    [event addCallbackParameter:@"TimeStamp" value:[NSString stringWithUTF8String:timestap]];
    [event addCallbackParameter:@"Session" value:[NSString stringWithUTF8String:session]];
    [event addCallbackParameter:@"EventVersion" value:[NSString stringWithUTF8String:version]];
    [Adjust trackEvent:event];
}

void firebaseEvent(char * eventName,char * eventKey ,char * eventValue){
    
    [FIRAnalytics logEventWithName:[NSString stringWithUTF8String:eventName]

    parameters:@{[NSString stringWithUTF8String:eventKey]:[NSString stringWithUTF8String:eventValue]}];
}

//sdk版本号
const char *hwSdkVersion(){
    NSString * version =[HwAds sdkVersion];

    return [version UTF8String];
}

BOOL isPrivacyBtnEnable(){
    return [[HwAds instance] isPrivacySettingsButtonEnabled];
}

void openPrivacyForm(){
    [[HwAds instance] presentCMPForm];
}

//上传日志到SDK后台--传
void reportLogByID(int serverURL){
    //[[HwAds instance] reportLogByID:serverURL];
    
}

void addTaId(char * id){
    [[HwAds instance] hwAdjustAddTa_distinct_id:[NSString stringWithUTF8String:id] ta_account_id:@""];
}
// 定义一个接受布尔参数的回调函数类型
typedef void (*UnityBoolCallback)(bool value);

void isAdJustInit(UnityBoolCallback callback) {
    
    [Adjust adidWithCompletionHandler:^(NSString * _Nullable adid) {
        BOOL success = (adid != nil);
        
        
        // 调用传入的回调函数，传递布尔值表示操作成功或失败
        if (callback) {
            callback(success);
        }
    }];
}

void setRemoveAdsStatus(BOOL isNoAd){
    [[HwAds instance] setRemoveAdsStatus:isNoAd];
}

void trackRewardButtonClick(char * adtype){
    [[HwAds instance] trackRewardButtonClick:[NSString stringWithUTF8String:adtype]];
}
