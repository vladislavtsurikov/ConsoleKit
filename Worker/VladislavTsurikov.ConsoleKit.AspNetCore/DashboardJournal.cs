using System.Text.RegularExpressions;
using VladislavTsurikov.ConsoleKit.Core;
using VladislavTsurikov.ConsoleKit.Files;
using VladislavTsurikov.ConsoleKit.Remote;
namespace VladislavTsurikov.ConsoleKit.AspNetCore;
public sealed class DashboardJournal(LogHub hub,DashboardOptions options)
{
 private readonly string _instance=Guid.NewGuid().ToString("N");
 private string? DirectoryPath=>hub.Sinks.OfType<LogSessionWriter>().FirstOrDefault()?.Directory;
 private int Limit=>Math.Clamp(options.MaxResults,1,1000);
 public JournalBatch Recent(string? instance,long after){
  var entries=hub.Store.Snapshot();
  long oldest=entries.FirstOrDefault()?.Id??0,newest=entries.LastOrDefault()?.Id??0;
  bool reset=instance!=_instance||after<0||after>newest||(oldest>0&&after<oldest-1);
  var selected=(reset?entries.TakeLast(Limit):entries.Where(e=>e.Id>after).Take(Limit)).ToArray();
  return new(_instance,selected.LastOrDefault()?.Id??(reset?newest:after),reset,selected.Select(Project).ToArray());
 }
 public JournalStatistics Statistics(){
  var entries=hub.Store.Snapshot();
  return new(entries.Count,entries.Count(x=>x.Severity==LogSeverity.Info),entries.Count(x=>x.Severity==LogSeverity.Warning),entries.Count(x=>x.Severity==LogSeverity.Error));
 }
 private FileInfo[] Files(){
  if(!options.EnableHistory||DirectoryPath is not string directory||!Directory.Exists(directory))return [];
  return new DirectoryInfo(directory).EnumerateFiles("*.jsonl",SearchOption.TopDirectoryOnly)
   .Where(f=>(f.Attributes&FileAttributes.ReparsePoint)==0).OrderByDescending(f=>f.LastWriteTimeUtc).Take(300).ToArray();
 }
 public JournalSession[] Sessions()=>Files().GroupBy(f=>LogSessionNames.BaseNameOf(f.Name),StringComparer.Ordinal)
  .Select(g=>new JournalSession(g.Key,LogSessionNames.IsCurrent(g.First().Name),g.Max(f=>new DateTimeOffset(f.LastWriteTimeUtc)),g.Count()))
  .OrderByDescending(s=>s.Modified).ToArray();
 public JournalHistory History(string? session,string? query,string? trace,CancellationToken ct){
  if(!options.EnableHistory)return new([],false);
  var files=Files().Where(f=>session is null||LogSessionNames.BaseNameOf(f.Name)==session).ToArray();
  PriorityQueue<LogEntry,DateTimeOffset> result=new();
  long budget=Math.Clamp(options.MaxHistoryBytes,1024L,256L*1024*1024);
  bool truncated=false;
  foreach(var file in files){
   ct.ThrowIfCancellationRequested();
   try{
    using FileStream stream=new(file.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
    long read=Math.Min(stream.Length,budget);
    if(read<=0){if(budget<=0){truncated=true;break;}continue;}
    bool skip=stream.Length>read;
    if(skip){stream.Seek(-read,SeekOrigin.End);truncated=true;}
    budget-=read;
    using StreamReader reader=new(stream);
    if(skip)reader.ReadLine();
    while(reader.ReadLine() is string line){
     ct.ThrowIfCancellationRequested();
     if(!LogJsonFormat.TryReadEntry(line,out var entry)||entry is null)continue;
     if(trace is not null&&!(entry.Properties?.Any(p=>(p.Key=="TraceId"||p.Key=="ActivityTraceId")&&p.Value==trace)??false))continue;
     var safe=Project(entry);
     if(!string.IsNullOrWhiteSpace(query)&&!safe.Message.Contains(query,StringComparison.OrdinalIgnoreCase)&&!safe.Detail.Contains(query,StringComparison.OrdinalIgnoreCase)&&!(safe.Category?.Contains(query,StringComparison.OrdinalIgnoreCase)??false)&&!(safe.Properties?.Any(p=>p.Value.Contains(query,StringComparison.OrdinalIgnoreCase))??false))continue;
     result.Enqueue(safe,safe.Timestamp);
     if(result.Count>Limit){result.Dequeue();truncated=true;}
    }
   }catch(IOException){truncated=true;}catch(UnauthorizedAccessException){truncated=true;}
   if(budget<=0){truncated=true;break;}
  }
  return new(result.UnorderedItems.Select(x=>x.Element).OrderBy(x=>x.Timestamp).ToArray(),truncated);
 }
 private LogEntry Project(LogEntry entry){
  entry=options.Redactor?.Invoke(entry)??entry;
  var props=entry.Properties?.ToDictionary(p=>p.Key,p=>SensitiveKey(p.Key)?"[REDACTED]":Mask(p.Value),StringComparer.Ordinal);
  return entry with{Message=Mask(entry.Message),Detail=Mask(entry.Detail),Properties=props};
 }
 private static bool SensitiveKey(string key)=>Regex.IsMatch(key,"password|secret|token|cookie|authorization|connectionstring|apikey|api_key",RegexOptions.IgnoreCase);
 private static string Mask(string value)=>Regex.Replace(value,@"(?i)(\b(?:password|pwd|secret|token|cookie|authorization|connectionstring|api[_-]?key)\b\s*[:=]\s*)(?:Bearer\s+[^\s,;]+|""[^""]*""|'[^']*'|[^\s,;]+)","$1[REDACTED]");
}

