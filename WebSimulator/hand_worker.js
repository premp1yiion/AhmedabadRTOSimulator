/* =========================================================================
 * Ahmedabad RTO Simulator (GJ-01) — Off-Thread MediaPipe Hand Worker
 * Runs HandLandmarker (CPU WASM SIMD, numHands: 2) completely OFF the main
 * UI / WebGL thread so Three.js & the webcam preview NEVER lag or hitch!
 * Classic worker so MediaPipe's internal importScripts(wasmLoader) works natively.
 * ========================================================================= */
"use strict";

let handLandmarker = null;
let ready = false;
let busy = false;

self.onmessage = async function (ev) {
  const msg = ev.data;
  if (!msg) return;

  if (msg.type === "init") {
    try {
      const vision = await import(msg.moduleUrl);
      const fileset = await vision.FilesetResolver.forVisionTasks(msg.wasmUrl);
      handLandmarker = await vision.HandLandmarker.createFromOptions(fileset, {
        baseOptions: {
          modelAssetPath: msg.modelUrl,
          delegate: "CPU"
        },
        runningMode: "VIDEO",
        numHands: 2,
        minHandDetectionConfidence: 0.40,
        minHandPresenceConfidence: 0.38,
        minTrackingConfidence: 0.40
      });
      ready = true;
      self.postMessage({ type: "ready" });
    } catch (err) {
      self.postMessage({ type: "error", error: String(err && err.message ? err.message : err) });
    }
    return;
  }

  if (msg.type === "frame") {
    const bmp = msg.bitmap;
    if (!ready || !handLandmarker || busy) {
      if (bmp && bmp.close) bmp.close();
      return;
    }
    busy = true;
    const t0 = performance.now();
    try {
      const res = handLandmarker.detectForVideo(bmp, msg.ts);
      const landmarks = (res && res.landmarks) ? res.landmarks : [];
      const cost = performance.now() - t0;
      self.postMessage({ type: "result", landmarks, ts: msg.ts, cost });
    } catch (err) {
      self.postMessage({ type: "result", landmarks: [], ts: msg.ts, cost: 0 });
    } finally {
      if (bmp && bmp.close) bmp.close();
      busy = false;
    }
    return;
  }

  if (msg.type === "close") {
    try { if (handLandmarker && handLandmarker.close) handLandmarker.close(); } catch (_) {}
    handLandmarker = null; ready = false; busy = false;
    self.close();
  }
};
