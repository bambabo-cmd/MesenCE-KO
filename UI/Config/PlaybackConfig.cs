using Avalonia.Input;
using ReactiveUI.Fody.Helpers;
using System;

namespace Mesen.Config;

// UI-only additions. The native ABI remains identical to MesenCE 2.2.1.
public class PlaybackConfig : BaseConfig<PlaybackConfig>
{
	[Reactive] public UInt16 SlowMotionKey { get; set; } = (UInt16)Key.Space;
	[Reactive] public bool SlowMotionToggle { get; set; } = true;
	[Reactive][MinMax(1, 100)] public UInt32 SlowMotionSpeed { get; set; } = 50;
}
