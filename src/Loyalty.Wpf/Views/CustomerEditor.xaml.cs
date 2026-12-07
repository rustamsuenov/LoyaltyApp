using System.Windows;
using Loyalty.Core.Models;
using Loyalty.Services;
using Loyalty.Wpf.Services;
namespace Loyalty.Wpf.Views;
public partial class CustomerEditor:Window
{
    public CustomerInput? Result {get;private set;}
    public CustomerEditor(Customer? c)
    {
        InitializeComponent();Heading.Text=c is null?"Новый клиент":"Редактирование клиента";CustomerName.Text=c?.Name??"";Phone.Text=c?.PhoneNumber??"";Note.Text=c?.Note??"";
        Birthday.Text=c?.BirthDay is null?"":$"{c.BirthDay:00}.{c.BirthMonth:00}"+(c.BirthYear is null?"":$".{c.BirthYear}");Loaded+=(_,_)=>CustomerName.Focus();
    }
    private void Save_Click(object sender,RoutedEventArgs e)
    {
        try
        {
            if(string.IsNullOrWhiteSpace(CustomerName.Text)||!LoyaltyCalculationService.IsValidPhoneNumber(LoyaltyCalculationService.NormalizePhoneNumber(Phone.Text)))throw new ArgumentException("Введите имя и корректный телефон.");
            int? day=null,month=null,year=null;
            if(!string.IsNullOrWhiteSpace(Birthday.Text))
            {
                var parts=Birthday.Text.Trim().Split('.');if(parts.Length is not (2 or 3)||!int.TryParse(parts[0],out int d)||!int.TryParse(parts[1],out int m))throw new ArgumentException("Дата рождения: ДД.ММ или ДД.ММ.ГГГГ.");
                day=d;month=m;if(parts.Length==3){if(!int.TryParse(parts[2],out int y)||y<1900||y>DateTime.Today.Year)throw new ArgumentException("Проверьте год рождения.");year=y;}
                if(m<1||m>12||d<1||d>DateTime.DaysInMonth(year??2000,m))throw new ArgumentException("Такой даты рождения нет.");
                if(year.HasValue&&new DateTime(year.Value,m,d)>DateTime.Today)throw new ArgumentException("Дата рождения не может быть в будущем.");
            }
            Result=new(CustomerName.Text,Phone.Text,Note.Text,day,month,year);DialogResult=true;
        }catch(ArgumentException ex){Error.Text=ex.Message;}
    }
}
