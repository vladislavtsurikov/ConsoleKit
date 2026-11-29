using VladislavTsurikov.ConsoleKit.Core;
namespace VladislavTsurikov.ConsoleKit.AspNetCore;
public sealed class DashboardOptions {
 public string RoutePrefix {get;set;}="/console";
 public string AuthorizationPolicy {get;set;}="ConsoleKit.Admin";
 public string AssetsDirectory {get;set;}=Path.Combine(AppContext.BaseDirectory,"consolekit-web");
 public string? JsonLoginPath {get;set;}
 public string? SignInRedirectPath {get;set;}
 public string SignInPath {get;set;}="/";
 public bool EnableLiveLogs {get;set;}=true;
 public bool EnableHistory {get;set;}=true;
 public int MaxResults {get;set;}=1000;
 public long MaxHistoryBytes {get;set;}=64L*1024*1024;
 public Func<LogEntry,LogEntry>? Redactor {get;set;}
}