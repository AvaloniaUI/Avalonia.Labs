#if !ANDROID
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using AppleInterop;
using Avalonia.Logging;
using Avalonia.Threading;

namespace Avalonia.Labs.Notifications.Apple;

[SupportedOSPlatform("ios")]
[SupportedOSPlatform("macos")]
internal class AppleNativeNotificationManager : INativeNotificationManagerImpl, IDisposable
{
    private readonly string _identifier;
    private readonly UNUserNotificationCenterDelegate _notificationDelegate;
    private readonly Dictionary<string, (INativeNotification, UNNotificationRequest)> _notifications = [];
    private Task<bool>? _pendingAuthorization;
    // Shown but still waiting for permission. Close() takes them out so they aren't posted afterwards.
    private readonly HashSet<AppleNativeNotification> _waitingForPermission = [];

    public AppleNativeNotificationManager(string identifier)
    {
        _identifier = identifier;
        _notificationDelegate = new UNUserNotificationCenterDelegate();
        ChannelManager = new AppleNotificationChannelManager();
    }

    public AppleNotificationChannelManager ChannelManager { get; }
    public bool ClearOnClose { get; set; }
    NotificationChannelManager INativeNotificationManagerImpl.ChannelManager => ChannelManager;

    public IReadOnlyDictionary<uint, INativeNotification> ActiveNotifications =>
        _notifications.ToDictionary(
            n => n.Value.Item1.Id,
            n => n.Value.Item1);

    public INativeNotification? CreateNotification(string? category)
    {
        var channel = ChannelManager?.GetChannel(category ?? NotificationChannelManager.DefaultChannel) ??
                      ChannelManager?.AddChannel(new NotificationChannel(NotificationChannelManager.DefaultChannel, NotificationChannelManager.DefaultChannelLabel));

        if (channel == null)
        {
            return null;
        }

        return new AppleNativeNotification(channel, _identifier, this);
    }

    public void CloseAll()
    {
        UNUserNotificationCenter.Current?.RemoveAll();
        _notifications.Clear();
        _waitingForPermission.Clear();
    }

    public event EventHandler<NativeNotificationCompletedEventArgs>? NotificationCompleted;

    public void Initialize(AppNotificationOptions? options)
    {
        var current = UNUserNotificationCenter.Current;
        _notificationDelegate.DidReceiveNotificationResponse += NotificationDelegateOnDidReceiveNotificationResponse;
        current.Delegate = _notificationDelegate;

        // Categories are only registered here, and CreateNotification would add the default channel too late.
        if (ChannelManager.GetChannel(NotificationChannelManager.DefaultChannel) is null)
            ChannelManager.AddChannel(new NotificationChannel(NotificationChannelManager.DefaultChannel, NotificationChannelManager.DefaultChannelLabel));

        current.SetNotificationCategories(ChannelManager.ToSet());
    }

    private void NotificationDelegateOnDidReceiveNotificationResponse(object? sender, (string notificationId, string actionId, string? userText) e)
    {
        if (!_notifications.TryGetValue(e.notificationId, out var notificationTuple))
            return;

        const string defaultActionId = "com.apple.UNNotificationDefaultActionIdentifier";
        const string dismissActionId = "com.apple.UNNotificationDismissActionIdentifier";
        var isActivated = e.actionId == defaultActionId;
        var isCancelled = e.actionId == dismissActionId;
        NotificationCompleted?.Invoke(this, new NativeNotificationCompletedEventArgs
        {
            NotificationId = notificationTuple.Item1.Id,
            NotificationTag = notificationTuple.Item1.Tag,
            IsActivated = isActivated,
            IsCancelled = isCancelled,
            ActionTag = isActivated || isCancelled ? null : e.actionId,
            UserData = e.userText
        });
    }

    public void Dispose()
    {
        if (ClearOnClose)
            CloseAll();

        _notificationDelegate.DidReceiveNotificationResponse -= NotificationDelegateOnDidReceiveNotificationResponse;
        UNUserNotificationCenter.Current.Delegate = null;
    }

    // A second requestAuthorization while the permission prompt is up fails right away with
    // UNErrorCodeNotificationsNotAllowed, so notifications shown before the user answers share one request.
    private async Task<bool> RequestAuthorization()
    {
        var request = _pendingAuthorization ??= UNUserNotificationCenter.Current.RequestAlertAuthorization();
        try
        {
            return await request;
        }
        finally
        {
            if (_pendingAuthorization == request)
                _pendingAuthorization = null;
        }
    }

    public async void Show(AppleNativeNotification appleNativeNotification)
    {
        var current = UNUserNotificationCenter.Current;
        _waitingForPermission.Add(appleNativeNotification);
        bool authorized;
        try
        {
            authorized = await RequestAuthorization();
        }
        catch (Exception ex)
        {
            Logger
                .TryGet(LogEventLevel.Warning, LogArea.Platform)?
                .Log(this, "Notification authorization failed: {Message}", ex.Message);
            authorized = false;
        }

        // Close() or CloseAll() while we were waiting already took it out.
        if (!_waitingForPermission.Remove(appleNativeNotification) || !authorized)
            return;

        var content = new UNMutableNotificationContent();
        content.Title = CFString.Create(appleNativeNotification.Title);
        content.Body = CFString.Create(appleNativeNotification.Message);
        content.CategoryIdentifier = CFString.Create(appleNativeNotification.Category);

        var request = UNNotificationRequest.FromIdentifier(
            CFString.Create(appleNativeNotification.AppleIdentifier), content);
        _notifications[appleNativeNotification.AppleIdentifier] = (appleNativeNotification, request);

        try
        {
            await current.Add(request);
        }
        catch (Exception ex)
        {
            if (_notifications.TryGetValue(appleNativeNotification.AppleIdentifier, out var entry) && entry.Item2 == request)
                _notifications.Remove(appleNativeNotification.AppleIdentifier);
            Logger
                .TryGet(LogEventLevel.Warning, LogArea.Platform)?
                .Log(this, "Unable to show notification {Id}: {Message}", appleNativeNotification.Id, ex.Message);
            return;
        }

        if (appleNativeNotification.Expiration is { } expiration)
        {
            DispatcherTimer.RunOnce(() => Close(appleNativeNotification), expiration);
        }
    }

    public void Close(AppleNativeNotification appleNativeNotification)
    {
        _waitingForPermission.Remove(appleNativeNotification);
        UNUserNotificationCenter.Current.Remove(appleNativeNotification.AppleIdentifier);
        _notifications.Remove(appleNativeNotification.AppleIdentifier);
    }
}

#endif
