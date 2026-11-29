using Serilog;
using Serilog.Core;
using Serilog.Events;
using VladislavTsurikov.ConsoleKit.Core;
using VladislavTsurikov.ConsoleKit.Serilog;

namespace VladislavTsurikov.ConsoleKit.Tests;

public sealed class SerilogIntegrationTests
{
    [Theory]
    [InlineData(LogEventLevel.Verbose, LogSeverity.Info)]
    [InlineData(LogEventLevel.Debug, LogSeverity.Info)]
    [InlineData(LogEventLevel.Information, LogSeverity.Info)]
    [InlineData(LogEventLevel.Warning, LogSeverity.Warning)]
    [InlineData(LogEventLevel.Error, LogSeverity.Error)]
    [InlineData(LogEventLevel.Fatal, LogSeverity.Error)]
    public void SeverityMapper_MapsAllSerilogLevels(LogEventLevel level, LogSeverity expected)
    {
        Assert.Equal(expected, SerilogSeverityMapper.Map(level));
    }

    [Fact]
    public void Sink_DeliversMessageAndExceptionDetail_WhenSourceIsEnabled()
    {
        LogEntryStore store = new(new ConsoleSettings());
        LogSourceRegistry registry = new(store);
        SerilogLogSource source = new("desktop", "Desktop");
        registry.Register(source);
        source.Enable();
        using Logger logger = new LoggerConfiguration()
            .WriteTo.ConsoleKit(source)
            .CreateLogger();
        InvalidOperationException exception = CreateExceptionWithStackTrace();

        logger.Error(exception, "Operation failed");

        LogEntry entry = Assert.Single(store.Snapshot());
        Assert.Equal(LogSeverity.Error, entry.Severity);
        Assert.Contains("Operation failed", entry.Message);
        Assert.Contains("boom", entry.Detail);
        Assert.Contains(nameof(CreateExceptionWithStackTrace), entry.Detail);
    }

    [Fact]
    public void Sink_DoesNotDeliverWhileSourceIsDisabled()
    {
        LogEntryStore store = new(new ConsoleSettings());
        LogSourceRegistry registry = new(store);
        SerilogLogSource source = new("desktop", "Desktop");
        registry.Register(source);
        source.Enable();
        using Logger logger = new LoggerConfiguration()
            .WriteTo.ConsoleKit(source)
            .CreateLogger();
        source.Disable();

        logger.Information("hidden");
        source.Enable();
        logger.Information("visible");

        LogEntry entry = Assert.Single(store.Snapshot());
        Assert.Contains("visible", entry.Message);
    }

    [Fact]
    public void LoggerConfiguration_CanWriteDirectlyToStore()
    {
        LogEntryStore store = new(new ConsoleSettings());
        using Logger logger = new LoggerConfiguration()
            .WriteTo.ConsoleKit(store)
            .CreateLogger();

        logger.Information("direct-store");

        LogEntry entry = Assert.Single(store.Snapshot());
        Assert.Equal("Serilog", entry.SourceId);
        Assert.Contains("direct-store", entry.Message);
    }

    [Fact]
    public void Sink_PreservesExactLevelAndStructuredProperties()
    {
        LogEntryStore store = new(new ConsoleSettings());
        using Logger logger = new LoggerConfiguration()
            .MinimumLevel.Verbose()
            .Enrich.WithProperty("SourceContext", "Server.Orders")
            .Enrich.WithProperty("TraceId", "qa-trace")
            .WriteTo.ConsoleKit(store)
            .CreateLogger();

        logger.Debug("Order {OrderId} loaded", 69);
        logger.Fatal("Fatal event");

        var entries = store.Snapshot();
        Assert.Equal(2, entries.Count);
        Assert.Equal(LogEntryLevel.Debug, entries[0].Level);
        Assert.Equal(LogEntryLevel.Fatal, entries[1].Level);
        Assert.Equal("Server.Orders", entries[0].Category);
        Assert.Equal("qa-trace", entries[0].Properties!["TraceId"]);
        Assert.Equal("69", entries[0].Properties!["OrderId"]);
        Assert.Equal(Environment.ProcessId, entries[0].ProcessId);
    }

    [Fact]
    public void DefaultBackendLogging_WritesStructuredEventsToJournal()
    {
        string directory = Path.Combine(Path.GetTempPath(), "consolekit-backend-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (LogHub hub = global::VladislavTsurikov.ConsoleKit.Files.LogSessionWriter.CreateHub(
                new global::VladislavTsurikov.ConsoleKit.Files.LogFileOptions
                {
                    ProductName = "QA",
                    AppName = "Backend",
                    Directory = directory,
                    FinalizeOnProcessExit = false,
                }))
            {
                using Logger logger = new LoggerConfiguration()
                    .WithConsoleKitDefaults(hub, "QA", "Production")
                    .CreateLogger();

                logger.Debug("Hidden debug");
                logger.ForContext("TraceId", "qa-trace").Error("Order {OrderId} failed", 69);
                LogEntry entry = Assert.Single(hub.Store.Snapshot());
                Assert.Equal("qa-trace", entry.Properties!["TraceId"]);
                Assert.Equal("Production", entry.Properties!["Environment"]);
            }

            var events = Directory.GetFiles(directory, "*.jsonl")
                .SelectMany(File.ReadLines)
                .Select(line => global::VladislavTsurikov.ConsoleKit.Files.LogJsonFormat.TryReadEntry(line, out var entry) ? entry : null)
                .OfType<LogEntry>()
                .ToList();
            LogEntry saved = Assert.Single(events);
            Assert.Equal(LogEntryLevel.Error, saved.Level);
            Assert.Equal("69", saved.Properties!["OrderId"]);
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    private static InvalidOperationException CreateExceptionWithStackTrace()
    {
        try
        {
            throw new InvalidOperationException("boom");
        }
        catch (InvalidOperationException exception)
        {
            return exception;
        }
    }
}
