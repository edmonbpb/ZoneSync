# ZoneSync v2.1 — دکمه‌های Exit / Stop / Start (فقط MainForm.cs)

قاعده v2 بدون تغییر: VPN خاموش = هیچ تغییر تنظیمی؛ Restore وجود ندارد.

## تغییرات لازم در MainForm.cs (ایجنت ۲؛ فایل‌های دیگر دست نخورند)

### ۱. وضعیت اجرا (flag)
- فیلد `private volatile bool _stopped;` (پیش‌فرض false = در حال اجرا).
- همه تایمرهای چرخه‌ای (_vpnTimer، _pollTimer): در handler، اول خط اگر _stopped → return (بدون PollOnce/RunCycle). تایمر ساعت زنده می‌تواند کار کند (فقط نمایش).
- دکمه «Sync now» و آیتم Tray «همگام‌سازی اکنون» وقتی _stopped است → نادیده گرفته شود (یا بالون کوتاه «متوقف شده است»). ساده‌ترین: اگر _stopped return.
- شروع برنامه: _stopped=false (مثل v2).

### ۲. دکمه‌ها (داخل فرم، زیر چک‌باکس‌ها یا کنار Sync now)
سه دکمه با متن انگلیسی ساده (فونت WinForms فارسی در رشته مشکلی ندارد ولی برای ثابت‌بودن از انگلیسی استفاده کن):
- `Start` — شروع/ازسرگیری مانیتورینگ: _stopped=false؛ تایمرها Start؛ چرخه فوری اجرا شود (PollOnce/RunCycle مثل دکمه Sync now)؛ متن دکمه Stop فعال، Start غیرفعال.
- `Stop` — توقف مانیتورینگ: _stopped=true؛ هر دو تایمر چرخه‌ای Stop؛ لیبل وضعیت: «Stopped — monitoring paused. No settings will be changed.»؛ آیکون Tray خاکستری؛ متن دکمه‌ها جابه‌جا (Stop غیرفعال، Start فعال).
- `Exit` — خروج کامل: _forceExit=true؛ NotifyIcon.Dispose()/Visible=false؛ Close() و Application.Exit() (مثل خروج فعلی از Tray در v2).
وضعیت اولیه: Start غیرفعال، Stop فعال (چون هنگام اجرا مانیتورینگ روشن است).

### ۳. منوی Tray هم همگام شود
- آیتم‌های «Start» و «Stop» به منوی راست‌کلیک آیکون اضافه شود (با تنظیم Enabled برعکس همدیگر، همان منطق دکمه‌ها).
- آیتم‌های موجود «باز کردن / همگام‌سازی اکنون / خروج» باقی بمانند.

### ۴. ممنوع
- هیچ تغییری در Core.cs، WindowsRegion.cs، WindowsTime.cs، VpnDetector.cs، Program.cs، build.ps1 نده.
- تایمر ساعت (نمایش زمان) نباید متوقف شود.
- build اجرا نکن؛ کنترلر build و تست می‌کند.
