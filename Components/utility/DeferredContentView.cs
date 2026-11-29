namespace EEE.Components.Utility;

public abstract class DeferredContentView : ContentView
{
    public static readonly BindableProperty IsLoadEnabledProperty =
        BindableProperty.Create(
            nameof(IsLoadEnabled),
            typeof(bool),
            typeof(DeferredContentView),
            true,
            propertyChanged: OnIsLoadEnabledChanged);

    public bool IsLoadEnabled
    {
        get => (bool)GetValue(IsLoadEnabledProperty);
        set => SetValue(IsLoadEnabledProperty, value);
    }

    protected virtual void OnLoadEnabled()
    {
    }

    private static void OnIsLoadEnabledChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (newValue is true && bindable is DeferredContentView view && view.IsLoaded)
            view.OnLoadEnabled();
    }
}
