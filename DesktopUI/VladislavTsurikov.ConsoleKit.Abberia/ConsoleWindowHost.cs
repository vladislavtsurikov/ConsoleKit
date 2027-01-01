using Avalonia.Controls;
using VladislavTsurikov.ConsoleKit.Avalonia.ViewModels;

namespace VladislavTsurikov.ConsoleKit.Abberia;

public sealed class ConsoleWindowHost
{
    private Window? _window;

    public Window Open(Window owner, ConsoleViewModel console, string? sourceId)
    {
        bool known = !string.IsNullOrWhiteSpace(sourceId);
        foreach (LogSourceToggleViewModel source in console.Sources)
        {
            source.IsEnabled = true;
        }
        console.FocusedSourceId = known ? sourceId : null;
        console.IsInfoEnabled = true;
        console.SearchText = string.Empty;
        console.IsErrorEnabled = true;
        console.IsWarningEnabled = true;
        console.Refresh();
        console.SelectedEntry = console.Entries.LastOrDefault(item => item.IsError || item.IsWarning)
            ?? console.Entries.LastOrDefault();
        if (_window is null)
        {
            Window window = new()
            {
                Width = 1080, Height = 620, MinWidth = 540, MinHeight = 340,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Content = new ConsolePanel { DataContext = console }
            };
            window.Closed += (_, _) =>
            {
                if (window.Content is ConsolePanel panel)
                {
                    panel.DataContext = null;
                }
                _window = null;
            };
            _window = window;
            window.Show(owner);
        }
        if (_window.Content is ConsolePanel activePanel) activePanel.DataContext = console;
        _window.Title = "Console";
        if (_window.WindowState == WindowState.Minimized)
        {
            _window.WindowState = WindowState.Normal;
        }
        _window.Activate();
        return _window;
    }
}
