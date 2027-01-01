using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Mesen.Interop;
using Mesen.Utilities;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Mesen.Windows;

public sealed class BatchBindingWindow : MesenWindow
{
	private readonly IReadOnlyList<BatchBindingTarget> _targets;
	private readonly ushort[] _values;
	private readonly bool[] _assigned;
	private readonly BatchCaptureGate _gate = new();
	private readonly Stopwatch _clock = Stopwatch.StartNew();
	private readonly DispatcherTimer _timer;
	private readonly TextBlock _progress = new() { FontSize = 15 };
	private readonly TextBlock _prompt = new() { FontSize = 30, FontWeight = FontWeight.Bold };
	private readonly TextBlock _current = new() { TextWrapping = TextWrapping.Wrap };
	private readonly TextBlock _message = new() { TextWrapping = TextWrapping.Wrap, MinHeight = 42 };
	private readonly Button _back = new() { Content = "이전", MinWidth = 85 };
	private int _index;
	private bool _captureStarted;

	public BatchBindingWindow(IReadOnlyList<BatchBindingTarget> targets)
	{
		_targets = targets;
		_values = targets.Select(t => t.Read()).ToArray();
		_assigned = new bool[targets.Count];
		Title = "키보드 / 게임패드 일괄 설정";
		Width = 560;
		SizeToContent = SizeToContent.Height;
		CanResize = false;
		WindowStartupLocation = WindowStartupLocation.CenterOwner;
		var body = new StackPanel { Margin = new Thickness(22), Spacing = 14 };
		body.Children.Add(_progress);
		body.Children.Add(_prompt);
		body.Children.Add(_current);
		body.Children.Add(new TextBlock {
			Text = "표시된 방향이나 버튼에 사용할 키를 하나씩 누른 뒤 떼세요.\n키보드와 게임패드를 함께 사용할 수 있습니다.",
			TextWrapping = TextWrapping.Wrap
		});
		body.Children.Add(_message);
		var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8 };
		_back.Click += (_, _) => { if(_index > 0) { _index--; RestartPrompt(); } };
		var skip = new Button { Content = "건너뛰기", MinWidth = 100 };
		skip.Click += (_, _) => Advance();
		var clear = new Button { Content = "배정 지우기", MinWidth = 100 };
		clear.Click += (_, _) => { _values[_index] = 0; _assigned[_index] = true; Advance(); };
		var cancel = new Button { Content = "전체 취소", MinWidth = 100 };
		cancel.Click += (_, _) => Close(false);
		buttons.Children.Add(_back);
		buttons.Children.Add(skip);
		buttons.Children.Add(clear);
		buttons.Children.Add(cancel);
		body.Children.Add(buttons);
		body.Children.Add(new TextBlock {
			Text = "Esc: 전체 취소 · 건너뛰기: 현재 배정 유지\n마지막 항목까지 끝내면 설정창에 반영됩니다. 취소하면 기존 배정이 유지됩니다.",
			FontSize = 12, TextWrapping = TextWrapping.Wrap
		});
		Content = body;
		_timer = new DispatcherTimer(TimeSpan.FromMilliseconds(20), DispatcherPriority.Normal, (_, _) => PollKeys());
		AddHandler(InputElement.KeyDownEvent, CaptureKeyDown, RoutingStrategies.Tunnel, true);
		AddHandler(InputElement.KeyUpEvent, CaptureKeyUp, RoutingStrategies.Tunnel, true);
		Deactivated += (_, _) => _gate.Reset();
		RestartPrompt();
	}

	protected override void OnOpened(EventArgs e)
	{
		base.OnOpened(e);
		if(_targets.Count == 0) { Close(false); return; }
		InputApi.UpdateInputDevices();
		InputApi.ResetKeyState();
		InputApi.DisableAllKeys(true);
		_captureStarted = true;
		_timer.Start();
	}

	protected override void OnClosed(EventArgs e)
	{
		_timer.Stop();
		if(_captureStarted) {
			InputApi.ResetKeyState();
			InputApi.DisableAllKeys(false);
		}
		base.OnClosed(e);
	}

	private void CaptureKeyDown(object? sender, KeyEventArgs e)
	{
		e.Handled = true;
		if(e.Key == Key.Escape) { Close(false); return; }
		InputApi.SetKeyState((ushort)e.Key, true);
	}
	private void CaptureKeyUp(object? sender, KeyEventArgs e)
	{
		e.Handled = true;
		InputApi.SetKeyState((ushort)e.Key, false);
	}

	private void PollKeys()
	{
		if(!IsActive || _index >= _targets.Count) return;
		// Mouse clicks are reserved for the wizard buttons, never captured as input.
		List<ushort> keys = InputApi.GetPressedKeys().Where(k => k < 0x200 || k > 0x204).ToList();
		ushort captured = _gate.Poll(keys, _clock.ElapsedMilliseconds);
		if(captured == 0) return;
		for(int i = 0; i < _values.Length; i++) {
			if(i != _index && _assigned[i] && _values[i] == captured) {
				_message.Text = $"{InputApi.GetKeyName(captured)}는 이미 '{_targets[i].Name}'에 배정했습니다.\n다른 키를 누르거나 '이전'에서 배정을 바꾸세요.";
				return;
			}
		}
		_values[_index] = captured;
		_assigned[_index] = true;
		Advance();
	}

	private void Advance()
	{
		_index++;
		if(_index >= _targets.Count) {
			// Transaction boundary: no mapping is written until the whole sequence ends.
			for(int i = 0; i < _targets.Count; i++) _targets[i].Write(_values[i]);
			Close(true);
			return;
		}
		RestartPrompt();
	}

	private void RestartPrompt()
	{
		_gate.Reset();
		if(_targets.Count == 0) return;
		_progress.Text = $"{_index + 1} / {_targets.Count}";
		_prompt.Text = _targets[_index].Name;
		string key = InputApi.GetKeyName(_values[_index]);
		_current.Text = "현재 배정: " + (string.IsNullOrEmpty(key) ? "없음" : key);
		_message.Text = "키를 모두 뗀 다음, 새로 사용할 키를 눌러 주세요.";
		_back.IsEnabled = _index > 0;
	}
}
