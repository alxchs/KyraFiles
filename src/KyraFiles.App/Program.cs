// Copyright (c) KyraFiles contributors
// Licensed under the MIT License.

using KyraFiles.Shared.Helpers;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Settings;
using Microsoft.Windows.AppLifecycle;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Windows.Win32.UI.WindowsAndMessaging;
using Windows.ApplicationModel.Activation;
using Windows.Storage;

namespace KyraFiles.App
{
	/// <summary>
	/// Represents the base entry point of the KyraFiles.
	/// </summary>
	/// <remarks>
	/// Gets called at the first time when the app launched or activated.
	/// </remarks>
	internal sealed class Program
	{
		public static Semaphore? Pool { get; set; }

		private const string LaunchCwdKey = "LastLaunchCwd";

		/// <summary>
		/// Reads and clears the working directory captured by the source process
		/// in <see cref="Main"/>, falling back to the current process's working
		/// directory if no value is pending. (#16982)
		/// </summary>
		public static string ConsumeLaunchCwd()
		{
			var values = ApplicationData.Current.LocalSettings.Values;
			var cwd = values.TryGetValue(LaunchCwdKey, out var raw) ? raw as string : null;
			if (cwd is not null)
				values.Remove(LaunchCwdKey);
			return string.IsNullOrEmpty(cwd) ? Environment.CurrentDirectory : cwd;
		}

		/// <summary>
		/// KyraFiles: whether this process was started by the custom file dialog (-outputpath), also when it came through the kyrafiles: protocol with the command hex-escaped.
		/// </summary>
		private static bool IsFileDialogLaunch()
			=> Uri.UnescapeDataString(Environment.CommandLine).Contains("-outputpath", StringComparison.OrdinalIgnoreCase);

		static Program()
		{
			// Capture the source process's working directory before any potential
			// activation redirect, so a receiving instance can resolve relative
			// paths like "." against the terminal's CWD rather than its own. (#16982)
			ApplicationData.Current.LocalSettings.Values[LaunchCwdKey] = Environment.CurrentDirectory;
		}

		private static bool IsInstanceProcessAlive(int pid)
		{
			if (pid == 0 || pid == -1)
				return false;

			var targetPid = Math.Abs(pid);
			if (targetPid == Environment.ProcessId)
				return false;

			try
			{
				var proc = Process.GetProcessById(targetPid);
				return !proc.HasExited && (
					proc.ProcessName.Equals("KyraFiles", StringComparison.OrdinalIgnoreCase) ||
					proc.ProcessName.Equals("Files", StringComparison.OrdinalIgnoreCase) ||
					proc.ProcessName.Equals("KyraFiles.App", StringComparison.OrdinalIgnoreCase));
			}
			catch
			{
				return false;
			}
		}

		/// <summary>
		/// Initializes the process; the entry point of the process.
		/// </summary>
		/// <remarks>
		/// <see cref="Main"/> cannot be declared to be async because this prevents Narrator from reading XAML elements in a WinUI app.
		/// </remarks>
		[STAThread]
		private static void Main()
		{
			CrashGuardService.RecordStart();
			AppDomain.CurrentDomain.UnhandledException += (s, e) =>
			{
				var ex = e.ExceptionObject as Exception;
				CrashGuardService.RecordCrash(ex?.Message ?? "Unhandled Exception in AppDomain", -1);
			};

			Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
			WinRT.ComWrappersSupport.InitializeComWrappers();

			// We are about to do the first WinRT server call, in case the WinRT server is hanging
			// we need to kill the server if there are no other Files instances already running

			static bool ProcessPathPredicate(Process p)
			{
				try
				{
					return p.MainModule?.FileName
						.StartsWith(Windows.ApplicationModel.Package.Current.EffectivePath, StringComparison.OrdinalIgnoreCase) ?? false;
				}
				catch
				{
					return false;
				}
			}

			// Off the startup path: MainModule reads cost tens of milliseconds per scanned process
			_ = Task.Run(static () =>
			{
				var processes = Process.GetProcessesByName("KyraFiles").Concat(Process.GetProcessesByName("Files"))
					.Where(ProcessPathPredicate)
					.Where(p => p.Id != Environment.ProcessId);

				if (!processes.Any())
				{
					foreach (var process in Process.GetProcessesByName("KyraFiles.App.Server").Concat(Process.GetProcessesByName("KyraFiles.App.Server")).Where(ProcessPathPredicate))
					{
						try
						{
							process.Kill();
						}
						catch
						{
							// ignore any exceptions
						}
						finally
						{
							process.Dispose();
						}
					}
				}
			});

			// NOTE:
			//  This has been commented out since out-of-proc WinRT server seems not to support elevation.
			//  For more info, see the GitHub issue (#15384).
			// Now we can do the first WinRT server call
			//Server.AppInstanceMonitor.StartMonitor(Environment.ProcessId);

			var OpenTabInExistingInstance = ApplicationData.Current.LocalSettings.Values.Get("OpenTabInExistingInstance", true);

			AppActivationArguments activatedArgs;
			try
			{
				activatedArgs = AppInstance.GetCurrent().GetActivatedEventArgs();
			}
			catch (COMException ex) when (ex.HResult == unchecked((int)0x80040154))
			{
				Windows.Win32.PInvoke.MessageBox(
					default,
					Constants.Startup.MissingRuntimeMessage,
					Constants.Startup.MissingRuntimeTitle,
					MESSAGEBOX_STYLE.MB_ICONERROR);

				throw new InvalidOperationException(Constants.Startup.MissingRuntimeMessage, ex);
			}

			var commandLineArgs = GetCommandLineArgs(activatedArgs);

			if (commandLineArgs is not null)
			{
				var parsedCommands = CommandLineParser.ParseUntrustedCommands(commandLineArgs);

				if (CrashGuardService.ShouldFallbackToExplorer())
				{
					var target = parsedCommands?.FirstOrDefault(x =>
						x.Type == ParsedCommandType.OpenDirectory ||
						x.Type == ParsedCommandType.OpenPath ||
						x.Type == ParsedCommandType.SelectItem)?.Payload;

					if (!string.IsNullOrEmpty(target))
					{
						CrashGuardService.LaunchExplorerFallback(target);
						return;
					}
				}

				if (parsedCommands is not null)
				{
					foreach (var command in parsedCommands)
					{
						switch (command.Type)
						{
							case ParsedCommandType.ExplorerShellCommand:
								if (!ShellHelpers.IsSupportedShellPath(command.Payload))
								{
									OpenShellCommandInExplorer(command.Payload, Environment.ProcessId);
									return;
								}
								break;

							default:
								break;
						}
					}
				}

				// Always open a new instance for OpenDialog, never open new instance for "-Tag" command
				if (parsedCommands is null || !parsedCommands.Any(x => x.Type == ParsedCommandType.OutputPath) &&
					(OpenTabInExistingInstance || parsedCommands.Any(x => x.Type == ParsedCommandType.TagFiles)))
				{
					var activePid = ApplicationData.Current.LocalSettings.Values.Get("INSTANCE_ACTIVE", -1);
					if (IsInstanceProcessAlive(activePid))
					{
						var instance = AppInstance.FindOrRegisterForKey(activePid.ToString());

						if (!instance.IsCurrent)
						{
							try
							{
								RedirectActivationTo(instance, activatedArgs);
								return;
							}
							catch
							{
								// Fall through if target failed
							}
						}
					}
					else if (activePid != -1)
					{
						ApplicationData.Current.LocalSettings.Values.Remove("INSTANCE_ACTIVE");
					}
				}
			}
			else if (activatedArgs.Data is ILaunchActivatedEventArgs tileArgs)
			{
				if (tileArgs.Arguments is not null &&
					FileExtensionHelpers.IsExecutableFile(tileArgs.Arguments))
				{
					if (File.Exists(tileArgs.Arguments))
					{
						OpenFileFromTile(tileArgs.Arguments);
						return;
					}
				}
			}

			if (OpenTabInExistingInstance && commandLineArgs is null)
			{
				if (activatedArgs.Data is ILaunchActivatedEventArgs launchArgs)
				{
					var activePid = ApplicationData.Current.LocalSettings.Values.Get("INSTANCE_ACTIVE", -1);
					if (IsInstanceProcessAlive(activePid))
					{
						var instance = AppInstance.FindOrRegisterForKey(activePid.ToString());
						if (!instance.IsCurrent && !string.IsNullOrWhiteSpace(launchArgs.Arguments))
						{
							try
							{
								RedirectActivationTo(instance, activatedArgs);
								return;
							}
							catch
							{
								// Fall through if target failed
							}
						}
					}
					else if (activePid != -1)
					{
						ApplicationData.Current.LocalSettings.Values.Remove("INSTANCE_ACTIVE");
					}
				}
				else if (activatedArgs.Data is IProtocolActivatedEventArgs protocolArgs)
				{
					var parsedArgs = protocolArgs.Uri.Query.TrimStart('?').Split('=');
					if (parsedArgs.Length == 1)
					{
						var activePid = ApplicationData.Current.LocalSettings.Values.Get("INSTANCE_ACTIVE", -1);
						if (IsInstanceProcessAlive(activePid))
						{
							var instance = AppInstance.FindOrRegisterForKey(activePid.ToString());
							if (!instance.IsCurrent)
							{
								try
								{
									RedirectActivationTo(instance, activatedArgs);
									return;
								}
								catch
								{
									// Fall through if target failed
								}
							}
						}
						else if (activePid != -1)
						{
							ApplicationData.Current.LocalSettings.Values.Remove("INSTANCE_ACTIVE");
						}
					}
				}
				else if (activatedArgs.Data is IFileActivatedEventArgs)
				{
					var activePid = ApplicationData.Current.LocalSettings.Values.Get("INSTANCE_ACTIVE", -1);
					if (IsInstanceProcessAlive(activePid))
					{
						var instance = AppInstance.FindOrRegisterForKey(activePid.ToString());
						if (!instance.IsCurrent)
						{
							try
							{
								RedirectActivationTo(instance, activatedArgs);
								return;
							}
							catch
							{
								// Fall through if target failed
							}
						}
					}
					else if (activePid != -1)
					{
						ApplicationData.Current.LocalSettings.Values.Remove("INSTANCE_ACTIVE");
					}
				}
			}

			// F086: a single main process per session; any other launch hands over to it instead of loading a second UI
			if (!IsFileDialogLaunch() && !TryBecomeMainInstance() && TryRedirectToRunningInstance(activatedArgs))
				return;

			// KyraFiles (F035): manter referencia estatica para evitar coleta pelo GC agressivo ao estacionar
			var currentInstance = AppInstance.FindOrRegisterForKey((-Environment.ProcessId).ToString());
			_currentAppInstance = currentInstance;
			if (currentInstance.IsCurrent)
				currentInstance.Activated += OnActivated;

			// KyraFiles: a file dialog instance never becomes the target of other launches (F012 T7)
			if (!IsFileDialogLaunch())
				ApplicationData.Current.LocalSettings.Values["INSTANCE_ACTIVE"] = -Environment.ProcessId;

			// Optional XAML performance changes must be opted into before XAML initialization
			XamlOptionalChanges.EnableChange(XamlChangeId.DefaultStyleOptimizations);
			XamlOptionalChanges.EnableChange(XamlChangeId.OptimizeApplyStyles);
			XamlOptionalChanges.EnableChange(XamlChangeId.IconNoGridOptimization);
			XamlOptionalChanges.EnableChange(XamlChangeId.DeferContextFlyoutInit);

			Application.Start((p) =>
			{
				var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
				SynchronizationContext.SetSynchronizationContext(context);

				_ = new App();
			});
		}

		/// <summary>
		/// Gets command line args from AppActivationArguments
		/// Command line args can be ILaunchActivatedEventArgs, ICommandLineActivatedEventArgs or IProtocolActivatedEventArgs
		/// </summary>
		private static string? GetCommandLineArgs(AppActivationArguments activatedArgs)
		{
			// WINUI3: When launching from commandline the argument is not ICommandLineActivatedEventArgs (#10370)
			var cmdLaunchArgs = activatedArgs.Data is ILaunchActivatedEventArgs launchArgs &&
				launchArgs.Arguments is not null &&
				CommandLineParser.SplitArguments(launchArgs.Arguments, true).FirstOrDefault() is string arg0 &&
				(arg0.EndsWith($"kyrafiles.exe", StringComparison.OrdinalIgnoreCase) ||
				arg0.EndsWith(ProtocolUriParser.ProtocolScheme, StringComparison.OrdinalIgnoreCase)) ? launchArgs.Arguments : null;
			var cmdProtocolArgs = activatedArgs.Data is IProtocolActivatedEventArgs protocolArgs &&
				ProtocolUriParser.Parse(protocolArgs.Uri) is { Action: ProtocolAction.Cmd } cmdLaunch
				? cmdLaunch.TargetValue
				: null;
			var cmdLineArgs = activatedArgs.Data is ICommandLineActivatedEventArgs cmdArgs ? cmdArgs.Operation.Arguments : null;

			return cmdLaunchArgs ?? cmdProtocolArgs ?? cmdLineArgs;
		}

		/// <summary>
		/// Gets invoked when the application is activated.
		/// </summary>
		private static async void OnActivated(object? sender, AppActivationArguments args)
		{
			// WINUI3: Verify if needed or OnLaunched is called
			if (App.Current is App thisApp)
				await thisApp.OnActivatedAsync(args);
		}

		private static AppInstance? _currentAppInstance;
		private static Mutex? _mainInstanceMutex;

		/// <summary>
		/// F086: takes the session-wide main-instance mutex. The mutex is kept for the life of the process.
		/// </summary>
		/// <returns>True when this process owns it, so it is the main instance.</returns>
		private static bool TryBecomeMainInstance()
		{
			var mutex = new Mutex(false, $@"Local\KyraFiles-{AppLifecycleHelper.AppEnvironment}-MainInstance");
			bool owned;
			try
			{
				owned = mutex.WaitOne(0);
			}
			catch (AbandonedMutexException)
			{
				// The previous main instance died without releasing; this process now owns it
				owned = true;
			}

			if (owned)
				_mainInstanceMutex = mutex;
			else
				mutex.Dispose();

			return owned;
		}

		/// <summary>
		/// F086: waits for the running main instance to publish itself, then hands the activation over.
		/// </summary>
		/// <returns>False when no reachable main instance appeared in time, so this process must start normally.</returns>
		private static bool TryRedirectToRunningInstance(AppActivationArguments activatedArgs)
		{
			var deadline = DateTime.UtcNow.AddSeconds(4);
			while (true)
			{
				var activePid = ApplicationData.Current.LocalSettings.Values.Get("INSTANCE_ACTIVE", -1);
				if (activePid != -1)
				{
					if (!IsInstanceProcessAlive(activePid))
					{
						// Target process died or is invalid; clear stale setting and stop waiting
						ApplicationData.Current.LocalSettings.Values.Remove("INSTANCE_ACTIVE");
						return false;
					}

					var instance = AppInstance.FindOrRegisterForKey(activePid.ToString());
					if (!instance.IsCurrent)
					{
						try
						{
							RedirectActivationTo(instance, activatedArgs);
							return true;
						}
						catch
						{
							// Target unreachable; keep waiting until the deadline
						}
					}
					else
					{
						// A stale key resolved to this process itself; release it so the real key can be registered later
						try
						{
							instance.UnregisterKey();
						}
						catch
						{
							// Nothing to release
						}
					}
				}

				if (DateTime.UtcNow >= deadline)
					return false;

				Thread.Sleep(100);
			}
		}

		/// <summary>
		/// Redirects the activation to the main process.
		/// </summary>
		/// <remarks>
		/// Redirects on another thread and uses a non-blocking wait method to wait for the redirection to complete.
		/// </remarks>
		public static void RedirectActivationTo(AppInstance keyInstance, AppActivationArguments args)
		{
			// KyraFiles (F035 AC-5): transfere permissao de foreground para a instancia estacionada/em segundo plano
			if (int.TryParse(keyInstance.Key, out var keyPid) && keyPid != 0)
				Windows.Win32.PInvoke.AllowSetForegroundWindow((uint)Math.Abs(keyPid));

			keyInstance.RedirectActivationToAsync(args).AsTask().Wait();
		}

		public static void OpenShellCommandInExplorer(string shellCommand, int pid)
		{
			Win32Helper.OpenFolderInExistingShellWindow(shellCommand);
		}

		public static void OpenFileFromTile(string filePath)
		{
			LaunchHelper.LaunchAppAsync(filePath, null, null).Wait();
		}
	}
}
