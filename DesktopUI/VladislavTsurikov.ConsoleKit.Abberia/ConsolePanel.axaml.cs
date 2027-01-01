using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using VladislavTsurikov.Abberia.Popup.Selector;
using VladislavTsurikov.ConsoleKit.Avalonia.ViewModels;

namespace VladislavTsurikov.ConsoleKit.Abberia;

public partial class ConsolePanel : UserControl
{
    public ConsolePanel()
    {
        InitializeComponent();
        ListBox list = EntriesView.LogEntriesListBox;
        list.SelectionChanged += (_, _) => UpdateActions();
        list.Focusable = true;
        list.AddHandler(KeyDownEvent, OnListKeyDown, RoutingStrategies.Tunnel);
        list.ContextRequested += (_, args) =>
        {
            args.TryGetPosition(list, out global::Avalonia.Point position);
            MenuPopup.ShowAt(list, position, [
                new SelectorEntry("Copy selected", null, "selection") { IsEnabled = list.SelectedItems?.Count > 0 },
                new SelectorEntry("Copy visible", null, "visible") { IsEnabled = list.ItemCount > 0 }
            ], async entry => await CopyAsync(entry.Value is "selection" ? SelectedText() : Model?.GetVisibleText()));
            args.Handled = true;
        };
        AddHandler(KeyDownEvent, OnDetailKeyDown, RoutingStrategies.Tunnel);
        AddHandler(ContextRequestedEvent, OnDetailContextRequested, RoutingStrategies.Bubble, true);
        Toolbar.CopySelected.Click += async (_, _) => await CopyAsync(SelectedText());
        Toolbar.CopyVisible.Click += async (_, _) => await CopyAsync(Model?.GetVisibleText());
        Toolbar.CopyPath.Click += async (_, _) => await CopyAsync(Model?.LogFilePath ?? Model?.LogDirectory);
        DataContextChanged += (_, _) => UpdateActions();
        UpdateActions();
    }

    /// <summary>Optional test or host clipboard sink; the default uses the attached TopLevel.</summary>
    public Func<string, Task>? ClipboardWriter { get; set; }

    private ConsoleViewModel? Model => DataContext as ConsoleViewModel;

    private static TextBox? GetDetail(object? source) =>
        (source as global::Avalonia.Visual)?.GetSelfAndVisualAncestors()
            .OfType<TextBox>().FirstOrDefault(textBox => textBox.Name == "Detail");

    private async void OnDetailKeyDown(object? sender, KeyEventArgs args)
    {
        if (args.Key == Key.C && args.KeyModifiers == KeyModifiers.Control && GetDetail(args.Source) is { } detail)
        {
            args.Handled = true;
            await CopyAsync(detail.SelectedText);
        }
    }

    private void OnDetailContextRequested(object? sender, ContextRequestedEventArgs args)
    {
        if (GetDetail(args.Source) is not { } detail)
        {
            return;
        }
        args.TryGetPosition(detail, out global::Avalonia.Point position);
        MenuPopup.ShowAt(detail, position, [
            new SelectorEntry("Copy", null, "selection") { IsEnabled = !string.IsNullOrEmpty(detail.SelectedText) },
            new SelectorEntry("Select all", null, "all") { IsEnabled = !string.IsNullOrEmpty(detail.Text) }
        ], async entry =>
        {
            if (entry.Value is "all")
            {
                detail.SelectAll();
                detail.Focus();
            }
            else
            {
                await CopyAsync(detail.SelectedText);
            }
        });
        args.Handled = true;
    }

    private void UpdateActions()
    {
        Toolbar.CopySelected.IsEnabled = EntriesView.LogEntriesListBox.SelectedItems?.Count > 0;
    }

    private async void OnListKeyDown(object? sender, KeyEventArgs args)
    {
        if (args.Key == Key.C && args.KeyModifiers == KeyModifiers.Control)
        {
            args.Handled = true;
            await CopyAsync(SelectedText());
        }
    }

    private string SelectedText()
    {
        if (Model is not { } model || EntriesView.LogEntriesListBox.SelectedItems is not { } selected)
        {
            return string.Empty;
        }

        return model.GetSelectedText(selected.OfType<LogEntryItemViewModel>());
    }

    private async Task CopyAsync(string? value)
    {
        CopyResult.IsVisible = true;
        if (string.IsNullOrEmpty(value))
        {
            CopyResult.Text = "Nothing to copy";
            return;
        }

        try
        {
            if (ClipboardWriter is { } write)
            {
                await write(value);
                CopyResult.Text = "Copied";
                return;
            }

            if (TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
            {
                CopyResult.Text = "Clipboard unavailable";
                return;
            }
            await clipboard.SetTextAsync(value);
            CopyResult.Text = "Copied";
        }
        catch (Exception)
        {
            CopyResult.Text = "Copy failed";
        }
    }
}
