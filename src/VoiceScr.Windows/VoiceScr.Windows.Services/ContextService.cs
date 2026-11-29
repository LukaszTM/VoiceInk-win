using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using VoiceScr.Windows.Core;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace VoiceScr.Windows.Services;

public static class ContextService
{
	private struct RECT
	{
		public int L;

		public int T;

		public int R;

		public int B;
	}

	private struct INPUT
	{
		public uint type;

		public KI ki;

		public long pad;
	}

	private struct KI
	{
		public ushort vk;

		public ushort scan;

		public uint flags;

		public uint time;

		public nint extra;
	}

	private const int MaxChars = 6000;

	[DllImport("user32.dll")]
	private static extern nint GetForegroundWindow();

	[DllImport("user32.dll")]
	private static extern bool GetWindowRect(nint h, out RECT r);

	[DllImport("user32.dll")]
	private static extern uint GetClipboardSequenceNumber();

	[DllImport("user32.dll")]
	private static extern uint SendInput(uint n, INPUT[] inputs, int size);

	public static async Task<DictationContext> CaptureAsync(ResolvedConfig cfg, WindowInfo win)
	{
		WindowInfo win2 = win;
		DictationContext ctx = new DictationContext
		{
			Window = win2
		};
		try
		{
			nint hwnd = GetForegroundWindow();
			if (cfg.UseSelectedTextContext)
			{
				DictationContext dictationContext = ctx;
				dictationContext.SelectedText = await Guarded(() => Task.Run(() => GetSelectedText(win2)), 1500);
			}
			if (cfg.UseClipboardContext)
			{
				DictationContext dictationContext = ctx;
				dictationContext.ClipboardText = await Guarded(() => RunSta(GetClipboardText), 800);
			}
			if (cfg.UseScreenContext)
			{
				DictationContext dictationContext = ctx;
				dictationContext.ScreenText = await Guarded(() => Task.Run(() => OcrWindow(hwnd)), 4000);
			}
		}
		catch
		{
		}
		return ctx;
	}

	private static async Task<string?> Guarded(Func<Task<string?>> f, int ms)
	{
		_ = 1;
		try
		{
			Task<string?> t = f();
			if (await Task.WhenAny(t, Task.Delay(ms)) != t)
			{
				return null;
			}
			string text = await t;
			if (string.IsNullOrWhiteSpace(text))
			{
				return null;
			}
			text = text.Trim();
			return (text.Length > 6000) ? text.Substring(0, 6000) : text;
		}
		catch
		{
			return null;
		}
	}

	private static Task<string?> RunSta(Func<string?> f)
	{
		Func<string?> f2 = f;
		TaskCompletionSource<string?> tcs = new TaskCompletionSource<string>();
		Thread thread = new Thread((ThreadStart)delegate
		{
			try
			{
				tcs.TrySetResult(f2());
			}
			catch
			{
				tcs.TrySetResult(null);
			}
		});
		thread.SetApartmentState(ApartmentState.STA);
		thread.IsBackground = true;
		thread.Start();
		return tcs.Task;
	}

	private static string? GetClipboardText()
	{
		for (int i = 0; i < 5; i++)
		{
			try
			{
				return Clipboard.ContainsText() ? Clipboard.GetText() : null;
			}
			catch
			{
				Thread.Sleep(30);
			}
		}
		return null;
	}

	private static string? GetSelectedText(WindowInfo win)
	{
		try
		{
			AutomationElement focusedElement = AutomationElement.FocusedElement;
			if (focusedElement != null && focusedElement.TryGetCurrentPattern(TextPattern.Pattern, out var patternObject))
			{
				TextPatternRange[] selection = ((TextPattern)patternObject).GetSelection();
				StringBuilder stringBuilder = new StringBuilder();
				TextPatternRange[] array = selection;
				foreach (TextPatternRange textPatternRange in array)
				{
					stringBuilder.Append(textPatternRange.GetText(6000));
					if (stringBuilder.Length >= 6000)
					{
						break;
					}
				}
				string text = stringBuilder.ToString();
				if (!string.IsNullOrWhiteSpace(text))
				{
					return text;
				}
			}
		}
		catch
		{
		}
		return CopyFallback().GetAwaiter().GetResult();
	}

	private static Task<string?> CopyFallback()
	{
		return RunSta(delegate
		{
			Dictionary<string, object> backup = null;
			try
			{
				backup = Backup();
				uint clipboardSequenceNumber = GetClipboardSequenceNumber();
				SendCtrlC();
				for (int i = 0; i < 12; i++)
				{
					if (GetClipboardSequenceNumber() != clipboardSequenceNumber)
					{
						break;
					}
					Thread.Sleep(25);
				}
				if (GetClipboardSequenceNumber() == clipboardSequenceNumber)
				{
					return (string?)null;
				}
				return GetClipboardText();
			}
			catch
			{
				return (string?)null;
			}
			finally
			{
				Restore(backup);
			}
		});
	}

	private static Dictionary<string, object>? Backup()
	{
		try
		{
			IDataObject dataObject = Clipboard.GetDataObject();
			if (dataObject == null)
			{
				return new Dictionary<string, object>();
			}
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			string[] formats = dataObject.GetFormats(autoConvert: false);
			foreach (string text in formats)
			{
				try
				{
					object obj = dataObject.GetData(text, autoConvert: false);
					if ((obj is string || obj is MemoryStream || obj is string[]) ? true : false)
					{
						if (obj is MemoryStream memoryStream)
						{
							obj = memoryStream.ToArray();
						}
						dictionary[text] = obj;
					}
				}
				catch
				{
				}
			}
			return dictionary;
		}
		catch
		{
			return null;
		}
	}

	private static void Restore(Dictionary<string, object>? backup)
	{
		if (backup == null)
		{
			return;
		}
		for (int i = 0; i < 5; i++)
		{
			try
			{
				if (backup.Count == 0)
				{
					Clipboard.Clear();
					break;
				}
				DataObject dataObject = new DataObject();
				foreach (KeyValuePair<string, object> item in backup)
				{
					dataObject.SetData(item.Key, (item.Value is byte[] buffer) ? new MemoryStream(buffer) : item.Value);
				}
				Clipboard.SetDataObject(dataObject, copy: true);
				break;
			}
			catch
			{
				Thread.Sleep(30);
			}
		}
	}

	private static void SendCtrlC()
	{
		INPUT[] array = new INPUT[4]
		{
			Key(17, 0u),
			Key(67, 0u),
			Key(67, 2u),
			Key(17, 2u)
		};
		SendInput((uint)array.Length, array, Marshal.SizeOf<INPUT>());
		static INPUT Key(ushort vk, uint fl)
		{
			INPUT result = default(INPUT);
			result.type = 1u;
			result.ki = new KI
			{
				vk = vk,
				flags = fl
			};
			return result;
		}
	}

	private static string? OcrWindow(nint hwnd)
	{
		try
		{
			if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd, out var r))
			{
				return null;
			}
			int num = r.R - r.L;
			int num2 = r.B - r.T;
			if (num < 20 || num2 < 20 || num > 8000 || num2 > 8000)
			{
				return null;
			}
			using Bitmap bitmap = new Bitmap(num, num2, PixelFormat.Format32bppArgb);
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.CopyFromScreen(r.L, r.T, 0, 0, new System.Drawing.Size(num, num2));
			}
			using MemoryStream memoryStream = new MemoryStream();
			bitmap.Save(memoryStream, ImageFormat.Png);
			return RecognizePng(memoryStream.ToArray());
		}
		catch
		{
			return null;
		}
	}

	private static string? RecognizePng(byte[] png)
	{
		try
		{
			OcrEngine ocrEngine = OcrEngine.TryCreateFromUserProfileLanguages();
			if (ocrEngine == null)
			{
				return null;
			}
			using IRandomAccessStream stream = new MemoryStream(png).AsRandomAccessStream();
			using SoftwareBitmap bitmap = BitmapDecoder.CreateAsync(stream).AsTask().GetAwaiter()
				.GetResult()
				.GetSoftwareBitmapAsync()
				.AsTask()
				.GetAwaiter()
				.GetResult();
			return ocrEngine.RecognizeAsync(bitmap).AsTask().GetAwaiter()
				.GetResult()
				.Text;
		}
		catch
		{
			return null;
		}
	}
}
