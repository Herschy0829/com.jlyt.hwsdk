//
//  HwAdsInterface.h
//  iOS_SDK_V9.2.0
//
//  Created by cuili qi on 2022/4/28.
//
#ifndef HwAdsInterface_h
#define HwAdsInterface_h

#include <stdint.h>
#import <Foundation/Foundation.h>
#import <HwAdsFramework/HwAds.h>


@interface HwAdsInterface : NSObject<HwAdsDelegate,HWAdsBannerDelegate,HWAdsInterDelegate>
@property (nonatomic,strong) HwAds *hwAds;

+(id) sharedInstance;
@end

void initHwSDK(int serverURL, BOOL isFirebase, BOOL isABTestOpen, BOOL isMerge);
//banner
void showHwBannerAd();
void hideHwBannerAd();
BOOL isHwBannerAdLoaded();
//inter
void showHwInterAd();
int tryShowHwInterRequest(int64_t requestId);
BOOL isHwInterAdLoaded();
//reward
void showHwRewardAd(char * tag);
int tryShowHwRewardRequest(const char *tag, int64_t requestId);
BOOL isHwRewardAdLoaded();
char *copyHwFirebaseABTestValue(void);
void freeHwFirebaseABTestValue(char *value);

//内购打点
void hwAnalyticsPurchase(char * dollers,char *currency,char *productId,char *productName,int purchaseType,char * orderId,char *purchaseToken);

//sdk版本号
const char *hwSdkVersion();
//上传日志到SDK后台--传
void reportLogByID(int serverURL);

#endif
