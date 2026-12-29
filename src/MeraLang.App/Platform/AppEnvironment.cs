using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Windows.ApplicationModel;
using Windows.Services.Store;

namespace MeraLang.App.Platform;

internal static class AppEnvironment
{
    // Replace with the IDs from Partner Center before publishing.
    public const string StoreAppId = "";
    public const string ProAddOnId = "";

    public const string DefaultProPrice = "$4.99";

#if TEST_BUILD
    public static readonly bool IsTestBuild = true;
    public const string Name = "MeraLang Test";
    public const string Id = "MeraLangTest";
#else
    public static readonly bool IsTestBuild = false;
    public const string Name = "MeraLang";
    public const string Id = "MeraLang";
#endif

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupTaskId = "MeraLangStartup";

    public static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Id, "settings.json");

    /// <summary>True for the MSIX (Microsoft Store) install.</summary>
    public static bool IsPackaged { get; } = DetectPackage();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetCurrentPackageFullName(ref int length, char[]? name);

    private static bool DetectPackage()
    {
        var length = 0;
        return GetCurrentPackageFullName(ref length, null) != 15700; // APPMODEL_ERROR_NO_PACKAGE
    }

    /// <summary>The Store edition cannot receive "--tray", so ask Windows how it was started.</summary>
    public static bool StartedByStartupTask => IsPackaged &&
        AppInstance.GetActivatedEventArgs()?.Kind == Windows.ApplicationModel.Activation.ActivationKind.StartupTask;

    public static async Task<bool> StartsWithWindowsAsync()
    {
        if (IsPackaged)
        {
            var task = await StartupTask.GetAsync(StartupTaskId);
            return task.State is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
        }
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(Id) != null;
    }

    public static async Task SetStartsWithWindowsAsync(bool value)
    {
        if (IsPackaged)
        {
            var task = await StartupTask.GetAsync(StartupTaskId);
            if (value) await task.RequestEnableAsync();
            else task.Disable();
            return;
        }
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (value) key.SetValue(Id, $"\"{Environment.ProcessPath}\" --tray");
        else key.DeleteValue(Id, throwOnMissingValue: false);
    }

    /// <summary>Whether the Store says Pro was bought. The test build keeps its own flag instead.</summary>
    public static async Task<bool> HasProAsync()
    {
        if (!IsPackaged || ProAddOnId.Length == 0) return false;
        try
        {
            // The license is cached by Windows, so this also works offline.
            var license = await StoreContext.GetDefault().GetAppLicenseAsync();
            return license.AddOnLicenses.Values.Any(a => a.IsActive && a.SkuStoreId.StartsWith(ProAddOnId, StringComparison.OrdinalIgnoreCase));
        }
        catch (COMException)
        {
            return false;
        }
    }

    /// <summary>The price in the buyer's market, or the list price when the Store cannot be asked.</summary>
    public static async Task<string> ProPriceAsync()
    {
        if (!IsPackaged || ProAddOnId.Length == 0) return DefaultProPrice;
        try
        {
            var result = await StoreContext.GetDefault().GetStoreProductsAsync(["Durable"], [ProAddOnId]);
            return result.Products.Values.FirstOrDefault()?.Price.FormattedPrice ?? DefaultProPrice;
        }
        catch (COMException)
        {
            return DefaultProPrice;
        }
    }

    /// <summary>Starts the Store purchase, or opens the Store page from the EXE edition.</summary>
    public static async Task<bool> BuyProAsync(IntPtr window)
    {
        try
        {
            if (IsPackaged && ProAddOnId.Length > 0)
            {
                var store = StoreContext.GetDefault();
                WinRT.Interop.InitializeWithWindow.Initialize(store, window);
                var result = await store.RequestPurchaseAsync(ProAddOnId);
                return result.Status is StorePurchaseStatus.Succeeded or StorePurchaseStatus.AlreadyPurchased;
            }
            var link = StoreAppId.Length > 0 ? $"ms-windows-store://pdp/?ProductId={StoreAppId}" : "ms-windows-store://search/?query=MeraLang";
            Process.Start(new ProcessStartInfo(link) { UseShellExecute = true });
        }
        catch (Exception e) when (e is COMException or System.ComponentModel.Win32Exception)
        {
            Debug.WriteLine(e);
        }
        return false;
    }
}
