using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using VladislavTsurikov.Abberia.Core.Controls;
using VladislavTsurikov.Abberia.Theming.Engine;
using VladislavTsurikov.ThemeKit.Editor;
using VladislavTsurikov.ThemeKit.Editor.Documents;
using VladislavTsurikov.ThemeKit.Schema;
using VladislavTsurikov.ThemeKit.Schema.Themes;
using VladislavTsurikov.ConsoleKit.Abberia;
using VladislavTsurikov.ConsoleKit.Avalonia.ViewModels;
using VladislavTsurikov.ConsoleKit.Core;
using CountToggleButton = VladislavTsurikov.Abberia.Components.CountToggleButton;

namespace VladislavTsurikov.ConsoleKit.Showroom.Tests;

public sealed class ConsoleCollapsedMultiSelectionTests
{
    [AvaloniaFact]
    public void Actual_copy_of_two_surviving_collapsed_rows_remains_exact_at_capacity()
    {
        var themes = ThemeEditorView.CreateSession(ThemeLibrary.Embedded, ThemeManager.CreateDefault().Apply);
        foreach (var theme in new[] { BuiltInThemeDocuments.AbberiaUIDarkThemeName, BuiltInThemeDocuments.AbberiaUILightThemeName })
        {
            themes.SelectTheme(theme);
            using var hub = new LogHub();
            using var vm = new ConsoleViewModel(hub) { IsCollapseEnabled = true };
            List<string> captured = [];
            var panel = new ConsolePanel { DataContext = vm, ClipboardWriter = t => { captured.Add(t); return Task.CompletedTask; } };
            var window = new Window { Width = 940, Height = 680, Content = panel };
            int n = 0;
            void Append(int count, bool settle = true)
            {
                for (int i = 0; i < count; i++)
                {
                    int group = n++ / 2;
                    var level = group % 4 == 0 ? LogEntryLevel.Warning : group % 4 == 1 ? LogEntryLevel.Error : LogEntryLevel.Information;
                    hub.Write(LogEntry.Create(DateTimeOffset.UnixEpoch.AddMilliseconds(n), level, "fixture", $"{(group % 3 == 0 ? "other" : "match")} request {group:D4}"));
                }
                vm.Refresh();
                if (settle) Settle(window);
            }
            window.Show();
            try
            {
                Settle(window);
                Append(1000);
                var toolbar = panel.GetVisualDescendants().OfType<ConsoleToolbarView>().Single();
                var search = toolbar.GetVisualDescendants().OfType<SearchBox>().Single();
                search.Text = "match";
                Settle(window);
                Click(window, toolbar.GetVisualDescendants().OfType<CountToggleButton>().ElementAt(1));
                var list = panel.GetVisualDescendants().OfType<ListBox>().Single(v => v.Name == "LogEntriesListBox");
                var scroll = list.GetVisualDescendants().OfType<ScrollViewer>().First();
                scroll.Offset = new Vector(0, (scroll.Extent.Height-scroll.Viewport.Height)*0.45);
                Settle(window);
                var rows = list.GetVisualDescendants().OfType<ListBoxItem>().Where(r => r.DataContext is LogEntryItemViewModel && r.TranslatePoint(new Point(r.Bounds.Width/2,r.Bounds.Height/2),scroll) is Point p && p.Y>10 && p.Y<scroll.Bounds.Height-10).Take(2).ToArray();
                Assert.Equal(2, rows.Length);
                Click(window, rows[0]);
                Click(window, rows[1], RawInputModifiers.Control);
                var selected = list.SelectedItems!.OfType<LogEntryItemViewModel>().ToArray();
                Assert.Equal(2, selected.Length);
                var copy = toolbar.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "CopySelected");
                Click(window, copy);
                var before = captured.Last();
                var anchor = (LogEntryItemViewModel)rows[0].DataContext!;
                double AnchorY() => list.GetVisualDescendants().OfType<ListBoxItem>()
                    .Single(r=>ReferenceEquals(r.DataContext,anchor))
                    .TranslatePoint(new Point(0,0),scroll)!.Value.Y;
                double anchorY = AnchorY();
                for(int batch=0;batch<6;batch++)
                {
                    Append(25);
                    Assert.Equal(selected, list.SelectedItems!.OfType<LogEntryItemViewModel>());
                    Assert.Equal(1000, vm.InfoCount+vm.WarningCount+vm.ErrorCount);
                    Assert.InRange(Math.Abs(AnchorY()-anchorY),0,1.1);
                }
                Click(window, copy);
                Assert.Equal(before, captured.Last());

                var point = scroll.TranslatePoint(new Point(scroll.Bounds.Width/2,80),window)!.Value;
                var pinned = scroll.Offset.Y;
                Append(25, settle:false);
                window.MouseWheel(point,new Vector(0,6),RawInputModifiers.None);
                Settle(window);
                Assert.True(scroll.Offset.Y < pinned - 224, "A new wheel gesture must not be overwritten by the old pin");
                window.MouseWheel(point,new Vector(0,-1000),RawInputModifiers.None);
                Settle(window);
                Assert.InRange(scroll.Extent.Height-scroll.Viewport.Height-scroll.Offset.Y,0,4.5);
                Append(25);
                Assert.InRange(scroll.Extent.Height-scroll.Viewport.Height-scroll.Offset.Y,0,4.5);

                var bar = scroll.GetVisualDescendants().OfType<global::Avalonia.Controls.Primitives.ScrollBar>()
                    .Single(b=>b.Orientation==global::Avalonia.Layout.Orientation.Vertical);
                var hover = bar.TranslatePoint(new Point(bar.Bounds.Width/2,80),window)!.Value;
                window.MouseMove(hover,RawInputModifiers.None);
                Settle(window);
                var thumb = bar.GetVisualDescendants().OfType<global::Avalonia.Controls.Primitives.Thumb>()
                    .First(t=>t.IsEffectivelyVisible && t.Bounds.Height>0);
                var thumbPoint = thumb.TranslatePoint(new Point(thumb.Bounds.Width/2,thumb.Bounds.Height/2),window)!.Value;
                window.MouseDown(thumbPoint,MouseButton.Left);
                window.MouseMove(thumbPoint-new Vector(0,70),RawInputModifiers.LeftMouseButton);
                window.MouseUp(thumbPoint-new Vector(0,70),MouseButton.Left);
                Settle(window);
                Assert.True(scroll.Extent.Height-scroll.Viewport.Height-scroll.Offset.Y>100);
                var dragRow = list.GetVisualDescendants().OfType<ListBoxItem>()
                    .First(r=>r.DataContext is LogEntryItemViewModel && r.TranslatePoint(new Point(0,r.Bounds.Height/2),scroll) is Point p && p.Y>10 && p.Y<scroll.Bounds.Height-10);
                var dragItem = (LogEntryItemViewModel)dragRow.DataContext!;
                double DragY() => list.GetVisualDescendants().OfType<ListBoxItem>()
                    .Single(r=>ReferenceEquals(r.DataContext,dragItem)).TranslatePoint(default,scroll)!.Value.Y;
                var dragY = DragY();
                Append(25);
                Assert.InRange(Math.Abs(DragY()-dragY),0,1.1);

                Append(25,settle:false);
                search.Text="other";
                Settle(window);
                Assert.All(vm.Entries,e=>Assert.Contains("other",e.Message));
                Assert.Equal(0,vm.Entries.Count(e=>e.IsWarning));

                using var replacementHub = new LogHub();
                using var replacement = new ConsoleViewModel(replacementHub);
                replacementHub.Write(LogEntry.Create(DateTimeOffset.UnixEpoch,LogEntryLevel.Information,"replacement","fresh scope"));
                replacement.Refresh();
                Append(25,settle:false);
                panel.DataContext = replacement;
                Settle(window);
                Assert.Same(replacement.Entries,list.ItemsSource);
                Assert.Equal("fresh scope",Assert.Single(replacement.Entries).Message);
                Assert.Null(replacement.SelectedEntry);
                Assert.InRange(scroll.Offset.Y,0,1.1);

                replacement.IsCollapseEnabled=true;
                Settle(window);
                var repeated = Assert.Single(replacement.Entries);
                var repeatedRow = list.GetVisualDescendants().OfType<ListBoxItem>().Single(r=>ReferenceEquals(r.DataContext,repeated));
                Click(window,repeatedRow);
                replacementHub.Write(LogEntry.Create(DateTimeOffset.UnixEpoch,LogEntryLevel.Information,"replacement","fresh scope"));
                replacement.Refresh();
                Settle(window);
                Assert.Same(repeated, replacement.SelectedEntry);
                Assert.Equal(2,repeated.RepeatCount);
                var repeatBadge = repeatedRow.GetVisualDescendants().OfType<TextBlock>().Single(t=>t.Text==repeated.RepeatText);
                Assert.True(repeatBadge.IsEffectivelyVisible);
            }
            finally { window.Close(); }
        }
    }

    private static void Settle(Window w) { Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); }
    private static void Click(Window w, Control c, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        Point p = c.TranslatePoint(new Point(c.Bounds.Width/2,c.Bounds.Height/2),w)!.Value;
        w.MouseDown(p,MouseButton.Left,modifiers);
        w.MouseUp(p,MouseButton.Left,modifiers);
        Settle(w);
    }
}
