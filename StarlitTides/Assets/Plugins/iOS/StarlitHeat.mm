// Starlit Tides: how warm the phone is (PhoneHeat.cs asks every couple of seconds).
// 0 nominal, 1 fair, 2 serious (iOS now shows games at 30 fps at most), 3 critical.

#import <Foundation/Foundation.h>

extern "C" int StarlitThermalState()
{
    return (int)[NSProcessInfo processInfo].thermalState;
}
