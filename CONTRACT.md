# ZoneSync — قرارداد فنی مشترک (همه ایجنت‌ها این فایل را می‌خوانند)

هدف: برنامه ویندوز که تغییر VPN/IP عمومی را تشخیص دهد و TimeZone ویندوز را با منطقه زمانی IP همگام کند.

## محیط build (قطعی، تغییر ندهید)
- دات‌نت SDK روی سیستم نیست. کامپایل با csc.exe فریم‌ورک:
  `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`
- خروجی: `ZoneSync.exe` (WinForms، نیازمند Administrator — manifest سطح requireAdministrator)
- فایل build: `build.ps1` در ریشه پروژه؛ خودش csc را صدا می‌زند. ایجنت‌ها build اجرا نمی‌کنند.

## ساختار فایل‌ها (مجموعه‌های مجزا — هر ایجنت فقط فایل‌های خودش)
| فایل | مالک |
|---|---|
| `Core.cs` | ایجنت ۱ |
| `WindowsTime.cs` | ایجنت ۱ |
| `VpnDetector.cs` | ایجنت ۲ |
| `MainForm.cs` | ایجنت ۲ |
| `Program.cs` | ایجنت ۲ |
| `build.ps1` | کنترلر |
| `CONTRACT.md` | کنترلر |

## API قرارداد (namespace: `ZoneSync`)

### Core.cs
```csharp
public class IpInfo {
    public string Ip, Country, CountryCode, Region, City, IanaTimeZone, Org;
    public int OffsetSeconds; // utc offset ثانیه
    public bool IsDst;
}
public static class IpLocator {
    // ترتیب منابع: ipwho.is → ipapi.co (رایگان، بدون key)
    // خروجی null در صورت خطای شبکه. تایم‌اوت 10s.
    public static IpInfo GetCurrent();
    public static IpInfo Lookup(string ip); // برای تست
}
public static class ZoneMapper {
    // IANA → Windows TimeZone Id. اول جدول نگاشت داخلی (حداقل 60 منطقه پرکاربرد)،
    // سپس fallback: جستجو در TimeZoneInfo.GetSystemTimeZones() بر اساس Offset جاری + تطبیق کشور اگر ممکن بود.
    public static string ToWindowsId(string iana, IpInfo info);
    public static string CurrentWindowsZoneId();
}
public class AppSettings {
    public bool AutoDetect = true;      // تشخیص خودکار
    public bool AutoApply = true;       // تغییر خودکار TimeZone
    public bool RestoreOnDisconnect = true;
    public bool RunOnStartup = false;
    public bool Notifications = true;
    public string OriginalZoneId = null; // اولین TimeZone قبل از اولین تغییر
    public int PollSeconds = 30;
    public int StableSeconds = 5;       // پایداری اتصال قبل از اعمال
    // Load/Save JSON در کنار exe: settings.json (DataContractJsonSerializer)
    public static AppSettings Load(string path);
    public void Save(string path);
}
```

### WindowsTime.cs
```csharp
public static class WindowsTime {
    public static string GetCurrentZoneId();            // TimeZoneInfo.Local.Id
    public static bool SetZone(string windowsId);       // از طریق tzutil /s "<id>" — نیازمند ادمین؛ false در خطا
    public static bool SyncClock();                     // w32tm /resync /force (خطا بازیابی‌پذیر)
    public static bool IsDryRun;                        // اگر true: فقط لاگ، بدون تغییر واقعی (برای تست)
}
```
- در DryRun، SetZone فقط `Debug.WriteLine` و true برمی‌گرداند.

### VpnDetector.cs
```csharp
public class VpnStatus {
    public bool IsVpnLikely;
    public string AppName;    // نام برنامه VPN اگر شناخته شد، وگرنه null
    public string Method;     // "process"|"adapter"|"proxy"|"ip-change"|"unknown"
}
public static class VpnDetector {
    public static VpnStatus Detect(string previousIp);
    // روش‌ها (به ترتیب): ۱) process list نام‌هایKnown: v2rayN,Hiddify,nekoray,clash-verge,
    //    clash,wireguard,openvpn,protonvpn,nordvpn,expressvpn,sing-box,xray
    // ۲) NetworkInterface های Tunnel/فعال غیرلوکال ۳) رجیستری ProxyEnable ویندوز
    // ۴) تغییر IP نسبت به previousIp
}
```

### Program.cs
- `Main(args)`: اگر `--selftest` → IpLocator.GetCurrent() + ZoneMapper را اجرا، نتیجه را JSON در stdout چاپ و exit(0). این چک خودکار کنترلر است.
- اگر متغیر محیطی `ZONESYNC_DRYRUN=1` → `WindowsTime.IsDryRun = true`.
- در غیر این صورت: اجرای WinForms (MainForm) + تک-instance (Mutex).

### MainForm.cs
- WinForms + NotifyIcon (Tray). پنجره اصلی:
  - وضعیت VPN (نام/برچسب)، پرچم کشور (متن CountryCode کافیست، ایموجی نه)، شهر/کشور، IP، ساعت زنده، TimeZone فعلی ویندوز، TimeZone هدف از IP، دکمه «همگام‌سازی اکنون»، چک‌باکس‌های: تشخیص خودکار، تغییر خودکار، بازگشت هنگام قطع VPN، اعلان، اجرا با ویندوز (رجیستری HKCU Run).
- تایمر PollSeconds: IpLocator → اگر IP پایدار ماند (StableSeconds) و ZoneMapper نتیجه داد و با فعلی فرق داشت و AutoApply روشن بود → ذخیره OriginalZoneId (فقط اولین بار) → WindowsTime.SetZone → SyncClock → نوتیفیکیشن Tray.
- هنگام قطع VPN/IP نامعتبر: اگر RestoreOnDisconnect و OriginalZoneId ثبت شده → بازگردانی.
- بستن پنجره = Minimize به Tray (مگر خروج از منوی Tray).
- فونت/ظاهر: استاندارد ویندوزی، بدون کتابخانه خارجی. هیچ پکیج NuGet.

## قواعد کلی
- فقط System.* (WinForms/FD4). بدون Newtonsoft.
- همه فراخوانی‌های شبکه با try/catch و تایم‌اوت؛ خطا = اسکیپ چرخه، هرگز کرش.
- کامنت‌ها فارسی یا انگلیسی کوتاه؛ کد تمیز.
- ساختار namespace یکسان `ZoneSync` در همه فایل‌ها؛ هر فایل مستقل کامپایل‌پذیر با بقیه.
