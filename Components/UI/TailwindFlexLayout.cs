using Microsoft.Maui.Layouts;

namespace EEE.Components.UI;

public enum TailwindJustify { Start, Center, End, SpaceBetween, SpaceAround, SpaceEvenly }
public enum TailwindItems { Start, Center, End, Stretch, Baseline }

/// <summary>FlexLayout with simple globally reusable alignment and gap properties.</summary>
public sealed class TailwindFlexLayout : FlexLayout
{
    public static readonly BindableProperty JustifyProperty = BindableProperty.Create(nameof(Justify), typeof(TailwindJustify), typeof(TailwindFlexLayout), TailwindJustify.Start, propertyChanged: OnLayoutPropertyChanged);
    public static readonly BindableProperty ItemsProperty = BindableProperty.Create(nameof(Items), typeof(TailwindItems), typeof(TailwindFlexLayout), TailwindItems.Stretch, propertyChanged: OnLayoutPropertyChanged);
    public static readonly BindableProperty GapProperty = BindableProperty.Create(nameof(Gap), typeof(double), typeof(TailwindFlexLayout), 0d, propertyChanged: OnLayoutPropertyChanged);
    private readonly Dictionary<Element, Thickness> _originalMargins = new();

    public TailwindJustify Justify { get => (TailwindJustify)GetValue(JustifyProperty); set => SetValue(JustifyProperty, value); }
    public TailwindItems Items { get => (TailwindItems)GetValue(ItemsProperty); set => SetValue(ItemsProperty, value); }
    public double Gap { get => (double)GetValue(GapProperty); set => SetValue(GapProperty, value); }

    protected override void OnChildAdded(Element child)
    {
        base.OnChildAdded(child);
        ApplyLayout();
    }

    protected override void OnChildRemoved(Element child, int oldLogicalIndex)
    {
        base.OnChildRemoved(child, oldLogicalIndex);
        _originalMargins.Remove(child);
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        ApplyLayout();
    }

    private static void OnLayoutPropertyChanged(BindableObject bindable, object oldValue, object newValue) =>
        ((TailwindFlexLayout)bindable).ApplyLayout();

    private void ApplyLayout()
    {
        JustifyContent = Justify switch
        {
            TailwindJustify.Center => FlexJustify.Center,
            TailwindJustify.End => FlexJustify.End,
            TailwindJustify.SpaceBetween => FlexJustify.SpaceBetween,
            TailwindJustify.SpaceAround => FlexJustify.SpaceAround,
            TailwindJustify.SpaceEvenly => FlexJustify.SpaceEvenly,
            _ => FlexJustify.Start
        };
        AlignItems = Items switch
        {
            TailwindItems.Center => FlexAlignItems.Center,
            TailwindItems.End => FlexAlignItems.End,
            TailwindItems.Baseline => FlexAlignItems.Start,
            TailwindItems.Stretch => FlexAlignItems.Stretch,
            _ => FlexAlignItems.Start
        };
        foreach (var child in Children.OfType<View>())
        {
            if (child is not Element element) continue;
            if (!_originalMargins.TryGetValue(element, out var margin))
            {
                margin = child.Margin;
                _originalMargins[element] = margin;
            }
            child.Margin = Gap > 0
                ? new Thickness(margin.Left + Gap / 2, margin.Top + Gap / 2, margin.Right + Gap / 2, margin.Bottom + Gap / 2)
                : margin;
        }
    }
}
