using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using LlamAcademy.Dinos.Player;
using LlamAcademy.Dinos.RoundManagement;
using LlamAcademy.Dinos.Unit;
using UnityEngine;
using UnityEngine.Networking;

namespace LlamAcademy.Dinos.Cloud
{
    /// <summary>
    /// Connects Unity to the containerized IO Cloud & Deep Learning AI Director Backend.
    /// Smart Endpoint Resolution (PC .exe & Android .apk):
    /// 1. User-configured URL saved in PlayerPrefs (editable in-game at runtime).
    /// 2. Embedded Public HTTPS Cloud URL from Resources/IOCloudConfig.json (works on Android 4G/5G & remote PCs).
    /// 3. Local Docker container fallback (http://localhost:8000) on PC/Editor.
    /// Handles real-time telemetry streaming, remote neural inference, persistent Cloud Save/Load,
    /// global Leaderboard, and Live-Ops remote config.
    /// </summary>
    public class IOCloudManager : MonoBehaviour
    {
        public static IOCloudManager Instance { get; private set; }

        private const string PrefCloudUrlKey = "IOCloud_BaseUrl";
        private const string PrefAccountUsernameKey = "IOCloud_Account_Username";
        private const string PrefAccountDisplayNameKey = "IOCloud_Account_DisplayName";
        private const string PrefHasEverLoggedInKey = "IOCloud_HasEverLoggedIn";
        private const string ResourceConfigName = "IOCloudConfig";

        [Header("IO Cloud Service Configuration")]
        [SerializeField] private string CloudBaseUrl = "https://io-cloud-ai-backend-production.up.railway.app";
        [SerializeField] private string PublicCloudFallbackUrl = "https://io-cloud-ai-backend-production.up.railway.app";
        [SerializeField] private float TimeoutSeconds = 3.5f;
        [SerializeField] private float CloudHttpsWakeupTimeout = 15.0f;
        [SerializeField] private bool EnableCloudAiPrediction = true;

        [Header("Cloud State")]
        public bool IsCloudConnected { get; private set; } = false;
        public string LastTacticalRationale { get; private set; } = "Local AI Director standby.";
        public float LastVulnerabilityScore { get; private set; } = 0.5f;
        public string ActiveEventName { get; private set; } = "";
        public string LastSyncMessage { get; private set; } = "";
        public RemoteConfigResponse CurrentRemoteConfig { get; private set; }

        [Header("Cloud Account (Cross-Device Sync)")]
        public string CurrentUsername { get; private set; } = "";
        public string CurrentDisplayName { get; private set; } = "";
        public bool IsLoggedIn => !string.IsNullOrEmpty(CurrentUsername);
        public string ActivePlayerId => IsLoggedIn ? CurrentUsername : SystemInfo.deviceUniqueIdentifier;
        public string ActivePlayerDisplayName => IsLoggedIn
            ? CurrentDisplayName
            : (Save.PrehistoricSaveManager.Instance != null ? Save.PrehistoricSaveManager.Instance.CurrentData.PlayerChiefName : "Tù Trưởng Tiền Sử");

        public bool NeedsFirstRunLoginPrompt
        {
            get => PlayerPrefs.GetInt(PrefHasEverLoggedInKey, 0) == 0 && !IsLoggedIn;
            set
            {
                PlayerPrefs.SetInt(PrefHasEverLoggedInKey, value ? 0 : 1);
                PlayerPrefs.Save();
            }
        }

        public void MarkHasLoggedIn()
        {
            PlayerPrefs.SetInt(PrefHasEverLoggedInKey, 1);
            PlayerPrefs.Save();
        }

        public void SkipFirstRunLoginPrompt()
        {
            PlayerPrefs.SetInt(PrefHasEverLoggedInKey, 1);
            PlayerPrefs.Save();
        }

        public event Action<bool> OnCloudStatusChanged;
        public event Action<bool, string> OnAccountStateChanged;
        public event Action<DeepLearningWaveResponse> OnDeepLearningWaveReceived;
        public event Action<CloudSaveResponse> OnCloudSaveLoaded;
        public Func<(string playerName, int coins, int highestWave, string mode)> OnCollectSaveSnapshot;

        [Header("Cloud HUD Status")]
        [SerializeField] private bool ShowCloudBadge = true;

        private bool _isPanelExpanded = false;
        public bool IsPanelExpanded => _isPanelExpanded;
        private bool _isConnecting = false;
        private int _accountEpoch = 0;
        private string _editableUrl = "";
        private string _localDockerUrl = "http://localhost:8000";
        private readonly List<LeaderboardEntry> _cachedLeaderboard = new();
        public IReadOnlyList<LeaderboardEntry> CachedLeaderboard => _cachedLeaderboard;

        private GUIStyle _cloudStatusStyle;
        private GUIStyle _cloudSubStyle;
        private GUIStyle _cloudRationaleStyle;

        public string ActiveCloudBaseUrl => string.IsNullOrWhiteSpace(CloudBaseUrl)
            ? _localDockerUrl
            : CloudBaseUrl.Trim().TrimEnd('/');

        public bool IsUsingPublicHttpsCloud => ActiveCloudBaseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

        private struct PendingHostConfig
        {
            public bool HasData;
            public string CloudBaseUrl;
            public string PublicCloudFallbackUrl;
            public float TimeoutSeconds;
            public float CloudHttpsWakeupTimeout;
            public bool EnableCloudAiPrediction;
            public bool ShowCloudBadge;
        }
        private static PendingHostConfig _pendingHostConfig;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            _pendingHostConfig = default;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // Chỉ hủy component IOCloudManager trùng lặp, KHÔNG hủy gameObject dùng chung ([Prehistoric TD Systems])!
                Destroy(this);
                return;
            }

            // Nếu IOCloudManager đang nằm chung trên GameObject hệ thống cảnh ([Prehistoric TD Systems]),
            // tách riêng ra GameObject [IOCloudManager] độc lập để DontDestroyOnLoad không kéo theo TowerPlacer / GameplayManager qua các scene!
            if (GetComponents<MonoBehaviour>().Length > 1)
            {
                _pendingHostConfig = new PendingHostConfig
                {
                    HasData = true,
                    CloudBaseUrl = CloudBaseUrl,
                    PublicCloudFallbackUrl = PublicCloudFallbackUrl,
                    TimeoutSeconds = TimeoutSeconds,
                    CloudHttpsWakeupTimeout = CloudHttpsWakeupTimeout,
                    EnableCloudAiPrediction = EnableCloudAiPrediction,
                    ShowCloudBadge = ShowCloudBadge
                };
                GameObject dedicatedHost = new GameObject("[IOCloudManager]");
                DontDestroyOnLoad(dedicatedHost);
                dedicatedHost.AddComponent<IOCloudManager>();
                Destroy(this);
                return;
            }

            if (_pendingHostConfig.HasData)
            {
                CloudBaseUrl = _pendingHostConfig.CloudBaseUrl;
                PublicCloudFallbackUrl = _pendingHostConfig.PublicCloudFallbackUrl;
                TimeoutSeconds = _pendingHostConfig.TimeoutSeconds;
                CloudHttpsWakeupTimeout = _pendingHostConfig.CloudHttpsWakeupTimeout;
                EnableCloudAiPrediction = _pendingHostConfig.EnableCloudAiPrediction;
                ShowCloudBadge = _pendingHostConfig.ShowCloudBadge;
                _pendingHostConfig = default;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            LoadEmbeddedConfig();

            string savedUrl = PlayerPrefs.GetString(PrefCloudUrlKey, "");
            if (!string.IsNullOrWhiteSpace(savedUrl))
            {
                CloudBaseUrl = NormalizeUrl(savedUrl);
            }
            else if (!string.IsNullOrWhiteSpace(PublicCloudFallbackUrl))
            {
                CloudBaseUrl = NormalizeUrl(PublicCloudFallbackUrl);
            }
            else
            {
                CloudBaseUrl = _localDockerUrl;
            }
            _editableUrl = ActiveCloudBaseUrl;

            CurrentUsername = PlayerPrefs.GetString(PrefAccountUsernameKey, "");
            CurrentDisplayName = PlayerPrefs.GetString(PrefAccountDisplayNameKey, "");
        }

        private void LoadEmbeddedConfig()
        {
            TextAsset cfgAsset = Resources.Load<TextAsset>(ResourceConfigName);
            if (cfgAsset == null || string.IsNullOrWhiteSpace(cfgAsset.text)) return;

            try
            {
                IOCloudEmbeddedConfig cfg = JsonUtility.FromJson<IOCloudEmbeddedConfig>(cfgAsset.text);
                if (cfg != null)
                {
                    if (!string.IsNullOrWhiteSpace(cfg.publicCloudUrl))
                    {
                        PublicCloudFallbackUrl = NormalizeUrl(cfg.publicCloudUrl);
                    }
                    if (!string.IsNullOrWhiteSpace(cfg.localDockerUrl))
                    {
                        _localDockerUrl = NormalizeUrl(cfg.localDockerUrl);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[IO Cloud] Could not parse Resources/{ResourceConfigName}.json: {ex.Message}");
            }
        }

        public static bool IsLocalUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return true;
            string lower = url.ToLowerInvariant();
            return lower.Contains("localhost") || lower.Contains("127.0.0.1") || lower.Contains("0.0.0.0");
        }

        private static string NormalizeUrl(string raw)
        {
            return string.IsNullOrWhiteSpace(raw) ? "" : raw.Trim().TrimEnd('/');
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Start()
        {
            StartCoroutine(CheckCloudLiveness());
        }

        /// <summary>
        /// Updates the target Cloud/Docker endpoint URL (persisted across sessions for Android APK & PC).
        /// </summary>
        public void SetCloudBaseUrl(string newUrl, bool reconnectImmediately = true)
        {
            string normalized = NormalizeUrl(newUrl);
            if (string.IsNullOrEmpty(normalized)) return;

            CloudBaseUrl = normalized;
            _editableUrl = CloudBaseUrl;
            PlayerPrefs.SetString(PrefCloudUrlKey, CloudBaseUrl);
            PlayerPrefs.Save();

            if (reconnectImmediately)
            {
                StartCoroutine(CheckCloudLiveness());
            }
        }

        public void ResetToDefaultUrl(bool reconnectImmediately = true)
        {
            PlayerPrefs.DeleteKey(PrefCloudUrlKey);
            PlayerPrefs.Save();
            LoadEmbeddedConfig();

            CloudBaseUrl = !string.IsNullOrWhiteSpace(PublicCloudFallbackUrl)
                ? PublicCloudFallbackUrl
                : _localDockerUrl;
            _editableUrl = CloudBaseUrl;

            if (reconnectImmediately)
            {
                StartCoroutine(CheckCloudLiveness());
            }
        }

        public IEnumerator CheckCloudLiveness()
        {
            if (_isConnecting) yield break;
            _isConnecting = true;

            try
            {
                string primaryUrl = ActiveCloudBaseUrl;
                bool connected = false;
                yield return ProbeHealthEndpoint(primaryUrl, ok => connected = ok);

                // Auto-recovery 1: If primary URL failed and it was localhost, try PublicCloudFallbackUrl immediately!
                if (!connected && IsLocalUrl(primaryUrl) && !string.IsNullOrWhiteSpace(PublicCloudFallbackUrl) &&
                    !string.Equals(primaryUrl, PublicCloudFallbackUrl, StringComparison.OrdinalIgnoreCase))
                {
                    Debug.Log($"[IO Cloud] Local endpoint ({primaryUrl}) offline. Auto-testing Public Cloud ({PublicCloudFallbackUrl})...");
                    bool publicOk = false;
                    yield return ProbeHealthEndpoint(PublicCloudFallbackUrl, ok => publicOk = ok);
                    if (publicOk)
                    {
                        CloudBaseUrl = PublicCloudFallbackUrl;
                        _editableUrl = PublicCloudFallbackUrl;
                        connected = true;
                        PlayerPrefs.SetString(PrefCloudUrlKey, CloudBaseUrl);
                        PlayerPrefs.Save();
                        Debug.Log($"<color=green>[IO Cloud]</color> Auto-switched to active Public Cloud Backend: {CloudBaseUrl}");
                    }
                }
                // Auto-recovery 2: If public/custom URL isn't reachable on PC/Editor, fallback seamlessly to local Docker :8000
                else if (!connected && !Mobile.MobileUIHelper.IsMobile &&
                    !string.Equals(primaryUrl, _localDockerUrl, StringComparison.OrdinalIgnoreCase))
                {
                    bool localOk = false;
                    yield return ProbeHealthEndpoint(_localDockerUrl, ok => localOk = ok);
                    if (localOk)
                    {
                        CloudBaseUrl = _localDockerUrl;
                        _editableUrl = _localDockerUrl;
                        connected = true;
                        PlayerPrefs.SetString(PrefCloudUrlKey, CloudBaseUrl);
                        PlayerPrefs.Save();
                        Debug.Log($"<color=green>[IO Cloud]</color> Switched to local Docker: {CloudBaseUrl}");
                    }
                }

                bool prev = IsCloudConnected;
                IsCloudConnected = connected;

                if (IsCloudConnected != prev)
                {
                    OnCloudStatusChanged?.Invoke(IsCloudConnected);
                }

                if (IsCloudConnected)
                {
                    LastSyncMessage = $"Đã kết nối {ActiveCloudBaseUrl}";
                    Debug.Log($"<color=green>[IO Cloud]</color> Successfully connected to IO Cloud Backend at {ActiveCloudBaseUrl}!");
                    StartCoroutine(FetchRemoteConfigRoutine());
                    StartCoroutine(FetchLeaderboardRoutine(10));

                    // Tự động đồng bộ và tải bản lưu mới nhất từ Cloud nếu người chơi đã đăng nhập tài khoản
                    if (IsLoggedIn)
                    {
                        LoadProgressFromCloud();
                    }
                }
                else
                {
                    LastSyncMessage = Mobile.MobileUIHelper.IsMobile && !IsUsingPublicHttpsCloud && ActiveCloudBaseUrl.Contains("localhost")
                        ? "Đang dùng localhost trên Mobile - hãy nhập IP Wi-Fi PC hoặc Cloud URL."
                        : "Offline - đang dùng AI On-Device dự phòng.";
                    Debug.LogWarning($"<color=yellow>[IO Cloud]</color> Cloud backend offline ({ActiveCloudBaseUrl}). Seamlessly falling back to onboard AI Director.");
                }
            }
            finally
            {
                _isConnecting = false;
            }
        }

        private IEnumerator ProbeHealthEndpoint(string baseUrl, Action<bool> resultCallback)
        {
            string url = $"{baseUrl}/health";
            bool isHttps = baseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
            int timeoutSec = Mathf.CeilToInt(isHttps ? CloudHttpsWakeupTimeout : TimeoutSeconds);

            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = timeoutSec;
                yield return req.SendWebRequest();
                resultCallback?.Invoke(req.result == UnityWebRequest.Result.Success);
            }
        }

        /// <summary>
        /// Collects real-time telemetry, logs it to IO Cloud analytics, and requests counter-wave prediction.
        /// </summary>
        public void RequestDeepLearningWave(int roundNumber, Action<DeepLearningWaveResponse> callback = null)
        {
            if (!EnableCloudAiPrediction || !IsCloudConnected)
            {
                DeepLearningWaveResponse localResp = GenerateLocalNeuralHeuristics(roundNumber);
                LastTacticalRationale = localResp.tactical_rationale;
                LastVulnerabilityScore = localResp.vulnerability_score;
                OnDeepLearningWaveReceived?.Invoke(localResp);
                callback?.Invoke(localResp);
                return;
            }

            TelemetryPayload payload = BuildCurrentTelemetryPayload(roundNumber);
            StartCoroutine(PostTelemetryRoutine(payload));
            StartCoroutine(PostPredictWaveRoutine(payload, callback));
        }

        private TelemetryPayload BuildCurrentTelemetryPayload(int roundNumber)
        {
            int watchtowers = FindObjectsByType<ArcherTower>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
            int ballistas = FindObjectsByType<BallistaTower>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
            int catapults = FindObjectsByType<CatapultTower>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
            int shamans = FindObjectsByType<TeslaTower>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
            int tarpits = FindObjectsByType<FrostTower>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
            int spiketraps = FindObjectsByType<GroundTrap>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
            int defenders = FindObjectsByType<Enemy.Defender>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;

            bool isAssault = PrehistoricGameModeManager.Instance != null &&
                             PrehistoricGameModeManager.Instance.CurrentMode == PrehistoricGameMode.DinoAssault;
            int barricades = 0;
            var allWalls = FindObjectsByType<Wall>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allWalls.Length; i++)
            {
                if (allWalls[i] == null || !allWalls[i].gameObject.activeInHierarchy || allWalls[i].Health <= 0) continue;
                if (!isAssault && !allWalls[i].gameObject.name.Contains("(Clone)")) continue;
                barricades++;
            }

            int currentGold = isAssault && DinoSpawner.Instance != null
                ? DinoSpawner.Instance.ResourcesToSpend
                : (TowerPlacer.Instance != null ? TowerPlacer.Instance.Gold : 200);

            int baseHp = 100;
            if (isAssault && PrehistoricGameModeManager.Instance?.VillageBase != null)
            {
                var vb = PrehistoricGameModeManager.Instance.VillageBase;
                if (vb.MaxHealth > 0) baseHp = Mathf.Clamp(Mathf.RoundToInt((float)vb.Health / vb.MaxHealth * 100f), 0, 100);
            }
            else if (PrehistoricGameplayManager.Instance != null && PrehistoricGameplayManager.Instance.MaxBaseHealth > 0)
            {
                baseHp = Mathf.Clamp(Mathf.RoundToInt(
                    (float)PrehistoricGameplayManager.Instance.CurrentBaseHealth / PrehistoricGameplayManager.Instance.MaxBaseHealth * 100f), 0, 100);
            }

            return new TelemetryPayload
            {
                player_id = ActivePlayerId,
                round = Mathf.Max(1, roundNumber),
                gold = Mathf.Max(0, currentGold),
                base_hp = baseHp,
                game_mode = isAssault ? "DinoAssault" : "TowerDefense",
                watchtowers = watchtowers,
                ballistas = ballistas,
                catapults = catapults,
                shamans = shamans,
                tarpits = tarpits,
                spiketraps = spiketraps,
                barricades = barricades,
                defenders = defenders,
                avg_survival_sec = 8.5f,
                defense_density = Mathf.Clamp(barricades + spiketraps + tarpits + shamans + defenders, 0, 20) / 2.0f
            };
        }

        private DeepLearningWaveResponse GenerateLocalNeuralHeuristics(int roundNumber)
        {
            var pred = AI.PrehistoricNeuralDirector.Instance.Predict(roundNumber);
            return new DeepLearningWaveResponse
            {
                model_type = "PrehistoricTacticsNet (On-Device Neural Engine)",
                device = "Local_CPU",
                recommended_wave_size = pred.RecommendedWaveSize,
                tactical_rationale = pred.TacticalRationale,
                vulnerability_score = pred.VulnerabilityScore
            };
        }

        private int ActiveRequestTimeoutSeconds => Mathf.CeilToInt(IsUsingPublicHttpsCloud ? 10.0f : TimeoutSeconds);

        private IEnumerator PostTelemetryRoutine(TelemetryPayload payload)
        {
            string url = $"{ActiveCloudBaseUrl}/api/v1/cloud/telemetry";
            string jsonBody = JsonUtility.ToJson(payload);

            using (UnityWebRequest req = CreateJsonPost(url, jsonBody, ActiveRequestTimeoutSeconds))
            {
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    Debug.Log("<color=cyan>[IO Cloud Telemetry]</color> Battle metrics logged to persistent backend.");
                }
            }
        }

        private IEnumerator PostPredictWaveRoutine(TelemetryPayload payload, Action<DeepLearningWaveResponse> callback)
        {
            string url = $"{ActiveCloudBaseUrl}/api/v1/ai/predict-wave";
            string jsonBody = JsonUtility.ToJson(payload);

            using (UnityWebRequest req = CreateJsonPost(url, jsonBody, ActiveRequestTimeoutSeconds))
            {
                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        DeepLearningWaveResponse resp = JsonUtility.FromJson<DeepLearningWaveResponse>(req.downloadHandler.text);
                        LastTacticalRationale = resp.tactical_rationale;
                        LastVulnerabilityScore = resp.vulnerability_score;

                        Debug.Log($"<color=cyan>[Deep Learning AI]</color> Model recommended wave size: {resp.recommended_wave_size} | Rationale: {resp.tactical_rationale}");
                        OnDeepLearningWaveReceived?.Invoke(resp);
                        callback?.Invoke(resp);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"[IO Cloud] Error parsing Deep Learning response: {ex.Message}");
                        callback?.Invoke(null);
                    }
                }
                else
                {
                    Debug.LogWarning($"[IO Cloud] Prediction request failed: {req.error}. Using onboard fallback.");
                    SetDisconnectedState();
                    callback?.Invoke(null);
                }
            }
        }

        /// <summary>
        /// Opens the rich real-time HTML5 Web Dashboard in default system browser.
        /// </summary>
        public void OpenWebDashboard()
        {
            string url = $"{ActiveCloudBaseUrl}/dashboard";
            Debug.Log($"<color=cyan>[IO Cloud]</color> Opening Web Dashboard: {url}");
            Application.OpenURL(url);
        }

        /// <summary>
        /// Registers a new Prehistoric Chief account on the Cloud backend.
        /// </summary>
        public void RegisterAccount(string username, string pin, string displayName, Action<bool, string> onComplete)
        {
            StartCoroutine(RegisterAccountRoutine(username, pin, displayName, onComplete));
        }

        private IEnumerator RegisterAccountRoutine(string username, string pin, string displayName, Action<bool, string> onComplete)
        {
            string url = $"{ActiveCloudBaseUrl}/api/v1/auth/register";
            AuthRequestPayload payload = new AuthRequestPayload
            {
                username = username,
                pin = pin,
                display_name = string.IsNullOrEmpty(displayName) ? username : displayName
            };

            using (UnityWebRequest req = CreateJsonPost(url, JsonUtility.ToJson(payload), ActiveRequestTimeoutSeconds))
            {
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    HandleRegisterSuccess(req.downloadHandler.text, onComplete);
                }
                else
                {
                    // Tự động thử lại với Public Cloud Fallback nếu kết nối localhost thất bại
                    if (IsLocalUrl(ActiveCloudBaseUrl) && !string.IsNullOrWhiteSpace(PublicCloudFallbackUrl) &&
                        !string.Equals(ActiveCloudBaseUrl, PublicCloudFallbackUrl, StringComparison.OrdinalIgnoreCase))
                    {
                        Debug.LogWarning($"[IO Cloud] Register failed on {ActiveCloudBaseUrl} ({req.error}). Auto-retrying with Public Cloud: {PublicCloudFallbackUrl}...");
                        string fallbackUrl = $"{PublicCloudFallbackUrl}/api/v1/auth/register";
                        using (UnityWebRequest retryReq = CreateJsonPost(fallbackUrl, JsonUtility.ToJson(payload), Mathf.CeilToInt(CloudHttpsWakeupTimeout)))
                        {
                            yield return retryReq.SendWebRequest();
                            if (retryReq.result == UnityWebRequest.Result.Success)
                            {
                                CloudBaseUrl = PublicCloudFallbackUrl;
                                _editableUrl = PublicCloudFallbackUrl;
                                IsCloudConnected = true;
                                PlayerPrefs.SetString(PrefCloudUrlKey, CloudBaseUrl);
                                PlayerPrefs.Save();
                                OnCloudStatusChanged?.Invoke(true);

                                HandleRegisterSuccess(retryReq.downloadHandler.text, onComplete);
                                yield break;
                            }
                        }
                    }

                    onComplete?.Invoke(false, $"Lỗi kết nối máy chủ: {req.error}");
                }
            }
        }

        private void HandleRegisterSuccess(string jsonText, Action<bool, string> onComplete)
        {
            try
            {
                AuthResponsePayload resp = JsonUtility.FromJson<AuthResponsePayload>(jsonText);
                if (resp != null && resp.status == "success")
                {
                    _accountEpoch++;
                    CurrentUsername = (resp.username ?? "").Trim().ToLowerInvariant();
                    CurrentDisplayName = string.IsNullOrEmpty(resp.display_name) ? CurrentUsername : resp.display_name.Trim();
                    PlayerPrefs.SetString(PrefAccountUsernameKey, CurrentUsername);
                    PlayerPrefs.SetString(PrefAccountDisplayNameKey, CurrentDisplayName);
                    MarkHasLoggedIn();
                    PlayerPrefs.Save();

                    if (Save.PrehistoricSaveManager.Instance != null)
                    {
                        bool hasValidSeed = resp.save_data != null && !string.IsNullOrEmpty(resp.save_data.player_id);
                        if (hasValidSeed)
                        {
                            Save.PrehistoricSaveManager.Instance.LoadFromCloudSaveDirect(resp.save_data, CurrentUsername);
                        }
                        else
                        {
                            Save.PrehistoricSaveManager.Instance.ResetForNewAccount(CurrentDisplayName, CurrentUsername, uploadToCloud: false);
                        }
                    }

                    OnAccountStateChanged?.Invoke(true, CurrentUsername);
                    onComplete?.Invoke(true, resp.message);
                }
                else
                {
                    onComplete?.Invoke(false, resp != null ? resp.message : "Đăng ký không thành công.");
                }
            }
            catch (Exception ex)
            {
                onComplete?.Invoke(false, $"Lỗi phản hồi máy chủ: {ex.Message}");
            }
        }

        /// <summary>
        /// Logs in to an existing Prehistoric Chief account and fetches saved Cloud progression.
        /// </summary>
        public void LoginAccount(string username, string pin, Action<bool, string, CloudSaveResponse> onComplete)
        {
            StartCoroutine(LoginAccountRoutine(username, pin, onComplete));
        }

        private IEnumerator LoginAccountRoutine(string username, string pin, Action<bool, string, CloudSaveResponse> onComplete)
        {
            string url = $"{ActiveCloudBaseUrl}/api/v1/auth/login";
            AuthRequestPayload payload = new AuthRequestPayload
            {
                username = username,
                pin = pin
            };

            using (UnityWebRequest req = CreateJsonPost(url, JsonUtility.ToJson(payload), ActiveRequestTimeoutSeconds))
            {
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    HandleLoginSuccess(req.downloadHandler.text, onComplete);
                }
                else
                {
                    // Tự động thử lại với Public Cloud Fallback nếu kết nối localhost thất bại
                    if (IsLocalUrl(ActiveCloudBaseUrl) && !string.IsNullOrWhiteSpace(PublicCloudFallbackUrl) &&
                        !string.Equals(ActiveCloudBaseUrl, PublicCloudFallbackUrl, StringComparison.OrdinalIgnoreCase))
                    {
                        Debug.LogWarning($"[IO Cloud] Login failed on {ActiveCloudBaseUrl} ({req.error}). Auto-retrying with Public Cloud: {PublicCloudFallbackUrl}...");
                        string fallbackUrl = $"{PublicCloudFallbackUrl}/api/v1/auth/login";
                        using (UnityWebRequest retryReq = CreateJsonPost(fallbackUrl, JsonUtility.ToJson(payload), Mathf.CeilToInt(CloudHttpsWakeupTimeout)))
                        {
                            yield return retryReq.SendWebRequest();
                            if (retryReq.result == UnityWebRequest.Result.Success)
                            {
                                CloudBaseUrl = PublicCloudFallbackUrl;
                                _editableUrl = PublicCloudFallbackUrl;
                                IsCloudConnected = true;
                                PlayerPrefs.SetString(PrefCloudUrlKey, CloudBaseUrl);
                                PlayerPrefs.Save();
                                OnCloudStatusChanged?.Invoke(true);

                                HandleLoginSuccess(retryReq.downloadHandler.text, onComplete);
                                yield break;
                            }
                        }
                    }

                    onComplete?.Invoke(false, $"Lỗi kết nối máy chủ: {req.error}", null);
                }
            }
        }

        private void HandleLoginSuccess(string jsonText, Action<bool, string, CloudSaveResponse> onComplete)
        {
            try
            {
                AuthResponsePayload resp = JsonUtility.FromJson<AuthResponsePayload>(jsonText);
                if (resp != null && resp.status == "success")
                {
                    _accountEpoch++;
                    CurrentUsername = (resp.username ?? "").Trim().ToLowerInvariant();
                    CurrentDisplayName = string.IsNullOrEmpty(resp.display_name) ? CurrentUsername : resp.display_name.Trim();
                    PlayerPrefs.SetString(PrefAccountUsernameKey, CurrentUsername);
                    PlayerPrefs.SetString(PrefAccountDisplayNameKey, CurrentDisplayName);
                    MarkHasLoggedIn();
                    PlayerPrefs.Save();

                    bool hasValidCloudSave = resp.save_data != null && !string.IsNullOrEmpty(resp.save_data.player_id);
                    if (Save.PrehistoricSaveManager.Instance != null)
                    {
                        if (hasValidCloudSave)
                        {
                            Save.PrehistoricSaveManager.Instance.LoadFromCloudSaveDirect(resp.save_data, CurrentUsername);
                        }
                        else
                        {
                            Save.PrehistoricSaveManager.Instance.ResetForNewAccount(CurrentDisplayName, CurrentUsername, uploadToCloud: false);
                        }
                    }

                    OnAccountStateChanged?.Invoke(true, CurrentUsername);
                    onComplete?.Invoke(true, resp.message, hasValidCloudSave ? resp.save_data : null);
                }
                else
                {
                    onComplete?.Invoke(false, resp != null ? resp.message : "Đăng nhập không thành công.", null);
                }
            }
            catch (Exception ex)
            {
                onComplete?.Invoke(false, $"Lỗi phản hồi máy chủ: {ex.Message}", null);
            }
        }

        /// <summary>
        /// Logs out of the current Cloud account cleanly without overwriting or leaking previous user data.
        /// </summary>
        public void LogoutAccount()
        {
            // Trước khi đăng xuất tài khoản A: chỉ lưu nếu đang chơi hoặc dữ liệu thuộc đúng tài khoản A
            var saveMgr = Save.PrehistoricSaveManager.Instance;
            if (IsLoggedIn && IsCloudConnected && saveMgr != null && saveMgr.CurrentData != null &&
                string.Equals(saveMgr.CurrentData.AccountUsername, CurrentUsername, StringComparison.OrdinalIgnoreCase))
            {
                if (!UI.PrehistoricMainMenu.IsAnyMenuOrAuthOpen)
                {
                    saveMgr.AutoSaveCurrentRun(true);
                }
                saveMgr.SaveToCloudSyncNow();
            }

            _accountEpoch++;
            CurrentUsername = "";
            CurrentDisplayName = "";
            PlayerPrefs.DeleteKey(PrefAccountUsernameKey);
            PlayerPrefs.DeleteKey(PrefAccountDisplayNameKey);
            PlayerPrefs.DeleteKey(PrefHasEverLoggedInKey);
            PlayerPrefs.Save();
            if (saveMgr != null)
            {
                saveMgr.ResetForNewAccount("Tù Trưởng Tiền Sử", "", uploadToCloud: false);
            }
            UI.PrehistoricAuthDialog.Instance?.ClearInputs();
            OnAccountStateChanged?.Invoke(false, "");
        }

        /// <summary>
        /// Saves player progression persistently to IO Cloud (/api/v1/cloud/save).
        /// </summary>
        public void SaveProgressToCloud(string playerName, int coins, int highestWave, string selectedMode, Action<bool, string> onComplete = null)
        {
            StartCoroutine(SaveProgressRoutine(playerName, coins, highestWave, selectedMode, onComplete));
        }

        private CloudSaveRequest BuildCloudSaveRequest(string playerName, int coins, int highestWave, string selectedMode)
        {
            string effectiveName = !string.IsNullOrEmpty(playerName) ? playerName : ActivePlayerDisplayName;

            CloudSaveRequest payload = new CloudSaveRequest
            {
                player_id = ActivePlayerId,
                player_name = effectiveName,
                unlocked_towers = new[] { "Watchtower", "Ballista", "Catapult", "TeslaTower", "TarPit", "SpikeTrap", "Barricade" },
                unlocked_dinos = new[] { "Velociraptor", "Pterodactyl", "Ankylosaurus", "TRex" },
                coins = Mathf.Max(0, coins),
                highest_wave = Mathf.Max(1, highestWave),
                selected_mode = string.IsNullOrEmpty(selectedMode) ? "TowerDefense" : selectedMode
            };

            if (Save.PrehistoricSaveManager.Instance != null && Save.PrehistoricSaveManager.Instance.CurrentData != null)
            {
                var data = Save.PrehistoricSaveManager.Instance.CurrentData;
                payload.unlocked_map_max = data.UnlockedMapMax;
                if (data.DefenseProfile != null)
                {
                    payload.defense_wave = data.DefenseProfile.CurrentWave;
                    payload.defense_highest_wave = data.DefenseProfile.HighestWaveReached;
                    payload.defense_gold = data.DefenseProfile.Gold;
                    payload.defense_has_run = data.DefenseProfile.HasActiveRun;
                    payload.defense_map_index = data.DefenseProfile.MapIndex;
                    payload.defense_unlocked_map_max = data.DefenseProfile.UnlockedMapMax;
                    payload.total_score = data.DefenseProfile.TotalScore;
                    payload.total_monsters_killed = data.DefenseProfile.TotalMonstersKilled;
                }
                if (data.AssaultProfile != null)
                {
                    payload.assault_level = data.AssaultProfile.AssaultLevel;
                    payload.assault_highest_level = data.AssaultProfile.HighestLevelReached;
                    payload.assault_meat = data.AssaultProfile.Meat;
                    payload.assault_has_run = data.AssaultProfile.HasActiveRun;
                    payload.assault_map_index = data.AssaultProfile.MapIndex;
                    payload.assault_unlocked_map_max = data.AssaultProfile.UnlockedMapMax;
                }
                if (data.SlotsCollection != null)
                {
                    payload.slots_json = JsonUtility.ToJson(data.SlotsCollection);
                }
            }

            return payload;
        }

        /// <summary>
        /// Synchronous HTTP POST to IO Cloud backend used exclusively when quitting or closing application (Alt+F4 / Window 'X' / Menu Quit).
        /// Ensures data finishes pushing before the game process or PlayMode terminates.
        /// </summary>
        public bool SaveProgressToCloudSync(string playerName, int coins, int highestWave, string selectedMode)
        {
            try
            {
                string url = $"{ActiveCloudBaseUrl}/api/v1/cloud/save";
                CloudSaveRequest payload = BuildCloudSaveRequest(playerName, coins, highestWave, selectedMode);
                byte[] body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload));

                var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
                req.Method = "POST";
                req.ContentType = "application/json";
                req.Timeout = 2500;
                req.ReadWriteTimeout = 2500;
                req.ContentLength = body.Length;

                using (var stream = req.GetRequestStream())
                {
                    stream.Write(body, 0, body.Length);
                }

                using (var resp = (System.Net.HttpWebResponse)req.GetResponse())
                {
                    bool ok = resp.StatusCode == System.Net.HttpStatusCode.OK;
                    Debug.Log($"<color=cyan>[IO Cloud]</color> Synchronous Cloud Save completed successfully: {ok}");
                    return ok;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"<color=yellow>[IO Cloud]</color> Synchronous Cloud Save exception on quit: {ex.Message}");
                return false;
            }
        }

        private IEnumerator SaveProgressRoutine(string playerName, int coins, int highestWave, string selectedMode, Action<bool, string> onComplete)
        {
            int reqEpoch = _accountEpoch;
            string url = $"{ActiveCloudBaseUrl}/api/v1/cloud/save";
            CloudSaveRequest payload = BuildCloudSaveRequest(playerName, coins, highestWave, selectedMode);
            string effectiveName = payload.player_name;

            using (UnityWebRequest req = CreateJsonPost(url, JsonUtility.ToJson(payload), ActiveRequestTimeoutSeconds))
            {
                yield return req.SendWebRequest();
                if (reqEpoch != _accountEpoch)
                {
                    yield break;
                }
                if (req.result == UnityWebRequest.Result.Success)
                {
                    LastSyncMessage = $"Đã lưu Cloud cho [{effectiveName}] ({coins} vàng, Wave {highestWave})";
                    onComplete?.Invoke(true, LastSyncMessage);
                }
                else
                {
                    LastSyncMessage = $"Lưu Cloud thất bại: {req.error}";
                    onComplete?.Invoke(false, LastSyncMessage);
                }
            }
        }

        /// <summary>
        /// Loads player progression from IO Cloud (/api/v1/cloud/load/{player_id}).
        /// </summary>
        public void LoadProgressFromCloud(Action<bool, CloudSaveResponse> onComplete = null)
        {
            StartCoroutine(LoadProgressRoutine(onComplete));
        }

        private IEnumerator LoadProgressRoutine(Action<bool, CloudSaveResponse> onComplete)
        {
            int reqEpoch = _accountEpoch;
            string reqPlayerId = ActivePlayerId;
            string url = $"{ActiveCloudBaseUrl}/api/v1/cloud/load/{UnityWebRequest.EscapeURL(reqPlayerId)}";
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = ActiveRequestTimeoutSeconds;
                yield return req.SendWebRequest();

                if (reqEpoch != _accountEpoch)
                {
                    yield break;
                }

                if (req.result == UnityWebRequest.Result.Success)
                {
                    CloudSaveResponse loaded = JsonUtility.FromJson<CloudSaveResponse>(req.downloadHandler.text);
                    LastSyncMessage = $"Đã tải Cloud: {loaded.player_name} | {loaded.coins} vàng | Wave {loaded.highest_wave}";
                    OnCloudSaveLoaded?.Invoke(loaded);
                    onComplete?.Invoke(true, loaded);
                }
                else
                {
                    LastSyncMessage = $"Tải Cloud thất bại: {req.error}";
                    onComplete?.Invoke(false, null);
                }
            }
        }

        /// <summary>
        /// Sends final match score to IO Cloud Leaderboard and refreshes cached rankings.
        /// </summary>
        public void SubmitScoreToCloud(string playerName, int score, int waveReached)
        {
            if (!IsCloudConnected) return;
            StartCoroutine(SubmitScoreRoutine(playerName, score, waveReached));
        }

        private IEnumerator SubmitScoreRoutine(string playerName, int score, int waveReached)
        {
            string url = $"{ActiveCloudBaseUrl}/api/v1/cloud/leaderboard/submit";
            string effectiveName = !string.IsNullOrEmpty(playerName) ? playerName : ActivePlayerDisplayName;

            ScorePayload payload = new ScorePayload
            {
                player_id = ActivePlayerId,
                player_name = effectiveName,
                score = Mathf.Max(0, score),
                wave_reached = Mathf.Max(1, waveReached),
                mode = PrehistoricGameModeManager.Instance != null ? PrehistoricGameModeManager.Instance.CurrentMode.ToString() : "TowerDefense"
            };

            using (UnityWebRequest req = CreateJsonPost(url, JsonUtility.ToJson(payload), ActiveRequestTimeoutSeconds))
            {
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    LastSyncMessage = $"Đã ghi điểm {score} lên BXH Cloud!";
                    StartCoroutine(FetchLeaderboardRoutine(5));
                }
            }
        }

        public void FetchLeaderboard(int limit = 5)
        {
            StartCoroutine(FetchLeaderboardRoutine(limit));
        }

        private IEnumerator FetchLeaderboardRoutine(int limit)
        {
            string url = $"{ActiveCloudBaseUrl}/api/v1/cloud/leaderboard?limit={limit}";
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = ActiveRequestTimeoutSeconds;
                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    LeaderboardResponse resp = JsonUtility.FromJson<LeaderboardResponse>(req.downloadHandler.text);
                    _cachedLeaderboard.Clear();
                    if (resp != null && resp.leaderboard != null)
                    {
                        var seenPlayers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        foreach (var entry in resp.leaderboard)
                        {
                            string key = !string.IsNullOrWhiteSpace(entry.player_name) ? entry.player_name.Trim() : (entry.player_id ?? "");
                            if (!string.IsNullOrEmpty(key) && !seenPlayers.Contains(key))
                            {
                                seenPlayers.Add(key);
                                _cachedLeaderboard.Add(entry);
                            }
                        }
                    }
                }
            }
        }

        private IEnumerator FetchRemoteConfigRoutine()
        {
            string url = $"{ActiveCloudBaseUrl}/api/v1/cloud/config";
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = ActiveRequestTimeoutSeconds;
                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    CurrentRemoteConfig = JsonUtility.FromJson<RemoteConfigResponse>(req.downloadHandler.text);
                    if (CurrentRemoteConfig != null)
                    {
                        ActiveEventName = CurrentRemoteConfig.event_name;
                    }
                }
            }
        }

        private UnityWebRequest CreateJsonPost(string url, string jsonBody, int timeoutSec)
        {
            UnityWebRequest req = new UnityWebRequest(url, "POST");
            byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);
            req.uploadHandler = new UploadHandlerRaw(bodyRaw);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = timeoutSec;
            return req;
        }

        private void SetDisconnectedState()
        {
            if (IsCloudConnected)
            {
                IsCloudConnected = false;
                OnCloudStatusChanged?.Invoke(false);
            }
        }

        private void OnGUI()
        {
            if (!ShowCloudBadge) return;

            bool isSubModalOpen = (UI.PrehistoricSettingsMenu.Instance != null && UI.PrehistoricSettingsMenu.Instance.IsOpen)
                || (UI.PrehistoricSaveLoadDialog.Instance != null && UI.PrehistoricSaveLoadDialog.Instance.IsOpen)
                || (UI.PrehistoricNeuralMonitorUI.Instance != null && UI.PrehistoricNeuralMonitorUI.Instance.IsOpen)
                || (UI.PrehistoricCloudAccountDialog.Instance != null && UI.PrehistoricCloudAccountDialog.Instance.IsOpen)
                || (UI.PrehistoricAuthDialog.Instance != null && UI.PrehistoricAuthDialog.Instance.IsOpen);
            if (isSubModalOpen) return;

            Mobile.MobileUIHelper.BeginScaling();
            try
            {
                DrawCloudOverlayHUD();
            }
            finally
            {
                Mobile.MobileUIHelper.EndScaling();
            }
        }

        private void DrawCloudOverlayHUD()
        {
            bool isMainMenuOpen = UI.PrehistoricMainMenu.Instance != null && UI.PrehistoricMainMenu.Instance.IsOpen;
            if (isMainMenuOpen)
            {
                GUI.depth = -1300;
            }
            bool arBannerVisible = !isMainMenuOpen && AR.ARTabletopController.Instance != null && AR.ARTabletopController.Instance.IsARModeActive;

            bool showDevAiSubtitle = AI.PrehistoricDeveloperMode.IsDeveloperMode;
            float width = Mathf.Min(_isPanelExpanded ? 470f : 445f, Mobile.MobileUIHelper.ScreenWidth - 32f);
            float baseHeight = (showDevAiSubtitle && !string.IsNullOrEmpty(LastTacticalRationale) && !LastTacticalRationale.Contains("standby"))
                ? 68f
                : (showDevAiSubtitle ? 50f : 32f);
            float height = _isPanelExpanded ? (baseHeight + 250f) : baseHeight;
            float x = isMainMenuOpen ? 16f : (Mobile.MobileUIHelper.ScreenWidth - width) / 2f;
            float y = isMainMenuOpen ? 14f : (arBannerVisible ? 96f : 10f);

            Rect panelRect = new Rect(x, y, width, height);
            Mobile.MobileUIHelper.RegisterUIRect(panelRect);

            GUI.color = new Color(0.06f, 0.12f, 0.18f, 0.92f);
            GUI.Box(panelRect, GUIContent.none);
            GUI.color = Color.white;

            GUILayout.BeginArea(new Rect(x + 8f, y + 4f, width - 16f, height - 8f));
            GUILayout.BeginHorizontal();

            string statusColor = IsCloudConnected ? "#00FFAA" : (_isConnecting ? "#38BDF8" : "#FFB84D");
            string endpointMode = IsUsingPublicHttpsCloud ? "Cloud HTTPS" : "Docker/LAN";
            string statusText = _isConnecting
                ? "CONNECTING..."
                : (IsCloudConnected ? $"ONLINE ({endpointMode})" : "STANDBY (Local AI)");
            string accountBadge = IsLoggedIn ? $" | <color=#38BDF8>👤 {CurrentDisplayName}</color>" : "";
            GUILayout.Label($"<b>☁ IO CLOUD:</b> <color={statusColor}>{statusText}</color>{accountBadge}", GetCloudStatusStyle(), GUILayout.ExpandWidth(true));

            GUI.enabled = !_isConnecting;
            if (GUILayout.Button(IsCloudConnected ? "Ping ✓" : "Connect", GUILayout.Width(58), GUILayout.Height(19)))
            {
                StartCoroutine(CheckCloudLiveness());
            }
            GUI.enabled = true;
            if (GUILayout.Button(_isPanelExpanded ? "▴ Ẩn" : "▾ Chi tiết", GUILayout.Width(66), GUILayout.Height(19)))
            {
                _isPanelExpanded = !_isPanelExpanded;
                if (_isPanelExpanded && IsCloudConnected)
                {
                    StartCoroutine(FetchLeaderboardRoutine(5));
                }
            }
            GUILayout.EndHorizontal();

            if (showDevAiSubtitle)
            {
                string aiSubtitle = string.IsNullOrEmpty(ActiveEventName)
                    ? "🧠 <b>AI DIRECTOR:</b> PrehistoricTacticsNet"
                    : $"🧠 <b>AI DIRECTOR</b> | 🎉 {ActiveEventName}";
                GUILayout.Label(aiSubtitle, GetCloudSubStyle());

                if (!string.IsNullOrEmpty(LastTacticalRationale) && !LastTacticalRationale.Contains("standby"))
                {
                    GUILayout.Label($"<i>\"{LastTacticalRationale}\"</i>", GetCloudRationaleStyle());
                }
            }

            if (_isPanelExpanded)
            {
                GUILayout.Space(4);
                // Prominent Account & Web Dashboard Action Row
                GUILayout.BeginHorizontal();
                GUI.backgroundColor = new Color(0.15f, 0.65f, 0.95f, 1f);
                string accBtnText = IsLoggedIn ? $"👤 Tài Khoản ({CurrentDisplayName})" : "👤 Đăng Nhập Cloud";
                if (GUILayout.Button(accBtnText, GUILayout.Height(24)))
                {
                    UI.PrehistoricCloudAccountDialog.EnsureInstance().OpenDialog(UI.CloudDialogTab.Account);
                }
                GUI.backgroundColor = new Color(0.65f, 0.35f, 0.95f, 1f);
                if (GUILayout.Button("🌐 Mở Web Dashboard", GUILayout.Height(24)))
                {
                    OpenWebDashboard();
                }
                GUI.backgroundColor = Color.white;
                GUILayout.EndHorizontal();

                GUILayout.Space(4);
                GUILayout.BeginHorizontal();
                GUILayout.Label("<b>Server URL:</b>", GetCloudSubStyle(), GUILayout.Width(72));
                _editableUrl = GUILayout.TextField(_editableUrl ?? "", GUILayout.Height(20));
                if (GUILayout.Button("Lưu", GUILayout.Width(42), GUILayout.Height(20)))
                {
                    SetCloudBaseUrl(_editableUrl, true);
                }
                if (GUILayout.Button("Mặc định", GUILayout.Width(62), GUILayout.Height(20)))
                {
                    ResetToDefaultUrl(true);
                }
                GUILayout.EndHorizontal();

                GUILayout.Space(4);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("☁ Lưu Tiến Trình", GUILayout.Height(22)))
                {
                    if (OnCollectSaveSnapshot != null)
                    {
                        var snap = OnCollectSaveSnapshot.Invoke();
                        SaveProgressToCloud(snap.playerName, snap.coins, snap.highestWave, snap.mode);
                    }
                    else
                    {
                        int gold = TowerPlacer.Instance != null ? TowerPlacer.Instance.Gold : 200;
                        SaveProgressToCloud(ActivePlayerDisplayName, gold, 1,
                            PrehistoricGameModeManager.Instance != null ? PrehistoricGameModeManager.Instance.CurrentMode.ToString() : "TowerDefense");
                    }
                }
                if (GUILayout.Button("☁ Tải Từ Cloud", GUILayout.Height(22)))
                {
                    LoadProgressFromCloud();
                }
                if (GUILayout.Button("🏆 Bảng Xếp Hạng", GUILayout.Height(22)))
                {
                    UI.PrehistoricCloudAccountDialog.EnsureInstance().OpenDialog(UI.CloudDialogTab.Leaderboard);
                }
                GUILayout.EndHorizontal();

                if (!string.IsNullOrEmpty(LastSyncMessage))
                {
                    GUILayout.Label($"<color=#93C5FD>{LastSyncMessage}</color>", GetCloudSubStyle());
                }

                GUILayout.Space(3);
                GUILayout.Label("<b>🏆 BẢNG XẾP HẠNG IO CLOUD:</b>", GetCloudSubStyle());
                if (_cachedLeaderboard.Count == 0)
                {
                    GUILayout.Label("<i>(Chưa có dữ liệu BXH hoặc đang offline)</i>", GetCloudRationaleStyle());
                }
                else
                {
                    for (int i = 0; i < Mathf.Min(_cachedLeaderboard.Count, 5); i++)
                    {
                        var row = _cachedLeaderboard[i];
                        GUILayout.Label($"{i + 1}. <b>{row.player_name}</b> — {row.score}đ (Wave {row.wave_reached}, {row.mode})", GetCloudSubStyle());
                    }
                }
            }

            GUILayout.EndArea();
        }

        private GUIStyle GetCloudStatusStyle()
        {
            if (_cloudStatusStyle == null)
            {
                _cloudStatusStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 11,
                    richText = true,
                    normal = { textColor = Color.white }
                };
            }
            return _cloudStatusStyle;
        }

        private GUIStyle GetCloudSubStyle()
        {
            if (_cloudSubStyle == null)
            {
                _cloudSubStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 10,
                    richText = true,
                    normal = { textColor = new Color(0.75f, 0.92f, 1f) }
                };
            }
            return _cloudSubStyle;
        }

        private GUIStyle GetCloudRationaleStyle()
        {
            if (_cloudRationaleStyle == null)
            {
                _cloudRationaleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 9,
                    wordWrap = true,
                    richText = true,
                    normal = { textColor = new Color(1f, 0.85f, 0.4f) }
                };
            }
            return _cloudRationaleStyle;
        }
    }

    [Serializable]
    public class IOCloudEmbeddedConfig
    {
        public string publicCloudUrl = "";
        public string localDockerUrl = "http://localhost:8000";
    }

    [Serializable]
    public class TelemetryPayload
    {
        public string player_id;
        public int round;
        public int gold;
        public int base_hp;
        public string game_mode;
        public int watchtowers;
        public int ballistas;
        public int catapults;
        public int shamans;
        public int tarpits;
        public int spiketraps;
        public int barricades;
        public int defenders;
        public float avg_survival_sec;
        public float defense_density;
    }

    [Serializable]
    public class DeepLearningWaveResponse
    {
        public string model_type;
        public string device;
        public float vulnerability_score;
        public int recommended_wave_size;
        public string tactical_rationale;
    }

    [Serializable]
    public class ScorePayload
    {
        public string player_id;
        public string player_name;
        public int score;
        public int wave_reached;
        public string mode;
    }

    [Serializable]
    public class CloudSaveRequest
    {
        public string player_id;
        public string player_name;
        public string[] unlocked_towers;
        public string[] unlocked_dinos;
        public int coins;
        public int highest_wave;
        public string selected_mode;

        // Chế độ Thủ Thành (Tower Defense) độc lập
        public int defense_wave;
        public int defense_highest_wave;
        public int defense_gold;
        public bool defense_has_run;
        public int defense_map_index;
        public int defense_unlocked_map_max;

        // Chế độ Công Thành (Dino Assault) độc lập
        public int assault_level;
        public int assault_highest_level;
        public int assault_meat;
        public bool assault_has_run;
        public int assault_map_index;
        public int assault_unlocked_map_max;

        // Toàn vẹn tiến trình mở khóa map & điểm số
        public int unlocked_map_max;
        public int total_score;
        public int total_monsters_killed;

        // Toàn bộ danh sách khe lưu (Auto-Save + Khe 1..5) dạng JSON
        public string slots_json;
    }

    [Serializable]
    public class CloudSaveResponse
    {
        public string player_id;
        public string player_name;
        public string[] unlocked_towers;
        public string[] unlocked_dinos;
        public int coins;
        public int highest_wave;
        public string selected_mode;
        public double last_saved;

        // Chế độ Thủ Thành (Tower Defense) độc lập
        public int defense_wave;
        public int defense_highest_wave;
        public int defense_gold;
        public bool defense_has_run;
        public int defense_map_index;
        public int defense_unlocked_map_max;

        // Chế độ Công Thành (Dino Assault) độc lập
        public int assault_level;
        public int assault_highest_level;
        public int assault_meat;
        public bool assault_has_run;
        public int assault_map_index;
        public int assault_unlocked_map_max;

        // Toàn vẹn tiến trình mở khóa map & điểm số
        public int unlocked_map_max;
        public int total_score;
        public int total_monsters_killed;

        // Toàn bộ danh sách khe lưu dạng JSON
        public string slots_json;
    }

    [Serializable]
    public class LeaderboardEntry
    {
        public string player_id;
        public string player_name;
        public int score;
        public int wave_reached;
        public string mode;
    }

    [Serializable]
    public class LeaderboardResponse
    {
        public LeaderboardEntry[] leaderboard;
        public int count;
    }

    [Serializable]
    public class RemoteConfigResponse
    {
        public string event_name;
        public float gold_multiplier;
        public float dino_speed_multiplier;
        public float boss_health_multiplier;
        public string server_message;
    }

    [Serializable]
    public class AuthRequestPayload
    {
        public string username;
        public string pin;
        public string display_name;
    }

    [Serializable]
    public class AuthResponsePayload
    {
        public string status;
        public string message;
        public string username;
        public string display_name;
        public CloudSaveResponse save_data;
    }
}
