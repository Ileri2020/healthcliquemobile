namespace EEE.Components.UI;

public sealed class ResponsiveGrid : Grid
{
    private readonly List<GridLength> _columnWidths = [];
    private readonly List<GridLength> _rowHeights = [];
    private readonly List<ChildPlacement> _childPlacements = [];
    private bool _capturedLayout;
    private bool? _isCompact;

    public double CompactBreakpoint { get; set; } = 640;

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0)
            return;

        CaptureLayout();
        var isCompact = width < CompactBreakpoint;
        if (_isCompact == isCompact)
            return;

        _isCompact = isCompact;
        if (isCompact)
            ApplyCompactLayout();
        else
            RestoreLayout();
    }

    private void CaptureLayout()
    {
        if (_capturedLayout)
            return;

        _columnWidths.AddRange(ColumnDefinitions.Select(column => column.Width));
        _rowHeights.AddRange(RowDefinitions.Select(row => row.Height));
        _childPlacements.AddRange(Children.OfType<View>().Select(view =>
            new ChildPlacement(view,
                GetRow((Microsoft.Maui.IView)view),
                GetColumn((Microsoft.Maui.IView)view),
                GetRowSpan((Microsoft.Maui.IView)view),
                GetColumnSpan((Microsoft.Maui.IView)view))));
        _capturedLayout = true;
    }

    private void ApplyCompactLayout()
    {
        ColumnDefinitions.Clear();
        ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        RowDefinitions.Clear();

        var children = _childPlacements.OrderBy(item => item.Row).ThenBy(item => item.Column).ToArray();
        foreach (var placement in children)
        {
            RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            SetRow((Microsoft.Maui.IView)placement.View, RowDefinitions.Count - 1);
            SetColumn((Microsoft.Maui.IView)placement.View, 0);
            SetRowSpan((Microsoft.Maui.IView)placement.View, 1);
            SetColumnSpan((Microsoft.Maui.IView)placement.View, 1);
        }
    }

    private void RestoreLayout()
    {
        ColumnDefinitions.Clear();
        foreach (var width in _columnWidths)
            ColumnDefinitions.Add(new ColumnDefinition(width));

        RowDefinitions.Clear();
        foreach (var height in _rowHeights)
            RowDefinitions.Add(new RowDefinition(height));

        foreach (var placement in _childPlacements)
        {
            SetRow((Microsoft.Maui.IView)placement.View, placement.Row);
            SetColumn((Microsoft.Maui.IView)placement.View, placement.Column);
            SetRowSpan((Microsoft.Maui.IView)placement.View, placement.RowSpan);
            SetColumnSpan((Microsoft.Maui.IView)placement.View, placement.ColumnSpan);
        }
    }

    private sealed record ChildPlacement(View View, int Row, int Column, int RowSpan, int ColumnSpan);
}
