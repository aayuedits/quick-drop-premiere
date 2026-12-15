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
    if (kind == "v") obj = qe.project.getVideoEffectByName(name);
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

function qdSetParams(comp, params) {
    var ok = 0, bad = 0, props = comp.properties;
    for (var i = 0; i < params.length; i++) {
        var p = params[i], prop = null;
        if (p.i < props.numItems && (props[p.i].displayName == p.n || props[p.i].displayName == "" || p.n == "")) prop = props[p.i];
        if (!prop) for (var j = 0; j < props.numItems; j++) if (props[j].displayName == p.n && p.n != "") { prop = props[j]; break; }
        if (!prop) { bad++; continue; }
        try {
            if (p.t == "c") prop.setColorValue(p.v[0], p.v[1], p.v[2], p.v[3], true);
            else prop.setValue(p.v, true);
            ok++;
        } catch (e) { bad++; }
    }
    return [ok, bad];
}

function qdApplyPreset(preset) {
    var seq = app.project.activeSequence;
    if (!seq) return qdErr("Open a sequence first");
    app.enableQE();
    var qs = qe.project.getActiveSequence();
    var needV = false, needA = false, i;
    for (i = 0; i < preset.f.length; i++) { if (preset.f[i].k == "v") needV = true; else needA = true; }

    var added = 0, badParams = 0, missing = [], clipsHit = 0;
    var groups = [];
    if (needV) groups.push([true, qdTargets(seq.videoTracks, true)]);
    if (needA) groups.push([false, qdTargets(seq.audioTracks, false)]);
    for (var g = 0; g < groups.length; g++) {
        var isV = groups[g][0], targets = groups[g][1];
        var tracks = isV ? seq.videoTracks : seq.audioTracks;
        for (var t = 0; t < targets.length; t++) {
            var tIdx = targets[t][0], cIdx = targets[t][1];
            var clip = tracks[tIdx].clips[cIdx];
            var qItem = qdFindQE(isV ? qs.getVideoTrackAt(tIdx) : qs.getAudioTrackAt(tIdx), clip);
            clipsHit++;
            for (i = 0; i < preset.f.length; i++) {
                var f = preset.f[i];
                if ((f.k == "v") != isV) continue;
                var comp = null;
                var eff = isV ? qe.project.getVideoEffectByName(f.d) : qe.project.getAudioEffectByName(f.d);
                if (eff && qItem) {
                    try {
                        if (isV) qItem.addVideoEffect(eff); else qItem.addAudioEffect(eff);
                        clip = tracks[tIdx].clips[cIdx];
                        comp = clip.components[clip.components.numItems - 1];
                        added++;
                    } catch (e) { comp = null; }
                } else {
                    /* Motion / Opacity / Volume jaise built-in: clip pe pehle se hote hain */
                    for (var k = 0; k < clip.components.numItems; k++) {
                        var cc = clip.components[k];
                        if (cc.matchName == f.m || cc.displayName == f.d) { comp = cc; added++; break; }
                    }
                }
                if (!comp) { missing.push(f.d); continue; }
                badParams += qdSetParams(comp, f.p)[1];
            }
        }
    }
    if (!clipsHit) return qdErr("Select a clip (or put the playhead on one)");
    if (!added) return qdErr("Couldn't apply \"" + preset.name + "\"" + (missing.length ? ": " + missing.join(", ") + " not found" : ""));
    var notes = [];
    if (missing.length) notes.push(missing.length + " effect(s) not found: " + missing.join(", "));
    if (badParams) notes.push(badParams + " setting(s) couldn't be copied");
    return notes.length ? "OK:WARN:Applied \"" + preset.name + "\". " + notes.join(". ") : "OK:" + added;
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
