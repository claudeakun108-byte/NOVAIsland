using System.Windows;
using System.Windows.Controls;
using NovaIsland.Core.Island;
using NovaIsland.Core.Theming;

namespace NovaIsland.App.Views;

public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
        // Picking a scene also makes it the background.
        foreach (var preset in ThemeBuilder.Presets)
        {
            if (FindName("Preset" + preset.Name) is RadioButton tile)
            {
                tile.Click += (_, _) =>
                {
                    if (DataContext is IslandViewModel viewModel)
                    {
                        viewModel.Settings.Source = BackgroundSource.Preset;
                    }
                };
            }
        }
    }
}
