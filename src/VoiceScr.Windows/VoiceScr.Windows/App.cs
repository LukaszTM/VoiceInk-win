using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using VoiceScr.Windows.Core;
using VoiceScr.Windows.Services;
using VoiceScr.Windows.UI;

namespace VoiceScr.Windows;

public class App : System.Windows.Application
{
	private Mutex? _single;

	private NotifyIcon? _tray;

	private OverlayWindow _overlay;

	private MainWindow? _main;

	private SettingsWindow? _legacySettings;

	private bool _contentLoaded;

	public static App Instance => (App)System.Windows.Application.Current;

	public AppSettings Settings { get; private set; } = new AppSettings();


	public HistoryStore History { get; private set; }

	public ShortcutService Shortcuts { get; private set; }

	public AudioService Audio { get; private set; }

	public DictationPipeline Pipeline { get; private set; }

	public HotkeyService Hotkey => Shortcuts.LegacyHook;

	protected override void OnStartup(StartupEventArgs e)
	{
		base.OnStartup(e);
		_single = new Mutex(initiallyOwned: true, "VoiceScr.Windows.SingleInstance", out var createdNew);
		if (!createdNew && Array.IndexOf(Environment.GetCommandLineArgs(), "--multi") < 0)
		{
			Shutdown();
			return;
		}
		Settings = AppSettings.Load();
		Acceleration.Init();
		StartupService.MigrateOldName();
		History = new HistoryStore();
		Audio = new AudioService();
		Pipeline = new DictationPipeline(Audio);
		TranscriptionService.PrewarmAsync(Settings.ModelName, Settings.Language);
		_overlay = new OverlayWindow();
		Pipeline.Level += delegate(float l)
		{
			_overlay.SetLevel(l);
		};
		Pipeline.PreviewText += delegate(string t)
		{
			_overlay.Dispatcher.BeginInvoke((Action)delegate
			{
				_overlay.SetPreview(t);
			});
		};
		Pipeline.Error += delegate(string msg)
		{
			Notify("VoiceScr", msg);
		};
		Pipeline.StateChanged += delegate(PipelineState s, string? msg)
		{
			switch (s)
			{
			case PipelineState.Recording:
				_overlay.ShowState((string.IsNullOrEmpty(msg) || msg == "Default") ? Loc.T("Listening...") : msg, System.Windows.Media.Brushes.Tomato, meter: true);
				break;
			case PipelineState.Transcribing:
				_overlay.ShowState(Loc.T("Transcribing..."), System.Windows.Media.Brushes.Orange, meter: false);
				break;
			case PipelineState.Enhancing:
				_overlay.ShowState(Loc.T("Enhancing..."), System.Windows.Media.Brushes.MediumPurple, meter: false);
				break;
			case PipelineState.Idle:
				_overlay.HideOverlay();
				break;
			}
		};
		Shortcuts = new ShortcutService(Settings);
		Shortcuts.ToggleRecord += delegate
		{
			if (Pipeline.IsRecording)
			{
				Pipeline.StopAsync();
			}
			else
			{
				Pipeline.Start();
			}
		};
		Shortcuts.PushToTalkDown += Pipeline.Start;
		Shortcuts.PushToTalkUp += delegate
		{
			Pipeline.StopAsync();
		};
		Shortcuts.Cancel += Pipeline.Cancel;
		Shortcuts.PasteLast += delegate
		{
			Pipeline.PasteLastAsync();
		};
		Shortcuts.RetryLast += delegate
		{
			Pipeline.RetryAsync();
		};
		BuildTray();
		string[] commandLineArgs = Environment.GetCommandLineArgs();
		int num = Array.IndexOf(commandLineArgs, "--selftest");
		if (num >= 0 && num + 1 < commandLineArgs.Length)
		{
			SelfTestAsync(commandLineArgs[num + 1]);
			return;
		}
		bool flag = OnboardingWindow.ShouldShow();
		if (flag)
		{
			new OnboardingWindow().Show();
		}
		if (!DataSettings.Current.StartMinimized || flag)
		{
			OpenMain();
		}
	}

	private static Icon AppIcon()
	{
		try
		{
			return Icon.ExtractAssociatedIcon(Environment.ProcessPath) ?? SystemIcons.Application;
		}
		catch
		{
			return SystemIcons.Application;
		}
	}

	private void BuildTray()
	{
		ContextMenuStrip contextMenuStrip = new ContextMenuStrip();
		contextMenuStrip.Items.Add(Loc.T("Open VoiceScr"), null, delegate
		{
			base.Dispatcher.Invoke(OpenMain);
		});
		contextMenuStrip.Items.Add(Loc.T("Quick settings"), null, delegate
		{
			base.Dispatcher.Invoke(OpenLegacySettings);
		});
		contextMenuStrip.Items.Add(Loc.T("Quit VoiceScr"), null, delegate
		{
			base.Dispatcher.Invoke(Quit);
		});
		_tray = new NotifyIcon
		{
			Icon = AppIcon(),
			Text = "VoiceScr",
			Visible = true,
			ContextMenuStrip = contextMenuStrip
		};
		_tray.DoubleClick += delegate
		{
			base.Dispatcher.Invoke(OpenMain);
		};
	}

	public void Notify(string title, string text)
	{
		_tray?.ShowBalloonTip(3000, title, text, ToolTipIcon.Info);
	}

	public void OpenMain()
	{
		if (_main == null)
		{
			_main = new MainWindow();
			try
			{
				Icon icon = AppIcon();
				_main.Icon = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
			}
			catch
			{
			}
			_main.Closed += delegate
			{
				_main = null;
			};
		}
		_main.Show();
		_main.Activate();
	}

	public void OpenSettings()
	{
		OpenMain();
	}

	private void OpenLegacySettings()
	{
		if (_legacySettings == null)
		{
			_legacySettings = new SettingsWindow();
			_legacySettings.Closed += delegate
			{
				_legacySettings = null;
			};
		}
		_legacySettings.Show();
		_legacySettings.Activate();
	}

	public void ApplyHotkeySettings()
	{
		Hotkey.Vk = Settings.HotkeyVk;
		Hotkey.Hold = Settings.HotkeyHold;
	}

	private async Task SelfTestAsync(string wavPath)
	{
		_ = 2;
		try
		{
			await Task.Delay(4000);
			byte[] array = File.ReadAllBytes(wavPath);
			float[] array2 = new float[(array.Length - 44) / 2];
			for (int i = 0; i < array2.Length; i++)
			{
				array2[i] = (float)BitConverter.ToInt16(array, 44 + i * 2) / 32768f;
			}
			await Pipeline.RunSamplesAsync(array2);
			await Task.Delay(1500);
		}
		catch (Exception ex)
		{
			File.WriteAllText(Path.Combine(AppSettings.Dir, "selftest-error.txt"), ex.ToString());
		}
		Quit();
	}

	private void Quit()
	{
		_tray.Visible = false;
		_tray.Dispose();
		Shortcuts.Dispose();
		Audio.Dispose();
		Shutdown();
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.13.0")]
	public void InitializeComponent()
	{
		if (!_contentLoaded)
		{
			_contentLoaded = true;
			Uri resourceLocator = new Uri("/VoiceScr;component/app.xaml", UriKind.Relative);
			System.Windows.Application.LoadComponent(this, resourceLocator);
		}
	}

	[STAThread]
	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.13.0")]
	public static void Main()
	{
		App app = new App();
		app.InitializeComponent();
		app.Run();
	}
}
