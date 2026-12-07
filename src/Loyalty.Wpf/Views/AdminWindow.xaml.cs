using System.Windows;
using Loyalty.Wpf.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
namespace Loyalty.Wpf.Views;
public partial class AdminWindow : Window
{
    private readonly AdminViewModel model;
    public AdminWindow() { InitializeComponent(); model = App.Services.GetRequiredService<AdminViewModel>(); DataContext = model; Loaded += async (_, _) => { Width=Math.Min(Width,SystemParameters.WorkArea.Width); Height=Math.Min(Height,SystemParameters.WorkArea.Height); await model.LoadAsync(); }; model.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(model.SelectedUser)) UserPassword.Clear(); }; Closing += (_, e) => { if (model.IsBusy) e.Cancel = true; }; }
    private async void Logo_Click(object sender,RoutedEventArgs e)
    {
        var picker=new OpenFileDialog{Title="Логотип магазина",Filter="PNG и JPG|*.png;*.jpg;*.jpeg",CheckFileExists=true};
        if(picker.ShowDialog(this)!=true)return;
        try {if(new System.IO.FileInfo(picker.FileName).Length>2_097_152)throw new ArgumentException("Размер логотипа не должен превышать 2 МБ.");model.ChooseLogo(await System.IO.File.ReadAllBytesAsync(picker.FileName));}
        catch(Exception ex){App.Services.GetRequiredService<Loyalty.Wpf.Services.IUserInteraction>().ReportError(ex,"Загрузка логотипа");}
    }
    private async void SaveUser_Click(object sender, RoutedEventArgs e) { await model.SaveUserAsync(UserPassword.Password); UserPassword.Clear(); }
    private async void Restore_Click(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Title = "Выберите резервную копию", Filter = "База SQLite (*.db)|*.db", CheckFileExists = true };
        if (picker.ShowDialog(this) == true && await model.RestoreAsync(picker.FileName)) { Close(); Application.Current.Shutdown(); }
    }
}
