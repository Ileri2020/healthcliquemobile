using System.Collections.ObjectModel;
using System.Windows.Input;
using EEE.Components.UI;

namespace EEE.Components.Utility;

public partial class ConcernGrid : ContentView
{
    public static readonly BindableProperty CardWidthProperty = BindableProperty.Create(nameof(CardWidth), typeof(double), typeof(ConcernGrid), 180d);

    public ConcernGrid()
    {
        Concerns =
        [
            new() { Name = "Pain Relief", Category = "Pain Relief", IconText = "+" },
            new() { Name = "Cough, Cold & Flu", Category = "Cough, Cold & Flu", IconText = "✚" },
            new() { Name = "Mother & Kids", Category = "Baby & Child Health", IconText = "♡" },
            new() { Name = "Gut Health", Category = "Gut Health", IconText = "↗" },
            new() { Name = "Vitamins", Category = "Vitamins", IconText = "✿" },
            new() { Name = "His Health", Category = "His Health", IconText = "◉" },
            new() { Name = "Her Health", Category = "Her Health", IconText = "◎" },
            new() { Name = "Mental Wellness", Category = "Stress & Sleep", IconText = "〰" }
        ];
        InitializeComponent();
        SelectCommand = new Command<CommerceConcern>(SelectConcern);
    }

    public double CardWidth { get => (double)GetValue(CardWidthProperty); private set => SetValue(CardWidthProperty, value); }
    public ObservableCollection<CommerceConcern> Concerns { get; }
    public ICommand SelectCommand { get; }
    public event Action<object?, CommerceConcern>? ConcernSelected;

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0)
            return;

        var columns = width >= TailwindScale.BreakpointLg ? 8 : width >= TailwindScale.BreakpointSm ? 4 : 2;
        var availableWidth = Math.Max(0, width - 32);
        var cardWidth = (availableWidth - columns * 12) / columns;
        if (Math.Abs(CardWidth - cardWidth) > 1)
            CardWidth = cardWidth;
    }

    private void SelectConcern(CommerceConcern? concern)
    {
        if (concern is not null)
            ConcernSelected?.Invoke(this, concern);
    }
}
