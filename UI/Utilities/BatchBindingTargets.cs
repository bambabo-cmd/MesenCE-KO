using Mesen.Config;
using Mesen.ViewModels;
using System;
using System.Collections.Generic;

namespace Mesen.Utilities;

public sealed record BatchBindingTarget(string Name, Func<ushort> Read, Action<ushort> Write);

public static class BatchBindingTargets
{
	public static List<BatchBindingTarget> Create(KeyMappingViewModel model, bool includeTurbo)
	{
		KeyMapping m = model.Mapping;
		ControllerType type = model.Type;
		var result = new List<BatchBindingTarget>();
		void Add(string name, Func<ushort> read, Action<ushort> write) => result.Add(new(name, read, write));
		bool common = type is ControllerType.SnesController or ControllerType.SnesRumbleController
			or ControllerType.NesController or ControllerType.FamicomController or ControllerType.FamicomControllerP2
			or ControllerType.HoriTrack or ControllerType.GameboyController or ControllerType.GbaController
			or ControllerType.PceController or ControllerType.PceAvenuePad6 or ControllerType.SmsController
			or ControllerType.WsController or ControllerType.WsControllerVertical or ControllerType.Pcv2Controller;
		if(!common) {
			foreach(CustomKeyMapping key in model.CustomKeys) {
				CustomKeyMapping target = key;
				Add(target.Name, () => target.KeyMapping, value => target.KeyMapping = value);
			}
			return result;
		}

		bool vertical = type == ControllerType.WsControllerVertical;
		if(vertical) {
			Add("X 방향 위", () => m.Right, v => m.Right = v);
			Add("X 방향 아래", () => m.Left, v => m.Left = v);
			Add("X 방향 왼쪽", () => m.Up, v => m.Up = v);
			Add("X 방향 오른쪽", () => m.Down, v => m.Down = v);
		} else {
			Add("위", () => m.Up, v => m.Up = v);
			Add("아래", () => m.Down, v => m.Down = v);
			Add("왼쪽", () => m.Left, v => m.Left = v);
			Add("오른쪽", () => m.Right, v => m.Right = v);
		}
		if(type is ControllerType.WsController or ControllerType.WsControllerVertical) {
			if(vertical) {
				Add("Y 방향 위", () => m.R, v => m.R = v);
				Add("Y 방향 아래", () => m.L, v => m.L = v);
				Add("Y 방향 왼쪽", () => m.U, v => m.U = v);
				Add("Y 방향 오른쪽", () => m.D, v => m.D = v);
			} else {
				Add("Y 방향 위", () => m.U, v => m.U = v);
				Add("Y 방향 아래", () => m.D, v => m.D = v);
				Add("Y 방향 왼쪽", () => m.L, v => m.L = v);
				Add("Y 방향 오른쪽", () => m.R, v => m.R = v);
			}
		}
		bool pce = type is ControllerType.PceController or ControllerType.PceAvenuePad6;
		bool sms = type == ControllerType.SmsController;
		bool pcv = type == ControllerType.Pcv2Controller;
		Add(pce ? "I" : sms ? "2" : pcv ? "Clear" : "A", () => m.A, v => m.A = v);
		Add(pce ? "II" : sms ? "1" : pcv ? "Circle" : "B", () => m.B, v => m.B = v);
		if(type is ControllerType.SnesController or ControllerType.SnesRumbleController or ControllerType.PceAvenuePad6 or ControllerType.Pcv2Controller) {
			Add(pce ? "III" : pcv ? "Pass" : "X", () => m.X, v => m.X = v);
		}
		if(type is ControllerType.SnesController or ControllerType.SnesRumbleController or ControllerType.PceAvenuePad6) {
			Add(pce ? "IV" : "Y", () => m.Y, v => m.Y = v);
		}
		bool shoulders = type is ControllerType.SnesController or ControllerType.SnesRumbleController or ControllerType.GbaController or ControllerType.PceAvenuePad6;
		if(shoulders) {
			Add(pce ? "V" : "L", () => m.L, v => m.L = v);
			Add(pce ? "VI" : "R", () => m.R, v => m.R = v);
		}
		if(type is not (ControllerType.SmsController or ControllerType.WsController or ControllerType.WsControllerVertical)) {
			Add(pcv ? "Esc" : "Select", () => m.Select, v => m.Select = v);
		}
		if(!sms || model.Port == 0) Add(pce ? "Run" : sms ? "Start / Pause" : pcv ? "View" : "Start", () => m.Start, v => m.Start = v);
		if(type is ControllerType.WsController or ControllerType.WsControllerVertical) {
			Add("Sound", () => m.GenericKey1, v => m.GenericKey1 = v);
		} else if(type == ControllerType.FamicomControllerP2) {
			Add("마이크", () => m.GenericKey1, v => m.GenericKey1 = v);
		}
		if(includeTurbo) {
			Add(pce ? "연사 I" : sms ? "연사 2" : pcv ? "연사 Clear" : "연사 A", () => m.TurboA, v => m.TurboA = v);
			Add(pce ? "연사 II" : sms ? "연사 1" : pcv ? "연사 Circle" : "연사 B", () => m.TurboB, v => m.TurboB = v);
			if(type is ControllerType.SnesController or ControllerType.SnesRumbleController or ControllerType.PceAvenuePad6 or ControllerType.Pcv2Controller) {
				Add(pce ? "연사 III" : pcv ? "연사 Pass" : "연사 X", () => m.TurboX, v => m.TurboX = v);
			}
			if(type is ControllerType.SnesController or ControllerType.SnesRumbleController or ControllerType.PceAvenuePad6) {
				Add(pce ? "연사 IV" : "연사 Y", () => m.TurboY, v => m.TurboY = v);
			}
			if(shoulders) {
				Add(pce ? "연사 V" : "연사 L", () => m.TurboL, v => m.TurboL = v);
				Add(pce ? "연사 VI" : "연사 R", () => m.TurboR, v => m.TurboR = v);
			}
		}
		return result;
	}
}
