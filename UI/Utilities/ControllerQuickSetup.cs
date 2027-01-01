using Mesen.Config;
using Mesen.Interop;
using Mesen.ViewModels;
using Mesen.Windows;
using System;
using System.Threading.Tasks;

namespace Mesen.Utilities;

/// <summary>Opens the current system's first controller directly, on an editable clone.</summary>
public static class ControllerQuickSetup
{
	public static async Task ShowCurrent(MainWindow owner)
	{
		Configuration config = ConfigManager.Config;
		RomInfo info = EmuApi.IsRunning() ? EmuApi.GetRomInfo() : new RomInfo();
		ControllerConfig original;
		Action<ControllerConfig> commit;
		Action apply;
		ConfigWindowTab fallback;
		switch(info.ConsoleType) {
			case ConsoleType.Nes:
				original = config.Nes.Port1;
				commit = value => config.Nes.Port1 = (NesControllerConfig)value;
				apply = config.Nes.ApplyConfig;
				fallback = ConfigWindowTab.Nes;
				break;
			case ConsoleType.Gameboy:
				original = config.Gameboy.Controller;
				commit = value => config.Gameboy.Controller = value;
				apply = config.Gameboy.ApplyConfig;
				fallback = ConfigWindowTab.Gameboy;
				break;
			case ConsoleType.Gba:
				original = config.Gba.Controller;
				commit = value => config.Gba.Controller = value;
				apply = config.Gba.ApplyConfig;
				fallback = ConfigWindowTab.Gba;
				break;
			case ConsoleType.PcEngine:
				original = config.PcEngine.Port1;
				commit = value => config.PcEngine.Port1 = value;
				apply = config.PcEngine.ApplyConfig;
				fallback = ConfigWindowTab.PcEngine;
				break;
			case ConsoleType.Sms when info.Format == RomFormat.ColecoVision:
				original = config.Cv.Port1;
				commit = value => config.Cv.Port1 = (CvControllerConfig)value;
				apply = config.Cv.ApplyConfig;
				fallback = ConfigWindowTab.OtherConsoles;
				break;
			case ConsoleType.Sms:
				original = config.Sms.Port1;
				commit = value => config.Sms.Port1 = (SmsControllerConfig)value;
				apply = config.Sms.ApplyConfig;
				fallback = ConfigWindowTab.Sms;
				break;
			case ConsoleType.Ws:
				// Both orientations share one native WsController. Show the existing
				// input selector so the user chooses horizontal/vertical explicitly.
				await ShowSystemInput(owner, ConfigWindowTab.Ws);
				return;
			default:
				original = config.Snes.Port1;
				commit = value => config.Snes.Port1 = (SnesControllerConfig)value;
				apply = config.Snes.ApplyConfig;
				fallback = ConfigWindowTab.Snes;
				break;
		}
		if(!original.Type.CanConfigure()) {
			// None/multitaps need a controller selection before key binding.
			await ShowSystemInput(owner, fallback);
			return;
		}

		ControllerConfig editable = original.Clone();
		var window = new ControllerConfigWindow {
			DataContext = new ControllerConfigViewModel(original.Type, editable, original, 0)
		};
		if(await window.ShowCenteredDialog<bool>(owner)) {
			commit(editable);
			apply();
			config.Save();
		}
	}

	private static async Task ShowSystemInput(MainWindow owner, ConfigWindowTab tab)
	{
		var window = new ConfigWindow(tab);
		if(window.DataContext is ConfigViewModel model) {
			if(model.Nes != null) model.Nes.SelectedTab = NesConfigTab.Input;
			if(model.Snes != null) model.Snes.SelectedTab = SnesConfigTab.Input;
			if(model.Gameboy != null) model.Gameboy.SelectedTab = GameboyConfigTab.Input;
			if(model.Gba != null) model.Gba.SelectedTab = GbaConfigTab.Input;
			if(model.PcEngine != null) model.PcEngine.SelectedTab = PceConfigTab.Input;
			if(model.Sms != null) model.Sms.SelectedTab = SmsConfigTab.Input;
			if(model.Ws != null) model.Ws.SelectedTab = WsConfigTab.Input;
		}
		await window.ShowCenteredDialog(owner);
	}
}
