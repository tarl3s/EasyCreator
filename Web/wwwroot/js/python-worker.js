// Runs student Python in a Web Worker with Pyodide (CPython compiled to WebAssembly, loaded from the jsDelivr CDN).
// The page (python.js) terminates this worker on a timeout, so an endless loop never freezes the site.
// A module worker: Pyodide 314+ no longer runs in classic workers.
import { loadPyodide } from "https://cdn.jsdelivr.net/pyodide/v314.0.8/full/pyodide.mjs";
const PYODIDE = "https://cdn.jsdelivr.net/pyodide/v314.0.8/full/";

// The harness runs the student's code as main.py with its own stdin/stdout, then reports in plain values.
const HARNESS = `
import sys, io, builtins, traceback

class _Limit(Exception):
    pass

class _Out(io.TextIOBase):
    def __init__(self, limit):
        self.parts, self.size, self.limit = [], 0, limit
    def writable(self):
        return True
    def write(self, s):
        s = str(s)
        self.size += len(s)
        if self.size > self.limit:
            raise _Limit()
        self.parts.append(s)
        return len(s)
    def text(self):
        return ''.join(self.parts)

def _ec_run(code, stdin):
    out, err = _Out(200_000), _Out(20_000)
    lines = stdin.split('\\n')
    if lines and lines[-1] == '':
        lines.pop()
    feed = iter(lines)
    def _input(prompt=''):
        if prompt:
            out.write(str(prompt))
        try:
            return next(feed)
        except StopIteration:
            raise EOFError('EOF when reading a line')
    class _In(io.TextIOBase):
        def readable(self):
            return True
        def readline(self, size=-1):
            try:
                return next(feed) + '\\n'
            except StopIteration:
                return ''
        def read(self, size=-1):
            return ''.join(l + '\\n' for l in feed)
    old = sys.stdout, sys.stderr, sys.stdin, builtins.input
    sys.stdout, sys.stderr, sys.stdin, builtins.input = out, err, _In(), _input
    sys.setrecursionlimit(1000)
    result = {'kind': 'ok'}
    try:
        compiled = compile(code, 'main.py', 'exec')
        exec(compiled, {'__name__': '__main__', '__file__': 'main.py'})
    except SyntaxError as e:
        result = {'kind': 'syntax', 'indent': isinstance(e, IndentationError), 'line': e.lineno or 0,
                  'col': e.offset or 0, 'message': e.msg or str(e)}
    except _Limit:
        result = {'kind': 'output'}
    except SystemExit as e:
        c = e.code
        if c is None or c == 0:
            result = {'kind': 'ok'}
        elif isinstance(c, int):
            result = {'kind': 'exit', 'code': c}
        else:
            result = {'kind': 'exit', 'other': str(c)}
    except BaseException as e:
        line = 0
        for f in traceback.extract_tb(e.__traceback__):
            if f.filename == 'main.py':
                line = f.lineno or 0
        result = {'kind': 'runtime', 'type': type(e).__name__, 'message': str(e), 'line': line}
    finally:
        sys.stdout, sys.stderr, sys.stdin, builtins.input = old
    result['stdout'] = out.text()
    result['stderr'] = err.text()
    return result
`;

let ready = (async () => {
  const py = await loadPyodide({ indexURL: PYODIDE });
  py.runPython(HARNESS);
  return py;
})();

self.onmessage = async ({ data }) => {
  if (data.type === "preload") {
    try { await ready; self.postMessage({ id: data.id, kind: "ready" }); }
    catch (e) { self.postMessage({ id: data.id, kind: "loadError", message: String(e) }); }
    return;
  }
  let py;
  try { py = await ready; }
  catch (e) { self.postMessage({ id: data.id, kind: "loadError", message: String(e) }); return; }
  self.postMessage({ id: data.id, kind: "started" });
  try {
    const run = py.globals.get("_ec_run");
    const r = run(data.code, data.stdin);
    const plain = r.toJs({ dict_converter: Object.fromEntries });
    r.destroy(); run.destroy();
    self.postMessage({ id: data.id, ...plain });
  } catch (e) {
    self.postMessage({ id: data.id, kind: "internal", message: String(e) });
  }
};
