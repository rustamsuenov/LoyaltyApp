namespace Loyalty.Wpf.Services;

public interface IUserInteraction
{
    string? Prompt(string message, string title, string initialValue = "", bool isPassword = false);
    void Notify(string message, string title = "Касса лояльности");
    bool Confirm(string message, string title);
    CustomerInput? EditCustomer(Loyalty.Core.Models.Customer? customer = null)
    {
        var name=Prompt("Имя клиента", "Карточка клиента", customer?.Name??"");if(string.IsNullOrWhiteSpace(name))return null;
        var phone=Prompt("Телефон", "Карточка клиента", customer?.PhoneNumber??"");if(phone is null)return null;
        return new(name,phone,customer?.Note,customer?.BirthDay,customer?.BirthMonth,customer?.BirthYear);
    }
    void OpenAuditLog();
    (decimal Purchase, decimal Points)? BonusOperation(bool redeem, Loyalty.Services.CustomerSummary summary);
    void OpenAdministration();
    bool SwitchUser();
    void OpenBackupFolder(string path);
    void ReportError(Exception exception, string operation);
}

public sealed record CustomerInput(string Name,string Phone,string? Note,int? BirthDay,int? BirthMonth,int? BirthYear);
