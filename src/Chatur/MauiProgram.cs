using System.Reflection;
using Chatur.Core;
using Chatur.Core.Data;
using Chatur.Core.Platform;
using Chatur.Platform;
using Chatur.Services;
using ChaturDb;
using ChaturUI;
using ChaturUI.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Events;
using TrBlazeUI.Components.Toast;
using TrBlazeUI.Primitives.Extensions;

namespace Chatur;

/// <summary>
/// Builds the desktop app: Serilog first, then the same action layer every head registers, then
/// this head's own platform services and windows (Coding Standards §Logging, REQ-NFR-002).
/// </summary>
public static class MauiProgram
{
    /// <summary>The exit code of a test start refused for want of a test data folder.</summary>
    private const int RefusedStartExitCode = 3;

    /// <summary>
    /// Creates and configures the <see cref="MauiApp"/>.
    /// </summary>
    /// <returns>The built app, ready for the platform launcher.</returns>
    public static MauiApp CreateMauiApp()
    {
        RefuseUnnamedTestStart();
        ConfigureLogging();
#if MACCATALYST
        // A Mac app started from Finder, the Dock or `open` gets only /usr/bin:/bin:/usr/sbin:/sbin, so dotnet, git and
        // node are not found. It takes the PATH a login shell would have before anything starts a process.
        Environment.SetEnvironmentVariable("PATH", Chatur.Core.Prerequisites.HomebrewPath.ForThisMacApp(Environment.GetEnvironmentVariable("PATH")));
        Log.Information("PATH set for the Mac app: {Path}", Environment.GetEnvironmentVariable("PATH"));
#endif

        try
        {
            var vBuilder = MauiApp.CreateBuilder();
            vBuilder.UseMauiApp<App>();

            vBuilder.Logging.ClearProviders();
            vBuilder.Logging.AddSerilog(dispose: false);
#if DEBUG
            vBuilder.Logging.AddDebug();
#endif

            AddEmbeddedConfiguration(vBuilder.Configuration);

            vBuilder.Services.AddMauiBlazorWebView();
#if DEBUG
            vBuilder.Services.AddBlazorWebViewDeveloperTools();
#endif

            RegisterServices(vBuilder.Services);

            var vApp = vBuilder.Build();

            var vPaths = vApp.Services.GetRequiredService<IAppPaths>();
            var vMigrationLogger = vApp.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(ChaturDbMigrator));
            var vMigrationResult = ChaturDbMigrator.Migrate($"Data Source={vPaths.DatabasePath}", vMigrationLogger);
            if (!vMigrationResult.Successful)
            {
                Log.Fatal(vMigrationResult.Error, "Chatur database migration failed");
            }

            Log.Information("Chatur composed and migrated");
            return vApp;
        }
        catch (Exception vException)
        {
            Log.Fatal(vException, "Chatur failed to start");
            Log.CloseAndFlush();
            throw;
        }
    }

    /// <summary>
    /// Ends the process at once when a test copy of the app was started without its test data folder (REQ-NFR-010).
    /// It runs before the log, whose file is already in the data folder, so the reason goes to standard error. The
    /// process exits rather than throws: an exception here is a crash report, and a dialog on the owner's screen.
    /// </summary>
    private static void RefuseUnnamedTestStart()
    {
        try
        {
            TestDataGuard.RefuseUnnamedTestStart(Environment.GetEnvironmentVariable, AppContext.BaseDirectory);
        }
        catch (InvalidOperationException vRefusal)
        {
            Console.Error.WriteLine(vRefusal.Message);
            Environment.Exit(RefusedStartExitCode);
        }
    }

    /// <summary>
    /// Registers the action layer, this head's own platform services, and the windows.
    /// </summary>
    /// <param name="aServices">The service collection to add to.</param>
    private static void RegisterServices(IServiceCollection aServices)
    {
        // TrBlazeUI setup (.trblazeui/TrBlazeUI-AI-Reference.md §1 "Program.cs Service Registration").
        aServices.AddTrBlazeUIPrimitives();
        aServices.AddScoped<ToastService>();

        aServices.AddChaturCore();
        aServices.AddChaturUI();

        aServices.AddSingleton<IAppPaths, MauiAppPaths>();

        // Each account's own database file is migrated the first time that account signs in, with DbUp's
        // own lines in the head's log (Architecture §6, 2026-11-17).
        aServices.AddSingleton<IDatabaseMigrator>(aProvider =>
        {
            var vLogger = aProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(ChaturDbMigrator));
            return new DelegateDatabaseMigrator(aPath => ChaturDbMigrator.Migrate($"Data Source={aPath}", vLogger).Successful);
        });
        aServices.AddSingleton<IClock, SystemClock>();
        aServices.AddSingleton<ISecretStore, MauiSecretStore>();
        aServices.AddSingleton<IFolderPicker, MauiFolderPicker>();
        aServices.AddSingleton<IProcessLauncher, MauiProcessLauncher>();

        // The window pages take no constructor dependencies yet, so WindowService creates them
        // directly rather than resolving them here; nothing to register for them today.
        aServices.AddSingleton<IWindowService, WindowService>();
        aServices.AddSingleton<ISecondaryWindow, MauiSecondaryWindow>();
        aServices.AddSingleton<IAppShell, MauiAppShell>();
    }

    /// <summary>
    /// Writes a daily rolling log file under the application-data folder, wired before anything
    /// else can fail (Coding Standards §Logging, REQ-NFR-002).
    /// </summary>
    private static void ConfigureLogging()
    {
        // A test run logs under its own folder too, never the owner's (REQ-NFR-010).
        var vLogFolder = Path.Combine(MauiAppPaths.DataFolder, "logs");
        Directory.CreateDirectory(vLogFolder);

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .WriteTo.File(
                Path.Combine(vLogFolder, "chatur-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                shared: true)
            .CreateLogger();

        AppDomain.CurrentDomain.UnhandledException += (_, aArgs) =>
        {
            Log.Fatal(aArgs.ExceptionObject as Exception, "Unhandled exception (terminating: {IsTerminating})", aArgs.IsTerminating);
            if (aArgs.IsTerminating)
            {
                Log.CloseAndFlush();
            }
        };

        TaskScheduler.UnobservedTaskException += (_, aArgs) =>
        {
            // A window's web view that has closed can still be sent one last message by the web view's own bridge
            // (MAUI's IpcSender), which fails inside MAUI and is reported here. Its cause, pages of closed windows that
            // kept drawing, is gone (REQ-NFR-011); this exact failure is noted in one line, not as an error.
            if (IsClosedWebViewMessage(aArgs.Exception))
            {
                Log.Information("A message for a window that has closed was not delivered (its web view is gone).");
                aArgs.SetObserved();
                return;
            }

            Log.Error(aArgs.Exception, "Unobserved task exception");
            aArgs.SetObserved();
        };
    }

    /// <summary>
    /// Whether an unobserved exception is only the web view's bridge failing to send to a web view that has closed: every
    /// inner exception a <see cref="NullReferenceException"/> thrown in <c>WebView2WebViewManager.SendMessage</c> or in
    /// <c>IpcSender</c>'s error report (REQ-NFR-011).
    /// </summary>
    /// <param name="aException">The exception the finalizer found unobserved.</param>
    private static bool IsClosedWebViewMessage(AggregateException aException) =>
        aException.InnerExceptions.Count > 0
        && aException.InnerExceptions.All(aInner => aInner is NullReferenceException
            && (aInner.StackTrace ?? string.Empty) is { } vTrace
            && (vTrace.Contains("WebView2WebViewManager.SendMessage", StringComparison.Ordinal)
                || vTrace.Contains("Components.WebView.IpcSender", StringComparison.Ordinal)));

    /// <summary>
    /// Adds the embedded <c>appsettings.json</c> — non-secret configuration only (Architecture §1 Q2).
    /// </summary>
    /// <param name="aConfiguration">The configuration builder.</param>
    private static void AddEmbeddedConfiguration(IConfigurationBuilder aConfiguration)
    {
        using var vStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Chatur.appsettings.json");
        if (vStream is null)
        {
            Log.Warning("Embedded appsettings.json was not found; continuing with built-in defaults");
            return;
        }

        aConfiguration.AddJsonStream(vStream);

#if DEBUG
        // Local development only (REQ-FN-001/002/003, REQ-FN-014/015/017 all read AppManager:*/
        // provider keys from here): `MauiApp.CreateBuilder`, unlike `WebApplication.CreateBuilder`,
        // never loads user secrets on its own, so without this call every AppManager:* value stayed
        // empty in the real Windows/Mac Catalyst head even though `dotnet user-secrets` had written
        // them — sign-in always failed with "Could not reach App Manager", the WebHarness's own
        // config path (ASP.NET Core's Development-only auto-load) never having exercised this gap.
        // Found booting the real Windows head for REQ-NFR-004 (2026-09-23); guarded to DEBUG so a
        // Release build never reads or ships a secrets file.
        aConfiguration.AddUserSecrets(Assembly.GetExecutingAssembly(), optional: true);
#endif
    }
}
