using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using VladislavTsurikov.Abberia.Theming.Engine;
using VladislavTsurikov.ThemeKit.Editor;
using VladislavTsurikov.ThemeKit.Editor.Documents;
using VladislavTsurikov.ThemeKit.Schema;
using VladislavTsurikov.ThemeKit.Schema.Themes;
using VladislavTsurikov.ConsoleKit.Abberia;
using VladislavTsurikov.ConsoleKit.Avalonia.ViewModels;
using VladislavTsurikov.ConsoleKit.Core;

namespace VladislavTsurikov.ConsoleKit.Showroom.Tests;

public sealed class ConsoleDisplayTests
{
    [AvaloniaFact]
    public void Bounded_rows_redaction_filtering_and_render_matrix()
    {
        using LogHub hub = new(new ConsoleSettings { MaxEntryCount = 5000 });
        using ConsoleViewModel model = new(hub);
        for (int i = 0; i < 5100; i++)
            hub.Write(LogEntry.Create(DateTimeOffset.Now, LogEntryLevel.Information, "worker", "event " + i));
        hub.Write(LogEntry.Create(DateTimeOffset.Now, LogEntryLevel.Error, "worker", "Authorization: Bearer fake-fixture-secret", "password=fixture-pass\nstack"));
        model.Refresh();
        Assert.Equal(5000, model.Entries.Count);
        Assert.DoesNotContain("fake-fixture-secret", model.GetVisibleText());
        model.SelectedEntry = model.Entries[^1];
        Assert.DoesNotContain("fixture-pass", model.SelectedDetail);
        Assert.Contains("stack", model.SelectedDetail);
        ConsolePanel panel = new() { DataContext = model };
        Window window = new() { Width = 1080, Height = 620, Content = panel };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.True(panel.GetVisualDescendants().OfType<ListBoxItem>().Count() < 200);
            model.SearchText = "stack";
            Assert.Single(model.Entries);
            model.SearchText = "";
            Assert.Equal(5000, model.Entries.Count);
            model.ClearCommand.Execute(null);
            Assert.Empty(model.Entries);
            model.Refresh();
            Assert.Empty(model.Entries);
        }
        finally { window.Close(); }
    }
    [AvaloniaFact]
    public void Render_both_themes_and_resize_without_native_windows()
    {
        if (Environment.GetEnvironmentVariable("CONSOLE_POLISH_OUTPUT") is not string directory) return;
        Directory.CreateDirectory(directory);
        ThemeManager manager = ThemeManager.CreateDefault();
        ThemeSession session = ThemeEditorView.CreateSession(ThemeLibrary.Embedded, manager.Apply);
        foreach (string theme in new[] { BuiltInThemeDocuments.AbberiaUIDarkThemeName, BuiltInThemeDocuments.AbberiaUILightThemeName })
        {
            session.SelectTheme(theme);
            foreach ((int width, int height) in new[] { (640,400), (1080,620), (1440,900) })
            {
                using var model = ConsoleSamples.CreateViewModel();
                model.SelectedEntry = model.Entries.Single(entry => entry.IsError);
                var panel = new ConsolePanel { DataContext = model };
                var window = new Window { Width = width, Height = height, Content = panel };
                window.Show();
                try
                {
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                    Assert.True(panel.Bounds.Width > 0);
                    foreach (int scale in new[] { 100, 125, 200 })
                    {
                        using var bitmap = new RenderTargetBitmap(new PixelSize(width * scale / 100, height * scale / 100), new Vector(0.96 * scale, 0.96 * scale));
                        bitmap.Render(window);
                        bitmap.Save(Path.Combine(directory, $"Console-{theme.Split(' ')[1]}-{width}-{scale}.png"));
                    }
                }
                finally { window.Close(); }
            }
        }
    }
}