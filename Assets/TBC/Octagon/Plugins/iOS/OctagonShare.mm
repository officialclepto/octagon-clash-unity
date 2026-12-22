// Octagon Clash: SHARE after a finish (Build 011). Records the screen with ReplayKit while the game replays the finish without its HUD,
// then opens the share sheet with the clip (save to Photos, Messages, TikTok, Instagram...). Called from Runtime/Presentation/KoShare.cs
// through DllImport("__Internal"); answers through UnitySendMessage to the KoShare object. ReplayKit.framework is linked through this
// file's plugin settings. iOS asks the player the first time (and now and then after): "Allow screen recording in Octagon Clash?".
// Works with or without ARC, like OctagonHaptics.mm.
#import <UIKit/UIKit.h>
#import <ReplayKit/ReplayKit.h>

#if __has_feature(objc_arc)
#define OCTAGON_RELEASE(x) ((void)0)
#else
#define OCTAGON_RELEASE(x) [(x) release]
#endif

// The engine's own function, with C linkage (declared the same way as Unity's UnityInterface.h does, so the two agree if both are seen).
extern "C" void UnitySendMessage(const char *obj, const char *method, const char *msg);

// The view controller to put the share sheet over: the key window's, or the app delegate's window's, and whatever it shows on top.
static UIViewController *OctagonShareRoot(void)
{
    UIViewController *root = nil;
    for (UIScene *scene in [UIApplication sharedApplication].connectedScenes)
    {
        if (![scene isKindOfClass:[UIWindowScene class]]) continue;
        for (UIWindow *window in ((UIWindowScene *)scene).windows)
            if (window.isKeyWindow) { root = window.rootViewController; break; }
        if (root != nil) break;
    }
    if (root == nil)
    {
        id<UIApplicationDelegate> app = [UIApplication sharedApplication].delegate;
        if ([app respondsToSelector:@selector(window)]) root = app.window.rootViewController;
    }
    while (root.presentedViewController != nil) root = root.presentedViewController;
    return root;
}

static char octagonShareObject[128] = "KoShare";

static void OctagonShareSend(const char *method, NSString *message)
{
    UnitySendMessage(octagonShareObject, method, message != nil ? [message UTF8String] : "");
}

extern "C" {

bool OctagonShare_Available(void)
{
    return [RPScreenRecorder sharedRecorder].isAvailable;
}

void OctagonShare_Start(const char *objectName)
{
    if (objectName != NULL) { strncpy(octagonShareObject, objectName, sizeof(octagonShareObject) - 1); octagonShareObject[sizeof(octagonShareObject) - 1] = 0; }
    RPScreenRecorder *recorder = [RPScreenRecorder sharedRecorder];
    if (!recorder.isAvailable) { OctagonShareSend("OnShareFailed", @"Screen recording is not available on this device."); return; }
    if (recorder.isRecording) { OctagonShareSend("OnShareRecording", @""); return; }
    recorder.microphoneEnabled = NO; // the game's own sound is recorded, the room is not
    [recorder startRecordingWithHandler:^(NSError *error) {
        dispatch_async(dispatch_get_main_queue(), ^{
            if (error != nil) OctagonShareSend("OnShareFailed", error.localizedDescription);
            else OctagonShareSend("OnShareRecording", @"");
        });
    }];
}

void OctagonShare_Stop(void)
{
    RPScreenRecorder *recorder = [RPScreenRecorder sharedRecorder];
    if (!recorder.isRecording) { OctagonShareSend("OnShareFailed", @"The recording had stopped."); return; }
    NSString *name = [NSString stringWithFormat:@"OctagonClash-%lld.mp4", (long long)([[NSDate date] timeIntervalSince1970] * 1000.0)];
    NSURL *url = [NSURL fileURLWithPath:[NSTemporaryDirectory() stringByAppendingPathComponent:name]];
    [[NSFileManager defaultManager] removeItemAtURL:url error:nil];
    [recorder stopRecordingWithOutputURL:url completionHandler:^(NSError *error) {
        dispatch_async(dispatch_get_main_queue(), ^{
            if (error != nil) { OctagonShareSend("OnShareFailed", error.localizedDescription); return; }
            UIViewController *root = OctagonShareRoot();
            if (root == nil) { [[NSFileManager defaultManager] removeItemAtURL:url error:nil]; OctagonShareSend("OnShareFailed", @"No screen to show the share sheet on."); return; }
            UIActivityViewController *sheet = [[UIActivityViewController alloc] initWithActivityItems:@[url] applicationActivities:nil];
            sheet.completionWithItemsHandler = ^(UIActivityType type, BOOL completed, NSArray *items, NSError *shareError) {
                [[NSFileManager defaultManager] removeItemAtURL:url error:nil];
                OctagonShareSend("OnShareClosed", completed ? @"shared" : @"");
            };
            UIPopoverPresentationController *pop = sheet.popoverPresentationController; // iPad: from the bottom of the screen
            if (pop != nil)
            {
                pop.sourceView = root.view;
                pop.sourceRect = CGRectMake(root.view.bounds.size.width * 0.5, root.view.bounds.size.height - 40.0, 1.0, 1.0);
                pop.permittedArrowDirections = UIPopoverArrowDirectionDown;
            }
            [root presentViewController:sheet animated:YES completion:nil];
            OCTAGON_RELEASE(sheet);
            OctagonShareSend("OnShareSheet", @"");
        });
    }];
}

void OctagonShare_Cancel(void)
{
    RPScreenRecorder *recorder = [RPScreenRecorder sharedRecorder];
    if (!recorder.isRecording) return;
    [recorder stopRecordingWithHandler:^(RPPreviewViewController *preview, NSError *error) {
        [[RPScreenRecorder sharedRecorder] discardRecordingWithHandler:^{}];
    }];
}

}
