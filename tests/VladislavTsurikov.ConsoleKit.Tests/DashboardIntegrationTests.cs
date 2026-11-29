using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VladislavTsurikov.ConsoleKit.Core;
using VladislavTsurikov.ConsoleKit.Files;
using VladislavTsurikov.ConsoleKit.Remote;
using VladislavTsurikov.ConsoleKit.AspNetCore;
namespace VladislavTsurikov.ConsoleKit.Tests;
public sealed class DashboardIntegrationTests
{
 [Theory]
 [InlineData(false)]
 [InlineData(true)]
 public async Task DashboardProtectsEveryRouteAndStreamsRedactedLogs(bool sharedLogin){
  string folder=Path.Combine(Path.GetTempPath(),"consolekit-web-test-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(folder);
  string assets=Path.Combine(folder,"assets");Directory.CreateDirectory(assets);
  await File.WriteAllTextAsync(Path.Combine(assets,"index.html"),"<html>ConsoleKit test</html>");
  try{
   using var hub=LogSessionWriter.CreateHub(new LogFileOptions{Directory=Path.Combine(folder,"logs"),FinalizeOnProcessExit=false});
   hub.Write(LogEntry.Create(DateTimeOffset.UtcNow,LogEntryLevel.Warning,"test","token=private-value") with{Properties=new Dictionary<string,string>{{"TraceId","trace-1"},{"Password","private-value"}}});
   await hub.Sinks.OfType<LogSessionWriter>().Single().FlushAsync();
   var builder=WebApplication.CreateBuilder();
   builder.WebHost.UseUrls("http://127.0.0.1:0");
   builder.Services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions,RoleHandler>("Test",null);
   builder.Services.AddAuthorization(o=>o.AddPolicy("ConsoleKit.Admin",p=>{p.RequireAuthenticatedUser();if(!sharedLogin)p.RequireRole("Admin");}));
   builder.Services.AddConsoleKitDashboard(hub,o=>{o.AssetsDirectory=assets;if(sharedLogin)o.SignInRedirectPath="/?returnTo=%2Fconsole%2F";});
   await using var app=builder.Build();
   app.UseAuthentication();app.UseAuthorization();app.MapConsoleKitDashboard();
   await app.StartAsync();
   using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){BaseAddress=new Uri(app.Urls.Single()+"/")};
   string[] protectedRoutes=["console/index.html","console/api/logs","console/api/sessions","console/api/history?session=invalid","console/api/trace/trace-1","console/api/statistics"];
   var signIn=await http.GetAsync("console/");
   if(sharedLogin){Assert.Equal(HttpStatusCode.Redirect,signIn.StatusCode);Assert.Equal("/?returnTo=%2Fconsole%2F",signIn.Headers.Location!.OriginalString);}else{
   Assert.Equal(HttpStatusCode.OK,signIn.StatusCode);
   Assert.Equal("text/html",signIn.Content.Headers.ContentType!.MediaType);
   Assert.Null(signIn.Content.Headers.ContentDisposition);
   Assert.Contains("Sign in to ConsoleKit",await signIn.Content.ReadAsStringAsync());}
   foreach(var route in protectedRoutes)Assert.Equal(HttpStatusCode.Unauthorized,(await http.GetAsync(route)).StatusCode);
   Assert.Equal(HttpStatusCode.Unauthorized,(await http.PostAsync("console/hub/negotiate?negotiateVersion=1",new StringContent(""))).StatusCode);
   http.DefaultRequestHeaders.Add("X-Role","Seller");
   if(sharedLogin){Assert.Contains("ConsoleKit test",await http.GetStringAsync("console/"));foreach(var route in protectedRoutes)Assert.Equal(HttpStatusCode.OK,(await http.GetAsync(route)).StatusCode);Assert.Equal(HttpStatusCode.OK,(await http.PostAsync("console/hub/negotiate?negotiateVersion=1",new StringContent(""))).StatusCode);}else{
   Assert.Contains("Administrator access required",await http.GetStringAsync("console/"));
   foreach(var route in protectedRoutes)Assert.Equal(HttpStatusCode.Forbidden,(await http.GetAsync(route)).StatusCode);
   Assert.Equal(HttpStatusCode.Forbidden,(await http.PostAsync("console/hub/negotiate?negotiateVersion=1",new StringContent(""))).StatusCode);}
   http.DefaultRequestHeaders.Remove("X-Role");http.DefaultRequestHeaders.Add("X-Role","Admin");
   Assert.Equal(HttpStatusCode.Redirect,(await http.GetAsync("console")).StatusCode);
   var page=await http.GetAsync("console/");
   Assert.Equal(HttpStatusCode.OK,page.StatusCode);
   Assert.Equal("text/html",page.Content.Headers.ContentType!.MediaType);
   Assert.Null(page.Content.Headers.ContentDisposition);
   Assert.Contains("ConsoleKit test",await page.Content.ReadAsStringAsync());
   Assert.Equal("text/html",(await http.GetAsync("console/index.html")).Content.Headers.ContentType!.MediaType);
   Assert.Equal(HttpStatusCode.NotFound,(await http.GetAsync("console/api/unknown")).StatusCode);
   var client=new RemoteJournalClient(http,new Uri(http.BaseAddress,"console/"),o=>o.Headers.Add("X-Role","Admin"));
   var recent=Assert.IsType<JournalBatch>(await client.RecentAsync());
   var entry=Assert.Single(recent.Entries);
   Assert.Equal("[REDACTED]",entry.Properties!["Password"]);Assert.DoesNotContain("private-value",entry.Message);
   Assert.Equal("trace-1",entry.Properties["TraceId"]);Assert.True(recent.Reset);
   Assert.Single((await client.TraceAsync("trace-1"))!.Entries);
   var session=Assert.Single((await client.SessionsAsync())!);
   Assert.Single((await client.HistoryAsync(session.Id))!.Entries);
   Assert.Equal(1,(await client.StatisticsAsync())!.Warning);
   using var ct=new CancellationTokenSource(TimeSpan.FromSeconds(10));
   await using var stream=client.WatchAsync(recent.Instance,recent.Cursor,ct.Token).GetAsyncEnumerator(ct.Token);
   hub.Write(LogEntry.Create(DateTimeOffset.UtcNow,LogEntryLevel.Error,"test","new live event"));
   Assert.True(await stream.MoveNextAsync());
   Assert.Equal("new live event",Assert.Single(stream.Current.Entries).Message);
   ct.Cancel();
   await stream.DisposeAsync();
   await app.StopAsync();
  }finally{if(Directory.Exists(folder))Directory.Delete(folder,true);}
 }
 public sealed class RoleHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,ILoggerFactory logger,UrlEncoder encoder)
  :AuthenticationHandler<AuthenticationSchemeOptions>(options,logger,encoder)
 {
  protected override Task<AuthenticateResult> HandleAuthenticateAsync(){
   if(!Request.Headers.TryGetValue("X-Role",out var role))return Task.FromResult(AuthenticateResult.NoResult());
   var identity=new ClaimsIdentity([new Claim(ClaimTypes.Name,"Test"),new Claim(ClaimTypes.Role,role.ToString())],Scheme.Name);
   return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity),Scheme.Name)));
  }
 }
}

