/* =========================================================================
 * Ahmedabad RTO Simulator (GJ-01) — Precision Bare-Hands Steering Controller
 * Local offline MediaPipe HandLandmarker (21 3D landmarks/hand) + HTTPS fallback.
 *
 * Key Precision Upgrades:
 * 1. Fresh-frame-only One-Euro Filter (real camera dt — zero staircase lag!)
 * 2. Foreground-only filter + temporal 2D hand-ID lock (ignores coworkers!)
 * 3. Flip-proof 2H wheel angle tracking (persistent L/R identity past +-75 deg)
 * 4. 3D-invariant fist/open-palm detection + hysteresis & debounce (no flicker)
 * 5. Exact 1:1 linear steering, 6% deadzone, [J] quick ZERO re-center shortcut
 * ========================================================================= */
(function () {
  "use strict";

  const API = window.RTO_CAM_STEER = {
    active: false,
    detected: false,
    steer: 0,        // -1 (left) .. 0 (center) .. +1 (right)
    carSteer: 0,     // live echoed steer from simulator physics
    autoGas: false,
    panelOpen: false,
    throttle: 0,
    brake: 0,
    handsCount: 0,
    handLocked: false,
    gesture: "OFF",  // "OFF" | "AUTO" | "GAS" | "COAST" | "BRAKE"
    mode: "MOVE",    // "MOVE" (slide hand L/R) | "2H" (rotate wheel) | "1H" (single hand)
    confidence: 0,
    aebState: "CLEAR", // "CLEAR" | "SLOW" | "BRAKE" (live feedback from simulator ADAS)
    aebDist: 99,
    toggle: null
  };

  // Standard 21-point MediaPipe hand skeleton connections
  const HAND_EDGES = [
    [0,1],[1,2],[2,3],[3,4],
    [0,5],[5,6],[6,7],[7,8],
    [5,9],[9,10],[10,11],[11,12],
    [9,13],[13,14],[14,15],[15,16],
    [13,17],[17,18],[18,19],[19,20],
    [0,17]
  ];

  // Calibration & control presets
  const SENS_DEG  = [60, 44, 28];       // 2H rotation degrees for full lock
  const SENS_SPAN = [0.38, 0.27, 0.19]; // MOVE/1H horizontal span for full lock
  const SENS_LBL  = ["SOFT", "NORM", "FAST"];
  const MODE_LIST = ["MOVE", "2H", "1H"];
  const HELP_TXT  = [
    "1 hand in center → slide <b>L / R</b> • <b>[J]</b> zero • <b>W/S</b> gas",
    "<b>2 hands</b> in rings → tilt like wheel • <b>[J]</b> zero",
    "Single hand locked → slide <b>L / R</b> • <b>[J]</b> zero"
  ];
  const DEADZONE = 0.06;

  let sensMode = 1;  // NORM
  let ctrlMode = 0;  // MOVE (default)
  let gasMode  = 0;  // 0=OFF, 1=AUTO, 2=DEPTH (close=brake, far=gas), 3=GRIP (fist=gas, palm=brake)
  let zeroAngle = 0; // calibrated neutral angle (rad) for 2H wheel
  let zeroX = 0.5;   // calibrated neutral X for MOVE / 1H
  let zeroDepth = 0; // calibrated resting palm size for DEPTH pedal (0 = auto-set on first hand)
  let lastDepth = 0.16;
  let filtDepth = 0.16;
  let depthWarm = 0;

  const video = document.createElement("video");
  video.autoplay = true;
  video.playsInline = true;
  video.muted = true;

  let stream = null;
  let rafId = 0;
  let handWorker = null;
  let workerReady = false;
  let workerBusy = false;
  let useWorker = false;
  let workerPendingTs = 0;
  let handLandmarker = null;
  let modelLoading = false;
  let modelError = null;
  let lastVideoTime = -1;
  let lastFreshTs = 0;
  let lastLoopTs = 0;
  let lostFrames = 0;
  let zeroFlash = 0;
  let freshFromWorker = false;
  let workerCamDt = 0.05;

  // Sweet-spot 256x192 capture canvas (accurate palm detection + 36% fewer pixels than 320x240!)
  const detCanvas = document.createElement("canvas");
  detCanvas.width = 256; detCanvas.height = 192;
  const detCtx = detCanvas.getContext("2d", { willReadFrequently: false });
  let minInferGapMs = 75; // ~10-13 Hz off-thread detection + 60 Hz smooth steering = ultra-low CPU!
  let avgInferMs = 22;
  let lastDrawTs = 0; // ~15 FPS preview canvas redraw (leaves maximum CPU/GPU for 3D game!)

  // Temporal hand-ID tracking state (stops swapping to another hand or flipping L/R!)
  let hasPrimaryLock = false;
  let lockX = 0.5, lockY = 0.5;
  let prevLX = 0.3, prevLY = 0.5, prevRX = 0.7, prevRY = 0.5;
  let has2HLock = false;

  // Smoothed outputs (updated ONLY on real camera frames!)
  let lastAngle = 0;
  let lastPalmX = 0.5;
  let lastPalmY = 0.5;
  let filtAngle = 0;
  let filtX = 0.5;
  let filtY = 0.5;

  // Hysteresis + debounce for 3D fist/open-palm gas/brake
  let gestureState = "COAST";
  let pendingGesture = "COAST";
  let pendingFrames = 0;

  // Cached detection result between duplicate rAF frames
  let cachedHands = [];

  function makeOneEuro(minCutoff, beta, dCutoff) {
    let xPrev = null, dxPrev = 0;
    function alpha(cutoff, dt) {
      const tau = 1.0 / (2.0 * Math.PI * cutoff);
      return 1.0 / (1.0 + tau / dt);
    }
    return {
      reset(v) { xPrev = v; dxPrev = 0; },
      filter(x, dt) {
        if (xPrev === null) { xPrev = x; dxPrev = 0; return x; }
        const cdt = Math.max(0.012, Math.min(0.12, dt));
        const dx = (x - xPrev) / cdt;
        const dxHat = alpha(dCutoff, cdt) * dx + (1 - alpha(dCutoff, cdt)) * dxPrev;
        dxPrev = dxHat;
        const cutoff = minCutoff + beta * Math.abs(dxHat);
        const a = alpha(cutoff, cdt);
        const xHat = a * x + (1 - a) * xPrev;
        xPrev = xHat;
        return xHat;
      }
    };
  }
  const angFilter   = makeOneEuro(1.5, 4.0, 1.0);
  const posFilter   = makeOneEuro(1.4, 3.8, 1.0);
  const pyFilter    = makeOneEuro(1.2, 2.5, 1.0);
  const depthFilter = makeOneEuro(1.1, 2.4, 1.0);

  // DOM refs
  const panel      = document.getElementById("cam-wheel-panel");
  const viewCanvas = document.getElementById("cam-wheel-canvas");
  const viewCtx    = viewCanvas ? viewCanvas.getContext("2d") : null;
  const statusEl   = document.getElementById("cam-wheel-status");
  const helpEl     = document.getElementById("cam-wheel-help");
  const steerBar   = document.getElementById("cam-wheel-bar-dot");
  const hudBtn     = document.getElementById("btn-cam-wheel");
  const btnMode    = document.getElementById("btn-cw-lock");
  const btnZero    = document.getElementById("btn-cw-zero");
  const btnSens    = document.getElementById("btn-cw-sens");
  const btnGas     = document.getElementById("btn-cw-gas");
  const btnClose   = document.getElementById("btn-cw-close");

  function setStatus(txt, col = "#38bdf8") {
    if (!statusEl) return;
    statusEl.textContent = txt;
    statusEl.style.color = col;
  }

  function syncButtons() {
    if (btnMode) {
      btnMode.textContent = MODE_LIST[ctrlMode];
      btnMode.classList.toggle("cw-on", ctrlMode === 0);
    }
    if (btnSens) btnSens.textContent = SENS_LBL[sensMode];
    if (btnGas) {
      const gLbl = ["GAS: OFF", "AUTO GAS", "DEPTH", "GRIP GAS"];
      btnGas.textContent = gLbl[gasMode] || "GAS: OFF";
      btnGas.classList.toggle("cw-on", gasMode !== 0);
    }
    if (helpEl) {
      if (gasMode === 2) {
        helpEl.innerHTML = "<b>CLOSE = BRAKE</b> • <b>FAR = GAS</b> • <b>[J]</b> set rest";
      } else if (gasMode === 3) {
        helpEl.innerHTML = "<b>Fist = GAS</b> • <b>Open palm = BRAKE</b> • <b>[J]</b> zero";
      } else {
        helpEl.innerHTML = HELP_TXT[ctrlMode];
      }
    }
  }

  // Lazy-load MediaPipe HandLandmarker:
  // - On http(s):// -> loads 100% locally offline from ./vendor/mediapipe/
  // - On file://     -> automatically uses official HTTPS CDN
  async function loadLandmarkerFrom(moduleUrl, wasmUrl, modelUrl) {
    const vision = await import(moduleUrl);
    const fileset = await vision.FilesetResolver.forVisionTasks(wasmUrl);
    const baseOpts = {
      baseOptions: {
        modelAssetPath: modelUrl,
        // CPU WASM SIMD avoids fighting Three.js for the SAME WebGL GPU queue (fixes 2-hand stutter!)
        delegate: "CPU"
      },
      runningMode: "VIDEO",
      // numHands: 2 lets MediaPipe SKIP the heavy full-frame Palm Detector once both hands are visible!
      numHands: 2,
      minHandDetectionConfidence: 0.40,
      minHandPresenceConfidence: 0.38,
      minTrackingConfidence: 0.40
    };
    try {
      return await vision.HandLandmarker.createFromOptions(fileset, baseOpts);
    } catch (cpuErr) {
      baseOpts.baseOptions.delegate = "GPU";
      return await vision.HandLandmarker.createFromOptions(fileset, baseOpts);
    }
  }

  // Try zero-jank background Web Worker first (keeps 3D game & webcam preview silky smooth!)
  function tryStartWorker() {
    if (location.protocol === "file:" || typeof Worker === "undefined" || typeof createImageBitmap === "undefined") {
      return Promise.resolve(false);
    }
    return new Promise(resolve => {
      let settled = false;
      const done = ok => { if (!settled) { settled = true; clearTimeout(timer); resolve(ok); } };
      let w;
      try {
        w = new Worker("./hand_worker.js");
      } catch (e) {
        done(false); return;
      }
      const timer = setTimeout(() => {
        try { w.terminate(); } catch (_) {}
        done(false);
      }, 12000); // generous 12s budget so slower laptops finish WASM compile off-thread!

      w.onmessage = ev => {
        const msg = ev.data;
        if (!msg) return;
        if (msg.type === "ready") {
          handWorker = w;
          workerReady = true;
          workerBusy = false;
          useWorker = true;
          console.info("[HAND CAM] Running off-thread in Web Worker (zero UI lag!).");
          done(true);
        } else if (msg.type === "result") {
          workerBusy = false;
          const now = msg.ts || performance.now();
          workerCamDt = lastFreshTs ? Math.max(0.02, Math.min(0.16, (now - lastFreshTs) / 1000)) : 0.05;
          lastFreshTs = now;
          if (msg.cost > 0) {
            avgInferMs = avgInferMs * 0.75 + msg.cost * 0.25;
            minInferGapMs = Math.max(75, Math.min(165, avgInferMs * 2.2));
          }
          cachedHands = filterOwnHands(msg.landmarks || []);
          freshFromWorker = true;
        } else if (msg.type === "error") {
          console.warn("[HAND CAM] Worker init failed, falling back to inline:", msg.error);
          try { w.terminate(); } catch (_) {}
          done(false);
        }
      };
      w.onerror = err => {
        console.warn("[HAND CAM] Worker error, falling back to inline:", err && err.message);
        try { w.terminate(); } catch (_) {}
        done(false);
      };

      const baseUrl = new URL("./vendor/mediapipe/", location.href).href;
      w.postMessage({
        type: "init",
        moduleUrl: baseUrl + "vision_bundle.mjs",
        wasmUrl: baseUrl + "wasm",
        modelUrl: baseUrl + "hand_landmarker.task"
      });
    });
  }

  async function ensureModel() {
    if (workerReady || handLandmarker) return true;
    if (modelLoading) return false;
    modelLoading = true;
    setStatus("Loading AI Hand Model...", "#38bdf8");

    // 1. Prefer dedicated off-thread Web Worker on http(s):// (ZERO main-thread stalls!)
    if (await tryStartWorker()) {
      modelLoading = false;
      modelError = null;
      return true;
    }

    // 2. Fallback: inline MediaPipe (for file:// tabs or browsers blocking Workers)
    const LOCAL = {
      mod: "./vendor/mediapipe/vision_bundle.mjs",
      wasm: "./vendor/mediapipe/wasm",
      model: "./vendor/mediapipe/hand_landmarker.task"
    };
    const CDN = {
      mod: "https://cdn.jsdelivr.net/npm/@mediapipe/tasks-vision@0.10.18/vision_bundle.mjs",
      wasm: "https://cdn.jsdelivr.net/npm/@mediapipe/tasks-vision@0.10.18/wasm",
      model: "https://storage.googleapis.com/mediapipe-models/hand_landmarker/hand_landmarker/float16/1/hand_landmarker.task"
    };
    const order = (location.protocol === "file:") ? [CDN, LOCAL] : [LOCAL, CDN];

    let lastErr = null;
    for (const src of order) {
      try {
        handLandmarker = await loadLandmarkerFrom(src.mod, src.wasm, src.model);
        modelLoading = false;
        modelError = null;
        return true;
      } catch (err) {
        lastErr = err;
        console.warn("[HAND CAM] Source failed:", src.mod, err);
      }
    }

    modelLoading = false;
    modelError = lastErr ? String(lastErr.message || lastErr) : "Model load failed";
    if (statusEl) {
      statusEl.innerHTML = 'Open <a href="http://127.0.0.1:8765/" style="color:#38bdf8;text-decoration:underline;">http://127.0.0.1:8765/</a>';
      statusEl.style.color = "#f87171";
    }
    return false;
  }

  function palmCenter(lm) {
    // Weighted center of rigid palm bones (wrist 0, index MCP 5, middle MCP 9, pinky MCP 17)
    const rx = (lm[0].x * 0.28 + lm[5].x * 0.24 + lm[9].x * 0.28 + lm[17].x * 0.20);
    const ry = (lm[0].y * 0.28 + lm[5].y * 0.24 + lm[9].y * 0.28 + lm[17].y * 0.20);
    return { x: 1 - rx, y: ry }; // mirrored screen space!
  }

  function palmSize(lm) {
    // 2D image span (strictly larger for hands closer to the laptop camera!)
    return Math.hypot(lm[9].x - lm[0].x, lm[9].y - lm[0].y);
  }

  // Keep ONLY the user's own closest foreground hand(s), ignoring background people!
  function filterOwnHands(rawHands) {
    if (!rawHands || rawHands.length === 0) return [];
    const scored = rawHands.map(lm => {
      const sz = palmSize(lm);
      const pc = palmCenter(lm);
      // Prefer large hands in foreground central driving zone
      const seatBias = Math.max(0.65, 1.15 - Math.abs(pc.x - 0.5) * 0.42 - Math.max(0, 0.28 - pc.y) * 0.85);
      return { lm, sz, pc, score: sz * seatBias };
    }).sort((a, b) => b.score - a.score);

    const primarySz = scored[0].sz;
    if (primarySz < 0.085) return []; // reject distant background hands!
    return scored
      .filter((h, i) => i === 0 || (i < 2 && h.sz >= primarySz * 0.58))
      .map(h => h.lm);
  }

  // Tilt-invariant 3D fingertip curl ratio (uses x, y, AND z from MediaPipe!)
  function handOpenRatio3D(lm) {
    const w = lm[0], m = lm[9];
    const scale = Math.hypot(m.x - w.x, m.y - w.y, (m.z || 0) - (w.z || 0)) || 0.001;
    const tips = [8, 12, 16, 20];
    let sum = 0;
    for (let i = 0; i < 4; i++) {
      const t = lm[tips[i]];
      sum += Math.hypot(t.x - w.x, t.y - w.y, (t.z || 0) - (w.z || 0)) / scale;
    }
    return sum * 0.25;
  }

  // Hysteresis + 3-frame debounce so GRIP GAS / BRAKE never flickers!
  function updateGripGesture(ratio) {
    let want = gestureState;
    if (gestureState === "GAS") {
      if (ratio > 1.78) want = "BRAKE";
      else if (ratio > 1.38) want = "COAST";
    } else if (gestureState === "BRAKE") {
      if (ratio < 1.24) want = "GAS";
      else if (ratio < 1.60) want = "COAST";
    } else {
      if (ratio < 1.24) want = "GAS";
      else if (ratio > 1.76) want = "BRAKE";
    }
    if (want === pendingGesture) {
      pendingFrames++;
      if (pendingFrames >= 3) gestureState = want;
    } else {
      pendingGesture = want;
      pendingFrames = 1;
    }
    return gestureState;
  }

  function palmDepthSize(lm) {
    // Average 3 rigid palm bones (wrist->index, wrist->middle, wrist->pinky) for tilt-stable distance!
    const w = lm[0];
    const d1 = Math.hypot(lm[5].x - w.x, lm[5].y - w.y);
    const d2 = Math.hypot(lm[9].x - w.x, lm[9].y - w.y);
    const d3 = Math.hypot(lm[17].x - w.x, lm[17].y - w.y);
    return (d1 + d2 + d3) / 3;
  }

  function applyGasMode(openRatio, rawDepth, camDt) {
    if (gasMode === 1) {
      API.autoGas = true; API.throttle = 0.44; API.brake = 0;
      API.gesture = "AUTO"; return "AUTO";
    }
    if (gasMode === 2) {
      // Hand Distance Pedal: CLOSE to camera (bigger palm) = BRAKE, FAR (smaller palm) = GAS!
      API.autoGas = true;
      lastDepth = rawDepth;
      if (zeroDepth <= 0.01) {
        depthWarm++;
        if (depthWarm >= 4) {
          zeroDepth = Math.max(0.09, Math.min(0.32, rawDepth));
          depthFilter.reset(zeroDepth);
        }
        API.throttle = 0; API.brake = 0; API.gesture = "COAST";
        return "COAST";
      }
      filtDepth = depthFilter.filter(rawDepth, camDt || 0.05);
      const rel = (filtDepth - zeroDepth) / zeroDepth; // + = closer (brake), - = farther (gas)
      const DEAD = 0.11;
      if (rel > DEAD) {
        const b = Math.max(0.18, Math.min(1.0, (rel - DEAD) / 0.28));
        API.throttle = 0; API.brake = b; API.gesture = "BRAKE";
        return "BRAKE";
      } else if (rel < -DEAD) {
        // Gentle controlled range capped smoothly around RTO driving speed
        const t = Math.max(0.16, Math.min(0.68, (-rel - DEAD) / 0.24));
        API.throttle = t; API.brake = 0; API.gesture = "GAS";
        return "GAS";
      }
      API.throttle = 0; API.brake = 0; API.gesture = "COAST";
      return "COAST";
    }
    if (gasMode === 3) {
      API.autoGas = true;
      const g = updateGripGesture(openRatio);
      if (g === "GAS")        { API.throttle = 0.42; API.brake = 0; }
      else if (g === "BRAKE") { API.throttle = 0;    API.brake = 0.85; }
      else                    { API.throttle = 0;    API.brake = 0; }
      API.gesture = g; return g;
    }
    API.autoGas = false; API.throttle = 0; API.brake = 0;
    API.gesture = "OFF"; return "OFF";
  }

  function applyCurve(norm, dead) {
    if (Math.abs(norm) <= dead) return 0;
    // Exact 1:1 linear precision response after clean deadzone
    return Math.sign(norm) * Math.max(0, Math.min(1, (Math.abs(norm) - dead) / (1 - dead)));
  }

  function drawHandSkeleton(lm, vw, vh, color) {
    viewCtx.strokeStyle = color;
    viewCtx.lineWidth = 1.6;
    viewCtx.beginPath();
    for (let i = 0; i < HAND_EDGES.length; i++) {
      const [a, b] = HAND_EDGES[i];
      viewCtx.moveTo((1 - lm[a].x) * vw, lm[a].y * vh);
      viewCtx.lineTo((1 - lm[b].x) * vw, lm[b].y * vh);
    }
    viewCtx.stroke();

    viewCtx.fillStyle = "#e0f2fe";
    for (let i = 0; i < lm.length; i++) {
      const px = (1 - lm[i].x) * vw, py = lm[i].y * vh;
      const r = (i === 0 || i === 4 || i === 8 || i === 12 || i === 16 || i === 20) ? 2.4 : 1.4;
      viewCtx.beginPath(); viewCtx.arc(px, py, r, 0, Math.PI * 2); viewCtx.fill();
    }
  }

  function drawVirtualWheel(cx, cy, rad, angleRad, color) {
    viewCtx.save();
    viewCtx.translate(cx, cy);
    viewCtx.rotate(angleRad);
    viewCtx.strokeStyle = color;
    viewCtx.lineWidth = 4.0;
    viewCtx.beginPath(); viewCtx.arc(0, 0, rad, 0, Math.PI * 2); viewCtx.stroke();
    viewCtx.lineWidth = 2.4;
    viewCtx.beginPath();
    viewCtx.moveTo(-rad * 0.94, 0); viewCtx.lineTo(rad * 0.94, 0);
    viewCtx.moveTo(0, 0); viewCtx.lineTo(0, rad * 0.94);
    viewCtx.stroke();
    viewCtx.fillStyle = "rgba(15, 23, 42, 0.92)";
    viewCtx.beginPath(); viewCtx.arc(0, 0, Math.max(6, rad * 0.2), 0, Math.PI * 2); viewCtx.fill();
    viewCtx.strokeStyle = "#fff";
    viewCtx.lineWidth = 1.3;
    viewCtx.stroke();
    // 12-o'clock top reference dot
    viewCtx.fillStyle = "#facc15";
    viewCtx.beginPath(); viewCtx.arc(0, -rad, 3.8, 0, Math.PI * 2); viewCtx.fill();
    viewCtx.restore();
  }

  function drawBadge(vw, txt, col) {
    viewCtx.fillStyle = "rgba(11, 17, 26, 0.78)";
    viewCtx.fillRect(vw * 0.5 - 56, 6, 112, 20);
    viewCtx.fillStyle = col;
    viewCtx.font = "bold 11px sans-serif";
    viewCtx.textAlign = "center";
    viewCtx.fillText(txt, vw * 0.5, 20);
  }

  function drawGesturePill(vw, g) {
    if (gasMode !== 2 && gasMode !== 3) return;
    const bg = g === "GAS" ? "rgba(22, 163, 74, 0.88)" : (g === "BRAKE" ? "rgba(220, 38, 38, 0.88)" : "rgba(51, 65, 85, 0.82)");
    let lbl = g === "BRAKE" ? "BRK" : g;
    if (gasMode === 2) {
      if (g === "GAS") lbl = `GAS ${Math.round(API.throttle * 100)}%`;
      else if (g === "BRAKE") lbl = `BRK ${Math.round(API.brake * 100)}%`;
      else lbl = "COAST";
    }
    const w = gasMode === 2 ? 56 : 42;
    viewCtx.fillStyle = bg;
    viewCtx.fillRect(vw - w - 6, 6, w, 18);
    viewCtx.fillStyle = "#fff";
    viewCtx.font = "bold 9px sans-serif";
    viewCtx.textAlign = "center";
    viewCtx.fillText(lbl, vw - w * 0.5 - 6, 18);
  }

  // Vertical live pedal gauge on left edge in DEPTH mode (CLOSE=red BRK up, FAR=green GAS down)
  function drawDepthPedalGauge(vh) {
    if (gasMode !== 2) return;
    const bx = 7, by = 32, bw = 10, bh = vh - 56;
    const midY = by + bh * 0.5;
    viewCtx.fillStyle = "rgba(15, 23, 42, 0.72)";
    viewCtx.fillRect(bx, by, bw, bh);
    if (API.brake > 0) {
      const h = Math.round((bh * 0.5) * API.brake);
      viewCtx.fillStyle = "#ef4444";
      viewCtx.fillRect(bx + 1, midY - h, bw - 2, h);
    } else if (API.throttle > 0) {
      const h = Math.round((bh * 0.5) * Math.min(1, API.throttle / 0.68));
      viewCtx.fillStyle = "#22c55e";
      viewCtx.fillRect(bx + 1, midY, bw - 2, h);
    }
    // Neutral center tick
    viewCtx.fillStyle = "#fff";
    viewCtx.fillRect(bx - 1, midY - 1, bw + 2, 2);
    viewCtx.font = "bold 8px sans-serif";
    viewCtx.textAlign = "left";
    viewCtx.fillStyle = "#fca5a5"; viewCtx.fillText("BRK", bx + 13, by + 7);
    viewCtx.fillStyle = "#86efac"; viewCtx.fillText("GAS", bx + 13, by + bh - 1);
  }

  // Pick same tracked single hand by 2D proximity (prevents jumping between hands!)
  function pickPrimaryHand(hands) {
    if (!hasPrimaryLock) {
      hasPrimaryLock = true;
      const pc = palmCenter(hands[0]);
      lockX = pc.x; lockY = pc.y;
      return hands[0];
    }
    let best = hands[0], bestD = 9;
    for (let i = 0; i < hands.length; i++) {
      const pc = palmCenter(hands[i]);
      const d = Math.hypot(pc.x - lockX, pc.y - lockY);
      if (d < bestD) { bestD = d; best = hands[i]; }
    }
    // Gentle hand switch only if previously locked hand disappeared
    const bpc = palmCenter(best);
    lockX = bpc.x; lockY = bpc.y;
    return best;
  }

  // Flip-proof L/R assignment for 2H steering wheel (tracks identity past +-75 deg!)
  function assignPairLR(h0, h1) {
    const p0 = palmCenter(h0), p1 = palmCenter(h1);
    if (!has2HLock) {
      has2HLock = true;
      const swap = p0.x > p1.x;
      const L = swap ? { lm: h1, p: p1 } : { lm: h0, p: p0 };
      const R = swap ? { lm: h0, p: p0 } : { lm: h1, p: p1 };
      prevLX = L.p.x; prevLY = L.p.y; prevRX = R.p.x; prevRY = R.p.y;
      return { L, R };
    }
    const costDirect = Math.hypot(p0.x - prevLX, p0.y - prevLY) + Math.hypot(p1.x - prevRX, p1.y - prevRY);
    const costSwap   = Math.hypot(p1.x - prevLX, p1.y - prevLY) + Math.hypot(p0.x - prevRX, p0.y - prevRY);
    const swap = costSwap < costDirect;
    const L = swap ? { lm: h1, p: p1 } : { lm: h0, p: p0 };
    const R = swap ? { lm: h0, p: p0 } : { lm: h1, p: p1 };
    prevLX = L.p.x; prevLY = L.p.y; prevRX = R.p.x; prevRY = R.p.y;
    return { L, R };
  }

  function loop(ts) {
    if (!API.active) return;
    rafId = requestAnimationFrame(loop);
    if (video.readyState < 2 || !viewCtx) return;

    const loopDt = lastLoopTs ? Math.max(0.008, Math.min(0.08, (ts - lastLoopTs) / 1000)) : 0.016;
    lastLoopTs = ts;

    // 2. Dispatch frame to off-thread Worker FIRST (never stalls main thread or Three.js!)
    let isFresh = false;
    let camDt = 0.055;
    if (useWorker && handWorker && workerReady) {
      if (freshFromWorker) {
        isFresh = true;
        camDt = workerCamDt;
        freshFromWorker = false;
      }
      if (!workerBusy && video.currentTime !== lastVideoTime && (ts - workerPendingTs) >= minInferGapMs) {
        lastVideoTime = video.currentTime;
        workerPendingTs = ts;
        workerBusy = true;
        const sendTs = performance.now();
        createImageBitmap(video, { resizeWidth: 256, resizeHeight: 192 })
          .then(bmp => {
            if (handWorker && API.active) {
              handWorker.postMessage({ type: "frame", bitmap: bmp, ts: sendTs }, [bmp]);
            } else {
              if (bmp && bmp.close) bmp.close();
              workerBusy = false;
            }
          })
          .catch(() => { workerBusy = false; });
      }
    } else if (handLandmarker) {
      // Inline fallback (only if Worker unavailable)
      const wantInfer = (video.currentTime !== lastVideoTime) && ((ts - lastFreshTs) >= minInferGapMs || lastFreshTs === 0);
      if (wantInfer) {
        isFresh = true;
        lastVideoTime = video.currentTime;
        camDt = lastFreshTs ? Math.max(0.03, Math.min(0.18, (ts - lastFreshTs) / 1000)) : 0.06;
        lastFreshTs = ts;
        try {
          detCtx.drawImage(video, 0, 0, 256, 192);
          const t0 = performance.now();
          const res = handLandmarker.detectForVideo(detCanvas, t0);
          const cost = performance.now() - t0;
          avgInferMs = avgInferMs * 0.75 + cost * 0.25;
          minInferGapMs = Math.max(85, Math.min(190, avgInferMs * 2.6));
          cachedHands = filterOwnHands((res && res.landmarks) ? res.landmarks : []);
        } catch (e) {
          cachedHands = [];
        }
      }
    }

    // Throttle preview Canvas2D redraw to ~15 FPS (gives maximum smoothness to the 3D driving view!)
    if (!isFresh && lastDrawTs > 0 && (ts - lastDrawTs) < 66) return;
    lastDrawTs = ts;

    // 1. Draw crisp mirrored live preview
    const vw = viewCanvas.width, vh = viewCanvas.height;
    viewCtx.save();
    viewCtx.translate(vw, 0); viewCtx.scale(-1, 1);
    viewCtx.drawImage(video, 0, 0, vw, vh);
    viewCtx.restore();
    viewCtx.fillStyle = "rgba(2, 6, 23, 0.16)";
    viewCtx.fillRect(0, 0, vw, vh);

    if (!workerReady && !handLandmarker) {
      if (!modelError) setStatus("Loading AI Hand Model...", "#38bdf8");
      return;
    }
    const hands = cachedHands;
    API.handsCount = hands.length;

    const wantMode  = MODE_LIST[ctrlMode];
    const useRotate = (wantMode === "2H") && hands.length >= 2;
    const useMove   = !useRotate && (wantMode === "MOVE" || wantMode === "1H") && hands.length >= 1;

    // Visual L / CENTER / R guide zones
    if (useMove || (wantMode !== "2H" && hands.length === 0)) {
      const zx = zeroX * vw;
      const deadW = DEADZONE * SENS_SPAN[sensMode] * vw;
      const fullW = SENS_SPAN[sensMode] * vw;
      viewCtx.fillStyle = "rgba(245, 158, 11, 0.14)";
      viewCtx.fillRect(0, 0, Math.max(0, zx - deadW), vh);
      viewCtx.fillRect(Math.min(vw, zx + deadW), 0, Math.max(0, vw - (zx + deadW)), vh);
      viewCtx.fillStyle = "rgba(74, 222, 128, 0.15)";
      viewCtx.fillRect(zx - deadW, 0, deadW * 2, vh);
      viewCtx.strokeStyle = "rgba(125, 211, 252, 0.80)";
      viewCtx.lineWidth = 1.4;
      viewCtx.setLineDash([4, 4]);
      viewCtx.beginPath(); viewCtx.moveTo(zx, 0); viewCtx.lineTo(zx, vh); viewCtx.stroke();
      viewCtx.setLineDash([]);
      if (hands.length === 0) {
        viewCtx.fillStyle = "rgba(255,255,255,0.78)";
        viewCtx.font = "bold 11px sans-serif";
        viewCtx.textAlign = "center";
        viewCtx.fillText("◀ LEFT", zx * 0.46, vh * 0.52);
        viewCtx.fillText("RIGHT ▶", zx + (vw - zx) * 0.54, vh * 0.52);
        viewCtx.strokeStyle = "rgba(74, 222, 128, 0.88)";
        viewCtx.lineWidth = 2;
        viewCtx.setLineDash([4, 3]);
        viewCtx.beginPath(); viewCtx.arc(zx, vh * 0.52, 18, 0, Math.PI * 2); viewCtx.stroke();
        viewCtx.setLineDash([]);
      }
      // Calibrated tick ruler
      viewCtx.strokeStyle = "rgba(226, 232, 240, 0.48)";
      viewCtx.lineWidth = 1;
      viewCtx.beginPath();
      viewCtx.moveTo(zx - fullW, vh - 8); viewCtx.lineTo(zx + fullW, vh - 8);
      [-1, -0.5, 0, 0.5, 1].forEach(t => {
        const tx = zx + t * fullW;
        viewCtx.moveTo(tx, vh - (t === 0 ? 13 : 11)); viewCtx.lineTo(tx, vh - 5);
      });
      viewCtx.stroke();
    } else if (wantMode === "2H" && hands.length < 2) {
      viewCtx.strokeStyle = "rgba(74, 222, 128, 0.78)";
      viewCtx.lineWidth = 2;
      viewCtx.setLineDash([4, 3]);
      viewCtx.beginPath();
      viewCtx.arc(vw * 0.27, vh * 0.56, 20, 0, Math.PI * 2);
      viewCtx.arc(vw * 0.73, vh * 0.56, 20, 0, Math.PI * 2);
      viewCtx.stroke();
      viewCtx.setLineDash([]);
      viewCtx.strokeStyle = "rgba(125, 211, 252, 0.45)";
      viewCtx.beginPath(); viewCtx.moveTo(vw * 0.27, vh * 0.56); viewCtx.lineTo(vw * 0.73, vh * 0.56); viewCtx.stroke();
      viewCtx.fillStyle = "rgba(255,255,255,0.84)";
      viewCtx.font = "bold 10px sans-serif";
      viewCtx.textAlign = "center";
      viewCtx.fillText("L HAND", vw * 0.27, vh * 0.56 + 34);
      viewCtx.fillText("R HAND", vw * 0.73, vh * 0.56 + 34);
    }

    if (useRotate) {
      hasPrimaryLock = false;
      const { L, R } = assignPairLR(hands[0], hands[1]);
      drawHandSkeleton(L.lm, vw, vh, "rgba(74, 222, 128, 0.88)");
      drawHandSkeleton(R.lm, vw, vh, "rgba(74, 222, 128, 0.88)");

      // Flip-proof full wheel angle (works smoothly past +-75 deg!)
      const rawAng = Math.atan2(R.p.y - L.p.y, R.p.x - L.p.x);
      lastAngle = rawAng;
      if (isFresh) filtAngle = angFilter.filter(rawAng, camDt);

      const maxRad = (SENS_DEG[sensMode] * Math.PI) / 180;
      const targetSteer = applyCurve((filtAngle - zeroAngle) / maxRad, DEADZONE);
      API.steer = targetSteer;
      API.detected = true;
      API.handLocked = true;
      API.confidence = 1.0;
      lostFrames = 0;

      const pairDepth = (palmDepthSize(L.lm) + palmDepthSize(R.lm)) * 0.5;
      const g = isFresh ? applyGasMode((handOpenRatio3D(L.lm) + handOpenRatio3D(R.lm)) * 0.5, pairDepth, camDt) : API.gesture;
      const cx = ((L.p.x + R.p.x) * 0.5) * vw;
      const cy = ((L.p.y + R.p.y) * 0.5) * vh;
      const rad = Math.max(22, Math.min(54, Math.hypot((R.p.x - L.p.x) * vw, (R.p.y - L.p.y) * vh) * 0.52));
      const wCol = g === "BRAKE" ? "#f87171" : (Math.abs(targetSteer) < 0.02 ? "#4ade80" : "#38bdf8");
      drawVirtualWheel(cx, cy, rad, filtAngle - zeroAngle, wCol);

      viewCtx.fillStyle = "#facc15";
      viewCtx.beginPath();
      viewCtx.arc(L.p.x * vw, L.p.y * vh, 4, 0, Math.PI * 2);
      viewCtx.arc(R.p.x * vw, R.p.y * vh, 4, 0, Math.PI * 2);
      viewCtx.fill();

      const deg = Math.round((typeof API.carSteer === "number" ? API.carSteer : targetSteer) * 34);
      const badgeTxt = Math.abs(deg) < 2 ? "● STRAIGHT" : (deg < 0 ? `◀ LEFT ${Math.abs(deg)}°` : `RIGHT ${deg}° ▶`);
      drawBadge(vw, badgeTxt, wCol);
      drawGesturePill(vw, g);
      drawDepthPedalGauge(vh);
      setStatus(`2H • ${badgeTxt.replace("● ", "")}${(gasMode === 2 || gasMode === 3) ? " • " + g : ""}`, wCol);
    } else if (useMove) {
      has2HLock = false;
      const lm = pickPrimaryHand(hands);
      const p = palmCenter(lm);
      drawHandSkeleton(lm, vw, vh, "rgba(74, 222, 128, 0.92)");

      lastPalmX = p.x; lastPalmY = p.y;
      if (isFresh) {
        filtX = posFilter.filter(p.x, camDt);
        filtY = pyFilter.filter(p.y, camDt);
      }

      const norm = (filtX - zeroX) / SENS_SPAN[sensMode];
      const targetSteer = applyCurve(norm, DEADZONE);
      API.steer = targetSteer;
      API.detected = true;
      API.handLocked = true;
      API.confidence = 1.0;
      lostFrames = 0;

      const g = isFresh ? applyGasMode(handOpenRatio3D(lm), palmDepthSize(lm), camDt) : API.gesture;
      const px = filtX * vw, py = filtY * vh, zx = zeroX * vw;
      const showAng = (typeof API.carSteer === "number" ? API.carSteer : targetSteer) * Math.PI * 0.85;
      const dirCol = g === "BRAKE" ? "#f87171" : (Math.abs(targetSteer) < 0.02 ? "#4ade80" : "#facc15");

      viewCtx.strokeStyle = dirCol;
      viewCtx.lineWidth = 3.0;
      viewCtx.beginPath(); viewCtx.moveTo(zx, py); viewCtx.lineTo(px, py); viewCtx.stroke();
      drawVirtualWheel(px, py, 20, showAng, dirCol);

      const deg = Math.round((typeof API.carSteer === "number" ? API.carSteer : targetSteer) * 34);
      const badgeTxt = Math.abs(deg) < 2 ? "● STRAIGHT" : (deg < 0 ? `◀ LEFT ${Math.abs(deg)}°` : `RIGHT ${deg}° ▶`);
      drawBadge(vw, badgeTxt, dirCol);
      drawGesturePill(vw, g);
      drawDepthPedalGauge(vh);
      setStatus(`${badgeTxt.replace("● ", "")}${(gasMode === 2 || gasMode === 3) ? " • " + g : ""}`, dirCol);
    } else {
      lostFrames++;
      if (lostFrames > 6) {
        API.detected = false;
        API.handLocked = false;
        API.confidence = 0;
        hasPrimaryLock = false;
        has2HLock = false;
        API.steer *= Math.pow(0.84, loopDt * 60);
        if (Math.abs(API.steer) < 0.01) API.steer = 0;
        API.throttle = 0; API.brake = 0;
        setStatus(wantMode === "2H" ? "Show BOTH hands in rings" : "Hold 1 hand in center circle", "#fb923c");
      }
    }

    // Crisp pulse confirmation ring when pressing ZERO / [J]
    if (zeroFlash > 0) {
      viewCtx.strokeStyle = `rgba(255,255,255,${zeroFlash.toFixed(2)})`;
      viewCtx.lineWidth = 3;
      viewCtx.beginPath(); viewCtx.arc(zeroX * vw, vh * 0.52, 16 + (1 - zeroFlash) * 28, 0, Math.PI * 2); viewCtx.stroke();
      zeroFlash = Math.max(0, zeroFlash - loopDt * 2.8);
    }

    // Crisp live ADAS obstacle warning strip along bottom of preview when Gas Mode triggers auto-brake!
    if (API.autoGas && API.aebState && API.aebState !== "CLEAR") {
      const isBrk = API.aebState === "BRAKE";
      viewCtx.fillStyle = isBrk ? "rgba(220, 38, 38, 0.90)" : "rgba(217, 119, 6, 0.90)";
      viewCtx.fillRect(0, vh - 21, vw, 21);
      viewCtx.fillStyle = "#fff";
      viewCtx.font = "bold 10px sans-serif";
      viewCtx.textAlign = "center";
      viewCtx.fillText(
        isBrk ? `AUTO-BRAKE • OBJECT ${API.aebDist.toFixed(1)}m` : `SLOWING • OBJECT ${API.aebDist.toFixed(1)}m`,
        vw * 0.5, vh - 7
      );
    }

    if (steerBar) {
      const disp = (typeof API.carSteer === "number" && API.detected) ? API.carSteer : API.steer;
      steerBar.style.left = `${Math.max(4, Math.min(96, 50 + disp * 46))}%`;
    }
  }

  function calibrateZero() {
    if (API.handsCount >= 1 && lastDepth > 0.05) {
      zeroDepth = Math.max(0.09, Math.min(0.32, lastDepth));
      depthFilter.reset(zeroDepth);
    }
    if (MODE_LIST[ctrlMode] === "2H" && API.handsCount >= 2) {
      zeroAngle = Math.max(-0.55, Math.min(0.55, lastAngle));
      angFilter.reset(zeroAngle);
      API.steer = 0;
      zeroFlash = 1.0;
      setStatus(gasMode === 2 ? "WHEEL + REST DIST SET ✓" : "2H WHEEL ZEROED ✓", "#4ade80");
    } else if (API.handsCount >= 1) {
      zeroX = Math.max(0.22, Math.min(0.78, lastPalmX));
      posFilter.reset(zeroX);
      API.steer = 0;
      zeroFlash = 1.0;
      setStatus(gasMode === 2 ? "CENTER + REST DIST SET ✓" : "CENTER SET ✓", "#4ade80");
    } else {
      zeroAngle = 0; zeroX = 0.5; zeroDepth = 0; depthWarm = 0;
      posFilter.reset(0.5); angFilter.reset(0);
      zeroFlash = 1.0;
      setStatus("Reset to center ✓", "#facc15");
    }
  }

  async function startCamera() {
    if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
      if (panel) panel.classList.remove("hidden");
      API.panelOpen = true;
      setStatus("Camera API not supported", "#ef4444");
      return;
    }
    if (panel) panel.classList.remove("hidden");
    API.panelOpen = true;
    syncButtons();
    setStatus("Opening camera...", "#38bdf8");
    try {
      stream = await navigator.mediaDevices.getUserMedia({
        video: { facingMode: "user", width: { ideal: 320 }, height: { ideal: 240 }, frameRate: { ideal: 24 } },
        audio: false
      });
      video.srcObject = stream;
      video.onstalled = () => { if (API.active) video.play().catch(() => {}); };
      await video.play();
      API.active = true;
      lostFrames = 0; lastFreshTs = 0; lastLoopTs = 0; lastVideoTime = -1; lastDrawTs = 0;
      minInferGapMs = 75; avgInferMs = 22; workerBusy = false; workerPendingTs = 0; freshFromWorker = false;
      hasPrimaryLock = false; has2HLock = false; cachedHands = [];
      API.steer = 0; API.throttle = 0; API.brake = 0;
      if (hudBtn) hudBtn.className = "chip-btn chip-green";
      rafId = requestAnimationFrame(loop);
      ensureModel();
    } catch (err) {
      API.active = false;
      if (hudBtn) hudBtn.className = "chip-btn chip-red";
      setStatus("Allow camera access to steer", "#ef4444");
    }
  }

  function stopCamera() {
    API.active = false; API.detected = false; API.handLocked = false; API.panelOpen = false;
    API.steer = 0; API.throttle = 0; API.brake = 0;
    API.autoGas = false; API.handsCount = 0; API.confidence = 0; API.gesture = "OFF";
    API.aebState = "CLEAR"; API.aebDist = 99;
    lostFrames = 0; lastFreshTs = 0; lastLoopTs = 0; lastVideoTime = -1;
    hasPrimaryLock = false; has2HLock = false; zeroFlash = 0; freshFromWorker = false; workerBusy = false; workerPendingTs = 0;
    zeroDepth = 0; depthWarm = 0;
    gestureState = "COAST"; pendingGesture = "COAST"; pendingFrames = 0;
    cachedHands = [];
    if (rafId) { cancelAnimationFrame(rafId); rafId = 0; }
    if (stream) { stream.getTracks().forEach(t => t.stop()); stream = null; }
    video.srcObject = null;
    if (panel) panel.classList.add("hidden");
    if (hudBtn) hudBtn.className = "chip-btn chip-dark";
    setStatus("CAM OFF", "#94a3b8");
  }

  function toggleCameraWheel() {
    if (API.active || (panel && !panel.classList.contains("hidden"))) stopCamera();
    else startCamera();
  }
  API.toggle = toggleCameraWheel;

  if (hudBtn)   hudBtn.onclick = toggleCameraWheel;
  if (btnClose) btnClose.onclick = stopCamera;
  if (btnMode)  btnMode.onclick = () => {
    ctrlMode = (ctrlMode + 1) % 3;
    API.mode = MODE_LIST[ctrlMode];
    hasPrimaryLock = false; has2HLock = false;
    syncButtons();
  };
  if (btnZero)  btnZero.onclick = calibrateZero;
  if (btnSens)  btnSens.onclick = () => {
    sensMode = (sensMode + 1) % 3;
    syncButtons();
  };
  if (btnGas)   btnGas.onclick = () => {
    gasMode = (gasMode + 1) % 4;
    API.autoGas = gasMode !== 0;
    API.throttle = gasMode === 1 ? 0.44 : 0; // crisp AUTO GAS cruise!
    API.brake = 0;
    gestureState = "COAST"; pendingGesture = "COAST"; pendingFrames = 0;
    if (gasMode === 2) { zeroDepth = 0; depthWarm = 0; }
    if (gasMode === 0) { API.gesture = "OFF"; API.aebState = "CLEAR"; API.aebDist = 99; }
    else if (gasMode === 1) { API.gesture = "AUTO"; }
    syncButtons();
  };

  syncButtons();

  document.addEventListener("visibilitychange", () => {
    if (!document.hidden && API.active && stream) {
      lastLoopTs = 0; lastFreshTs = 0; lastVideoTime = -1;
      video.play().catch(() => {});
    }
  });

  window.addEventListener("keydown", e => {
    if (e.repeat) return;
    if (e.target && (e.target.tagName === "INPUT" || e.target.tagName === "TEXTAREA")) return;
    if (e.code === "KeyK") toggleCameraWheel();
    if (e.code === "KeyJ" && API.active) calibrateZero();
  });
})();
