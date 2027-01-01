using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Mesen.Config;
using Mesen.Config.Shortcuts;
using Mesen.Interop;
using System;
using System.Collections.Generic;
using System.Threading;

namespace Mesen.Utilities;

/// <summary>
/// Adds slow motion without changing the native core or the persisted base speed.
/// Native fast-forward and rewind retain their existing input and speed handling.
/// </summary>
public sealed class PlaybackService : IDisposable
{
	private readonly Window _owner;
	private readonly Func<bool> _canUseInput;
	private readonly HashSet<Key> _keysDown = new();
	private readonly DispatcherTimer _timer;
	private bool _disposed;
	private readonly XInputPlaybackReader _gamepad = new();
	private bool _gamepadWasDown;
	private bool _suppressGamepadUntilRelease = true;
	private ushort _lastSlowKey;
	private static int _slowMotionActive;

	public PlaybackService(Window owner, Func<bool> canUseInput)
	{
		_owner = owner;
		_canUseInput = canUseInput;
		owner.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel, true);
		owner.AddHandler(InputElement.KeyUpEvent, OnKeyUp, RoutingStrategies.Tunnel, true);
		owner.Deactivated += OnDeactivated;
		_timer = new DispatcherTimer(TimeSpan.FromMilliseconds(25), DispatcherPriority.Normal, (_, _) => PollGamepad());
		_timer.Start();
	}

	public static UInt32 GetEffectiveSpeed(UInt32 baseSpeed)
	{
		return Volatile.Read(ref _slowMotionActive) == 0
			? baseSpeed
			: Math.Clamp(ConfigManager.Config.Playback.SlowMotionSpeed, 1U, 100U);
	}

	private bool InputAllowed => _owner.IsActive && _canUseInput() && EmuApi.IsRunning()
		&& EmuApi.IsShortcutAllowed(EmulatorShortcut.DecreaseSpeed);

	private void OnKeyDown(object? sender, KeyEventArgs e)
	{
		if(e.Key == Key.None || !InputAllowed || e.KeyModifiers != KeyModifiers.None || (UInt16)e.Key != ConfigManager.Config.Playback.SlowMotionKey) {
			return;
		}

		// Ignore OS autorepeat. One physical press changes a toggle only once.
		if(_keysDown.Add(e.Key)) {
			bool active = Volatile.Read(ref _slowMotionActive) != 0;
			SetActive(ConfigManager.Config.Playback.SlowMotionToggle ? !active : true);
		}
		e.Handled = true;
	}

	private void OnKeyUp(object? sender, KeyEventArgs e)
	{
		bool wasDown = _keysDown.Remove(e.Key);
		if(wasDown && !ConfigManager.Config.Playback.SlowMotionToggle) {
			SetActive(false);
		}
		if(wasDown) {
			e.Handled = true;
		}
	}

	private void OnDeactivated(object? sender, EventArgs e) => Reset();

	private void PollGamepad()
	{
		if(!InputAllowed) { Reset(); return; }
		PlaybackConfig config = ConfigManager.Config.Playback;
		ushort key = config.SlowMotionKey;
		if(key != _lastSlowKey) {
			_lastSlowKey = key;
			_suppressGamepadUntilRelease = true;
			_gamepadWasDown = false;
		}
		if(!XInputPlaybackReader.IsSupportedKey(key)) return;
		bool down = _gamepad.IsPressed(key);
		if(_suppressGamepadUntilRelease) {
			if(!down) _suppressGamepadUntilRelease = false;
			return;
		}
		if(config.SlowMotionToggle) {
			if(down && !_gamepadWasDown) SetActive(Volatile.Read(ref _slowMotionActive) == 0);
		} else {
			SetActive(down);
		}
		_gamepadWasDown = down;
	}

	private static void SetActive(bool active)
	{
		if(Interlocked.Exchange(ref _slowMotionActive, active ? 1 : 0) != (active ? 1 : 0)) {
			ConfigManager.Config.Emulation.ApplyConfig();
		}
	}

	public void Reset()
	{
		_keysDown.Clear();
		_gamepadWasDown = false;
		_suppressGamepadUntilRelease = true;
		SetActive(false);
	}

	public void Dispose()
	{
		if(_disposed) return;
		_disposed = true;
		_timer.Stop();
		_owner.RemoveHandler(InputElement.KeyDownEvent, OnKeyDown);
		_owner.RemoveHandler(InputElement.KeyUpEvent, OnKeyUp);
		_owner.Deactivated -= OnDeactivated;
		Reset();
	}
}
