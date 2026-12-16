using System.Windows.Controls;

namespace NovaIsland.App.Views;

public partial class CompactView : UserControl
{
    public CompactView() => InitializeComponent();

    private static readonly Random Random = new();

    /// <summary>One step of the activity bars; called a few times a second only while media plays.</summary>
    public void StepEqualizer()
    {
        foreach (var bar in Equalizer.Children.OfType<System.Windows.Shapes.Rectangle>())
        {
            bar.Height = 4 + (Random.NextDouble() * 12);
        }
    }
}
