using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Headless;
using Avalonia.Input;
using CountToggleButton = VladislavTsurikov.Abberia.Components.CountToggleButton;
using VladislavTsurikov.Abberia.Core.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using VladislavTsurikov.Abberia.Theming.Engine;
using VladislavTsurikov.ThemeKit.Editor;
using VladislavTsurikov.ThemeKit.Editor.Documents;
using VladislavTsurikov.ThemeKit.Schema;
using VladislavTsurikov.ThemeKit.Schema.Themes;
using VladislavTsurikov.ConsoleKit.Abberia;

namespace VladislavTsurikov.ConsoleKit.Showroom.Tests;

public sealed class ConsoleToolbarAdaptiveTests
{
    [AvaloniaFact]
    public void Toolbar_matrix()
    {
        string? output = Environment.GetEnvironmentVariable("CONSOLE_TOOLBAR_OUTPUT");
        if (output != null) Directory.CreateDirectory(output);
        var themes = ThemeManager.CreateDefault();
        ThemeSession session = ThemeEditorView.CreateSession(ThemeLibrary.Embedded, themes.Apply);
        foreach (string theme in new[] { BuiltInThemeDocuments.AbberiaUIDarkThemeName, BuiltInThemeDocuments.AbberiaUILightThemeName })
        {
            session.SelectTheme(theme);
            foreach (int width in new[] { 640, 940, 1080, 1440 })
            {
                using var model = ConsoleSamples.CreateViewModel();
                model.LogFilePath = @"C:\fixture\worker.jsonl";
                model.FocusedSourceId = "worker";
                model.SelectedEntry = model.Entries.FirstOrDefault(e => e.IsError);
                var panel = new ConsolePanel { DataContext = model };
                var window = new Window { Width = width, Height = 620, Content = panel };
                window.Show();
                try
                {
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                    var toolbar = panel.GetVisualDescendants().OfType<ConsoleToolbarView>().Single();
                    var essential = toolbar.GetVisualDescendants().OfType<Control>()
                        .Where(c => c.IsEffectivelyVisible && (c is Button || c.GetType().Name is "SearchBox" or "CountToggleButton" or "ToggleButton" or "DropdownButton"))
                        .Select(c => (Control:c, Origin:c.TranslatePoint(default, toolbar)))
                        .Where(i => i.Origin.HasValue && i.Control.Bounds.Width > 0 && i.Control.Bounds.Height > 0).ToArray();
                    var clip = essential.Where(i => i.Origin!.Value.X < -1 || i.Origin.Value.X + i.Control.Bounds.Width > toolbar.Bounds.Width + 1).ToArray();
                    if (output != null)
                    {
                        string name = Path.Combine(output, $"toolbar-{theme.Split(' ')[1]}-{width}");
                        File.WriteAllLines(name + ".txt", essential.Select(i => $"{i.Control.GetType().Name} {(i.Control as ContentControl)?.Content} {i.Origin} {i.Control.Bounds.Width}x{i.Control.Bounds.Height}").Prepend($"toolbar: {toolbar.Bounds}; clipped: {clip.Length}"));
                        using var bitmap = new RenderTargetBitmap(new PixelSize(width,620), new Vector(96,96));
                        bitmap.Render(window);
                        bitmap.Save(name+".png");
                    }
                    Assert.Empty(clip);
                    Assert.Equal(12, essential.Length);
                    Assert.All(essential, item => Assert.InRange(item.Origin!.Value.Y + item.Control.Bounds.Height, 0, toolbar.Bounds.Height + 1));
                    if (width >= 940) Assert.True(toolbar.Bounds.Height <= 52);
                    if (width == 640) Assert.InRange(toolbar.Bounds.Height, 50, 100);
                }
                finally { window.Close(); }
            }
        }
    }
    [AvaloniaFact]
    public void Narrow_controls_work_after_resize_without_state_loss()
    {
        using var model = ConsoleSamples.CreateViewModel();
        model.LogFilePath = @"C:\fixture\worker.jsonl";
        model.SelectedEntry = model.Entries.Single(e => e.IsError);
        var selectedEntry = model.SelectedEntry;
        List<string> captured = [];
        var panel = new ConsolePanel { DataContext = model, ClipboardWriter = text => { captured.Add(text); return Task.CompletedTask; } };
        var window = new Window { Width = 1080, Height = 620, Content = panel };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            var toolbar = panel.GetVisualDescendants().OfType<ConsoleToolbarView>().Single();
            var search = toolbar.GetVisualDescendants().OfType<SearchBox>().Single();
            var copy = toolbar.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "CopySelected");
            var path = toolbar.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "CopyPath");
            var visible = toolbar.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "CopyVisible");
            var clear = toolbar.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "Clear"));
            var severity = toolbar.GetVisualDescendants().OfType<CountToggleButton>().Last();
            foreach (int width in new[] { 640, 940, 1080, 640 })
            {
                window.Width = width;
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.Same(search, toolbar.GetVisualDescendants().OfType<SearchBox>().Single());
                Assert.Same(selectedEntry, model.SelectedEntry);
                Assert.True(copy.IsEnabled);
                Click(window, copy);
                Assert.Equal(model.SelectedDetail, captured[^1]);
                Click(window, visible);
                Assert.Equal(model.GetVisibleText(), captured[^1]);
                Click(window, path);
                Assert.Equal(model.LogFilePath, captured[^1]);
            }
            Click(window, severity);
            Assert.False(model.IsErrorEnabled);
            Assert.DoesNotContain(model.Entries, item => item.IsError);
            Click(window, severity);
            Assert.True(model.IsErrorEnabled);
            search.Text = "retry";
            Assert.Single(model.Entries);
            search.Text = "";
            Assert.Equal(4, model.Entries.Count);
            Click(window, clear);
            Assert.Empty(model.Entries);
        }
        finally { window.Close(); }
    }

    private static void Click(Window window, Control control)
    {
        var local = new Point(control.Bounds.Width / 2, control.Bounds.Height / 2);
        Point point = control.TranslatePoint(local, window) ?? throw new InvalidOperationException("Unattached control");
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }
}
