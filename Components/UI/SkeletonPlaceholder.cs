namespace EEE.Components.UI;

/// <summary>Reusable pulsing native placeholder. Set its size and corner radius at the call site.</summary>
public class SkeletonPlaceholder : BoxView
{
    public static readonly BindableProperty IsActiveProperty = BindableProperty.Create(
        nameof(IsActive), typeof(bool), typeof(SkeletonPlaceholder), true, propertyChanged: OnActiveChanged);

    private CancellationTokenSource? _animation;
    public bool IsActive { get => (bool)GetValue(IsActiveProperty); set => SetValue(IsActiveProperty, value); }

    public SkeletonPlaceholder()
    {
        var resourceKey = Application.Current?.RequestedTheme == AppTheme.Dark ? "ThemeMutedDark" : "ThemeMutedLight";
        Color = Application.Current?.Resources.TryGetValue(resourceKey, out var value) == true && value is Color themeColor
            ? themeColor
            : Color.FromArgb("#E7EDF4");
        CornerRadius = 10;
        Loaded += (_, _) => Start();
        Unloaded += (_, _) => Stop();
    }

    private static void OnActiveChanged(BindableObject bindable, object oldValue, object newValue)
    {
        var skeleton = (SkeletonPlaceholder)bindable;
        if ((bool)newValue) skeleton.Start(); else skeleton.Stop();
    }

    private void Start()
    {
        Stop();
        if (!IsActive || !IsLoaded) return;
        _animation = new CancellationTokenSource();
        _ = AnimateAsync(_animation.Token);
    }

    private void Stop()
    {
        _animation?.Cancel();
        _animation?.Dispose();
        _animation = null;
        this.AbortAnimation("FadeTo");
    }

    private async Task AnimateAsync(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested && IsLoaded)
            {
                await this.FadeToAsync(0.42, 650, Easing.SinInOut);
                await this.FadeToAsync(1, 650, Easing.SinInOut);
            }
        }
        catch (OperationCanceledException) { }
    }
}
