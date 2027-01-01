using Mesen.Config;
using System;
using System.Runtime.InteropServices;

namespace Mesen.Utilities;

// Matches Windows/XInputManager.cpp. Reading one complete XInput state avoids
// GetPressedKeys' three-key export limit during simultaneous gamepad input.
public sealed class XInputPlaybackReader
{
	private long _retryAfter;
	private ushort _lastKey;

	[StructLayout(LayoutKind.Sequential)]
	public struct GamepadState
	{
		public ushort Buttons;
		public byte LeftTrigger;
		public byte RightTrigger;
		public short ThumbLX;
		public short ThumbLY;
		public short ThumbRX;
		public short ThumbRY;
	}
	[StructLayout(LayoutKind.Sequential)]
	private struct State
	{
		public uint PacketNumber;
		public GamepadState Gamepad;
	}
	[DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
	private static extern uint GetState(uint userIndex, out State state);

	public static bool IsSupportedKey(ushort key)
	{
		int port = (key - 0x1000) / 0x100;
		int button = (key - 0x1000) % 0x100;
		return key >= 0x1000 && port is >= 0 and < 4 && button is >= 1 and <= 26;
	}

	public bool IsPressed(ushort key)
	{
		if(!OperatingSystem.IsWindows() || !IsSupportedKey(key)) return false;
		if(key != _lastKey) { _lastKey = key; _retryAfter = 0; }
		long now = Environment.TickCount64;
		if(now < _retryAfter) return false;
		try {
			uint port = (uint)(key - 0x1000) / 0x100;
			if(GetState(port, out State state) != 0) {
				_retryAfter = now + 2000;
				return false;
			}
			return Evaluate(state.Gamepad, (key - 0x1000) % 0x100, ConfigManager.Config.Input.ControllerDeadzoneSize);
		} catch(DllNotFoundException) {
			_retryAfter = long.MaxValue;
			return false;
		} catch(EntryPointNotFoundException) {
			_retryAfter = long.MaxValue;
			return false;
		}
	}

	public static bool Evaluate(GamepadState state, int button, uint deadzoneSize)
	{
		if(button is >= 1 and <= 16) return (state.Buttons & (1 << (button - 1))) != 0;
		double ratio = 2 * (deadzoneSize <= 4 ? 0.5 + 0.25 * deadzoneSize : 1);
		return button switch {
			17 => state.LeftTrigger > 30 * ratio,
			18 => state.RightTrigger > 30 * ratio,
			19 => state.ThumbRY > 8689 * ratio,
			20 => state.ThumbRY < -8689 * ratio,
			21 => state.ThumbRX < -8689 * ratio,
			22 => state.ThumbRX > 8689 * ratio,
			23 => state.ThumbLY > 7849 * ratio,
			24 => state.ThumbLY < -7849 * ratio,
			25 => state.ThumbLX < -7849 * ratio,
			26 => state.ThumbLX > 7849 * ratio,
			_ => false
		};
	}
}
