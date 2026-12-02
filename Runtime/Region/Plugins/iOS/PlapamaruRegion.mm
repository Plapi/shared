#import <Foundation/Foundation.h>

extern "C" {

char *PlapamaruRegion_CountryCode() {
    NSString *code = [[NSLocale currentLocale] objectForKey:NSLocaleCountryCode];
    if (code == nil) {
        return NULL;
    }
    return strdup([code UTF8String]);
}

}
