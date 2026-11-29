using VladislavTsurikov.ConsoleKit.Core;
namespace VladislavTsurikov.ConsoleKit.Remote;
public sealed record JournalBatch(string Instance,long Cursor,bool Reset,LogEntry[] Entries);
public sealed record JournalSession(string Id,bool Current,DateTimeOffset Modified,int Parts);
public sealed record JournalHistory(LogEntry[] Entries,bool Truncated);
public sealed record JournalStatistics(int Total,int Information,int Warning,int Error);