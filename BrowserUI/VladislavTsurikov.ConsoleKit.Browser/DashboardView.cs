using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using VladislavTsurikov.ConsoleKit.Core;
using VladislavTsurikov.ConsoleKit.Remote;
using VladislavTsurikov.ConsoleKit.Abberia;
using VladislavTsurikov.ConsoleKit.Avalonia.ViewModels;
namespace VladislavTsurikov.ConsoleKit.Browser;
public sealed class DashboardView:UserControl
{
 private readonly LogHub _hub=new(new ConsoleSettings{MaxEntryCount=1000});
 private readonly RemoteLogSource _source=new("server","Remote server");
 private readonly RemoteJournalClient _client;
 private readonly TextBlock _status=new(){Text="Connecting..."};
 private readonly ComboBox _sessions=new(){MinWidth=180,MaxWidth=380};
 private readonly TextBox _trace=new(){Watermark="TraceId",Width=180};
 private CancellationTokenSource? _mode;
 private string? _instance;
 private long _cursor;
 public DashboardView(Uri address){
  _client=new RemoteJournalClient(new HttpClient(),address);
  _hub.Sources.Register(_source);_source.Enable();
  var vm=new ConsoleViewModel(_hub);
  var panel=new ConsolePanel{DataContext=vm};
  var toolbar=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8};
  toolbar.Children.Add(new TextBlock{Text="ConsoleKit",FontSize=20,VerticalAlignment=VerticalAlignment.Center});
  toolbar.Children.Add(MakeButton("Live",StartLive));
  toolbar.Children.Add(MakeButton("Sessions",async()=>await LoadSessions()));
  toolbar.Children.Add(_sessions);
  toolbar.Children.Add(MakeButton("Open",async()=>await LoadHistory()));
  toolbar.Children.Add(_trace);
  toolbar.Children.Add(MakeButton("Find trace",async()=>await LoadTrace()));
  toolbar.Children.Add(_status);
  var grid=new Grid{RowDefinitions=new RowDefinitions("Auto,*"),Margin=new Thickness(8),RowSpacing=8};
  grid.Children.Add(new ScrollViewer{Content=toolbar,HorizontalScrollBarVisibility=global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,VerticalScrollBarVisibility=global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled});
  Grid.SetRow(panel,1);grid.Children.Add(panel);Content=grid;
  AttachedToVisualTree+=(_,_)=>StartLive();
  DetachedFromVisualTree+=(_,_)=>_mode?.Cancel();
 }
 private static Button MakeButton(string label,Action action){
  var button=new Button{Content=label};button.Click+=(_,_)=>action();return button;
 }
 private CancellationToken SwitchMode(){_mode?.Cancel();_mode?.Dispose();_mode=new();return _mode.Token;}
 private void StartLive(){
  var ct=SwitchMode();_hub.Store.Clear();_instance=null;_cursor=0;_status.Text="Connecting...";_=LiveAsync(ct);
 }
 private void Apply(JournalBatch batch){
  if(batch.Reset)_hub.Store.Clear();
  foreach(var entry in batch.Entries)_source.Append(entry);
  _instance=batch.Instance;_cursor=batch.Cursor;
 }
 private async Task LiveAsync(CancellationToken ct){
  try{
   while(!ct.IsCancellationRequested){
    var recent=await _client.RecentAsync(_instance,_cursor,ct);
    ct.ThrowIfCancellationRequested();if(recent is not null)Apply(recent);
    _status.Text="Live";
    try{
     await foreach(var batch in _client.WatchAsync(_instance,_cursor,ct)){
      ct.ThrowIfCancellationRequested();Apply(batch);
     }
     await Task.Delay(200,ct);
    }catch(Exception) when(!ct.IsCancellationRequested){
     _status.Text="Live - HTTP fallback";await Task.Delay(1500,ct);
    }
   }
  }catch(OperationCanceledException) when(ct.IsCancellationRequested){}
  catch(Exception){if(!ct.IsCancellationRequested){_hub.Store.Clear();_status.Text="Connection unavailable - sign in or retry Live";}}
 }
 private async Task LoadSessions(){
  try{var sessions=await _client.SessionsAsync()??[];_sessions.ItemsSource=sessions.Select(x=>x.Id).ToArray();if(sessions.Length>0)_sessions.SelectedIndex=0;}
  catch(Exception){_status.Text="Unable to load sessions";}
 }
 private async Task LoadHistory(){
  if(_sessions.SelectedItem is not string id)return;
  var ct=SwitchMode();
  try{var history=await _client.HistoryAsync(id,ct:ct);ct.ThrowIfCancellationRequested();ShowHistory(history,"History");}
  catch(OperationCanceledException) when(ct.IsCancellationRequested){}
  catch(Exception){if(!ct.IsCancellationRequested)_status.Text="Unable to load history";}
 }
 private async Task LoadTrace(){
  if(string.IsNullOrWhiteSpace(_trace.Text))return;
  var ct=SwitchMode();
  try{var history=await _client.TraceAsync(_trace.Text.Trim(),ct);ct.ThrowIfCancellationRequested();ShowHistory(history,"Trace");}
  catch(OperationCanceledException) when(ct.IsCancellationRequested){}
  catch(Exception){if(!ct.IsCancellationRequested)_status.Text="Unable to load trace";}
 }
 private void ShowHistory(JournalHistory? result,string mode){
  _hub.Store.Clear();if(result is null){_status.Text="No results";return;}
  foreach(var entry in result.Entries)_source.Append(entry);
  _status.Text=$"{mode}: {result.Entries.Length}"+(result.Truncated?" (limited)":"");
 }
}

