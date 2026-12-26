using System.Globalization;

namespace Vendora.Web.Gateway;

public static class DateFormatter
{
    // The store works in Vietnam, which has no daylight saving time, so its offset never changes.
    private static readonly TimeSpan StoreOffset = TimeSpan.FromHours(7);

    /// <summary>Date and time in the store's time zone, whatever the time zone of the server is.</summary>
    public static string Format(DateTimeOffset time) =>
        time.ToOffset(StoreOffset).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
}
