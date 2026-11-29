using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Navigation;
using Microsoft.Win32;
using VoiceInk.Windows.Core;
using VoiceInk.Windows.Services;

namespace VoiceInk.Windows.UI.Pages;

public class ModelsPage : UserControl
{
	private sealed class Dl
	{
		public double P;

		public CancellationTokenSource Cts = new CancellationTokenSource();

		public Action<double>? Sink;
	}

	private static readonly Dictionary<string, Dl> Downloads = new Dictionary<string, Dl>();

	private readonly StackPanel _root = new StackPanel
	{
		Margin = new Thickness(24.0, 20.0, 24.0, 24.0)
	};

	private readonly ComboBox _lang = new ComboBox
	{
		MinWidth = 180.0,
		DisplayMemberPath = "Value",
		SelectedValuePath = "Key"
	};

	private readonly ComboBox _kind = new ComboBox
	{
		MinWidth = 120.0
	};

	private readonly TextBox _search = new TextBox
	{
		MinWidth = 160.0
	};

	private string _langKey = "";

	private bool _building;

	private static readonly Brush Dim = Brushes.Gray;

	private static string DefaultId => App.Instance.Settings.ModelName;

	public ModelsPage()
	{
		base.Content = new ScrollViewer
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = _root
		};
		_kind.ItemsSource = new string[4]
		{
			Loc.T("All models"),
			Loc.T("Local"),
			Loc.T("Cloud"),
			Loc.T("Custom")
		};
		_kind.SelectedIndex = 0;
		_kind.SelectionChanged += delegate
		{
			if (!_building)
			{
				Rebuild();
			}
		};
		_lang.SelectionChanged += delegate
		{
			if (!_building)
			{
				_langKey = (_lang.SelectedValue as string) ?? "";
				Rebuild();
			}
		};
		_search.TextChanged += delegate
		{
			if (!_building)
			{
				Rebuild();
				_search.Focus();
				_search.CaretIndex = _search.Text.Length;
			}
		};
		Rebuild();
	}

	private void Rebuild()
	{
		_building = true;
		List<ModelInfo> source = ModelCatalog.All();
		List<KeyValuePair<string, string>> list = new List<KeyValuePair<string, string>>
		{
			new KeyValuePair<string, string>("", Loc.T("Any language"))
		};
		list.AddRange((from k in source.SelectMany((ModelInfo m) => m.Languages)
			group k by k.Key into g
			select g.First() into k
			where k.Key != "auto"
			select new KeyValuePair<string, string>(k.Key, Loc.T(k.Value))).OrderBy<KeyValuePair<string, string>, string>((KeyValuePair<string, string> k) => k.Value, StringComparer.CurrentCultureIgnoreCase));
		_lang.ItemsSource = list;
		_lang.SelectedValue = (list.Any((KeyValuePair<string, string> l) => l.Key == _langKey) ? _langKey : "");
		_building = false;
		_root.Children.Clear();
		_root.Children.Add(new TextBlock
		{
			Text = Loc.T("Models"),
			FontSize = 24.0,
			FontWeight = FontWeights.SemiBold
		});
		ModelInfo modelInfo = source.FirstOrDefault((ModelInfo m) => m.Id == DefaultId);
		_root.Children.Add(new TextBlock
		{
			Text = Loc.T("Default model: ") + ((modelInfo != null) ? (modelInfo.Display + " (" + modelInfo.ProviderName + ")") : DefaultId),
			Foreground = Dim,
			Margin = new Thickness(0.0, 2.0, 0.0, 12.0)
		});
		WrapPanel bar = new WrapPanel
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
		};
		Lbl(Loc.T("Show:"));
		bar.Children.Add(_kind);
		_kind.Margin = new Thickness(0.0, 0.0, 14.0, 0.0);
		Lbl(Loc.T("Language:"));
		bar.Children.Add(_lang);
		_lang.Margin = new Thickness(0.0, 0.0, 14.0, 0.0);
		Lbl(Loc.T("Search:"));
		bar.Children.Add(_search);
		_root.Children.Add(bar);
		int selectedIndex = _kind.SelectedIndex;
		string q = _search.Text.Trim();
		if ((uint)selectedIndex <= 1u)
		{
			BuildLocal(source.Where((ModelInfo m) => m.Kind == ModelKind.Local && Match(m)).ToList());
		}
		if ((selectedIndex == 0 || selectedIndex == 2) ? true : false)
		{
			BuildCloud(source.Where((ModelInfo m) => m.Kind == ModelKind.Cloud).ToList(), Match);
		}
		if ((selectedIndex == 0 || selectedIndex == 3) ? true : false)
		{
			BuildCustom(source.Where((ModelInfo m) => m.Kind == ModelKind.Custom && Match(m)).ToList());
		}
		void Lbl(string t)
		{
			bar.Children.Add(new TextBlock
			{
				Text = t,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(0.0, 0.0, 6.0, 0.0)
			});
		}
		bool Match(ModelInfo m)
		{
			if (_langKey == "" || m.SupportsLanguage(_langKey))
			{
				if (!(q == ""))
				{
					return (m.Display + " " + m.ProviderName + " " + m.Description).Contains(q, StringComparison.OrdinalIgnoreCase);
				}
				return true;
			}
			return false;
		}
	}

	private TextBlock Header(string t, string? sub = null)
	{
		TextBlock textBlock = new TextBlock
		{
			Text = t,
			FontSize = 17.0,
			FontWeight = FontWeights.SemiBold,
			Margin = new Thickness(0.0, 14.0, 0.0, 2.0)
		};
		_root.Children.Add(textBlock);
		if (sub != null)
		{
			_root.Children.Add(new TextBlock
			{
				Text = sub,
				Foreground = Dim,
				TextWrapping = TextWrapping.Wrap,
				Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
			});
		}
		return textBlock;
	}

	private static Button Btn(string t, Action a, bool enabled = true)
	{
		Action a2 = a;
		Button button = new Button();
		button.Content = t;
		button.Padding = new Thickness(10.0, 3.0, 10.0, 3.0);
		button.Margin = new Thickness(6.0, 0.0, 0.0, 0.0);
		button.IsEnabled = enabled;
		button.Click += delegate
		{
			a2();
		};
		return button;
	}

	private static Border Card(UIElement child)
	{
		return new Border
		{
			BorderBrush = Brushes.LightGray,
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(6.0),
			Padding = new Thickness(12.0, 8.0, 12.0, 8.0),
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0),
			Child = child
		};
	}

	private static FrameworkElement Meter(string label, double v, string suffix = "")
	{
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 0.0, 14.0, 0.0)
		};
		stackPanel.Children.Add(new TextBlock
		{
			Text = label + " ",
			Foreground = Dim,
			FontSize = 11.0,
			VerticalAlignment = VerticalAlignment.Center
		});
		stackPanel.Children.Add(new ProgressBar
		{
			Width = 56.0,
			Height = 6.0,
			Maximum = 1.0,
			Value = Math.Clamp(v, 0.0, 1.0)
		});
		if (suffix != "")
		{
			stackPanel.Children.Add(new TextBlock
			{
				Text = " " + suffix,
				Foreground = Dim,
				FontSize = 11.0
			});
		}
		return stackPanel;
	}

	private string LangSummary(ModelInfo m)
	{
		if (m.Languages.Count <= 1)
		{
			return Loc.T(m.Languages.Values.FirstOrDefault() ?? "");
		}
		int num = m.Languages.Count - (m.Languages.ContainsKey("auto") ? 1 : 0);
		return Loc.F("{0} languages", num) + (m.Languages.ContainsKey("auto") ? Loc.T(", auto-detect") : "");
	}

	private FrameworkElement ModelRow(ModelInfo m, bool ready, UIElement? extraButtons, bool showMeters)
	{
		ModelInfo i = m;
		Grid obj = new Grid
		{
			ColumnDefinitions = 
			{
				new ColumnDefinition(),
				new ColumnDefinition
				{
					Width = GridLength.Auto
				}
			}
		};
		StackPanel stackPanel = new StackPanel();
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		stackPanel2.Children.Add(new TextBlock
		{
			Text = i.Display,
			FontWeight = FontWeights.SemiBold,
			FontSize = 14.0
		});
		if (i.Id == DefaultId)
		{
			stackPanel2.Children.Add(new TextBlock
			{
				Text = "  " + Loc.T("DEFAULT"),
				Foreground = Brushes.SeaGreen,
				FontWeight = FontWeights.Bold,
				FontSize = 11.0,
				VerticalAlignment = VerticalAlignment.Center
			});
		}
		if (i.SupportsStreaming)
		{
			stackPanel2.Children.Add(new TextBlock
			{
				Text = "  " + Loc.T("realtime-capable"),
				Foreground = Dim,
				FontSize = 11.0,
				VerticalAlignment = VerticalAlignment.Center
			});
		}
		stackPanel.Children.Add(stackPanel2);
		stackPanel.Children.Add(new TextBlock
		{
			Text = Loc.T(i.Description),
			Foreground = Dim,
			TextWrapping = TextWrapping.Wrap
		});
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(0.0, 3.0, 0.0, 0.0)
		};
		if (i.Size != "")
		{
			wrapPanel.Children.Add(new TextBlock
			{
				Text = i.Size + "   ",
				FontSize = 11.0,
				Foreground = Dim
			});
		}
		wrapPanel.Children.Add(new TextBlock
		{
			Text = LangSummary(i) + "   ",
			FontSize = 11.0,
			Foreground = Dim
		});
		if (showMeters)
		{
			wrapPanel.Children.Add(Meter(Loc.T("Speed"), i.Speed));
			wrapPanel.Children.Add(Meter(Loc.T("Accuracy"), i.Accuracy));
			wrapPanel.Children.Add(Meter("RAM", i.Ram / 4.0, $"{i.Ram:0.#} GB"));
		}
		stackPanel.Children.Add(wrapPanel);
		if (Downloads.TryGetValue(i.Id, out Dl value))
		{
			ProgressBar pb = new ProgressBar
			{
				Height = 5.0,
				Maximum = 1.0,
				Value = value.P,
				Margin = new Thickness(0.0, 5.0, 0.0, 0.0)
			};
			value.Sink = delegate(double p)
			{
				pb.Dispatcher.Invoke(() => pb.Value = p);
			};
			stackPanel.Children.Add(pb);
		}
		obj.Children.Add(stackPanel);
		StackPanel stackPanel3 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center
		};
		if (extraButtons != null)
		{
			stackPanel3.Children.Add(extraButtons);
		}
		stackPanel3.Children.Add(Btn((i.Id == DefaultId) ? Loc.T("Default") : Loc.T("Set as default"), delegate
		{
			SetDefault(i);
		}, ready && i.Id != DefaultId));
		Grid.SetColumn(stackPanel3, 1);
		obj.Children.Add(stackPanel3);
		return Card(obj);
	}

	private void SetDefault(ModelInfo m)
	{
		App.Instance.Settings.ModelName = m.Id;
		App.Instance.Settings.Save();
		Rebuild();
	}

	private void BuildLocal(List<ModelInfo> models)
	{
		Header(Loc.T("Local models (whisper.cpp)"), Loc.T("Run privately on this PC. Models are ggml files downloaded from Hugging Face."));
		_root.Children.Add(new TextBlock
		{
			Text = Loc.T(TranscriptionService.LocalRuntimeNote),
			Foreground = Dim,
			FontSize = 11.0,
			Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
		});
		string[] accModes = new string[3] { "auto", "gpu", "cpu" };
		ComboBox accCombo = SaUi.Combo(new string[3]
		{
			Loc.T("Automatic (measure and use the faster)"),
			Loc.T("Graphics card (Vulkan)"),
			Loc.T("Processor only")
		}, Math.Max(0, Array.IndexOf(accModes, AccelerationSettings.Current.Mode)), delegate(int idx)
		{
			Acceleration.SetMode(accModes[idx]);
			Rebuild();
		}, 280.0);
		Button accReset = new Button
		{
			Content = Loc.T("Measure again"),
			Padding = new Thickness(10.0, 3.0, 10.0, 3.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		accReset.Click += delegate
		{
			Acceleration.ResetMeasurements();
			Rebuild();
		};
		_root.Children.Add(SaUi.Row("Acceleration", accCombo, accReset));
		_root.Children.Add(new TextBlock
		{
			Text = Acceleration.Status(DefaultId),
			Foreground = Dim,
			FontSize = 11.0,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0.0, 2.0, 0.0, 8.0)
		});
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
		stackPanel.Children.Add(Btn(Loc.T("Import custom ggml .bin..."), ImportModel));
		((Button)stackPanel.Children[0]).Margin = new Thickness(0.0);
		stackPanel.Children.Add(Btn(Loc.T("Open models folder"), delegate
		{
			Directory.CreateDirectory(ModelManager.Dir);
			Process.Start("explorer.exe", ModelManager.Dir);
		}));
		_root.Children.Add(stackPanel);
		foreach (ModelInfo i in models)
		{
			bool flag = ModelManager.IsDownloaded(i.Id);
			StackPanel stackPanel2 = new StackPanel
			{
				Orientation = Orientation.Horizontal
			};
			if (Downloads.TryGetValue(i.Id, out Dl dl))
			{
				stackPanel2.Children.Add(Btn(Loc.T("Cancel"), delegate
				{
					dl.Cts.Cancel();
				}));
			}
			else if (flag)
			{
				stackPanel2.Children.Add(Btn(Loc.T("Delete"), delegate
				{
					DeleteLocal(i);
				}));
			}
			else
			{
				stackPanel2.Children.Add(Btn(Loc.T("Download"), delegate
				{
					DownloadAsync(i);
				}));
			}
			_root.Children.Add(ModelRow(i, flag, stackPanel2, !i.Imported));
		}
		if (models.Count == 0)
		{
			_root.Children.Add(new TextBlock
			{
				Text = Loc.T("No local models match the filter."),
				Foreground = Dim
			});
		}
	}

	private async Task DownloadAsync(ModelInfo m)
	{
		Dl d = new Dl();
		Downloads[m.Id] = d;
		Rebuild();
		try
		{
			await ModelManager.DownloadAsync(m.Id, new Progress<double>(delegate(double p)
			{
				d.P = p;
				d.Sink?.Invoke(p);
			}), d.Cts.Token);
			Downloads.Remove(m.Id);
			if (!ModelManager.IsDownloaded(DefaultId))
			{
				SetDefault(m);
			}
		}
		catch (OperationCanceledException)
		{
			Downloads.Remove(m.Id);
		}
		catch (Exception ex2)
		{
			Downloads.Remove(m.Id);
			MessageBox.Show(Window.GetWindow(this), ex2.Message, Loc.T("Download failed"), MessageBoxButton.OK, MessageBoxImage.Exclamation);
		}
		Rebuild();
	}

	private void DeleteLocal(ModelInfo m)
	{
		if (MessageBox.Show(Window.GetWindow(this), Loc.F("Delete the model file '{0}'?", m.Display), Loc.T("Delete model"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
		{
			try
			{
				ModelManager.Delete(m.Id);
			}
			catch (Exception ex)
			{
				MessageBox.Show(Window.GetWindow(this), ex.Message, Loc.T("Delete failed"));
			}
			Rebuild();
		}
	}

	private void ImportModel()
	{
		OpenFileDialog openFileDialog = new OpenFileDialog
		{
			Filter = Loc.T("ggml whisper model (*.bin)|*.bin"),
			Title = Loc.T("Import whisper.cpp ggml model")
		};
		if (openFileDialog.ShowDialog().GetValueOrDefault())
		{
			try
			{
				ModelManager.Import(openFileDialog.FileName);
			}
			catch (Exception ex)
			{
				MessageBox.Show(Window.GetWindow(this), ex.Message, Loc.T("Import failed"), MessageBoxButton.OK, MessageBoxImage.Exclamation);
			}
			Rebuild();
		}
	}

	private void BuildCloud(List<ModelInfo> cloud, Func<ModelInfo, bool> match)
	{
		Header(Loc.T("Cloud models"), Loc.T("Audio is uploaded to the provider you choose. Enter an API key per provider; keys are stored encrypted for your Windows account."));
		CloudProviderInfo[] providers = ModelCatalog.Providers;
		foreach (CloudProviderInfo p in providers)
		{
			List<ModelInfo> list = cloud.Where((ModelInfo m) => m.ProviderId == p.Id).ToList();
			List<ModelInfo> list2 = list.Where(match).ToList();
			if (list2.Count == 0 && (!(p.Id == "openrouter") || !(_langKey == "") || !(_search.Text == "")))
			{
				continue;
			}
			Expander expander = new Expander
			{
				Header = p.Name + (CloudKeys.Has(p.Id) ? ("   " + Loc.T("(key saved)")) : ""),
				IsExpanded = (CloudKeys.Has(p.Id) || p.Id == "groq"),
				Margin = new Thickness(0.0, 4.0, 0.0, 4.0),
				FontWeight = FontWeights.SemiBold
			};
			StackPanel stackPanel = new StackPanel
			{
				Margin = new Thickness(0.0, 6.0, 0.0, 0.0),
				Tag = null
			};
			stackPanel.Children.Add(KeyEditor(p));
			if (p.StreamingOnly)
			{
				stackPanel.Children.Add(new TextBlock
				{
					Text = Loc.T("Streaming-only provider: audio is sent over a WebSocket after recording stops."),
					Foreground = Dim,
					FontSize = 11.0,
					Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
				});
			}
			if (p.Id == "openrouter")
			{
				stackPanel.Children.Add(OpenRouterRefresh(list.Count));
			}
			bool ready = CloudKeys.Has(p.Id);
			foreach (ModelInfo item in list2)
			{
				stackPanel.Children.Add(ModelRow(item, ready, null, showMeters: false));
			}
			expander.Content = stackPanel;
			_root.Children.Add(expander);
		}
	}

	private FrameworkElement KeyEditor(CloudProviderInfo p)
	{
		CloudProviderInfo p2 = p;
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
		stackPanel.Children.Add(new TextBlock
		{
			Text = Loc.T("API key"),
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0.0, 0.0, 8.0, 0.0)
		});
		PasswordBox box = new PasswordBox
		{
			Width = 280.0,
			VerticalContentAlignment = VerticalAlignment.Center
		};
		if (CloudKeys.Has(p2.Id))
		{
			box.Password = CloudKeys.Get(p2.Id);
		}
		TextBlock status = new TextBlock
		{
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(10.0, 0.0, 0.0, 0.0),
			Foreground = Dim
		};
		stackPanel.Children.Add(box);
		stackPanel.Children.Add(Btn(Loc.T("Save"), delegate
		{
			CloudKeys.Set(p2.Id, box.Password);
			Rebuild();
		}));
		Button verify = null;
		verify = Btn(Loc.T("Verify"), async delegate
		{
			verify.IsEnabled = false;
			status.Foreground = Dim;
			status.Text = Loc.T("Checking...");
			var (flag, text) = await CloudClients.VerifyKeyAsync(p2.Id, box.Password);
			status.Foreground = (flag ? Brushes.SeaGreen : Brushes.IndianRed);
			status.Text = text;
			verify.IsEnabled = true;
		});
		stackPanel.Children.Add(verify);
		if (CloudKeys.Has(p2.Id))
		{
			stackPanel.Children.Add(Btn(Loc.T("Remove"), delegate
			{
				CloudKeys.Set(p2.Id, "");
				Rebuild();
			}));
		}
		TextBlock textBlock = new TextBlock
		{
			Margin = new Thickness(10.0, 0.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		Hyperlink hyperlink = new Hyperlink(new Run(Loc.T("Get a key")))
		{
			NavigateUri = new Uri(p2.KeyUrl)
		};
		hyperlink.RequestNavigate += delegate(object _, RequestNavigateEventArgs e)
		{
			try
			{
				Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri)
				{
					UseShellExecute = true
				});
			}
			catch
			{
			}
		};
		textBlock.Inlines.Add(hyperlink);
		stackPanel.Children.Add(textBlock);
		stackPanel.Children.Add(status);
		return stackPanel;
	}

	private FrameworkElement OpenRouterRefresh(int count)
	{
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
		TextBlock st = new TextBlock
		{
			Text = ((count == 0) ? Loc.T("No speech-to-text models loaded yet.") : Loc.F("{0} models loaded.", count)),
			Foreground = Dim,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(10.0, 0.0, 0.0, 0.0)
		};
		Button b = null;
		b = Btn(Loc.T("Refresh catalog"), async delegate
		{
			b.IsEnabled = false;
			st.Text = Loc.T("Loading...");
			try
			{
				await CloudClients.RefreshOpenRouterAsync();
				Rebuild();
			}
			catch (Exception ex)
			{
				st.Text = ex.Message;
				b.IsEnabled = true;
			}
		});
		b.Margin = new Thickness(0.0);
		stackPanel.Children.Add(b);
		stackPanel.Children.Add(st);
		return stackPanel;
	}

	private void BuildCustom(List<ModelInfo> models)
	{
		Header(Loc.T("Custom models"), Loc.T("Any OpenAI-compatible /audio/transcriptions endpoint (self-hosted whisper servers, other vendors)."));
		Button button = Btn(Loc.T("Add custom model..."), delegate
		{
			EditCustom(null);
		});
		button.Margin = new Thickness(0.0, 0.0, 0.0, 8.0);
		button.HorizontalAlignment = HorizontalAlignment.Left;
		_root.Children.Add(button);
		foreach (ModelInfo model in models)
		{
			CustomCloudModel cm = ModelCatalog.FindCustom(model.Id);
			StackPanel stackPanel = new StackPanel
			{
				Orientation = Orientation.Horizontal
			};
			if (cm != null)
			{
				stackPanel.Children.Add(Btn(Loc.T("Edit"), delegate
				{
					EditCustom(cm);
				}));
				stackPanel.Children.Add(Btn(Loc.T("Delete"), delegate
				{
					if (MessageBox.Show(Window.GetWindow(this), Loc.F("Delete custom model '{0}'?", cm.DisplayName), Loc.T("Delete"), MessageBoxButton.YesNo) == MessageBoxResult.Yes)
					{
						ModelCatalog.RemoveCustom(cm.Id);
						Rebuild();
					}
				}));
			}
			_root.Children.Add(ModelRow(model, ready: true, stackPanel, showMeters: false));
		}
		if (models.Count == 0)
		{
			_root.Children.Add(new TextBlock
			{
				Text = Loc.T("No custom models."),
				Foreground = Dim
			});
		}
	}

	private void EditCustom(CustomCloudModel? existing)
	{
		CustomCloudModel i = existing ?? new CustomCloudModel();
		Window win = new Window
		{
			Title = ((existing == null) ? Loc.T("Add custom model") : Loc.T("Edit custom model")),
			Width = 520.0,
			SizeToContent = SizeToContent.Height,
			WindowStartupLocation = WindowStartupLocation.CenterOwner,
			Owner = Window.GetWindow(this),
			ResizeMode = ResizeMode.NoResize,
			ShowInTaskbar = false
		};
		StackPanel sp = new StackPanel
		{
			Margin = new Thickness(18.0)
		};
		TextBox name = Field(Loc.T("Display name"), i.DisplayName);
		TextBox ep = Field(Loc.T("API endpoint (full URL)"), i.ApiEndpoint);
		TextBox mn = Field(Loc.T("Model name"), i.ModelName);
		sp.Children.Add(new TextBlock
		{
			Text = Loc.T("API key"),
			Margin = new Thickness(0.0, 8.0, 0.0, 2.0)
		});
		PasswordBox key = new PasswordBox
		{
			Password = i.ApiKey,
			Padding = new Thickness(4.0)
		};
		sp.Children.Add(key);
		CheckBox multi = new CheckBox
		{
			Content = Loc.T("Multilingual model"),
			IsChecked = i.IsMultilingual,
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
		};
		sp.Children.Add(multi);
		TextBlock status = new TextBlock
		{
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0),
			TextWrapping = TextWrapping.Wrap,
			Foreground = Dim
		};
		sp.Children.Add(status);
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right,
			Margin = new Thickness(0.0, 14.0, 0.0, 0.0)
		};
		Button test = null;
		test = Btn(Loc.T("Test connection"), async delegate
		{
			test.IsEnabled = false;
			status.Foreground = Dim;
			status.Text = Loc.T("Testing...");
			var (flag, text) = await CloudClients.TestCustomEndpointAsync(ep.Text.Trim(), key.Password, mn.Text.Trim());
			status.Foreground = (flag ? Brushes.SeaGreen : Brushes.IndianRed);
			status.Text = text;
			test.IsEnabled = true;
		});
		stackPanel.Children.Add(test);
		stackPanel.Children.Add(Btn(Loc.T("Save"), delegate
		{
			Uri result;
			if (name.Text.Trim() == "" || ep.Text.Trim() == "" || mn.Text.Trim() == "")
			{
				status.Foreground = Brushes.IndianRed;
				status.Text = Loc.T("Name, endpoint and model name are required.");
			}
			else if (!Uri.TryCreate(ep.Text.Trim(), UriKind.Absolute, out result) || (!(result.Scheme == "https") && (!(result.Scheme == "http") || !result.IsLoopback)))
			{
				status.Foreground = Brushes.IndianRed;
				status.Text = Loc.T("Endpoint must use HTTPS (plain HTTP only for localhost).");
			}
			else
			{
				i.DisplayName = name.Text.Trim();
				i.ApiEndpoint = ep.Text.Trim();
				i.ModelName = mn.Text.Trim();
				i.ApiKey = key.Password;
				i.IsMultilingual = multi.IsChecked.GetValueOrDefault();
				ModelCatalog.UpsertCustom(i);
				win.DialogResult = true;
			}
		}));
		stackPanel.Children.Add(Btn(Loc.T("Cancel"), delegate
		{
			win.DialogResult = false;
		}));
		sp.Children.Add(stackPanel);
		win.Content = sp;
		if (win.ShowDialog().GetValueOrDefault())
		{
			Rebuild();
		}
		TextBox Field(string label, string val)
		{
			sp.Children.Add(new TextBlock
			{
				Text = label,
				Margin = new Thickness(0.0, 8.0, 0.0, 2.0)
			});
			TextBox textBox = new TextBox
			{
				Text = val,
				Padding = new Thickness(4.0)
			};
			sp.Children.Add(textBox);
			return textBox;
		}
	}
}
