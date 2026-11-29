using Serilog;
using Serilog.Configuration;
using VladislavTsurikov.ConsoleKit.Core;

namespace VladislavTsurikov.ConsoleKit.Serilog;

public static class LoggerConfigurationConsoleKitExtensions
{
    private const string DefaultSourceId = "Serilog";
    private const string DefaultSourceDisplayName = "Serilog";

    /// <summary>Configures the common backend logging defaults and attaches the ConsoleKit journal.
    /// The caller owns the writer (normally a file-backed LogHub) and disposes it after the logger.</summary>
    public static LoggerConfiguration WithConsoleKitDefaults(
        this LoggerConfiguration configuration,
        ILogEntryWriter writer,
        string application,
        string environment,
        global::Serilog.Events.LogEventLevel? minimumLevel = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentException.ThrowIfNullOrWhiteSpace(application);
        ArgumentException.ThrowIfNullOrWhiteSpace(environment);

        var level = minimumLevel ?? (string.Equals(environment, "Development", StringComparison.OrdinalIgnoreCase)
            ? global::Serilog.Events.LogEventLevel.Debug
            : global::Serilog.Events.LogEventLevel.Information);

        return configuration
            .MinimumLevel.Is(level)
            .MinimumLevel.Override("Microsoft.AspNetCore", global::Serilog.Events.LogEventLevel.Warning)
            .MinimumLevel.Override("Microsoft.EntityFrameworkCore", global::Serilog.Events.LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .Enrich.WithProperty("Application", application)
            .Enrich.WithProperty("Environment", environment)
            .WriteTo.ConsoleKit(writer, application, application);
    }

    public static LoggerConfiguration ConsoleKit(
        this LoggerSinkConfiguration sinkConfiguration,
        SerilogLogSource source)
    {
        ArgumentNullException.ThrowIfNull(sinkConfiguration);
        ArgumentNullException.ThrowIfNull(source);
        return sinkConfiguration.Sink(new ConsoleKitSink(source));
    }

    public static LoggerConfiguration ConsoleKit(
        this LoggerSinkConfiguration sinkConfiguration,
        ILogEntryWriter writer,
        string sourceId = DefaultSourceId,
        string displayName = DefaultSourceDisplayName)
    {
        ArgumentNullException.ThrowIfNull(sinkConfiguration);
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);

        SerilogLogSource source = new(sourceId, displayName);
        source.Setup(writer);
        source.Enable();
        return sinkConfiguration.Sink(new ConsoleKitSink(source, ownsSource: true));
    }
}
