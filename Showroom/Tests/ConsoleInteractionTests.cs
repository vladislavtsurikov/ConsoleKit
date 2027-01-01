using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using VladislavTsurikov.ConsoleKit.Abberia;
using VladislavTsurikov.ConsoleKit.Avalonia.ViewModels;
using VladislavTsurikov.ConsoleKit.Core;

namespace VladislavTsurikov.ConsoleKit.Showroom.Tests;

public sealed class ConsoleInteractionTests
{
    [AvaloniaFact]
    public void Copy_commands_and_detail_selection_use_exact_text()
    {
        using LogHub hub = new();
        using ConsoleViewModel model = new(hub);
        hub.Write(LogEntry.Create(DateTimeOffset.Now, LogEntryLevel.Information, "first", "hello"));
        hub.Write(LogEntry.Create(DateTimeOffset.Now, LogEntryLevel.Error, "second", "error", "stack one\nstack two\nthird line"));
        model.Refresh();
        model.LogFilePath = @"C:\fixture\log.jsonl";
        List<string> captured = [];
        ConsolePanel panel = new() { DataContext = model, ClipboardWriter = text => { captured.Add(text); return Task.CompletedTask; } };
        Window window = new() { Width = 1100, Height = 650, Content = panel };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            var controls = panel.GetVisualDescendants().ToArray();
            ListBox list = controls.OfType<ListBox>().Single(x => x.Name == "LogEntriesListBox");
            TextBox detail = controls.OfType<TextBox>().Single(x => x.Name == "Detail");
            Button selected = controls.OfType<Button>().Single(x => x.Name == "CopySelected");
            Button visible = controls.OfType<Button>().Single(x => x.Name == "CopyVisible");
            Button path = controls.OfType<Button>().Single(x => x.Name == "CopyPath");
            Assert.False(selected.IsEnabled);
            list.SelectedIndex = 1;
            Dispatcher.UIThread.RunJobs();
            Assert.True(selected.IsEnabled);
            selected.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(model.SelectedDetail, captured[^1]);
            int start = detail.Text!.IndexOf("stack one", StringComparison.Ordinal);
            detail.Focus();
            detail.SelectionStart = start;
            detail.SelectionEnd = start + "stack one\nstack two".Length;
            window.KeyPress(Key.C, RawInputModifiers.Control, PhysicalKey.C, null);
            Assert.Equal("stack one\nstack two", captured[^1]);
            TextBlock copyResult = controls.OfType<TextBlock>().Single(x => x.Name == "CopyResult");
            Assert.Equal("Copied", copyResult.Text);
            panel.ClipboardWriter = _ => Task.FromException(new InvalidOperationException("fixture failure"));
            visible.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal("Copy failed", copyResult.Text);
            panel.ClipboardWriter = text => { captured.Add(text); return Task.CompletedTask; };
            list.SelectedItems!.Add(model.Entries[0]);
            Dispatcher.UIThread.RunJobs();
            list.Focus();
            window.KeyPress(Key.C, RawInputModifiers.Control, PhysicalKey.C, null);
            Assert.Equal(model.GetSelectedText(model.Entries), captured[^1]);
            Assert.True(captured[^1].IndexOf("hello") < captured[^1].IndexOf("stack one"));
            visible.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(model.GetVisibleText(), captured[^1]);
            path.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(model.LogFilePath, captured[^1]);
        }
        finally { window.Close(); }
    }
    [AvaloniaFact]
    public void Window_filters_by_source_without_stopping_producers_and_reopens()
    {
        using LogHub hub = new();
        var one = new FakeSource("one");
        var two = new FakeSource("two");
        hub.Sources.Register(one);
        hub.Sources.Register(two);
        one.Enable();
        two.Enable();
        using ConsoleViewModel model = new(hub);
        hub.Write(LogEntry.Create(DateTimeOffset.Now, LogEntryLevel.Error, "one", "failure"));
        hub.Write(LogEntry.Create(DateTimeOffset.Now, LogEntryLevel.Information, "two", "hello"));
        model.Refresh();
        var owner = new Window { Width = 600, Height = 400 };
        owner.Show();
        var host = new ConsoleWindowHost();
        Window? child = null;
        try
        {
            child = host.Open(owner, model, "one");
            Assert.Same(model, ((ConsolePanel)child.Content!).DataContext);
            Assert.Equal("failure", Assert.Single(model.Entries).Message);
            Assert.True(one.IsEnabled);
            Assert.True(two.IsEnabled);
            Assert.Same(child, host.Open(owner, model, "one"));
            child.Close();
            child = host.Open(owner, model, null);
            Assert.Equal(2, model.Entries.Count);
            Assert.True(two.IsEnabled);
            model.Sources.Single(s => s.Id == "two").IsEnabled = false;
            Assert.True(two.IsEnabled);
            Assert.Single(model.Entries);
        }
        finally { child?.Close(); owner.Close(); }
    }

    private sealed class FakeSource(string id) : LogSource(id, id);
}