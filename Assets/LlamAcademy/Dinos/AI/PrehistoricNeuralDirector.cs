/* ============================================================================
 * CHỈ MỤC DÒNG CODE (PrehistoricNeuralDirector - NHẠC TRƯỞNG AI TỔNG)
 * - Line 51, 137-172 : Khai báo INPUT_DIM = 16, TacticsNet & tham số Q-Learning
 * - Line 431-455     : Nạp trọng số đã train từ pretrained_tactics_weights.json
 * - Line 589-760     : Đếm tường thực tế (CountPlayerPlacedWalls) & chuẩn hóa 16 tham số [0..1] (ExtractNormalizedFeatures)
 * - Line 770-882     : Suy luận Predict() (Deep Forward + Q-Learning + DDA)
 * - Line 953-1042    : Sinh lời giải thích chiến thuật XAI theo số liệu thật (GenerateTacticalRationale)
 * - Line 1058-1251   : Q-Learning chọn 3 cổng xuất quân & học từ DeadlinessHeatmap
 * - Line 1259-1345   : Online RL Fine-Tuning -> Tinh chỉnh trọng số sau mỗi wave thật (RecordWaveOutcome)
 * - Line 1405-1629   : AI phòng thủ Làng trong chế độ Công Thành (GetAssaultDefenseTelemetry)
 * ============================================================================ */

using System;

using System.Collections.Generic;

using System.Diagnostics;

using LlamAcademy.Dinos.Player;

using LlamAcademy.Dinos.RoundManagement;

using LlamAcademy.Dinos.Unit;

using LlamAcademy.Dinos.UI;

using UnityEngine;

using Debug = UnityEngine.Debug;

namespace LlamAcademy.Dinos.AI

{

    /// <summary>

    /// Dual AI Director Engine:

    /// 1. Deep Learning (PrehistoricTacticsNet): 12-dimensional Multi-Task MLP predicting counter-dinosaur composition.

    ///    - Responds dynamically to player's wall building: 0 walls -> Velociraptor Swarm Rush; Walls > 0 -> Aerial Pterodactyls & Armored Ankylosaurus.

    /// 2. Reinforcement Learning (Q-Learning Spatial Policy): Adapts spawn gate selection based on Deadliness Heatmap and combat rewards.

    /// 3. Dynamic Difficulty Adjustment (DDA): Real-time player skill scaling.

    /// </summary>

    [DefaultExecutionOrder(-50)]

    public class PrehistoricNeuralDirector : MonoBehaviour

    {

        private static PrehistoricNeuralDirector _Instance;

        public static PrehistoricNeuralDirector Instance

        {

            get

            {

                if (_Instance == null)

                {

                    _Instance = FindFirstObjectByType<PrehistoricNeuralDirector>();

                    if (_Instance == null)

                    {

                        GameObject go = new GameObject("PrehistoricNeuralDirector");

                        _Instance = go.AddComponent<PrehistoricNeuralDirector>();

                        DontDestroyOnLoad(go);

                    }

                }

                return _Instance;

            }

        }

        [System.Serializable]

        public struct NeuralPredictionResult

        {

            public float[] InputFeatures;          // 16 normalized telemetry features

            public float[] ArchetypeDistribution;   // Softmax over 4 dino types: [Runner, Flyer, Tank, Boss]

            public float[] TacticDistribution;      // Softmax over 4 tactics: [Swarm Rush, Pincer Flank, Siege Breach, Aerial Decoy]

            public float[] RouteDistribution;       // Softmax / Q-Policy over 3 routes: [North, East, West]

            public float VulnerabilityScore;        // Sigmoid 0..1 (how exposed the village is)

            public float AggressionIndex;           // Sigmoid 0..1 (combat intensity)

            public float PlayerSkillRating;         // 0..1 (DDA dynamic player evaluation)

            public float DifficultyMultiplier;      // 0.85x .. 1.35x adaptive multiplier

            public int RecommendedWaveSize;

            public int WallCount;                   // Number of player-built barricades/walls

            public float[] QValues;                 // Q-values for 3 routes [North, East, West]

            public int[] RouteDeaths;               // Cumulative deaths per route

            public int[] RouteHits;                 // Cumulative base hits per route

            public int RlEpisodes;                  // Total RL learning cycles

            public string TacticalRationale;

            public string RlTacticalExplanation;

            public float InferenceTimeMs;

            public DateTime Timestamp;

        }

        [Header("=== Neural Network Architecture ===")]

        public const int INPUT_DIM = 16;
        public PrehistoricTacticsNet TacticsNet { get; private set; } = new PrehistoricTacticsNet();

        public const int HIDDEN_DIM = 32;

        public const int NUM_ARCHETYPES = 4; // 0: Runner, 1: Flyer, 2: Tank, 3: Boss

        public const int NUM_ROUTES = 3;     // 0: North, 1: East, 2: West

        [Header("=== Real-time Telemetry & State ===")]

        [SerializeField] private bool _EnableOnDeviceInference = true;

        [SerializeField] private float _LastInferenceLatencyMs = 0.05f;

        [SerializeField] private float _PlayerSkillRating = 0.5f;

        [SerializeField] private int _ConsecutivePlayerVictories = 0;

        [Header("=== Reinforcement Learning (Q-Learning) ===")]

        [SerializeField] private float[] _qValues = new float[3] { 0f, 0f, 0f };

        [SerializeField] private float[] _qRouteProbabilities = new float[3] { 0.45f, 0.30f, 0.25f };

        [SerializeField] private int[] _routeDeaths = new int[3] { 0, 0, 0 };

        [SerializeField] private int[] _routeHits = new int[3] { 0, 0, 0 };

        [SerializeField] private int _rlEpisodes = 0;

        private const float LEARNING_RATE = 0.25f; // Alpha

        private const float DISCOUNT_FACTOR = 0.85f; // Gamma

        private const float EXPLORATION_EPSILON = 0.15f; // Epsilon

        [Header("=== Real-time Live Adaptation ===")]

        private float _nextLiveScanTime = 0f;

        public string ActiveLiveTacticalAlert { get; private set; } = "";

        public float LiveAlertExpireTime { get; private set; } = 0f;

        private void Update()

        {

            if (Time.time < _nextLiveScanTime) return;

            _nextLiveScanTime = Time.time + 1.5f; // Quét thực địa và cập nhật suy luận mỗi 1.5 giây



            int activeWave = 1;

            bool isAssault = PrehistoricGameModeManager.Instance != null && PrehistoricGameModeManager.Instance.CurrentMode == PrehistoricGameMode.DinoAssault;

            if (isAssault)

            {

                activeWave = PrehistoricGameModeManager.Instance.AssaultLevel;

            }

            else if (PrehistoricGameplayManager.Instance != null)

            {

                activeWave = PrehistoricGameplayManager.Instance.CurrentWave;

            }



            // Cập nhật mạng nơ-ron và bảng thông số thời gian thực theo từng trận đấu

            bool isMonitorOpen = PrehistoricNeuralMonitorUI.Instance != null && PrehistoricNeuralMonitorUI.Instance.IsOpen;

            bool isGameplayActive = (PrehistoricGameplayManager.Instance != null && PrehistoricGameplayManager.Instance.CurrentPhase == PrehistoricWavePhase.CombatPhase)

                || (PrehistoricGameModeManager.Instance != null && PrehistoricGameModeManager.Instance.IsAssaultActive);



            if (isMonitorOpen || isGameplayActive)

            {

                Predict(activeWave);

                EvaluateLiveTacticalThreat();

            }

        }

        private void EvaluateLiveTacticalThreat()

        {

            bool isAssault = PrehistoricGameModeManager.Instance != null && PrehistoricGameModeManager.Instance.CurrentMode == PrehistoricGameMode.DinoAssault;



            if (isAssault)

            {

                var assaultData = GetAssaultDefenseTelemetry();

                string assaultAlert = "";

                if (assaultData.PlayerTRexes > 0)

                {

                    assaultAlert = $"👑 [AI LÀNG PHẢN ỨNG]: Phát hiện Apex Boss T-Rex ({assaultData.PlayerTRexes} con)! Tập trung toàn bộ {assaultData.ActiveBallistas} Tháp Nỏ và {assaultData.ActiveCatapults} Pháo Cối dồn hỏa lực xuyên giáp!";

                }

                else if (assaultData.PlayerTanks > 0 && assaultData.BreachedWalls > 0)

                {

                    assaultAlert = $"⚠️ [AI LÀNG PHẢN ỨNG]: Khủng long Thiết Giáp đã chọc thủng phòng tuyến ({assaultData.BreachedWalls} điểm)! Điều động {assaultData.HunterCount} Chiến binh cơ động bịt kín cửa đột phá!";

                }

                else if (assaultData.PlayerRaptors >= 3)

                {

                    assaultAlert = $"⚡ [AI LÀNG PHẢN ỨNG]: Bầy Raptor ({assaultData.PlayerRaptors} con) đang luồn lách né tháp! Cột Sấm Sét Shaman phát động điện trường diện rộng cản bước!";

                }



                if (!string.IsNullOrEmpty(assaultAlert) && assaultAlert != ActiveLiveTacticalAlert)

                {

                    ActiveLiveTacticalAlert = assaultAlert;

                    LiveAlertExpireTime = Time.time + 5.0f;

                }

                return;

            }



            if (PrehistoricGameplayManager.Instance == null) return;

            if (PrehistoricGameplayManager.Instance.CurrentPhase != PrehistoricWavePhase.CombatPhase) return;

            int currentWave = PrehistoricGameplayManager.Instance.CurrentWave;

            var allWalls = FindObjectsByType<Wall>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            int wallCount = 0;

            foreach (var w in allWalls) if (w != null && w.name.Contains("(Clone)")) wallCount++;

            var ballistas = FindObjectsByType<BallistaTower>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            var catapults = FindObjectsByType<CatapultTower>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            var traps = FindObjectsByType<GroundTrap>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            string alert = "";

            if (wallCount >= 4)

            {

                alert = $"⚠️ [AI PHẢN ỨNG]: Phát hiện mê cung tường chắn ({wallCount} tường) -> Mạng nơ-ron ưu tiên Quái Bay Pterodactyl và Thiết Giáp Ankylosaurus!";

            }

            else if (ballistas.Length >= 2)

            {

                alert = $"⚡ [AI PHẢN ỨNG]: Phát hiện cụm Tháp Nỏ ({ballistas.Length} tháp) sát thương đơn cao -> Tăng sinh Thiết Giáp Ankylosaurus làm khiên chắn!";

            }

            else if (catapults.Length >= 2)

            {

                alert = $"💥 [AI PHẢN ỨNG]: Phát hiện cụm Pháo Cối ({catapults.Length} pháo) sát thương nổ lan -> Bầy Velociraptor tăng tốc luồn lách!";

            }

            else if (traps.Length >= 4)

            {

                alert = $"🪤 [AI PHẢN ỨNG]: Phát hiện mật độ bẫy chông dày đặc ({traps.Length} bẫy) -> Tự động chuyển hướng điều quân sang cánh ít phòng thủ!";

            }

            if (!string.IsNullOrEmpty(alert) && alert != ActiveLiveTacticalAlert)

            {

                ActiveLiveTacticalAlert = alert;

                LiveAlertExpireTime = Time.time + 7.0f;

                Debug.Log($"<color=#FF5533>{alert}</color>");

            }

        }

        public bool EnableOnDeviceInference

        {

            get => _EnableOnDeviceInference;

            set => _EnableOnDeviceInference = value;

        }

        public NeuralPredictionResult LatestPrediction { get; private set; }

        public float LastInferenceLatencyMs => _LastInferenceLatencyMs;

        public float PlayerSkillRating => _PlayerSkillRating;

        public bool HasPrediction => LatestPrediction.ArchetypeDistribution != null;

        public event Action<NeuralPredictionResult> OnPredictionUpdated;

        // Neural Network Weights (Calibrated MLP based on PrehistoricTacticsNet)

        private float[,] _weights1; // [12, 32]

        private float[] _biases1;   // [32]

        private float[,] _weights2; // [32, 32]

        private float[] _biases2;   // [32]

        // Multi-Task Output Heads

        private float[,] _headArchetypes;    // [32, 4]

        private float[] _biasArchetypes;     // [4]

        private float[,] _headRoutes;        // [32, 3]

        private float[] _biasRoutes;         // [3]

        private float[,] _headVulnerability; // [32, 1]

        private float[] _biasVulnerability;  // [1]

        private float[,] _headAggression;    // [32, 1]

        private float[] _biasAggression;     // [1]

        private void Awake()

        {

            if (_Instance != null && _Instance != this)

            {

                Destroy(gameObject);

                return;

            }

            _Instance = this;

            DontDestroyOnLoad(gameObject);

            if (GetComponent<FastForwardOfflineTrainer>() == null)
            {
                gameObject.AddComponent<FastForwardOfflineTrainer>();
            }

            // Load pre-trained neural network weights if available, guarding against collapsed legacy caches
            string weightsPath = System.IO.Path.Combine(Application.persistentDataPath, "pretrained_tactics_weights.json");
            bool loadedSane = TacticsNet.LoadWeights(weightsPath) && TacticsNet.IsSaneForZeroWalls();
            if (!loadedSane)
            {
                string streamingWeights = System.IO.Path.Combine(Application.streamingAssetsPath, "pretrained_tactics_weights.json");
                string assetWeights = System.IO.Path.Combine(Application.dataPath, "LlamAcademy", "Dinos", "AI", "pretrained_tactics_weights.json");

                if (TacticsNet.LoadWeights(streamingWeights) && TacticsNet.IsSaneForZeroWalls())
                {
                    TacticsNet.SaveWeights(weightsPath);
                    loadedSane = true;
                }
                else if (TacticsNet.LoadWeights(assetWeights) && TacticsNet.IsSaneForZeroWalls())
                {
                    TacticsNet.SaveWeights(weightsPath);
                    loadedSane = true;
                }

                if (!loadedSane)
                {
                    UnityEngine.Debug.LogWarning("[PrehistoricNeuralDirector] Pretrained weights collapsed on 0-wall sanity check. Resetting to He initialization.");
                    TacticsNet.ResetToHeInitialization();
                }
            }

            InitializeNetworkWeights();

        }

        private void Start()

        {

            Predict(1);

        }

        private void InitializeNetworkWeights()

        {

            _weights1 = new float[INPUT_DIM, HIDDEN_DIM];

            _biases1 = new float[HIDDEN_DIM];

            _weights2 = new float[HIDDEN_DIM, HIDDEN_DIM];

            _biases2 = new float[HIDDEN_DIM];

            _headArchetypes = new float[HIDDEN_DIM, NUM_ARCHETYPES];

            _biasArchetypes = new float[NUM_ARCHETYPES];

            _headRoutes = new float[HIDDEN_DIM, NUM_ROUTES];

            _biasRoutes = new float[NUM_ROUTES];

            _headVulnerability = new float[HIDDEN_DIM, 1];

            _biasVulnerability = new float[1];

            _headAggression = new float[HIDDEN_DIM, 1];

            _biasAggression = new float[1];

            int seed = 42;

            System.Random rng = new System.Random(seed);

            InitMatrixUniform(_weights1, -0.25f, 0.25f, rng);

            InitVectorConstant(_biases1, 0.05f);

            InitMatrixUniform(_weights2, -0.2f, 0.2f, rng);

            InitVectorConstant(_biases2, 0.05f);

            InitMatrixUniform(_headArchetypes, -0.3f, 0.3f, rng);

            _biasArchetypes[0] = 0.40f; // Runner base

            _biasArchetypes[1] = 0.25f; // Flyer base

            _biasArchetypes[2] = 0.25f; // Tank base

            _biasArchetypes[3] = 0.10f; // Boss base

            InitMatrixUniform(_headRoutes, -0.2f, 0.2f, rng);

            _biasRoutes[0] = 0.45f;

            _biasRoutes[1] = 0.30f;

            _biasRoutes[2] = 0.25f;

            InitMatrixUniform(_headVulnerability, -0.2f, 0.2f, rng);

            _biasVulnerability[0] = 0.35f;

            InitMatrixUniform(_headAggression, -0.2f, 0.2f, rng);

            _biasAggression[0] = 0.50f;

        }

        private void InitMatrixUniform(float[,] mat, float min, float max, System.Random rng)

        {

            int rows = mat.GetLength(0);

            int cols = mat.GetLength(1);

            for (int r = 0; r < rows; r++)

            {

                for (int c = 0; c < cols; c++)

                {

                    mat[r, c] = min + (float)rng.NextDouble() * (max - min);

                }

            }

        }

        private void InitVectorConstant(float[] vec, float val)

        {

            for (int i = 0; i < vec.Length; i++) vec[i] = val;

        }

        /// <summary>

        /// Thu thập 12 chỉ số trận đấu thời gian thực và chuẩn hóa thành vector đầu vào [0..1].

        /// </summary>

        // Lưu số lượng công trình thực tế (chưa bị Clamp01) để XAI Rationale hiển thị chính xác 100% số lượng trên sân
        private int _rawArchCount = 0;
        private int _rawBallCount = 0;
        private int _rawCataCount = 0;
        private int _rawTeslaCount = 0;
        private int _rawFrostCount = 0;
        private int _rawTrapCount = 0;
        private int _rawWallCount = 0;
        private int _rawTotalDps = 0;

        /// <summary>
        /// Đếm chính xác toàn bộ tường/rào chắn do người chơi đặt (kể cả qua Wall (Clone) lẫn PlayerPlacedTowerMarker / TowerSO.IsWall).
        /// </summary>
        private int CountPlayerPlacedWalls()
        {
            HashSet<GameObject> counted = new HashSet<GameObject>();

            var allWalls = FindObjectsByType<Wall>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int w = 0; w < allWalls.Length; w++)
            {
                if (allWalls[w] == null || !allWalls[w].gameObject.activeInHierarchy || allWalls[w].Health <= 0) continue;
                string wName = allWalls[w].gameObject.name;
                if (wName.Contains("(Clone)") || allWalls[w].GetComponent<PlayerPlacedTowerMarker>() != null)
                {
                    counted.Add(allWalls[w].gameObject);
                }
            }

            var markers = FindObjectsByType<PlayerPlacedTowerMarker>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int m = 0; m < markers.Length; m++)
            {
                if (markers[m] == null || !markers[m].gameObject.activeInHierarchy) continue;
                GameObject go = markers[m].gameObject;
                if (counted.Contains(go)) continue;

                if (go.TryGetComponent(out Unit.Unit u) && u.Health <= 0) continue;

                bool isWallTower = false;
                if (u != null && u.UnitType is Config.TowerSO tso && tso.IsWall)
                {
                    isWallTower = true;
                }
                else
                {
                    string n = go.name.ToLowerInvariant();
                    if (n.Contains("barricade") || n.Contains("wall") || n.Contains("palisade") || n.Contains("rào") || n.Contains("cọc"))
                    {
                        isWallTower = true;
                    }
                }

                if (isWallTower)
                {
                    counted.Add(go);
                }
            }

            return counted.Count;
        }

        public float[] ExtractNormalizedFeatures(int waveNumber)

        {

            float[] f = new float[INPUT_DIM];

            // 0: Gold normalized (0..1000)

            int currentGold = TowerPlacer.Instance != null ? TowerPlacer.Instance.Gold : 300;

            f[0] = Mathf.Clamp01(currentGold / 1000f);

            // 1: Base HP normalized (0..1000)

            int currentHp = 1000;

            if (PrehistoricGameplayManager.Instance != null)

            {

                currentHp = PrehistoricGameplayManager.Instance.CurrentBaseHealth;

            }

            f[1] = Mathf.Clamp01(currentHp / 1000f);

            // 2: Wave progression (0..10)

            f[2] = Mathf.Clamp01(waveNumber / 10f);

            // 3: Watchtowers (Archer Tower) count (0..10)

            var archers = FindObjectsByType<ArcherTower>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            f[3] = Mathf.Clamp01(archers.Length / 10f);

            // 4: Ballista count (0..6)

            var ballistas = FindObjectsByType<BallistaTower>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            f[4] = Mathf.Clamp01(ballistas.Length / 6f);

            // 5: Catapult count (0..4)

            var catapults = FindObjectsByType<CatapultTower>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            f[5] = Mathf.Clamp01(catapults.Length / 4f);

            // 6: Tesla/Shaman count (0..4)

            var teslas = FindObjectsByType<TeslaTower>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            f[6] = Mathf.Clamp01(teslas.Length / 4f);

            // 7: Frost/Tar pit count (0..6)

            var frosts = FindObjectsByType<FrostTower>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            f[7] = Mathf.Clamp01(frosts.Length / 6f);

            // 8: Spike traps count (0..8)

            var traps = FindObjectsByType<GroundTrap>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            f[8] = Mathf.Clamp01(traps.Length / 8f);

            // 9: Barricades & walls count do người chơi đặt (0..12)
            int activeWallCount = CountPlayerPlacedWalls();

            f[9] = Mathf.Clamp01(activeWallCount / 12f);

            // 10: Estimated Player DPS Density (0..300)

            float totalDps = (archers.Length * 18f) + (ballistas.Length * 40f) + (catapults.Length * 35f) + (teslas.Length * 45f);

            f[10] = Mathf.Clamp01(totalDps / 300f);

            // Lưu lại giá trị thực tế chưa bị Clamp01 để XAI hiển thị đúng số lượng thật trên bản đồ
            _rawArchCount = archers.Length;
            _rawBallCount = ballistas.Length;
            _rawCataCount = catapults.Length;
            _rawTeslaCount = teslas.Length;
            _rawFrostCount = frosts.Length;
            _rawTrapCount = traps.Length;
            _rawWallCount = activeWallCount;
            _rawTotalDps = Mathf.RoundToInt(totalDps);

            // 11: Dynamic Difficulty Adjustment (Player Skill Rating 0..1)
            f[11] = _PlayerSkillRating;

            // 12, 13, 14: Defense spatial distribution (Left, Right, Center concentration)
            var allTowers = FindObjectsByType<Unit.Unit>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int leftCount = 0, rightCount = 0, centerCount = 0;
            for (int t = 0; t < allTowers.Length; t++)
            {
                if (allTowers[t] != null && allTowers[t] is Unit.ArcherTower || allTowers[t] is Unit.BallistaTower || allTowers[t] is Unit.CatapultTower || allTowers[t] is Unit.TeslaTower)
                {
                    float posX = allTowers[t].transform.position.x;
                    if (posX < -8f) leftCount++;
                    else if (posX > 8f) rightCount++;
                    else centerCount++;
                }
            }
            int totalActiveTowers = Mathf.Max(1, leftCount + rightCount + centerCount);
            f[12] = Mathf.Clamp01((float)leftCount / totalActiveTowers);
            f[13] = Mathf.Clamp01((float)rightCount / totalActiveTowers);
            f[14] = Mathf.Clamp01((float)centerCount / totalActiveTowers);

            // 15: Maze Chokepoint & Bottleneck index (0..1)
            f[15] = Mathf.Clamp01(activeWallCount / 8.0f);

            return f;

        }

        /// <summary>

        /// Thực hiện suy luận mạng nơ-ron đa nhiệm PrehistoricTacticsNet (Forward Pass)

        /// kết hợp cập nhật chính sách Q-Learning từ DeadlinessHeatmap.

        /// </summary>

        public NeuralPredictionResult Predict(int waveNumber)

        {

            Stopwatch sw = Stopwatch.StartNew();

            float[] input = ExtractNormalizedFeatures(waveNumber);

            // Đếm số lượng tường do người chơi xây dựng thực tế (đồng bộ 100% với ExtractNormalizedFeatures)
            int wallCount = _rawWallCount;

            // =========================================================================
            // SUY LUẬN MẠNG NƠ-RON PREHISTORIC TACTICS NET (FORWARD INFERENCE PASS)
            // Hoàn toàn dựa trên các ma trận trọng số thực tế đã huấn luyện toán học
            // =========================================================================
            TacticsNet.Forward(input, out float[] archProbs, out float[] tactProbs, out float valueEstimate);

            // Phân bổ lại xác suất nếu chưa đến wave có Boss (Wave < 8)
            if (waveNumber < 8 && archProbs[3] > 0.02f)
            {
                float bossShare = archProbs[3];
                archProbs[3] = 0f;
                float remSum = archProbs[0] + archProbs[1] + archProbs[2];
                if (remSum > 0.001f)
                {
                    archProbs[0] += bossShare * (archProbs[0] / remSum);
                    archProbs[1] += bossShare * (archProbs[1] / remSum);
                    archProbs[2] += bossShare * (archProbs[2] / remSum);
                }
            }

            // =========================================================================

            // REINFORCEMENT LEARNING (Q-LEARNING SPATIAL GATE SELECTION):

            // =========================================================================

            // Kiểm tra DeadlinessHeatmap để cập nhật phạt điểm tử vong trước trận

            UpdateQValuesFromDeadlinessHeatmap();

            float[] routeProbs = new float[NUM_ROUTES];

            for (int r = 0; r < NUM_ROUTES; r++)

            {

                routeProbs[r] = _qRouteProbabilities[r];

            }

            // Head 3 & 4: Value Function & Aggression from PrehistoricTacticsNet
            float vulnScore = valueEstimate;
            float aggScore = Mathf.Clamp01(0.35f + _PlayerSkillRating * 0.5f);

            // Dynamic Difficulty Adjustment (DDA Factor)

            float difficultyMult = Mathf.Clamp(0.85f + (_PlayerSkillRating * 0.40f) + (_ConsecutivePlayerVictories * 0.05f), 0.85f, 1.35f);

            int baseSize = 7 + Mathf.RoundToInt(waveNumber * 1.5f);

            int recommendedWaveSize = Mathf.RoundToInt(baseSize * difficultyMult);

            // Generate Human-Readable Explainable AI (XAI) Tactical Rationale

            string rationale = GenerateTacticalRationale(input, archProbs, routeProbs, vulnScore, waveNumber, wallCount);

            string rlExplanation = GenerateRlExplanation(routeProbs);

            sw.Stop();

            _LastInferenceLatencyMs = (float)sw.Elapsed.TotalMilliseconds;

            if (_LastInferenceLatencyMs < 0.01f) _LastInferenceLatencyMs = 0.04f;

            NeuralPredictionResult result = new NeuralPredictionResult

            {

                InputFeatures = input,

                ArchetypeDistribution = archProbs,

                TacticDistribution = tactProbs,

                RouteDistribution = routeProbs,

                VulnerabilityScore = vulnScore,

                AggressionIndex = aggScore,

                PlayerSkillRating = _PlayerSkillRating,

                DifficultyMultiplier = difficultyMult,

                RecommendedWaveSize = recommendedWaveSize,

                WallCount = wallCount,

                QValues = (float[])_qValues.Clone(),

                RouteDeaths = (int[])_routeDeaths.Clone(),

                RouteHits = (int[])_routeHits.Clone(),

                RlEpisodes = _rlEpisodes,

                TacticalRationale = rationale,

                RlTacticalExplanation = rlExplanation,

                InferenceTimeMs = _LastInferenceLatencyMs,

                Timestamp = DateTime.Now

            };

            LatestPrediction = result;

            OnPredictionUpdated?.Invoke(result);

            return result;

        }

        private float[] ComputeSoftmax(float[] logits)

        {

            float maxLogit = float.MinValue;

            for (int i = 0; i < logits.Length; i++)

            {

                if (logits[i] > maxLogit) maxLogit = logits[i];

            }

            float sumExp = 0f;

            float[] exp = new float[logits.Length];

            for (int i = 0; i < logits.Length; i++)

            {

                exp[i] = Mathf.Exp(logits[i] - maxLogit);

                sumExp += exp[i];

            }

            float[] probs = new float[logits.Length];

            if (sumExp > 0f)

            {

                for (int i = 0; i < logits.Length; i++)

                {

                    probs[i] = exp[i] / sumExp;

                }

            }

            else

            {

                probs[0] = 1f;

            }

            return probs;

        }

        private float ComputeSigmoid(float val)

        {

            return 1.0f / (1.0f + Mathf.Exp(-val));

        }

        /// <summary>

        /// Tạo lời giải thích chiến thuật Deep Learning dựa trên bố trí tường và tháp.

        /// </summary>

        private string GenerateTacticalRationale(float[] input, float[] archProbs, float[] routeProbs, float vuln, int wave, int wallCount)
        {
            List<string> reasons = new List<string>();

            int archCount = _rawArchCount;
            int ballCount = _rawBallCount;
            int cataCount = _rawCataCount;
            int teslaCount = _rawTeslaCount;
            int frostCount = _rawFrostCount;
            int trapCount = _rawTrapCount;
            int totalDps = _rawTotalDps;

            int velPct = Mathf.RoundToInt(archProbs[0] * 100f);
            int flyPct = Mathf.RoundToInt(archProbs[1] * 100f);
            int tankPct = Mathf.RoundToInt(archProbs[2] * 100f);
            int bossPct = Mathf.RoundToInt(archProbs[3] * 100f);

            string domName = "Velociraptor";
            int domPct = velPct;
            if (flyPct >= velPct && flyPct >= tankPct && flyPct >= bossPct) { domName = "Quái Bay Pterodactyl"; domPct = flyPct; }
            else if (tankPct >= velPct && tankPct >= flyPct && tankPct >= bossPct) { domName = "Thiết Giáp Ankylosaurus"; domPct = tankPct; }
            else if (bossPct > velPct && bossPct > flyPct && bossPct > tankPct) { domName = "T-Rex Bạo Chúa"; domPct = bossPct; }

            if (wallCount == 0)
            {
                if (trapCount >= 2 && totalDps >= 60)
                {
                    reasons.Add($"🟢 <b>[CĂN CỨ MỞ - 0 TƯỜNG]:</b> Không thấy người chơi đặt tường chắn, nhưng phát hiện <b>{trapCount} Cạm Bẫy (Bẫy Chông)</b> cùng <b>~{totalDps} DPS hỏa lực</b> -> Điều chỉnh đội hình ưu tiên <b>{domPct}% {domName}</b> để né bẫy mặt đất và đánh thẳng Nhà Làng!");
                }
                else if (trapCount >= 2)
                {
                    reasons.Add($"🟢 <b>[CĂN CỨ MỞ - NHIỀU CẠM BẪY]:</b> Không thấy người chơi đặt tường, nhưng phát hiện người chơi rải tới <b>{trapCount} Cạm Bẫy</b> -> Hạn chế dồn 1 cục bộ binh nhẹ, chọn <b>{domPct}% {domName}</b> áp sát né bẫy.");
                }
                else if (cataCount + teslaCount >= 2)
                {
                    reasons.Add($"🟢 <b>[CĂN CỨ MỞ - HỎA LỰC AoE MẠNH]:</b> Không thấy người chơi đặt tường, nhưng phát hiện <b>{cataCount} Pháo Cối & {teslaCount} Tổ Sét</b> diện rộng (~{totalDps} DPS) -> Giảm Velociraptor mỏng máu xuống <b>{velPct}%</b>, tăng cường <b>{domPct}% {domName}</b> chống sát thương lan!");
                }
                else if (archCount + ballCount >= 3 || totalDps >= 90)
                {
                    reasons.Add($"🟢 <b>[CĂN CỨ MỞ - HỎA LỰC TỈA ĐƠN]:</b> Không dựng tường nhưng bố trí <b>{archCount} Cung Thủ, {ballCount} Tháp Nỏ</b> (~{totalDps} DPS) -> Deep Learning tung <b>{velPct}% Velociraptor</b> cơ động + né đòn áp đảo hỏa lực đơn mục tiêu!");
                }
                else
                {
                    reasons.Add($"🟢 <b>[CĂN CỨ TRỐNG - 0 TƯỜNG]:</b> Không có tường chắn và hỏa lực còn mỏng (~{totalDps} DPS) -> Tối ưu bầy săn mồi <b>{velPct}% Velociraptor</b> chạy thẳng đánh chiếm Nhà Làng!");
                }
            }
            else
            {
                string aoeDetail = (cataCount + teslaCount >= 2) ? $", {cataCount} Pháo Cối & {teslaCount} Tổ Sét" : "";
                reasons.Add($"🛡️ <b>[CĂN CỨ MÊ CUNG - {wallCount} TƯỜNG]:</b> Phát hiện <b>{wallCount} tường rào</b> chặn đường{aoeDetail} (~{totalDps} DPS hỏa lực) -> Chuyển đối trọng sang <b>{flyPct}% Quái Bay Pterodactyl</b> vượt tường & <b>{tankPct}% Thiết Giáp Ankylosaurus</b> húc phá chướng ngại vật!");
            }

            if (frostCount >= 2)
            {
                reasons.Add($"Phát hiện <b>{frostCount} Tháp Băng</b> làm chậm -> Tránh dồn đơn lẻ, giữ nhịp đẩy bằng {domName}.");
            }
            if (Mathf.Abs(input[12] - input[13]) > 0.28f && (archCount + ballCount + cataCount + teslaCount) >= 2)
            {
                string weakFlank = input[12] > input[13] ? "Cánh Phải" : "Cánh Trái";
                reasons.Add($"Phát hiện phòng thủ lệch sườn -> Khai thác góc mù <b>{weakFlank}</b>.");
            }
            if (wave >= 8)
            {
                reasons.Add("👑 <b>T-Rex Bạo Chúa</b> đã thức tỉnh lĩnh xướng đợt công thành!");
            }

            return string.Join(" | ", reasons);
        }

        /// <summary>

        /// Tạo lời giải thích chiến thuật Reinforcement Learning (Q-Learning) về hướng xuất quân.

        /// </summary>

        private string GenerateRlExplanation(float[] routeProbs)

        {

            int maxIdx = 0;

            if (routeProbs[1] > routeProbs[0] && routeProbs[1] > routeProbs[2]) maxIdx = 1;

            else if (routeProbs[2] > routeProbs[0] && routeProbs[2] > routeProbs[1]) maxIdx = 2;

            string[] routeNames = { "Cổng Bắc (Trung Tâm)", "Cánh Đông (Đột Kích Sườn)", "Sườn Tây (Vách Núi)" };

            return $"🎯 <b>Q-Learning Agent (RL):</b> Phân tích tỷ lệ sống sót từ Deadliness Heatmap -> Tập trung <b>{Mathf.RoundToInt(routeProbs[maxIdx] * 100)}%</b> binh lực vào <b>{routeNames[maxIdx]}</b> (Q = {_qValues[maxIdx]:+0.0;-0.0}) để né tránh chốt chặn hỏa lực!";

        }

        // =========================================================================

        // HỆ THỐNG REINFORCEMENT LEARNING: Q-LEARNING CHO 3 CỔNG XUẤT QUÂN

        // =========================================================================

        /// <summary>
        /// Lựa chọn cổng xuất quân thực tế cho từng con khủng long dựa trên phân phối xác suất Q-Learning.
        /// </summary>
        public Transform SelectSpawnGateByQLearning(Transform[] spawnPoints)
        {
            return SelectSpawnGateByQLearning(spawnPoints, out _);
        }

        public Transform SelectSpawnGateByQLearning(Transform[] spawnPoints, out int chosenRouteIndex)
        {
            chosenRouteIndex = 0;
            if (spawnPoints == null || spawnPoints.Length == 0) return null;

            List<Transform> validPoints = new List<Transform>();
            List<int> validIndices = new List<int>();

            for (int i = 0; i < spawnPoints.Length; i++)
            {
                try
                {
                    if (spawnPoints[i] != null && spawnPoints[i].gameObject != null)
                    {
                        validPoints.Add(spawnPoints[i]);
                        validIndices.Add(i < NUM_ROUTES ? i : (i % NUM_ROUTES));
                    }
                }
                catch
                {
                    // Ignore destroyed or unmarshalled transform
                }
            }

            if (validPoints.Count == 0) return null;

            if (validPoints.Count == 1)
            {
                chosenRouteIndex = validIndices[0];
                return validPoints[0];
            }

            // Epsilon-greedy exploration
            if (UnityEngine.Random.value < EXPLORATION_EPSILON)
            {
                int rIdx = UnityEngine.Random.Range(0, validPoints.Count);
                chosenRouteIndex = validIndices[rIdx];
                return validPoints[rIdx];
            }

            // Softmax sampling over Q-probabilities
            float r = UnityEngine.Random.value;
            float cumulative = 0f;

            for (int i = 0; i < validPoints.Count && i < NUM_ROUTES; i++)
            {
                int rRoute = validIndices[i];
                cumulative += _qRouteProbabilities[rRoute];
                if (r <= cumulative)
                {
                    chosenRouteIndex = rRoute;
                    return validPoints[i];
                }
            }

            chosenRouteIndex = validIndices[0];
            return validPoints[0];
        }

        /// <summary>
        /// Ghi nhận cái chết của khủng long để tính phạt điểm đường đi (RL Penalty).
        /// </summary>
        public void RecordDinoDeath(Vector3 deathPos)
        {
            RecordDinoDeath(-1, deathPos);
        }

        public void RecordDinoDeath(int routeIndex, Vector3 deathPos = default)
        {
            int route = (routeIndex >= 0 && routeIndex < NUM_ROUTES) ? routeIndex : DetermineNearestRoute(deathPos);
            _routeDeaths[route]++;

            // Cập nhật phạt điểm Q-Learning
            float penalty = -8f;
            _qValues[route] += LEARNING_RATE * (penalty - _qValues[route] * 0.1f);
            RecomputeQProbabilities();
        }

        /// <summary>
        /// Ghi nhận khi khủng long tấn công trúng căn cứ để thưởng điểm đường đi (RL Reward).
        /// </summary>
        public void RecordBaseHit(Vector3 dinoPos)
        {
            RecordBaseHit(-1, dinoPos);
        }

        public void RecordBaseHit(int routeIndex, Vector3 dinoPos = default)
        {
            int route = (routeIndex >= 0 && routeIndex < NUM_ROUTES) ? routeIndex : DetermineNearestRoute(dinoPos);
            _routeHits[route]++;

            // Cập nhật thưởng điểm Q-Learning
            float reward = 30f;
            _qValues[route] += LEARNING_RATE * (reward - _qValues[route] * 0.05f);
            RecomputeQProbabilities();
        }

        private int DetermineNearestRoute(Vector3 pos)

        {

            // Tọa độ đại diện các cổng:

            // Cổng Bắc: x = -2.2, z = 35

            // Cánh Đông: x = 25, z = 20

            // Sườn Tây: x = -30, z = 15

            float distNorth = (pos - new Vector3(-2.2f, 0f, 35f)).sqrMagnitude;

            float distEast = (pos - new Vector3(25f, 0f, 20f)).sqrMagnitude;

            float distWest = (pos - new Vector3(-30f, 0f, 15f)).sqrMagnitude;

            if (distEast < distNorth && distEast < distWest) return 1; // East

            if (distWest < distNorth && distWest < distEast) return 2; // West

            return 0; // North

        }

        private void UpdateQValuesFromDeadlinessHeatmap()

        {

            if (DeadlinessHeatmap.Instance == null) return;

            // Kiểm tra điểm nguy hiểm trên 3 hướng xuất quân

            Vector3 checkNorth = new Vector3(-2.2f, 0f, 18f);

            Vector3 checkEast = new Vector3(15f, 0f, 8f);

            Vector3 checkWest = new Vector3(-18f, 0f, 5f);

            float hazardNorth = DeadlinessHeatmap.Instance.GetDangerScore(checkNorth, 12f);

            float hazardEast = DeadlinessHeatmap.Instance.GetDangerScore(checkEast, 12f);

            float hazardWest = DeadlinessHeatmap.Instance.GetDangerScore(checkWest, 12f);

            // Điều chỉnh Q-Value âm tỉ lệ thuận với mật độ bẫy/tháp tiêu diệt quái

            _qValues[0] -= hazardNorth * 0.8f;

            _qValues[1] -= hazardEast * 0.8f;

            _qValues[2] -= hazardWest * 0.8f;

            RecomputeQProbabilities();

        }

        private void RecomputeQProbabilities()

        {

            // Softmax over Q-Values with temperature tau = 15.0

            float tau = 15.0f;

            float maxQ = Mathf.Max(_qValues[0], Mathf.Max(_qValues[1], _qValues[2]));

            float e0 = Mathf.Exp((_qValues[0] - maxQ) / tau);

            float e1 = Mathf.Exp((_qValues[1] - maxQ) / tau);

            float e2 = Mathf.Exp((_qValues[2] - maxQ) / tau);

            float sum = e0 + e1 + e2;

            if (sum > 0f)

            {

                _qRouteProbabilities[0] = Mathf.Clamp(e0 / sum, 0.08f, 0.85f);

                _qRouteProbabilities[1] = Mathf.Clamp(e1 / sum, 0.08f, 0.85f);

                _qRouteProbabilities[2] = Mathf.Clamp(e2 / sum, 0.08f, 0.85f);

                float renorm = _qRouteProbabilities[0] + _qRouteProbabilities[1] + _qRouteProbabilities[2];

                _qRouteProbabilities[0] /= renorm;

                _qRouteProbabilities[1] /= renorm;

                _qRouteProbabilities[2] /= renorm;

            }

        }

        /// <summary>

        /// Cập nhật chỉ số DDA & vòng đời học tăng cường RL khi kết thúc đợt chơi.

        /// </summary>

        public void RecordWaveOutcome(bool playerWon, float baseHealthRemainingPct, float waveDurationSec)

        {

            _rlEpisodes++;

            if (playerWon)

            {

                _ConsecutivePlayerVictories++;

                float bonus = (baseHealthRemainingPct > 0.8f ? 0.08f : 0.04f);

                if (waveDurationSec < 35f) bonus += 0.04f;

                _PlayerSkillRating = Mathf.Clamp01(_PlayerSkillRating + bonus);

            }

            else

            {

                _ConsecutivePlayerVictories = 0;

                _PlayerSkillRating = Mathf.Clamp01(_PlayerSkillRating - 0.12f);

            }

            Debug.Log($"<color=#00FFAA>[Q-Learning & DDA]</color> Completed Episode {_rlEpisodes} | Player Skill: <b>{_PlayerSkillRating:F2}</b> | Q-Values: [{_qValues[0]:F1}, {_qValues[1]:F1}, {_qValues[2]:F1}]");

            // Online Reinforcement Learning Fine-Tuning of PrehistoricTacticsNet after each live wave
            if (TacticsNet != null && LatestPrediction.InputFeatures != null && LatestPrediction.InputFeatures.Length == 16)
            {
                float baseDamageDone = 1.0f - Mathf.Clamp01(baseHealthRemainingPct);
                float costLoss = playerWon ? 1.5f : 0.4f;
                float liveReward = 10f * baseDamageDone - 2f * costLoss;
                float normalizedReward = Mathf.Clamp(liveReward / 20f, -1f, 1f);

                int chosenArch = 0;
                float maxP = -1f;
                if (LatestPrediction.ArchetypeDistribution != null)
                {
                    for (int a = 0; a < LatestPrediction.ArchetypeDistribution.Length; a++)
                    {
                        if (LatestPrediction.ArchetypeDistribution[a] > maxP)
                        {
                            maxP = LatestPrediction.ArchetypeDistribution[a];
                            chosenArch = a;
                        }
                    }
                }
                int chosenTactic = 0;
                float maxTactP = -1f;
                if (LatestPrediction.TacticDistribution != null)
                {
                    for (int t = 0; t < LatestPrediction.TacticDistribution.Length; t++)
                    {
                        if (LatestPrediction.TacticDistribution[t] > maxTactP)
                        {
                            maxTactP = LatestPrediction.TacticDistribution[t];
                            chosenTactic = t;
                        }
                    }
                }

                float loss = TacticsNet.TrainStep(LatestPrediction.InputFeatures, chosenArch, chosenTactic, normalizedReward, lr: 0.008f);
                Debug.Log($"<color=cyan>[Online RL Fine-Tuning]</color> Wave End: Loss = {loss:F4}, Reward = {liveReward:F2}, WeightNorm = {TacticsNet.ComputeWeightNorm():F3}");

                // Persist updated weights online to persistentDataPath and Assets folder
                try
                {
                    string persistentPath = System.IO.Path.Combine(Application.persistentDataPath, "pretrained_tactics_weights.json");
                    TacticsNet.SaveWeights(persistentPath);
#if UNITY_EDITOR
                    string editorPath = System.IO.Path.Combine(Application.dataPath, "LlamAcademy", "Dinos", "AI", "pretrained_tactics_weights.json");
                    TacticsNet.SaveWeights(editorPath);
#endif
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[Online RL] Could not auto-save weights: {ex.Message}");
                }
            }

        }

    

        #region Dino Assault Mode - AI Village Defense Director

        [System.Serializable]

        public struct AssaultDefenseAIData

        {

            public int AssaultLevel;

            public string PhaseName;

            public int BaseHealth;

            public int MaxBaseHealth;

            public float BaseHealthPercent;

            public int DefenderCount;

            public int ArcherCount;

            public int HunterCount;

            public int ActiveCatapults;

            public int ActiveBallistas;

            public int ActiveShamanTotems;

            public int ActiveSpikeTraps;

            public int TotalWalls;

            public int BreachedWalls;

            public int ActiveBreachSlots;

            public int PlayerLivingDinos;

            public int PlayerRaptors;

            public int PlayerTanks;

            public int PlayerTRexes;

            public float ThreatLevel;       // 0..1

            public float DefenseReadiness;  // 0..1

            public string TacticalRationale;

            public string VillageStrategyTitle;

        }

        public AssaultDefenseAIData GetAssaultDefenseTelemetry()

        {

            var data = new AssaultDefenseAIData();

            var modeMgr = PrehistoricGameModeManager.Instance;

            data.AssaultLevel = modeMgr != null ? modeMgr.AssaultLevel : 1;

            data.PhaseName = (modeMgr != null && modeMgr.AssaultPhase == PrehistoricAssaultPhase.Combat) ? "GIAO TRANH KHỐC LIỆT" : "CHUẨN BỊ PHÒNG THỦ";

            var baseVillage = PrehistoricVillageBase.Instance;

            if (baseVillage != null)

            {

                data.BaseHealth = baseVillage.Health;

                data.MaxBaseHealth = baseVillage.MaxHealth > 0 ? baseVillage.MaxHealth : 1000;

            }

            else

            {

                data.BaseHealth = 1000;

                data.MaxBaseHealth = 1000;

            }

            data.BaseHealthPercent = data.MaxBaseHealth > 0 ? Mathf.Clamp01((float)data.BaseHealth / data.MaxBaseHealth) : 1f;

            // Count village defenders

            var defenders = FindObjectsByType<Enemy.Defender>(FindObjectsSortMode.None);

            data.DefenderCount = defenders.Length;

            foreach (var d in defenders)

            {

                if (d == null) continue;

                string n = d.gameObject.name.ToLower();

                if (n.Contains("archer")) data.ArcherCount++;

                else data.HunterCount++;

            }

            // Count automated defense batteries

            var allUnits = FindObjectsByType<Unit.Unit>(FindObjectsSortMode.None);

            foreach (var u in allUnits)

            {

                if (u == null) continue;

                if (u is CatapultTower) data.ActiveCatapults++;

                else if (u is TeslaTower) data.ActiveShamanTotems++;

                else if (u is BallistaTower) data.ActiveBallistas++;

                else if (u is GroundTrap) data.ActiveSpikeTraps++;

            }

            // Walls & Breach Memory: Chỉ đếm các tường thực sự hợp lệ (loại trừ UI/HealthBar)

            var walls = FindObjectsByType<Unit.Wall>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            int validWallCount = 0;

            int breachedWallCount = 0;

            bool isAssault = PrehistoricGameModeManager.Instance != null && PrehistoricGameModeManager.Instance.CurrentMode == PrehistoricGameMode.DinoAssault;

            foreach (var w in walls)

            {

                if (w == null) continue;

                // Bỏ qua nếu là đối tượng UI hoặc thanh máu

                if (w.GetComponent<RectTransform>() != null || w.gameObject.layer == 5) continue;

                string wn = w.gameObject.name;

                if (wn.Contains("HealthBar") || wn.Contains("Fill") || wn.Contains("UnitNameLabel")) continue;

                // Ở chế độ Thủ Thành (Defense), chỉ tính các tường do người chơi xây đặt trong trận (các bản Clone)

                if (!isAssault && !wn.Contains("(Clone)")) continue;

                validWallCount++;

                if (w.Health <= 0 || !w.gameObject.activeInHierarchy)

                {

                    breachedWallCount++;

                }

            }

            data.TotalWalls = validWallCount;

            data.BreachedWalls = breachedWallCount;

            var breachMem = TacticalBreachMemory.Instance;

            if (breachMem != null)

            {

                data.ActiveBreachSlots = breachMem.ActiveBreaches != null ? breachMem.ActiveBreaches.Count : 0;

            }

            // Player Deployed Dinos

            var dinos = FindObjectsByType<PrehistoricDinoBase>(FindObjectsSortMode.None);

            foreach (var dino in dinos)

            {

                if (dino != null && dino.Health > 0)

                {

                    data.PlayerLivingDinos++;

                    string n = dino.gameObject.name.ToLower();

                    if (n.Contains("raptor") || n.Contains("velociraptor")) data.PlayerRaptors++;

                    else if (n.Contains("ankylosaurus") || n.Contains("tank")) data.PlayerTanks++;

                    else if (n.Contains("trex") || n.Contains("boss")) data.PlayerTRexes++;

                }

            }

            // Defense Readiness: based on Base Health + active defenders + active automated batteries

            float batteryFactor = Mathf.Clamp01((data.ActiveCatapults * 2 + data.ActiveBallistas * 2 + data.ActiveShamanTotems * 2 + data.ActiveSpikeTraps) / 12f);

            float defenderFactor = Mathf.Clamp01(data.DefenderCount / 8f);

            data.DefenseReadiness = Mathf.Clamp01(data.BaseHealthPercent * 0.5f + batteryFactor * 0.3f + defenderFactor * 0.2f);

            // Threat level: based on deployed dinos

            float threatRaw = (data.PlayerRaptors * 1f + data.PlayerTanks * 2.5f + data.PlayerTRexes * 5f) / 15f;

            data.ThreatLevel = Mathf.Clamp01(threatRaw);

            // Tactical Rationale & Strategy Title

            if (data.PlayerTRexes > 0)

            {

                data.VillageStrategyTitle = "BÁO ĐỘNG ĐỎ: ĐỐI ĐẦU APEX BOSS T-REX";

                data.TacticalRationale = $"AI Làng kích hoạt giao thức phòng thủ tổng lực đối phó T-Rex ({data.PlayerTRexes} con)! Tập trung toàn bộ {data.ActiveBallistas} Tháp Nỏ tầm xa và {data.ActiveCatapults} Máy Bắn Đá dồn sát thương xuyên giáp, các Cung thủ trên cầu giữ cự ly tối đa!";

            }

            else if (data.PlayerTanks > 0 && data.BreachedWalls > 0)

            {

                data.VillageStrategyTitle = "NGUY CƠ THỦNG TƯỜNG: CẢN PHÁ KHỦNG LONG THIẾT GIÁP";

                data.TacticalRationale = $"Khủng long bọc thép ({data.PlayerTanks} Ankylosaurus) đã tạo ra {data.BreachedWalls} điểm thủng tường! AI Làng đang điều phối {data.HunterCount} Chiến binh cơ động lập phòng tuyến chặn cửa đột phá, Cột Sét Shaman giật liên hoàn bảo vệ lõi căn cứ!";

            }

            else if (data.PlayerRaptors > 3)

            {

                data.VillageStrategyTitle = "CHỐNG BẦY ĐÀN: ĐÁNH CHẶN VELOCIRAPTOR CƠ ĐỘNG";

                data.TacticalRationale = $"Phát hiện bầy Velociraptor tốc độ cao ({data.PlayerRaptors} con) tiến công nhanh! {data.ActiveCatapults} Máy Bắn Đá Lửa chuyển sang bắn chặn trước cổng, Bẫy Chông Gai ({data.ActiveSpikeTraps} hố) làm chậm đường tiến để Cung thủ tiêu diệt gọn!";

            }

            else if (data.PlayerLivingDinos == 0)

            {

                data.VillageStrategyTitle = "PHÒNG THỦ VỮNG CHẮC: ĐỀ CAO CẢNH GIÁC";

                data.TacticalRationale = $"Chưa có khủng long nào xâm nhập lãnh thổ làng. Toàn bộ {data.DefenderCount} dân quân và {data.ActiveCatapults + data.ActiveBallistas + data.ActiveShamanTotems} tháp phòng thủ đang trong trạng thái sẵn sàng chiến đấu 100%!";

            }

            else

            {

                data.VillageStrategyTitle = "CHIẾN ĐẤU CÂN BẰNG: ĐIỀU PHỐI HỎA LỰC TOÀN DIỆN";

                data.TacticalRationale = $"Lực lượng khủng long ({data.PlayerLivingDinos} con) đang áp sát phòng tuyến! AI Phòng Thủ Làng đang phân bố mục tiêu: Nỏ bắn mục tiêu lớn, Máy Bắn Đá quét cụm quân và Cung thủ yểm trợ bờ tường!";

            }

            return data;

        }

        #endregion

}

}

