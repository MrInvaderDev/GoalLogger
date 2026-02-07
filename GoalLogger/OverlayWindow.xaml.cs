using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using SF = System.Windows.Forms;

namespace GoalLogger
{
    public partial class OverlayWindow : Window
    {
        public OverlayWindow()
        {
            InitializeComponent();
            this.Loaded += OverlayWindow_Loaded;
        }

        private void OverlayWindow_Loaded(object? sender, RoutedEventArgs e)
        {
            try
            {
                // Hide any ScrollViewer scrollbars in the visual tree
                foreach (var sv in FindVisualChildren<System.Windows.Controls.ScrollViewer>(this))
                {
                    try
                    {
                        sv.VerticalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Hidden;
                        sv.HorizontalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Hidden;
                    }
                    catch { }
                    // Make the overlay window click-through / non-focusable at the OS level
                    try
                    {
                        var helper = new System.Windows.Interop.WindowInteropHelper(this);
                        var hwnd = helper.Handle;
                        if (hwnd != IntPtr.Zero)
                        {
                            const int GWL_EXSTYLE = -20;
                            const uint WS_EX_TRANSPARENT = 0x20;
                            const uint WS_EX_NOACTIVATE = 0x08000000;

                            if (IntPtr.Size == 8)
                            {
                                var style = (ulong)GetWindowLongPtr64(hwnd, GWL_EXSTYLE).ToInt64();
                                style |= WS_EX_TRANSPARENT | WS_EX_NOACTIVATE;
                                SetWindowLongPtr64(hwnd, GWL_EXSTYLE, (IntPtr)style);
                            }
                            else
                            {
                                var style = (uint)GetWindowLong32(hwnd, GWL_EXSTYLE);
                                style |= WS_EX_TRANSPARENT | WS_EX_NOACTIVATE;
                                SetWindowLong32(hwnd, GWL_EXSTYLE, (int)style);
                            }
                        }
                    }
                    catch { }
                }

                // Disable TreeView internal scrollbars
                try
                {
                    System.Windows.Controls.ScrollViewer.SetVerticalScrollBarVisibility(OverlayTreeView, System.Windows.Controls.ScrollBarVisibility.Hidden);
                    System.Windows.Controls.ScrollViewer.SetHorizontalScrollBarVisibility(OverlayTreeView, System.Windows.Controls.ScrollBarVisibility.Hidden);
                }
                catch { }

                // Collapse any ScrollBar controls explicitly
                foreach (var sb in FindVisualChildren<System.Windows.Controls.Primitives.ScrollBar>(this))
                {
                    try { sb.Visibility = Visibility.Collapsed; } catch { }
                }

                // Remove the close button if present (match by glyph)
                foreach (var btn in FindVisualChildren<System.Windows.Controls.Button>(this))
                {
                    try
                    {
                        var tb = FindVisualChild<System.Windows.Controls.TextBlock>(btn);
                        if (tb != null && tb.Text != null && tb.Text.Contains("\uE8BB"))
                        {
                            btn.Visibility = Visibility.Collapsed;
                        }
                    }
                    catch { }
                }
            }
            catch { }
        }

        public void SetItemsSource(object itemsSource)
        {
            OverlayTreeView.ItemsSource = itemsSource as System.Collections.IEnumerable;
        }

        public void SetScrollOffset(double offset)
        {
            try
            {
                // Try to find a ScrollViewer inside this window (visual tree) and scroll it
                var sv = FindVisualChild<System.Windows.Controls.ScrollViewer>(this);
                if (sv != null)
                {
                    sv.ScrollToVerticalOffset(offset);
                }
            }
            catch { }
        }

        private static T FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null) return null;
            int count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
                if (child is T t) return t;
                var result = FindVisualChild<T>(child);
                if (result != null) return result;
            }
            return null;
        }

        private static System.Collections.Generic.IEnumerable<T> FindVisualChildren<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null) yield break;
            int count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
                if (child is T t) yield return t;
                foreach (var descendant in FindVisualChildren<T>(child))
                    yield return descendant;
            }
        }

        private void Overlay_Expander_PreviewMouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            // Prevent ToggleButton from showing focus; toggle IsChecked manually
            if (sender is ToggleButton tb && tb.DataContext is GoalCategory)
            {
                tb.IsChecked = !tb.IsChecked;
                e.Handled = true;
            }
        }

        private void OverlayGoalsTreeView_PreviewMouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            // Allow clicking empty space in overlay TreeView to clear selection
            var original = e.OriginalSource as System.Windows.DependencyObject;
            while (original != null && !(original is System.Windows.Controls.TreeViewItem) && !(original is System.Windows.Controls.TreeView))
            {
                original = System.Windows.Media.VisualTreeHelper.GetParent(original);
            }

            if (!(original is System.Windows.Controls.TreeViewItem))
            {
                // clear selection
                var selected = OverlayTreeView.SelectedItem;
                if (selected != null)
                {
                    try
                    {
                        var tvi = OverlayTreeView.ItemContainerGenerator.ContainerFromItem(selected) as System.Windows.Controls.TreeViewItem;
                        if (tvi != null) tvi.IsSelected = false;
                    }
                    catch { }
                }
            }
        }

        private void Overlay_Goal_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.CheckBox cb && cb.DataContext is Goal g)
            {
                var mw = System.Windows.Application.Current.MainWindow as MainWindow;
                mw?.ToggleGoalCompleted(g, true);
            }
        }

        private void Overlay_Goal_Unchecked(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.CheckBox cb && cb.DataContext is Goal g)
            {
                var mw = System.Windows.Application.Current.MainWindow as MainWindow;
                mw?.ToggleGoalCompleted(g, false);
            }
        }

        private void CloseOverlay_Click(object sender, RoutedEventArgs e)
        {
            this.Visibility = Visibility.Collapsed;
        }

        [DllImport("user32.dll", EntryPoint = "GetWindowLong", SetLastError = true)]
        private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLong", SetLastError = true)]
        private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr", SetLastError = true)]
        private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr", SetLastError = true)]
        private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
    }
}
