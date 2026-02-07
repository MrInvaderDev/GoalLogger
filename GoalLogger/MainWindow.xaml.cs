using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.IO;
using System.Text.Json;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using System.Linq;
using System.Windows.Interop;
using System.Windows.Interop;
using SF = System.Windows.Forms;
using System.Windows.Media.Animation;

namespace GoalLogger
{
    public partial class MainWindow : Window, INotifyPropertyChanged
    {
        // Overlay window instance
        private OverlayWindow _overlayWindow;
        private ScrollViewer _goalsScrollViewer;

        // HwndSource for global hotkey handling
        private HwndSource _hwndSource;
        private const int HOTKEY_ID = 0x9000;
        private const uint MOD_CONTROL = 0x0002;
        private const uint VK_H = 0x48; // 'H'
        private const int WM_HOTKEY = 0x0312;
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        private System.Windows.Threading.DispatcherTimer _cleanupTimer;
        private ObservableCollection<UserProfile> _profiles;
        private UserProfile _currentProfile;

        private string _filePath;
        // Global hotkey support
        // Hotkey and window positioning features removed per request
        private string _settingsPath;

        // No external hotkey registration calls

        // AppSettings moved to HotkeySettings.cs; use AppSettingsStore to hold loaded settings
        private AppSettings AppSettingsStore = new AppSettings();

        // (HotkeySettings is defined in HotkeySettings.cs)

        // Hotkey and positioning functionality removed.

        public ObservableCollection<UserProfile> Profiles
        {
            get => _profiles;
            set { _profiles = value; OnPropertyChanged(nameof(Profiles)); }
        }

        // Provide AppSettings to other windows if needed (hotkeys removed but keep accessor)
        public AppSettings GetAppSettings() => AppSettingsStore;

        public UserProfile CurrentProfile
        {
            get => _currentProfile;
            set
            {
                _currentProfile = value;
                OnPropertyChanged(nameof(CurrentProfile));
                // Reset category selector when profile changes
                try
                {
                    ClearSelectedCategoryInternal();
                }
                catch { }
                // Update overlay when profile changes
                try
                {
                    if (_overlayWindow != null)
                    {
                        _overlayWindow.SetItemsSource(_currentProfile?.Categories);
                        // reset overlay scroll to top for new profile
                        _overlayWindow.SetScrollOffset(0);
                    }
                }
                catch { }
            }
        }

        // The currently-selected category for quick-add (set via double-click)
        private GoalCategory _selectedCategoryForAdd = null;

        private void ClearSelectedCategoryInternal()
        {
            if (_selectedCategoryForAdd != null)
            {
                _selectedCategoryForAdd.IsSelectedForAdd = false;
                _selectedCategoryForAdd = null;
            }
            // Also clear any selection in the TreeView so highlight goes away
            try
            {
                if (GoalsTreeView != null)
                {
                    var selected = GoalsTreeView.SelectedItem;
                    if (selected != null)
                    {
                        var tvi = GoalsTreeView.ItemContainerGenerator.ContainerFromItem(selected) as System.Windows.Controls.TreeViewItem;
                        if (tvi != null) tvi.IsSelected = false;
                    }
                }
            }
            catch { }
        }

        // Handle double-clicks on the TreeView to toggle quick-add selection without expanding/collapsing
        private void GoalsTreeView_PreviewMouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            // Find the TreeViewItem under the mouse
            var original = e.OriginalSource as DependencyObject;
            while (original != null && !(original is System.Windows.Controls.TreeViewItem) && !(original is System.Windows.Controls.TreeView))
            {
                original = VisualTreeHelper.GetParent(original);
            }

            if (original is System.Windows.Controls.TreeViewItem tvi && tvi.DataContext is GoalCategory cat)
            {
                // Toggle selection without allowing TreeView to expand/collapse
                if (_selectedCategoryForAdd == cat)
                {
                    cat.IsSelectedForAdd = false;
                    _selectedCategoryForAdd = null;
                }
                else
                {
                    ClearSelectedCategoryInternal();
                    _selectedCategoryForAdd = cat;
                    cat.IsSelectedForAdd = true;
                }
                NewGoalInput?.Focus();

                // Prevent TreeView default handling (expand/collapse)
                e.Handled = true;
            }
        }

        // Prevent the ToggleButton showing focus highlight when clicked
        private void Expander_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // Prevent focus visual by marking handled and toggling IsChecked manually
            if (sender is ToggleButton tb && tb.DataContext is GoalCategory)
            {
                // toggle checked state (which binds to IsExpanded)
                tb.IsChecked = !tb.IsChecked;
                e.Handled = true;
            }
        }

        public MainWindow()
        {
            InitializeComponent();
            // No class handlers required; TreeView PreviewMouseDoubleClick is wired in XAML to handle category double-clicks
            // Determine profiles.json path inside user's Documents\GoalLogger
            var documents = System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments);
            var folder = System.IO.Path.Combine(documents, "GoalLogger");
            _filePath = System.IO.Path.Combine(folder, "profiles.json");
            _settingsPath = System.IO.Path.Combine(folder, "settings.json");

            // Load settings first so position and hotkeys are available during Window_Loaded
            LoadSettings();

            LoadData();
            DataContext = this;

            // Prompt for profile if none exist on startup
            if (Profiles.Count == 0)
            {
                CreateNewProfile();
            }
            else
            {
                // Ensure a current profile is selected after loading existing data
                if (CurrentProfile == null && Profiles.Count > 0)
                {
                    CurrentProfile = Profiles.First();
                }
            }

            // Hotkey and positioning features removed; no global event handlers registered
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            // Register Ctrl+H as a hotkey
            var helper = new WindowInteropHelper(this);
            _hwndSource = HwndSource.FromHwnd(helper.Handle);
            _hwndSource.AddHook(HwndHook);
            RegisterHotKey(helper.Handle, HOTKEY_ID, MOD_CONTROL, VK_H);
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            try
            {
                if (_hwndSource != null)
                {
                    var helper = new WindowInteropHelper(this);
                    UnregisterHotKey(helper.Handle, HOTKEY_ID);
                    _hwndSource.RemoveHook(HwndHook);
                    _hwndSource = null;
                }
            }
            catch { }
        }

        private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY && (int)wParam == HOTKEY_ID)
            {
                // Toggle overlay visibility
                Dispatcher.Invoke(() => ToggleOverlayVisibility());
                handled = true;
            }
            return IntPtr.Zero;
        }

        private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                DragMove();
            }
        }

        private void CloseWindow_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        // Public wrapper so other windows (overlay) can request a save
        public void SaveAllData()
        {
            RefreshAllCountdowns();
            SaveData();
        }

        private void ToggleOverlayPin_Click(object sender, RoutedEventArgs e)
        {
            ToggleOverlayVisibility();
        }

        private void ToggleOverlayVisibility()
        {
            // If overlay exists and is visible -> hide it
            if (_overlayWindow != null && _overlayWindow.Visibility == Visibility.Visible)
            {
                _overlayWindow.Visibility = Visibility.Collapsed;
                return;
            }

            // We're going to show the overlay. If user hasn't chosen "Don't ask again", prompt each time.
            if (!AppSettingsStore.OverlayDontAsk)
            {
                var dlg = new OverlayPositionDialog { Owner = this };
                dlg.Resources = this.Resources; // theme
                var res = dlg.ShowDialog();
                if (res == true)
                {
                    AppSettingsStore.OverlayPosition = dlg.SelectedPosition;
                    AppSettingsStore.OverlayDontAsk = dlg.DontAsk;
                    SaveSettings();
                }
            }

            // Create overlay if needed
            if (_overlayWindow == null)
            {
                _overlayWindow = new OverlayWindow();
                _overlayWindow.Resources = this.Resources;
                _overlayWindow.Owner = this;
            }

            // refresh content and size
            if (CurrentProfile != null) _overlayWindow.SetItemsSource(CurrentProfile.Categories);
            _overlayWindow.WindowStartupLocation = WindowStartupLocation.Manual;
            _overlayWindow.Width = 420;
            _overlayWindow.Height = 420;

            // Anchor to primary monitor working area
            var screen = SF.Screen.PrimaryScreen;
            var monitorBounds = screen.WorkingArea;
            switch (AppSettingsStore.OverlayPosition)
            {
                case 0:
                    _overlayWindow.Left = monitorBounds.Left + 20;
                    _overlayWindow.Top = monitorBounds.Top + 20;
                    break;
                case 1:
                    _overlayWindow.Left = monitorBounds.Right - _overlayWindow.Width - 20;
                    _overlayWindow.Top = monitorBounds.Top + 20;
                    break;
                case 2:
                    _overlayWindow.Left = monitorBounds.Left + 20;
                    _overlayWindow.Top = monitorBounds.Bottom - _overlayWindow.Height - 20;
                    break;
                case 3:
                    _overlayWindow.Left = monitorBounds.Right - _overlayWindow.Width - 20;
                    _overlayWindow.Top = monitorBounds.Bottom - _overlayWindow.Height - 20;
                    break;
                default:
                    _overlayWindow.Left = monitorBounds.Right - _overlayWindow.Width - 20;
                    _overlayWindow.Top = monitorBounds.Top + 20;
                    break;
            }

            // Show overlay and sync scroll
            _overlayWindow.Visibility = Visibility.Visible;
            try
            {
                var sv = FindVisualChild<System.Windows.Controls.ScrollViewer>(_overlayWindow);
                if (sv != null)
                {
                    sv.VerticalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Hidden;
                    if (_goalsScrollViewer != null) sv.ScrollToVerticalOffset(_goalsScrollViewer.VerticalOffset);
                }
                else if (_goalsScrollViewer != null)
                {
                    _overlayWindow.SetScrollOffset(_goalsScrollViewer.VerticalOffset);
                }
            }
            catch { }
        }

        // Allow overlay to toggle completed state and ensure CompletedAt is set/cleared consistently
        public void ToggleGoalCompleted(Goal goal, bool isCompleted)
        {
            if (goal == null) return;
            if (isCompleted)
            {
                if (!goal.CompletedAt.HasValue) goal.CompletedAt = DateTime.UtcNow;
            }
            else
            {
                goal.CompletedAt = null;
            }
            goal.IsCompleted = isCompleted;
            SaveData();
        }

        // Renamed to match XAML Click="CreateNewProfile_Click"
        private void CreateNewProfile_Click(object sender, RoutedEventArgs e)
        {
            // Prefer the inline textbox value when present
            var inline = NewProfileInput?.Text;
            CreateNewProfile(inline);
        }

        private void DeleteProfile_Click(object sender, RoutedEventArgs e)
        {
            DeleteProfile();
        }

        private void AddCategory_Click(object sender, RoutedEventArgs e)
        {
            if (CurrentProfile == null) return;
            var name = NewCategoryInput?.Text;
            if (string.IsNullOrWhiteSpace(name)) return;

            // Prevent duplicate category names
            if (CurrentProfile.Categories.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                System.Windows.MessageBox.Show("A category with that name already exists.", "Duplicate Category", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var cat = new GoalCategory { Name = name };
            CurrentProfile.Categories.Add(cat);
            NewCategoryInput.Clear();
            SaveData();
        }

        private void DeleteCategory_Click(object sender, RoutedEventArgs e)
        {
            if (CurrentProfile == null) return;
            var name = NewCategoryInput?.Text;
            // If user provided a name, try to delete that; otherwise delete selected category if any
            GoalCategory toRemove = null;
            if (!string.IsNullOrWhiteSpace(name))
            {
                toRemove = CurrentProfile.Categories.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                // Try to use selected item from treeview
                if (GoalsTreeView.SelectedItem is GoalCategory selCat) toRemove = selCat;
            }

            if (toRemove == null)
            {
                System.Windows.MessageBox.Show("No matching category selected or named.", "Delete Category", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var result = System.Windows.MessageBox.Show($"Are you sure you want to delete the '{toRemove.Name}' category?", "Confirm Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result == MessageBoxResult.Yes)
            {
                CurrentProfile.Categories.Remove(toRemove);
                SaveData();
            }
        }

        private void CreateNewProfile(string inlineName = null)
        {
            // If an inline name was provided use it, otherwise fall back to the old InputBox
            string name = inlineName;
            if (string.IsNullOrWhiteSpace(name))
            {
                // Requires reference to Microsoft.VisualBasic assembly
                name = Microsoft.VisualBasic.Interaction.InputBox("Enter Profile Name:", "New Profile", "New Profile");
            }

            if (!string.IsNullOrWhiteSpace(name))
            {
                var newProfile = new UserProfile { Name = name };
                Profiles.Add(newProfile);
                CurrentProfile = newProfile;
                SaveData();

                // Clear the inline input and move focus back to the profile toggle
                if (NewProfileInput != null)
                {
                    NewProfileInput.Clear();
                    // Do not auto-focus anything after creating a profile to avoid stealing focus on launch
                }
            }
        }

        // Click handler for profile items in the popup list
        private void ProfileItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.DataContext is UserProfile profile)
            {
                CurrentProfile = profile;
                // No popup in the new UI; nothing else to do
                // No-op edit to keep patch grouping consistent
            }
        }

        private void DeleteProfile()
        {
            if (CurrentProfile != null)
            {
                // Capture the user's click result
                MessageBoxResult result = System.Windows.MessageBox.Show(
                    $"Are you sure you want to delete the '{CurrentProfile.Name}' profile?",
                    "Confirm Delete",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (result == MessageBoxResult.Yes)
                {
                    // Remove the current profile
                    var removed = CurrentProfile;
                    if (Profiles != null && Profiles.Contains(removed))
                    {
                        Profiles.Remove(removed);
                    }

                    // If there are other profiles, select the first one; otherwise clear the selection
                    if (Profiles != null && Profiles.Count > 0)
                    {
                        CurrentProfile = Profiles.First();
                    }
                    else
                    {
                        CurrentProfile = null;
                    }

                    // No popup in the new UI; nothing else to do

                    SaveData();
                }
                else if (result == MessageBoxResult.No)
                {
                    return;
                }
            }
        }

        private void AddGoal_Click(object sender, RoutedEventArgs e)
        {
            if (CurrentProfile != null && !string.IsNullOrWhiteSpace(NewGoalInput.Text))
            {
                var input = NewGoalInput.Text;
                var parts = input.Split('>');
                if (parts.Length == 2)
                {
                    var categoryName = parts[0].Trim();
                    var goalTitle = parts[1].Trim();

                    var category = CurrentProfile.Categories.FirstOrDefault(c => c.Name == categoryName);
                    if (category == null)
                    {
                        category = new GoalCategory { Name = categoryName };
                        CurrentProfile.Categories.Add(category);
                    }
                    category.Goals.Add(new Goal { Title = goalTitle, IsCompleted = false });
                }
                else
                {
                    // If a category was selected via double-click, use it
                    GoalCategory targetCategory = _selectedCategoryForAdd;

                    // If no selection, fall back to 'General' or create it
                    if (targetCategory == null)
                    {
                        targetCategory = CurrentProfile.Categories.FirstOrDefault(c => c.Name == "General");
                        if (targetCategory == null)
                        {
                            targetCategory = new GoalCategory { Name = "General" };
                            CurrentProfile.Categories.Add(targetCategory);
                        }
                    }

                    targetCategory.Goals.Add(new Goal { Title = input.Trim(), IsCompleted = false });
                }

                NewGoalInput.Clear();
                SaveData();
            }
        }

        private void DeleteGoal_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement element && element.DataContext is Goal goal)
            {
                foreach (var category in CurrentProfile.Categories)
                {
                    if (category.Goals.Contains(goal))
                    {
                        category.Goals.Remove(goal);
                        // Optionally remove empty categories
                        if (category.Goals.Count == 0)
                        {
                            CurrentProfile.Categories.Remove(category);
                        }
                        break;
                    }
                }

                SaveData();
            }
        }

        // Added to match XAML Click="SaveData_Click" for CheckBoxes
        private void SaveData_Click(object sender, RoutedEventArgs e)
        {
            RefreshAllCountdowns();
            SaveData();
        }

        private void Goal_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.DataContext is Goal goal)
            {
                // Only set CompletedAt if not already set so closing and reopening doesn't reset timer
                if (!goal.CompletedAt.HasValue) goal.CompletedAt = DateTime.UtcNow;
                SaveData();
            }
        }

        private void Goal_Unchecked(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.DataContext is Goal goal)
            {
                // Clear completed timestamp when unchecking
                goal.CompletedAt = null;
                SaveData();
            }
        }

        private void RefreshAllCountdowns()
        {
            if (Profiles == null) return;
            foreach (var p in Profiles)
            {
                foreach (var c in p.Categories)
                {
                    foreach (var g in c.Goals)
                    {
                        try { g.RefreshCountdown(); } catch { }
                    }
                }
            }
        }

        private void SaveData()
        {
            var options = new JsonSerializerOptions { WriteIndented = true };
            string json = JsonSerializer.Serialize(Profiles, options);
            try
            {
                var dir = System.IO.Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllText(_filePath, json);
            }
            catch
            {
                // Swallow IO errors here to avoid crashing UI; could log if needed
            }
        }

        private void SaveSettings()
        {
            try
            {
                var dir = System.IO.Path.GetDirectoryName(_settingsPath);
                if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                // persist current AppSettingsStore values
                // ensure window position is synchronized
                if (this.Tag is int t) AppSettingsStore.WindowPosition = t;

                var options = new JsonSerializerOptions { WriteIndented = true };
                var json = JsonSerializer.Serialize(AppSettingsStore, options);
                File.WriteAllText(_settingsPath, json);
            }
            catch
            {
                // ignore
            }
        }

        private void LoadSettings()
        {
            try
            {
                if (File.Exists(_settingsPath))
                {
                    var json = File.ReadAllText(_settingsPath);
                    var settings = JsonSerializer.Deserialize<AppSettings>(json);
                    if (settings != null)
                    {
                        AppSettingsStore = settings;
                        this.Tag = AppSettingsStore.WindowPosition;
                    }
                }
                else
                {
                    AppSettingsStore.WindowPosition = 6; // default bottom-left
                    this.Tag = 6;
                }
            }
            catch
            {
                AppSettingsStore.WindowPosition = 6;
                this.Tag = 6;
            }
        }

        private void LoadData()
        {
            if (File.Exists(_filePath))
            {
                var json = File.ReadAllText(_filePath);
                Profiles = JsonSerializer.Deserialize<ObservableCollection<UserProfile>>(json);
                // Ensure collections are not null after deserialization
                if (Profiles == null) Profiles = new ObservableCollection<UserProfile>();
                // Use the file's last write time (UTC) as a reasonable proxy for when a completed goal was saved
                DateTime fileWriteUtc = File.Exists(_filePath) ? File.GetLastWriteTimeUtc(_filePath) : DateTime.UtcNow;
                bool backfilled = false;

                foreach (var p in Profiles)
                {
                    if (p.Categories == null) p.Categories = new System.Collections.ObjectModel.ObservableCollection<GoalCategory>();
                    foreach (var c in p.Categories)
                    {
                        if (c.Goals == null) c.Goals = new System.Collections.ObjectModel.ObservableCollection<Goal>();
                        // Remove any goals that were completed more than 24 hours ago
                        for (int i = c.Goals.Count - 1; i >= 0; i--)
                        {
                            var g = c.Goals[i];
                            try
                            {
                                // If goal is marked completed but has no CompletedAt (from older save), backfill it using file write time
                                if (g.IsCompleted && !g.CompletedAt.HasValue)
                                {
                                    g.CompletedAt = fileWriteUtc;
                                    backfilled = true;
                                }

                                if (g.IsCompleted && g.CompletedAt.HasValue)
                                {
                                    var age = DateTime.UtcNow - g.CompletedAt.Value;
                                    if (age.TotalHours >= 24)
                                    {
                                        c.Goals.RemoveAt(i);
                                    }
                                }
                            }
                            catch { }
                        }
                    }
                }
                if (backfilled)
                {
                    // Persist the backfilled CompletedAt values so timers survive restarts
                    SaveData();
                }
            }
            else
            {
                Profiles = new ObservableCollection<UserProfile>();
            }

            // Refresh countdown displays after load
            RefreshAllCountdowns();
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string name) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        // Visibility toggle feature removed per request.

        // Positioning removed; keep no-op to avoid calls from XAML event handlers
        private void ApplyPosition()
        {
            // Intentionally empty - window positioning feature removed
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            ApplyPosition();
            // Start a periodic cleanup timer to remove completed goals older than 24 hours
            _cleanupTimer = new System.Windows.Threading.DispatcherTimer();
            _cleanupTimer.Interval = TimeSpan.FromSeconds(1); // update countdown every second
            _cleanupTimer.Tick += CleanupTimer_Tick;
            _cleanupTimer.Start();

            // Find internal ScrollViewer of GoalsTreeView so we can sync scroll position to overlay
            try
            {
                _goalsScrollViewer = FindVisualChild<ScrollViewer>(GoalsTreeView);
                if (_goalsScrollViewer != null)
                {
                    _goalsScrollViewer.ScrollChanged += GoalsScrollViewer_ScrollChanged;
                }
            }
            catch { }
        }

        private void GoalsScrollViewer_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            try
            {
                if (_overlayWindow != null && _overlayWindow.IsVisible)
                {
                    _overlayWindow.SetScrollOffset(e.VerticalOffset);
                }
            }
            catch { }
        }

        private void CleanupTimer_Tick(object sender, EventArgs e)
        {
            bool changed = false;
            if (Profiles != null)
            {
                foreach (var p in Profiles)
                {
                    foreach (var c in p.Categories)
                    {
                        for (int i = c.Goals.Count - 1; i >= 0; i--)
                        {
                            var g = c.Goals[i];
                            try
                            {
                                if (g.IsCompleted && g.CompletedAt.HasValue)
                                {
                                    var age = DateTime.UtcNow - g.CompletedAt.Value;
                                    if (age.TotalHours >= 24)
                                    {
                                        c.Goals.RemoveAt(i);
                                        changed = true;
                                    }
                                }
                            }
                            catch { }
                        }
                    }
                }
            }

            // Always refresh countdowns so the UI updates every tick
            RefreshAllCountdowns();

            if (changed) SaveData();
        }

        // Handle Enter key to trigger different actions depending on which TextBox is focused
        private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                // If the NewProfileInput has keyboard focus, trigger CreateNewProfile_Click
                if (NewProfileInput != null && NewProfileInput.IsFocused)
                {
                    CreateNewProfile_Click(NewProfileInput, new RoutedEventArgs());
                    e.Handled = true;
                    return;
                }

                // If the NewGoalInput has keyboard focus, trigger AddGoal_Click
                if (NewGoalInput != null && NewGoalInput.IsFocused)
                {
                    AddGoal_Click(NewGoalInput, new RoutedEventArgs());
                    e.Handled = true;
                    return;
                }

                if (NewCategoryInput != null && NewCategoryInput.IsFocused)
                {
                    AddCategory_Click(NewCategoryInput, new RoutedEventArgs());
                    e.Handled = true;
                    return;
                }
            }
        }

        // New: position combo handler and helper
        // Window positioning logic removed per request.

        // Allow clicking on empty space in the TreeView to clear selection.
        // This handler walks up from the original mouse target and if it finds
        // that a TreeViewItem was clicked it leaves selection alone; otherwise
        // it clears the selected item(s).
        private void GoalsTreeView_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // Find the control that was clicked
            var original = e.OriginalSource as DependencyObject;
            while (original != null && !(original is TreeViewItem) && !(original is System.Windows.Controls.TreeView))
            {
                original = VisualTreeHelper.GetParent(original);
            }

            // If this was a double-click on a TreeViewItem, toggle quick-add selection and prevent expand/collapse
            if (e.ClickCount == 2)
            {
                var dbl = e.OriginalSource as DependencyObject;
                while (dbl != null && !(dbl is System.Windows.Controls.TreeViewItem) && !(dbl is System.Windows.Controls.TreeView))
                {
                    dbl = VisualTreeHelper.GetParent(dbl);
                }

                if (dbl is System.Windows.Controls.TreeViewItem tvi && tvi.DataContext is GoalCategory cat)
                {
                    // Toggle selection for quick-add
                    if (_selectedCategoryForAdd == cat)
                    {
                        cat.IsSelectedForAdd = false;
                        _selectedCategoryForAdd = null;
                    }
                    else
                    {
                        ClearSelectedCategoryInternal();
                        _selectedCategoryForAdd = cat;
                        cat.IsSelectedForAdd = true;
                    }

                    // Ensure TreeViewItem is not left selected (so default selection visuals don't interfere)
                    try { tvi.IsSelected = false; } catch { }

                    NewGoalInput?.Focus();
                    e.Handled = true;
                    return;
                }
            }

            // If click did not land on a TreeViewItem (i.e., on empty space), clear selection
            if (!(original is TreeViewItem))
            {
                // Clear any selection
                if (GoalsTreeView != null)
                {
                    // Clear selection by finding the selected item(s) and unselecting their TreeViewItem containers
                    var selected = GoalsTreeView.SelectedItem;
                    if (selected != null)
                    {
                        // Try to get the TreeViewItem container and unselect it
                        var tvi = GoalsTreeView.ItemContainerGenerator.ContainerFromItem(selected) as TreeViewItem;
                        if (tvi != null)
                        {
                            tvi.IsSelected = false;
                        }
                        else
                        {
                            // For nested items, walk categories
                            foreach (var cat in CurrentProfile?.Categories ?? new System.Collections.ObjectModel.ObservableCollection<GoalCategory>())
                            {
                                foreach (var goal in cat.Goals)
                                {
                                    var cont = FindContainerForItem(GoalsTreeView, goal);
                                    if (cont != null)
                                    {
                                        cont.IsSelected = false;
                                    }
                                }
                            }
                        }
                    }
                }
                // Allow click to proceed so focus moves out
                e.Handled = false;
            }
        }

        // Helper to find a TreeViewItem by data item. Recurses into children.
        private TreeViewItem FindContainerForItem(ItemsControl parent, object item)
        {
            if (parent == null) return null;
            var tvi = parent.ItemContainerGenerator.ContainerFromItem(item) as TreeViewItem;
            if (tvi != null) return tvi;

            // Recurse into children
            foreach (var child in parent.Items)
            {
                var childContainer = parent.ItemContainerGenerator.ContainerFromItem(child) as TreeViewItem;
                if (childContainer != null)
                {
                    var found = FindContainerForItem(childContainer, item);
                    if (found != null) return found;
                }
            }
            return null;
        }

        // Helper: find a visual child of a given type (used to locate the internal ScrollViewer of the ListBox)
        private static T FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null) return null;
            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T t) return t;
                var result = FindVisualChild<T>(child);
                if (result != null) return result;
            }
            return null;
        }

        // Attached helper to allow animating a ScrollViewer's vertical offset
        private static class SmoothScrollHelper
        {
            public static readonly DependencyProperty AnimatedVerticalOffsetProperty =
                DependencyProperty.RegisterAttached(
                    "AnimatedVerticalOffset",
                    typeof(double),
                    typeof(SmoothScrollHelper),
                    new PropertyMetadata(0.0, OnAnimatedVerticalOffsetChanged));

            public static void SetAnimatedVerticalOffset(DependencyObject obj, double value) => obj.SetValue(AnimatedVerticalOffsetProperty, value);
            public static double GetAnimatedVerticalOffset(DependencyObject obj) => (double)obj.GetValue(AnimatedVerticalOffsetProperty);

            private static void OnAnimatedVerticalOffsetChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
            {
                if (d is ScrollViewer sv)
                {
                    sv.ScrollToVerticalOffset((double)e.NewValue);
                }
            }
        }

        // Ensure mouse wheel scrolls the profiles ListBox even when focus is elsewhere with smooth animation
        private void ProfilesList_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            try
            {
                var sv = FindVisualChild<ScrollViewer>(ProfilesList);
                if (sv != null)
                {
                    // Smoother scroll: use a smaller per-notch step and accumulate target from any in-flight animation
                    double step = 5.0; // pixels per wheel notch (smaller gives smoother feel)
                    double deltaSteps = e.Delta / 120.0; // number of notches

                    // Start from the current offset for accuracy
                    double start = sv.VerticalOffset;

                    double target = start - (deltaSteps * step);
                    // Clamp to scrollable range so there's no blank space after last item
                    double max = sv.ScrollableHeight;
                    target = Math.Max(0, Math.Min(target, max));

                    // If very close to bottom, snap exactly to max to avoid tiny blank area
                    if (Math.Abs(target - max) < 0.5) target = max;

                    // Duration scales with distance but clamped for responsiveness
                    double distance = Math.Abs(target - start);
                    double durationMs = Math.Max(180, Math.Min(420, 220 + distance * 0.6));

                    var animation = new DoubleAnimation(
                        start,
                        target,
                        new Duration(TimeSpan.FromMilliseconds(durationMs)))
                    {
                        EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut }
                    };

                    // Apply animation to attached property which updates ScrollViewer offset
                    sv.BeginAnimation(SmoothScrollHelper.AnimatedVerticalOffsetProperty, animation, HandoffBehavior.SnapshotAndReplace);
                    e.Handled = true;
                }
            }
            catch
            {
                // ignore visual-tree exceptions
            }
        }
    }
}