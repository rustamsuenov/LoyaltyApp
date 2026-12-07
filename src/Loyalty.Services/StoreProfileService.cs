using Loyalty.Core.Models;
using Loyalty.Data;
using Microsoft.EntityFrameworkCore;
namespace Loyalty.Services;
public sealed class StoreProfileService(IDbContextFactory<LoyaltyDbContext> factory,DatabaseGate gate,AccessService access,TimeProvider clock)
{
    public static readonly string[] Accents=["forest","blue","slate","plum"];
    public async Task<StoreProfile> GetAsync()
    {
        using var lease=await gate.EnterAsync();await using var db=await factory.CreateDbContextAsync();return await db.StoreProfiles.AsNoTracking().SingleAsync();
    }
    public async Task SaveAsync(string name,string unit,string accent,byte[]? logo)
    {
        if(string.IsNullOrWhiteSpace(name)||name.Trim().Length>100||string.IsNullOrWhiteSpace(unit)||unit.Trim().Length>30||!Accents.Contains(accent))throw new ArgumentException("Название: 1–100 символов, единица бонусов: 1–30. Выберите цвет из списка.");
        if(logo is not null&&!ValidLogoHeader(logo))throw new ArgumentException("Логотип должен быть PNG/JPG размером до 2 МБ.");
        using var lease=await gate.EnterAsync();await using var db=await factory.CreateDbContextAsync();var actor=await access.RequireAsync(db,true);
        var p=await db.StoreProfiles.SingleAsync();p.StoreName=name.Trim();p.BonusUnit=unit.Trim();p.AccentKey=accent;p.Logo=logo;
        db.AuditEntries.Add(new AuditEntry{Timestamp=clock.GetUtcNow().UtcDateTime,Actor=actor.Login,Action=$"Оформление магазина: {p.StoreName}; единица {p.BonusUnit}; цвет {accent}; логотип {(logo is null?"нет":"загружен")}"});await db.SaveChangesAsync();
    }
    public static bool ValidLogoHeader(byte[] data)
    {
        if(data.Length is <24 or >2_097_152)return false;
        static bool Dimensions(int w,int h)=>w is >0 and <=4096 && h is >0 and <=4096;
        if(data.AsSpan(0,8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}))
        {
            if(!data.AsSpan(12,4).SequenceEqual("IHDR"u8))return false;
            return Dimensions(System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(16,4)),System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(20,4)));
        }
        if(data[0]!=255||data[1]!=216)return false;
        int position=2;
        while(position+4<=data.Length)
        {
            if(data[position++]!=255)return false;
            while(position<data.Length&&data[position]==255)position++;
            if(position>=data.Length)return false;int marker=data[position++];
            if(marker is 0xD9 or 0xDA)return false;
            if(marker is 0xD8 or 0x01 or >=0xD0 and <=0xD7)continue;
            if(position+2>data.Length)return false;
            int length=(data[position]<<8)|data[position+1];if(length<2||position+length>data.Length)return false;
            if(marker is 0xC0 or 0xC1 or 0xC2 or 0xC3 or 0xC5 or 0xC6 or 0xC7 or 0xC9 or 0xCA or 0xCB or 0xCD or 0xCE or 0xCF)
            { if(length<8)return false;return Dimensions((data[position+5]<<8)|data[position+6],(data[position+3]<<8)|data[position+4]); }
            position+=length;
        }
        return false;
    }
}
