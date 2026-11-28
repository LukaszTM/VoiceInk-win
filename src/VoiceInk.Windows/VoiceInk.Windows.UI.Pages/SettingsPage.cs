using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using VoiceInk.Windows.Core;
using VoiceInk.Windows.Services;

namespace VoiceInk.Windows.UI.Pages;

public class SettingsPage : UserControl
{
	public static readonly (string Code, string Name)[] Languages = new(string, string)[29]
	{
		("auto", "Auto-detect"),
		("en", "English"),
		("es", "Spanish"),
		("fr", "French"),
		("de", "German"),
		("it", "Italian"),
		("pt", "Portuguese"),
		("nl", "Dutch"),
		("pl", "Polish"),
		("ru", "Russian"),
		("uk", "Ukrainian"),
		("tr", "Turkish"),
		("ar", "Arabic"),
		("hi", "Hindi"),
		("ja", "Japanese"),
		("ko", "Korean"),
		("zh", "Chinese"),
		("sv", "Swedish"),
		("da", "Danish"),
		("fi", "Finnish"),
		("no", "Norwegian"),
		("cs", "Czech"),
		("el", "Greek"),
		("he", "Hebrew"),
		("id", "Indonesian"),
		("vi", "Vietnamese"),
		("th", "Thai"),
		("ro", "Romanian"),
		("hu", "Hungarian")
	};

	private readonly TextBlock _status = UiKit.Muted("");

	private readonly TextBox _diag = new TextBox
	{
		IsReadOnly = true,
		TextWrapping = TextWrapping.NoWrap,
		FontFamily = new FontFamily("Consolas"),
		FontSize = 11.0,
		MinHeight = 200.0,
		MaxHeight = 320.0,
		VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
		HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
		Visibility = Visibility.Collapsed
	};

	public SettingsPage()
	{
		AppSettings s = App.Instance.Settings;
		DataSettings ds = DataSettings.Current;
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(24.0, 20.0, 24.0, 24.0),
			MaxWidth = 760.0,
			HorizontalAlignment = HorizontalAlignment.Left
		};
		stackPanel.Children.Add(UiKit.Title(Loc.T("Settings")));
		stackPanel.Children.Add(new TextBlock
		{
			Height = 10.0
		});
		CheckBox login = new CheckBox
		{
			Content = Loc.T("Launch VoiceInk when I sign in to Windows"),
			IsChecked = StartupService.IsEnabled
		};
		login.Click += delegate
		{
			StartupService.Set(login.IsChecked.GetValueOrDefault());
		};
		CheckBox minimized = new CheckBox
		{
			Content = Loc.T("Start minimized to the tray"),
			IsChecked = ds.StartMinimized
		};
		minimized.Click += delegate
		{
			ds.StartMinimized = minimized.IsChecked.GetValueOrDefault();
			DataSettings.Save();
		};
		ComboBox lang = new ComboBox
		{
			Width = 220.0,
			DisplayMemberPath = "Name",
			SelectedValuePath = "Code",
			ItemsSource = Languages.Select(((string Code, string Name) l) => new
			{
				Code = l.Code,
				Name = Loc.T(l.Name)
			}).ToList(),
			SelectedValue = s.Language
		};
		if (lang.SelectedIndex < 0)
		{
			lang.SelectedIndex = 0;
		}
		lang.SelectionChanged += delegate
		{
			if (lang.SelectedValue is string language)
			{
				s.Language = language;
				s.Save();
			}
		};
		ComboBox theme = new ComboBox
		{
			Width = 220.0
		};
		theme.Items.Add(Loc.T("Follow Windows"));
		theme.Items.Add(Loc.T("Light"));
		theme.Items.Add(Loc.T("Dark"));
		ComboBox comboBox = theme;
		string theme2 = ds.Theme;
		comboBox.SelectedIndex = ((theme2 == "light") ? 1 : ((theme2 == "dark") ? 2 : 0));
		theme.SelectionChanged += delegate
		{
			DataSettings dataSettings = ds;
			dataSettings.Theme = theme.SelectedIndex switch
			{
				1 => "light", 
				2 => "dark", 
				_ => "system", 
			};
			DataSettings.Save();
			ThemeService.Apply();
		};
		ComboBox ui = new ComboBox
		{
			Width = 220.0
		};
		ui.Items.Add(Loc.T("Auto (follow Windows)"));
		ui.Items.Add("Polski");
		ui.Items.Add("English");
		comboBox = ui;
		theme2 = s.UiLanguage;
		comboBox.SelectedIndex = ((theme2 == "pl") ? 1 : ((theme2 == "en") ? 2 : 0));
		TextBlock restartNote = UiKit.Muted(Loc.T("Restart required"));
		restartNote.Visibility = Visibility.Collapsed;
		Button restartBtn = UiKit.Btn(Loc.T("Restart now"), RestartApp);
		restartBtn.Visibility = Visibility.Collapsed;
		ui.SelectionChanged += delegate
		{
			AppSettings appSettings = s;
			appSettings.UiLanguage = ui.SelectedIndex switch
			{
				1 => "pl", 
				2 => "en", 
				_ => "auto", 
			};
			s.Save();
			TextBlock textBlock = restartNote;
			Visibility visibility2 = (restartBtn.Visibility = Visibility.Visible);
			textBlock.Visibility = visibility2;
		};
		stackPanel.Children.Add(UiKit.Card(UiKit.Stack(UiKit.Heading(Loc.T("General")), login, minimized, UiKit.Row(UiKit.Text(Loc.T("Language") + "  ", 13.0, null, muted: false, wrap: false), lang), UiKit.Row(UiKit.Text(Loc.T("Appearance") + "  ", 13.0, null, muted: false, wrap: false), theme), UiKit.Row(UiKit.Text(Loc.T("Interface language") + "  ", 13.0, null, muted: false, wrap: false), ui, restartNote, restartBtn))));
		CheckBox includeAudio = new CheckBox
		{
			Content = Loc.T("Include saved recordings (can be large)"),
			IsChecked = false
		};
		stackPanel.Children.Add(UiKit.Card(UiKit.Stack(UiKit.Heading(Loc.T("Backup and restore")), UiKit.Muted(Loc.T("Exports settings, modes, prompts, dictionary, history and other app data into a single zip. API keys are never exported.")), includeAudio, UiKit.Row(UiKit.Btn(Loc.T("Back up..."), delegate
		{
			Backup(includeAudio.IsChecked.GetValueOrDefault());
		}, primary: true), UiKit.Btn(Loc.T("Restore..."), Restore)))));
		stackPanel.Children.Add(UiKit.Card(UiKit.Stack(UiKit.Heading(Loc.T("Diagnostics")), UiKit.Muted(Loc.T("System information and recent log lines to help troubleshoot problems.")), UiKit.Row(UiKit.Btn(Loc.T("Show"), ShowDiag), UiKit.Btn(Loc.T("Copy diagnostics"), delegate
		{
			UiKit.Copy(DiagnosticsService.Collect());
			_status.Text = Loc.T("Diagnostics copied to the clipboard.");
		}), UiKit.Btn(Loc.T("Open logs folder"), delegate
		{
			OpenFolder(DataLog.Dir);
		}), UiKit.Btn(Loc.T("Open data folder"), delegate
		{
			OpenFolder(AppSettings.Dir);
		})), _diag)));
		stackPanel.Children.Add(UiKit.Card(UiKit.Stack(UiKit.Heading(Loc.T("Reset")), UiKit.Muted(Loc.T("Deletes all settings, dictionary, history and recordings. Downloaded models are kept.")), UiKit.Row(UiKit.Btn(Loc.T("Reset VoiceInk..."), Reset), UiKit.Btn(Loc.T("Show welcome guide"), delegate
		{
			new OnboardingWindow().Show();
		})))));
		stackPanel.Children.Add(_status);
		base.Content = UiKit.Scroll(stackPanel);
	}

	private static void RestartApp()
	{
		string processPath = Environment.ProcessPath;
		if (!string.IsNullOrEmpty(processPath))
		{
			try
			{
				Process.Start(new ProcessStartInfo(processPath, "--multi")
				{
					UseShellExecute = false
				});
			}
			catch
			{
				return;
			}
		}
		Application.Current.Shutdown();
	}

	private void ShowDiag()
	{
		_diag.Text = DiagnosticsService.Collect();
		_diag.Visibility = Visibility.Visible;
	}

	private static void OpenFolder(string dir)
	{
		Directory.CreateDirectory(dir);
		Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"")
		{
			UseShellExecute = true
		});
	}

	private void Backup(bool audio)
	{
		SaveFileDialog saveFileDialog = new SaveFileDialog
		{
			Filter = Loc.T("VoiceInk backup") + " (*.zip)|*.zip",
			FileName = $"VoiceInk-backup-{DateTime.Now:yyyyMMdd}.zip"
		};
		if (saveFileDialog.ShowDialog().GetValueOrDefault())
		{
			_status.Text = BackupService.Export(saveFileDialog.FileName, audio);
		}
	}

	private void Restore()
	{
		OpenFileDialog openFileDialog = new OpenFileDialog
		{
			Filter = Loc.T("VoiceInk backup") + " (*.zip)|*.zip"
		};
		if (!openFileDialog.ShowDialog().GetValueOrDefault() || !UiKit.Confirm(Loc.T("Restoring replaces your current settings, dictionary and history with the backup. Continue?")))
		{
			return;
		}
		try
		{
			_status.Text = BackupService.Import(openFileDialog.FileName);
			if (UiKit.Confirm(Loc.T("Backup restored. Restart VoiceInk now to apply it?")))
			{
				BackupService.Restart();
			}
		}
		catch (Exception ex)
		{
			UiKit.Error(Loc.T("Restore failed: ") + ex.Message);
		}
	}

	private void Reset()
	{
		if (UiKit.Confirm(Loc.T("This permanently deletes all your VoiceInk data (settings, dictionary, history, recordings). Continue?")) && UiKit.Confirm(Loc.T("Are you sure? This cannot be undone.")))
		{
			BackupService.ResetAll();
			UiKit.Info(Loc.T("VoiceInk was reset and will restart."));
			BackupService.Restart();
		}
	}
}
