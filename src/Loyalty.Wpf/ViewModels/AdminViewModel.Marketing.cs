using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Loyalty.Core.Enums;
using Loyalty.Core.Models;
using Loyalty.Services;
using Loyalty.Wpf.Services;
namespace Loyalty.Wpf.ViewModels;
public partial class AdminViewModel
{
    [ObservableProperty] private ObservableCollection<CampaignRow> campaigns=new();
    [ObservableProperty] private CampaignRow? selectedCampaign;
    [ObservableProperty] private string campaignName="";
    [ObservableProperty] private DateTime campaignStart=DateTime.Today;
    [ObservableProperty] private DateTime campaignEnd=DateTime.Today.AddDays(7);
    [ObservableProperty] private string multiplier="2";
    [ObservableProperty] private bool campaignEnabled=true;
    [ObservableProperty] private bool welcomeEnabled;
    [ObservableProperty] private string welcomeAmount="200";
    [ObservableProperty] private bool welcomeUnlimited;
    [ObservableProperty] private string welcomeDays="30";
    [ObservableProperty] private bool birthdayEnabled;
    [ObservableProperty] private string birthdayAmount="500";
    [ObservableProperty] private bool birthdayUnlimited;
    [ObservableProperty] private string birthdayDays="14";
    [ObservableProperty] private string giftActivationInfo="Подарки пока отключены";
    [ObservableProperty] private string storeName="";
    [ObservableProperty] private string bonusUnit="";
    [ObservableProperty] private string accent="forest";
    [ObservableProperty] private byte[]? logoBytes;
    [ObservableProperty] private AnalyticsReport? report;
    [ObservableProperty] private DateTime periodStart=DateTime.Today.AddDays(-29);
    [ObservableProperty] private DateTime periodEnd=DateTime.Today;
    [ObservableProperty] private ObservableCollection<ChartBar> chart=new();
    [ObservableProperty] private ObservableCollection<CustomerSegmentRow> clientRows=new();
    [ObservableProperty] private CustomerSegmentRow? selectedClient;
    [ObservableProperty] private string clientQuery="";
    [ObservableProperty] private string segment="Все";
    [ObservableProperty] private string newDays="30";
    [ObservableProperty] private string activeDays="30";
    [ObservableProperty] private string inactiveDays="90";
    [ObservableProperty] private ObservableCollection<OwnerHistoryRow> operationRows=new();
    [ObservableProperty] private ObservableCollection<OwnerHistoryRow> giftRows=new();
    [ObservableProperty] private string operationFilter="Все";
    [ObservableProperty] private string operationClientId="";
    public string[] Segments {get;}=["Все","Новые","Активные","Неактивные","Отключённые"];
    public string[] OperationFilters {get;}=["Все","Начисления","Списания","Приветственные подарки","Дни рождения","Сгорания","Отмены","Корректировки"];
    public AccentOption[] AccentOptions {get;}=[new("forest","Хвойный"),new("blue","Синий"),new("slate","Графитовый"),new("plum","Сливовый")];
    public System.Windows.Media.ImageSource? LogoPreview=>BrandingService.DecodeLogo(LogoBytes);
    partial void OnLogoBytesChanged(byte[]? value)=>OnPropertyChanged(nameof(LogoPreview));
    partial void OnSelectedCampaignChanged(CampaignRow? value)
    {
        if(value is null)return;var c=value.Source;CampaignName=c.Name;CampaignStart=ShopCalendar.Local(c.StartsAtUtc,c.UtcOffsetMinutes).Date;CampaignEnd=ShopCalendar.Local(c.EndsAtUtc,c.UtcOffsetMinutes).Date.AddDays(-1);Multiplier=c.Multiplier.ToString();CampaignEnabled=c.IsEnabled;
    }
    private async Task LoadVersion12Async()
    {
        var rules=await marketing.GetRulesAsync();ApplyGiftRules(rules);
        var profile=await profiles.GetAsync();StoreName=profile.StoreName;BonusUnit=profile.BonusUnit;Accent=profile.AccentKey;LogoBytes=profile.Logo;
        var today=ShopCalendar.Local(clock.GetUtcNow().UtcDateTime,(await settings.GetAsync()).UtcOffsetMinutes).Date;
        PeriodStart=today.AddDays(-29);PeriodEnd=today;CampaignStart=today;CampaignEnd=today.AddDays(7);
        await LoadCampaignsCore();await LoadDashboardCore();await LoadClientsCore();await LoadOperationsCore();await LoadGiftsCore();
    }
    private void ApplyGiftRules(MarketingSettings rules)
    {
        WelcomeEnabled=rules.WelcomeEnabled;WelcomeAmount=rules.WelcomeAmount.ToString();WelcomeUnlimited=rules.WelcomeDays is null;WelcomeDays=(rules.WelcomeDays??30).ToString();
        BirthdayEnabled=rules.BirthdayEnabled;BirthdayAmount=rules.BirthdayAmount.ToString();BirthdayUnlimited=rules.BirthdayDays is null;BirthdayDays=(rules.BirthdayDays??14).ToString();
        GiftActivationInfo=rules.BirthdayEnabledSinceUtc is null?"Подарки на день рождения ещё не включались.":$"Текущий период включения: {rules.BirthdayEnabledSinceUtc:dd.MM.yyyy HH:mm} UTC. До даты включения подарки не выдаются.";
    }
    [RelayCommand] private void NewCampaign(){SelectedCampaign=null;CampaignName="";Multiplier="2";CampaignEnabled=true;}
    [RelayCommand] private Task SaveCampaignAsync()=>Run(async()=>{
        if(!BonusDialogViewModel.TryNumber(Multiplier,out var factor))throw new ArgumentException("Введите множитель.");
        await marketing.SaveCampaignAsync(SelectedCampaign?.Source.Id,CampaignName,CampaignStart,CampaignEnd,factor,CampaignEnabled);await LoadCampaignsCore();Audit=new(await settings.AuditAsync());Status="Акция сохранена. Уже проведённые начисления не изменены.";
    });
    [RelayCommand] private Task RefreshCampaignsAsync()=>Run(LoadCampaignsCore);
    private async Task LoadCampaignsCore()=>Campaigns=new((await marketing.ListAsync()).Select(c=>new CampaignRow(c,c.Name,ShopCalendar.Local(c.StartsAtUtc,c.UtcOffsetMinutes),ShopCalendar.Local(c.EndsAtUtc,c.UtcOffsetMinutes).AddDays(-1),c.Multiplier,CampaignPolicy.Status(c,clock.GetUtcNow().UtcDateTime))));
    [RelayCommand] private Task SaveGiftsAsync()=>Run(async()=>{
        if(!BonusDialogViewModel.TryNumber(WelcomeAmount,out var welcome)||!BonusDialogViewModel.TryNumber(BirthdayAmount,out var birthday))throw new ArgumentException("Проверьте суммы подарков.");
        if(!ui.Confirm("Приветственный подарок получат только новые клиенты. День рождения: один подарок за год; 29 февраля → 28 февраля. Проверка пропусков: день рождения и следующие 6 дней, начиная с даты включения функции. Сохранить?","Правила подарков"))return;
        await marketing.SaveRulesAsync(WelcomeEnabled,welcome,ParseDays(WelcomeUnlimited,WelcomeDays),BirthdayEnabled,birthday,ParseDays(BirthdayUnlimited,BirthdayDays));ApplyGiftRules(await marketing.GetRulesAsync());
        await operations.ProcessBirthdaysAsync();await LoadGiftsCore();Changes=new(await settings.HistoryAsync());Status="Подарочные правила сохранены. Выданные подарки записаны в историю.";
    });
    private static int? ParseDays(bool unlimited,string text)=>unlimited?null:int.TryParse(text,out int days)?days:throw new ArgumentException("Срок должен быть целым числом дней.");
    [RelayCommand] private Task CheckBirthdaysAsync()=>Run(async()=>{int count=await operations.ProcessBirthdaysAsync();await LoadGiftsCore();Status=$"Проверка завершена. Новых подарков: {count}.";});
    private async Task LoadGiftsCore()
    {
        var rows=await analytics.HistoryAsync(PeriodStart,PeriodEnd,giftsOnly:true);int offset=(await settings.GetAsync()).UtcOffsetMinutes;
        GiftRows=new(rows.Where(x=>x.TransactionType is TransactionType.WelcomeGift or TransactionType.BirthdayGift).Select(x=>ToRow(x,offset)));
    }
    [RelayCommand] private Task RefreshGiftsAsync()=>Run(LoadGiftsCore);
    [RelayCommand] private Task SaveProfileAsync()=>Run(async()=>{await profiles.SaveAsync(StoreName,BonusUnit,Accent,LogoBytes);await branding.RefreshAsync();Status="Оформление сохранено и применено.";});
    [RelayCommand] private Task ResetProfileAsync()=>Run(async()=>{
        if(!ui.Confirm("Вернуть стандартное название, цвет, название бонусов и убрать логотип?","Стандартное оформление"))return;
        var p=new StoreProfile();await profiles.SaveAsync(p.StoreName,p.BonusUnit,p.AccentKey,null);StoreName=p.StoreName;BonusUnit=p.BonusUnit;Accent=p.AccentKey;LogoBytes=null;await branding.RefreshAsync();Status="Стандартное оформление восстановлено.";
    });
    [RelayCommand] private void RemoveLogo(){LogoBytes=null;Status="Логотип удалён из предпросмотра. Нажмите «Сохранить оформление».";}
    public void ChooseLogo(byte[] bytes)
    {
        if(!StoreProfileService.ValidLogoHeader(bytes)||BrandingService.DecodeLogo(bytes) is null)throw new ArgumentException("Не удалось прочитать PNG/JPG. Размер до 2 МБ, разрешение до 4096×4096.");LogoBytes=bytes;Status="Логотип выбран. Нажмите «Сохранить оформление».";
    }
    [RelayCommand] private Task TodayAsync()=>SelectPeriod(0);
    [RelayCommand] private Task WeekAsync()=>SelectPeriod(6);
    [RelayCommand] private Task MonthAsync()=>SelectPeriod(29);
    private Task SelectPeriod(int days)=>Run(async()=>{var rules=await settings.GetAsync();PeriodEnd=ShopCalendar.Local(clock.GetUtcNow().UtcDateTime,rules.UtcOffsetMinutes).Date;PeriodStart=PeriodEnd.AddDays(-days);await LoadDashboardCore();});
    [RelayCommand] private Task RefreshReportAsync()=>Run(LoadDashboardCore);
    private async Task LoadDashboardCore()
    {
        await operations.ProcessExpirationsAsync();await operations.ProcessBirthdaysAsync();Report=await analytics.ReportAsync(PeriodStart,PeriodEnd);
        decimal max=Report.Daily.Select(x=>Math.Max(Math.Abs(x.Issued),Math.Abs(x.Redeemed))).DefaultIfEmpty(0).Max();
        // График на больших периодах группируется по месяцам, всегда из реальных проводок.
        var points=Report.Daily.Select(x=>(Day:(PeriodEnd-PeriodStart).TotalDays>60?new DateTime(x.Day.Year,x.Day.Month,1):x.Day,x.Issued,x.Redeemed)).GroupBy(x=>x.Day).Select(g=>new DailyBonus(g.Key,g.Sum(x=>x.Issued),g.Sum(x=>x.Redeemed))).ToList();
        max=points.Select(x=>Math.Max(Math.Abs(x.Issued),Math.Abs(x.Redeemed))).DefaultIfEmpty(0).Max();
        Chart=new(points.Select(x=>new ChartBar(x.Day.ToString((PeriodEnd-PeriodStart).TotalDays>60?"MM.yyyy":"dd.MM"),x.Issued,x.Redeemed,max==0?0:(double)(Math.Abs(x.Issued)/max*230m),max==0?0:(double)(Math.Abs(x.Redeemed)/max*230m))));
    }
    [RelayCommand] private Task RefreshClientsAsync()=>Run(LoadClientsCore);
    private async Task LoadClientsCore()
    {
        if(!int.TryParse(NewDays,out int n)||!int.TryParse(ActiveDays,out int a)||!int.TryParse(InactiveDays,out int i))throw new ArgumentException("Периоды сегментов задаются в днях.");
        await operations.ProcessExpirationsAsync();ClientRows=new(await analytics.SegmentsAsync(Segment,ClientQuery,n,a,i));
    }
    [RelayCommand] private Task EditClientAsync()=>Run(async()=>{
        if(SelectedClient is null)throw new ArgumentException("Выберите клиента.");
        var found=(await operations.GetSummaryAsync(SelectedClient.Id)).Customer;
        var input=ui.EditCustomer(found);if(input is null)return;await customerService.UpdateAsync(found.Id,input.Name,input.Phone,input.Note,input.BirthDay,input.BirthMonth,input.BirthYear);await LoadClientsCore();Status="Карточка сохранена.";
    });
    [RelayCommand] private Task RefreshOperationsAsync()=>Run(LoadOperationsCore);
    private async Task LoadOperationsCore()
    {
        int? customerId=null;if(!string.IsNullOrWhiteSpace(OperationClientId)){if(!int.TryParse(OperationClientId,out int id))throw new ArgumentException("ID клиента должен быть числом.");customerId=id;}
        TransactionType? type=OperationFilter switch{"Начисления"=>TransactionType.Earn,"Списания"=>TransactionType.Redeem,"Приветственные подарки"=>TransactionType.WelcomeGift,"Дни рождения"=>TransactionType.BirthdayGift,"Сгорания"=>TransactionType.Expiration,"Отмены"=>TransactionType.Cancellation,"Корректировки"=>TransactionType.Correction,_=>null};
        int offset=(await settings.GetAsync()).UtcOffsetMinutes;OperationRows=new((await analytics.HistoryAsync(PeriodStart,PeriodEnd,type,customerId)).Select(x=>ToRow(x,offset)));
    }
    private static OwnerHistoryRow ToRow(LoyaltyTransaction x,int offset)=>new(x.Id,x.CustomerId,ShopCalendar.Local(x.Timestamp,offset),x.Comment??"Бонусная операция",x.Amount,x.BalanceAfter,x.Actor??"До версии 1.1",x.CampaignName??"—",x.GiftOccasionYear is >0?x.GiftOccasionYear.ToString()!:"—");
}
public sealed record CampaignRow(Campaign Source,string Name,DateTime Starts,DateTime Ends,decimal Multiplier,string State);
public sealed record AccentOption(string Key,string Name);
public sealed record ChartBar(string Label,decimal Issued,decimal Redeemed,double IssueWidth,double RedeemWidth);
public sealed record OwnerHistoryRow(long Id,int CustomerId,DateTime Time,string Description,decimal Amount,decimal Balance,string Actor,string Campaign,string GiftYear);
