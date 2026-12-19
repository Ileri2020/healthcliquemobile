namespace EEE.Components.UI;

/// <summary>Auto-flowing native grid with Tailwind-like responsive column counts and gaps.</summary>
public sealed class TailwindGrid : Grid
{
    public static readonly BindableProperty ColumnsProperty = BindableProperty.Create(nameof(Columns), typeof(int), typeof(TailwindGrid), 1, propertyChanged: OnConfigurationChanged);
    public static readonly BindableProperty SmallColumnsProperty = BindableProperty.Create(nameof(SmallColumns), typeof(int), typeof(TailwindGrid), 0, propertyChanged: OnConfigurationChanged);
    public static readonly BindableProperty MediumColumnsProperty = BindableProperty.Create(nameof(MediumColumns), typeof(int), typeof(TailwindGrid), 0, propertyChanged: OnConfigurationChanged);
    public static readonly BindableProperty LargeColumnsProperty = BindableProperty.Create(nameof(LargeColumns), typeof(int), typeof(TailwindGrid), 0, propertyChanged: OnConfigurationChanged);
    public static readonly BindableProperty ExtraLargeColumnsProperty = BindableProperty.Create(nameof(ExtraLargeColumns), typeof(int), typeof(TailwindGrid), 0, propertyChanged: OnConfigurationChanged);
    public static readonly BindableProperty TwoXlColumnsProperty = BindableProperty.Create(nameof(TwoXlColumns), typeof(int), typeof(TailwindGrid), 0, propertyChanged: OnConfigurationChanged);
    public static readonly BindableProperty GapProperty = BindableProperty.Create(nameof(Gap), typeof(double), typeof(TailwindGrid), -1d, propertyChanged: OnConfigurationChanged);
    public static readonly BindableProperty RowGapProperty = BindableProperty.Create(nameof(RowGap), typeof(double), typeof(TailwindGrid), -1d, propertyChanged: OnConfigurationChanged);

    private int _activeColumns;
    private bool _layoutReady;
    private bool _reflowQueued;

    public int Columns { get => (int)GetValue(ColumnsProperty); set => SetValue(ColumnsProperty, value); }
    public int SmallColumns { get => (int)GetValue(SmallColumnsProperty); set => SetValue(SmallColumnsProperty, value); }
    public int MediumColumns { get => (int)GetValue(MediumColumnsProperty); set => SetValue(MediumColumnsProperty, value); }
    public int LargeColumns { get => (int)GetValue(LargeColumnsProperty); set => SetValue(LargeColumnsProperty, value); }
    public int ExtraLargeColumns { get => (int)GetValue(ExtraLargeColumnsProperty); set => SetValue(ExtraLargeColumnsProperty, value); }
    public int TwoXlColumns { get => (int)GetValue(TwoXlColumnsProperty); set => SetValue(TwoXlColumnsProperty, value); }
    public double Gap { get => (double)GetValue(GapProperty); set => SetValue(GapProperty, value); }
    public double RowGap { get => (double)GetValue(RowGapProperty); set => SetValue(RowGapProperty, value); }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0) return;
        Reflow(ColumnsForWidth(width));
    }

    protected override void OnChildAdded(Element child)
    {
        base.OnChildAdded(child);
        _layoutReady = false;
        QueueReflow();
    }

    private static void OnConfigurationChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is TailwindGrid grid)
        {
            grid._layoutReady = false;
            grid.QueueReflow();
        }
    }

    private void QueueReflow()
    {
        if (_reflowQueued || !IsLoaded) return;
        _reflowQueued = true;
        Dispatcher.Dispatch(() =>
        {
            _reflowQueued = false;
            if (Width > 0) Reflow(ColumnsForWidth(Width));
        });
    }

    private int ColumnsForWidth(double width) => width >= TailwindScale.Breakpoint2Xl
        ? Fallback(TwoXlColumns, ExtraLargeColumns, LargeColumns, MediumColumns, SmallColumns, Columns)
        : width >= TailwindScale.BreakpointXl
        ? Fallback(ExtraLargeColumns, LargeColumns, MediumColumns, SmallColumns, Columns)
        : width >= TailwindScale.BreakpointLg ? Fallback(LargeColumns, MediumColumns, SmallColumns, Columns)
        : width >= TailwindScale.BreakpointMd ? Fallback(MediumColumns, SmallColumns, Columns)
        : width >= TailwindScale.BreakpointSm ? Fallback(SmallColumns, Columns)
        : Math.Max(1, Columns);

    private static int Fallback(params int[] options) => options.FirstOrDefault(value => value > 0, 1);

    private void Reflow(int columns)
    {
        if (_layoutReady && columns == _activeColumns) return;
        _layoutReady = true;
        _activeColumns = columns;
        var items = Children.OfType<View>().ToArray();
        ColumnDefinitions.Clear();
        for (var index = 0; index < columns; index++)
            ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        RowDefinitions.Clear();
        for (var row = 0; row < (int)Math.Ceiling(items.Length / (double)columns); row++)
            RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        for (var index = 0; index < items.Length; index++)
        {
            SetRow((Microsoft.Maui.IView)items[index], index / columns);
            SetColumn((Microsoft.Maui.IView)items[index], index % columns);
        }
        if (Gap >= 0) ColumnSpacing = Gap;
        if (RowGap >= 0) RowSpacing = RowGap;
        else if (Gap >= 0) RowSpacing = Gap;
    }
}
