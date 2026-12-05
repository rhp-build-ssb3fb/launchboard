using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace LaunchBoard;

public class ProbeWindow : Window
{
    public ProbeWindow()
    {
        Width = 520; Height = 220;
        Background = new SolidColorBrush(Color.Parse("#12161C"));
        Content = new StackPanel
        {
            Margin = new Thickness(24), Spacing = 14,
            Children =
            {
                new TextBlock { Text = "LaunchBoard probe", FontSize = 26, Foreground = Brushes.White },
                new TextBlock { Text = "مدرسة أحمد الكبير 1234 C:\\Program Files", FontSize = 20, Foreground = Brushes.LightGreen, FlowDirection = FlowDirection.RightToLeft },
                new Border { Height = 40, CornerRadius = new CornerRadius(10), Background = new SolidColorBrush(Color.Parse("#2D6CDF")) }
            }
        };
    }
}
