using System.Windows;
using System.Windows.Controls.Primitives;

namespace AccountCataloger.Client.Controls
{
    public class ToggleSwitchControl : ToggleButton
    {
        static ToggleSwitchControl()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(ToggleSwitchControl),
                new FrameworkPropertyMetadata(typeof(ToggleSwitchControl)));
        }

        public string LabelText
        {
            get => (string)GetValue(LabelTextProperty);
            set => SetValue(LabelTextProperty, value);
        }

        public static readonly DependencyProperty LabelTextProperty =
            DependencyProperty.Register(nameof(LabelText), typeof(string), typeof(ToggleSwitchControl), new PropertyMetadata(string.Empty));
    }
}
