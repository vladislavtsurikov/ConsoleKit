using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using VladislavTsurikov.ConsoleKit.Core;
namespace VladislavTsurikov.ConsoleKit.AspNetCore;
public static class DashboardExtensions
{
 public static IServiceCollection AddConsoleKitDashboard(this IServiceCollection services,LogHub hub,Action<DashboardOptions>? configure=null){
  ArgumentNullException.ThrowIfNull(hub);
  var options=new DashboardOptions(); configure?.Invoke(options);
  if(string.IsNullOrWhiteSpace(options.AuthorizationPolicy)||!options.RoutePrefix.StartsWith('/')||options.RoutePrefix.Trim('/')==""||options.RoutePrefix.Contains('{')||options.RoutePrefix.Contains('}'))
   throw new ArgumentException("A non-root dashboard path and authorization policy are required.");
  services.AddSingleton(options); services.AddSingleton(new DashboardJournal(hub,options));
  services.AddSignalR(o=>{o.MaximumReceiveMessageSize=16*1024;o.MaximumParallelInvocationsPerClient=1;});
  return services;
 }
 public static RouteGroupBuilder MapConsoleKitDashboard(this IEndpointRouteBuilder endpoints){
  var options=endpoints.ServiceProvider.GetRequiredService<DashboardOptions>();
  var route=options.RoutePrefix.TrimEnd('/');
  var group=endpoints.MapGroup(route).RequireAuthorization(options.AuthorizationPolicy);
  group.AddEndpointFilter(async (context,next)=>{
   var headers=context.HttpContext.Response.Headers;headers.CacheControl="no-store";headers["X-Content-Type-Options"]="nosniff";headers["Referrer-Policy"]="no-referrer";headers["X-Frame-Options"]="DENY";
   return await next(context);
  });
  group.MapGet("/api/logs",(DashboardJournal journal,string? instance,long? after)=>journal.Recent(instance,after??0));
  group.MapGet("/api/sessions",(DashboardJournal journal)=>journal.Sessions());
  group.MapGet("/api/history",(DashboardJournal journal,string session,string? q,CancellationToken ct)=>
   session.Length>200||(q?.Length??0)>200?Results.BadRequest():Results.Ok(journal.History(session,q,null,ct)));
  group.MapGet("/api/trace/{trace}",(DashboardJournal journal,string trace,CancellationToken ct)=>
   trace.Length>200?Results.BadRequest():Results.Ok(journal.History(null,null,trace,ct)));
  group.MapGet("/api/statistics",(DashboardJournal journal)=>journal.Statistics());
  if(options.EnableLiveLogs)group.MapHub<DashboardHub>("/hub",o=>o.CloseOnAuthenticationExpiration=true);
  group.MapGet("/api/{**unknown}",()=>Results.NotFound());
  group.MapGet("/hub/{**unknown}",()=>Results.NotFound());
  var types=new FileExtensionContentTypeProvider();
  types.Mappings[".wasm"]="application/wasm";
  types.Mappings[".js"]="text/javascript";
  types.Mappings[".html"]="text/html; charset=utf-8";
  foreach(var extension in new[]{".dat",".blat",".webcil",".dll",".pdb",".bin",".mjs"})types.Mappings[extension]=extension==".mjs"?"text/javascript":"application/octet-stream";
  var assets=Directory.Exists(options.AssetsDirectory)?new PhysicalFileProvider(Path.GetFullPath(options.AssetsDirectory)):null;
  group.MapGet("",async (HttpContext context,IAuthorizationService authorization)=>{
   if(!context.Request.Path.Value!.EndsWith('/'))return Results.Redirect(context.Request.PathBase+route+"/");
   var access=await authorization.AuthorizeAsync(context.User,options.AuthorizationPolicy);
   if(!access.Succeeded){
    if(context.User.Identity?.IsAuthenticated!=true && options.SignInRedirectPath is string signIn)
     return Results.LocalRedirect(signIn);
    return DashboardLanding.SignIn(options,context.User.Identity?.IsAuthenticated==true);
   }
   if(assets is null)return Results.Problem("ConsoleKit browser assets are not published.",statusCode:503);
   var page=assets.GetFileInfo("index.html");
   if(!page.Exists)return Results.Problem("ConsoleKit index is missing.",statusCode:503);
   using var reader=new StreamReader(page.CreateReadStream());
   return Results.Text(await reader.ReadToEndAsync(),"text/html; charset=utf-8");
  }).AllowAnonymous();
  group.MapGet("/{**asset}",(HttpContext context,string? asset)=>{
   if(string.IsNullOrEmpty(asset)){
    if(!context.Request.Path.Value!.EndsWith('/'))return Results.Redirect(context.Request.PathBase+route+"/");
    asset="index.html";
   }
   if(asset.Split('/').Any(s=>s is "." or ".."||s.Contains('\\')||s.StartsWith('.')))return Results.NotFound();
   if(assets is null)return Results.Problem("ConsoleKit browser assets are not published.",statusCode:503);
   var file=assets.GetFileInfo(asset);
   if(!file.Exists||file.IsDirectory||!types.TryGetContentType(asset,out var type))return Results.NotFound();
   return Results.File(file.CreateReadStream(),contentType:type,enableRangeProcessing:true);
  });
  return group;
 }
}

