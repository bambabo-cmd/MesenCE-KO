using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Mesen.Config;
using Mesen.Config.Shortcuts;
using Mesen.Controls;
using Mesen.Interop;
using Mesen.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mesen.Windows;

/// <summary>Edits existing native transport mappings and UI slow-motion settings.</summary>
public sealed class PlaybackConfigWindow : MesenWindow
{
	private readonly MultiKeyBindingButton _fastKey = new();
	private readonly MultiKeyBindingButton _fastKey2 = new();
	private readonly MultiKeyBindingButton _rewindKey = new();
	private readonly MultiKeyBindingButton _rewindKey2 = new();
	private readonly KeyBindingButton _slowKey = new();
	private readonly ComboBox _fastMode = ModeBox();
	private readonly ComboBox _rewindMode = ModeBox();
	private readonly ComboBox _slowMode = ModeBox();
	private readonly NumericUpDown _fastSpeed = SpeedBox(1, 5000);
	private readonly NumericUpDown _rewindSpeed = SpeedBox(1, 5000);
	private readonly NumericUpDown _slowSpeed = SpeedBox(1, 100);
	private readonly TextBlock _error = new() { Foreground = Brushes.IndianRed, TextWrapping = TextWrapping.Wrap };
	private readonly CheckBox _enableRewind = new() { Content = "되감기 기록 사용" };
	private readonly NumericUpDown _rewindMemory = SpeedBox(1, 999);

	public PlaybackConfigWindow()
	{
		Title = "핫키 / 배속 / 되감기 설정";
		Width = 770;
		SizeToContent = SizeToContent.Height;
		CanResize = false;
		WindowStartupLocation = WindowStartupLocation.CenterOwner;

		var body = new StackPanel { Margin = new Thickness(18), Spacing = 12 };
		body.Children.Add(new TextBlock {
			Text = "홀드: 누르는 동안 작동    ·    토글: 한 번 누르면 켜고 다시 누르면 끕니다.",
			TextWrapping = TextWrapping.Wrap
		});
		var grid = new Grid {
			ColumnDefinitions = new ColumnDefinitions("125,145,145,130,105"),
			RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto")
		};
		Add(grid, new TextBlock { Text = "기능" }, 0, 0);
		Add(grid, new TextBlock { Text = "키 / 패드 1" }, 0, 1);
		Add(grid, new TextBlock { Text = "키 / 패드 2" }, 0, 2);
		Add(grid, new TextBlock { Text = "작동 방식" }, 0, 3);
		Add(grid, new TextBlock { Text = "속도 (%)" }, 0, 4);
		AddRow(grid, 1, "빨리감기 (FF)", _fastKey, _fastKey2, _fastMode, _fastSpeed);
		AddRow(grid, 2, "되감기 (REW)", _rewindKey, _rewindKey2, _rewindMode, _rewindSpeed);
		AddRow(grid, 3, "슬로우모션", _slowKey, new TextBlock { Text = "키보드 / XInput" }, _slowMode, _slowSpeed);
		body.Children.Add(grid);
		body.Children.Add(new TextBlock {
			Text = "100% = 1배속 · 400% = 4배속 · 50% = 0.5배속\n키를 바꾸려면 해당 칸을 누르세요. 우클릭하면 배정을 지웁니다.",
			TextWrapping = TextWrapping.Wrap
		});
		var rewind = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
		rewind.Children.Add(_enableRewind);
		rewind.Children.Add(new TextBlock { Text = "기록 메모리", VerticalAlignment = VerticalAlignment.Center });
		rewind.Children.Add(_rewindMemory);
		rewind.Children.Add(new TextBlock { Text = "MiB", VerticalAlignment = VerticalAlignment.Center });
		body.Children.Add(rewind);
		body.Children.Add(new TextBlock {
			Text = "슬로우모션은 창 전환·메뉴·설정창·게임 종료 시 해제됩니다.\n녹화·넷플레이 중 되감기는 Mesen의 기존 제한을 따릅니다.",
			TextWrapping = TextWrapping.Wrap
		});
		body.Children.Add(_error);
		var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8 };
		var defaults = new Button { Content = "기본값", MinWidth = 90 };
		defaults.Click += (_, _) => LoadDefaults();
		var save = new Button { Content = "적용 후 닫기", MinWidth = 125 };
		save.Click += (_, _) => Save();
		var cancel = new Button { Content = "취소", MinWidth = 90 };
		cancel.Click += (_, _) => Close();
		buttons.Children.Add(defaults);
		buttons.Children.Add(save);
		buttons.Children.Add(cancel);
		body.Children.Add(buttons);
		Content = body;

		ReadNativeBinding(EmulatorShortcut.FastForward, EmulatorShortcut.ToggleFastForward, _fastKey, _fastKey2, _fastMode);
		ReadNativeBinding(EmulatorShortcut.Rewind, EmulatorShortcut.ToggleRewind, _rewindKey, _rewindKey2, _rewindMode);
		EmulationConfig emulation = ConfigManager.Config.Emulation;
		PlaybackConfig playback = ConfigManager.Config.Playback;
		_fastSpeed.Value = emulation.TurboSpeed;
		_rewindSpeed.Value = emulation.RewindSpeed;
		_slowSpeed.Value = playback.SlowMotionSpeed;
		_slowKey.KeyBinding = playback.SlowMotionKey;
		_slowMode.SelectedIndex = playback.SlowMotionToggle ? 1 : 0;
		_enableRewind.IsChecked = ConfigManager.Config.Preferences.EnableRewind;
		_rewindMemory.Value = ConfigManager.Config.Preferences.RewindBufferSize;
	}

	private static ComboBox ModeBox() => new() {
		ItemsSource = new[] { "홀드", "토글" }, SelectedIndex = 0,
		HorizontalAlignment = HorizontalAlignment.Stretch
	};
	private static NumericUpDown SpeedBox(decimal min, decimal max) => new() {
		Minimum = min, Maximum = max, Increment = 10, FormatString = "0", Width = 95
	};
	private static void Add(Grid grid, Control control, int row, int column)
	{
		Grid.SetRow(control, row);
		Grid.SetColumn(control, column);
		control.Margin = new Thickness(3, 6);
		control.VerticalAlignment = VerticalAlignment.Center;
		grid.Children.Add(control);
	}
	private static void AddRow(Grid grid, int row, string title, Control key1, Control key2, ComboBox mode, NumericUpDown speed)
	{
		Add(grid, new TextBlock { Text = title }, row, 0);
		Add(grid, key1, row, 1);
		Add(grid, key2, row, 2);
		Add(grid, mode, row, 3);
		Add(grid, speed, row, 4);
	}
	private static KeyCombination Copy(KeyCombination key) => new() { Key1 = key.Key1, Key2 = key.Key2, Key3 = key.Key3 };
	private static void ReadNativeBinding(EmulatorShortcut hold, EmulatorShortcut toggle, MultiKeyBindingButton key1, MultiKeyBindingButton key2, ComboBox mode)
	{
		var keys = ConfigManager.Config.Preferences.ShortcutKeys;
		ShortcutKeyInfo? holdEntry = keys.FirstOrDefault(k => k.Shortcut == hold);
		ShortcutKeyInfo? toggleEntry = keys.FirstOrDefault(k => k.Shortcut == toggle);
		bool useToggle = toggleEntry != null && (!toggleEntry.KeyCombination.IsEmpty || !toggleEntry.KeyCombination2.IsEmpty)
			&& (holdEntry == null || (holdEntry.KeyCombination.IsEmpty && holdEntry.KeyCombination2.IsEmpty));
		ShortcutKeyInfo? entry = useToggle ? toggleEntry : holdEntry;
		key1.KeyBinding = entry == null ? new() : Copy(entry.KeyCombination);
		key2.KeyBinding = entry == null ? new() : Copy(entry.KeyCombination2);
		mode.SelectedIndex = useToggle ? 1 : 0;
	}
	private static void WriteNativeBinding(EmulatorShortcut hold, EmulatorShortcut toggle, MultiKeyBindingButton key1, MultiKeyBindingButton key2, ComboBox mode)
	{
		var keys = ConfigManager.Config.Preferences.ShortcutKeys;
		foreach(EmulatorShortcut action in new[] { hold, toggle }) {
			ShortcutKeyInfo? entry = keys.FirstOrDefault(k => k.Shortcut == action);
			if(entry == null) {
				entry = new ShortcutKeyInfo { Shortcut = action };
				keys.Add(entry);
			}
			bool selected = action == (mode.SelectedIndex == 1 ? toggle : hold);
			entry.KeyCombination = selected ? Copy(key1.KeyBinding) : new();
			entry.KeyCombination2 = selected ? Copy(key2.KeyBinding) : new();
		}
	}

	private void LoadDefaults()
	{
		_fastKey.KeyBinding = new() { Key1 = InputApi.GetKeyCode("Tab") };
		_fastKey2.KeyBinding = new() { Key1 = InputApi.GetKeyCode("Pad1 R2") };
		_rewindKey.KeyBinding = new() { Key1 = InputApi.GetKeyCode("Backspace") };
		_rewindKey2.KeyBinding = new() { Key1 = InputApi.GetKeyCode("Pad1 L2") };
		_slowKey.KeyBinding = InputApi.GetKeyCode("Space");
		_fastMode.SelectedIndex = 0;
		_rewindMode.SelectedIndex = 0;
		_slowMode.SelectedIndex = 1;
		_fastSpeed.Value = 400;
		_rewindSpeed.Value = 200;
		_slowSpeed.Value = 50;
		_enableRewind.IsChecked = true;
		_rewindMemory.Value = 300;
		_error.Text = "";
	}

	private static string Canonical(KeyCombination key) => string.Join(",", new[] { key.Key1, key.Key2, key.Key3 }.Where(k => k != 0).OrderBy(k => k));
	private void Save()
	{
		ushort slowKey = _slowKey.KeyBinding;
		if(slowKey >= 0x200 && !XInputPlaybackReader.IsSupportedKey(slowKey)) {
			_error.Text = "슬로우모션에는 키보드 또는 XInput 패드(Pad1~4)를 지정해 주세요. DirectInput 패드(Joy)는 빨리감기·되감기와 게임 조작에 사용할 수 있습니다.";
			return;
		}
		if(slowKey == InputApi.GetKeyCode("Esc") || slowKey == InputApi.GetKeyCode("Left Alt") || slowKey == InputApi.GetKeyCode("Right Alt")) {
			_error.Text = "Esc와 Alt는 메뉴 표시·숨기기용입니다. 다른 키를 지정해 주세요.";
			return;
		}
		if(new[] { (ushort)Key.LeftCtrl, (ushort)Key.RightCtrl, (ushort)Key.LeftShift, (ushort)Key.RightShift, (ushort)Key.LWin, (ushort)Key.RWin }.Contains(slowKey)) {
			_error.Text = "슬로우모션에는 Ctrl·Shift·Windows 키 대신 일반 키나 XInput 패드 버튼을 지정해 주세요.";
			return;
		}
		var assignments = new[] {
			(_fastKey.KeyBinding, "빨리감기"), (_fastKey2.KeyBinding, "빨리감기"),
			(_rewindKey.KeyBinding, "되감기"), (_rewindKey2.KeyBinding, "되감기"),
			(new KeyCombination { Key1 = slowKey }, "슬로우모션")
		};
		var used = new Dictionary<string, string>();
		foreach(var (key, action) in assignments) {
			string signature = Canonical(key);
			if(signature.Length == 0) continue;
			ushort escape = InputApi.GetKeyCode("Esc");
			ushort leftAlt = InputApi.GetKeyCode("Left Alt");
			ushort rightAlt = InputApi.GetKeyCode("Right Alt");
			if(new[] { key.Key1, key.Key2, key.Key3 }.Contains(escape)
				|| (key.Key2 == 0 && key.Key3 == 0 && (key.Key1 == leftAlt || key.Key1 == rightAlt))) {
				_error.Text = "Esc와 단독 Alt는 메뉴 표시·숨기기용입니다. 다른 키를 지정해 주세요.";
				return;
			}
			if(used.TryGetValue(signature, out string? previous) && previous != action) {
				_error.Text = $"{previous}와 {action}에 같은 키가 배정되어 있습니다. 키를 다르게 지정해 주세요.";
				return;
			}
			used[signature] = action;
		}
		foreach(ShortcutKeyInfo entry in ConfigManager.Config.Preferences.ShortcutKeys) {
			if(entry.Shortcut is EmulatorShortcut.FastForward or EmulatorShortcut.ToggleFastForward or EmulatorShortcut.Rewind or EmulatorShortcut.ToggleRewind) continue;
			if(used.ContainsKey(Canonical(entry.KeyCombination)) || used.ContainsKey(Canonical(entry.KeyCombination2))) {
				_error.Text = $"기존 단축키({entry.Shortcut})와 중복됩니다. 다른 키를 지정하거나 기존 단축키를 먼저 바꿔 주세요.";
				return;
			}
		}

		WriteNativeBinding(EmulatorShortcut.FastForward, EmulatorShortcut.ToggleFastForward, _fastKey, _fastKey2, _fastMode);
		WriteNativeBinding(EmulatorShortcut.Rewind, EmulatorShortcut.ToggleRewind, _rewindKey, _rewindKey2, _rewindMode);
		ConfigManager.Config.Emulation.TurboSpeed = (uint)(_fastSpeed.Value ?? 400);
		ConfigManager.Config.Emulation.RewindSpeed = (uint)(_rewindSpeed.Value ?? 200);
		ConfigManager.Config.Playback.SlowMotionSpeed = (uint)(_slowSpeed.Value ?? 50);
		ConfigManager.Config.Playback.SlowMotionKey = slowKey;
		ConfigManager.Config.Playback.SlowMotionToggle = _slowMode.SelectedIndex == 1;
		ConfigManager.Config.Preferences.EnableRewind = _enableRewind.IsChecked == true;
		ConfigManager.Config.Preferences.RewindBufferSize = (uint)(_rewindMemory.Value ?? 300);
		ConfigManager.Config.Preferences.ApplyConfig();
		ConfigManager.Config.Emulation.ApplyConfig();
		ConfigManager.Config.Save();
		Close(true);
	}
}
