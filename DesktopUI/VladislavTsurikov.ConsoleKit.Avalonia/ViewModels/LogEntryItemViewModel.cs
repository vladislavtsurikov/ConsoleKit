using System.ComponentModel;
using VladislavTsurikov.ConsoleKit.Core;
using VladislavTsurikov.ConsoleKit.Core.Collapsing;

namespace VladislavTsurikov.ConsoleKit.Avalonia.ViewModels;

public sealed class LogEntryItemViewModel : INotifyPropertyChanged
{
    public LogEntryItemViewModel(CollapsedLogEntry collapsedEntry)
    {
        ArgumentNullException.ThrowIfNull(collapsedEntry);
        Entry = collapsedEntry.Entry;
        RepeatCount = collapsedEntry.RepeatCount;
    }

    public LogEntry Entry { get; }

    public int RepeatCount { get; private set; }

    public event PropertyChangedEventHandler? PropertyChanged;

    internal void UpdateRepeatCount(int repeatCount)
    {
        if (RepeatCount == repeatCount)
        {
            return;
        }

        bool hadRepeats = HasRepeats;
        RepeatCount = repeatCount;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(RepeatCount)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(RepeatText)));
        if (hadRepeats != HasRepeats)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasRepeats)));
        }
    }

    public string TimestampText => Entry.Timestamp.ToLocalTime().ToString("HH:mm:ss.fff");

    public string SourceId => Entry.SourceId;

    public string Message => LogDisplay.Redact(Entry.Message);

    public string Detail => LogDisplay.Redact(Entry.Detail);

    public string RepeatText => RepeatCount > 1 ? $"×{RepeatCount}" : string.Empty;

    public bool HasRepeats => RepeatCount > 1;

    public bool IsInfo => Entry.Severity == LogSeverity.Info;

    public bool IsWarning => Entry.Severity == LogSeverity.Warning;

    public bool IsError => Entry.Severity == LogSeverity.Error;
}
