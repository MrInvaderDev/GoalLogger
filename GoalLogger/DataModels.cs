using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

public class Goal : INotifyPropertyChanged
{
    private string _title;
    private bool _isCompleted;

    public string Title
    {
        get => _title;
        set { _title = value; OnPropertyChanged(nameof(Title)); }
    }
    public bool IsCompleted
    {
        get => _isCompleted;
        set { _isCompleted = value; OnPropertyChanged(nameof(IsCompleted)); }
    }

    public event PropertyChangedEventHandler PropertyChanged;
    protected void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public class GoalCategory : INotifyPropertyChanged
{
    private bool _isExpanded;

    public string Name { get; set; }
    public ObservableCollection<Goal> Goals { get; set; } = new ObservableCollection<Goal>();

    // Tracks whether the category is expanded in the UI
    public bool IsExpanded
    {
        get => _isExpanded;
        set { _isExpanded = value; OnPropertyChanged(nameof(IsExpanded)); }
    }

    public event PropertyChangedEventHandler PropertyChanged;
    protected void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public class UserProfile
{
    public string Name { get; set; }
    public ObservableCollection<GoalCategory> Categories { get; set; } = new ObservableCollection<GoalCategory>();
}

