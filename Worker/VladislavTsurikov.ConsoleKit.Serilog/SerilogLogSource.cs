using Serilog.Events;
using VladislavTsurikov.ConsoleKit.Core;

namespace VladislavTsurikov.ConsoleKit.Serilog;

public sealed class SerilogLogSource : LogSource
{
    private bool _acceptEvents;

    public SerilogLogSource(string id, string displayName)
        : base(id, displayName)
    {
    }

    public void Publish(LogEvent logEvent)
    {
        ArgumentNullException.ThrowIfNull(logEvent);
        if (!_acceptEvents || !IsEnabled)
        {
            return;
        }

        LogLevels.TryParse(logEvent.Level.ToString(), out LogEntryLevel level);
        Dictionary<string, string> properties = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, LogEventPropertyValue> property in logEvent.Properties)
        {
            properties[property.Key] = property.Value is ScalarValue { Value: string value }
                ? value
                : property.Value.ToString();
        }

        if (logEvent.TraceId is { } traceId)
        {
            properties.TryAdd("ActivityTraceId", traceId.ToString());
            properties.TryAdd("TraceId", traceId.ToString());
        }
        if (logEvent.SpanId is { } spanId)
        {
            properties.TryAdd("SpanId", spanId.ToString());
        }

        LogEntry entry = new(
            NextEntryId(),
            logEvent.Timestamp,
            LogLevels.ToSeverity(level),
            Id,
            logEvent.RenderMessage(),
            CreateDetail(logEvent))
        {
            Level = level,
            ProcessId = Environment.ProcessId,
            Category = properties.GetValueOrDefault("SourceContext"),
            Properties = properties,
        };
        Write(entry);
    }

    protected override void EnableCore()
    {
        _acceptEvents = true;
    }

    protected override void OnBeforeDisable()
    {
        _acceptEvents = false;
    }

    private static string CreateDetail(LogEvent logEvent)
    {
        List<string> lines = new()
        {
            $"Level: {logEvent.Level}",
            logEvent.RenderMessage(),
        };

        if (logEvent.Properties.Count > 0)
        {
            lines.Add("Properties:");
            foreach (KeyValuePair<string, LogEventPropertyValue> property in logEvent.Properties)
            {
                lines.Add($"  {property.Key}: {property.Value}");
            }
        }

        if (logEvent.Exception is not null)
        {
            lines.Add("Exception:");
            lines.Add(logEvent.Exception.ToString());
        }

        return string.Join(Environment.NewLine, lines);
    }
}
