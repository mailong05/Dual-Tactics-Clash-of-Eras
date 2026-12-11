using System;
using System.Collections.Generic;
using LlamAcademy.Dinos.AI;
using LlamAcademy.Dinos.Config;
using LlamAcademy.Dinos.Enemy;
using LlamAcademy.Dinos.Player;
using LlamAcademy.Dinos.UI;
using UnityEngine;
using UnityEngine.InputSystem;


//    LINE 252 :       // 1. Tower Defense Components
namespace LlamAcademy.Dinos.RoundManagement
{
    public enum PrehistoricGameMode
    {
        TowerDefense,   // Chế độ 1: Thủ Tháp Tiền Sử (Người chơi xây tháp, AI thả khủng long)
        DinoAssault     // Chế độ 2: Khủng Long Công Thành (Người chơi thả khủng long, AI xây tháp thủ)
    }

    public enum PrehistoricAssaultPhase
    {
        Setup,
        Combat,
        Victory,
        Defeat
    }

    [DefaultExecutionOrder(-10)]
    public class PrehistoricGameModeManager : MonoBehaviour
    {
        public static PrehistoricGameModeManager Instance { get; private set; }

        [Header("Active Game Mode")]
        [SerializeField] private PrehistoricGameMode _CurrentMode = PrehistoricGameMode.TowerDefense;
        public PrehistoricGameMode CurrentMode => _CurrentMode;

        [Header("Assault Mode Progression")]
        public int AssaultLevel = 1;
        public PrehistoricAssaultPhase AssaultPhase { get; private set; } = PrehistoricAssaultPhase.Setup;
        public bool IsAssaultActive => _CurrentMode == PrehistoricGameMode.DinoAssault && AssaultPhase == PrehistoricAssaultPhase.Combat;
        public Unit.PrehistoricVillageBase VillageBase { get; private set; }
        private float _DefeatCheckTimer = 0f;

        [Header("Catalog References")]
        [SerializeField] private List<TowerSO> AvailableTowers = new();
        [SerializeField] private List<DinoSO> AvailableDinos = new();

        public event Action<PrehistoricGameMode> OnGameModeChanged;

        private bool ShowModeSelectModal = false;
        private DinoSO SelectedDino = null;
        private bool _HasInitializedMode = false;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                if (GetComponents<MonoBehaviour>().Length > 1) Destroy(this);
                else Destroy(gameObject);
                return;
            }
            Instance = this;
            _HasInitializedMode = false;
            AI.ThreatAwarePathfinding.EnsureInstance();

            EnsureAudioAndSettings();
        }

        private void EnsureAudioAndSettings()
        {
            if (Audio.PrehistoricAudioManager.Instance == null && FindFirstObjectByType<Audio.PrehistoricAudioManager>(FindObjectsInactive.Include) == null)
            {
                GameObject audioGO = new GameObject("PrehistoricAudioManager");
                audioGO.AddComponent<Audio.PrehistoricAudioManager>();
            }
            if (UI.PrehistoricSettingsMenu.Instance == null && FindFirstObjectByType<UI.PrehistoricSettingsMenu>(FindObjectsInactive.Include) == null)
            {
                GameObject settingsGO = new GameObject("PrehistoricSettingsMenu");
                settingsGO.AddComponent<UI.PrehistoricSettingsMenu>();
            }
            if (Save.PrehistoricSaveManager.Instance == null && FindFirstObjectByType<Save.PrehistoricSaveManager>(FindObjectsInactive.Include) == null)
            {
                GameObject saveGO = new GameObject("PrehistoricSaveManager");
                saveGO.AddComponent<Save.PrehistoricSaveManager>();
            }
            if (UI.PrehistoricSaveLoadDialog.Instance == null && FindFirstObjectByType<UI.PrehistoricSaveLoadDialog>(FindObjectsInactive.Include) == null)
            {
                UI.PrehistoricSaveLoadDialog.EnsureInstance();
            }
        }

        private void Start()
        {
            EnsureAvailableDinos();
            if (!_HasInitializedMode)
            {
                ApplyModeConfiguration(_CurrentMode);
            }

            if (DinoSpawner.Instance != null)
            {
                DinoSpawner.Instance.OnSpawnDino -= OnPlayerDinoSpawned;
                DinoSpawner.Instance.OnSpawnDino += OnPlayerDinoSpawned;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            if (DinoSpawner.Instance != null)
            {
                DinoSpawner.Instance.OnSpawnDino -= OnPlayerDinoSpawned;
            }
        }

        private void OnPlayerDinoSpawned(Unit.Unit dino)
        {
            if (_CurrentMode != PrehistoricGameMode.DinoAssault || dino == null) return;

            if (dino is Unit.BossDino)
            {
                Debug.LogWarning("<color=red><b>[AI Chỉ Huy Làng]</b></color> BÁO ĐỘNG ĐỎ: T-Rex Apex xuất trận! Toàn bộ cung thủ và lính giáo tập trung hỏa lực!");
                if (PrehistoricGameplayManager.Instance != null)
                {
                    PrehistoricGameplayManager.Instance.ShowAnnouncement("⚠ BÁO ĐỘNG ĐỎ: T-REX XUẤT HIỆN! CHIẾN BINH TẬP TRUNG HỎA LỰC!", 3.5f);
                }
            }
            else if (dino is Unit.SiegeDino)
            {
                Debug.Log("<color=orange><b>[AI Chỉ Huy Làng]</b></color> Phát hiện Khủng Long Giáp (Ankylosaurus)! Quân cố thủ dàn đội hình chống phá thành!");
                if (EnemyAIController.Instance != null)
                {
                    EnemyAIController.Instance.EnsureDefendersAlive(PrehistoricGameplayManager.GetTargetDefendersForWave(AssaultLevel));
                }
            }
            else if (dino is Unit.RunnerDino)
            {
                Debug.Log("<color=yellow><b>[AI Chỉ Huy Làng]</b></color> Phát hiện bầy Velociraptor tốc độ cao! Cung thủ tiền tiêu chuẩn bị xạ tiễn!");
            }
        }

        public bool IsGameInProgress()
        {
            if (_CurrentMode == PrehistoricGameMode.DinoAssault)
            {
                return AssaultPhase == PrehistoricAssaultPhase.Combat;
            }
            if (PrehistoricGameplayManager.Instance != null && PrehistoricGameplayManager.Instance.enabled)
            {
                return PrehistoricGameplayManager.Instance.CurrentPhase == PrehistoricWavePhase.CombatPhase;
            }
            if (RoundManager.Instance != null)
            {
                return RoundManager.Instance.State == GameState.Running;
            }
            return false;
        }

        private void Update()
        {
            if (UI.PrehistoricUIModalManager.IsAnyModalOpen() || UI.PrehistoricMainMenu.IsAnyMenuOrAuthOpen)
            {
                return;
            }

            // Phím tắt tiện ích chiến thuật: AI Monitor [F1], Toàn màn hình [F11] (Heatmap [H] do ThreatHeatmapVisualizer xử lý duy nhất)
            if (Keyboard.current != null)
            {
                if (Keyboard.current.f1Key.wasPressedThisFrame)
                {
                    UI.PrehistoricNeuralMonitorUI.Instance?.ToggleWindow();
                    Audio.PrehistoricAudioManager.Instance?.PlayButtonClick();
                }
                if (Keyboard.current.f11Key.wasPressedThisFrame)
                {
                    // Tránh xung đột 2 lần bấm F11 cùng 1 frame với PrehistoricGameplayManager ở chế độ Thủ Thành
                    if (_CurrentMode == PrehistoricGameMode.DinoAssault || PrehistoricGameplayManager.Instance == null)
                    {
                        if (PrehistoricGameplayManager.Instance != null)
                        {
                            PrehistoricGameplayManager.Instance.ToggleFullscreen();
                        }
                        else
                        {
                            bool targetFs = !Screen.fullScreen;
                            if (targetFs)
                                Screen.SetResolution(Screen.currentResolution.width, Screen.currentResolution.height, FullScreenMode.FullScreenWindow);
                            else
                                Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
                            Screen.fullScreen = targetFs;
                        }
                    }
                }
            }

            // Phím tắt M / F1 đổi chế độ trong trận đã được chuyển ra Menu Chính
            if (Keyboard.current != null && (Keyboard.current.mKey.wasPressedThisFrame))
            {
                if (PrehistoricGameplayManager.Instance != null)
                {
                    PrehistoricGameplayManager.Instance.ShowAnnouncement("ℹ Muốn đổi chế độ chơi: Hãy mở Cài đặt (Esc) và bấm [Menu Chính]!", 2.5f);
                }
            }

            // In Dino Assault mode, handle hotkeys 1-4 for choosing dinos
            if (_CurrentMode == PrehistoricGameMode.DinoAssault && !ShowModeSelectModal)
            {
                HandleDinoHotkeys();

                // Quản lý thắng / thua trong trận công thành
                if (AssaultPhase == PrehistoricAssaultPhase.Combat)
                {
                    if (VillageBase != null && VillageBase.Health <= 0)
                    {
                        TriggerAssaultVictory();
                        return;
                    }

                    int livingDinos = 0;
                    var dinos = FindObjectsByType<Unit.PrehistoricDinoBase>(FindObjectsSortMode.None);
                    foreach (var d in dinos) { if (d != null && d.Health > 0) livingDinos++; }
                    var stds = FindObjectsByType<Unit.Dino>(FindObjectsSortMode.None);
                    foreach (var d in stds) { if (d != null && d.Health > 0) livingDinos++; }
                    var flyings = FindObjectsByType<Unit.FlyingUnit>(FindObjectsSortMode.None);
                    foreach (var f in flyings) { if (f != null && f.Health > 0) livingDinos++; }

                    // Khi da xuat quan (Combat phase): neu toan bo khung long tren san da nga xuong va nha chinh lang van con dung vung -> Xu thua!
                    if (livingDinos == 0)
                    {
                        _DefeatCheckTimer += Time.deltaTime;
                        if (_DefeatCheckTimer >= 1.5f)
                        {
                            TriggerAssaultDefeat();
                        }
                    }
                    else
                    {
                        _DefeatCheckTimer = 0f;
                    }
                }
                else if (AssaultPhase == PrehistoricAssaultPhase.Victory || AssaultPhase == PrehistoricAssaultPhase.Defeat)
                {
                    bool isEscPressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
                    bool isQPressed = Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame;
                    if (isEscPressed || isQPressed)
                    {
                        QuitGame();
                    }
                }
            }
        }

        public void SetGameMode(PrehistoricGameMode newMode)
        {
            _CurrentMode = newMode;
            ApplyModeConfiguration(_CurrentMode);
            ShowModeSelectModal = false;
            OnGameModeChanged?.Invoke(_CurrentMode);
            Audio.PrehistoricAudioManager.Instance?.PlayBgmForMode(_CurrentMode);
            Debug.Log($"<color=cyan>[GameModeManager]</color> Switched to Mode: <b>{_CurrentMode}</b>");
        }

        private void ApplyModeConfiguration(PrehistoricGameMode mode)
        {
            _HasInitializedMode = true;
            // 1. Tower Defense Components
            PrehistoricGameplayManager gameMgr = PrehistoricGameplayManager.Instance != null ? PrehistoricGameplayManager.Instance : FindFirstObjectByType<PrehistoricGameplayManager>();
            if (gameMgr != null)
            {
                gameMgr.enabled = (mode == PrehistoricGameMode.TowerDefense);
            }

            TowerPlacer placer = TowerPlacer.Instance != null ? TowerPlacer.Instance : FindFirstObjectByType<TowerPlacer>();
            if (placer != null)
            {
                placer.enabled = (mode == PrehistoricGameMode.TowerDefense);
                if (Application.isPlaying && mode != PrehistoricGameMode.TowerDefense) placer.DeselectTower();
            }

            AdaptiveWaveManager waveMgr = AdaptiveWaveManager.Instance != null ? AdaptiveWaveManager.Instance : FindFirstObjectByType<AdaptiveWaveManager>();
            if (waveMgr != null)
            {
                // Tắt triệt để mọi Coroutine của AdaptiveWaveManager để không bao giờ sinh quái ngẫu nhiên
                waveMgr.StopAllCoroutines();
                waveMgr.enabled = false;
            }

            // 2. Dino Assault Components
            DinoSpawner dinoSpawner = DinoSpawner.Instance != null ? DinoSpawner.Instance : FindFirstObjectByType<DinoSpawner>();
            if (dinoSpawner != null)
            {
                dinoSpawner.enabled = (mode == PrehistoricGameMode.DinoAssault);
                if (mode != PrehistoricGameMode.DinoAssault)
                {
                    if (Application.isPlaying) dinoSpawner.ChangeActiveDino(null);
                }
                else
                {
                    dinoSpawner.AllowPlacingDinos = true;
                    // Khởi tạo lượng thịt ban đầu dồi dào theo cấp màn (500 cơ bản + 200 mỗi cấp màn)
                    int targetMeat = GetFixedMeatForLevel(AssaultLevel);
                    if (Application.isPlaying && dinoSpawner.ResourcesToSpend < targetMeat)
                    {
                        dinoSpawner.ResourcesToSpend = targetMeat;
                    }
                }
            }

            EnemyAIController enemyAI = EnemyAIController.Instance != null ? EnemyAIController.Instance : FindFirstObjectByType<EnemyAIController>();
            if (enemyAI != null)
            {
                if (mode == PrehistoricGameMode.DinoAssault)
                {
                    enemyAI.enabled = true;
                    if (Application.isPlaying)
                    {
                        enemyAI.ResetDefendersToExactCount(PrehistoricGameplayManager.GetTargetDefendersForWave(AssaultLevel));
                    }
                }
                else
                {
                    // Chế độ Thủ Thành: Dọn sạch 100% NPC tự do, người chơi tự do xây tháp và mua quân theo ý muốn
                    if (Application.isPlaying)
                    {
                        enemyAI.ClearAllDefenders(includePlayerPlaced: false);
                    }
                }
            }

            // 3. Xóa các đối tượng cũ/ẩn và đảm bảo phòng tuyến làng hoàn chỉnh
            GameObject oldWaypoints = GameObject.Find("Archer Waypoints");
            if (oldWaypoints != null) Destroy(oldWaypoints);
            GameObject starterDefenses = GameObject.Find("Starter_Defenses");
            if (starterDefenses != null) Destroy(starterDefenses);
            foreach (var r in Resources.FindObjectsOfTypeAll<MeshRenderer>())
            {
                if (r != null && r.gameObject != null && r.gameObject.name.Contains("NavMeshVisualization"))
                {
                    r.enabled = false;
                    r.gameObject.SetActive(false);
                    Destroy(r.gameObject);
                }
            }

            if (PrehistoricGameplayManager.Instance != null)
            {
                PrehistoricGameplayManager.Instance.DeactivateDefaultSceneBarricades();
                PrehistoricGameplayManager.Instance.ConfigureAllCustomBarricades();
                if (mode == PrehistoricGameMode.DinoAssault)
                {
                    PrehistoricGameplayManager.Instance.ConfigureAllVillageFortifications(AssaultLevel);
                }
                else
                {
                    PrehistoricGameplayManager.Instance.RemoveAllVillageFrontBarricades();
                }
                PrehistoricGameplayManager.Instance.EnsureVillageBridgesDestructible();
            }

            if (mode == PrehistoricGameMode.TowerDefense)
            {
                // Dọn sạch triệt để mọi công trình, tháp, bẫy từ chế độ Công Thành để sân chơi Thủ Thành hoàn toàn tinh khôi
                CleanAllAssaultDefenses();
                ClearAllDinos();
                if (PrehistoricGameplayManager.Instance != null)
                {
                    PrehistoricGameplayManager.Instance.DeactivateDefaultSceneBarricades();
                }
            }
            else if (mode == PrehistoricGameMode.DinoAssault)
            {
                EnsureVillageBase();
                CleanAllAssaultDefenses();
                ClearAllDinos();
                SetupVillageDefensesForLevel(AssaultLevel);
                AssaultPhase = PrehistoricAssaultPhase.Setup;
                if (RoundManager.Instance != null) RoundManager.Instance.State = GameState.Setup;
            }

            // 4. Dual Camera Perspectives
            if (CameraControl.Instance != null)
            {
                CameraControl.Instance.SetPerspective(mode == PrehistoricGameMode.TowerDefense
                    ? CameraPerspective.Rear_TowerDefense
                    : CameraPerspective.Front_DinoAssault);
            }

            // 5. Mode-Specific UI Visibility
            RuntimeUI runtimeUI = FindFirstObjectByType<RuntimeUI>(FindObjectsInactive.Include);
            if (runtimeUI != null)
            {
                runtimeUI.SetVisible(false);
                runtimeUI.gameObject.SetActive(false);
            }
        }

        private void HandleDinoHotkeys()
        {
            if (UI.PrehistoricUIModalManager.IsAnyModalOpen()) return;
            EnsureAvailableDinos();
            if (Keyboard.current == null || AvailableDinos == null || AvailableDinos.Count == 0) return;

            if (Keyboard.current.digit1Key.wasPressedThisFrame && AvailableDinos.Count > 0) SelectDino(AvailableDinos[0]);
            if (Keyboard.current.digit2Key.wasPressedThisFrame && AvailableDinos.Count > 1) SelectDino(AvailableDinos[1]);
            if (Keyboard.current.digit3Key.wasPressedThisFrame && AvailableDinos.Count > 2) SelectDino(AvailableDinos[2]);
            if (Keyboard.current.digit4Key.wasPressedThisFrame && AvailableDinos.Count > 3) SelectDino(AvailableDinos[3]);

            if (Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                SelectDino(null);
            }
        }

        private void SelectDino(DinoSO dino)
        {
            SelectedDino = dino;
            DinoSpawner spawner = DinoSpawner.Instance != null ? DinoSpawner.Instance : FindFirstObjectByType<DinoSpawner>();
            if (spawner != null)
            {
                spawner.ChangeActiveDino(dino);
            }
        }

        private void OnGUI()
        {
            if (UI.PrehistoricMainMenu.IsAnyMenuOrAuthOpen)
            {
                return;
            }
            GUI.depth = -50;
            Mobile.MobileUIHelper.BeginScaling();
            try
            {
                // 1. Top Bar: Mode Indicator & Switch Button đã được xóa bỏ trong lúc chơi theo yêu cầu người dùng
                // DrawTopModeBanner();

                // 2. Mode Select Modal (when opened)
                if (ShowModeSelectModal)
                {
                    DrawModeSelectionModal();
                    return;
                }

                // 3. Victory Modal in Dino Assault mode
                if (_CurrentMode == PrehistoricGameMode.DinoAssault && AssaultPhase == PrehistoricAssaultPhase.Victory)
                {
                    DrawAssaultVictoryModal();
                    return;
                }

                // 4. Defeat Modal in Dino Assault mode
                if (_CurrentMode == PrehistoricGameMode.DinoAssault && AssaultPhase == PrehistoricAssaultPhase.Defeat)
                {
                    DrawAssaultDefeatModal();
                    return;
                }

                // 5. Mode-Specific Controls: Luôn hiển thị thanh chọn khủng long khi ở chế độ Công Thành
                if (_CurrentMode == PrehistoricGameMode.DinoAssault)
                {
                    DrawDinoAssaultHUD();
                    PrehistoricGameplayManager.Instance?.TickAndDrawAnnouncementForAssault();
                }
                else
                {
                    DrawTowerDefenseStartRoundButton();
                }
            }
            finally
            {
                Mobile.MobileUIHelper.EndScaling();
            }
        }

        private void DrawTopModeBanner()
        {
            // Bố trí ở góc trên bên trái, nằm ngay cạnh nút Cài Đặt/Menu để giải phóng toàn bộ góc phải
            float width = 230f;
            float height = 40f;
            float x = 175f;
            float y = 168f;

            Rect bannerRect = new Rect(x, y, width, height);
            Mobile.MobileUIHelper.RegisterUIRect(bannerRect);

            string modeText;
            if (_CurrentMode == PrehistoricGameMode.TowerDefense)
            {
                modeText = "<b><color=#55FF55>🛡️ THỦ THÀNH</color></b> <size=10><color=#CCCCCC>(Đổi Mode)</color></size>";
            }
            else
            {
                string baseHpStr = (VillageBase != null && VillageBase.Health > 0) ? $" ({VillageBase.Health} HP)" : "";
                modeText = $"<b><color=#FF7755>🦖 CÔNG THÀNH M{AssaultLevel}</color></b><size=10><color=#FFD700>{baseHpStr}</color></size>";
            }

            Color oldBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.15f, 0.22f, 0.30f, 0.90f);

            if (GUI.Button(bannerRect, modeText))
            {
                ShowModeSelectModal = !ShowModeSelectModal;
            }

            GUI.backgroundColor = oldBg;
        }

        private void DrawModeSelectionModal()
        {
            // Dim background
            GUI.Box(new Rect(0, 0, Mobile.MobileUIHelper.ScreenWidth, Mobile.MobileUIHelper.ScreenHeight), GUIContent.none);

            float modalWidth = Mathf.Min(640f, Mobile.MobileUIHelper.ScreenWidth - 24f);
            float modalHeight = 390f;
            float modalX = (Mobile.MobileUIHelper.ScreenWidth - modalWidth) / 2f;
            float modalY = (Mobile.MobileUIHelper.ScreenHeight - modalHeight) / 2f;

            Rect modalRect = new Rect(modalX, modalY, modalWidth, modalHeight);
            Mobile.MobileUIHelper.RegisterUIRect(modalRect);

            GUILayout.BeginArea(modalRect, GUI.skin.window);

            GUILayout.Space(10);
            GUILayout.Label("<size=20><b><color=#FFD700>⚔️ CHỌN CHẾ ĐỘ CHƠI PREHISTORIC TD ⚔️</color></b></size>", GUI.skin.label);
            string escTip = Mobile.MobileUIHelper.IsMobile ? "Chọn luật chơi bạn muốn trải nghiệm bên dưới:" : "Chọn luật chơi bạn muốn trải nghiệm bên dưới (Có thể đổi bất kỳ lúc nào bằng phím M):";
            GUILayout.Label($"<color=#CCCCCC>{escTip}</color>");
            GUILayout.Space(15);

            // Card 1: Tower Defense
            GUI.backgroundColor = _CurrentMode == PrehistoricGameMode.TowerDefense ? new Color(0.2f, 0.8f, 0.3f) : Color.white;
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("<size=16><b>🛡️ CHẾ ĐỘ 1: THỦ THÁP TIỀN SỬ (TOWER DEFENSE)</b></size>");
            GUILayout.Label("• <b>Vai trò</b>: Bạn là Thủ Lĩnh Bộ Lạc phòng thủ căn cứ/trứng.\n• <b>Hành động</b>: Xây 7 loại tháp, nỏ, máy bắn đá, bẫy chông, rào cọc bằng Vàng.\n• <b>Kẻ địch</b>: Máy (AI) sẽ gửi các đợt khủng long hoang dã tấn công theo Wave.");
            if (GUILayout.Button("<b>👉 VÀO CHƠI THỦ THÁP</b>", GUILayout.Height(38)))
            {
                SetGameMode(PrehistoricGameMode.TowerDefense);
            }
            GUILayout.EndVertical();

            GUILayout.Space(12);

            // Card 2: Dino Assault
            GUI.backgroundColor = _CurrentMode == PrehistoricGameMode.DinoAssault ? new Color(0.9f, 0.4f, 0.2f) : Color.white;
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("<size=16><b>🦖 CHẾ ĐỘ 2: BẦY KHỦNG LONG CÔNG THÀNH (DINO ASSAULT)</b></size>");
            GUILayout.Label("• <b>Vai trò</b>: Bạn là Chúa Tể Khủng Long tấn công căn cứ đối phương.\n• <b>Hành động</b>: Dùng Thức Ăn (Thịt) để chiêu mộ Velociraptor, Ankylosaurus, T-Rex.\n• <b>Kẻ địch</b>: Máy (AI) xây dựng thành lũy và tháp canh chống trả bạn.");
            if (GUILayout.Button("<b>👉 VÀO CHƠI CÔNG THÀNH</b>", GUILayout.Height(38)))
            {
                SetGameMode(PrehistoricGameMode.DinoAssault);
            }
            GUILayout.EndVertical();

            GUI.backgroundColor = Color.white;
            GUILayout.Space(10);
            string closeLabel = Mobile.MobileUIHelper.IsMobile ? "Đóng Menu" : "Đóng Menu [ESC]";
            if (GUILayout.Button(closeLabel, GUILayout.Height(30)))
            {
                ShowModeSelectModal = false;
            }

            GUILayout.EndArea();
        }

        private void EnsureAvailableDinos()
        {
            if (AvailableDinos == null) AvailableDinos = new List<DinoSO>();
            if (AvailableDinos.Count > 0) return;

            // 1. Quét tìm từ AdaptiveWaveManager MonsterCatalog
            AdaptiveWaveManager waveMgr = AdaptiveWaveManager.Instance != null ? AdaptiveWaveManager.Instance : FindFirstObjectByType<AdaptiveWaveManager>();
            if (waveMgr != null && waveMgr.Catalog != null)
            {
                foreach (var arch in waveMgr.Catalog)
                {
                    if (arch != null && arch.UnitSO != null && !AvailableDinos.Contains(arch.UnitSO))
                    {
                        AvailableDinos.Add(arch.UnitSO);
                    }
                }
            }

            // 2. Tìm tất cả các DinoSO đã load trong bộ nhớ Resources
            if (AvailableDinos.Count == 0)
            {
                DinoSO[] allDinos = Resources.FindObjectsOfTypeAll<DinoSO>();
                foreach (var d in allDinos)
                {
                    if (d != null && !AvailableDinos.Contains(d))
                    {
                        AvailableDinos.Add(d);
                    }
                }
            }

#if UNITY_EDITOR
            // 3. Fallback: Quét tìm toàn bộ asset DinoSO trong thư mục Config của dự án
            if (AvailableDinos.Count == 0)
            {
                string[] guids = UnityEditor.AssetDatabase.FindAssets("t:DinoSO");
                foreach (string g in guids)
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(g);
                    DinoSO d = UnityEditor.AssetDatabase.LoadAssetAtPath<DinoSO>(path);
                    if (d != null && !AvailableDinos.Contains(d))
                    {
                        AvailableDinos.Add(d);
                    }
                }
            }
#endif

            // Sắp xếp thứ tự theo lượng thịt (Velociraptor -> Pterodactyl -> Ankylosaurus -> T-Rex)
            AvailableDinos.Sort((a, b) => a.Cost.CompareTo(b.Cost));
        }

        private static string GetDinoDisplayName(DinoSO d)
        {
            if (d == null) return "Dino";
            string n = d.name.ToLower();
            if (n.Contains("trex") || n.Contains("t-rex")) return "👑 T-Rex Bạo Chúa";
            if (n.Contains("ptero")) return "🦅 Thằn Lằn Bay";
            if (n.Contains("ankyl")) return "🛡️ Khủng Long Giáp";
            if (n.Contains("raptor")) return "🦖 Velociraptor";
            return d.name;
        }

        private void DrawDinoAssaultHUD()
        {
            EnsureAvailableDinos();

            DinoSpawner spawner = DinoSpawner.Instance != null ? DinoSpawner.Instance : FindFirstObjectByType<DinoSpawner>();
            int food = spawner != null ? spawner.ResourcesToSpend : 0;

            // 1. Top-Left Food & Command Banner
            Rect foodBannerRect = new Rect(16, 12, 330, 116);
            Mobile.MobileUIHelper.RegisterUIRect(foodBannerRect);

            // Nền tối đặc không để các cấu trúc 3D xuyên thấu
            GUI.color = new Color(0.08f, 0.12f, 0.18f, 0.96f);
            GUI.Box(foodBannerRect, GUIContent.none);
            GUI.color = Color.white;

            GUILayout.BeginArea(new Rect(foodBannerRect.x + 8f, foodBannerRect.y + 6f, foodBannerRect.width - 16f, foodBannerRect.height - 12f));
            GUILayout.BeginVertical();
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b><size=17><color=#FF6644>🥩 THỨC ĂN (MEAT): {food}</color></size></b>");
            GUILayout.FlexibleSpace();
            GUI.backgroundColor = new Color(0.18f, 0.75f, 0.45f, 1f);
            if (GUILayout.Button("<b>+200 Thịt</b>", GUILayout.Width(88), GUILayout.Height(24)))
            {
                if (spawner != null) spawner.ResourcesToSpend += 200;
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            // Hiển thị trực quan máu Căn Cứ Làng mục tiêu
            int vHp = VillageBase != null ? VillageBase.Health : 0;
            int vMaxHp = VillageBase != null ? VillageBase.MaxHealth : 1000;
            float hpPct = vMaxHp > 0 ? Mathf.Clamp01((float)vHp / vMaxHp) : 0f;
            string hpHex = hpPct > 0.5f ? "55FF55" : (hpPct > 0.25f ? "FFD700" : "FF4444");
            GUILayout.Label($"<b><size=12>🎯 Mục tiêu: Căn Cứ Làng - <color=#{hpHex}>{vHp} / {vMaxHp} HP</color></size></b>");

            if (SelectedDino != null)
            {
                string dName = GetDinoDisplayName(SelectedDino);
                GUILayout.Label($"<color=#55FF55><b>Đang chọn:</b> {dName} ({SelectedDino.Cost} thịt)</color>");
                GUILayout.Label("<size=11><i>[Click chuột trái] Thả quân vào đường | [ESC] Hủy</i></size>");
            }
            else
            {
                GUILayout.Label("<color=#CCCCCC>Chọn một loài khủng long bên dưới (hoặc bấm 1-4) để thả quân:</color>");
            }
            GUILayout.EndVertical();
            GUILayout.EndArea();

            // 2. Bottom Unified Dino Command Dock (Thanh điều khiển khủng long & Xuất quân thống nhất)
            if (AvailableDinos != null && AvailableDinos.Count > 0)
            {
                float cardWidth = 155f;
                float actionBtnWidth = 185f;
                float maxDockW = Mobile.MobileUIHelper.ScreenWidth - 24f;
                float baseTotalW = AvailableDinos.Count * cardWidth + actionBtnWidth + 24f;
                if (baseTotalW > maxDockW)
                {
                    float shrinkRatio = maxDockW / baseTotalW;
                    cardWidth *= shrinkRatio;
                    actionBtnWidth *= shrinkRatio;
                }
                float totalWidth = AvailableDinos.Count * cardWidth + actionBtnWidth + 24f;
                float startX = (Mobile.MobileUIHelper.ScreenWidth - totalWidth) / 2f;
                float startY = Mobile.MobileUIHelper.ScreenHeight - 96f;
                Rect dockRect = new Rect(startX, startY, totalWidth, 86);
                Mobile.MobileUIHelper.RegisterUIRect(dockRect);

                GUILayout.BeginArea(dockRect, GUI.skin.box);
                GUILayout.BeginHorizontal();

                bool isSetupPhaseNow = (AssaultPhase == PrehistoricAssaultPhase.Setup);
                GUI.enabled = isSetupPhaseNow;
                for (int i = 0; i < AvailableDinos.Count; i++)
                {
                    DinoSO d = AvailableDinos[i];
                    if (d == null) continue;

                    bool canAfford = food >= d.Cost;
                    if (spawner != null && spawner.ActiveDinoSO != SelectedDino)
                    {
                        SelectedDino = spawner.ActiveDinoSO;
                    }
                    bool isSelected = SelectedDino == d;

                    string displayName = GetDinoDisplayName(d);
                    string hotkey = (!Mobile.MobileUIHelper.IsMobile) ? $"[{i + 1}] " : "";
                    string btnLabel = isSetupPhaseNow 
                        ? $"<b>{hotkey}{displayName}</b>\n<color={(canAfford ? "#FFD700" : "#FFAAAA")}>{d.Cost} thịt</color>"
                        : $"<b>{displayName}</b>\n<color=#888888>[Đã khóa]</color>";

                    if (isSelected) GUI.backgroundColor = new Color(1f, 0.3f, 0.2f);
                    else GUI.backgroundColor = canAfford ? new Color(0.2f, 0.25f, 0.3f, 0.95f) : new Color(0.4f, 0.4f, 0.4f, 0.6f);

                    if (GUILayout.Button(btnLabel, GUILayout.Height(64), GUILayout.Width(cardWidth)))
                    {
                        if (isSetupPhaseNow)
                        {
                            SelectDino(isSelected ? null : d);
                            Mobile.MobileTouchController.Instance?.TriggerHapticFeedback();
                        }
                    }
                }
                GUI.enabled = true;

                // Nút Xuất Quân đặt ngay bên phải thanh chọn quân, loại bỏ 100% tình trạng chồng chéo
                bool isSetupPhase = RoundManager.Instance == null || RoundManager.Instance.State == GameState.Setup;
                if (isSetupPhase)
                {
                    GUI.backgroundColor = new Color(1f, 0.4f, 0.15f);
                    if (GUILayout.Button("<b><size=15>⚔️ XUẤT QUÂN\n(START ASSAULT)</size></b>", GUILayout.Height(64), GUILayout.Width(actionBtnWidth)))
                    {
                        if (RoundManager.Instance != null)
                        {
                            RoundManager.Instance.StartRound();
                        }
                        else
                        {
                            LaunchAssault();
                        }
                        Mobile.MobileTouchController.Instance?.TriggerHapticFeedback();
                    }
                }
                else
                {
                    GUILayout.BeginVertical(GUILayout.Width(actionBtnWidth));
                    GUI.backgroundColor = new Color(0.2f, 0.75f, 0.3f);
                    if (GUILayout.Button("<b>📢 TỔNG TIẾN CÔNG</b>", GUILayout.Height(30)))
                    {
                        OrderAllCharge();
                    }
                    GUI.backgroundColor = new Color(0.75f, 0.25f, 0.25f);
                    if (GUILayout.Button("<b>🏳️ ĐẦU HÀNG / LÀM LẠI</b>", GUILayout.Height(24)))
                    {
                        RetryCurrentAssaultLevel();
                    }
                    GUI.backgroundColor = Color.white;
                    GUILayout.EndVertical();
                }

                GUI.backgroundColor = Color.white;
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
            }

            // 3. Right-Side Utility Dock in Assault Mode (Đồng bộ với chế độ Thủ thành)
            float dockWidth = 165f;
            float rightX = Mobile.MobileUIHelper.ScreenWidth - dockWidth - 16f;
            float dockY = 208f;
            float btnH = 28f;

            // Nút Bật/Tắt AI Director & Heatmap (Chỉ hiển thị trong Chế độ Giảng viên / Developer XAI)
            if (AI.PrehistoricDeveloperMode.IsDeveloperMode)
            {
                Rect aiRect = new Rect(rightX, dockY, dockWidth, btnH);
                Mobile.MobileUIHelper.RegisterUIRect(aiRect);
                bool isAiOpen = UI.PrehistoricNeuralMonitorUI.Instance != null && UI.PrehistoricNeuralMonitorUI.Instance.IsOpen;
                GUI.backgroundColor = isAiOpen ? new Color(0.2f, 0.9f, 0.6f, 0.95f) : new Color(0.12f, 0.28f, 0.36f, 0.88f);
                if (GUI.Button(aiRect, isAiOpen ? "<b>🧠 AI Monitor: [BẬT]</b>" : "<b>🧠 AI Director [F1]</b>"))
                {
                    UI.PrehistoricNeuralMonitorUI.Instance?.ToggleWindow();
                }
                dockY += btnH + 6f;

                Rect hmRect = new Rect(rightX, dockY, dockWidth, btnH);
                Mobile.MobileUIHelper.RegisterUIRect(hmRect);
                bool isHmOpen = AI.ThreatHeatmapVisualizer.Instance != null && AI.ThreatHeatmapVisualizer.Instance.IsHeatmapVisible;
                GUI.backgroundColor = isHmOpen ? new Color(0.1f, 0.95f, 0.5f, 0.95f) : new Color(0.15f, 0.35f, 0.55f, 0.88f);
                if (GUI.Button(hmRect, isHmOpen ? "<b>🗺️ HEATMAP: BẬT</b>" : "<b>🗺️ HEATMAP [H]</b>"))
                {
                    AI.ThreatHeatmapVisualizer.Instance?.ToggleHeatmap();
                    Audio.PrehistoricAudioManager.Instance?.PlayButtonClick();
                }
                dockY += btnH + 6f;
            }

            // Nút Chuyển Đổi Chế Độ AR
            Rect arRect = new Rect(rightX, dockY, dockWidth, btnH);
            Mobile.MobileUIHelper.RegisterUIRect(arRect);
            bool isArActive = AR.ARTabletopController.Instance != null && AR.ARTabletopController.Instance.IsARModeActive;
            GUI.backgroundColor = isArActive ? new Color(0.9f, 0.4f, 0.2f, 0.95f) : new Color(0.15f, 0.35f, 0.75f, 0.88f);
            if (GUI.Button(arRect, isArActive ? "<b>🔙 THOÁT AR (3D)</b>" : "<b>📱 CHẾ ĐỘ AR</b>"))
            {
                AR.ARTabletopController.Instance?.ToggleARMode();
            }
            dockY += btnH + 6f;

            // Nút Toàn Màn Hình [F11] trên PC
            if (!Mobile.MobileUIHelper.IsMobile)
            {
                Rect fsRect = new Rect(rightX, dockY, dockWidth, btnH);
                Mobile.MobileUIHelper.RegisterUIRect(fsRect);
                GUI.backgroundColor = Screen.fullScreen ? new Color(0.2f, 0.7f, 0.9f, 0.85f) : new Color(0.22f, 0.24f, 0.28f, 0.88f);
                string fsLabel = Screen.fullScreen ? "<b>⛶ CỬA SỔ [F11]</b>" : "<b>⛶ FULLSCREEN [F11]</b>";
                if (GUI.Button(fsRect, fsLabel))
                {
                    if (PrehistoricGameplayManager.Instance != null)
                    {
                        PrehistoricGameplayManager.Instance.ToggleFullscreen();
                    }
                    else
                    {
                        bool targetFs = !Screen.fullScreen;
                        if (targetFs)
                            Screen.SetResolution(Screen.currentResolution.width, Screen.currentResolution.height, FullScreenMode.FullScreenWindow);
                        else
                            Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
                        Screen.fullScreen = targetFs;
                    }
                }
            }
            GUI.backgroundColor = Color.white;
        }

        public void EnsureVillageBase()
        {
            if (VillageBase != null && VillageBase.gameObject != null && VillageBase.gameObject.scene.IsValid())
            {
                VillageBase.OnBaseDestroyed -= HandleVillageBaseDestroyed;
                VillageBase.OnBaseDestroyed += HandleVillageBaseDestroyed;
                return;
            }

            VillageBase = FindFirstObjectByType<Unit.PrehistoricVillageBase>();
            if (VillageBase != null)
            {
                VillageBase.OnBaseDestroyed -= HandleVillageBaseDestroyed;
                VillageBase.OnBaseDestroyed += HandleVillageBaseDestroyed;
                return;
            }

            GameObject eggObj = GameObject.Find("Dino Egg Spawn");
            if (eggObj == null && RoundManager.Instance != null && RoundManager.Instance.DinoTarget != null)
            {
                eggObj = RoundManager.Instance.DinoTarget.gameObject;
            }

            if (eggObj != null)
            {
                VillageBase = eggObj.GetComponent<Unit.PrehistoricVillageBase>();
                if (VillageBase == null)
                {
                    VillageBase = eggObj.AddComponent<Unit.PrehistoricVillageBase>();
                }
            }
            else
            {
                GameObject baseObj = new GameObject("PrehistoricVillageBase");
                baseObj.transform.position = new Vector3(-2.23f, 0f, -38.26f);
                var col = baseObj.AddComponent<BoxCollider>();
                col.size = new Vector3(4f, 3f, 4f);
                col.center = new Vector3(0f, 1.5f, 0f);
                VillageBase = baseObj.AddComponent<Unit.PrehistoricVillageBase>();
            }

            if (VillageBase != null)
            {
                int baseHp = 1000 + (AssaultLevel - 1) * 350;
                VillageBase.SetBaseStats(baseHp);
                VillageBase.EnsureHealthBarAttached();
                VillageBase.OnBaseDestroyed -= HandleVillageBaseDestroyed;
                VillageBase.OnBaseDestroyed += HandleVillageBaseDestroyed;
            }
        }

        public void LaunchAssault()
        {
            AssaultPhase = PrehistoricAssaultPhase.Combat;
            _DefeatCheckTimer = 0f;

            // Khóa quyền đặt quân khi đã bấm Xuất Quân
            DinoSpawner spawner = DinoSpawner.Instance != null ? DinoSpawner.Instance : FindFirstObjectByType<DinoSpawner>();
            if (spawner != null)
            {
                spawner.AllowPlacingDinos = false;
                spawner.ChangeActiveDino(null);
            }
            SelectDino(null);

            // TÁCH BIỆT TRIỆT ĐỂ: Dừng hoàn toàn AdaptiveWaveManager và PrehistoricGameplayManager,
            // đảm bảo KHÔNG MỘT CON KHỦNG LONG LẠ NÀO tự ý xuất hiện khi bấm Xuất quân
            AdaptiveWaveManager waveMgr = AdaptiveWaveManager.Instance != null ? AdaptiveWaveManager.Instance : FindFirstObjectByType<AdaptiveWaveManager>();
            if (waveMgr != null)
            {
                waveMgr.StopAllCoroutines();
                waveMgr.enabled = false;
            }
            if (PrehistoricGameplayManager.Instance != null)
            {
                PrehistoricGameplayManager.Instance.StopAllCoroutines();
            }

            if (RoundManager.Instance != null)
            {
                RoundManager.Instance.State = GameState.Running;
            }

            if (LlamAcademy.Dinos.AI.TacticalBreachMemory.Instance != null)
            {
                LlamAcademy.Dinos.AI.TacticalBreachMemory.Instance.ClearAll();
            }

            EnsureVillageBase();
            OrderAllCharge();

            Debug.Log($"<color=orange>[Assault Mode]</color> Xuất quân thành công màn {AssaultLevel}!");
        }

        public void OrderAllCharge()
        {
            Vector3 targetPos = (VillageBase != null)
                ? VillageBase.transform.position
                : (RoundManager.Instance != null && RoundManager.Instance.DinoTarget != null
                    ? RoundManager.Instance.DinoTarget.position
                    : new Vector3(-2.23f, 0f, -38.26f));

            var allDinos = FindObjectsByType<Unit.PrehistoricDinoBase>(FindObjectsSortMode.None);
            foreach (var dino in allDinos)
            {
                if (dino == null || dino.Health <= 0) continue;
                dino.EnsureOnNavMesh(15f);
                dino.ConfigureNavMeshAgent();
                dino.ResetTacticalWaypointsForAssault(targetPos);
            }

            var flyingUnits = FindObjectsByType<Unit.FlyingUnit>(FindObjectsSortMode.None);
            foreach (var fly in flyingUnits)
            {
                if (fly == null || fly.Health <= 0) continue;
                fly.SetDestination(targetPos);
            }

            var stdDinos = FindObjectsByType<Unit.Dino>(FindObjectsSortMode.None);
            foreach (var dino in stdDinos)
            {
                if (dino == null || dino.Health <= 0) continue;
                var agent = dino.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (agent != null && agent.isOnNavMesh)
                {
                    agent.isStopped = false;
                    agent.SetDestination(targetPos);
                }
                dino.SetDestination(targetPos);
            }
        }

        private void HandleVillageBaseDestroyed()
        {
            TriggerAssaultVictory();
        }

        public void ReturnToMainMenu()
        {
            Time.timeScale = 1.0f;
            Save.PrehistoricSaveManager.Instance?.AutoSaveCurrentRun(hasActiveRun: true);
            ClearAllDinos();
            CleanAllAssaultDefenses();

            if (PrehistoricGameplayManager.Instance != null)
            {
                PrehistoricGameplayManager.Instance.ReturnToMainMenu();
            }
            else
            {
                if (UI.PrehistoricMainMenu.Instance != null)
                {
                    UI.PrehistoricMainMenu.Instance.IsOpen = true;
                }
                Audio.PrehistoricAudioManager.Instance?.PlayOpeningBgm();
            }
        }

        public void QuitGame()
        {
            Save.PrehistoricSaveManager.Instance?.AutoSaveCurrentRun();
            Save.PrehistoricSaveManager.Instance?.SaveToCloudSyncNow();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void TriggerAssaultVictory()
        {
            if (AssaultPhase == PrehistoricAssaultPhase.Victory) return;
            AssaultPhase = PrehistoricAssaultPhase.Victory;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Audio.PrehistoricAudioManager.Instance?.PlayVictory();
            Debug.Log($"<color=green>[Assault Victory]</color> Chiếm thành thành công màn {AssaultLevel}!");

            if (PrehistoricGameplayManager.Instance != null)
            {
                PrehistoricGameplayManager.Instance.ShowAnnouncement("👑 CHIẾM THÀNH THÀNH CÔNG! LÀNG BỘ LỘC ĐÃ BỊ SAN BẰNG!", 6f);
            }

            // Tự động mở khóa bản đồ kế tiếp theo đúng bản đồ đang chiến đấu:
            // - Đang ở Thung Lũng (Map 1) qua Màn 10 -> Mở Map 2 (Núi Dung Nham)
            // - Đang ở Núi Dung Nham (Map 2) qua Màn 10 -> Mở Map 3 (Núi Băng Tuyết)
            if (Environment.PrehistoricMapManager.CurrentMap == Environment.PrehistoricMapType.AncientValley && AssaultLevel >= 10)
            {
                Save.PrehistoricSaveManager.Instance?.UnlockMap(Environment.PrehistoricMapType.VolcanicGorge, PrehistoricGameMode.DinoAssault);
            }
            else if (Environment.PrehistoricMapManager.CurrentMap == Environment.PrehistoricMapType.VolcanicGorge && AssaultLevel >= 10)
            {
                Save.PrehistoricSaveManager.Instance?.UnlockMap(Environment.PrehistoricMapType.GlacialTundra, PrehistoricGameMode.DinoAssault);
            }

            // Chuẩn bị thông số máu 100% nguyên vẹn cho màn tiếp theo của đúng bản đồ hiện tại
            int nextLevelBaseHp = 1000 + AssaultLevel * 350;
            if (Save.PrehistoricSaveManager.Instance != null)
            {
                var assProf = Save.PrehistoricSaveManager.Instance.GetAssaultProfile(Environment.PrehistoricMapManager.CurrentMap);
                if (assProf != null)
                {
                    assProf.BaseHealth = nextLevelBaseHp;
                    assProf.MaxBaseHealth = nextLevelBaseHp;
                }
            }

            Save.PrehistoricSaveManager.Instance?.AutoSaveCurrentRun(hasActiveRun: true);
        }

        public void TriggerAssaultDefeat()
        {
            if (AssaultPhase == PrehistoricAssaultPhase.Defeat || AssaultPhase == PrehistoricAssaultPhase.Victory) return;
            AssaultPhase = PrehistoricAssaultPhase.Defeat;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Audio.PrehistoricAudioManager.Instance?.PlayGameOver();
            Debug.Log($"<color=red>[Assault Defeat]</color> Toàn bộ khủng long đã tử trận màn {AssaultLevel}!");

            // Khi thua trận, lập tức hồi phục lại Căn Cứ Làng 100% đầy đủ cho lần thử lại kế tiếp
            int fullBaseHp = 1000 + (AssaultLevel - 1) * 350;
            if (VillageBase != null)
            {
                VillageBase.RestoreBase(fullBaseHp);
            }

            Save.PrehistoricSaveManager.Instance?.AutoSaveCurrentRun(hasActiveRun: true);
        }

        private struct DefenseSpawnSpec
        {
            public string PrefabName;
            public Vector3 Position;
            public Quaternion Rotation;
            public int MinLevel;

            public DefenseSpawnSpec(string prefabName, Vector3 pos, Quaternion rot, int minLevel)
            {
                PrefabName = prefabName;
                Position = pos;
                Rotation = rot;
                MinLevel = minLevel;
            }
        }

        /// <summary>
        /// Quy định số lượng công trình phòng thủ làng tương ứng với từng cấp màn (Level 1..10+),
        /// tương tự cơ chế thiết lập số lượng NPC phòng thủ theo màn.
        /// </summary>
        /// <summary>
        /// Quy định lượng thịt dồi dào theo cấp màn trong chế độ Công Thành (Dino Assault).
        /// Màn 1: 500 thịt (cho phép triệu hồi cả bầy khủng long hùng hậu, đầy đủ các chủng loài).
        /// Mỗi màn tiếp theo tăng thêm 200 thịt (Màn 2: 700, Màn 3: 900, Màn 4: 1100, Màn 5: 1300...)
        /// tương ứng với độ kiên cố và lượng máu tăng dần của Làng.
        /// </summary>
        public static int GetFixedMeatForLevel(int level)
        {
            return 500 + Mathf.Max(0, level - 1) * 200;
        }

        public static int GetTargetDefenseCountForLevel(int level)
        {
            // Level 1: 3 vũ khí | Level 2: 5 vũ khí | Level 3: 7 vũ khí | Level 4: 9 vũ khí | Level 5: 11 vũ khí
            // Level 6: 13 vũ khí | Level 7: 15 vũ khí | Level 8: 17 vũ khí | Level 9: 19 vũ khí | Level 10+: 21 vũ khí
            return Mathf.Clamp(1 + level * 2, 3, 21);
        }

        /// <summary>
        /// Tạo đội hình phòng thủ BẤT ĐỐI XỨNG & ĐA DẠNG HỎA LỰC riêng biệt theo từng màn Công Thành (Level 1..10+):
        /// - Màn 1, 5, 9: Tử Địa Trung Lộ & Cánh Phải -> Mở góc mù Xanh Lá ở Cánh Trái (+X)
        /// - Màn 2, 6, 10: Pháo Đài Bão Sét Cánh Trái -> Mở góc mù Xanh Lá ở Cánh Phải (-X)
        /// - Màn 3, 7: Gọng Kìm Hai Cánh -> Mở khe đột kích Trung Lộ
        /// - Màn 4, 8: Phòng Tuyến Chéo Chữ Z -> Buộc A* uốn lượn chữ S né tử địa
        /// Sử dụng đầy đủ 7 loại công trình: Catapult, Ballista, ShamanTotem, Watchtower, TarPit, SpikeTrap, Barricade
        /// để Threat Heatmap và thuật toán tìm đường A* thể hiện sự khác biệt rõ rệt qua từng màn!
        /// </summary>
        private List<DefenseSpawnSpec> GetTacticalDefenseLayoutForLevel(int level, out string formationName)
        {
            var specs = new List<DefenseSpawnSpec>();
            int pattern = (Mathf.Max(1, level) - 1) % 4;
            int tier = (Mathf.Max(1, level) - 1) / 4; // 0: Màn 1-4, 1: Màn 5-8, 2+: Màn 9+

            if (pattern == 0)
            {
                // MÀN 1, 5, 9: Tập trung hỏa lực ĐỎ RỰC ở Trung Lộ & Cánh Phải (-X), mở hành lang Xanh Lá ở Cánh Trái (+X)
                formationName = "TỬ ĐỊA TRUNG LỘ & CÁNH PHẢI (Mở góc mù Cánh Trái)";
                specs.Add(new DefenseSpawnSpec("Prefab_Catapult", new Vector3(-9.5f, 0f, -10.5f), Quaternion.identity, 1));
                specs.Add(new DefenseSpawnSpec("Prefab_Ballista", new Vector3(-1.5f, 0f, -10.5f), Quaternion.identity, 1));
                specs.Add(new DefenseSpawnSpec("Prefab_ShamanTotem", new Vector3(-12.5f, 0f, -22.5f), Quaternion.identity, 1));
                specs.Add(new DefenseSpawnSpec("Prefab_Catapult", new Vector3(-7.5f, 0f, -23.5f), Quaternion.identity, 1));
                specs.Add(new DefenseSpawnSpec("Prefab_Watchtower", new Vector3(-11.5f, 0f, -27.5f), Quaternion.identity, 1));
                specs.Add(new DefenseSpawnSpec("Prefab_TarPit", new Vector3(-5.5f, 0.02f, -10.5f), Quaternion.identity, 1));
                specs.Add(new DefenseSpawnSpec("Prefab_SpikeTrap", new Vector3(-2.2f, 0.02f, -25.0f), Quaternion.identity, 1));
                specs.Add(new DefenseSpawnSpec("Prefab_Barricade", new Vector3(-9.0f, 0f, -18.5f), Quaternion.identity, 1));

                if (tier >= 1)
                {
                    specs.Add(new DefenseSpawnSpec("Prefab_ShamanTotem", new Vector3(-1.5f, 0f, -27.5f), Quaternion.identity, 5));
                    specs.Add(new DefenseSpawnSpec("Prefab_Ballista", new Vector3(-14.5f, 0f, -18.5f), Quaternion.identity, 5));
                    specs.Add(new DefenseSpawnSpec("Prefab_Catapult", new Vector3(-6.5f, 0f, -34.0f), Quaternion.identity, 5));
                    specs.Add(new DefenseSpawnSpec("Prefab_Barricade", new Vector3(-2.2f, 0f, -28.0f), Quaternion.identity, 5));
                }
                if (tier >= 2)
                {
                    specs.Add(new DefenseSpawnSpec("Prefab_ShamanTotem", new Vector3(-10.5f, 0f, -34.5f), Quaternion.identity, 9));
                    specs.Add(new DefenseSpawnSpec("Prefab_Watchtower", new Vector3(3.5f, 0f, -34.0f), Quaternion.identity, 9));
                    specs.Add(new DefenseSpawnSpec("Prefab_SpikeTrap", new Vector3(-2.2f, 0.02f, -34.5f), Quaternion.identity, 9));
                }
            }
            else if (pattern == 1)
            {
                // MÀN 2, 6, 10: Tập trung hỏa lực ĐỎ RỰC ở Cánh Trái (+X) & Trung Lộ, mở hành lang Xanh Lá ở Cánh Phải (-X)
                formationName = "PHÁO ĐÀI BÃO SÉT CÁNH TRÁI (Mở góc mù Cánh Phải)";
                specs.Add(new DefenseSpawnSpec("Prefab_ShamanTotem", new Vector3(9.5f, 0f, -10.5f), Quaternion.identity, 2));
                specs.Add(new DefenseSpawnSpec("Prefab_Catapult", new Vector3(2.0f, 0f, -10.5f), Quaternion.identity, 2));
                specs.Add(new DefenseSpawnSpec("Prefab_Ballista", new Vector3(11.5f, 0f, -22.5f), Quaternion.identity, 2));
                specs.Add(new DefenseSpawnSpec("Prefab_Catapult", new Vector3(6.0f, 0f, -23.5f), Quaternion.identity, 2));
                specs.Add(new DefenseSpawnSpec("Prefab_Watchtower", new Vector3(10.5f, 0f, -27.5f), Quaternion.identity, 2));
                specs.Add(new DefenseSpawnSpec("Prefab_TarPit", new Vector3(6.0f, 0.02f, -10.5f), Quaternion.identity, 2));
                specs.Add(new DefenseSpawnSpec("Prefab_SpikeTrap", new Vector3(2.0f, 0.02f, -24.5f), Quaternion.identity, 2));
                specs.Add(new DefenseSpawnSpec("Prefab_Barricade", new Vector3(8.5f, 0f, -19.5f), Quaternion.identity, 2));

                if (tier >= 1)
                {
                    specs.Add(new DefenseSpawnSpec("Prefab_ShamanTotem", new Vector3(3.5f, 0f, -27.5f), Quaternion.identity, 6));
                    specs.Add(new DefenseSpawnSpec("Prefab_Ballista", new Vector3(13.5f, 0f, -19.5f), Quaternion.identity, 6));
                    specs.Add(new DefenseSpawnSpec("Prefab_Catapult", new Vector3(6.5f, 0f, -34.0f), Quaternion.identity, 6));
                    specs.Add(new DefenseSpawnSpec("Prefab_Barricade", new Vector3(2.0f, 0f, -27.5f), Quaternion.identity, 6));
                }
                if (tier >= 2)
                {
                    specs.Add(new DefenseSpawnSpec("Prefab_ShamanTotem", new Vector3(10.5f, 0f, -34.5f), Quaternion.identity, 10));
                    specs.Add(new DefenseSpawnSpec("Prefab_Watchtower", new Vector3(-6.0f, 0f, -34.0f), Quaternion.identity, 10));
                    specs.Add(new DefenseSpawnSpec("Prefab_SpikeTrap", new Vector3(-2.2f, 0.02f, -34.5f), Quaternion.identity, 10));
                }
            }
            else if (pattern == 2)
            {
                // MÀN 3, 7: Gọng Kìm Hai Cánh - Khóa chặt 2 bên sườn Trái (+X) & Phải (-X), hở khe Trung Lộ
                formationName = "GỌNG KÌM HAI CÁNH (Hở khe đột kích Trung Lộ)";
                // Gọng kìm Cánh Trái (+X)
                specs.Add(new DefenseSpawnSpec("Prefab_Catapult", new Vector3(10.0f, 0f, -10.5f), Quaternion.identity, 3));
                specs.Add(new DefenseSpawnSpec("Prefab_ShamanTotem", new Vector3(11.0f, 0f, -22.5f), Quaternion.identity, 3));
                specs.Add(new DefenseSpawnSpec("Prefab_Watchtower", new Vector3(9.5f, 0f, -27.5f), Quaternion.identity, 3));
                specs.Add(new DefenseSpawnSpec("Prefab_TarPit", new Vector3(10.0f, 0.02f, -18.5f), Quaternion.identity, 3));
                // Gọng kìm Cánh Phải (-X)
                specs.Add(new DefenseSpawnSpec("Prefab_Catapult", new Vector3(-10.5f, 0f, -10.5f), Quaternion.identity, 3));
                specs.Add(new DefenseSpawnSpec("Prefab_ShamanTotem", new Vector3(-11.5f, 0f, -22.5f), Quaternion.identity, 3));
                specs.Add(new DefenseSpawnSpec("Prefab_Ballista", new Vector3(-10.0f, 0f, -27.5f), Quaternion.identity, 3));
                specs.Add(new DefenseSpawnSpec("Prefab_TarPit", new Vector3(-10.5f, 0.02f, -18.5f), Quaternion.identity, 3));
                // Bảo vệ lõi căn cứ
                specs.Add(new DefenseSpawnSpec("Prefab_Ballista", new Vector3(-2.2f, 0f, -34.0f), Quaternion.identity, 3));
                specs.Add(new DefenseSpawnSpec("Prefab_SpikeTrap", new Vector3(-2.2f, 0.02f, -25.5f), Quaternion.identity, 3));

                if (tier >= 1)
                {
                    specs.Add(new DefenseSpawnSpec("Prefab_Ballista", new Vector3(13.5f, 0f, -19.5f), Quaternion.identity, 7));
                    specs.Add(new DefenseSpawnSpec("Prefab_Catapult", new Vector3(-14.0f, 0f, -19.5f), Quaternion.identity, 7));
                    specs.Add(new DefenseSpawnSpec("Prefab_ShamanTotem", new Vector3(-7.0f, 0f, -34.5f), Quaternion.identity, 7));
                    specs.Add(new DefenseSpawnSpec("Prefab_ShamanTotem", new Vector3(4.5f, 0f, -34.5f), Quaternion.identity, 7));
                }
            }
            else
            {
                // MÀN 4, 8: Phòng Tuyến Chéo Bậc Thang (Chữ Z) - Tuyến trên khóa Cánh Trái (+X), tuyến dưới khóa Cánh Phải (-X) -> A* uốn chữ S!
                formationName = "PHÒNG TUYẾN CHÉO CHỮ Z (Tử địa so le hai tầng)";
                // Tầng trên: Khóa Cánh Trái (+X)
                specs.Add(new DefenseSpawnSpec("Prefab_Catapult", new Vector3(9.0f, 0f, -10.5f), Quaternion.identity, 4));
                specs.Add(new DefenseSpawnSpec("Prefab_ShamanTotem", new Vector3(3.0f, 0f, -10.5f), Quaternion.identity, 4));
                specs.Add(new DefenseSpawnSpec("Prefab_TarPit", new Vector3(6.0f, 0.02f, -10.5f), Quaternion.identity, 4));
                specs.Add(new DefenseSpawnSpec("Prefab_Barricade", new Vector3(10.0f, 0f, -19.0f), Quaternion.identity, 4));
                // Tầng dưới: Khóa Cánh Phải (-X) & Trung Lộ
                specs.Add(new DefenseSpawnSpec("Prefab_Catapult", new Vector3(-9.5f, 0f, -23.0f), Quaternion.identity, 4));
                specs.Add(new DefenseSpawnSpec("Prefab_ShamanTotem", new Vector3(-4.0f, 0f, -24.5f), Quaternion.identity, 4));
                specs.Add(new DefenseSpawnSpec("Prefab_Ballista", new Vector3(-12.0f, 0f, -27.5f), Quaternion.identity, 4));
                specs.Add(new DefenseSpawnSpec("Prefab_Watchtower", new Vector3(-7.5f, 0f, -34.0f), Quaternion.identity, 4));
                specs.Add(new DefenseSpawnSpec("Prefab_TarPit", new Vector3(-7.0f, 0.02f, -26.5f), Quaternion.identity, 4));
                specs.Add(new DefenseSpawnSpec("Prefab_SpikeTrap", new Vector3(-2.2f, 0.02f, -34.5f), Quaternion.identity, 4));

                if (tier >= 1)
                {
                    specs.Add(new DefenseSpawnSpec("Prefab_Ballista", new Vector3(12.5f, 0f, -10.5f), Quaternion.identity, 8));
                    specs.Add(new DefenseSpawnSpec("Prefab_Catapult", new Vector3(-2.0f, 0f, -34.5f), Quaternion.identity, 8));
                    specs.Add(new DefenseSpawnSpec("Prefab_ShamanTotem", new Vector3(4.5f, 0f, -34.0f), Quaternion.identity, 8));
                    specs.Add(new DefenseSpawnSpec("Prefab_Barricade", new Vector3(-7.5f, 0f, -20.0f), Quaternion.identity, 8));
                }
            }

            return specs;
        }

        private readonly List<DefenseSpawnSpec> VillageDefenseSpecs = new List<DefenseSpawnSpec>();

        /// <summary>
        /// Dọn dẹp sạch sẽ 100% toàn bộ công trình phòng thủ, bẫy chông, tháp nỏ, máy bắn đá được sinh ra trong chế độ Công Thành (Assault),
        /// đảm bảo khi qua màn mới sẽ được làm mới nguyên vẹn, và khi chuyển sang chế độ Thủ Thành (Tower Defense) thì sân đấu sạch bong.
        /// </summary>
        public void CleanAllAssaultDefenses()
        {
            // 1. Xóa container Assault_Village_Defenses chứa toàn bộ vũ khí động sinh ra cho màn chơi
            GameObject container = GameObject.Find("Assault_Village_Defenses");
            if (container != null)
            {
                foreach (var u in container.GetComponentsInChildren<Unit.Unit>(true))
                {
                    if (u != null && Utility.HealthBarCanvas.Instance != null)
                    {
                        Utility.HealthBarCanvas.Instance.Unregister(u);
                    }
                }
                container.name = "[Disposed_Assault_Defenses]";
                container.SetActive(false);
                Destroy(container);
            }

            // 2. Chỉ xóa các vũ khí có gắn AssaultDefenseMarker (TUYỆT ĐỐI không xóa hàng rào, chòi, cầu mặc định của scene)
            var markers = FindObjectsByType<AssaultDefenseMarker>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var m in markers)
            {
                if (m != null && m.gameObject != null)
                {
                    if (m.TryGetComponent(out Unit.Unit u) && Utility.HealthBarCanvas.Instance != null)
                    {
                        Utility.HealthBarCanvas.Instance.Unregister(u);
                    }
                    m.gameObject.name = "[Disposed_Defense_Marker]";
                    m.gameObject.SetActive(false);
                    Destroy(m.gameObject);
                }
            }

            // 3. Xóa sạch bộ nhớ đột phá chiến thuật
            if (LlamAcademy.Dinos.AI.TacticalBreachMemory.Instance != null)
            {
                LlamAcademy.Dinos.AI.TacticalBreachMemory.Instance.ClearAll();
            }

            // 4. Dọn sạch toàn bộ NPC quân thủ thành (TribalWarriors / Defenders)
            var enemyAI = Enemy.EnemyAIController.Instance != null ? Enemy.EnemyAIController.Instance : FindFirstObjectByType<Enemy.EnemyAIController>();
            if (enemyAI != null)
            {
                enemyAI.ClearAllDefenders(includePlayerPlaced: true);
            }
            var allDefenders = FindObjectsByType<Enemy.Defender>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var def in allDefenders)
            {
                if (def != null && def.gameObject != null)
                {
                    if (Utility.HealthBarCanvas.Instance != null) Utility.HealthBarCanvas.Instance.Unregister(def);
                    def.gameObject.SetActive(false);
                    Destroy(def.gameObject);
                }
            }

            // 5. Dọn dẹp thanh máu mồ côi
            if (Utility.HealthBarCanvas.Instance != null)
            {
                Utility.HealthBarCanvas.Instance.ClearOrphaned();
            }
        }

        /// <summary>
        /// Tìm vị trí mặt đất bằng phẳng, an toàn và không chồng chéo cho mỗi công trình phòng thủ trong chế độ Công Thành:
        /// - Tránh chồng lên Lều, Chòi Canh, Cổng Vòm, Dốc Gỗ, Cầu Gỗ và Căn Cứ Làng.
        /// - Tránh chồng lên các vũ khí phòng thủ khác đã được đặt trước đó.
        /// - Tuyệt đối không bám lên mặt cầu gỗ cao (giới hạn cao độ Y trong khoảng [-0.15, 0.55]).
        /// </summary>
        private Vector3 ResolveSafeAssaultDefensePosition(
            Vector3 desiredPos,
            float minDefenseSpacing,
            List<(Vector3 pos, float radius)> blockedFootprints,
            List<Vector3> placedDefensePositions)
        {
            bool IsClear(Vector3 p)
            {
                if (p.x < -17.5f || p.x > 17.5f || p.z < -35.5f || p.z > -8.5f) return false;

                for (int i = 0; i < blockedFootprints.Count; i++)
                {
                    Vector3 bp = blockedFootprints[i].pos;
                    float dx = p.x - bp.x;
                    float dz = p.z - bp.z;
                    float r = blockedFootprints[i].radius;
                    if (dx * dx + dz * dz < r * r) return false;
                }

                float minSq = minDefenseSpacing * minDefenseSpacing;
                for (int i = 0; i < placedDefensePositions.Count; i++)
                {
                    Vector3 pp = placedDefensePositions[i];
                    float dx = p.x - pp.x;
                    float dz = p.z - pp.z;
                    if (dx * dx + dz * dz < minSq) return false;
                }

                return true;
            }

            float SampleFlatGroundY(Vector3 p)
            {
                if (UnityEngine.AI.NavMesh.SamplePosition(new Vector3(p.x, 0.25f, p.z), out UnityEngine.AI.NavMeshHit navHit, 1.5f, UnityEngine.AI.NavMesh.AllAreas))
                {
                    if (navHit.position.y >= -0.25f && navHit.position.y <= 0.55f)
                    {
                        return navHit.position.y;
                    }
                }
                int groundMask = ~LayerMask.GetMask("Ignore Raycast", "Dinos", "Enemies", "Dino Attack Radius", "Enemy Attack Radius");
                if (Physics.Raycast(new Vector3(p.x, 4.0f, p.z), Vector3.down, out RaycastHit groundHit, 10f, groundMask, QueryTriggerInteraction.Ignore))
                {
                    if (groundHit.point.y >= -0.25f && groundHit.point.y <= 0.55f)
                    {
                        return groundHit.point.y;
                    }
                }
                return 0.0f;
            }

            Vector3 best = new Vector3(
                Mathf.Clamp(desiredPos.x, -17.0f, 17.0f),
                0f,
                Mathf.Clamp(desiredPos.z, -35.0f, -9.0f));

            if (IsClear(best))
            {
                best.y = SampleFlatGroundY(best);
                return best;
            }

            // Quét xoắn ốc mở rộng để đẩy nhẹ ra khoảng sân trống gần nhất (giữ nguyên cánh chiến thuật)
            float[] radii = { 1.6f, 3.0f, 4.5f, 6.2f, 8.0f };
            for (int rIdx = 0; rIdx < radii.Length; rIdx++)
            {
                float r = radii[rIdx];
                for (int step = 0; step < 12; step++)
                {
                    float angle = (step / 12f) * Mathf.PI * 2f;
                    Vector3 candidate = new Vector3(
                        best.x + Mathf.Cos(angle) * r,
                        0f,
                        best.z + Mathf.Sin(angle) * r);
                    if (IsClear(candidate))
                    {
                        candidate.y = SampleFlatGroundY(candidate);
                        return candidate;
                    }
                }
            }

            best.y = SampleFlatGroundY(best);
            return best;
        }

        public void SetupVillageDefensesForLevel(int level)
        {
            // 0. Dọn sạch 100% công trình và clone phòng thủ cũ để làm mới hoàn toàn
            CleanAllAssaultDefenses();

            // 1. Phục hồi toàn bộ tường trong làng
            var allWalls = FindObjectsByType<Unit.Wall>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var wall in allWalls)
            {
                if (wall != null)
                {
                    wall.FullRestore();
                }
            }

            // 2. Khởi tạo/Hồi phục máu Căn cứ làng theo cấp độ màn chơi (1000 HP + 350 HP mỗi màn)
            EnsureVillageBase();
            if (PrehistoricGameplayManager.Instance != null)
            {
                PrehistoricGameplayManager.Instance.EnsureScenicFortressWalkways();
                PrehistoricGameplayManager.Instance.RestoreAllVillageBarricades();
                PrehistoricGameplayManager.Instance.ConfigureAllVillageFortifications(level);
                PrehistoricGameplayManager.Instance.EnsureVillageBridgesDestructible();
            }
            if (VillageBase != null)
            {
                int baseHp = 1000 + (level - 1) * 350;
                VillageBase.RestoreBase(baseHp);
            }

            // 3. Dựng mới toàn bộ công trình phòng thủ làng tương ứng với màn hiện tại dưới một container chuyên biệt
            GameObject rootDefenses = new GameObject("Assault_Village_Defenses");

            // Tính toán hệ số cường hóa vũ khí phòng thủ làng theo cấp màn (+15% máu, +10% sát thương mỗi màn)
            float levelHpMult = 1.0f + (level - 1) * 0.15f;
            float levelDmgMult = 1.0f + (level - 1) * 0.10f;
            var activeMap = Environment.PrehistoricMapManager.CurrentMap;
            if (activeMap == Environment.PrehistoricMapType.VolcanicGorge)
            {
                levelHpMult *= 1.35f;
                levelDmgMult *= 1.25f;
            }
            else if (activeMap == Environment.PrehistoricMapType.GlacialTundra)
            {
                levelHpMult *= 1.50f;
                levelDmgMult *= 1.35f;
            }

            // Thu thập tọa độ toàn bộ công trình có sẵn trong Scene (Chòi, Lều, Cầu, Cổng vòm, Căn cứ)
            // để chống chồng chéo / lọt vào trong nhà / trôi lên cầu gỗ khi dựng vũ khí Công Thành
            var blockedFootprints = new List<(Vector3 pos, float radius)>();
            var existingUnits = FindObjectsByType<Unit.Unit>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var eu in existingUnits)
            {
                if (eu == null || !eu.gameObject.activeInHierarchy) continue;
                string en = eu.gameObject.name.ToLowerInvariant();
                if (en.Contains("big tower") || en.Contains("arch entry") || en.Contains("ramp_tribal"))
                {
                    blockedFootprints.Add((eu.transform.position, 4.6f));
                }
                else if (en.Contains("bridge_tribal"))
                {
                    blockedFootprints.Add((eu.transform.position, 3.8f));
                }
                else if (en.Contains("hut") || en.Contains("tent") || en.Contains("watchtower"))
                {
                    blockedFootprints.Add((eu.transform.position, 3.6f));
                }
                else if (eu is Unit.PrehistoricVillageBase)
                {
                    blockedFootprints.Add((eu.transform.position, 5.2f));
                }
            }

            var placedDefensePositions = new List<Vector3>();
            var levelSpecs = GetTacticalDefenseLayoutForLevel(level, out string formationName);
            foreach (var spec in levelSpecs)
            {
                if (level < spec.MinLevel) continue;

                GameObject prefab = Resources.Load<GameObject>($"Prefabs/Prehistoric/{spec.PrefabName}");
#if UNITY_EDITOR
                if (prefab == null)
                {
                    prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Prehistoric/{spec.PrefabName}.prefab");
                }
#endif
                if (prefab != null)
                {
                    bool isTrap = spec.PrefabName.Contains("SpikeTrap") || spec.PrefabName.Contains("TarPit");
                    bool isBarricade = spec.PrefabName.Contains("Barricade");
                    float minDefenseSpacing = isTrap ? 2.4f : 3.2f;

                    // 1. Dò vị trí an toàn tuyệt đối: không chồng lên công trình Scene (Lều/Chòi/Cầu/Dốc) và không đè lên vũ khí đã đặt,
                    // đồng thời bám đúng cao độ mặt đất (không bị kéo lơ lửng lên cầu gỗ cao Y > 0.65m)!
                    Vector3 spawnPos = ResolveSafeAssaultDefensePosition(spec.Position, minDefenseSpacing, blockedFootprints, placedDefensePositions);
                    if (isTrap)
                    {
                        spawnPos.y += 0.03f;
                    }

                    // 2. Định hướng quay ĐÚNG về phía khu vực dàn trận khủng long phía Bắc (+Z = +25m) để sẵn sàng chiến đấu!
                    Quaternion spawnRot = Quaternion.identity;
                    if (!isBarricade && !isTrap)
                    {
                        Vector3 dinoStagingTarget = new Vector3(spawnPos.x * 0.35f, spawnPos.y, 25.0f);
                        Vector3 aimDir = dinoStagingTarget - spawnPos;
                        aimDir.y = 0f;
                        if (aimDir.sqrMagnitude > 0.01f)
                        {
                            spawnRot = Quaternion.LookRotation(aimDir.normalized, Vector3.up);
                        }
                    }

                    // Đảm bảo tuyệt đối không có góc nghiêng trục X hay Z (0 pitch, 0 roll, đứng thẳng 100%)
                    Vector3 eulerClean = spawnRot.eulerAngles;
                    spawnRot = Quaternion.Euler(0f, eulerClean.y, 0f);

                    GameObject spawned = Instantiate(prefab, spawnPos, spawnRot, rootDefenses.transform);
                    spawned.SetActive(true);
                    spawned.transform.rotation = spawnRot;
                    spawned.AddComponent<AssaultDefenseMarker>();
                    placedDefensePositions.Add(spawnPos);

                    // Bảo đảm 100% Renderer & GameObject con của vũ khí đều được bật hiển thị (không bao giờ bị tàng hình)
                    foreach (var childT in spawned.GetComponentsInChildren<Transform>(true))
                    {
                        if (childT != null && !childT.name.Contains("HealthBar")) childT.gameObject.SetActive(true);
                    }
                    foreach (var r in spawned.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r != null) r.enabled = true;
                    }

                    if (spawned.TryGetComponent(out Unit.Unit unitComp))
                    {
                        int baseUnitHp = unitComp.MaxHealth > 0 ? unitComp.MaxHealth : 350;
                        int scaledHp = Mathf.RoundToInt(baseUnitHp * levelHpMult);
                        unitComp.MaxHealth = scaledHp;
                        unitComp.Health = scaledHp;

                        unitComp.EnsureHealthBarAttached();
                        if (Utility.HealthBarCanvas.Instance != null)
                        {
                            Utility.HealthBarCanvas.Instance.CreateHealthBarForUnit(unitComp);
                        }
                    }

                    // Tùy biến sát thương chiến đấu theo từng loại vũ khí
                    if (spawned.TryGetComponent(out Unit.CatapultTower ct))
                    {
                        ct.SetDamage(Mathf.RoundToInt(50 * levelDmgMult));
                    }
                    else if (spawned.TryGetComponent(out Unit.BallistaTower bt))
                    {
                        bt.SetDamage(Mathf.RoundToInt(70 * levelDmgMult));
                    }
                    else if (spawned.TryGetComponent(out Unit.TeslaTower tt))
                    {
                        tt.SetDamage(Mathf.RoundToInt(25 * levelDmgMult));
                    }
                }
            }

            // 4. Cập nhật NavMesh sau khi đặt công trình mới
            if (NavMeshManager.Instance != null)
            {
                NavMeshManager.Instance.NavMeshUpdatedByObstacles();
                NavMeshManager.Instance.RecalculateTriangulation(false);
            }

            // 5. Làm mới và hồi phục toàn bộ NPC Thợ săn / Cung thủ phòng thủ làng theo quy định nghiêm ngặt của màn
            EnemyAIController enemyAI = EnemyAIController.Instance != null ? EnemyAIController.Instance : FindFirstObjectByType<EnemyAIController>();
            if (enemyAI != null)
            {
                enemyAI.ResetDefendersToExactCount(PrehistoricGameplayManager.GetTargetDefendersForWave(level));
            }

            // 6. Phân tích trước ma trận chiến thuật, cập nhật AI Director [F1] và khóa lộ trình Heatmap cho Màn Công Thành này
            if (AI.ThreatAwarePathfinding.Instance != null)
            {
                Vector3 assaultSpawnPos = new Vector3(0f, 0f, 25f);
                Vector3 assaultBasePos = VillageBase != null ? VillageBase.transform.position : new Vector3(-2.23f, 0f, -38.26f);
                AI.ThreatAwarePathfinding.Instance.UnlockTacticalPaths();
                AI.ThreatAwarePathfinding.Instance.AnalyzeDefenseLayoutOnce(assaultSpawnPos, assaultBasePos);
                AI.ThreatAwarePathfinding.Instance.LockTacticalPathsForAssault();
            }
            if (AI.PrehistoricNeuralDirector.Instance != null)
            {
                AI.PrehistoricNeuralDirector.Instance.Predict(level);
            }
            if (AI.ThreatHeatmapVisualizer.HasInstance && AI.ThreatHeatmapVisualizer.Instance.IsHeatmapVisible)
            {
                AI.ThreatHeatmapVisualizer.Instance.UpdateHeatmapTexture();
                AI.ThreatHeatmapVisualizer.Instance.RefreshVisualPaths();
            }
            if (PrehistoricGameplayManager.Instance != null && !string.IsNullOrEmpty(formationName))
            {
                PrehistoricGameplayManager.Instance.ShowAnnouncement($"⚔️ MÀN {level}: {formationName}", 4.0f);
            }
        }

        public void NextAssaultLevel()
        {
            AssaultLevel++;
            // QUAN TRỌNG: Phải chuyển AssaultPhase sang Setup NGAY LẬP TỨC để tránh AutoSaveAssaultRun
            // nhận diện nhầm là Victory rồi cộng dồn thêm +1 lần nữa làm nhảy cóc màn chơi!
            AssaultPhase = PrehistoricAssaultPhase.Setup;
            if (RoundManager.Instance != null)
            {
                RoundManager.Instance.SetCurrentRound(AssaultLevel);
                RoundManager.Instance.State = GameState.Setup;
            }

            if (Environment.PrehistoricMapManager.CurrentMap == Environment.PrehistoricMapType.AncientValley && AssaultLevel >= 10)
            {
                Save.PrehistoricSaveManager.Instance?.UnlockMap(Environment.PrehistoricMapType.VolcanicGorge, PrehistoricGameMode.DinoAssault);
            }
            else if (Environment.PrehistoricMapManager.CurrentMap == Environment.PrehistoricMapType.VolcanicGorge && AssaultLevel >= 10)
            {
                Save.PrehistoricSaveManager.Instance?.UnlockMap(Environment.PrehistoricMapType.GlacialTundra, PrehistoricGameMode.DinoAssault);
            }

            // Dọn dẹp sạch toàn bộ khủng long và công trình đợt trước khi qua màn mới
            ClearAllDinos();
            CleanAllAssaultDefenses();

            // Khôi phục 100% Căn Cứ Làng và gia cố phòng tuyến làng (Vũ khí, máy bắn đá, tháp nỏ, tạo sét, bẫy chông)
            SetupVillageDefensesForLevel(AssaultLevel);
            int fullBaseHp = 1000 + (AssaultLevel - 1) * 350;
            if (VillageBase != null)
            {
                VillageBase.RestoreBase(fullBaseHp);
            }

            // Cung cấp đúng lượng thịt cố định của màn mới
            int nextMeat = GetFixedMeatForLevel(AssaultLevel);
            DinoSpawner spawner = DinoSpawner.Instance != null ? DinoSpawner.Instance : FindFirstObjectByType<DinoSpawner>();
            if (spawner != null)
            {
                spawner.ResourcesToSpend = nextMeat;
                spawner.AllowPlacingDinos = true;
                spawner.ChangeActiveDino(null);
            }
            SelectDino(null);
            _DefeatCheckTimer = 0f;

            if (Utility.HealthBarCanvas.Instance != null)
            {
                Utility.HealthBarCanvas.Instance.ClearOrphaned();
            }

            // Lưu chuẩn xác màn mới đã bước vào (Màn AssaultLevel)
            Save.PrehistoricSaveManager.Instance?.AutoSaveCurrentRun(hasActiveRun: true);

            Debug.Log($"<color=cyan>[Assault Level Up]</color> Tiến vào Màn {AssaultLevel}! Đã dọn sạch khủng long cũ, cấp thịt dồi dào cho màn mới!");
        }

        public void RetryCurrentAssaultLevel()
        {
            Time.timeScale = 1.0f;
            ClearAllDinos();
            CleanAllAssaultDefenses();
            if (PrehistoricGameplayManager.Instance != null)
            {
                PrehistoricGameplayManager.Instance.CleanAllGameplayGarbage();
                PrehistoricGameplayManager.Instance.RestoreAllVillageBarricades();
            }

            DinoSpawner retrySpawner = DinoSpawner.Instance != null ? DinoSpawner.Instance : FindFirstObjectByType<DinoSpawner>();
            if (retrySpawner != null) retrySpawner.AllowPlacingDinos = true;

            // 1. Phục hồi toàn bộ tường trong làng
            var allWalls = FindObjectsByType<Unit.Wall>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var wall in allWalls)
            {
                if (wall != null) wall.FullRestore();
            }

            // 2. Khởi tạo/Hồi phục máu Căn cứ làng theo cấp độ màn chơi
            EnsureVillageBase();
            if (VillageBase != null)
            {
                int baseHp = 1000 + (AssaultLevel - 1) * 350;
                VillageBase.RestoreBase(baseHp);
            }

            // 3. Tái thiết lập phòng tuyến làng cho màn hiện tại
            SetupVillageDefensesForLevel(AssaultLevel);

            if (Utility.HealthBarCanvas.HasInstance)
            {
                Utility.HealthBarCanvas.Instance.ClearOrphaned();
            }

            if (NavMeshManager.Instance != null)
            {
                NavMeshManager.Instance.RecalculateTriangulation(false);
            }

            // 4. Cấp lại đúng số lượng thịt cố định của màn và mở lại quyền đặt quân
            int targetMeat = GetFixedMeatForLevel(AssaultLevel);
            DinoSpawner spawner = DinoSpawner.Instance != null ? DinoSpawner.Instance : FindFirstObjectByType<DinoSpawner>();
            if (spawner != null)
            {
                spawner.ResourcesToSpend = targetMeat;
                spawner.AllowPlacingDinos = true;
                spawner.ChangeActiveDino(null);
            }
            SelectDino(null);

            AssaultPhase = PrehistoricAssaultPhase.Setup;
            if (RoundManager.Instance != null)
            {
                RoundManager.Instance.SetCurrentRound(AssaultLevel);
                RoundManager.Instance.State = GameState.Setup;
            }

            if (LlamAcademy.Dinos.AI.TacticalBreachMemory.Instance != null)
            {
                LlamAcademy.Dinos.AI.TacticalBreachMemory.Instance.ClearAll();
            }

            _DefeatCheckTimer = 0f;

            if (AR.ARTabletopController.Instance != null && AR.ARTabletopController.Instance.IsARModeActive)
            {
                AR.ARTabletopController.Instance.RefreshARState();
            }

            // Tự động lưu tiến trình chuẩn bị cho Màn AssaultLevel (luôn giữ đúng màn hiện tại, không lùi màn)
            Save.PrehistoricSaveManager.Instance?.AutoSaveCurrentRun(hasActiveRun: true);

            Debug.Log($"<color=cyan>[Assault Retry]</color> Đã làm mới 100% chiến trường Màn {AssaultLevel}!");
        }

        
        public void StartNewAssaultFromMenu()
        {
            SetGameMode(PrehistoricGameMode.DinoAssault);
            AssaultLevel = 1;
            ClearAllDinos();
            CleanAllAssaultDefenses();
            SetupVillageDefensesForLevel(1);

            DinoSpawner spawner = DinoSpawner.Instance != null ? DinoSpawner.Instance : FindFirstObjectByType<DinoSpawner>();
            if (spawner != null)
            {
                spawner.AllowPlacingDinos = true;
                spawner.ResourcesToSpend = GetFixedMeatForLevel(1);
            }

            AssaultPhase = PrehistoricAssaultPhase.Setup;
            if (RoundManager.Instance != null)
            {
                RoundManager.Instance.SetCurrentRound(AssaultLevel);
                RoundManager.Instance.State = GameState.Setup;
            }

            if (Save.PrehistoricSaveManager.Instance != null)
            {
                var prof = Save.PrehistoricSaveManager.Instance.GetAssaultProfile(Environment.PrehistoricMapManager.CurrentMap);
                if (prof != null)
                {
                    prof.AssaultLevel = 1;
                    prof.Meat = GetFixedMeatForLevel(1);
                    prof.HasActiveRun = true;
                }
                Save.PrehistoricSaveManager.Instance.AutoSaveAssaultRun(true);
            }

            Audio.PrehistoricAudioManager.Instance?.PlayBgmForMode(PrehistoricGameMode.DinoAssault);
            Debug.Log("<color=cyan>[Assault]</color> Khởi động chiến dịch Công Thành từ Màn 1!");
        }

        public void SyncStateFromAccountSwitch(int level, int meat)
        {
            AssaultLevel = Mathf.Max(1, level);
            AssaultPhase = PrehistoricAssaultPhase.Setup;

            DinoSpawner spawner = DinoSpawner.Instance != null ? DinoSpawner.Instance : FindAnyObjectByType<DinoSpawner>();
            if (spawner != null)
            {
                int targetMeat = Mathf.Max(meat, GetFixedMeatForLevel(AssaultLevel));
                spawner.ResourcesToSpend = targetMeat;
            }

            if (UI.PrehistoricMainMenu.IsAnyMenuOrAuthOpen)
            {
                ClearAllDinos();
                CleanAllAssaultDefenses();
                int fullBaseHp = 1000 + (AssaultLevel - 1) * 350;
                if (Unit.PrehistoricVillageBase.Instance != null)
                {
                    Unit.PrehistoricVillageBase.Instance.RestoreBase(fullBaseHp);
                }
            }
        }

        public void LoadAssaultLevel(int targetLevel, int savedMeat, int savedHp)
        {
            SetGameMode(PrehistoricGameMode.DinoAssault);

            AssaultLevel = Mathf.Max(1, targetLevel);
            ClearAllDinos();
            CleanAllAssaultDefenses();
            SetupVillageDefensesForLevel(AssaultLevel);

            DinoSpawner spawner = DinoSpawner.Instance != null ? DinoSpawner.Instance : FindAnyObjectByType<DinoSpawner>();
            if (spawner != null)
            {
                spawner.AllowPlacingDinos = true;
                int targetMeat = Mathf.Max(savedMeat, GetFixedMeatForLevel(AssaultLevel));
                spawner.ResourcesToSpend = targetMeat;
            }

            // Luôn đảm bảo Căn Cứ Làng khi bắt đầu màn mới hoặc nạp màn chơi được hồi phục 100% đầy đủ theo cấp màn
            int fullBaseHp = 1000 + (AssaultLevel - 1) * 350;
            if (Unit.PrehistoricVillageBase.Instance != null)
            {
                Unit.PrehistoricVillageBase.Instance.RestoreBase(fullBaseHp);
            }

            AssaultPhase = PrehistoricAssaultPhase.Setup;
            if (RoundManager.Instance != null)
            {
                RoundManager.Instance.SetCurrentRound(AssaultLevel);
                RoundManager.Instance.State = GameState.Setup;
            }

            if (UI.PrehistoricMainMenu.Instance != null)
            {
                UI.PrehistoricMainMenu.Instance.IsOpen = false;
            }

            Audio.PrehistoricAudioManager.Instance?.PlayBgmForMode(PrehistoricGameMode.DinoAssault);
            Save.PrehistoricSaveManager.Instance?.AutoSaveCurrentRun(hasActiveRun: true);
            Debug.Log($"<color=cyan>[Assault]</color> Đã tải chiến dịch Công Thành: Màn {AssaultLevel} ({savedMeat} Thịt, Căn cứ {fullBaseHp} HP đầy đủ)!");
        }

        public void ContinueAssaultFromMenu()
        {
            int targetLevel = 1;
            int savedMeat = 200;

            if (Save.PrehistoricSaveManager.Instance != null)
            {
                Save.PrehistoricSaveManager.Instance.LoadSaveData();
                var prof = Save.PrehistoricSaveManager.Instance.GetAssaultProfile(Environment.PrehistoricMapManager.CurrentMap);
                if (prof != null)
                {
                    targetLevel = Mathf.Max(1, prof.AssaultLevel);
                    savedMeat = GetFixedMeatForLevel(targetLevel);
                }
            }

            int fullHp = 1000 + (targetLevel - 1) * 350;
            LoadAssaultLevel(targetLevel, savedMeat, fullHp);
        }

        public void RestartAssaultFromLevel1()
        {
            AssaultLevel = 1;
            ClearAllDinos();
            CleanAllAssaultDefenses();
            DinoSpawner restartSpawner = DinoSpawner.Instance != null ? DinoSpawner.Instance : FindFirstObjectByType<DinoSpawner>();
            if (restartSpawner != null) restartSpawner.AllowPlacingDinos = true;

            var allWalls = FindObjectsByType<Unit.Wall>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var wall in allWalls)
            {
                if (wall != null) wall.FullRestore();
            }

            EnsureVillageBase();
            if (VillageBase != null)
            {
                VillageBase.RestoreBase(1000);
            }

            SetupVillageDefensesForLevel(1);

            DinoSpawner spawner = DinoSpawner.Instance != null ? DinoSpawner.Instance : FindFirstObjectByType<DinoSpawner>();
            if (spawner != null)
            {
                spawner.ResourcesToSpend = GetFixedMeatForLevel(1);
                spawner.AllowPlacingDinos = true;
                spawner.ChangeActiveDino(null);
            }
            SelectDino(null);

            AssaultPhase = PrehistoricAssaultPhase.Setup;
            if (RoundManager.Instance != null)
            {
                RoundManager.Instance.SetCurrentRound(AssaultLevel);
                RoundManager.Instance.State = GameState.Setup;
            }

            if (LlamAcademy.Dinos.AI.TacticalBreachMemory.Instance != null)
            {
                LlamAcademy.Dinos.AI.TacticalBreachMemory.Instance.ClearAll();
            }

            _DefeatCheckTimer = 0f;
            Save.PrehistoricSaveManager.Instance?.AutoSaveCurrentRun(hasActiveRun: true);
            Debug.Log("<color=cyan>[Assault Reset]</color> Chơi lại chế độ Công Thành từ Màn 1!");
        }

        public void ClearAllDinos()
        {
            // 1. Quét dọn triệt để TOÀN BỘ khủng long/quái vật kể cả inactive hoặc đang trong animation ngã chết
            var allUnits = FindObjectsByType<Unit.Unit>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var d in allUnits)
            {
                if (d == null || d.gameObject == null) continue;

                // Bỏ qua các ghost unit đang preview đặt quân
                if (d.transform.parent != null && d.transform.parent.name.IndexOf("Visualization", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                string n = d.gameObject.name.ToLowerInvariant();
                bool isDino = (d is Unit.Dino || d is Unit.PrehistoricDinoBase || d is Unit.RunnerDino || d is Unit.FlyingUnit || d is Unit.SiegeDino || d is Unit.BossDino)
                    || n.Contains("dino") || n.Contains("raptor") || n.Contains("ankyl") || n.Contains("ptero") || n.Contains("trex") || n.Contains("t-rex");

                if (isDino)
                {
                    if (Utility.HealthBarCanvas.Instance != null) Utility.HealthBarCanvas.Instance.Unregister(d);
                    d.gameObject.SetActive(false);
                    Destroy(d.gameObject);
                }
            }

            // 2. Dọn sạch toàn bộ NPC quân thủ thành (TribalWarriors / Defenders)
            var enemyAI = Enemy.EnemyAIController.Instance != null ? Enemy.EnemyAIController.Instance : FindFirstObjectByType<Enemy.EnemyAIController>();
            if (enemyAI != null)
            {
                enemyAI.ClearAllDefenders(includePlayerPlaced: true);
            }
            var allDefenders = FindObjectsByType<Enemy.Defender>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var def in allDefenders)
            {
                if (def != null && def.gameObject != null)
                {
                    if (Utility.HealthBarCanvas.Instance != null) Utility.HealthBarCanvas.Instance.Unregister(def);
                    def.gameObject.SetActive(false);
                    Destroy(def.gameObject);
                }
            }

            if (RoundManager.Instance != null)
            {
                RoundManager.Instance.ClearActiveDinos();
            }

            // 3. Dọn dẹp triệt để các đạn bay, rác scene, mũi tên rơi
            if (PrehistoricGameplayManager.Instance != null)
            {
                PrehistoricGameplayManager.Instance.CleanAllGameplayGarbage();
            }

            // 4. Xóa sạch toàn bộ thanh máu mồ côi
            if (Utility.HealthBarCanvas.Instance != null)
            {
                Utility.HealthBarCanvas.Instance.ClearOrphaned();
            }
        }

        private void DrawAssaultVictoryModal()
        {
            GUI.depth = -1000;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.DrawTexture(new Rect(0, 0, Mobile.MobileUIHelper.ScreenWidth, Mobile.MobileUIHelper.ScreenHeight), Texture2D.whiteTexture);
            GUI.color = Color.white;

            float width = Mathf.Min(740f, Mobile.MobileUIHelper.ScreenWidth - 24f);
            float height = 400f;
            float x = (Mobile.MobileUIHelper.ScreenWidth - width) / 2f;
            float y = (Mobile.MobileUIHelper.ScreenHeight - height) / 2f;

            Rect modalRect = new Rect(x, y, width, height);
            Mobile.MobileUIHelper.RegisterUIRect(modalRect);

            GUILayout.BeginArea(modalRect, GUI.skin.window);
            GUILayout.Space(10);
            GUILayout.Label("<size=22><b><color=#FFD700>🏆 CHIẾM THÀNH THÀNH CÔNG! 🏆</color></b></size>", GUI.skin.label);
            GUILayout.Label($"<size=15>Bầy khủng long của bạn đã san phẳng Căn Cứ Làng Bộ Lạc ở <b>Màn {AssaultLevel}</b>!</size>");
            GUILayout.Space(12);

            GUILayout.BeginVertical(GUI.skin.box);
            int nextLvl = AssaultLevel + 1;
            int nextWeapons = GetTargetDefenseCountForLevel(nextLvl);
            int nextDefenders = PrehistoricGameplayManager.GetTargetDefendersForWave(nextLvl);
            int nextBaseHp = 1000 + (nextLvl - 1) * 350;

            GUILayout.Label("<size=14><b><color=#55FF55>📊 THÔNG SỐ ĐỘ KHÓ MÀN TIẾP THEO (MÀN " + nextLvl + "):</color></b></size>");
            GUILayout.Label($"• <b>Dàn trận màn mới</b>: Làm sạch chiến trường, cấp {250 + (nextLvl - 1) * 75} Thịt để tự do bố trí đội quân mới!\n" +
                            $"• <b>Phòng tuyến Vũ khí Làng</b>: {nextWeapons} công trình phòng thủ (Máy bắn đá, Tháp nỏ, Cột sét, Bẫy gai)\n" +
                            $"• <b>Quân phòng thủ Làng (NPC)</b>: {nextDefenders} quân phòng thủ bộ lạc\n" +
                            $"• <b>Máu Căn Cứ Làng</b>: {nextBaseHp} HP (+350 HP)\n" +
                            $"• <b>Chiến thuật</b>: Lựa chọn chủng loại khủng long phù hợp để đột phá và chiếm thành!");
            GUILayout.EndVertical();

            GUILayout.Space(16);
            GUILayout.BeginHorizontal();

            GUI.backgroundColor = new Color(0.2f, 0.85f, 0.3f);
            if (GUILayout.Button("<b><size=14>⚔️ QUA MÀN KẾ TIẾP\n(TĂNG ĐỘ KHÓ)</size></b>", GUILayout.Height(55)))
            {
                NextAssaultLevel();
            }

            GUI.backgroundColor = new Color(0.9f, 0.45f, 0.2f);
            if (GUILayout.Button($"<b><size=14>🔄 CHƠI LẠI MÀN {AssaultLevel}</size></b>", GUILayout.Height(55)))
            {
                RetryCurrentAssaultLevel();
            }

            GUI.backgroundColor = new Color(0.2f, 0.8f, 0.7f);
            if (GUILayout.Button("<b><size=14>💾 LƯU GAME\n(CHỌN KHE)</size></b>", GUILayout.Height(55)))
            {
                UI.PrehistoricSaveLoadDialog.EnsureInstance().OpenSaveDialog(PrehistoricGameMode.DinoAssault);
            }

            GUI.backgroundColor = new Color(0.2f, 0.65f, 0.95f);
            if (GUILayout.Button("<b><size=14>🏠 MENU CHÍNH\n(LƯU TIẾN TRÌNH)</size></b>", GUILayout.Height(55)))
            {
                ReturnToMainMenu();
            }

            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawAssaultDefeatModal()
        {
            GUI.depth = -1000;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.DrawTexture(new Rect(0, 0, Mobile.MobileUIHelper.ScreenWidth, Mobile.MobileUIHelper.ScreenHeight), Texture2D.whiteTexture);
            GUI.color = Color.white;

            float width = Mathf.Min(740f, Mobile.MobileUIHelper.ScreenWidth - 24f);
            float height = 340f;
            float x = (Mobile.MobileUIHelper.ScreenWidth - width) / 2f;
            float y = (Mobile.MobileUIHelper.ScreenHeight - height) / 2f;

            Rect modalRect = new Rect(x, y, width, height);
            Mobile.MobileUIHelper.RegisterUIRect(modalRect);

            GUILayout.BeginArea(modalRect, GUI.skin.window);
            GUILayout.Space(10);
            GUILayout.Label("<size=22><b><color=#FF4444>💀 BẦY KHỦNG LONG BỊ ĐẨY LÙI! 💀</color></b></size>", GUI.skin.label);
            GUILayout.Label($"<size=14>Toàn bộ khủng long đã ngã xuống trước phòng tuyến kiên cố của Làng ở Màn {AssaultLevel}!</size>");
            GUILayout.Space(15);

            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("💡 <i>Gợi ý chiến thuật: Hãy chiêu mộ Khủng Long Giáp (Ankylosaurus) đi trước hứng sát thương từ tháp canh, kết hợp Velociraptor tốc độ cao và T-Rex phá hủy căn cứ!</i>");
            GUILayout.EndVertical();

            GUILayout.Space(18);
            GUILayout.BeginHorizontal();

            float btnW = (width - 55) / 4f;

            GUI.backgroundColor = new Color(1f, 0.45f, 0.2f);
            if (GUILayout.Button($"<b><size=14>🔄 CHƠI LẠI\nMÀN {AssaultLevel}</size></b>", GUILayout.Height(55), GUILayout.Width(btnW)))
            {
                RetryCurrentAssaultLevel();
            }

            GUI.backgroundColor = new Color(0.2f, 0.8f, 0.7f);
            if (GUILayout.Button("<b><size=14>💾 LƯU GAME\n(CHỌN KHE)</size></b>", GUILayout.Height(55), GUILayout.Width(btnW)))
            {
                UI.PrehistoricSaveLoadDialog.EnsureInstance().OpenSaveDialog(PrehistoricGameMode.DinoAssault);
            }

            GUI.backgroundColor = new Color(0.95f, 0.65f, 0.15f);
            if (GUILayout.Button("<b><size=14>⏮️ CHƠI LẠI\nTỪ ĐẦU</size></b>", GUILayout.Height(55), GUILayout.Width(btnW)))
            {
                RestartAssaultFromLevel1();
            }

            GUI.backgroundColor = new Color(0.2f, 0.65f, 0.95f, 1f);
            if (GUILayout.Button("<b><size=14>🏠 MENU\nCHÍNH</size></b>", GUILayout.Height(55), GUILayout.Width(btnW)))
            {
                ReturnToMainMenu();
            }

            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawTowerDefenseStartRoundButton()
        {
            if (PrehistoricGameplayManager.Instance != null) return;

            // Draw Next Wave button in Tower Defense mode if in setup state
            bool isSetupPhase = RoundManager.Instance == null || RoundManager.Instance.State == GameState.Setup;
            if (isSetupPhase)
            {
                float btnWidth = 220f;
                float btnHeight = 55f;
                float btnX = Mobile.MobileUIHelper.ScreenWidth - btnWidth - 25f;
                float btnY = Mobile.MobileUIHelper.ScreenHeight - btnHeight - 25f;

                Rect btnRect = new Rect(btnX, btnY, btnWidth, btnHeight);
                Mobile.MobileUIHelper.RegisterUIRect(btnRect);

                GUI.backgroundColor = new Color(0.2f, 0.85f, 0.4f);
                if (GUI.Button(btnRect, "<b><size=15>🛡️ GỌI ĐỢT QUÁI\n(START WAVE)</size></b>"))
                {
                    if (RoundManager.Instance != null)
                    {
                        RoundManager.Instance.StartRound();
                    }
                }
                GUI.backgroundColor = Color.white;
            }
        }
    }
}

    /// <summary>
    /// Đánh dấu các công trình phòng thủ sinh ra trong chế độ Công Thành (Assault),
    /// hỗ trợ dọn dẹp sạch sẽ 100% khi qua màn mới hoặc khi chuyển sang chế độ Thủ Thành (Tower Defense).
    /// </summary>
    public class AssaultDefenseMarker : MonoBehaviour
    {
    }
