// Bake compact, tintable paths instead of one full pixel atlas per body type.
const fs=require('node:fs');
const assert=require('node:assert/strict');
require('../../Resources/cat.js');
const Recorder=require('./paths.cjs');
const tau = 2*Math.PI;

// Marching-squares contour filler on a scalar field (val > 0 inside, <= 0 outside).
// Forces a negative border so every contour loop closes cleanly without chord artifacts.
function fillField(g, nx, ny, evalCell, color) {
    const stride = nx + 1, count = stride * (ny + 1);
    const vals = new Float32Array(count), xs = new Float32Array(count), ys = new Float32Array(count);
    let any = false;
    for (let iy = 0; iy <= ny; iy++) {
        for (let ix = 0; ix <= nx; ix++) {
            const idx = iy * stride + ix;
            const res = evalCell(ix / nx, iy / ny);
            const border = ix === 0 || ix === nx || iy === 0 || iy === ny;
            const v = border ? Math.min(res.v, -0.02) : res.v;
            vals[idx] = v; xs[idx] = res.x; ys[idx] = res.y;
            if (v > 0) any = true;
        }
    }
    if (!any) return;
    const next = new Int32Array(count * 2).fill(-1);
    for (let iy = 0; iy < ny; iy++) {
        for (let ix = 0; ix < nx; ix++) {
            const h = iy * stride + ix;
            const m = (vals[h] > 0 ? 1 : 0) | (vals[h + 1] > 0 ? 2 : 0) |
                      (vals[h + stride + 1] > 0 ? 4 : 0) | (vals[h + stride] > 0 ? 8 : 0);
            if (m === 0 || m === 15) continue;
            const b0 = h * 2, b1 = (h + 1) * 2 + 1, b2 = (h + stride) * 2, b3 = h * 2 + 1;
            switch (m) {
                case 1: next[b3] = b0; break;
                case 2: next[b0] = b1; break;
                case 3: next[b3] = b1; break;
                case 4: next[b1] = b2; break;
                case 6: next[b0] = b2; break;
                case 7: next[b3] = b2; break;
                case 8: next[b2] = b3; break;
                case 9: next[b2] = b0; break;
                case 11: next[b2] = b1; break;
                case 12: next[b1] = b3; break;
                case 13: next[b1] = b0; break;
                case 14: next[b0] = b3; break;
                case 5: next[b3] = b0; next[b1] = b2; break;
                case 10: next[b0] = b1; next[b2] = b3; break;
            }
        }
    }
    g.fillStyle = color;
    g.beginPath();
    let drew = false;
    for (let start = 0; start < count * 2; start++) {
        if (next[start] < 0) continue;
        const pts = [];
        let cur = start;
        while (cur >= 0 && next[cur] >= 0) {
            const h = cur >> 1, vert = cur & 1;
            const h2 = vert ? h + stride : h + 1;
            const v0 = vals[h], v1 = vals[h2];
            const t = Math.max(0, Math.min(1, v0 / ((v0 - v1) || 1e-6)));
            pts.push([xs[h] + (xs[h2] - xs[h]) * t, ys[h] + (ys[h2] - ys[h]) * t]);
            const n = next[cur];
            next[cur] = -1;
            cur = n;
        }
        if (pts.length >= 3) {
            drew = true;
            const len = pts.length;
            g.moveTo((pts[len - 1][0] + pts[0][0]) / 2, (pts[len - 1][1] + pts[0][1]) / 2);
            for (let i = 0; i < len; i++) {
                const a = pts[i], b = pts[(i + 1) % len];
                g.quadraticCurveTo(a[0], a[1], (a[0] + b[0]) / 2, (a[1] + b[1]) / 2);
            }
            g.closePath();
        }
    }
    if (drew) g.fill();
}

function drawStripes(g, s, pose, h, body, color, hi, bob, fluffy) {
    const up = h.up(s);
    const stretch = h.clamp(Math.pow(28 / Math.max(s._.sl, 8), 0.25), 0.93, 1.13);
    const rP = h.mix(body.pelvis[0], body.pelvis[1], up) * stretch;
    const rM = h.mix(body.mid[0], body.mid[1], up) * stretch;
    const rC = h.mix(body.chest[0], body.chest[1], up) * stretch;

    const ring = (center, tangent, normalRef, radius, span) => {
        const v = h.nrm(h.add(normalRef, tangent, -h.dot(normalRef, tangent)), h.V(0, 1, 0));
        const b = h.cross(tangent, v);
        return u => {
            const ang = u * span;
            const n = h.add(h.V(v.x * Math.cos(ang), v.y * Math.cos(ang), v.z * Math.cos(ang)), b, Math.sin(ang));
            return { p: h.add(center, n, radius), n, t: tangent };
        };
    };
    const bezTan = (a, b, c, t) =>
        h.nrm(h.sub(h.bez(a, b, c, Math.min(1, t + 0.05)), h.bez(a, b, c, Math.max(0, t - 0.05))), h.V(0, 0, 1));

    g.fillStyle = color;
    g.beginPath();
    const segs = hi ? 28 : 16;
    for (const [t, span, width] of [[-0.02, 1.5, 1.9], [0.24, 1.95, 2.1], [0.49, 1.5, 2.1], [0.74, 1.95, 2.1], [0.98, 1.45, 1.9]]) {
        const c = h.spine(s, t);
        const r = (1 - t) * (1 - t) * rP + 2 * t * (1 - t) * rM + t * t * rC;
        h.band(g, ring(c, bezTan(s.pelvis, s._.mid, s.chest, h.clamp(t, 0, 1)), h.back(s), r, span), width, segs, 4);
    }

    for (const name of ['legFL', 'legFR', 'legBL', 'legBR']) {
        const leg = s[name];
        const a = h.lerpV(leg.hip, leg._front ? s.chest : s.pelvis, 0.22);
        const d = h.dir(s, h.V(leg._side, 0, 0.35));
        const ctrl = h.V(
            leg.knee.x * 1.7 - (leg.hip.x + leg.paw.x) * 0.35,
            leg.knee.y * 1.7 - (leg.hip.y + leg.paw.y) * 0.35,
            leg.knee.z * 1.7 - (leg.hip.z + leg.paw.z) * 0.35
        );
        const r0 = leg._front ? body.front[0] : h.mix(body.back[0][0], body.back[0][1], up);
        const r1 = leg._front ? body.front[1] : h.mix(body.back[1][0], body.back[1][1], up);
        for (const u of [0.56, 0.86]) {
            const r = (1 - u) * (1 - u) * r0 + 2 * u * (1 - u) * r1 + u * u * body.paw;
            h.band(g, ring(h.bez(a, ctrl, leg.paw, u), bezTan(a, ctrl, leg.paw, u), d, r, 1.35), 1.35, 10, 2.5);
        }
    }

    const tail = s.tail, tailN = h.DIM.tailN;
    const tailStops = bob ? [3.2, 6.5, 9.4] : [2.5, 4.7, 6.9, 9.1];
    const tailW = bob ? 1.05 : 1.25;
    for (const u of tailStops) {
        const idx = Math.floor(u);
        const c = h.lerpV(tail[idx], tail[idx + 1], u - idx);
        const t = h.nrm(h.sub(tail[idx + 1], tail[idx]), h.V(0, 1, 0));
        h.band(g, ring(c, t, h.V(0, h.SE, h.CE), s._.tr(u), 1.75), tailW, 10, 2, 0);
    }
    g.fill();

    const tip = h.project(tail[tailN]);
    if (h.depthAt(tip.x, tip.y, 1 << h.TAIL) < tip.depth + 1) {
        g.beginPath();
        for (const u of [10.9, 11.4, 12]) {
            const k = Math.min(tailN - 1, Math.floor(u));
            const p = h.project(h.lerpV(tail[k], tail[k + 1], u - k));
            g.moveTo(p.x + 3.2, p.y);
            g.arc(p.x, p.y, s._.tr(u) + 0.9, 0, tau);
        }
        g.fill();
    }

    const sk = h.DIM.skull, axes = s.headAxes;
    const hx = h.nrm(axes.x), hy = h.nrm(axes.y), hz = h.nrm(axes.z);
    const skullPt = (lat, lon) => {
        const x = sk[0] * Math.sin(lat);
        const y = sk[1] * Math.cos(lat) * Math.sin(lon);
        const z = sk[2] * Math.cos(lat) * Math.cos(lon);
        const nx = x / (sk[0] * sk[0]), ny = y / (sk[1] * sk[1]), nz = z / (sk[2] * sk[2]);
        return {
            p: h.hp(s, x, y, z),
            n: h.nrm(h.add(h.add(h.V(hx.x * nx, hx.y * nx, hx.z * nx), hy, ny), hz, nz))
        };
    };
    const headStripe = (a0, b0, a1, b1, w, seg, tol) => h.band(g, u => {
        const t = (u + 1) / 2;
        const p0 = skullPt(h.mix(a0, a1, t), h.mix(b0, b1, t));
        const p1 = skullPt(h.mix(a0, a1, t + 0.03), h.mix(b0, b1, t + 0.03));
        return { p: p0.p, n: p0.n, t: h.nrm(h.cross(h.sub(p1.p, p0.p), p0.n)) };
    }, w, seg, tol);

    g.beginPath();
    const cheekTol = fluffy ? 2.4 : 1.2;
    for (const side of [1, -1]) {
        headStripe(side * 0.98, 0.02, side * 1.5, -0.25, 1.25, 8, cheekTol);
        headStripe(side * 0.94, -0.42, side * 1.42, -0.95, 1.2, 8, cheekTol);
        headStripe(side * 0.36, 1.85, side * 0.42, 2.75, 1.5, 10, 1.2);
    }
    headStripe(0, 1.75, 0, 2.95, 1.7, 12, 1.2);
    g.fill();

    const foreFade = 1 - h.clamp(pose.spinner.alpha || 0, 0, 1);
    if (foreFade > 0.01) {
        const prevAlpha = g.globalAlpha;
        g.globalAlpha = prevAlpha * foreFade;
        g.beginPath();
        headStripe(0, 0.62, 0, 1.6, 1.7, 12, 1.2);
        for (const side of [1, -1]) headStripe(side * 0.27, 0.68, side * 0.3, 1.5, 1.5, 12, 1.2);
        g.fill();
        g.globalAlpha = prevAlpha;
    }
}

function drawBib(g, s, h, body, color) {
    const cam = h.V(0, h.SE, h.CE);
    const axX = h.nrm(h.dir(s, h.V(1, 0, 0)));
    const axY = h.nrm(h.dir(s, h.V(0, 1, 0)));
    const axZ = h.nrm(h.dir(s, h.V(0, 0, 1)));
    if (h.dot(axZ, cam) < -0.58) return;

    const stretch = h.clamp(Math.pow(28 / Math.max(s._.sl, 8), 0.25), 0.93, 1.13);
    const chestR = h.mix(body.chest[0], body.chest[1], h.up(s)) * stretch;
    const azMin = -0.85, azMax = 0.85, elMin = -1.05, elMax = 0.55;

    fillField(g, 16, 16, (u, v) => {
        const az = h.mix(azMin, azMax, u), el = h.mix(elMin, elMax, v);
        const nx = Math.sin(az) * Math.cos(el), ny = Math.sin(el), nz = Math.cos(az) * Math.cos(el);
        const N = h.nrm(h.V(
            axX.x * nx + axY.x * ny + axZ.x * nz,
            axX.y * nx + axY.y * ny + axZ.y * nz,
            axX.z * nx + axY.z * ny + axZ.z * nz
        ));
        const P = h.add(s.chest, s._.F.vec(h.V(nx * chestR, ny * chestR, nz * chestR)));
        const q = h.project(P);
        const halfW = 0.46 + 0.16 * h.smooth(el, -0.85, 0.2);
        const shapeVal = 1 - (az / halfW) ** 2 - ((el - -0.26) / 0.64) ** 2;
        const faceVal = (h.dot(N, cam) - 0.05) * 4;
        const occVal = (q.depth + 2.0 - h.depthAt(q.x, q.y, 0)) / 3.5;
        return { x: q.x, y: q.y, v: Math.min(shapeVal, faceVal, occVal) };
    }, color);
}

function drawPaws(g, s, h, body, paws) {
    const order = ['legFL', 'legFR', 'legBL', 'legBR']
        .map((name, i) => ({ name, i, leg: s[name], c: h.project(s[name].foot) }))
        .sort((a, b) => a.c.depth - b.c.depth);

    for (const { i, leg, c } of order) {
        const dir = leg.dir;
        const side = h.nrm(h.cross(h.V(0, 1, 0), dir), h.V(1, 0, 0));
        const upV = h.nrm(h.cross(dir, side), h.V(0, 1, 0));
        const axes = [
            [s._.F.vec(dir), body.foot[1] + 0.6],
            [s._.F.vec(side), body.foot[2] + 0.45],
            [s._.F.vec(upV), body.foot[0] * 0.96]
        ];
        const m = (a, b) => axes.reduce((sum, [vec, r]) => sum + vec[a] * vec[b] * r * r, 0);
        const mxx = m('x', 'x'), mxy = m('x', 'y'), mxz = m('x', 'z');
        const myy = m('y', 'y'), myz = m('y', 'z'), mzz = m('z', 'z');
        const B = h.SE, VA = h.CE;
        const cXX = mxx;
        const cXY = mxz * B - mxy * VA;
        const cYY = mzz * B * B - 2 * myz * B * VA + myy * VA * VA;
        const cXZ = mxz * VA + mxy * B;
        const cYZ = mzz * B * VA + myz * (B * B - VA * VA) - myy * B * VA;
        const cZZ = mzz * VA * VA + 2 * myz * B * VA + myy * B * B;

        const det = Math.max(cXX * cYY - cXY * cXY, 1e-6);
        const invXX = cYY / det, invXY = -cXY / det, invYY = cXX / det;
        const mX = invXX * cXZ + invXY * cYZ;
        const mY = invXY * cXZ + invYY * cYZ;
        const zVar = Math.max(0, cZZ - (mX * cXZ + mY * cYZ));
        const rx = Math.sqrt(Math.max(1, cXX)) * 1.12;
        const ry = Math.sqrt(Math.max(1, cYY)) * 1.12;
        const ignore = 1 << (1 + i);

        fillField(g, 12, 12, (u, v) => {
            const dx = (u * 2 - 1) * rx, dy = (v * 2 - 1) * ry;
            const x = c.x + dx, y = c.y + dy;
            const quad = invXX * dx * dx + 2 * invXY * dx * dy + invYY * dy * dy;
            const shapeVal = 1 - quad;
            const zFoot = c.depth + mX * dx + mY * dy + Math.sqrt(Math.max(0, 1 - quad) * zVar);
            const occVal = (zFoot + 1.3 - h.depthAt(x, y, ignore)) / 3.0;
            return { x, y, v: Math.min(shapeVal, occVal) };
        }, paws[i]);
    }
}

// Register all 16 silhouettes against the same upstream poses. Numbers
// represent tint slots, not literal RGB values.
for (let shape = 0; shape < 16; shape++) {
    const round = !!(shape & 1), fluffy = !!(shape & 2), shortEars = !!(shape & 4), bob = !!(shape & 8);
    const name = 'custom' + shape;
    const coats = {
        [name]: {
            ...CatRig.COATS.orange, fur: 0, stripe: null, tabby: 1, left: 2, bib: 3,
            paws: [4, 9, 10, 11], blaze: 5, right: 6, nose: 7, ear: 8,
            lid: '#482b22', rim: '#714431', pupil: '#2c201b'
        }
    };

    const body = round && fluffy ? {
        pelvis: [17.1, 22.0], mid: [17.3, 22.4], chest: [17.2, 19.6], neck: [13.4, 15.6],
        front: [8.6, 7.2], back: [[9.7, 13.1], [8.1, 10.5]], paw: 5.6, foot: [4.8, 7.3, 5.5]
    } : round ? {
        pelvis: [16.5, 21.2], mid: [16.7, 21.6], chest: [16.5, 18.8], neck: [12.6, 14.8],
        front: [8.0, 6.8], back: [[9.3, 12.8], [7.7, 10.1]], paw: 5.4, foot: [4.7, 7.2, 5.4]
    } : fluffy ? {
        pelvis: [15.5, 20.0], mid: [15.2, 20.0], chest: [15.5, 17.5], neck: [11.6, 13.6],
        front: [8.4, 7.0], back: [[9.4, 12.6], [7.8, 10.0]], paw: 5.3, foot: [4.6, 7.1, 5.3]
    } : {
        pelvis: [14.8, 19.0], mid: [14.4, 19.0], chest: [14.6, 16.4], neck: [10.6, 12.6],
        front: [7.4, 6.4], back: [[8.6, 12.0], [7.2, 9.5]], paw: 5.1, foot: [4.5, 7.0, 5.2]
    };

    const dim = {
        skull: round && fluffy ? [29.2, 21.8, 22.5] : round ? [28.2, 21.4, 22.2] : fluffy ? [27.5, 20.6, 21.8] : [26, 20, 21.5],
        tailLen: bob ? 25 : 52,
        tailR0: fluffy ? 7.0 : 4.5,
        tailR1: fluffy ? 4.8 : bob ? 3.3 : 1.7,
        ...(round ? (fluffy ? { upper: 11.2, fore: 11.2, thigh: 12.2, shin: 11.7 } : { upper: 11.1, fore: 11.1, thigh: 12.1, shin: 11.6 }) : {})
    };

    const poseHook = (round || fluffy) ? (p, h) => {
        const out = {};
        for (const k in p) out[k] = Object.assign({}, p[k]);
        const stand = h.smooth(p.pelvis.y, 17, 24) * (1 - h.smooth(Math.abs(p.root.roll || 0), 0.2, 0.6));
        if (stand > 0.001) {
            const lift = ((round ? 1.8 : 0) + (fluffy ? 0.5 : 0)) * stand;
            const spread = ((round ? 1.1 : 0) + (fluffy ? 0.3 : 0)) * stand;
            out.pelvis.y += lift; out.chest.y += lift; out.head.y += lift;
            out.legFL.x += spread; out.legBL.x += spread;
            out.legFR.x -= spread; out.legBR.x -= spread;
        }
        return out;
    } : undefined;

    CatRig.addAnimal(name, {
        coats,
        dim,
        body,
        ...(poseHook ? { pose: poseHook } : {}),
        ...(shortEars ? {
            ears(side, e, hi) {
                const count = hi ? 12 : 7;
                return Array.from({ length: count }, (_, j) => {
                    const t = j / (count - 1), w = 3 + 7 * Math.sin(t * 1.46);
                    return {
                        x: side * (17.5 - 2 * t), y: 32 - 17 * t, z: -2.5 + 2 * t, hw: w, hh: 2.5, th: w * 0.78,
                        a: -(e.pitch || 0) * (1 - t), b: -side * (e.splay || 0) * (1 - t)
                    };
                });
            }
        } : {}),
        ...(fluffy ? {
            skull() {
                return [-1, 1].map(side => [
                    { x: side * 19, y: -7, z: 1, r: [12, 10, 14] },
                    { x: side * 27, y: -5, z: 1, r: [7, 5, 8] },
                    { x: side * 31, y: -3, z: 1, r: [4, 2, 5] }
                ]);
            }
        } : {}),
        paint(g, s, pose, h, { hi, coat }) {
            drawStripes(g, s, pose, h, body, coat.tabby, hi, bob, fluffy);
            drawBib(g, s, h, body, coat.bib);
            drawPaws(g, s, h, body, coat.paws);
        },
        faceUnder(g, s, pose, h, { coat }) {
            // The rig asks for the eye paint once per visible iris, left first.
            const left = h.decal(s, h.DIM.eyeAz + pose.eyes.lookX * 0.09, h.DIM.eyeEl + pose.eyes.lookY * 0.09);
            let first = left(0, 0).f > 0.08;
            Object.defineProperty(coat, 'eye', {
                configurable: true,
                get() { const color = first ? coat.left : coat.right; first = false; return color; }
            });
            const face = h.decal(s, 0, -0.18);
            const circle = (x, y, w, rad) => Array.from({ length: 32 }, (_, i) => [x + w * Math.cos(i * tau / 32), y + rad * Math.sin(i * tau / 32)]);
            const sticker = (pts, color) => {
                const path = pts.map(([x, y]) => face(x, y)).filter(p => p.ok);
                if (path.length < 3) return;
                g.fillStyle = color;
                g.beginPath();
                path.forEach((p, i) => i ? g.lineTo(p.u, p.v) : g.moveTo(p.u, p.v));
                g.closePath();
                g.fill();
            };
            sticker(circle(-4, -5.8, 8, 7.2), coat.bib);
            sticker(circle(4, -5.8, 8, 7.2), coat.bib);
            // Narrow, slightly off-centre white bridge widening towards the nose.
            sticker([[-4, -3], [-3, 1], [-1.5, 5], [-1.2, 10], [0.6, 12], [1.4, 8], [1, 5], [2, 1], [4, -3]], coat.blaze);
            sticker([[-2.7, 0.4], [-2, 1.5], [2, 1.5], [2.7, 0.4], [0.5, -1.9], [-0.5, -1.9]], coat.nose);
            const earMask = (1 << h.EARL) | (1 << h.EARR) | (1 << h.SKULL);
            for (const side of [1, -1]) {
                const ear = side === 1 ? s.earL : s.earR;
                const front = h.project(s.headAxes.z).depth;
                if (front < 0.25) continue;
                const tip = h.project(ear.tip), base = h.project(ear.base);
                const mid = { x: (tip.x + base.x) / 2, y: (tip.y + base.y) / 2, depth: (tip.depth + base.depth) / 2 };
                if (h.depthAt(mid.x, mid.y, earMask) > mid.depth + 3) continue;
                const ex = base.x - tip.x, ey = base.y - tip.y, elen = Math.hypot(ex, ey) || 1;
                const px = -ey / elen, py = ex / elen;
                const width = 4 * front;
                g.fillStyle = coat.ear;
                g.beginPath();
                for (const [t, d] of [[0.27, 0], [0.78, -width], [0.82, width]]) {
                    const x = tip.x + ex * t + px * d, y = tip.y + ey * t + py * d;
                    d ? g.lineTo(x, y) : g.moveTo(x, y);
                }
                g.fill();
            }
        },
        face(g, s, pose, h) {
            if (pose.eyes.open < 0.68 || pose.eyes.happy > 0.4 || pose.eyes.dizzy > 0.4) return;
            for (const side of [1, -1]) {
                const eye = h.decal(s, side * h.DIM.eyeAz + pose.eyes.lookX * 0.09, h.DIM.eyeEl + pose.eyes.lookY * 0.09);
                const pts = Array.from({ length: 32 }, (_, i) => [-1.7 + 1.24 * Math.cos(i * tau / 32), 2 + 1.24 * Math.sin(i * tau / 32)])
                    .map(([x, y]) => eye(x, y)).filter(p => p.ok);
                if (pts.length < 3) continue;
                g.fillStyle = '#fffdf6';
                g.beginPath();
                pts.forEach((p, i) => i ? g.lineTo(p.u, p.v) : g.moveTo(p.u, p.v));
                g.closePath();
                g.fill();
            }
        }
    });
}

function dress(g, s, shape) {
    const a = CatRig.project(s.head), b = CatRig.project(s.chest);
    const dx = b.x - a.x, dy = b.y - a.y, len = Math.hypot(dx, dy);
    if (len < 8) return;
    const front = CatRig.project(s.headAxes.z);
    const distance = shape & 1 ? 18.5 : 17;
    const collarScale = 1 + (shape & 1 ? 0.17 : 0) + (shape & 2 ? 0.09 : 0);
    g.save();
    g.scale(2, 2);
    g.translate(a.x + dx * distance / len, a.y + dy * distance / len);
    g.rotate(Math.atan2(-dx, dy));
    g.clipped = true;
    g.globalAlpha = Math.min(1, (len - 8) / 4);
    g.lineWidth = 3.4; g.strokeStyle = 12; g.beginPath();
    g.moveTo(-12 * collarScale, -2); g.quadraticCurveTo(0, 4, 12 * collarScale, -2); g.stroke();
    if (front.depth > 0.08) {
        g.globalAlpha *= Math.min(1, (front.depth - 0.08) * 4);
        g.fillStyle = 13; g.beginPath(); g.arc(front.x * 9, 4, 3.65, 0, tau); g.fill();
        g.fillStyle = 14; g.beginPath(); g.arc(front.x * 9 - 1, 3, 1, 0, tau); g.fill();
    }
    g.restore();
}

function draw(pose, shape) {
    const coat = shape < 16 ? 'custom' + shape : shape === 16 ? 'black' : 'orange';
    const g = new Recorder();
    const s = CatRig.draw(g, pose, { coat, scale: 2, shadow: false });
    if (shape < 16) dress(g, s, shape);
    g.shadow(s, pose);
    return g.encode();
}

function ints(...values) {
    const result = Buffer.alloc(values.length * 4);
    values.forEach((v, i) => result.writeInt32LE(v, i * 4));
    return result;
}

const clips = [];
exports.begin = (name, dirs, count) => clips.push({ name, dirs, count, poses: [] });
exports.capture = pose => clips.at(-1).poses.push(pose);
exports.save = filename => {
    const fd = fs.openSync(filename, 'w');
    try {
        fs.writeFileSync(fd, ints(4, 2, clips.length));
        for (const { name, dirs, count, poses } of clips) {
            assert.equal(poses.length, dirs * count);
            fs.writeFileSync(fd, Buffer.concat([ints(name.length, dirs, count), Buffer.from(name)]));
            for (const pose of poses) {
                const variants = [];
                for (let i = 0; i < 18; i++) variants.push(draw(pose, i));
                fs.writeFileSync(fd, Buffer.concat(variants));
            }
            console.log(name, fs.fstatSync(fd).size);
        }
    } finally { fs.closeSync(fd); }
};
