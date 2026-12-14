// Page side of the Python runner: one worker (python-worker.js), replaced after a timeout.
// The time limit starts when the worker begins running the code, so downloading Python never counts against it.
(() => {
  let worker = null, ready = false, next = 1;
  const waiting = new Map();

  function start() {
    worker = new Worker("js/python-worker.js", { type: "module" });
    ready = false;
    worker.onmessage = ({ data }) => {
      if (data.kind === "ready" || data.kind === "started") ready = true;
      const w = waiting.get(data.id);
      if (!w) return;
      if (data.kind === "started") { w.started(); return; }
      waiting.delete(data.id);
      w.done(data);
    };
    worker.onerror = e => {
      for (const [, w] of waiting) w.done({ kind: "loadError", message: e.message || "worker error" });
      waiting.clear();
      kill(); // a worker that failed to start never answers again: the next run starts a fresh one
    };
  }

  function kill() {
    worker?.terminate();
    worker = null;
    ready = false;
  }

  window.ecPython = {
    /** True once Python has been downloaded and started (later runs are instant). */
    isReady: () => ready,
    /** Starts downloading Python in the background (a lesson in Python was opened). */
    preload() {
      if (!worker) start();
      const id = next++;
      return new Promise(resolve => {
        waiting.set(id, { started() { }, done: d => resolve(d.kind === "ready") });
        worker.postMessage({ type: "preload", id });
      });
    },
    /** Runs `code` with `stdin`; resolves to the harness result, or {kind:"timeout"} after `timeoutMs` of running. */
    run(code, stdin, timeoutMs) {
      if (!worker) start();
      const id = next++;
      return new Promise(resolve => {
        let timer = 0;
        waiting.set(id, {
          started() {
            timer = setTimeout(() => {
              waiting.delete(id);
              kill();          // the only way to stop a running Python program
              resolve({ kind: "timeout", stdout: "" });
            }, timeoutMs);
          },
          done(d) { clearTimeout(timer); resolve(d); },
        });
        worker.postMessage({ type: "run", id, code, stdin });
      });
    },
  };
})();
