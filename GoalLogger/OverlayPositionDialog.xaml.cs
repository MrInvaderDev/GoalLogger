using System.Windows;

namespace GoalLogger
{
    public partial class OverlayPositionDialog : Window
    {
        public int SelectedPosition { get; private set; } = 1; // default TopRight
        public bool DontAsk { get; private set; } = false;

        public OverlayPositionDialog()
        {
            InitializeComponent();
        }

        private void TopLeftBtn_Click(object sender, RoutedEventArgs e)
        {
            SelectedPosition = 0;
            DontAsk = DontAskCheck.IsChecked == true;
            this.DialogResult = true;
            this.Close();
        }

        private void TopRightBtn_Click(object sender, RoutedEventArgs e)
        {
            SelectedPosition = 1;
            DontAsk = DontAskCheck.IsChecked == true;
            this.DialogResult = true;
            this.Close();
        }

        private void BottomLeftBtn_Click(object sender, RoutedEventArgs e)
        {
            SelectedPosition = 2;
            DontAsk = DontAskCheck.IsChecked == true;
            this.DialogResult = true;
            this.Close();
        }

        private void BottomRightBtn_Click(object sender, RoutedEventArgs e)
        {
            SelectedPosition = 3;
            DontAsk = DontAskCheck.IsChecked == true;
            this.DialogResult = true;
            this.Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
            this.Close();
        }
    }
}
