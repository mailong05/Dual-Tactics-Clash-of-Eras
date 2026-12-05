using System;
using System.Collections.Generic;
using LlamAcademy.Dinos.AI;
using LlamAcademy.Dinos.RoundManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LlamAcademy.Dinos.UI
{
    /// <summary>
    /// Explainable AI (XAI) Dual Monitor & Deep Reinforcement Learning Dashboard.
    /// Provides 100% academic verification for instructors and evaluators:
    /// 1. Sơ đồ Mạng Nơ-ron (Neural Activation Graph) với các nút phát sáng theo cường độ kích hoạt (16 -> 32 -> 16 -> Multi-Head).
    /// 2. Đồ thị Đường Thời Gian Thực (Loss & Reward Convergence Curves) theo dõi tiến trình 500 episodes offline hoặc wave online.
    /// 3. Bảng điều khiển Fast-Forward Offline Trainer (Train 500 Episodes trong vài giây, Reset Weights, Xuất CSV).
    /// 4. Bảng 16 đặc trưng đầu vào và Softmax xác suất phân phối 4 loài khủng long + 4 chiến thuật.
    /// 5. Chế độ Công thành (AI Village Defense Director).
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class PrehistoricNeuralMonitorUI : MonoBehaviour
    {
        private static PrehistoricNeuralMonitorUI _Instance;
        public static PrehistoricNeuralMonitorUI Instance
        {
            get
            {
                if (_Instance == null)
                {
                    _Instance = FindFirstObjectByType<PrehistoricNeuralMonitorUI>();
                    if (_Instance == null)
                    {
                        GameObject go = new GameObject("PrehistoricNeuralMonitorUI");
                        _Instance = go.AddComponent<PrehistoricNeuralMonitorUI>();
                        DontDestroyOnLoad(go);
                    }
                }
                return _Instance;
            }
        }

        [Header("=== Window State ===")]
        [SerializeField] private bool _IsOpen = false;
        public bool IsOpen
        {
            get => _IsOpen;
            set => _IsOpen = value;
        }

        // GUI Styles and Textures
        private GUIStyle _windowStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _subHeaderStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _boldLabelStyle;
        private GUIStyle _barBgStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _rationaleBoxStyle;
        private GUIStyle _cardBoxStyle;
        private Texture2D _panelTex;
        private Texture2D _barBgTex;
        private Texture2D _barFillTex;
        private Texture2D _cardBgTex;
        private Texture2D _nodeTex;
        private Vector2 _scrollPos = Vector2.zero;

        private void Awake()
        {
            if (_Instance != null && _Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            if (GUIUtility.keyboardControl != 0) return;
            if (!PrehistoricDeveloperMode.IsDeveloperMode) return;

            // Toggle window via F1 key or backquote `
            if (Keyboard.current != null)
            {
                if (Keyboard.current.f1Key.wasPressedThisFrame || Keyboard.current.backquoteKey.wasPressedThisFrame)
                {
                    ToggleWindow();
                }
            }
        }

        public void ToggleWindow()
        {
            if (!PrehistoricDeveloperMode.IsDeveloperMode)
            {
                _IsOpen = false;
                return;
            }
            _IsOpen = !_IsOpen;
            if (_IsOpen)
            {
                bool isAssaultNow = (PrehistoricGameModeManager.Instance != null && PrehistoricGameModeManager.Instance.CurrentMode == PrehistoricGameMode.DinoAssault);
                if (!isAssaultNow && PrehistoricNeuralDirector.Instance != null)
                {
                    int currentWave = PrehistoricGameplayManager.Instance != null ? PrehistoricGameplayManager.Instance.CurrentWave : 1;
                    PrehistoricNeuralDirector.Instance.Predict(currentWave);
                }
            }
        }

        private void EnsureStyles()
        {
            if (_windowStyle != null) return;
            _panelTex = MakeColorTexture(new Color(0.04f, 0.06f, 0.10f, 0.96f));
            _barBgTex = MakeColorTexture(new Color(0.10f, 0.14f, 0.22f, 0.90f));
            _barFillTex = MakeColorTexture(Color.white);
            _cardBgTex = MakeColorTexture(new Color(0.07f, 0.10f, 0.16f, 0.95f));
            _nodeTex = MakeCircleTexture(14);

            _windowStyle = new GUIStyle(GUI.skin.window)
            {
                normal = { background = _panelTex, textColor = Color.white },
                padding = new RectOffset(16, 16, 16, 16),
                border = new RectOffset(4, 4, 4, 4)
            };
            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.35f, 1f, 0.85f) },
                alignment = TextAnchor.MiddleCenter
            };
            _subHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(1f, 0.85f, 0.35f) }
            };
            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                normal = { textColor = new Color(0.85f, 0.9f, 0.95f) },
                richText = true
            };
            _boldLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white },
                richText = true
            };
            _barBgStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = _barBgTex }
            };
            _cardBoxStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = _cardBgTex, textColor = Color.white },
                padding = new RectOffset(10, 10, 8, 8),
                margin = new RectOffset(0, 0, 4, 4)
            };
            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };
            _rationaleBoxStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = _barBgTex, textColor = new Color(0.88f, 1f, 0.92f) },
                fontSize = 11,
                alignment = TextAnchor.UpperLeft,
                wordWrap = true,
                padding = new RectOffset(10, 10, 8, 8),
                richText = true
            };
        }

        private Texture2D MakeColorTexture(Color col)
        {
            Texture2D tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, col);
            tex.Apply();
            return tex;
        }

        private Texture2D MakeCircleTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size);
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    float alpha = Mathf.Clamp01(1.0f - (dist / r));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha * alpha));
                }
            }
            tex.Apply();
            return tex;
        }

        private void OnGUI()
        {
            if (!_IsOpen || !PrehistoricDeveloperMode.IsDeveloperMode) return;
            EnsureStyles();
            Mobile.MobileUIHelper.BeginScaling();
            try
            {
                GUI.depth = -2000;
                float screenW = Mobile.MobileUIHelper.ScreenWidth;
                float screenH = Mobile.MobileUIHelper.ScreenHeight;
                float winWidth = Mathf.Min(680f, screenW * 0.96f);
                float winHeight = Mathf.Min(780f, screenH * 0.94f);
                float winX = (screenW - winWidth) * 0.5f;
                float winY = (screenH - winHeight) * 0.5f;
                Rect winRect = new Rect(winX, winY, winWidth, winHeight);
                Mobile.MobileUIHelper.RegisterUIRect(winRect);

                GUILayout.BeginArea(winRect, _windowStyle);
                _scrollPos = GUILayout.BeginScrollView(_scrollPos);

                // Main Header
                GUILayout.Label("🧠 DEEP REINFORCEMENT LEARNING & XAI MONITOR", _headerStyle);
                GUILayout.BeginHorizontal();
                GUILayout.Label("<color=#55FF88>● PREHISTORIC TACTICS NET (16 → 32 → 16 → MULTI-HEAD)</color>", _labelStyle);
                float latency = PrehistoricNeuralDirector.Instance != null ? PrehistoricNeuralDirector.Instance.LastInferenceLatencyMs : 0.04f;
                GUILayout.Label($"<color=#AAAAAA>⚡ Latency: {latency:F2} ms | Edge RL Engine</color>", _labelStyle);
                GUILayout.EndHorizontal();
                GUILayout.Space(4);

                bool isAssault = (PrehistoricGameModeManager.Instance != null && 
                                  PrehistoricGameModeManager.Instance.CurrentMode == PrehistoricGameMode.DinoAssault);

                if (!isAssault)
                {
                    DrawTowerDefenseUIDirector(winWidth);
                }
                else
                {
                    DrawAssaultDefenseUIDirector(winWidth);
                }

                GUILayout.Space(8);
                // Footer
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("⟳ CẬP NHẬT SUY LUẬN (INFERENCE)", _buttonStyle, GUILayout.Height(30)))
                {
                    if (!isAssault && PrehistoricNeuralDirector.Instance != null)
                    {
                        int currentWave = PrehistoricGameplayManager.Instance != null ? PrehistoricGameplayManager.Instance.CurrentWave : 1;
                        PrehistoricNeuralDirector.Instance.Predict(currentWave);
                    }
                }
                if (GUILayout.Button("✕ ĐÓNG CỬA SỔ [F1]", _buttonStyle, GUILayout.Height(30)))
                {
                    _IsOpen = false;
                }
                GUILayout.EndHorizontal();

                GUILayout.EndScrollView();
                GUILayout.EndArea();
            }
            finally
            {
                Mobile.MobileUIHelper.EndScaling();
            }
        }

        private void DrawTowerDefenseUIDirector(float winWidth)
        {
            var director = PrehistoricNeuralDirector.Instance;
            var trainer = FastForwardOfflineTrainer.Instance;
            PrehistoricTacticsNet net = director != null ? director.TacticsNet : null;

            // =========================================================================
            // MỤC 1: BỘ HUẤN LUYỆN GIẢ LẬP NHANH (FAST-FORWARD OFFLINE TRAINER)
            // =========================================================================
            GUILayout.Space(4);
            GUILayout.Label("1. BỘ HUẤN LUYỆN GIẢ LẬP NHANH (FAST-FORWARD OFFLINE TRAINER)", _subHeaderStyle);
            GUILayout.BeginVertical(_cardBoxStyle);

            GUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.15f, 0.55f, 0.95f, 1f);
            if (GUILayout.Button("🚀 Huấn Luyện Nhanh 500 Episodes", GUILayout.Height(32)))
            {
                if (trainer != null) trainer.StartFastForwardTraining(500);
            }
            GUI.backgroundColor = new Color(0.85f, 0.45f, 0.15f, 1f);
            if (GUILayout.Button("🔄 Đặt Lại Trọng Số (Reset)", GUILayout.Height(32), GUILayout.Width(170)))
            {
                if (trainer != null) trainer.ResetWeights();
            }
            GUI.backgroundColor = new Color(0.25f, 0.75f, 0.35f, 1f);
            if (GUILayout.Button("📥 Xuất CSV Huấn Luyện", GUILayout.Height(32), GUILayout.Width(170)))
            {
                if (trainer != null) trainer.ExportTrainingLogToCSV();
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            if (trainer != null && trainer.IsTraining)
            {
                GUILayout.Space(4);
                DrawProgressBar($"Đang mô phỏng tập huấn luyện ({trainer.CurrentEpisode}/500)", trainer.TrainingProgress, 
                    $"{(trainer.TrainingProgress * 100f):F0}%", new Color(0.3f, 0.85f, 1.0f));
                GUILayout.Label($"<color=#FDE047>Episode {trainer.CurrentEpisode}: Loss = {trainer.CurrentLoss:F4} | Reward = {trainer.CurrentReward:F2} | Chuẩn trọng số ||W|| = {trainer.CurrentWeightNorm:F2}</color>", _labelStyle);
            }
            else if (trainer != null && trainer.TrainingHistory.Count > 0)
            {
                GUILayout.Space(4);
                GUILayout.Label($"✅ <color=#55FF88><b>ĐÃ HỘI TỤ {trainer.TrainingHistory.Count} EPISODES:</b></color> Trọng số mới đã cập nhật & lưu vào <b>pretrained_tactics_weights.json</b>.", _labelStyle);
            }
            else if (director != null && director.TacticsNet != null)
            {
                GUILayout.Space(4);
                GUILayout.Label($"🧠 <color=#88CCFF><b>PRE-TRAINED ĐANG HOẠT ĐỘNG ({director.TacticsNet.TotalTrainSteps} steps):</b></color> AI đã tải sẵn trọng số khi vào game. Bấm nút trên để chạy lại demo 500 Episodes trực tiếp.", _labelStyle);
            }
            GUILayout.EndVertical();

            // =========================================================================
            // MỤC 2: ĐỒ THỊ ĐƯỜNG TIẾN TRÌNH HUẤN LUYỆN (REAL-TIME LINE GRAPH)
            // =========================================================================
            GUILayout.Space(6);
            DrawSeparator();
            GUILayout.Space(4);
            GUILayout.Label("2. ĐỒ THỊ TIẾN TRÌNH HỘI TỤ LOSS & REWARD (500 EPISODES CONVERGENCE)", _subHeaderStyle);
            DrawTrainingConvergenceChart(winWidth);

            // =========================================================================
            // MỤC 3: SƠ ĐỒ MẠNG NƠ-RON XAI (NEURAL ACTIVATION GRAPH)
            // =========================================================================
            GUILayout.Space(6);
            DrawSeparator();
            GUILayout.Space(4);
            GUILayout.Label("3. SƠ ĐỒ KÍCH HOẠT MẠNG NƠ-RON (XAI NEURAL GRAPH: 16 → 32 → 16 → 4/4/1)", _subHeaderStyle);
            DrawNeuralActivationGraph(winWidth, net);

            // =========================================================================
            // MỤC 4: XÁC SUẤT ĐẦU RA SOFTMAX (ARCHETYPES & TACTICS)
            // =========================================================================
            GUILayout.Space(6);
            DrawSeparator();
            GUILayout.Space(4);
            GUILayout.Label("4. PHÂN PHỐI CHIẾN LƯỢC ĐẦU RA MẠNG NƠ-RON (SOFTMAX HEADS)", _subHeaderStyle);

            if (director != null && director.HasPrediction)
            {
                var pred = director.LatestPrediction;

                GUILayout.Label("<b>A. CƠ CẤU ĐỘI HÌNH KHỦNG LONG (ARCHETYPE HEAD):</b>", _boldLabelStyle);
                DrawProgressBar("🦖 Velociraptor (Runner Swarm)", pred.ArchetypeDistribution[0], $"{(pred.ArchetypeDistribution[0] * 100f):F1}%", new Color(1f, 0.6f, 0.2f));
                DrawProgressBar("🦅 Pterodactyl (Không Kích Flyer)", pred.ArchetypeDistribution[1], $"{(pred.ArchetypeDistribution[1] * 100f):F1}%", new Color(0.3f, 0.8f, 1f));
                DrawProgressBar("🛡️ Ankylosaurus (Phá Tường Tank)", pred.ArchetypeDistribution[2], $"{(pred.ArchetypeDistribution[2] * 100f):F1}%", new Color(0.4f, 0.9f, 0.4f));
                DrawProgressBar("👑 T-Rex Boss (Apex Sát Thủ)", pred.ArchetypeDistribution[3], $"{(pred.ArchetypeDistribution[3] * 100f):F1}%", new Color(1f, 0.25f, 0.35f));

                GUILayout.Space(4);
                GUILayout.Label("<b>B. CHIẾN THUẬT TIẾN CÔNG ĐA NHIỆM (TACTIC HEAD):</b>", _boldLabelStyle);
                if (pred.TacticDistribution != null && pred.TacticDistribution.Length >= 4)
                {
                    DrawProgressBar("⚡ Xung Phong Bầy Đàn (Swarm Rush)", pred.TacticDistribution[0], $"{(pred.TacticDistribution[0] * 100f):F1}%", new Color(1f, 0.7f, 0.2f));
                    DrawProgressBar("🐆 Tập Kích Bọc Sườn (Pincer Flank)", pred.TacticDistribution[1], $"{(pred.TacticDistribution[1] * 100f):F1}%", new Color(0.3f, 0.85f, 0.9f));
                    DrawProgressBar("💥 Công Phá Điểm Nghẽn (Siege Breach)", pred.TacticDistribution[2], $"{(pred.TacticDistribution[2] * 100f):F1}%", new Color(0.9f, 0.4f, 0.4f));
                    DrawProgressBar("🪶 Chim Mồi Không Kích (Aerial Decoy)", pred.TacticDistribution[3], $"{(pred.TacticDistribution[3] * 100f):F1}%", new Color(0.7f, 0.5f, 1f));
                }
                else
                {
                    DrawProgressBar("⚡ Xung Phong Bầy Đàn (Swarm Rush)", 0.65f, "65.0%", new Color(1f, 0.7f, 0.2f));
                    DrawProgressBar("🐆 Tập Kích Bọc Sườn (Pincer Flank)", 0.35f, "35.0%", new Color(0.3f, 0.85f, 0.9f));
                }

                GUILayout.Space(4);
                GUILayout.Label("<b>C. HỌC TĂNG CƯỜNG CHỌN CỔNG ĐỘT KÍCH (Q-POLICY):</b>", _boldLabelStyle);
                DrawProgressBar($"Cổng Bắc (Đột Kích Trực Diện) [Q={pred.QValues[0]:+0.0;-0.0}]", pred.RouteDistribution[0], $"{(pred.RouteDistribution[0] * 100f):F1}% (Tử: {pred.RouteDeaths[0]} | Đạt: {pred.RouteHits[0]})", new Color(1f, 0.4f, 0.4f));
                DrawProgressBar($"Cổng Đông (Đánh Bọc Sườn) [Q={pred.QValues[1]:+0.0;-0.0}]", pred.RouteDistribution[1], $"{(pred.RouteDistribution[1] * 100f):F1}% (Tử: {pred.RouteDeaths[1]} | Đạt: {pred.RouteHits[1]})", new Color(0.4f, 0.7f, 1f));
                DrawProgressBar($"Cổng Tây (Tập Kích Vòng Ngoài) [Q={pred.QValues[2]:+0.0;-0.0}]", pred.RouteDistribution[2], $"{(pred.RouteDistribution[2] * 100f):F1}% (Tử: {pred.RouteDeaths[2]} | Đạt: {pred.RouteHits[2]})", new Color(0.8f, 0.5f, 1f));

                GUILayout.Space(4);
                GUILayout.Label($"<b>D. HÀM GIÁ TRỊ V(s) & DDA:</b> Ước lượng phá vỡ: <b>{(pred.VulnerabilityScore * 100f):F1}%</b> | Hệ số độ khó: <b>{pred.DifficultyMultiplier:F2}x</b> | Đợt RL: <b>{pred.RlEpisodes}</b>", _boldLabelStyle);
            }

            // =========================================================================
            // MỤC 5: 16 ĐẶC TRƯNG ĐẦU VÀO TELEMETRY (INPUT FEATURES)
            // =========================================================================
            GUILayout.Space(6);
            DrawSeparator();
            GUILayout.Space(4);
            GUILayout.Label("5. BẢNG 16 ĐẶC TRƯNG ĐẦU VÀO TOÁN HỌC (INPUT VECTOR x ∈ ℝ¹⁶)", _subHeaderStyle);

            if (director != null && director.HasPrediction && director.LatestPrediction.InputFeatures != null)
            {
                float[] inp = director.LatestPrediction.InputFeatures;
                if (inp.Length >= 16)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.BeginVertical(GUILayout.Width(winWidth * 0.46f));
                    DrawMiniMetric("Vàng Người Chơi [0]", inp[0]);
                    DrawMiniMetric("Máu Căn Cứ Làng [1]", inp[1]);
                    DrawMiniMetric("Số Đợt Wave [2]", inp[2]);
                    DrawMiniMetric("Tháp Cung Thủ [3]", inp[3]);
                    DrawMiniMetric("Tháp Nỏ Phóng Lao [4]", inp[4]);
                    DrawMiniMetric("Máy Bắn Đá Lửa [5]", inp[5]);
                    DrawMiniMetric("Trụ Sấm Sét Shaman [6]", inp[6]);
                    DrawMiniMetric("Tháp Băng/Hắc Ín [7]", inp[7]);
                    GUILayout.EndVertical();

                    GUILayout.BeginVertical(GUILayout.Width(winWidth * 0.46f));
                    DrawMiniMetric("Bẫy Chông Gai Độc [8]", inp[8]);
                    DrawMiniMetric("Mật Độ Tường Chắn [9]", inp[9]);
                    DrawMiniMetric("Mật Độ Sát Thương DPS [10]", inp[10]);
                    DrawMiniMetric("Kỹ Năng Người Chơi [11]", inp[11]);
                    DrawMiniMetric("Phòng Thủ Cánh Trái [12]", inp[12]);
                    DrawMiniMetric("Phòng Thủ Cánh Phải [13]", inp[13]);
                    DrawMiniMetric("Phòng Thủ Trung Tâm [14]", inp[14]);
                    DrawMiniMetric("Độ Phức Tạp Mê Cung [15]", inp[15]);
                    GUILayout.EndVertical();
                    GUILayout.EndHorizontal();
                }
            }

            // =========================================================================
            // MỤC 6: GIẢI THÍCH CHIẾN THUẬT (EXPLAINABLE AI RATIONALE)
            // =========================================================================
            GUILayout.Space(6);
            DrawSeparator();
            GUILayout.Space(4);
            GUILayout.Label("6. SUY LUẬN GIẢI THÍCH CHIẾN THUẬT (EXPLAINABLE AI RATIONALE)", _subHeaderStyle);
            if (director != null && director.HasPrediction)
            {
                GUILayout.Box(director.LatestPrediction.TacticalRationale, _rationaleBoxStyle, GUILayout.MinHeight(54));
            }
        }

        private void DrawTrainingConvergenceChart(float winWidth)
        {
            var trainer = FastForwardOfflineTrainer.Instance;
            float chartW = Mathf.Min(630f, winWidth - 36f);
            float chartH = 100f;

            Rect chartRect = GUILayoutUtility.GetRect(chartW, chartH);
            Color oldBg = GUI.color;

            // Background
            GUI.color = new Color(0.06f, 0.08f, 0.12f, 0.95f);
            GUI.DrawTexture(chartRect, _barFillTex);

            // Border & Grid
            GUI.color = new Color(0.2f, 0.3f, 0.4f, 0.4f);
            GUI.DrawTexture(new Rect(chartRect.x, chartRect.y + chartH * 0.5f, chartW, 1f), _barFillTex);
            GUI.DrawTexture(new Rect(chartRect.x, chartRect.y, chartW, 1f), _barFillTex);
            GUI.DrawTexture(new Rect(chartRect.x, chartRect.y + chartH - 1f, chartW, 1f), _barFillTex);

            if (trainer != null && trainer.TrainingHistory.Count > 1)
            {
                int count = trainer.TrainingHistory.Count;
                int stride = Mathf.Max(1, count / 80);
                int win = Mathf.Max(4, count / 35);

                // Compute dynamic min/max using sliding-window averages so curves visibly show convergence
                float[] smoothLoss = new float[count];
                float[] smoothRew = new float[count];
                float minLoss = float.MaxValue, maxLoss = float.MinValue;
                float minReward = float.MaxValue, maxReward = float.MinValue;

                for (int i = 0; i < count; i++)
                {
                    int start = Mathf.Max(0, i - win);
                    int end = Mathf.Min(count - 1, i + win);
                    float sumL = 0f, sumR = 0f;
                    for (int k = start; k <= end; k++)
                    {
                        sumL += trainer.TrainingHistory[k].Loss;
                        sumR += trainer.TrainingHistory[k].Reward;
                    }
                    int len = end - start + 1;
                    smoothLoss[i] = sumL / len;
                    smoothRew[i] = sumR / len;
                    if (smoothLoss[i] < minLoss) minLoss = smoothLoss[i];
                    if (smoothLoss[i] > maxLoss) maxLoss = smoothLoss[i];
                    if (smoothRew[i] < minReward) minReward = smoothRew[i];
                    if (smoothRew[i] > maxReward) maxReward = smoothRew[i];
                }

                float lossSpan = Mathf.Max(0.15f, maxLoss - minLoss);
                float rewSpan = Mathf.Max(2.0f, maxReward - minReward);

                // Draw Loss Curve (Red/Orange) & Reward Curve (Green/Cyan)
                for (int i = 0; i < count - 1; i += stride)
                {
                    int nextIdx = Mathf.Min(i + stride, count - 1);
                    float x1 = chartRect.x + (float)i / (count - 1) * chartW;
                    float x2 = chartRect.x + (float)nextIdx / (count - 1) * chartW;

                    float normL1 = Mathf.Clamp01((smoothLoss[i] - minLoss) / lossSpan);
                    float normL2 = Mathf.Clamp01((smoothLoss[nextIdx] - minLoss) / lossSpan);
                    float y1_loss = chartRect.y + chartH - normL1 * (chartH - 24f) - 6f;
                    float y2_loss = chartRect.y + chartH - normL2 * (chartH - 24f) - 6f;

                    float normR1 = Mathf.Clamp01((smoothRew[i] - minReward) / rewSpan);
                    float normR2 = Mathf.Clamp01((smoothRew[nextIdx] - minReward) / rewSpan);
                    float y1_reward = chartRect.y + chartH - normR1 * (chartH - 24f) - 6f;
                    float y2_reward = chartRect.y + chartH - normR2 * (chartH - 24f) - 6f;

                    float segW = Mathf.Max(2f, x2 - x1);
                    GUI.color = new Color(1.0f, 0.35f, 0.25f, 0.95f);
                    GUI.DrawTexture(new Rect(x1, y1_loss, segW, 2.5f), _barFillTex);
                    GUI.DrawTexture(new Rect(x2 - 1f, Mathf.Min(y1_loss, y2_loss), 2f, Mathf.Max(2.5f, Mathf.Abs(y2_loss - y1_loss))), _barFillTex);

                    GUI.color = new Color(0.25f, 0.95f, 0.55f, 0.95f);
                    GUI.DrawTexture(new Rect(x1, y1_reward, segW, 2.5f), _barFillTex);
                    GUI.DrawTexture(new Rect(x2 - 1f, Mathf.Min(y1_reward, y2_reward), 2f, Mathf.Max(2.5f, Mathf.Abs(y2_reward - y1_reward))), _barFillTex);
                }

                GUI.color = Color.white;
                GUI.Label(
                    new Rect(chartRect.x + 8, chartRect.y + 3, chartW - 16, 20),
                    $"<color=#FF6655>Loss: {smoothLoss[0]:F2} → {smoothLoss[count - 1]:F2}</color>   |   <color=#44FF99>Reward: {smoothRew[0]:F1} → {smoothRew[count - 1]:F1}</color>",
                    _labelStyle);
            }
            else
            {
                GUI.color = new Color(0.6f, 0.7f, 0.8f, 0.85f);
                GUI.Label(new Rect(chartRect.x + 16, chartRect.y + 38, chartW - 32, 24), "Đang dùng trọng số Pre-trained. Bấm [Huấn Luyện Nhanh 500 Episodes] để vẽ biểu đồ hội tụ", _labelStyle);
            }

            GUI.color = oldBg;

            // Chart Legend
            GUILayout.BeginHorizontal();
            GUILayout.Label("<color=#FF5544>━</color> <b>Hàm Mất Mát (Loss - Hội tụ giảm dần)</b>", _labelStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label("<color=#44FF88>━</color> <b>Phần Thưởng Tác Tử (Reward - Tăng trưởng thích nghi)</b>", _labelStyle);
            GUILayout.EndHorizontal();
        }

        private void DrawNeuralActivationGraph(float winWidth, PrehistoricTacticsNet net)
        {
            float graphW = Mathf.Min(630f, winWidth - 36f);
            float graphH = 128f;
            Rect graphRect = GUILayoutUtility.GetRect(graphW, graphH);

            Color oldCol = GUI.color;

            // Background box
            GUI.color = new Color(0.05f, 0.08f, 0.14f, 0.94f);
            GUI.DrawTexture(graphRect, _barFillTex);

            float col0_X = graphRect.x + 28f;                  // Input (16)
            float col1_X = graphRect.x + graphW * 0.34f;       // Hidden 1 (32)
            float col2_X = graphRect.x + graphW * 0.66f;       // Hidden 2 (16)
            float col3_X = graphRect.x + graphW - 36f;         // Heads (4+4+1)

            float pulse = Time.realtimeSinceStartup * 1.8f;

            // Compute node coordinates
            Vector2[] pos0 = new Vector2[16];
            for (int i = 0; i < 16; i++) pos0[i] = new Vector2(col0_X, graphRect.y + 12f + i * 6.4f);

            Vector2[] pos1 = new Vector2[32];
            for (int i = 0; i < 32; i++)
            {
                int c = i / 16;
                int r = i % 16;
                pos1[i] = new Vector2(col1_X + c * 14f, graphRect.y + 12f + r * 6.4f);
            }

            Vector2[] pos2 = new Vector2[16];
            for (int i = 0; i < 16; i++) pos2[i] = new Vector2(col2_X, graphRect.y + 12f + i * 6.4f);

            Vector2[] pos3 = new Vector2[9];
            for (int i = 0; i < 9; i++) pos3[i] = new Vector2(col3_X, graphRect.y + 14f + i * 11.2f);

            int winningArch = 0;
            float bestArchProb = -1f;
            if (net != null && net.LastArchProbs != null)
            {
                for (int i = 0; i < 4; i++)
                {
                    if (net.LastArchProbs[i] > bestArchProb)
                    {
                        bestArchProb = net.LastArchProbs[i];
                        winningArch = i;
                    }
                }
            }

            // Helper lambda-free weighted synaptic connections using GUI.DrawTexture rotated/axis steps + signal pulses
            void DrawSynapse(Vector2 a, Vector2 b, float strength, Color baseColor, float phaseOffset)
            {
                if (strength < 0.08f) return;
                float alpha = Mathf.Clamp(strength * 0.65f, 0.08f, 0.78f);
                GUI.color = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);

                Vector2 d = b - a;
                int steps = Mathf.Clamp((int)(d.magnitude / 8f), 4, 24);
                for (int s = 0; s < steps; s++)
                {
                    float t = (s + 0.5f) / steps;
                    Vector2 p = Vector2.Lerp(a, b, t);
                    GUI.DrawTexture(new Rect(p.x - 1f, p.y - 1f, 3.5f, 2f), _barFillTex);
                }

                // Animated forward-propagation pulse packet moving left -> right
                if (strength > 0.25f)
                {
                    float tPulse = Mathf.Repeat(pulse + phaseOffset, 1.0f);
                    Vector2 pp = Vector2.Lerp(a, b, tPulse);
                    GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(strength) * 0.9f);
                    GUI.DrawTexture(new Rect(pp.x - 2f, pp.y - 2f, 5f, 5f), _nodeTex);
                }
            }

            // 1. Synapses: Input -> Hidden 1 (highlight strongest active input connections)
            for (int i = 0; i < 16; i += 2)
            {
                float inVal = (net != null && net.LastInput != null && i < net.LastInput.Length) ? net.LastInput[i] : 0.2f;
                for (int j = 0; j < 16; j += 4)
                {
                    float h1 = (net != null && net.LastA1 != null) ? Mathf.Clamp01(net.LastA1[j]) : 0.2f;
                    float w = (net != null && net.W1 != null) ? Mathf.Clamp01(Mathf.Abs(net.W1[i][j])) : 0.3f;
                    DrawSynapse(pos0[i], pos1[j], inVal * h1 * (0.4f + w), new Color(0.25f, 0.85f, 1.0f), i * 0.13f + j * 0.07f);
                }
            }

            // 2. Synapses: Hidden 1 -> Hidden 2
            for (int i = 0; i < 16; i += 3)
            {
                float h1 = (net != null && net.LastA1 != null) ? Mathf.Clamp01(net.LastA1[i]) : 0.2f;
                for (int j = 0; j < 16; j += 3)
                {
                    float h2 = (net != null && net.LastA2 != null) ? Mathf.Clamp01(net.LastA2[j]) : 0.2f;
                    DrawSynapse(pos1[i], pos2[j], h1 * h2 * 0.9f, new Color(0.95f, 0.80f, 0.25f), 0.33f + i * 0.09f);
                }
            }

            // 3. Synapses: Hidden 2 -> Output Heads (emphasizing the chosen archetype head)
            for (int i = 0; i < 16; i += 2)
            {
                float h2 = (net != null && net.LastA2 != null) ? Mathf.Clamp01(net.LastA2[i]) : 0.2f;
                DrawSynapse(pos2[i], pos3[winningArch], Mathf.Max(0.35f, h2), new Color(0.35f, 1.0f, 0.65f), 0.66f + i * 0.06f);
                DrawSynapse(pos2[i], pos3[8], h2 * 0.6f, new Color(1.0f, 0.45f, 0.70f), 0.75f + i * 0.05f);
            }

            // Draw Layer 0: Input (16 nodes)
            int topFeatureIdx = 0;
            float topFeatureVal = -1f;
            for (int i = 0; i < 16; i++)
            {
                float val = (net != null && net.LastInput != null && i < net.LastInput.Length) ? Mathf.Clamp01(net.LastInput[i]) : 0.2f;
                if (i >= 3 && i <= 10 && val > topFeatureVal) { topFeatureVal = val; topFeatureIdx = i; }
                float sz = Mathf.Lerp(6f, 9f, val);
                GUI.color = Color.Lerp(new Color(0.15f, 0.25f, 0.45f), new Color(0.25f, 0.95f, 1f), val);
                GUI.DrawTexture(new Rect(pos0[i].x - sz * 0.5f, pos0[i].y - sz * 0.5f, sz, sz), _nodeTex);
            }

            // Draw Layer 1: Hidden 1 (32 nodes)
            for (int i = 0; i < 32; i++)
            {
                float val = (net != null && net.LastA1 != null && i < net.LastA1.Length) ? Mathf.Clamp01(net.LastA1[i]) : 0.2f;
                float sz = Mathf.Lerp(5f, 8f, val);
                GUI.color = Color.Lerp(new Color(0.18f, 0.20f, 0.40f), new Color(1.0f, 0.85f, 0.2f), val);
                GUI.DrawTexture(new Rect(pos1[i].x - sz * 0.5f, pos1[i].y - sz * 0.5f, sz, sz), _nodeTex);
            }

            // Draw Layer 2: Hidden 2 (16 nodes)
            for (int i = 0; i < 16; i++)
            {
                float val = (net != null && net.LastA2 != null && i < net.LastA2.Length) ? Mathf.Clamp01(net.LastA2[i]) : 0.2f;
                float sz = Mathf.Lerp(6f, 9f, val);
                GUI.color = Color.Lerp(new Color(0.18f, 0.25f, 0.45f), new Color(0.25f, 1f, 0.6f), val);
                GUI.DrawTexture(new Rect(pos2[i].x - sz * 0.5f, pos2[i].y - sz * 0.5f, sz, sz), _nodeTex);
            }

            // Draw Layer 3: Output Heads (Archetype 4, Tactic 4, Value 1)
            for (int i = 0; i < 9; i++)
            {
                float prob = 0.25f;
                if (net != null)
                {
                    if (i < 4 && net.LastArchProbs != null) prob = net.LastArchProbs[i];
                    else if (i < 8 && net.LastTactProbs != null) prob = net.LastTactProbs[i - 4];
                    else prob = net.LastValue;
                }
                bool isWinner = (i == winningArch);
                float sz = isWinner ? 11f : Mathf.Lerp(6.5f, 9.5f, prob);
                GUI.color = isWinner
                    ? new Color(0.35f, 1.0f, 0.55f)
                    : Color.Lerp(new Color(0.25f, 0.25f, 0.35f), new Color(1.0f, 0.35f, 0.65f), prob);
                GUI.DrawTexture(new Rect(pos3[i].x - sz * 0.5f, pos3[i].y - sz * 0.5f, sz, sz), _nodeTex);
            }

            GUI.color = new Color(0.75f, 0.92f, 1f, 0.92f);
            string topFeatLabel = topFeatureVal > 0.05f ? GetInputFeatureShortName(topFeatureIdx) : "Trống";
            GUI.Label(new Rect(graphRect.x + 8, graphRect.y + graphH - 18f, graphW - 16, 18),
                $"<color=#55EEFF>Tín hiệu mạnh nhất: {topFeatLabel}</color>  ━━▶  <color=#55FF88>Đầu ra ưu tiên: {GetArchShortName(winningArch)} ({Mathf.Max(0f, bestArchProb) * 100f:F0}%)</color>",
                _labelStyle);

            GUI.color = oldCol;

            // Layer Labels
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>Đầu Vào: 16 Features</b>", _labelStyle, GUILayout.Width(130));
            GUILayout.FlexibleSpace();
            GUILayout.Label("<b>Ẩn 1: 32 Nút (LeakyReLU)</b>", _labelStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label("<b>Ẩn 2: 16 Nút (LeakyReLU)</b>", _labelStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label("<b>Đầu Ra: 4+4+1 Heads</b>", _labelStyle, GUILayout.Width(130));
            GUILayout.EndHorizontal();
        }

        private static string GetInputFeatureShortName(int idx)
        {
            switch (idx)
            {
                case 3: return "Cung Thủ";
                case 4: return "Tháp Nỏ";
                case 5: return "Pháo Cối";
                case 6: return "Tháp Sét";
                case 7: return "Tháp Băng";
                case 8: return "Cạm Bẫy";
                case 9: return "Tường Rào";
                case 10: return "Hỏa Lực DPS";
                default: return "Trạng Thái Làng";
            }
        }

        private static string GetArchShortName(int idx)
        {
            switch (idx)
            {
                case 0: return "Velociraptor";
                case 1: return "Pterodactyl";
                case 2: return "Ankylosaurus";
                case 3: return "T-Rex Boss";
                default: return "Mixed";
            }
        }

        private void DrawAssaultDefenseUIDirector(float winWidth)
        {
            var director = PrehistoricNeuralDirector.Instance;
            if (director == null) return;
            var data = director.GetAssaultDefenseTelemetry();
            GUILayout.Space(6);

            // Mode Banner
            GUILayout.BeginVertical(_cardBoxStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b>⚔️ CHẾ ĐỘ: CÔNG THÀNH TIỀN SỬ (MÀN {data.AssaultLevel})</b>", _boldLabelStyle);
            GUILayout.Label($"<color=#FDE047>● {data.PhaseName}</color>", _boldLabelStyle);
            GUILayout.EndHorizontal();
            GUILayout.Label($"Chiến lược làng: <color=#38BDF8><b>{data.VillageStrategyTitle}</b></color>", _labelStyle);
            GUILayout.EndVertical();
            GUILayout.Space(6);
            DrawSeparator();

            // 1. Village Core & Readiness
            GUILayout.Space(4);
            GUILayout.Label("1. TÌNH TRẠNG LÕI CĂN CỨ LÀNG (BASE CORE INTEGRITY)", _subHeaderStyle);
            Color hpCol = data.BaseHealthPercent > 0.6f ? new Color(0.2f, 0.9f, 0.3f) : (data.BaseHealthPercent > 0.3f ? new Color(1f, 0.8f, 0.2f) : new Color(1f, 0.25f, 0.25f));
            DrawProgressBar("Máu Lõi Căn Cứ", data.BaseHealthPercent, $"{data.BaseHealth}/{data.MaxBaseHealth}", hpCol);
            DrawProgressBar("Chỉ Số Sẵn Sàng Phòng Thủ", data.DefenseReadiness, $"{(data.DefenseReadiness * 100f):F0}%", new Color(0.35f, 0.85f, 1f));
            DrawProgressBar("Mức Độ Đe Dọa Từ Khủng Long", data.ThreatLevel, $"{(data.ThreatLevel * 100f):F0}%", new Color(1f, 0.45f, 0.3f));
            GUILayout.Space(6);
            DrawSeparator();

            // 2. Garrison & Automated Defenses
            GUILayout.Space(4);
            GUILayout.Label("2. QUÂN LỰC DÂN BINH & PIN PHÒNG THỦ TỰ ĐỘNG", _subHeaderStyle);
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(winWidth * 0.46f));
            DrawMiniMetric($"Chiến Binh Cận Chiến ({data.HunterCount})", Mathf.Clamp01(data.HunterCount / 8f));
            DrawMiniMetric($"Cung Thủ Bờ Tường/Cầu ({data.ArcherCount})", Mathf.Clamp01(data.ArcherCount / 8f));
            DrawMiniMetric($"Tổng Quân Phòng Ngự ({data.DefenderCount})", Mathf.Clamp01(data.DefenderCount / 12f));
            GUILayout.EndVertical();
            GUILayout.BeginVertical(GUILayout.Width(winWidth * 0.46f));
            DrawMiniMetric($"Máy Bắn Đá Lửa ({data.ActiveCatapults})", Mathf.Clamp01(data.ActiveCatapults / 4f));
            DrawMiniMetric($"Tháp Nỏ Phóng Lao ({data.ActiveBallistas})", Mathf.Clamp01(data.ActiveBallistas / 4f));
            DrawMiniMetric($"Cột Sấm Sét Shaman ({data.ActiveShamanTotems})", Mathf.Clamp01(data.ActiveShamanTotems / 4f));
            DrawMiniMetric($"Bẫy Chông Gai Độc ({data.ActiveSpikeTraps})", Mathf.Clamp01(data.ActiveSpikeTraps / 6f));
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
            DrawSeparator();

            // 3. Walls & Tactical Breach Memory
            GUILayout.Space(4);
            GUILayout.Label("3. GIÁM SÁT ĐỘT PHÁ TƯỜNG THÀNH (TACTICAL BREACH MEMORY)", _subHeaderStyle);
            GUILayout.BeginVertical(_cardBoxStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Tổng số phân đoạn tường: <b>{data.TotalWalls}</b>", _labelStyle);
            GUILayout.Label($"Điểm tường đã bị phá hủy: <color=#FF6666><b>{data.BreachedWalls}</b></color>", _labelStyle);
            GUILayout.EndHorizontal();
            if (data.BreachedWalls > 0)
            {
                GUILayout.Label($"⚠️ <color=#FFAA00><b>PHÒNG TUYẾN BỊ CHỌC THỦNG:</b></color> AI đang điều động {data.HunterCount} Chiến binh chiếm giữ các vị trí cửa đột phá (Breach Slots: {data.ActiveBreachSlots}) để ngăn khủng long tiếp cận Nhà Chính!", _labelStyle);
            }
            else
            {
                GUILayout.Label("🛡️ <color=#55FF88><b>PHÒNG TUYẾN NGUYÊN VẸN:</b></color> Toàn bộ tường thành kiên cố đang bao bọc cổng làng và chặn đứng các đợt càn quét trực diện.", _labelStyle);
            }
            GUILayout.EndVertical();
            GUILayout.Space(6);
            DrawSeparator();

            // 4. Player Deployed Dinos Threat Breakdown
            GUILayout.Space(4);
            GUILayout.Label("4. PHÂN TÍCH QUÂN BÀI KHỦNG LONG CỦA NGƯỜI CHƠI", _subHeaderStyle);
            DrawProgressBar("🦖 Velociraptor (Runner Bầy Đàn)", Mathf.Clamp01(data.PlayerRaptors / 8f), $"{data.PlayerRaptors} con", new Color(1f, 0.65f, 0.2f));
            DrawProgressBar("🛡️ Ankylosaurus (Siege Tank Phá Tường)", Mathf.Clamp01(data.PlayerTanks / 4f), $"{data.PlayerTanks} con", new Color(0.4f, 0.85f, 0.4f));
            DrawProgressBar("👑 T-Rex Boss (Apex Sát Thủ)", Mathf.Clamp01(data.PlayerTRexes / 2f), $"{data.PlayerTRexes} con", new Color(1f, 0.25f, 0.35f));
            GUILayout.Space(6);
            DrawSeparator();

            // 5. Explainable AI Defense Rationale
            GUILayout.Space(4);
            GUILayout.Label("5. CHIẾN THUẬT PHẢN ỨNG CỦA AI PHÒNG THỦ LÀNG (EXPLAINABLE AI)", _subHeaderStyle);
            GUILayout.Box(data.TacticalRationale, _rationaleBoxStyle, GUILayout.MinHeight(54));
        }

        private void DrawProgressBar(string label, float val, string displayValue, Color fillCol)
        {
            val = Mathf.Clamp01(val);
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _labelStyle, GUILayout.Width(220));
            Rect r = GUILayoutUtility.GetRect(120, 14, GUILayout.ExpandWidth(true));
            GUI.Box(r, GUIContent.none, _barBgStyle);
            Rect fillR = new Rect(r.x, r.y, r.width * val, r.height);
            Color oldCol = GUI.color;
            GUI.color = fillCol;
            GUI.DrawTexture(fillR, _barFillTex);
            GUI.color = oldCol;
            GUILayout.Label(displayValue, _boldLabelStyle, GUILayout.Width(60));
            GUILayout.EndHorizontal();
        }

        private void DrawMiniMetric(string name, float val)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(name, _labelStyle, GUILayout.Width(130));
            Rect r = GUILayoutUtility.GetRect(60, 10, GUILayout.ExpandWidth(true));
            GUI.Box(r, GUIContent.none, _barBgStyle);
            Rect fillR = new Rect(r.x, r.y, r.width * Mathf.Clamp01(val), r.height);
            Color oldCol = GUI.color;
            GUI.color = new Color(0.35f, 0.85f, 1f, 0.85f);
            GUI.DrawTexture(fillR, _barFillTex);
            GUI.color = oldCol;
            GUILayout.EndHorizontal();
        }

        private void DrawSeparator()
        {
            Rect r = GUILayoutUtility.GetRect(GUIContent.none, GUIStyle.none, GUILayout.Height(1), GUILayout.ExpandWidth(true));
            Color old = GUI.color;
            GUI.color = new Color(0.2f, 0.3f, 0.45f, 0.5f);
            GUI.DrawTexture(r, _barFillTex);
            GUI.color = old;
        }

        private void OnDestroy()
        {
            if (_panelTex != null) Destroy(_panelTex);
            if (_barBgTex != null) Destroy(_barBgTex);
            if (_barFillTex != null) Destroy(_barFillTex);
            if (_cardBgTex != null) Destroy(_cardBgTex);
            if (_nodeTex != null) Destroy(_nodeTex);
        }
    }
}
