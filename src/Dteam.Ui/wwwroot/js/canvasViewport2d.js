const instances = new WeakMap();
const clamp = (v, lo, hi) => Math.min(hi, Math.max(lo, v));

function schedule(ctx) {
    if (ctx.raf) return;
    ctx.raf = requestAnimationFrame(() => {
        ctx.raf = 0;
        const { x, y, w, h } = ctx.vb;
        ctx.svg.setAttribute("viewBox", `${x.toFixed(2)} ${y.toFixed(2)} ${w.toFixed(2)} ${h.toFixed(2)}`);
        ctx.pending.forEach((status, id) => {
            const safe = CSS.escape(id);
            const el = ctx.svg.querySelector(`[data-tag="${safe}"],[data-equip-id="${safe}"],#${safe}`);
            if (el) el.setAttribute("data-status", status);
        });
        ctx.pending.clear();
    });
}

function clampCenter(vb, base) {
    vb.x = clamp(vb.x + vb.w / 2, base.x, base.x + base.w) - vb.w / 2;
    vb.y = clamp(vb.y + vb.h / 2, base.y, base.y + base.h) - vb.h / 2;
}

export function attach(host, dotNetRef, opts = {}) {
    detach(host);
    const svg = host?.querySelector("svg");
    if (!svg) return;
    const raw = (svg.getAttribute("viewBox") || "0 0 1000 600").trim().split(/[\s,]+/).map(Number);
    const base = raw.length === 4 && raw.every(Number.isFinite) ? { x: raw[0], y: raw[1], w: raw[2], h: raw[3] } : { x: 0, y: 0, w: 1000, h: 600 };
    const ctx = { svg, base, vb: { ...base }, minZ: opts.minZoom ?? 0.65, maxZ: opts.maxZoom ?? 15, raf: 0, drag: null, pending: new Map() };
    const ac = new AbortController();
    const sig = { signal: ac.signal };
    svg.addEventListener("pointerdown", (e) => {
        if (e.button !== 0) return;
        ctx.drag = { id: e.pointerId, sx: e.clientX, sy: e.clientY, x: ctx.vb.x, y: ctx.vb.y, moved: false };
    }, sig);
    svg.addEventListener("pointermove", (e) => {
        if (!ctx.drag || e.pointerId !== ctx.drag.id) return;
        const dx = e.clientX - ctx.drag.sx, dy = e.clientY - ctx.drag.sy, r = svg.getBoundingClientRect();
        if (!ctx.drag.moved && Math.hypot(dx, dy) > 4) {
            ctx.drag.moved = true;
            svg.setPointerCapture(e.pointerId);
        }
        if (!r.width || !r.height) return;
        ctx.vb.x = ctx.drag.x - (dx * ctx.vb.w) / r.width;
        ctx.vb.y = ctx.drag.y - (dy * ctx.vb.h) / r.height;
        clampCenter(ctx.vb, ctx.base);
        schedule(ctx);
    }, sig);
    const endDrag = (e) => {
        if (!ctx.drag || e.pointerId !== ctx.drag.id) return;
        const click = !ctx.drag.moved;
        if (svg.hasPointerCapture?.(e.pointerId)) svg.releasePointerCapture(e.pointerId);
        ctx.drag = null;
        if (!click || !dotNetRef) return;
        const el = e.target?.closest?.(".dt-interactive[data-tag]");
        dotNetRef.invokeMethodAsync(el ? "NotifyEquipmentSelected" : "NotifyEmptyCanvasClicked", ...(el ? [el.getAttribute("data-tag")] : []));
    };
    svg.addEventListener("pointerup", endDrag, sig);
    svg.addEventListener("pointercancel", endDrag, sig);
    svg.addEventListener("wheel", (e) => {
        e.preventDefault();
        const r = svg.getBoundingClientRect();
        if (!r.width || !r.height) return;
        const nw = clamp(ctx.vb.w * (e.deltaY < 0 ? 0.88 : 1.14), ctx.base.w / ctx.maxZ, ctx.base.w / ctx.minZ);
        const nh = (nw * ctx.base.h) / ctx.base.w;
        ctx.vb.x += (ctx.vb.w - nw) * ((e.clientX - r.left) / r.width);
        ctx.vb.y += (ctx.vb.h - nh) * ((e.clientY - r.top) / r.height);
        ctx.vb.w = nw; ctx.vb.h = nh;
        clampCenter(ctx.vb, ctx.base);
        schedule(ctx);
    }, { passive: false, signal: ac.signal });
    ctx.dispose = () => { cancelAnimationFrame(ctx.raf); ac.abort(); };
    instances.set(host, ctx);
}

export function resetView(host) { const ctx = instances.get(host); if (ctx) { ctx.vb = { ...ctx.base }; schedule(ctx); } }
export function applyAssetStates(host, updates) { const ctx = instances.get(host); if (ctx && updates) { for (const [id, s] of Object.entries(updates)) ctx.pending.set(id, s); schedule(ctx); } }
export function detach(host) { const ctx = instances.get(host); if (ctx) { ctx.dispose(); instances.delete(host); } }
