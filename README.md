# MeraLang

Fixes text typed in the wrong keyboard layout (Arabic, English, French, Spanish, German, Turkish,
Russian, Persian) and switches the layout. Only layouts installed in Windows are used. A small Windows tray app (C#, WPF, .NET 10) for Windows 10 1809+ and Windows 11.
Offline; typed text is never saved or sent.

> برنامج صغير لويندوز يصحّح النص المكتوب بلغة لوحة مفاتيح خاطئة (عربية، إنجليزية، فرنسية، إسبانية، ألمانية، تركية، روسية، فارسية) ويبدّل
> اللغة تلقائياً. يعمل دون اتصال ولا يحفظ ما تكتبه.

## Downloads

Open the **Actions** tab, pick the latest successful **build** run and look under **Artifacts**.

While testing, there is one download: `MeraLang-<version>-TEST-Setup.exe`, the test installer.
It starts as the Free edition; **Get Pro** simulates a purchase without payment, and **Back to Free**
at the bottom of Settings repeats the journey. Do not distribute it.

The two public files (`MeraLang-setup`, the Free EXE installer, and `MeraLang-store-msixbundle`, the
unsigned bundle for Partner Center) are published when you run the workflow by hand with **full**
ticked, or push a tag such as `v1.0.0`, which also creates a draft GitHub release.

## Before publishing to the Store

1. In Partner Center, reserve the app name and create a **durable** add-on for Pro.
2. Repository *Settings → Secrets and variables → Actions → Variables*: set `MSIX_IDENTITY_NAME`,
   `MSIX_PUBLISHER` (`CN=…`) and `MSIX_PUBLISHER_NAME`.
3. Set `StoreAppId` and `ProAddOnId` in `src/MeraLang.App/Platform/AppEnvironment.cs`.
4. Justify `runFullTrust` in the submission (desktop app using a keyboard hook) and publish a
   privacy policy that says typed text stays on the device.

## Free and Pro

Free: 25 corrections and 25 automatic layout switches per day, reset at midnight; a reverted
correction is not counted. Unlimited in Pro. Also free: everything not listed under Pro (automatic correction, revert key `Pause`, switch-only mode,
on/off per language, on/off hotkey, statistics, themes, 10 interface languages).
Pro (one-time Store add-on, $4.99; set the same price in Partner Center): per-app rules, personal dictionary, convert selected text
(`Ctrl+Shift+F9`).

## Limits

- Words that are real in both layouts are left alone; short words wait for a second word.
- Programs running as administrator cannot be corrected.
- Nothing is corrected in password fields, or (by default) in terminals.
- The EXE is not code-signed, so SmartScreen warns on first run.

## Development

    dotnet test tests/MeraLang.Core.Tests          # engine; runs on any OS
    pwsh packaging/build.ps1                       # installers; Windows only
    python3 tools/build_strings.py                 # interface translations

Third-party data and licences: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
