using Avalonia.Threading;
using Mesen.Config;
using System;
using System.IO;
using System.Threading;
using System.Collections.Generic;
using System.Linq;

namespace Mesen.Utilities;

public static class ShaderRuntime
{
	public static event Action? SettingsChanged;
	public static event Action? StatusChanged;
	public static string Status { get; private set; } = "셰이더 끔";
	private static int _revision;
	public static int Revision => Volatile.Read(ref _revision);
	private static readonly object _settingsLock = new();
	private static bool? _lastEnabled;
	private static string _lastPath = "";
	private static Dictionary<string,float> _lastParameters = new();
	private static int _historyRevision;
	public static int HistoryRevision => Volatile.Read(ref _historyRevision);
	public static void ResetHistory() => Interlocked.Increment(ref _historyRevision);

	public static void Apply() => Synchronize(ConfigManager.Config.Video, true);

	public static void Synchronize(VideoConfig config, bool force = false)
	{
		lock(_settingsLock) {
			bool same = _lastEnabled == config.ShaderEnabled && _lastPath == config.ShaderPreset && _lastParameters.Count == config.ShaderParameters.Count && _lastParameters.All(p => config.ShaderParameters.TryGetValue(p.Key,out float v) && v == p.Value);
			if(same && !force) return;
			_lastEnabled=config.ShaderEnabled;_lastPath=config.ShaderPreset;_lastParameters=new(config.ShaderParameters);
			Interlocked.Increment(ref _revision);
		}
		if(Dispatcher.UIThread.CheckAccess()) SettingsChanged?.Invoke();
		else Dispatcher.UIThread.Post(() => SettingsChanged?.Invoke());
	}

	public static void Report(string message)
	{
		if(Status == message) return;
		Status = message;
		try { File.AppendAllText(Path.Combine(ConfigManager.HomeFolder, "Mesen-KO-shader.log"), DateTimeOffset.Now.ToString("O") + " " + message + Environment.NewLine); } catch(IOException) { } catch(UnauthorizedAccessException) { }
		Dispatcher.UIThread.Post(() => StatusChanged?.Invoke());
	}
}
