# Input capture and XInput regression checks

Run from the source tree root with the .NET 8 SDK installed:

```sh
dotnet run --project tests/KoInputCapture/KoInputCapture.csproj --configuration Release
```

Expected output:

```text
PASS: 67 input capture and XInput checks
```

The project links the production `BatchCaptureGate.cs` and
`XInputPlaybackReader.cs` directly. `ConfigStub.cs` supplies only the deadzone
setting needed by the reader's pure state tests. No ROM, BIOS, native Mesen core,
Windows installation, or connected controller is required.

The checks cover initial held input, press/release timing, key-repeat rejection,
simultaneous input recovery, cancel/reset behavior, XInput button masks,
trigger/stick deadzone boundaries, and controller code validation. They also
check that a trigger remains detectable while more than three buttons are held.

These tests do not exercise physical controller hardware, Windows window focus,
or rendered UI behavior. The result of the recorded run is in `result.json`.
