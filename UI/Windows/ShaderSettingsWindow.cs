using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Mesen.Config;
using Mesen.Utilities;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Mesen.Windows;

public sealed class ShaderSettingsWindow : MesenWindow
{
	private static string ShaderDirectory => Path.Combine(AppContext.BaseDirectory, "shaders");
	private readonly CheckBox _enabled = new() { Content = "GPU 셰이더 사용" };
	private readonly ComboBox _presets = new() { HorizontalAlignment = HorizontalAlignment.Stretch, MaxDropDownHeight = 360 };
	private readonly TextBox _search = new() { Watermark = "셰이더 이름 또는 하위 폴더 검색…" };
	private readonly TextBlock _catalogStatus = new() { VerticalAlignment = VerticalAlignment.Center, Text = "목록 불러오는 중…" };
	private readonly TextBox _path = new() { IsReadOnly = true };
	private readonly StackPanel _parameters = new() { Spacing = 9 };
	private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap };
	private readonly TextBlock _description = new() { TextWrapping = TextWrapping.Wrap };
	private readonly Button _refresh = new() { Content = "목록 새로고침" };
	private readonly Button _reset = new() { Content = "프리셋 기본값", MinWidth = 110 };
	private readonly Button _save = new() { Content = "다른 이름으로 저장…", MinWidth = 140 };
	private readonly Button _apply = new() { Content = "적용", MinWidth = 85 };
	private readonly Dictionary<string,float> _values = new(StringComparer.Ordinal);
	private IReadOnlyList<ShaderCatalogEntry> _catalog = Array.Empty<ShaderCatalogEntry>();
	private ShaderPreset? _preset;
	private string _selectedPath = "";
	private string? _selectionError;
	private int _skippedEntries;
	private bool _initializing, _closed;
	private static readonly Dictionary<string,string> Labels = new() {
		["AFTERGLOW"]="잔광 켜기", ["AG_TIME"]="잔광 지속 시간 (ms)", ["AG_RED"]="빨강 잔광 비율", ["BRIGHT"]="전체 밝기", ["CURVATURE"]="화면 곡률", ["SCANSPEED"]="주사선 이동 속도", ["CORNER"]="모서리 둥글기", ["VIGNETTE"]="가장자리 어둡기", ["MASK_TYPE"]="마스크 종류", ["MASK_SIZE"]="마스크 크기", ["MASK_PITCH"]="마스크 피치", ["SATURATION"]="채도", ["HUE"]="색조", ["GLOW"]="빛 번짐", ["GLOW_R"]="빛 번짐 범위", ["GAMMA_IN"]="입력 감마", ["RASTER_LINES"]="주사선 수", ["BEAM_BRIGHT"]="밝은 부분 주사선", ["BEAM_DARK"]="어두운 부분 주사선", ["KO_SCANLINE_STRENGTH"]="주사선 강도", ["KO_MASK_STRENGTH"]="RGB 마스크 강도", ["KO_CURVATURE"]="화면 곡률"
	};

	public ShaderSettingsWindow()
	{
		Title = "셰이더 / CRT 화면 설정 · Mesen KO";
		Width = 860; Height = 750; MinWidth = 700; MinHeight = 560;
		WindowStartupLocation = WindowStartupLocation.CenterOwner;
		Grid root = new() { Margin = new Thickness(18), RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto,Auto,Auto,*,Auto,Auto"), RowSpacing = 8 };
		Content = root;
		root.Children.Add(new TextBlock { Text = "셰이더 / CRT 화면 설정", FontSize = 21, FontWeight = FontWeight.SemiBold });

		Grid toolbar = new() { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 8 };
		toolbar.Children.Add(_enabled);
		Button folder = new() { Content = "셰이더 폴더 열기" };
		Grid.SetColumn(folder, 1); toolbar.Children.Add(folder);
		Grid.SetColumn(_refresh, 2); toolbar.Children.Add(_refresh);
		Grid.SetRow(toolbar, 1); root.Children.Add(toolbar);

		TextBlock hint = new() { Text = "RetroArch GLSL / Slang 파일이나 폴더를 shaders 폴더에 복사하세요. 하위 폴더도 표시됩니다.\n프리셋은 참조하는 셰이더·이미지 파일과 폴더 구조를 함께 복사하세요.", TextWrapping = TextWrapping.Wrap };
		Grid.SetRow(hint, 2); root.Children.Add(hint);
		Grid search = new() { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
		search.Children.Add(_search); Grid.SetColumn(_catalogStatus, 1); search.Children.Add(_catalogStatus);
		Grid.SetRow(search, 3); root.Children.Add(search);

		Grid picker = new() { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
		picker.Children.Add(_presets);
		Button browse = new() { Content = "파일 열기…", MinWidth = 110 };
		Grid.SetColumn(browse, 1); picker.Children.Add(browse);
		Grid.SetRow(picker, 4); root.Children.Add(picker);
		Grid.SetRow(_path, 5); root.Children.Add(_path);
		Grid.SetRow(_description, 6); root.Children.Add(_description);
		ScrollViewer scroll = new() { Content = _parameters, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
		Grid.SetRow(scroll, 7); root.Children.Add(scroll);
		Grid.SetRow(_status, 8); root.Children.Add(_status);
		StackPanel buttons = new() { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
		Button close = new() { Content = "닫기", MinWidth = 85 };
		buttons.Children.Add(_reset); buttons.Children.Add(_save); buttons.Children.Add(_apply); buttons.Children.Add(close);
		Grid.SetRow(buttons, 9); root.Children.Add(buttons);

		VideoConfig config = ConfigManager.Config.Video;
		_enabled.IsChecked = config.ShaderEnabled;
		SelectPreset(config.ShaderPreset, config.ShaderParameters);
		ApplyFilter();
		_presets.SelectionChanged += (_, _) => {
			if(!_initializing && _presets.SelectedItem is ShaderCatalogEntry selected && !SamePath(selected.Path, _selectedPath)) SelectPreset(selected.Path, null);
		};
		_search.PropertyChanged += (_, e) => { if(e.Property == TextBox.TextProperty) ApplyFilter(); };
		_enabled.PropertyChanged += (_, e) => { if(e.Property == CheckBox.IsCheckedProperty) UpdateButtons(); };
		browse.Click += async (_, _) => {
			string? path = await FileDialogHelper.OpenFile(Path.GetDirectoryName(_selectedPath) ?? ShaderDirectory, this, "glslp", "slangp", "glsl", "slang");
			if(path != null) { SelectPreset(path, null); ApplyFilter(); }
		};
		folder.Click += (_, _) => OpenShaderFolder();
		_refresh.Click += async (_, _) => await RefreshCatalogAsync();
		Opened += async (_, _) => await RefreshCatalogAsync();
		_reset.Click += (_, _) => { if(_preset != null) SelectPreset(_selectedPath, null, false); };
		_apply.Click += (_, _) => Apply();
		_save.Click += async (_, _) => {
			if(_preset == null) return;
			try {
				Directory.CreateDirectory(ShaderDirectory);
				string extension = _preset.IsSlang ? "slangp" : "glslp";
				string? path = await FileDialogHelper.SaveFile(ShaderDirectory, "my-crt." + extension, this, extension);
				if(path == null) return;
				_preset.Save(path, _values);
				SelectPreset(path, null, false);
				await RefreshCatalogAsync();
				_status.Text = "프리셋을 저장했습니다. 적용을 누르면 사용합니다.";
			} catch(Exception ex) { _status.Text = "프리셋 저장 실패: " + ex.Message; }
		};
		close.Click += (_, _) => Close();
		ShaderRuntime.StatusChanged += UpdateStatus;
		Closed += (_, _) => { _closed = true; ShaderRuntime.StatusChanged -= UpdateStatus; };
	}

	private async Task RefreshCatalogAsync()
	{
		if(!_refresh.IsEnabled || _closed) return;
		_refresh.IsEnabled = false;
		_catalogStatus.Text = "목록 불러오는 중…";
		try {
			ShaderCatalogResult result = await Task.Run(() => ShaderCatalog.Discover(ShaderDirectory));
			if(_closed) return;
			_catalog = result.Entries;
			_skippedEntries = result.SkippedEntries;
			// Rebuilding the list must not reload a shader or discard edits to its parameters.
			ApplyFilter();
			if(_selectionError != null) SelectPreset(_selectedPath, null);
		} catch(Exception ex) {
			if(!_closed) { _catalogStatus.Text = "목록 확인 실패"; _status.Text = "셰이더 폴더를 읽지 못했습니다: " + ex.Message; }
		} finally { if(!_closed) _refresh.IsEnabled = true; }
	}

	private void ApplyFilter()
	{
		string query = _search.Text?.Trim() ?? "";
		List<ShaderCatalogEntry> choices = _catalog.Where(p => query.Length == 0 || p.Label.Contains(query, StringComparison.OrdinalIgnoreCase) || p.Path.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
		int matched = choices.Count;
		ShaderCatalogEntry? current = choices.FirstOrDefault(p => SamePath(p.Path, _selectedPath));
		if(current == null && _selectedPath.Length > 0) {
			current = _catalog.FirstOrDefault(p => SamePath(p.Path, _selectedPath));
			current = current == null
				? new("선택한 파일 · " + Path.GetFileName(_selectedPath), _selectedPath, Path.GetExtension(_selectedPath).EndsWith("p", StringComparison.OrdinalIgnoreCase))
				: current with { Label = current.Label + " · 현재 선택" };
			choices.Insert(0, current);
		}
		_initializing = true;
		try { _presets.ItemsSource = choices; _presets.SelectedItem = current; }
		finally { _initializing = false; }
		_catalogStatus.Text = query.Length == 0 ? _catalog.Count + "개" : matched + " / " + _catalog.Count + "개";
		ToolTip.SetTip(_catalogStatus, _skippedEntries > 0 ? "읽을 수 없는 항목 " + _skippedEntries + "개는 건너뛰었습니다." : "GLSL / GLSLP / Slang / SLANGP 파일을 표시합니다.");
	}

	private void OpenShaderFolder()
	{
		try {
			Directory.CreateDirectory(ShaderDirectory);
			ProcessStartInfo info;
			if(OperatingSystem.IsWindows()) info = new() { FileName = ShaderDirectory + Path.DirectorySeparatorChar, UseShellExecute = true, Verb = "open" };
			else {
				info = new() { FileName = OperatingSystem.IsMacOS() ? "open" : "xdg-open", UseShellExecute = false };
				info.ArgumentList.Add(ShaderDirectory);
			}
			using Process? process = Process.Start(info);
			_status.Text = "파일이나 폴더를 복사한 뒤 목록 새로고침을 누르세요.";
		} catch(Exception ex) { _status.Text = "셰이더 폴더를 열지 못했습니다: " + ex.Message; }
	}

	private static bool SamePath(string a, string b)
	{
		try { return ShaderCatalog.PathComparer.Equals(ShaderPreset.ResolvePath(a), ShaderPreset.ResolvePath(b)); }
		catch { return false; }
	}
	private void UpdateStatus() { if(_selectionError == null) _status.Text = ShaderRuntime.Status; }
	private static string PresetKey(string path) => Path.GetRelativePath(AppContext.BaseDirectory, ShaderPreset.ResolvePath(path)).Replace('\\', '/').ToLowerInvariant();
	private static string ConfiguredPath(string path)
	{
		string relative = Path.GetRelativePath(AppContext.BaseDirectory, path);
		return !Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ? relative.Replace('\\', '/') : path;
	}
	private void UpdateButtons()
	{
		_apply.IsEnabled = _enabled.IsChecked != true || _preset != null;
		_reset.IsEnabled = _save.IsEnabled = _preset != null;
	}
	private void SelectPreset(string path, IReadOnlyDictionary<string,float>? values, bool useSaved = true)
	{
		// Failed selections cannot leave a previously parsed preset available to Apply.
		_preset = null; _selectionError = null; _selectedPath = path;
		_values.Clear(); _parameters.Children.Clear(); _path.Text = path;
		try {
			_selectedPath = ShaderPreset.ResolvePath(path); _path.Text = _selectedPath;
			if(values == null && useSaved && ConfigManager.Config.Video.ShaderSavedParameters.TryGetValue(PresetKey(path), out Dictionary<string,float>? saved)) values = saved;
			ShaderPreset candidate = ShaderPreset.Load(path, values);
			_preset = candidate;
			foreach(var parameter in candidate.Values) _values[parameter.Key] = parameter.Value;
			BuildParameterControls();
			_description.Text = (candidate.IsSlang ? "Slang / SLANGP · RetroArch 프리셋" : "GLSL / GLSLP · " + candidate.Passes.Count + "패스" + (candidate.FeedbackPass >= 0 ? " · 이전 프레임 잔광" : "")) + "\n값을 조절한 뒤 적용하세요. 구형 Cg 파일은 지원하지 않습니다.";
			_status.Text = ShaderRuntime.Status;
		} catch(Exception ex) {
			_preset = null; _values.Clear(); _parameters.Children.Clear();
			_selectionError = "프리셋을 열지 못했습니다: " + ex.Message;
			_description.Text = "선택한 파일과 참조 파일을 확인한 뒤 다시 선택하세요.";
			_status.Text = _selectionError;
		} finally { UpdateButtons(); }
	}

	private void BuildParameterControls()
	{
		_parameters.Children.Clear(); if(_preset == null) return;
		foreach(ShaderParameter p in _preset.Parameters.Where(p => p.Maximum > p.Minimum && !p.Name.StartsWith("GK_", StringComparison.Ordinal))) {
			Grid row = new() { ColumnDefinitions = new ColumnDefinitions("245,*,110"), ColumnSpacing = 10 };
			TextBlock label = new() { Text = Labels.TryGetValue(p.Name, out string? ko) ? ko : p.Label, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
			ToolTip.SetTip(label, p.Name); row.Children.Add(label);
			float value = _values.TryGetValue(p.Name, out float v) ? v : p.Default;
			Slider slider = new() { Minimum = p.Minimum, Maximum = p.Maximum, Value = value, TickFrequency = p.Step, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center };
			NumericUpDown numeric = new() { Minimum = (decimal)p.Minimum, Maximum = (decimal)p.Maximum, Value = (decimal)value, Increment = (decimal)p.Step, FormatString = "0.###" };
			bool updating = false;
			slider.PropertyChanged += (_, e) => { if(e.Property == Slider.ValueProperty && !updating) { updating = true; _values[p.Name] = (float)slider.Value; numeric.Value = (decimal)slider.Value; updating = false; } };
			numeric.ValueChanged += (_, _) => { if(!updating && numeric.Value.HasValue) { updating = true; _values[p.Name] = (float)numeric.Value.Value; slider.Value = (double)numeric.Value.Value; updating = false; } };
			Grid.SetColumn(slider, 1); Grid.SetColumn(numeric, 2); row.Children.Add(slider); row.Children.Add(numeric); _parameters.Children.Add(row);
		}
		if(_parameters.Children.Count == 0) _parameters.Children.Add(new TextBlock { Text = "이 프리셋에는 조절 가능한 값이 없습니다." });
	}

	private void Apply()
	{
		if(_enabled.IsChecked == true && _preset == null) return;
		VideoConfig config = ConfigManager.Config.Video;
		bool restart = !config.UseSoftwareRenderer;
		config.UseSoftwareRenderer = true; config.ShaderEnabled = _enabled.IsChecked == true;
		if(_preset != null) {
			config.ShaderPreset = ConfiguredPath(_selectedPath); config.ShaderParameters = new(_values);
			config.ShaderSavedParameters = new(config.ShaderSavedParameters) { [PresetKey(_selectedPath)] = new(_values) };
		}
		string? saveError = null;
		try { ConfigManager.Config.Save(); } catch(Exception ex) { saveError = ex.Message; }
		ShaderRuntime.Apply();
		if(saveError != null) { _status.Text = "현재 세션에 적용했지만 설정을 저장하지 못했습니다: " + saveError; return; }
		_status.Text = restart ? "설정을 저장했습니다. 셰이더 출력은 Mesen을 다시 실행하면 적용됩니다." : config.ShaderEnabled ? "적용했습니다. 게임 화면에서 GPU 상태를 확인합니다." : "셰이더를 껐습니다.";
	}
	protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if(e.Key == Key.Escape) { e.Handled = true; Close(); } }
}
