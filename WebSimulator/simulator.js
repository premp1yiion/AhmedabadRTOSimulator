/* =====================================================================
 * Ahmedabad RTO 3D Driving Test Simulator (GJ-01) — v2 High-FPS Edition
 * Fixes: mirror lag, z-fighting, kerb phasing, ramp snapping, jittery
 * physics, rear-view obstruction, and flat lighting. Adds procedural
 * sky dome, rich 512px textures, road ribbons, RTO facade, cones,
 * contact shadows, sliding collision response, and quality presets.
 * ===================================================================== */
(function () {
  "use strict";

  if (typeof THREE === "undefined") {
    document.getElementById("cdn-warning").classList.remove("hidden");
    return;
  }

  // -------------------- CONFIG (Official Ahmedabad RTO GJ-01 6-Step Diagram) --------------------
  // Right-handed top-down map: North/UP = -Z, South/DOWN = +Z, East/RIGHT = +X, West/LEFT = -X.
  // Every turn in 3D matches the diagram BOTH inside the car AND on the minimap!
  const STAGES = [
    {
      id: "GradientSlope",
      title: "1. Entry → 2. Slope Test",
      desc: "Go straight North from ENTRY, turn LEFT [Z] onto the top ramp heading West, stop inside the yellow box for 1.5s, then climb over (<30 cm rollback).",
      tip: "Use Handbrake [Space] in the yellow box, add gentle [W], then release [Space].",
      maxSpeed: 30, timeLimit: 120,
      spawn: { x: 58, z: 38, yaw: Math.PI }
    },
    {
      id: "ParallelParking",
      title: "3. Parallel Parking",
      desc: "Turn LEFT [Z] onto the West road. The bay is on your LEFT (inner side). Signal [Z], pass it, reverse [R] inside for 2s, then exit with [X].",
      tip: "Try TOP view [V] or FPP live wing mirrors while reversing slowly.",
      maxSpeed: 30, timeLimit: 90,
      spawn: { x: -58, z: -18, yaw: 0 }
    },
    {
      id: "Figure8",
      title: "4. Figure-8 Maneuver",
      desc: "Turn LEFT [Z] onto the South road, enter the tilted Figure-8 via the single orange IN/OUT gate, drive both loops, and exit the same gate.",
      tip: "Hold steady 8–12 km/h and look ahead toward the next bend.",
      maxSpeed: 30, timeLimit: 90,
      spawn: { x: -38.5, z: 20.5, yaw: Math.PI - 0.36 }
    },
    {
      id: "ReverseS",
      title: "5. Dead End #1 → Reverse-S",
      desc: "Drive East to Dead End #1, shift into Reverse [R], and reverse North up the S-curve all the way to Dead End #2.",
      tip: "Forward gear fails Reverse-S! Keep 4–7 km/h and watch both wing mirrors.",
      maxSpeed: 30, timeLimit: 180,
      spawn: { x: 24, z: 24, yaw: Math.PI / 2 }
    },
    {
      id: "FinalExit",
      title: "6. Exit / Finish",
      desc: "Shift to Drive [D], go East past Dead End #2, turn RIGHT [X] down the Exit road, and stop inside the Finish box.",
      tip: "Slow smoothly before the red STOP line and pull handbrake [Space].",
      maxSpeed: 30, timeLimit: 90,
      spawn: { x: 4, z: -18, yaw: Math.PI / 2 }
    }
  ];

  const RULES = {
    SeatbeltNotFastened: { label: "Seatbelt not fastened", sev: "Major", pts: 10, cd: 4.5, tip: "Fasten your seatbelt (B) before shifting or moving the car." },
    MissingIndicator:    { label: "Indicator not used", sev: "Minor", pts: 5, cd: 3.5, tip: "Use Left (Z) or Right (X) signals before turns, parking, and exits." },
    CurbHit:             { label: "Track curb touched", sev: "Major", pts: 15, cd: 1.6, tip: "Take turns slightly wider at lower speed to keep tires clear of kerbs." },
    SensorPoleHit:       { label: "IR sensor pole hit", sev: "Disqualification", pts: 35, cd: 1.8, tip: "Monitor wing mirrors and hood corners to keep clearance from poles." },
    ExcessiveSpeed:      { label: "Speed too high for maneuver", sev: "Minor", pts: 6, cd: 3.2, tip: "Keep speed at or below 30 km/h across the track." },
    SlopeRollback:       { label: "Excessive rollback (>30 cm)", sev: "Disqualification", pts: 35, cd: 2.8, tip: "Hold handbrake on the ramp until engine torque/clutch bites forward." },
    SlopeStopMissed:     { label: "Missed gradient stop box", sev: "Major", pts: 15, cd: 3.0, tip: "Stop completely inside the yellow sensor box midway up the ramp." },
    SuddenBraking:       { label: "Sudden harsh braking", sev: "Minor", pts: 4, cd: 2.8, tip: "Modulate brakes smoothly rather than slamming them." },
    EngineStall:         { label: "Engine stalled", sev: "Minor", pts: 5, cd: 3.0, tip: "Ease clutch gradually with slight throttle. Press I to restart." },
    StageTimeout:        { label: "Stage time limit exceeded", sev: "Disqualification", pts: 30, cd: 10.0, tip: "Practice smooth transitions in Practice Mode to beat stage timers." },
    IncorrectGear:       { label: "Incorrect gear used", sev: "Minor", pts: 5, cd: 4.0, tip: "Use Reverse (R) when backing through Reverse-S." }
  };

  const RAMP = { xStart: -15, xEast: 22, lenUp: 16, crestLen: 5, lenDown: 16, height: 3.0, zCenter: -32, halfW: 2.55 };
  const PARKING = { cx: -53.8, cz: -2.0, length: 8.4, width: 3.35 };
  const FIG8 = { cA: { x: -29.2, z: 2.8 }, cB: { x: -17.8, z: -6.8 }, rMid: 7.4, laneW: 4.5, rIn: 5.15, rOut: 9.65 };
  const REV_S = { xStart: 16, xEnd: 14, zStart: 22, zEnd: -16, amp: -5.2, laneW: 5.0 };

  // -------------------- WEB AUDIO --------------------
  const AudioSys = {
    ctx: null, master: null, engOsc: null, engOsc2: null, engGain: null, engFilter: null,
    hornOsc1: null, hornOsc2: null, hornGain: null,
    tireGain: null, volume: 0.75, muted: false, initDone: false,
    init() {
      if (this.initDone) { if (this.ctx && this.ctx.state === "suspended") this.ctx.resume(); return; }
      try {
        const AC = window.AudioContext || window.webkitAudioContext;
        this.ctx = new AC();
        this.master = this.ctx.createGain();
        this.master.gain.value = this.muted ? 0 : this.volume;
        this.master.connect(this.ctx.destination);

        this.engOsc = this.ctx.createOscillator();
        this.engOsc.type = "sawtooth"; this.engOsc.frequency.value = 50;
        this.engOsc2 = this.ctx.createOscillator();
        this.engOsc2.type = "triangle"; this.engOsc2.frequency.value = 100;
        this.engFilter = this.ctx.createBiquadFilter();
        this.engFilter.type = "lowpass"; this.engFilter.frequency.value = 240;
        this.engGain = this.ctx.createGain(); this.engGain.gain.value = 0;

        this.engOsc.connect(this.engFilter);
        this.engOsc2.connect(this.engFilter);
        this.engFilter.connect(this.engGain);
        this.engGain.connect(this.master);
        this.engOsc.start(); this.engOsc2.start();

        // Dual-tone Indian hatchback horn (410 Hz + 510 Hz)
        this.hornOsc1 = this.ctx.createOscillator(); this.hornOsc1.type = "sawtooth"; this.hornOsc1.frequency.value = 410;
        this.hornOsc2 = this.ctx.createOscillator(); this.hornOsc2.type = "sawtooth"; this.hornOsc2.frequency.value = 510;
        const hFilt = this.ctx.createBiquadFilter(); hFilt.type = "lowpass"; hFilt.frequency.value = 1700;
        this.hornGain = this.ctx.createGain(); this.hornGain.gain.value = 0;
        this.hornOsc1.connect(hFilt); this.hornOsc2.connect(hFilt); hFilt.connect(this.hornGain); this.hornGain.connect(this.master);
        this.hornOsc1.start(); this.hornOsc2.start();

        const buf = this.ctx.createBuffer(1, this.ctx.sampleRate, this.ctx.sampleRate);
        const ch = buf.getChannelData(0);
        for (let i = 0; i < ch.length; i++) ch[i] = Math.random() * 2 - 1;
        const src = this.ctx.createBufferSource(); src.buffer = buf; src.loop = true;
        const bp = this.ctx.createBiquadFilter(); bp.type = "bandpass"; bp.frequency.value = 1120; bp.Q.value = 2.4;
        this.tireGain = this.ctx.createGain(); this.tireGain.gain.value = 0;
        src.connect(bp); bp.connect(this.tireGain); this.tireGain.connect(this.master);
        src.start();
        this.initDone = true;
      } catch (e) {}
    },
    setVolume(v) { this.volume = v; if (this.master) this.master.gain.value = this.muted ? 0 : v; },
    setMuted(m) { this.muted = m; if (this.master) this.master.gain.value = m ? 0 : this.volume; },
    setHorn(on) { if (this.initDone && this.hornGain) this.hornGain.gain.setTargetAtTime(on ? 0.14 : 0, this.ctx.currentTime, 0.02); },
    seatbelt() { this.tone(1650, 0.035, 0.14, "square"); setTimeout(() => this.tone(2200, 0.045, 0.12, "square"), 48); },
    handbrake() { for (let k = 0; k < 3; k++) setTimeout(() => this.tone(900 + k * 100, 0.025, 0.09, "square"), k * 34); },
    updateEngine(rpm, active, thr, spd, steerMag) {
      if (!this.initDone) return;
      const now = this.ctx.currentTime;
      if (active) {
        const f = 40 + (rpm / 6000) * 118;
        this.engOsc.frequency.setTargetAtTime(f, now, 0.06);
        this.engOsc2.frequency.setTargetAtTime(f * 1.98, now, 0.06);
        this.engFilter.frequency.setTargetAtTime(200 + (rpm / 6000) * 480 + thr * 180, now, 0.06);
        this.engGain.gain.setTargetAtTime(0.035 + thr * 0.045 + (rpm / 6000) * 0.03, now, 0.07);
      } else {
        this.engGain.gain.setTargetAtTime(0, now, 0.08);
      }
      const tire = (spd > 15 && steerMag > 0.65) ? Math.min(0.055, (spd - 15) * 0.004) : 0;
      this.tireGain.gain.setTargetAtTime(tire, now, 0.08);
    },
    tone(freq, dur, vol, type = "sine") {
      if (!this.initDone) return;
      const now = this.ctx.currentTime;
      const o = this.ctx.createOscillator(), g = this.ctx.createGain();
      o.type = type; o.frequency.setValueAtTime(freq, now);
      g.gain.setValueAtTime(vol, now);
      g.gain.exponentialRampToValueAtTime(0.001, now + dur);
      o.connect(g); g.connect(this.master); o.start(now); o.stop(now + dur + 0.01);
    },
    tick(h) { this.tone(h ? 1140 : 860, 0.04, 0.12, "square"); },
    gear() { this.tone(170, 0.08, 0.2, "triangle"); },
    parkBeep() { this.tone(1980, 0.075, 0.13, "sine"); },
    thud() { this.tone(88, 0.19, 0.28, "sawtooth"); },
    chime(ok) {
      this.tone(ok ? 523 : 330, 0.12, 0.15, "triangle");
      setTimeout(() => this.tone(ok ? 659 : 260, 0.22, 0.14, "triangle"), 110);
    }
  };

  // -------------------- HIGH-RES PROCEDURAL TEXTURES --------------------
  function makeAsphaltTex(darkness = 48, repX = 12, repY = 12) {
    const c = document.createElement("canvas"); c.width = c.height = 1024;
    const ctx = c.getContext("2d"); ctx.scale(2, 2);
    ctx.fillStyle = `rgb(${darkness},${darkness + 2},${darkness + 6})`;
    ctx.fillRect(0, 0, 512, 512);
    // Subtle weathering & Gujarat dust mottling patches
    for (let i = 0; i < 65; i++) {
      const gx = Math.random() * 512, gy = Math.random() * 512, r = 24 + Math.random() * 80;
      const gr = ctx.createRadialGradient(gx, gy, 4, gx, gy, r);
      const shade = Math.random() > 0.48 ? "rgba(218,198,162,0.055)" : "rgba(0,0,0,0.085)";
      gr.addColorStop(0, shade); gr.addColorStop(1, "rgba(0,0,0,0)");
      ctx.fillStyle = gr; ctx.beginPath(); ctx.arc(gx, gy, r, 0, Math.PI * 2); ctx.fill();
    }
    // Hairline tar cracks
    ctx.strokeStyle = "rgba(18,18,20,0.34)"; ctx.lineWidth = 1.2;
    for (let k = 0; k < 7; k++) {
      let cx = Math.random() * 512, cy = Math.random() * 512;
      ctx.beginPath(); ctx.moveTo(cx, cy);
      for (let s = 0; s < 10; s++) { cx += (Math.random() - 0.5) * 32; cy += (Math.random() - 0.5) * 32; ctx.lineTo(cx, cy); }
      ctx.stroke();
    }
    // Crisp stone aggregate grain (light quartz + dark bitumen)
    for (let i = 0; i < 70000; i++) {
      const d = darkness - 22 + Math.floor(Math.random() * 48);
      ctx.fillStyle = `rgb(${d + 3},${d + 2},${d})`;
      ctx.fillRect(Math.random() * 512, Math.random() * 512, 1.3, 1.3);
    }
    for (const x of [140, 372]) { const g = ctx.createLinearGradient(x - 45, 0, x + 45, 0); g.addColorStop(0, "rgba(0,0,0,0)"); g.addColorStop(0.5, "rgba(0,0,0,0.13)"); g.addColorStop(1, "rgba(0,0,0,0)"); ctx.fillStyle = g; ctx.fillRect(x - 45, 0, 90, 512); }
    const t = new THREE.CanvasTexture(c);
    t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(repX, repY);
    t.anisotropy = 16;
    return t;
  }

  function makePaverTex(repX = 4, repY = 4) {
    const c = document.createElement("canvas"); c.width = c.height = 512;
    const ctx = c.getContext("2d");
    ctx.fillStyle = "#48443d"; ctx.fillRect(0, 0, 512, 512);
    const cols = ["#9e614c", "#948d82", "#ad9a7b", "#8a857b"];
    const bw = 64, bh = 32;
    for (let r = 0; r < 16; r++) {
      const shift = (r % 2) * 32;
      for (let i = -1; i < 9; i++) {
        const x = i * bw + shift, y = r * bh;
        ctx.fillStyle = cols[(r * 3 + Math.abs(i) * 5) % cols.length];
        ctx.fillRect(x + 2, y + 2, bw - 4, bh - 4);
        ctx.fillStyle = "rgba(255,255,255,0.08)";
        ctx.fillRect(x + 2, y + 2, bw - 4, 3);
        ctx.fillStyle = "rgba(0,0,0,0.14)";
        ctx.fillRect(x + 2, y + bh - 5, bw - 4, 3);
      }
    }
    for (let i = 0; i < 3500; i++) {
      ctx.fillStyle = Math.random() > 0.5 ? "rgba(255,255,255,0.05)" : "rgba(0,0,0,0.07)";
      ctx.fillRect(Math.random() * 512, Math.random() * 512, 2, 2);
    }
    const t = new THREE.CanvasTexture(c);
    t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(repX, repY); t.anisotropy = 8;
    return t;
  }

  function makeLawnTex(repX = 12, repY = 10) {
    const c = document.createElement("canvas"); c.width = c.height = 512;
    const ctx = c.getContext("2d");
    // Natural mowed Gujarat park turf (rich balanced greens, zero neon look!)
    ctx.fillStyle = "#3c7c32"; ctx.fillRect(0, 0, 512, 512);
    // Subtle lawn-mower directional stripes
    for (let x = 0; x < 512; x += 64) {
      ctx.fillStyle = (x / 64) % 2 === 0 ? "rgba(120,175,78,0.11)" : "rgba(24,62,20,0.09)";
      ctx.fillRect(x, 0, 64, 512);
    }
    // Organic sunlight / dry soil variation patches
    for (let i = 0; i < 95; i++) {
      const x = Math.random() * 512, y = Math.random() * 512, r = 18 + Math.random() * 68;
      const gr = ctx.createRadialGradient(x, y, 4, x, y, r);
      const roll = Math.random();
      gr.addColorStop(0, roll > 0.45 ? "rgba(98,158,56,0.24)" : roll > 0.14 ? "rgba(38,88,28,0.26)" : "rgba(136,118,74,0.16)");
      gr.addColorStop(1, "rgba(0,0,0,0)");
      ctx.fillStyle = gr; ctx.beginPath(); ctx.arc(x, y, r, 0, Math.PI * 2); ctx.fill();
    }
    // Fine individual grass blade texture strokes
    for (let i = 0; i < 20000; i++) {
      const bx = Math.random() * 512, by = Math.random() * 512;
      ctx.fillStyle = Math.random() > 0.48 ? "rgba(116,174,66,0.32)" : "rgba(24,54,18,0.30)";
      ctx.fillRect(bx, by, 1.4, 3.6);
    }
    const t = new THREE.CanvasTexture(c);
    t.encoding = THREE.sRGBEncoding;
    t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(repX, repY); t.anisotropy = 8;
    return t;
  }

  function makeStuccoWallTex(repX = 6, repY = 1) {
    const c = document.createElement("canvas"); c.width = 512; c.height = 256;
    const ctx = c.getContext("2d");
    ctx.fillStyle = "#e6dcc7"; ctx.fillRect(0, 0, 512, 256);
    ctx.fillStyle = "#955840"; ctx.fillRect(0, 200, 512, 56);
    for (let i = 0; i < 4800; i++) {
      ctx.fillStyle = Math.random() > 0.5 ? "rgba(255,255,255,0.06)" : "rgba(80,60,40,0.07)";
      ctx.fillRect(Math.random() * 512, Math.random() * 256, 3, 3);
    }
    const t = new THREE.CanvasTexture(c);
    t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(repX, repY); t.anisotropy = 8;
    return t;
  }

  function makeChevronTex(colA = "#f5c818", colB = "#18181b", stripes = 4) {
    const c = document.createElement("canvas"); c.width = 512; c.height = 128;
    const ctx = c.getContext("2d");
    ctx.fillStyle = colB; ctx.fillRect(0, 0, 512, 128);
    ctx.fillStyle = colA;
    const p = 512 / stripes;
    for (let i = -1; i <= stripes; i++) {
      const bx = i * p;
      ctx.beginPath();
      ctx.moveTo(bx, 0); ctx.lineTo(bx + p * 0.5, 0);
      ctx.lineTo(bx + p * 0.92, 64);
      ctx.lineTo(bx + p * 0.5, 128); ctx.lineTo(bx, 128);
      ctx.lineTo(bx + p * 0.42, 64);
      ctx.closePath(); ctx.fill();
    }
    const t = new THREE.CanvasTexture(c); t.anisotropy = 8;
    return t;
  }

  function makeHazardStripeTex(colA = "#f5c818", colB = "#1b1c1e", stripes = 8) {
    const c = document.createElement("canvas"); c.width = 512; c.height = 128;
    const ctx = c.getContext("2d");
    ctx.fillStyle = colB; ctx.fillRect(0, 0, 512, 128);
    ctx.fillStyle = colA;
    const p = 512 / stripes;
    for (let i = -2; i <= stripes + 1; i++) {
      ctx.beginPath();
      ctx.moveTo(i * p, 0); ctx.lineTo(i * p + p * 0.5, 0);
      ctx.lineTo(i * p + p * 0.1, 128); ctx.lineTo(i * p - p * 0.4, 128);
      ctx.closePath(); ctx.fill();
    }
    const t = new THREE.CanvasTexture(c); t.wrapS = t.wrapT = THREE.RepeatWrapping; t.anisotropy = 8;
    return t;
  }

  function makeTrackLaneTex(repX = 1, repY = 1) {
    const c = document.createElement("canvas"); c.width = c.height = 512;
    const ctx = c.getContext("2d");
    // Rich weathered charcoal bitumen base
    ctx.fillStyle = "rgb(42,45,50)"; ctx.fillRect(0, 0, 512, 512);
    // Subtle dark rubber tire-wear paths
    [0.29, 0.71].forEach(u => {
      const gx = ctx.createLinearGradient((u - 0.16) * 512, 0, (u + 0.16) * 512, 0);
      gx.addColorStop(0, "rgba(0,0,0,0)");
      gx.addColorStop(0.5, "rgba(14,16,20,0.42)");
      gx.addColorStop(1, "rgba(0,0,0,0)");
      ctx.fillStyle = gx; ctx.fillRect((u - 0.16) * 512, 0, 0.32 * 512, 512);
    });
    // Subtle lighter shoulder wear + weathered bitumen patches
    for (let i = 0; i < 62; i++) {
      const gx = Math.random() * 512, gy = Math.random() * 512, r = 18 + Math.random() * 72;
      const gr = ctx.createRadialGradient(gx, gy, 3, gx, gy, r);
      const warm = Math.random() > 0.55;
      gr.addColorStop(0, warm ? "rgba(165,155,140,0.06)" : "rgba(12,14,18,0.12)");
      gr.addColorStop(1, "rgba(0,0,0,0)");
      ctx.fillStyle = gr; ctx.beginPath(); ctx.arc(gx, gy, r, 0, Math.PI * 2); ctx.fill();
    }
    // Faint hairline sealed tar cracks (subtle real-world asphalt character)
    ctx.strokeStyle = "rgba(18,19,22,0.45)";
    for (let ci = 0; ci < 9; ci++) {
      ctx.lineWidth = 1.0 + Math.random() * 1.1;
      let px = Math.random() * 512, py = Math.random() * 512;
      ctx.beginPath(); ctx.moveTo(px, py);
      for (let s = 0; s < 6; s++) {
        px += (Math.random() - 0.5) * 44; py += (Math.random() - 0.5) * 44;
        ctx.lineTo(px, py);
      }
      ctx.stroke();
    }
    // Fine crushed granite mineral aggregate speckles
    for (let i = 0; i < 30000; i++) {
      const d = 22 + Math.floor(Math.random() * 52);
      const sz = Math.random() > 0.92 ? 2 : 1.3;
      ctx.fillStyle = `rgb(${d + 1},${d + 2},${d + 4})`;
      ctx.fillRect(Math.random() * 512, Math.random() * 512, sz, sz);
    }
    // Occasional tiny bright quartz glint chips
    ctx.fillStyle = "rgba(195,200,210,0.16)";
    for (let i = 0; i < 900; i++) {
      ctx.fillRect(Math.random() * 512, Math.random() * 512, 1.3, 1.3);
    }
    const t = new THREE.CanvasTexture(c);
    t.encoding = THREE.sRGBEncoding;
    t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(repX, repY); t.anisotropy = 8;
    return t;
  }

  function makeIronTex(darkCast = false, repX = 2, repY = 2) {
    const c = document.createElement("canvas"); c.width = c.height = 512;
    const ctx = c.getContext("2d");
    ctx.fillStyle = darkCast ? "#3a3f46" : "#9aa2ab";
    ctx.fillRect(0, 0, 512, 512);
    // Brushed rolling-mill streaks
    for (let y = 0; y < 512; y += 2) {
      const a = Math.random() * 0.11;
      ctx.fillStyle = Math.random() > 0.5 ? `rgba(255,255,255,${a})` : `rgba(0,0,0,${a})`;
      ctx.fillRect(0, y, 512, 2);
    }
    // Subtle weathering / oxide flecks
    for (let i = 0; i < 38; i++) {
      const gx = Math.random() * 512, gy = Math.random() * 512, r = 10 + Math.random() * 34;
      const gr = ctx.createRadialGradient(gx, gy, 2, gx, gy, r);
      gr.addColorStop(0, darkCast ? "rgba(115,62,34,0.22)" : "rgba(130,85,55,0.14)");
      gr.addColorStop(1, "rgba(0,0,0,0)");
      ctx.fillStyle = gr; ctx.beginPath(); ctx.arc(gx, gy, r, 0, Math.PI * 2); ctx.fill();
    }
    // Welded seams & rivets
    ctx.fillStyle = "rgba(0,0,0,0.34)";
    for (let x = 0; x < 512; x += 128) ctx.fillRect(x, 0, 3, 512);
    for (let y = 0; y < 512; y += 128) ctx.fillRect(0, y, 512, 2);
    for (let y = 14; y < 512; y += 128) {
      for (let x = 32; x < 512; x += 64) {
        ctx.fillStyle = "rgba(255,255,255,0.22)";
        ctx.beginPath(); ctx.arc(x, y, 4, 0, Math.PI * 2); ctx.fill();
        ctx.fillStyle = "rgba(0,0,0,0.35)";
        ctx.beginPath(); ctx.arc(x + 1, y + 1, 2.5, 0, Math.PI * 2); ctx.fill();
      }
    }
    const t = new THREE.CanvasTexture(c);
    t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(repX, repY); t.anisotropy = 8;
    return t;
  }

  function makeBarkTex() {
    const c = document.createElement("canvas"); c.width = c.height = 256;
    const ctx = c.getContext("2d");
    ctx.fillStyle = "#5b412c"; ctx.fillRect(0, 0, 256, 256);
    for (let i = 0; i < 60; i++) {
      ctx.fillStyle = Math.random() > 0.5 ? "rgba(38,24,14,0.45)" : "rgba(120,88,60,0.3)";
      ctx.fillRect(Math.random() * 256, Math.random() * 256, 4 + Math.random() * 6, 30 + Math.random() * 90);
    }
    const t = new THREE.CanvasTexture(c); t.wrapS = t.wrapT = THREE.RepeatWrapping;
    return t;
  }

  function makeConcreteTex() {
    const c = document.createElement("canvas"); c.width = c.height = 512;
    const ctx = c.getContext("2d");
    ctx.fillStyle = "#b7b0a2"; ctx.fillRect(0, 0, 512, 512);
    for (let i = 0; i < 9000; i++) {
      const v = 148 + Math.floor(Math.random() * 50);
      ctx.fillStyle = `rgba(${v + 5},${v + 1},${v - 6},0.28)`;
      ctx.fillRect(Math.random() * 512, Math.random() * 512, 3, 3);
    }
    ctx.strokeStyle = "rgba(65,60,52,0.42)"; ctx.lineWidth = 3;
    for (let x = 0; x <= 512; x += 128) { ctx.beginPath(); ctx.moveTo(x, 0); ctx.lineTo(x, 512); ctx.stroke(); }
    for (let y = 0; y <= 512; y += 128) { ctx.beginPath(); ctx.moveTo(0, y); ctx.lineTo(512, y); ctx.stroke(); }
    const t = new THREE.CanvasTexture(c);
    t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(3, 1); t.anisotropy = 4;
    return t;
  }

  function makeGroundTex() {
    const c = document.createElement("canvas"); c.width = c.height = 512;
    const ctx = c.getContext("2d");
    ctx.fillStyle = "#91835e"; ctx.fillRect(0, 0, 512, 512);
    for (let i = 0; i < 65; i++) {
      const x = Math.random() * 512, y = Math.random() * 512, r = 25 + Math.random() * 85;
      const g = ctx.createRadialGradient(x, y, 5, x, y, r);
      g.addColorStop(0, Math.random() > 0.42 ? "rgba(86,118,58,0.40)" : "rgba(176,148,104,0.38)");
      g.addColorStop(1, "rgba(0,0,0,0)");
      ctx.fillStyle = g; ctx.beginPath(); ctx.arc(x, y, r, 0, Math.PI * 2); ctx.fill();
    }
    for (let i = 0; i < 6000; i++) {
      ctx.fillStyle = Math.random() > 0.5 ? "rgba(68,94,45,0.28)" : "rgba(155,134,96,0.24)";
      ctx.fillRect(Math.random() * 512, Math.random() * 512, 3, 3);
    }
    const t = new THREE.CanvasTexture(c);
    t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(16, 12); t.anisotropy = 4;
    return t;
  }

  function makeStripeTex(colA, colB) {
    const c = document.createElement("canvas"); c.width = 256; c.height = 64;
    const ctx = c.getContext("2d");
    for (let i = 0; i < 4; i++) {
      ctx.fillStyle = i % 2 === 0 ? colA : colB;
      ctx.fillRect(i * 64, 0, 64, 64);
      // Block expansion seam
      ctx.fillStyle = "rgba(0,0,0,0.36)";
      ctx.fillRect(i * 64, 0, 3, 64);
    }
    // Bottom roadside dust gradient
    const dg = ctx.createLinearGradient(0, 42, 0, 64);
    dg.addColorStop(0, "rgba(80,68,48,0)"); dg.addColorStop(1, "rgba(62,50,34,0.42)");
    ctx.fillStyle = dg; ctx.fillRect(0, 42, 256, 22);
    // Grit & subtle wear
    ctx.fillStyle = "rgba(80,68,48,0.18)";
    for (let i = 0; i < 480; i++) ctx.fillRect(Math.random() * 256, Math.random() * 64, 2, 2);
    const t = new THREE.CanvasTexture(c); t.wrapS = t.wrapT = THREE.RepeatWrapping; t.anisotropy = 8;
    return t;
  }

  function makeOfficeFacadeTex() {
    const c = document.createElement("canvas"); c.width = 512; c.height = 256;
    const ctx = c.getContext("2d");
    ctx.fillStyle = "#ebe2ce"; ctx.fillRect(0, 0, 512, 256);
    // lower terracotta plinth
    ctx.fillStyle = "#9c5c43"; ctx.fillRect(0, 212, 512, 44);
    // concrete band
    ctx.fillStyle = "#26548c"; ctx.fillRect(0, 0, 512, 24);
    ctx.fillStyle = "#d9d0bb"; ctx.fillRect(0, 124, 512, 12);
    // windows with reflective sky tint & chhajja shades
    for (let row = 0; row < 2; row++) {
      const y = row === 0 ? 48 : 150;
      for (let i = 0; i < 6; i++) {
        const x = 28 + i * 80;
        ctx.fillStyle = "#2c3e50"; ctx.fillRect(x - 3, y - 3, 52, 58);
        const wg = ctx.createLinearGradient(x, y, x + 46, y + 52);
        wg.addColorStop(0, "#7ab4de"); wg.addColorStop(1, "#1e3a5f");
        ctx.fillStyle = wg; ctx.fillRect(x, y, 46, 52);
        ctx.fillStyle = "#cbd5e1"; ctx.fillRect(x + 22, y, 2, 52); ctx.fillRect(x, y + 25, 46, 2);
        ctx.fillStyle = "#c8bea8"; ctx.fillRect(x - 6, y - 9, 58, 6);
      }
    }
    const t = new THREE.CanvasTexture(c); t.anisotropy = 4;
    return t;
  }

  function makeSkyDomeTex() {
    const c = document.createElement("canvas"); c.width = 1024; c.height = 512;
    const ctx = c.getContext("2d");
    const g = ctx.createLinearGradient(0, 0, 0, 512);
    g.addColorStop(0.0, "#124c94");
    g.addColorStop(0.24, "#2d78c4");
    g.addColorStop(0.42, "#7ab4e8");
    g.addColorStop(0.50, "#dcebfa");
    g.addColorStop(0.55, "#f5ead6");
    g.addColorStop(1.0, "#c8bca4");
    ctx.fillStyle = g; ctx.fillRect(0, 0, 1024, 512);
    // Crisp realistic solar disk + atmospheric Mie glow
    const sunG = ctx.createRadialGradient(260, 172, 6, 260, 172, 165);
    sunG.addColorStop(0.0, "rgba(255,253,240,1.0)");
    sunG.addColorStop(0.10, "rgba(255,244,205,0.82)");
    sunG.addColorStop(0.28, "rgba(255,228,170,0.34)");
    sunG.addColorStop(1.0, "rgba(255,228,170,0)");
    ctx.fillStyle = sunG; ctx.beginPath(); ctx.arc(260, 172, 165, 0, Math.PI * 2); ctx.fill();
    // Layered sunlit cirrus/cumulus cloud streaks
    for (let i = 0; i < 34; i++) {
      const cx = Math.random() * 1024, cy = 65 + Math.random() * 165;
      const rw = 55 + Math.random() * 145, rh = 10 + Math.random() * 22;
      const cg = ctx.createRadialGradient(cx, cy, 4, cx, cy, rw);
      cg.addColorStop(0, "rgba(255,255,255,0.44)");
      cg.addColorStop(0.6, "rgba(235,242,252,0.18)");
      cg.addColorStop(1, "rgba(255,255,255,0)");
      ctx.save(); ctx.translate(cx, cy); ctx.scale(1, rh / rw);
      ctx.fillStyle = cg; ctx.beginPath(); ctx.arc(0, 0, rw, 0, Math.PI * 2); ctx.fill();
      ctx.restore();
    }
    const t = new THREE.CanvasTexture(c);
    t.encoding = THREE.sRGBEncoding;
    return t;
  }

  function makeSignTex(bg, border, textCol, l1, l2 = "") {
    const c = document.createElement("canvas"); c.width = 1024; c.height = 512;
    const ctx = c.getContext("2d");
    ctx.fillStyle = bg; ctx.fillRect(0, 0, 1024, 512);
    ctx.strokeStyle = border; ctx.lineWidth = 26; ctx.strokeRect(18, 18, 988, 476);
    ctx.fillStyle = textCol; ctx.textAlign = "center"; ctx.textBaseline = "middle";
    ctx.font = "bold 112px 'Segoe UI', Arial, sans-serif";
    ctx.fillText(l1, 512, l2 ? 196 : 256);
    if (l2) { ctx.font = "bold 72px 'Segoe UI', Arial, sans-serif"; ctx.fillText(l2, 512, 340); }
    const tex = new THREE.CanvasTexture(c);
    tex.anisotropy = 8;
    return tex;
  }

  function makeStencilTex(text, color = "#f8fafc") {
    const c = document.createElement("canvas"); c.width = 256; c.height = 128;
    const ctx = c.getContext("2d");
    ctx.clearRect(0, 0, 256, 128);
    ctx.fillStyle = color; ctx.font = "bold 78px 'Segoe UI', Arial, sans-serif";
    ctx.textAlign = "center"; ctx.textBaseline = "middle";
    ctx.fillText(text, 128, 66);
    return new THREE.CanvasTexture(c);
  }

  function makeArrowTex() {
    const c = document.createElement("canvas"); c.width = c.height = 128;
    const ctx = c.getContext("2d");
    ctx.clearRect(0, 0, 128, 128);
    ctx.fillStyle = "rgba(248,250,252,0.92)";
    ctx.fillRect(50, 52, 28, 64);
    ctx.beginPath(); ctx.moveTo(64, 8); ctx.lineTo(108, 62); ctx.lineTo(20, 62); ctx.closePath(); ctx.fill();
    return new THREE.CanvasTexture(c);
  }

  function makePlateTex() {
    const c = document.createElement("canvas"); c.width = 256; c.height = 64;
    const ctx = c.getContext("2d");
    ctx.fillStyle = "#f4f4ee"; ctx.fillRect(0, 0, 256, 64);
    ctx.fillStyle = "#1742a8"; ctx.fillRect(0, 0, 32, 64);
    ctx.fillStyle = "#fff"; ctx.font = "bold 12px Arial"; ctx.fillText("IND", 5, 45);
    ctx.strokeStyle = "#111"; ctx.lineWidth = 4; ctx.strokeRect(2, 2, 252, 60);
    ctx.fillStyle = "#111"; ctx.font = "bold 28px Arial"; ctx.textAlign = "center"; ctx.textBaseline = "middle";
    ctx.fillText("GJ 01 RT 2026", 144, 34);
    return new THREE.CanvasTexture(c);
  }

  function makeShadowBlobTex() {
    const c = document.createElement("canvas"); c.width = 128; c.height = 256;
    const ctx = c.getContext("2d");
    const g = ctx.createRadialGradient(64, 128, 12, 64, 128, 92);
    g.addColorStop(0, "rgba(0,0,0,0.62)");
    g.addColorStop(0.55, "rgba(0,0,0,0.34)");
    g.addColorStop(1, "rgba(0,0,0,0)");
    ctx.fillStyle = g; ctx.fillRect(0, 0, 128, 256);
    return new THREE.CanvasTexture(c);
  }

  // -------------------- RENDERER, SCENE, QUALITY PRESETS --------------------
  const container = document.getElementById("canvas-container");
  const renderer = new THREE.WebGLRenderer({ antialias: true, powerPreference: "high-performance" });
  renderer.setSize(window.innerWidth, window.innerHeight);
  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2.0));
  const MAX_ANISO = Math.min(8, renderer.capabilities.getMaxAnisotropy ? renderer.capabilities.getMaxAnisotropy() : 4);
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap; // silky soft automotive shadows
  renderer.shadowMap.autoUpdate = false;           // bake static shadow map + periodic refresh!
  renderer.toneMapping = THREE.ACESFilmicToneMapping;
  renderer.toneMappingExposure = 0.90;
  renderer.outputEncoding = THREE.sRGBEncoding;
  container.appendChild(renderer.domElement);

  const scene = new THREE.Scene();
  scene.background = new THREE.Color(0x5ea8ea);
  scene.fog = null;

  const mainCam = new THREE.PerspectiveCamera(56, window.innerWidth / window.innerHeight, 0.12, 300);

  // Sky Dome
  const skyTex = makeSkyDomeTex();
  const skyDome = new THREE.Mesh(
    new THREE.SphereGeometry(220, 32, 20),
    new THREE.MeshBasicMaterial({ map: skyTex, side: THREE.BackSide, fog: false })
  );
  scene.add(skyDome);

  // Procedural PMREM Sky Environment Map — makes car paint, glass, chrome & alloy look REAL!
  const pmremGen = new THREE.PMREMGenerator(renderer);
  pmremGen.compileEquirectangularShader();
  function refreshEnvMap(topHex, midHex, botHex) {
    const c = document.createElement("canvas"); c.width = 512; c.height = 256;
    const gctx = c.getContext("2d");
    const gr = gctx.createLinearGradient(0, 0, 0, 256);
    gr.addColorStop(0.0, topHex);
    gr.addColorStop(0.36, midHex);
    gr.addColorStop(0.49, "#fff6e5");
    gr.addColorStop(0.52, "#d8cbb4");
    gr.addColorStop(0.58, botHex);
    gr.addColorStop(1.0, "#14181f");
    gctx.fillStyle = gr; gctx.fillRect(0, 0, 512, 256);
    // Soft white sky cloud reflection bands (makes clearcoat hood & glass look photorealistic!)
    for (let i = 0; i < 12; i++) {
      const cx = (i / 12) * 512 + (i % 3) * 18, cy = 48 + (i % 4) * 16;
      const cg = gctx.createRadialGradient(cx, cy, 4, cx, cy, 42);
      cg.addColorStop(0, "rgba(255,255,255,0.55)");
      cg.addColorStop(1, "rgba(255,255,255,0)");
      gctx.fillStyle = cg; gctx.beginPath(); gctx.arc(cx, cy, 42, 0, Math.PI * 2); gctx.fill();
    }
    // Crisp bright solar specular lobe
    const sg = gctx.createRadialGradient(130, 80, 3, 130, 80, 62);
    sg.addColorStop(0, "rgba(255,255,248,1)");
    sg.addColorStop(0.2, "rgba(255,242,205,0.75)");
    sg.addColorStop(1, "rgba(255,242,205,0)");
    gctx.fillStyle = sg; gctx.beginPath(); gctx.arc(130, 80, 62, 0, Math.PI * 2); gctx.fill();
    const et = new THREE.CanvasTexture(c);
    et.encoding = THREE.sRGBEncoding;
    et.mapping = THREE.EquirectangularReflectionMapping;
    const rt = pmremGen.fromEquirectangular(et);
    if (scene.environment) scene.environment.dispose();
    scene.environment = rt.texture;
    et.dispose();
  }
  refreshEnvMap("#1352a4", "#7dbcf5", "#4c6244");

  // Cinematic Gujarat Afternoon Lighting (warm directional sun + cool sky bounce + long grounded shadows!)
  const hemi = new THREE.HemisphereLight(0xaad5ff, 0x4f4938, 0.42);
  scene.add(hemi);
  const sun = new THREE.DirectionalLight(0xfff0d2, 1.62);
  sun.position.set(-62, 46, -38);
  sun.castShadow = true;
  sun.shadow.mapSize.set(4096, 4096);
  sun.shadow.camera.left = -74; sun.shadow.camera.right = 74;
  sun.shadow.camera.top = 60; sun.shadow.camera.bottom = -60;
  sun.shadow.camera.near = 10; sun.shadow.camera.far = 200;
  sun.shadow.bias = -0.00025;
  sun.shadow.normalBias = 0.04;
  scene.add(sun);

  const fillLight = new THREE.DirectionalLight(0xbadcff, 0.28);
  fillLight.position.set(50, 28, 46);
  scene.add(fillLight);

  const cctvHeads = [];
  const flagStrips = [];
  const lampLights = [];

  function applyLighting(preset) {
    state.lighting = preset;
    if (preset === "dusk") {
      scene.background = new THREE.Color(0xc98a5b);
      scene.fog = null;
      sun.color.setHex(0xffa961); sun.intensity = 1.05; sun.position.set(-72, 22, -32);
      hemi.color.setHex(0xf2a57c); hemi.groundColor.setHex(0x4a382c); hemi.intensity = 0.50;
      fillLight.intensity = 0.18; skyDome.visible = false;
      lampLights.forEach(l => l.visible = true);
      refreshEnvMap("#3b3058", "#d4845a", "#4a382c");
    } else if (preset === "night") {
      scene.background = new THREE.Color(0x0c1324);
      scene.fog = null;
      sun.color.setHex(0x7c98d4); sun.intensity = 0.28; sun.position.set(40, 56, 40);
      hemi.color.setHex(0x1f2d4f); hemi.groundColor.setHex(0x0d1016); hemi.intensity = 0.32;
      fillLight.intensity = 0.10; skyDome.visible = false;
      lampLights.forEach(l => l.visible = true);
      refreshEnvMap("#090e1c", "#1d2e54", "#0e1116");
      setHeadlights(true);
    } else {
      scene.background = new THREE.Color(0x4f9ce6);
      scene.fog = null;
      sun.color.setHex(0xfff0d2); sun.intensity = 1.62; sun.position.set(-62, 46, -38);
      hemi.color.setHex(0xaad5ff); hemi.groundColor.setHex(0x4f4938); hemi.intensity = 0.42;
      fillLight.intensity = 0.28; skyDome.visible = true;
      lampLights.forEach(l => l.visible = false);
      refreshEnvMap("#1352a4", "#7dbcf5", "#4c6244");
    }
    renderer.shadowMap.needsUpdate = true;
  }

  function applyQuality(q) {
    if (q === "low") {
      renderer.setPixelRatio(1);
      renderer.shadowMap.enabled = false;
      state.mirrorEveryN = 6;
      skyDome.visible = true;
    } else if (q === "high") {
      renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
      renderer.shadowMap.enabled = true;
      state.mirrorEveryN = 2;
      renderer.shadowMap.needsUpdate = true;
    } else {
      renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2.0));
      renderer.shadowMap.enabled = true;
      state.mirrorEveryN = 3;
      renderer.shadowMap.needsUpdate = true;
    }
    renderer.setSize(window.innerWidth, window.innerHeight);
  }

  // Procedural Tangent-Space Sobel Normal Map generator (turns any canvas texture into true PBR relief!)
  function makeNormalMapFromTex(srcTex, strength = 2.2) {
    const img = srcTex.image;
    const w = Math.min(256, img.width || 256), h = Math.min(256, img.height || 256);
    const c = document.createElement("canvas"); c.width = w; c.height = h;
    const ctx = c.getContext("2d");
    ctx.drawImage(img, 0, 0, w, h);
    const src = ctx.getImageData(0, 0, w, h).data;
    const out = ctx.createImageData(w, h);
    const d = out.data;
    const lum = (x, y) => {
      const ix = (x + w) % w, iy = (y + h) % h;
      const idx = (iy * w + ix) * 4;
      return (src[idx] * 0.299 + src[idx + 1] * 0.587 + src[idx + 2] * 0.114) / 255;
    };
    for (let y = 0; y < h; y++) {
      for (let x = 0; x < w; x++) {
        const dx = (lum(x + 1, y) - lum(x - 1, y)) * strength;
        const dy = (lum(x, y + 1) - lum(x, y - 1)) * strength;
        const nz = 1.0;
        const inv = 1.0 / Math.hypot(dx, dy, nz);
        const idx = (y * w + x) * 4;
        d[idx]     = Math.round(((-dx * inv) * 0.5 + 0.5) * 255);
        d[idx + 1] = Math.round(((-dy * inv) * 0.5 + 0.5) * 255);
        d[idx + 2] = Math.round(((nz * inv) * 0.5 + 0.5) * 255);
        d[idx + 3] = 255;
      }
    }
    ctx.putImageData(out, 0, 0);
    const nt = new THREE.CanvasTexture(c);
    nt.wrapS = srcTex.wrapS; nt.wrapT = srcTex.wrapT;
    nt.repeat.copy(srcTex.repeat);
    nt.anisotropy = 8;
    return nt;
  }

  function makeFoliageTex(baseHex, hiHex, loHex) {
    const c = document.createElement("canvas"); c.width = c.height = 256;
    const ctx = c.getContext("2d");
    ctx.fillStyle = baseHex; ctx.fillRect(0, 0, 256, 256);
    for (let i = 0; i < 4200; i++) {
      const r = 1.5 + Math.random() * 4.2;
      ctx.fillStyle = Math.random() > 0.45 ? hiHex : loHex;
      ctx.beginPath(); ctx.ellipse(Math.random() * 256, Math.random() * 256, r, r * 0.62, Math.random() * Math.PI, 0, Math.PI * 2); ctx.fill();
    }
    const t = new THREE.CanvasTexture(c);
    t.encoding = THREE.sRGBEncoding;
    t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(2, 2); t.anisotropy = 4;
    return t;
  }

  // Materials with TRUE PBR tangent-space normal maps (polygonOffset prevents ALL z-fighting on road markings!)
  const asphaltTex = makeAsphaltTex(72, 14, 10);
  const laneAsphTex = makeTrackLaneTex(1, 1);
  const ironGalvTex = makeIronTex(false, 2, 2);
  const ironDarkTex = makeIronTex(true, 3, 1);
  const concTex = makeConcreteTex();
  const paverTex = makePaverTex(4, 4);
  const lawnTex = makeLawnTex(14, 12);
  const stuccoTex = makeStuccoWallTex(6, 1);
  const barkTex = makeBarkTex();
  const folTexA = makeFoliageTex("#2f6326", "rgba(96,154,60,0.65)", "rgba(22,48,18,0.65)");
  const folTexB = makeFoliageTex("#3c742e", "rgba(118,172,68,0.65)", "rgba(28,58,20,0.65)");
  const laneNrm = makeNormalMapFromTex(laneAsphTex, 2.8);
  const concNrm = makeNormalMapFromTex(concTex, 2.2);
  const paverNrm = makeNormalMapFromTex(paverTex, 3.0);
  const lawnNrm = makeNormalMapFromTex(lawnTex, 1.8);
  const stuccoNrm = makeNormalMapFromTex(stuccoTex, 1.8);
  const barkNrm = makeNormalMapFromTex(barkTex, 2.6);
  const ironGalvNrm = makeNormalMapFromTex(ironGalvTex, 2.0);
  const ironDarkNrm = makeNormalMapFromTex(ironDarkTex, 2.4);
  const MAT = {
    apron:      new THREE.MeshStandardMaterial({ map: asphaltTex, bumpMap: asphaltTex, bumpScale: 0.065, roughness: 0.90 }),
    laneAsph:   new THREE.MeshStandardMaterial({ map: laneAsphTex, normalMap: laneNrm, normalScale: new THREE.Vector2(0.85, 0.85), roughness: 0.80, metalness: 0.06, polygonOffset: true, polygonOffsetFactor: -1, polygonOffsetUnits: -1 }),
    concrete:   new THREE.MeshStandardMaterial({ map: concTex, normalMap: concNrm, normalScale: new THREE.Vector2(0.8, 0.8), roughness: 0.82 }),
    barrier:    new THREE.MeshStandardMaterial({ map: concTex, normalMap: concNrm, normalScale: new THREE.Vector2(0.75, 0.75), color: 0xd6d1c6, roughness: 0.86 }),
    paver:      new THREE.MeshStandardMaterial({ map: paverTex, normalMap: paverNrm, normalScale: new THREE.Vector2(1.0, 1.0), roughness: 0.82 }),
    lawn:       new THREE.MeshStandardMaterial({ map: lawnTex, normalMap: lawnNrm, normalScale: new THREE.Vector2(0.65, 0.65), roughness: 0.95 }),
    ground:     new THREE.MeshStandardMaterial({ map: makeGroundTex(), roughness: 0.98 }),
    kerbYB:     new THREE.MeshStandardMaterial({ map: makeStripeTex("#f3c614", "#1b1c1e"), roughness: 0.66 }),
    kerbRW:     new THREE.MeshStandardMaterial({ map: makeStripeTex("#d62c22", "#f2f2ef"), roughness: 0.66 }),
    chevron:    new THREE.MeshStandardMaterial({ map: makeChevronTex("#f5c818", "#18181b", 4), roughness: 0.42 }),
    spdBrk:     new THREE.MeshStandardMaterial({ map: makeHazardStripeTex("#f5c818", "#1b1c1e", 8), roughness: 0.76, polygonOffset: true, polygonOffsetFactor: -3 }),
    yellow:     new THREE.MeshStandardMaterial({ color: 0xf4c918, roughness: 0.56, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2 }),
    white:      new THREE.MeshStandardMaterial({ color: 0xf2f4f7, roughness: 0.56, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2 }),
    red:        new THREE.MeshStandardMaterial({ color: 0xd93224, roughness: 0.55, polygonOffset: true, polygonOffsetFactor: -3, polygonOffsetUnits: -3 }),
    wall:       new THREE.MeshStandardMaterial({ map: stuccoTex, normalMap: stuccoNrm, normalScale: new THREE.Vector2(0.65, 0.65), roughness: 0.88 }),
    facade:     new THREE.MeshStandardMaterial({ map: makeOfficeFacadeTex(), roughness: 0.68, metalness: 0.16 }),
    trim:       new THREE.MeshStandardMaterial({ color: 0x1c4a82, roughness: 0.56, metalness: 0.12 }),
    metal:      new THREE.MeshStandardMaterial({ map: ironGalvTex, normalMap: ironGalvNrm, normalScale: new THREE.Vector2(0.7, 0.7), metalness: 0.84, roughness: 0.30 }),
    ironBorder: new THREE.MeshStandardMaterial({ map: ironDarkTex, normalMap: ironDarkNrm, normalScale: new THREE.Vector2(0.8, 0.8), metalness: 0.80, roughness: 0.38 }),
    rail:       new THREE.MeshStandardMaterial({ map: ironGalvTex, normalMap: ironGalvNrm, normalScale: new THREE.Vector2(0.75, 0.75), metalness: 0.86, roughness: 0.28 }),
    rubber:     new THREE.MeshStandardMaterial({ color: 0x16181c, roughness: 0.92 }),
    pole:       new THREE.MeshStandardMaterial({ color: 0xf97316, emissive: 0x381500, roughness: 0.38 }),
    poleHit:    new THREE.MeshStandardMaterial({ color: 0xff2222, emissive: 0xaa0000, roughness: 0.32 }),
    cone:       new THREE.MeshStandardMaterial({ color: 0xea580c, roughness: 0.40 }),
    studAmb:    new THREE.MeshStandardMaterial({ color: 0xffb824, emissive: 0xff9e00, emissiveIntensity: 0.95, roughness: 0.26 }),
    studWht:    new THREE.MeshStandardMaterial({ color: 0xf0f6ff, emissive: 0xd8ecff, emissiveIntensity: 0.85, roughness: 0.26 }),
    foliage:    new THREE.MeshStandardMaterial({ map: folTexA, roughness: 0.92, bumpMap: folTexA, bumpScale: 0.08 }),
    foliageB:   new THREE.MeshStandardMaterial({ map: folTexB, roughness: 0.92, bumpMap: folTexB, bumpScale: 0.08 }),
    trunk:      new THREE.MeshStandardMaterial({ map: barkTex, normalMap: barkNrm, normalScale: new THREE.Vector2(1.0, 1.0), roughness: 0.95 }),
    arrow:      new THREE.MeshBasicMaterial({ map: makeArrowTex(), transparent: true, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -4, polygonOffsetUnits: -4 })
  };

  // Organic displaced foliage canopy geometry (replaces smooth plastic spheres!)
  const crownGeo = new THREE.IcosahedronGeometry(2.05, 2);
  {
    const pos = crownGeo.attributes.position;
    for (let i = 0; i < pos.count; i++) {
      const vx = pos.getX(i), vy = pos.getY(i), vz = pos.getZ(i);
      const bump = 1.0 + 0.12 * Math.sin(vx * 2.1 + vy * 1.4) + 0.09 * Math.cos(vz * 2.6 - vx * 1.2);
      pos.setXYZ(i, vx * bump, vy * bump, vz * bump);
    }
    crownGeo.computeVertexNormals();
  }

  // Shared geometries (low memory + fewer GPU binds!)
  const GEO = {
    pole: new THREE.CylinderGeometry(0.085, 0.095, 1.15, 8),
    cone: new THREE.ConeGeometry(0.18, 0.52, 8),
    coneBase: new THREE.BoxGeometry(0.42, 0.04, 0.42),
    trunk: new THREE.CylinderGeometry(0.20, 0.32, 3.8, 9),
    crown: crownGeo
  };

  // Solid collision lists
  const curbSegments = []; // { x1, z1, x2, z2, halfW, label, kind, minY, maxY, mesh, flashUntil }
  const sensorPoles = [];  // { x, z, r, label, kind, mesh, flashUntil }
  const checkpoints = [];  // { x, z, r, group, cleared, stageIdx, id }

  // -------------------- BUILD 3D AHMEDABAD RTO WORLD --------------------
  function boxMesh(w, h, d, mat, x, y, z, shadow = true) {
    const m = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), mat);
    m.position.set(x, y, z);
    m.castShadow = shadow; m.receiveShadow = true;
    scene.add(m);
    return m;
  }

  function paintRect(w, d, mat, x, y, z, ry = 0) {
    const m = new THREE.Mesh(new THREE.PlaneGeometry(w, d), mat);
    m.rotation.x = -Math.PI / 2; m.rotation.z = ry;
    m.position.set(x, y, z); m.receiveShadow = true;
    scene.add(m);
    return m;
  }

  function addStencil(text, x, y, z, ry, w = 3.2, h = 1.6, col = "#f8fafc") {
    const mat = new THREE.MeshBasicMaterial({ map: makeStencilTex(text, col), transparent: true, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -4 });
    const q = new THREE.Mesh(new THREE.PlaneGeometry(w, h), mat);
    q.rotation.x = -Math.PI / 2; q.rotation.z = ry;
    q.position.set(x, y, z);
    scene.add(q);
  }

  // Exact arrow yaw for a plane rotated Rx(-pi/2)*Rz(ry): local +Y points to (-sin(ry), 0, -cos(ry))
  function arrowDir(dx, dz) { return Math.atan2(-dx, -dz); }

  function addArrow(x, z, ry, size = 2.6, y = 0.042) {
    const q = new THREE.Mesh(new THREE.PlaneGeometry(size, size), MAT.arrow);
    q.rotation.x = -Math.PI / 2; q.rotation.z = ry;
    q.position.set(x, y, z);
    scene.add(q);
  }

  function addCenterDashes(x1, z1, x2, z2, dashLen = 2.6, gapLen = 3.2, y = 0.031) {
    const dx = x2 - x1, dz = z2 - z1, total = Math.hypot(dx, dz);
    if (total < 1) return;
    const ux = dx / total, uz = dz / total, ry = arrowDir(dx, dz);
    for (let d = dashLen * 0.5 + 0.8; d + dashLen * 0.5 < total - 0.8; d += dashLen + gapLen) {
      paintRect(0.16, dashLen, MAT.white, x1 + ux * d, y, z1 + uz * d, ry);
    }
  }

  function addSign(w, h, x, y, z, ry, bg, border, txt, l1, l2, withPost = true) {
    const faceMat = new THREE.MeshStandardMaterial({ map: makeSignTex(bg, border, txt, l1, l2), roughness: 0.42, metalness: 0.05 });
    const g = new THREE.Group(); g.position.set(x, y, z); g.rotation.y = ry;
    // Deep steel backing box so posts NEVER poke through front or rear text faces!
    const frame = new THREE.Mesh(new THREE.BoxGeometry(w + 0.18, h + 0.18, 0.18), MAT.ironBorder);
    frame.castShadow = true; frame.receiveShadow = true; g.add(frame);
    const front = new THREE.Mesh(new THREE.PlaneGeometry(w, h), faceMat);
    front.position.z = 0.096; g.add(front);
    const rear = new THREE.Mesh(new THREE.PlaneGeometry(w, h), faceMat);
    rear.position.z = -0.096; rear.rotation.y = Math.PI; g.add(rear);
    if (withPost) {
      const px = Math.max(0.45, w * 0.36);
      const postH = Math.max(0.4, y - h * 0.5 + 0.04);
      [-px, px].forEach(ox => {
        const p = new THREE.Mesh(new THREE.BoxGeometry(0.11, postH, 0.10), MAT.ironBorder);
        p.position.set(ox, -y + postH * 0.5, 0); p.castShadow = true; g.add(p);
        const pl = new THREE.Mesh(new THREE.BoxGeometry(0.34, 0.24, 0.34), MAT.concrete);
        pl.position.set(ox, -y + 0.12, 0); pl.receiveShadow = true; g.add(pl);
      });
    }
    scene.add(g);
  }

  function addGantry(x, z, ry, span, l1, l2, bg) {
    const g = new THREE.Group(); g.position.set(x, 0, z); g.rotation.y = ry;
    [-span * 0.5, span * 0.5].forEach(px => {
      const plinth = new THREE.Mesh(new THREE.BoxGeometry(0.62, 0.30, 0.62), MAT.concrete); plinth.position.set(px, 0.15, 0); plinth.receiveShadow = true; g.add(plinth);
      const flange = new THREE.Mesh(new THREE.BoxGeometry(0.42, 0.08, 0.42), MAT.ironBorder); flange.position.set(px, 0.32, 0); g.add(flange);
      const post = new THREE.Mesh(new THREE.BoxGeometry(0.24, 4.9, 0.24), MAT.metal); post.position.set(px, 2.45, 0); post.castShadow = true; g.add(post);
      // Side gusset braces
      const gus = new THREE.Mesh(new THREE.BoxGeometry(0.10, 0.85, 0.10), MAT.ironBorder);
      gus.position.set(px + (px > 0 ? -0.26 : 0.26), 4.05, 0); gus.rotation.z = px > 0 ? 0.78 : -0.78; g.add(gus);
    });
    // Realistic steel lattice truss cross-beam (upper + lower chord + diagonal struts!)
    const beamTop = new THREE.Mesh(new THREE.BoxGeometry(span + 0.48, 0.14, 0.24), MAT.ironBorder); beamTop.position.set(0, 4.68, 0); beamTop.castShadow = true; g.add(beamTop);
    const beamBot = new THREE.Mesh(new THREE.BoxGeometry(span + 0.48, 0.14, 0.24), MAT.ironBorder); beamBot.position.set(0, 4.10, 0); beamBot.castShadow = true; g.add(beamBot);
    for (let tx = -span * 0.45; tx <= span * 0.45; tx += 0.9) {
      if (Math.abs(tx) < 2.5) continue; // keep truss clean around sign box
      const strut = new THREE.Mesh(new THREE.BoxGeometry(0.06, 0.68, 0.06), MAT.metal);
      strut.position.set(tx, 4.39, 0); strut.rotation.z = ((Math.round(tx * 10) % 2) === 0 ? 0.65 : -0.65); g.add(strut);
    }
    // Double-sided overhead signboard cleanly WRAPPING the truss — ZERO bars ever cross text!
    const sMat = new THREE.MeshStandardMaterial({ map: makeSignTex(bg, "#fff", "#fff", l1, l2), roughness: 0.34, metalness: 0.06 });
    const frame = new THREE.Mesh(new THREE.BoxGeometry(4.86, 1.54, 0.32), MAT.ironBorder); frame.position.set(0, 4.39, 0); frame.castShadow = true; g.add(frame);
    const frontFace = new THREE.Mesh(new THREE.PlaneGeometry(4.64, 1.34), sMat); frontFace.position.set(0, 4.39, 0.168); g.add(frontFace);
    const rearFace = new THREE.Mesh(new THREE.PlaneGeometry(4.64, 1.34), sMat); rearFace.position.set(0, 4.39, -0.168); rearFace.rotation.y = Math.PI; g.add(rearFace);
    // Overhead floodlight lamps aimed down onto BOTH sign faces
    [-1, 1].forEach(side => {
      [-1.4, 0, 1.4].forEach(lx => {
        const arm = new THREE.Mesh(new THREE.BoxGeometry(0.05, 0.05, 0.46), MAT.ironBorder); arm.position.set(lx, 5.02, side * 0.36); g.add(arm);
        const lamp = new THREE.Mesh(new THREE.BoxGeometry(0.28, 0.09, 0.16), MAT.studWht); lamp.position.set(lx, 4.96, side * 0.56); lamp.rotation.x = side * 0.45; g.add(lamp);
      });
    });
    scene.add(g);
  }

  function addCheckpointMarker(id, x, z, ry, width = 4.6, radius = 2.9, isFinish = false) {
    const g = new THREE.Group(); g.position.set(x, 0, z); g.rotation.y = ry;
    const sideX = width * 0.55;
    const base = new THREE.Mesh(new THREE.BoxGeometry(0.32, 0.08, 0.32), MAT.ironBorder); base.position.set(sideX, 0.04, 0); g.add(base);
    const post = new THREE.Mesh(new THREE.CylinderGeometry(0.045, 0.045, 1.8, 10), MAT.metal); post.position.set(sideX, 0.95, 0); post.castShadow = true; g.add(post);
    const collar = new THREE.Mesh(new THREE.CylinderGeometry(0.09, 0.09, 0.1, 10), MAT.ironBorder); collar.position.set(sideX, 1.85, 0); g.add(collar);
    const colHex = isFinish ? 0xff5a1f : 0x38bdf8;
    const orb = new THREE.Mesh(new THREE.SphereGeometry(0.18, 12, 10), new THREE.MeshStandardMaterial({ color: colHex, emissive: colHex, emissiveIntensity: 1.2, roughness: 0.25 }));
    orb.position.set(sideX, 2.04, 0); g.add(orb);
    if (!isFinish) {
      const strip = new THREE.Mesh(new THREE.BoxGeometry(width - 0.15, 0.02, 0.16), new THREE.MeshBasicMaterial({ color: 0x38bdf8, transparent: true, opacity: 0.85 }));
      strip.position.set(0, 0.045, 0); g.add(strip);
    }
    scene.add(g);
    checkpoints.push({ id, x, z, r: radius, group: g, cleared: false, isFinish });
  }

  function addKerb(x1, z1, x2, z2, width, height, mat, label, kind = "CurbHit", minY = -0.5, maxY = 1.5) {
    const dx = x2 - x1, dz = z2 - z1;
    const len = Math.hypot(dx, dz) + 0.08;
    const m = new THREE.Mesh(new THREE.BoxGeometry(width, height, len), mat);
    m.position.set((x1 + x2) * 0.5, height * 0.5, (z1 + z2) * 0.5);
    m.rotation.y = Math.atan2(dx, dz);
    m.castShadow = true; m.receiveShadow = true;
    scene.add(m);
    curbSegments.push({ x1, z1, x2, z2, halfW: width * 0.5, label, kind, minY, maxY, mesh: m, baseMat: mat, flashUntil: 0 });
    return m;
  }

  function addPole(x, z, label = "IR Bollard", kind = "SensorPoleHit") {
    const m = new THREE.Mesh(GEO.pole, MAT.pole);
    m.position.set(x, 0.575, z); m.castShadow = true;
    scene.add(m);
    sensorPoles.push({ x, z, r: 0.10, label, kind, mesh: m, flashUntil: 0 });
    return m;
  }

  function addCone(x, z) {
    const g = new THREE.Group(); g.position.set(x, 0, z);
    const base = new THREE.Mesh(GEO.coneBase, MAT.rubber); base.position.y = 0.025; g.add(base);
    const c = new THREE.Mesh(GEO.cone, MAT.cone); c.position.y = 0.28; c.castShadow = true; g.add(c);
    const collar = new THREE.Mesh(new THREE.CylinderGeometry(0.085, 0.125, 0.09, 10), MAT.white);
    collar.position.y = 0.32; g.add(collar);
    scene.add(g);
  }

  function addTree(x, z, s = 1, alt = false) {
    const g = new THREE.Group(); g.position.set(x, 0, z); g.scale.setScalar(s);
    const guard = new THREE.Mesh(new THREE.CylinderGeometry(0.82, 0.88, 0.28, 12), MAT.paver);
    guard.position.y = 0.14; guard.receiveShadow = true; g.add(guard);
    const curb = new THREE.Mesh(new THREE.TorusGeometry(0.84, 0.08, 6, 12), MAT.concrete);
    curb.rotation.x = Math.PI / 2; curb.position.y = 0.28; g.add(curb);
    const trunk = new THREE.Mesh(GEO.trunk, MAT.trunk); trunk.position.y = 1.9; trunk.castShadow = true; trunk.receiveShadow = true;
    const fA = alt ? MAT.foliageB : MAT.foliage;
    const fB = alt ? MAT.foliage : MAT.foliageB;
    const lobes = [
      [ 0.00, 4.45,  0.00, 1.18, 0.88, 1.12, fA],
      [ 0.98, 3.85, -0.52, 0.78, 0.62, 0.76, fB],
      [-0.86, 4.00,  0.56, 0.74, 0.60, 0.74, fA],
      [-0.58, 4.85, -0.45, 0.68, 0.56, 0.66, fB],
      [ 0.55, 4.95,  0.48, 0.62, 0.52, 0.62, fB]
    ];
    g.add(trunk);
    lobes.forEach(([lx, ly, lz, sx, sy, sz, mat]) => {
      const m = new THREE.Mesh(GEO.crown, mat);
      m.position.set(lx, ly, lz); m.scale.set(sx, sy, sz);
      m.castShadow = true; m.receiveShadow = true; g.add(m);
    });
    scene.add(g);
  }

  function addPerimeterWall(cx, cz, len, ry = 0) {
    const g = new THREE.Group(); g.position.set(cx, 0, cz); g.rotation.y = ry;
    const panel = new THREE.Mesh(new THREE.BoxGeometry(len, 2.8, 0.7), MAT.wall);
    panel.position.y = 1.4; panel.castShadow = true; panel.receiveShadow = true; g.add(panel);
    const cap = new THREE.Mesh(new THREE.BoxGeometry(len + 0.3, 0.22, 0.92), MAT.trim);
    cap.position.y = 2.91; g.add(cap);
    for (let x = -len * 0.5; x <= len * 0.5; x += 12) {
      const p = new THREE.Mesh(new THREE.BoxGeometry(0.75, 3.1, 0.96), MAT.concrete);
      p.position.set(x, 1.55, 0); p.castShadow = true; g.add(p);
      const pc = new THREE.Mesh(new THREE.BoxGeometry(0.92, 0.14, 1.12), MAT.trim);
      pc.position.set(x, 3.17, 0); g.add(pc);
    }
    scene.add(g);
  }

  function addJerseyBarrierRow(x1, z1, x2, z2, withReflectors = true) {
    const dist = Math.hypot(x2 - x1, z2 - z1);
    const count = Math.max(1, Math.round(dist / 3.4));
    const ry = Math.atan2(x2 - x1, z2 - z1);
    const segLen = (dist / count) - 0.14;
    for (let i = 0; i < count; i++) {
      const t = (i + 0.5) / count;
      const g = new THREE.Group();
      g.position.set(x1 + (x2 - x1) * t, 0, z1 + (z2 - z1) * t);
      g.rotation.y = ry;
      const base = new THREE.Mesh(new THREE.BoxGeometry(0.62, 0.28, segLen), MAT.barrier);
      base.position.y = 0.14; base.castShadow = true; base.receiveShadow = true; g.add(base);
      const mid = new THREE.Mesh(new THREE.BoxGeometry(0.42, 0.34, segLen), MAT.barrier);
      mid.position.y = 0.44; mid.castShadow = true; g.add(mid);
      const top = new THREE.Mesh(new THREE.BoxGeometry(0.28, 0.26, segLen), i % 2 === 0 ? MAT.kerbYB : MAT.kerbRW);
      top.position.y = 0.72; g.add(top);
      if (withReflectors && i % 2 === 0) {
        const rp = new THREE.Mesh(new THREE.BoxGeometry(0.06, 0.38, 0.14), MAT.cone);
        rp.position.y = 1.02; g.add(rp);
        const rs = new THREE.Mesh(new THREE.BoxGeometry(0.07, 0.10, 0.15), MAT.studWht);
        rs.position.y = 1.12; g.add(rs);
      }
      scene.add(g);
    }
  }

  function addCurveChevron(x, z, ry) {
    const g = new THREE.Group(); g.position.set(x, 0, z); g.rotation.y = ry;
    const post = new THREE.Mesh(new THREE.BoxGeometry(0.09, 1.5, 0.09), MAT.metal);
    post.position.y = 0.75; post.castShadow = true; g.add(post);
    const back = new THREE.Mesh(new THREE.BoxGeometry(1.18, 0.62, 0.06), MAT.metal);
    back.position.y = 1.38; g.add(back);
    const f = new THREE.Mesh(new THREE.PlaneGeometry(1.12, 0.56), MAT.chevron);
    f.position.set(0, 1.38, 0.036); g.add(f);
    const r = f.clone(); r.position.z = -0.036; r.rotation.y = Math.PI; g.add(r);
    scene.add(g);
  }

  function addSpeedBreaker(x, z, width, ry = 0) {
    const m = new THREE.Mesh(new THREE.BoxGeometry(width, 0.045, 0.85), MAT.spdBrk);
    m.position.set(x, 0.03, z); m.rotation.y = ry; m.receiveShadow = true;
    scene.add(m);
  }

  function addRoadStud(x, z, amber = true) {
    const m = new THREE.Mesh(new THREE.BoxGeometry(0.16, 0.032, 0.16), amber ? MAT.studAmb : MAT.studWht);
    m.position.set(x, 0.032, z); scene.add(m);
  }

  function addManhole(x, z) {
    const ring = new THREE.Mesh(new THREE.CylinderGeometry(0.43, 0.43, 0.02, 14), MAT.concrete);
    ring.position.set(x, 0.024, z); scene.add(ring);
    const lid = new THREE.Mesh(new THREE.CylinderGeometry(0.34, 0.34, 0.024, 14), MAT.metal);
    lid.position.set(x, 0.028, z); scene.add(lid);
  }

  function addBollard(x, z) {
    const p = new THREE.Mesh(new THREE.CylinderGeometry(0.10, 0.10, 0.84, 10), MAT.kerbYB);
    p.position.set(x, 0.42, z); p.castShadow = true; scene.add(p);
  }

  function addShrubCluster(cx, cy, cz, s = 1) {
    const g = new THREE.Group(); g.position.set(cx, cy, cz);
    const bed = new THREE.Mesh(new THREE.CylinderGeometry(1.4 * s, 1.45 * s, 0.20, 14), MAT.concrete);
    bed.position.y = 0.10; bed.receiveShadow = true; g.add(bed);
    const turf = new THREE.Mesh(new THREE.CylinderGeometry(1.22 * s, 1.22 * s, 0.06, 14), MAT.lawn);
    turf.position.y = 0.21; turf.receiveShadow = true; g.add(turf);
    [[0,0,0.58],[0.72,0.42,0.38],[-0.68,-0.32,0.36],[0.12,-0.78,0.35]].forEach(([ox, oz, r], i) => {
      const sh = new THREE.Mesh(new THREE.IcosahedronGeometry(r * s, 1), i % 2 === 0 ? MAT.foliage : MAT.foliageB);
      sh.position.set(ox * s, r * 0.55 * s + 0.18, oz * s);
      sh.scale.set(1.05, 0.78, 1.05); sh.castShadow = true; g.add(sh);
    });
    scene.add(g);
  }

  function addCCTV(x, z) {
    const g = new THREE.Group(); g.position.set(x, 0, z);
    const p = new THREE.Mesh(new THREE.BoxGeometry(0.18, 7.6, 0.18), MAT.metal); p.position.y = 3.8; p.castShadow = true;
    const a = new THREE.Mesh(new THREE.BoxGeometry(0.12, 0.12, 1.3), MAT.metal); a.position.set(0, 7.4, 0.6);
    const head = new THREE.Mesh(new THREE.BoxGeometry(0.26, 0.22, 0.44), MAT.trim); head.position.set(0, 7.2, 1.18);
    g.add(p, a, head); scene.add(g);
    cctvHeads.push(head);
  }

  function addFlagPole(x, z) {
    const g = new THREE.Group(); g.position.set(x, 0, z);
    const mast = new THREE.Mesh(new THREE.CylinderGeometry(0.06, 0.08, 9.2, 8), MAT.rail); mast.position.y = 4.6; mast.castShadow = true; g.add(mast);
    const cols = [0xff8c1a, 0xffffff, 0x138808];
    for (let s = 0; s < 3; s++) {
      for (let r = 0; r < 3; r++) {
        const m = new THREE.Mesh(new THREE.BoxGeometry(0.66, 0.32, 0.04), new THREE.MeshStandardMaterial({ color: cols[r], roughness: 0.7 }));
        m.position.set(0.42 + s * 0.66, 8.95 - r * 0.32, 0);
        g.add(m); flagStrips.push({ mesh: m, baseZ: 0, phase: s * 0.9 });
      }
    }
    scene.add(g);
  }

  function addLampPost(x, z) {
    const g = new THREE.Group(); g.position.set(x, 0, z);
    const p = new THREE.Mesh(new THREE.BoxGeometry(0.16, 8.4, 0.16), MAT.metal); p.position.y = 4.2; p.castShadow = true;
    const h = new THREE.Mesh(new THREE.BoxGeometry(0.55, 0.16, 1.2), MAT.rail); h.position.set(0, 8.4, 0.6);
    const lt = new THREE.PointLight(0xffe0a8, 1.8, 36); lt.position.set(0, 8.0, 0.9); lt.visible = false;
    g.add(p, h, lt); scene.add(g);
    lampLights.push(lt);
  }

  function buildRoadRibbon(pts, width, y = 0.018) {
    let vAcc = 0;
    for (let i = 0; i < pts.length - 1; i++) {
      const [ax, az] = pts[i], [bx, bz] = pts[i + 1];
      const dx = bx - ax, dz = bz - az, len = Math.hypot(dx, dz);
      const segLen = len + 0.42;
      const geo = new THREE.PlaneGeometry(width, segLen);
      // True world-meter UV tiling so every road (64 m straight or 2 m S-segment) has crisp, uniform asphalt grain!
      const uv = geo.attributes.uv;
      const uTile = width / 5.2, vStart = vAcc / 5.2, vEnd = (vAcc + segLen) / 5.2;
      uv.setXY(0, 0, vEnd); uv.setXY(1, uTile, vEnd); uv.setXY(2, 0, vStart); uv.setXY(3, uTile, vStart);
      uv.needsUpdate = true;
      const q = new THREE.Mesh(geo, MAT.laneAsph);
      q.rotation.x = -Math.PI / 2; q.rotation.z = arrowDir(dx, dz);
      q.position.set((ax + bx) * 0.5, y, (az + bz) * 0.5);
      q.receiveShadow = true;
      scene.add(q);
      vAcc += len;
    }
  }

  function makeBuildingFacadeTex(baseHex, accentHex) {
    const c = document.createElement("canvas"); c.width = 256; c.height = 256;
    const ctx = c.getContext("2d");
    ctx.fillStyle = baseHex; ctx.fillRect(0, 0, 256, 256);
    // Floor slab lines & individual reflective glass window panes with mullions
    for (let row = 0; row < 4; row++) {
      const y = row * 64 + 14;
      ctx.fillStyle = accentHex; ctx.fillRect(0, row * 64 + 54, 256, 8);
      for (let col = 0; col < 4; col++) {
        const x = col * 64 + 10;
        const gr = ctx.createLinearGradient(x, y, x + 44, y + 36);
        gr.addColorStop(0, Math.random() > 0.25 ? "#1b2e44" : "#243b55");
        gr.addColorStop(0.55, "#335478");
        gr.addColorStop(1, Math.random() > 0.78 ? "#c2a87f" : "#122133");
        ctx.fillStyle = gr; ctx.fillRect(x, y, 44, 34);
        ctx.strokeStyle = "rgba(255,255,255,0.22)"; ctx.lineWidth = 1.5;
        ctx.strokeRect(x, y, 44, 34);
        ctx.beginPath(); ctx.moveTo(x + 22, y); ctx.lineTo(x + 22, y + 34); ctx.stroke();
      }
    }
    const t = new THREE.CanvasTexture(c);
    t.encoding = THREE.sRGBEncoding;
    t.wrapS = t.wrapT = THREE.RepeatWrapping; t.anisotropy = 4;
    return t;
  }

  function addCitySkyline() {
    const schemes = [
      ["#e6dac6", "#c6b79f"], ["#d9d4cb", "#bab3a8"], ["#e3cbb8", "#c2a18a"],
      ["#d1dbd2", "#aebdb0"], ["#d5d8de", "#b1b6c2"]
    ];
    const mats = schemes.map(([b, a]) => new THREE.MeshStandardMaterial({ map: makeBuildingFacadeTex(b, a), roughness: 0.58, metalness: 0.14 }));
    const roofEquipMat = new THREE.MeshStandardMaterial({ color: 0x8d959f, roughness: 0.72, metalness: 0.25 });
    const spawnBlock = (x, z, w, h, d, idx) => {
      const m = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), mats[idx % mats.length]);
      m.position.set(x, h * 0.5, z); m.receiveShadow = true; scene.add(m);
      const rf = new THREE.Mesh(new THREE.BoxGeometry(w + 0.65, 0.75, d + 0.65), MAT.trim);
      rf.position.set(x, h + 0.37, z); scene.add(rf);
      // Rooftop penthouse / AC unit / water tank silhouette
      const pent = new THREE.Mesh(new THREE.BoxGeometry(w * 0.38, 1.8, d * 0.38), roofEquipMat);
      pent.position.set(x + (idx % 2 ? 1.8 : -1.8), h + 1.5, z); scene.add(pent);
    };
    let idx = 0;
    for (let x = -84; x <= 84; x += 22) { spawnBlock(x, 72 + (idx % 2) * 8, 13 + (idx % 3) * 2.5, 12 + (idx % 4) * 5.8, 11, idx++); }
    for (let z = -48; z <= 48; z += 24) {
      spawnBlock(95 + (idx % 2) * 7, z, 12, 10 + (idx % 3) * 5.8, 14, idx++);
      spawnBlock(-95 - (idx % 2) * 7, z, 12, 11 + (idx % 4) * 4.8, 14, idx++);
    }
    for (let x = -72; x <= 72; x += 26) { spawnBlock(x, -76 - (idx % 2) * 6, 15, 12 + (idx % 3) * 5.2, 11, idx++); }
    // Subtle distant hazy hills framing the far horizon (no fog on track!)
    const hillMat = new THREE.MeshBasicMaterial({ color: 0x6f8fa8, fog: false });
    for (let i = 0; i < 18; i++) {
      const ang = (i / 18) * Math.PI * 2;
      const dist = 158 + (i % 3) * 14;
      const h = 18 + (i % 4) * 9;
      const hm = new THREE.Mesh(new THREE.ConeGeometry(34 + (i % 3) * 12, h, 7), hillMat);
      hm.position.set(Math.cos(ang) * dist, h * 0.42, Math.sin(ang) * dist);
      hm.scale.set(1.8, 1.0, 1.0); hm.rotation.y = ang + Math.PI * 0.5;
      scene.add(hm);
    }
  }

  function addSkyClouds() {
    const cmTop = new THREE.MeshBasicMaterial({ color: 0xffffff, transparent: true, opacity: 0.90, fog: false });
    const cmBot = new THREE.MeshBasicMaterial({ color: 0xdce8f7, transparent: true, opacity: 0.76, fog: false });
    [[-70,62,88],[15,66,96],[84,60,68],[-92,64,-15],[92,65,-45],[-28,68,-92],[48,63,-86],[-12,58,108]].forEach(([x,y,z]) => {
      const g = new THREE.Group(); g.position.set(x, y, z);
      [-1.4, -0.5, 0.3, 1.3].forEach((p, pi) => {
        const s = pi === 1 ? 10.8 : pi === 2 ? 9.4 : 7.0;
        const m = new THREE.Mesh(new THREE.SphereGeometry(s, 12, 9), pi === 0 ? cmBot : cmTop);
        m.position.set(p * 6.0, pi === 1 ? 2.1 : pi === 2 ? 1.2 : -0.6, (pi % 2) * 1.8);
        m.scale.set(1.45, 0.56, 1.0); g.add(m);
      });
      scene.add(g);
    });
  }

  // -------------------- REALISM PACK: ROAD SIGNS, STREET DETAIL, SKID MARKS --------------------
  const speedBreakers = [[58, 19], [38, 22]];
  function canvasTex(w, h, draw) {
    const c = document.createElement("canvas"); c.width = w; c.height = h; draw(c.getContext("2d"));
    const t = new THREE.CanvasTexture(c); t.encoding = THREE.sRGBEncoding; t.anisotropy = 8; return t;
  }
  function roadSign(type, x, z, ry, label) {
    const tex = canvasTex(256, 256, g => {
      const poly = (pts, fill, line) => { g.beginPath(); pts.forEach(([a, b], i) => i ? g.lineTo(a, b) : g.moveTo(a, b)); g.closePath(); g.fillStyle = fill; g.fill(); if (line) { g.lineWidth = 18; g.lineJoin = "round"; g.strokeStyle = line; g.stroke(); } };
      g.textAlign = "center"; g.textBaseline = "middle";
      const text = (t, y, px, col) => { g.fillStyle = col; g.font = `bold ${px}px Arial, 'Noto Sans Gujarati', sans-serif`; g.fillText(t, 128, y); };
      if (type === "stop") { poly([...Array(8)].map((_, i) => [128 + 122 * Math.cos((i + 0.5) * Math.PI / 4), 128 + 122 * Math.sin((i + 0.5) * Math.PI / 4)]), "#c8161d"); text("STOP", 110, 66, "#fff"); text("થોભો", 172, 42, "#fff"); }
      else if (type === "park") { g.fillStyle = "#0b56a8"; g.fillRect(8, 8, 240, 240); text("P", 130, 170, "#fff"); }
      else if (type === "speed" || type === "nohorn") {
        g.beginPath(); g.arc(128, 128, 112, 0, 7); g.fillStyle = "#fff"; g.fill(); g.lineWidth = 24; g.strokeStyle = "#c8161d"; g.stroke();
        if (type === "speed") text("30", 134, 108, "#111");
        else { poly([[60, 108], [95, 108], [185, 70], [185, 188], [95, 150], [60, 150]], "#111"); g.beginPath(); g.moveTo(52, 52); g.lineTo(204, 204); g.stroke(); }
      } else {
        poly([[128, 16], [242, 228], [14, 228]], "#fff", "#c8161d");
        if (type === "slope") poly([[62, 196], [190, 196], [190, 128]], "#111");
        else if (type === "bump") { g.beginPath(); g.arc(128, 196, 52, Math.PI, 0); g.fillStyle = "#111"; g.fill(); }
        else { g.beginPath(); g.moveTo(108, 200); g.quadraticCurveTo(108, 130, 160, 118); g.lineWidth = 22; g.strokeStyle = "#111"; g.stroke(); poly([[148, 90], [190, 112], [156, 146]], "#111"); }
      }
    });
    const grp = new THREE.Group(); grp.position.set(x, 0, z); grp.rotation.y = ry;
    const post = new THREE.Mesh(new THREE.CylinderGeometry(0.05, 0.05, 2.35, 10), MAT.metal); post.position.y = 1.175; post.castShadow = true;
    const faceMat = new THREE.MeshStandardMaterial({ map: tex, transparent: true, alphaTest: 0.5, roughness: 0.36, metalness: 0.06 });
    const faceF = new THREE.Mesh(new THREE.PlaneGeometry(1.12, 1.12), faceMat); faceF.position.set(0, 2.48, 0.065);
    const faceR = new THREE.Mesh(new THREE.PlaneGeometry(1.12, 1.12), faceMat); faceR.position.set(0, 2.48, -0.065); faceR.rotation.y = Math.PI;
    grp.add(post, faceF, faceR);
    if (label) {
      addSign(1.56, 0.46, 0, 1.56, 0, 0, "#f5c818", "#111", "#111", label, "", false);
      grp.add(scene.children[scene.children.length - 1]);
    }
    scene.add(grp);
  }
  function addAutoRickshaw(x, z, ry) {
    const g = new THREE.Group(); g.position.set(x, 0, z); g.rotation.y = ry;
    const green = new THREE.MeshStandardMaterial({ color: 0x17733a, roughness: 0.35, metalness: 0.3 });
    const yellow = new THREE.MeshStandardMaterial({ color: 0xf2c012, roughness: 0.45 });
    const add = (geo, m, px, py, pz) => { const o = new THREE.Mesh(geo, m); o.position.set(px, py, pz); o.castShadow = true; g.add(o); return o; };
    const B = (w, h, d) => new THREE.BoxGeometry(w, h, d);
    add(B(1.3, 0.65, 2.1), green, 0, 0.65, -0.1); add(B(0.8, 0.6, 0.5), green, 0, 0.65, 1.15);
    add(B(1.36, 0.14, 2.2), yellow, 0, 1.78, -0.05); add(B(1.3, 0.8, 0.1), yellow, 0, 1.35, -1.1);
    [-0.6, 0.6].forEach(px => { add(B(0.06, 0.8, 0.06), MAT.rubber, px, 1.35, 0.85); add(new THREE.CylinderGeometry(0.27, 0.27, 0.16, 14), MAT.rubber, px, 0.27, -0.75).rotation.z = Math.PI / 2; });
    add(new THREE.CylinderGeometry(0.27, 0.27, 0.14, 14), MAT.rubber, 0, 0.27, 1.2).rotation.z = Math.PI / 2;
    scene.add(g);
  }
  function addRealism() {
    roadSign("speed", 62.6, 20, 0);
    roadSign("slope", 26.5, -36.2, Math.PI / 2, "SLOPE");
    roadSign("park", -62.5, -14, Math.PI, "PARKING");
    roadSign("bump", 33.4, 14, Math.PI);
    roadSign("stop", 33.4, 28, Math.PI);
    [-42, -37, -32].forEach(x => addAutoRickshaw(x, -44.5, 0));
    // Natural low rounded border shrubs along the compound perimeter (replaces pale spiky cones!)
    const shrubGeo = new THREE.DodecahedronGeometry(0.42, 1);
    const shrubMats = [
      new THREE.MeshStandardMaterial({ color: 0x2f6425, roughness: 0.90 }),
      new THREE.MeshStandardMaterial({ color: 0x3b762d, roughness: 0.88 }),
      new THREE.MeshStandardMaterial({ color: 0x28551f, roughness: 0.92 })
    ];
    let si = 0;
    for (let x = -66; x <= 66; x += 6.5) {
      [-48.6, 48.6].forEach(z => {
        if ((si++) % 3 === 0) return;
        const m = new THREE.Mesh(shrubGeo, shrubMats[si % shrubMats.length]);
        const s = 0.8 + ((si * 37) % 10) * 0.07;
        m.position.set(x + ((si % 3) - 1) * 0.9, 0.16 * s, z + ((si % 2) ? 0.5 : -0.4));
        m.scale.set(1.35 * s, 0.58 * s, 1.15 * s);
        m.rotation.y = si * 1.1; m.castShadow = true; m.receiveShadow = true;
        scene.add(m);
      });
    }
    for (let z = -42; z <= 42; z += 7.5) {
      [-67.8, 67.8].forEach(x => {
        const m = new THREE.Mesh(shrubGeo, shrubMats[(si++) % shrubMats.length]);
        const s = 0.85 + ((si * 23) % 10) * 0.06;
        m.position.set(x + ((si % 2) ? -0.5 : 0.4), 0.17 * s, z);
        m.scale.set(1.25 * s, 0.60 * s, 1.35 * s);
        m.rotation.y = si * 0.9; m.castShadow = true; m.receiveShadow = true;
        scene.add(m);
      });
    }
  }
  const SKID_N = 300;
  const skids = new THREE.InstancedMesh(new THREE.PlaneGeometry(0.19, 0.5).rotateX(-Math.PI / 2),
    new THREE.MeshBasicMaterial({ color: 0x08080a, transparent: true, opacity: 0.45, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -5 }), SKID_N);
  const skidDummy = new THREE.Object3D(); let skidIdx = 0;
  skids.count = 0; skids.frustumCulled = false; scene.add(skids);
  function layRubber(x, y, z, yaw) {
    for (const side of [-0.81, 0.81]) {
      skidDummy.position.set(x - Math.sin(yaw) * 1.28 + Math.cos(yaw) * side, y + 0.05, z - Math.cos(yaw) * 1.28 - Math.sin(yaw) * side);
      skidDummy.rotation.y = yaw; skidDummy.updateMatrix();
      skids.setMatrixAt(skidIdx, skidDummy.matrix); skidIdx = (skidIdx + 1) % SKID_N;
    }
    skids.count = Math.min(SKID_N, skids.count + 2); skids.instanceMatrix.needsUpdate = true;
  }

  function buildCurvedArc(cx, cz, radius, laneW, a0, a1, segs) {
    const hw = laneW * 0.5, rIn = radius - hw, rOut = radius + hw;
    // Seamless curved asphalt mesh (zero jagged overlapping triangles!) with world-scale UVs
    const verts = [], uvs = [], idx = [];
    let arcAcc = 0;
    for (let i = 0; i <= segs; i++) {
      const a = a0 + (a1 - a0) * (i / segs);
      const ca = Math.cos(a), sa = Math.sin(a);
      if (i > 0) arcAcc += Math.abs((a1 - a0) / segs) * radius;
      verts.push(cx + ca * rIn, 0.019, cz + sa * rIn);
      verts.push(cx + ca * rOut, 0.019, cz + sa * rOut);
      const v = arcAcc / 5.2;
      uvs.push(0, v, laneW / 5.2, v);
      if (i < segs) {
        const b = i * 2;
        idx.push(b, b + 1, b + 2, b + 1, b + 3, b + 2);
      }
    }
    const geo = new THREE.BufferGeometry();
    geo.setAttribute("position", new THREE.Float32BufferAttribute(verts, 3));
    geo.setAttribute("uv", new THREE.Float32BufferAttribute(uvs, 2));
    geo.setIndex(idx); geo.computeVertexNormals();
    const arcMesh = new THREE.Mesh(geo, MAT.laneAsph);
    arcMesh.material = MAT.laneAsph.clone(); arcMesh.material.side = THREE.DoubleSide;
    arcMesh.receiveShadow = true;
    scene.add(arcMesh);

    // Smooth curved white shoulder edge lines + dashed centerline + yellow/red kerbs
    const lineMat = MAT.white;
    for (let i = 0; i < segs; i++) {
      const t0 = a0 + (a1 - a0) * (i / segs), t1 = a0 + (a1 - a0) * ((i + 1) / segs);
      const tm = (t0 + t1) * 0.5;
      const segLen = Math.abs(t1 - t0) * radius + 0.06;
      const ry = -Math.atan2(-Math.sin(tm), Math.cos(tm));
      [rIn + 0.22, rOut - 0.22].forEach(rl => {
        paintRect(0.15, segLen, lineMat, cx + Math.cos(tm) * rl, 0.032, cz + Math.sin(tm) * rl, ry);
      });
      if (i % 2 === 0) {
        paintRect(0.14, segLen * 0.72, lineMat, cx + Math.cos(tm) * radius, 0.032, cz + Math.sin(tm) * radius, ry);
      }
      addKerb(cx + Math.cos(t0) * rIn, cz + Math.sin(t0) * rIn, cx + Math.cos(t1) * rIn, cz + Math.sin(t1) * rIn, 0.28, 0.17, MAT.kerbYB, "Curve Inner Curb");
      addKerb(cx + Math.cos(t0) * rOut, cz + Math.sin(t0) * rOut, cx + Math.cos(t1) * rOut, cz + Math.sin(t1) * rOut, 0.28, 0.17, MAT.kerbRW, "Curve Outer Curb");
    }
  }

  function addDeadEndBarricade(x, z, ry, width = 6.2) {
    const g = new THREE.Group();
    g.position.set(x, 0, z); g.rotation.y = ry;
    const base = new THREE.Mesh(new THREE.BoxGeometry(width, 0.52, 0.48), MAT.barrierConcrete || MAT.concrete);
    base.position.y = 0.26; base.castShadow = true; base.receiveShadow = true; g.add(base);
    const stripe = new THREE.Mesh(new THREE.BoxGeometry(width, 0.52, 0.34), MAT.kerbRW);
    stripe.position.y = 0.78; stripe.castShadow = true; g.add(stripe);
    [-width * 0.42, width * 0.42].forEach(px => {
      const post = new THREE.Mesh(new THREE.BoxGeometry(0.14, 2.0, 0.14), MAT.ironBorder);
      post.position.set(px, 1.0, 0); g.add(post);
    });
    scene.add(g);
    addSign(3.6, 1.05, x - Math.sin(ry) * 0.24, 1.75, z - Math.cos(ry) * 0.24, ry, "#d6231e", "#fff", "#fff", "DEAD END", "STOP HERE", false);
    const hw = width * 0.5;
    const dx = Math.cos(ry) * hw, dz = -Math.sin(ry) * hw;
    curbSegments.push({ x1: x - dx, z1: z - dz, x2: x + dx, z2: z + dz, halfW: 0.35, label: "Dead End Barricade", kind: "CurbHit", minY: -0.5, maxY: 2.5, mesh: null, flashUntil: 0 });
  }

  function buildWorld() {
    // Crisp sunlit emerald park ground & compound lawn (sharp contrast vs dark slate track!)
    boxMesh(280, 0.4, 240, MAT.lawn, 0, -0.22, 0, false);
    paintRect(146, 105, MAT.lawn, 0, 0.002, -1.5);
    addCitySkyline();
    addSkyClouds();

    // Compound perimeter walls (Z in [-55, 52])
    addPerimeterWall(0, -55, 148, 0);
    addPerimeterWall(0,  52, 148, 0);
    addPerimeterWall(74, -1.5, 107, Math.PI / 2);
    addPerimeterWall(-74, -1.5, 107, Math.PI / 2);

    // Realistic Ahmedabad RTO Office Building (North-Center behind the Slope overlooking whole ADTT)
    const office = boxMesh(26, 5.8, 9.5, MAT.facade, 0, 2.9, -46.5);
    office.material = [MAT.wall, MAT.wall, MAT.wall, MAT.wall, MAT.facade, MAT.facade];
    boxMesh(26.8, 0.55, 10.3, MAT.trim, 0, 6.0, -46.5);
    boxMesh(18.5, 0.28, 4.6, MAT.trim, 0, 3.25, -40.3);
    [-8, 0, 8].forEach(px => boxMesh(0.30, 3.2, 0.30, MAT.metal, px, 1.6, -38.3));
    boxMesh(8.5, 0.24, 1.1, MAT.concrete, 0, 0.12, -41.2, false);
    addSign(9.2, 2.1, 0, 4.75, -41.68, 0, "#143d84", "#fff", "#fff", "AHMEDABAD RTO", "GJ-01 ADTT TRACK", false);
    boxMesh(28, 0.06, 5.4, MAT.paver, 0, 0.03, -39.3, false);
    boxMesh(28.2, 0.16, 0.24, MAT.kerbYB, 0, 0.08, -36.55, false);
    for (let bx = -12; bx <= 12; bx += 4) addBollard(bx, -37.0);

    // Security Guard Booth beside bottom-right ENTRY
    boxMesh(3.2, 2.7, 2.8, MAT.wall, 66, 1.35, 40);
    boxMesh(3.8, 0.28, 3.4, MAT.trim, 66, 2.82, 40);
    boxMesh(2.2, 0.95, 0.08, MAT.trim, 66, 1.55, 38.58, false);
    boxMesh(4.0, 0.12, 3.6, MAT.paver, 66, 0.06, 40, false);

    // Trees, CCTV, Indian Tricolor flag & lamps (all clear of official 6-step roads!)
    [[-66,-42],[-67,-18],[-67,12],[-66,42],[66,-44],[68,-24],[68,18],[66,46],
     [-28,-46],[28,-46],[48,-46],[-36,44],[-8,44],[20,44],[48,44]]
      .forEach(([x, z], i) => addTree(x, z, 0.85 + (i % 3) * 0.22, i % 2 === 0));
    [[63,26],[26,-36.5],[-62.5,-16],[-38,-12],[31,20],[42.5,26]].forEach(([x, z]) => addCCTV(x, z));
    addFlagPole(20, -40);
    [-50, 0, 50].forEach(lx => { addLampPost(lx, -38.5); addLampPost(lx, 43); });

    // --- 1. ENTRY (Bottom-Right x=58 heading North -Z) ---
    buildRoadRibbon([[58, 42], [58, -22]], 5.4, 0.018);
    addGantry(58, 30, Math.PI, 6.4, "1. ENTRY", "FASTEN SEATBELT [B]", "#14569e");
    paintRect(5.0, 0.32, MAT.white, 58, 0.032, 34);
    for (let i = -2; i <= 2; i++) {
      paintRect(0.42, 1.5, MAT.white, 58 + i * 0.9, 0.032, 32.6);
      paintRect(0.42, 1.5, MAT.white, 38 + i * 0.9, 0.032, 32.2);
    }
    addStencil("ENTRY", 58, 0.032, 35.5, 0, 3.8, 1.6);
    paintRect(0.16, 62, MAT.white, 55.5, 0.031, 10);
    paintRect(0.16, 62, MAT.white, 60.5, 0.031, 10);
    addCenterDashes(58, 28, 58, -21);
    addArrow(58, 22, arrowDir(0, -1), 2.5);
    addArrow(58, -2, arrowDir(0, -1), 2.5);
    addSpeedBreaker(58, 19, 5.0, 0);
    addCone(54.2, 34); addCone(61.8, 34); addCone(54.2, 26); addCone(61.8, 26);
    addJerseyBarrierRow(61.5, 38, 61.5, -18, true);
    addJerseyBarrierRow(54.5, 38, 54.5, -18, true);
    for (let z = -18; z <= 34; z += 4.5) { addRoadStud(55.6, z, false); addRoadStud(60.4, z, true); }
    addManhole(59.6, 12);

    // Smooth NE curve: (58, -22) -> (48, -32) (LEFT turn [Z]!)
    buildCurvedArc(48, -22, 10, 5.4, 0, -Math.PI / 2, 10);
    addCurveChevron(58.5, -29.8, -Math.PI * 0.75);

    // --- 2. SLOPE / GRADIENT (Top North edge z=-32 heading West -X) ---
    buildRoadRibbon([[48, -32], [22, -32]], 5.4, 0.018);
    buildRoadRibbon([[-15, -32], [-48, -32]], 5.4, 0.018);
    addKerb(22, -29.2, 48, -29.2, 0.28, 0.17, MAT.kerbYB, "Slope Approach Curb");
    addKerb(22, -34.8, 48, -34.8, 0.28, 0.17, MAT.kerbYB, "Slope Approach Curb");
    addKerb(-48, -29.2, -15, -29.2, 0.28, 0.17, MAT.kerbYB, "Slope Exit Curb");
    addKerb(-48, -34.8, -15, -34.8, 0.28, 0.17, MAT.kerbYB, "Slope Exit Curb");
    addCenterDashes(47, -32, 24, -32);
    addCenterDashes(-17, -32, -47, -32);
    paintRect(26, 0.16, MAT.white, 35, 0.031, -29.55);
    paintRect(26, 0.16, MAT.white, 35, 0.031, -34.45);
    paintRect(33, 0.16, MAT.white, -31.5, 0.031, -29.55);
    paintRect(33, 0.16, MAT.white, -31.5, 0.031, -34.45);
    addArrow(35, -32, arrowDir(-1, 0), 2.5);
    addArrow(-31, -32, arrowDir(-1, 0), 2.5);
    addStencil("SLOPE", 30, 0.038, -32, Math.PI / 2, 3.8, 1.8, "#facc15");
    addCheckpointMarker("slope_entry", 26, -32, -Math.PI / 2, 5.2, 2.8);

    const slopeRad = Math.atan2(RAMP.height, RAMP.lenUp);
    const hyp = Math.hypot(RAMP.lenUp, RAMP.height);
    // Ascending West (-X): x from 22 -> 6; Crest: x from 6 -> 1; Descending West: x from 1 -> -15
    const rUp = boxMesh(hyp, 0.28, RAMP.halfW * 2, MAT.concrete, 14, RAMP.height * 0.5 - 0.14, RAMP.zCenter);
    rUp.rotation.z = -slopeRad;
    boxMesh(RAMP.crestLen, RAMP.height, RAMP.halfW * 2, MAT.concrete, 3.5, RAMP.height * 0.5, RAMP.zCenter);
    const rDn = boxMesh(hyp, 0.28, RAMP.halfW * 2, MAT.concrete, -7, RAMP.height * 0.5 - 0.14, RAMP.zCenter);
    rDn.rotation.z = slopeRad;

    [-1, 1].forEach(side => {
      const zR = RAMP.zCenter + side * (RAMP.halfW + 0.14);
      const ruT = boxMesh(hyp, 0.08, 0.08, MAT.rail, 14, RAMP.height * 0.5 + 0.84, zR); ruT.rotation.z = -slopeRad;
      const ruM = boxMesh(hyp, 0.07, 0.07, MAT.rail, 14, RAMP.height * 0.5 + 0.44, zR); ruM.rotation.z = -slopeRad;
      boxMesh(RAMP.crestLen, 0.08, 0.08, MAT.rail, 3.5, RAMP.height + 0.84, zR);
      boxMesh(RAMP.crestLen, 0.07, 0.07, MAT.rail, 3.5, RAMP.height + 0.44, zR);
      const rdT = boxMesh(hyp, 0.08, 0.08, MAT.rail, -7, RAMP.height * 0.5 + 0.84, zR); rdT.rotation.z = slopeRad;
      const rdM = boxMesh(hyp, 0.07, 0.07, MAT.rail, -7, RAMP.height * 0.5 + 0.44, zR); rdM.rotation.z = slopeRad;
      for (let d = 0.6; d <= RAMP.lenUp; d += 2.6) {
        const py = (d / RAMP.lenUp) * RAMP.height;
        boxMesh(0.10, 0.96, 0.10, MAT.metal, 22 - d, py + 0.42, zR, false);
        boxMesh(0.10, 0.96, 0.10, MAT.metal, 1 - (RAMP.lenDown - d), py + 0.42, zR, false);
      }
      boxMesh(0.10, 0.96, 0.10, MAT.metal, 5.0, RAMP.height + 0.42, zR, false);
      boxMesh(0.10, 0.96, 0.10, MAT.metal, 2.0, RAMP.height + 0.42, zR, false);
      const zE = RAMP.zCenter + side * (RAMP.halfW + 0.06);
      const eu = boxMesh(hyp, 0.14, 0.12, MAT.ironBorder, 14, RAMP.height * 0.5 + 0.02, zE, false); eu.rotation.z = -slopeRad;
      boxMesh(RAMP.crestLen, 0.14, 0.12, MAT.ironBorder, 3.5, RAMP.height + 0.02, zE, false);
      const ed = boxMesh(hyp, 0.14, 0.12, MAT.ironBorder, -7, RAMP.height * 0.5 + 0.02, zE, false); ed.rotation.z = slopeRad;
      curbSegments.push({ x1: -15, z1: zR, x2: 22, z2: zR, halfW: 0.12, label: "Gradient Rail", kind: "CurbHit", minY: -0.5, maxY: 4.5, mesh: null, flashUntil: 0 });
    });
    // Yellow stop box midway up uphill ramp (x = 14.32) + red stop line ahead of it (x = 12.07)
    const sBox = paintRect(4.8, RAMP.halfW * 1.72, MAT.yellow, 22 - RAMP.lenUp * 0.48, RAMP.height * 0.48 + 0.03, RAMP.zCenter);
    sBox.rotation.order = "ZYX"; sBox.rotation.x = -Math.PI / 2; sBox.rotation.z = -slopeRad;
    const sLine = paintRect(0.34, RAMP.halfW * 1.82, MAT.red, 22 - RAMP.lenUp * 0.48 - 2.25, RAMP.height * 0.48 + 0.46, RAMP.zCenter);
    sLine.rotation.order = "ZYX"; sLine.rotation.x = -Math.PI / 2; sLine.rotation.z = -slopeRad;
    addSign(4.6, 1.6, 21.0, 2.0, -25.8, Math.PI / 2, "#f3c614", "#111", "#111", "2. SLOPE TEST", "STOP & HOLD 1.5S", true);

    // Smooth NW curve: (-48, -32) -> (-58, -22) (LEFT turn [Z]!)
    buildCurvedArc(-48, -22, 10, 5.4, -Math.PI / 2, -Math.PI, 10);
    addCurveChevron(-58.5, -29.8, Math.PI * 0.75);

    // --- 3. PARALLEL PARKING (West edge x=-58 heading South +Z, ROOMY bay on the driver's LEFT / inner East!) ---
    buildRoadRibbon([[-58, -22], [-58, 14]], 5.4, 0.018);
    paintRect(0.18, 36, MAT.white, -60.4, 0.03, -4);
    addKerb(-60.8, -22, -60.8, 14, 0.28, 0.17, MAT.kerbYB, "Park West Curb");
    addKerb(-55.2, -22, -55.2, -6.5, 0.28, 0.17, MAT.kerbYB, "Park East Curb N");
    addKerb(-55.2, 2.5, -55.2, 14, 0.28, 0.17, MAT.kerbYB, "Park East Curb S");
    addCenterDashes(-58, -20, -58, 12);
    paintRect(0.16, 15, MAT.white, -55.55, 0.031, -14.5);
    paintRect(0.16, 11, MAT.white, -55.55, 0.031, 8.5);
    addArrow(-58, -14, arrowDir(0, 1), 2.5);
    addArrow(-58, 8, arrowDir(0, 1), 2.5);
    paintRect(PARKING.width, PARKING.length, MAT.yellow, PARKING.cx, 0.025, PARKING.cz);
    paintRect(PARKING.width - 0.34, PARKING.length - 0.34, MAT.laneAsph, PARKING.cx, 0.033, PARKING.cz);
    addStencil("P", PARKING.cx, 0.04, PARKING.cz, Math.PI, 2.4, 2.0, "#facc15");
    addKerb(PARKING.cx + PARKING.width * 0.5 + 0.16, PARKING.cz - PARKING.length * 0.5 - 0.4,
            PARKING.cx + PARKING.width * 0.5 + 0.16, PARKING.cz + PARKING.length * 0.5 + 0.4,
            0.28, 0.18, MAT.kerbYB, "Parking Curb");
    addPole(PARKING.cx + PARKING.width * 0.5, PARKING.cz + PARKING.length * 0.5 + 0.25, "Parking Front-Curb Pole");
    addPole(PARKING.cx - PARKING.width * 0.5, PARKING.cz + PARKING.length * 0.5 + 0.25, "Parking Front Pole");
    addPole(PARKING.cx + PARKING.width * 0.5, PARKING.cz - PARKING.length * 0.5 - 0.25, "Parking Rear-Curb Pole");
    addPole(PARKING.cx - PARKING.width * 0.5, PARKING.cz - PARKING.length * 0.5 - 0.25, "Parking Rear Pole");
    boxMesh(1.5, 0.10, 0.18, MAT.kerbYB, PARKING.cx + 0.35, 0.06, PARKING.cz + PARKING.length * 0.5 - 0.72, false);
    boxMesh(1.5, 0.10, 0.18, MAT.kerbYB, PARKING.cx + 0.35, 0.06, PARKING.cz - PARKING.length * 0.5 + 0.72, false);
    addCone(-55.2, -13); addCone(-55.2, 8.5);
    addCheckpointMarker("park_entry", -58, -16, 0, 5.0, 2.8);
    addSign(4.6, 1.6, -48.6, 2.0, -2.0, Math.PI, "#197047", "#fff", "#fff", "3. PARALLEL PARK", "SIGNAL L [Z] REV", true);

    // Smooth SW curve: (-58, 14) -> (-48, 24) (LEFT turn [Z]!)
    buildCurvedArc(-48, 14, 10, 5.4, Math.PI, Math.PI / 2, 10);
    addCurveChevron(-58.5, 21.8, Math.PI * 0.25);

    // --- South Connector Road to Fig-8 Fork & Dead End #1 (z = +24, heading East +X) ---
    buildRoadRibbon([[-48, 24], [29.8, 24]], 5.6, 0.018);
    addKerb(-48, 26.8, 29.8, 26.8, 0.28, 0.17, MAT.kerbYB, "South Road S Curb");
    addKerb(-48, 21.2, -40.8, 21.2, 0.28, 0.17, MAT.kerbYB, "South Road N Curb W");
    addKerb(-33.0, 21.2, 12.2, 21.2, 0.28, 0.17, MAT.kerbYB, "South Road N Curb Mid");
    addKerb(19.5, 21.2, 29.8, 21.2, 0.28, 0.17, MAT.kerbYB, "South Road N Curb E");
    addJerseyBarrierRow(-44, 27.5, 26, 27.5, true);
    for (let x = -42; x <= 24; x += 4.5) addRoadStud(x, 26.35, true);
    addManhole(0, 25.4);
    addCenterDashes(-46, 24, 18, 24);
    paintRect(77.8, 0.16, MAT.white, -9.1, 0.031, 26.55);
    paintRect(26, 0.16, MAT.white, -21, 0.031, 21.45);
    addArrow(-16, 24, arrowDir(1, 0), 2.5);
    addArrow(6, 24, arrowDir(1, 0), 2.5);

    // --- 4. TILTED FIGURE-8 (Diagonal SW->NE, PROPER TWO-WAY IN/OUT THROAT with UP & DOWN arrows!) ---
    const thA = { x: -38.0, z: 24.0 }, thB = { x: -33.1, z: 11.1 };
    const thDX = thB.x - thA.x, thDZ = thB.z - thA.z, thLen = Math.hypot(thDX, thDZ);
    const thU = { x: thDX / thLen, z: thDZ / thLen };          // forward INTO Figure-8 (NNE)
    const thR = { x: -thU.z, z: thU.x };                       // right side when facing INTO Fig-8 (ESE)
    const thAng = arrowDir(thU.x, thU.z);
    const thOutAng = arrowDir(-thU.x, -thU.z);
    const thPt = (s, lat = 0) => ({ x: thA.x + thU.x * s + thR.x * lat, z: thA.z + thU.z * s + thR.z * lat });

    // Seamless aligned asphalt throat bridging South Road straight into cA ring!
    buildRoadRibbon([[thA.x, thA.z], [thB.x, thB.z]], 7.2, 0.020);
    // Clean yellow/black kerbs & solid white shoulder lines meeting South Road z=21.2 with ZERO overlap!
    const lS = thPt(1.63, -3.6), lE = thPt(11.8, -3.6);
    const rS = thPt(4.36,  3.6), rE = thPt(11.8,  3.6);
    addKerb(lS.x, lS.z, lE.x, lE.z, 0.28, 0.17, MAT.kerbYB, "Fig-8 Throat Left Curb");
    addKerb(rS.x, rS.z, rE.x, rE.z, 0.28, 0.17, MAT.kerbYB, "Fig-8 Throat Right Curb");
    const lsS = thPt(1.63, -3.28), lsE = thPt(12.2, -3.28);
    const rsS = thPt(4.36,  3.28), rsE = thPt(12.2,  3.28);
    paintRect(0.16, Math.hypot(lsE.x - lsS.x, lsE.z - lsS.z), MAT.white, (lsS.x + lsE.x) * 0.5, 0.032, (lsS.z + lsE.z) * 0.5, thAng);
    paintRect(0.16, Math.hypot(rsE.x - rsS.x, rsE.z - rsS.z), MAT.white, (rsS.x + rsE.x) * 0.5, 0.032, (rsS.z + rsE.z) * 0.5, thAng);
    // Dashed center divider separating IN (left) & OUT (right) lanes
    const cS = thPt(3.0, 0), cE = thPt(12.2, 0);
    addCenterDashes(cS.x, cS.z, cE.x, cE.z, 1.8, 1.6, 0.034);
    // UP (ENTRY / IN) arrows on LEFT lane + DOWN (EXIT / OUT) arrows on RIGHT lane!
    const in1 = thPt(6.8, -1.72), in2 = thPt(10.8, -1.72);
    const out1 = thPt(6.8, 1.72), out2 = thPt(10.8, 1.72);
    addArrow(in1.x, in1.z, thAng, 2.2, 0.044);
    addArrow(in2.x, in2.z, thAng, 2.1, 0.044);
    addArrow(out1.x, out1.z, thOutAng, 2.2, 0.044);
    addArrow(out2.x, out2.z, thOutAng, 2.1, 0.044);
    const inLbl = thPt(4.8, -1.72), outLbl = thPt(8.8, 1.72);
    addStencil("IN",  inLbl.x,  0.040, inLbl.z,  thAng,    1.9, 1.1, "#4ade80");
    addStencil("OUT", outLbl.x, 0.040, outLbl.z, thOutAng, 2.2, 1.1, "#fb923c");

    const crossAng = Math.atan2(FIG8.cB.z - FIG8.cA.z, FIG8.cB.x - FIG8.cA.x);
    [FIG8.cA, FIG8.cB].forEach(c => {
      const ring = new THREE.Mesh(new THREE.RingGeometry(FIG8.rIn - 0.1, FIG8.rOut + 0.1, 48), MAT.laneAsph);
      ring.rotation.x = -Math.PI / 2; ring.position.set(c.x, 0.022, c.z); ring.receiveShadow = true; scene.add(ring);
      const disc = new THREE.Mesh(new THREE.CylinderGeometry(FIG8.rIn - 0.05, FIG8.rIn - 0.05, 0.14, 36), MAT.paver);
      disc.position.set(c.x, 0.07, c.z); disc.receiveShadow = true; scene.add(disc);
      addShrubCluster(c.x, 0.14, c.z, 1.25);
    });
    buildFig8Ring(FIG8.cA, crossAng, 115 * Math.PI / 180);
    buildFig8Ring(FIG8.cB, crossAng + Math.PI, -999);
    addStencil("FIG-8", (FIG8.cA.x + FIG8.cB.x) * 0.5, 0.042, (FIG8.cA.z + FIG8.cB.z) * 0.5, 0, 3.8, 1.8, "#f4c918");
    const gatePt = thPt(12.2, 0);
    addSign(4.6, 1.6, -23.5, 2.0, -18.0, 0, "#f3c614", "#111", "#111", "4. FIGURE-8", "ONE IN / OUT GATE", true);
    const gSignPt = thPt(9.6, -6.2);
    addSign(4.4, 1.5, gSignPt.x, 2.0, gSignPt.z, thAng + Math.PI, "#ea580c", "#fff", "#fff", "FIG-8 GATE", "IN ↑  |  OUT ↓", true);
    addCheckpointMarker("fig8_entry", gatePt.x, gatePt.z, thAng + Math.PI, 6.2, 3.0);
    addArrow(-24.2, 8.2, arrowDir(5.0, -5.0), 2.2);
    addArrow(-13.2, -12.2, arrowDir(-5.0, 5.0), 2.2);

    // --- 5. DEAD END #1 -> VERTICAL REVERSE-S (reversing North -Z) -> DEAD END #2 ---
    paintRect(8.5, 5.2, MAT.yellow, 23.5, 0.025, 24);
    paintRect(7.9, 4.6, MAT.laneAsph, 23.5, 0.033, 24);
    addStencil("DEAD END", 23.5, 0.04, 24, -Math.PI / 2, 3.8, 1.6, "#ef4444");
    addDeadEndBarricade(29.8, 24, -Math.PI / 2, 6.2);
    addSign(4.6, 1.6, 23.5, 2.1, 19.2, 0, "#d63c1e", "#fff", "#fff", "5. DEAD END #1", "SHIFT [R] REVERSE", true);

    paintRect(7.8, 5.2, MAT.yellow, 3.5, 0.025, -18);
    paintRect(7.2, 4.6, MAT.laneAsph, 3.5, 0.033, -18);
    addDeadEndBarricade(-3.8, -18, Math.PI / 2, 6.2);
    addSign(4.6, 1.6, 3.5, 2.1, -22.8, 0, "#198042", "#fff", "#fff", "DEAD END #2", "SHIFT [D] TO EXIT", true);

    const sPts = [];
    for (let i = 0; i <= 22; i++) sPts.push([sampleS(i / 22).x, sampleS(i / 22).z]);
    buildRoadRibbon(sPts, REV_S.laneW, 0.02);
    for (let i = 1; i < 21; i++) {
      const [ax, az] = sPts[i], [bx, bz] = sPts[i + 1];
      const dx = bx - ax, dz = bz - az, l = Math.hypot(dx, dz), rx = -dz / l, rz = dx / l, hw = REV_S.laneW * 0.5;
      addKerb(ax + rx * hw, az + rz * hw, bx + rx * hw, bz + rz * hw, 0.28, 0.17, MAT.kerbYB, "Reverse-S Curb");
      addKerb(ax - rx * hw, az - rz * hw, bx - rx * hw, bz - rz * hw, 0.28, 0.17, MAT.kerbYB, "Reverse-S Curb");
      if (i % 4 === 2) {
        addPole(bx + rx * (hw + 0.35), bz + rz * (hw + 0.35), "Reverse-S IR Pole");
        addPole(bx - rx * (hw + 0.35), bz - rz * (hw + 0.35), "Reverse-S IR Pole");
      }
    }
    [0.22, 0.50, 0.78, 0.96].forEach((gt, gi) => {
      const gp = sampleS(gt);
      const gp2 = sampleS(Math.min(1, gt + 0.02));
      addCheckpointMarker(`revs_${gi}`, gp.x, gp.z, Math.atan2(gp2.x - gp.x, gp2.z - gp.z), REV_S.laneW, 2.9);
    });
    addStencil("REV-S", 15, 0.038, 16, 0, 3.8, 1.8, "#fb923c");
    const rsA = sampleS(0.24), rsA2 = sampleS(0.28);
    const rsB = sampleS(0.72), rsB2 = sampleS(0.76);
    addArrow(rsA.x, rsA.z, arrowDir(rsA2.x - rsA.x, rsA2.z - rsA.z), 2.3);
    addArrow(rsB.x, rsB.z, arrowDir(rsB2.x - rsB.x, rsB2.z - rsB.z), 2.3);

    // --- 6. EXIT / FINISH (Top road East -> NE Exit Curve -> Inner-East straight South +Z) ---
    buildRoadRibbon([[-3.8, -18], [28, -18]], 5.6, 0.018);
    addKerb(-3.8, -20.8, 28, -20.8, 0.28, 0.17, MAT.kerbYB, "Exit Top N Curb");
    addKerb(-3.8, -15.2, 10.5, -15.2, 0.28, 0.17, MAT.kerbYB, "Exit Top S Curb W");
    addKerb(17.8, -15.2, 28, -15.2, 0.28, 0.17, MAT.kerbYB, "Exit Top S Curb E");
    addCenterDashes(6, -18, 27, -18);
    paintRect(31.8, 0.16, MAT.white, 12.1, 0.031, -20.55);
    addArrow(18, -18, arrowDir(1, 0), 2.5);

    // Smooth NE Exit Curve: (28, -18) -> (38, -8) (RIGHT turn [X]!)
    buildCurvedArc(28, -8, 10, 5.6, -Math.PI / 2, 0, 10);
    addCurveChevron(37.5, -16.5, -Math.PI * 0.25);

    buildRoadRibbon([[38, -8], [38, 36]], 5.6, 0.018);
    paintRect(4.8, 5.4, MAT.yellow, 38, 0.025, 30.5);
    paintRect(4.3, 4.9, MAT.laneAsph, 38, 0.032, 30.5);
    paintRect(5.0, 0.38, MAT.red, 38, 0.04, 33.2);
    addStencil("STOP", 38, 0.04, 29.0, Math.PI, 3.4, 1.5, "#ef4444");
    addGantry(38, 34, 0, 6.2, "6. EXIT / FINISH", "STOP FOR RESULT", "#198042");
    addCheckpointMarker("final_exit", 38, 30.5, 0, 5.0, 3.0, true);
    addJerseyBarrierRow(34.6, -4, 34.6, 32, true);
    addJerseyBarrierRow(41.4, -4, 41.4, 32, true);
    paintRect(0.16, 42, MAT.white, 35.45, 0.031, 13);
    paintRect(0.16, 42, MAT.white, 40.55, 0.031, 13);
    addCenterDashes(38, -6, 38, 26);
    for (let z = -4; z <= 30; z += 4.5) { addRoadStud(35.6, z, false); addRoadStud(40.4, z, false); }
    addManhole(39.6, 8);
    addSpeedBreaker(38, 22, 5.0, 0);
    addCone(35.2, 35.8); addCone(40.8, 35.8);
    addArrow(38, 14, arrowDir(0, 1), 2.6);

    // Decorative Two-Wheeler Serpentine Track ('a' in the official diagram, between Exit x=38 & Entry x=58)
    [22, 11, 0].forEach(cz => {
      const r = new THREE.Mesh(new THREE.RingGeometry(2.3, 3.5, 28), MAT.laneAsph);
      r.rotation.x = -Math.PI / 2; r.position.set(48, 0.015, cz); r.receiveShadow = true; scene.add(r);
      const mid = new THREE.Mesh(new THREE.CylinderGeometry(2.2, 2.2, 0.08, 24), MAT.lawn);
      mid.position.set(48, 0.04, cz); scene.add(mid);
    });
    buildRoadRibbon([[48, 34], [48, 25]], 2.4, 0.015);
    addStencil("2W", 48, 0.032, 30, 0, 2.4, 1.4, "#cbd5e1");

    addRealism();
  }

  function buildFig8Ring(center, crossAngleRad, outerGateRad) {
    const segs = 32;
    for (let i = 0; i < segs; i++) {
      const a0 = (i / segs) * Math.PI * 2, a1 = ((i + 1) / segs) * Math.PI * 2;
      const aMid = (a0 + a1) * 0.5;
      if (Math.abs(Math.atan2(Math.sin(aMid - crossAngleRad), Math.cos(aMid - crossAngleRad))) < 0.64) continue;
      const inGate = outerGateRad > -100 && Math.abs(Math.atan2(Math.sin(aMid - outerGateRad), Math.cos(aMid - outerGateRad))) < 0.56;
      addKerb(center.x + Math.cos(a0) * FIG8.rIn, center.z + Math.sin(a0) * FIG8.rIn,
              center.x + Math.cos(a1) * FIG8.rIn, center.z + Math.sin(a1) * FIG8.rIn, 0.28, 0.17, MAT.kerbYB, "Fig-8 Inner Curb");
      if (!inGate) {
        addKerb(center.x + Math.cos(a0) * FIG8.rOut, center.z + Math.sin(a0) * FIG8.rOut,
                center.x + Math.cos(a1) * FIG8.rOut, center.z + Math.sin(a1) * FIG8.rOut, 0.28, 0.17, MAT.kerbRW, "Fig-8 Outer Curb");
        if (i % 6 === 0) addPole(center.x + Math.cos(a0) * (FIG8.rOut + 0.38), center.z + Math.sin(a0) * (FIG8.rOut + 0.38), "Fig-8 IR Pole");
      }
    }
  }

  function sampleS(t) {
    return {
      x: REV_S.xStart + (REV_S.xEnd - REV_S.xStart) * t + Math.sin(t * Math.PI * 2) * REV_S.amp,
      z: REV_S.zStart + (REV_S.zEnd - REV_S.zStart) * t
    };
  }

  function getGroundInfo(x, z, currentY = 0) {
    // Top North slope runs Westward (-X): bottom East (x=22) -> crest (x=6..1) -> bottom West (x=-15)
    if (Math.abs(z - RAMP.zCenter) <= RAMP.halfW + 0.08 && x >= -15.4 && x <= 22.4) {
      let targetY = 0, slopeX = 0;
      if (x >= 6 && x <= 22) { targetY = ((22 - x) / RAMP.lenUp) * RAMP.height; slopeX = -RAMP.height / RAMP.lenUp; }
      else if (x >= 1 && x < 6) { targetY = RAMP.height; slopeX = 0; }
      else if (x >= -15 && x < 1) { targetY = ((x - (-15)) / RAMP.lenDown) * RAMP.height; slopeX = RAMP.height / RAMP.lenDown; }
      if (Math.abs(targetY - currentY) <= 0.85) return { y: targetY, slopeX, onRamp: true };
    }
    return { y: 0, slopeX: 0, onRamp: false };
  }

  // -------------------- BUILD REAL SCULPTED RHD INDIAN HATCHBACK --------------------
  const carGroup = new THREE.Group(); scene.add(carGroup);

  // Soft contact shadow blob underneath Toyota Fortuner SUV
  const shadowBlob = new THREE.Mesh(
    new THREE.PlaneGeometry(2.85, 5.25),
    new THREE.MeshBasicMaterial({ map: makeShadowBlobTex(), transparent: true, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -5 })
  );
  shadowBlob.rotation.x = -Math.PI / 2;
  shadowBlob.position.y = 0.025;
  carGroup.add(shadowBlob);

  // Real Automotive Clearcoat Metallic Paint (Default: Iconic Fortuner Platinum White Pearl!)
  const carMat = new THREE.MeshPhysicalMaterial({
    color: 0xf1f5f9, metalness: 0.28, roughness: 0.14,
    clearcoat: 1.0, clearcoatRoughness: 0.04, envMapIntensity: 1.45
  });
  const roofBlackMat = new THREE.MeshPhysicalMaterial({
    color: 0x0b0e14, metalness: 0.65, roughness: 0.10,
    clearcoat: 1.0, clearcoatRoughness: 0.03, envMapIntensity: 1.80
  });
  const trimMat     = new THREE.MeshStandardMaterial({ color: 0x181b21, roughness: 0.56, metalness: 0.14 });
  const silverStepMat = new THREE.MeshStandardMaterial({ color: 0xd1d7de, metalness: 0.85, roughness: 0.26, envMapIntensity: 1.25 });
  const chromeMat   = new THREE.MeshStandardMaterial({ color: 0xf5f8fc, metalness: 0.96, roughness: 0.08, envMapIntensity: 1.60 });
  const tireMat     = new THREE.MeshStandardMaterial({ color: 0x121316, roughness: 0.90, metalness: 0.02 });
  const alloyMat    = new THREE.MeshStandardMaterial({ color: 0xe2e8f0, metalness: 0.90, roughness: 0.16, envMapIntensity: 1.40 });
  const discMat     = new THREE.MeshStandardMaterial({ color: 0x8a929e, metalness: 0.88, roughness: 0.34 });
  const caliperMat  = new THREE.MeshPhysicalMaterial({ color: 0xdc2626, metalness: 0.35, roughness: 0.28, clearcoat: 0.9 });
  // Realistic clear laminated automotive glass (low glare so FPP cockpit is crystal clear!)
  const glassMat    = new THREE.MeshPhysicalMaterial({
    color: 0x223648, transparent: true, opacity: 0.14, roughness: 0.18,
    metalness: 0.0, clearcoat: 0.22, clearcoatRoughness: 0.18, envMapIntensity: 0.30, depthWrite: false, side: THREE.DoubleSide
  });
  const seatMat     = new THREE.MeshStandardMaterial({ color: 0x3b2a20, roughness: 0.88 }); // classic Fortuner chamois/tan leather
  const dashMat     = new THREE.MeshStandardMaterial({ color: 0x15181d, roughness: 0.72 });
  const headMat     = new THREE.MeshStandardMaterial({ color: 0xfff8dc, emissive: 0xfff2c8, emissiveIntensity: 0.32 });
  const drlMat      = new THREE.MeshStandardMaterial({ color: 0xf8fafc, emissive: 0xeef6ff, emissiveIntensity: 1.9 });
  const screenMat   = new THREE.MeshStandardMaterial({ color: 0x0f1f36, emissive: 0x1d4ed8, emissiveIntensity: 0.42, roughness: 0.15 });
  const headLightSpot = new THREE.SpotLight(0xfff4d6, 3.6, 50, Math.PI / 5.0, 0.45, 1.15);
  headLightSpot.position.set(0, 0.92, 2.15);
  const hlTarget = new THREE.Object3D(); hlTarget.position.set(0, 0.2, 20);
  carGroup.add(headLightSpot, hlTarget); headLightSpot.target = hlTarget; headLightSpot.visible = false;
  function setHeadlights(on) {
    state.headlights = on;
    headLightSpot.visible = on;
    headMat.emissiveIntensity = on ? 2.8 : 0.32;
    const btn = document.getElementById("btn-lights");
    if (btn) btn.className = "chip-btn " + (on ? "chip-amber" : "chip-dark");
  }
  function setCarColor(hex) {
    state.carColor = hex;
    carMat.color.set(hex);
    const isLight = (new THREE.Color(hex).r + new THREE.Color(hex).g + new THREE.Color(hex).b) > 2.1;
    carMat.metalness = isLight ? 0.26 : 0.72;
    carMat.roughness = isLight ? 0.14 : 0.16;
    document.querySelectorAll("#paint-swatches .swatch").forEach(b => {
      b.classList.toggle("active", b.dataset.col.toLowerCase() === hex.toLowerCase());
    });
  }
  const indLMat  = new THREE.MeshStandardMaterial({ color: 0x9a5b00, emissive: 0x000000, emissiveIntensity: 0, roughness: 0.22 });
  const indRMat  = new THREE.MeshStandardMaterial({ color: 0x9a5b00, emissive: 0x000000, emissiveIntensity: 0, roughness: 0.22 });
  // High-visibility unlit amber LED flash halos so turn signals pop brightly in daylight from ANY camera!
  const indLGlowMat = new THREE.MeshBasicMaterial({ color: 0xffb300, transparent: true, opacity: 0.96, toneMapped: false });
  const indRGlowMat = new THREE.MeshBasicMaterial({ color: 0xffb300, transparent: true, opacity: 0.96, toneMapped: false });
  const indLGlows = [], indRGlows = [];
  function addIndGlow(w, h, d, x, y, z, isLeft, ry = 0) {
    const m = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), isLeft ? indLGlowMat : indRGlowMat);
    m.position.set(x, y, z); m.rotation.y = ry; m.visible = false;
    carGroup.add(m);
    (isLeft ? indLGlows : indRGlows).push(m);
  }
  const brakeMat = new THREE.MeshStandardMaterial({ color: 0xb91c1c, emissive: 0x4a0606, roughness: 0.14, metalness: 0.22 });
  const revMat   = new THREE.MeshStandardMaterial({ color: 0xf1f5f9, emissive: 0x000000 });
  const plateMat = new THREE.MeshStandardMaterial({ map: makePlateTex(), roughness: 0.38 });

  function makeFortunerGarnishTex() {
    const c = document.createElement("canvas"); c.width = 512; c.height = 64;
    const g = c.getContext("2d");
    const gr = g.createLinearGradient(0, 0, 0, 64);
    gr.addColorStop(0, "#f8fafc"); gr.addColorStop(0.45, "#cbd5e1"); gr.addColorStop(0.55, "#e2e8f0"); gr.addColorStop(1, "#94a3b8");
    g.fillStyle = gr; g.fillRect(0, 0, 512, 64);
    g.fillStyle = "#1e293b"; g.font = "bold 36px Arial, sans-serif";
    g.textAlign = "center"; g.textBaseline = "middle";
    g.fillText("F O R T U N E R", 256, 33);
    const t = new THREE.CanvasTexture(c); t.encoding = THREE.sRGBEncoding; t.anisotropy = 8; return t;
  }
  const fortunerGarnishMat = new THREE.MeshStandardMaterial({ map: makeFortunerGarnishTex(), metalness: 0.85, roughness: 0.18 });

  function addToyotaEmblem(x, y, z, ry, scale = 1) {
    const eg = new THREE.Group(); eg.position.set(x, y, z); eg.rotation.y = ry; eg.scale.setScalar(scale);
    const outer = new THREE.Mesh(new THREE.TorusGeometry(0.068, 0.011, 10, 24), chromeMat);
    outer.scale.set(1.38, 0.92, 1.0); eg.add(outer);
    const innerH = new THREE.Mesh(new THREE.TorusGeometry(0.045, 0.008, 8, 20), chromeMat);
    innerH.scale.set(1.42, 0.48, 1.0); innerH.position.y = 0.014; eg.add(innerH);
    const innerV = new THREE.Mesh(new THREE.TorusGeometry(0.052, 0.008, 8, 20), chromeMat);
    innerV.scale.set(0.40, 1.08, 1.0); eg.add(innerV);
    carGroup.add(eg);
  }

  function cPart(w, h, d, mat, x, y, z, rx = 0, ry = 0, rz = 0, cast = true) {
    const m = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), mat);
    m.position.set(x, y, z); m.rotation.set(rx, ry, rz);
    m.castShadow = cast; m.receiveShadow = true;
    carGroup.add(m); return m;
  }

  // =====================================================================
  // TOYOTA FORTUNER FULL-SIZE BODY-ON-FRAME SUV (India Spec, ~4.42x1.74x1.70m)
  // +Z = Forward  |  Axles: z = ±1.28  |  Sides: ±0.87  |  Height: 1.70m
  // =====================================================================
  const hullShape = new THREE.Shape();
  hullShape.moveTo(-2.08, 0.34);                        // rear bumper bottom (high SUV clearance!)
  hullShape.quadraticCurveTo(-2.20, 0.40, -2.20, 0.62); // muscular squared rear bumper
  hullShape.lineTo(-2.17, 1.06);                        // upright lower tailgate
  hullShape.lineTo(-1.90, 1.13);                        // muscular rear quarter haunch
  hullShape.lineTo( 0.78, 1.09);                        // tall commanding beltline
  hullShape.quadraticCurveTo( 1.48, 1.08,  1.88, 1.02); // flat, tall Fortuner hood
  hullShape.quadraticCurveTo( 2.18, 0.96,  2.20, 0.68); // bold squared front fascia
  hullShape.quadraticCurveTo( 2.19, 0.36,  1.96, 0.33); // high-approach front bumper chin
  // Pronounced SUV wheel-arch cutouts (front z=+1.28, rear z=-1.28, r=0.44)
  hullShape.lineTo( 1.72, 0.33);
  hullShape.absarc( 1.28, 0.36, 0.44, -0.06, Math.PI + 0.06, false);
  hullShape.lineTo(-0.84, 0.32);
  hullShape.absarc(-1.28, 0.36, 0.44, -0.06, Math.PI + 0.06, false);
  hullShape.closePath();

  const hullGeo = new THREE.ExtrudeGeometry(hullShape, {
    depth: 1.58, bevelEnabled: true, bevelThickness: 0.065, bevelSize: 0.045, bevelSegments: 4, curveSegments: 20
  });
  hullGeo.translate(0, 0, -0.79);
  const hullMesh = new THREE.Mesh(hullGeo, carMat);
  hullMesh.rotation.y = -Math.PI / 2; // 2D +x -> world +Z forward!
  hullMesh.castShadow = true; hullMesh.receiveShadow = true;
  carGroup.add(hullMesh);

  // Subtle sleek sculpted Fortuner hood contour + crisp twin creases (no boxy slab!)
  cPart(1.16, 0.032, 1.06, carMat, 0, 1.088, 1.40, 0.04, 0, 0, true);
  cPart(0.036, 0.024, 0.98, carMat,  0.54, 1.095, 1.38, 0.04,  0.04, 0, false);
  cPart(0.036, 0.024, 0.98, carMat, -0.54, 1.095, 1.38, 0.04, -0.04, 0, false);

  // Squared upright rear tailgate upper panel & chunky bumper shell
  cPart(1.62, 0.42, 0.14, carMat, 0, 0.56, -2.14, 0, 0, 0, true);
  cPart(1.56, 0.38, 0.12, carMat, 0, 0.96, -2.12, -0.05, 0, 0, true);

  // Iconic long squared-off SUV Fortuner Roof Canopy (body-colored roof + sleek gloss-black sunroof panel!)
  const roofShape = new THREE.Shape();
  roofShape.moveTo(-2.00, 1.62);
  roofShape.quadraticCurveTo(-1.90, 1.70, -1.66, 1.70);
  roofShape.lineTo( 0.42, 1.69);
  roofShape.quadraticCurveTo( 0.62, 1.68,  0.66, 1.61);
  roofShape.lineTo(-1.94, 1.59);
  roofShape.closePath();
  const roofGeo = new THREE.ExtrudeGeometry(roofShape, {
    depth: 1.28, bevelEnabled: true, bevelThickness: 0.05, bevelSize: 0.035, bevelSegments: 4, curveSegments: 16
  });
  roofGeo.translate(0, 0, -0.64);
  const roofMesh = new THREE.Mesh(roofGeo, carMat);
  roofMesh.rotation.y = -Math.PI / 2; roofMesh.castShadow = true; carGroup.add(roofMesh);
  cPart(0.92, 0.022, 0.84, roofBlackMat, 0, 1.74, -0.22, 0, 0, 0, false); // tinted panoramic sunroof glass

  // Raised Satin-Silver Fortuner Roof Rails + Stanchions + Rear Roof Spoiler + Shark-Fin Antenna
  [-0.58, 0.58].forEach(rx => {
    cPart(0.045, 0.042, 2.08, silverStepMat, rx, 1.76, -0.68, 0, 0, 0, false);
    [-1.62, -0.68, 0.24].forEach(rz => cPart(0.05, 0.06, 0.12, trimMat, rx, 1.72, rz, 0, 0, 0, false));
  });
  // Prominent aerodynamic Fortuner rear roof spoiler + high-mount LED stop lamp (HMSL)
  cPart(1.36, 0.068, 0.34, carMat, 0, 1.68, -2.06, 0.08, 0, 0, true);
  cPart(0.04, 0.12, 0.30, roofBlackMat, -0.67, 1.63, -2.03, 0, 0, 0, false);
  cPart(0.04, 0.12, 0.30, roofBlackMat,  0.67, 1.63, -2.03, 0, 0, 0, false);
  cPart(0.46, 0.032, 0.04, brakeMat, 0, 1.70, -2.22, 0, 0, 0, false);

  // Shark-fin antenna
  const finShape = new THREE.Shape();
  finShape.moveTo(-0.10, 0); finShape.quadraticCurveTo(-0.04, 0.095, 0.10, 0.01); finShape.lineTo(0.10, 0); finShape.closePath();
  const finGeo = new THREE.ExtrudeGeometry(finShape, { depth: 0.036, bevelEnabled: true, bevelThickness: 0.01, bevelSize: 0.008, bevelSegments: 2 });
  finGeo.translate(0, 0, -0.018);
  const sharkFin = new THREE.Mesh(finGeo, roofBlackMat);
  sharkFin.rotation.y = -Math.PI / 2; sharkFin.position.set(0, 1.73, -1.52); carGroup.add(sharkFin);

  // Muscular Fortuner wheel-arch fender flares & dark wheel-well liners (zero clipping!)
  const flareGeo = new THREE.TorusGeometry(0.455, 0.040, 10, 26, Math.PI * 1.06);
  [[-0.85, 0.37, 1.28],[0.85, 0.37, 1.28],[-0.85, 0.37, -1.28],[0.85, 0.37, -1.28]].forEach(([x,y,z]) => {
    const fl = new THREE.Mesh(flareGeo, trimMat);
    fl.rotation.y = Math.PI / 2; fl.rotation.z = -0.10;
    fl.position.set(x, y, z); carGroup.add(fl);
  });
  const archGeo = new THREE.CylinderGeometry(0.43, 0.43, 0.34, 20, 1, false, 0, Math.PI * 2);
  [[-0.72, 0.36, 1.28],[0.72, 0.36, 1.28],[-0.72, 0.36, -1.28],[0.72, 0.36, -1.28]].forEach(([x,y,z]) => {
    const well = new THREE.Mesh(archGeo, dashMat); well.rotation.z = Math.PI / 2; well.position.set(x,y,z); carGroup.add(well);
  });

  // SIGNATURE FORTUNER Heavy-Duty Side Running Boards (Silver + Black Grip Step!) + Mudflaps
  [-1, 1].forEach(side => {
    cPart(0.18, 0.06, 1.54, trimMat,       side * 0.87, 0.27, 0, 0, 0, 0, true);
    cPart(0.19, 0.025, 1.48, silverStepMat, side * 0.885, 0.295, 0, 0, 0, 0, false);
    cPart(0.025, 0.045, 1.52, chromeMat,   side * 0.96, 0.275, 0, 0, 0, 0, false);
    cPart(0.22, 0.24, 0.03, trimMat,       side * 0.78, 0.22, -1.72, 0, 0, 0, false); // rear mudflaps
    cPart(0.22, 0.20, 0.03, trimMat,       side * 0.78, 0.24,  0.84, 0, 0, 0, false); // front mudflaps
    // Side door lower chrome body molding
    cPart(0.024, 0.042, 1.58, chromeMat, side * 0.86, 0.56, 0, 0, 0, 0, false);
  });

  // Rear Bumper Dark Lower Valance, Silver Skid Plate / Step Guard, Vertical Reflectors & RIGHT Chrome Exhaust!
  cPart(1.56, 0.16, 0.10, trimMat, 0, 0.39, -2.23, 0, 0, 0, false);
  cPart(1.16, 0.085, 0.055, silverStepMat, 0, 0.35, -2.265, 0, 0, 0, false);
  cPart(1.36, 0.022, 0.10, chromeMat, 0, 0.67, -2.24, 0, 0, 0, false); // rear bumper chrome step guard
  [0.64, -0.64].forEach(rx => cPart(0.065, 0.16, 0.032, brakeMat, rx, 0.49, -2.275, 0, 0, 0, false)); // vertical rear reflectors
  // Authentic Fortuner single RIGHT-side (-X in local car space!) heavy chrome exhaust tip
  const exhTip = new THREE.Mesh(new THREE.CylinderGeometry(0.052, 0.052, 0.22, 16), chromeMat);
  exhTip.rotation.x = Math.PI / 2; exhTip.position.set(-0.54, 0.31, -2.29); carGroup.add(exhTip);
  const exhHole = new THREE.Mesh(new THREE.CylinderGeometry(0.038, 0.038, 0.04, 14), dashMat);
  exhHole.rotation.x = Math.PI / 2; exhHole.position.set(-0.54, 0.31, -2.385); carGroup.add(exhHole);

  // Floating Blacked-Out A, B, C, D Pillars leaning cleanly INWARD (+rz on right +X, -rz on left -X!)
  cPart(0.08, 0.66, 0.095, roofBlackMat,  0.71, 1.38,  0.76, -0.62, 0,  0.16, false);
  cPart(0.08, 0.66, 0.095, roofBlackMat, -0.71, 1.38,  0.76, -0.62, 0, -0.16, false);
  cPart(0.065, 0.58, 0.13, roofBlackMat,  0.73, 1.39, -0.16,  0.00, 0,  0.16, false);
  cPart(0.065, 0.58, 0.13, roofBlackMat, -0.73, 1.39, -0.16,  0.00, 0, -0.16, false);
  cPart(0.075, 0.58, 0.16, roofBlackMat,  0.73, 1.39, -1.08,  0.00, 0,  0.16, false);
  cPart(0.075, 0.58, 0.16, roofBlackMat, -0.73, 1.39, -1.08,  0.00, 0, -0.16, false);
  cPart(0.11, 0.60, 0.24, roofBlackMat,   0.69, 1.39, -1.94,  0.22, 0,  0.16, false);
  cPart(0.11, 0.60, 0.24, roofBlackMat,  -0.69, 1.39, -1.94,  0.22, 0, -0.16, false);

  // Crystal-clear front windshield + Dark tinted upright rear SUV tailgate glass + rear wiper
  const frontWindshield = cPart(1.40, 0.68, 0.03, glassMat, 0, 1.38, 0.77, -0.62, 0, 0, false);
  const rearGlassMat = new THREE.MeshPhysicalMaterial({
    color: 0x0d1622, transparent: true, opacity: 0.76, roughness: 0.08,
    metalness: 0.18, clearcoat: 0.95, envMapIntensity: 0.9, side: THREE.DoubleSide
  });
  cPart(1.38, 0.52, 0.03, roofBlackMat, 0, 1.39, -2.01, 0.20, 0, 0, false);
  cPart(1.26, 0.43, 0.036, rearGlassMat, 0, 1.39, -2.025, 0.20, 0, 0, false);
  cPart(0.38, 0.02, 0.022, trimMat, -0.18, 1.22, -2.08, 0.20, 0, 0.10, false); // rear wiper

  // Full-length SUV side glass + Signature Fortuner chrome window beltline with rear kink!
  cPart(0.024, 0.52, 2.50, glassMat,  0.735, 1.38, -0.62, 0, 0,  0.16, false);
  cPart(0.024, 0.52, 2.50, glassMat, -0.735, 1.38, -0.62, 0, 0, -0.16, false);
  [-1, 1].forEach(side => {
    cPart(0.028, 0.026, 2.18, chromeMat, side * 0.855, 1.12, -0.44, 0, 0, 0, false);
    cPart(0.028, 0.026, 0.58, chromeMat, side * 0.85,  1.17, -1.78, 0.18, 0, 0, false); // iconic upward C-pillar kick!
    // Door seams & chrome-plated Fortuner door handles
    [[0.68],[-0.16],[-1.08]].forEach(([dz]) => cPart(0.012, 0.72, 0.014, dashMat, side * 0.855, 0.74, dz, 0, 0, 0, false));
    [[-0.02],[-0.96]].forEach(([hz]) => {
      cPart(0.042, 0.044, 0.19, chromeMat, side * 0.865, 1.00, hz, 0, 0, 0, false);
    });
  });
  cPart(0.012, 0.16, 0.18, dashMat, 0.855, 0.94, -1.56, 0, 0, 0, false); // fuel filler flap
  // Twin front wipers
  cPart(0.52, 0.018, 0.022, trimMat,  0.28, 1.13, 1.04, 0, 0.08, -0.05, false);
  cPart(0.52, 0.018, 0.022, trimMat, -0.26, 1.13, 1.04, 0, 0.12, -0.05, false);

  // =====================================================================
  // BOLD TOYOTA FORTUNER FRONT FASCIA (Trapezoid Chrome Grille + Bi-Beam LEDs)
  // =====================================================================
  cPart(1.12, 0.30, 0.09, dashMat, 0, 0.78, 2.21, 0, 0, 0, false);        // upper grille recess
  cPart(1.18, 0.036, 0.08, chromeMat, 0, 0.93, 2.23, 0, 0, 0, false);     // heavy top chrome wing
  cPart(1.04, 0.030, 0.08, chromeMat, 0, 0.63, 2.23, 0, 0, 0, false);     // lower chrome chin wing
  cPart(0.045, 0.31, 0.08, chromeMat,  0.57, 0.78, 2.23, 0, 0, -0.18, false); // trapezoid side chrome R
  cPart(0.045, 0.31, 0.08, chromeMat, -0.57, 0.78, 2.23, 0, 0,  0.18, false); // trapezoid side chrome L
  cPart(1.06, 0.026, 0.06, chromeMat, 0, 0.82, 2.235, 0, 0, 0, false);    // grille horizontal chrome slat 1
  cPart(1.02, 0.026, 0.06, chromeMat, 0, 0.73, 2.235, 0, 0, 0, false);    // grille horizontal chrome slat 2
  addToyotaEmblem(0, 0.80, 2.265, 0, 1.15);                                // bold front Toyota oval!
  // Lower bumper air dam + silver front skid plate + vertical LED fog lamp bezels
  cPart(1.14, 0.18, 0.08, dashMat, 0, 0.48, 2.21, 0, 0, 0, false);
  cPart(0.98, 0.085, 0.06, silverStepMat, 0, 0.36, 2.22, 0, 0, 0, false);
  [-1, 1].forEach(side => {
    cPart(0.22, 0.24, 0.09, trimMat, side * 0.68, 0.52, 2.18, 0, side * -0.22, 0, false);
    cPart(0.03, 0.24, 0.04, chromeMat, side * 0.77, 0.52, 2.21, 0, side * -0.22, 0, false);
    const fog = new THREE.Mesh(new THREE.CylinderGeometry(0.044, 0.044, 0.04, 14), drlMat);
    fog.rotation.x = Math.PI / 2; fog.position.set(side * 0.68, 0.48, 2.225); carGroup.add(fog);
    // Sharp Bi-Beam LED headlamps + white line-guide DRL strip (tucked cleanly flush with fender!)
    cPart(0.38, 0.13, 0.14, dashMat, side * 0.65, 0.89, 2.13, 0.04, side * 0.20, 0, false);
    cPart(0.33, 0.088, 0.11, headMat, side * 0.66, 0.90, 2.18, 0.04, side * 0.20, 0, false);
    cPart(0.36, 0.024, 0.09, drlMat, side * 0.66, 0.835, 2.20, 0.03, side * 0.20, 0, false);
    cPart(0.13, 0.075, 0.14, side > 0 ? indLMat : indRMat, side * 0.82, 0.89, 2.09, 0, side * 0.28, 0, false);
    addIndGlow(0.15, 0.088, 0.16, side * 0.83, 0.89, 2.10, side > 0, side * 0.28);
  });
  cPart(0.56, 0.13, 0.02, plateMat, 0, 0.54, 2.275, 0, 0, 0, false);      // front GJ-01 plate

  // =====================================================================
  // SIGNATURE TOYOTA FORTUNER REAR TAILGATE ("FORTUNER" Chrome Bar + LEDs!)
  // NOTE: Hull bevel extends back to z=-2.265 -> all tailgate trim sits cleanly OUTSIDE at -2.27..-2.31!
  // =====================================================================
  // Prominent horizontal chrome tailgate garnish with crisp embossed "FORTUNER" lettering
  cPart(1.36, 0.135, 0.055, chromeMat, 0, 0.96, -2.27, 0, 0, 0, false);
  const garnPlane = new THREE.Mesh(new THREE.PlaneGeometry(1.30, 0.115), fortunerGarnishMat);
  garnPlane.position.set(0, 0.96, -2.302); garnPlane.rotation.y = Math.PI; carGroup.add(garnPlane);
  addToyotaEmblem(0, 1.08, -2.285, Math.PI, 1.02);                         // rear Toyota emblem above bar!

  // Fully visible GJ-01 rear license plate & dark recess cleanly OUTSIDE bumper (-2.28 / -2.305)!
  cPart(0.64, 0.175, 0.045, dashMat, 0, 0.78, -2.265, 0, 0, 0, false);
  cPart(0.58, 0.135, 0.02, plateMat, 0, 0.78, -2.302, 0, Math.PI, 0, false);

  // Sleek wrap-around smoked Fortuner LED tail-lamps (left & right with L-shaped ruby guides!)
  [-1, 1].forEach(side => {
    cPart(0.50, 0.155, 0.070, roofBlackMat, side * 0.62, 1.01, -2.255, 0, 0, 0, false);
    cPart(0.44, 0.040, 0.050, brakeMat,     side * 0.61, 1.045, -2.282, 0, 0, 0, false); // upper ruby LED bar
    cPart(0.26, 0.036, 0.050, brakeMat,     side * 0.70, 0.97,  -2.282, 0, 0, 0, false); // lower ruby LED bar
    cPart(0.055, 0.105, 0.050, brakeMat,    side * 0.82, 1.01,  -2.280, 0, 0, 0, false); // outer L-return
    // Bright wrap-around rear amber turn-signal LED + side return (visible from TPP, side & TOP!)
    cPart(0.18, 0.068, 0.075, side > 0 ? indLMat : indRMat, side * 0.78, 0.96, -2.285, 0, 0, 0, false);
    cPart(0.045, 0.065, 0.22, side > 0 ? indLMat : indRMat, side * 0.875, 0.96, -2.14, 0, 0, 0, false);
    addIndGlow(0.21, 0.086, 0.095, side * 0.79, 0.96, -2.292, side > 0);
    addIndGlow(0.065, 0.085, 0.25, side * 0.885, 0.96, -2.14, side > 0);
    cPart(0.15, 0.040, 0.052, revMat,       side * 0.46, 0.97,  -2.281, 0, 0, 0, false);
    // Chrome trim strip under tail-lamp (classic Fortuner chrome package!)
    cPart(0.46, 0.018, 0.055, chromeMat,    side * 0.62, 0.925, -2.275, 0, 0, 0, false);
  });

  // Mirror stalks + HIGH-VISIBILITY wrap-around amber side-repeater LEDs on ORVM wing mirrors!
  cPart(0.14, 0.048, 0.065, trimMat,  0.88, 1.13, 0.64, 0, 0, 0, false);
  cPart(0.14, 0.048, 0.065, trimMat, -0.88, 1.13, 0.64, 0, 0, 0, false);
  cPart(0.22, 0.042, 0.092, indLMat,  1.05, 1.21, 0.64, 0, -0.22, 0, false);
  cPart(0.22, 0.042, 0.092, indRMat, -1.05, 1.21, 0.64, 0,  0.22, 0, false);
  addIndGlow(0.25, 0.060, 0.115,  1.05, 1.215, 0.64, true,  -0.22);
  addIndGlow(0.25, 0.060, 0.115, -1.05, 1.215, 0.64, false,  0.22);

  // Commanding RHD Fortuner SUV Cockpit (chamois leather seats + wide console + touchscreen)
  cPart(1.50, 0.30, 0.46, dashMat, 0, 1.07, 0.60, 0, 0, 0, false);
  cPart(0.38, 0.15, 0.26, dashMat, -0.39, 1.25, 0.54, 0, 0, 0, false);
  cPart(0.28, 0.16, 0.028, screenMat, 0, 1.20, 0.52, 0, 0, 0, false);
  cPart(0.28, 0.38, 0.80, dashMat, 0, 0.82, 0.20, 0, 0, 0, false);
  [[-0.39], [0.39]].forEach(([sx]) => {
    cPart(0.50, 0.20, 0.52, seatMat, sx, 0.86, -0.18, 0, 0, 0, false);
    cPart(0.46, 0.56, 0.12, seatMat, sx, 1.18, -0.42, 0, 0, 0, false);
    cPart(0.24, 0.18, 0.10, seatMat, sx, 1.52, -0.44, 0, 0, 0, false);
  });

  const swPivot = new THREE.Group();
  swPivot.position.set(-0.39, 1.15, 0.32); swPivot.rotation.x = 0.34;
  swPivot.add(new THREE.Mesh(new THREE.TorusGeometry(0.18, 0.026, 10, 28), trimMat));
  swPivot.add(new THREE.Mesh(new THREE.CylinderGeometry(0.06, 0.06, 0.045, 16).rotateX(Math.PI / 2), trimMat));
  swPivot.add(new THREE.Mesh(new THREE.BoxGeometry(0.34, 0.030, 0.028), alloyMat));
  const spB = new THREE.Mesh(new THREE.BoxGeometry(0.034, 0.17, 0.028), alloyMat); spB.position.y = -0.085; swPivot.add(spB);
  carGroup.add(swPivot);

  const dashCanvas = document.createElement("canvas"); dashCanvas.width = 256; dashCanvas.height = 96;
  const dashCtx = dashCanvas.getContext("2d");
  const dashTex = new THREE.CanvasTexture(dashCanvas);
  const dashScreen = new THREE.Mesh(new THREE.PlaneGeometry(0.32, 0.12), new THREE.MeshBasicMaterial({ map: dashTex, side: THREE.DoubleSide }));
  dashScreen.position.set(-0.39, 1.26, 0.49); dashScreen.rotation.y = Math.PI; dashScreen.rotation.x = -0.18;
  carGroup.add(dashScreen);

  const pClutch = cPart(0.05, 0.14, 0.02, trimMat, -0.28, 0.62, 0.64, 0, 0, 0, false);
  const pBrake  = cPart(0.06, 0.14, 0.02, trimMat, -0.39, 0.62, 0.64, 0, 0, 0, false);
  const pAccel  = cPart(0.05, 0.16, 0.02, alloyMat, -0.50, 0.61, 0.64, 0, 0, 0, false);

  // Chunky 18" Toyota Fortuner All-Terrain Lathe Tires (r=0.36) + 6-Spoke Machined SUV Alloy Rims!
  const tirePts = [
    new THREE.Vector2(0.215, -0.115), new THREE.Vector2(0.280, -0.132),
    new THREE.Vector2(0.335, -0.126), new THREE.Vector2(0.360, -0.100),
    new THREE.Vector2(0.360,  0.100), new THREE.Vector2(0.335,  0.126),
    new THREE.Vector2(0.280,  0.132), new THREE.Vector2(0.215,  0.115)
  ];
  const tireGeo = new THREE.LatheGeometry(tirePts, 32);
  tireGeo.rotateZ(Math.PI / 2);
  const rimBarrelGeo = new THREE.CylinderGeometry(0.220, 0.220, 0.20, 24, 1, true);
  rimBarrelGeo.rotateZ(Math.PI / 2);
  const rimCapGeo = new THREE.CylinderGeometry(0.068, 0.068, 0.07, 16);
  rimCapGeo.rotateZ(Math.PI / 2);
  const spokeGeo = new THREE.BoxGeometry(0.030, 0.20, 0.042);
  const discGeo = new THREE.CylinderGeometry(0.165, 0.165, 0.024, 20);
  discGeo.rotateZ(Math.PI / 2);
  const caliperGeo = new THREE.BoxGeometry(0.055, 0.09, 0.070);

  const wheelPivots = [], wheelSpinners = [];
  [[-0.86, 0.36, 1.28, -1], [0.86, 0.36, 1.28, 1], [-0.86, 0.36, -1.28, -1], [0.86, 0.36, -1.28, 1]].forEach(([wx, wy, wz, side]) => {
    const pv = new THREE.Group(); pv.position.set(wx, wy, wz);
    const sp = new THREE.Group();
    const tire = new THREE.Mesh(tireGeo, tireMat); tire.castShadow = true; tire.receiveShadow = true;
    const barrel = new THREE.Mesh(rimBarrelGeo, alloyMat);
    const hub = new THREE.Mesh(rimCapGeo, trimMat); hub.position.x = side * 0.065;
    sp.add(tire, barrel, hub);
    for (let i = 0; i < 6; i++) {
      const a = (i / 6) * Math.PI * 2;
      const sMesh = new THREE.Mesh(spokeGeo, alloyMat);
      sMesh.position.set(side * 0.088, Math.cos(a) * 0.12, Math.sin(a) * 0.12);
      sMesh.rotation.x = a; // +a aligns spoke radially from center hub to outer rim!
      sp.add(sMesh);
    }
    const disc = new THREE.Mesh(discGeo, discMat); disc.position.x = side * -0.015;
    const cal = new THREE.Mesh(caliperGeo, caliperMat); cal.position.set(side * 0.015, 0.095, -0.11);
    pv.add(sp, disc, cal);
    carGroup.add(pv);
    wheelPivots.push(pv); wheelSpinners.push(sp);
  });

  // Live RenderTarget Mirrors — painted Fortuner SUV wing mirrors!
  function createMirror(x, y, z, w, h, ry, camX, camY, camZ, camRY, camFov, mat) {
    const rt = new THREE.WebGLRenderTarget(384, 192);
    rt.texture.wrapS = THREE.RepeatWrapping;
    rt.texture.repeat.x = -1;
    rt.texture.offset.x = 1;
    const housing = new THREE.Mesh(new THREE.BoxGeometry(w, h, 0.07), mat);
    housing.position.set(x, y, z); housing.rotation.y = ry; housing.castShadow = true;
    const screen = new THREE.Mesh(new THREE.PlaneGeometry(w * 0.88, h * 0.82), new THREE.MeshBasicMaterial({ map: rt.texture, side: THREE.DoubleSide }));
    screen.position.z = -0.036; screen.rotation.y = Math.PI;
    housing.add(screen); carGroup.add(housing);
    const cam = new THREE.PerspectiveCamera(camFov, w / h, 0.25, 130);
    cam.position.set(camX, camY, camZ); cam.rotation.order = "YXZ"; cam.rotation.y = camRY;
    carGroup.add(cam);
    return { rt, cam, housing };
  }
  const mirrors = [
    createMirror( 1.05, 1.16, 0.64, 0.22, 0.135, -0.22,  1.12, 1.18, 0.42, -0.22, 54, carMat),
    createMirror(-1.05, 1.16, 0.64, 0.22, 0.135,  0.22, -1.12, 1.18, 0.42,  0.22, 54, carMat),
    createMirror( 0.00, 1.56, 0.50, 0.27, 0.08,   0.00,  0.00, 1.48, -2.30, 0.00, 60, trimMat)
  ];

  // Pulsing 3D Objective Beacon & Ring (Official 6-Step Ahmedabad RTO GJ-01 Map)
  const STAGE_TARGETS = [
    { x:  14.32, y: 1.56, z: -32.0 }, // 1. Entry -> 2. Slope stop box (heading West)
    { x: -53.8,  y: 0.12, z:  -2.0 }, // 3. Parallel parking bay (West edge, LEFT/inner side!)
    { x: -23.5,  y: 0.12, z:  -2.0 }, // 4. Tilted Figure-8 crossing
    { x:  15.0,  y: 0.12, z:   3.0 }, // 5. Vertical Reverse-S midpoint
    { x:  38.0,  y: 0.12, z:  30.5 }  // 6. Final Exit box
  ];
  const guideMat = new THREE.MeshBasicMaterial({ color: 0x38bdf8, transparent: true, opacity: 0.72 });
  const guideRing = new THREE.Mesh(new THREE.RingGeometry(1.5, 2.05, 32), new THREE.MeshBasicMaterial({ color: 0x38bdf8, side: THREE.DoubleSide, transparent: true, opacity: 0.7 }));
  guideRing.rotation.x = -Math.PI / 2; scene.add(guideRing);
  const guideDiamond = new THREE.Mesh(new THREE.OctahedronGeometry(0.48), guideMat); scene.add(guideDiamond);

  // Lightweight Exhaust & Tire Dust Particle Pool (soft smooth vapor spheres)
  const puffs = [];
  const puffGeo = new THREE.SphereGeometry(0.13, 12, 10);
  for (let i = 0; i < 28; i++) {
    const m = new THREE.Mesh(puffGeo, new THREE.MeshBasicMaterial({ color: 0xe6e4de, transparent: true, opacity: 0, depthWrite: false }));
    m.visible = false; scene.add(m);
    puffs.push({ mesh: m, life: 0, maxLife: 0.55, vx: 0, vy: 0, vz: 0 });
  }
  let puffCursor = 0, puffTimer = 0;
  function spawnPuff(x, y, z, col, scale = 1, vy = 0.65) {
    const p = puffs[puffCursor]; puffCursor = (puffCursor + 1) % puffs.length;
    p.life = p.maxLife = 0.50;
    p.vx = (Math.random() - 0.5) * 0.35; p.vy = vy; p.vz = (Math.random() - 0.5) * 0.35;
    p.mesh.position.set(x, y, z); p.mesh.scale.setScalar(scale * 0.85);
    p.mesh.material.color.setHex(col); p.mesh.material.opacity = 0.20; p.mesh.visible = true;
  }

  // -------------------- STATE --------------------
  const keys = {};
  const state = {
    mode: "MainMenu", paused: false, outcome: "InProgress",
    stageIdx: 0, elapsed: 0, stageElapsed: 0,
    cameraMode: "TPP", camDist: 5.9, orbitYaw: 0, orbitPitch: 0.24,
    txMode: "automatic", lighting: "day", carColor: "#f1f5f9", headlights: false, mirrorsEnabled: true, strictRollback: true, steerSens: 1.0,
    mirrorEveryN: 3, frameCount: 0, mirrorIdx: 0,
    x: -54, y: 0, z: -36, yaw: Math.PI / 2, pitch: 0,
    v: 0, steer: 0, throttle: 0, brake: 0, clutch: 0,
    gear: 1, rpm: 800, hb: true, belt: false, running: true, stalled: false,
    ind: "Off", indArmed: false, blinkTimer: 0, blinkOn: false,
    autoRevTimer: 0, stallTimer: 0, distance: 0, maxSpeed: 0, lastV: 0, accelMs2: 0,
    fig8A: 0, fig8B: 0, fig8ADone: false, fig8BDone: false, prevAngA: null, prevAngB: null,
    slopeStopDone: false, slopeHoldDone: false, slopeHoldT: 0, slopeAnchor: null, slopeMaxRb: 0, slopeRbFired: false, slopeMaxFwd: 0, slopeDone: false,
    parkHoldT: 0, parkDone: false, parkWaitingExit: false, parkExitDone: false, parkInside: false, parkDist: 99,
    revSIdx: 0, revSDone: false, exitHoldT: 0, stage1Done: false,
    violations: [], lastViolationTime: {}, stageStats: [],
    toastTimer: 0, parkBeepTimer: 0, fpsAccum: 0, fpsFrames: 0, fpsVal: 60
  };

  // Pre-allocated temp vectors (zero GC spikes)
  const _eye = new THREE.Vector3();
  const _camTarget = new THREE.Vector3();
  const _lookPt = new THREE.Vector3();
  const _hudCache = {};

  function setText(id, val) {
    if (_hudCache[id] === val) return;
    _hudCache[id] = val;
    document.getElementById(id).textContent = val;
  }

  // Read-only context snapshot for the AI Rules Coach chatbot
  window.__RTO_GET_CONTEXT = () => ({
    mode: state.mode,
    stageIdx: state.stageIdx,
    stageTitle: (STAGES[state.stageIdx] && STAGES[state.stageIdx].title) || "",
    speedKmh: Math.abs(state.v * 3.6),
    gear: state.gear,
    belt: state.belt,
    hb: state.hb,
    running: state.running,
    stalled: state.stalled,
    violations: state.violations,
    totalPts: state.violations.reduce((a, b) => a + b.pts, 0)
  });

  // -------------------- INPUT --------------------
  window.addEventListener("keydown", e => {
    const tag = (document.activeElement && document.activeElement.tagName) || "";
    if (tag === "INPUT" || tag === "TEXTAREA") return;
    AudioSys.init();
    if (["ArrowUp","ArrowDown","ArrowLeft","ArrowRight","Space"].includes(e.code)) e.preventDefault();
    if (!keys[e.code]) onKeyDownOnce(e.code);
    keys[e.code] = true;
  });
  window.addEventListener("keyup", e => { keys[e.code] = false; if (e.code === "KeyF") AudioSys.setHorn(false); });

  let dragging = false, lastMX = 0, lastMY = 0;
  renderer.domElement.addEventListener("mousedown", e => { dragging = true; lastMX = e.clientX; lastMY = e.clientY; AudioSys.init(); });
  window.addEventListener("mouseup", () => { dragging = false; });
  window.addEventListener("mousemove", e => {
    if (!dragging) return;
    state.orbitYaw -= (e.clientX - lastMX) * 0.0055;
    state.orbitPitch = Math.max(0.06, Math.min(0.85, state.orbitPitch + (e.clientY - lastMY) * 0.0045));
    lastMX = e.clientX; lastMY = e.clientY;
    if (state.cameraMode === "FPP") state.orbitYaw = Math.max(-1.35, Math.min(1.35, state.orbitYaw));
  });
  renderer.domElement.addEventListener("contextmenu", e => e.preventDefault());
  renderer.domElement.addEventListener("wheel", e => {
    state.camDist = Math.max(3.6, Math.min(10.5, state.camDist + Math.sign(e.deltaY) * 0.55));
  }, { passive: true });

  function onKeyDownOnce(code) {
    if (code === "Escape" || code === "KeyP") { if (state.mode !== "MainMenu" && state.outcome === "InProgress") togglePause(); return; }
    if (code === "KeyV") { toggleCamera(); return; }
    if (state.mode === "MainMenu" || state.paused || state.outcome !== "InProgress") return;

    if (code === "KeyB") {
      state.belt = !state.belt; AudioSys.seatbelt();
      toast(state.belt ? "Seatbelt fastened!" : "Seatbelt unfastened.", state.belt ? "#16a34a" : "#d97706");
    } else if (code === "Space") {
      state.hb = !state.hb; AudioSys.handbrake();
      toast(state.hb ? "Handbrake engaged." : "Handbrake released — press W to drive!", state.hb ? "#d97706" : "#0284c7");
    } else if (code === "KeyF") {
      AudioSys.setHorn(true);
    } else if (code === "KeyL") {
      setHeadlights(!state.headlights);
      toast(state.headlights ? "Headlights ON" : "Headlights OFF", state.headlights ? "#b45309" : "#475569");
    } else if (code === "KeyM") {
      toggleMute();
    } else if (code === "KeyZ") {
      state.ind = state.ind === "Left" ? "Off" : "Left"; state.indArmed = false; state.blinkTimer = 0; state.blinkOn = state.ind !== "Off";
      if (state.blinkOn) AudioSys.tick(true);
    } else if (code === "KeyX") {
      state.ind = state.ind === "Right" ? "Off" : "Right"; state.indArmed = false; state.blinkTimer = 0; state.blinkOn = state.ind !== "Off";
      if (state.blinkOn) AudioSys.tick(true);
    } else if (code === "KeyH") {
      state.ind = state.ind === "Hazard" ? "Off" : "Hazard"; state.indArmed = false; state.blinkTimer = 0; state.blinkOn = state.ind !== "Off";
    } else if (code === "KeyI") {
      if (!state.running || state.stalled) { state.running = true; state.stalled = false; state.rpm = 850; state.stallTimer = 0; AudioSys.chime(true); toast("Engine started.", "#16a34a"); }
      else { state.running = false; state.rpm = 0; toast("Engine off.", "#64748b"); }
    } else if (code === "KeyE") shiftGear(1);
    else if (code === "KeyQ") shiftGear(-1);
    else if (code === "KeyR") {
      if (Math.abs(state.v * 3.6) < 6 && clutchReady()) { state.gear = state.gear === -1 ? 1 : -1; AudioSys.gear(); }
    }
  }

  function clutchReady() { return state.txMode !== "manual_clutch" || state.clutch > 0.5 || Math.abs(state.v * 3.6) < 1.5; }
  function shiftGear(d) {
    if (!clutchReady()) { toast("Hold Clutch (C / Shift) to shift!", "#d97706"); return; }
    const next = Math.max(-1, Math.min(state.txMode === "automatic" ? 1 : 5, state.gear + d));
    if (next !== state.gear) { state.gear = next; AudioSys.gear(); }
  }

  // -------------------- MODE & TEST CONTROL --------------------
  function startMode(mode) {
    AudioSys.init();
    state.mode = mode; state.paused = false; state.outcome = "InProgress";
    state.elapsed = 0; state.stageElapsed = 0; state.stageIdx = 0;
    state.violations = []; state.lastViolationTime = {};
    state.distance = 0; state.maxSpeed = 0;
    state.stageStats = STAGES.map(s => ({ id: s.id, title: s.title, done: false, failed: false, time: 0, faults: 0 }));
    resetEvaluators();
    respawnAt(STAGES[0].spawn);
    if (mode === "FreeDrive") { state.belt = true; state.hb = false; toast("Free Drive — press W to drive!", "#0284c7"); }
    else { state.belt = false; state.hb = true; toast("Press B (Seatbelt) → Space (Handbrake) → W (Drive)", "#0284c7"); }
    syncPanels();
    renderer.shadowMap.needsUpdate = true;
  }

  function resetEvaluators() {
    state.fig8A = 0; state.fig8B = 0; state.fig8ADone = false; state.fig8BDone = false; state.prevAngA = null; state.prevAngB = null;
    state.slopeStopDone = false; state.slopeHoldDone = false; state.slopeHoldT = 0; state.slopeAnchor = null; state.slopeMaxRb = 0; state.slopeRbFired = false; state.slopeMaxFwd = 0; state.slopeDone = false;
    state.parkHoldT = 0; state.parkDone = false; state.parkWaitingExit = false; state.parkExitDone = false;
    state.revSIdx = 0; state.revSDone = false; state.exitHoldT = 0; state.stage1Done = false;
    checkpoints.forEach(cp => { cp.cleared = false; cp.group.visible = true; });
  }

  function respawnAt(sp) {
    state.x = sp.x; state.z = sp.z; state.yaw = sp.yaw; state.y = getGroundInfo(sp.x, sp.z, 0).y;
    state.pitch = 0; state.v = 0; state.lastV = 0; state.steer = 0;
    state.gear = state.txMode === "automatic" ? 1 : 0;
    state.rpm = 800; state.running = true; state.stalled = false; state.hb = state.mode !== "FreeDrive";
    state.ind = "Off"; state.orbitYaw = 0;
    carGroup.position.set(state.x, state.y, state.z);
    carGroup.rotation.set(0, state.yaw, 0);
  }

  function recordViolation(type, msg, cx = state.x, cz = state.z) {
    if (state.mode === "FreeDrive" || state.mode === "MainMenu" || state.outcome !== "InProgress") return;
    const rule = RULES[type]; if (!rule) return;
    const now = performance.now() / 1000;
    if (state.lastViolationTime[type] && now - state.lastViolationTime[type] < rule.cd) return;
    state.lastViolationTime[type] = now;
    const isPractice = state.mode === "Practice";
    state.violations.push({ type, sev: rule.sev, pts: isPractice ? 0 : rule.pts, x: cx, z: cz, msg: msg || rule.label, tip: rule.tip });
    state.stageStats[state.stageIdx].faults++;
    toast((isPractice ? "[Tip] " : "") + (msg || rule.label), rule.sev === "Disqualification" ? "#dc2626" : rule.sev === "Major" ? "#ea580c" : "#ca8a04");
    AudioSys.chime(false);
    if (!isPractice && state.mode === "RTOTest") {
      const pts = state.violations.reduce((a, b) => a + b.pts, 0);
      const maj = state.violations.filter(v => v.sev === "Major").length;
      const dq = state.violations.filter(v => v.sev === "Disqualification").length;
      if (dq > 0 || maj > 1 || pts > 20) { state.stageStats[state.stageIdx].failed = true; finishTest(true); }
    }
  }

  function completeStage(idx) {
    if (state.stageStats[idx].done) return;
    state.stageStats[idx].done = true; AudioSys.chime(true);
    if (idx < STAGES.length - 1) {
      if (state.stageIdx <= idx) { state.stageIdx = idx + 1; state.stageElapsed = 0; }
      toast(`${STAGES[idx].title} passed! Next: ${STAGES[idx + 1].title}`, "#16a34a");
    } else finishTest(false);
  }

  function finishTest(forcedFail) {
    if (state.outcome !== "InProgress") return;
    const allDone = state.stageStats.every(s => s.done);
    const pts = state.violations.reduce((a, b) => a + b.pts, 0);
    const dq = state.violations.some(v => v.sev === "Disqualification");
    const passed = !forcedFail && allDone && (state.mode !== "RTOTest" || (!dq && pts <= 20));
    state.outcome = passed ? "Passed" : "Failed";
    if (passed && state.mode === "RTOTest") recordBestPass(state.elapsed, pts);
    renderResults(passed, pts); syncPanels();
  }

  function toggleCamera() {
    const order = ["TPP", "FPP", "HOOD", "TOP"];
    const next = order[(order.indexOf(state.cameraMode) + 1) % order.length];
    state.cameraMode = next; state.orbitYaw = 0;
    setText("btn-cam", `CAM: ${next} (V)`);
  }
  function toggleMute() {
    AudioSys.setMuted(!AudioSys.muted);
    setText("btn-mute", AudioSys.muted ? "OFF" : "SFX");
  }
  function saveSettings() {
    try {
      localStorage.setItem("rto_gj01_settings", JSON.stringify({
        txMode: state.txMode, lighting: state.lighting, carColor: state.carColor, vol: AudioSys.volume,
        steerSens: state.steerSens, mirrorsEnabled: state.mirrorsEnabled, strictRollback: state.strictRollback
      }));
    } catch (e) {}
  }
  function loadSettings() {
    try {
      const s = JSON.parse(localStorage.getItem("rto_gj01_settings") || "null");
      if (!s) return;
      if (s.txMode) { state.txMode = s.txMode; document.getElementById("sel-tx").value = s.txMode; }
      if (s.lighting) { document.getElementById("sel-lighting").value = s.lighting; applyLighting(s.lighting); }
      if (s.carColor) setCarColor(s.carColor);
      if (typeof s.vol === "number") { AudioSys.setVolume(s.vol); document.getElementById("rng-vol").value = s.vol; document.getElementById("lbl-vol").textContent = `${Math.round(s.vol * 100)}%`; }
      if (typeof s.steerSens === "number") { state.steerSens = s.steerSens; document.getElementById("rng-steer").value = s.steerSens; document.getElementById("lbl-steer").textContent = `${s.steerSens.toFixed(1)}x`; }
      if (typeof s.mirrorsEnabled === "boolean") { state.mirrorsEnabled = s.mirrorsEnabled; document.getElementById("chk-mirrors").checked = s.mirrorsEnabled; }
      if (typeof s.strictRollback === "boolean") { state.strictRollback = s.strictRollback; document.getElementById("chk-rollback").checked = s.strictRollback; }
    } catch (e) {}
    refreshBestBadge();
  }
  function refreshBestBadge() {
    try {
      const b = JSON.parse(localStorage.getItem("rto_gj01_best") || "null");
      const el = document.getElementById("menu-best-score");
      if (!el) return;
      if (b && b.time > 0) {
        const ts = Math.floor(b.time);
        el.textContent = `BEST PASS: ${String(Math.floor(ts / 60)).padStart(2, "0")}:${String(ts % 60).padStart(2, "0")} (${b.pts} pts)`;
      } else el.textContent = "BEST PASS: --:--";
    } catch (e) {}
  }
  function recordBestPass(timeSec, pts) {
    try {
      const prev = JSON.parse(localStorage.getItem("rto_gj01_best") || "null");
      if (!prev || pts < prev.pts || (pts === prev.pts && timeSec < prev.time)) {
        localStorage.setItem("rto_gj01_best", JSON.stringify({ time: timeSec, pts }));
      }
    } catch (e) {}
    refreshBestBadge();
  }
  function togglePause() { state.paused = !state.paused; document.getElementById("pause-panel").classList.toggle("hidden", !state.paused); }
  const toastEl = document.getElementById("feedback-toast"), toastTxt = document.getElementById("feedback-text");
  function toast(msg, bg = "#1e293b") { toastTxt.textContent = msg; toastEl.style.background = bg; toastEl.classList.remove("hidden"); state.toastTimer = 3.2; }

  // -------------------- SMOOTH PHYSICS & SOLID COLLISIONS --------------------
  const GEAR_RATIOS = { "-1": 3.25, "0": 0, "1": 3.55, "2": 1.91, "3": 1.28, "4": 0.96, "5": 0.77 };
  const WHEELBASE = 2.45, FINAL_DRIVE = 4.10;

  function stepPhysics(dt) {
    const steerT = (keys.KeyD || keys.ArrowRight ? 1 : 0) - (keys.KeyA || keys.ArrowLeft ? 1 : 0);
    const sRate = steerT !== 0 ? 2.5 * state.steerSens : 3.4;
    state.steer += Math.max(-sRate * dt, Math.min(sRate * dt, steerT - state.steer));

    const rawT = (keys.KeyW || keys.ArrowUp) ? 1 : 0;
    const rawB = (keys.KeyS || keys.ArrowDown) ? 1 : 0;
    const rawC = (keys.KeyC || keys.ShiftLeft || keys.ShiftRight) ? 1 : 0;
    state.throttle += (rawT - state.throttle) * Math.min(1, dt * 15);
    state.brake += (rawB - state.brake) * Math.min(1, dt * 15);
    state.clutch += (rawC - state.clutch) * Math.min(1, dt * 14);

    let thr = state.throttle, brk = state.brake;
    const absKmh = Math.abs(state.v * 3.6);

    if (state.txMode === "automatic") {
      if (state.gear === 0 && thr > 0.1 && !state.hb) state.gear = 1;
      else if (state.gear >= 1) {
        if (absKmh < 0.8 && rawB && !rawT && !state.hb) {
          state.autoRevTimer += dt;
          if (state.autoRevTimer > 0.45) { state.gear = -1; state.autoRevTimer = 0; AudioSys.gear(); }
        } else state.autoRevTimer = 0;
        if (absKmh > state.gear * 14 && state.gear < 5) state.gear++;
        if (absKmh < (state.gear - 1) * 11 && state.gear > 1) state.gear--;
      } else if (state.gear === -1) {
        if (rawB && !rawT) { thr = state.brake; brk = 0; }
        else if (rawT && absKmh < 1.0) { state.gear = 1; thr = state.throttle; brk = 0; AudioSys.gear(); }
        else if (rawT) { thr = 0; brk = state.throttle; }
      }
    }

    const gInfo = getGroundInfo(state.x, state.z, state.y);
    const fwdX = Math.sin(state.yaw), fwdZ = Math.cos(state.yaw);
    const slopeSin = (gInfo.slopeX * fwdX) / Math.hypot(1, gInfo.slopeX);
    const gForce = -9.81 * slopeSin;

    let engage = 1 - state.clutch;
    if (state.txMode !== "manual_clutch" && state.gear !== 0) engage = Math.max(0.70, Math.min(1, absKmh / 4.5 + thr));

    const ratio = GEAR_RATIOS[String(state.gear)] || 0;
    const roadRpm = (Math.abs(state.v) / 1.916) * 60 * Math.abs(ratio) * FINAL_DRIVE;
    if (state.running && !state.stalled) {
      const tRpm = state.gear === 0 ? 800 + thr * 5600 : Math.max(800, Math.min(6400, roadRpm * engage + (850 + thr * 3400) * (1 - engage * 0.55)));
      state.rpm += (tRpm - state.rpm) * Math.min(1, dt * 12);
    } else state.rpm = Math.max(0, state.rpm - dt * 1800);

    if (state.txMode === "manual_clutch" && state.running && !state.stalled && state.gear !== 0) {
      if (engage > 0.8 && absKmh < 2.8 && thr < 0.12 && (brk > 0.25 || (slopeSin > 0.08 && !state.hb))) {
        state.stallTimer += dt;
        if (state.stallTimer > 0.55) { state.stalled = true; state.running = false; state.rpm = 0; recordViolation("EngineStall"); }
      } else state.stallTimer = Math.max(0, state.stallTimer - dt);
    }

    // Balanced real 1.2L Indian hatchback physics (smooth 0-60 ~5.5s, climbs 1:5 slope calmly!)
    let driveA = 0;
    if (state.running && !state.stalled && state.gear !== 0 && !state.hb) {
      const smoothThr = Math.pow(Math.max(0, Math.min(1, thr)), 1.35);
      const effThr = (state.txMode !== "manual_clutch" && thr < 0.05 && brk < 0.05 && absKmh < 6.5 && slopeSin < 0.05) ? 0.20 : smoothThr;
      const tNorm = Math.max(0, Math.min(1, (state.rpm - 750) / 5650));
      const engTorque = 118 * (0.80 + 0.25 * Math.sin(tNorm * Math.PI * 0.90));
      const wheelTorque = Math.min(1240, engTorque * Math.abs(ratio) * FINAL_DRIVE * 0.56 * engage * effThr);
      const wheelForce = wheelTorque / 0.305;
      driveA = (wheelForce / 960) * (state.gear < 0 ? -1 : 1);
    }
    const aeroDec = 0.00043 * state.v * Math.abs(state.v); // 0.5*rho*Cd*A / m
    const netA = gForce + driveA - aeroDec;
    const brkDec = Math.pow(brk, 1.4) * 8.6 + (state.hb ? 15.0 : 0) + (thr < 0.05 && state.gear !== 0 && !state.hb ? 0.68 * engage : 0) + 0.147;

    if (Math.abs(state.v) < 0.03 && Math.abs(netA) <= brkDec + 0.15) {
      state.v = 0;
    } else {
      let nv = state.v + netA * dt;
      if (Math.abs(nv) <= brkDec * dt) nv = 0;
      else nv -= Math.sign(nv) * brkDec * dt;
      state.v = Math.max(-5.5, Math.min(13.8, nv));
    }

    const maxSteerDeg = 34 - Math.min(1, absKmh / 44) * 16;
    const steerRad = state.steer * (maxSteerDeg * Math.PI / 180);
    // Tyre grip: lateral acceleration is capped (understeer), yaw builds up with speed-dependent inertia
    const spd = Math.abs(state.v), yawWanted = -(state.v / WHEELBASE) * Math.tan(steerRad);
    const yawMax = spd > 0.5 ? (0.72 * 9.81) / spd : Infinity;
    const yawTarget = Math.max(-yawMax, Math.min(yawMax, yawWanted));
    state.yawRate = (state.yawRate || 0) + (yawTarget - (state.yawRate || 0)) * (1 - Math.exp(-dt / (0.025 + spd * 0.008)));
    if (spd > 0.015) state.yaw += state.yawRate * dt;
    state.sliding = spd > 3 && (Math.abs(yawWanted) > yawMax * 1.05 || (state.brake > 0.8 && spd > 5));
    if (state.sliding) { state.v *= 1 - 0.25 * dt; if (state.frameCount % 2 === 0) layRubber(state.x, state.y, state.z, state.yaw); }

    const oldX = state.x, oldZ = state.z;
    state.x += Math.sin(state.yaw) * state.v * dt;
    state.z += Math.cos(state.yaw) * state.v * dt;

    // Solid perimeter walls
    if (state.x < -71.5) { state.x = -71.5; state.v *= -0.2; }
    if (state.x >  71.5) { state.x =  71.5; state.v *= -0.2; }
    if (state.z < -49.5) { state.z = -49.5; state.v *= -0.2; }
    if (state.z >  49.5) { state.z =  49.5; state.v *= -0.2; }

    // Solid kerb & pole collision pushback (fixes phasing through kerbs!)
    resolveCollisions();

    state.distance += Math.hypot(state.x - oldX, state.z - oldZ);
    const spdKmh = Math.abs(state.v * 3.6);
    if (spdKmh > state.maxSpeed) state.maxSpeed = spdKmh;
    state.accelMs2 = ((state.v - state.lastV) / dt) * 0.25 + state.accelMs2 * 0.75;
    state.lastV = state.v;

    const gNow = getGroundInfo(state.x, state.z, state.y);
    state.y += (gNow.y - state.y) * Math.min(1, dt * 16);
    state.pitch += (-Math.atan(gNow.slopeX * Math.sin(state.yaw)) - state.pitch) * Math.min(1, dt * 14);

    if (state.ind !== "Off") {
      state.blinkTimer += dt;
      if (state.blinkTimer >= 0.42) { state.blinkTimer = 0; state.blinkOn = !state.blinkOn; AudioSys.tick(state.blinkOn); }
      if (state.ind !== "Hazard") {
        if (state.ind === "Left" && state.steer < -0.35) state.indArmed = true;
        if (state.ind === "Right" && state.steer > 0.35) state.indArmed = true;
        if (state.indArmed && Math.abs(state.steer) < 0.08) { state.ind = "Off"; state.indArmed = false; state.blinkOn = false; }
      }
    } else state.blinkOn = false;

    // Sync car visuals + authentic weight-transfer squat/dive & cornering body roll!
    carGroup.position.set(state.x, state.y, state.z);
    // Suspension: damped springs give dive, squat, roll and speed-breaker bounce
    const spring = (key, target, k, c) => {
      const vk = key + "Vel";
      state[vk] = (state[vk] || 0) + ((target - (state[key] || 0)) * k - (state[vk] || 0) * c) * dt;
      state[key] = (state[key] || 0) + state[vk] * dt;
      return state[key];
    };
    const onBump = speedBreakers.some(([bx, bz]) => Math.abs(state.x - bx) < 2.6 && Math.abs(state.z - bz) < 1.4);
    if (onBump && !state.wasOnBump) state.heaveVel = (state.heaveVel || 0) + Math.min(0.7, spdKmh * 0.045);
    state.wasOnBump = onBump;
    const squat = spring("squat", Math.max(-0.05, Math.min(0.06, -state.accelMs2 * 0.009)), 90, 11);
    const roll = spring("roll", Math.max(-0.065, Math.min(0.065, -state.v * state.yawRate * 0.009)), 75, 10);
    carGroup.position.y += spring("heave", 0, 140, 9);
    carGroup.rotation.order = "YXZ"; carGroup.rotation.y = state.yaw; carGroup.rotation.x = state.pitch + squat; carGroup.rotation.z = roll;
    wheelPivots[0].rotation.y = -steerRad; wheelPivots[1].rotation.y = -steerRad;
    const wSpin = (state.v / 0.305) * dt;
    wheelSpinners[0].rotation.x += wSpin; wheelSpinners[1].rotation.x += wSpin;
    wheelSpinners[2].rotation.x += wSpin; wheelSpinners[3].rotation.x += wSpin;
    swPivot.rotation.z = -state.steer * Math.PI * 1.35;
    pClutch.rotation.x = state.clutch * 0.34; pBrake.rotation.x = state.brake * 0.30; pAccel.rotation.x = state.throttle * 0.34;

    const lOn = state.blinkOn && (state.ind === "Left" || state.ind === "Hazard");
    const rOn = state.blinkOn && (state.ind === "Right" || state.ind === "Hazard");
    indLMat.color.setHex(lOn ? 0xffc800 : 0x9a5b00);
    indRMat.color.setHex(rOn ? 0xffc800 : 0x9a5b00);
    indLMat.emissive.setHex(lOn ? 0xff9500 : 0x000000);
    indRMat.emissive.setHex(rOn ? 0xff9500 : 0x000000);
    indLMat.emissiveIntensity = lOn ? 4.5 : 0;
    indRMat.emissiveIntensity = rOn ? 4.5 : 0;
    for (let i = 0; i < indLGlows.length; i++) indLGlows[i].visible = lOn;
    for (let i = 0; i < indRGlows.length; i++) indRGlows[i].visible = rOn;
    brakeMat.emissive.setHex((brk > 0.08 || state.hb) ? 0xf01818 : 0x240202);
    revMat.emissive.setHex(state.gear === -1 ? 0xffffff : 0x000000);

    AudioSys.updateEngine(state.rpm, state.running && !state.stalled, thr, spdKmh, Math.abs(state.steer));
    evaluateStages(dt, spdKmh, gNow.onRamp);
  }

  function getCarCorners() {
    const sin = Math.sin(state.yaw), cos = Math.cos(state.yaw);
    return [[-0.87,2.16],[0.87,2.16],[-0.87,-2.16],[0.87,-2.16],[0,2.22],[0,-2.22]].map(([lx, lz]) => ({
      x: state.x + lx * cos + lz * sin,
      z: state.z - lx * sin + lz * cos
    }));
  }

  function resolveCollisions() {
    const now = performance.now();
    const corners = getCarCorners();

    for (let i = 0; i < curbSegments.length; i++) {
      const seg = curbSegments[i];
      if (state.y < seg.minY || state.y > seg.maxY) continue;
      if (state.x < Math.min(seg.x1, seg.x2) - 2.6 || state.x > Math.max(seg.x1, seg.x2) + 2.6 ||
          state.z < Math.min(seg.z1, seg.z2) - 2.6 || state.z > Math.max(seg.z1, seg.z2) + 2.6) continue;
      const dx = seg.x2 - seg.x1, dz = seg.z2 - seg.z1, l2 = dx * dx + dz * dz;
      for (let c = 0; c < corners.length; c++) {
        const px = corners[c].x, pz = corners[c].z;
        const t = l2 > 0 ? Math.max(0, Math.min(1, ((px - seg.x1) * dx + (pz - seg.z1) * dz) / l2)) : 0;
        const cx = seg.x1 + t * dx, cz = seg.z1 + t * dz;
        const ex = px - cx, ez = pz - cz, dist = Math.hypot(ex, ez);
        const minSep = seg.halfW + 0.04;
        if (dist < minSep && dist > 0.0001) {
          const push = minSep - dist;
          state.x += (ex / dist) * push * 0.85;
          state.z += (ez / dist) * push * 0.85;
          state.v *= 0.55;
          if (now > seg.flashUntil) {
            seg.flashUntil = now + 500;
            AudioSys.thud();
            recordViolation(seg.kind, `Touched ${seg.label}`, cx, cz);
          }
          break;
        }
      }
    }

    for (let i = 0; i < sensorPoles.length; i++) {
      const p = sensorPoles[i];
      if (p.flashUntil > 0 && now > p.flashUntil) { p.flashUntil = 0; p.mesh.material = MAT.pole; }
      if (Math.hypot(state.x - p.x, state.z - p.z) > 2.3) continue;
      for (let c = 0; c < corners.length; c++) {
        const ex = corners[c].x - p.x, ez = corners[c].z - p.z, dist = Math.hypot(ex, ez);
        if (dist < p.r + 0.08 && dist > 0.0001) {
          state.x += (ex / dist) * (p.r + 0.08 - dist) * 0.9;
          state.z += (ez / dist) * (p.r + 0.08 - dist) * 0.9;
          state.v *= 0.35;
          p.mesh.material = MAT.poleHit; p.flashUntil = now + 700;
          AudioSys.thud();
          recordViolation(p.kind, `Hit ${p.label}!`, p.x, p.z);
          break;
        }
      }
    }
  }

  function evaluateStages(dt, spdKmh, onRamp) {
    updateParkingProximity(dt);
    if (state.mode === "MainMenu" || state.mode === "FreeDrive") { updateSensorWidget(false); return; }

    // Hide any pass-through checkpoint beacons immediately when the car hits them
    for (let i = 0; i < checkpoints.length; i++) {
      const cp = checkpoints[i];
      if (cp.cleared || cp.isFinish) continue;
      if (Math.hypot(state.x - cp.x, state.z - cp.z) < cp.r) {
        cp.cleared = true;
        cp.group.visible = false;
        AudioSys.chime(true);
      }
    }

    state.elapsed += dt; state.stageElapsed += dt;
    const st = state.stageStats[state.stageIdx], stage = STAGES[state.stageIdx];
    st.time += dt;
    if (state.mode === "RTOTest" && state.stageElapsed > stage.timeLimit) { st.failed = true; recordViolation("StageTimeout"); return; }
    if (!state.belt && spdKmh > 2.4) recordViolation("SeatbeltNotFastened", "Seatbelt required before moving (press B)!");
    if (spdKmh > stage.maxSpeed + 1.5) recordViolation("ExcessiveSpeed", `Speed too high (${Math.round(spdKmh)}/${stage.maxSpeed} km/h).`);
    if (spdKmh > 9 && state.accelMs2 < -7.2) recordViolation("SuddenBraking");

    // Stage 1/2: Gradient / Slope test (Top North edge z=-32 heading West -X: 22 -> 6 -> 1 -> -15)
    const onSlopeUp = onRamp && state.x >= 6 && state.x <= 22;
    const inBox = onSlopeUp && Math.abs(state.x - (22 - RAMP.lenUp * 0.48)) <= 2.9;
    if (inBox && !state.slopeStopDone && spdKmh <= 1.3) {
      state.slopeStopDone = true; state.slopeAnchor = state.x; toast("Stopped in box — hold 1.5s!", "#ca8a04");
    }
    if (state.slopeStopDone && !state.slopeHoldDone) {
      if (spdKmh <= 1.4) {
        state.slopeHoldT += dt;
        if (state.slopeHoldT >= 1.5) { state.slopeHoldDone = true; state.slopeAnchor = state.x; toast("Hold done! Pull forward West smoothly.", "#16a34a"); }
      } else state.slopeHoldT = 0;
    }
    if (state.slopeAnchor !== null && !state.slopeDone) {
      const fwd = state.slopeAnchor - state.x; // positive going West (-X)
      if (fwd > state.slopeMaxFwd) state.slopeMaxFwd = fwd;
      if (state.slopeMaxFwd < 2.2) {
        const rb = Math.max(0, -fwd); state.slopeMaxRb = Math.max(state.slopeMaxRb, rb);
        if (state.strictRollback && rb > 0.30 && !state.slopeRbFired) { state.slopeRbFired = true; recordViolation("SlopeRollback", `Rollback: ${Math.round(rb * 100)} cm (max 30 cm)!`); }
      }
    }
    if (!state.slopeDone && onRamp && state.x < 6) {
      if (!state.slopeStopDone) recordViolation("SlopeStopMissed");
      state.slopeDone = true; completeStage(0);
    }

    // Stage 3: Parallel Parking (West edge heading South +Z, roomy bay on driver's LEFT / inner East!)
    const corners = getCarCorners();
    if (!state.parkDone) {
      const inside = corners.every(p => Math.abs(p.x - PARKING.cx) <= PARKING.width * 0.58 && Math.abs(p.z - PARKING.cz) <= PARKING.length * 0.55);
      state.parkInside = inside;
      let err = Math.abs(Math.atan2(Math.sin(state.yaw), Math.cos(state.yaw)));
      err = Math.min(err, Math.PI - err) * 180 / Math.PI;
      if (inside && err <= 14 && spdKmh <= 1.2) {
        state.parkHoldT += dt;
        if (state.parkHoldT >= 2.0) { state.parkDone = true; state.parkWaitingExit = true; AudioSys.chime(true); toast("Parked! Signal RIGHT (X) & exit bay.", "#16a34a"); }
      } else state.parkHoldT = Math.max(0, state.parkHoldT - dt * 0.8);
    } else if (state.parkWaitingExit && !state.parkExitDone) {
      if (Math.abs(state.x - PARKING.cx) > PARKING.width * 0.95 || Math.abs(state.z - PARKING.cz) > PARKING.length * 0.95) {
        state.parkExitDone = true; state.parkWaitingExit = false;
        if (state.ind !== "Right" && state.ind !== "Hazard") recordViolation("MissingIndicator", "Signal RIGHT (X) exiting bay.");
        completeStage(1);
      }
    }

    // Stage 3: Figure-8 (either loop first!)
    if (!state.fig8ADone) {
      if (Math.hypot(state.x - FIG8.cA.x, state.z - FIG8.cA.z) < 11.5) {
        const a = Math.atan2(state.z - FIG8.cA.z, state.x - FIG8.cA.x);
        if (state.prevAngA !== null) {
          let d = a - state.prevAngA; while (d > Math.PI) d -= Math.PI * 2; while (d < -Math.PI) d += Math.PI * 2;
          state.fig8A += Math.abs(d);
        }
        state.prevAngA = a;
        if (state.fig8A > 4.6) { state.fig8ADone = true; toast(state.fig8BDone ? "Figure-8 complete!" : "Loop 1 complete! Continue to second loop.", "#0284c7"); }
      }
    }
    if (!state.fig8BDone) {
      if (Math.hypot(state.x - FIG8.cB.x, state.z - FIG8.cB.z) < 11.5) {
        const a = Math.atan2(state.z - FIG8.cB.z, state.x - FIG8.cB.x);
        if (state.prevAngB !== null) {
          let d = a - state.prevAngB; while (d > Math.PI) d -= Math.PI * 2; while (d < -Math.PI) d += Math.PI * 2;
          state.fig8B += Math.abs(d);
        }
        state.prevAngB = a;
        if (state.fig8B > 4.6) { state.fig8BDone = true; toast(state.fig8ADone ? "Figure-8 complete!" : "Loop 1 complete! Continue to second loop.", "#0284c7"); }
      }
    }
    if (state.fig8ADone && state.fig8BDone && !state.stageStats[2].done) completeStage(2);

    // Stage 4: Reverse-S
    if (!state.revSDone) {
      const gates = [0.22, 0.50, 0.78, 0.96];
      const gp = sampleS(gates[state.revSIdx]);
      if (Math.hypot(state.x - gp.x, state.z - gp.z) < 2.9) {
        if (state.gear !== -1 && state.revSIdx < 3) recordViolation("IncorrectGear", "Shift into Reverse (R) for Reverse-S!");
        state.revSIdx++; toast(`Reverse-S gate ${state.revSIdx}/4 cleared`, "#0284c7");
        if (state.revSIdx >= gates.length) { state.revSDone = true; completeStage(3); }
      }
    }

    // Stage 6: Final Exit box (Inner-East x=38, z=30.5)
    if (Math.abs(state.x - 38) <= 2.7 && Math.abs(state.z - 30.5) <= 2.9 && spdKmh <= 1.4) {
      state.exitHoldT += dt;
      if (state.exitHoldT >= 1.2) {
        const finCp = checkpoints.find(c => c.isFinish);
        if (finCp && !finCp.cleared) { finCp.cleared = true; finCp.group.visible = false; }
        completeStage(4);
      }
    } else state.exitHoldT = 0;

    updateSensorWidget(onSlopeUp);
  }

  function updateParkingProximity(dt) {
    const near = Math.abs(state.x - PARKING.cx) < 8 && Math.abs(state.z - PARKING.cz) < 12;
    if (!near) { state.parkDist = 99; return; }
    const fx = state.x + Math.sin(state.yaw) * 1.9, fz = state.z + Math.cos(state.yaw) * 1.9;
    const rx = state.x - Math.sin(state.yaw) * 1.9, rz = state.z - Math.cos(state.yaw) * 1.9;
    let minD = 99;
    for (let i = 0; i < sensorPoles.length; i++) {
      const p = sensorPoles[i]; if (p.label.indexOf("Parking") === -1) continue;
      minD = Math.min(minD, Math.hypot(fx - p.x, fz - p.z), Math.hypot(rx - p.x, rz - p.z));
    }
    state.parkDist = minD;
    if (minD < 1.8) {
      const iv = minD < 0.4 ? 0.12 : minD < 0.8 ? 0.25 : 0.48;
      state.parkBeepTimer += dt;
      if (state.parkBeepTimer >= iv) { state.parkBeepTimer = 0; AudioSys.parkBeep(); }
    }
  }

  function updateSensorWidget(onSlopeUp) {
    const w = document.getElementById("sensor-widget");
    const nearPark = Math.abs(state.x - PARKING.cx) < 8 && Math.abs(state.z - PARKING.cz) < 12;
    if (!nearPark && !onSlopeUp) { w.classList.add("hidden"); return; }
    w.classList.remove("hidden");
    let clearance = 1;
    if (nearPark) {
      setText("sensor-status", state.parkDone ? "PARKED — EXIT RIGHT SIGNAL [X]" : (state.parkInside ? `HOLD IN BAY: ${Math.round(state.parkHoldT / 2 * 100)}%` : "REVERSE INTO PARALLEL BAY"));
      setText("sensor-dist", state.parkDist < 5 ? `SENSOR: ${state.parkDist.toFixed(2)} m` : "SENSOR: CLEAR");
      clearance = Math.min(1, state.parkDist / 2.0);
    } else {
      const cm = Math.round(state.slopeMaxRb * 100);
      setText("sensor-status", !state.slopeStopDone ? "STOP IN YELLOW BOX" : (!state.slopeHoldDone ? `HOLD: ${Math.round(state.slopeHoldT / 1.5 * 100)}%` : "PULL FORWARD SMOOTHLY"));
      setText("sensor-dist", `ROLLBACK: ${cm} / 30 cm`);
      clearance = 1 - Math.min(1, cm / 30);
    }
    document.querySelectorAll(".sbar").forEach((b, i) => {
      b.style.background = clearance <= ((i + 1) / 5) * 0.65 ? "#ef4444" : (clearance < 0.7 ? "#facc15" : "#22c55e");
    });
  }

  // -------------------- RENDERING (THROTTLED, ZERO STUTTER) --------------------
  function draw3DDashboard() {
    dashCtx.fillStyle = "#0d131b"; dashCtx.fillRect(0, 0, 256, 96);
    dashCtx.strokeStyle = "#334155"; dashCtx.lineWidth = 6;
    dashCtx.beginPath(); dashCtx.arc(72, 54, 34, Math.PI * 0.8, Math.PI * 2.2); dashCtx.stroke();
    const sFrac = Math.min(1, Math.abs(state.v * 3.6) / 100);
    dashCtx.strokeStyle = "#38bdf8";
    dashCtx.beginPath(); dashCtx.arc(72, 54, 34, Math.PI * 0.8, Math.PI * (0.8 + 1.4 * sFrac)); dashCtx.stroke();
    dashCtx.fillStyle = "#fff"; dashCtx.font = "bold 20px Arial"; dashCtx.textAlign = "center";
    dashCtx.fillText(String(Math.round(Math.abs(state.v * 3.6))), 72, 58);
    dashCtx.fillStyle = "#94a3b8"; dashCtx.font = "9px Arial"; dashCtx.fillText("KM/H", 72, 74);
    dashCtx.fillStyle = "#38bdf8"; dashCtx.font = "bold 30px Arial";
    dashCtx.fillText(state.gear === -1 ? "R" : (state.gear === 0 ? "N" : String(state.gear)), 142, 54);
    dashCtx.fillStyle = "#cbd5e1"; dashCtx.font = "11px Arial";
    dashCtx.fillText(state.stalled ? "STALL" : String(Math.round(state.rpm)), 204, 52);
    dashCtx.fillStyle = "#64748b"; dashCtx.fillText("RPM", 204, 68);
    dashCtx.fillStyle = !state.belt ? "#ef4444" : "#1e293b"; dashCtx.fillRect(108, 76, 16, 10);
    dashCtx.fillStyle = state.hb ? "#f97316" : "#1e293b"; dashCtx.fillRect(134, 76, 16, 10);
    dashCtx.fillStyle = (state.blinkOn && (state.ind === "Left" || state.ind === "Hazard")) ? "#22c55e" : "#1e293b"; dashCtx.fillRect(28, 10, 18, 10);
    dashCtx.fillStyle = (state.blinkOn && (state.ind === "Right" || state.ind === "Hazard")) ? "#22c55e" : "#1e293b"; dashCtx.fillRect(210, 10, 18, 10);
    dashTex.needsUpdate = true;
  }

  function updateCamera(dt) {
    // Hide windshield & roof slab in FPP so zero glare or low headliner blocks overhead gantries!
    if (frontWindshield) frontWindshield.visible = state.cameraMode !== "FPP";
    if (roofMesh) roofMesh.visible = state.cameraMode !== "FPP";
    if (state.cameraMode === "FPP") {
      carGroup.updateMatrixWorld();
      _eye.set(-0.39, 1.40, 0.24).applyMatrix4(carGroup.matrixWorld);
      mainCam.position.copy(_eye);
      if (mainCam.fov !== 66) { mainCam.fov = 66; mainCam.updateProjectionMatrix(); }
      const ly = state.yaw + state.orbitYaw;
      _lookPt.set(_eye.x + Math.sin(ly) * 14, _eye.y + Math.sin(-state.pitch) * 14 - 0.55, _eye.z + Math.cos(ly) * 14);
      mainCam.lookAt(_lookPt);
    } else if (state.cameraMode === "HOOD") {
      carGroup.updateMatrixWorld();
      _eye.set(0, 1.28, 0.98).applyMatrix4(carGroup.matrixWorld);
      mainCam.position.copy(_eye);
      if (mainCam.fov !== 66) { mainCam.fov = 66; mainCam.updateProjectionMatrix(); }
      _lookPt.set(_eye.x + Math.sin(state.yaw) * 18, _eye.y + Math.sin(-state.pitch) * 18 - 0.9, _eye.z + Math.cos(state.yaw) * 18);
      mainCam.lookAt(_lookPt);
    } else if (state.cameraMode === "TOP") {
      // Rock-steady bird's-eye top-down camera (ZERO gimbal flip or pitch wobble while reversing/parking!)
      const topH = 19.0;
      mainCam.position.set(state.x, state.y + topH, state.z);
      if (mainCam.fov !== 56) { mainCam.fov = 56; mainCam.updateProjectionMatrix(); }
      // Fixed car-up euler rotation straight down (never uses lookAt on a near-vertical vector!)
      mainCam.rotation.order = "YXZ";
      mainCam.rotation.set(-Math.PI / 2, state.yaw + Math.PI, 0);
    } else {
      const yaw = state.yaw + state.orbitYaw + state.steer * 0.08;
      const dist = state.camDist * 1.00;
      const cx = state.x - Math.sin(yaw) * Math.cos(state.orbitPitch) * dist;
      const cz = state.z - Math.cos(yaw) * Math.cos(state.orbitPitch) * dist;
      const gY = getGroundInfo(cx, cz, state.y).y;
      const cy = Math.max(gY + 1.15, state.y + 1.32 + Math.sin(state.orbitPitch) * dist);
      _camTarget.set(cx, cy, cz);
      const alpha = 1 - Math.exp(-9.5 * dt); // crisp frame-rate independent follow
      mainCam.position.lerp(_camTarget, alpha);
      const shake = state.sliding ? 0.025 : Math.max(0, Math.abs(state.v) - 6) * 0.0012;
      mainCam.position.y += (Math.random() - 0.5) * shake;
      const targetFov = 56 + Math.min(12, Math.abs(state.v * 3.6) * 0.26);
      if (Math.abs(mainCam.fov - targetFov) > 0.1) { mainCam.fov += (targetFov - mainCam.fov) * Math.min(1, dt * 6); mainCam.updateProjectionMatrix(); }
      _lookPt.set(state.x + Math.sin(state.yaw) * 1.6, state.y + 1.0, state.z + Math.cos(state.yaw) * 1.6);
      mainCam.lookAt(_lookPt);
    }
  }

  // Round-robin 1 mirror every N frames with shadows disabled => <2% GPU cost!
  function renderMirrorsRoundRobin() {
    if (state.cameraMode !== "FPP" || !state.mirrorsEnabled) return;
    carGroup.updateMatrixWorld();
    const prevShadows = renderer.shadowMap.enabled;
    renderer.shadowMap.enabled = false;
    // Refresh active mirror cleanly every frame for zero lag / blank mirror on FPP switch
    const m = mirrors[state.mirrorIdx];
    m.housing.visible = false;
    renderer.setRenderTarget(m.rt);
    renderer.render(scene, m.cam);
    renderer.setRenderTarget(null);
    m.housing.visible = true;
    renderer.shadowMap.enabled = prevShadows;
    state.mirrorIdx = (state.mirrorIdx + 1) % mirrors.length;
  }

  const mCanvas = document.getElementById("minimap"), mCtx = mCanvas.getContext("2d");
  const wx = x => ((x + 74) / 148) * mCanvas.width;
  const wz = z => ((z + 55) / 107) * mCanvas.height; // Standard top-down: -Z = North/UP, +Z = South/DOWN!
  function drawMinimap() {
    mCtx.fillStyle = "#141d29"; mCtx.fillRect(0, 0, mCanvas.width, mCanvas.height);
    mCtx.strokeStyle = "#475569"; mCtx.lineWidth = 4.5;
    // Outer loop: 1.ENTRY (58,42)->NE->2.SLOPE->NW->3.PARK->SW->South road to Dead End #1
    mCtx.beginPath();
    mCtx.moveTo(wx(58), wz(42)); mCtx.lineTo(wx(58), wz(-22));
    mCtx.arc(wx(48), wz(-22), wx(10) - wx(0), 0, -Math.PI / 2, true);
    mCtx.lineTo(wx(-48), wz(-32));
    mCtx.arc(wx(-48), wz(-22), wx(10) - wx(0), -Math.PI / 2, -Math.PI, true);
    mCtx.lineTo(wx(-58), wz(14));
    mCtx.arc(wx(-48), wz(14), wx(10) - wx(0), Math.PI, Math.PI / 2, true);
    mCtx.lineTo(wx(29.8), wz(24));
    mCtx.stroke();
    // Fig-8 fork link
    mCtx.beginPath(); mCtx.moveTo(wx(-38), wz(24)); mCtx.lineTo(wx(-33.3), wz(11.5)); mCtx.stroke();
    // Exit road: Dead End #2 (-3.8,-18) -> NE curve -> Exit (38,34)
    mCtx.beginPath();
    mCtx.moveTo(wx(-3.8), wz(-18)); mCtx.lineTo(wx(28), wz(-18));
    mCtx.arc(wx(28), wz(-8), wx(10) - wx(0), -Math.PI / 2, 0, false);
    mCtx.lineTo(wx(38), wz(34));
    mCtx.stroke();
    // 1. ENTRY marker
    mCtx.fillStyle = "#38bdf8"; mCtx.fillRect(wx(58) - 4, wz(38) - 4, 8, 8);
    // 2. SLOPE
    mCtx.strokeStyle = "#facc15"; mCtx.lineWidth = 5.5; mCtx.beginPath(); mCtx.moveTo(wx(22), wz(-32)); mCtx.lineTo(wx(-15), wz(-32)); mCtx.stroke();
    // 3. PARALLEL PARK (inner LEFT side of West road)
    mCtx.fillStyle = "#16a34a"; mCtx.fillRect(wx(PARKING.cx) - 4, wz(PARKING.cz) - 7, 8, 14);
    // 4. TILTED FIGURE-8 + shared orange IN/OUT gate
    mCtx.strokeStyle = "#94a3b8"; mCtx.lineWidth = 4;
    const rPx = (FIG8.rMid / 148) * mCanvas.width;
    mCtx.beginPath(); mCtx.arc(wx(FIG8.cA.x), wz(FIG8.cA.z), rPx, 0, Math.PI * 2); mCtx.stroke();
    mCtx.beginPath(); mCtx.arc(wx(FIG8.cB.x), wz(FIG8.cB.z), rPx, 0, Math.PI * 2); mCtx.stroke();
    mCtx.fillStyle = "#f97316"; mCtx.fillRect(wx(-34.6) - 3.5, wz(14.2) - 3.5, 7, 7);
    // 5. DEAD END #1 -> VERTICAL REVERSE-S -> DEAD END #2
    mCtx.strokeStyle = "#fb923c"; mCtx.lineWidth = 4; mCtx.beginPath();
    for (let i = 0; i <= 18; i++) { const p = sampleS(i / 18); if (i === 0) mCtx.moveTo(wx(p.x), wz(p.z)); else mCtx.lineTo(wx(p.x), wz(p.z)); }
    mCtx.stroke();
    // 6. EXIT FINISH BOX
    mCtx.fillStyle = "#ef4444"; mCtx.fillRect(wx(38) - 4.5, wz(30.5) - 4.5, 9, 9);
    // Two-wheeler serpentine icon (a)
    mCtx.strokeStyle = "rgba(148,163,184,0.6)"; mCtx.lineWidth = 1.6;
    [22, 11, 0].forEach(cz => { mCtx.beginPath(); mCtx.arc(wx(48), wz(cz), 3.6, 0, Math.PI * 2); mCtx.stroke(); });
    // Labels matching official 6-step diagram
    mCtx.font = "bold 8.5px 'Segoe UI', Arial, sans-serif"; mCtx.textAlign = "center";
    mCtx.fillStyle = "#38bdf8"; mCtx.fillText("1:ENTRY", wx(58), wz(47));
    mCtx.fillStyle = "#fde047"; mCtx.fillText("2:SLOPE", wx(3), wz(-41));
    mCtx.fillStyle = "#4ade80"; mCtx.fillText("3:PARK", wx(-40), wz(-2));
    mCtx.fillStyle = "#cbd5e1"; mCtx.fillText("4:FIG-8", wx(-23), wz(-19));
    mCtx.fillStyle = "#fdba74"; mCtx.fillText("5:REV-S", wx(20), wz(34));
    mCtx.fillStyle = "#f87171"; mCtx.fillText("6:EXIT", wx(36), wz(43));
    // Pulsing active target dot
    const tgt = STAGE_TARGETS[Math.min(STAGE_TARGETS.length - 1, state.stageIdx)];
    if (tgt && state.outcome === "InProgress") {
      const pr = 4.5 + Math.sin(performance.now() * 0.008) * 1.8;
      mCtx.strokeStyle = "#fde047"; mCtx.lineWidth = 2;
      mCtx.beginPath(); mCtx.arc(wx(tgt.x), wz(tgt.z), pr, 0, Math.PI * 2); mCtx.stroke();
    }
    for (let i = 0; i < state.violations.length; i++) {
      const v = state.violations[i];
      mCtx.fillStyle = v.sev === "Disqualification" ? "#ef4444" : "#facc15";
      mCtx.beginPath(); mCtx.arc(wx(v.x), wz(v.z), 2.8, 0, Math.PI * 2); mCtx.fill();
    }
    mCtx.save(); mCtx.translate(wx(state.x), wz(state.z)); mCtx.rotate(Math.PI - state.yaw);
    mCtx.fillStyle = "#38bdf8"; mCtx.beginPath(); mCtx.moveTo(0, -6); mCtx.lineTo(4, 4); mCtx.lineTo(-4, 4); mCtx.closePath(); mCtx.fill(); mCtx.restore();
  }

  function updateHUD(dt) {
    if (state.toastTimer > 0) { state.toastTimer -= dt; if (state.toastTimer <= 0) toastEl.classList.add("hidden"); }
    if (state.mode === "MainMenu") return;
    const st = STAGES[state.stageIdx];
    setText("hud-mode-badge", state.mode === "RTOTest" ? "RTO TEST MODE" : state.mode === "Practice" ? "PRACTICE MODE" : "FREE DRIVE");
    setText("hud-stage-title", st.title);
    setText("hud-stage-desc", state.mode === "Practice" ? `${st.desc} Tip: ${st.tip}` : st.desc);
    // Always-visible Live Action Coaching Banner
    const ab = document.getElementById("next-action-banner");
    let actMsg = "", actCol = "rgba(12, 92, 168, 0.92)";
    if (state.stalled || !state.running) { actMsg = "ENGINE STALLED — Press [I] to Restart"; actCol = "rgba(185, 28, 28, 0.95)"; }
    else if (!state.belt && state.mode !== "FreeDrive") { actMsg = "STEP 1: Press [B] to Fasten Seatbelt"; actCol = "rgba(194, 100, 12, 0.95)"; }
    else if (state.hb && !(state.slopeStopDone && !state.slopeHoldDone)) { actMsg = "STEP 2: Press [Space] to Release Handbrake → Hold [W]"; actCol = "rgba(2, 102, 184, 0.94)"; }
    else if (state.stageIdx === 0) {
      if (state.slopeStopDone && !state.slopeHoldDone) { actMsg = `HOLD STILL in Yellow Box (${Math.round(state.slopeHoldT / 1.5 * 100)}%)`; actCol = "rgba(161, 120, 8, 0.95)"; }
      else if (state.slopeHoldDone) { actMsg = "HOLD DONE! Press [W] to Climb Over Top"; actCol = "rgba(22, 128, 61, 0.95)"; }
      else actMsg = "1→2: Drive North, Turn LEFT [Z] & STOP in Yellow Box";
    } else if (state.stageIdx === 1) {
      if (state.parkDone) actMsg = "PARKED! Signal RIGHT [X] & Pull Out of Bay";
      else if (state.parkInside) actMsg = `INSIDE BAY — Straighten & Hold (${Math.round(state.parkHoldT / 2 * 100)}%)`;
      else actMsg = "3: PARK — Turn LEFT [Z], Pass LEFT Bay & Reverse [R] In";
    } else if (state.stageIdx === 2) actMsg = "4: FIG-8 — Enter & Exit Same Orange Gate (Both Loops)";
    else if (state.stageIdx === 3) actMsg = state.gear === -1 ? "5: REV-S — Reverse North to Dead End #2" : "5: REV-S — Dead End #1: Shift [R] Reverse!";
    else { actMsg = "6: EXIT — Shift [D], Turn RIGHT & Stop in EXIT Box"; actCol = "rgba(22, 128, 61, 0.95)"; }
    setText("next-action-banner", actMsg);
    if (ab && _hudCache.abCol !== actCol) { _hudCache.abCol = actCol; ab.style.background = actCol; }
    const ts = Math.floor(state.elapsed);
    setText("hud-timer", `${String(Math.floor(ts / 60)).padStart(2, "0")}:${String(ts % 60).padStart(2, "0")}`);
    const pts = state.violations.reduce((a, b) => a + b.pts, 0);
    setText("hud-faults", state.mode === "Practice" ? `Tips: ${state.violations.length}` : `Faults: ${state.violations.length} (${pts} pts)`);
    setText("hud-speed", String(Math.round(Math.abs(state.v * 3.6))));
    setText("hud-gear", state.gear === -1 ? "R" : (state.gear === 0 ? "N" : String(state.gear)));
    setText("hud-rpm", state.stalled ? "STALLED (I)" : `${Math.round(state.rpm)} RPM`);
    setText("hud-fps", `${state.fpsVal} FPS`);
    const gradePct = Math.tan(-state.pitch) * 100;
    setText("hud-grade", `GRADE: ${Math.abs(gradePct) < 0.2 ? "0.0" : gradePct.toFixed(1)}%`);
    const pills = document.querySelectorAll("#stage-pills .spill");
    pills.forEach((p, i) => {
      const s = state.stageStats[i];
      p.className = "spill" + (s && s.done ? " done" : s && s.failed ? " fail" : i === state.stageIdx ? " active" : "");
    });
    const txLbl = state.txMode === "automatic" ? "AUTO" : (state.txMode === "manual_auto" ? "AUTO-CLUTCH" : "MANUAL");
    setText("lamp-tx", txLbl); setText("btn-tx", state.txMode === "automatic" ? "AUTO" : "MANUAL");

    const beltBtn = document.getElementById("btn-belt");
    const bTxt = state.belt ? "BELT ON" : "BELT OFF (B)";
    if (_hudCache.belt !== bTxt) { _hudCache.belt = bTxt; beltBtn.textContent = bTxt; beltBtn.className = "chip-btn " + (state.belt ? "chip-green" : "chip-red"); }
    document.getElementById("lamp-left").className = "ind-arrow" + (state.blinkOn && (state.ind === "Left" || state.ind === "Hazard") ? " active" : "");
    document.getElementById("lamp-right").className = "ind-arrow" + (state.blinkOn && (state.ind === "Right" || state.ind === "Hazard") ? " active" : "");
    document.getElementById("lamp-hb").className = "hb-badge" + (state.hb ? " on" : "");
    document.getElementById("bar-clutch").style.width = `${Math.round(state.clutch * 100)}%`;
    document.getElementById("bar-brake").style.width = `${Math.round(state.brake * 100)}%`;
    document.getElementById("bar-accel").style.width = `${Math.round(state.throttle * 100)}%`;
  }

  function renderResults(passed, totalPts) {
    const grade = !passed ? "FAIL" : totalPts === 0 ? "A+" : totalPts <= 6 ? "A" : totalPts <= 12 ? "B" : "C";
    state.lastResult = { passed, grade, totalPts, dur: state.elapsed, dist: state.distance, maxSpd: state.maxSpeed };
    document.getElementById("res-banner").className = "res-banner " + (passed ? "pass" : "fail");
    document.getElementById("res-title").textContent = passed ? `TEST RESULT: PASS  (${grade})` : "TEST RESULT: FAIL";
    const dur = `${String(Math.floor(state.elapsed / 60)).padStart(2, "0")}:${String(Math.floor(state.elapsed % 60)).padStart(2, "0")}`;
    document.getElementById("res-summary").textContent =
      `Duration: ${dur}  |  Distance: ${Math.round(state.distance)} m  |  Max Speed: ${state.maxSpeed.toFixed(1)} km/h  |  Violations: ${state.violations.length} (${totalPts} pts)`;
    let html = "<b>STAGES</b><br/>";
    state.stageStats.forEach(s => {
      html += `&bull; ${s.title}: <span class="${s.done ? "tag-pass" : s.failed ? "tag-fail" : "tag-warn"}">${s.done ? "PASS" : s.failed ? "FAIL" : "INCOMPLETE"}</span> (${Math.round(s.time)}s, ${s.faults} faults)<br/>`;
    });
    if (state.violations.length) {
      html += "<br/><b>RECORDED VIOLATIONS</b><br/>";
      state.violations.slice(0, 18).forEach(v => {
        html += `<span class="${v.sev === "Disqualification" ? "tag-fail" : v.sev === "Major" ? "tag-maj" : "tag-warn"}">[${v.sev.toUpperCase()}]</span> ${v.msg}<br/>`;
      });
    } else html += `<br/><span class="tag-pass">Zero rule violations!</span>`;
    document.getElementById("res-details").innerHTML = html;
    const seen = new Set(), tips = [];
    state.violations.forEach(v => { if (!seen.has(v.type)) { seen.add(v.type); tips.push(`&bull; ${v.tip}`); } });
    document.getElementById("res-tips").innerHTML = tips.length ? tips.join("<br/><br/>") : "&bull; Clean, controlled driving across all stages!";
  }

  function syncPanels() {
    document.getElementById("main-menu").classList.toggle("hidden", state.mode !== "MainMenu");
    document.getElementById("hud").classList.toggle("hidden", state.mode === "MainMenu" || state.outcome !== "InProgress");
    document.getElementById("pause-panel").classList.toggle("hidden", !state.paused);
    document.getElementById("results-panel").classList.toggle("hidden", state.outcome === "InProgress");
    document.getElementById("practice-bar").classList.toggle("hidden", state.mode !== "Practice" && state.mode !== "FreeDrive");
  }

  // -------------------- UI WIRING --------------------
  document.getElementById("btn-start-test").onclick = () => startMode("RTOTest");
  document.getElementById("btn-start-practice").onclick = () => startMode("Practice");
  document.getElementById("btn-start-free").onclick = () => startMode("FreeDrive");
  document.getElementById("btn-cam").onclick = toggleCamera;
  document.getElementById("btn-belt").onclick = () => onKeyDownOnce("KeyB");
  document.getElementById("btn-tx").onclick = () => {
    state.txMode = state.txMode === "automatic" ? "manual_auto" : "automatic";
    document.getElementById("sel-tx").value = state.txMode;
    if (state.txMode === "automatic" && state.gear === 0) state.gear = 1;
    state.stalled = false; state.running = true;
    toast(`Transmission: ${state.txMode === "automatic" ? "Automatic (D/R)" : "Manual Auto-Clutch (Q/E/R)"}`, "#0284c7");
  };
  document.getElementById("btn-pause").onclick = togglePause;
  document.getElementById("btn-resume").onclick = togglePause;
  document.getElementById("btn-restart").onclick = () => startMode(state.mode === "MainMenu" ? "RTOTest" : state.mode);
  document.getElementById("btn-res-retry").onclick = () => startMode(state.mode === "MainMenu" ? "RTOTest" : state.mode);
  document.getElementById("btn-to-menu").onclick = () => { state.mode = "MainMenu"; state.paused = false; state.outcome = "InProgress"; syncPanels(); };
  document.getElementById("btn-res-menu").onclick = () => { state.mode = "MainMenu"; state.paused = false; state.outcome = "InProgress"; syncPanels(); };
  document.getElementById("btn-retry-stage").onclick = () => { respawnAt(STAGES[state.stageIdx].spawn); state.stageElapsed = 0; };
  for (let i = 0; i < 5; i++) {
    document.getElementById(`btn-jump-${i}`).onclick = () => {
      state.stageIdx = i; state.stageElapsed = 0; respawnAt(STAGES[i].spawn);
      toast(`Jumped to ${STAGES[i].title}`, "#0284c7");
    };
  }
  document.getElementById("btn-open-settings").onclick = () => document.getElementById("settings-panel").classList.remove("hidden");
  document.getElementById("btn-pause-settings").onclick = () => document.getElementById("settings-panel").classList.remove("hidden");
  document.getElementById("btn-close-settings").onclick = () => document.getElementById("settings-panel").classList.add("hidden");
  document.getElementById("btn-lights").onclick = () => setHeadlights(!state.headlights);
  document.getElementById("btn-mute").onclick = toggleMute;
  document.getElementById("btn-res-cert").onclick = downloadCertificate;
  document.getElementById("sel-tx").onchange = e => {
    state.txMode = e.target.value;
    if (state.txMode === "automatic" && state.gear === 0) state.gear = 1;
    state.stalled = false; state.running = true; saveSettings();
  };
  document.getElementById("sel-quality").onchange = e => applyQuality(e.target.value);
  document.getElementById("sel-lighting").onchange = e => { applyLighting(e.target.value); saveSettings(); };
  document.getElementById("rng-vol").oninput = e => { const v = parseFloat(e.target.value); AudioSys.setVolume(v); document.getElementById("lbl-vol").textContent = `${Math.round(v * 100)}%`; saveSettings(); };
  document.getElementById("rng-steer").oninput = e => { state.steerSens = parseFloat(e.target.value); document.getElementById("lbl-steer").textContent = `${state.steerSens.toFixed(1)}x`; saveSettings(); };
  document.getElementById("chk-mirrors").onchange = e => { state.mirrorsEnabled = e.target.checked; saveSettings(); };
  document.getElementById("chk-rollback").onchange = e => { state.strictRollback = e.target.checked; saveSettings(); };
  document.querySelectorAll("#paint-swatches .swatch").forEach(btn => {
    btn.onclick = () => { setCarColor(btn.dataset.col); saveSettings(); };
  });

  function downloadCertificate() {
    const r = state.lastResult || { passed: false, grade: "FAIL", totalPts: 0, dur: 0, dist: 0, maxSpd: 0 };
    const cv = document.createElement("canvas"); cv.width = 900; cv.height = 540;
    const ctx = cv.getContext("2d");
    ctx.fillStyle = "#f8fafc"; ctx.fillRect(0, 0, 900, 540);
    ctx.strokeStyle = "#143d84"; ctx.lineWidth = 14; ctx.strokeRect(18, 18, 864, 504);
    ctx.strokeStyle = "#f59e0b"; ctx.lineWidth = 3; ctx.strokeRect(32, 32, 836, 476);
    ctx.fillStyle = "#143d84"; ctx.fillRect(32, 32, 836, 98);
    ctx.fillStyle = "#fff"; ctx.textAlign = "center";
    ctx.font = "bold 30px 'Segoe UI', Arial, sans-serif";
    ctx.fillText("AHMEDABAD RTO (GJ-01) — ADTT RESULT REPORT", 450, 74);
    ctx.font = "16px 'Segoe UI', Arial, sans-serif";
    ctx.fillStyle = "#dbeafe";
    ctx.fillText("Subhash Bridge / Vastral Automated Driving Test Track Simulator", 450, 108);
    ctx.fillStyle = r.passed ? "#15803d" : "#b91c1c";
    ctx.font = "bold 46px 'Segoe UI', Arial, sans-serif";
    ctx.fillText(r.passed ? `RESULT: PASS  (GRADE ${r.grade})` : "RESULT: FAIL", 450, 198);
    ctx.fillStyle = "#1e293b"; ctx.font = "bold 20px 'Segoe UI', Arial, sans-serif";
    const m = Math.floor(r.dur / 60), s = Math.floor(r.dur % 60);
    ctx.fillText(`Duration: ${String(m).padStart(2, "0")}:${String(s).padStart(2, "0")}   |   Distance: ${Math.round(r.dist)} m   |   Penalty Points: ${r.totalPts}`, 450, 250);
    ctx.textAlign = "left"; ctx.font = "bold 17px 'Segoe UI', Arial, sans-serif";
    state.stageStats.forEach((st, i) => {
      ctx.fillStyle = "#0f172a"; ctx.fillText(st.title, 90, 305 + i * 28);
      ctx.fillStyle = st.done ? "#15803d" : st.failed ? "#b91c1c" : "#b45309";
      ctx.fillText(st.done ? "PASS" : st.failed ? "FAIL" : "INCOMPLETE", 640, 305 + i * 28);
    });
    ctx.textAlign = "center"; ctx.fillStyle = "#64748b"; ctx.font = "14px Arial";
    ctx.fillText(`Generated: ${new Date().toLocaleString()}  •  Vehicle: GJ 01 RT 2026 (LMV RHD)`, 450, 492);
    const a = document.createElement("a"); a.download = "Ahmedabad_RTO_GJ01_Result.png"; a.href = cv.toDataURL("image/png"); a.click();
  }

  // Show touch controls automatically on touch devices
  if ("ontouchstart" in window || navigator.maxTouchPoints > 0) {
    document.getElementById("touch-controls").classList.remove("hidden");
  }
  const bindTouch = (id, key) => {
    const el = document.getElementById(id); if (!el) return;
    el.addEventListener("pointerdown", e => { e.preventDefault(); AudioSys.init(); keys[key] = true; });
    el.addEventListener("pointerup", () => { keys[key] = false; });
    el.addEventListener("pointerleave", () => { keys[key] = false; });
  };
  bindTouch("tc-left", "KeyA"); bindTouch("tc-right", "KeyD");
  bindTouch("tc-gas", "KeyW"); bindTouch("tc-brake", "KeyS");

  window.addEventListener("resize", () => {
    renderer.setSize(window.innerWidth, window.innerHeight);
    mainCam.aspect = window.innerWidth / window.innerHeight;
    mainCam.updateProjectionMatrix();
  });

  // -------------------- BOOT & MAIN LOOP --------------------
  buildWorld();
  // Ensure procedural color CanvasTextures use sRGB encoding so ACES tone mapping stays crisp (no white washout)
  scene.traverse(obj => {
    if (!obj.isMesh || !obj.material) return;
    const mats = Array.isArray(obj.material) ? obj.material : [obj.material];
    mats.forEach(m => {
      if (m && m.map && m.map.image && m.map.image.tagName === "CANVAS" && m.map.encoding !== THREE.sRGBEncoding) {
        m.map.encoding = THREE.sRGBEncoding;
        m.map.needsUpdate = true;
      }
    });
  });
  loadSettings();
  respawnAt(STAGES[0].spawn);
  draw3DDashboard();
  drawMinimap();
  renderer.shadowMap.needsUpdate = true; // Bake clean static shadow map!

  let lastT = performance.now();
  function animate(now) {
    requestAnimationFrame(animate);
    const dt = Math.min(0.04, Math.max(0.001, (now - lastT) / 1000));
    lastT = now;
    const tSec = now * 0.001;
    state.frameCount++;
    state.fpsAccum += dt; state.fpsFrames++;
    if (state.fpsAccum >= 0.5) { state.fpsVal = Math.round(state.fpsFrames / state.fpsAccum); state.fpsAccum = 0; state.fpsFrames = 0; }

    // Living world motion (CCTV panning + fluttering Tricolor flag)
    for (let i = 0; i < cctvHeads.length; i++) cctvHeads[i].rotation.y = Math.sin(tSec * 0.45 + i * 1.4) * 0.42;
    for (let i = 0; i < flagStrips.length; i++) flagStrips[i].mesh.position.z = Math.sin(tSec * 3.8 + flagStrips[i].phase) * 0.08;

    // Objective beacon animation
    const showGuide = state.mode !== "MainMenu" && state.outcome === "InProgress";
    guideRing.visible = showGuide; guideDiamond.visible = showGuide;
    if (showGuide) {
      const tgt = STAGE_TARGETS[Math.min(STAGE_TARGETS.length - 1, state.stageIdx)];
      const pulse = 1 + Math.sin(tSec * 3.5) * 0.14;
      guideRing.position.set(tgt.x, tgt.y, tgt.z); guideRing.scale.setScalar(pulse);
      guideDiamond.position.set(tgt.x, tgt.y + 3.0 + Math.sin(tSec * 2.8) * 0.35, tgt.z);
      guideDiamond.rotation.y = tSec * 1.8;
    }

    // Update particle puffs
    for (let i = 0; i < puffs.length; i++) {
      const p = puffs[i]; if (p.life <= 0) continue;
      p.life -= dt;
      if (p.life <= 0) { p.mesh.visible = false; continue; }
      p.mesh.position.x += p.vx * dt; p.mesh.position.y += p.vy * dt; p.mesh.position.z += p.vz * dt;
      p.mesh.scale.multiplyScalar(1 + dt * 1.8);
      p.mesh.material.opacity = (p.life / p.maxLife) * 0.34;
    }

    if (state.mode === "MainMenu") {
      // Hero 360° showroom orbit around the Toyota Fortuner SUV!
      const a = now * 0.00028;
      mainCam.position.set(state.x + Math.sin(a) * 7.0, state.y + 2.45, state.z + Math.cos(a) * 7.0);
      mainCam.lookAt(state.x, state.y + 0.95, state.z);
    } else {
      if (!state.paused && state.outcome === "InProgress") {
        stepPhysics(dt);
        puffTimer += dt;
        const spdKmh = Math.abs(state.v * 3.6);
        if (state.running && !state.stalled && puffTimer > (state.throttle > 0.3 ? 0.09 : 0.24)) {
          puffTimer = 0;
          const ex = state.x - Math.sin(state.yaw) * 2.38 - Math.cos(state.yaw) * 0.54;
          const ez = state.z - Math.cos(state.yaw) * 2.38 + Math.sin(state.yaw) * 0.54;
          spawnPuff(ex, state.y + 0.31, ez, 0xdce0e6, 0.72, 0.55);
          if (spdKmh > 10 && (state.brake > 0.6 || Math.abs(state.steer) > 0.85)) {
            spawnPuff(state.x - Math.sin(state.yaw) * 1.2, state.y + 0.1, state.z - Math.cos(state.yaw) * 1.2, 0xc2b299, 1.15, 0.45);
          }
        }
      }
      updateCamera(dt);
      if (state.frameCount % 4 === 0 && state.cameraMode === "FPP") draw3DDashboard();
      if (state.frameCount % 3 === 0) drawMinimap();
      updateHUD(dt);
      renderMirrorsRoundRobin();
      // Periodically refresh car shadow every 3 frames in Balanced/High mode
      if (renderer.shadowMap.enabled && state.frameCount % 3 === 0) renderer.shadowMap.needsUpdate = true;
    }

    renderer.render(scene, mainCam);
  }
  requestAnimationFrame(animate);
})();
