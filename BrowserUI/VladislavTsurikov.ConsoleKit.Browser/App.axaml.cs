using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using VladislavTsurikov.Abberia.Core.Metrics;
using VladislavTsurikov.Abberia.Theming.Engine;
using VladislavTsurikov.ThemeKit.Schema;
using System.Runtime.InteropServices.JavaScript;
namespace VladislavTsurikov.ConsoleKit.Browser;
public sealed partial class App:Application {
 public static ThemeManager ThemeManager {get;}=ThemeManager.CreateDefault();
 public override void Initialize(){AvaloniaXamlLoader.Load(this);AbberiaMarker.Load();}
 public override void OnFrameworkInitializationCompleted(){
  ThemeManager.ApplyBuiltIn(BuiltInThemeDocuments.AbberiaUIDarkThemeName);
  if(ApplicationLifetime is ISingleViewApplicationLifetime browser)browser.MainView=new DashboardView(new Uri(Address()));
  base.OnFrameworkInitializationCompleted();
 }
 [JSImport("location.address","consolekit")]
 internal static partial string Address();
}