using System;
using System.IO;
using LlamAcademy.Dinos.Audio;
using LlamAcademy.Dinos.Cloud;
using LlamAcademy.Dinos.Environment;
using LlamAcademy.Dinos.Player;
using LlamAcademy.Dinos.RoundManagement;
using LlamAcademy.Dinos.Unit;
using UnityEngine;

namespace LlamAcademy.Dinos.Save
{
    [Serializable]
    public class DefenseSaveProfile
    {
        public int CurrentWave = 1;
        public int HighestWaveReached = 1;
        public int Gold = 1200;
        public int BaseHealth = 1000;
        public int MaxBaseHealth = 1000;
        public int TotalMonstersKilled = 0;
        public int TotalScore = 0;
        public int MapIndex = 0; // 0 = AncientValley, 1 = VolcanicGorge
        public int UnlockedMapMax = 0; // 0 = AncientValley, 1 = VolcanicGorge, 2 = GlacialTundra
        public bool HasActiveRun = false;
        public string LastSavedTimestamp = "";
    }

    [Serializable]
    public class AssaultSaveProfile
    {
        public int AssaultLevel = 1;
        public int HighestLevelReached = 1;
        public int Meat = 500;
        public int BaseHealth = 1000;
        public int MaxBaseHealth = 1000;
        public int MapIndex = 0; // 0 = AncientValley, 1 = VolcanicGorge
        public int UnlockedMapMax = 0; // 0 = AncientValley, 1 = VolcanicGorge, 2 = GlacialTundra
        public bool HasActiveRun = false;
        public string LastSavedTimestamp = "";
    }

    /// <summary>
    /// Independent Save Slot Data structure for Multi-Slot Save & Load (Red Dead Redemption / Woodcutter style).
    /// </summary>
    [Serializable]
    public class SaveSlotData
    {
        public string SlotId = "";
        public int SlotIndex = 0; // 0 = AutoSave, 1..5 = Manual slots
        public PrehistoricGameMode Mode = PrehistoricGameMode.TowerDefense;
        public bool IsAutoSave = false;

        // Progress details
        public int WaveOrLevel = 1;
        public int Resources = 500; // Gold for TD, Meat for Assault
        public int BaseHealth = 1000;
        public int MaxBaseHealth = 1000;
        public int TotalMonstersKilled = 0;
        public int TotalScore = 0;
        public int MapIndex = 0; // 0 = AncientValley, 1 = VolcanicGorge
        public bool HasActiveRun = true;

        // Metadata
        public string SavedTimestamp = "";
        public string ChiefName = "Tù Trưởng Tiền Sử";
        public string CustomTitle = "";
    }

    [Serializable]
    public class SaveSlotsCollection
    {
        public System.Collections.Generic.List<SaveSlotData> slots = new System.Collections.Generic.List<SaveSlotData>();
        // Tiến trình độc lập cho từng bản đồ (0 = AncientValley, 1 = VolcanicGorge, 2 = GlacialTundra)
        // Đóng gói kèm trong slots_json để đồng bộ 100% qua IO Cloud Backend mà không cần đổi schema DB.
        public DefenseSaveProfile[] mapDefenseProfiles = new DefenseSaveProfile[0];
        public AssaultSaveProfile[] mapAssaultProfiles = new AssaultSaveProfile[0];
        public int defenseUnlockedMapMax = 0;
        public int assaultUnlockedMapMax = 0;
    }

    [Serializable]
    public class PrehistoricSaveData
    {
        // Profile tổng hợp / của map đang hoạt động (giữ tương thích ngược cho UI & Cloud fields cũ)
        public DefenseSaveProfile DefenseProfile = new DefenseSaveProfile();
        public AssaultSaveProfile AssaultProfile = new AssaultSaveProfile();

        // Tiến trình độc lập hoàn toàn cho từng bản đồ: [0]=AncientValley, [1]=VolcanicGorge, [2]=GlacialTundra
        public DefenseSaveProfile[] MapDefenseProfiles = new DefenseSaveProfile[3];
        public AssaultSaveProfile[] MapAssaultProfiles = new AssaultSaveProfile[3];

        // Danh sách các khe lưu (Auto-Save theo từng map + Khe 1..5) lưu trong bộ nhớ & đồng bộ 100% lên Cloud
        public SaveSlotsCollection SlotsCollection = new SaveSlotsCollection();

        public PrehistoricGameMode LastPlayedMode = PrehistoricGameMode.TowerDefense;
        public string AccountUsername = "";
        public string PlayerChiefName = "Tù Trưởng Tiền Sử";

        // Tiến trình mở khóa bản đồ: 0 = Thung Lũng Cổ Đại, 1 = Núi Dung Nham (Vượt Đợt 10), 2 = Núi Băng Tuyết (Vượt Đợt 20)
        public int UnlockedMapMax = 0;

        // Backwards compatibility shortcuts cho code cũ
        public int CurrentWave
        {
            get => DefenseProfile != null ? DefenseProfile.CurrentWave : 1;
            set { if (DefenseProfile != null) DefenseProfile.CurrentWave = value; }
        }
        public int HighestWaveReached
        {
            get => DefenseProfile != null ? DefenseProfile.HighestWaveReached : 1;
            set { if (DefenseProfile != null) DefenseProfile.HighestWaveReached = value; }
        }
        public int Gold
        {
            get => DefenseProfile != null ? DefenseProfile.Gold : 1200;
            set { if (DefenseProfile != null) DefenseProfile.Gold = value; }
        }
        public int BaseHealth
        {
            get => DefenseProfile != null ? DefenseProfile.BaseHealth : 1000;
            set { if (DefenseProfile != null) DefenseProfile.BaseHealth = value; }
        }
        public int MaxBaseHealth
        {
            get => DefenseProfile != null ? DefenseProfile.MaxBaseHealth : 1000;
            set { if (DefenseProfile != null) DefenseProfile.MaxBaseHealth = value; }
        }
        public int TotalScore
        {
            get => DefenseProfile != null ? DefenseProfile.TotalScore : 0;
            set { if (DefenseProfile != null) DefenseProfile.TotalScore = value; }
        }
        public int TotalMonstersKilled
        {
            get => DefenseProfile != null ? DefenseProfile.TotalMonstersKilled : 0;
            set { if (DefenseProfile != null) DefenseProfile.TotalMonstersKilled = value; }
        }
        public bool HasActiveRun
        {
            get => DefenseProfile != null && DefenseProfile.HasActiveRun;
            set { if (DefenseProfile != null) DefenseProfile.HasActiveRun = value; }
        }

        public string LastSavedTimestamp
        {
            get
            {
                if (LastPlayedMode == PrehistoricGameMode.DinoAssault && AssaultProfile != null)
                    return AssaultProfile.LastSavedTimestamp;
                return DefenseProfile != null ? DefenseProfile.LastSavedTimestamp : "";
            }
            set
            {
                if (DefenseProfile != null) DefenseProfile.LastSavedTimestamp = value;
                if (AssaultProfile != null) AssaultProfile.LastSavedTimestamp = value;
            }
        }

        // Audio Settings Backup
        public float MasterVolume = 0.85f;
        public float BgmVolume = 0.70f;
        public float SfxVolume = 0.90f;
        public bool IsBgmEnabled = true;
        public bool IsSfxEnabled = true;
    }

    [DefaultExecutionOrder(-15)]
    public class PrehistoricSaveManager : MonoBehaviour
    {
        private static PrehistoricSaveManager _instance;
        private static bool s_isApplicationQuitting = false;

        public static PrehistoricSaveManager Instance
        {
            get
            {
                if (s_isApplicationQuitting) return null;
                if (_instance == null)
                {
                    _instance = FindAnyObjectByType<PrehistoricSaveManager>();
                    if (_instance == null && !s_isApplicationQuitting)
                    {
                        GameObject go = new GameObject("PrehistoricSaveManager");
                        _instance = go.AddComponent<PrehistoricSaveManager>();
                        DontDestroyOnLoad(go);
                    }
                }
                return _instance;
            }
            private set => _instance = value;
        }


        public static PrehistoricSaveManager EnsureInstance()
        {
            if (Instance == null)
            {
                GameObject go = new GameObject("PrehistoricSaveManager");
                Instance = go.AddComponent<PrehistoricSaveManager>();
            }
            return Instance;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            s_isApplicationQuitting = false;
        }

        public const int MAX_MANUAL_SLOTS = 5;

        private const string SAVE_FILE_NAME = "PrehistoricGameSave_v2.json";
        private const string LEGACY_SAVE_FILE_NAME = "PrehistoricGameSave.json";

        private string SaveFilePath => Path.Combine(Application.persistentDataPath, SAVE_FILE_NAME);
        private string LegacySaveFilePath => Path.Combine(Application.persistentDataPath, LEGACY_SAVE_FILE_NAME);
        public string SaveSlotsDirectory => Path.Combine(Application.persistentDataPath, "SaveSlots");

        public PrehistoricSaveData CurrentData { get; private set; } = new();

        public event Action<PrehistoricSaveData> OnGameSaved;
        public event Action<PrehistoricSaveData> OnGameLoaded;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            EnsureSlotsDirectoryExists();
            LoadSaveData();
            MigrateInitialSlotsIfMissing();
        }

        private void EnsureSlotsDirectoryExists()
        {
            try
            {
                if (!Directory.Exists(SaveSlotsDirectory))
                {
                    Directory.CreateDirectory(SaveSlotsDirectory);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveSystem] Error creating slots directory: {ex.Message}");
            }
        }

        public bool HasSaveFile()
        {
            return File.Exists(SaveFilePath) || File.Exists(LegacySaveFilePath);
        }

        public const int MAP_COUNT = 3;

        public PrehistoricMapType ResolveActiveOrSelectedMap()
        {
            if (UI.PrehistoricMainMenu.Instance != null && UI.PrehistoricMainMenu.Instance.IsOpen)
            {
                return UI.PrehistoricMainMenu.Instance.SelectedMap;
            }
            return PrehistoricMapManager.CurrentMap;
        }

        private static DefenseSaveProfile CreateDefaultDefenseProfile(int mapIdx, int unlockedMax = 0)
        {
            return new DefenseSaveProfile
            {
                CurrentWave = 1,
                HighestWaveReached = 1,
                Gold = 1200,
                BaseHealth = 1000,
                MaxBaseHealth = 1000,
                TotalMonstersKilled = 0,
                TotalScore = 0,
                MapIndex = Mathf.Clamp(mapIdx, 0, MAP_COUNT - 1),
                UnlockedMapMax = Mathf.Clamp(unlockedMax, 0, MAP_COUNT - 1),
                HasActiveRun = false,
                LastSavedTimestamp = ""
            };
        }

        private static AssaultSaveProfile CreateDefaultAssaultProfile(int mapIdx, int unlockedMax = 0)
        {
            return new AssaultSaveProfile
            {
                AssaultLevel = 1,
                HighestLevelReached = 1,
                Meat = 500,
                BaseHealth = 1000,
                MaxBaseHealth = 1000,
                MapIndex = Mathf.Clamp(mapIdx, 0, MAP_COUNT - 1),
                UnlockedMapMax = Mathf.Clamp(unlockedMax, 0, MAP_COUNT - 1),
                HasActiveRun = false,
                LastSavedTimestamp = ""
            };
        }

        private static DefenseSaveProfile CloneDefenseProfile(DefenseSaveProfile src, int fallbackMapIdx)
        {
            if (src == null) return CreateDefaultDefenseProfile(fallbackMapIdx);
            return new DefenseSaveProfile
            {
                CurrentWave = Mathf.Max(1, src.CurrentWave),
                HighestWaveReached = Mathf.Max(1, Mathf.Max(src.CurrentWave, src.HighestWaveReached)),
                Gold = Mathf.Max(500, src.Gold),
                BaseHealth = src.BaseHealth > 0 ? src.BaseHealth : 1000,
                MaxBaseHealth = src.MaxBaseHealth > 0 ? src.MaxBaseHealth : 1000,
                TotalMonstersKilled = Mathf.Max(0, src.TotalMonstersKilled),
                TotalScore = Mathf.Max(0, src.TotalScore),
                MapIndex = Mathf.Clamp(fallbackMapIdx, 0, MAP_COUNT - 1),
                UnlockedMapMax = Mathf.Clamp(src.UnlockedMapMax, 0, MAP_COUNT - 1),
                HasActiveRun = src.HasActiveRun,
                LastSavedTimestamp = src.LastSavedTimestamp ?? ""
            };
        }

        private static AssaultSaveProfile CloneAssaultProfile(AssaultSaveProfile src, int fallbackMapIdx)
        {
            if (src == null) return CreateDefaultAssaultProfile(fallbackMapIdx);
            int lvl = Mathf.Max(1, src.AssaultLevel);
            int fullHp = 1000 + (lvl - 1) * 350;
            return new AssaultSaveProfile
            {
                AssaultLevel = lvl,
                HighestLevelReached = Mathf.Max(1, Mathf.Max(lvl, src.HighestLevelReached)),
                Meat = Mathf.Max(500, src.Meat),
                BaseHealth = src.BaseHealth > 0 ? src.BaseHealth : fullHp,
                MaxBaseHealth = src.MaxBaseHealth > 0 ? src.MaxBaseHealth : fullHp,
                MapIndex = Mathf.Clamp(fallbackMapIdx, 0, MAP_COUNT - 1),
                UnlockedMapMax = Mathf.Clamp(src.UnlockedMapMax, 0, MAP_COUNT - 1),
                HasActiveRun = src.HasActiveRun,
                LastSavedTimestamp = src.LastSavedTimestamp ?? ""
            };
        }

        private static bool HasAnyDefenseProgress(DefenseSaveProfile p)
        {
            if (p == null) return false;
            return p.HasActiveRun || p.CurrentWave > 1 || p.HighestWaveReached > 1 || p.TotalMonstersKilled > 0 || p.TotalScore > 0;
        }

        private static bool HasAnyAssaultProgress(AssaultSaveProfile p)
        {
            if (p == null) return false;
            return p.HasActiveRun || p.AssaultLevel > 1 || p.HighestLevelReached > 1;
        }

        public DefenseSaveProfile GetDefenseProfile(PrehistoricMapType map)
        {
            EnsureProfilesInitialized();
            int idx = Mathf.Clamp((int)map, 0, MAP_COUNT - 1);
            if (CurrentData.MapDefenseProfiles[idx] == null)
            {
                int unlock = CurrentData.DefenseProfile != null ? CurrentData.DefenseProfile.UnlockedMapMax : CurrentData.UnlockedMapMax;
                CurrentData.MapDefenseProfiles[idx] = CreateDefaultDefenseProfile(idx, unlock);
            }
            return CurrentData.MapDefenseProfiles[idx];
        }

        public AssaultSaveProfile GetAssaultProfile(PrehistoricMapType map)
        {
            EnsureProfilesInitialized();
            int idx = Mathf.Clamp((int)map, 0, MAP_COUNT - 1);
            if (CurrentData.MapAssaultProfiles[idx] == null)
            {
                int unlock = CurrentData.AssaultProfile != null ? CurrentData.AssaultProfile.UnlockedMapMax : CurrentData.UnlockedMapMax;
                CurrentData.MapAssaultProfiles[idx] = CreateDefaultAssaultProfile(idx, unlock);
            }
            return CurrentData.MapAssaultProfiles[idx];
        }

        public static string GetAutoSaveSlotId(PrehistoricGameMode mode, PrehistoricMapType map)
        {
            string prefix = mode == PrehistoricGameMode.TowerDefense ? "defense" : "assault";
            return $"{prefix}_autosave_map{Mathf.Clamp((int)map, 0, MAP_COUNT - 1)}";
        }

        public bool HasActiveDefenseSave()
        {
            return HasActiveDefenseSave(ResolveActiveOrSelectedMap());
        }

        public bool HasActiveDefenseSave(PrehistoricMapType map)
        {
            var prof = GetDefenseProfile(map);
            return prof != null && (prof.HasActiveRun || prof.CurrentWave > 1 || prof.HighestWaveReached > 1);
        }

        public bool HasActiveAssaultSave()
        {
            return HasActiveAssaultSave(ResolveActiveOrSelectedMap());
        }

        public bool HasActiveAssaultSave(PrehistoricMapType map)
        {
            var prof = GetAssaultProfile(map);
            return prof != null && (prof.HasActiveRun || prof.AssaultLevel > 1 || prof.HighestLevelReached > 1);
        }

        public int GetGlobalHighestDefenseWave()
        {
            EnsureProfilesInitialized();
            int max = 1;
            for (int i = 0; i < MAP_COUNT; i++)
            {
                if (CurrentData.MapDefenseProfiles[i] != null)
                {
                    max = Mathf.Max(max, CurrentData.MapDefenseProfiles[i].HighestWaveReached);
                }
            }
            return max;
        }

        public int GetGlobalHighestAssaultLevel()
        {
            EnsureProfilesInitialized();
            int max = 1;
            for (int i = 0; i < MAP_COUNT; i++)
            {
                if (CurrentData.MapAssaultProfiles[i] != null)
                {
                    max = Mathf.Max(max, CurrentData.MapAssaultProfiles[i].HighestLevelReached);
                }
            }
            return max;
        }

        public int GetTotalDefenseScoreAcrossMaps()
        {
            if (CurrentData?.MapDefenseProfiles == null) return CurrentData?.DefenseProfile?.TotalScore ?? 0;
            int total = 0;
            for (int i = 0; i < MAP_COUNT && i < CurrentData.MapDefenseProfiles.Length; i++)
            {
                if (CurrentData.MapDefenseProfiles[i] != null)
                {
                    total += Mathf.Max(0, CurrentData.MapDefenseProfiles[i].TotalScore);
                }
            }
            return total;
        }

        public int GetTotalKillsAcrossMaps()
        {
            if (CurrentData?.MapDefenseProfiles == null) return CurrentData?.DefenseProfile?.TotalMonstersKilled ?? 0;
            int total = 0;
            for (int i = 0; i < MAP_COUNT && i < CurrentData.MapDefenseProfiles.Length; i++)
            {
                if (CurrentData.MapDefenseProfiles[i] != null)
                {
                    total += Mathf.Max(0, CurrentData.MapDefenseProfiles[i].TotalMonstersKilled);
                }
            }
            return total;
        }

        private string GetActiveAccountUsername()
        {
            if (IOCloudManager.Instance != null && IOCloudManager.Instance.IsLoggedIn && !string.IsNullOrWhiteSpace(IOCloudManager.Instance.CurrentUsername))
            {
                return IOCloudManager.Instance.CurrentUsername.Trim().ToLowerInvariant();
            }
            return "";
        }

        private void DeleteAllLocalSaveFiles()
        {
            try
            {
                if (File.Exists(SaveFilePath)) File.Delete(SaveFilePath);
                if (File.Exists(LegacySaveFilePath)) File.Delete(LegacySaveFilePath);
                if (Directory.Exists(SaveSlotsDirectory)) Directory.Delete(SaveSlotsDirectory, true);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveSystem] Error cleaning previous files: {ex.Message}");
            }
        }

        public PrehistoricSaveData LoadSaveData()
        {
            string activeUsername = GetActiveAccountUsername();
            try
            {
                if (File.Exists(SaveFilePath))
                {
                    string json = File.ReadAllText(SaveFilePath);
                    CurrentData = JsonUtility.FromJson<PrehistoricSaveData>(json);
                    if (CurrentData == null) CurrentData = new PrehistoricSaveData();

                    if (!string.IsNullOrEmpty(activeUsername) &&
                        !string.IsNullOrEmpty(CurrentData.AccountUsername) &&
                        !string.Equals(CurrentData.AccountUsername.Trim(), activeUsername, StringComparison.OrdinalIgnoreCase))
                    {
                        Debug.LogWarning($"[SaveSystem] File save local thuộc [{CurrentData.AccountUsername}], không khớp với tài khoản [{activeUsername}]. Khởi tạo dữ liệu sạch để tránh lẫn tiến trình!");
                        CurrentData = new PrehistoricSaveData();
                        CurrentData.AccountUsername = activeUsername;
                    }
                    else if (!string.IsNullOrEmpty(activeUsername) && string.IsNullOrEmpty(CurrentData.AccountUsername))
                    {
                        CurrentData.AccountUsername = activeUsername;
                    }

                    EnsureProfilesInitialized();
                    Debug.Log($"<color=green>[SaveSystem]</color> Loaded Save v2: Account [{CurrentData.AccountUsername}], Defense Wave {CurrentData.DefenseProfile.CurrentWave}, Assault Lvl {CurrentData.AssaultProfile.AssaultLevel}");
                    OnGameLoaded?.Invoke(CurrentData);
                    return CurrentData;
                }
                else if (File.Exists(LegacySaveFilePath))
                {
                    // Migrate legacy single-save file (chỉ khi không xung đột tài khoản)
                    string json = File.ReadAllText(LegacySaveFilePath);
                    CurrentData = JsonUtility.FromJson<PrehistoricSaveData>(json);
                    if (CurrentData == null) CurrentData = new PrehistoricSaveData();
                    if (!string.IsNullOrEmpty(activeUsername))
                    {
                        CurrentData.AccountUsername = activeUsername;
                    }
                    EnsureProfilesInitialized();
                    Debug.Log("<color=green>[SaveSystem]</color> Migrated legacy save file to multi-mode v2.");
                    SaveDataToDisk();
                    OnGameLoaded?.Invoke(CurrentData);
                    return CurrentData;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveSystem] Error reading save file: {ex.Message}. Initializing fresh data.");
            }

            CurrentData = new PrehistoricSaveData();
            CurrentData.AccountUsername = activeUsername;
            EnsureProfilesInitialized();
            return CurrentData;
        }

        private bool _isInitializingProfiles = false;

        private void EnsureProfilesInitialized()
        {
            if (CurrentData == null) CurrentData = new PrehistoricSaveData();
            if (CurrentData.DefenseProfile == null) CurrentData.DefenseProfile = new DefenseSaveProfile();
            if (CurrentData.AssaultProfile == null) CurrentData.AssaultProfile = new AssaultSaveProfile();
            if (CurrentData.SlotsCollection == null) CurrentData.SlotsCollection = new SaveSlotsCollection();
            if (CurrentData.SlotsCollection.slots == null) CurrentData.SlotsCollection.slots = new System.Collections.Generic.List<SaveSlotData>();

            if (_isInitializingProfiles) return;
            _isInitializingProfiles = true;
            try
            {
                bool migrated = false;

                // Đảm bảo mảng 3 bản đồ tồn tại đúng kích thước
                if (CurrentData.MapDefenseProfiles == null || CurrentData.MapDefenseProfiles.Length != MAP_COUNT)
                {
                    var oldArr = CurrentData.MapDefenseProfiles;
                    CurrentData.MapDefenseProfiles = new DefenseSaveProfile[MAP_COUNT];
                    if (oldArr != null)
                    {
                        for (int i = 0; i < Mathf.Min(oldArr.Length, MAP_COUNT); i++)
                        {
                            if (oldArr[i] != null) CurrentData.MapDefenseProfiles[i] = CloneDefenseProfile(oldArr[i], i);
                        }
                    }
                }

                if (CurrentData.MapAssaultProfiles == null || CurrentData.MapAssaultProfiles.Length != MAP_COUNT)
                {
                    var oldArr = CurrentData.MapAssaultProfiles;
                    CurrentData.MapAssaultProfiles = new AssaultSaveProfile[MAP_COUNT];
                    if (oldArr != null)
                    {
                        for (int i = 0; i < Mathf.Min(oldArr.Length, MAP_COUNT); i++)
                        {
                            if (oldArr[i] != null) CurrentData.MapAssaultProfiles[i] = CloneAssaultProfile(oldArr[i], i);
                        }
                    }
                }

                // Kiểm tra xem đã có profile theo map hợp lệ chưa
                bool hasAnyPerMapDef = false;
                for (int i = 0; i < MAP_COUNT; i++)
                {
                    if (CurrentData.MapDefenseProfiles[i] != null && HasAnyDefenseProgress(CurrentData.MapDefenseProfiles[i]))
                    {
                        hasAnyPerMapDef = true;
                        break;
                    }
                }

                // Nếu chưa có trong CurrentData nhưng có trong SlotsCollection (tải từ Cloud), khôi phục ra
                if (!hasAnyPerMapDef && CurrentData.SlotsCollection.mapDefenseProfiles != null && CurrentData.SlotsCollection.mapDefenseProfiles.Length > 0)
                {
                    for (int i = 0; i < Mathf.Min(CurrentData.SlotsCollection.mapDefenseProfiles.Length, MAP_COUNT); i++)
                    {
                        if (CurrentData.SlotsCollection.mapDefenseProfiles[i] != null)
                        {
                            CurrentData.MapDefenseProfiles[i] = CloneDefenseProfile(CurrentData.SlotsCollection.mapDefenseProfiles[i], i);
                            hasAnyPerMapDef = true;
                        }
                    }
                }

                // Nếu là save cũ hoàn toàn chưa tách map: chuyển tiến trình cũ vào ĐÚNG 1 map (MapIndex, mặc định Map 0), giữ các map khác ở Đợt 1
                if (!hasAnyPerMapDef && HasAnyDefenseProgress(CurrentData.DefenseProfile))
                {
                    int targetIdx = Mathf.Clamp(CurrentData.DefenseProfile.MapIndex, 0, MAP_COUNT - 1);
                    CurrentData.MapDefenseProfiles[targetIdx] = CloneDefenseProfile(CurrentData.DefenseProfile, targetIdx);
                    migrated = true;
                }

                bool hasAnyPerMapAss = false;
                for (int i = 0; i < MAP_COUNT; i++)
                {
                    if (CurrentData.MapAssaultProfiles[i] != null && HasAnyAssaultProgress(CurrentData.MapAssaultProfiles[i]))
                    {
                        hasAnyPerMapAss = true;
                        break;
                    }
                }

                if (!hasAnyPerMapAss && CurrentData.SlotsCollection.mapAssaultProfiles != null && CurrentData.SlotsCollection.mapAssaultProfiles.Length > 0)
                {
                    for (int i = 0; i < Mathf.Min(CurrentData.SlotsCollection.mapAssaultProfiles.Length, MAP_COUNT); i++)
                    {
                        if (CurrentData.SlotsCollection.mapAssaultProfiles[i] != null)
                        {
                            CurrentData.MapAssaultProfiles[i] = CloneAssaultProfile(CurrentData.SlotsCollection.mapAssaultProfiles[i], i);
                            hasAnyPerMapAss = true;
                        }
                    }
                }

                if (!hasAnyPerMapAss && HasAnyAssaultProgress(CurrentData.AssaultProfile))
                {
                    int targetIdx = Mathf.Clamp(CurrentData.AssaultProfile.MapIndex, 0, MAP_COUNT - 1);
                    CurrentData.MapAssaultProfiles[targetIdx] = CloneAssaultProfile(CurrentData.AssaultProfile, targetIdx);
                    migrated = true;
                }

                // Khởi tạo sạch cho các map chưa có dữ liệu (Đợt 1 / Màn 1)
                int defUnlock = Mathf.Max(CurrentData.DefenseProfile.UnlockedMapMax, CurrentData.SlotsCollection.defenseUnlockedMapMax);
                int assUnlock = Mathf.Max(CurrentData.AssaultProfile.UnlockedMapMax, CurrentData.SlotsCollection.assaultUnlockedMapMax);

                for (int i = 0; i < MAP_COUNT; i++)
                {
                    if (CurrentData.MapDefenseProfiles[i] == null || CurrentData.MapDefenseProfiles[i].CurrentWave <= 0)
                    {
                        CurrentData.MapDefenseProfiles[i] = CreateDefaultDefenseProfile(i, defUnlock);
                    }
                    else
                    {
                        CurrentData.MapDefenseProfiles[i].MapIndex = i;
                    }

                    if (CurrentData.MapAssaultProfiles[i] == null || CurrentData.MapAssaultProfiles[i].AssaultLevel <= 0)
                    {
                        CurrentData.MapAssaultProfiles[i] = CreateDefaultAssaultProfile(i, assUnlock);
                    }
                    else
                    {
                        CurrentData.MapAssaultProfiles[i].MapIndex = i;
                    }
                }

                // Kiểm tra mở khóa theo ĐÚNG tiến trình của từng map:
                // - Map 1 đạt Đợt/Màn >= 10 => mở khóa Map 2
                // - Map 2 (đã mở) đạt Đợt/Màn >= 10 => mở khóa Map 3
                var defMap1 = CurrentData.MapDefenseProfiles[0];
                var defMap2 = CurrentData.MapDefenseProfiles[1];
                if ((defMap1.HighestWaveReached >= 10 || defMap1.CurrentWave >= 10) && defUnlock < 1)
                {
                    defUnlock = 1;
                    migrated = true;
                }
                if (defUnlock >= 1 && (defMap2.HighestWaveReached >= 10 || defMap2.CurrentWave >= 10) && defUnlock < 2)
                {
                    defUnlock = 2;
                    migrated = true;
                }

                var assMap1 = CurrentData.MapAssaultProfiles[0];
                var assMap2 = CurrentData.MapAssaultProfiles[1];
                if ((assMap1.HighestLevelReached >= 10 || assMap1.AssaultLevel >= 10) && assUnlock < 1)
                {
                    assUnlock = 1;
                    migrated = true;
                }
                if (assUnlock >= 1 && (assMap2.HighestLevelReached >= 10 || assMap2.AssaultLevel >= 10) && assUnlock < 2)
                {
                    assUnlock = 2;
                    migrated = true;
                }

                CurrentData.DefenseProfile.UnlockedMapMax = Mathf.Clamp(defUnlock, 0, MAP_COUNT - 1);
                CurrentData.AssaultProfile.UnlockedMapMax = Mathf.Clamp(assUnlock, 0, MAP_COUNT - 1);
                CurrentData.UnlockedMapMax = Mathf.Max(CurrentData.DefenseProfile.UnlockedMapMax, CurrentData.AssaultProfile.UnlockedMapMax);

                for (int i = 0; i < MAP_COUNT; i++)
                {
                    CurrentData.MapDefenseProfiles[i].UnlockedMapMax = CurrentData.DefenseProfile.UnlockedMapMax;
                    CurrentData.MapAssaultProfiles[i].UnlockedMapMax = CurrentData.AssaultProfile.UnlockedMapMax;
                }

                if (migrated)
                {
                    SaveDataToDisk();
                }
            }
            finally
            {
                _isInitializingProfiles = false;
            }
        }

        private void SyncAggregateProfiles(PrehistoricMapType activeMap)
        {
            EnsureProfilesInitialized();
            var activeDef = GetDefenseProfile(activeMap);
            var activeAss = GetAssaultProfile(activeMap);

            int defUnlock = CurrentData.DefenseProfile != null ? CurrentData.DefenseProfile.UnlockedMapMax : 0;
            int assUnlock = CurrentData.AssaultProfile != null ? CurrentData.AssaultProfile.UnlockedMapMax : 0;

            if (activeDef != null)
            {
                CurrentData.DefenseProfile = CloneDefenseProfile(activeDef, (int)activeMap);
                CurrentData.DefenseProfile.UnlockedMapMax = Mathf.Clamp(Mathf.Max(defUnlock, activeDef.UnlockedMapMax), 0, MAP_COUNT - 1);
                // Giữ tổng điểm & tổng quái tiêu diệt qua tất cả map cho Leaderboard / hồ sơ tổng
                CurrentData.DefenseProfile.TotalScore = GetTotalDefenseScoreAcrossMaps();
                CurrentData.DefenseProfile.TotalMonstersKilled = GetTotalKillsAcrossMaps();
            }

            if (activeAss != null)
            {
                CurrentData.AssaultProfile = CloneAssaultProfile(activeAss, (int)activeMap);
                CurrentData.AssaultProfile.UnlockedMapMax = Mathf.Clamp(Mathf.Max(assUnlock, activeAss.UnlockedMapMax), 0, MAP_COUNT - 1);
            }

            CurrentData.UnlockedMapMax = Mathf.Max(CurrentData.DefenseProfile.UnlockedMapMax, CurrentData.AssaultProfile.UnlockedMapMax);
        }

        private void SyncMapProfilesIntoSlotsCollection()
        {
            if (CurrentData == null) return;
            if (CurrentData.SlotsCollection == null) CurrentData.SlotsCollection = new SaveSlotsCollection();
            if (CurrentData.SlotsCollection.slots == null) CurrentData.SlotsCollection.slots = new System.Collections.Generic.List<SaveSlotData>();

            CurrentData.SlotsCollection.mapDefenseProfiles = new DefenseSaveProfile[MAP_COUNT];
            CurrentData.SlotsCollection.mapAssaultProfiles = new AssaultSaveProfile[MAP_COUNT];
            for (int i = 0; i < MAP_COUNT; i++)
            {
                var defP = CurrentData.MapDefenseProfiles != null && i < CurrentData.MapDefenseProfiles.Length ? CurrentData.MapDefenseProfiles[i] : null;
                var assP = CurrentData.MapAssaultProfiles != null && i < CurrentData.MapAssaultProfiles.Length ? CurrentData.MapAssaultProfiles[i] : null;
                CurrentData.SlotsCollection.mapDefenseProfiles[i] = CloneDefenseProfile(defP, i);
                CurrentData.SlotsCollection.mapAssaultProfiles[i] = CloneAssaultProfile(assP, i);
            }
            CurrentData.SlotsCollection.defenseUnlockedMapMax = CurrentData.DefenseProfile != null ? CurrentData.DefenseProfile.UnlockedMapMax : 0;
            CurrentData.SlotsCollection.assaultUnlockedMapMax = CurrentData.AssaultProfile != null ? CurrentData.AssaultProfile.UnlockedMapMax : 0;
        }

        public bool IsMapUnlocked(PrehistoricMapType map, PrehistoricGameMode? mode = null)
        {
            if (map == PrehistoricMapType.AncientValley) return true;
            EnsureProfilesInitialized();
            if (CurrentData == null) return false;

            PrehistoricGameMode targetMode = mode ?? (PrehistoricGameModeManager.Instance != null 
                ? PrehistoricGameModeManager.Instance.CurrentMode 
                : CurrentData.LastPlayedMode);

            if (targetMode == PrehistoricGameMode.TowerDefense)
            {
                var map1 = GetDefenseProfile(PrehistoricMapType.AncientValley);
                var map2 = GetDefenseProfile(PrehistoricMapType.VolcanicGorge);
                int unlockMax = CurrentData.DefenseProfile != null ? CurrentData.DefenseProfile.UnlockedMapMax : 0;
                bool volcanicUnlocked = unlockMax >= 1 || map1.HighestWaveReached >= 10 || map1.CurrentWave >= 10;

                if (map == PrehistoricMapType.VolcanicGorge)
                {
                    return volcanicUnlocked;
                }
                if (map == PrehistoricMapType.GlacialTundra)
                {
                    bool map2Passed = volcanicUnlocked && (map2.HighestWaveReached >= 10 || map2.CurrentWave >= 10);
                    return unlockMax >= 2 || map2Passed;
                }
            }
            else // DinoAssault
            {
                var map1 = GetAssaultProfile(PrehistoricMapType.AncientValley);
                var map2 = GetAssaultProfile(PrehistoricMapType.VolcanicGorge);
                int unlockMax = CurrentData.AssaultProfile != null ? CurrentData.AssaultProfile.UnlockedMapMax : 0;
                bool volcanicUnlocked = unlockMax >= 1 || map1.HighestLevelReached >= 10 || map1.AssaultLevel >= 10;

                if (map == PrehistoricMapType.VolcanicGorge)
                {
                    return volcanicUnlocked;
                }
                if (map == PrehistoricMapType.GlacialTundra)
                {
                    bool map2Passed = volcanicUnlocked && (map2.HighestLevelReached >= 10 || map2.AssaultLevel >= 10);
                    return unlockMax >= 2 || map2Passed;
                }
            }

            return false;
        }

        public void UnlockMap(PrehistoricMapType map, PrehistoricGameMode? mode = null)
        {
            EnsureProfilesInitialized();
            if (CurrentData == null) return;

            PrehistoricGameMode targetMode = mode ?? (PrehistoricGameModeManager.Instance != null 
                ? PrehistoricGameModeManager.Instance.CurrentMode 
                : CurrentData.LastPlayedMode);

            int required = map switch
            {
                PrehistoricMapType.VolcanicGorge => 1,
                PrehistoricMapType.GlacialTundra => 2,
                _ => 0
            };

            if (targetMode == PrehistoricGameMode.TowerDefense)
            {
                if (CurrentData.DefenseProfile != null && CurrentData.DefenseProfile.UnlockedMapMax < required)
                {
                    CurrentData.DefenseProfile.UnlockedMapMax = required;
                }
                for (int i = 0; i < MAP_COUNT; i++)
                {
                    if (CurrentData.MapDefenseProfiles[i] != null && CurrentData.MapDefenseProfiles[i].UnlockedMapMax < required)
                    {
                        CurrentData.MapDefenseProfiles[i].UnlockedMapMax = required;
                    }
                }
            }
            else
            {
                if (CurrentData.AssaultProfile != null && CurrentData.AssaultProfile.UnlockedMapMax < required)
                {
                    CurrentData.AssaultProfile.UnlockedMapMax = required;
                }
                for (int i = 0; i < MAP_COUNT; i++)
                {
                    if (CurrentData.MapAssaultProfiles[i] != null && CurrentData.MapAssaultProfiles[i].UnlockedMapMax < required)
                    {
                        CurrentData.MapAssaultProfiles[i].UnlockedMapMax = required;
                    }
                }
            }

            CurrentData.UnlockedMapMax = Math.Max(CurrentData.DefenseProfile?.UnlockedMapMax ?? 0, CurrentData.AssaultProfile?.UnlockedMapMax ?? 0);
            SaveDataToDisk();
            Debug.Log($"<color=orange>[SaveSystem]</color> 🎉 Đã mở khóa bản đồ mới: <b>{map}</b> cho chế độ <b>{targetMode}</b>!");
        }

        private void MigrateInitialSlotsIfMissing()
        {
            EnsureAutoSaveSlotPresent();
        }

        private void EnsureAutoSaveSlotPresent()
        {
            EnsureProfilesInitialized();
            if (CurrentData?.SlotsCollection == null) CurrentData.SlotsCollection = new SaveSlotsCollection();
            if (CurrentData.SlotsCollection.slots == null) CurrentData.SlotsCollection.slots = new System.Collections.Generic.List<SaveSlotData>();

            // Dọn dẹp các auto-save cũ không phân biệt map nếu đã có bản theo từng map (di trú slotId sang _mapX)
            for (int mapIdx = 0; mapIdx < MAP_COUNT; mapIdx++)
            {
                PrehistoricMapType mapEnum = (PrehistoricMapType)mapIdx;
                string mapLabel = PrehistoricMapManager.GetMapDisplayName(mapEnum);

                // 1. Auto-Save Thủ Thành theo mapIdx
                var defProf = GetDefenseProfile(mapEnum);
                if (defProf != null && (HasAnyDefenseProgress(defProf) || mapIdx == 0))
                {
                    string defAutoId = GetAutoSaveSlotId(PrehistoricGameMode.TowerDefense, mapEnum);
                    var defAuto = CurrentData.SlotsCollection.slots.Find(s =>
                        s != null && s.Mode == PrehistoricGameMode.TowerDefense && s.IsAutoSave &&
                        (s.SlotId == defAutoId || (s.SlotId == "defense_autosave" && s.MapIndex == mapIdx)));

                    if (defAuto == null)
                    {
                        int w = Mathf.Max(1, defProf.CurrentWave);
                        int g = Mathf.Max(defProf.Gold, PrehistoricGameplayManager.GetDefenseStartingGoldForWave(w));
                        CurrentData.SlotsCollection.slots.Add(new SaveSlotData
                        {
                            SlotId = defAutoId,
                            SlotIndex = 0,
                            Mode = PrehistoricGameMode.TowerDefense,
                            IsAutoSave = true,
                            WaveOrLevel = w,
                            Resources = g,
                            BaseHealth = 1000,
                            MaxBaseHealth = 1000,
                            TotalMonstersKilled = defProf.TotalMonstersKilled,
                            TotalScore = defProf.TotalScore,
                            MapIndex = mapIdx,
                            ChiefName = CurrentData.PlayerChiefName,
                            SavedTimestamp = string.IsNullOrEmpty(defProf.LastSavedTimestamp) ? DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") : defProf.LastSavedTimestamp,
                            HasActiveRun = defProf.HasActiveRun,
                            CustomTitle = $"Tự động lưu - Đợt {w} ({mapLabel})"
                        });
                    }
                    else
                    {
                        defAuto.SlotId = defAutoId;
                        defAuto.MapIndex = mapIdx;
                        if (defProf.CurrentWave != defAuto.WaveOrLevel)
                        {
                            defAuto.WaveOrLevel = defProf.CurrentWave;
                            defAuto.Resources = Mathf.Max(defProf.Gold, PrehistoricGameplayManager.GetDefenseStartingGoldForWave(defAuto.WaveOrLevel));
                            defAuto.CustomTitle = $"Tự động lưu - Đợt {defAuto.WaveOrLevel} ({mapLabel})";
                        }
                    }
                }

                // 2. Auto-Save Công Thành theo mapIdx
                var assProf = GetAssaultProfile(mapEnum);
                if (assProf != null && (HasAnyAssaultProgress(assProf) || mapIdx == 0))
                {
                    string assAutoId = GetAutoSaveSlotId(PrehistoricGameMode.DinoAssault, mapEnum);
                    var assAuto = CurrentData.SlotsCollection.slots.Find(s =>
                        s != null && s.Mode == PrehistoricGameMode.DinoAssault && s.IsAutoSave &&
                        (s.SlotId == assAutoId || (s.SlotId == "assault_autosave" && s.MapIndex == mapIdx)));

                    if (assAuto == null)
                    {
                        int l = Mathf.Max(1, assProf.AssaultLevel);
                        int m = Mathf.Max(assProf.Meat, PrehistoricGameModeManager.GetFixedMeatForLevel(l));
                        int hp = 1000 + (l - 1) * 350;
                        CurrentData.SlotsCollection.slots.Add(new SaveSlotData
                        {
                            SlotId = assAutoId,
                            SlotIndex = 0,
                            Mode = PrehistoricGameMode.DinoAssault,
                            IsAutoSave = true,
                            WaveOrLevel = l,
                            Resources = m,
                            BaseHealth = hp,
                            MaxBaseHealth = hp,
                            MapIndex = mapIdx,
                            ChiefName = CurrentData.PlayerChiefName,
                            SavedTimestamp = string.IsNullOrEmpty(assProf.LastSavedTimestamp) ? DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") : assProf.LastSavedTimestamp,
                            HasActiveRun = assProf.HasActiveRun,
                            CustomTitle = $"Tự động lưu - Màn {l} ({mapLabel})"
                        });
                    }
                    else
                    {
                        assAuto.SlotId = assAutoId;
                        assAuto.MapIndex = mapIdx;
                        if (assProf.AssaultLevel != assAuto.WaveOrLevel)
                        {
                            assAuto.WaveOrLevel = assProf.AssaultLevel;
                            assAuto.Resources = Mathf.Max(assProf.Meat, PrehistoricGameModeManager.GetFixedMeatForLevel(assAuto.WaveOrLevel));
                            assAuto.CustomTitle = $"Tự động lưu - Màn {assAuto.WaveOrLevel} ({mapLabel})";
                        }
                    }
                }
            }
        }

        // =========================================================
        // MULTI-SLOT CLOUD-FIRST SAVE & LOAD IMPLEMENTATION
        // =========================================================

        public string GetSlotFilePath(PrehistoricGameMode mode, int slotIndex, bool isAutoSave = false)
        {
            EnsureSlotsDirectoryExists();
            string prefix = mode == PrehistoricGameMode.TowerDefense ? "defense" : "assault";
            string fileName = (isAutoSave || slotIndex == 0)
                ? $"{prefix}_autosave.json"
                : $"{prefix}_slot_{slotIndex}.json";
            return Path.Combine(SaveSlotsDirectory, fileName);
        }

        public static string GetManualSlotId(PrehistoricGameMode mode, PrehistoricMapType map, int slotIndex)
        {
            string prefix = mode == PrehistoricGameMode.TowerDefense ? "defense" : "assault";
            int mapIdx = Mathf.Clamp((int)map, 0, MAP_COUNT - 1);
            return $"{prefix}_map{mapIdx}_slot_{slotIndex}";
        }

        public bool HasSlotData(PrehistoricGameMode mode, int slotIndex, bool isAutoSave = false, PrehistoricMapType? mapOverride = null)
        {
            var s = GetSlotData(mode, slotIndex, isAutoSave, mapOverride);
            return s != null && s.WaveOrLevel > 0;
        }

        public SaveSlotData GetAutoSaveSlotData(PrehistoricGameMode mode, PrehistoricMapType map)
        {
            EnsureProfilesInitialized();
            if (CurrentData?.SlotsCollection?.slots == null) return null;

            int mapIdx = Mathf.Clamp((int)map, 0, MAP_COUNT - 1);
            string autoId = GetAutoSaveSlotId(mode, map);
            var found = CurrentData.SlotsCollection.slots.Find(s =>
                s != null && s.Mode == mode && s.IsAutoSave &&
                (s.SlotId == autoId || s.MapIndex == mapIdx));
            if (found != null && found.WaveOrLevel > 0) return found;

            EnsureAutoSaveSlotPresent();
            return CurrentData.SlotsCollection.slots.Find(s =>
                s != null && s.Mode == mode && s.IsAutoSave &&
                (s.SlotId == autoId || s.MapIndex == mapIdx));
        }

        public SaveSlotData GetSlotData(PrehistoricGameMode mode, int slotIndex, bool isAutoSave = false, PrehistoricMapType? mapOverride = null)
        {
            EnsureProfilesInitialized();
            if (CurrentData?.SlotsCollection?.slots == null) return null;

            PrehistoricMapType targetMap = mapOverride ?? ResolveActiveOrSelectedMap();
            int mapIdx = Mathf.Clamp((int)targetMap, 0, MAP_COUNT - 1);

            bool targetIsAuto = isAutoSave || slotIndex == 0;
            if (targetIsAuto)
            {
                return GetAutoSaveSlotData(mode, targetMap);
            }

            string expectedId = GetManualSlotId(mode, targetMap, slotIndex);
            var found = CurrentData.SlotsCollection.slots.Find(s =>
                s != null && s.Mode == mode && !s.IsAutoSave &&
                (s.SlotId == expectedId || (s.SlotIndex == slotIndex && Mathf.Clamp(s.MapIndex, 0, MAP_COUNT - 1) == mapIdx)));
            if (found != null && found.WaveOrLevel > 0) return found;

            return null;
        }

        public bool SaveToSlot(PrehistoricGameMode mode, int slotIndex, bool isAutoSave = false, PrehistoricMapType? mapOverride = null)
        {
            EnsureProfilesInitialized();
            if (CurrentData.SlotsCollection == null) CurrentData.SlotsCollection = new SaveSlotsCollection();
            if (CurrentData.SlotsCollection.slots == null) CurrentData.SlotsCollection.slots = new System.Collections.Generic.List<SaveSlotData>();

            bool isGameplayActive = !UI.PrehistoricMainMenu.IsAnyMenuOrAuthOpen;
            PrehistoricMapType targetMap = mapOverride ?? (isGameplayActive ? PrehistoricMapManager.CurrentMap : ResolveActiveOrSelectedMap());
            int mapIdx = Mathf.Clamp((int)targetMap, 0, MAP_COUNT - 1);
            PrehistoricMapType mapEnum = (PrehistoricMapType)mapIdx;

            string prefix = mode == PrehistoricGameMode.TowerDefense ? "defense" : "assault";
            bool targetIsAuto = isAutoSave || slotIndex == 0;
            string slotId = targetIsAuto ? GetAutoSaveSlotId(mode, mapEnum) : GetManualSlotId(mode, mapEnum, slotIndex);

            SaveSlotData slot = new SaveSlotData
            {
                SlotId = slotId,
                SlotIndex = targetIsAuto ? 0 : slotIndex,
                Mode = mode,
                IsAutoSave = targetIsAuto,
                ChiefName = CurrentData.PlayerChiefName,
                SavedTimestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                HasActiveRun = true
            };

            if (mode == PrehistoricGameMode.TowerDefense)
            {
                var mapProf = GetDefenseProfile(mapEnum);
                int wave = (isGameplayActive && PrehistoricGameplayManager.Instance != null) 
                    ? PrehistoricGameplayManager.Instance.CurrentWave 
                    : (mapProf != null && mapProf.CurrentWave > 0 ? mapProf.CurrentWave : 1);

                // Quy tắc chuẩn: Đã hoàn thành màn X (WaveCleared) -> lưu ở màn X + 1; Đang chơi hoặc thua -> lưu ở màn X
                if (isGameplayActive && PrehistoricGameplayManager.Instance != null && PrehistoricGameplayManager.Instance.CurrentPhase == PrehistoricWavePhase.WaveCleared)
                {
                    wave = Mathf.Min(wave + 1, PrehistoricGameplayManager.Instance.MaxWaves);
                }

                int maxHp = 2000;
                int baseHp = 2000;
                int waveBudget = PrehistoricGameplayManager.GetDefenseStartingGoldForWave(wave);
                int killed = mapProf.TotalMonstersKilled;
                int highest = Mathf.Max(mapProf.HighestWaveReached, wave);
                int score = (killed > 0 || highest > 1)
                    ? ((Mathf.Max(0, highest - 1) * 1000) + (killed * 25) + Mathf.Max(0, waveBudget - 1200))
                    : 0;
                bool activeFlag = (targetIsAuto && !isGameplayActive) ? mapProf.HasActiveRun : true;

                slot.WaveOrLevel = wave;
                slot.Resources = waveBudget;
                slot.BaseHealth = baseHp;
                slot.MaxBaseHealth = maxHp;
                slot.TotalMonstersKilled = killed;
                slot.TotalScore = score;
                slot.MapIndex = mapIdx;
                slot.HasActiveRun = activeFlag;
                slot.CustomTitle = targetIsAuto ? $"Tự động lưu - Đợt {wave} ({PrehistoricMapManager.GetMapDisplayName(mapEnum)})" : $"Thủ Thành - Đợt {wave} ({PrehistoricMapManager.GetMapDisplayName(mapEnum)})";

                // Chỉ cập nhật đúng hồ sơ của mapEnum này!
                mapProf.CurrentWave = wave;
                mapProf.HighestWaveReached = highest;
                mapProf.BaseHealth = baseHp;
                mapProf.MaxBaseHealth = maxHp;
                mapProf.Gold = waveBudget;
                mapProf.TotalScore = score;
                mapProf.MapIndex = mapIdx;
                mapProf.HasActiveRun = activeFlag;
                mapProf.LastSavedTimestamp = slot.SavedTimestamp;

                if (mapEnum == PrehistoricMapType.AncientValley && highest >= 10 && CurrentData.DefenseProfile.UnlockedMapMax < 1)
                {
                    CurrentData.DefenseProfile.UnlockedMapMax = 1;
                }
                if (mapEnum == PrehistoricMapType.VolcanicGorge && highest >= 10 && CurrentData.DefenseProfile.UnlockedMapMax < 2)
                {
                    CurrentData.DefenseProfile.UnlockedMapMax = 2;
                }
                mapProf.UnlockedMapMax = CurrentData.DefenseProfile.UnlockedMapMax;

                SyncAggregateProfiles(mapEnum);
            }
            else
            {
                var mapProf = GetAssaultProfile(mapEnum);
                int level = (isGameplayActive && PrehistoricGameModeManager.Instance != null) 
                    ? PrehistoricGameModeManager.Instance.AssaultLevel 
                    : (mapProf != null && mapProf.AssaultLevel > 0 ? mapProf.AssaultLevel : 1);

                // Quy tắc chuẩn: Đã hoàn thành màn X (Victory) -> lưu ở màn X + 1; Đang chơi hoặc thua -> lưu ở màn X
                if (isGameplayActive && PrehistoricGameModeManager.Instance != null && PrehistoricGameModeManager.Instance.AssaultPhase == PrehistoricAssaultPhase.Victory)
                {
                    level = level + 1;
                }

                int targetMeat = PrehistoricGameModeManager.GetFixedMeatForLevel(level);
                int fullHp = 1800 + (level - 1) * 450;
                bool activeFlag = (targetIsAuto && !isGameplayActive) ? mapProf.HasActiveRun : true;

                slot.WaveOrLevel = level;
                slot.Resources = targetMeat;
                slot.BaseHealth = fullHp;
                slot.MaxBaseHealth = fullHp;
                slot.MapIndex = mapIdx;
                slot.HasActiveRun = activeFlag;
                slot.CustomTitle = targetIsAuto ? $"Tự động lưu - Màn {level} ({PrehistoricMapManager.GetMapDisplayName(mapEnum)})" : $"Công Thành - Màn {level} ({PrehistoricMapManager.GetMapDisplayName(mapEnum)})";

                // Chỉ cập nhật đúng hồ sơ của mapEnum này!
                mapProf.AssaultLevel = level;
                mapProf.HighestLevelReached = Mathf.Max(mapProf.HighestLevelReached, level);
                mapProf.Meat = targetMeat;
                mapProf.BaseHealth = fullHp;
                mapProf.MaxBaseHealth = fullHp;
                mapProf.MapIndex = mapIdx;
                mapProf.HasActiveRun = activeFlag;
                mapProf.LastSavedTimestamp = slot.SavedTimestamp;

                if (mapEnum == PrehistoricMapType.AncientValley && mapProf.HighestLevelReached >= 10 && CurrentData.AssaultProfile.UnlockedMapMax < 1)
                {
                    CurrentData.AssaultProfile.UnlockedMapMax = 1;
                }
                if (mapEnum == PrehistoricMapType.VolcanicGorge && mapProf.HighestLevelReached >= 10 && CurrentData.AssaultProfile.UnlockedMapMax < 2)
                {
                    CurrentData.AssaultProfile.UnlockedMapMax = 2;
                }
                mapProf.UnlockedMapMax = CurrentData.AssaultProfile.UnlockedMapMax;

                SyncAggregateProfiles(mapEnum);
            }

            // Cập nhật khe vào SlotsCollection (Tách riêng tuyệt đối theo từng Chế độ & từng Bản đồ cho cả AutoSave lẫn Manual Slot)
            if (targetIsAuto)
            {
                CurrentData.SlotsCollection.slots.RemoveAll(s =>
                    s != null && s.Mode == mode && s.IsAutoSave &&
                    (s.SlotId == slotId || s.MapIndex == mapIdx || s.SlotId == $"{prefix}_autosave"));
            }
            else
            {
                CurrentData.SlotsCollection.slots.RemoveAll(s =>
                    s != null && s.Mode == mode && !s.IsAutoSave &&
                    (s.SlotId == slotId || (s.SlotIndex == slotIndex && Mathf.Clamp(s.MapIndex, 0, MAP_COUNT - 1) == mapIdx)));
            }
            CurrentData.SlotsCollection.slots.Add(slot);

            SaveDataToDisk();
            AutoSyncToCloudIfOnline();
            Debug.Log($"<color=green>[SaveSystem]</color> Đã lưu Khe: {slotId} (Mode: {mode}, Map: {mapEnum}, Wave/Lvl: {slot.WaveOrLevel}, Res: {slot.Resources}) lên Cloud!");
            return true;
        }

        public bool DeleteSlot(PrehistoricGameMode mode, int slotIndex, bool isAutoSave = false, PrehistoricMapType? mapOverride = null)
        {
            EnsureProfilesInitialized();
            if (CurrentData?.SlotsCollection?.slots == null) return false;

            bool targetIsAuto = isAutoSave || slotIndex == 0;
            PrehistoricMapType map = mapOverride ?? ResolveActiveOrSelectedMap();
            int mapIdx = Mathf.Clamp((int)map, 0, MAP_COUNT - 1);
            int removed;
            if (targetIsAuto)
            {
                string autoId = GetAutoSaveSlotId(mode, map);
                removed = CurrentData.SlotsCollection.slots.RemoveAll(s =>
                    s != null && s.Mode == mode && s.IsAutoSave &&
                    (s.SlotId == autoId || s.MapIndex == mapIdx));
            }
            else
            {
                string manualId = GetManualSlotId(mode, map, slotIndex);
                removed = CurrentData.SlotsCollection.slots.RemoveAll(s =>
                    s != null && s.Mode == mode && !s.IsAutoSave &&
                    (s.SlotId == manualId || (s.SlotIndex == slotIndex && Mathf.Clamp(s.MapIndex, 0, MAP_COUNT - 1) == mapIdx)));
            }
            if (removed > 0)
            {
                SaveDataToDisk();
                AutoSyncToCloudIfOnline();
                Debug.Log($"<color=orange>[SaveSystem]</color> Đã xóa Khe Lưu: Mode={mode}, Slot={slotIndex}, Auto={targetIsAuto}");
                return true;
            }
            return false;
        }

        public void LoadGameFromSlot(SaveSlotData slot)
        {
            if (slot == null) return;

            int clampedMapIdx = Mathf.Clamp(slot.MapIndex, 0, MAP_COUNT - 1);
            PrehistoricMapType targetMap = (PrehistoricMapType)clampedMapIdx;
            PrehistoricMapManager.LoadMap(targetMap, () =>
            {
                if (slot.Mode == PrehistoricGameMode.TowerDefense)
                {
                    int targetWave = Mathf.Max(1, slot.WaveOrLevel);
                    int minWaveBudget = PrehistoricGameplayManager.GetDefenseStartingGoldForWave(targetWave);
                    int finalGold = Mathf.Max(slot.Resources, minWaveBudget);

                    var mapProf = GetDefenseProfile(targetMap);
                    mapProf.CurrentWave = targetWave;
                    mapProf.HighestWaveReached = Mathf.Max(mapProf.HighestWaveReached, targetWave);
                    mapProf.Gold = finalGold;
                    mapProf.BaseHealth = 2000;
                    mapProf.MaxBaseHealth = 2000;
                    mapProf.TotalMonstersKilled = Mathf.Max(mapProf.TotalMonstersKilled, slot.TotalMonstersKilled);
                    mapProf.TotalScore = Mathf.Max(mapProf.TotalScore, slot.TotalScore);
                    mapProf.MapIndex = clampedMapIdx;
                    mapProf.HasActiveRun = true;
                    CurrentData.LastPlayedMode = PrehistoricGameMode.TowerDefense;
                    SyncAggregateProfiles(targetMap);

                    SaveDataToDisk();
                    AutoSyncToCloudIfOnline();

                    var mgr = PrehistoricGameplayManager.Instance != null ? PrehistoricGameplayManager.Instance : UnityEngine.Object.FindFirstObjectByType<PrehistoricGameplayManager>();
                    if (mgr != null)
                    {
                        mgr.LoadDefenseWave(targetWave, finalGold, 2000);
                    }
                }
                else
                {
                    int targetLevel = Mathf.Max(1, slot.WaveOrLevel);
                    int targetMeat = Mathf.Max(slot.Resources, PrehistoricGameModeManager.GetFixedMeatForLevel(targetLevel));
                    int fullBaseHp = 1800 + (targetLevel - 1) * 450;

                    var mapProf = GetAssaultProfile(targetMap);
                    mapProf.AssaultLevel = targetLevel;
                    mapProf.HighestLevelReached = Mathf.Max(mapProf.HighestLevelReached, targetLevel);
                    mapProf.Meat = targetMeat;
                    mapProf.BaseHealth = fullBaseHp;
                    mapProf.MaxBaseHealth = fullBaseHp;
                    mapProf.MapIndex = clampedMapIdx;
                    mapProf.HasActiveRun = true;
                    CurrentData.LastPlayedMode = PrehistoricGameMode.DinoAssault;
                    SyncAggregateProfiles(targetMap);

                    SaveDataToDisk();
                    AutoSyncToCloudIfOnline();

                    var gmm = PrehistoricGameModeManager.Instance != null ? PrehistoricGameModeManager.Instance : UnityEngine.Object.FindFirstObjectByType<PrehistoricGameModeManager>();
                    if (gmm != null)
                    {
                        gmm.LoadAssaultLevel(targetLevel, targetMeat, fullBaseHp);
                    }
                }
            });
        }

        // =========================================================
        // AUTO-SAVE INTEGRATIONS
        // =========================================================

        public void AutoSaveCurrentRun(bool hasActiveRun = true)
        {
            if (UI.PrehistoricMainMenu.IsAnyMenuOrAuthOpen)
            {
                // Khi đang ở Menu Chính / Hộp thoại Tài Khoản, tuyệt đối không lấy trạng thái cảnh 3D cũ đè vào CurrentData
                SaveDataToDisk();
                return;
            }

            PrehistoricGameMode currentMode = PrehistoricGameMode.TowerDefense;
            if (PrehistoricGameModeManager.Instance != null)
            {
                currentMode = PrehistoricGameModeManager.Instance.CurrentMode;
            }

            CurrentData.LastPlayedMode = currentMode;

            if (currentMode == PrehistoricGameMode.TowerDefense)
            {
                AutoSaveDefenseRun(hasActiveRun);
            }
            else
            {
                AutoSaveAssaultRun(hasActiveRun);
            }
        }

        public void AutoSaveDefenseRun(bool hasActiveRun = true)
        {
            EnsureProfilesInitialized();

            PrehistoricMapType activeMap = PrehistoricMapManager.CurrentMap;
            bool isGameplayActive = !UI.PrehistoricMainMenu.IsAnyMenuOrAuthOpen;
            if (isGameplayActive && PrehistoricGameplayManager.Instance != null)
            {
                var mapProf = GetDefenseProfile(activeMap);
                int wave = PrehistoricGameplayManager.Instance.CurrentWave;
                if (PrehistoricGameplayManager.Instance.CurrentPhase == PrehistoricWavePhase.WaveCleared)
                {
                    // Vừa thắng đợt: Tiến trình tự động lưu cho lần sau chơi tiếp là đợt mới
                    wave = Mathf.Min(wave + 1, PrehistoricGameplayManager.Instance.MaxWaves);
                }

                int maxHp = PrehistoricGameplayManager.Instance.MaxBaseHealth;
                // Khi ở giai đoạn chuẩn bị xây dựng, vừa thắng đợt hoặc thua trận, máu lưu luôn là 100% đầy đủ
                int baseHp = (PrehistoricGameplayManager.Instance.CurrentPhase == PrehistoricWavePhase.CombatPhase) 
                    ? PrehistoricGameplayManager.Instance.CurrentBaseHealth 
                    : maxHp;
                int waveBudget = PrehistoricGameplayManager.GetDefenseStartingGoldForWave(wave);
                int currentGold = TowerPlacer.Instance != null ? TowerPlacer.Instance.Gold : waveBudget;

                // Nếu thua trận (GameOver) hoặc không có ván đấu active (chuẩn bị đợt mới), vàng lưu luôn là ngân sách đầy đủ của đợt để khi chơi lại không bị kẹt vàng
                int gold = (PrehistoricGameplayManager.Instance.CurrentPhase == PrehistoricWavePhase.GameOver || !hasActiveRun)
                    ? waveBudget
                    : Mathf.Max(currentGold, waveBudget);

                mapProf.CurrentWave = wave;
                mapProf.HighestWaveReached = Mathf.Max(mapProf.HighestWaveReached, wave);
                mapProf.MapIndex = (int)activeMap;
                mapProf.BaseHealth = baseHp;
                mapProf.MaxBaseHealth = maxHp;
                mapProf.Gold = gold;
                mapProf.HasActiveRun = hasActiveRun;

                // Điểm của riêng map này; tài khoản mới chưa chơi thì điểm luôn = 0
                if (mapProf.TotalMonstersKilled > 0 || mapProf.HighestWaveReached > 1)
                {
                    int clearedWaves = Mathf.Max(0, mapProf.HighestWaveReached - 1);
                    mapProf.TotalScore = (clearedWaves * 1000) + (mapProf.TotalMonstersKilled * 25) + Mathf.Max(0, gold - 1200);
                }
                else
                {
                    mapProf.TotalScore = 0;
                }

                if (activeMap == PrehistoricMapType.AncientValley && mapProf.HighestWaveReached >= 10 && CurrentData.DefenseProfile.UnlockedMapMax < 1)
                {
                    CurrentData.DefenseProfile.UnlockedMapMax = 1;
                }
                if (activeMap == PrehistoricMapType.VolcanicGorge && mapProf.HighestWaveReached >= 10 && CurrentData.DefenseProfile.UnlockedMapMax < 2)
                {
                    CurrentData.DefenseProfile.UnlockedMapMax = 2;
                }
                mapProf.UnlockedMapMax = CurrentData.DefenseProfile.UnlockedMapMax;

                SyncAggregateProfiles(activeMap);
            }

            SaveDataToDisk();
            SaveToSlot(PrehistoricGameMode.TowerDefense, 0, isAutoSave: true, mapOverride: activeMap);
            AutoSyncToCloudIfOnline();
            var savedProf = GetDefenseProfile(activeMap);
            Debug.Log($"<color=green>[SaveSystem]</color> Auto-Saved Defense Run ({activeMap}): Wave {savedProf.CurrentWave}, Gold {savedProf.Gold}g, Active: {hasActiveRun}");
        }

        public void AutoSaveAssaultRun(bool hasActiveRun = true)
        {
            EnsureProfilesInitialized();

            PrehistoricMapType activeMap = PrehistoricMapManager.CurrentMap;
            bool isGameplayActive = !UI.PrehistoricMainMenu.IsAnyMenuOrAuthOpen;
            if (isGameplayActive && PrehistoricGameModeManager.Instance != null)
            {
                var mapProf = GetAssaultProfile(activeMap);
                int level = PrehistoricGameModeManager.Instance.AssaultLevel;
                if (PrehistoricGameModeManager.Instance.AssaultPhase == PrehistoricAssaultPhase.Victory)
                {
                    // Vừa chiếm thành thắng lợi: Tiến trình lưu là màn kế tiếp
                    level = level + 1;
                }

                int meat = 500;
                DinoSpawner spawner = DinoSpawner.Instance != null ? DinoSpawner.Instance : FindAnyObjectByType<DinoSpawner>();
                if (spawner != null) meat = Mathf.Max(500, spawner.ResourcesToSpend);

                int fullHp = 1800 + (level - 1) * 450;
                int baseHp = fullHp;
                int maxHp = fullHp;
                if (PrehistoricGameModeManager.Instance != null && PrehistoricGameModeManager.Instance.AssaultPhase == PrehistoricAssaultPhase.Combat && PrehistoricVillageBase.Instance != null)
                {
                    baseHp = PrehistoricVillageBase.Instance.Health;
                    maxHp = PrehistoricVillageBase.Instance.MaxHealth > 0 ? PrehistoricVillageBase.Instance.MaxHealth : fullHp;
                }

                mapProf.AssaultLevel = level;
                mapProf.HighestLevelReached = Mathf.Max(mapProf.HighestLevelReached, level);
                mapProf.MapIndex = (int)activeMap;
                mapProf.Meat = meat;
                mapProf.BaseHealth = baseHp;
                mapProf.MaxBaseHealth = maxHp;
                mapProf.HasActiveRun = hasActiveRun;

                if (activeMap == PrehistoricMapType.AncientValley && mapProf.HighestLevelReached >= 10 && CurrentData.AssaultProfile.UnlockedMapMax < 1)
                {
                    CurrentData.AssaultProfile.UnlockedMapMax = 1;
                }
                if (activeMap == PrehistoricMapType.VolcanicGorge && mapProf.HighestLevelReached >= 10 && CurrentData.AssaultProfile.UnlockedMapMax < 2)
                {
                    CurrentData.AssaultProfile.UnlockedMapMax = 2;
                }
                mapProf.UnlockedMapMax = CurrentData.AssaultProfile.UnlockedMapMax;

                SyncAggregateProfiles(activeMap);
            }

            SaveDataToDisk();
            SaveToSlot(PrehistoricGameMode.DinoAssault, 0, isAutoSave: true, mapOverride: activeMap);
            AutoSyncToCloudIfOnline();
            var savedProf = GetAssaultProfile(activeMap);
            Debug.Log($"<color=green>[SaveSystem]</color> Auto-Saved Assault Run ({activeMap}): Level {savedProf.AssaultLevel}, Meat {savedProf.Meat}, Active: {hasActiveRun}");
        }

        public void SaveDataToDisk()
        {
            if (CurrentData == null) CurrentData = new PrehistoricSaveData();
            string activeUsername = GetActiveAccountUsername();
            if (!string.IsNullOrEmpty(activeUsername))
            {
                CurrentData.AccountUsername = activeUsername;
            }
            if (PrehistoricAudioManager.Instance != null)
            {
                CurrentData.MasterVolume = PrehistoricAudioManager.Instance.MasterVolume;
                CurrentData.BgmVolume = PrehistoricAudioManager.Instance.BgmVolume;
                CurrentData.SfxVolume = PrehistoricAudioManager.Instance.SfxVolume;
                CurrentData.IsBgmEnabled = PrehistoricAudioManager.Instance.IsBgmEnabled;
                CurrentData.IsSfxEnabled = PrehistoricAudioManager.Instance.IsSfxEnabled;
            }

            string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            if (CurrentData.DefenseProfile != null) CurrentData.DefenseProfile.LastSavedTimestamp = timestamp;
            if (CurrentData.AssaultProfile != null) CurrentData.AssaultProfile.LastSavedTimestamp = timestamp;
            if (CurrentData.MapDefenseProfiles != null)
            {
                for (int i = 0; i < CurrentData.MapDefenseProfiles.Length; i++)
                {
                    if (CurrentData.MapDefenseProfiles[i] != null && string.IsNullOrEmpty(CurrentData.MapDefenseProfiles[i].LastSavedTimestamp))
                    {
                        CurrentData.MapDefenseProfiles[i].LastSavedTimestamp = timestamp;
                    }
                }
            }
            if (CurrentData.MapAssaultProfiles != null)
            {
                for (int i = 0; i < CurrentData.MapAssaultProfiles.Length; i++)
                {
                    if (CurrentData.MapAssaultProfiles[i] != null && string.IsNullOrEmpty(CurrentData.MapAssaultProfiles[i].LastSavedTimestamp))
                    {
                        CurrentData.MapAssaultProfiles[i].LastSavedTimestamp = timestamp;
                    }
                }
            }

            SyncMapProfilesIntoSlotsCollection();

            try
            {
                string json = JsonUtility.ToJson(CurrentData, true);
                File.WriteAllText(SaveFilePath, json);
                OnGameSaved?.Invoke(CurrentData);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveSystem] Failed to write save file: {ex.Message}");
            }
        }

        public void RecordMonsterKilled()
        {
            EnsureProfilesInitialized();
            var mapProf = GetDefenseProfile(PrehistoricMapManager.CurrentMap);
            mapProf.TotalMonstersKilled++;
            mapProf.TotalScore += 25;
            CurrentData.DefenseProfile.TotalMonstersKilled = GetTotalKillsAcrossMaps();
            CurrentData.DefenseProfile.TotalScore = GetTotalDefenseScoreAcrossMaps();
        }

        public void SetPlayerChiefName(string newName)
        {
            if (string.IsNullOrWhiteSpace(newName)) return;
            CurrentData.PlayerChiefName = newName.Trim();
            AutoSaveCurrentRun(CurrentData.HasActiveRun);
        }

        public void ResetForNewAccount(string newName, string accountUsername = "", bool uploadToCloud = false)
        {
            string chiefName = string.IsNullOrWhiteSpace(newName) ? "Tù Trưởng Tiền Sử" : newName.Trim();
            string resolvedUsername = !string.IsNullOrWhiteSpace(accountUsername)
                ? accountUsername.Trim().ToLowerInvariant()
                : GetActiveAccountUsername();

            DeleteAllLocalSaveFiles();

            CurrentData = new PrehistoricSaveData();
            CurrentData.AccountUsername = resolvedUsername;
            CurrentData.PlayerChiefName = chiefName;
            CurrentData.UnlockedMapMax = 0; // KHÓA toàn bộ map phụ (chỉ mở Thung Lũng Cổ Đại)
            CurrentData.LastPlayedMode = PrehistoricGameMode.TowerDefense;

            CurrentData.DefenseProfile = CreateDefaultDefenseProfile(0, 0);
            CurrentData.AssaultProfile = CreateDefaultAssaultProfile(0, 0);
            CurrentData.MapDefenseProfiles = new DefenseSaveProfile[MAP_COUNT];
            CurrentData.MapAssaultProfiles = new AssaultSaveProfile[MAP_COUNT];
            for (int i = 0; i < MAP_COUNT; i++)
            {
                CurrentData.MapDefenseProfiles[i] = CreateDefaultDefenseProfile(i, 0);
                CurrentData.MapAssaultProfiles[i] = CreateDefaultAssaultProfile(i, 0);
            }

            CurrentData.SlotsCollection = new SaveSlotsCollection();
            EnsureAutoSaveSlotPresent();

            _lastSubmittedScore = 0;
            _lastAutoCloudSyncTime = -99f;

            SaveDataToDisk();
            SyncLiveSessionOnAccountChange();

            // Chỉ đồng bộ hồ sơ sạch lên Cloud khi được yêu cầu (ví dụ ngay sau khi Đăng Ký tài khoản mới, KHÔNG upload khi Đăng Xuất sang Khách)
            if (uploadToCloud && !string.IsNullOrEmpty(resolvedUsername) && IOCloudManager.Instance != null && IOCloudManager.Instance.IsCloudConnected && IOCloudManager.Instance.IsLoggedIn)
            {
                IOCloudManager.Instance.SaveProgressToCloud(chiefName, 1200, 1, "TowerDefense");
            }

            OnGameLoaded?.Invoke(CurrentData);
            OnGameSaved?.Invoke(CurrentData);
            Debug.Log($"<color=green>[SaveSystem]</color> Đã khởi tạo hồ sơ sạch cho [{resolvedUsername}] ({chiefName}). Điểm = 0, Khóa toàn bộ map ngoài Thung Lũng Cổ Đại.");
        }

        public void LoadFromCloudSaveDirect(CloudSaveResponse loaded, string expectedUsername = "")
        {
            if (loaded == null || string.IsNullOrWhiteSpace(loaded.player_id)) return;

            string loadedId = loaded.player_id.Trim().ToLowerInvariant();
            string targetId = !string.IsNullOrWhiteSpace(expectedUsername)
                ? expectedUsername.Trim().ToLowerInvariant()
                : GetActiveAccountUsername();

            if (!string.IsNullOrEmpty(targetId) && !string.Equals(loadedId, targetId, StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogWarning($"[SaveSystem] Bỏ qua Cloud Save của [{loadedId}] vì phiên hiện tại đang thuộc về [{targetId}].");
                return;
            }

            // Xóa sạch file local cũ của tài khoản trước đó để không bao giờ bị lẫn khe lưu / tiến trình cũ
            DeleteAllLocalSaveFiles();

            CurrentData = new PrehistoricSaveData();
            CurrentData.AccountUsername = loadedId;
            CurrentData.PlayerChiefName = !string.IsNullOrWhiteSpace(loaded.player_name) ? loaded.player_name.Trim() : loadedId;
            CurrentData.LastPlayedMode = string.Equals(loaded.selected_mode, "DinoAssault", StringComparison.OrdinalIgnoreCase)
                ? PrehistoricGameMode.DinoAssault
                : PrehistoricGameMode.TowerDefense;

            int defWave = loaded.defense_wave > 0 ? loaded.defense_wave : (loaded.highest_wave > 0 ? loaded.highest_wave : 1);
            int defHighest = loaded.defense_highest_wave > 0 ? loaded.defense_highest_wave : (loaded.highest_wave > 0 ? loaded.highest_wave : 1);
            defHighest = Mathf.Max(defWave, defHighest);
            int defGold = loaded.defense_gold > 0 ? loaded.defense_gold : (loaded.coins > 0 ? loaded.coins : PrehistoricGameplayManager.GetDefenseStartingGoldForWave(defWave));
            int defMapIdx = Mathf.Clamp(loaded.defense_map_index, 0, MAP_COUNT - 1);

            CurrentData.DefenseProfile = new DefenseSaveProfile
            {
                CurrentWave = Mathf.Max(1, defWave),
                HighestWaveReached = Mathf.Max(1, defHighest),
                Gold = Mathf.Max(500, defGold),
                BaseHealth = 1000,
                MaxBaseHealth = 1000,
                TotalMonstersKilled = Mathf.Max(0, loaded.total_monsters_killed),
                TotalScore = Mathf.Max(0, loaded.total_score),
                MapIndex = defMapIdx,
                UnlockedMapMax = Mathf.Clamp(loaded.defense_unlocked_map_max, 0, MAP_COUNT - 1),
                HasActiveRun = loaded.defense_has_run
            };

            int assLevel = loaded.assault_level > 0 ? loaded.assault_level : 1;
            int assHighest = loaded.assault_highest_level > 0 ? loaded.assault_highest_level : 1;
            assHighest = Mathf.Max(assLevel, assHighest);
            int assMeat = loaded.assault_meat > 0 ? loaded.assault_meat : PrehistoricGameModeManager.GetFixedMeatForLevel(assLevel);
            int assFullHp = 1000 + (Mathf.Max(1, assLevel) - 1) * 350;
            int assMapIdx = Mathf.Clamp(loaded.assault_map_index, 0, MAP_COUNT - 1);

            CurrentData.AssaultProfile = new AssaultSaveProfile
            {
                AssaultLevel = Mathf.Max(1, assLevel),
                HighestLevelReached = Mathf.Max(1, assHighest),
                Meat = Mathf.Max(500, assMeat),
                BaseHealth = assFullHp,
                MaxBaseHealth = assFullHp,
                MapIndex = assMapIdx,
                UnlockedMapMax = Mathf.Clamp(loaded.assault_unlocked_map_max, 0, MAP_COUNT - 1),
                HasActiveRun = loaded.assault_has_run
            };

            // Đọc slots_json trước để khôi phục dữ liệu độc lập của từng Map (nếu có)
            bool hasPerMapDefFromCloud = false;
            bool hasPerMapAssFromCloud = false;
            CurrentData.MapDefenseProfiles = new DefenseSaveProfile[MAP_COUNT];
            CurrentData.MapAssaultProfiles = new AssaultSaveProfile[MAP_COUNT];

            if (!string.IsNullOrEmpty(loaded.slots_json) && loaded.slots_json != "{}")
            {
                try
                {
                    SaveSlotsCollection sc = JsonUtility.FromJson<SaveSlotsCollection>(loaded.slots_json);
                    if (sc != null)
                    {
                        if (sc.slots == null) sc.slots = new System.Collections.Generic.List<SaveSlotData>();
                        CurrentData.SlotsCollection = sc;

                        if (sc.mapDefenseProfiles != null && sc.mapDefenseProfiles.Length > 0)
                        {
                            for (int i = 0; i < Mathf.Min(sc.mapDefenseProfiles.Length, MAP_COUNT); i++)
                            {
                                if (sc.mapDefenseProfiles[i] != null)
                                {
                                    CurrentData.MapDefenseProfiles[i] = CloneDefenseProfile(sc.mapDefenseProfiles[i], i);
                                    hasPerMapDefFromCloud = true;
                                }
                            }
                        }
                        if (sc.mapAssaultProfiles != null && sc.mapAssaultProfiles.Length > 0)
                        {
                            for (int i = 0; i < Mathf.Min(sc.mapAssaultProfiles.Length, MAP_COUNT); i++)
                            {
                                if (sc.mapAssaultProfiles[i] != null)
                                {
                                    CurrentData.MapAssaultProfiles[i] = CloneAssaultProfile(sc.mapAssaultProfiles[i], i);
                                    hasPerMapAssFromCloud = true;
                                }
                            }
                        }

                        CurrentData.DefenseProfile.UnlockedMapMax = Mathf.Max(CurrentData.DefenseProfile.UnlockedMapMax, Mathf.Clamp(sc.defenseUnlockedMapMax, 0, MAP_COUNT - 1));
                        CurrentData.AssaultProfile.UnlockedMapMax = Mathf.Max(CurrentData.AssaultProfile.UnlockedMapMax, Mathf.Clamp(sc.assaultUnlockedMapMax, 0, MAP_COUNT - 1));
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[SaveSystem] Lỗi đọc slots từ Cloud: {ex.Message}");
                }
            }

            // Nếu Cloud Save chưa có mảng per-map (từ bản cũ), chỉ đặt dữ liệu vào đúng 1 map (defMapIdx / assMapIdx)
            if (!hasPerMapDefFromCloud)
            {
                CurrentData.MapDefenseProfiles[defMapIdx] = CloneDefenseProfile(CurrentData.DefenseProfile, defMapIdx);
            }
            if (!hasPerMapAssFromCloud)
            {
                CurrentData.MapAssaultProfiles[assMapIdx] = CloneAssaultProfile(CurrentData.AssaultProfile, assMapIdx);
            }
            for (int i = 0; i < MAP_COUNT; i++)
            {
                if (CurrentData.MapDefenseProfiles[i] == null) CurrentData.MapDefenseProfiles[i] = CreateDefaultDefenseProfile(i);
                if (CurrentData.MapAssaultProfiles[i] == null) CurrentData.MapAssaultProfiles[i] = CreateDefaultAssaultProfile(i);
            }

            // Chỉ giữ unlock map theo đúng logic mở khóa từng chế độ + di sản cloud cũ nếu có
            int legacyCloudUnlock = (loaded.defense_unlocked_map_max == 0 && loaded.assault_unlocked_map_max == 0 && loaded.unlocked_map_max > 0)
                ? Mathf.Clamp(loaded.unlocked_map_max, 0, MAP_COUNT - 1)
                : 0;
            if (legacyCloudUnlock > 0)
            {
                CurrentData.DefenseProfile.UnlockedMapMax = Mathf.Max(CurrentData.DefenseProfile.UnlockedMapMax, legacyCloudUnlock);
                CurrentData.AssaultProfile.UnlockedMapMax = Mathf.Max(CurrentData.AssaultProfile.UnlockedMapMax, legacyCloudUnlock);
            }

            EnsureProfilesInitialized();
            PrehistoricMapType preferredMap = CurrentData.LastPlayedMode == PrehistoricGameMode.DinoAssault
                ? (PrehistoricMapType)assMapIdx
                : (PrehistoricMapType)defMapIdx;
            SyncAggregateProfiles(preferredMap);
            EnsureAutoSaveSlotPresent();

            _lastSubmittedScore = CurrentData.TotalScore;
            _lastAutoCloudSyncTime = -99f;

            SaveDataToDisk();
            SyncLiveSessionOnAccountChange();

            OnGameLoaded?.Invoke(CurrentData);
            OnGameSaved?.Invoke(CurrentData);
            Debug.Log($"<color=cyan>[IO Cloud]</color> Nạp thành công Cloud Save của [{CurrentData.AccountUsername}] ({CurrentData.PlayerChiefName}): Def Map1={CurrentData.MapDefenseProfiles[0].CurrentWave}, Map2={CurrentData.MapDefenseProfiles[1].CurrentWave}, Assault Map1={CurrentData.MapAssaultProfiles[0].AssaultLevel}, Map2={CurrentData.MapAssaultProfiles[1].AssaultLevel}, UnlockedMapMax={CurrentData.UnlockedMapMax}");
        }

        private void SyncLiveSessionOnAccountChange()
        {
            if (CurrentData == null) return;

            int rawMapIdx = CurrentData.LastPlayedMode == PrehistoricGameMode.DinoAssault
                ? (CurrentData.AssaultProfile != null ? CurrentData.AssaultProfile.MapIndex : 0)
                : (CurrentData.DefenseProfile != null ? CurrentData.DefenseProfile.MapIndex : 0);
            int clampedMapIdx = Mathf.Clamp(rawMapIdx, 0, Mathf.Clamp(CurrentData.UnlockedMapMax, 0, MAP_COUNT - 1));
            PrehistoricMapType syncedMap = (PrehistoricMapType)clampedMapIdx;
            if (!IsMapUnlocked(syncedMap, CurrentData.LastPlayedMode))
            {
                syncedMap = PrehistoricMapType.AncientValley;
            }

            if (UI.PrehistoricMainMenu.Instance != null)
            {
                UI.PrehistoricMainMenu.Instance.SelectedMode = CurrentData.LastPlayedMode;
                UI.PrehistoricMainMenu.Instance.SelectedMap = syncedMap;
            }

            if (PrehistoricMapManager.CurrentMap != syncedMap)
            {
                PrehistoricMapManager.ApplyMapTheme(syncedMap);
            }

            var syncedDef = GetDefenseProfile(syncedMap);
            if (PrehistoricGameplayManager.Instance != null && syncedDef != null)
            {
                PrehistoricGameplayManager.Instance.SyncStateFromAccountSwitch(
                    syncedDef.CurrentWave,
                    syncedDef.Gold,
                    syncedDef.MaxBaseHealth);
            }

            var syncedAss = GetAssaultProfile(syncedMap);
            if (PrehistoricGameModeManager.Instance != null && syncedAss != null)
            {
                PrehistoricGameModeManager.Instance.SyncStateFromAccountSwitch(
                    syncedAss.AssaultLevel,
                    syncedAss.Meat);
            }
        }

        public void ResetDefenseSave()
        {
            EnsureProfilesInitialized();
            PrehistoricMapType map = ResolveActiveOrSelectedMap();
            int mapIdx = Mathf.Clamp((int)map, 0, MAP_COUNT - 1);
            int unlock = CurrentData.DefenseProfile != null ? CurrentData.DefenseProfile.UnlockedMapMax : 0;
            CurrentData.MapDefenseProfiles[mapIdx] = CreateDefaultDefenseProfile(mapIdx, unlock);
            SyncAggregateProfiles(map);
            SaveDataToDisk();
            DeleteSlot(PrehistoricGameMode.TowerDefense, 0, isAutoSave: true, mapOverride: map);
            Debug.Log($"<color=orange>[SaveSystem]</color> Reset Defense save profile for {map}.");
        }

        public void ResetAssaultSave()
        {
            EnsureProfilesInitialized();
            PrehistoricMapType map = ResolveActiveOrSelectedMap();
            int mapIdx = Mathf.Clamp((int)map, 0, MAP_COUNT - 1);
            int unlock = CurrentData.AssaultProfile != null ? CurrentData.AssaultProfile.UnlockedMapMax : 0;
            CurrentData.MapAssaultProfiles[mapIdx] = CreateDefaultAssaultProfile(mapIdx, unlock);
            SyncAggregateProfiles(map);
            SaveDataToDisk();
            DeleteSlot(PrehistoricGameMode.DinoAssault, 0, isAutoSave: true, mapOverride: map);
            Debug.Log($"<color=orange>[SaveSystem]</color> Reset Assault save profile for {map}.");
        }

        public void ResetSaveData()
        {
            try
            {
                if (File.Exists(SaveFilePath)) File.Delete(SaveFilePath);
                if (File.Exists(LegacySaveFilePath)) File.Delete(LegacySaveFilePath);
                if (Directory.Exists(SaveSlotsDirectory)) Directory.Delete(SaveSlotsDirectory, true);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveSystem] Error deleting save files: {ex.Message}");
            }

            CurrentData = new PrehistoricSaveData();
            Debug.Log("<color=orange>[SaveSystem]</color> All save data and slot files have been completely reset.");
            OnGameSaved?.Invoke(CurrentData);
        }

        private float _lastAutoCloudSyncTime = -99f;
        private bool _cloudHooksBound = false;

        private void Start()
        {
            BindCloudHooks();
        }

        private void BindCloudHooks()
        {
            if (_cloudHooksBound || IOCloudManager.Instance == null) return;
            IOCloudManager.Instance.OnCloudSaveLoaded += HandleCloudSaveLoaded;
            IOCloudManager.Instance.OnCollectSaveSnapshot = CollectCloudSnapshot;
            _cloudHooksBound = true;
        }

        private (string playerName, int coins, int highestWave, string mode) CollectCloudSnapshot()
        {
            EnsureProfilesInitialized();
            SyncMapProfilesIntoSlotsCollection();
            bool isAssault = CurrentData.LastPlayedMode == PrehistoricGameMode.DinoAssault;
            int waveOrLvl = isAssault ? GetGlobalHighestAssaultLevel() : GetGlobalHighestDefenseWave();
            int res = isAssault ? CurrentData.AssaultProfile.Meat : CurrentData.DefenseProfile.Gold;
            return (CurrentData.PlayerChiefName, res, waveOrLvl, CurrentData.LastPlayedMode.ToString());
        }

        private void HandleCloudSaveLoaded(CloudSaveResponse loaded)
        {
            if (loaded == null || string.IsNullOrWhiteSpace(loaded.player_id)) return;
            string expected = GetActiveAccountUsername();
            LoadFromCloudSaveDirect(loaded, expected);
        }

        public void SaveToCloudSyncNow()
        {
            if (IOCloudManager.Instance != null && IOCloudManager.Instance.IsCloudConnected)
            {
                var snap = CollectCloudSnapshot();
                IOCloudManager.Instance.SaveProgressToCloudSync(snap.playerName, snap.coins, snap.highestWave, snap.mode);
            }
        }

        private int _lastSubmittedScore = -1;

        private void AutoSyncToCloudIfOnline()
        {
            BindCloudHooks();
            if (s_isApplicationQuitting) return;
            if (Time.unscaledTime - _lastAutoCloudSyncTime < 2.0f) return;

            if (IOCloudManager.Instance != null && IOCloudManager.Instance.IsCloudConnected)
            {
                _lastAutoCloudSyncTime = Time.unscaledTime;
                var snap = CollectCloudSnapshot();
                IOCloudManager.Instance.SaveProgressToCloud(snap.playerName, snap.coins, snap.highestWave, snap.mode);
                bool hasActuallyPlayed = (CurrentData.DefenseProfile != null && (CurrentData.DefenseProfile.HighestWaveReached > 1 || CurrentData.DefenseProfile.TotalMonstersKilled > 0)) ||
                                         (CurrentData.AssaultProfile != null && CurrentData.AssaultProfile.HighestLevelReached > 1);
                if (CurrentData.TotalScore > 0 && hasActuallyPlayed && CurrentData.TotalScore != _lastSubmittedScore)
                {
                    _lastSubmittedScore = CurrentData.TotalScore;
                    IOCloudManager.Instance.SubmitScoreToCloud(snap.playerName, CurrentData.TotalScore, snap.highestWave);
                }
            }
        }

        public void SyncToCloud(Action<bool, string> onComplete)
        {
            if (IOCloudManager.Instance != null && IOCloudManager.Instance.IsCloudConnected)
            {
                IOCloudManager.Instance.SaveProgressToCloud(CurrentData.PlayerChiefName, CurrentData.Gold, CurrentData.HighestWaveReached, CurrentData.LastPlayedMode.ToString());
                bool hasActuallyPlayed = (CurrentData.DefenseProfile != null && (CurrentData.DefenseProfile.HighestWaveReached > 1 || CurrentData.DefenseProfile.TotalMonstersKilled > 0)) ||
                                         (CurrentData.AssaultProfile != null && CurrentData.AssaultProfile.HighestLevelReached > 1);
                if (CurrentData.TotalScore > 0 && hasActuallyPlayed)
                {
                    IOCloudManager.Instance.SubmitScoreToCloud(CurrentData.PlayerChiefName, CurrentData.TotalScore, CurrentData.HighestWaveReached);
                }
                onComplete?.Invoke(true, $"Đã đồng bộ thành công hồ sơ [{CurrentData.PlayerChiefName}] ({CurrentData.TotalScore} điểm) lên IO Cloud!");
            }
            else
            {
                onComplete?.Invoke(false, $"Cloud backend offline. Điểm kỷ lục ({CurrentData.TotalScore} điểm) đã được lưu an toàn trên máy.");
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && !UI.PrehistoricMainMenu.IsAnyMenuOrAuthOpen)
            {
                AutoSaveCurrentRun(true);
                SaveDataToDisk();
            }
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus && !UI.PrehistoricMainMenu.IsAnyMenuOrAuthOpen)
            {
                AutoSaveCurrentRun(true);
                SaveDataToDisk();
            }
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void OnApplicationQuit()
        {
            if (!UI.PrehistoricMainMenu.IsAnyMenuOrAuthOpen)
            {
                AutoSaveCurrentRun(true);
            }
            SaveDataToDisk();
            SaveToCloudSyncNow();
            s_isApplicationQuitting = true;
        }
    }
}
