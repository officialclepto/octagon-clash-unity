// Octagon Clash haptics for iOS (Taptic Engine). Called from Runtime/Presentation/Haptics.cs through DllImport("__Internal").
// Works with or without ARC: the generators are kept in statics and created once.
#import <UIKit/UIKit.h>

static UIImpactFeedbackGenerator *octagonImpact[4];
static UINotificationFeedbackGenerator *octagonNotify;
static UISelectionFeedbackGenerator *octagonSelect;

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
