using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Storage;

namespace SwimCoach;

/// <summary>
/// Sends anonymous installation and app-usage events to the SwimCoach statistics API.
/// No athlete, session, timing, birth-date, or contact data is collected here.
/// Events are queued locally and never block app startup.
/// </summary>
internal static class StatisticsService
{
    private const string ApiUrl =
        "https://swimcoach-stats-api.krubigswim.workers.dev/v1/event";

    private const string DeviceIdKey = "swimcoach_stats_device_id";
    private const string LastVersionKey = "swimcoach_stats_last_version";
    private const string LastHeartbeatKey = "swimcoach_stats_last_heartbeat";
    private const string PendingEventsKey = "swimcoach_stats_pending_events";
    private const int MaximumPendingEvents = 100;

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(5)
    };

    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    public static async Task TrackLaunchAsync()
    {
        try
        {
            await Gate.WaitAsync();

            try
            {
                var deviceId = GetOrCreateDeviceId();
                var appVersion = AppInfo.Current.VersionString;

                if (string.IsNullOrWhiteSpace(appVersion))
                    appVersion = "unknown";

                var previousVersion = Preferences.Get(LastVersionKey, string.Empty);

                if (string.IsNullOrWhiteSpace(previousVersion))
                {
                    // First time this installation participates in statistics.
                    // Existing users upgrading to a telemetry-enabled build will
                    // also be enrolled as first_install because no earlier
                    // telemetry baseline exists on their device.
                    Enqueue(deviceId, "first_install", appVersion);
                }
                else if (!string.Equals(
                    previousVersion,
                    appVersion,
                    StringComparison.Ordinal))
                {
                    // The new version is recorded only after the app has launched
                    // successfully following installation.
                    Enqueue(deviceId, "update_success", appVersion);
                }

                Enqueue(deviceId, "app_open", appVersion);

                var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
                var lastHeartbeat = Preferences.Get(LastHeartbeatKey, string.Empty);

                if (!string.Equals(lastHeartbeat, today, StringComparison.Ordinal))
                {
                    Enqueue(deviceId, "heartbeat", appVersion);
                    Preferences.Set(LastHeartbeatKey, today);
                }

                Preferences.Set(LastVersionKey, appVersion);

                await FlushPendingEventsAsync();
            }
            finally
            {
                Gate.Release();
            }
        }
        catch
        {
            // Statistics are best-effort. Never prevent the app from opening.
        }
    }

    private static string GetOrCreateDeviceId()
    {
        var existing = Preferences.Get(DeviceIdKey, string.Empty);

        if (Guid.TryParse(existing, out var parsed))
            return parsed.ToString("D");

        var created = Guid.NewGuid().ToString("D");
        Preferences.Set(DeviceIdKey, created);
        return created;
    }

    private static void Enqueue(
        string deviceId,
        string eventType,
        string appVersion)
    {
        var pending = ReadPendingEvents();

        // Avoid adding another pending event of the same type and version.
        // The server also performs authoritative duplicate protection.
        if (pending.Any(item =>
            item.EventType == eventType &&
            item.AppVersion == appVersion &&
            item.DeviceId == deviceId))
        {
            return;
        }

        if (pending.Count >= MaximumPendingEvents)
            return;

        pending.Add(new PendingEvent
        {
            DeviceId = deviceId,
            EventId = Guid.NewGuid().ToString("D"),
            EventType = eventType,
            AppVersion = appVersion
        });

        SavePendingEvents(pending);
    }

    private static List<PendingEvent> ReadPendingEvents()
    {
        try
        {
            var raw = Preferences.Get(PendingEventsKey, string.Empty);

            if (string.IsNullOrWhiteSpace(raw))
                return new List<PendingEvent>();

            return JsonSerializer.Deserialize<List<PendingEvent>>(
                raw, JsonOptions) ?? new List<PendingEvent>();
        }
        catch
        {
            return new List<PendingEvent>();
        }
    }

    private static void SavePendingEvents(List<PendingEvent> pending)
    {
        Preferences.Set(
            PendingEventsKey,
            JsonSerializer.Serialize(pending, JsonOptions));
    }

    private static async Task FlushPendingEventsAsync()
    {
        var pending = ReadPendingEvents();

        while (pending.Count > 0)
        {
            var item = pending[0];

            try
            {
                using var response = await Http.PostAsJsonAsync(
                    ApiUrl, item, JsonOptions);

                if (!response.IsSuccessStatusCode)
                    break;

                pending.RemoveAt(0);
                SavePendingEvents(pending);
            }
            catch
            {
                // Keep the unsent event and retry on a later app launch.
                break;
            }
        }
    }

    private sealed class PendingEvent
    {
        public string DeviceId { get; set; } = string.Empty;
        public string EventId { get; set; } = string.Empty;
        public string EventType { get; set; } = string.Empty;
        public string AppVersion { get; set; } = string.Empty;
    }
}
