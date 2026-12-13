# ZoneSync v3.0 — Smart Blacklist (قرارداد مشترک؛ همه ایجنت‌ها این را می‌خوانند)

قوانین غیرقابل نقض (بالاتر از هر قرارداد دیگر):
1. برنامه هرگز اتصال VPN را قطع/مسدود نمی‌کند. بلک‌لیست فقط جلوی تغییر TimeZone/Region ویندوز را می‌گیرد.
2. VPN خاموش = هیچ تغییر تنظیمی (مثل v2). Restore وجود ندارد.
3. قبل از هر اعمال SetZone/SetRegion، بلک‌لیست بررسی شود. اگر match → توقف و هشدار تعاملی.
4. بستن هشدار با ×/Cancel = پاسخ No (بدون تغییر، بدون حذف از لیست).
5. تیک «حذف از بلک‌لیست» فقط همراه Yes اثر دارد.
6. پاسخ Yes فقط برای همان کلید اتصال (ip|country|city|iana) معتبر است؛ اگر سرور عوض شد هشدار قبلی باطل است و قبل از اعمال، موقعیت فعلی دوباره اعتبارسنجی شود.

## فایل‌ها و مالکیت
| فایل | مالک |
|---|---|
| `Blacklist.cs` | ایجنت ۱ (جدید) |
| `Core.cs` | ایجنت ۱ (فقط اضافه‌کردن فیلدها به AppSettings؛ بقیه دست نخورده) |
| `BlacklistWarningForm.cs` | ایجنت ۲ (جدید) |
| `BlacklistManageForm.cs` | ایجنت ۲ (جدید) |
| `MainForm.cs` | ایجنت ۲ (گیت بلک‌لیست + دکمه‌ها + منوی Tray) |
| `Program.cs` | ایجنت ۲ (اگر لازم شد؛ مثلاً آرگومان تست) |
| `build.ps1` | کنترلر (به‌روزرسانی لیست فایل‌ها) |
| `VpnDetector.cs, WindowsTime.cs, WindowsRegion.cs` | دست نخورده |

build را ایجنت‌ها اجرا نمی‌کنند؛ کنترلر با csc کامپایل می‌کند. فقط System.* فریم‌ورک؛ Tanpa ایموجی در WinForms strings.

## API قرارداد (namespace `ZoneSync`)

### Blacklist.cs
```csharp
public enum BlacklistKind { Country, City, TimeZone }
public class BlacklistEntry {
    public string Kind;        // "Country"|"City"|"TimeZone"
    public string CountryCode; // ISO2 برای Country/City (برای City و Country لازم)
    public string City;        // فقط City (نام انگلیسی شهر از IpInfo.City)
    public string Iana;        // فقط TimeZone (IANA)
    public string AddedAt;     // ISO8601 UTC
    public string DisplayText(); // برای نمایش در فرم‌ها (متن ساده)
}
public static class BlacklistStore {
    public static string DefaultPath(); // <exe dir>\blacklist.json
    public static List<BlacklistEntry> Load(string path); // خطا/نبود -> لیست خالی (هرگز throw)
    public static bool Save(string path, IEnumerable<BlacklistEntry> entries); // اتمی: فایل موقت + replace؛ خطا false
    public static List<BlacklistEntry> LoadDefault();
    public static bool SaveDefault(IEnumerable<BlacklistEntry> entries);
}
public static class BlacklistMatcher {
    public class Result {
        public bool IsBlocked;
        public List<BlacklistEntry> Matches = new List<BlacklistEntry>();
        public string ConnectionKey; // ip|countryCode|city|iana
    }
    // info==null -> IsBlocked=false. مقایسه‌ها OrdinalIgnoreCase.
    // Country: info.CountryCode == entry.CountryCode
    // City: info.CurrencyCode==entry.CountryCode و info.City==entry.City
    // TimeZone: info.IanaTimeZone == entry.Iana
    public static Result Evaluate(IpInfo info, IEnumerable<BlacklistEntry> entries);
}
```
حذف تکراری هنگام Save/افزودن: یکسان‌سازی روی (Kind, CountryCode, City, Iana) با OrdinalIgnoreCase.

### Core.cs — AppSettings اضافات (فقط این‌ها)
```csharp
public bool BlacklistEnabled = true;   // [DataMember]
```
بقیه AppSettings همان v2.2 (بدون Restore/Original).

### BlacklistWarningForm.cs (ایجنت ۲)
فرم اختصاصی (نه MessageBox):
```csharp
public class BlacklistWarningForm : Form {
    public class Decision {
        public bool Allowed;                       // Yes=true, No/Cancel/×=false
        public List<BlacklistEntry> RemoveOnAllow; // فقط وقتی Allowed و تیک‌ها زده شده
        public string ConnectionKey;
    }
    public BlacklistWarningForm(IpInfo info, BlacklistMatcher.Result match, string vpnAppName);
    public Decision Result { get; private set; }
}
```
- کنترل‌ها: لیبل‌ها (کشور/شهر/IANA از info؛ نام اپ VPN اگر بود؛ فهرست Matches به‌صورت CheckBox هم‌نام هر entry با متن `Remove this entry (Country: DE)` و پیش‌فرض **همه خاموش**)، دو دکمه `Yes, Continue` و `No, Don't Sync`.
- Text فرم: `ZoneSync - Blacklisted location`. StartPosition CenterParent. TopMost=true (تا هشدار دیده شود) ولی modal با ShowDialog.
- × فرم / Escape → Result.Allowed=false (پیش‌فرض سازنده). دکمه‌ها DialogResult مناسب ست کنند.
- اندازه حدود 520x360، فونت سیستم؛ هیچ ایموجی.

### BlacklistManageForm.cs (ایجنت ۲)
فرم مدیریت:
- لیست ListBox/ListView ساده از entries فعلی (DisplayText) + دکمه‌های Remove Selected / Clear All (با تأیید MessageBox YesNo ساده — اینجا مجاز است چون هشدار بلک‌لیست نیست).
- افزودن: سه ComboBox/ورودی متنی آزاد برای CountryCode (دو حرف ISO)، City (+ CountryCode همراه)، IANA — با اعتبارسنجی حداقلی و دکمه Add. برای راحتی یک دکمه `Add Current VPN Location` که از یک IpInfo که MainForm پاس می‌دهد هر سه نوع قابل انتخاب را می‌سازد (سه چک‌باکس: کشور/شهر/تایم‌زون؛ پیش‌فرض هر دو روشن اگر مقدار موجود باشد).
- سازنده: `BlacklistManageForm(List<BlacklistEntry> entries, IpInfo currentInfo)` — خروجی نهایی با پراپرتی `public List<BlacklistEntry> ResultEntries` (MainForm ذخیره می‌کند).
- دکمه Close. هیچ تغییری در فایل بلک‌لیست از داخل این فرم (فقط داده برمی‌گرداند).

### MainForm.cs — گیت بلک‌لیست (قلب کار)
1. فیلدها: `private List<BlacklistEntry> _blacklist = new ...;` در لود از BlacklistStore.LoadDefault()، `private string _tempAllowKey = null;` (مجوز موقت)، `private BlacklistMatcher.Result _lastBlock;`
2. در چرخه Connected بعد از دریافت IpInfo و **قبل از** MismatchEvaluator و هر SetZone/SetRegion:
   - تازه‌سازی `_blacklist` از LoadDefault() (ارزان و تازه است؛ فایل کوچک). اگر !settings.BlacklistEnabled → رد شو.
   - `var bm = BlacklistMatcher.Evaluate(info, _blacklist);` اگر !bm.IsBlocked → `_tempAllowKey=null` (پاک‌شدن وقتی سرور دیگر مجاز است)، ادامه عادی.
   - اگر bm.IsBlocked:
     - اگر bm.ConnectionKey == _tempAllowKey → مجوز موقت معتبر: ادامه به همگام‌سازی عادی (ولی هشدار تکرار نده).
     - در غیر این صورت: **توقف همگام‌سازی** — آیکون Tray قرمز، لیبل وضعیت «Blacklisted location — synchronization paused»، هیچ SetZone/SetRegion.
       - هشدار: اگر فرم هشدار در حال نمایش نیست (فیلد _warnShowing) → BlacklistWarningForm را **روی UI thread با ShowDialog** نمایش بده (در چرخه پس‌زمینه هستیم؛ با Invoke اجرا شود). اگر فرم از قبل باز است، دوباره باز نکن.
       - بعد از بستن فرم: `dec = form.Result`.
         - اگر dec.Allowed:
           - **اعتبارسنجی مجدد اتصال**: IpLocator.GetCurrent() را دوباره بگیر؛ اگر null یا ConnectionKey جدید != bm.ConnectionKey → تصمیم باطل؛ هیچ تغییری نده؛ برگرد (چرخه بعدی موقعیت جدید را بررسی می‌کند).
           - اگر dec.RemoveOnAllow پر است → آن entries دقیقاً را از _blacklist حذف کن و BlacklistStore.SaveDefault(_blacklist).
           - `_tempAllowKey = bm.ConnectionKey;` ست کن و این چرخه از همین‌جا به همگام‌سازی عادی ادامه بده (MismatchEvaluator و اعمال‌های v2 روی همین info).
         - اگر !dec.Allowed → متوقف بمان؛ `_lastBlock=bm` ذخیره کن (برای Review)؛ برگرد.
3. حالت‌های قطع VPN طبق v2: اگر State!=Connected شد → `_tempAllowKey=null` (مجوز موقت باطل)، هیچ تغییر تنظیمی.
4. دکمه/منوهای جدید در فرم و Tray:
   - دکمه `Manage Blacklist` کنار دکمه‌های v2.1 (Start/Stop/Exit/Sync now): فرم مدیریت را باز کن؛ بعد از بسته‌شدن اگر ResultEntries فرق کرد → ذخیره و _tempAllowKey=null (قوانین عوض شده).
   - آیتم Tray: `Manage Blacklist` و `Review Blacklist Warning` (دومی فقط وقتی _lastBlock پر و هنوز مسدود است فعال؛ کلیک → همان هشدار با _lastBlock/_info فعلی را دوباره نشان بده و همان منطق Yes/No را اعمال کن).
   - اگر _stopped است: این دکمه‌ها کار کنند ولی هیچ همگام‌سازی‌ای انجام نشود (همان گیت _stopped موجود).
5. Sync Now نباید بلک‌لیست را دور بزند: چون گیت قبل از اعمال است و در هر چرخه یکسان اجرا می‌شود، خودبه‌خود پوشش داده می‌شود — مطمئن شو مسیر Sync now هم از همین چرخه می‌گذرد.

### Program.cs
- `--selftest` همان خروجی v2.2 + فیلد `blacklistCount` (تعداد entries از LoadDefault). تغییر دیگری لازم نیست.

## قواعد کلی
- هرگز اتصال VPN را دست نزن (هیچ Process.Kill/adapter disable و امثالهم).
- همه خطاها try/catch و اسکیپ چرخه؛ هرگز کرش.
- فایل blacklist.json خراب → Load خالی برنگردان بلافاصله overwrite نکن: اگر JSON خراب بود Load خالی می‌دهد ولی Save فقط وقتی صدا زده می‌شود که کاربر چیزی را تغییر/حذف کرده باشد.
