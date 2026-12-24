#import <AppKit/AppKit.h>

// 只居中游戏主窗口（标题精确匹配 productName），绝不动编辑器窗口
// 独立构建窗口标题 == productName("XingXianStorm")；编辑器窗口标题含额外文本
void XingXianCenterWindow()
{
    @autoreleasepool {
        NSArray *windows = [NSApp windows];
        NSWindow *target = nil;
        for (NSWindow *w in windows)
        {
            if (![w isVisible]) continue;
            NSString *t = w.title ?: @"";
            if ([t isEqualToString:@"XingXianStorm"])
            {
                target = w;
                break;
            }
        }
        if (target == nil)
        {
            NSLog(@"[XingXian] no game window found (editor mode, skip)");
            return;
        }

        // 取消最大化/缩放状态（macOS 记住的 zoom 状态会导致渲染全屏）
        if ([target isZoomed]) { [target zoom:nil]; }
        [target setStyleMask:(target.styleMask & ~NSWindowStyleMaskResizable)]; // 临时锁定尺寸
        [target setStyleMask:(target.styleMask | NSWindowStyleMaskResizable)];

        NSScreen *screen = [target screen] ?: [NSScreen mainScreen];
        NSRect vf = screen.visibleFrame;
        NSLog(@"[XingXian] visibleFrame=%@ currentFrame=%@", NSStringFromRect(vf), NSStringFromRect(target.frame));

        // 目标尺寸：9:16，适配可见区域
        CGFloat targetH = MIN(860.0, vf.size.height - 60.0);
        if (targetH < 500) targetH = vf.size.height - 40.0;
        CGFloat targetW = targetH * 9.0 / 16.0;

        NSRect f = target.frame;
        f.size = NSMakeSize(targetW, targetH);
        f.origin = NSMakePoint(
            vf.origin.x + (vf.size.width - targetW) / 2.0,
            vf.origin.y + (vf.size.height - targetH) / 2.0);
        [target setFrameAutosaveName:@""];
        [target setFrame:f display:YES animate:NO];
        NSLog(@"[XingXian] resized+centered to %@", NSStringFromRect(f));
    }
}
