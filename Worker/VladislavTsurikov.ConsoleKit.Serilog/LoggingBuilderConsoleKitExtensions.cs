using Microsoft.Extensions.Logging;
using Serilog;
using VladislavTsurikov.ConsoleKit.Core;
using VladislavTsurikov.ConsoleKit.Files;

namespace VladislavTsurikov.ConsoleKit.Serilog;

public static class LoggingBuilderConsoleKitExtensions
{
    /// <summary>
    /// Adds a persistent ConsoleKit journal to Microsoft.Extensions.Logging.
    /// Existing providers (such as a console provider) remain registered.
    /// The caller owns the returned hub and must dispose it after the host shuts down.
    /// </summary>
    public static LogHub AddConsoleKitJournal(
        this ILoggingBuilder builder,
        LogFileOptions options,
        string application,
        string environment,
        global::Serilog.Events.LogEventLevel? minimumLevel = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(options);
        LogHub hub = LogSessionWriter.CreateHub(options);
        global::Serilog.Core.Logger? logger = null;
        try
        {
            logger = new LoggerConfiguration()
                .WithConsoleKitDefaults(hub, application, environment, minimumLevel)
                .CreateLogger();
            builder.AddSerilog(logger, dispose: true);
            return hub;
        }
        catch
        {
            logger?.Dispose();
            hub.Dispose();
            throw;
        }
    }
}