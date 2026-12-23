// Starlit Tides: short taptic feedback for game events (Haptics.cs calls it).
// style 0 light, 1 medium, 2 heavy impact, 3 selection tick.

#import <UIKit/UIKit.h>

extern "C" void StarlitHaptic(int style)
{
    if (style == 3)
    {
        UISelectionFeedbackGenerator* tick = [[UISelectionFeedbackGenerator alloc] init];
        [tick selectionChanged];
        return;
    }
    UIImpactFeedbackStyle s = style == 0 ? UIImpactFeedbackStyleLight : style == 1 ? UIImpactFeedbackStyleMedium : UIImpactFeedbackStyleHeavy;
    UIImpactFeedbackGenerator* impact = [[UIImpactFeedbackGenerator alloc] initWithStyle:s];
    [impact impactOccurred];
}
