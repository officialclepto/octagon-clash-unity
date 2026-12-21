// Octagon Clash haptics for iOS (Taptic Engine). Called from Runtime/Presentation/Haptics.cs through DllImport("__Internal").
// Works with or without ARC: the generators are kept in statics and created once.
// Build 008: the squeeze of a tap-out is a Core Haptics pattern (CoreHaptics.framework is linked through this file's plugin settings).
#import <UIKit/UIKit.h>
#import <CoreHaptics/CoreHaptics.h>

// variadic: a comma inside an array literal (@[a, b]) would otherwise split the argument in two (Xcode: "too many arguments")
#if __has_feature(objc_arc)
#define OCTAGON_AUTORELEASE(...) (__VA_ARGS__)
#else
#define OCTAGON_AUTORELEASE(...) [(__VA_ARGS__) autorelease]
#endif

static UIImpactFeedbackGenerator *octagonImpact[4];
static UINotificationFeedbackGenerator *octagonNotify;
static UISelectionFeedbackGenerator *octagonSelect;
static id octagonEngine;   // CHHapticEngine, made on the first squeeze
static id octagonPlayer;   // the squeeze that plays now, kept so it is not freed while it plays
static BOOL octagonNoEngine;

extern "C" {

void OctagonHaptics_Impact(int style, float intensity)
{
    if (@available(iOS 10.0, *))
    {
        int i = style < 0 ? 0 : (style > 3 ? 3 : style);
        if (octagonImpact[i] == nil)
        {
            UIImpactFeedbackStyle s = i == 0 ? UIImpactFeedbackStyleLight : (i == 1 ? UIImpactFeedbackStyleMedium : UIImpactFeedbackStyleHeavy);
            if (i == 3)
            {
                if (@available(iOS 13.0, *)) s = UIImpactFeedbackStyleRigid;
            }
            octagonImpact[i] = [[UIImpactFeedbackGenerator alloc] initWithStyle:s];
        }
        UIImpactFeedbackGenerator *g = octagonImpact[i];
        if (@available(iOS 13.0, *))
            [g impactOccurredWithIntensity:(CGFloat)(intensity < 0.05f ? 0.05f : (intensity > 1.0f ? 1.0f : intensity))];
        else
            [g impactOccurred];
        [g prepare];
    }
}

void OctagonHaptics_Notify(int type)
{
    if (@available(iOS 10.0, *))
    {
        if (octagonNotify == nil) octagonNotify = [[UINotificationFeedbackGenerator alloc] init];
        UINotificationFeedbackType t = type == 1 ? UINotificationFeedbackTypeWarning : (type == 2 ? UINotificationFeedbackTypeError : UINotificationFeedbackTypeSuccess);
        [octagonNotify notificationOccurred:t];
        [octagonNotify prepare];
    }
}

/// A buzz that rises over `seconds` to `peak` (0..1), then three sharp taps: the hand that taps on the mat. Phones without
/// Core Haptics get three heavy impacts.
void OctagonHaptics_Squeeze(float seconds, float peak)
{
    float p = peak < 0.1f ? 0.1f : (peak > 1.0f ? 1.0f : peak);
    float d = seconds < 0.2f ? 0.2f : (seconds > 3.0f ? 3.0f : seconds);
    if (@available(iOS 13.0, *))
    {
        @autoreleasepool
        {
            if (octagonEngine == nil && !octagonNoEngine)
            {
                NSError *error = nil;
                CHHapticEngine *e = [CHHapticEngine capabilitiesForHardware].supportsHaptics ? [[CHHapticEngine alloc] initAndReturnError:&error] : nil;
                if (e == nil || error != nil) octagonNoEngine = YES;
                else
                {
                    e.playsHapticsOnly = YES;
                    e.autoShutdownEnabled = YES; // it sleeps between squeezes and is started again below
                    octagonEngine = e;
                }
            }
            CHHapticEngine *engine = (CHHapticEngine *)octagonEngine;
            NSError *error = nil;
            if (engine != nil && [engine startAndReturnError:&error] && error == nil)
            {
                NSMutableArray *events = [NSMutableArray array];
                CHHapticEventParameter *hi = OCTAGON_AUTORELEASE([[CHHapticEventParameter alloc] initWithParameterID:CHHapticEventParameterIDHapticIntensity value:p]);
                CHHapticEventParameter *soft = OCTAGON_AUTORELEASE([[CHHapticEventParameter alloc] initWithParameterID:CHHapticEventParameterIDHapticSharpness value:0.2f]);
                CHHapticEventParameter *sharp = OCTAGON_AUTORELEASE([[CHHapticEventParameter alloc] initWithParameterID:CHHapticEventParameterIDHapticSharpness value:0.85f]);
                NSArray *buzzLike = @[hi, soft], *tapLike = @[hi, sharp];
                [events addObject:OCTAGON_AUTORELEASE([[CHHapticEvent alloc] initWithEventType:CHHapticEventTypeHapticContinuous parameters:buzzLike relativeTime:0 duration:d])];
                for (int i = 0; i < 3; i++)
                    [events addObject:OCTAGON_AUTORELEASE([[CHHapticEvent alloc] initWithEventType:CHHapticEventTypeHapticTransient parameters:tapLike relativeTime:d + 0.08 + i * 0.14])];
                // the buzz rises from a fifth of its strength to all of it
                NSArray *points = @[
                    OCTAGON_AUTORELEASE([[CHHapticParameterCurveControlPoint alloc] initWithRelativeTime:0 value:0.2f]),
                    OCTAGON_AUTORELEASE([[CHHapticParameterCurveControlPoint alloc] initWithRelativeTime:d * 0.6 value:0.55f]),
                    OCTAGON_AUTORELEASE([[CHHapticParameterCurveControlPoint alloc] initWithRelativeTime:d value:1.0f])];
                CHHapticParameterCurve *curve = OCTAGON_AUTORELEASE([[CHHapticParameterCurve alloc] initWithParameterID:CHHapticDynamicParameterIDHapticIntensityControl controlPoints:points relativeTime:0]);
                CHHapticPattern *pattern = OCTAGON_AUTORELEASE([[CHHapticPattern alloc] initWithEvents:events parameterCurves:@[curve] error:&error]);
                id<CHHapticPatternPlayer> player = pattern != nil && error == nil ? [engine createPlayerWithPattern:pattern error:&error] : nil;
                if (player != nil && error == nil && [player startAtTime:CHHapticTimeImmediate error:&error])
                {
#if !__has_feature(objc_arc)
                    [octagonPlayer release];
                    [player retain];
#endif
                    octagonPlayer = player;
                    return;
                }
            }
        }
    }
    for (int i = 0; i < 3; i++) OctagonHaptics_Impact(2, p);
}

void OctagonHaptics_Selection(void)
{
    if (@available(iOS 10.0, *))
    {
        if (octagonSelect == nil) octagonSelect = [[UISelectionFeedbackGenerator alloc] init];
        [octagonSelect selectionChanged];
        [octagonSelect prepare];
    }
}

}
