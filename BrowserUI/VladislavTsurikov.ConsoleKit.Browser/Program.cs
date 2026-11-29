using Avalonia;
using Avalonia.Browser;
using VladislavTsurikov.ConsoleKit.Browser;
await AppBuilder.Configure<App>().WithInterFont().StartBrowserAppAsync("out");