using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.SignalR.Client;
namespace VladislavTsurikov.ConsoleKit.Remote;
public sealed class RemoteJournalClient(HttpClient http, Uri dashboardAddress, Action<Microsoft.AspNetCore.Http.Connections.Client.HttpConnectionOptions>? configureHub=null)
{
 private Uri Address(string relative)=>new(dashboardAddress,relative);
 public Task<JournalBatch?> RecentAsync(string? instance=null,long cursor=0,CancellationToken ct=default)=>http.GetFromJsonAsync<JournalBatch>(Address($"api/logs?instance={Uri.EscapeDataString(instance??"")}&after={cursor}"),ct);
 public Task<JournalSession[]?> SessionsAsync(CancellationToken ct=default)=>http.GetFromJsonAsync<JournalSession[]>(Address("api/sessions"),ct);
 public Task<JournalHistory?> HistoryAsync(string session,string? query=null,CancellationToken ct=default)=>http.GetFromJsonAsync<JournalHistory>(Address($"api/history?session={Uri.EscapeDataString(session)}&q={Uri.EscapeDataString(query??"")}"),ct);
 public Task<JournalHistory?> TraceAsync(string trace,CancellationToken ct=default)=>http.GetFromJsonAsync<JournalHistory>(Address("api/trace/"+Uri.EscapeDataString(trace)),ct);
 public Task<JournalStatistics?> StatisticsAsync(CancellationToken ct=default)=>http.GetFromJsonAsync<JournalStatistics>(Address("api/statistics"),ct);
 public async IAsyncEnumerable<JournalBatch> WatchAsync(string? instance,long cursor,[EnumeratorCancellation] CancellationToken ct=default){
  await using var connection=new HubConnectionBuilder().WithUrl(Address("hub"),o=>configureHub?.Invoke(o)).Build();
  await connection.StartAsync(ct);
  await foreach(var batch in connection.StreamAsync<JournalBatch>("Watch",instance??"",cursor,ct)) yield return batch;
 }
}