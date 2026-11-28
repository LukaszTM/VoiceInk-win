using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public static class ModelManager
{
	public static readonly WhisperModelInfo[] Models = ModelCatalog.BuiltInLocalModels.Select((ModelInfo m) => new WhisperModelInfo(m.Id, m.Display, m.Size, m.Description)).ToArray();

	private static readonly HttpClient Http = new HttpClient
	{
		Timeout = TimeSpan.FromHours(2)
	};

	public static string Dir => Path.Combine(AppSettings.Dir, "models");

	public static string PathFor(string name)
	{
		return Path.Combine(Dir, name + ".bin");
	}

	public static bool IsDownloaded(string name)
	{
		return File.Exists(PathFor(name));
	}

	public static async Task DownloadAsync(string name, IProgress<double> progress, CancellationToken ct = default(CancellationToken))
	{
		Directory.CreateDirectory(Dir);
		string requestUri = "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/" + name + ".bin";
		string tmp = PathFor(name) + ".part";
		try
		{
			using HttpResponseMessage resp = await Http.GetAsync(requestUri, HttpCompletionOption.ResponseHeadersRead, ct);
			resp.EnsureSuccessStatusCode();
			long total = resp.Content.Headers.ContentLength.GetValueOrDefault(-1L);
			Stream src = await resp.Content.ReadAsStreamAsync(ct);
			try
			{
				FileStream dst = File.Create(tmp);
				try
				{
					byte[] buf = new byte[81920];
					long done = 0L;
					while (true)
					{
						int num;
						int i = (num = await src.ReadAsync(buf, ct));
						if (num <= 0)
						{
							break;
						}
						await dst.WriteAsync(buf.AsMemory(0, i), ct);
						done += i;
						if (total > 0)
						{
							progress.Report((double)done / (double)total);
						}
					}
				}
				finally
				{
					if (dst != null)
					{
						await dst.DisposeAsync();
					}
				}
			}
			finally
			{
				if (src != null)
				{
					await src.DisposeAsync();
				}
			}
			File.Move(tmp, PathFor(name), overwrite: true);
			progress.Report(1.0);
		}
		catch
		{
			try
			{
				if (File.Exists(tmp))
				{
					File.Delete(tmp);
				}
			}
			catch
			{
			}
			throw;
		}
	}

	public static void Delete(string name)
	{
		TranscriptionService.UnloadLocal();
		if (IsDownloaded(name))
		{
			File.Delete(PathFor(name));
		}
	}

	public static string Import(string sourceFile)
	{
		if (!File.Exists(sourceFile))
		{
			throw new FileNotFoundException("File not found", sourceFile);
		}
		if (!string.Equals(Path.GetExtension(sourceFile), ".bin", StringComparison.OrdinalIgnoreCase))
		{
			throw new InvalidOperationException("Expected a whisper.cpp ggml .bin model file.");
		}
		using (FileStream fileStream = File.OpenRead(sourceFile))
		{
			byte[] array = new byte[4];
			if (fileStream.Read(array, 0, 4) < 4 || array[0] != 108 || array[1] != 109 || array[2] != 103 || array[3] != 103)
			{
				throw new InvalidOperationException("This does not look like a ggml model file (bad header).");
			}
		}
		string text = new string((from c in Path.GetFileNameWithoutExtension(sourceFile)
			select (!Path.GetInvalidFileNameChars().Contains(c)) ? c : '_').ToArray());
		Directory.CreateDirectory(Dir);
		File.Copy(sourceFile, PathFor(text), overwrite: true);
		return text;
	}

	public static string FormatSize(string name)
	{
		try
		{
			long length = new FileInfo(PathFor(name)).Length;
			return (length > 1073741824) ? $"{(double)length / 1073741824.0:0.0} GB" : $"{(double)length / 1048576.0:0} MB";
		}
		catch
		{
			return "";
		}
	}
}
