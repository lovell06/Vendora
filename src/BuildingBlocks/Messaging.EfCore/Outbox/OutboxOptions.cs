namespace Vendora.BuildingBlocks.Messaging.EfCore.Outbox;

public sealed class OutboxOptions
{
    public const string SectionName = "Outbox";

    public int BatchSize { get; set; } = 50;
    public TimeSpan PublishPollInterval { get; set; } = TimeSpan.FromSeconds(1);
    public TimeSpan CleanPollInterval { get; set; } = TimeSpan.FromDays(1);

    public TimeSpan[] RetryDelays { get; set; } =
    [
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(10),
        TimeSpan.FromSeconds(60),
        TimeSpan.FromSeconds(120),
        TimeSpan.FromSeconds(3600)
    ];
    public int WarnAfterAttempts { get; set; } = 10;
    public TimeSpan Retention { get; set; } = TimeSpan.FromDays(7);
}