#if INCLUDE_WINDOWS
using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;
using Avalonia.Labs.Notifications.Windows.WinRT;

namespace Avalonia.Labs.Notifications.Windows;

internal enum ToastDismissalReason
{
    UserCanceled,
    ApplicationHidden,
    TimedOut
}

[GeneratedComInterface]
[Guid("3F89D935-D9CB-4538-A0F0-FFE7659938F8")]
internal partial interface IToastDismissedEventArgs : IInspectable
{
    ToastDismissalReason GetReason();
}

// TypedEventHandler<ToastNotification, ToastDismissedEventArgs>. The IID is derived from the
// parameterized type signature, like every WinRT generic instance.
[GeneratedComInterface]
[Guid("61C2402F-0ED0-5A18-AB69-59F4AA99A368")]
internal partial interface IToastDismissedEventHandler
{
    void Invoke(nint sender, nint args);
}

// Marker that lets WinRT call the handler from any thread instead of marshaling it.
[GeneratedComInterface]
[Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90")]
internal partial interface IAgileObject
{
}

[GeneratedComClass]
[SupportedOSPlatform("windows10.0.17763.0")]
internal partial class ToastDismissedEventHandler(Action<ToastDismissalReason> onDismissed) : IToastDismissedEventHandler, IAgileObject
{
    public void Invoke(nint sender, nint args)
    {
        var eventArgs = (IToastDismissedEventArgs)NativeWinRTMethods.ComWrappers.GetOrCreateObjectForComInstance(args, CreateObjectFlags.None);
        onDismissed(eventArgs.GetReason());
    }

    /// <summary>Subscribes to <paramref name="toast"/>'s Dismissed event.</summary>
    public static void Subscribe(IToastNotification toast, Action<ToastDismissalReason> onDismissed)
    {
        var unknown = NativeWinRTMethods.ComWrappers.GetOrCreateComInterfaceForObject(new ToastDismissedEventHandler(onDismissed), CreateComInterfaceFlags.None);
        try
        {
            var iid = typeof(IToastDismissedEventHandler).GUID;
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(unknown, in iid, out var handler));
            try
            {
                // The toast keeps its own reference until it goes away, we don't need the token.
                toast.AddDismissed(handler);
            }
            finally
            {
                Marshal.Release(handler);
            }
        }
        finally
        {
            Marshal.Release(unknown);
        }
    }
}
#endif
