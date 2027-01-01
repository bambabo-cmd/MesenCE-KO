using Avalonia.Controls;
using Mesen.Interop;
using Mesen.Windows;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Runtime.Versioning;
using System.Text;
using System.Threading.Tasks;

namespace Mesen.Utilities;

/// <summary>Creates a normal Windows .lnk without a shell or script interpreter.</summary>
public static class GameShortcutHelper
{
	public static async Task CreateForCurrentGame(Window parent)
	{
		if(!OperatingSystem.IsWindows()) {
			return;
		}
		RomInfo rom = EmuApi.GetRomInfo();
		ResourcePath resource = rom.RomPath;
		if(string.IsNullOrWhiteSpace(resource.Path) || !File.Exists(resource.Path)) {
			return;
		}
		string? path = await FileDialogHelper.SaveFile(
			Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
			rom.GetRomName() + " - MesenCE KO.lnk", parent, "lnk");
		if(path == null) {
			return;
		}
		try {
			//An archive is opened by Mesen's normal archive chooser. Never embed control
			//characters from ResourcePath's internal archive-member representation.
			string args = QuoteArgument(Path.GetFullPath(resource.Path));
			ResourcePath patch = rom.PatchPath;
			if(!string.IsNullOrWhiteSpace(patch.Path) && File.Exists(patch.Path)) {
				args += " " + QuoteArgument(Path.GetFullPath(patch.Path));
			}
			if(parent.WindowState == WindowState.FullScreen) {
				args += " --fullscreen";
			}
			CreateLink(path, Program.ExePath, args, rom.GetRomName() + " · MesenCE KO");
			await MessageBox.Show(parent, "게임 바로가기를 만들었습니다.\n" + path,
				"MesenCE KO", MessageBoxButtons.OK, MessageBoxIcon.Info);
		} catch(Exception ex) {
			await MessageBox.Show(parent, "바로가기를 만들지 못했습니다.\n" + ex.Message,
				"MesenCE KO", MessageBoxButtons.OK, MessageBoxIcon.Error);
		}
	}

	public static string QuoteArgument(string value)
	{
		StringBuilder result = new("\"");
		int slashes = 0;
		foreach(char c in value) {
			if(c == '\\') {
				slashes++;
				continue;
			}
			if(c == '"') {
				result.Append('\\', slashes * 2 + 1);
			} else {
				result.Append('\\', slashes);
			}
			slashes = 0;
			result.Append(c);
		}
		return result.Append('\\', slashes * 2).Append('"').ToString();
	}

	[SupportedOSPlatform("windows")]
	private static void CreateLink(string file, string target, string arguments, string description)
	{
		object instance = new ShellLink();
		try {
			IShellLinkW link = (IShellLinkW)instance;
			link.SetPath(target);
			link.SetArguments(arguments);
			link.SetWorkingDirectory(Path.GetDirectoryName(target) ?? "");
			link.SetDescription(description);
			link.SetIconLocation(target, 0);
			link.SetShowCmd(1);
			((IPersistFile)instance).Save(file, true);
		} finally {
			Marshal.FinalReleaseComObject(instance);
		}
	}

	[ComImport, Guid("00021401-0000-0000-C000-000000000046")]
	private class ShellLink { }

	[ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IShellLinkW
	{
		void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int count, IntPtr findData, uint flags);
		void GetIDList(out IntPtr idList);
		void SetIDList(IntPtr idList);
		void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder description, int count);
		void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string description);
		void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder directory, int count);
		void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string directory);
		void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int count);
		void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);
		void GetHotkey(out short hotkey);
		void SetHotkey(short hotkey);
		void GetShowCmd(out int showCmd);
		void SetShowCmd(int showCmd);
		void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int count, out int index);
		void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
		void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
		void Resolve(IntPtr hwnd, uint flags);
		void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
	}
}
