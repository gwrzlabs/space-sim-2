// Loaded into Godot by harness.sh (DYLD_INSERT_LIBRARIES) for tool runs only, so they never show a window
// or take focus. Godot 4.7 activates itself whenever it shows its main window
// (DisplayServerMacOS::show_window calls activateApplication) and has no setting to stop that.
// The tools do not need the window: they draw off screen and force each frame themselves.
#import <AppKit/AppKit.h>
#import <objc/runtime.h>

static void ignoreObject(id self, SEL _cmd, id sender) {}
static void ignoreFlag(id self, SEL _cmd, BOOL flag) {}
static void ignore(id self, SEL _cmd) {}
static BOOL refuseOptions(id self, SEL _cmd, NSUInteger options) { return NO; }

static BOOL (*setPolicy)(id, SEL, NSApplicationActivationPolicy);
// Accessory: no Dock icon and no menu bar, whatever Godot asks for.
static BOOL setAccessoryPolicy(id self, SEL _cmd, NSApplicationActivationPolicy policy) {
	return setPolicy(self, _cmd, NSApplicationActivationPolicyAccessory);
}

static void replace(Class type, SEL selector, IMP with) {
	Method method = class_getInstanceMethod(type, selector);
	if (method) method_setImplementation(method, with);
}

__attribute__((constructor)) static void quiet(void) {
	replace([NSApplication class], @selector(activateIgnoringOtherApps:), (IMP)ignoreFlag);
	replace([NSApplication class], NSSelectorFromString(@"activate"), (IMP)ignore);
	replace([NSRunningApplication class], @selector(activateWithOptions:), (IMP)refuseOptions);
	replace([NSWindow class], @selector(makeKeyAndOrderFront:), (IMP)ignoreObject);
	replace([NSWindow class], @selector(orderFront:), (IMP)ignoreObject);
	replace([NSWindow class], @selector(orderFrontRegardless), (IMP)ignore);

	Method policy = class_getInstanceMethod([NSApplication class], @selector(setActivationPolicy:));
	setPolicy = (BOOL (*)(id, SEL, NSApplicationActivationPolicy))method_getImplementation(policy);
	method_setImplementation(policy, (IMP)setAccessoryPolicy);
}
