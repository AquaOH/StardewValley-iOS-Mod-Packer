/* Cocoa launcher for a self-contained .app. No files are written into the app bundle. */
#if __has_include(<Cocoa/Cocoa.h>)
#import <Cocoa/Cocoa.h>
#else
typedef signed char BOOL;
typedef unsigned long NSUInteger;
#define nil ((id)0)
__attribute__((objc_root_class))
@interface NSObject
+ (id)new;
- (id)init;
@end
@interface NSString : NSObject
- (NSString *)stringByAppendingPathComponent:(NSString *)suffix;
- (BOOL)hasPrefix:(NSString *)s;
- (NSUInteger)length;
@end
@interface NSArray : NSObject
+ (id)arrayWithObjects:(const id [])items count:(NSUInteger)count;
- (NSUInteger)count;
- (id)objectAtIndex:(NSUInteger)index;
@end
@interface NSURL : NSObject
- (NSString *)absoluteString;
@end
@interface NSBundle : NSObject
+ (NSBundle *)mainBundle;
- (NSString *)resourcePath;
@end
@interface NSTask : NSObject
- (void)setLaunchPath:(NSString *)path;
- (void)setArguments:(NSArray *)args;
- (void)launch;
- (BOOL)isRunning;
@end
@interface NSTimer : NSObject
+ (NSTimer *)scheduledTimerWithTimeInterval:(double)delay target:(id)target selector:(SEL)selector userInfo:(id)userInfo repeats:(BOOL)repeat;
@end
@interface NSApplication : NSObject
+ (NSApplication *)sharedApplication;
- (void)setDelegate:(id)delegate;
- (void)run;
- (void)terminate:(id)sender;
@end
#endif

@interface XLGIOSApplication : NSObject {
    NSTask *worker;
}
@end
@implementation XLGIOSApplication

- (void)start:(NSString *)link {
    NSString *res=[[NSBundle mainBundle] resourcePath];
    NSString *py=[res stringByAppendingPathComponent:@"python/bin/python3.13"];
    NSString *script=[res stringByAppendingPathComponent:@"src/start.py"];
    NSTask *task=[NSTask new];
    [task setLaunchPath:py];
    [task setArguments:link ? @[@"-I",@"-B",@"-X",@"utf8",script,@"--nxm",link]
                             : @[@"-I",@"-B",@"-X",@"utf8",script]];
    [task launch];
    if(!worker || ![worker isRunning])worker=task;
}
- (void)application:(NSApplication *)app openURLs:(NSArray *)urls {
    for(NSUInteger i=0;i<[urls count];++i){
        NSString *u=[[urls objectAtIndex:i] absoluteString];
        if([u hasPrefix:@"nxm://stardewvalley/"] && [u length]<=4096)[self start:u];
    }
}
- (void)applicationDidFinishLaunching:(id)n {
    if(!worker)[self start:nil];
    [NSTimer scheduledTimerWithTimeInterval:2.0 target:self selector:@selector(poll:) userInfo:nil repeats:1];
}
- (void)poll:(id)timer {
    if(worker && ![worker isRunning])[[NSApplication sharedApplication] terminate:nil];
}
- (BOOL)applicationShouldHandleReopen:(NSApplication *)app hasVisibleWindows:(BOOL)shown {
    [self start:nil];
    return 1;
}
@end
int main(void) {
    @autoreleasepool {
        NSApplication *app=[NSApplication sharedApplication];
        XLGIOSApplication *delegate=[XLGIOSApplication new];
        [app setDelegate:delegate];
        [app run];
    }
    return 0;
}
