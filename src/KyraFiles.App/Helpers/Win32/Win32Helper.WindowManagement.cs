// Copyright (c) 2024 KyraFiles contributors
// Licensed under the MIT License. See the LICENSE.

using Microsoft.Extensions.Logging;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KyraFiles.App.Helpers
{
	/// <summary>
	/// Provides static helper for Win32.
	/// </summary>
	public static partial class Win32Helper
	{
		/// <summary>
		/// Brings the app window to foreground.
		/// </summary>
		/// <remarks>
		/// For more information, visit
		/// <br/>
		/// - <a href="https://stackoverflow.com/questions/1544179/what-are-the-differences-between-bringwindowtotop-setforegroundwindow-setwindo" />
		/// <br/>
		/// - <a href="https://stackoverflow.com/questions/916259/win32-bring-a-window-to-top" />
		/// </remarks>
		/// <param name="hWnd">The window handle to bring.</param>
		public static unsafe void BringToForegroundEx(Windows.Win32.Foundation.HWND hWnd)
		{
			var hCurWnd = PInvoke.GetForegroundWindow();

			// Nothing to do if we already are the foreground window. Running the rest
			// unconditionally calls SetFocus(hWnd) on the top-level HWND, which drops
			// XAML focus to the window root and breaks arrow-key navigation after a
			// click on a non-name column of a selected Details-layout row.
			if (hCurWnd == hWnd)
				return;

			if (PInvoke.IsIconic(hWnd))
				PInvoke.ShowWindow(hWnd, SHOW_WINDOW_CMD.SW_RESTORE);

			var dwMyID = PInvoke.GetCurrentThreadId();
			var dwCurID = PInvoke.GetWindowThreadProcessId(hCurWnd);
			var attached = dwCurID != 0 && dwCurID != dwMyID && PInvoke.AttachThreadInput(dwCurID, dwMyID, true);

			PInvoke.SetWindowPos(hWnd, (Windows.Win32.Foundation.HWND)(-1), 0, 0, 0, 0, SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOMOVE);
			PInvoke.SetWindowPos(hWnd, (Windows.Win32.Foundation.HWND)(-2), 0, 0, 0, 0, SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOMOVE);
			var br = PInvoke.BringWindowToTop(hWnd);
			var fgSet = PInvoke.SetForegroundWindow(hWnd);
			PInvoke.SetFocus(hWnd);
			PInvoke.SetActiveWindow(hWnd);
			if (attached)
				PInvoke.AttachThreadInput(dwCurID, dwMyID, false);

			var fgAfter = PInvoke.GetForegroundWindow();
			if (fgAfter != hWnd)
			{
				PInvoke.SwitchToThisWindow(hWnd, true);
				var fgFinal = PInvoke.GetForegroundWindow();
				if (fgFinal != hWnd)
				{
					App.Logger?.LogInformation(
						$"BringToForegroundEx miss: hWnd=0x{(nint)hWnd.Value:X}, curFg=0x{(nint)hCurWnd.Value:X}, dwCurID={dwCurID}, dwMyID={dwMyID}, attached={attached}, br={br}, fgSet={fgSet}, fgAfter=0x{(nint)fgAfter.Value:X}, fgFinal=0x{(nint)fgFinal.Value:X}");
				}
			}
		}

		/// <summary>
		/// Force window to stay at bottom of other upper windows.
		/// </summary>
		/// <param name="lParam">The lParam of the message.</param>
		public static void ForceWindowPosition(nint lParam)
		{
			var windowPos = Marshal.PtrToStructure<WINDOWPOS>(lParam);
			windowPos.flags |= SET_WINDOW_POS_FLAGS.SWP_NOZORDER;
			Marshal.StructureToPtr(windowPos, lParam, false);
		}

		/// <summary>
		/// Applies the WS_EX_LAYOUTRTL extended style so the window's non-client area is mirrored.
		/// </summary>
		/// <param name="hWnd">The window handle.</param>
		public static void EnableRtlLayout(nint hWnd)
		{
			var hwnd = new Windows.Win32.Foundation.HWND(hWnd);
			var exStyle = PInvoke.GetWindowLongPtr(hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
			PInvoke.SetWindowLongPtr(hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, exStyle | (nint)WINDOW_EX_STYLE.WS_EX_LAYOUTRTL);
		}
	}
}
