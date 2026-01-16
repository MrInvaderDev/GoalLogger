using System.Windows;
using System.IO;
using System.Text.Json;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using System.Linq;

namespace GoalLogger
{
    public partial class MainWindow : Window, INotifyPropertyChanged
    {
        private ObservableCollection<UserProfile> _profiles;
        private UserProfile _currentProfile;

        private readonly string _filePath = "profiles.json";
        private bool _isVisible = true;

        public ObservableCollection<UserProfile> Profiles
        {
            get => _profiles;
            set { _profiles = value; OnPropertyChanged(nameof(Profiles)); }
        }

        public UserProfile CurrentProfile
        {
            get => _currentProfile;
            set { _currentProfile = value; OnPropertyChanged(nameof(CurrentProfile)); }
        }

        public MainWindow()
        {
            InitializeComponent();
            LoadData();
            DataContext = this;

            // Prompt for profile if none exist on startup
            if (Profiles.Count == 0) { CreateNewProfile(); }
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
                name = Microsoft.VisualBasic.Interaction.InputBox("Enter Profile Name:", "New Profile", "User1");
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
                    ProfileToggle?.Focus();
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
                    // Optionally handle input without category
                    var defaultCategory = CurrentProfile.Categories.FirstOrDefault(c => c.Name == "General");
                    if (defaultCategory == null)
                    {
                        defaultCategory = new GoalCategory { Name = "General" };
                        CurrentProfile.Categories.Add(defaultCategory);
                    }
                    defaultCategory.Goals.Add(new Goal { Title = input.Trim(), IsCompleted = false });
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
            File.WriteAllText(_filePath, json);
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

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Enter:
                    AddGoal_Click(this, new RoutedEventArgs());
                    break;
                case Key.OemPlus:
                case Key.Add:
                    // 2. Check if Ctrl is also held down
                    if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
                    {
                        this.Opacity = Math.Min(1.0, this.Opacity + 0.1);
                        e.Handled = true; // Stop the '+' from being typed into a textbox
                    }
                    break;

                // Handle both main keyboard (-) and Numpad (-)
                case Key.OemMinus:
                case Key.Subtract:
                    if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
                    {
                        this.Opacity = Math.Max(0.1, this.Opacity - 0.1);
                        e.Handled = true;
                    }
                    break;
                case Key.X:
                    if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))
                    {
                        this.Close();
                        e.Handled = true;
                    }
                    break;
                case Key.H:
                    if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
                    {
                        ToggleVisibility_Click(this, new RoutedEventArgs());
                        e.Handled = true;
                    }
                    break;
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
            var workingArea = SystemParameters.WorkArea;
            this.Left = workingArea.Left;
            this.Top = workingArea.Top + workingArea.Height - this.Height;
        }

        private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                var workingArea = SystemParameters.WorkArea;

                // Keep it pinned to the left edge
                this.Left = workingArea.Left;

                // Calculate bottom position based on the final ActualHeight
                this.Top = workingArea.Top + workingArea.Height - this.ActualHeight;
            }), System.Windows.Threading.DispatcherPriority.Render);
        }
    }
}