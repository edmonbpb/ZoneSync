# ZoneSync v2.0 — قرارداد فنی مشترک (همه ایجنت‌ها این را می‌خوانند؛ CONTRACT.md قدیمی باطل است)

قانون بالاتر از همه: **وقتی VPN خاموش است، برنامه هیچ تنظیمی از ویندوز تغییر نمی‌دهد** — نه TimeZone، نه Region، نه ساعت. «Restore on Disconnect» کاملاً حذف شده. فقط وقتی نتیجه تشخیص قطعی «Connected» باشد اجازه اعمال وجود دارد.

## فایل‌ها و مالکیت
| فایل | مالک | توضیح |
|---|---|---|
| `Core.cs` | ایجنت ۱ | IpInfo/IpLocator/ZoneMapper/AppSettings (به‌روزرسانی‌شده) |
| `WindowsRegion.cs` | ایجنت ۱ (جدید) | خواندن/نوشتن Country-Region ویندوز |
| `WindowsTime.cs` | ایجنت ۱ | SetZone/SyncClock/IsDryRun (دست نخورده، مگر نیاز کوچک) |
| `VpnDetector.cs` | ایجنت ۲ (بازنویسی) | وضعیت دقیق اتصال |
| `MainForm.cs` | ایجنت ۲ (بازنویسی) | منطق حالت‌ها، هشدارها، آیکون رنگی، UI مقایسه‌ای |
| `Program.cs` | ایجنت ۲ (به‌روزرسانی) | `--selftest` + احتمالاً `--regiontest` |
| `build.ps1` | کنترلر | csc.exe، بدون تغییر لازم (فقط اگر لازم شد) |

build را ایجنت‌ها اجرا نمی‌کنند؛ کنترلر کامپایل و تست می‌کند.

## API قرارداد (namespace `ZoneSync`)

### Core.cs — AppSettings (به‌روزرسانی)
فیلدهای قبلی ب325 `RestoreOnDisconnect` و `OriginalZoneId` حذف شوند (حذف از کد؛ در JSON اگر بودند نادیده گرفته شوند).
فیلدهای جدید:
```csharp
public bool CheckRegion = true;        // بررسی Country or Region ویندوز
public bool AutoFixRegion = true;      // اصلاح خودکار Region
public bool WarnMismatch = true;       // هشدار اجباری هنگام عدم تطابق
public int VpnCheckSeconds = 3;        // بررسی محلی وضعیت اتصال VPN
// فیلدهای قبلی که می‌مانند:
public bool AutoDetect = true;
public bool AutoApply = true;          // اصلاح خودکار TimeZone
public bool RunOnStartup = false;
public bool Notifications = true;
public int PollSeconds = 30;           // بررسی مجدد IP/موقعیت
public int StableSeconds = 5;
```
Load/Save با DataContractJsonSerializer؛ DefaultPath() همان قبلی. فیلد حذف‌شده در JSON ورودی نادیده گرفته شود.

### WindowsRegion.cs (جدید)
```csharp
public static class WindowsRegion {
    // خواندن: رجیستری HKCU\Control Panel\International\Geo  مقدار Name (کد ISO کشور، مثلا "US")
    // اگر نبود/خطا -> null
    public static string Get();            // ISO2 کشور یا null
    // نوشتن: همان کلید، SetValue("Name", iso2, String)
    // DryRun: اگر WindowsTime.IsDryRun -> Debug.WriteLine و true
    public static bool Set(string iso2);
}
```

### VpnDetector.cs — بازنویسی کامل
```csharp
public enum VpnState { Disconnected, Connecting, Uncertain, Connected }
public class VpnStatus {
    public VpnState State;
    public string AppName;   // نام process VPN اگر بود
    public string Method;    // process|adapter|proxy|ip-change|none
}
public static class VpnDetector {
    public static VpnStatus Detect(string previousIp);
    // state Connected فقط در این شرایط:
    //  (process شناخته‌شده فعال) و (adapter تونل Up یا proxy روشن یا ip نسبت به previousIp تغییر کرده)
    // process تنها -> Uncertain (باز بودن برنامه کافی نیست!)
    // adapter تونل Up تنها -> Connected (Method=adapter)
    // proxy روشن تنها -> Uncertain (مگر IP تغییر هم باشد)
    // هیچ‌کدام -> Disconnected
    // Connecting: وقتی process هست ولی هنوز adapter/proxy/ip-change نیامده و previousIp خالی است
    // همه با try/catch؛ هرگز throw نکن.
}
```
قابل قبول: پردازش‌های شناخته‌شده همان لیست v1 (v2ray, hiddify, nekoray, clash, sing-box, xray, wireguard, openvpn, protonvpn, nordvpn, expressvpn).

### MainForm.cs — منطق حالت‌ها (قلب v2)
چرخه اصلی:
1. هر VpnCheckSeconds (پیش‌فرض ۳ ثانیه، تایمر جدا): فقط بررسی محلی `VpnDetector.Detect(prevIp)` — بدون درخواست شبکه به IpLocator مگر حالت Connected شده باشد.
2. حالت Disconnected/Uncertain: **هیچ اعمال تنظیمی**. اگر قبلاً Connected بود و الان Disconnected شد: فقط وضعیت UI «VPN خاموش — برنامه در انتظار» setters شود؛ نه تغییر Zone نه Region.
3. حالت Connected (و AutoDetect روشن): اگر IpInfo تازه نداریم یا PollSeconds گذشته: IpLocator.GetCurrent() → اگر null، چرخه را رد کن (Network Error در UI).
4. ارزیابی تطابق (`MismatchEvaluator` داخل MainForm یا فایل جدا نمی‌تواند — پس داخل MainForm یک کلاس static):
```csharp
static class MismatchEvaluator {
    // ipCountryIso2 / ipIana / ipOffsetSeconds از IpInfo
    // نتیجه:
    public class Result { public bool ZoneMismatch; public bool RegionMismatch; public bool AnyMismatch; public string TargetWindowsZoneId; }
    public static Result Evaluate(IpInfo info, string currentZoneId, string currentRegionIso2, AppSettings s);
}
```
   - ZoneMismatch: TargetWindowsZoneId != null و != currentZoneId (و AutoApply برای فیکس؛ ولی ارزیابی مستقل از AutoApply)
   - RegionMismatch: CheckRegion روشن و currentRegionIso2 != info.CountryCode (و CountryCode خالی نباشد)
5. هشدار (WarnMismatch روشن): اگر AnyMismatch → بالون نوتیفیکیشن «عدم هماهنگی» با جزئیات (کشور VPN در برابر سیستم، زون هدف در برابر فعلی) + آیکون Tray قرمز. ضد اسپم: هر عدم تطابق فقط یک‌بار تا وقتی تغییر نکرده اعلان شود (کلید هشدار = ترکیب targetZone|region|ip).
6. اصلاح خودکار (فقط وقتی State==Connected تأییدشده و AutoApply/AutoFixRegion):
   - اگر ZoneMismatch و AutoApply → WindowsTime.SetZone(target) → اگر موفق SyncClock()
   - اگر RegionMismatch و AutoFixRegion → WindowsRegion.Set(info.CountryCode)
   - بعد از اعمال: ارزیابی مجدد → اگر دیگر mismatch نیست: آیکون سبز + بالون موفقیت «هماهنگ شد» (یک‌بار)؛ اگر هنوز هست: آیکون قرمز باقی بماند (هشدار شکست در صورت خطای Set).
   - پایداری: قبل از اولین اعمال، IP باید StableSeconds پایدار مانده باشد (همان منطق v1).
7. آیکون Tray رنگی: بدون هیچ فایل خارجی، با تولید Bitmap در حافظه (Graphics.FillEllipse) و تبدیل به Icon:
   - خاکستری Disconnected، سبز هماهنگ، قرمز mismatch، زرد در حال بررسی/اصلاح، نارنجی Uncertain، آبی در حال به‌روزرسانی IP (حالت گذرا).
8. UI مقایسه‌ای: جدول/لیبل‌های «VPN» در برابر «سیستم»: کشور، منطقه زمانی IANA/Windows، UTC Offset، و وضعیت هر کدام (🟢/🔴 متنی «هماهنگ/ناهماهنگ» — ایموجی در WinForms فونت قدیمی ریسک دارد؛ از متن فارسی/انگلیسی استفاده کن).
9. چک‌باکس‌های جدید: CheckRegion، AutoFixRegion، WarnMismatch. **RestoreOnDisconnect حذف شود** (از UI و منطق). فیلد OriginalZoneId دیگر نوشته/خوانده نشود.
10. بستن با × → Hide به Tray (همان v1). خروج فقط از منوی Tray.

### Program.cs
- `--selftest`: همان خروجی v1 (ip,country,city,iana,windowsZone,currentZone) + اضافه کردن `region` (WindowsRegion.Get()) و `vpnState` (VpnDetector.Detect(null).State) در JSON.
- `--dryrun` به‌عنوان آرگومان هم WindowsTime.IsDryRun=true کند (علاوه بر env).
- بقیه مثل v1 (Mutex، STA، Run MainForm).

## قواعد کلی
- فقط System.* موجود در csc فریم‌ورک (بدون NuGet). بدون ایموجی در رشته‌های WinForms (ممکن است به صورت مربع دیده شوند) — متن ساده.
- هرگز روی خطای شبکه/رجیستری کرش نکن؛ چرخه اسکیپ شود.
- کامنت کوتاه. نام‌ها دقیقاً طبق این قرارداد.
