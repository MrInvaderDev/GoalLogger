using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GoalLogger
{
    public class Goal : INotifyPropertyChanged
    {
        private string _title;
        private bool _isCompleted;
        private DateTime? _completedAt;

        public string Title
        {
            get => _title;
            set { _title = value; OnPropertyChanged(nameof(Title)); }
        }
        public bool IsCompleted
        {
            get => _isCompleted;
            set
            {
                if (_isCompleted == value) return;
                _isCompleted = value;
                // Do not set or clear CompletedAt here to avoid affecting deserialization.
                // CompletedAt is managed by UI logic when the user toggles completion.
                OnPropertyChanged(nameof(IsCompleted));
            }
        }

        // UTC timestamp when the goal was completed. Null if not completed.
        public DateTime? CompletedAt
        {
            get => _completedAt;
            set { _completedAt = value; OnPropertyChanged(nameof(CompletedAt)); }
        }

        // Human-readable countdown until automatic deletion. Empty when not completed.
        public string TimeRemainingDisplay
        {
            get
            {
                try
                {
                    if (!IsCompleted || !CompletedAt.HasValue) return string.Empty;
                    var elapsed = DateTime.UtcNow - CompletedAt.Value;
                    var remaining = TimeSpan.FromHours(24) - elapsed;
                    if (remaining <= TimeSpan.Zero) return "Deleting...";
                    return string.Format("Auto-delete in {0}h {1}m {2}s", (int)remaining.TotalHours, remaining.Minutes, remaining.Seconds);
                }
                catch
                {
                    return string.Empty;
                }
            }
        }

        // Call to raise property changed for countdown so UI can update
        public void RefreshCountdown()
        {
            OnPropertyChanged(nameof(TimeRemainingDisplay));
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public class GoalCategory : INotifyPropertyChanged
    {
        private bool _isExpanded;
        private bool _isSelectedForAdd;

        public string Name { get; set; }
        public ObservableCollection<Goal> Goals { get; set; } = new ObservableCollection<Goal>();

        // Tracks whether the category is expanded in the UI
        public bool IsExpanded
        {
            get => _isExpanded;
            set { _isExpanded = value; OnPropertyChanged(nameof(IsExpanded)); }
        }

        // Marks that this category is selected for quick-add (toggled by double-click)
        public bool IsSelectedForAdd
        {
            get => _isSelectedForAdd;
            set { _isSelectedForAdd = value; OnPropertyChanged(nameof(IsSelectedForAdd)); }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public class UserProfile
    {
        public string Name { get; set; }
        public ObservableCollection<GoalCategory> Categories { get; set; } = new ObservableCollection<GoalCategory>();
    }
}

