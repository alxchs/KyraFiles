// Copyright (c) KyraFiles contributors
// Licensed under the MIT License.

using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using SevenZip;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Input;
using Windows.ApplicationModel;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.Win32.Storage.FileSystem;

namespace KyraFiles.App.ViewModels.Settings
{
	public sealed partial class AdvancedViewModel : ObservableObject
	{
		private IUserSettingsService UserSettingsService { get; } = Ioc.Default.GetRequiredService<IUserSettingsService>();
		private ICommonDialogService CommonDialogService { get; } = Ioc.Default.GetRequiredService<ICommonDialogService>();
		public ICommandManager Commands { get; } = Ioc.Default.GetRequiredService<ICommandManager>();

		private readonly IFileTagsSettingsService fileTagsSettingsService = Ioc.Default.GetRequiredService<IFileTagsSettingsService>();

		public ICommand SetAsDefaultExplorerCommand { get; }
		public ICommand SetAsOpenFileDialogCommand { get; }
		public ICommand ExportSettingsCommand { get; }
		public ICommand ImportSettingsCommand { get; }
		public AsyncRelayCommand OpenFilesOnWindowsStartupCommand { get; }
		public ICommand ClearThumbnailCacheCommand { get; }


		public AdvancedViewModel()
		{
			IsSetAsDefaultFileManager = DetectIsSetAsDefaultFileManager();
			IsSetAsOpenFileDialog = DetectIsSetAsOpenFileDialog();

			SetAsDefaultExplorerCommand = new AsyncRelayCommand(SetAsDefaultExplorerAsync);
			SetAsOpenFileDialogCommand = new AsyncRelayCommand(SetAsOpenFileDialogAsync);
			ExportSettingsCommand = new AsyncRelayCommand(ExportSettingsAsync);
			ImportSettingsCommand = new AsyncRelayCommand(ImportSettingsAsync);
			OpenFilesOnWindowsStartupCommand = new AsyncRelayCommand(OpenFilesOnWindowsStartupAsync);
			ClearThumbnailCacheCommand = new AsyncRelayCommand(ClearThumbnailCacheAsync);

			_ = DetectOpenFilesAtStartupAsync();
			_ = UpdateCacheSizeAsync();
		}

		private async Task SetAsDefaultExplorerAsync()
		{
			// Make sure IsSetAsDefaultFileManager is updated
			await Task.Yield();

			ExplorerWindowRedirector.CleanupBrokenDefaultRegistrations();

			if (IsSetAsDefaultFileManager == DetectIsSetAsDefaultFileManager())
				return;

			var destFolder = Path.Combine(ApplicationData.Current.LocalFolder.Path, "KyraFilesOpenDialog");
			if (!CopyKyraFilesOpenDialogAssets(destFolder))
			{
				// Error copying files
				await DetectResult();
				return;
			}

			var dataPath = Environment.ExpandEnvironmentVariables("%LocalAppData%\\KyraFiles");
			if (IsSetAsDefaultFileManager)
			{
				var aliasPath = Environment.ExpandEnvironmentVariables(@"%LocalAppData%\Microsoft\WindowsApps\kyrafiles.exe");
				if (!File.Exists(aliasPath))
				{
					App.Logger.LogWarning("Cannot set KyraFiles as default file manager because {AliasPath} does not exist.", aliasPath);
					await DetectResult();
					return;
				}
			}
			else
			{
				RemoveLauncherArtifacts(dataPath);
			}

			try
			{
				var regFile = Path.Combine(destFolder, IsSetAsDefaultFileManager ? "SetKyraFilesAsDefault.reg" : "UnsetKyraFilesAsDefault.reg");
				using var regProcess = Process.Start(new ProcessStartInfo("reg.exe", @$"import ""{regFile}""") { CreateNoWindow = true, UseShellExecute = false });
				if (regProcess is not null)
					await regProcess.WaitForExitAsync();
			}
			catch (Exception ex)
			{
				App.Logger.LogWarning(ex, "Error importing default file manager registry file");
			}

			if (!IsSetAsDefaultFileManager)
				ExplorerWindowRedirector.RemoveOwnedDefaultRegistrations();

			await DetectResult();
		}

		private static void RemoveLauncherArtifacts(string dataPath)
		{
			if (!Directory.Exists(dataPath))
				return;

			string[] patterns = ["KyraFiles.App.Launcher.exe", "*.dll", "*.reg", "Branch.txt"];
			foreach (var pattern in patterns)
			{
				foreach (var file in Directory.GetFiles(dataPath, pattern))
					SafetyExtensions.IgnoreExceptions(() => File.Delete(file), App.Logger);
			}
		}

		private Task DetectResult()
		{
			IsSetAsDefaultFileManager = DetectIsSetAsDefaultFileManager();
			if (!IsSetAsDefaultFileManager)
			{
				IsSetAsOpenFileDialog = false;
				return SetAsOpenFileDialogAsync();
			}

			return Task.CompletedTask;
		}

		private async Task SetAsOpenFileDialogAsync()
		{
			// Make sure IsSetAsDefaultFileManager is updated
			await Task.Yield();
			if (IsSetAsOpenFileDialog == DetectIsSetAsOpenFileDialog())
				return;

			var destFolder = Path.Combine(ApplicationData.Current.LocalFolder.Path, "KyraFilesOpenDialog");

			// KyraFiles: unregistering uses the registered copies; recopying would fail while an app has them loaded
			if (IsSetAsOpenFileDialog && !CopyKyraFilesOpenDialogAssets(destFolder))
			{
				// Error copying files
				goto DetectResult;
			}

			try
			{
				// KyraFiles: only the DLLs built for this machine exist (see tools/Build-Native.ps1)
				string[] dialogDlls = ["KyraFiles.App.OpenDialog64.dll", "KyraFiles.App.SaveDialog64.dll"];
				if (IsSetAsOpenFileDialog && !dialogDlls.Any(d => File.Exists(Path.Combine(destFolder, d))))
				{
					App.Logger.LogWarning("Cannot enable custom file dialogs because dialog DLLs were not found in {Folder}.", destFolder);
					goto DetectResult;
				}

				foreach (var dll in dialogDlls)
				{
					var dllPath = Path.Combine(destFolder, dll);
					if (!File.Exists(dllPath))
						continue;

					using var regProc = Process.Start("regsvr32.exe", @$"/s /n {(!IsSetAsOpenFileDialog ? "/u" : "")} /i:user ""{dllPath}""");
					if (regProc is not null)
					{
						await regProc.WaitForExitAsync();
						if (regProc.ExitCode != 0)
							App.Logger.LogWarning("regsvr32 failed for {Dll} with exit code {ExitCode}", dll, regProc.ExitCode);
					}
				}

				if (!IsSetAsOpenFileDialog)
					ExplorerWindowRedirector.RemoveOpenFileDialogRegistrations();
			}
			catch (Exception ex)
			{
				App.Logger.LogWarning(ex, "Error registering the custom file dialogs");
			}

		DetectResult:
			IsSetAsOpenFileDialog = DetectIsSetAsOpenFileDialog();
		}

		// KyraFiles: skip files already copied; the dialog DLLs stay loaded in any app that used them
		private static bool CopyKyraFilesOpenDialogAssets(string destFolder)
		{
			Directory.CreateDirectory(destFolder);
			foreach (var file in Directory.GetFiles(Path.Combine(Package.Current.InstalledLocation.Path, "Assets", "KyraFilesOpenDialog")))
			{
				var source = new FileInfo(file);
				var dest = new FileInfo(Path.Combine(destFolder, source.Name));
				if (dest.Exists && dest.Length == source.Length && dest.LastWriteTimeUtc == source.LastWriteTimeUtc)
					continue;

				if (!SafetyExtensions.IgnoreExceptions(() => File.Copy(file, dest.FullName, true), App.Logger))
					return false;
			}

			return true;
		}

		private async Task ImportSettingsAsync()
		{
			string[] extensions = [Strings.ZipFileCapitalized.GetLocalizedResource(), "*.zip"];
			bool result = CommonDialogService.Open_FileOpenDialog(MainWindow.Instance.WindowHandle, false, extensions, Environment.SpecialFolder.Desktop, out var filePath);
			if (!result)
				return;

			try
			{
				var file = await StorageHelpers.ToStorageItem<BaseStorageFile>(filePath);
				if (file is null)
					throw new IOException($"The selected settings file '{filePath}' could not be read.");

				if (await ZipStorageFolder.FromStorageFileAsync(file) is not ZipStorageFolder zipFolder)
					return;

				var localFolderPath = ApplicationData.Current.LocalFolder.Path;
				var settingsFolder = await StorageFolder.GetFolderFromPathAsync(Path.Combine(localFolderPath, Constants.LocalSettings.SettingsFolderName));

				// Import user settings
				var userSettingsFile = await zipFolder.GetFileAsync(Constants.LocalSettings.UserSettingsFileName);
				string importSettings = await userSettingsFile.ReadTextAsync();
				UserSettingsService.ImportSettings(importSettings);

				// Import file tags list and DB
				var fileTagsList = await zipFolder.GetFileAsync(Constants.LocalSettings.FileTagSettingsFileName);
				string importTags = await fileTagsList.ReadTextAsync();
				fileTagsSettingsService.ImportSettings(importTags);
				var fileTagsDB = await zipFolder.GetFileAsync(Constants.LocalSettings.FileTagSettingsDatabaseFileName);
				string importTagsDB = await fileTagsDB.ReadTextAsync();
				var tagDbInstance = FileTagsHelper.GetDbInstance();
				tagDbInstance.Import(importTagsDB);

				// Import layout preferences and DB
				var layoutPrefsDB = await zipFolder.GetFileAsync(Constants.LocalSettings.UserSettingsDatabaseFileName);
				string importPrefsDB = await layoutPrefsDB.ReadTextAsync();
				var layoutDbInstance = LayoutPreferencesManager.GetDatabaseManagerInstance();
				layoutDbInstance.Import(importPrefsDB);
			}
			catch (Exception ex)
			{
				App.Logger.LogWarning(ex, "Error importing settings");
				UIHelpers.CloseAllDialogs();
				await DialogDisplayHelper.ShowDialogAsync(Strings.SettingsImportErrorTitle.GetLocalizedResource(), Strings.SettingsImportErrorDescription.GetLocalizedResource());
			}
		}

		private async Task ExportSettingsAsync()
		{
			string[] extensions = [Strings.ZipFileCapitalized.GetLocalizedResource(), "*.zip"];
			bool result = CommonDialogService.Open_FileSaveDialog(MainWindow.Instance.WindowHandle, false, extensions, Environment.SpecialFolder.Desktop, out var filePath);
			if (!result)
				return;

			if (!filePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
				filePath += ".zip";

			try
			{
				var handle = Win32PInvoke.CreateFileFromAppW(
					filePath,
					(uint)(FILE_ACCESS_RIGHTS.FILE_GENERIC_READ | FILE_ACCESS_RIGHTS.FILE_GENERIC_WRITE),
					Win32PInvoke.FILE_SHARE_READ | Win32PInvoke.FILE_SHARE_WRITE,
					nint.Zero,
					Win32PInvoke.CREATE_NEW,
					0,
					nint.Zero);

				Win32PInvoke.CloseHandle(handle);

				var file = await StorageHelpers.ToStorageItem<BaseStorageFile>(filePath);
				if (file is null)
					throw new IOException($"The settings export file '{filePath}' could not be opened.");

				await ZipStorageFolder.InitArchive(file, OutArchiveFormat.Zip);

				if (await ZipStorageFolder.FromStorageFileAsync(file) is not ZipStorageFolder zipFolder)
					return;

				var localFolderPath = ApplicationData.Current.LocalFolder.Path;

				// Export user settings
				var exportSettings = UTF8Encoding.UTF8.GetBytes((string)UserSettingsService.ExportSettings());
				await zipFolder.CreateFileAsync(new MemoryStream(exportSettings), Constants.LocalSettings.UserSettingsFileName, CreationCollisionOption.ReplaceExisting);

				// Export file tags list and DB
				var exportTags = UTF8Encoding.UTF8.GetBytes((string)fileTagsSettingsService.ExportSettings());
				await zipFolder.CreateFileAsync(new MemoryStream(exportTags), Constants.LocalSettings.FileTagSettingsFileName, CreationCollisionOption.ReplaceExisting);
				var tagDbInstance = FileTagsHelper.GetDbInstance();
				byte[] exportTagsDB = UTF8Encoding.UTF8.GetBytes(tagDbInstance.Export());
				await zipFolder.CreateFileAsync(new MemoryStream(exportTagsDB), Constants.LocalSettings.FileTagSettingsDatabaseFileName, CreationCollisionOption.ReplaceExisting);

				// Export layout preferences DB
				var layoutDbInstance = LayoutPreferencesManager.GetDatabaseManagerInstance();
				byte[] exportPrefsDB = UTF8Encoding.UTF8.GetBytes(layoutDbInstance.Export());
				await zipFolder.CreateFileAsync(new MemoryStream(exportPrefsDB), Constants.LocalSettings.UserSettingsDatabaseFileName, CreationCollisionOption.ReplaceExisting);
			}
			catch (Exception ex)
			{
				App.Logger.LogWarning(ex, "Error exporting settings");
			}
		}

		private bool DetectIsSetAsDefaultFileManager()
			=> ExplorerWindowRedirector.IsDefaultFileManager();

		private bool DetectIsSetAsOpenFileDialog()
		{
			using var subkeyOpen = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Classes\CLSID\{DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7}");
			using var subkeySave = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Classes\CLSID\{C0B4E2F3-BA21-4773-8DBA-335EC946EB8B}");

			var isSetAsOpenDialog = subkeyOpen?.GetValue(string.Empty) as string == "KyraFilesOpenDialog class";
			var isSetAsSaveDialog = subkeySave?.GetValue(string.Empty) as string == "KyraFilesSaveDialog class";

			return isSetAsOpenDialog || isSetAsSaveDialog;
		}

		private bool isSetAsDefaultFileManager;
		public bool IsSetAsDefaultFileManager
		{
			get => isSetAsDefaultFileManager;
			set => SetProperty(ref isSetAsDefaultFileManager, value);
		}

		private bool isSetAsOpenFileDialog;
		public bool IsSetAsOpenFileDialog
		{
			get => isSetAsOpenFileDialog;
			set => SetProperty(ref isSetAsOpenFileDialog, value);
		}

		public bool IsAppEnvironmentDev
		{
			get => AppLifecycleHelper.AppEnvironment is AppEnvironment.Dev;
		}

		private FileSavePicker InitializeWithWindow(FileSavePicker obj)
		{
			WinRT.Interop.InitializeWithWindow.Initialize(obj, MainWindow.Instance.WindowHandle);

			return obj;
		}

		private FileOpenPicker InitializeWithWindow(FileOpenPicker obj)
		{
			WinRT.Interop.InitializeWithWindow.Initialize(obj, MainWindow.Instance.WindowHandle);

			return obj;
		}

		private bool openOnWindowsStartup;
		public bool OpenOnWindowsStartup
		{
			get => openOnWindowsStartup;
			set => SetProperty(ref openOnWindowsStartup, value);
		}

		private bool canOpenOnWindowsStartup;
		public bool CanOpenOnWindowsStartup
		{
			get => canOpenOnWindowsStartup;
			set => SetProperty(ref canOpenOnWindowsStartup, value);
		}

		public bool LeaveAppRunning
		{
			get => UserSettingsService.GeneralSettingsService.LeaveAppRunning;
			set
			{
				if (value != UserSettingsService.GeneralSettingsService.LeaveAppRunning)
				{
					UserSettingsService.GeneralSettingsService.LeaveAppRunning = value;

					OnPropertyChanged();
				}
			}
		}

		public bool ShowSystemTrayIcon
		{
			get => UserSettingsService.GeneralSettingsService.ShowSystemTrayIcon;
			set
			{
				if (value != UserSettingsService.GeneralSettingsService.ShowSystemTrayIcon)
				{
					UserSettingsService.GeneralSettingsService.ShowSystemTrayIcon = value;

					OnPropertyChanged();
				}
			}
		}

		// TODO remove when feature is marked as stable
		public bool ShowFlattenOptions
		{
			get => UserSettingsService.GeneralSettingsService.ShowFlattenOptions;
			set
			{
				if (value == UserSettingsService.GeneralSettingsService.ShowFlattenOptions)
					return;

				UserSettingsService.GeneralSettingsService.ShowFlattenOptions = value;
				OnPropertyChanged();
			}
		}

		public bool EnableThumbnailCache
		{
			get => UserSettingsService.GeneralSettingsService.EnableThumbnailCache;
			set
			{
				if (value != UserSettingsService.GeneralSettingsService.EnableThumbnailCache)
				{
					UserSettingsService.GeneralSettingsService.EnableThumbnailCache = value;
					OnPropertyChanged();
				}
			}
		}

		public double ThumbnailCacheSizeLimit
		{
			get => UserSettingsService.GeneralSettingsService.ThumbnailCacheSizeLimit;
			set
			{
				if (value != UserSettingsService.GeneralSettingsService.ThumbnailCacheSizeLimit)
				{
					UserSettingsService.GeneralSettingsService.ThumbnailCacheSizeLimit = value;
					OnPropertyChanged();
				}
			}
		}

		private string cacheSizeText = string.Empty;
		public string CacheSizeText
		{
			get => cacheSizeText;
			set => SetProperty(ref cacheSizeText, value);
		}

		private bool isClearCacheButtonEnabled;
		public bool IsClearCacheButtonEnabled
		{
			get => isClearCacheButtonEnabled;
			set => SetProperty(ref isClearCacheButtonEnabled, value);
		}

		private async Task ClearThumbnailCacheAsync()
		{
			//TODO: Clear thumbnail cache.
		}

		private async Task UpdateCacheSizeAsync()
		{
			//TODO: Get thumbnail cache size and update CacheSizeText and IsClearCacheButtonEnabled accordingly.
		}

		public async Task OpenFilesOnWindowsStartupAsync()
		{
			var stateMode = await ReadState();

			bool state = stateMode switch
			{
				StartupTaskState.Enabled => true,
				StartupTaskState.EnabledByPolicy => true,
				StartupTaskState.DisabledByPolicy => false,
				StartupTaskState.DisabledByUser => false,
				_ => false,
			};

			if (state != OpenOnWindowsStartup)
			{
				try
				{
					StartupTask startupTask = await StartupTask.GetAsync("3AA55462-A5FA-4933-88C4-712D0B6CDEBB");
					if (OpenOnWindowsStartup)
						await startupTask.RequestEnableAsync();
					else
						startupTask.Disable();
					await DetectOpenFilesAtStartupAsync();
				}
				catch (COMException ex)
				{
					App.Logger?.LogWarning(ex, "RPC server unavailable, returning default state");
				}
			}
		}

		public async Task DetectOpenFilesAtStartupAsync()
		{
			var stateMode = await ReadState();

			switch (stateMode)
			{
				case StartupTaskState.Disabled:
					CanOpenOnWindowsStartup = true;
					OpenOnWindowsStartup = false;
					break;
				case StartupTaskState.Enabled:
					CanOpenOnWindowsStartup = true;
					OpenOnWindowsStartup = true;
					break;
				case StartupTaskState.DisabledByPolicy:
					CanOpenOnWindowsStartup = false;
					OpenOnWindowsStartup = false;
					break;
				case StartupTaskState.DisabledByUser:
					CanOpenOnWindowsStartup = false;
					OpenOnWindowsStartup = false;
					break;
				case StartupTaskState.EnabledByPolicy:
					CanOpenOnWindowsStartup = false;
					OpenOnWindowsStartup = true;
					break;
			}
		}

		public async Task<StartupTaskState> ReadState()
		{
			try
			{
				var state = await StartupTask.GetAsync("3AA55462-A5FA-4933-88C4-712D0B6CDEBB");
				return state.State;
			}
			catch (COMException ex)
			{
				App.Logger?.LogWarning(ex, "RPC server unavailable, returning default state");
				return StartupTaskState.Disabled;
			}
		}
	}
}
