using Avalonia.Controls;
using VladislavTsurikov.Abberia.Core.Controls;

namespace VladislavTsurikov.ConsoleKit.Abberia;

public partial class ConsoleToolbarView : UserControl
{
    public ConsoleToolbarView()
    {
        InitializeComponent();
        SizeChanged += (_, args) => ApplyDensity(args.NewSize.Width);
    }
    private void ApplyDensity(double width)
    {
        // Keep discoverable labels on primary actions. Only compact the file-manager
        // shortcut and search field; the wrapping groups cover every narrower width.
        bool compact = width < 1080;
        if (LogSearch is { } search)
        {
            double searchWidth = compact ? 176 : 220;
            if (search.Width != searchWidth) search.Width = searchWidth;
        }
        if (OpenLogFolder is { } folder)
        {
            IconButtonMode mode = compact ? IconButtonMode.IconOnly : IconButtonMode.IconAndText;
            if (folder.Mode != mode) folder.Mode = mode;
        }
    }
}
