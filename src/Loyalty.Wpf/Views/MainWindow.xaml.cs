using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Loyalty.Wpf.ViewModels;
using Microsoft.Extensions.DependencyInjection;
namespace Loyalty.Wpf.Views;
public partial class MainWindow : Window
{
    private readonly MainViewModel model;
    private readonly DispatcherTimer refresh = new() { Interval = TimeSpan.FromMinutes(1) };
    public MainWindow()
    {
        InitializeComponent(); model = App.Services.GetRequiredService<MainViewModel>(); DataContext = model;
        Loaded += async (_, _) => { Width=Math.Min(Width,SystemParameters.WorkArea.Width); Height=Math.Min(Height,SystemParameters.WorkArea.Height); SearchBox.Focus(); await model.SearchCustomersAsync(); refresh.Start(); };
        refresh.Tick += async (_, _) => { if (!model.IsBusy && IsActive) await model.LoadCardAsync(); };
        Closed += (_, _) => refresh.Stop();
        PreviewKeyDown += (_, e) => { if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { SearchBox.Focus(); SearchBox.SelectAll(); e.Handled = true; } };
    }
    private void Search_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down) { CustomerList.Focus(); if (CustomerList.SelectedIndex < 0 && CustomerList.Items.Count > 0) CustomerList.SelectedIndex = 0; e.Handled = true; }
        if (e.Key == Key.Enter) { model.EarnPointsCommand.Execute(null); e.Handled = true; }
    }
    private void List_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { model.EarnPointsCommand.Execute(null); e.Handled = true; }
        if (e.Key == Key.Escape) { SearchBox.Focus(); SearchBox.SelectAll(); e.Handled = true; }
    }
}
