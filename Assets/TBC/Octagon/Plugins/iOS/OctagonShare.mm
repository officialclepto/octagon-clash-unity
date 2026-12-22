// Octagon Clash: SHARE after a finish. Build 014: the game renders the vertical clip itself, frame by frame (720 x 1280, 30 a second),
// and this writes it to an H.264 MP4 with AVAssetWriter (no screen recording, so iOS asks nothing); then the share sheet offers the clip
// and the KO poster (Save, Messages, Instagram, TikTok...). Called from Runtime/Presentation/KoClip.cs through DllImport("__Internal");
// answers through UnitySendMessage to the KoClip object. AVFoundation, CoreMedia and CoreVideo are linked through this file's plugin
// settings. (Build 011 recorded the screen with ReplayKit here instead.) Works with or without ARC, like OctagonHaptics.mm.
#import <UIKit/UIKit.h>
#import <AVFoundation/AVFoundation.h>
#import <CoreMedia/CoreMedia.h>
#import <CoreVideo/CoreVideo.h>
#include <string.h>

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

static void OctagonSend(const char *object, const char *method, NSString *message)
{
    UnitySendMessage(object, method, message != nil ? [message UTF8String] : "");
}

// ------------------------------------------------------------------ the clip
static AVAssetWriter *clipWriter = nil;
static AVAssetWriterInput *clipInput = nil;
static AVAssetWriterInputPixelBufferAdaptor *clipAdaptor = nil;
static int64_t clipFrames = 0;
static int clipFps = 30, clipWidth = 0, clipHeight = 0;
static bool clipFinishing = false; // finishWriting was called: the writer is not cancelled any more, only let go
static char clipError[256] = "";

static void OctagonClipError(NSString *why)
{
    const char *s = why != nil ? [why UTF8String] : "The clip could not be written.";
    strncpy(clipError, s != NULL ? s : "", sizeof(clipError) - 1);
    clipError[sizeof(clipError) - 1] = 0;
}

static void OctagonClipRelease(void)
{
    OCTAGON_RELEASE(clipAdaptor); clipAdaptor = nil;
    OCTAGON_RELEASE(clipInput); clipInput = nil;
    OCTAGON_RELEASE(clipWriter); clipWriter = nil;
}

static char clipAnswer[128] = "KoClip";

extern "C" {

bool OctagonClip_Begin(const char *path, int width, int height, int fps)
{
    clipError[0] = 0;
    if (clipWriter != nil)
    {
        if (!clipFinishing && clipWriter.status == AVAssetWriterStatusWriting) [clipWriter cancelWriting];
        clipFinishing = false;
        OctagonClipRelease();
    }
    if (path == NULL || width <= 0 || height <= 0 || fps <= 0) { OctagonClipError(@"The clip has no size."); return false; }
    NSURL *url = [NSURL fileURLWithPath:[NSString stringWithUTF8String:path]];
    [[NSFileManager defaultManager] removeItemAtURL:url error:nil];
    NSError *error = nil;
    clipWriter = [[AVAssetWriter alloc] initWithURL:url fileType:AVFileTypeMPEG4 error:&error];
    if (clipWriter == nil) { OctagonClipError(error.localizedDescription); return false; }
    NSDictionary *compression = @{ AVVideoAverageBitRateKey: @(6000000), AVVideoMaxKeyFrameIntervalKey: @(fps) };
    NSDictionary *settings = @{ AVVideoCodecKey: AVVideoCodecTypeH264, AVVideoWidthKey: @(width), AVVideoHeightKey: @(height),
                                AVVideoCompressionPropertiesKey: compression };
    clipInput = [[AVAssetWriterInput alloc] initWithMediaType:AVMediaTypeVideo outputSettings:settings];
    clipInput.expectsMediaDataInRealTime = NO;
    // (__bridge: ARC wants the Core Foundation keys cast this way; without ARC it changes nothing)
    NSDictionary *attributes = @{ (__bridge NSString *)kCVPixelBufferPixelFormatTypeKey: @(kCVPixelFormatType_32BGRA),
                                  (__bridge NSString *)kCVPixelBufferWidthKey: @(width), (__bridge NSString *)kCVPixelBufferHeightKey: @(height) };
    clipAdaptor = [[AVAssetWriterInputPixelBufferAdaptor alloc] initWithAssetWriterInput:clipInput sourcePixelBufferAttributes:attributes];
    if (![clipWriter canAddInput:clipInput]) { OctagonClipError(@"The clip could not be set up."); OctagonClipRelease(); return false; }
    [clipWriter addInput:clipInput];
    if (![clipWriter startWriting]) { OctagonClipError(clipWriter.error.localizedDescription); OctagonClipRelease(); return false; }
    [clipWriter startSessionAtSourceTime:kCMTimeZero];
    clipFrames = 0; clipFps = fps; clipWidth = width; clipHeight = height;
    return true;
}

// One frame: BGRA, the top row first, width * height * 4 bytes.
bool OctagonClip_Frame(const unsigned char *bgra, int length)
{
    if (clipWriter == nil || clipInput == nil) { OctagonClipError(@"The clip was not started."); return false; }
    if (bgra == NULL || length < clipWidth * clipHeight * 4) { OctagonClipError(@"A frame of the clip was the wrong size."); return false; }
    // the writer takes frames as fast as it can encode them: wait for it, a second at most
    for (int i = 0; i < 200 && !clipInput.readyForMoreMediaData && clipWriter.status == AVAssetWriterStatusWriting; i++)
        [NSThread sleepForTimeInterval:0.005];
    if (clipWriter.status != AVAssetWriterStatusWriting) { OctagonClipError(clipWriter.error.localizedDescription); return false; }
    if (!clipInput.readyForMoreMediaData) { OctagonClipError(@"The video writer fell behind."); return false; }
    CVPixelBufferRef buffer = NULL;
    CVPixelBufferPoolRef pool = clipAdaptor.pixelBufferPool;
    CVReturn made = pool != NULL ? CVPixelBufferPoolCreatePixelBuffer(NULL, pool, &buffer) : kCVReturnError;
    if (made != kCVReturnSuccess || buffer == NULL) { OctagonClipError(@"No memory for a frame of the clip."); return false; }
    CVPixelBufferLockBaseAddress(buffer, 0);
    unsigned char *to = (unsigned char *)CVPixelBufferGetBaseAddress(buffer);
    size_t stride = CVPixelBufferGetBytesPerRow(buffer), row = (size_t)clipWidth * 4;
    for (int y = 0; y < clipHeight; y++) memcpy(to + (size_t)y * stride, bgra + (size_t)y * row, row);
    CVPixelBufferUnlockBaseAddress(buffer, 0);
    BOOL ok = [clipAdaptor appendPixelBuffer:buffer withPresentationTime:CMTimeMake(clipFrames, clipFps)];
    CVPixelBufferRelease(buffer);
    if (!ok) { OctagonClipError(clipWriter.error != nil ? clipWriter.error.localizedDescription : @"A frame of the clip was not taken."); return false; }
    clipFrames++;
    return true;
}

// The last frame is in: the file is finished on AVFoundation's queue, then the game hears OnClipWritten (or OnClipFailed).
void OctagonClip_Finish(const char *answerTo)
{
    if (answerTo != NULL) { strncpy(clipAnswer, answerTo, sizeof(clipAnswer) - 1); clipAnswer[sizeof(clipAnswer) - 1] = 0; }
    if (clipWriter == nil || clipFrames == 0)
    {
        if (clipWriter != nil) { [clipWriter cancelWriting]; OctagonClipRelease(); }
        OctagonSend(clipAnswer, "OnClipFailed", @"The clip had no frames.");
        return;
    }
    AVAssetWriter *writer = clipWriter; // kept by the handler until it has finished
    clipFinishing = true;
    [clipInput markAsFinished];
    [writer finishWritingWithCompletionHandler:^{
        dispatch_async(dispatch_get_main_queue(), ^{
            // a clip the game gave up on (OctagonClip_Cancel, or a new clip begun) gets no answer: it would be taken for the next one's
            if (writer != clipWriter) return;
            BOOL done = writer.status == AVAssetWriterStatusCompleted;
            NSString *why = done ? @"" : (writer.error != nil ? writer.error.localizedDescription : @"The clip could not be finished.");
            if (why != nil) why = [NSString stringWithString:why]; // (kept past the writer's release)
            clipFinishing = false;
            OctagonClipRelease();
            OctagonSend(clipAnswer, done ? "OnClipWritten" : "OnClipFailed", why);
        });
    }];
}

void OctagonClip_Cancel(void)
{
    if (clipWriter == nil) return;
    if (!clipFinishing && clipWriter.status == AVAssetWriterStatusWriting) [clipWriter cancelWriting]; // (a writer still finishing is let go: its handler finds it given up and stays silent)
    clipFinishing = false;
    OctagonClipRelease();
}

const char *OctagonClip_Error(void)
{
    return clipError;
}

// ------------------------------------------------------------------ the share sheet
// paths: the files, one to a line. Answers OnClipShared("shared" when the player sent or saved them, "" when not) or OnClipFailed(why).
void OctagonShare_Files(const char *paths, const char *title, const char *answerTo)
{
    static char shareAnswer[128] = "KoClip";
    if (answerTo != NULL) { strncpy(shareAnswer, answerTo, sizeof(shareAnswer) - 1); shareAnswer[sizeof(shareAnswer) - 1] = 0; }
    NSMutableArray *items = [NSMutableArray array];
    NSString *all = paths != NULL ? [NSString stringWithUTF8String:paths] : @"";
    for (NSString *p in [all componentsSeparatedByString:@"\n"])
        if (p.length > 0 && [[NSFileManager defaultManager] fileExistsAtPath:p]) [items addObject:[NSURL fileURLWithPath:p]];
    if (items.count == 0) { OctagonSend(shareAnswer, "OnClipFailed", @"Nothing to share."); return; }
    UIViewController *root = OctagonShareRoot();
    if (root == nil) { OctagonSend(shareAnswer, "OnClipFailed", @"No screen to show the share sheet on."); return; }
    UIActivityViewController *sheet = [[UIActivityViewController alloc] initWithActivityItems:items applicationActivities:nil];
    sheet.completionWithItemsHandler = ^(UIActivityType type, BOOL completed, NSArray *returned, NSError *shareError) {
        OctagonSend(shareAnswer, "OnClipShared", completed ? @"shared" : @"");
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
}

}
