using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace AnxACv3
{

internal sealed class PhysicalMouseMonitor : IDisposable
{
	private readonly Action<bool, bool> stateChanged;

	private readonly ManualResetEvent ready = new ManualResetEvent(initialState: false);

	private readonly Thread thread;

	private Native.MouseHookProc hookProc;

	private IntPtr hook;

	private uint threadId;

	private volatile bool disposed;

	internal PhysicalMouseMonitor(Action<bool, bool> stateChanged)
	{
		this.stateChanged = stateChanged;
		thread = new Thread(Run);
		thread.IsBackground = true;
		thread.Name = "AnarquiaMouseMonitor";
		thread.Priority = ThreadPriority.Normal;
		thread.Start();
		ready.WaitOne(1000);
	}

	private void Run()
	{
		threadId = Native.GetCurrentThreadId();
		hookProc = Hook;
		hook = Native.SetWindowsHookEx(14, hookProc, Native.GetModuleHandle(null), 0u);
		ready.Set();
		Native.MSG message;
		while (Native.GetMessage(out message, IntPtr.Zero, 0u, 0u) > 0)
		{
		}
		if (hook != IntPtr.Zero)
		{
			Native.UnhookWindowsHookEx(hook);
		}
		hook = IntPtr.Zero;
	}

	private IntPtr Hook(int code, IntPtr wParam, IntPtr lParam)
	{
		if (code >= 0)
		{
			int num = wParam.ToInt32();
			if (num == 513 || num == 514 || num == 516 || num == 517)
			{
				int num2 = Marshal.ReadInt32(lParam, 12);
				if ((num2 & 3) == 0)
				{
					stateChanged(num == 513 || num == 514, num == 513 || num == 516);
				}
			}
		}
		return Native.CallNextHookEx(hook, code, wParam, lParam);
	}

	public void Dispose()
	{
		if (!disposed)
		{
			disposed = true;
			if (threadId != 0)
			{
				Native.PostThreadMessage(threadId, 18u, IntPtr.Zero, IntPtr.Zero);
			}
			if (thread.IsAlive)
			{
				thread.Join(500);
			}
			ready.Dispose();
		}
	}
}
}
