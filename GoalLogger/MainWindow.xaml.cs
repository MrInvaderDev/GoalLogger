using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.IO;
using System.Text.Json;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace GoalLogger
{
    public partial class MainWindow : Window, INotifyPropertyChanged
    {
        private ObservableCollection<UserProfile> _profiles;
        private UserProfile _currentProfile;

        private string _filePath;
        // Global hotkey support
        private IntPtr _windowHandle = IntPtr.Zero;
        private HwndSource _hwndSource;
        private const int HOTKEY_ID = 0xB001;
        private const uint MOD_CONTROL = 0x0002;
        private const int VK_H = 0x48; // 'H'
        private const int WM_HOTKEY = 0x0312;
        private string _settingsPath;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, int vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        // AppSettings moved to HotkeySettings.cs; use AppSettingsStore to hold loaded settings
        private AppSettings AppSettingsStore = new AppSettings();

        // (HotkeySettings is defined in HotkeySettings.cs)

        // Hotkey settings UI
        private void OpenHotkeySettings_Click(object sender, RoutedEventArgs e)
        {
            // Simple dialog built in code-behind to allow changing hotkeys
            var dlg = new HotkeySettingsWindow(this);
            dlg.Owner = this;
            if (dlg.ShowDialog() == true)
            {
                // HotkeySettingsWindow already applies and saves changes via
                // ApplyAndSaveHotkeys(), which updates AppSettingsStore and
                // re-registers hotkeys. Ensure registrations are up-to-date in
                // case the dialog flow changed; avoid accessing dlg.Settings
                // which is not populated by the dialog (was null and caused
                // a NullReferenceException).
                RegisterAllHotkeysFromSettings();
            }
        }

        public AppSettings GetAppSettings() => AppSettingsStore;
        // Methods to allow HotkeySettingsWindow to update settings safely
        public void SetAppSettingsToggle(uint mod, int key)
        {
            AppSettingsStore.ToggleModifier = mod;
            AppSettingsStore.ToggleKey = key;
        }
        public void SetAppSettingsPosition(uint mod, int key)
        {
            AppSettingsStore.PositionModifier = mod;
            AppSettingsStore.PositionKey = key;
        }
        public void SetAppSettingsShowSettings(uint mod, int key)
        {
            AppSettingsStore.ShowSettingsModifier = mod;
            AppSettingsStore.ShowSettingsKey = key;
        }
        public void SetAppSettingsOpacityUp(uint mod, int key)
        {
            AppSettingsStore.OpacityUpModifier = mod;
            AppSettingsStore.OpacityUpKey = key;
        }
        public void SetAppSettingsOpacityDown(uint mod, int key)
        {
            AppSettingsStore.OpacityDownModifier = mod;
            AppSettingsStore.OpacityDownKey = key;
        }
        public void SetAppSettingsClose(uint mod, int key)
        {
            AppSettingsStore.CloseModifier = mod;
            AppSettingsStore.CloseKey = key;
        }

        // Apply current AppSettingsStore and persist
        public void ApplyAndSaveHotkeys()
        {
            // save settings file
            SaveSettings();
            // re-register hotkeys
            UpdateHotkeysFromSettings(new HotkeySettings { Modifier = AppSettingsStore.ToggleModifier, Key = AppSettingsStore.ToggleKey });
        }

        private void UpdateHotkeysFromSettings(HotkeySettings newSettings)
        {
            // Update AppSettingsStore for toggle and persist
            AppSettingsStore.ToggleModifier = newSettings.Modifier;
            AppSettingsStore.ToggleKey = newSettings.Key;
            SaveSettings();

            // Re-register all hotkeys from the (possibly) updated AppSettingsStore
            RegisterAllHotkeysFromSettings();
        }

        // Unregister all previously-registered hotkeys
        public void UnregisterAllHotkeys()
        {
            if (_windowHandle == IntPtr.Zero) return;
            for (int i = 0; i < 6; i++)
            {
                try { UnregisterHotKey(_windowHandle, HOTKEY_ID + i); } catch { }
            }
        }

        // Register all hotkeys according to AppSettingsStore
        public void RegisterAllHotkeysFromSettings()
        {
            if (_windowHandle == IntPtr.Zero) return;

            // Clear any prior registrations first so remapped keys do not leave old registrations active
            UnregisterAllHotkeys();

            // Register the global-only hotkey (toggle visibility)
            RegisterGlobalHotkeysFromSettings();

            // Register scoped hotkeys only when the app is active
            if (this.IsActive || this.IsFocused)
            {
                RegisterScopedHotkeysFromSettings();
            }
        }

        // Register only the global hotkeys (toggle application visibility)
        public void RegisterGlobalHotkeysFromSettings()
        {
            if (_windowHandle == IntPtr.Zero) return;
            try { UnregisterHotKey(_windowHandle, HOTKEY_ID); } catch { }
            try { RegisterHotKey(_windowHandle, HOTKEY_ID, AppSettingsStore.ToggleModifier, AppSettingsStore.ToggleKey); } catch { }
        }

        // Register hotkeys that should only be active when the app is focused
        public void RegisterScopedHotkeysFromSettings()
        {
            if (_windowHandle == IntPtr.Zero) return;
            try { RegisterHotKey(_windowHandle, HOTKEY_ID + 1, AppSettingsStore.PositionModifier, AppSettingsStore.PositionKey); } catch { }
            try { RegisterHotKey(_windowHandle, HOTKEY_ID + 2, AppSettingsStore.ShowSettingsModifier, AppSettingsStore.ShowSettingsKey); } catch { }
            try { RegisterHotKey(_windowHandle, HOTKEY_ID + 3, AppSettingsStore.OpacityUpModifier, AppSettingsStore.OpacityUpKey); } catch { }
            try { RegisterHotKey(_windowHandle, HOTKEY_ID + 4, AppSettingsStore.OpacityDownModifier, AppSettingsStore.OpacityDownKey); } catch { }
            try { RegisterHotKey(_windowHandle, HOTKEY_ID + 5, AppSettingsStore.CloseModifier, AppSettingsStore.CloseKey); } catch { }
        }

        public void UnregisterScopedHotkeys()
        {
            if (_windowHandle == IntPtr.Zero) return;
            for (int i = 1; i <= 5; i++)
            {
                try { UnregisterHotKey(_windowHandle, HOTKEY_ID + i); } catch { }
            }
        }

        private void SaveHotkeySettings(HotkeySettings s)
        {
            // Persist hotkey settings alongside settings.json (not implemented in detail)
            SaveSettings();
        }

        // Window message hook for global hotkey
        private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                // Only the toggle hotkey (HOTKEY_ID) should be global.
                // All other hotkeys are scoped and should only be handled when the app is active.
                if (id != HOTKEY_ID && !(this.IsActive || this.IsFocused))
                {
                    // ignore scoped hotkey events when app is not focused
                    return IntPtr.Zero;
                }
                if (id == HOTKEY_ID)
                {
                    // toggle app visibility
                    ToggleAppVisibility();
                    handled = true;
                }
                else if (id == HOTKEY_ID + 1)
                {
                    // position overlay
                    TogglePositionOverlay();
                    handled = true;
                }
                else if (id == HOTKEY_ID + 2)
                {
                    // open hotkey settings
                    OpenHotkeySettings_Click(null, null);
                    handled = true;
                }
                else if (id == HOTKEY_ID + 3)
                {
                    // increase opacity
                    this.Opacity = Math.Min(1.0, this.Opacity + 0.1);
                    handled = true;
                }
                else if (id == HOTKEY_ID + 4)
                {
                    // decrease opacity
                    this.Opacity = Math.Max(0.1, this.Opacity - 0.1);
                    handled = true;
                }
                else if (id == HOTKEY_ID + 5)
                {
                    // close app
                    this.Close();
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }

        private void ToggleAppVisibility()
        {
            // If window is visible, hide to tray (minimize to taskbar hidden)
            if (this.Visibility == Visibility.Visible && this.WindowState != WindowState.Minimized)
            {
                this.Hide();
            }
            else
            {
                // Show and bring to foreground
                this.Show();
                this.WindowState = WindowState.Normal;
                this.Activate();
            }
        }
        private bool _isVisible = true;

        public ObservableCollection<UserProfile> Profiles
        {
            get => _profiles;
            set { _profiles = value; OnPropertyChanged(nameof(Profiles)); }
        }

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
            }
        }

        // The currently-selected category for quick-add (set via double-click)
        private GoalCategory _selectedCategoryForAdd = null;

        private void ClearSelectedCategoryInternal()
        {
            _selectedCategoryForAdd = null;
            if (SelectedCategoryDisplay != null)
            {
                SelectedCategoryDisplay.Text = string.Empty;
                SelectedCategoryDisplay.Visibility = Visibility.Collapsed;
            }
        }

        private void ClearSelectedCategory_Click(object sender, RoutedEventArgs e)
        {
            ClearSelectedCategoryInternal();
        }

        private void Category_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2 && sender is TextBlock tb && tb.DataContext is GoalCategory cat)
            {
                _selectedCategoryForAdd = cat;
                if (SelectedCategoryDisplay != null)
                {
                    SelectedCategoryDisplay.Text = cat.Name;
                    SelectedCategoryDisplay.Visibility = Visibility.Visible;
                }
                // give focus back to the goal input so user can continue typing
                NewGoalInput?.Focus();
            }
        }

        public MainWindow()
        {
            InitializeComponent();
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
            if (Profiles.Count == 0) { CreateNewProfile(); }

            // Register global hotkeys when window is initialized
            this.SourceInitialized += (s, e) =>
            {
                _windowHandle = new WindowInteropHelper(this).Handle;
                _hwndSource = HwndSource.FromHwnd(_windowHandle);
                _hwndSource.AddHook(HwndHook);
                // Register only the global hotkey here; scoped hotkeys are registered when window is focused
                RegisterGlobalHotkeysFromSettings();
            };
            // Register/unregister scoped hotkeys when window gains/loses activation
            this.Activated += (s, e) =>
            {
                // ensure global hotkey remains registered
                RegisterGlobalHotkeysFromSettings();
                // register scoped ones
                RegisterScopedHotkeysFromSettings();
            };
            this.Deactivated += (s, e) =>
            {
                // remove scoped hotkeys so they don't fire when app not focused
                UnregisterScopedHotkeys();
            };
            this.Closed += (s, e) =>
            {
                // Unregister hotkey
                if (_windowHandle != IntPtr.Zero)
                {
                    // Unregister everything
                    UnregisterAllHotkeys();
                }
                if (_hwndSource != null)
                {
                    _hwndSource.RemoveHook(HwndHook);
                }
            };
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
                // Close popup and reset toggle
                if (ProfileToggle != null) ProfileToggle.IsChecked = false;
                if (ProfilePopup != null) ProfilePopup.IsOpen = false;
                // No-op edit to keep patch grouping consistent
            }
        }

        private void DeleteProfile()
        {
            if (CurrentProfile != null)
            {
                // Capture the user's click result
                MessageBoxResult result = MessageBox.Show(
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

                    // Close any open profile UI
                    if (ProfileToggle != null) ProfileToggle.IsChecked = false;
                    if (ProfilePopup != null) ProfilePopup.IsOpen = false;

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
            SaveData();
        }

        private void SaveData()
        {
            string json = JsonSerializer.Serialize(Profiles);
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

                var json = JsonSerializer.Serialize(AppSettingsStore);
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
            }
            else
            {
                Profiles = new ObservableCollection<UserProfile>();
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string name) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        private void TogglePositionOverlay()
        {
            if (PositionOverlay == null) return;

            if (PositionOverlay.Visibility == Visibility.Visible)
            {
                PositionOverlay.Visibility = Visibility.Collapsed;
                PositionOverlay.IsHitTestVisible = false;
            }
            else
            {
                PositionOverlay.Visibility = Visibility.Visible;
                PositionOverlay.IsHitTestVisible = true;
            }
        }

        private void PositionButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && int.TryParse(fe.Tag?.ToString(), out int idx))
            {
                // store index on the window Tag for persistence during this session
                this.Tag = idx;
                ApplyPosition();

                // persist selection
                SaveSettings();

                // Apply and close overlay
                if (PositionOverlay != null)
                {
                    PositionOverlay.Visibility = Visibility.Collapsed;
                    PositionOverlay.IsHitTestVisible = false;
                }
            }
        }

        private void ToggleVisibility_Click(object sender, RoutedEventArgs e)
        {
            if (_isVisible == true)
            {
                displayDock.Visibility = Visibility.Visible;

                contentDock.Height = 0;

                ProfileDock.Visibility = Visibility.Collapsed;
                GoalsTreeView.Visibility = Visibility.Collapsed;
                InputDock.Visibility = Visibility.Collapsed;

                _isVisible = false;

                //change size of window here
            }
            else
            {
                displayDock.Visibility = Visibility.Collapsed;

                contentDock.Height = Double.NaN; // Auto size

                ProfileDock.Visibility = Visibility.Visible;
                GoalsTreeView.Visibility = Visibility.Visible;
                InputDock.Visibility = Visibility.Visible;

                _isVisible = true;


            }
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            ApplyPosition();
        }

        // Handle Enter key to trigger different actions depending on which TextBox is focused
        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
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
            }
        }

        // New: position combo handler and helper
        private void PositionCombo_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            ApplyPosition();
        }

        private void ApplyPosition()
        {
            var workingArea = SystemParameters.WorkArea;

            // Determine pos from Window.Tag (set by overlay) or existing PositionCombo if present
            int pos = 6; // default Bottom Left
            if (this.Tag is int t)
            {
                pos = t;
            }

            double left = workingArea.Left;
            double top = workingArea.Top;

            switch (pos)
            {
                case 0: // Top Left
                    left = workingArea.Left;
                    top = workingArea.Top;
                    break;
                case 1: // Top Middle
                    left = workingArea.Left + (workingArea.Width - this.Width) / 2;
                    top = workingArea.Top;
                    break;
                case 2: // Top Right
                    left = workingArea.Left + workingArea.Width - this.Width;
                    top = workingArea.Top;
                    break;
                case 3: // Middle Left
                    left = workingArea.Left;
                    top = workingArea.Top + (workingArea.Height - this.Height) / 2;
                    break;
                case 4: // Middle Center
                    left = workingArea.Left + (workingArea.Width - this.Width) / 2;
                    top = workingArea.Top + (workingArea.Height - this.Height) / 2;
                    break;
                case 5: // Middle Right
                    left = workingArea.Left + workingArea.Width - this.Width;
                    top = workingArea.Top + (workingArea.Height - this.Height) / 2;
                    break;
                case 6: // Bottom Left
                    left = workingArea.Left;
                    top = workingArea.Top + workingArea.Height - this.Height;
                    break;
                case 7: // Bottom Middle
                    left = workingArea.Left + (workingArea.Width - this.Width) / 2;
                    top = workingArea.Top + workingArea.Height - this.Height;
                    break;
                case 8: // Bottom Right
                    left = workingArea.Left + workingArea.Width - this.Width;
                    top = workingArea.Top + workingArea.Height - this.Height;
                    break;
            }

            this.Left = left;
            this.Top = top;
        }

        private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                // Re-apply the chosen position after the size change
                ApplyPosition();
            }), System.Windows.Threading.DispatcherPriority.Render);
        }

        // Allow clicking on empty space in the TreeView to clear selection.
        // This handler walks up from the original mouse target and if it finds
        // that a TreeViewItem was clicked it leaves selection alone; otherwise
        // it clears the selected item(s).
        private void GoalsTreeView_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // Find the control that was clicked
            var original = e.OriginalSource as DependencyObject;
            while (original != null && !(original is TreeViewItem) && !(original is TreeView))
            {
                original = VisualTreeHelper.GetParent(original);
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
    }
}