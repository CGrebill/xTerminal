using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace XTerminal.Spikes.List.Measure;

/// <summary>Posts a TextInput event to the input box through the dispatcher at Input priority (any OS).</summary>
public sealed class DispatcherInjector(TextBox box) : IKeyInjector
{
    public string Name => "dispatcher-posted TextInput event (skips the OS input queue)";

    public bool CanInject() => true;

    public void Inject(char c) => Dispatcher.UIThread.Post(
        () => box.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = c.ToString() }),
        DispatcherPriority.Input);
}

/// <summary>
/// Windows: real keystrokes through the OS input queue with SendInput (KEYEVENTF_UNICODE). Sends only while
/// the spike's window is the foreground window, so it never types into another program.
/// </summary>
public sealed partial class SendInputInjector(nint window) : IKeyInjector
{
    private const uint _inputKeyboard = 1;
    private const uint _keyEventUnicode = 0x0004;
    private const uint _keyEventKeyUp = 0x0002;

    public string Name => "Win32 SendInput (OS input queue)";

    public bool CanInject() => GetForegroundWindow() == window;

    public void Inject(char c)
    {
        var inputs = new Input[2];
        inputs[0].Type = _inputKeyboard;
        inputs[0].Data.Keyboard = new KeyboardInput { Scan = c, Flags = _keyEventUnicode };
        inputs[1].Type = _inputKeyboard;
        inputs[1].Data.Keyboard = new KeyboardInput { Scan = c, Flags = _keyEventUnicode | _keyEventKeyUp };
        _ = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());
    }

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial uint SendInput(uint count, [In] Input[] inputs, int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputUnion Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)]
        public MouseInput Mouse;

        [FieldOffset(0)]
        public KeyboardInput Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int X;
        public int Y;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public nint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort VirtualKey;
        public ushort Scan;
        public uint Flags;
        public uint Time;
        public nint ExtraInfo;
    }
}
