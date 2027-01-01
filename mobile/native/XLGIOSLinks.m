/* XLGIOS URL entry point for the pinned, non-scene SDViosport host.
   Only the small public Foundation surface used here is declared for cross-builds. */
#if __has_include(<Foundation/Foundation.h>)
#import <Foundation/Foundation.h>
#import <objc/runtime.h>
#else
typedef _Bool BOOL;
typedef void (*IMP)(void);
extern Class objc_getClass(const char *);
extern SEL sel_registerName(const char *);
extern BOOL class_addMethod(Class, SEL, IMP, const char *);
@interface NSString
+ (id)stringWithUTF8String:(const char *)s;
- (unsigned long)length;
- (BOOL)hasPrefix:(NSString *)s;
- (NSString *)lowercaseString;
@end
@interface NSURL
- (NSString *)absoluteString;
@end
@interface NSMutableDictionary
- (id)objectForKey:(id)key;
- (void)setObject:(id)value forKey:(id)key;
@end
@interface NSThread
+ (NSThread *)mainThread;
- (NSMutableDictionary *)threadDictionary;
@end
#endif

static BOOL XLGIOSOpenURL(id delegate, SEL selector, id application, NSURL *url, id options) {
    NSString *str=[url absoluteString];
    if (!str || [str length]>4096 || ![[str lowercaseString] hasPrefix:
            [NSString stringWithUTF8String:"nxm://stardewvalley/mods/"]]) return 0;
    // UIKit and the managed consumer both execute on the main thread.
    // Never persist authorization parameters in user defaults, URLs or logs.
    NSMutableDictionary *box=[[NSThread mainThread] threadDictionary];
    char name[]="XLGIOS.nxm.0";
    for(int slot=0;slot<8;slot++) {
        name[sizeof(name)-2]='0'+slot;
        NSString *key=[NSString stringWithUTF8String:name];
        if(![(NSString *)[box objectForKey:key] length]) {
            [box setObject:str forKey:key];
            return 1;
        }
    }
    return 0;
}

__attribute__((constructor))
static void XLGIOSStart(void) {
    // AppDelegate is declared by SDViosport. Never replace an existing implementation.
    Class app=objc_getClass("AppDelegate");
    if(app) class_addMethod(app, sel_registerName("application:openURL:options:"),
                          (IMP)XLGIOSOpenURL, "B@:@@@");
}
