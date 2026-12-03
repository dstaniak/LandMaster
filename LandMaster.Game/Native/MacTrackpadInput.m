#import <AppKit/AppKit.h>
#include <math.h>

typedef struct
{
    double panX;
    double panY;
    double rotation;
    double zoomLog;
} LMTrackpadFrame;

@interface LMTrackpadInput : NSObject
@property(nonatomic, weak) NSWindow *window;
@property(nonatomic, strong) id monitor;
@property(nonatomic, strong) id focusObserver;
@property(nonatomic, strong) id applicationObserver;
@property(nonatomic) BOOL enabled;
@property(nonatomic) BOOL scrollSequenceStarted;
@property(nonatomic) BOOL pinchSequenceStarted;
@property(nonatomic) LMTrackpadFrame pending;
- (void)reset;
- (BOOL)acceptsScrollEvent:(NSEvent *)event;
- (BOOL)acceptsPinchPhase:(NSEventPhase)phase;
- (void)receiveEvent:(NSEvent *)event;
@end

@implementation LMTrackpadInput
- (void)reset
{
    self.pending = (LMTrackpadFrame){0};
    self.enabled = NO;
    self.scrollSequenceStarted = NO;
    self.pinchSequenceStarted = NO;
}

- (BOOL)acceptsScrollEvent:(NSEvent *)event
{
    NSEventPhase phase = event.phase;
    NSEventPhase momentum = event.momentumPhase;
    if (phase == NSEventPhaseNone && momentum == NSEventPhaseNone)
    {
        // Ordinary wheel events have no gesture sequence to resume.
        return YES;
    }

    if ((phase & (NSEventPhaseBegan | NSEventPhaseMayBegin)) != 0)
    {
        self.scrollSequenceStarted = YES;
    }

    BOOL accepted = self.scrollSequenceStarted;
    if ((phase & NSEventPhaseCancelled) != 0 ||
        (momentum & NSEventPhaseCancelled) != 0)
    {
        self.scrollSequenceStarted = NO;
        return NO;
    }

    if ((momentum & NSEventPhaseEnded) != 0)
    {
        self.scrollSequenceStarted = NO;
    }

    // Finger-up (phase Ended) can be followed by momentum Began. Keep this
    // sequence eligible, but a reset must require a new physical gesture.
    return accepted;
}

- (BOOL)acceptsPinchPhase:(NSEventPhase)phase
{
    if (phase == NSEventPhaseNone)
    {
        // Some event producers do not provide pinch phases. Each such event
        // remains usable; a phased Changed event still needs its own beginning.
        return YES;
    }

    if ((phase & (NSEventPhaseBegan | NSEventPhaseMayBegin)) != 0)
    {
        self.pinchSequenceStarted = YES;
    }

    BOOL accepted = self.pinchSequenceStarted;
    if ((phase & (NSEventPhaseEnded | NSEventPhaseCancelled)) != 0)
    {
        self.pinchSequenceStarted = NO;
    }

    return accepted && (phase & NSEventPhaseCancelled) == 0;
}

- (void)receiveEvent:(NSEvent *)event
{
    NSWindow *window = self.window;
    if (!NSApp.isActive || !window.isKeyWindow)
    {
        [self reset];
        return;
    }

    if (!self.enabled || event.window != window)
    {
        return;
    }

    NSView *content = window.contentView;
    NSPoint location = [content convertPoint:event.locationInWindow fromView:nil];
    if (!NSPointInRect(location, content.bounds))
    {
        return;
    }

    LMTrackpadFrame frame = self.pending;
    if (event.type == NSEventTypeMagnify)
    {
        if (![self acceptsPinchPhase:event.phase])
        {
            return;
        }

        double magnification = event.magnification;
        if (isfinite(magnification) && magnification > -1.0)
        {
            // Product of pinch factors becomes an additive delta between updates.
            frame.zoomLog += log1p(magnification);
        }
    }
    else if (event.type == NSEventTypeScrollWheel)
    {
        if (![self acceptsScrollEvent:event])
        {
            return;
        }

        // Precise deltas are screen points, matching MonoGame's client pixels.
        // Coarse wheel deltas are lines; give each line a useful pan distance.
        double scale = event.hasPreciseScrollingDeltas ? 1.0 : 32.0;
        double x = event.scrollingDeltaX * scale;
        double y = event.scrollingDeltaY * scale;
        if (isfinite(x) && isfinite(y))
        {
            if ((event.modifierFlags & NSEventModifierFlagShift) != 0)
            {
                frame.rotation += x * 0.005;
            }
            else
            {
                // Positive AppKit deltas move content right/down. They already
                // include the user's natural-scroll preference; do not invert again.
                frame.panX += x;
                frame.panY += y;
            }
        }
    }

    self.pending = frame;
}

- (void)dealloc
{
    if (_monitor != nil)
    {
        [NSEvent removeMonitor:_monitor];
    }
    NSNotificationCenter *center = NSNotificationCenter.defaultCenter;
    if (_focusObserver != nil)
    {
        [center removeObserver:_focusObserver];
    }
    if (_applicationObserver != nil)
    {
        [center removeObserver:_applicationObserver];
    }
}
@end

// Every entry point is called on the game's main/AppKit thread. The monitor
// observes this application only and leaves delivery to SDL and ImGui unchanged.
__attribute__((visibility("default"))) void *LandMasterTrackpadCreate(void *nativeWindow)
{
    if (![NSThread isMainThread] || nativeWindow == NULL)
    {
        return NULL;
    }

    LMTrackpadInput *input = [LMTrackpadInput new];
    input.window = (__bridge NSWindow *)nativeWindow;
    __weak LMTrackpadInput *weakInput = input;
    input.monitor = [NSEvent addLocalMonitorForEventsMatchingMask:
        NSEventMaskScrollWheel | NSEventMaskMagnify handler:^NSEvent *(NSEvent *event)
    {
        [weakInput receiveEvent:event];
        return event;
    }];

    NSNotificationCenter *center = NSNotificationCenter.defaultCenter;
    input.focusObserver = [center addObserverForName:NSWindowDidResignKeyNotification
        object:input.window queue:nil usingBlock:^(__unused NSNotification *notification)
    {
        [weakInput reset];
    }];
    input.applicationObserver = [center addObserverForName:NSApplicationDidResignActiveNotification
        object:NSApp queue:nil usingBlock:^(__unused NSNotification *notification)
    {
        [weakInput reset];
    }];

    if (input.monitor == nil)
    {
        return NULL;
    }
    return (__bridge_retained void *)input;
}

__attribute__((visibility("default"))) void LandMasterTrackpadRead(
    void *handle, int enabled, LMTrackpadFrame *frame)
{
    LMTrackpadInput *input = (__bridge LMTrackpadInput *)handle;
    BOOL canRead = enabled != 0 && NSApp.isActive && input.window.isKeyWindow;
    if (!canRead)
    {
        [input reset];
        *frame = (LMTrackpadFrame){0};
        return;
    }

    *frame = input.pending;
    input.pending = (LMTrackpadFrame){0};
    input.enabled = canRead;
}

__attribute__((visibility("default"))) void LandMasterTrackpadReset(void *handle)
{
    [(__bridge LMTrackpadInput *)handle reset];
}

__attribute__((visibility("default"))) void LandMasterTrackpadDestroy(void *handle)
{
    // Releasing the owned bridge removes the monitor and both focus observers.
    __unused LMTrackpadInput *input = (__bridge_transfer LMTrackpadInput *)handle;
}
