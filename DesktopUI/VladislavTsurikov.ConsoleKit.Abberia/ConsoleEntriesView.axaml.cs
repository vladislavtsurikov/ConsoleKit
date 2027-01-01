using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using VladislavTsurikov.ConsoleKit.Avalonia.ViewModels;

namespace VladislavTsurikov.ConsoleKit.Abberia;

public partial class ConsoleEntriesView : UserControl
{
    private const double BottomTolerance = 4d;

    private ConsoleViewModel? _viewModel;
    private bool _isAutoScrollEnabled = true;
    private bool _scrollScheduled;
    private bool _followingTail;
    private PinnedCollapsedAnchor? _pinnedCollapsedAnchor;
    private EventHandler? _anchorLayoutHandler;

    private sealed record PinnedCollapsedAnchor(ConsoleViewModel Model, ScrollViewer Scroll,
        LogEntryItemViewModel Item, int Index, double Offset, double Pitch);

    public ConsoleEntriesView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        DetachedFromVisualTree += (_, _) => CancelPinnedCollapsedAnchor();
        LogEntriesListBox.SelectionChanged += (_, _) => CancelPinnedCollapsedAnchor();
        LogEntriesListBox.AddHandler(InputElement.KeyDownEvent, (_, args) =>
        {
            if (args.Key is Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Home or Key.End)
                CancelPinnedCollapsedAnchor();
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
        // ScrollViewer consumes the bubbling wheel event. Observe input before
        // it does so, and observe position changes for thumb/programmatic scroll.
        LogEntriesListBox.AddHandler(InputElement.PointerWheelChangedEvent, OnPointerWheelChanged,
            RoutingStrategies.Tunnel, handledEventsToo: true);
        LogEntriesListBox.AddHandler(InputElement.PointerPressedEvent, OnScrollbarPressed,
            RoutingStrategies.Tunnel, handledEventsToo: true);
        LogEntriesListBox.AddHandler(InputElement.PointerReleasedEvent, OnScrollbarReleased,
            RoutingStrategies.Tunnel, handledEventsToo: true);
        LogEntriesListBox.AddHandler(ScrollViewer.ScrollChangedEvent, OnScrollChanged,
            RoutingStrategies.Bubble, handledEventsToo: true);
    }

    private void OnDataContextChanged(object? sender, EventArgs eventArgs)
    {
        CancelPinnedCollapsedAnchor();
        if (_viewModel is not null)
        {
            _viewModel.Entries.CollectionChanged -= OnEntriesChanged;
            _viewModel.CollapsedEntriesReconciling -= OnCollapsedEntriesReconciling;
            _viewModel.CollapsedEntriesReconciled -= OnCollapsedEntriesReconciled;
        }

        _viewModel = DataContext as ConsoleViewModel;
        if (_viewModel is not null)
        {
            _viewModel.Entries.CollectionChanged += OnEntriesChanged;
            _viewModel.CollapsedEntriesReconciling += OnCollapsedEntriesReconciling;
            _viewModel.CollapsedEntriesReconciled += OnCollapsedEntriesReconciled;
        }
    }

    private void OnEntriesChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs)
    {
        if (eventArgs.Action == NotifyCollectionChangedAction.Reset)
            CancelPinnedCollapsedAnchor();

        if (!_isAutoScrollEnabled || _viewModel is null)
        {
            return;
        }

        ScheduleTailFollow();
    }

    private void ScheduleTailFollow()
    {
        if (_scrollScheduled)
        {
            return;
        }
        _scrollScheduled = true;
        Dispatcher.UIThread.Post(() =>
        {
            _scrollScheduled = false;
            if (_isAutoScrollEnabled && _viewModel?.Entries.LastOrDefault() is { } lastItem)
            {
                _followingTail = true;
                LogEntriesListBox.ScrollIntoView(lastItem);
                Dispatcher.UIThread.Post(() => _followingTail = false, DispatcherPriority.Background);
            }
            else
            {
                _followingTail = false;
            }
        });
    }

    private void OnPointerWheelChanged(object? sender, PointerWheelEventArgs eventArgs)
    {
        CancelPinnedCollapsedAnchor();
        if (eventArgs.Delta.Y > 0)
        {
            _isAutoScrollEnabled = false;
            _followingTail = false;
            return;
        }

        Dispatcher.UIThread.Post(UpdateAutoScrollFromPosition, DispatcherPriority.Background);
    }

    private static bool IsVerticalScrollbarGesture(PointerEventArgs args)
    {
        if (args.Source is not Visual visual) return false;
        return visual is ScrollBar { Orientation: Orientation.Vertical } ||
            visual.GetVisualAncestors().OfType<ScrollBar>().Any(bar => bar.Orientation == Orientation.Vertical);
    }

    private void OnScrollbarPressed(object? sender, PointerPressedEventArgs args)
    {
        CancelPinnedCollapsedAnchor();
        if (!IsVerticalScrollbarGesture(args)) return;
        _isAutoScrollEnabled = false;
        _followingTail = false;
    }

    private void OnScrollbarReleased(object? sender, PointerReleasedEventArgs args)
    {
        if (IsVerticalScrollbarGesture(args))
            Dispatcher.UIThread.Post(UpdateAutoScrollFromPosition, DispatcherPriority.Background);
    }

    private void OnScrollChanged(object? sender, ScrollChangedEventArgs args)
    {
        if (_followingTail || Math.Abs(args.OffsetDelta.Y) < 0.1) return;
        // A growing/shrinking extent or viewport can shift the layout anchor;
        // that is not a request to stop following. An explicit offset change
        // without geometry change, or a move away from the tail, is.
        bool geometryChanged = Math.Abs(args.ExtentDelta.Y) > 0.1 ||
            Math.Abs(args.ViewportDelta.Y) > 0.1;
        if (_isAutoScrollEnabled && geometryChanged && args.OffsetDelta.Y >= 0) return;
        UpdateAutoScrollFromPosition();
    }

    private void OnCollapsedEntriesReconciling(object? sender, EventArgs args)
    {
        if (_isAutoScrollEnabled || _viewModel is null)
        {
            CancelPinnedCollapsedAnchor();
            // The virtualized list can transiently expose an old selection
            // while head rows are removed. That isn't a user's scroll away.
            _followingTail = _isAutoScrollEnabled;
            return;
        }

        // If another eviction arrived before layout, retain the original anchor.
        if (_pinnedCollapsedAnchor is not null)
        {
            DetachAnchorLayoutHandler();
            return;
        }

        var scroll = LogEntriesListBox.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
        if (scroll is null) return;

        var rows = LogEntriesListBox.GetVisualDescendants().OfType<ListBoxItem>()
            .Where(row => row.DataContext is LogEntryItemViewModel && row.Bounds.Height > 0)
            .Select(row => (Row: row, Point: row.TranslatePoint(new Point(0, row.Bounds.Height / 2), scroll)))
            .Where(row => row.Point is { } p && p.Y > 0 && p.Y < scroll.Viewport.Height)
            .OrderBy(row => row.Point!.Value.Y)
            .ToArray();

        // The console uses uniform, single-line rows. Only infer the skipped
        // height if realized adjacent rows confirm their pitch.
        if (rows.Length < 2) return;
        var item = (LogEntryItemViewModel)rows[0].Row.DataContext!;
        int index = _viewModel.Entries.IndexOf(item);
        double pitch = rows[1].Point!.Value.Y - rows[0].Point!.Value.Y;
        if (index < 0 || pitch <= 0 ||
            rows.Any(row => Math.Abs(row.Row.Bounds.Height - pitch) > 0.5))
            return;

        _pinnedCollapsedAnchor = new(_viewModel, scroll, item, index, scroll.Offset.Y, pitch);
    }

    private void OnCollapsedEntriesReconciled(object? sender, EventArgs args)
    {
        if (_isAutoScrollEnabled && _followingTail)
        {
            ScheduleTailFollow();
            return;
        }

        if (_pinnedCollapsedAnchor is not { } anchor) return;
        DetachAnchorLayoutHandler();

        // Correct at most once after layout; do not fight a user's new scroll,
        // new selection, filter, tail follow or replacement DataContext.
        _anchorLayoutHandler = (_, _) => RestorePinnedCollapsedAnchor(anchor);
        anchor.Scroll.LayoutUpdated += _anchorLayoutHandler;
        Dispatcher.UIThread.Post(() =>
        {
            if (ReferenceEquals(_pinnedCollapsedAnchor, anchor) &&
                anchor.Scroll.IsMeasureValid && anchor.Scroll.IsArrangeValid)
                RestorePinnedCollapsedAnchor(anchor);
        }, DispatcherPriority.Background);
    }

    private void RestorePinnedCollapsedAnchor(PinnedCollapsedAnchor anchor)
    {
        if (!ReferenceEquals(_pinnedCollapsedAnchor, anchor)) return;
        CancelPinnedCollapsedAnchor();
        if (_isAutoScrollEnabled || !ReferenceEquals(_viewModel, anchor.Model) ||
            TopLevel.GetTopLevel(this) is not { } top || !ReferenceEquals(TopLevel.GetTopLevel(anchor.Scroll), top)) return;

        int index = anchor.Model.Entries.IndexOf(anchor.Item);
        if (index < 0) return; // the representative itself was evicted

        double maximum = Math.Max(0, anchor.Scroll.Extent.Height - anchor.Scroll.Viewport.Height);
        double target = Math.Clamp(anchor.Offset + (index - anchor.Index) * anchor.Pitch, 0, maximum);
        if (Math.Abs(anchor.Scroll.Offset.Y - target) > 0.5)
            anchor.Scroll.Offset = new Vector(anchor.Scroll.Offset.X, target);
    }

    private void DetachAnchorLayoutHandler()
    {
        if (_anchorLayoutHandler is not null && _pinnedCollapsedAnchor is { } anchor)
            anchor.Scroll.LayoutUpdated -= _anchorLayoutHandler;
        _anchorLayoutHandler = null;
    }

    private void CancelPinnedCollapsedAnchor()
    {
        DetachAnchorLayoutHandler();
        _pinnedCollapsedAnchor = null;
    }

    private void UpdateAutoScrollFromPosition()
    {
        ScrollViewer? scrollViewer = LogEntriesListBox
            .GetVisualDescendants()
            .OfType<ScrollViewer>()
            .FirstOrDefault();
        if (scrollViewer is null)
        {
            return;
        }

        double remainingDistance = scrollViewer.Extent.Height -
            scrollViewer.Viewport.Height - scrollViewer.Offset.Y;
        _isAutoScrollEnabled = remainingDistance <= BottomTolerance;
    }
}
