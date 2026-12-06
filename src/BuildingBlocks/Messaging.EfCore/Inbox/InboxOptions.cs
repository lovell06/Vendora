namespace Vendora.BuildingBlocks.Messaging.EfCore.Inbox;

public sealed class InboxOptions
{
    public const string SectionName = "Inbox";

    public TimeSpan[] RetryDelays { get; set; } =
    [
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(10),
        TimeSpan.FromSeconds(60),
        TimeSpan.FromSeconds(120),
        TimeSpan.FromSeconds(3600)
    ];
    public TimeSpan ProcessPollInterval { get; set; } = TimeSpan.FromSeconds(1);
    public TimeSpan CleanPollInterval { get; set; } = TimeSpan.FromDays(1);
    public TimeSpan RestartInterval { get; set; } = TimeSpan.FromSeconds(5);
    public TimeSpan Retention { get; set; } = TimeSpan.FromDays(7);
    public int MaxAttempts { get; set; } = 10;
}