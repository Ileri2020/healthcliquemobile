using System.Collections;

namespace EEE.Components.UI;

public sealed class AutoPlayCarousel : CarouselView
{
    private IDispatcherTimer? _timer;
    private bool _isAdvancing;
    public static readonly BindableProperty ResponsiveItemWidthProperty =
        BindableProperty.Create(nameof(ResponsiveItemWidth), typeof(double), typeof(AutoPlayCarousel), 0d);

    public static readonly BindableProperty AutoPlayProperty =
        BindableProperty.Create(nameof(AutoPlay), typeof(bool), typeof(AutoPlayCarousel), true, propertyChanged: OnAutoPlayChanged);

    public static readonly BindableProperty AutoPlayIntervalSecondsProperty =
        BindableProperty.Create(nameof(AutoPlayIntervalSeconds), typeof(double), typeof(AutoPlayCarousel), 3.5d, propertyChanged: OnAutoPlayChanged);

    public static readonly BindableProperty AutoPlayReverseProperty =
        BindableProperty.Create(nameof(AutoPlayReverse), typeof(bool), typeof(AutoPlayCarousel), false);

    public AutoPlayCarousel()
    {
        // Avoid programmatic position changes while WinUI is updating deferred item sources.
        Loop = !OperatingSystem.IsWindows();
        SizeChanged += (_, _) => UpdateResponsiveItemWidth();
        Loaded += (_, _) => StartAutoPlay();
        Unloaded += (_, _) => StopAutoPlay();
    }

    public bool AutoPlay { get => (bool)GetValue(AutoPlayProperty); set => SetValue(AutoPlayProperty, value); }
    public double AutoPlayIntervalSeconds { get => (double)GetValue(AutoPlayIntervalSecondsProperty); set => SetValue(AutoPlayIntervalSecondsProperty, value); }
    public bool AutoPlayReverse { get => (bool)GetValue(AutoPlayReverseProperty); set => SetValue(AutoPlayReverseProperty, value); }
    /// <summary>Card width for responsive horizontal carousels: two cards on phones, more on wider windows.</summary>
    public double ResponsiveItemWidth { get => (double)GetValue(ResponsiveItemWidthProperty); private set => SetValue(ResponsiveItemWidthProperty, value); }

    private void UpdateResponsiveItemWidth()
    {
        if (Width <= 0)
            return;

        var visibleItems = TailwindScale.Columns(Width);
        var itemSpacing = ItemsLayout is LinearItemsLayout linear ? linear.ItemSpacing : TailwindScale.Space(2.5);
        var width = Math.Min(300, (Width - itemSpacing * (visibleItems - 1)) / visibleItems);
        if (width > 0 && Math.Abs(ResponsiveItemWidth - width) > 1)
            ResponsiveItemWidth = width;
    }

    private static void OnAutoPlayChanged(BindableObject bindable, object oldValue, object newValue)
    {
        var carousel = (AutoPlayCarousel)bindable;
        if (carousel.IsLoaded)
            carousel.StartAutoPlay();
    }

    private void StartAutoPlay()
    {
        StopAutoPlay();
        if (!AutoPlay || OperatingSystem.IsWindows())
            return;

        _timer = Dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(Math.Max(1, AutoPlayIntervalSeconds));
        _timer.Tick += OnAutoPlayTick;
        _timer.Start();
    }

    private async void OnAutoPlayTick(object? sender, EventArgs args)
    {
        var itemCount = ItemsSource switch
        {
            ICollection collection => collection.Count,
            IEnumerable enumerable => enumerable.Cast<object?>().Count(),
            _ => 0
        };
        if (_isAdvancing || itemCount < 2 || !IsLoaded || !AutoPlay)
            return;

        _isAdvancing = true;
        try
        {
            // CarouselView's native loop keeps a continuous circular track. ScrollTo ensures
            // timer-driven advances animate just like the website's autoplay carousels.
            var current = Math.Clamp(Position, 0, itemCount - 1);
            var next = AutoPlayReverse
                ? (current == 0 ? itemCount - 1 : current - 1)
                : (current == itemCount - 1 ? 0 : current + 1);
            ScrollTo(next, position: ScrollToPosition.Center, animate: true);
            await Task.Delay(80);
        }
        finally
        {
            _isAdvancing = false;
        }
    }

    private void StopAutoPlay()
    {
        _timer?.Stop();
        _timer = null;
    }
}
