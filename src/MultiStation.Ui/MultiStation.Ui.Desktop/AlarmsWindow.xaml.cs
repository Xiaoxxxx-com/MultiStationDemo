using System.Collections.ObjectModel;
using System.Windows;
using MultiStation.Ui.Desktop.Localization;

namespace MultiStation.Ui.Desktop;

/// <summary>报警中心独立窗口，与主窗口共享同一个报警集合。</summary>
public partial class AlarmsWindow : Window
{
    private readonly ObservableCollection<AlarmRowVm> _rows;
    private readonly Action _clear;

    public AlarmsWindow(ObservableCollection<AlarmRowVm> rows, Action clear)
    {
        InitializeComponent();
        Loc.LocalizeGridHeaders(AlarmGrid);
        _rows = rows;
        _clear = clear;
        AlarmGrid.ItemsSource = _rows;

        UpdateCount();
        _rows.CollectionChanged += (_, _) => UpdateCount();
    }

    private void UpdateCount() => TxtCount.Text = Loc.F("{0} 条", _rows.Count);

    private void OnClear(object sender, RoutedEventArgs e) => _clear();
}
