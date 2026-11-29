using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Windows.Input;

namespace EEE.Components.Utility;

public partial class Nav : ContentView
{
    public static readonly BindableProperty ItemsProperty =
        BindableProperty.Create(nameof(Items), typeof(ObservableCollection<UtilityNavigationItem>), typeof(Nav),
            propertyChanged: (bindable, oldValue, newValue) =>
            {
                if (bindable is Nav nav)
                {
                    if (oldValue is ObservableCollection<UtilityNavigationItem> oldItems)
                        oldItems.CollectionChanged -= nav.OnItemsCollectionChanged;
                    if (newValue is ObservableCollection<UtilityNavigationItem> newItems)
                        newItems.CollectionChanged += nav.OnItemsCollectionChanged;
                    nav.UpdateActiveStates();
                }
            });

    public static readonly BindableProperty CurrentPathProperty =
        BindableProperty.Create(nameof(CurrentPath), typeof(string), typeof(Nav), string.Empty,
            propertyChanged: (bindable, oldValue, newValue) =>
            {
                if (bindable is Nav nav)
                    nav.UpdateActiveStates();
            });

    public Nav()
    {
        InitializeComponent();
        Items = [];
        NavigateCommand = new Command<UtilityNavigationItem>(async item => await NavigateAsync(item));
    }

    private void OnItemsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => UpdateActiveStates();

    public void UpdateActiveStates()
    {
        if (Items is null)
            return;

        foreach (var item in Items)
        {
            item.IsActive = NavigationUtility.IsActiveRoute(CurrentPath, item.Route);
        }
    }

    public ObservableCollection<UtilityNavigationItem> Items { get => (ObservableCollection<UtilityNavigationItem>)GetValue(ItemsProperty); set => SetValue(ItemsProperty, value); }
    public string CurrentPath { get => (string)GetValue(CurrentPathProperty); set => SetValue(CurrentPathProperty, value); }
    public ICommand NavigateCommand { get; }
    public event Action<object?, Exception>? NavigationFailed;

    private async Task NavigateAsync(UtilityNavigationItem? item)
    {
        if (item is null)
            return;

        try
        {
            await NavigationUtility.NavigateAsync(item);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
        {
            NavigationFailed?.Invoke(this, exception);
        }
    }
}
