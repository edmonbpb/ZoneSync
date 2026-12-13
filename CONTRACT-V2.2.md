# ZoneSync v2.2 — پنجره انتخاب هنگام زدن ضربدر (فقط MainForm.cs)

قاعده v2 ثابت: VPN خاموش = هیچ تغییری؛ Restore وجود ندارد. دکمه‌های Start/Stop/Exit نسخه ۲.۱ سر جایشان بمانند.

## تغییر لازم در MainForm.cs

### OnFormClosing — وقتی کاربر روی × فرم کلیک می‌کند
اگر _forceExit == false (یعنی بستن از دکمه × است، نه ExitApp و نه خروج از Tray):
1. ابتدا e.Cancel = true (هیچ‌چیز بسته نشود) و پرامپت نمایش داده شود.
2. دیالوگ با MessageBoxButtons.YesNoCancel و آیکون Question:
   - Title: `ZoneSync`
   - متن: `What do you want to do?` + توضیح کوتاه دو خطی:
     `Yes = Minimize to tray (keep running in background)`
     `No = Exit completely`
     `Cancel = Stay in the app`
   - Yes → Hide() به Tray + بالون «در حال اجرا در پس‌زمینه است» (همان رفتار فعلی v2 هنگام مینیمایز).
   - No → ExitApp() (همان متد v2.1: _forceExit=true، مخفی/Dispose آیکون Tray، Close، Application.Exit).
   - Cancel (یا بستن دیالوگ با ×) → هیچ کاری نکن، فرم سر جایش بماند.
3. اگر _forceExit == true → رفتار فعلی v2/2.1 بدون پرامپت ادامه پیدا کند.

### نکته‌های پیاده‌سازی
- پرامپت فقط یک‌بار در هر بستن با × اجرا شود (حین نمایش دیالوگ، رویداد دوم OnFormClosing نیاید — اگر لازم شد فیلد _closePromptShown).
- ترتیب: e.Cancel=true را قبل از MessageBox ست کن تا فرم Hide نشود/ناپدید نشود؛ بعد از انتخاب Yes/No اکشن را انجام بده.
- MessageBox باید روی همین فرم/رشته UI باشد (Show با owner = this اگر الگوی فعلی پروژه اجازه می‌دهد؛ در غیر این صورت ساده).
- دکمه‌های Start/Stop/Exit و منوی Tray بدون تغییر بمانند.

### ممنوع
- تغییر هیچ فایل دیگری (Core/WindowsRegion/WindowsTime/VpnDetector/Program/build.ps1).
- build اجرا نکن؛ کنترلر build و تست DryRun می‌کند.
