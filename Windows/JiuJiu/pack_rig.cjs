// Build a self-contained ES6 runtime rig bundle for Windows Chakra (chakra.dll)
// and emit clips.h for native C++ without needing @napi-rs/canvas.
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const outDir = process.argv[2];
if (!outDir) throw new Error('Usage: node pack_rig.cjs <outDir>');
fs.mkdirSync(outDir, { recursive: true });

const resDir = path.join(__dirname, '..', '..', 'Resources');
const catJs = fs.readFileSync(path.join(resDir, 'cat.js'), 'utf8')
    .replace(/(\d)_(\d)/g, '$1$2')
    .replace('_??-lA/4', '(_!=null?_:-lA/4)')
    .replace(/\bcatch\s*\{/g, 'catch(_e){');
const yarnJs = fs.readFileSync(path.join(resDir, 'yarn.js'), 'utf8')
    .replace(/(\d)_(\d)/g, '$1$2');

const clipTable = [
    ['walk', 16, 24], ['run', 16, 20], ['idle', 16, 6], ['stretch', 16, 8],
    ['pawLeft', 8, 15], ['pawRight', 8, 15], ['pawBoth', 8, 18],
    ['sit', 1, 18], ['lieDown', 1, 40], ['sleep', 1, 36], ['wake', 1, 26],
    ['roll', 1, 26], ['spinFall', 1, 74], ['purr360', 1, 56]
];

const header = [];
let totalFrames = 0;
for (const [key, dirs, count] of clipTable) {
    header.push('constexpr Clip black_' + key + '{' + [totalFrames, dirs, count].join(',') + '};');
    totalFrames += dirs * count;
}
header.push('constexpr int coatOffset = ' + totalFrames + ';');
let orangeOffset = totalFrames;
for (const [key, dirs, count] of clipTable) {
    header.push('constexpr Clip orange_' + key + '{' + [orangeOffset, dirs, count].join(',') + '};');
    orangeOffset += dirs * count;
}
header.push('constexpr Clip ball{' + [orangeOffset, 1, 32].join(',') + '};');

const customBodyJs = `
var tau = 2 * Math.PI;

function fillField(g, nx, ny, evalCell, color) {
    var stride = nx + 1, count = stride * (ny + 1);
    var vals = new Float32Array(count), xs = new Float32Array(count), ys = new Float32Array(count);
    var any = false;
    for (var iy = 0; iy <= ny; iy++) {
        for (var ix = 0; ix <= nx; ix++) {
            var idx = iy * stride + ix;
            var res = evalCell(ix / nx, iy / ny);
            var border = ix === 0 || ix === nx || iy === 0 || iy === ny;
            var v = border ? Math.min(res.v, -0.02) : res.v;
            vals[idx] = v; xs[idx] = res.x; ys[idx] = res.y;
            if (v > 0) any = true;
        }
    }
    if (!any) return;
    var next = new Int32Array(count * 2);
    for (var k = 0; k < next.length; k++) next[k] = -1;
    for (var iy = 0; iy < ny; iy++) {
        for (var ix = 0; ix < nx; ix++) {
            var h = iy * stride + ix;
            var m = (vals[h] > 0 ? 1 : 0) | (vals[h + 1] > 0 ? 2 : 0) |
                      (vals[h + stride + 1] > 0 ? 4 : 0) | (vals[h + stride] > 0 ? 8 : 0);
            if (m === 0 || m === 15) continue;
            var b0 = h * 2, b1 = (h + 1) * 2 + 1, b2 = (h + stride) * 2, b3 = h * 2 + 1;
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
    var drew = false;
    for (var start = 0; start < count * 2; start++) {
        if (next[start] < 0) continue;
        var pts = [];
        var cur = start;
        while (cur >= 0 && next[cur] >= 0) {
            var h = cur >> 1, vert = cur & 1;
            var h2 = vert ? h + stride : h + 1;
            var v0 = vals[h], v1 = vals[h2];
            var t = Math.max(0, Math.min(1, v0 / ((v0 - v1) || 1e-6)));
            pts.push([xs[h] + (xs[h2] - xs[h]) * t, ys[h] + (ys[h2] - ys[h]) * t]);
            var n = next[cur];
            next[cur] = -1;
            cur = n;
        }
        if (pts.length >= 3) {
            drew = true;
            var len = pts.length;
            g.moveTo((pts[len - 1][0] + pts[0][0]) / 2, (pts[len - 1][1] + pts[0][1]) / 2);
            for (var i = 0; i < len; i++) {
                var a = pts[i], b = pts[(i + 1) % len];
                g.quadraticCurveTo(a[0], a[1], (a[0] + b[0]) / 2, (a[1] + b[1]) / 2);
            }
            g.closePath();
        }
    }
    if (drew) g.fill();
}

function drawStripes(g, s, pose, h, body, color, hi, bob, fluffy) {
    var up = h.up(s);
    var stretch = h.clamp(Math.pow(28 / Math.max(s._.sl, 8), 0.25), 0.93, 1.13);
    var rP = h.mix(body.pelvis[0], body.pelvis[1], up) * stretch;
    var rM = h.mix(body.mid[0], body.mid[1], up) * stretch;
    var rC = h.mix(body.chest[0], body.chest[1], up) * stretch;

    function ring(center, tangent, normalRef, radius, span) {
        var v = h.nrm(h.add(normalRef, tangent, -h.dot(normalRef, tangent)), h.V(0, 1, 0));
        var b = h.cross(tangent, v);
        return function(u) {
            var ang = u * span;
            var n = h.add(h.V(v.x * Math.cos(ang), v.y * Math.cos(ang), v.z * Math.cos(ang)), b, Math.sin(ang));
            return { p: h.add(center, n, radius), n: n, t: tangent };
        };
    }
    function bezTan(a, b, c, t) {
        return h.nrm(h.sub(h.bez(a, b, c, Math.min(1, t + 0.05)), h.bez(a, b, c, Math.max(0, t - 0.05))), h.V(0, 0, 1));
    }

    g.fillStyle = color;
    g.beginPath();
    var segs = hi ? 28 : 18;
    var spineStops = [[-0.02, 1.5, 1.9], [0.24, 1.95, 2.1], [0.49, 1.5, 2.1], [0.74, 1.95, 2.1], [0.98, 1.45, 1.9]];
    for (var si = 0; si < spineStops.length; si++) {
        var t = spineStops[si][0], span = spineStops[si][1], width = spineStops[si][2];
        var c = h.spine(s, t);
        var r = (1 - t) * (1 - t) * rP + 2 * t * (1 - t) * rM + t * t * rC;
        h.band(g, ring(c, bezTan(s.pelvis, s._.mid, s.chest, h.clamp(t, 0, 1)), h.back(s), r, span), width, segs, 4);
    }

    var legNames = ['legFL', 'legFR', 'legBL', 'legBR'];
    for (var li = 0; li < 4; li++) {
        var leg = s[legNames[li]];
        var a = h.lerpV(leg.hip, leg._front ? s.chest : s.pelvis, 0.22);
        var d = h.dir(s, h.V(leg._side, 0, 0.35));
        var ctrl = h.V(
            leg.knee.x * 1.7 - (leg.hip.x + leg.paw.x) * 0.35,
            leg.knee.y * 1.7 - (leg.hip.y + leg.paw.y) * 0.35,
            leg.knee.z * 1.7 - (leg.hip.z + leg.paw.z) * 0.35
        );
        var r0 = leg._front ? body.front[0] : h.mix(body.back[0][0], body.back[0][1], up);
        var r1 = leg._front ? body.front[1] : h.mix(body.back[1][0], body.back[1][1], up);
        var uStops = [0.56, 0.86];
        for (var ui = 0; ui < 2; ui++) {
            var u = uStops[ui];
            var r = (1 - u) * (1 - u) * r0 + 2 * u * (1 - u) * r1 + u * u * body.paw;
            h.band(g, ring(h.bez(a, ctrl, leg.paw, u), bezTan(a, ctrl, leg.paw, u), d, r, 1.35), 1.35, 10, 2.5);
        }
    }

    var tail = s.tail, tailN = h.DIM.tailN;
    var tailStops = bob ? [3.2, 6.5, 9.4] : [2.5, 4.7, 6.9, 9.1];
    var tailW = bob ? 1.05 : 1.25;
    for (var ti = 0; ti < tailStops.length; ti++) {
        var u = tailStops[ti];
        var idx = Math.floor(u);
        var c = h.lerpV(tail[idx], tail[idx + 1], u - idx);
        var t = h.nrm(h.sub(tail[idx + 1], tail[idx]), h.V(0, 1, 0));
        h.band(g, ring(c, t, h.V(0, h.SE, h.CE), s._.tr(u), 1.75), tailW, 10, 2, 0);
    }
    g.fill();

    var tip = h.project(tail[tailN]);
    if (h.depthAt(tip.x, tip.y, 1 << h.TAIL) < tip.depth + 1) {
        g.beginPath();
        var tipStops = [10.9, 11.4, 12];
        for (var ki = 0; ki < 3; ki++) {
            var u = tipStops[ki];
            var k = Math.min(tailN - 1, Math.floor(u));
            var p = h.project(h.lerpV(tail[k], tail[k + 1], u - k));
            g.moveTo(p.x + 3.2, p.y);
            g.arc(p.x, p.y, s._.tr(u) + 0.9, 0, tau);
        }
        g.fill();
    }

    var sk = h.DIM.skull, axes = s.headAxes;
    var hx = h.nrm(axes.x), hy = h.nrm(axes.y), hz = h.nrm(axes.z);
    function skullPt(lat, lon) {
        var x = sk[0] * Math.sin(lat);
        var y = sk[1] * Math.cos(lat) * Math.sin(lon);
        var z = sk[2] * Math.cos(lat) * Math.cos(lon);
        var nx = x / (sk[0] * sk[0]), ny = y / (sk[1] * sk[1]), nz = z / (sk[2] * sk[2]);
        return {
            p: h.hp(s, x, y, z),
            n: h.nrm(h.add(h.add(h.V(hx.x * nx, hx.y * nx, hx.z * nx), hy, ny), hz, nz))
        };
    }
    function headStripe(a0, b0, a1, b1, w, seg, tol) {
        return h.band(g, function(u) {
            var t = (u + 1) / 2;
            var p0 = skullPt(h.mix(a0, a1, t), h.mix(b0, b1, t));
            var p1 = skullPt(h.mix(a0, a1, t + 0.03), h.mix(b0, b1, t + 0.03));
            return { p: p0.p, n: p0.n, t: h.nrm(h.cross(h.sub(p1.p, p0.p), p0.n)) };
        }, w, seg, tol);
    }

    g.beginPath();
    var cheekTol = fluffy ? 2.4 : 1.2;
    var sides = [1, -1];
    for (var si = 0; si < 2; si++) {
        var side = sides[si];
        headStripe(side * 0.98, 0.02, side * 1.5, -0.25, 1.25, 8, cheekTol);
        headStripe(side * 0.94, -0.42, side * 1.42, -0.95, 1.2, 8, cheekTol);
        headStripe(side * 0.36, 1.85, side * 0.42, 2.75, 1.5, 10, 1.2);
    }
    headStripe(0, 1.75, 0, 2.95, 1.7, 12, 1.2);
    g.fill();

    var foreFade = 1 - h.clamp(pose.spinner.alpha || 0, 0, 1);
    if (foreFade > 0.01) {
        var prevAlpha = g.globalAlpha;
        g.globalAlpha = prevAlpha * foreFade;
        g.beginPath();
        headStripe(0, 0.62, 0, 1.6, 1.7, 12, 1.2);
        for (var si = 0; si < 2; si++) headStripe(sides[si] * 0.27, 0.68, sides[si] * 0.3, 1.5, 1.5, 12, 1.2);
        g.fill();
        g.globalAlpha = prevAlpha;
    }
}

function drawBib(g, s, h, body, color) {
    var cam = h.V(0, h.SE, h.CE);
    var axX = h.nrm(h.dir(s, h.V(1, 0, 0)));
    var axY = h.nrm(h.dir(s, h.V(0, 1, 0)));
    var axZ = h.nrm(h.dir(s, h.V(0, 0, 1)));
    if (h.dot(axZ, cam) < -0.58) return;

    var stretch = h.clamp(Math.pow(28 / Math.max(s._.sl, 8), 0.25), 0.93, 1.13);
    var chestR = h.mix(body.chest[0], body.chest[1], h.up(s)) * stretch;
    var azMin = -0.85, azMax = 0.85, elMin = -1.05, elMax = 0.55;

    fillField(g, 16, 16, function(u, v) {
        var az = h.mix(azMin, azMax, u), el = h.mix(elMin, elMax, v);
        var nx = Math.sin(az) * Math.cos(el), ny = Math.sin(el), nz = Math.cos(az) * Math.cos(el);
        var N = h.nrm(h.V(
            axX.x * nx + axY.x * ny + axZ.x * nz,
            axX.y * nx + axY.y * ny + axZ.y * nz,
            axX.z * nx + axY.z * ny + axZ.z * nz
        ));
        var P = h.add(s.chest, s._.F.vec(h.V(nx * chestR, ny * chestR, nz * chestR)));
        var q = h.project(P);
        var halfW = 0.46 + 0.16 * h.smooth(el, -0.85, 0.2);
        var shapeVal = 1 - Math.pow(az / halfW, 2) - Math.pow((el - (-0.26)) / 0.64, 2);
        var faceVal = (h.dot(N, cam) - 0.05) * 4;
        var occVal = (q.depth + 2.0 - h.depthAt(q.x, q.y, 0)) / 3.5;
        return { x: q.x, y: q.y, v: Math.min(shapeVal, faceVal, occVal) };
    }, color);
}

function drawPaws(g, s, h, body, paws) {
    var names = ['legFL', 'legFR', 'legBL', 'legBR'];
    var order = [];
    for (var i = 0; i < 4; i++) order.push({ i: i, leg: s[names[i]], c: h.project(s[names[i]].foot) });
    order.sort(function(a, b) { return a.c.depth - b.c.depth; });

    for (var oi = 0; oi < 4; oi++) {
        var item = order[oi], i = item.i, leg = item.leg, c = item.c;
        var dir = leg.dir;
        var side = h.nrm(h.cross(h.V(0, 1, 0), dir), h.V(1, 0, 0));
        var upV = h.nrm(h.cross(dir, side), h.V(0, 1, 0));
        var axes = [
            [s._.F.vec(dir), body.foot[1] + 0.6],
            [s._.F.vec(side), body.foot[2] + 0.45],
            [s._.F.vec(upV), body.foot[0] * 0.96]
        ];
        function m(a, b) {
            var sum = 0;
            for (var k = 0; k < 3; k++) sum += axes[k][0][a] * axes[k][0][b] * axes[k][1] * axes[k][1];
            return sum;
        }
        var mxx = m('x', 'x'), mxy = m('x', 'y'), mxz = m('x', 'z');
        var myy = m('y', 'y'), myz = m('y', 'z'), mzz = m('z', 'z');
        var B = h.SE, VA = h.CE;
        var cXX = mxx;
        var cXY = mxz * B - mxy * VA;
        var cYY = mzz * B * B - 2 * myz * B * VA + myy * VA * VA;
        var cXZ = mxz * VA + mxy * B;
        var cYZ = mzz * B * VA + myz * (B * B - VA * VA) - myy * B * VA;
        var cZZ = mzz * VA * VA + 2 * myz * B * VA + myy * B * B;

        var det = Math.max(cXX * cYY - cXY * cXY, 1e-6);
        var invXX = cYY / det, invXY = -cXY / det, invYY = cXX / det;
        var mX = invXX * cXZ + invXY * cYZ;
        var mY = invXY * cXZ + invYY * cYZ;
        var zVar = Math.max(0, cZZ - (mX * cXZ + mY * cYZ));
        var rx = Math.sqrt(Math.max(1, cXX)) * 1.12;
        var ry = Math.sqrt(Math.max(1, cYY)) * 1.12;
        var ignore = 1 << (1 + i);

        fillField(g, 12, 12, function(u, v) {
            var dx = (u * 2 - 1) * rx, dy = (v * 2 - 1) * ry;
            var x = c.x + dx, y = c.y + dy;
            var quad = invXX * dx * dx + 2 * invXY * dx * dy + invYY * dy * dy;
            var shapeVal = 1 - quad;
            var zFoot = c.depth + mX * dx + mY * dy + Math.sqrt(Math.max(0, 1 - quad) * zVar);
            var occVal = (zFoot + 1.3 - h.depthAt(x, y, ignore)) / 3.0;
            return { x: x, y: y, v: Math.min(shapeVal, occVal) };
        }, paws[i]);
    }
}

for (var shape = 0; shape < 16; shape++) {
    (function(shape) {
        var round = !!(shape & 1), fluffy = !!(shape & 2), shortEars = !!(shape & 4), bob = !!(shape & 8);
        var name = 'custom' + shape;
        var coatDef = Object.assign({}, CatRig.COATS.orange, {
            fur: 0, stripe: null, tabby: 1, left: 2, bib: 3,
            paws: [4, 9, 10, 11], blaze: 5, right: 6, nose: 7, ear: 8,
            lid: '#482b22', rim: '#714431', pupil: '#2c201b'
        });
        var coats = {}; coats[name] = coatDef;
        var body = round && fluffy ? {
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
        var dim = {
            skull: round && fluffy ? [29.2, 21.8, 22.5] : round ? [28.2, 21.4, 22.2] : fluffy ? [27.5, 20.6, 21.8] : [26, 20, 21.5],
            tailLen: bob ? 25 : 52,
            tailR0: fluffy ? 7.0 : 4.5,
            tailR1: fluffy ? 4.8 : bob ? 3.3 : 1.7
        };
        if (round) {
            dim.upper = fluffy ? 11.2 : 11.1; dim.fore = fluffy ? 11.2 : 11.1;
            dim.thigh = fluffy ? 12.2 : 12.1; dim.shin = fluffy ? 11.7 : 11.6;
        }
        var spec = {
            coats: coats, dim: dim, body: body,
            paint: function(g, s, pose, h, opt) {
                drawStripes(g, s, pose, h, body, opt.coat.tabby, opt.hi, bob, fluffy);
                drawBib(g, s, h, body, opt.coat.bib);
                drawPaws(g, s, h, body, opt.coat.paws);
                drawCollar(g, s, h, body);
            },
            faceUnder: function(g, s, pose, h, opt) {
                var coat = opt.coat;
                var left = h.decal(s, h.DIM.eyeAz + pose.eyes.lookX * 0.09, h.DIM.eyeEl + pose.eyes.lookY * 0.09);
                var first = left(0, 0).f > 0.08;
                Object.defineProperty(coat, 'eye', {
                    configurable: true,
                    get: function() { var color = first ? coat.left : coat.right; first = false; return color; }
                });
                var face = h.decal(s, 0, -0.18);
                function circle(x, y, w, rad) {
                    var arr = [];
                    for (var i = 0; i < 32; i++) arr.push([x + w * Math.cos(i * tau / 32), y + rad * Math.sin(i * tau / 32)]);
                    return arr;
                }
                function sticker(pts, color) {
                    var pth = [];
                    for (var i = 0; i < pts.length; i++) { var q = face(pts[i][0], pts[i][1]); if (q.ok) pth.push(q); }
                    if (pth.length < 3) return;
                    g.fillStyle = color; g.beginPath();
                    for (var i = 0; i < pth.length; i++) i ? g.lineTo(pth[i].u, pth[i].v) : g.moveTo(pth[i].u, pth[i].v);
                    g.closePath(); g.fill();
                }
                sticker(circle(-4, -5.8, 8, 7.2), coat.bib);
                sticker(circle(4, -5.8, 8, 7.2), coat.bib);
                sticker([[-4,-3],[-3,1],[-1.5,5],[-1.2,10],[0.6,12],[1.4,8],[1,5],[2,1],[4,-3]], coat.blaze);
                sticker([[-2.7,0.4],[-2,1.5],[2,1.5],[2.7,0.4],[0.5,-1.9],[-0.5,-1.9]], coat.nose);
                var earMask = (1 << h.EARL) | (1 << h.EARR) | (1 << h.SKULL);
                var sides = [1, -1];
                for (var si = 0; si < 2; si++) {
                    var side = sides[si];
                    var ear = side === 1 ? s.earL : s.earR;
                    var front = h.project(s.headAxes.z).depth;
                    if (front < 0.25) continue;
                    var tip = h.project(ear.tip), base = h.project(ear.base);
                    var mid = { x: (tip.x + base.x) / 2, y: (tip.y + base.y) / 2, depth: (tip.depth + base.depth) / 2 };
                    if (h.depthAt(mid.x, mid.y, earMask) > mid.depth + 3) continue;
                    var ex = base.x - tip.x, ey = base.y - tip.y, elen = Math.hypot(ex, ey) || 1;
                    var px = -ey / elen, py = ex / elen, width = 4 * front;
                    g.fillStyle = coat.ear; g.beginPath();
                    var pts3 = [[0.27, 0], [0.78, -width], [0.82, width]];
                    for (var pi = 0; pi < 3; pi++) {
                        var x = tip.x + ex * pts3[pi][0] + px * pts3[pi][1];
                        var y = tip.y + ey * pts3[pi][0] + py * pts3[pi][1];
                        pts3[pi][1] ? g.lineTo(x, y) : g.moveTo(x, y);
                    }
                    g.fill();
                }
            },
            face: function(g, s, pose, h) {
                if (pose.eyes.open < 0.68 || pose.eyes.happy > 0.4 || pose.eyes.dizzy > 0.4) return;
                var sides = [1, -1];
                for (var si = 0; si < 2; si++) {
                    var eye = h.decal(s, sides[si] * h.DIM.eyeAz + pose.eyes.lookX * 0.09, h.DIM.eyeEl + pose.eyes.lookY * 0.09);
                    var pts = [];
                    for (var i = 0; i < 32; i++) {
                        var q = eye(-1.7 + 1.24 * Math.cos(i * tau / 32), 2 + 1.24 * Math.sin(i * tau / 32));
                        if (q.ok) pts.push(q);
                    }
                    if (pts.length < 3) continue;
                    g.fillStyle = '#fffdf6'; g.beginPath();
                    for (var i = 0; i < pts.length; i++) i ? g.lineTo(pts[i].u, pts[i].v) : g.moveTo(pts[i].u, pts[i].v);
                    g.closePath(); g.fill();
                }
            }
        };
        if (round || fluffy) {
            spec.pose = function(p, h) {
                var out = {};
                for (var k in p) out[k] = Object.assign({}, p[k]);
                var stand = h.smooth(p.pelvis.y, 17, 24) * (1 - h.smooth(Math.abs(p.root.roll || 0), 0.2, 0.6));
                if (stand > 0.001) {
                    var lift = ((round ? 1.8 : 0) + (fluffy ? 0.5 : 0)) * stand;
                    var spread = ((round ? 1.1 : 0) + (fluffy ? 0.3 : 0)) * stand;
                    out.pelvis.y += lift; out.chest.y += lift; out.head.y += lift;
                    out.legFL.x += spread; out.legBL.x += spread;
                    out.legFR.x -= spread; out.legBR.x -= spread;
                }
                return out;
            };
        }
        if (shortEars) {
            spec.ears = function(side, e, hi) {
                var count = hi ? 12 : 7, arr = [];
                for (var j = 0; j < count; j++) {
                    var t = j / (count - 1), w = 3 + 7 * Math.sin(t * 1.46);
                    arr.push({
                        x: side * (17.5 - 2 * t), y: 32 - 17 * t, z: -2.5 + 2 * t, hw: w, hh: 2.5, th: w * 0.78,
                        a: -(e.pitch || 0) * (1 - t), b: -side * (e.splay || 0) * (1 - t)
                    });
                }
                return arr;
            };
        }
        if (fluffy) {
            spec.skull = function() {
                return [-1, 1].map(function(side) {
                    return [
                        { x: side * 19, y: -7, z: 1, r: [12, 10, 14] },
                        { x: side * 27, y: -5, z: 1, r: [7, 5, 8] },
                        { x: side * 31, y: -3, z: 1, r: [4, 2, 5] }
                    ];
                });
            };
        }
        CatRig.addAnimal(name, spec);
    })(shape);
}

// Intersect a plane across the neck with the visible torso. Evaluating
// depth in rig space keeps the band behind the chin, paws and raised tail.
function drawCollar(g, s, h, body) {
    var head = h.project(s.head), chest = h.project(s.chest);
    var front = h.project(h.dir(s, h.V(0, 0, 1)));
    var vx = head.x - chest.x + 6 * front.x, vy = head.y - chest.y + 6 * front.y;
    var len = Math.hypot(vx, vy);
    if (len < 4) return;
    var ax = vx / len, ay = vy / len;
    var tilt = h.clamp((head.depth - chest.depth + 6 * front.depth) / len, -0.48, 0.55);
    var neck = h.mix(body.neck[0], body.neck[1], h.up(s));
    var radius = neck + 2.8;
    var inset = h.DIM.skull[1] * 0.79;
    var side = -ay * front.x + ax * front.y;
    var cx = head.x - ax * inset, cy = head.y - ay * inset;
    var depth = head.depth - tilt * inset;
    var opacity = g.globalAlpha;
    g.globalAlpha *= h.smooth(len, 4, 8);
    var torso = 1 << h.BODY;
    function nape(x) {
        return 6 * h.smooth(-side * x / radius, 0.42, 1.27);
    }
    function sample(x, y) {
        var u = cx - ay * x + ax * y, v = cy + ax * x + ay * y;
        var z = h.depthAt(u, v, ~torso);
        if (z < -1000) return {x:u, y:v, v:-2};
        var along = y + tilt * (z - depth) - nape(x);
        var visible = z + 0.55 - h.depthAt(u, v, torso);
        return {x:u, y:v, z:z, v:Math.min(1.85 - Math.abs(along), visible, radius + 8 - Math.abs(x))};
    }
    fillField(g, 36, 12, function(u, v) {
        var x = (u * 2 - 1) * (radius + 9);
        var reach = Math.sqrt(Math.max(0, radius * radius - x * x));
        return sample(x, (v * 2 - 1) * 8 - tilt * reach + nape(x));
    }, 12);

    // Keep the clasp on the chest even when the head turns to look around.
    var bellVisibility = h.smooth(front.depth, -0.36, 0);
    if (bellVisibility > 0) {
        // Project the clasp onto the exposed band, retreating slightly if
        // a raised shoulder covers the very front of the neck.
        var pin, strength = 0;
        for (var i = 0; i <= 6; i++) {
            var x = side * (radius + 1 - i);
            var y = -tilt * Math.sqrt(Math.max(0, radius * radius - x * x));
            for (var j = 0; j < 3; j++) {
                var q = sample(x, y);
                if (q.z === undefined) break;
                y -= (y + tilt * (q.z - depth)) * 0.8;
            }
            var candidate = sample(x, y);
            if (candidate.v > strength) {
                pin = candidate;
                strength = candidate.v;
            }
            if (strength >= 0.8 || Math.abs(side) < 0.05) break;
        }
        if (pin) {
            var bx = pin.x - ax, by = pin.y - ay + 3.1;
            var cover = h.depthAt(bx, by, torso) - pin.z;
            g.globalAlpha *= bellVisibility * (1 - h.smooth(cover, 3, 8));
            g.strokeStyle = 13; g.lineWidth = 1.65;
            g.beginPath(); g.moveTo(pin.x, pin.y); g.lineTo(bx, by); g.stroke();
            g.fillStyle = 13; g.beginPath(); g.arc(bx, by, 3.9, 0, tau); g.fill();
            g.fillStyle = 14; g.beginPath(); g.arc(bx - 1.2, by - 1.25, 1.1, 0, tau); g.fill();
        }
    }
    g.globalAlpha = opacity;
}
`;

const recorderJs = `
var ab = new ArrayBuffer(512 * 1024);
var u32 = new Uint32Array(ab), i32 = new Int32Array(ab), f32 = new Float32Array(ab);
var wi = 9, lastFlagsIdx = -1, left = 1e9, right = -1e9, topB = 1e9, botB = -1e9;
function ensure(need) {
    if (wi + need <= u32.length) return;
    var nb = new ArrayBuffer(ab.byteLength * 2);
    new Uint32Array(nb).set(u32);
    ab = nb; u32 = new Uint32Array(ab); i32 = new Int32Array(ab); f32 = new Float32Array(ab);
}
function parseColor(color, alpha) {
    var rgb = 0;
    if (typeof color === 'number') return ((Math.min(255, Math.round(alpha * 255)) << 24) | color) >>> 0;
    if (color.charCodeAt(0) === 35) {
        var hex = color.slice(1);
        if (hex.length === 3) hex = hex[0] + hex[0] + hex[1] + hex[1] + hex[2] + hex[2];
        rgb = parseInt(hex, 16);
    } else {
        var parts = color.slice(color.indexOf('(') + 1, color.indexOf(')')).split(',');
        rgb = ((+parts[0] << 16) | (+parts[1] << 8) | (+parts[2]));
        if (parts.length > 3) alpha *= +parts[3];
    }
    return ((Math.min(255, Math.round(alpha * 255)) << 24) | rgb) >>> 0;
}

var rec = {
    m0: 1, m1: 0, m2: 0, m3: 1, m4: 0, m5: 0,
    globalAlpha: 1, lineWidth: 1, strokeStyle: '#000', fillStyle: '#000', clipped: false,
    stack: [], paths: [], cur: null,
    reset: function() {
        this.m0 = 1; this.m1 = 0; this.m2 = 0; this.m3 = 1; this.m4 = 0; this.m5 = 0;
        this.globalAlpha = 1; this.lineWidth = 1; this.strokeStyle = '#000'; this.fillStyle = '#000';
        this.clipped = false; this.stack.length = 0; this.paths.length = 0; this.cur = null;
        wi = 9; lastFlagsIdx = -1; left = 1e9; right = -1e9; topB = 1e9; botB = -1e9;
    },
    save: function() {
        this.stack.push(this.m0, this.m1, this.m2, this.m3, this.m4, this.m5,
            this.globalAlpha, this.lineWidth, this.strokeStyle, this.fillStyle, this.clipped);
    },
    restore: function() {
        var s = this.stack;
        this.clipped = s.pop(); this.fillStyle = s.pop(); this.strokeStyle = s.pop();
        this.lineWidth = s.pop(); this.globalAlpha = s.pop();
        this.m5 = s.pop(); this.m4 = s.pop(); this.m3 = s.pop();
        this.m2 = s.pop(); this.m1 = s.pop(); this.m0 = s.pop();
    },
    translate: function(x, y) { this.m4 += this.m0 * x + this.m2 * y; this.m5 += this.m1 * x + this.m3 * y; },
    scale: function(x, y) { this.m0 *= x; this.m1 *= x; this.m2 *= y; this.m3 *= y; },
    rotate: function(t) {
        var c = Math.cos(t), s = Math.sin(t);
        var a = this.m0, b = this.m1, d = this.m2, e = this.m3;
        this.m0 = a * c + d * s; this.m1 = b * c + e * s;
        this.m2 = d * c - a * s; this.m3 = e * c - b * s;
    },
    beginPath: function() { this.paths.length = 0; this.cur = null; },
    moveTo: function(x, y) {
        var px = this.m0 * x + this.m2 * y + this.m4, py = this.m1 * x + this.m3 * y + this.m5;
        this.cur = [px, py]; this.cur.closed = false; this.paths.push(this.cur);
    },
    lineTo: function(x, y) {
        if (!this.cur) { this.moveTo(x, y); return; }
        this.cur.push(this.m0 * x + this.m2 * y + this.m4, this.m1 * x + this.m3 * y + this.m5);
    },
    closePath: function() { if (this.cur) this.cur.closed = true; },
    quadraticCurveTo: function(a, b, x, y) {
        if (!this.cur) this.moveTo(a, b);
        var c = this.cur, u = c[c.length - 2], v = c[c.length - 1];
        var m = this.m0 * a + this.m2 * b + this.m4, n = this.m1 * a + this.m3 * b + this.m5;
        var px = this.m0 * x + this.m2 * y + this.m4, py = this.m1 * x + this.m3 * y + this.m5;
        var N = Math.min(24, Math.max(1, Math.ceil(Math.sqrt(Math.max(Math.abs(u - 2 * m + px), Math.abs(v - 2 * n + py)) * 1.5))));
        for (var j = 1; j < N; j++) {
            var t = j / N, s = 1 - t;
            c.push(s * s * u + 2 * s * t * m + t * t * px, s * s * v + 2 * s * t * n + t * t * py);
        }
        c.push(px, py);
    },
    bezierCurveTo: function(a, b, c2, d, x, y) {
        if (!this.cur) this.moveTo(a, b);
        var cur = this.cur, x0 = cur[cur.length - 2], y0 = cur[cur.length - 1];
        var x1 = this.m0 * a + this.m2 * b + this.m4, y1 = this.m1 * a + this.m3 * b + this.m5;
        var x2 = this.m0 * c2 + this.m2 * d + this.m4, y2 = this.m1 * c2 + this.m3 * d + this.m5;
        var x3 = this.m0 * x + this.m2 * y + this.m4, y3 = this.m1 * x + this.m3 * y + this.m5;
        for (var j = 1; j <= 14; j++) {
            var t = j / 14, u = 1 - t, u2 = u * u, t2 = t * t;
            cur.push(u2*u*x0 + 3*u2*t*x1 + 3*u*t2*x2 + t2*t*x3, u2*u*y0 + 3*u2*t*y1 + 3*u*t2*y2 + t2*t*y3);
        }
    },
    arc: function(x, y, r, a, b, ccw) {
        var span = b - a;
        if (ccw && span > 0) span -= tau;
        if (!ccw && span < 0) span += tau;
        var rad = r * Math.max(Math.hypot(this.m0, this.m1), Math.hypot(this.m2, this.m3));
        var n = Math.max(8, Math.ceil(Math.abs(span) * Math.sqrt(rad * 1.5)));
        for (var j = 0; j <= n; j++) {
            var t = a + span * j / n;
            this.lineTo(x + r * Math.cos(t), y + r * Math.sin(t));
        }
    },
    ellipse: function(x, y, rx, ry, rot, a, b) {
        var span = (b === undefined ? tau : b) - (a || 0);
        var n = 24, ca = Math.cos(rot || 0), sa = Math.sin(rot || 0);
        for (var j = 0; j <= n; j++) {
            var t = (a || 0) + span * j / n;
            var lx = rx * Math.cos(t), ly = ry * Math.sin(t);
            this.lineTo(x + lx * ca - ly * sa, y + lx * sa + ly * ca);
        }
    },
    clip: function() {
        if (lastFlagsIdx >= 0) u32[lastFlagsIdx] |= 2;
        this.clipped = true;
    },
    stroke: function() { this.emit(this.strokeStyle, this.lineWidth * Math.hypot(this.m0, this.m1)); },
    fill: function() { this.emit(this.fillStyle, 0); },
    emit: function(color, width) {
        var valid = 0, ptsTotal = 0;
        var minPts = width ? 4 : 6;
        for (var k = 0; k < this.paths.length; k++) {
            if (this.paths[k].length >= minPts) { valid++; ptsTotal += this.paths[k].length; }
        }
        if (!valid) return;
        ensure(4 + valid + ptsTotal);
        var dynamic = typeof color === 'number';
        u32[wi++] = parseColor(color, this.globalAlpha);
        lastFlagsIdx = wi;
        u32[wi++] = (dynamic ? 4 : 0) | (this.clipped ? 1 : 0);
        f32[wi++] = width;
        u32[wi++] = valid;
        var hw = width * 0.5;
        for (var k = 0; k < this.paths.length; k++) {
            var p = this.paths[k];
            if (p.length < minPts) continue;
            var count = p.length >> 1;
            var closed = p.closed || !width;
            u32[wi++] = (count | (closed ? 0x80000000 : 0)) >>> 0;
            for (var j = 0; j < p.length; j += 2) {
                var ux = p[j], vy = p[j + 1];
                if (ux - hw < left) left = ux - hw;
                if (ux + hw > right) right = ux + hw;
                if (vy - hw < topB) topB = vy - hw;
                if (vy + hw > botB) botB = vy + hw;
                f32[wi++] = ux; f32[wi++] = vy;
            }
        }
    }
};

var clipTable = ${JSON.stringify(clipTable)};
var poseIndex = [];
for (var ci = 0; ci < clipTable.length; ci++) {
    var key = clipTable[ci][0], dirs = clipTable[ci][1], cnt = clipTable[ci][2];
    var c = CatClips.clips[key];
    for (var d = 0; d < dirs; d++) for (var f = 0; f < cnt; f++) {
        poseIndex.push({ key: key, c: c, yaw: dirs === 1 ? -Math.PI / 4 : tau * d / dirs, t: f / (c.loop ? cnt : cnt - 1) });
    }
}

var yarnObj = createYarn();
yarnObj.bounds(-500, 1000, -500, 500, 1, true);
yarnObj.b.x = yarnObj.b.z = 0;
var yarnMatrices = [];
for (var yf = 0; yf < 32; yf++) {
    yarnObj.carry(yarnObj.b.x + tau * yarnObj.b.r / 32, 0, 1 / 60);
    yarnObj.b.x = 0;
    yarnMatrices.push(yarnObj.b.m.slice());
}

window.renderCat = function(id, variant) {
    var item = poseIndex[id];
    var pose = item.key === 'stretch' ? CatClips.stretchAt(item.t, 24) : item.c.pose(item.t, item.yaw);
    pose.root.yaw += item.yaw;
    if (item.key === 'sleep') pose.fx.phase = item.t;
    var coat = variant < 16 ? 'custom' + variant : variant === 16 ? 'black' : 'orange';
    rec.reset();
    var s = CatRig.draw(rec, pose, { coat: coat, scale: 2, shadow: false });

    var sAlpha = pose.shadow.alpha;
    var sCx = 0, sCy = 0, sRx = 0;
    if (sAlpha > 0) {
        var feet = [s.legFL.foot, s.legFR.foot, s.legBL.foot, s.legBR.foot, s.spine, s.chest, s.pelvis];
        var mn = 1e9, mx = -1e9;
        for (var fi = 0; fi < feet.length; fi++) {
            if (feet[fi].x < mn) mn = feet[fi].x;
            if (feet[fi].x > mx) mx = feet[fi].x;
        }
        mn -= 11; mx += 11;
        sCx = mn + mx;
        sCy = (s.spine.z * 0.375 - pose.root.y * 0.927) * 2;
        sRx = (mx - mn) * pose.shadow.scale;
        if (sCx - (sRx + 8) < left) left = sCx - (sRx + 8);
        if (sCx + (sRx + 8) > right) right = sCx + (sRx + 8);
        if (sCy - 17 < topB) topB = sCy - 17;
        if (sCy + 17 > botB) botB = sCy + 17;
    }

    var x = Math.floor(left) - 1, y = Math.floor(topB) - 1;
    var w = Math.ceil(right) + 1 - x, h = Math.ceil(botB) + 1 - y;
    i32[0] = wi; i32[1] = x; i32[2] = y; i32[3] = w; i32[4] = h;
    f32[5] = sAlpha; f32[6] = sCx; f32[7] = sCy; f32[8] = sRx;
    return u32;
};

window.renderYarn = function(f) {
    yarnObj.bounds(-500, 1000, -500, 500, 1, true);
    var b = yarnObj.b; b.x = b.z = 0;
    b.m = yarnMatrices[f & 31].slice();
    for (var i = 0; i < b.tail.length; i++) {
        b.tail[i].x = i * 3.4;
        b.tail[i].z = 7 * Math.sin(i * 0.62 + tau * f / 32);
    }
    rec.reset(); rec.scale(2, 2); yarnObj.draw(rec);
    var x = Math.floor(left) - 1, y = Math.floor(topB) - 1;
    var w = Math.ceil(right) + 1 - x, h = Math.ceil(botB) + 1 - y;
    i32[0] = wi; i32[1] = x; i32[2] = y; i32[3] = w; i32[4] = h;
    f32[5] = 0; f32[6] = 0; f32[7] = 0; f32[8] = 0;
    return u32;
};
`;

const baseJs = `var window = this, globalThis = this;\n${catJs}\n${yarnJs}\n(function(){\n${customBodyJs}\n${recorderJs}\n})();\n`;

// Precompute 16 x 6 Studio preview bounding boxes right in Node!
const sandbox = {};
vm.createContext(sandbox);
vm.runInContext(baseJs, sandbox);

const clipOffsets = {};
let off = 0;
for (const [key, dirs, count] of clipTable) {
    clipOffsets[key] = { start: off, dirs, count };
    off += dirs * count;
}

const previewSpecs = [
    ['sit', -Math.PI / 4],
    ['run', -Math.PI / 2],
    ['pawLeft', -Math.PI / 4],
    ['roll', -Math.PI / 4],
    ['spinFall', -Math.PI / 4],
    ['sleep', -Math.PI / 4]
];

const boundsTable = [];
for (let shape = 0; shape < 16; shape++) {
    const row = [];
    for (const [name, angle] of previewSpecs) {
        const info = clipOffsets[name];
        const dir = ((Math.round(angle * info.dirs / (2 * Math.PI)) % info.dirs) + info.dirs) % info.dirs;
        let x0 = 1e9, y0 = 1e9, x1 = -1e9, y1 = -1e9;
        for (let f = 0; f < info.count; f++) {
            const id = info.start + dir * info.count + f;
            const u32 = sandbox.renderCat(id, shape);
            const i32 = new Int32Array(u32.buffer, u32.byteOffset, 5);
            const x = i32[1], y = i32[2], w = i32[3], h = i32[4];
            if (x < x0) x0 = x;
            if (y < y0) y0 = y;
            if (x + w > x1) x1 = x + w;
            if (y + h > y1) y1 = y + h;
        }
        row.push([x0, y0, x1 - x0, y1 - y0]);
    }
    boundsTable.push(row);
}

const boundsJs = `
window.BOUNDS = ${JSON.stringify(boundsTable)};
var bBuf = new Int32Array(4);
window.clipBounds = function(shape, actionIdx) {
    var b = window.BOUNDS[shape][actionIdx];
    bBuf[0] = b[0]; bBuf[1] = b[1]; bBuf[2] = b[2]; bBuf[3] = b[3];
    return bBuf;
};
`;

const finalJs = baseJs + boundsJs;
fs.writeFileSync(path.join(outDir, 'rig.raw'), finalJs, 'utf8');
fs.writeFileSync(path.join(outDir, 'clips.h'), header.join('\n'), 'utf8');
console.log('rig.raw =', Buffer.byteLength(finalJs, 'utf8'), 'bytes, bounds precomputed for 16x6 clips');
