# MeraLang

Fixes text typed in the wrong keyboard layout (Arabic, English, French, Spanish, German, Turkish,
Russian, Persian) and switches the layout. Only layouts installed in Windows are used. A small Windows tray app (C#, WPF, .NET 10) for Windows 10 1809+ and Windows 11.
Offline; typed text is never saved or sent.

> برنامج صغير لويندوز يصحّح النص المكتوب بلغة لوحة مفاتيح خاطئة (عربية، إنجليزية، فرنسية، إسبانية، ألمانية، تركية، روسية، فارسية) ويبدّل
> اللغة تلقائياً. يعمل دون اتصال ولا يحفظ ما تكتبه.

## Downloads

Open the **Actions** tab, pick the latest successful **build** run and download from **Artifacts**
(GitHub wraps each download in a zip):

| Artifact | Contents |
|---|---|
| `MeraLang-setup` | EXE installer (Free edition; x64, x86, ARM64) |
| `MeraLang-store-msixbundle` | `.msixbundle` for Partner Center (unsigned; the Store signs it) |
| `TEST-ProUnlocked-setup` | Test installer with every Pro feature. Do not distribute |

Pushing a tag such as `v1.0.0` also creates a draft GitHub release with the two public files.

## Before publishing to the Store

1. In Partner Center, reserve the app name and create a **durable** add-on for Pro.
2. Repository *Settings → Secrets and variables → Actions → Variables*: set `MSIX_IDENTITY_NAME`,
   `MSIX_PUBLISHER` (`CN=…`) and `MSIX_PUBLISHER_NAME`.
3. Set `StoreAppId` and `ProAddOnId` in `src/MeraLang.App/Platform/AppEnvironment.cs`.
4. Justify `runFullTrust` in the submission (desktop app using a keyboard hook) and publish a
   privacy policy that says typed text stays on the device.

## Free and Pro

Free: everything not listed under Pro (automatic correction, revert key `Pause`, switch-only mode,
on/off per language, on/off hotkey, statistics, themes, 10 interface languages).
Pro (one-time Store add-on, about $4.99): per-app rules, personal dictionary, convert selected text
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
