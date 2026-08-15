using System;
using System.IO;
using System.Media;
using System.Text;
using System.Threading;

namespace AnxACv3
{

internal sealed class AudioFeedback : IDisposable
{
	private readonly AutoResetEvent wake = new AutoResetEvent(initialState: false);

	private readonly Thread worker;

	private volatile bool running = true;

	private int pending;

	private volatile string profile = "GPro";

	private readonly SoundPlayer gpro;

	private readonly SoundPlayer logitech;

	private readonly SoundPlayer razer;

	internal AudioFeedback(string appFolder)
	{
		gpro = CreatePlayer(appFolder, "GPro.wav", 1150, 12);
		logitech = CreatePlayer(appFolder, "Logitech.wav", 1500, 9);
		razer = CreatePlayer(appFolder, "Razer.wav", 900, 15);
		worker = new Thread(Loop);
		worker.IsBackground = true;
		worker.Name = "AnarquiaAudio";
		worker.Priority = ThreadPriority.BelowNormal;
		worker.Start();
	}

	private SoundPlayer CreatePlayer(string folder, string file, int hz, int lengthMs)
	{
		string text = Path.Combine(folder, "Sounds", file);
		if (File.Exists(text))
		{
			return new SoundPlayer(text);
		}
		return new SoundPlayer(new MemoryStream(BuildClickWave(hz, lengthMs)));
	}

	private byte[] BuildClickWave(int frequency, int milliseconds)
	{
		int num = Math.Max(1, 22050 * milliseconds / 1000);
		byte[] array = new byte[num * 2];
		Random random = new Random(frequency + milliseconds);
		for (int i = 0; i < num; i++)
		{
			double num2 = 1.0 - (double)i / (double)num;
			double num3 = Math.Sin(Math.PI * 2.0 * (double)frequency * (double)i / 22050.0);
			short num4 = (short)((num3 * 0.55 + (random.NextDouble() * 2.0 - 1.0) * 0.45) * num2 * 10000.0);
			array[i * 2] = (byte)((uint)num4 & 0xFFu);
			array[i * 2 + 1] = (byte)((uint)(num4 >> 8) & 0xFFu);
		}
		byte[] array2 = new byte[44 + array.Length];
		Encoding.ASCII.GetBytes("RIFF").CopyTo(array2, 0);
		BitConverter.GetBytes(36 + array.Length).CopyTo(array2, 4);
		Encoding.ASCII.GetBytes("WAVEfmt ").CopyTo(array2, 8);
		BitConverter.GetBytes(16).CopyTo(array2, 16);
		BitConverter.GetBytes((short)1).CopyTo(array2, 20);
		BitConverter.GetBytes((short)1).CopyTo(array2, 22);
		BitConverter.GetBytes(22050).CopyTo(array2, 24);
		BitConverter.GetBytes(44100).CopyTo(array2, 28);
		BitConverter.GetBytes((short)2).CopyTo(array2, 32);
		BitConverter.GetBytes((short)16).CopyTo(array2, 34);
		Encoding.ASCII.GetBytes("data").CopyTo(array2, 36);
		BitConverter.GetBytes(array.Length).CopyTo(array2, 40);
		array.CopyTo(array2, 44);
		return array2;
	}

	internal void SetProfile(string value)
	{
		profile = value;
	}

	internal void NotifyClick()
	{
		Interlocked.Exchange(ref pending, 1);
		wake.Set();
	}

	private void Loop()
	{
		while (running)
		{
			wake.WaitOne();
			if (!running)
			{
				break;
			}
			if (Interlocked.Exchange(ref pending, 0) == 0)
			{
				continue;
			}
			try
			{
				if (profile == "Logitech")
				{
					logitech.Play();
				}
				else if (profile == "Razer")
				{
					razer.Play();
				}
				else
				{
					gpro.Play();
				}
			}
			catch
			{
			}
		}
	}

	public void Dispose()
	{
		running = false;
		wake.Set();
		if (worker != null && worker.IsAlive)
		{
			worker.Join(250);
		}
		wake.Dispose();
		gpro.Dispose();
		logitech.Dispose();
		razer.Dispose();
	}
}
}
