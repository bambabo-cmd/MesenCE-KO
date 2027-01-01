namespace Mesen.Config;
// Only the deadzone setting is needed by this pure input test executable.
public static class ConfigManager { public static TestConfig Config { get; } = new(); }
public class TestConfig { public TestInput Input { get; } = new(); }
public class TestInput { public uint ControllerDeadzoneSize { get; } = 2; }
