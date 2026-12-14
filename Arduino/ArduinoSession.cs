using System.Diagnostics;
using EasyCreator.CInterp;

namespace EasyCreator.Arduino;

/// <summary>
/// Live simulation for the UI (no WPF types). Usage:
/// <code>
/// var s = new ArduinoSession();
/// if (!s.Start(sketch, lesson.Components)) show(s.Error);
/// // every frame (e.g. 16 ms):
/// s.Tick(16);                       // runs the sketch for 16 ms × SpeedFactor of virtual time
/// draw(s.GetPins(), s.GetComponents(), s.GetRobot(), s.Arena, s.SerialText);
/// s.PressButton("btn1", true);      // live input between ticks
/// s.Dispose();
/// </code>
/// The sketch runs on its own big-stack thread but only while <see cref="Tick"/> is executing, so every getter and
/// input method is safe to call from the UI thread between ticks.
/// <para>Stepped mode (the browser, which has one thread and cannot pause a running call): each tick runs whole
/// setup()/loop() calls on the caller's thread, so the sketch runs ahead of the clock; the board state is recorded
/// every <see cref="SnapEveryUs"/> of virtual time and the getters replay those frames at real speed. Live inputs
/// reach the sketch at its own (later) time: at most one loop() late. A single call that never returns (while (1)
/// in setup or loop) is stopped after <see cref="MaxCallMs"/> with a message.</para>
/// </summary>
public sealed class ArduinoSession : IDisposable
{
    ArduinoBoard? _board;
    CInterpreter? _ip;
    Thread? _thread;
    readonly SemaphoreSlim _run = new(0), _paused = new(0);
    double _targetUs;
    volatile bool _stop;
    readonly Stopwatch _sliceClock = new();
    double _sliceBudgetMs = 25;

    /// <summary>Virtual-time speed: 1 = real time, 2 = twice as fast, 0.25 = slow motion.</summary>
    public double SpeedFactor { get; set; } = 1.0;
    public bool IsRunning { get; private set; }
    /// <summary>Compile or runtime error (friendly text in the chosen language), or null.</summary>
    public string? Error { get; private set; }
    /// <summary>True when the program stopped (error, exit() or Stop()).</summary>
    public bool HasFinished { get; private set; }
    public double TimeMs => Stepped ? _shownUs / 1000 : _board?.TimeMs ?? 0;
    public string SerialText => Stepped ? _shown?.Serial ?? "" : _board?.SerialOut.ToString() ?? "";
    public IReadOnlyList<string> Warnings => _board?.Warnings ?? (IReadOnlyList<string>)Array.Empty<string>();
    public Arena? Arena => _board?.Robot?.Arena;
    /// <summary>Line of the statement the sketch was executing at the last pause.</summary>
    public int CurrentLine => Stepped ? _shown?.Line ?? 0 : _ip?.Line ?? 0;
    /// <summary>Run without a thread (see the class summary). On by default in the browser.</summary>
    public bool Stepped { get; init; } = OperatingSystem.IsBrowser();
    /// <summary>The underlying board (advanced use; only touch it between ticks).</summary>
    public ArduinoBoard? Board => _board;

    /// <summary>Compiles and prepares the sketch. Returns false (and sets <see cref="Error"/>) if it does not compile.</summary>
    public bool Start(string sketch, IEnumerable<ComponentSpec> components, string? arenaPreset = null)
    {
        Stop();
        _stop = false;
        Error = null;
        HasFinished = false;
        _board = new ArduinoBoard(components, arenaPreset);
        _ip = new CInterpreter { MaxSteps = long.MaxValue, Timeout = TimeSpan.FromDays(365) };
        _board.Attach(_ip);
        var ipc = _ip;
        string? compileError = CInterpreter.RunOnBigStack(() =>
        {
            try
            {
                ipc.Compile(sketch ?? "");
                if (!ipc.HasFunction("setup") || !ipc.HasFunction("loop"))
                    return L.T("Erro de compilação: o sketch precisa ter as duas funções: void setup() { } e void loop() { }");
                return null;
            }
            catch (CError e) { return e.Friendly; }
            catch (Exception e) { return L.F("Erro ao ler o código: {0}", e.Message); }
        }, 64);
        if (compileError != null)
        {
            Error = compileError;
            HasFinished = true;
            return false;
        }
        _targetUs = 0;
        if (Stepped)
        {
            _frames.Clear();
            _shown = null;
            _shownUs = _lastSnapUs = 0;
            _setupDone = _ended = false;
            _endError = null;
            _serialLen = -1;
            _board.AfterAdvance = SteppedGate;
            IsRunning = true;
            Record();
            return true;
        }
        _board.AfterAdvance = Gate;
        var ip = _ip;
        var board = _board;
        _thread = new Thread(() => SketchThread(ip, board), 256 * 1024 * 1024) { IsBackground = true, Name = "Arduino sketch" };
        IsRunning = true;
        _thread.Start();
        _paused.Wait(); // thread signals once it is ready and waiting
        return true;
    }

    void SketchThread(CInterpreter ip, ArduinoBoard board)
    {
        _paused.Release();
        _run.Wait();
        try
        {
            if (_stop) return;
            ip.Call("setup");
            while (true)
            {
                ip.Call("loop");
                board.Advance(board.LoopOverheadUs);
            }
        }
        catch (CHalt) { }
        catch (CExit) { Error = null; }
        catch (CError e) { Error = e.Friendly; }
        catch (InsufficientExecutionStackException) { Error = L.T("Erro de execução: recursão profunda demais."); }
        catch (Exception e) { Error = L.F("Erro interno do simulador perto da linha {0}: {1}", ip.Line, e.Message); }
        finally
        {
            HasFinished = true;
            IsRunning = false;
            _paused.Release();
        }
    }

    /// <summary>Called by the board after every time slice on the sketch thread: pause when the target time is reached
    /// or the wall-clock budget of this tick is spent.</summary>
    void Gate()
    {
        if (_stop) throw new CHalt("parado");
        if (_board!.TimeUs >= _targetUs || _sliceClock.Elapsed.TotalMilliseconds > _sliceBudgetMs)
        {
            _paused.Release();
            _run.Wait();
            if (_stop) throw new CHalt("parado");
        }
    }

    /// <summary>Advances the simulation by <paramref name="realMs"/> × <see cref="SpeedFactor"/> of virtual time.
    /// Blocks for at most about <paramref name="budgetMs"/> of wall time (heavy sketches then run slower than real time).</summary>
    public void Tick(double realMs, double budgetMs = 25)
    {
        if (!IsRunning || _board == null) return;
        realMs = Math.Clamp(realMs, 0, 250);
        if (Stepped) { SteppedTick(realMs, budgetMs); return; }
        _targetUs = _board.TimeUs + realMs * 1000 * Math.Max(0, SpeedFactor);
        _sliceBudgetMs = Math.Max(1, budgetMs);
        _sliceClock.Restart();
        _run.Release();
        if (!_paused.Wait(5000))
        {
            Error ??= L.T("O simulador parou de responder.");
            _stop = true;
        }
    }

    /// <summary>Stops the sketch thread.</summary>
    public void Stop()
    {
        if (Stepped)
        {
            if (IsRunning) _stop = true;
            IsRunning = false;
            HasFinished = true;
            return;
        }
        if (_thread == null) return;
        _stop = true;
        if (IsRunning)
        {
            _run.Release();
            _paused.Wait(2000);
        }
        _thread.Join(1000);
        _thread = null;
        IsRunning = false;
        HasFinished = true;
    }

    public void Dispose() => Stop();

    // ---------------- state ----------------
    public PinSnapshot[] GetPins() => Stepped ? _shown?.Pins ?? Array.Empty<PinSnapshot>() : _board?.GetPins() ?? Array.Empty<PinSnapshot>();
    public List<ComponentSnapshot> GetComponents() => Stepped ? _shown?.Comps ?? new List<ComponentSnapshot>() : _board?.GetComponents() ?? new List<ComponentSnapshot>();
    public ComponentSnapshot? GetComponent(string id) => GetComponents().FirstOrDefault(c => string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase));
    public RobotSnapshot? GetRobot()
    {
        if (!Stepped) return _board?.GetRobot();
        var r = _shown?.Robot;
        if (r == null || _board?.Robot == null) return r;
        var trail = _board.Robot.Trail;
        return new RobotSnapshot
        {
            X = r.X, Y = r.Y, AngleDeg = r.AngleDeg, Radius = r.Radius, LeftCommand = r.LeftCommand, RightCommand = r.RightCommand,
            LeftSpeed = r.LeftSpeed, RightSpeed = r.RightSpeed, Collisions = r.Collisions, ReachedGoal = r.ReachedGoal,
            GoalTimeMs = r.GoalTimeMs, SonarCm = r.SonarCm, LineLeft = r.LineLeft, LineRight = r.LineRight,
            LineLeftPos = r.LineLeftPos, LineRightPos = r.LineRightPos, Travelled = r.Travelled, LineRatio = r.LineRatio,
            Trail = trail.Take(Math.Min(_shown!.TrailCount, trail.Count)).ToList(),
        };
    }

    // ---------------- stepped mode ----------------
    /// <summary>Virtual time between recorded frames.</summary>
    public const double SnapEveryUs = 10_000;
    /// <summary>Wall-clock limit of one setup() or loop() call in stepped mode.</summary>
    public const double MaxCallMs = 3000;
    const int MaxFrames = 30_000;

    sealed record Frame(double Us, PinSnapshot[] Pins, List<ComponentSnapshot> Comps, RobotSnapshot? Robot, int TrailCount, string Serial, int Line);
    readonly Queue<Frame> _frames = new();
    Frame? _shown;
    double _shownUs, _lastSnapUs;
    bool _setupDone, _ended;
    string? _endError, _gateError;
    string _serial = "";
    int _serialLen = -1;
    readonly Stopwatch _callClock = new();

    void Record()
    {
        var b = _board!;
        if (b.SerialOut.Length != _serialLen) { _serialLen = b.SerialOut.Length; _serial = b.SerialOut.ToString(); }
        _frames.Enqueue(new Frame(b.TimeUs, b.GetPins(), b.GetComponents(), b.GetRobot(false), b.Robot?.Trail.Count ?? 0, _serial, _ip?.Line ?? 0));
        _lastSnapUs = b.TimeUs;
    }

    void SteppedGate()
    {
        if (_stop) throw new CHalt("parado");
        if (_board!.TimeUs - _lastSnapUs >= SnapEveryUs) Record();
        if (_callClock.Elapsed.TotalMilliseconds > MaxCallMs || _frames.Count > MaxFrames)
        {
            _gateError = _setupDone && _ip!.Line > 0
                ? L.F("Na versão web, o simulador ao vivo precisa que setup() e loop() terminem de vez em quando. O programa ficou preso perto da linha {0} (um while sem fim?). Deixe o loop() repetir sozinho.", _ip.Line)
                : L.T("Na versão web, o simulador ao vivo precisa que setup() e loop() terminem de vez em quando (um while sem fim?). Deixe o loop() repetir sozinho.");
            throw new CHalt("web");
        }
    }

    void SteppedTick(double realMs, double budgetMs)
    {
        var b = _board!;
        _shownUs += realMs * 1000 * Math.Max(0, SpeedFactor);
        var wall = Stopwatch.StartNew();
        while (!_ended && b.TimeUs <= _shownUs && wall.Elapsed.TotalMilliseconds < Math.Max(1, budgetMs)) RunUnit();
        if (!_ended && b.TimeUs < _shownUs) _shownUs = b.TimeUs; // a heavy sketch runs slower than real time
        while (_frames.Count > 0 && _frames.Peek().Us <= _shownUs) _shown = _frames.Dequeue();
        if (_ended && _frames.Count == 0)
        {
            Error = _endError;
            IsRunning = false;
            HasFinished = true;
        }
    }

    void RunUnit()
    {
        var ip = _ip!;
        var b = _board!;
        _callClock.Restart();
        _gateError = null;
        try
        {
            if (!_setupDone) { _setupDone = true; ip.Call("setup"); }
            else { ip.Call("loop"); b.Advance(b.LoopOverheadUs); }
            return;
        }
        catch (CHalt) { _endError = _gateError; if (_gateError != null) { _frames.Clear(); _shownUs = b.TimeUs; } } // stuck: show the message now, not after replaying it
        catch (CExit) { _endError = null; }
        catch (CError e) { _endError = e.Friendly; }
        catch (InsufficientExecutionStackException) { _endError = L.T("Erro de execução: recursão profunda demais."); }
        catch (Exception e) { _endError = L.F("Erro interno do simulador perto da linha {0}: {1}", ip.Line, e.Message); }
        _ended = true;
        Record();
    }

    // ---------------- live input ----------------
    public bool PressButton(string id, bool pressed) => _board?.SetButton(id, pressed) ?? false;
    /// <summary>Sets a potentiometer or LDR reading (0–1023).</summary>
    public bool SetAnalog(string id, int value) => _board?.SetAnalog(id, value) ?? false;
    /// <summary>Sets what an ultrasonic sensor measures (cm).</summary>
    public bool SetDistance(string id, double cm) => _board?.SetDistance(id, cm) ?? false;
    /// <summary>Puts a box on the robot's line, <paramref name="alongCm"/> cm from its start.</summary>
    public bool PlaceObstacle(double alongCm) => _board?.PlaceObstacle(alongCm) ?? false;
    public void ClearObstacles() => _board?.ClearObstacles();
    /// <summary>Text typed in the Serial Monitor (read with Serial.read()/available()).</summary>
    public void SendSerial(string text) => _board?.SendSerial(text);
}
