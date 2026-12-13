# ZoneSync v3.0.0 — نسخه و متادیتا (قرارداد کوچک)

هدف: exe دارای نسخه و اطلاعات محصول باشد تا در Release و Properties ویندوز درست دیده شود.

## فایل جدید: `AssemblyInfo.cs` (namespace-less، سطح assembly)
```csharp
using System.Reflection;
using System.Runtime.InteropServices;

[assembly: AssemblyTitle("ZoneSync")]
[assembly: AssemblyDescription("Keeps Windows time zone and region in sync with your VPN location")]
[assembly: AssemblyCompany("edmonbpb")]
[assembly: AssemblyProduct("ZoneSync")]
[assembly: AssemblyCopyright("Copyright (c) 2026 edmonbpb")]
[assembly: ComVisible(false)]
[assembly: AssemblyVersion("3.0.0.0")]
[assembly: AssemblyFileVersion("3.0.0.0")]
[assembly: AssemblyInformationalVersion("3.0.0")]
```
(می‌توانی Guid هم اضافه کنی، اختیاری.)

## فایل `MainForm.cs` — فقط یک تغییر کوچک
عنوان پنجره (Text فرم) شامل نسخه شود:
`ZoneSync v3.0.0` — به‌جای "ZoneSync". اگر جای دیگری هم عنوان ست می‌شود (مثل NotifyIcon.Text) همان را هم `ZoneSync v3.0.0` کن، ولی طول NotifyIcon.Text حداکثر ۶۳ کاراکتر است؛ رعایت کن.

## ممنوع
- هیچ تغییر دیگری در هیچ فایلی (Core/Blacklist/WindowsTime/WindowsRegion/VpnDetector/Program/build.ps1/فرم‌های بلک‌لیست).
- build اجرا نکن؛ کنترلر کامپایل می‌کند.
