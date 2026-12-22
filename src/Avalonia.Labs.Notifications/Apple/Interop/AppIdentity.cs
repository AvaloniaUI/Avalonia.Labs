using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace AppleInterop;

// usernoted looks the app up by bundle ID and checks the bundle's signature. If either fails, macOS refuses
// every authorization request with UNErrorCodeNotificationsNotAllowed and never shows a prompt.
[SupportedOSPlatform("macos")]
internal static class AppIdentity
{
    /// <summary>Why macOS won't show notifications for this process, or null if nothing's known to be wrong.</summary>
    public static string? GetNotificationsUnavailableReason(string bundleIdentifier)
    {
        using var id = CFString.Create(bundleIdentifier);
        var urls = LSCopyApplicationURLsForBundleIdentifier(id.Handle, IntPtr.Zero);
        if (urls == IntPtr.Zero)
            return $"Launch Services doesn't know an app with bundle identifier {bundleIdentifier}. "
                   + "That happens when the app runs from a temporary or hidden folder; move it to /Applications or ~/Applications.";
        CFRelease(urls);

        // A bundle put together by hand (publish output copied into Contents/MacOS) only has the apphost's own
        // signature and no resource seal. Validating the whole signature would hash every file in the bundle,
        // checking that the seal exists is enough to catch that case.
        var executableDir = Path.GetDirectoryName(Environment.ProcessPath);
        var contentsDir = Path.GetDirectoryName(executableDir);
        if (contentsDir is not null && Path.GetFileName(executableDir) == "MacOS" && Path.GetFileName(contentsDir) == "Contents"
            && !File.Exists(Path.Combine(contentsDir, "_CodeSignature", "CodeResources")))
            return "The app bundle isn't signed as a whole (Contents/_CodeSignature/CodeResources is missing). "
                   + "Sign it after copying files into it, e.g. codesign --force --deep -s - YourApp.app.";

        return null;
    }

    private const string CoreServicesLibrary = "/System/Library/Frameworks/CoreServices.framework/CoreServices";
    private const string CoreFoundationLibrary = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    [DllImport(CoreServicesLibrary)]
    private static extern IntPtr LSCopyApplicationURLsForBundleIdentifier(IntPtr bundleIdentifier, IntPtr outError);

    [DllImport(CoreFoundationLibrary)]
    private static extern void CFRelease(IntPtr cf);
}
