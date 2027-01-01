using System.Collections.Specialized;
using Avalonia.Headless.XUnit;
using VladislavTsurikov.ConsoleKit.Avalonia.ViewModels;
using VladislavTsurikov.ConsoleKit.Core;

namespace VladislavTsurikov.ConsoleKit.Showroom.Tests;

public sealed class ConsoleCollapsedEvictionTests
{
    private static LogEntry Entry(string message, LogEntryLevel level = LogEntryLevel.Information) =>
        LogEntry.Create(DateTimeOffset.UnixEpoch, level, "fixture", message);

    [AvaloniaFact]
    public void Partial_eviction_changes_only_the_first_representative_and_tail_count()
    {
        using var hub = new LogHub(new ConsoleSettings { MaxEntryCount = 5 });
        using var vm = new ConsoleViewModel(hub) { IsCollapseEnabled = true };
        foreach (var m in new[] { "a", "a", "a", "b", "b" }) hub.Write(Entry(m));
        vm.Refresh();
        var originalFirst = vm.Entries[0];
        var tail = vm.Entries[1];
        vm.SelectedEntry = tail;
        var events = new List<NotifyCollectionChangedAction>();
        vm.Entries.CollectionChanged += (_, e) => events.Add(e.Action);
        hub.Write(Entry("b"));
        vm.Refresh();
        Assert.Equal(2, vm.Entries.Count);
        Assert.NotSame(originalFirst, vm.Entries[0]);
        Assert.Equal(2, vm.Entries[0].Entry.Id);
        Assert.Equal(2, vm.Entries[0].RepeatCount);
        Assert.Same(tail, vm.Entries[1]);
        Assert.Same(tail, vm.SelectedEntry);
        Assert.Equal(3, tail.RepeatCount);
        Assert.Equal(5, vm.InfoCount);
        Assert.DoesNotContain(NotifyCollectionChangedAction.Reset, events);
        Assert.DoesNotContain(NotifyCollectionChangedAction.Replace, events);
        vm.SelectedEntry = vm.Entries[0];
        hub.Write(Entry("c"));
        vm.Refresh();
        Assert.Null(vm.SelectedEntry);
        Assert.Equal(new long[] {3,4,7}, vm.Entries.Select(e=>e.Entry.Id));
        Assert.Equal(new[] {1,3,1}, vm.Entries.Select(e=>e.RepeatCount));
    }

    [AvaloniaFact]
    public void Repeated_tail_updates_its_badge_without_replacing_selected_row()
    {
        using var hub = new LogHub();
        using var vm = new ConsoleViewModel(hub) { IsCollapseEnabled = true };
        hub.Write(Entry("a"));
        vm.Refresh();
        var row = Assert.Single(vm.Entries);
        vm.SelectedEntry = row;
        var changed = new List<string?>();
        row.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        var events = new List<NotifyCollectionChangedAction>();
        vm.Entries.CollectionChanged += (_, e) => events.Add(e.Action);
        hub.Write(Entry("a"));
        vm.Refresh();
        Assert.Same(row, Assert.Single(vm.Entries));
        Assert.Same(row, vm.SelectedEntry);
        Assert.Equal(2,row.RepeatCount);
        Assert.True(row.HasRepeats);
        Assert.NotEmpty(row.RepeatText);
        Assert.Contains(nameof(row.RepeatCount),changed);
        Assert.Contains(nameof(row.RepeatText),changed);
        Assert.Contains(nameof(row.HasRepeats),changed);
        Assert.Empty(events);
    }
}
