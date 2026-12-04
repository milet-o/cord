using System.Diagnostics;
using Hexa.NET.SDL3;
using Cord.Protocol.Input;

namespace Cord.App.Input;

internal readonly record struct KeyActionDescriptor(string Id, string Label, SDLScancode DefaultKey, ControllerButtons Button);

/// <summary>
/// Configurable keyboard fallback and optional relative-mouse right-stick controller input.
/// </summary>
internal static unsafe class KeyboardInput
{
    public static readonly IReadOnlyList<KeyActionDescriptor> Actions =
    [
        new("Cross", "Cross (X)", SDLScancode.Return, ControllerButtons.Cross),
        new("Circle", "Circle (O)", SDLScancode.Backspace, ControllerButtons.Circle),
        new("Square", "Square ([])", SDLScancode.Space, ControllerButtons.Square),
        new("Triangle", "Triangle (/\\)", SDLScancode.Tab, ControllerButtons.Triangle),
        new("DpadUp", "D-pad Up", SDLScancode.Up, ControllerButtons.DpadUp),
        new("DpadDown", "D-pad Down", SDLScancode.Down, ControllerButtons.DpadDown),
        new("DpadLeft", "D-pad Left", SDLScancode.Left, ControllerButtons.DpadLeft),
        new("DpadRight", "D-pad Right", SDLScancode.Right, ControllerButtons.DpadRight),
        new("L1", "L1", SDLScancode.Q, ControllerButtons.L1),
        new("R1", "R1", SDLScancode.E, ControllerButtons.R1),
        new("L2", "L2", SDLScancode.Scancode1, ControllerButtons.None),
        new("R2", "R2", SDLScancode.Scancode3, ControllerButtons.None),
        new("L3", "L3", SDLScancode.Lshift, ControllerButtons.L3),
        new("R3", "R3", SDLScancode.C, ControllerButtons.R3),
        new("Options", "Options", SDLScancode.O, ControllerButtons.Options),
        new("Create", "Create / Share", SDLScancode.G, ControllerButtons.Create),
        new("Touchpad", "Touchpad", SDLScancode.T, ControllerButtons.Touchpad),
        new("PS", "PS Button", SDLScancode.P, ControllerButtons.PS),
        new("LeftUp", "Left Stick Up", SDLScancode.W, ControllerButtons.None),
        new("LeftDown", "Left Stick Down", SDLScancode.S, ControllerButtons.None),
        new("LeftLeft", "Left Stick Left", SDLScancode.A, ControllerButtons.None),
        new("LeftRight", "Left Stick Right", SDLScancode.D, ControllerButtons.None),
        new("RightUp", "Right Stick Up", SDLScancode.I, ControllerButtons.None),
        new("RightDown", "Right Stick Down", SDLScancode.K, ControllerButtons.None),
        new("RightLeft", "Right Stick Left", SDLScancode.J, ControllerButtons.None),
        new("RightRight", "Right Stick Right", SDLScancode.L, ControllerButtons.None),
    ];

    public static IReadOnlyDictionary<string, string> GtaVPreset { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Cross"] = nameof(SDLScancode.Space),
        ["Circle"] = nameof(SDLScancode.R),
        ["Square"] = nameof(SDLScancode.Lshift),
        ["Triangle"] = nameof(SDLScancode.F),
        ["DpadUp"] = nameof(SDLScancode.Up),
        ["DpadDown"] = nameof(SDLScancode.Lalt),
        ["DpadLeft"] = nameof(SDLScancode.G),
        ["DpadRight"] = nameof(SDLScancode.E),
        ["L1"] = nameof(SDLScancode.Tab),
        ["R1"] = nameof(SDLScancode.Q),
        ["L2"] = nameof(SDLScancode.Scancode1),
        ["R2"] = nameof(SDLScancode.Scancode3),
        ["L3"] = nameof(SDLScancode.Lctrl),
        ["R3"] = nameof(SDLScancode.C),
        ["Options"] = nameof(SDLScancode.M),
        ["Create"] = nameof(SDLScancode.U),
        ["Touchpad"] = nameof(SDLScancode.V),
        ["PS"] = nameof(SDLScancode.P),
        ["LeftUp"] = nameof(SDLScancode.W),
        ["LeftDown"] = nameof(SDLScancode.S),
        ["LeftLeft"] = nameof(SDLScancode.A),
        ["LeftRight"] = nameof(SDLScancode.D),
        ["RightUp"] = nameof(SDLScancode.I),
        ["RightDown"] = nameof(SDLScancode.K),
        ["RightLeft"] = nameof(SDLScancode.J),
        ["RightRight"] = nameof(SDLScancode.L),
    };

    private static float _mouseAccumX;
    private static float _mouseAccumY;
    private static float _mouseSensitivity = 1f;
    private static float _smoothVelX;
    private static float _smoothVelY;
    private static long _lastMouseMoveTicks;
    private static long _lastMouseSampleTicks;
    private static bool _mouseLeftDown;
    private static bool _mouseMiddleDown;
    private static bool _mouseRightDown;

    public static void AddMouseMotion(float dx, float dy, float sensitivity)
    {
        _mouseSensitivity = Math.Clamp(sensitivity, 0.2f, 5.0f);
        _mouseAccumX += dx;
        _mouseAccumY += dy;
        _lastMouseMoveTicks = Stopwatch.GetTimestamp();
    }

    public static void SetMouseButton(uint button, bool down)
    {
        if (button == 1)
            _mouseLeftDown = down;
        else if (button == 2)
            _mouseMiddleDown = down;
        else if (button == 3)
            _mouseRightDown = down;
    }

    public static void ResetMouse()
    {
        _mouseAccumX = 0;
        _mouseAccumY = 0;
        _smoothVelX = 0;
        _smoothVelY = 0;
        _lastMouseMoveTicks = 0;
        _lastMouseSampleTicks = 0;
        _mouseLeftDown = false;
        _mouseMiddleDown = false;
        _mouseRightDown = false;
    }

    public static Dictionary<string, SDLScancode> ResolveBindings(IReadOnlyDictionary<string, string>? custom)
    {
        var map = new Dictionary<string, SDLScancode>(Actions.Count, StringComparer.Ordinal);
        foreach (var action in Actions)
        {
            var resolved = action.DefaultKey;
            if (custom is not null
                && custom.TryGetValue(action.Id, out var name)
                && Enum.TryParse<SDLScancode>(name, ignoreCase: true, out var parsed)
                && parsed != SDLScancode.Unknown)
            {
                resolved = parsed;
            }

            map[action.Id] = resolved;
        }

        return map;
    }

    public static string ScancodeLabel(SDLScancode scancode) => scancode switch
    {
        SDLScancode.Return => "Enter",
        SDLScancode.Backspace => "Backspace",
        SDLScancode.Space => "Space",
        SDLScancode.Tab => "Tab",
        SDLScancode.Scancode1 => "1",
        SDLScancode.Scancode2 => "2",
        SDLScancode.Scancode3 => "3",
        SDLScancode.Lshift => "L-Shift",
        SDLScancode.Rshift => "R-Shift",
        SDLScancode.Lctrl => "L-Ctrl",
        SDLScancode.Rctrl => "R-Ctrl",
        SDLScancode.Lalt => "L-Alt",
        SDLScancode.Ralt => "R-Alt",
        _ => scancode.ToString(),
    };

    public static ControllerState Read(IReadOnlyDictionary<string, string>? customBindings = null, bool mouseRightStick = false)
    {
        int count;
        var state = SDL.GetKeyboardState(&count);
        var keys = new ReadOnlySpan<bool>(state, count).ToArray();
        var bindings = ResolveBindings(customBindings);
        bool Down(string actionId) => bindings.TryGetValue(actionId, out var key) && (int)key < keys.Length && keys[(int)key];

        var buttons = ControllerButtons.None;
        foreach (var action in Actions)
        {
            if (action.Button != ControllerButtons.None && Down(action.Id))
                buttons |= action.Button;
        }

        if (mouseRightStick && _mouseMiddleDown)
            buttons |= ControllerButtons.R3;

        var l2 = (Down("L2") || (mouseRightStick && _mouseRightDown)) ? (byte)255 : (byte)0;
        var r2 = (Down("R2") || (mouseRightStick && _mouseLeftDown)) ? (byte)255 : (byte)0;

        var rx = Axis(Down("RightLeft"), Down("RightRight"));
        var ry = Axis(Down("RightUp"), Down("RightDown"));
        if (mouseRightStick)
        {
            var nowTicks = Stopwatch.GetTimestamp();
            var dt = _lastMouseSampleTicks == 0
                ? 0.004f
                : (float)(nowTicks - _lastMouseSampleTicks) / Stopwatch.Frequency;
            _lastMouseSampleTicks = nowTicks;
            dt = Math.Clamp(dt, 0.002f, 0.050f);

            var accumX = _mouseAccumX;
            var accumY = _mouseAccumY;
            _mouseAccumX = 0f;
            _mouseAccumY = 0f;

            if (accumX != 0f || accumY != 0f)
            {
                var gain = 0.0026f * _mouseSensitivity;
                var targetX = Math.Clamp((accumX / dt) * gain, -1f, 1f);
                var targetY = Math.Clamp((accumY / dt) * gain, -1f, 1f);
                var alpha = 1f - MathF.Exp(-dt / 0.012f);
                _smoothVelX += (targetX - _smoothVelX) * alpha;
                _smoothVelY += (targetY - _smoothVelY) * alpha;
            }
            else
            {
                var sinceMoveSec = _lastMouseMoveTicks == 0
                    ? 1f
                    : (float)(nowTicks - _lastMouseMoveTicks) / Stopwatch.Frequency;
                if (sinceMoveSec > 0.012f)
                {
                    var decay = MathF.Exp(-dt / 0.008f);
                    _smoothVelX *= decay;
                    _smoothVelY *= decay;
                    if (MathF.Abs(_smoothVelX) < 0.01f)
                        _smoothVelX = 0f;
                    if (MathF.Abs(_smoothVelY) < 0.01f)
                        _smoothVelY = 0f;
                }
            }

            if (rx == 0 && ry == 0)
            {
                var (liftedX, liftedY) = ApplyRadialMouseDeadzoneLift(_smoothVelX, _smoothVelY);
                if (liftedX != 0f)
                    rx = FloatToAxis(liftedX);
                if (liftedY != 0f)
                    ry = FloatToAxis(liftedY);
            }
            else
            {
                if (rx == 0)
                {
                    var liftedX = ApplyMouseDeadzoneLift(_smoothVelX);
                    if (liftedX != 0f)
                        rx = FloatToAxis(liftedX);
                }

                if (ry == 0)
                {
                    var liftedY = ApplyMouseDeadzoneLift(_smoothVelY);
                    if (liftedY != 0f)
                        ry = FloatToAxis(liftedY);
                }
            }
        }

        return ControllerState.Idle with
        {
            Buttons = buttons,
            L2 = l2,
            R2 = r2,
            LeftX = Axis(Down("LeftLeft"), Down("LeftRight")),
            LeftY = Axis(Down("LeftUp"), Down("LeftDown")),
            RightX = rx,
            RightY = ry,
        };
    }

    internal static (float X, float Y) ApplyRadialMouseDeadzoneLift(float x, float y)
    {
        var mag = MathF.Sqrt((x * x) + (y * y));
        if (mag <= 0.015f)
            return (0f, 0f);
        var clamped = MathF.Min(1f, mag);
        var lifted = Math.Clamp(0.18f + (0.82f * MathF.Pow(clamped, 0.78f)), 0f, 1f);
        var scale = lifted / mag;
        return (Math.Clamp(x * scale, -1f, 1f), Math.Clamp(y * scale, -1f, 1f));
    }

    internal static float ApplyMouseDeadzoneLift(float velocity)
    {
        var abs = MathF.Abs(velocity);
        if (abs <= 0.015f)
            return 0f;
        return MathF.CopySign(Math.Clamp(0.18f + (0.82f * MathF.Pow(MathF.Min(1f, abs), 0.78f)), 0f, 1f), velocity);
    }

    internal static short FloatToAxis(float v) =>
        (short)Math.Clamp((int)MathF.Round(v * short.MaxValue), short.MinValue, short.MaxValue);

    private static short Axis(bool negative, bool positive) =>
        negative == positive ? (short)0 : negative ? short.MinValue : short.MaxValue;
}
