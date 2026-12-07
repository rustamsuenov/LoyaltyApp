using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Loyalty.Core.Models;
using Loyalty.Services;
namespace Loyalty.Wpf.Services;
public sealed class BrandingService(StoreProfileService profiles)
{
    public StoreProfile Current { get; private set; }=new();
    public event Action? Changed;
    public async Task RefreshAsync()
    {
        Current=await profiles.GetAsync();
        var palette=Current.AccentKey switch {"blue"=>("#285E91","#EAF1F9"),"slate"=>("#46556C","#EEF0F4"),"plum"=>("#74507E","#F3EDF5"),_=>("#236750","#EAF4EE")};
        var r=Application.Current.Resources;r["AccentBrush"]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(palette.Item1));r["AccentSoftBrush"]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(palette.Item2));
        r["StoreName"]=Current.StoreName;r["BonusUnit"]=Current.BonusUnit;r["StoreLogo"]=(ImageSource?)DecodeLogo(Current.Logo)??new DrawingImage();Changed?.Invoke();
    }
    public static BitmapSource? DecodeLogo(byte[]? bytes)
    {
        if(bytes is null||!StoreProfileService.ValidLogoHeader(bytes))return null;
        try {using var stream=new MemoryStream(bytes);var decoder=BitmapDecoder.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);var frame=decoder.Frames[0];if(frame.PixelWidth>4096||frame.PixelHeight>4096)return null;frame.Freeze();return frame;}
        catch(Exception ex) when(ex is NotSupportedException or ArgumentException or IOException or System.Runtime.InteropServices.COMException){return null;}
    }
}
