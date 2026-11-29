using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.Http;
using VladislavTsurikov.ConsoleKit.Remote;
namespace VladislavTsurikov.ConsoleKit.AspNetCore;
public sealed class DashboardHub(DashboardJournal journal,DashboardOptions options):Hub {
 public override Task OnConnectedAsync(){
  var http=Context.GetHttpContext();
  if(http!=null && http.Request.Headers.TryGetValue("Origin",out var origin) &&
    (!Uri.TryCreate(origin.ToString(),UriKind.Absolute,out var uri) || !string.Equals(uri.Authority,http.Request.Host.Value,StringComparison.OrdinalIgnoreCase))){
    Context.Abort(); return Task.CompletedTask;
  }
  return base.OnConnectedAsync();
 }
 public async IAsyncEnumerable<JournalBatch> Watch(string instance,long after,[EnumeratorCancellation] CancellationToken cancellationToken){
  if(!options.EnableLiveLogs) yield break;
  using var lifetime=CancellationTokenSource.CreateLinkedTokenSource(cancellationToken,Context.ConnectionAborted);
  lifetime.CancelAfter(TimeSpan.FromSeconds(60));
  while(!lifetime.IsCancellationRequested){
   var batch=journal.Recent(instance,after); instance=batch.Instance; after=batch.Cursor;
   if(batch.Reset||batch.Entries.Length>0) yield return batch;
   bool completed;
   try{await Task.Delay(350,lifetime.Token);completed=true;}catch(OperationCanceledException){completed=false;}
   if(!completed)yield break;
  }
 }
}