/* =====================================================================
 * Ahmedabad RTO (GJ-01) AI Rules Assistant Chatbot
 * Works 100% offline with smart rule + live-context Q&A, and optionally
 * upgrades to live Gemini AI when the user enters their own API key.
 * ===================================================================== */
(function () {
  "use strict";

  const API_STORAGE_KEY = "rto_gj01_gemini_api_key";

  function el(id) { return document.getElementById(id); }

  function escapeHtml(str) {
    return String(str)
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;");
  }

  function formatRich(str) {
    return escapeHtml(str)
      .replace(/\*\*(.+?)\*\*/g, "<b>$1</b>")
      .replace(/\n/g, "<br/>");
  }

  function getApiKey() {
    try { return (localStorage.getItem(API_STORAGE_KEY) || "").trim(); }
    catch (e) { return ""; }
  }

  function setApiKey(k) {
    try { localStorage.setItem(API_STORAGE_KEY, (k || "").trim()); }
    catch (e) {}
  }

  function getLiveContext() {
    if (typeof window.__RTO_GET_CONTEXT === "function") return window.__RTO_GET_CONTEXT();
    return null;
  }

  function generateOfflineReply(raw) {
    const q = (raw || "").toLowerCase();
    const has = (...words) => words.some(w => q.includes(w));
    const ctx = getLiveContext();

    if (has("hi", "hello", "hey", "namaste", "good morning", "good evening") && q.length < 22) {
      return "Namaste! Ask me about any stage (**Slope**, **Parallel Park**, **Figure-8**, **Reverse-S**, **Exit**), **speed limit**, **controls**, or **why you got a fault**!";
    }

    if (has("what now", "now", "next step", "current", "where am i", "stuck", "what to do", "help me")) {
      if (ctx) {
        if (!ctx.running || ctx.stalled) return "Right now your engine is OFF/stalled. Press **[I]** to start it!";
        if (!ctx.belt && ctx.mode !== "FreeDrive") return "Press **[B]** to fasten your seatbelt first — moving without it is a Major fault!";
        if (ctx.hb) return "Press **[Space]** to release the handbrake, then gently press **[W]** to move.";
        const idx = ctx.stageIdx;
        if (idx === 0) return "**1. ENTRY → 2. SLOPE**: Go straight North from ENTRY, turn **LEFT [Z]** onto the top ramp heading West. Stop inside the **yellow box** for **1.5s**, then climb over!";
        if (idx === 1) return "**3. Parallel Parking**: Turn **LEFT [Z]** onto the West road. The roomy bay is on your **LEFT** (inner side)! Signal **[Z]**, pass it, reverse **[R]** inside for **2s**, then signal **RIGHT [X]** to exit!";
        if (idx === 2) return "**4. Figure-8**: Enter through the shared **orange IN/OUT gate**, drive **both loops**, and exit through the **exact same gate**!";
        if (idx === 3) return ctx.gear === -1
          ? "You are in **[R]** — great! Reverse slowly **North** along the S-curve to Dead End #2."
          : "**5. Dead End #1 → Reverse-S**: Drive East to Dead End #1, shift into **Reverse [R]** (forward fails!), and reverse North up the S-curve to Dead End #2.";
        return "**6. EXIT**: Shift to **Drive [D]**, drive East past Dead End #2, turn **RIGHT [X]** down the Exit lane, and stop inside the **EXIT** box!";
      }
      return "Start the test and ask me again — I'll guide you step by step based on your live stage!";
    }

    if (has("fail", "fault", "violation", "mistake", "wrong", "penalty", "deduct", "why")) {
      if (ctx && ctx.violations && ctx.violations.length > 0) {
        const last = ctx.violations[ctx.violations.length - 1];
        return `Your latest fault was: **"${last.msg}"** (${last.sev}, ${last.pts} pts).\n` +
               `Total so far: **${ctx.violations.length} faults (${ctx.totalPts} pts)**.\n` +
               `Tip: ${last.tip}`;
      }
      return "You have **zero faults** so far! Fasten seatbelt **[B]**, keep speed **≤ 30 km/h**, signal **[X]/[Z]** at parking, and use **[R]** in Reverse-S.";
    }

    if (has("slope", "gradient", "hill", "ramp", "rollback", "roll back", "climb")) {
      return "**Step 2 — Slope / Gradient Test Rules:**\n" +
             "• Drive North from **1. ENTRY**, turn **LEFT [Z]** onto the top ramp heading **West**.\n" +
             "• Stop completely inside the **yellow stop box** and hold for **1.5 seconds**.\n" +
             "• Do NOT roll back more than **30 cm** (~15 inches at real Gujarat RTO).\n" +
             "• Max speed: **30 km/h**. Tip: Hold **[Space]** handbrake, add gentle **[W]**, then release **[Space]** to climb cleanly!";
    }

    if (has("parallel", "park", "bay", "slot")) {
      return "**Step 3 — Parallel Parking Rules (Bay on your LEFT):**\n" +
             "• Turn **LEFT [Z]** onto the West road — the large `8.4 m × 3.35 m` bay is on your **LEFT** (inner side).\n" +
             "• Turn on **LEFT indicator [Z]**, pass the bay, then reverse **[R]** cleanly inside without touching the curb or IR poles.\n" +
             "• Hold still for **2 seconds**, then signal **RIGHT [X]** before exiting! (Max speed: **30 km/h**)";
    }

    if (has("fig", "figure", "eight", "8", "loop", "infinity", "gate")) {
      return "**Step 4 — Tilted Figure-8 Rules:**\n" +
             "• Turn **LEFT [Z]** onto the South road and enter via the single **orange IN/OUT gate**.\n" +
             "• Drive smoothly around **both loops** (like an infinity sign `∞`).\n" +
             "• Exit through the **exact same orange IN/OUT gate**, then continue East to Dead End #1!";
    }

    if (has("reverse", "rev-s", "rev s", "s curve", "s-curve", "dead end", "s track", "ulta", "back")) {
      return "**Step 5 — Dead End #1 & Reverse-S Rules:**\n" +
             "• Drive **East** to **Dead End #1** (yellow box + red/white barricade).\n" +
             "• Shift into **Reverse [R]**! (Driving forward fails Reverse-S.)\n" +
             "• Reverse smoothly **North** up the S-curve to **Dead End #2** watching both mirrors!";
    }

    if (has("exit", "finish", "end", "stop box", "complete")) {
      return "**Step 6 — Final Exit & Finish Rules:**\n" +
             "• From Dead End #2, shift to **Drive [D]** and go **East**.\n" +
             "• Turn **RIGHT [X]** onto the Exit lane heading South (max **30 km/h**).\n" +
             "• Stop completely inside the **EXIT / FINISH** yellow stop box to get your Pass/Fail result!";
    }

    if (has("speed", "fast", "limit", "km", "slow", "30")) {
      return "**Speed Limit Rule:**\n" +
             "• Maximum allowed speed across the **entire track is 30 km/h**.\n" +
             "• For tight turns (Figure-8, Parallel Park, Reverse-S), **8–15 km/h** gives smooth control!";
    }

    if (has("pass", "score", "point", "rule", "criteria", "mark", "result", "time")) {
      return "**How to PASS:**\n" +
             "• Complete **all 5 stages** within each stage time limit.\n" +
             "• Fasten seatbelt **[B]**, obey stage speed limits, signal **[Z]/[X]** at parking, avoid kerbs/poles, and use **[R]** in Reverse-S!";
    }

    if (has("map", "order", "route", "track", "sequence", "layout", "start", "diagram", "direction")) {
      return "**Official Ahmedabad RTO (GJ-01) 6-Step Sequence:**\n" +
             "1. **ENTRY** (Bottom-Right, head North)\n" +
             "2. **SLOPE** (Turn LEFT `[Z]`, top edge heading West)\n" +
             "3. **PARALLEL PARK** (Turn LEFT `[Z]`, West edge, bay on LEFT)\n" +
             "4. **FIGURE-8** (Turn LEFT `[Z]`, tilted center, ONE shared orange IN/OUT gate)\n" +
             "5. **DEAD END #1 → REVERSE-S** (Shift `[R]`, reverse North to Dead End #2)\n" +
             "6. **EXIT** (Shift `[D]`, turn RIGHT `[X]` South, stop in EXIT box)";
    }

    if (has("control", "key", "button", "steer", "brake", "gear", "clutch", "seatbelt", "belt", "signal", "indicator", "camera", "mirror", "horn", "light", "stall")) {
      return "**Driving Controls:**\n" +
             "• **[W/A/S/D]** or Arrows — Drive & steer\n" +
             "• **[B]** Seatbelt • **[Space]** Handbrake\n" +
             "• **[Z]** Left signal • **[X]** Right signal • **[H]** Hazard\n" +
             "• **[R]** Reverse gear • **[Q]/[E]** Shift gears • **[C]** Clutch\n" +
             "• **[I]** Restart engine • **[V]** Camera • **[T]** Toggle AI Coach";
    }

    if (has("real", "rto", "ahmedabad", "gujarat", "gj01", "gj-01", "subhash", "vastral", "documents", "license", "licence")) {
      return "**Real Ahmedabad RTO (GJ-01) Tips:**\n" +
             "• Subhash Bridge & Vastral tracks use overhead cameras & ground sensors (ADTT).\n" +
             "• Carry your Learner's License, ID proof, and booking receipt.\n" +
             "• Drive calmly and check mirrors smoothly to pass on the first try!";
    }

    return "I can help with **Ahmedabad RTO (GJ-01) track rules**! Try asking:\n" +
           "• \"Slope rule?\" • \"How to parallel park?\"\n" +
           "• \"Figure-8 gate?\" • \"Reverse S gear?\"\n" +
           "• \"What should I do now?\" • \"How to pass?\"";
  }

  async function queryGemini(question, apiKey) {
    const ctx = getLiveContext();
    const ctxText = ctx
      ? `Mode=${ctx.mode}, Stage=${ctx.stageTitle}, Speed=${Math.round(ctx.speedKmh)}km/h, Gear=${ctx.gear === -1 ? "R" : ctx.gear}, Belt=${ctx.belt ? "ON" : "OFF"}, HB=${ctx.hb ? "ON" : "OFF"}, Faults=${ctx.violations.length} (${ctx.totalPts} pts).`
      : "In main menu.";

    const prompt =
      "You are a friendly, concise Ahmedabad RTO (GJ-01) ADTT 4-wheeler driving test coach. " +
      "Official Ahmedabad RTO (GJ-01) 6-step layout: 1.ENTRY (Bottom-Right heading North) -> " +
      "2.SLOPE (Turn LEFT [Z], top edge heading West, stop 1.5s in yellow box, <30cm rollback) -> " +
      "3.PARALLEL PARK (Turn LEFT [Z], West edge heading South, roomy bay on LEFT, signal [Z] Left, reverse in 2s, signal [X] Right out) -> " +
      "4.TILTED FIGURE-8 (Turn LEFT [Z], one shared orange IN/OUT gate, drive both loops) -> " +
      "5.DEAD END #1 -> REVERSE-S (MUST shift to Reverse [R] going North to Dead End #2; forward fails!) -> " +
      "6.EXIT (Shift [D], East, turn RIGHT [X] South, stop inside EXIT box). Max speed: 30 km/h everywhere. " +
      "Live state: " + ctxText + " Answer in 2-4 simple sentences for a beginner learner.\n\nQuestion: " + question;

    const url = "https://generativelanguage.googleapis.com/v1beta/models/gemini-2.0-flash:generateContent?key=" + encodeURIComponent(apiKey);
    const res = await fetch(url, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ contents: [{ parts: [{ text: prompt }] }] })
    });
    if (!res.ok) throw new Error("API error " + res.status);
    const data = await res.json();
    const txt = data?.candidates?.[0]?.content?.parts?.[0]?.text;
    if (!txt) throw new Error("Empty response");
    return txt.trim();
  }

  function addMessage(sender, text, isUser) {
    const log = el("ai-chat-messages");
    if (!log) return null;
    const div = document.createElement("div");
    div.className = "ai-msg " + (isUser ? "ai-msg-user" : "ai-msg-bot");
    div.innerHTML = `<div class="ai-sender">${escapeHtml(sender)}</div><div class="ai-body">${formatRich(text)}</div>`;
    log.appendChild(div);
    log.scrollTop = log.scrollHeight;
    return div;
  }

  function updateBadge() {
    const b = el("ai-status-badge");
    if (!b) return;
    const hasKey = !!getApiKey();
    b.textContent = hasKey ? "GEMINI AI" : "OFFLINE AI";
    b.className = "ai-badge " + (hasKey ? "live" : "offline");
  }

  let busy = false;
  async function sendQuestion(q) {
    const text = (q || "").trim();
    if (!text || busy) return;
    const panel = el("ai-chat-panel");
    if (panel && panel.classList.contains("hidden")) panel.classList.remove("hidden");
    addMessage("YOU", text, true);

    const apiKey = getApiKey();
    if (!apiKey) {
      addMessage("AI COACH", generateOfflineReply(text), false);
      return;
    }

    busy = true;
    const thinking = addMessage("AI COACH", "Thinking...", false);
    try {
      const reply = await queryGemini(text, apiKey);
      if (thinking) thinking.remove();
      addMessage("AI COACH", reply, false);
    } catch (err) {
      if (thinking) thinking.remove();
      addMessage("AI COACH", generateOfflineReply(text) + "\n\n(Answered using offline rules.)", false);
    } finally {
      busy = false;
    }
  }

  function toggleChat() {
    const panel = el("ai-chat-panel");
    if (!panel) return;
    const willOpen = panel.classList.contains("hidden");
    panel.classList.toggle("hidden", !willOpen);
    if (willOpen) {
      const inp = el("ai-chat-input");
      if (inp) setTimeout(() => inp.focus(), 40);
    }
  }

  function init() {
    const toggleBtn = el("btn-ai-toggle");
    const closeBtn = el("btn-ai-close");
    const sendBtn = el("btn-ai-send");
    const inp = el("ai-chat-input");
    const apiBtn = el("btn-ai-api");
    const apiBar = el("ai-api-bar");
    const apiSave = el("btn-ai-api-save");
    const apiInput = el("ai-api-key");
    if (!toggleBtn || !el("ai-chat-panel")) return;

    toggleBtn.onclick = toggleChat;
    if (closeBtn) closeBtn.onclick = toggleChat;
    if (sendBtn && inp) {
      sendBtn.onclick = () => { const q = inp.value; inp.value = ""; sendQuestion(q); inp.focus(); };
      inp.addEventListener("keydown", e => {
        if (e.key === "Enter") { e.preventDefault(); sendBtn.click(); }
      });
    }
    if (apiBtn && apiBar && apiInput) {
      apiBtn.onclick = () => {
        apiBar.classList.toggle("hidden");
        if (!apiBar.classList.contains("hidden")) apiInput.value = getApiKey();
      };
    }
    if (apiSave && apiInput && apiBar) {
      apiSave.onclick = () => {
        setApiKey(apiInput.value);
        apiBar.classList.add("hidden");
        updateBadge();
        addMessage("AI COACH", getApiKey()
          ? "API key saved! Now using **Live Gemini AI** with offline fallback."
          : "Switched back to **Offline RTO Rules AI** (no key needed).", false);
      };
    }
    document.querySelectorAll(".ai-chip").forEach(chip => {
      chip.onclick = () => sendQuestion(chip.dataset.q || chip.textContent);
    });

    // Global [T] shortcut when not typing in an input
    window.addEventListener("keydown", e => {
      const tag = (document.activeElement && document.activeElement.tagName) || "";
      if (tag === "INPUT" || tag === "TEXTAREA") return;
      if (e.code === "KeyT") toggleChat();
    });

    updateBadge();
    addMessage(
      "AI COACH",
      "Namaste! I am your **Ahmedabad RTO (GJ-01) AI Coach**.\nAsk me anything about track rules, signals, gears, Figure-8, Reverse-S, or why you got a fault!",
      false
    );
  }

  if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", init);
  else init();
})();
