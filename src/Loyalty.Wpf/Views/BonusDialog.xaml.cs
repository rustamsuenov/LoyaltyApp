using System.Windows;
using Loyalty.Services;
using Loyalty.Wpf.ViewModels;
namespace Loyalty.Wpf.Views;
public partial class BonusDialog : Window
{
    private readonly BonusDialogViewModel model;
    public (decimal Purchase, decimal Points) Result { get; private set; }
    public BonusDialog(bool redeem, CustomerSummary summary) { InitializeComponent(); model = new(redeem, summary); DataContext = model; Loaded += (_, _) => Purchase.Focus(); }
    private void Confirm_Click(object sender, RoutedEventArgs e)
    {
        try { Result = model.Validate(); if (model.IsRedeem && MessageBox.Show(this, $"Списать {Result.Points:N0} {model.Unit} с покупки {Result.Purchase:N2} ₸?", "Подтверждение списания", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return; DialogResult = true; }
        catch (ArgumentException ex) { Error.Text = ex.Message; }
    }
}
