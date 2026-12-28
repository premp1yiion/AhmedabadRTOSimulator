using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace AhmedabadRTO
{
    /// <summary>
    /// Built-in Ahmedabad RTO (GJ-01) Rules AI Chatbot.
    /// Works 100% offline with a smart keyword + live-context knowledge base,
    /// and optionally upgrades to live Gemini AI when the user enters their own API key.
    /// Zero scene rebuild required — UI is constructed cleanly at runtime.
    /// </summary>
    public class RTOChatbotController : MonoBehaviour
    {
        public static bool IsInputFocused { get; private set; }

        [Header("Live Context References (Auto-Wired)")]
        public TestManager testManager;
        public VehicleController vehicle;
        public ViolationManager violationManager;
        public TestConfigSO testConfig;

        private Font _font;
        private GameObject _toggleBtn;
        private GameObject _chatPanel;
        private RectTransform _contentRt;
        private ScrollRect _scrollRect;
        private InputField _inputField;
        private InputField _apiKeyField;
        private GameObject _apiBar;
        private Text _statusBadge;
        private bool _isOpen;
        private bool _isWaitingApi;

        private void Awake()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                 ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        private void Start()
        {
            BuildChatbotUI();
            AddBotMessage(
                "Namaste! I am your **Ahmedabad RTO (GJ-01) AI Coach**.\n" +
                "Ask me anything about track rules, signals, gears, Figure-8, Reverse-S, or why you got a fault!"
            );
            UpdateStatusBadge();
        }

        private void Update()
        {
            IsInputFocused = _isOpen && (
                (_inputField != null && _inputField.isFocused) ||
                (_apiKeyField != null && _apiKeyField.isFocused)
            );

            // Toggle chat with [T] only when not typing in an input field
            if (!IsInputFocused && Input.GetKeyDown(KeyCode.T))
            {
                ToggleChat();
            }

            // Submit with Enter when chat input is focused
            if (_isOpen && _inputField != null && _inputField.isFocused &&
                (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            {
                OnClickSend();
            }
        }

        private void OnDisable()
        {
            IsInputFocused = false;
        }

        public void ToggleChat()
        {
            _isOpen = !_isOpen;
            if (_chatPanel != null) _chatPanel.SetActive(_isOpen);
            if (!_isOpen) IsInputFocused = false;
            else if (_inputField != null)
            {
                _inputField.ActivateInputField();
                StartCoroutine(ScrollToBottomNextFrame());
            }
        }

        public void AskQuestion(string question)
        {
            if (string.IsNullOrWhiteSpace(question) || _isWaitingApi) return;
            if (!_isOpen) ToggleChat();

            string trimmed = question.Trim();
            AddUserMessage(trimmed);

            string apiKey = SettingsManager.GeminiApiKey;
            if (!string.IsNullOrWhiteSpace(apiKey))
            {
                StartCoroutine(QueryGeminiAndReply(trimmed, apiKey));
            }
            else
            {
                string reply = GenerateOfflineReply(trimmed);
                AddBotMessage(reply);
            }
        }

        private void OnClickSend()
        {
            if (_inputField == null) return;
            string q = _inputField.text;
            if (string.IsNullOrWhiteSpace(q)) return;
            _inputField.text = "";
            AskQuestion(q);
            _inputField.ActivateInputField();
        }

        private void OnClickToggleApiBar()
        {
            if (_apiBar == null) return;
            bool show = !_apiBar.activeSelf;
            _apiBar.SetActive(show);
            if (show && _apiKeyField != null)
                _apiKeyField.text = SettingsManager.GeminiApiKey;
        }

        private void OnClickSaveApiKey()
        {
            if (_apiKeyField == null) return;
            SettingsManager.GeminiApiKey = _apiKeyField.text.Trim();
            SettingsManager.Save();
            UpdateStatusBadge();
            if (_apiBar != null) _apiBar.SetActive(false);
            AddBotMessage(string.IsNullOrEmpty(SettingsManager.GeminiApiKey)
                ? "Switched back to **Offline RTO Rules AI** (no key needed)."
                : "API key saved! Now using **Live Gemini AI** with offline fallback.");
        }

        private void UpdateStatusBadge()
        {
            if (_statusBadge == null) return;
            bool hasKey = !string.IsNullOrWhiteSpace(SettingsManager.GeminiApiKey);
            _statusBadge.text = hasKey ? "GEMINI AI" : "OFFLINE AI";
            _statusBadge.color = hasKey ? new Color(0.45f, 0.95f, 0.65f) : new Color(0.65f, 0.85f, 1f);
        }

        // --- LIVE GEMINI API (OPTIONAL) ---
        private IEnumerator QueryGeminiAndReply(string question, string apiKey)
        {
            _isWaitingApi = true;
            AddBotMessage("Thinking...");

            string ctx = BuildLiveContextSummary();
            string systemPrompt =
                "You are a friendly, concise Ahmedabad RTO (GJ-01) ADTT 4-wheeler driving test coach. " +
                "Track sequence: 1.Gradient Slope (SW heading East, stop 1.5s in yellow box, <30cm rollback) -> " +
                "2.Parallel Park (East heading North, bay on LEFT, signal [Z] Left, reverse in 2s, signal [X] Right out) -> " +
                "3.Figure-8 (North-center, both loops smoothly) -> " +
                "4.Reverse-S (West-center, shift to Reverse [R] in staging box) -> " +
                "5.Final Exit (NW heading North, stop inside Finish box). Max speed: 30 km/h across the entire track. " +
                "Controls: W/A/S/D drive, B seatbelt, Space handbrake, Z/X signals, R reverse, Q/E gears, C clutch, I ignition, V camera. " +
                "Passing limits: max 50 penalty pts, max 3 major faults, max 8 minor faults, max 6 stalls. " +
                "Live player state: " + ctx + ". Answer in 2-4 very simple sentences for a beginner learner.";

            string payload = "{\"contents\":[{\"parts\":[{\"text\":" + JsonEscape(systemPrompt + "\n\nUser question: " + question) + "}]}]}";
            string url = "https://generativelanguage.googleapis.com/v1beta/models/gemini-2.0-flash:generateContent?key=" + UnityWebRequest.EscapeURL(apiKey);

            using (var req = new UnityWebRequest(url, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(payload));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = 10;
                yield return req.SendWebRequest();

                RemoveLastMessageIfThinking();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    string parsed = ExtractGeminiText(req.downloadHandler.text);
                    if (!string.IsNullOrWhiteSpace(parsed))
                    {
                        AddBotMessage(parsed.Trim());
                        _isWaitingApi = false;
                        yield break;
                    }
                }
            }

            // Fallback to built-in offline GJ-01 rules AI seamlessly
            AddBotMessage(GenerateOfflineReply(question) + "\n\n(Answered using offline rules.)");
            _isWaitingApi = false;
        }

        private static string JsonEscape(string s)
        {
            var sb = new StringBuilder(s.Length + 16);
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': break;
                    case '\t': sb.Append("\\t"); break;
                    default: sb.Append(c); break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        private static string ExtractGeminiText(string json)
        {
            const string key = "\"text\":";
            int idx = json.IndexOf(key, StringComparison.Ordinal);
            if (idx < 0) return null;
            int start = json.IndexOf('"', idx + key.Length);
            if (start < 0) return null;
            var sb = new StringBuilder();
            bool esc = false;
            for (int i = start + 1; i < json.Length; i++)
            {
                char c = json[i];
                if (esc)
                {
                    if (c == 'n') sb.Append('\n');
                    else if (c == 't') sb.Append('\t');
                    else sb.Append(c);
                    esc = false;
                }
                else if (c == '\\') esc = true;
                else if (c == '"') break;
                else sb.Append(c);
            }
            return sb.ToString();
        }

        // --- SMART OFFLINE AHMEDABAD RTO (GJ-01) KNOWLEDGE BASE ---
        private string BuildLiveContextSummary()
        {
            var sb = new StringBuilder();
            if (testManager != null)
                sb.Append($"Mode={testManager.CurrentMode}, Stage={testManager.CurrentStageId}, Outcome={testManager.Outcome}. ");
            if (vehicle != null)
            {
                var t = vehicle.Telemetry;
                string g = t.gear == -1 ? "R" : (t.gear == 0 ? "N" : t.gear.ToString());
                sb.Append($"Speed={Mathf.RoundToInt(t.speedKmh)}km/h, Gear={g}, Belt={(t.seatbeltFastened ? "ON" : "OFF")}, Handbrake={(t.handbrakeEngaged ? "ON" : "OFF")}, Stalled={t.engineStalled}. ");
            }
            if (violationManager != null)
            {
                sb.Append($"Faults={violationManager.Records.Count} ({violationManager.TotalPenaltyPoints} pts)");
                if (violationManager.Records.Count > 0)
                {
                    var last = violationManager.Records[violationManager.Records.Count - 1];
                    sb.Append($", LatestFault='{last.message}'");
                }
            }
            return sb.ToString();
        }

        private string GenerateOfflineReply(string raw)
        {
            string q = raw.ToLowerInvariant();
            bool Has(params string[] words)
            {
                foreach (var w in words) if (q.Contains(w)) return true;
                return false;
            }

            // Greetings
            if (Has("hi", "hello", "hey", "namaste", "good morning", "good evening") && q.Length < 22)
                return "Namaste! Ask me about any stage (**Slope**, **Parallel Park**, **Figure-8**, **Reverse-S**, **Exit**), **speed limit**, **controls**, or **why you got a fault**!";

            // Live context: "what should I do now?"
            if (Has("what now", "now", "next step", "current", "where am i", "stuck", "what to do", "help me"))
            {
                if (vehicle != null && !vehicle.Telemetry.engineRunning)
                    return "Right now your engine is OFF/stalled. Press **[I]** to start the engine first!";
                if (vehicle != null && !vehicle.Telemetry.seatbeltFastened)
                    return "First press **[B]** to fasten your seatbelt — moving without it gives a Major fault!";
                if (vehicle != null && vehicle.Telemetry.handbrakeEngaged)
                    return "Release the handbrake with **[Space]**, then press **[W]** gently to start moving.";

                TestStageId st = testManager != null ? testManager.CurrentStageId : TestStageId.GradientSlope;
                switch (st)
                {
                    case TestStageId.GradientSlope:
                        return "Stage 1 (**Slope**): Fasten belt **[B]**, release handbrake **[Space]**, drive East up the incline, stop inside the **yellow box** for **1.5s**, then climb away without rolling back!";
                    case TestStageId.ParallelParking:
                        return "Stage 2 (**Parallel Park**): Signal **LEFT [Z]**, drive past the bay on your **LEFT** side, reverse cleanly inside, hold still, then signal **RIGHT [X]** before exiting!";
                    case TestStageId.Figure8:
                        return "Stage 3 (**Figure-8**): Drive steadily (**8–12 km/h**) through **both intersecting loops** without touching kerbs or poles!";
                    case TestStageId.ReverseS:
                        string gearMsg = (vehicle != null && vehicle.Telemetry.gear == -1) ? "You are in **[R]** — great! Reverse slowly through the S-curve watching both mirrors." : "Shift into **Reverse [R]** inside the staging box first!";
                        return "Stage 4 (**Reverse-S**): " + gearMsg;
                    case TestStageId.FinalExit:
                        return "Stage 5 (**Exit**): Drive North to the Exit gantry and stop cleanly inside the **Finish box** with handbrake **[Space]**!";
                }
            }

            // Why did I fail / faults
            if (Has("fail", "fault", "violation", "mistake", "wrong", "penalty", "deduct", "why"))
            {
                if (violationManager != null && violationManager.Records.Count > 0)
                {
                    var last = violationManager.Records[violationManager.Records.Count - 1];
                    return $"Your latest fault was: **\"{last.message}\"** ({last.severity}, {last.penaltyPoints} pts).\n" +
                           $"Total so far: **{violationManager.Records.Count} faults ({violationManager.TotalPenaltyPoints} pts)**.\n" +
                           $"Tip: {last.explanation}";
                }
                return "You have **zero faults** so far! Fasten seatbelt **[B]**, keep speed **≤ 30 km/h**, use **[Z]/[X]** signals at parking, and use **[R]** inside Reverse-S.";
            }

            // Stage 1: Slope / Gradient
            if (Has("slope", "gradient", "hill", "ramp", "rollback", "roll back", "climb"))
            {
                float rbCm = testConfig != null ? testConfig.slopeMaxRollbackMeters * 100f : 30f;
                return "**Stage 1 — Gradient / Hill-Start Test Rules:**\n" +
                       "• Drive East onto the incline ramp (South-West start).\n" +
                       "• Stop completely inside the **yellow stop box** and hold for **1.5 seconds**.\n" +
                       $"• Do NOT roll back more than **{rbCm:0} cm**.\n" +
                       "• Max speed: **30 km/h**. Tip: Hold **[Space]** handbrake, add gentle **[W]**, then release **[Space]** to climb smoothly!";
            }

            // Stage 2: Parallel Parking
            if (Has("parallel", "park", "bay", "slot"))
            {
                return "**Stage 2 — Parallel Parking Rules:**\n" +
                       "• Approach heading North along the East road (bay is on your **LEFT**).\n" +
                       "• Turn on **LEFT indicator [Z]** before approaching.\n" +
                       "• Reverse **[R]** cleanly into the yellow bay without hitting the back curb or IR poles.\n" +
                       "• Hold still inside the box for **2 seconds**, then turn on **RIGHT indicator [X]** before exiting! (Max speed: **30 km/h**)";
            }

            // Stage 3: Figure-8
            if (Has("fig", "figure", "eight", "8", "loop", "infinity", "gate"))
            {
                return "**Stage 3 — Figure-8 Maneuver Rules:**\n" +
                       "• Drive continuously through **both intersecting loops** of the Figure-8.\n" +
                       "• Hold a steady **8–12 km/h** (max **30 km/h**).\n" +
                       "• Do NOT touch yellow/red curbs or IR sensor poles!";
            }

            // Stage 4: Reverse-S
            if (Has("reverse", "rev-s", "rev s", "s curve", "s-curve", "dead end", "s track", "ulta", "back"))
            {
                return "**Stage 4 — S-Shaped Reverse Track Rules:**\n" +
                       "• Shift into **Reverse [R]** inside the staging box.\n" +
                       "• Reverse smoothly through the S-curve at **4–7 km/h** (max **30 km/h**).\n" +
                       "• Watch both wing mirrors before your rear wheels near a kerb!";
            }

            // Stage 5: Exit / Finish
            if (Has("exit", "finish", "end", "stop box", "complete"))
            {
                return "**Stage 5 — Final Exit & Stop Rules:**\n" +
                       "• Drive North to the Exit gantry (max **30 km/h**).\n" +
                       "• Slow smoothly before the red STOP line and pull handbrake **[Space]**.\n" +
                       "• Stop completely inside the **Finish box** to receive your Pass/Fail result!";
            }

            // Speed limit
            if (Has("speed", "fast", "limit", "km", "slow", "30"))
            {
                return "**Speed Limit Rule:**\n" +
                       "• Maximum allowed speed across the **entire track is 30 km/h**.\n" +
                       "• For tight turns (Figure-8, Parallel Park, Reverse-S), **8–15 km/h** gives smooth control!";
            }

            // Pass / Fail criteria & scoring
            if (Has("pass", "score", "point", "rule", "criteria", "mark", "result", "time", "limit"))
            {
                int maxPts = testConfig != null ? testConfig.maxPenaltyPointsToPass : 50;
                int maxMaj = testConfig != null ? testConfig.maxMajorViolationsBeforeFail : 3;
                int maxMin = testConfig != null ? testConfig.maxMinorViolationsBeforeFail : 8;
                return "**How to PASS (Simulator Rules):**\n" +
                       $"• Complete **all 5 stages** with zero failed stages.\n" +
                       $"• Stay within **{maxPts} penalty pts**, max **{maxMaj} Major** faults, and max **{maxMin} Minor** faults.\n" +
                       "• Always fasten seatbelt **[B]**, obey stage speed limits, signal at parking (**[Z]/[X]**), and use **[R]** in Reverse-S!";
            }

            // Track layout / order
            if (Has("map", "order", "route", "track", "sequence", "layout", "start", "diagram", "direction"))
            {
                return "**Track Sequence:**\n" +
                       "1. **Stage 1: Gradient / Slope** (South-West, head East — max 30 km/h)\n" +
                       "2. **Stage 2: Parallel Park** (East side, head North, bay on LEFT — max 30 km/h)\n" +
                       "3. **Stage 3: Figure-8** (North-Center, both loops — max 30 km/h)\n" +
                       "4. **Stage 4: Reverse-S** (West-Center, reverse in `[R]` — max 30 km/h)\n" +
                       "5. **Stage 5: Final Exit** (North-West, stop in Finish box — max 30 km/h)";
            }

            // Controls / keys
            if (Has("control", "key", "button", "steer", "brake", "gear", "clutch", "seatbelt", "belt", "signal", "indicator", "camera", "mirror", "horn", "light", "stall"))
            {
                return "**Driving Controls:**\n" +
                       "• **[W/A/S/D]** or Arrows — Drive & steer\n" +
                       "• **[B]** Seatbelt   • **[Space]** Handbrake\n" +
                       "• **[Z]** Left signal   • **[X]** Right signal   • **[H]** Hazard\n" +
                       "• **[R]** Reverse gear   • **[Q]/[E]** Shift gears   • **[C]** Clutch\n" +
                       "• **[I]** Restart engine   • **[V]** Switch camera (TPP/FPP/Hood/Top)\n" +
                       "• **[T]** Toggle this AI Coach   • **[F]** Horn   • **[L]** Headlights";
            }

            // Real RTO info / Gujarat tips
            if (Has("real", "rto", "ahmedabad", "gujarat", "gj01", "gj-01", "subhash", "vastral", "documents", "license", "licence"))
            {
                return "**Real Ahmedabad RTO (GJ-01) Tips:**\n" +
                       "• Tracks at Subhash Bridge & Vastral use overhead cameras & ground sensors (ADTT).\n" +
                       "• Carry your Learner's License, Aadhaar/ID, and booking receipt.\n" +
                       "• Never rush — smooth low-speed steering, proper indicators, and mirror checks pass the test on the first try!";
            }

            return "I can help with **Ahmedabad RTO (GJ-01) track rules**! Try asking:\n" +
                   "• \"Slope rule?\"  • \"How to parallel park?\"\n" +
                   "• \"Figure-8 gate?\"  • \"Reverse S gear?\"\n" +
                   "• \"What should I do now?\"  • \"How to pass?\"";
        }

        // --- RUNTIME UI CONSTRUCTION (NO MANUAL PREFAB WIRING NEEDED) ---
        private void BuildChatbotUI()
        {
            // Floating bottom-right toggle pill above/beside cluster
            _toggleBtn = CreateBox("Btn_AIChatToggle", transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 186f), new Vector2(148f, 40f), new Color(0.08f, 0.44f, 0.86f, 0.96f));
            var tBtn = _toggleBtn.AddComponent<Button>();
            tBtn.targetGraphic = _toggleBtn.GetComponent<Image>();
            tBtn.onClick.AddListener(ToggleChat);
            CreateLabel(_toggleBtn.transform, "AI COACH [T]", Vector2.zero, new Vector2(140f, 34f), 14, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);

            // Chat drawer panel (right side, compact, clean dark glass)
            _chatPanel = CreateBox("AIChatPanel", transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 234f), new Vector2(390f, 456f), new Color(0.06f, 0.09f, 0.14f, 0.96f));

            // Header
            var header = CreateBox("Header", _chatPanel.transform, new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(0f, 44f), new Color(0.09f, 0.36f, 0.72f, 1f));
            var hRt = header.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 1f); hRt.anchorMax = new Vector2(1f, 1f); hRt.offsetMin = new Vector2(0f, -44f); hRt.offsetMax = Vector2.zero;

            var title = CreateLabel(header.transform, "RTO AI COACH", new Vector2(-95f, 0f), new Vector2(170f, 32f), 15, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            title.GetComponent<RectTransform>().anchorMin = title.GetComponent<RectTransform>().anchorMax = new Vector2(0.5f, 0.5f);

            _statusBadge = CreateLabel(header.transform, "OFFLINE AI", new Vector2(38f, 0f), new Vector2(96f, 24f), 11, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.65f, 0.85f, 1f));

            var apiBtn = CreateBox("Btn_Api", header.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-46f, 0f), new Vector2(44f, 26f), new Color(0.14f, 0.22f, 0.34f, 1f));
            apiBtn.AddComponent<Button>().onClick.AddListener(OnClickToggleApiBar);
            CreateLabel(apiBtn.transform, "API", Vector2.zero, new Vector2(40f, 24f), 11, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);

            var closeBtn = CreateBox("Btn_Close", header.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(26f, 26f), new Color(0.68f, 0.18f, 0.18f, 1f));
            closeBtn.AddComponent<Button>().onClick.AddListener(ToggleChat);
            CreateLabel(closeBtn.transform, "X", Vector2.zero, new Vector2(24f, 24f), 12, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);

            // Optional API Key bar (hidden by default)
            _apiBar = CreateBox("ApiBar", _chatPanel.transform, new Vector2(0f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 38f), new Color(0.10f, 0.15f, 0.22f, 1f));
            var abRt = _apiBar.GetComponent<RectTransform>();
            abRt.anchorMin = new Vector2(0f, 1f); abRt.anchorMax = new Vector2(1f, 1f); abRt.offsetMin = new Vector2(6f, -84f); abRt.offsetMax = new Vector2(-6f, -48f);
            _apiKeyField = CreateInputField(_apiBar.transform, "Optional Gemini API Key...", new Vector2(-38f, 0f), new Vector2(290f, 28f), 12);
            _apiKeyField.contentType = InputField.ContentType.Password;
            var saveKeyBtn = CreateBox("Btn_SaveKey", _apiBar.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-6f, 0f), new Vector2(68f, 28f), new Color(0.12f, 0.56f, 0.30f, 1f));
            saveKeyBtn.AddComponent<Button>().onClick.AddListener(OnClickSaveApiKey);
            CreateLabel(saveKeyBtn.transform, "SAVE", Vector2.zero, new Vector2(64f, 24f), 11, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            _apiBar.SetActive(false);

            // Scroll view for chat messages
            var scrollGo = new GameObject("ChatScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollGo.transform.SetParent(_chatPanel.transform, false);
            var sRt = scrollGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0f); sRt.anchorMax = new Vector2(1f, 1f);
            sRt.offsetMin = new Vector2(8f, 92f); sRt.offsetMax = new Vector2(-8f, -50f);
            scrollGo.GetComponent<Image>().color = new Color(0.04f, 0.06f, 0.10f, 0.92f);

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
            viewport.transform.SetParent(scrollGo.transform, false);
            var vRt = viewport.GetComponent<RectTransform>();
            vRt.anchorMin = Vector2.zero; vRt.anchorMax = Vector2.one; vRt.offsetMin = Vector2.zero; vRt.offsetMax = Vector2.zero;
            viewport.GetComponent<Mask>().showMaskGraphic = false;
            viewport.GetComponent<Image>().color = Color.white;

            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            _contentRt = content.GetComponent<RectTransform>();
            _contentRt.anchorMin = new Vector2(0f, 1f); _contentRt.anchorMax = new Vector2(1f, 1f); _contentRt.pivot = new Vector2(0.5f, 1f);
            _contentRt.offsetMin = new Vector2(6f, 0f); _contentRt.offsetMax = new Vector2(-6f, 0f);
            var vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(6, 6, 8, 8);
            vlg.spacing = 8f;
            vlg.childControlWidth = true; vlg.childForceExpandWidth = true;
            vlg.childControlHeight = true; vlg.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _scrollRect = scrollGo.GetComponent<ScrollRect>();
            _scrollRect.viewport = vRt;
            _scrollRect.content = _contentRt;
            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.scrollSensitivity = 28f;

            // Quick-tap chips row
            string[] chipLabels = { "Slope?", "Park?", "Fig-8?", "Rev-S?", "Now?", "Pass?" };
            string[] chipQs = { "Slope rule?", "How to parallel park?", "Figure-8 gate rule?", "Reverse S rule?", "What should I do now?", "How to pass?" };
            for (int i = 0; i < chipLabels.Length; i++)
            {
                string qCopy = chipQs[i];
                float x = -156f + i * 62f;
                var chip = CreateBox($"Chip_{i}", _chatPanel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(x, 56f), new Vector2(58f, 26f), new Color(0.14f, 0.21f, 0.31f, 1f));
                chip.AddComponent<Button>().onClick.AddListener(() => AskQuestion(qCopy));
                CreateLabel(chip.transform, chipLabels[i], Vector2.zero, new Vector2(56f, 24f), 11, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.84f, 0.92f, 1f));
            }

            // Input row
            _inputField = CreateInputField(_chatPanel.transform, "Ask about track rules...", new Vector2(-36f, 24f), new Vector2(294f, 34f), 14);
            var iRt = _inputField.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0.5f, 0f); iRt.anchorMax = new Vector2(0.5f, 0f);

            var sendBtn = CreateBox("Btn_Send", _chatPanel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(150f, 24f), new Vector2(70f, 34f), new Color(0.11f, 0.60f, 0.32f, 1f));
            sendBtn.AddComponent<Button>().onClick.AddListener(OnClickSend);
            CreateLabel(sendBtn.transform, "SEND", Vector2.zero, new Vector2(66f, 30f), 13, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);

            _chatPanel.SetActive(false);
        }

        private void AddUserMessage(string text)
        {
            AddBubble("YOU", text, new Color(0.10f, 0.40f, 0.74f, 0.95f), new Color(0.75f, 0.90f, 1f));
        }

        private void AddBotMessage(string text)
        {
            // Convert lightweight **bold** markdown to Unity rich text <b>bold</b>
            string rich = ConvertBoldMarkdown(text);
            AddBubble("AI COACH", rich, new Color(0.12f, 0.17f, 0.25f, 0.96f), new Color(0.38f, 0.90f, 0.62f));
        }

        private void AddBubble(string sender, string body, Color bg, Color senderCol)
        {
            if (_contentRt == null) return;
            var bubble = new GameObject("Msg_" + sender, typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
            bubble.transform.SetParent(_contentRt, false);
            bubble.GetComponent<Image>().color = bg;
            var vlg = bubble.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(10, 10, 6, 8);
            vlg.spacing = 2f;
            vlg.childControlWidth = true; vlg.childForceExpandWidth = true;
            vlg.childControlHeight = true; vlg.childForceExpandHeight = false;

            var sGo = new GameObject("Sender", typeof(RectTransform), typeof(Text));
            sGo.transform.SetParent(bubble.transform, false);
            var st = sGo.GetComponent<Text>();
            st.font = _font; st.fontSize = 10; st.fontStyle = FontStyle.Bold;
            st.color = senderCol; st.text = sender;

            var bGo = new GameObject("Body", typeof(RectTransform), typeof(Text));
            bGo.transform.SetParent(bubble.transform, false);
            var bt = bGo.GetComponent<Text>();
            bt.font = _font; bt.fontSize = 13; bt.supportRichText = true;
            bt.color = new Color(0.92f, 0.95f, 0.98f);
            bt.horizontalOverflow = HorizontalWrapMode.Wrap;
            bt.verticalOverflow = VerticalWrapMode.Overflow;
            bt.text = body;

            StartCoroutine(ScrollToBottomNextFrame());
        }

        private void RemoveLastMessageIfThinking()
        {
            if (_contentRt == null || _contentRt.childCount == 0) return;
            Transform last = _contentRt.GetChild(_contentRt.childCount - 1);
            var txt = last.Find("Body")?.GetComponent<Text>();
            if (txt != null && txt.text == "Thinking...")
                Destroy(last.gameObject);
        }

        private IEnumerator ScrollToBottomNextFrame()
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            if (_scrollRect != null) _scrollRect.verticalNormalizedPosition = 0f;
        }

        private static string ConvertBoldMarkdown(string input)
        {
            var sb = new StringBuilder(input.Length + 16);
            bool open = false;
            for (int i = 0; i < input.Length; i++)
            {
                if (i + 1 < input.Length && input[i] == '*' && input[i + 1] == '*')
                {
                    sb.Append(open ? "</b>" : "<b>");
                    open = !open;
                    i++;
                }
                else sb.Append(input[i]);
            }
            if (open) sb.Append("</b>");
            return sb.ToString();
        }

        private GameObject CreateBox(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color bg)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            go.GetComponent<Image>().color = bg;
            return go;
        }

        private Text CreateLabel(Transform parent, string text, Vector2 pos, Vector2 size, int fontSize, FontStyle style, TextAnchor align, Color color)
        {
            var go = new GameObject("Lbl", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var t = go.GetComponent<Text>();
            t.font = _font; t.text = text; t.fontSize = fontSize; t.fontStyle = style;
            t.alignment = align; t.color = color;
            return t;
        }

        private InputField CreateInputField(Transform parent, string placeholder, Vector2 pos, Vector2 size, int fontSize)
        {
            var go = CreateBox("InputField", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size, new Color(0.11f, 0.16f, 0.24f, 1f));
            var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(go.transform, false);
            var tRt = textGo.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero; tRt.anchorMax = Vector2.one; tRt.offsetMin = new Vector2(8f, 2f); tRt.offsetMax = new Vector2(-8f, -2f);
            var txt = textGo.GetComponent<Text>();
            txt.font = _font; txt.fontSize = fontSize; txt.color = Color.white; txt.alignment = TextAnchor.MiddleLeft;
            txt.supportRichText = false;

            var phGo = new GameObject("Placeholder", typeof(RectTransform), typeof(Text));
            phGo.transform.SetParent(go.transform, false);
            var pRt = phGo.GetComponent<RectTransform>();
            pRt.anchorMin = Vector2.zero; pRt.anchorMax = Vector2.one; pRt.offsetMin = new Vector2(8f, 2f); pRt.offsetMax = new Vector2(-8f, -2f);
            var ph = phGo.GetComponent<Text>();
            ph.font = _font; ph.fontSize = fontSize; ph.fontStyle = FontStyle.Italic;
            ph.color = new Color(0.55f, 0.64f, 0.74f); ph.alignment = TextAnchor.MiddleLeft; ph.text = placeholder;

            var field = go.AddComponent<InputField>();
            field.textComponent = txt;
            field.placeholder = ph;
            return field;
        }
    }
}
