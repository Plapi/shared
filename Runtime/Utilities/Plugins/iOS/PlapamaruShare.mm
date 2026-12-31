#import <UIKit/UIKit.h>

extern "C" UIViewController *UnityGetGLViewController();

extern "C" {

bool PlapamaruShare_Text(const char *text) {
    UIViewController *root = UnityGetGLViewController();
    if (root == nil || text == NULL) {
        return false;
    }
    NSString *shared = [NSString stringWithUTF8String:text];
    if (shared == nil) {
        return false;
    }
    UIActivityViewController *sheet = [[UIActivityViewController alloc] initWithActivityItems:@[shared] applicationActivities:nil];
    UIPopoverPresentationController *popover = sheet.popoverPresentationController;
    popover.sourceView = root.view;
    popover.sourceRect = CGRectMake(CGRectGetMidX(root.view.bounds), CGRectGetMidY(root.view.bounds), 1, 1);
    popover.permittedArrowDirections = 0;
    [root presentViewController:sheet animated:YES completion:nil];
    return true;
}

}
