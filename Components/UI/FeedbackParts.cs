namespace EEE.Components.UI;

public enum AlertVariant { Default, Destructive }
public class Alert : ContentView
{
    public static readonly BindableProperty VariantProperty = BindableProperty.Create(nameof(Variant), typeof(AlertVariant), typeof(Alert), AlertVariant.Default);
    public Alert() => Padding = 16;
    public AlertVariant Variant { get => (AlertVariant)GetValue(VariantProperty); set => SetValue(VariantProperty, value); }
}
public class AlertTitle : CardTitle { }
public class AlertDescription : CardDescription { }
public class Progress : ContentView
{
    public static readonly BindableProperty ValueProperty = BindableProperty.Create(nameof(Value), typeof(double), typeof(Progress), 0d, propertyChanged: (b,o,n) => ((Progress)b)._bar.Progress = Math.Clamp((double)n / 100d, 0, 1));
    private readonly ProgressBar _bar = new();
    public Progress() => Content = _bar;
    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
}
public class Separator : BoxView { public Separator() { HeightRequest = 1; HorizontalOptions = LayoutOptions.Fill; Color = Color.FromArgb("#E5E7EB"); } }
public class Skeleton : SkeletonPlaceholder { }
public class Toast : ContentView
{
    public static readonly BindableProperty TitleProperty = BindableProperty.Create(nameof(Title), typeof(string), typeof(Toast), string.Empty, propertyChanged: OnChanged);
    public static readonly BindableProperty DescriptionProperty = BindableProperty.Create(nameof(Description), typeof(string), typeof(Toast), string.Empty, propertyChanged: OnChanged);
    private readonly Label _title = new() { FontAttributes = FontAttributes.Bold };
    private readonly Label _description = new();
    public Toast() { Padding = 14; Content = new VerticalStackLayout { Children = { _title, _description } }; }
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Description { get => (string)GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
    private static void OnChanged(BindableObject b, object o, object n) { var t=(Toast)b; t._title.Text=t.Title; t._description.Text=t.Description; }
}
public class ToastHost : VerticalStackLayout { public void Show(string title, string description = "") => Children.Add(new Toast { Title=title, Description=description }); public void Dismiss(Toast toast) => Children.Remove(toast); }
public class Sonner : ToastHost { }
public class Toaster : ToastHost { }
public class ThemeProvider : ContentView { }
