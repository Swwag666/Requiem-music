using System.Collections.ObjectModel;
using Requiem.Common;
using Requiem.Models;
using Requiem.Services;

namespace Requiem.ViewModels;

public class HistoryViewModel : ObservableObject
{
    private readonly HistoryService _history;

    public HistoryViewModel(HistoryService history)
    {
        _history = history;
        ClearCommand = new RelayCommand(Clear);
        Load();
    }

    public ObservableCollection<PlayEvent> Entries { get; } = new();

    public RelayCommand ClearCommand { get; }

    private void Load()
    {
        Entries.Clear();

        foreach (var entry in _history.GetEvents())
        {
            Entries.Add(entry);
        }
    }

    private void Clear()
    {
        _history.Clear();
        Entries.Clear();
    }
}
