// Canvas side of the lab renderer (Web/Components/WpfView.cs): replays the drawing commands that the browser's WPF
// stand-in recorded (Web/Core/Wpf/Media.cs, DrawingContext), reports canvas box sizes back to .NET, and measures text.
window.ecWpf = (() => {
    const paints = new Map(), pens = new Map(), paths = new Map(), images = new Map();
    let measureCtx = null, observer = null, owner = null;

    function measure(text, font) {
        measureCtx ??= document.createElement('canvas').getContext('2d');
        measureCtx.font = font;
        return measureCtx.measureText(text).width;
    }

    // ---- sizes: every .wpf-canvas box reports its CSS size (and again when it changes)
    function observe(dotnet) {
        owner = dotnet;
        observer ??= new ResizeObserver(entries => {
            for (const e of entries) {
                const el = e.target, r = el.getBoundingClientRect();
                const w = el.clientWidth, h = el.clientHeight;
                if (el._w === w && el._h === h) continue;
                el._w = w; el._h = h;
                owner?.invokeMethod('Resized', +el.dataset.uid, w, h);
            }
        });
        for (const el of document.querySelectorAll('.wpf-canvas')) {
            if (el._observed) continue;
            el._observed = true;
            observer.observe(el);
            // keep receiving moves while a button is held (dragging a slider knob outside the box)
            el.addEventListener('pointerdown', e => { try { el.setPointerCapture(e.pointerId); } catch { } });
        }
    }

    // ---- paints: "rgba(...)" or gradients "L;mode;x1;y1;x2;y2;stops" / "R;mode;cx;cy;rx;ry;ox;oy;stops"
    function paint(ctx, spec, box) {
        if (spec[0] !== 'L' && spec[0] !== 'R') return spec;
        const p = spec.split(';');
        const rel = p[1] === 'r';
        const X = v => rel ? box[0] + v * box[2] : v, Y = v => rel ? box[1] + v * box[3] : v;
        let g;
        if (p[0] === 'L') g = ctx.createLinearGradient(X(+p[2]), Y(+p[3]), X(+p[4]), Y(+p[5]));
        else {
            const cx = X(+p[2]), cy = Y(+p[3]), r = rel ? Math.max(+p[4] * box[2], +p[5] * box[3]) : Math.max(+p[4], +p[5]);
            g = ctx.createRadialGradient(X(+p[6]), Y(+p[7]), 0, cx, cy, Math.max(r, 0.001));
        }
        const stops = p[p[0] === 'L' ? 6 : 8];
        if (stops) for (const s of stops.split('|')) { const i = s.indexOf(':'); g.addColorStop(Math.min(1, Math.max(0, +s.slice(0, i))), s.slice(i + 1)); }
        return g;
    }

    // pen: "width;cap;join;dashes;offset;paint"
    function pen(spec) {
        let p = pens.get(spec);
        if (!p) {
            const a = spec.split(';');
            p = { w: +a[0], cap: a[1], join: a[2], dash: a[3] ? a[3].split(',').map(Number) : [], off: +a[4], paint: a.slice(5).join(';') };
            pens.set(spec, p);
        }
        return p;
    }

    // geometry: "rule|d|m11,m12,m21,m22,dx,dy|d|…"
    function path(spec) {
        let p = paths.get(spec);
        if (!p) {
            const a = spec.split('|');
            const path2d = new Path2D();
            for (let i = 1; i + 1 < a.length; i += 2) {
                if (!a[i]) continue;
                const m = a[i + 1].split(',').map(Number);
                path2d.addPath(new Path2D(a[i]), new DOMMatrix(m));
            }
            p = { path: path2d, rule: a[0] };
            if (paths.size > 4000) paths.clear();
            paths.set(spec, p);
        }
        return p;
    }

    function fillStroke(ctx, S, fill, stroke, box, shape) {
        if (fill >= 0) { ctx.fillStyle = paint(ctx, S[fill], box); shape(true); }
        if (stroke >= 0) {
            const p = pen(S[stroke]);
            ctx.lineWidth = p.w; ctx.lineCap = p.cap; ctx.lineJoin = p.join;
            ctx.setLineDash(p.dash); ctx.lineDashOffset = p.off;
            ctx.strokeStyle = paint(ctx, p.paint, box);
            shape(false);
        }
    }

    function image(id, w, h, b64) {
        const bytes = Uint8ClampedArray.from(atob(b64), c => c.charCodeAt(0));
        const c = document.createElement('canvas');
        c.width = w; c.height = h;
        c.getContext('2d').putImageData(new ImageData(bytes, w, h), 0, 0);
        images.set(id, c);
    }

    // ---- replay (op codes as in DrawingContext)
    function draw(uid, w, h, N, S) {
        const box = document.querySelector(`.wpf-canvas[data-uid="${uid}"]`);
        const canvas = box?.querySelector('canvas');
        if (!canvas) return;
        const dpr = window.devicePixelRatio || 1;
        const cw = box.clientWidth || w, ch = box.clientHeight || h;
        const pw = Math.max(1, Math.round(cw * dpr)), ph = Math.max(1, Math.round(ch * dpr));
        if (canvas.width !== pw || canvas.height !== ph) { canvas.width = pw; canvas.height = ph; }
        const ctx = canvas.getContext('2d');
        ctx.setTransform(1, 0, 0, 1, 0, 0);
        ctx.clearRect(0, 0, pw, ph);
        ctx.setTransform(pw / w, 0, 0, ph / h, 0, 0); // logical units → device pixels
        ctx.textBaseline = 'top';
        let i = 0;
        const stack = [];
        while (i < N.length) {
            const op = N[i++];
            switch (op) {
                case 1: { // rect x y w h rx ry fill stroke
                    const x = N[i], y = N[i + 1], rw = N[i + 2], rh = N[i + 3], rx = N[i + 4], ry = N[i + 5], f = N[i + 6], s = N[i + 7];
                    i += 8;
                    fillStroke(ctx, S, f, s, [x, y, rw, rh], fill => {
                        ctx.beginPath();
                        if (rx > 0 || ry > 0) ctx.roundRect(x, y, rw, rh, Math.min(rx, ry, rw / 2, rh / 2)); else ctx.rect(x, y, rw, rh);
                        fill ? ctx.fill() : ctx.stroke();
                    });
                    break;
                }
                case 2: { // ellipse cx cy rx ry fill stroke
                    const cx = N[i], cy = N[i + 1], rx = N[i + 2], ry = N[i + 3], f = N[i + 4], s = N[i + 5];
                    i += 6;
                    fillStroke(ctx, S, f, s, [cx - rx, cy - ry, 2 * rx, 2 * ry], fill => {
                        ctx.beginPath();
                        ctx.ellipse(cx, cy, rx, ry, 0, 0, Math.PI * 2);
                        fill ? ctx.fill() : ctx.stroke();
                    });
                    break;
                }
                case 3: { // line x1 y1 x2 y2 stroke
                    const x1 = N[i], y1 = N[i + 1], x2 = N[i + 2], y2 = N[i + 3], s = N[i + 4];
                    i += 5;
                    fillStroke(ctx, S, -1, s, [Math.min(x1, x2), Math.min(y1, y2), Math.abs(x2 - x1), Math.abs(y2 - y1)], () => {
                        ctx.beginPath(); ctx.moveTo(x1, y1); ctx.lineTo(x2, y2); ctx.stroke();
                    });
                    break;
                }
                case 4: { // path geom bx by bw bh fill stroke
                    const g = path(S[N[i]]), b = [N[i + 1], N[i + 2], N[i + 3], N[i + 4]], f = N[i + 5], s = N[i + 6];
                    i += 7;
                    fillStroke(ctx, S, f, s, b, fill => fill ? ctx.fill(g.path, g.rule) : ctx.stroke(g.path));
                    break;
                }
                case 5: { // text x y size text font fill
                    const x = N[i], y = N[i + 1], text = S[N[i + 3]], font = S[N[i + 4]], f = N[i + 5];
                    i += 6;
                    ctx.font = font;
                    ctx.fillStyle = f >= 0 ? paint(ctx, S[f], [x, y, 100, 20]) : '#000';
                    ctx.fillText(text, x, y + N[i - 4] * 0.12);
                    break;
                }
                case 6: { // image id x y w h
                    const img = images.get(N[i]);
                    if (img) { ctx.imageSmoothingEnabled = true; ctx.drawImage(img, N[i + 1], N[i + 2], N[i + 3], N[i + 4]); }
                    i += 5;
                    break;
                }
                case 7: // transform
                    ctx.save(); stack.push(1);
                    ctx.transform(N[i], N[i + 1], N[i + 2], N[i + 3], N[i + 4], N[i + 5]);
                    i += 6;
                    break;
                case 8: { // clip geom
                    const g = path(S[N[i++]]);
                    ctx.save(); stack.push(1);
                    ctx.clip(g.path, g.rule);
                    break;
                }
                case 9: // opacity
                    ctx.save(); stack.push(1);
                    ctx.globalAlpha *= N[i++];
                    break;
                case 10: // pop
                    if (stack.length) { stack.pop(); ctx.restore(); }
                    break;
                default:
                    console.warn('wpf.js: unknown op', op);
                    return;
            }
        }
        while (stack.length) { stack.pop(); ctx.restore(); }
    }

    return { measure, observe, draw, image };
})();
