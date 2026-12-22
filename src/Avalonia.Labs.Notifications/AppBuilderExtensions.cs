using System;
using Avalonia.Labs.Notifications.Apple;
using Avalonia.Logging;
using Avalonia.Threading;

namespace Avalonia.Labs.Notifications
{
    public static class AppBuilderExtensions
    {
        public static AppBuilder WithAppNotifications(this AppBuilder appBuilder
#if ANDROID
            , global::Android.Content.Context context
#endif
            , AppNotificationOptions? options = null
            )
        {
            INativeNotificationManagerImpl notificationManager;
#if ANDROID
            notificationManager = new Android.NativeNotificationManager(context);
#else
            if (OperatingSystem.IsMacOS() || OperatingSystem.IsIOS())
            {
                if (!OperatingSystem.IsMacOSVersionAtLeast(10, 14) && !OperatingSystem.IsIOSVersionAtLeast(10))
                    return appBuilder;

                var identifier = AppleInterop.Bundle.GetMainBundleIdentifier();
                if (identifier is null)
                    return appBuilder;

                if (OperatingSystem.IsMacOS() && AppleInterop.AppIdentity.GetNotificationsUnavailableReason(identifier) is { } reason)
                {
                    // Every Show() would fail with "Notifications are not allowed for this application" otherwise.
                    Logger.TryGet(LogEventLevel.Warning, LogArea.Platform)?.Log(null, "Notifications are unavailable: {Reason}", reason);
                    return appBuilder;
                }

                notificationManager = new AppleNativeNotificationManager(identifier);
            }
#if INCLUDE_WINDOWS
            else if (OperatingSystem.IsWindows())
            {
                if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763))
                    return appBuilder;

                notificationManager = new Windows.NativeNotificationManager();
            }
#endif
#if INCLUDE_LINUX
            else if (OperatingSystem.IsLinux())
            {
                notificationManager = new Linux.LinuxNativeNotificationManager();
            }
#endif
#if BROWSER
            else if (OperatingSystem.IsBrowser())
            {
                notificationManager = new Browser.BrowserNotificationManager();
            }
#endif
            else
            {
                return appBuilder;
            }
#endif
            NativeNotificationManager.RegisterNativeNotificationManager(notificationManager);

            foreach (var channel in options?.Channels ?? [])
            {
                notificationManager.ChannelManager.AddChannel(channel);
            }

            notificationManager.ClearOnClose = options?.ClearOnAppClose ?? false;

            return appBuilder.AfterSetup((a) =>
            {
                notificationManager.Initialize(options);
                Dispatcher.UIThread.ShutdownStarted += (sender, args) =>
                {
                    notificationManager.Dispose();
                };
            });
        }
    }
}
