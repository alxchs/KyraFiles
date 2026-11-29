using KyraFiles.Shared.Helpers;
﻿// Copyright (c) KyraFiles contributors
// Licensed under the MIT License.

using KyraFiles.App.Helpers.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.Windows.AppLifecycle;
using System.Runtime;
using Windows.ApplicationModel;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Win32;
using WinRT;

namespace KyraFiles.App
{
	/// <summary>
	/// Represents the entry point of UI for KyraFiles.
	/// </summary>
	public partial class App : Application
	{
		public static SystemTrayIcon? SystemTrayIcon { get; private set; }

		public static TaskCompletionSource? SplashScreenLoadingTCS { get; private set; }
		public static string? OutputPath { get; set; }

		private static FlyoutBase? _LastOpenedFlyout;
		private static bool _isWindowTeardownCompleted;
		private static bool _isFileDialogSignaled;
		public static FlyoutBase? LastOpenedFlyout
		{
			set
			{
				_LastOpenedFlyout = value;

				if (_LastOpenedFlyout is not null)
					_LastOpenedFlyout.Closed += LastOpenedFlyout_Closed;
			}
		}

		// TODO: Replace with DI
		public static QuickAccessManager QuickAccessManager { get; private set; } = null!;
		public static StorageHistoryWrapper HistoryWrapper { get; private set; } = null!;
		public static FileTagsManager FileTagsManager { get; private set; } = null!;
		public static LibraryManager LibraryManager { get; private set; } = null!;
		public static AppModel AppModel { get; private set; } = null!;
		public static ILogger Logger { get; private set; } = NullLogger.Instance;

		public static Microsoft.UI.Dispatching.DispatcherQueue? UiDispatcher { get; private set; }

		/// <summary>
		/// Initializes an instance of <see cref="App"/>.
		/// </summary>
		public App()
		{
			InitializeComponent();

			// Configure exception handlers
			AppLifecycleHelper.RecordFirstChanceExceptions();
			UnhandledException += (sender, e) => AppLifecycleHelper.HandleAppUnhandledException(e.Exception, true, "Application.UnhandledException", e.Message);
			AppDomain.CurrentDomain.UnhandledException += (sender, e) => AppLifecycleHelper.HandleAppUnhandledException(e.ExceptionObject as Exception, false, "AppDomain.UnhandledException");
			TaskScheduler.UnobservedTaskException += (sender, e) => AppLifecycleHelper.HandleAppUnhandledException(e.Exception, false, "TaskScheduler.UnobservedTaskException");
			AppDomain.CurrentDomain.ProcessExit += static (_, _) =>
				SafetyExtensions.IgnoreExceptions(() => Ioc.Default.GetService<FileLoggerProvider>()?.TryCompleteAndFlush(TimeSpan.FromSeconds(2)));
		}

		/// <summary>
		/// Gets invoked when the application is launched normally by the end user.
		/// </summary>
		protected override void OnLaunched(LaunchActivatedEventArgs e)
		{
			UiDispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();

			// Constructed on the UI thread: the ctor subscribes the UI-thread-only Clipboard.ContentChanged
			AppModel = new AppModel();

			_ = ActivateAsync();

			async Task ActivateAsync()
			{
				// Build the DI container off-thread while the window initializes
				var appModel = AppModel;
				var servicesTask = Task.Run(() =>
				{
					try
					{
						var provider = AppLifecycleHelper.ConfigureHost(appModel);

						// Configure Ioc here so Ioc.Default-dependent constructions warm off-thread too
						Ioc.Default.ConfigureServices(provider);

						// Warm the settings file reads off the UI thread
						_ = provider.GetRequiredService<IGeneralSettingsService>().LeaveAppRunning;
						_ = provider.GetRequiredService<IAppearanceSettingsService>().AppThemeBackdropMaterial;

						// Read through these statics by the action/context ctors warmed below
						QuickAccessManager = provider.GetRequiredService<QuickAccessManager>();
						HistoryWrapper = provider.GetRequiredService<StorageHistoryWrapper>();
						FileTagsManager = provider.GetRequiredService<FileTagsManager>();
						LibraryManager = provider.GetRequiredService<LibraryManager>();

						// Warm every command and hotkey off-thread, below normal so window creation wins the cores
						var previousPriority = Thread.CurrentThread.Priority;
						Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
						try
						{
							_ = provider.GetRequiredService<ICommandManager>();
						}
						catch (Exception)
						{
							// A command ctor that needs the UI thread aborts the warm-up; it runs on first use instead
						}
						finally
						{
							Thread.CurrentThread.Priority = previousPriority;
						}

						return provider;
					}
					catch (Exception)
					{
						// A UI-thread-only service ctor failed off-thread; rebuilt on the UI thread below
						return null;
					}
				});

				// Get AppActivationArguments
				var appActivationArguments = Microsoft.Windows.AppLifecycle.AppInstance.GetCurrent().GetActivatedEventArgs();
				var isStartupTask = appActivationArguments.Data is Windows.ApplicationModel.Activation.IStartupTaskActivatedEventArgs;

				// IsDynamicCodeSupported is false on Native AOT, where startup is fast enough to skip the splash screen
				var showSplashScreen = System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported;

				if (!isStartupTask)
				{
					// Initialize and activate MainWindow
					MainWindow.Instance.Activate();

					if (showSplashScreen)
					{
						// Wait for the Window to initialize
						await Task.Delay(10);

						SplashScreenLoadingTCS = new TaskCompletionSource();
						MainWindow.Instance.ShowSplashScreen();
					}
				}

				// Configure the DI (dependency injection) container
				var serviceProvider = await servicesTask;
				if (serviceProvider is null)
				{
					serviceProvider = AppLifecycleHelper.ConfigureHost(appModel);
					Ioc.Default.ConfigureServices(serviceProvider);
				}

				// Configure Sentry
				if (AppLifecycleHelper.AppEnvironment is not AppEnvironment.Dev)
					AppLifecycleHelper.ConfigureSentry();

				var userSettingsService = Ioc.Default.GetRequiredService<IUserSettingsService>();
				var isLeaveAppRunning = userSettingsService.GeneralSettingsService.LeaveAppRunning;

				if (isStartupTask && !isLeaveAppRunning)
				{
					// Initialize and activate MainWindow
					MainWindow.Instance.Activate();

					if (showSplashScreen)
					{
						// Wait for the Window to initialize
						await Task.Delay(10);

						SplashScreenLoadingTCS = new TaskCompletionSource();
						MainWindow.Instance.ShowSplashScreen();
					}
				}

				// TODO: Replace with DI
				QuickAccessManager = Ioc.Default.GetRequiredService<QuickAccessManager>();
				HistoryWrapper = Ioc.Default.GetRequiredService<StorageHistoryWrapper>();
				FileTagsManager = Ioc.Default.GetRequiredService<FileTagsManager>();
				LibraryManager = Ioc.Default.GetRequiredService<LibraryManager>();
				Logger = Ioc.Default.GetRequiredService<ILogger<App>>();
				AppModel = Ioc.Default.GetRequiredService<AppModel>();

				// Hook events for the window
				MainWindow.Instance.Closed += Window_Closed;
				MainWindow.Instance.Activated += Window_Activated;

				_startupReadyTcs.TrySetResult();

				Logger.LogInformation($"App launched. Launch args type: {appActivationArguments.Data.GetType().Name}");

				if (!(isStartupTask && isLeaveAppRunning))
				{
					if (SplashScreenLoadingTCS is not null)
					{
						// Wait minimally for the UI to update
						await SplashScreenLoadingTCS.Task.WithTimeoutAsync(TimeSpan.FromMilliseconds(50));
						SplashScreenLoadingTCS = null;
					}

					// KyraFiles: take over Explorer windows while running, from the start (F012 T9)
					ExplorerWindowRedirector.Start();

					// KyraFiles: F069 - Confirma estabilidade apos 10 segundos de execucao estavel
					_ = Task.Run(async () =>
					{
						await Task.Delay(KyraFiles.Shared.Helpers.CrashGuardService.StabilityThreshold);
						KyraFiles.Shared.Helpers.CrashGuardService.RecordStable();
					});

					// Deferred so the first frame renders first
					MainWindow.Instance.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
					{
						SystemTrayIcon = new SystemTrayIcon();
						if (userSettingsService.GeneralSettingsService.ShowSystemTrayIcon)
							SystemTrayIcon.Show();
					});

					_ = MainWindow.Instance.InitializeApplicationAsync(appActivationArguments.Data);
				}
				else
				{
					// Create a system tray icon
					SystemTrayIcon = new SystemTrayIcon();
					if (userSettingsService.GeneralSettingsService.ShowSystemTrayIcon)
						SystemTrayIcon.Show();

					// KyraFiles: take over Explorer windows while running (F012 T9)
					ExplorerWindowRedirector.Start();

					// Sleep current instance
					var pool = new Semaphore(0, 1, $"Files-{AppLifecycleHelper.AppEnvironment}-Instance");
					Program.Pool = pool;

					var cts = new CancellationTokenSource();
					TryEmptyWorkingSetWhenIdle(cts.Token);

					await WaitOneAsync(pool);

					cts.Cancel();
					// Resume the instance; a rapid close-reopen-close may have already replaced the semaphore
					pool.Dispose();
					if (ReferenceEquals(Program.Pool, pool))
						Program.Pool = null;
				}

				await AppLifecycleHelper.InitializeAppComponentsAsync();
			}
		}

		private static readonly TaskCompletionSource _startupReadyTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

		/// <summary>
		/// Gets invoked when the application is activated.
		/// </summary>
		public async Task OnActivatedAsync(AppActivationArguments activatedEventArgs)
		{
			var activatedEventArgsData = activatedEventArgs.Data;

			await _startupReadyTcs.Task.WithTimeoutAsync(TimeSpan.FromSeconds(15));
			Logger?.LogInformation($"The app is being activated. Activation type: {activatedEventArgsData?.GetType().Name ?? "Unknown"}");

			// Usa UiDispatcher (agile) em vez de MainWindow.Instance (STA) para evitar RPC_E_WRONG_THREAD (0x8001010E)
			var dispatcher = UiDispatcher;
			if (dispatcher is null)
				return;

			await dispatcher.EnqueueOrInvokeAsync(()
				=> MainWindow.Instance.InitializeApplicationAsync(activatedEventArgsData));
		}

		private WindowActivationState? _lastWindowActivationState;

		/// <summary>
		/// Gets invoked when the main window is activated.
		/// </summary>
		private void Window_Activated(object sender, WindowActivatedEventArgs args)
		{
			if (_lastWindowActivationState == args.WindowActivationState)
				return;
			_lastWindowActivationState = args.WindowActivationState;

			Logger.LogInformation($"Window_Activated: State={args.WindowActivationState}");

			ActiveSessionTracker.OnActivationChanged(args.WindowActivationState != WindowActivationState.Deactivated);

			if (args.WindowActivationState != WindowActivationState.Deactivated)
				AppModel.IsMainWindowClosed = false;

			// KyraFiles: a file dialog instance never receives other launches (F012 T7)
			if ((args.WindowActivationState != WindowActivationState.CodeActivated &&
				args.WindowActivationState != WindowActivationState.PointerActivated) ||
				OutputPath is not null)
				return;

			ApplicationData.Current.LocalSettings.Values["INSTANCE_ACTIVE"] = -Environment.ProcessId;

			// Reclaim the tray icon if a sibling instance's exit removed the shared-GUID icon
			SystemTrayIcon?.EnsureCreated();

			// KyraFiles: take over Explorer windows if a sibling instance held them until now (F012 T9)
			ExplorerWindowRedirector.Start();
		}

		/// <summary>
		/// Gets invoked when the application execution is closed.
		/// </summary>
		/// <remarks>
		/// Saves the current state of the app such as opened tabs, and disposes all cached resources.
		/// </remarks>
		private async void Window_Closed(object sender, WindowEventArgs args)
		{
			// Let the final close after background teardown proceed
			if (_isWindowTeardownCompleted)
				return;

			// Stop dispatcher timers before the close handler yields and window teardown begins.
			AppModel.IsMainWindowClosed = true;

			// Save application state and stop any background activity
			IUserSettingsService userSettingsService = Ioc.Default.GetRequiredService<IUserSettingsService>();
			StatusCenterViewModel statusCenterViewModel = Ioc.Default.GetRequiredService<StatusCenterViewModel>();
			ICommandManager commandManager = Ioc.Default.GetRequiredService<ICommandManager>();

			// KyraFiles: as a file dialog, hand the selection back before any teardown can clear it,
			// always signal the caller (it waits forever otherwise) and never park or save the user's session (F012 T7)
			var isFileDialog = OutputPath is not null;
			if (OutputPath is { } outputPath && !_isFileDialogSignaled)
			{
				_isFileDialogSignaled = true;
				AppModel.ForceProcessTermination = true;
				try
				{
					var instance = MainPageViewModel.AppInstances.FirstOrDefault(x => x.TabItemContent?.IsCurrentInstance ?? false);
					var items = (instance?.TabItemContent as ShellPanesPage)?.ActivePane?.SlimContentPage?.SelectedItems;
					System.IO.File.WriteAllLines(outputPath, items?.Select(x => x.ItemPath!) ?? []);
				}
				catch (Exception ex)
				{
					Logger.LogWarning(ex, "Error writing the file dialog selection");
				}

				using var eventHandle = PInvoke.CreateEvent(null, false, false, "FILEDIALOG");
				PInvoke.SetEvent(eventHandle);
			}

			// A Workaround for the crash (#10110)
			if (_LastOpenedFlyout?.IsOpen ?? false)
			{
				args.Handled = true;
				_LastOpenedFlyout.Closed += (sender, e) => App.Current.Exit();
				_LastOpenedFlyout.Hide();
				return;
			}

			// Persist the final active stretch; it is reported on the next launch
			ActiveSessionTracker.OnActivationChanged(false);

			// Continue running the app on the background — set Handled synchronously before any await so WinUI does not destroy the window
			var isClosedToBackground = false;
			var shouldPark = !isFileDialog &&
				userSettingsService.GeneralSettingsService.LeaveAppRunning &&
				!AppModel.ForceProcessTermination;
			if (shouldPark)
			{
				args.Handled = true;
				isClosedToBackground = true;
			}

			// Save the current tab list in case it was overwriten by another instance
			if (isFileDialog)
				await commandManager.CloseAllTabs.ExecuteAsync();
			else if (userSettingsService.GeneralSettingsService.ContinueLastSessionOnStartUp || userSettingsService.AppSettingsService.RestoreTabsOnStartup)
				AppLifecycleHelper.SaveSessionTabs();
			else
				await commandManager.CloseAllTabs.ExecuteAsync();

			if (shouldPark)
			{
				// Close open content dialogs
				UIHelpers.CloseAllDialogs();

				// Tear down the shell preview host (prevhost.exe) while the dispatcher still pumps; parking must not keep it attached
				SafetyExtensions.IgnoreExceptions(() => Ioc.Default.GetRequiredService<InfoPaneViewModel>().UnloadPreview());

				// Close all notification banners except in progress
				statusCenterViewModel.RemoveAllCompletedItems();

				// Cache the window instead of closing it
				MainWindow.Instance.AppWindow.Hide();

				// Close all tabs
				MainPageViewModel.AppInstances.ForEach(tabItem => tabItem.Unload());
				MainPageViewModel.AppInstances.Clear();

				// Wait for all properties windows to close
				await FilePropertiesHelpers.WaitClosingAll();

				// KyraFiles (F035): se outra ativacao reabriu a janela durante o fechamento, nao estaciona
				if (!AppModel.IsMainWindowClosed)
					return;

				// Claim INSTANCE_ACTIVE before parking; it may still name an already-exited sibling
				ApplicationData.Current.LocalSettings.Values["INSTANCE_ACTIVE"] = -Environment.ProcessId;

				// Sleep current instance
				var pool = new Semaphore(0, 1, $"Files-{AppLifecycleHelper.AppEnvironment}-Instance");
				Program.Pool = pool;

				// Displays a notification the first time the app goes to the background
				if (userSettingsService.AppSettingsService.ShowBackgroundRunningNotification)
				{
					SafetyExtensions.IgnoreExceptions(() =>
					{
						AppToastNotificationHelper.ShowBackgroundRunningToast();

						userSettingsService.AppSettingsService.ShowBackgroundRunningNotification = false;
					});
				}

				var cts = new CancellationTokenSource();
				TryEmptyWorkingSetWhenIdle(cts.Token);

				// Waiting must not block the dispatcher; WinRT wrapper finalizers stall until it pumps again
				await WaitOneAsync(pool);

				cts.Cancel();
				// Resume the instance; a rapid close-reopen-close may have already replaced the semaphore
				pool.Dispose();
				if (ReferenceEquals(Program.Pool, pool))
					Program.Pool = null;

				if (!AppModel.ForceProcessTermination)
				{
					// Defer update check off resume critical path so waking from park opens tabs promptly
					_ = Task.Run(async () =>
					{
						await Task.Delay(5000);
						if (!AppModel.IsMainWindowClosed && !AppModel.ForceProcessTermination)
							await AppLifecycleHelper.CheckAppUpdate();
					});
					return;
				}
			}

			// Stop the tray icon's hidden window before continuing teardown so a late "Quit"
			// click can't dispatch into OnQuitClicked once Application.Current is null.
			SystemTrayIcon?.Dispose();
			ExplorerWindowRedirector.Stop();
			SystemTrayIcon = null;

			// Method can take a long time, make sure the window is hidden
			await Task.Yield();

			// Try to maintain clipboard data after app close
			SafetyExtensions.IgnoreExceptions(() =>
			{
				var dataPackage = Clipboard.GetContent();
				if (dataPackage.Properties.PackageFamilyName == Package.Current.Id.FamilyName)
				{
					if (dataPackage.Contains(StandardDataFormats.StorageItems))
						Clipboard.Flush();
				}
			},
			Logger);

			// Destroy cached properties windows
			FilePropertiesHelpers.DestroyCachedWindows();

			// Wait for ongoing file operations (with 30s timeout)
			FileOperationsHelpers.WaitForCompletion(TimeSpan.FromSeconds(30), CancellationToken.None);

			// Close the still-alive window for real now that teardown is done
			if (isClosedToBackground && !_isWindowTeardownCompleted)
			{
				_isWindowTeardownCompleted = true;
				MainWindow.Instance.Close();
			}
		}

		private static async Task WaitOneAsync(WaitHandle handle)
		{
			var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			var registration = ThreadPool.RegisterWaitForSingleObject(
				handle,
				static (state, _) => ((TaskCompletionSource)state!).TrySetResult(),
				tcs,
				Timeout.InfiniteTimeSpan,
				executeOnlyOnce: true);

			await tcs.Task;
			registration.Unregister(null);
		}

		private static void TryEmptyWorkingSetWhenIdle(CancellationToken cancellationToken)
		{
			new Thread(() =>
			{
				// Wait briefly before trimming so rapid resume cancels without paging out UI assets
				if (cancellationToken.WaitHandle.WaitOne(2500) || cancellationToken.IsCancellationRequested)
					return;

				MemoryTrimHelper.ExecuteTrim(forceFullGc: false, cancellationToken);

				if (cancellationToken.IsCancellationRequested)
					return;

				FileOperationsHelpers.WaitForCompletion(TimeSpan.FromSeconds(30), cancellationToken);
				if (cancellationToken.IsCancellationRequested)
					return;

				// After all pending file operations are completed, try to empty the working set again
				MemoryTrimHelper.ExecuteTrim(forceFullGc: false, cancellationToken);
			})
			{ IsBackground = true }.Start();
		}

		/// <summary>
		/// Gets invoked when the last opened flyout is closed.
		/// </summary>
		[DynamicWindowsRuntimeCast(typeof(FlyoutBase))]
		private static void LastOpenedFlyout_Closed(object? sender, object e)
		{
			if (sender is not FlyoutBase flyoutBase)
				return;

			flyoutBase.Closed -= LastOpenedFlyout_Closed;
			if (_LastOpenedFlyout == flyoutBase)
				_LastOpenedFlyout = null;
		}
	}
}
