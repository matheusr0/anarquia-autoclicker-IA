using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace AnxACv3
{

internal sealed class ClickEngine : IDisposable
{
	private readonly AutoResetEvent wake = new AutoResetEvent(initialState: false);

	private readonly Thread thread;

	private readonly AudioFeedback audio;

	private readonly Func<bool> allowed;

	private volatile bool running = true;

	private volatile bool leftEnabled;

	private volatile bool rightEnabled;

	private volatile bool hold = true;

	private volatile bool physicalLeft;

	private volatile bool physicalRight;

	private volatile bool sound;

	private volatile int leftCps = 12;

	private volatile int rightCps = 12;

	private volatile int leftVariation = 2;

	private volatile int rightVariation = 2;

	private volatile bool isFiring;

	internal bool IsFiring
	{
		get
		{
			return isFiring;
		}
	}

	internal ClickEngine(AudioFeedback audio, Func<bool> allowed)
	{
		this.audio = audio;
		this.allowed = allowed;
		thread = new Thread(Loop);
		thread.IsBackground = true;
		thread.Name = "AnarquiaClickEngine";
		thread.Priority = ThreadPriority.AboveNormal;
		Native.timeBeginPeriod(1u);
		thread.Start();
	}

	internal void Configure(bool leftEnabled, bool rightEnabled, bool hold, int leftCps, int rightCps, int leftVariation, int rightVariation, bool sound)
	{
		this.leftEnabled = leftEnabled;
		this.rightEnabled = rightEnabled;
		this.hold = hold;
		this.leftCps = leftCps;
		this.rightCps = rightCps;
		this.leftVariation = leftVariation;
		this.rightVariation = rightVariation;
		this.sound = sound;
		wake.Set();
	}

	internal void SetPhysical(bool leftButton, bool down)
	{
		if (leftButton)
		{
			physicalLeft = down;
		}
		else
		{
			physicalRight = down;
		}
		wake.Set();
	}

	private void Loop()
	{
		Random random = new Random(Environment.TickCount * 31);
		long frequency = Stopwatch.Frequency;
		long nextLeft = 0L;
		long nextRight = 0L;
		while (running)
		{
			bool fireLeft = leftEnabled && (!hold || physicalLeft);
			bool fireRight = rightEnabled && (!hold || physicalRight);
			if (!fireLeft)
			{
				nextLeft = 0L;
			}
			if (!fireRight)
			{
				nextRight = 0L;
			}
			if (!leftEnabled && !rightEnabled || (!fireLeft && !fireRight))
			{
				isFiring = false;
				wake.WaitOne();
				continue;
			}
			if (!allowed())
			{
				isFiring = false;
				nextLeft = 0L;
				nextRight = 0L;
				wake.WaitOne(25);
				continue;
			}
			long timestamp = Stopwatch.GetTimestamp();
			isFiring = true;
			bool clicked = false;
			if (fireLeft && (nextLeft == 0L || timestamp >= nextLeft))
			{
				long scheduleBase = (nextLeft == 0L || timestamp - nextLeft > frequency) ? timestamp : nextLeft;
				SendClick(leftButton: true);
				nextLeft = NextDue(random, scheduleBase, frequency, leftCps, leftVariation);
				clicked = true;
			}
			if (fireRight && (nextRight == 0L || timestamp >= nextRight))
			{
				long scheduleBase2 = (nextRight == 0L || timestamp - nextRight > frequency) ? timestamp : nextRight;
				SendClick(leftButton: false);
				nextRight = NextDue(random, scheduleBase2, frequency, rightCps, rightVariation);
				clicked = true;
			}
			if (clicked && sound)
			{
				audio.NotifyClick();
			}
			long next = long.MaxValue;
			if (fireLeft && nextLeft > 0L)
			{
				next = Math.Min(next, nextLeft);
			}
			if (fireRight && nextRight > 0L)
			{
				next = Math.Min(next, nextRight);
			}
			int wait = 1;
			if (next != long.MaxValue)
			{
				wait = Math.Max(1, (int)Math.Ceiling((double)(next - Stopwatch.GetTimestamp()) * 1000.0 / (double)frequency));
			}
			wake.WaitOne(wait);
		}
	}

	private long NextDue(Random random, long now, long frequency, int cps, int variation)
	{
		int minimum = Math.Max(1, cps - variation);
		int maximum = Math.Max(minimum, cps + variation);
		double randomizedCps = (double)minimum + (double)(maximum - minimum) * random.NextDouble();
		double timingVariation = 0.965 + random.NextDouble() * 0.07;
		return now + (long)((double)frequency / (randomizedCps * timingVariation));
	}

	private void SendClick(bool leftButton)
	{
		uint dwFlags = (leftButton ? 2u : 8u);
		uint dwFlags2 = (leftButton ? 4u : 16u);
		Native.INPUT[] array = new Native.INPUT[2];
		array[0].type = 0u;
		array[0].mouse.dwFlags = dwFlags;
		array[1].type = 0u;
		array[1].mouse.dwFlags = dwFlags2;
		Native.SendInput(2u, array, Marshal.SizeOf(typeof(Native.INPUT)));
	}

	public void Dispose()
	{
		running = false;
		wake.Set();
		if (thread.IsAlive)
		{
			thread.Join(500);
		}
		Native.timeEndPeriod(1u);
		wake.Dispose();
	}
}
}
