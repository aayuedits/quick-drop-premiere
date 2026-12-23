/* Quick Drop: Premiere ke andar chalne wala script (ExtendScript, ES3). */

function qdErr(m) { return "ERR:" + m; }

function qdListEffects() {
    try {
        app.enableQE();
        var groups = [
            ["v", qe.project.getVideoEffectList()],
            ["a", qe.project.getAudioEffectList()],
            ["vt", qe.project.getVideoTransitionList()],
            ["at", qe.project.getAudioTransitionList()]
        ];
        var lines = [];
        for (var g = 0; g < groups.length; g++) {
            var list = groups[g][1], names = [];
            if (list) for (var i = 0; i < list.length; i++) names.push(String(list[i]).replace(/[\t\n\r]/g, " "));
            lines.push(groups[g][0] + "\t" + names.join("\t"));
        }
        return lines.join("\n");
    } catch (e) { return qdErr(e.toString()); }
}

function qdNum(x) { var n = Number(x); return isNaN(n) ? null : n; }

/* Timeline ke clip ko QE wale clip se milao (start time se) */
function qdFindQE(qTrack, clip) {
    if (!qTrack) return null;
    var cTicks = qdNum(clip.start.ticks), cSecs = clip.start.seconds;
    var n = qTrack.numItems;
    for (var k = 0; k < n; k++) {
        var it = qTrack.getItemAt(k);
        if (!it || it.type == "Empty") continue;
        var st = null, ss = null;
        try { st = qdNum(it.start.ticks); } catch (e1) {}
        try { ss = qdNum(it.start.secs); } catch (e2) {}
        if (st !== null && cTicks !== null && Math.abs(st - cTicks) < 100000) return it;
        if (ss !== null && Math.abs(ss - cSecs) < 0.002) return it;
    }
    return null;
}

function qdLocked(track) { try { return track.isLocked(); } catch (e) { return false; } }

function qdAddTransition(it, obj, atStart) {
    try { it.addTransition(obj, atStart, "00:00:00:15", "00:00:00:00", 0.5, false, true); return; } catch (e) {}
    it.addTransition(obj, atStart);
}

/* kind: v = video effect, a = audio effect, vt = video transition, at = audio transition */
function qdApply(kind, name) {
    var seq = app.project.activeSequence;
    if (!seq) return qdErr("Open a sequence first");
    app.enableQE();
    var qs = qe.project.getActiveSequence();
    if (!qs) return qdErr("Sequence not found");
    var isV = (kind == "v" || kind == "vt");
    var tracks = isV ? seq.videoTracks : seq.audioTracks;
    var obj = null;
    if (kind == "v" && name == "Transform") obj = qdEffect(true, "AE.ADBE Geometry2", name);   // the current one, not the obsolete one
    else if (kind == "v") obj = qe.project.getVideoEffectByName(name);
    else if (kind == "a") obj = qe.project.getAudioEffectByName(name);
    else if (kind == "vt") obj = qe.project.getVideoTransitionByName(name);
    else obj = qe.project.getAudioTransitionByName(name);
    if (!obj) return qdErr("\"" + name + "\" was not found in Premiere Pro");

    var play = seq.getPlayerPosition().seconds;
    var targets = [];
    for (var t = 0; t < tracks.numTracks; t++) {
        for (var c = 0; c < tracks[t].clips.numItems; c++) {
            var cl = tracks[t].clips[c];
            if (cl.isSelected()) targets.push([t, cl]);
        }
    }
    /* Kuch select nahi: playhead ke neeche sabse upar wala clip */
    if (!targets.length) {
        for (var t2 = tracks.numTracks - 1; t2 >= 0; t2--) {
            if (qdLocked(tracks[t2])) continue;
            var found = null;
            for (var c2 = 0; c2 < tracks[t2].clips.numItems; c2++) {
                var cl2 = tracks[t2].clips[c2];
                if (cl2.start.seconds <= play + 0.0001 && cl2.end.seconds > play) { found = cl2; break; }
            }
            if (found) { targets.push([t2, found]); break; }
        }
    }
    if (!targets.length) return qdErr(isV ? "Select a video clip (or put the playhead on one)" : "Select an audio clip (or put the playhead on one)");

    var done = 0, lastErr = "";
    for (var i = 0; i < targets.length; i++) {
        var tIdx = targets[i][0], clip = targets[i][1];
        var qt = isV ? qs.getVideoTrackAt(tIdx) : qs.getAudioTrackAt(tIdx);
        var it = qdFindQE(qt, clip);
        if (!it) { lastErr = "clip not matched"; continue; }
        try {
            if (kind == "v") it.addVideoEffect(obj);
            else if (kind == "a") it.addAudioEffect(obj);
            else {
                var atStart = Math.abs(play - clip.start.seconds) < Math.abs(play - clip.end.seconds);
                qdAddTransition(it, obj, atStart);
            }
            done++;
        } catch (e) { lastErr = e.toString(); }
    }
    if (!done) return qdErr("Could not apply: " + lastErr);
    return "OK:" + done;
}

/* ---------- tumhare presets (Quick Drop app preset file padh ke yahan bhejta hai) ---------- */

/* selected clips; kuch select nahi to playhead ke neeche wala clip */
function qdTargets(tracks, fromTop) {
    var seq = app.project.activeSequence, play = seq.getPlayerPosition().seconds, out = [];
    for (var t = 0; t < tracks.numTracks; t++)
        for (var c = 0; c < tracks[t].clips.numItems; c++)
            if (tracks[t].clips[c].isSelected()) out.push([t, c]);
    if (out.length) return out;
    var start = fromTop ? tracks.numTracks - 1 : 0, step = fromTop ? -1 : 1;
    for (var t2 = start; t2 >= 0 && t2 < tracks.numTracks; t2 += step) {
        if (qdLocked(tracks[t2])) continue;
        for (var c2 = 0; c2 < tracks[t2].clips.numItems; c2++) {
            var cl = tracks[t2].clips[c2];
            if (cl.start.seconds <= play + 0.0001 && cl.end.seconds > play) return [[t2, c2]];
        }
    }
    return out;
}

/* ---- keyframe math: same easing as Premiere Pro (checked against presets applied by Premiere itself) ---- */
var QD_TICKS = 254016000000;

function qdBez(a, b, c, d, u) { var v = 1 - u; return v * v * v * a + 3 * v * v * u * b + 3 * v * u * u * c + u * u * u * d; }

/* value at time t between two keys; slopes are per second, influences are 0..1 of the segment */
function qdEase(t, t0, v0, so, io, t1, v1, si, ii) {
    var dt = t1 - t0, x1 = t0 + io * dt, x2 = t1 - ii * dt, y1 = v0 + so * io * dt, y2 = v1 - si * ii * dt, lo = 0, hi = 1, m;
    for (var n = 0; n < 40; n++) { m = (lo + hi) / 2; if (qdBez(t0, x1, x2, t1, m) < t) lo = m; else hi = m; }
    return qdBez(v0, y1, y2, v1, (lo + hi) / 2);
}

/* "ticks,value,mode,flag,inSlope,inInfluence,outSlope,outInfluence[,s,s,inX,inY,outX,outY];..." -> keys in clip time (seconds) */
function qdParseKeys(str, f, inT, outT) {
    var a = Number(f.a), o = Number(f.o), scale = (f.ty == 0 && o > a) ? (outT - inT) / ((o - a) / QD_TICKS) : 1;
    var parts = str.split(";"), keys = [];
    for (var i = 0; i < parts.length; i++) {
        var q = parts[i].split(","); if (q.length < 3) continue;
        var tk = Number(q[0]), t = f.ty == 2 ? outT + (tk - o) / QD_TICKS : inT + (tk - a) / QD_TICKS * scale, v;
        if (q[1] == "true" || q[1] == "false") v = [q[1] == "true" ? 1 : 0];
        else { var xy = q[1].split(":"); v = []; for (var j = 0; j < xy.length; j++) v.push(Number(xy[j])); }
        /* a stretched preset keeps its shape: Premiere divides the speeds by the same factor as the times (checked against Premiere's own drop) */
        var sp = f.ty == 2 ? 1 : scale;
        keys.push({ t: t, v: v, b: q[1] == "true" || q[1] == "false", m: Number(q[2]), si: Number(q[4] || 0) / sp, ii: Number(q[5] || 0), so: Number(q[6] || 0) / sp, io: Number(q[7] || 0),
            s: q.length >= 14 ? [Number(q[10]), Number(q[11]), Number(q[12]), Number(q[13])] : null });
    }
    return keys;
}

/* spatial path between two position keys, with its length */
function qdPath(a, b) {
    var s0 = a.s || [0, 0, 0, 0], s1 = b.s || [0, 0, 0, 0], N = 120, p = [], L = [0];
    for (var u = 0; u <= N; u++) {
        p.push([qdBez(a.v[0], a.v[0] + s0[2], b.v[0] + s1[0], b.v[0], u / N), qdBez(a.v[1], a.v[1] + s0[3], b.v[1] + s1[1], b.v[1], u / N)]);
        if (u) L.push(L[u - 1] + Math.sqrt(Math.pow(p[u][0] - p[u - 1][0], 2) + Math.pow(p[u][1] - p[u - 1][1], 2)));
    }
    return { p: p, L: L, len: L[N], N: N };
}

function qdValueAt(a, b, t, path) {
    var dt = b.t - a.t, w = (t - a.t) / dt, total = path ? path.len : b.v[0] - a.v[0];
    var so = a.so, io = a.io, si = b.si, ii = b.ii;
    if (a.m == 0) { so = total / dt; io = 1 / 6; }
    if (b.m == 0) { si = total / dt; ii = 1 / 6; }
    var both = a.m == 0 && b.m == 0;
    if (!path) return [both ? a.v[0] + total * w : qdEase(t, a.t, a.v[0], so, io, b.t, b.v[0], si, ii)];
    if (path.len == 0) return a.v;
    /* on a motion path Premiere shortens a handle that would overshoot the end of the path */
    var ho = so * io * dt, hi2 = si * ii * dt;
    if (ho > path.len) { io *= path.len / ho; so = path.len / (io * dt); } else if (ho < 0) so = 0;
    if (hi2 > path.len) { ii *= path.len / hi2; si = path.len / (ii * dt); } else if (hi2 < 0) si = 0;
    var d = both ? w * path.len : qdEase(t, a.t, 0, so, io, b.t, path.len, si, ii);
    if (d <= 0) return path.p[0];
    if (d >= path.len) return path.p[path.N];
    var lo = 0, hi = path.N; while (hi - lo > 1) { var m = (lo + hi) >> 1; if (path.L[m] < d) lo = m; else hi = m; }
    var k = (d - path.L[lo]) / ((path.L[hi] - path.L[lo]) || 1);
    return [path.p[lo][0] + (path.p[hi][0] - path.p[lo][0]) * k, path.p[lo][1] + (path.p[hi][1] - path.p[lo][1]) * k];
}

/* keep only the samples that are needed to stay within tol of the real curve */
function qdThin(pts, tol) {
    var keep = [], stack = [[0, pts.length - 1]]; keep[0] = keep[pts.length - 1] = true;
    while (stack.length) {
        var r = stack.pop(), a = pts[r[0]], b = pts[r[1]], worst = 0, at = -1;
        for (var i = r[0] + 1; i < r[1]; i++) {
            var w = (pts[i].t - a.t) / (b.t - a.t), e = 0;
            for (var d = 0; d < a.v.length; d++) e = Math.max(e, Math.abs(pts[i].v[d] - (a.v[d] + (b.v[d] - a.v[d]) * w)));
            if (e > worst) { worst = e; at = i; }
        }
        if (worst > tol) { keep[at] = true; stack.push([r[0], at]); stack.push([at, r[1]]); }
    }
    var out = []; for (var k = 0; k < pts.length; k++) if (keep[k]) out.push(pts[k]);
    return out;
}

/* Premiere's scripting can't write custom easing, so eased parts become exact in-between keys on frames */
function qdBake(keys, inT, frame) {
    var out = [], lo = [], hi = [], i, d;
    for (i = 0; i < keys.length; i++) for (d = 0; d < keys[i].v.length; d++) { lo[d] = i ? Math.min(lo[d], keys[i].v[d]) : keys[i].v[d]; hi[d] = i ? Math.max(hi[d], keys[i].v[d]) : keys[i].v[d]; }
    var range = 0; for (d = 0; d < lo.length; d++) range = Math.max(range, hi[d] - lo[d]);
    for (i = 0; i < keys.length; i++) {
        var a = keys[i], b = keys[i + 1], hold = a.m == 4 || a.b;
        out.push({ t: a.t, v: a.v, b: a.b, m: hold ? 4 : 0 });
        if (!b || hold) continue;
        var path = a.v.length == 2 ? qdPath(a, b) : null, curved = false;
        if (path) { var s0 = a.s || [0, 0, 0, 0], s1 = b.s || [0, 0, 0, 0]; curved = Math.abs(path.len - Math.sqrt(Math.pow(b.v[0] - a.v[0], 2) + Math.pow(b.v[1] - a.v[1], 2))) > 1e-6; }
        if (a.m == 0 && b.m == 0 && !curved) continue;
        if (path && path.len < 1e-9) continue;
        var pts = [{ t: a.t, v: a.v }], n = Math.floor((a.t - inT) / frame + 0.001) + 1;
        for (var t = inT + n * frame; t < b.t - frame * 0.05; t += frame) if (t > a.t + frame * 0.05) pts.push({ t: t, v: qdValueAt(a, b, t, path) });
        pts.push({ t: b.t, v: b.v });
        var r = range; for (var z = 0; z < pts.length; z++) for (d = 0; d < a.v.length; d++) r = Math.max(r, Math.abs(pts[z].v[d] - a.v[d]));
        pts = qdThin(pts, r * 0.0002);   // tight enough to stay under a pixel on big moves
        for (var k = 1; k < pts.length - 1; k++) out.push({ t: pts[k].t, v: pts[k].v, m: 0 });
    }
    return out;
}

function qdTime(sec) { var t = new Time(); t.ticks = String(Math.round(sec * QD_TICKS)); return t; }

function qdSetKeys(prop, p, f, inT, outT, frame) {
    var keys = qdBake(qdParseKeys(p.kf, f, inT, outT), inT, frame);
    if (!keys.length) return false;
    if (prop.isTimeVarying()) prop.setTimeVarying(false);
    prop.setTimeVarying(true);
    var old = prop.getKeys(), i;
    for (i = 0; i < keys.length; i++) {
        var k = keys[i], t = qdTime(k.t), v = k.b ? k.v[0] == 1 : (k.v.length == 2 ? k.v : k.v[0]);
        var lastKey = i == keys.length - 1;
        prop.addKey(t);
        prop.setValueAtKey(t, v, lastKey && k.m == 0);
        /* a key added by a script is already linear (checked in Premiere): only hold keys need the extra call */
        if (k.m != 0) prop.setInterpolationTypeAtKey(t, k.m, lastKey);
    }
    /* setTimeVarying can leave a key of its own at the playhead */
    if (old) for (i = 0; i < old.length; i++) { var mine = false; for (var j = 0; j < keys.length; j++) if (Math.abs(keys[j].t - old[i].seconds) < 0.0005) mine = true; if (!mine) prop.removeKey(old[i]); }
    return true;
}

/* which effect setting does this saved setting belong to? */
function qdFindProp(props, p, count) {
    if (count == props.numItems) return props[p.i];
    if (p.n == "" || p.n == " ") return null;
    var hit = null;
    for (var j = 0; j < props.numItems; j++) if (props[j].displayName == p.n) { if (hit) return props[p.i] && props[p.i].displayName == p.n ? props[p.i] : hit; hit = props[j]; }
    return hit;
}

/* plugin's own data (Lumetri looks, curves): scripting shows it as text with 2 bytes per character */
function qdSetBlob(prop, b64, match) {
    if (b64 == "") return false;   // embedded LUTs: too big for scripting
    var abc = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/", bytes = [], out = [], n = 0, bits = 0;
    for (var i = 0; i < b64.length; i++) { var c = abc.indexOf(b64.charAt(i)); if (c < 0) continue; n = (n << 6) | c; bits += 6; if (bits >= 8) { bits -= 8; bytes.push((n >> bits) & 255); n = n & ((1 << bits) - 1); } }
    var curve = match == "AE.ADBE Lumetri" && bytes.length == 2080;
    if (bytes.length % 2) bytes.push(0);
    for (i = 0; i < bytes.length; i += 2) {
        var u = bytes[i] | (bytes[i + 1] << 8), next = i + 3 < bytes.length ? bytes[i + 2] | (bytes[i + 3] << 8) : 0;
        /* half of a character pair can't travel as text: keep the default instead of a broken value */
        /* Lumetri curves are lists of decimals: moving a low digit group by a hair (under 0.0001%) avoids the problem */
        if (curve && i % 8 < 6 && u >= 0xD800 && u <= 0xDFFF) u = u < 0xDC00 ? 0xD7FF : 0xE000;
        if (u >= 0xDC00 && u <= 0xDFFF) return false;
        if (u >= 0xD800 && u <= 0xDBFF) { if (next < 0xDC00 || next > 0xDFFF) return false; out.push(String.fromCharCode(u), String.fromCharCode(next)); i += 2; continue; }
        out.push(String.fromCharCode(u));
    }
    prop.setValue(out.join(""), true);
    return true;
}
/* fresh: the effect was just added (nothing on it is animated yet). Premiere redraws its panels only after the
   last setting, not after each of the (up to 130) settings: that is most of the time a preset used to take. */
function qdSetParams(comp, f, inT, outT, frame, fresh) {
    var bad = 0, props = comp.properties, last = f.p.length - 1;
    for (var i = 0; i < f.p.length; i++) {
        var p = f.p[i], prop = qdFindProp(props, p, f.c), ui = i == last;
        if (!prop) continue;   // setting from another version of the effect: Premiere drops these too
        try {
            if (p.kf) { if (!qdSetKeys(prop, p, f, inT, outT, frame)) bad++; }
            else if (p.t == "x") { if (!qdSetBlob(prop, p.v, f.m)) bad++; }
            else {
                if (!fresh && prop.isTimeVarying()) prop.setTimeVarying(false);
                if (p.t == "c") prop.setColorValue(p.v[0], p.v[1], p.v[2], p.v[3], ui);
                else prop.setValue(p.v, ui);
            }
        } catch (e) { bad++; }
    }
    return bad;
}

function qdNames(clip) { var a = []; for (var i = 0; i < clip.components.numItems; i++) a.push(clip.components[i].matchName); return a; }

/* Premiere puts a new video effect first in the list and a new audio effect last */
function qdNewIndex(before, after, isV) {
    var hit = -1;
    for (var i = 0; i < after.length; i++) {
        var rest = after.slice(0, i).concat(after.slice(i + 1));
        if (rest.join("|") == before.join("|")) { if (isV) return i; hit = i; }
    }
    return hit;
}

/* by internal name first: two different effects are both called "Transform" */
function qdEffect(isV, match, name) {
    var e = null;
    try { e = isV ? qe.project.getVideoEffectByName(match, true) : qe.project.getAudioEffectByName(match, true); } catch (x) {}
    if (e && e.name) return e;
    try { e = isV ? qe.project.getVideoEffectByName(name) : qe.project.getAudioEffectByName(name); } catch (x2) {}
    return e && e.name ? e : null;
}

function qdBuiltIn(match) { return match == "AE.ADBE Motion" || match == "AE.ADBE Opacity" || /^Internal (Volume|Channel Volume) (Stereo|Mono|51|Multi)/.test(match); }

/* Basic Correction "Input LUT": after the LUT file is set, its menu must say "custom file" (1), not "None" (0).
   Presets save that menu as 0, which is why the LUT didn't show before. */
function qdInputLut(comp, f) {
    var props = comp.properties;
    if (f.wi < 0 || f.wm < 0 || props.numItems != f.c) return false;
    try { props[f.wm].setValue(1, true); return true; } catch (e) { return false; }
}

/* Same for the Look: a look file is set, so its menu goes to 1 as in Premiere's own drop */
function qdMenus(comp, f) {
    var props = comp.properties;
    if (!f.menus || props.numItems != f.c) return;
    for (var i = 0; i < f.menus.length; i++) if (f.menus[i] != f.wm) { try { props[f.menus[i]].setValue(1, true); } catch (e) {} }
}

/* An audio preset stores each effect once per channel layout (stereo, mono, 5.1). Premiere's own drop uses the copy
   that fits the clip (checked: stereo clip -> stereo values, mono clip -> mono values). The clip's built-in Volume
   effect tells its layout. */
function qdPickChannels(preset, clip) {
    var have = {}, n = 0, first = 0, i, ch = 0;
    for (i = 0; i < preset.f.length; i++) if (preset.f[i].k == "a" && preset.f[i].ch) { if (!first) first = preset.f[i].ch; if (!have[preset.f[i].ch]) { have[preset.f[i].ch] = 1; n++; } }
    if (n < 2) return 0;
    try {
        for (i = 0; i < clip.components.numItems && !ch; i++) {
            var m = String(clip.components[i].matchName);
            if (/^Internal Volume Mono/.test(m)) ch = 1; else if (/^Internal Volume Stereo/.test(m)) ch = 2; else if (/^Internal Volume 51/.test(m)) ch = 6;
        }
    } catch (e) {}
    return have[ch] ? ch : first;
}

function qdApplyPreset(preset) {
    var seq = app.project.activeSequence;
    if (!seq) return qdErr("Open a sequence first");
    app.enableQE();
    var qs = qe.project.getActiveSequence(), needV = false, needA = false, i;
    for (i = 0; i < preset.f.length; i++) { if (preset.f[i].k == "v") needV = true; else needA = true; }
    var frame = Number(seq.timebase) / QD_TICKS, added = 0, bad = 0, missing = {}, hit = 0, groups = [], lut = "", lutTried = false, mask = false;
    if (needV) groups.push([true, qdTargets(seq.videoTracks, true)]);
    if (needA) groups.push([false, qdTargets(seq.audioTracks, false)]);
    for (var g = 0; g < groups.length; g++) {
        var isV = groups[g][0], targets = groups[g][1], tracks = isV ? seq.videoTracks : seq.audioTracks;
        for (var t = 0; t < targets.length; t++) {
            var tr = tracks[targets[t][0]], ci = targets[t][1], clip = tr.clips[ci];
            var q = qdFindQE(isV ? qs.getVideoTrackAt(targets[t][0]) : qs.getAudioTrackAt(targets[t][0]), clip);
            var inT = Number(clip.inPoint.ticks) / QD_TICKS, outT = Number(clip.outPoint.ticks) / QD_TICKS;
            hit++;
            var wantCh = isV ? 0 : qdPickChannels(preset, clip);
            /* Premiere's drop puts each new effect on top, so the clip ends up with them in reverse order. Scripts add
               video effects on top too, but audio effects at the bottom: walk audio presets backwards to match. */
            for (var step = 0; step < preset.f.length; step++) {
                i = isV ? step : preset.f.length - 1 - step;
                var f = preset.f[i], comp = null;
                if ((f.k == "v") != isV) continue;
                if (wantCh && f.ch && f.ch != wantCh) continue;   // copy saved for another clip type (mono / stereo / 5.1)
                if (qdBuiltIn(f.m)) {
                    for (var k = clip.components.numItems - 1; k >= 0; k--) if (clip.components[k].matchName == f.m) { comp = clip.components[k]; break; }
                } else if (q) {
                    var eff = qdEffect(isV, f.m, f.d);
                    if (eff) {
                        var before = qdNames(clip);
                        try { if (isV) q.addVideoEffect(eff); else q.addAudioEffect(eff); } catch (e) {}
                        clip = tr.clips[ci];
                        var at = qdNewIndex(before, qdNames(clip), isV);
                        if (at >= 0) comp = clip.components[at];
                    }
                }
                if (!comp) { missing[f.d || f.m] = 1; continue; }
                added++;
                bad += qdSetParams(comp, f, inT, outT, frame, !qdBuiltIn(f.m));
                qdMenus(comp, f);
                if (f.w && !qdInputLut(comp, f)) lut = f.w;
                else if (f.w) lutTried = true;
                if (f.x) mask = true;
            }
        }
    }
    var miss = []; for (var n in missing) miss.push(n);
    if (!hit) return qdErr("Select a clip (or put the playhead on one)");
    if (!added) return qdErr("Couldn't apply \"" + preset.name + "\"" + (miss.length ? ": " + miss.join(", ") + " isn't installed" : ""));
    var notes = [];
    if (miss.length) notes.push("Not installed here: " + miss.join(", "));
    if (lut) notes.push("Its input LUT (" + lut + ") couldn't be loaded, so colours will differ");
    if (lutTried && !lut) notes.push("The input LUT was loaded a new way. If the picture looks grey and flat, press Ctrl+Z and drag this preset from the Effects panel");
    if (mask) notes.push("Its mask can't be copied by scripts");
    if (bad) notes.push(bad + " small setting(s) kept their default");
    if (lut || mask) notes.push("For the exact result, drag this preset from Premiere's Effects panel");
    return notes.length ? "OK:WARN:Applied \"" + preset.name + "\". " + notes.join(". ") : "OK:" + hit;
}
/* ---------- SFX / songs playhead pe ---------- */

function qdNorm(p) { return String(p).replace(/\//g, "\\").toLowerCase(); }

function qdBin() {
    var root = app.project.rootItem;
    for (var i = 0; i < root.children.numItems; i++) {
        var ch = root.children[i];
        if (ch && ch.type == ProjectItemType.BIN && ch.name == "Quick Drop") return ch;
    }
    root.createBin("Quick Drop");
    for (var j = 0; j < root.children.numItems; j++) {
        var ch2 = root.children[j];
        if (ch2 && ch2.type == ProjectItemType.BIN && ch2.name == "Quick Drop") return ch2;
    }
    return root;
}

function qdFindItem(bin, filePath) {
    var want = qdNorm(filePath);
    for (var i = 0; i < bin.children.numItems; i++) {
        var ch = bin.children[i];
        try { if (ch && ch.type == ProjectItemType.CLIP && qdNorm(ch.getMediaPath()) == want) return ch; } catch (e) {}
    }
    return null;
}

function qdDuration(item) {
    try {
        var d = item.getOutPoint().seconds - item.getInPoint().seconds;
        if (d > 0.01) return d;
    } catch (e) {}
    return 2;
}

function qdFree(track, a, b) {
    for (var i = 0; i < track.clips.numItems; i++) {
        var cl = track.clips[i];
        if (cl.start.seconds < b - 0.001 && cl.end.seconds > a + 0.001) return false;
    }
    return true;
}

function qdInsert(filePath) {
    var seq = app.project.activeSequence;
    if (!seq) return qdErr("Open a sequence first");
    var f = new File(filePath);
    if (!f.exists) return qdErr("File not found: " + filePath);

    var bin = qdBin();
    var item = qdFindItem(bin, filePath);
    if (!item) {
        app.project.importFiles([filePath], true, bin, false);
        item = qdFindItem(bin, filePath);
    }
    if (!item) return qdErr("Could not import the file");

    var t0 = seq.getPlayerPosition().seconds;
    var dur = qdDuration(item);
    var at = seq.audioTracks, target = -1;
    for (var i = 0; i < at.numTracks; i++) {
        if (qdLocked(at[i])) continue;
        if (qdFree(at[i], t0, t0 + dur)) { target = i; break; }
    }
    if (target < 0) {
        var before = at.numTracks;
        try {
            app.enableQE();
            qe.project.getActiveSequence().addTracks(0, 0, 1, 1, before, 0, 0);
        } catch (e) {}
        seq = app.project.activeSequence;
        at = seq.audioTracks;
        if (at.numTracks > before) target = at.numTracks - 1;
        else return qdErr("All audio tracks are busy at the playhead. Add an empty audio track.");
    }
    at[target].overwriteClip(item, t0);
    return "OK:A" + (target + 1);
}
