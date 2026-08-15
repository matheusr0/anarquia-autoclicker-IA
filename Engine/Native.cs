using System;
using System.Runtime.InteropServices;
using System.Text;

namespace AnxACv3
{

internal static class Native
{
	internal delegate IntPtr MouseHookProc(int code, IntPtr wParam, IntPtr lParam);

	internal struct POINT
	{
		internal int x;

		internal int y;
	}

	internal struct CURSORINFO
	{
		internal int size;

		internal int flags;

		internal IntPtr cursor;

		internal POINT position;
	}

	internal struct INPUT
	{
		internal uint type;

		internal MOUSEINPUT mouse;
	}

	internal struct MOUSEINPUT
	{
		internal int dx;

		internal int dy;

		internal uint mouseData;

		internal uint dwFlags;

		internal uint time;

		internal UIntPtr extraInfo;
	}

	internal struct MSG
	{
		internal IntPtr window;

		internal uint message;

		internal UIntPtr wParam;

		internal IntPtr lParam;

		internal uint time;

		internal POINT point;
	}

	internal const int WH_MOUSE_LL = 14;

	internal const int WM_HOTKEY = 786;

	internal const int WM_NCLBUTTONDOWN = 161;

	internal const int HTCAPTION = 2;

	internal const int WM_LBUTTONDOWN = 513;

	internal const int WM_LBUTTONUP = 514;

	internal const int WM_RBUTTONDOWN = 516;

	internal const int WM_RBUTTONUP = 517;

	internal const uint MOUSEEVENTF_LEFTDOWN = 2u;

	internal const uint MOUSEEVENTF_LEFTUP = 4u;

	internal const uint MOUSEEVENTF_RIGHTDOWN = 8u;

	internal const uint MOUSEEVENTF_RIGHTUP = 16u;

	[DllImport("user32.dll", SetLastError = true)]
	internal static extern IntPtr SetWindowsHookEx(int idHook, MouseHookProc callback, IntPtr module, uint threadId);

	[DllImport("user32.dll")]
	internal static extern bool UnhookWindowsHookEx(IntPtr hook);

	[DllImport("user32.dll")]
	internal static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	internal static extern IntPtr GetModuleHandle(string moduleName);

	[DllImport("user32.dll")]
	internal static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);

	[DllImport("user32.dll")]
	internal static extern bool UnregisterHotKey(IntPtr window, int id);

	[DllImport("user32.dll")]
	internal static extern IntPtr GetForegroundWindow();

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	internal static extern int GetWindowText(IntPtr window, StringBuilder text, int count);

	[DllImport("user32.dll")]
	internal static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

	[DllImport("user32.dll")]
	internal static extern bool ReleaseCapture();

	[DllImport("user32.dll")]
	internal static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

	[DllImport("user32.dll")]
	internal static extern uint SendInput(uint count, INPUT[] input, int size);

	[DllImport("user32.dll")]
	internal static extern bool GetCursorInfo(ref CURSORINFO info);

	[DllImport("user32.dll")]
	internal static extern IntPtr LoadCursor(IntPtr instance, IntPtr cursorName);

	[DllImport("user32.dll")]
	internal static extern int GetMessage(out MSG message, IntPtr window, uint minimum, uint maximum);

	[DllImport("user32.dll")]
	internal static extern bool PostThreadMessage(uint threadId, uint message, IntPtr wParam, IntPtr lParam);

	[DllImport("kernel32.dll")]
	internal static extern uint GetCurrentThreadId();

	[DllImport("winmm.dll")]
	internal static extern uint timeBeginPeriod(uint period);

	[DllImport("winmm.dll")]
	internal static extern uint timeEndPeriod(uint period);
}
}
