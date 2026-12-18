using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace AppleInterop;

internal sealed unsafe partial class CFString : IDisposable
{
    private readonly IntPtr _cfString;

    private CFString(IntPtr cfString)
    {
        _cfString = cfString;
    }

    public IntPtr Handle => _cfString;

    public static string? GetString(IntPtr cfString)
    {
        return FromHandle(cfString).GetString();
    }

    public static CFString FromHandle(IntPtr handle)
    {
        return new CFString(handle);
    }

    [return: NotNullIfNotNull(nameof(value))]
    public static CFString? Create(string? value)
    {
        if (value != null)
        {
            return new CFString(CFStringCreateWithCString(IntPtr.Zero, value, /* kCFStringEncodingUTF8 */ 0x08000100));
        }
        else return null;
    }

    public string? GetString()
    {
        if (_cfString == IntPtr.Zero)
            return null;

        var utf8String = CFStringGetCStringPtr(_cfString, /* kCFStringEncodingUTF8 */ 0x08000100);
        if (utf8String != IntPtr.Zero)
        {
            return Marshal.PtrToStringUTF8(utf8String);
        }

        // Not stored as UTF-8 (any non-ASCII text, like a reply typed by the user): copy the UTF-16 code units.
        var length = (int)CFStringGetLength(_cfString);
        return string.Create(length, _cfString, static (span, cfString) =>
        {
            fixed (char* buffer = span)
            {
                CFStringGetCharacters(cfString, new CFRange(0, span.Length), buffer);
            }
        });
    }

    public void Dispose()
    {
        CFRelease(_cfString);
    }

    private const string CoreFoundationLibrary = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    [DllImport(CoreFoundationLibrary)]
    private static extern IntPtr CFStringGetCStringPtr(IntPtr cfString, long encoding);

    [DllImport(CoreFoundationLibrary)]
    private static extern nint CFStringGetLength(IntPtr cfString);

    [DllImport(CoreFoundationLibrary)]
    private static extern void CFStringGetCharacters(IntPtr cfString, CFRange range, char* buffer);

    private readonly struct CFRange(nint location, nint length)
    {
        public readonly nint Location = location;
        public readonly nint Length = length;
    }

    [DllImport(CoreFoundationLibrary)]
    private static extern void CFRelease(IntPtr ptr);

    [LibraryImport(CoreFoundationLibrary, StringMarshalling = StringMarshalling.Utf8)]
    private static partial IntPtr CFStringCreateWithCString(IntPtr cfString, string str, long encoding);
}
