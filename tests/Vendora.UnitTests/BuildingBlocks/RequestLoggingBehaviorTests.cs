using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Vendora.BuildingBlocks.Cqrs;
using Vendora.BuildingBlocks.Results;

namespace Vendora.UnitTests.BuildingBlocks;

public sealed class RequestLoggingBehaviorTests
{
    private static readonly Error Invalid = Error.Validation("sample.invalid", "Invalid.");
    private static readonly Error Broken = Error.Unexpected("sample.broken", "The other service is down.");
    private static readonly Error Unavailable = Error.Unavailable("sample.unavailable", "Connection refused.");

    [Fact]
    public async Task Success_is_not_logged()
    {
        Assert.Empty(await SendAsync(new ChangeSample.Command(null)));
        Assert.Empty(await SendAsync(new ReadSample.Query(null)));
    }

    [Fact]
    public async Task Rejected_command_is_logged_once_with_its_use_case_and_code()
    {
        var entry = Assert.Single(await SendAsync(new ChangeSample.Command(Invalid)));

        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.StartsWith("ChangeSample rejected: Validation sample.invalid", entry.Message);
    }

    [Fact]
    public async Task Rejected_query_is_only_logged_for_debugging()
    {
        var entry = Assert.Single(await SendAsync(new ReadSample.Query(Invalid)));

        Assert.Equal(LogLevel.Debug, entry.Level);
    }

    [Fact]
    public async Task Unexpected_error_is_logged_as_an_error_with_its_message()
    {
        var command = Assert.Single(await SendAsync(new ChangeSample.Command(Broken)));
        var query = Assert.Single(await SendAsync(new ReadSample.Query(Broken)));

        Assert.Equal(LogLevel.Error, command.Level);
        Assert.Equal(LogLevel.Error, query.Level);
        Assert.StartsWith("ReadSample failed: sample.broken. The other service is down.", query.Message);
    }

    [Fact]
    public async Task Unavailable_service_is_logged_as_an_error_with_its_reason()
    {
        var entry = Assert.Single(await SendAsync(new ChangeSample.Command(Unavailable)));

        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.StartsWith("ChangeSample failed: sample.unavailable. Connection refused.", entry.Message);
    }

    // Goes through MediatR, so it also proves that the behavior is applied to Result and to Result<T>.
    private static async Task<List<LogEntry>> SendAsync<T>(IRequest<T> request)
    {
        var entries = new List<LogEntry>();

        await using var provider = new ServiceCollection()
            .AddLogging(logging => logging.SetMinimumLevel(LogLevel.Debug).AddProvider(new ListLoggerProvider(entries)))
            .AddMediatR(config =>
            {
                config.RegisterServicesFromAssemblyContaining<RequestLoggingBehaviorTests>();
                config.AddOpenBehavior(typeof(RequestLoggingBehavior<,>));
            })
            .BuildServiceProvider();

        await provider.GetRequiredService<ISender>().Send(request, TestContext.Current.CancellationToken);

        return entries;
    }

    private sealed record LogEntry(LogLevel Level, string Message);

    private sealed class ListLoggerProvider(List<LogEntry> entries) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) =>
            new ListLogger(categoryName.Contains(nameof(RequestLoggingBehavior<,>)) ? entries : []);

        public void Dispose()
        {
        }
    }

    private sealed class ListLogger(List<LogEntry> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            entries.Add(new LogEntry(logLevel, formatter(state, exception)));
    }
}

public static class ChangeSample
{
    public sealed record Command(Error? Error) : ICommand;

    public sealed class Handler : ICommandHandler<Command>
    {
        public Task<Result> Handle(Command request, CancellationToken cancellationToken) =>
            Task.FromResult(request.Error is null ? Result.Success() : Result.Failure(request.Error));
    }
}

public static class ReadSample
{
    public sealed record Query(Error? Error) : IQuery<int>;

    public sealed class Handler : IQueryHandler<Query, int>
    {
        public Task<Result<int>> Handle(Query request, CancellationToken cancellationToken) =>
            Task.FromResult(request.Error is null ? Result<int>.Success(1) : Result<int>.Failure(request.Error));
    }
}
