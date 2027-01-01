using Mesen.Utilities;

int count = 0;
void Equal(ushort actual, int expected, string label) {
    count++;
    if(actual != expected) throw new Exception($"{label}: expected {expected}, got {actual}");
}
var gate = new BatchCaptureGate();
ushort[] none = [], keyA = [10], keyB = [20], both = [10, 20];
Equal(gate.Poll(keyA, 0), 0, "opening with held key");
Equal(gate.Poll(keyA, 500), 0, "held key stays suppressed");
Equal(gate.Poll(none, 501), 0, "initial release starts gate");
Equal(gate.Poll(none, 600), 0, "initial release not yet stable");
Equal(gate.Poll(none, 601), 0, "initial release arms");
Equal(gate.Poll(keyA, 620), 0, "press not committed");
Equal(gate.Poll(keyA, 900), 0, "autorepeat cannot advance");
Equal(gate.Poll(none, 901), 0, "release not yet committed");
Equal(gate.Poll(none, 1000), 0, "99 ms not enough");
Equal(gate.Poll(none, 1001), 10, "complete press/release emits exactly one");
Equal(gate.Poll(none, 1101), 0, "quiet after commit arms next");
Equal(gate.Poll(both, 1120), 0, "simultaneous input rejected");
Equal(gate.Poll(none, 1140), 0, "simultaneous release");
Equal(gate.Poll(none, 1240), 0, "rearm after ambiguous input");
Equal(gate.Poll(keyB, 1250), 0, "second key down");
Equal(gate.Poll(none, 1280), 0, "second key release");
Equal(gate.Poll(none, 1380), 20, "second independent binding");
gate.Reset();
Equal(gate.Poll(none, 1400), 0, "reset release begins");
Equal(gate.Poll(none, 1500), 0, "reset armed");
Equal(gate.Poll(keyA, 1520), 0, "pending key before cancel");
gate.Reset();
Equal(gate.Poll(none, 1600), 0, "cancel resets pending key");
Equal(gate.Poll(none, 1700), 0, "pending key not emitted after cancel");


void Check(bool condition, string label) {
    count++;
    if(!condition) throw new Exception(label);
}
for(int button=1; button<=16; button++) {
    var sample = new XInputPlaybackReader.GamepadState { Buttons = (ushort)(1 << (button-1)) };
    Check(XInputPlaybackReader.Evaluate(sample, button, 2), $"XInput button {button}");
    Check(!XInputPlaybackReader.Evaluate(default, button, 2), $"released XInput button {button}");
}
var multi = new XInputPlaybackReader.GamepadState { Buttons = 0xffff, LeftTrigger = 255, RightTrigger = 255 };
Check(XInputPlaybackReader.Evaluate(multi,17,2), "left trigger with 16 buttons still detected");
Check(XInputPlaybackReader.Evaluate(multi,18,2), "right trigger with 16 buttons still detected");
Check(!XInputPlaybackReader.Evaluate(new() { LeftTrigger = 60 },17,2), "trigger threshold exclusive");
Check(XInputPlaybackReader.Evaluate(new() { LeftTrigger = 61 },17,2), "trigger threshold crossing");
Check(XInputPlaybackReader.Evaluate(new() { ThumbRY = 17379 },19,2), "right stick upward");
Check(XInputPlaybackReader.Evaluate(new() { ThumbRY = -17379 },20,2), "right stick downward");
Check(!XInputPlaybackReader.Evaluate(new() { ThumbRY = 17378 },19,2), "right stick deadzone boundary");
Check(XInputPlaybackReader.Evaluate(new() { ThumbLX = -15699 },25,2), "left stick leftward");
Check(XInputPlaybackReader.Evaluate(new() { ThumbLX = 15699 },26,2), "left stick rightward");
Check(!XInputPlaybackReader.IsSupportedKey(0x1000), "invalid zero gamepad index rejected");
Check(XInputPlaybackReader.IsSupportedKey(0x131a), "fourth pad last digital axis supported");
Check(!XInputPlaybackReader.IsSupportedKey(0x2001), "DirectInput not misidentified as XInput");
Check(!XInputPlaybackReader.IsSupportedKey(0x101b), "analog axes not mapped as buttons");
Console.WriteLine($"PASS: {count} input capture and XInput checks");
