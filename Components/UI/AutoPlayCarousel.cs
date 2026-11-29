using System.Collections;

namespace EEE.Components.UI;

public sealed class AutoPlayCarousel : CarouselView
{
    private IDispatcherTimer? _timer;

    public static readonly BindableProperty AutoPlayProperty =
        BindableProperty.Create(nameof(AutoPlay), typeof(bool), typeof(AutoPlayCarousel), true, propertyChanged: OnAutoPlayChanged);

    public static readonly BindableProperty AutoPlayIntervalSecondsProperty =
        BindableProperty.Create(nameof(AutoPlayIntervalSeconds), typeof(double), typeof(AutoPlayCarousel), 3.5d, propertyChanged: OnAutoPlayChanged);

    public static readonly BindableProperty AutoPlayReverseProperty =
        BindableProperty.Create(nameof(AutoPlayReverse), typeof(bool), typeof(AutoPlayCarousel), false);

    public AutoPlayCarousel()
    {
        Loop = true;
        Loaded += (_, _) => StartAutoPlay();
        Unloaded += (_, _) => StopAutoPlay();
    }

    public bool AutoPlay { get => (bool)GetValue(AutoPlayProperty); set => SetValue(AutoPlayProperty, value); }
    public double AutoPlayIntervalSeconds { get => (double)GetValue(AutoPlayIntervalSecondsProperty); set => SetValue(AutoPlayIntervalSecondsProperty, value); }
    public bool AutoPlayReverse { get => (bool)GetValue(AutoPlayReverseProperty); set => SetValue(AutoPlayReverseProperty, value); }

    private static void OnAutoPlayChanged(BindableObject bindable, object oldValue, object newValue)
    {
        var carousel = (AutoPlayCarousel)bindable;
        if (carousel.IsLoaded)
            carousel.StartAutoPlay();
    }

    private void StartAutoPlay()
    {
        StopAutoPlay();
        if (!AutoPlay)
            return;

        _timer = Dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(Math.Max(1, AutoPlayIntervalSeconds));
        _timer.Tick += (_, _) =>
        {
            if (ItemsSource is not ICollection { Count: > 1 } items)
                return;

            Position = AutoPlayReverse
                ? (Position <= 0 ? items.Count - 1 : Position - 1)
                : (Position >= items.Count - 1 ? 0 : Position + 1);
        };
        _timer.Start();
    }

    private void StopAutoPlay()
    {
        _timer?.Stop();
        _timer = null;
    }
}
