/* ============================================================================
 * CHỈ MỤC DÒNG CODE (PrehistoricGameplayManager - ĐIỀU PHỐI WAVE & DÙNG KẾT QUẢ DEEP)
 * - Line 1977-2040: Bắt đầu wave & chạy 5s đếm ngược AI phân tích bản đồ (StartNextWave)
 * - Line 2042-2200: Sinh khủng long ra sân & kích hoạt đột biến map Lửa/Băng (SpawnWaveRoutine)
 * - Line 2202-2226: Chọn nguồn tạo wave ưu tiên Deep Learning (GenerateWaveComposition)
 * - Line 2319-2418: TRỰC TIẾP DÙNG KẾT QUẢ DEEP LEARNING -> Chia tỷ lệ Velociraptor/Pterodactyl/Ankylosaurus
 * - Line 2426-2525: Gửi thưởng/phạt về Q-Learning khi quái chết hoặc chạm căn cứ
 * ============================================================================ */

using System;
using System.Collections;
using System.Collections.Generic;
using LlamAcademy.Dinos.AI;
using LlamAcademy.Dinos.Config;
using LlamAcademy.Dinos.Enemy;
using LlamAcademy.Dinos.Player;
using LlamAcademy.Dinos.UI;
using LlamAcademy.Dinos.Unit;
using LlamAcademy.Dinos.Utility;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace LlamAcademy.Dinos.RoundManagement
{
    public enum PrehistoricWavePhase
    {
        BuildingPhase,      // Người chơi tự do đặt tháp, chuẩn bị chiến lược
        TacticalCountdown,  // 5s đếm ngược: AI Director phân tích ma trận phòng thủ, thiết lập hành vi bầy đàn và khóa đặt tháp
        CombatPhase,        // Khủng long tấn công, tháp phòng thủ
        WaveCleared,        // Đợt hoàn tất, nhận thưởng vàng
        GameOver,           // Ngôi làng bị phá hủy, thất thủ
        Victory             // Tiêu diệt Boss T-Rex ở Đợt 10, khải hoàn
    }

    [DefaultExecutionOrder(-10)]
    public class PrehistoricGameplayManager : MonoBehaviour
    {
        public static PrehistoricGameplayManager Instance { get; private set; }

        [Header("=== Village Base Defense Stats ===")]
        [SerializeField] private int _MaxBaseHealth = 2000;
        [SerializeField] private int _CurrentBaseHealth = 2000;
        public int MaxBaseHealth => _MaxBaseHealth;
        public int CurrentBaseHealth => _CurrentBaseHealth;
        public Transform BaseTarget { get; private set; }

        [Header("=== Wave Configuration ===")]
        [SerializeField] private int _CurrentWave = 1;
        [SerializeField] private int _MaxWaves = 10;
        [SerializeField] private PrehistoricWavePhase _CurrentPhase = PrehistoricWavePhase.BuildingPhase;
        public int CurrentWave => _CurrentWave;
        public int MaxWaves => _MaxWaves;
        public PrehistoricWavePhase CurrentPhase => _CurrentPhase;

        [Header("=== Spawn Points ===")]
        [SerializeField] private Transform[] SpawnPoints;

        [Header("=== Dinosaur Prefabs ===")]
        [SerializeField] private GameObject RaptorPrefab;
        [SerializeField] private GameObject PterodactylPrefab;
        [SerializeField] private GameObject AnkylosaurusPrefab;
        [SerializeField] private GameObject TRexBossPrefab;

        [Header("=== Economy & Rewards ===")]
        [SerializeField] private int StartingGold = 1200;
        public int StartingGoldAmount => StartingGold;
        [SerializeField] private int WaveCompletionBaseGold = 250;

        /// <summary>
        /// Ngân sách vàng chuẩn cho từng đợt ở chế độ Thủ Thành:
        /// Đợt 1: 1200g | Mỗi đợt tiếp theo tăng thêm 500g để người chơi thoải mái mua sắm và dàn trận
        /// </summary>
        public static int GetDefenseStartingGoldForWave(int wave) => 1200 + Mathf.Max(0, wave - 1) * 500;

        [Header("=== State & Tracking ===")]
        [SerializeField] private int MonstersAliveCount = 0;
        [SerializeField] private int TotalMonstersInWave = 0;
        public int MonstersAlive => MonstersAliveCount;

        [Header("=== Tactical Countdown ===")]
        private float _TacticalCountdownRemaining = 0f;
        public float TacticalCountdownRemaining => _TacticalCountdownRemaining;
        private Coroutine _TacticalCountdownRoutine;

        // Events
        public event Action<int, int> OnBaseHealthChanged; // current, max
        public event Action<int> OnWaveStarted;             // waveIndex
        public event Action<int, int> OnWaveCompleted;       // waveIndex, goldReward
        public event Action OnGameOver;
        public event Action OnVictory;
        public event Action<PrehistoricWavePhase> OnPhaseChanged;

        public List<Unit.Unit> ActiveMonsters = new();
        private int _MonstersRemainingToSpawn = 0;
        private Coroutine WaveSpawnRoutine;
        private BossDino ActiveBossInstance;
        private string ScreenAnnouncement = "";
        private float AnnouncementTimer = 0f;

        // Vị trí gốc của Camera và Player để reset hoàn toàn khi chơi lại
        private Vector3 _InitialCameraPos;
        private Quaternion _InitialCameraRot;
        private Vector3 _InitialPlayerPos;
        private Quaternion _InitialPlayerRot;
        private GameObject _PlayerObj;
        private bool _InitializedFromMenuOrSave = false;

        // Điều khiển thanh đặt tháp và cuộn ngang linh hoạt (PC & Mobile)
        private Vector2 _ToolbarScrollPosition = Vector2.zero;
        private bool _IsDraggingToolbar = false;
        private float _ToolbarDragStartMouseX = 0f;
        private float _ToolbarDragStartScrollX = 0f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                if (GetComponents<MonoBehaviour>().Length > 1) Destroy(this);
                else Destroy(gameObject);
                return;
            }
            Instance = this;
            _InitializedFromMenuOrSave = false;
            AI.ThreatAwarePathfinding.EnsureInstance();

            if (Camera.main != null)
            {
                _InitialCameraPos = Camera.main.transform.position;
                _InitialCameraRot = Camera.main.transform.rotation;
            }
            _PlayerObj = GameObject.FindWithTag("Player");
            if (_PlayerObj != null)
            {
                _InitialPlayerPos = _PlayerObj.transform.position;
                _InitialPlayerRot = _PlayerObj.transform.rotation;
            }

            if (_MaxBaseHealth < 2000) _MaxBaseHealth = 2000;
            _CurrentBaseHealth = _MaxBaseHealth;

            CleanupInvisibleAndStrayObjects();
            DeactivateDefaultSceneBarricades();
            // Đảm bảo Smooth Floor không bị bất kỳ NavMeshModifier nào loại trừ khỏi bản đồ
            var allNavMods = FindObjectsByType<Unity.AI.Navigation.NavMeshModifier>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var mod in allNavMods)
            {
                if (mod != null && mod.gameObject.name.Contains("Smooth Floor"))
                {
                    mod.ignoreFromBuild = false;
                }
            }

            EnsureScenicFortressWalkways();
            EnsureVillageBridgesDestructible();
            ConfigureAllCustomBarricades();
            EnsureAudioManagerAndSettingsMenu();
            LocateBaseTarget();
            EnsureSpawnPoints();
            LoadDinoPrefabsIfNull();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private static void DisableStrayTransformImmediately(Transform t)
        {
            if (t == null) return;
            foreach (var u in t.GetComponentsInChildren<Unit.Unit>(true))
            {
                if (u != null && HealthBarCanvas.HasInstance)
                {
                    HealthBarCanvas.Instance.Unregister(u);
                }
            }
            foreach (var obs in t.GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>(true))
            {
                if (obs != null) { obs.carving = false; obs.enabled = false; }
            }
            foreach (var c in t.GetComponentsInChildren<Collider>(true))
            {
                if (c != null) c.enabled = false;
            }
            t.gameObject.SetActive(false);
        }

        private static bool IsObsoleteFortressGroupOrChild(Transform t)
        {
            if (t == null) return false;
            Transform cur = t;
            while (cur != null)
            {
                string cn = cur.gameObject.name;
                if (cn == "Left_Wing_Wall" || cn == "Right_Wing_Wall" ||
                    cn == "Right_Flank_Wall" || cn == "Gate_Portcullis_Barricade")
                {
                    return true;
                }
                cur = cur.parent;
            }
            string n = t.gameObject.name;
            return n.StartsWith("Flank_Barricade_", StringComparison.Ordinal) ||
                   n.StartsWith("Left_Wall_Segment_", StringComparison.Ordinal) ||
                   n.StartsWith("Right_Wall_Segment_", StringComparison.Ordinal);
        }

        private static bool IsDefaultFenceOrBarricade(Transform t)
        {
            if (t == null) return false;
            if (IsObsoleteFortressGroupOrChild(t)) return true;

            Transform cur = t;
            while (cur != null)
            {
                string cn = cur.gameObject.name;
                if (cn == PrehistoricWallPathGuide.CustomWallContainerName ||
                    cn.StartsWith("Perimeter_Barricade_", StringComparison.Ordinal) ||
                    cn.StartsWith("Plank_Defenses", StringComparison.OrdinalIgnoreCase) ||
                    cn.IndexOf("wooden_barricade", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cn.IndexOf("wooden__barricade", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cn.StartsWith("Village_Left_Gap_Wall", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
                cur = cur.parent;
            }

            string n = t.gameObject.name;
            if (n.Contains("(Clone)")) return false;
            return (n.Contains("Barricade") || n.Contains("Palisade") || n.Contains("Wall_Segment")) &&
                   !n.Contains("Tower") && !n.Contains("Arch") && !n.Contains("Fortress_Wall");
        }

        public void CleanupInvisibleAndStrayObjects()
        {
            // Danh sách các vật thể lạc ngoài map hoặc rác thực sự
            string[] invisibleOrStrayNames = new string[]
            {
                "Village_Left_Gap_Wall_128_neg152"
            };

            // Dọn dẹp triệt để bất kỳ component Wall nào vô tình bị gắn trên Canvas, UI hoặc HealthBar
            var allStrayWalls = FindObjectsByType<Unit.Wall>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var sw in allStrayWalls)
            {
                if (sw == null) continue;
                if (sw.GetComponent<RectTransform>() != null || sw.gameObject.layer == 5 ||
                    sw.name.Contains("HealthBar") || sw.name.Contains("Fill") || sw.name.Contains("UnitNameLabel"))
                {
                    Destroy(sw);
                }
            }

            var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (Transform t in allTransforms)
            {
                if (t == null) continue;
                string n = t.gameObject.name;

                // 1. Xóa các vật thể rác hoặc lỗi tọa độ ngoài bản đồ (kể cả 2 chòi canh tàng hình)
                foreach (string strayName in invisibleOrStrayNames)
                {
                    if (n.Equals(strayName, StringComparison.OrdinalIgnoreCase))
                    {
                        DisableStrayTransformImmediately(t);
                        Destroy(t.gameObject);
                        break;
                    }
                }

                // 2. Xóa các thanh cản hoặc tường lạc ở tọa độ bất thường ngoài bản đồ
                if (t != null && (t.position.x > 80f || t.position.z < -100f))
                {
                    if (n.Contains("Wall") || n.Contains("Barricade") || n.Contains("Gap"))
                    {
                        DisableStrayTransformImmediately(t);
                        Destroy(t.gameObject);
                    }
                }

                // 2.1. Xóa triệt để các thanh máu tĩnh mồ côi được lưu sẵn trong Scene của các tường đã bị vô hiệu hóa
                if (n.StartsWith("HealthBar_Left_Wall_") || n.StartsWith("HealthBar_Right_Wall_") ||
                    n.StartsWith("HealthBar_Right_Flank_") || n.StartsWith("HealthBar_Flank_") || n.StartsWith("HealthBar_Gate_") ||
                    n.StartsWith("HealthBar_Village_Left_Gap_") || n.StartsWith("HealthBar_Village_Watchtower_"))
                {
                    t.gameObject.SetActive(false);
                    Destroy(t.gameObject);
                    continue;
                }

                // 2.2. Xóa triệt để mọi cọc gỗ mồ côi nằm trôi nổi ở root scene ngoài hàng rào chính thống
                if (n.StartsWith("Plank_Defenses_low_standardSurface1_0") && t.parent == null)
                {
                    DisableStrayTransformImmediately(t);
                    Destroy(t.gameObject);
                    continue;
                }

                // 3. ĐẢM BẢO CÁC CHÒI GỖ (Big Tower) VÀ CỔNG VÒM (Arch Entry Wall) LUÔN HIỂN THỊ ĐẦY ĐỦ VÀ KHÔNG KẸT ĐƯỜNG
                if (t != null && (n.Contains("Big Tower") || n.Contains("Arch Entry")))
                {
                    // Bật lại toàn bộ MeshRenderer / SkinnedMeshRenderer nếu bị tắt
                    Renderer[] rends = t.GetComponentsInChildren<Renderer>(true);
                    foreach (var r in rends)
                    {
                        if (r != null) r.enabled = true;
                    }

                    // Tắt carving trên NavMeshObstacle của chòi/vòm để không tạo lỗ thủng trên NavMesh gây kẹt khủng long
                    UnityEngine.AI.NavMeshObstacle[] obstacles = t.GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>(true);
                    foreach (var obs in obstacles)
                    {
                        if (obs != null) obs.carving = false;
                    }
                }

                // 4. Đảm bảo mặt sàn phẳng (Smooth Floor, Walkway_Deck) thông suốt, KHÔNG xóa NavMeshObstacle của Cầu Gỗ (Bridge_Tribal/Ramp_Tribal) vì cầu là vật cản có thể phá hủy
                if (t != null && !n.Contains("defenses") &&
                    (n.IndexOf("floor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     n.IndexOf("walkway", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     n.IndexOf("deck", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    Renderer[] rends = t.GetComponentsInChildren<Renderer>(true);
                    foreach (var r in rends)
                    {
                        if (r != null) r.enabled = true;
                    }

                    if (t.TryGetComponent(out UnityEngine.AI.NavMeshObstacle bo)) Destroy(bo);
                }
            }

            // 5. Dọn sạch các thanh HealthBar rác không có cha bị lưu nhầm vào scene
            var allRootGOs = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
            foreach (var go in allRootGOs)
            {
                if (go != null && go.name.StartsWith("HealthBar_"))
                {
                    Destroy(go);
                }
            }

            // 6. Xóa triệt để các thanh máu lơ lửng của Flank Barricade và rào chắn cũ dưới HealthBarCanvas
            if (HealthBarCanvas.HasInstance)
            {
                var canvas = HealthBarCanvas.Instance;
                for (int i = canvas.transform.childCount - 1; i >= 0; i--)
                {
                    Transform c = canvas.transform.GetChild(i);
                    if (c != null && (c.name.Contains("Flank_Barricade") || c.name.Contains("Right_Flank") || c.name.Contains("Flank_Blocker")))
                    {
                        Destroy(c.gameObject);
                    }
                }
            }
        }

        public static bool IsAssaultMode => (PrehistoricGameModeManager.Instance != null && 
                                             PrehistoricGameModeManager.Instance.CurrentMode == PrehistoricGameMode.DinoAssault);

        /// <summary>
        /// Trong chế độ Tower Defense: Vô hiệu hóa toàn bộ tường chắn mặc định có sẵn của cảnh
        /// để người chơi có 100% quyền tự do chiến thuật (Căn cứ mở vs Mê cung - Mazing).
        /// Hàng rào gỗ mặc định chỉ được kích hoạt tự động ở chế độ Công Thành (Dino Assault).
        /// </summary>
        public void DeactivateDefaultSceneBarricades()
        {
            if (IsAssaultMode)
            {
                RestoreAllVillageBarricades();
            }
            else
            {
                RemoveAllVillageFrontBarricades();
            }
        }

        public void EnsureScenicFortressWalkways()
        {
            // Đảm bảo toàn bộ kiến trúc sàn gỗ, hành lang, mái vòm và chòi canh trên tường thành luôn hiển thị nguyên vẹn 100%
            var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var t in allTransforms)
            {
                if (t == null) continue;
                string n = t.gameObject.name;

                bool isScenic = n.Contains("Smooth Floor") || n.Contains("Walkway_Deck") || n.Contains("Collider_Walkway_Deck") ||
                                n.Contains("FloorDeck") || n.StartsWith("Bridge_Tribal", StringComparison.OrdinalIgnoreCase) ||
                                n.StartsWith("Ramp_Tribal", StringComparison.OrdinalIgnoreCase) ||
                                n.Contains("Gate_Overhead_Arch") || n.Contains("Overhead_Arch") || n.Contains("Arch Entry Wall") ||
                                n.Contains("Hut_Tribal") || n.Contains("Tribal_Tent") || n == "Village_Fortress_Wall" || n == "Gate_Complex" ||
                                n.Contains("Big Tower") || n.Contains("Watchtower");

                if (isScenic)
                {
                    if (IsObsoleteFortressGroupOrChild(t) || (!IsAssaultMode && IsDefaultFenceOrBarricade(t)))
                    {
                        continue;
                    }

                    t.gameObject.SetActive(true);
                    foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r != null && !IsObsoleteFortressGroupOrChild(r.transform) && !(!IsAssaultMode && IsDefaultFenceOrBarricade(r.transform)))
                            r.enabled = true;
                    }
                    foreach (var c in t.GetComponentsInChildren<Collider>(true))
                    {
                        if (c != null && !IsObsoleteFortressGroupOrChild(c.transform) && !(!IsAssaultMode && IsDefaultFenceOrBarricade(c.transform)))
                            c.enabled = true;
                    }

                    // Chỉ xóa NavMeshObstacle trên mặt sàn phẳng để không đè NavMesh; giữ nguyên NavMeshObstacle của Bridge_Tribal / Ramp_Tribal
                    if (n.Contains("Floor") || n.Contains("Deck") || n.Contains("Walkway"))
                    {
                        foreach (var obs in t.GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>(true))
                        {
                            obs.enabled = false;
                            Destroy(obs);
                        }
                    }
                }
            }
        }

        public static GameObject FindCustomPerimeterWall()
        {
            var roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
            foreach (var r in roots)
            {
                if (r != null && r.name == PrehistoricWallPathGuide.CustomWallContainerName)
                {
                    return r;
                }
            }
            return GameObject.Find(PrehistoricWallPathGuide.CustomWallContainerName);
        }

        /// <summary>
        /// Xóa bỏ và vô hiệu hóa triệt để toàn bộ hàng rào gỗ mặc định phía trước làng ở chế độ Thủ Thành (Tower Defense)
        /// để người chơi tự do xây dựng phòng tuyến bằng Toolbar hoặc để lối đi mở.
        /// </summary>
        public void RemoveAllVillageFrontBarricades()
        {
            // 1. Vô hiệu hóa triệt để các nhóm container tường cánh mặc định trong cảnh
            string[] rootGroupNames = new string[] { "Left_Wing_Wall", "Right_Wing_Wall", "Right_Flank_Wall", "Gate_Portcullis_Barricade" };
            foreach (string grpName in rootGroupNames)
            {
                GameObject grp = GameObject.Find(grpName);
                if (grp != null)
                {
                    var rends = grp.GetComponentsInChildren<Renderer>(true);
                    foreach (var r in rends) if (r != null) r.enabled = false;
                    var cols = grp.GetComponentsInChildren<Collider>(true);
                    foreach (var c in cols) if (c != null) c.enabled = false;
                    var obs = grp.GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>(true);
                    foreach (var o in obs) if (o != null) { o.enabled = false; o.carving = false; Destroy(o); }
                    var walls = grp.GetComponentsInChildren<Unit.Wall>(true);
                    foreach (var w in walls)
                    {
                        if (w != null)
                        {
                            if (Utility.HealthBarCanvas.HasInstance) Utility.HealthBarCanvas.Instance.Unregister(w);
                            Destroy(w);
                        }
                    }
                    var units = grp.GetComponentsInChildren<Unit.Unit>(true);
                    foreach (var u in units)
                    {
                        if (u != null && Utility.HealthBarCanvas.HasInstance) Utility.HealthBarCanvas.Instance.Unregister(u);
                    }
                    grp.SetActive(false);
                }
            }

            // Vô hiệu hóa triệt để hàng rào bao quanh ở chế độ Thủ thành (người chơi tự do đặt rào theo ý muốn)
            GameObject customWall = FindCustomPerimeterWall();
            if (customWall != null)
            {
                if (Utility.HealthBarCanvas.HasInstance)
                {
                    var cUnits = customWall.GetComponentsInChildren<Unit.Unit>(true);
                    foreach (var u in cUnits) if (u != null) Utility.HealthBarCanvas.Instance.Unregister(u);
                }
                foreach (var r in customWall.GetComponentsInChildren<Renderer>(true)) if (r != null) r.enabled = false;
                foreach (var c in customWall.GetComponentsInChildren<Collider>(true)) if (c != null) c.enabled = false;
                foreach (var o in customWall.GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>(true)) if (o != null) { o.enabled = false; o.carving = false; }
                customWall.SetActive(false);
            }

            // 2. Quét toàn bộ transform và vô hiệu hóa tất cả các đoạn hàng rào gỗ mặc định
            var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (Transform t in allTransforms)
            {
                if (t == null) continue;
                string n = t.gameObject.name;

                // Tuyệt đối không can thiệp vào tường do người chơi xây đặt trong trận (các bản Clone)
                if (n.Contains("(Clone)")) continue;

                // Không can thiệp vào Player, Camera, Light, Canvas, Dino, Base, Egg
                if (n.Contains("Camera") || n.Contains("Light") || n.Contains("Canvas") ||
                    n.Contains("Player") || n.Contains("Dino") || n.Contains("Base") || n.Contains("Egg"))
                {
                    continue;
                }

                // BẢO VỆ TUYỆT ĐỐI TOÀN BỘ CÔNG TRÌNH KIẾN TRÚC LÀNG:
                // Sàn đi bộ, cầu sông, cổng vòm, chòi canh, lều trại, tường thành Village_Fortress_Wall
                bool isScenicVillageStructure = n == "Village_Fortress_Wall" ||
                                                n == "Gate_Complex" ||
                                                n.Contains("Watchtower") ||
                                                n.Contains("Tower") ||
                                                n.Contains("Overhead_Arch") ||
                                                n.Contains("Arch Entry Wall") ||
                                                n.Contains("Smooth Floor") ||
                                                n.Contains("Walkway_Deck") ||
                                                n.Contains("Collider_Walkway_Deck") ||
                                                n.Contains("FloorDeck") ||
                                                n.StartsWith("Bridge_Tribal", StringComparison.OrdinalIgnoreCase) ||
                                                n.StartsWith("Ramp_Tribal", StringComparison.OrdinalIgnoreCase) ||
                                                n.Contains("Hut") ||
                                                n.Contains("Tent") ||
                                                n.Contains("Base");

                if (isScenicVillageStructure)
                {
                    continue; // Tuyệt đối không bao giờ tắt hoặc xóa công trình kiến trúc của làng!
                }

                // Nhận diện đối tượng thuộc nhóm hàng rào phòng thủ cánh trước (Left/Right Wing Wall, Right Flank Wall)
                bool isChildOfDefensiveWallGroup = false;
                if (t.parent != null)
                {
                    string pn = t.parent.name;
                    if (pn == "Left_Wing_Wall" || pn == "Right_Wing_Wall" || pn == "Right_Flank_Wall" || pn == "Gate_Portcullis_Barricade")
                    {
                        isChildOfDefensiveWallGroup = true;
                    }
                }

                bool isFence = isChildOfDefensiveWallGroup ||
                               n.Contains("Wall_Segment") || n.Contains("Plank_Defenses") ||
                               n.Contains("wooden_barricade") || n.Contains("wooden__barricade") ||
                               n.Contains("Gate_Portcullis_Barricade") ||
                               n.Contains("Flank_Barricade") || n.Contains("Village_Left_Gap_Wall") ||
                               (n.Contains("Barricade") && !n.Contains("Tower") && !n.Contains("Arch")) ||
                               (n.Contains("Palisade") && !n.Contains("Tower") && !n.Contains("Arch"));

                if (isFence)
                {
                    if (t.TryGetComponent(out Unit.Wall w))
                    {
                        if (Utility.HealthBarCanvas.HasInstance) Utility.HealthBarCanvas.Instance.Unregister(w);
                        Destroy(w);
                    }
                    if (t.TryGetComponent(out Unit.Unit u) && Utility.HealthBarCanvas.HasInstance)
                    {
                        Utility.HealthBarCanvas.Instance.Unregister(u);
                    }

                    var allObs = t.GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>(true);
                    foreach (var obs in allObs)
                    {
                        if (obs != null)
                        {
                            obs.enabled = false;
                            obs.carving = false;
                            Destroy(obs);
                        }
                    }

                    var allCols = t.GetComponentsInChildren<Collider>(true);
                    foreach (var c in allCols) if (c != null) c.enabled = false;

                    var allRends = t.GetComponentsInChildren<Renderer>(true);
                    foreach (var r in allRends) if (r != null) r.enabled = false;

                    for (int c = t.childCount - 1; c >= 0; c--)
                    {
                        Transform child = t.GetChild(c);
                        if (child != null && child.name.Contains("HealthBar")) Destroy(child.gameObject);
                    }

                    t.gameObject.SetActive(false);
                }
            }

            // Dọn dẹp thanh máu rác của các tường rào đã tắt
            if (Utility.HealthBarCanvas.HasInstance)
            {
                var canvas = Utility.HealthBarCanvas.Instance;
                for (int i = canvas.transform.childCount - 1; i >= 0; i--)
                {
                    Transform c = canvas.transform.GetChild(i);
                    if (c != null && (c.name.Contains("Wall_Segment") || c.name.Contains("Portcullis") || c.name.Contains("Plank_Defenses") || (!IsAssaultMode && c.name.Contains("Flank_Barricade"))))
                    {
                        Destroy(c.gameObject);
                    }
                }
            }

            // Đảm bảo sau khi dọn rào cọc, toàn bộ công trình làng (chòi canh, sàn đi bộ, cổng vòm) luôn hiển thị 100%
            EnsureScenicFortressWalkways();
            EnsureVillageWatchtowers();
            if (Utility.HealthBarCanvas.HasInstance)
            {
                Utility.HealthBarCanvas.Instance.ClearOrphaned();
            }
        }

        /// <summary>
        /// Khôi phục và làm mới toàn bộ hệ thống công trình, chòi canh (2500 HP), cầu gỗ (3500 HP).
        /// Riêng hàng rào gỗ phía trước làng:
        /// - Chế độ Thủ Thành: TUYỆT ĐỐI không tạo/bật (để người chơi tự xây hoặc để lối đi mở).
        /// - Chế độ Công Thành: Kích hoạt đầy đủ 100% với máu chuẩn (1200 HP) và thanh máu.
        /// </summary>
        public void RestoreAllVillageBarricades()
        {
            if (!IsAssaultMode)
            {
                RemoveAllVillageFrontBarricades();
                return;
            }

            bool isAssault = IsAssaultMode;
            var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            // BƯỚC 1: Kích hoạt container hợp lệ và tắt triệt để các nhóm rào cũ (Left_Wing_Wall, Right_Wing_Wall, Right_Flank_Wall, Gate_Portcullis_Barricade)
            foreach (Transform t in allTransforms)
            {
                if (t == null) continue;
                string n = t.gameObject.name;

                if (n == "Left_Wing_Wall" || n == "Right_Wing_Wall" || n == "Right_Flank_Wall" || n == "Gate_Portcullis_Barricade")
                {
                    DisableStrayTransformImmediately(t);
                    continue;
                }

                bool isContainer = n == "Village_Fortress_Wall" ||
                                   n == "Gate_Complex" || n == "Fortress_Root" || n == "Village Props";

                if (isContainer)
                {
                    t.gameObject.SetActive(true);
                    if (t.TryGetComponent(out Unit.Wall cw)) Destroy(cw);
                    if (t.TryGetComponent(out BoxCollider cbc)) Destroy(cbc);
                    if (t.TryGetComponent(out UnityEngine.AI.NavMeshObstacle cobs)) Destroy(cobs);
                    if (t.TryGetComponent(out Unit.Unit cu) && Utility.HealthBarCanvas.HasInstance)
                    {
                        Utility.HealthBarCanvas.Instance.Unregister(cu);
                    }
                }
            }

            // BƯỚC 1.5: KÍCH HOẠT VÀ BẢO TỒN TOÀN DIỆN HÀNG RÀO THEO MỐC CỦA NGƯỜI CHƠI (Village_Custom_Perimeter_Wall)
            // Triệt tiêu 100% việc tạo ra các hàng rào cũ xung đột hoặc đè lên hàng rào người chơi đã thiết kế
            if (isAssault)
            {
                // 1. Bảo đảm các nhóm tường cũ luôn tắt hoàn toàn (kể cả khi đã bị ẩn từ trước)
                foreach (Transform t in allTransforms)
                {
                    if (t == null) continue;
                    string n = t.gameObject.name;
                    if (n == "Left_Wing_Wall" || n == "Right_Wing_Wall" || n == "Right_Flank_Wall" || n == "Gate_Portcullis_Barricade")
                    {
                        DisableStrayTransformImmediately(t);
                    }
                }

                // 2. Tìm hoặc tạo nhóm hàng rào chính thức do người chơi thiết kế
                GameObject customWall = FindCustomPerimeterWall();
                if (customWall == null)
                {
                    customWall = PrehistoricWallPathGuide.BuildOfficialPerimeterWall();
                }
                else
                {
                    customWall.SetActive(true);
                    if (customWall.transform.childCount == 0)
                    {
                        PrehistoricWallPathGuide.BuildOfficialPerimeterWall(customWall.transform);
                    }
                    else
                    {
                        // Giữ nguyên 100% vị trí các đoạn rào người chơi đã dựng trong Scene View
                        // Kích hoạt lại toàn bộ renderers, colliders, NavMeshObstacle có carving, và gắn máu chuẩn
                        for (int i = 0; i < customWall.transform.childCount; i++)
                        {
                            Transform child = customWall.transform.GetChild(i);
                            if (child == null) continue;
                            child.gameObject.SetActive(true);

                            foreach (var r in child.GetComponentsInChildren<Renderer>(true)) if (r != null) r.enabled = true;

                            var col = child.GetComponent<BoxCollider>();
                            if (col == null) col = child.gameObject.AddComponent<BoxCollider>();
                            col.size = new Vector3(2.1f, 2.5f, 1.2f);
                            col.center = new Vector3(0f, 1.25f, 0f);
                            col.enabled = true;

                            var obs = child.GetComponent<UnityEngine.AI.NavMeshObstacle>();
                            if (obs == null) obs = child.gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                            obs.size = new Vector3(2.1f, 2.5f, 1.2f);
                            obs.center = new Vector3(0f, 1.25f, 0f);
                            obs.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
                            obs.carving = true;
                            obs.carveOnlyStationary = false;
                            obs.enabled = true;

                            if (!child.TryGetComponent(out Unit.Wall w)) w = child.gameObject.AddComponent<Unit.Wall>();
                            w.MaxHealth = 1200;
                            w.Health = 1200;
                            w.Root = child.gameObject;
                            w.EnsureHealthBarAttached();
                            child.tag = "Wall";

                            if (Utility.HealthBarCanvas.Instance != null)
                            {
                                var hb = Utility.HealthBarCanvas.Instance.CreateHealthBarForUnit(w);
                                if (hb != null)
                                {
                                    hb.gameObject.SetActive(true);
                                    hb.SetProgress(1.0f);
                                    hb.SetUnitName("🪵 Hàng Rào Gỗ", new Color(0.9f, 0.75f, 0.4f));
                                }
                            }
                        }
                    }
                }
            }

            // BƯỚC 2: Phục hồi và kích hoạt các công trình, tường, sàn cầu và vật thể phòng thủ
            bool hasCustomPerimeter = FindCustomPerimeterWall() != null;
            foreach (Transform t in allTransforms)
            {
                if (t == null) continue;
                string n = t.gameObject.name;

                // Bỏ qua tường do người chơi xây (Clone) - đã được xử lý riêng
                if (n.Contains("(Clone)")) continue;

                // Bỏ qua vật thể rác mồ côi nằm ở root (sẽ bị Cleanup hủy cuối frame) và các nhóm rào cũ đã bị thay thế
                if (n.StartsWith("Plank_Defenses_low_standardSurface1_0") && t.parent == null) continue;
                if ((hasCustomPerimeter || !isAssault) && IsObsoleteFortressGroupOrChild(t)) continue;

                // Bỏ qua Player, Camera, Light, Canvas, Dino, Base, Egg
                if (n.Contains("Camera") || n.Contains("Light") || n.Contains("Canvas") ||
                    n.Contains("Player") || n.Contains("Dino") || n.Contains("Base") || n.Contains("Egg"))
                {
                    continue;
                }

                // Bỏ qua container cha
                if (n == "Village_Fortress_Wall" || n == "Left_Wing_Wall" ||
                    n == "Right_Wing_Wall" || n == "Right_Flank_Wall" ||
                    n == "Gate_Complex" || n == "Fortress_Root" || n == "Village Props")
                {
                    continue;
                }

                // Nhận diện loại công trình
                bool isFloor = n.Contains("Smooth Floor") || n.Contains("Walkway_Deck") ||
                               n.Contains("Collider_Walkway_Deck") || n.Contains("FloorDeck");

                bool isBridge = n.StartsWith("Bridge_Tribal", StringComparison.OrdinalIgnoreCase) ||
                                n.StartsWith("Ramp_Tribal", StringComparison.OrdinalIgnoreCase);

                bool isTower = (n.Contains("Big Tower") || n.Contains("Bastion_Tower") || n.Contains("Tower_Tribal"))
                               && !n.Contains("HealthBar") && !n.Contains("(Clone)");
                bool isArch = (n.StartsWith("Arch Entry Wall", StringComparison.OrdinalIgnoreCase) || n.Contains("Overhead_Arch") || n.Contains("Arch_Entry"))
                              && !n.Contains("HealthBar") && !n.Contains("(Clone)");
                bool isHut = (n.Contains("Hut_Tribal") || n.Contains("Tribal_Tent") || n.Contains("Hut") || n.Contains("Tent") || n.Contains("Totem_Dinosaur") || n.Contains("Well"))
                             && !n.Contains("HealthBar") && !n.Contains("(Clone)") && !n.Contains("Shaman");

                // Kiểm tra trực tiếp tên hoặc đối tượng nằm trong nhóm tường thành / rào chắn
                bool isChildOfFortress = false;
                if (t.parent != null)
                {
                    string pn = t.parent.name;
                    if (pn == "Left_Wing_Wall" || pn == "Right_Wing_Wall" || pn == "Right_Flank_Wall" || pn == "Gate_Complex" || pn == "Village_Fortress_Wall")
                    {
                        isChildOfFortress = true;
                    }
                }

                bool isFence = (isChildOfFortress && !isTower && !isArch && !isBridge && !isFloor && !n.Contains("Torch")) ||
                               n.Contains("Wall_Segment") || n.Contains("Plank_Defenses") ||
                               n.Contains("wooden_barricade") || n.Contains("wooden__barricade") ||
                               n.Contains("Barricade") || n.Contains("Palisade") ||
                               n.Contains("Gate_Portcullis_Barricade") ||
                               n.Contains("Flank_Barricade") || n.Contains("Village_Left_Gap_Wall");

                // Nếu là sàn ngầm qua sông (Smooth Floor)
                if (isFloor)
                {
                    t.gameObject.SetActive(true);
                    Unit.SmoothFloorMeshBackup.RestoreIfPresent(t.gameObject);
                    Transform[] floorChildren = t.GetComponentsInChildren<Transform>(true);
                    foreach (var c in floorChildren) if (c != null) c.gameObject.SetActive(true);
                    Renderer[] rends = t.GetComponentsInChildren<Renderer>(true);
                    foreach (var r in rends) if (r != null) r.enabled = true;
                    Collider[] cols = t.GetComponentsInChildren<Collider>(true);
                    foreach (var c in cols) if (c != null) c.enabled = true;
                    if (t.TryGetComponent(out UnityEngine.AI.NavMeshObstacle obs))
                    {
                        obs.carving = false;
                    }
                    continue;
                }

                // Nếu là hàng rào gỗ mặc định ở chế độ Thủ Thành (Tower Defense) -> VÔ HIỆU HÓA HOÀN TOÀN!
                if (isFence && !isAssault)
                {
                    if (t.TryGetComponent(out Unit.Wall fw))
                    {
                        if (Utility.HealthBarCanvas.HasInstance) Utility.HealthBarCanvas.Instance.Unregister(fw);
                        Destroy(fw);
                    }
                    if (t.TryGetComponent(out Unit.Unit fu) && Utility.HealthBarCanvas.HasInstance)
                    {
                        Utility.HealthBarCanvas.Instance.Unregister(fu);
                    }
                    var fObs = t.GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>(true);
                    foreach (var obs in fObs)
                    {
                        if (obs != null) { obs.enabled = false; obs.carving = false; Destroy(obs); }
                    }
                    var fCols = t.GetComponentsInChildren<Collider>(true);
                    foreach (var c in fCols) if (c != null) c.enabled = false;
                    var fRends = t.GetComponentsInChildren<Renderer>(true);
                    foreach (var r in fRends) if (r != null) r.enabled = false;
                    for (int c = t.childCount - 1; c >= 0; c--)
                    {
                        Transform child = t.GetChild(c);
                        if (child != null && child.name.Contains("HealthBar")) Destroy(child.gameObject);
                    }
                    t.gameObject.SetActive(false);
                    continue;
                }

                if (!isFence && !isTower && !isArch && !isHut && !isBridge) continue;

                // Nếu là node con trực thuộc bên trong một Wall khác, kích hoạt nhưng không tạo Wall riêng
                Unit.Wall parentWall = t.parent != null ? t.parent.GetComponentInParent<Unit.Wall>(true) : null;
                if (parentWall != null && parentWall.gameObject != t.gameObject)
                {
                    // Hủy triệt để Wall và HealthBar trên node con để chỉ giữ Wall duy nhất ở Root!
                    if (t.TryGetComponent(out Unit.Wall childWall)) Destroy(childWall);
                    if (t.TryGetComponent(out Unit.Unit childUnit) && Utility.HealthBarCanvas.HasInstance) Utility.HealthBarCanvas.Instance.Unregister(childUnit);

                    t.gameObject.SetActive(true);
                    Renderer[] childRends = t.GetComponentsInChildren<Renderer>(true);
                    foreach (var r in childRends) if (r != null) r.enabled = true;
                    Collider[] childCols = t.GetComponentsInChildren<Collider>(true);
                    foreach (var c in childCols) if (c != null) c.enabled = true;
                    continue;
                }

                // Kích hoạt GameObject và toàn bộ hierarchy con cháu
                t.gameObject.SetActive(true);
                Transform[] allChildren = t.GetComponentsInChildren<Transform>(true);
                foreach (var child in allChildren)
                {
                    if (child != null) child.gameObject.SetActive(true);
                }

                // Kích hoạt lại toàn bộ Renderers
                Renderer[] allRends = t.GetComponentsInChildren<Renderer>(true);
                foreach (var r in allRends)
                {
                    if (r != null) r.enabled = true;
                }

                // Kích hoạt lại toàn bộ Colliders
                Collider[] allCols = t.GetComponentsInChildren<Collider>(true);
                foreach (var c in allCols)
                {
                    if (c != null) c.enabled = true;
                }

                // Xác định kích thước BoxCollider & HP chuẩn theo loại (Đã tăng máu Chòi lên 2500, Cầu gỗ lên 3500)
                int targetHp = 1200;
                Vector3 bcSize = new Vector3(3.2f, 2.0f, 1.4f);
                Vector3 bcCenter = new Vector3(0f, 1.0f, 0f);

                if (isBridge)
                {
                    targetHp = 3500; // Tăng máu Cầu Gỗ lên 3500 HP
                    bcSize = new Vector3(6.0f, 1.5f, 4.0f);
                    bcCenter = new Vector3(0f, 0.75f, 0f);
                }
                else if (isTower)
                {
                    targetHp = 2500; // Tăng máu Chòi Canh lên 2500 HP
                    bcSize = new Vector3(8.5f, 9.0f, 8.5f);
                    bcCenter = new Vector3(0f, 4.5f, 0f);
                }
                else if (isArch)
                {
                    targetHp = 1500;
                    bcSize = new Vector3(9.0f, 6.0f, 2.5f);
                    bcCenter = new Vector3(0f, 3.0f, 0f);
                }
                else if (isHut)
                {
                    targetHp = 1200;
                    bcSize = new Vector3(6.0f, 5.0f, 6.0f);
                    bcCenter = new Vector3(0f, 2.5f, 0f);
                }
                else // isFence (chỉ ở chế độ Công Thành)
                {
                    targetHp = 1200;
                    bcSize = new Vector3(3.2f, 2.0f, 1.4f);
                    bcCenter = new Vector3(0f, 1.0f, 0f);
                }

                if (!t.TryGetComponent(out BoxCollider bc))
                {
                    bc = t.gameObject.AddComponent<BoxCollider>();
                }
                bc.size = bcSize;
                bc.center = bcCenter;
                bc.enabled = true;

                // Cấu hình NavMeshObstacle:
                // Đối với cầu sông (Bridge/Ramp), TUYỆT ĐỐI không bật carving để khủng long và quân phòng thủ băng qua thông suốt!
                if (!isBridge)
                {
                    if (!t.TryGetComponent(out UnityEngine.AI.NavMeshObstacle nmo))
                    {
                        nmo = t.gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                    }
                    nmo.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
                    nmo.size = bcSize;
                    nmo.center = bcCenter;
                    nmo.enabled = true;
                    nmo.carving = isFence; // Chỉ carve cho rào cọc, chòi không carve để tránh thủng NavMesh
                    nmo.carveOnlyStationary = false;
                }
                else
                {
                    if (t.TryGetComponent(out UnityEngine.AI.NavMeshObstacle bObs))
                    {
                        bObs.enabled = false;
                        bObs.carving = false;
                        Destroy(bObs);
                    }
                }

                // Cấu hình Component Wall và phục hồi 100% máu
                if (!t.TryGetComponent(out Unit.Wall w))
                {
                    w = t.gameObject.AddComponent<Unit.Wall>();
                }
                w.Root = t.gameObject;
                // Dọn sạch mọi component Wall trùng lặp nằm ở các node con cháu (tránh lỗi cắn chết Wall con xong hiện Wall cha đầy máu!)
                foreach (var childWall in t.GetComponentsInChildren<Unit.Wall>(true))
                {
                    if (childWall != null && childWall != w)
                    {
                        if (Utility.HealthBarCanvas.HasInstance) Utility.HealthBarCanvas.Instance.Unregister(childWall);
                        Destroy(childWall);
                    }
                }
                w.MaxHealth = targetHp;
                w.Health = targetHp;
                w.FullRestore();

                // Gắn thanh máu chuẩn hiển thị trên đầu công trình
                w.EnsureHealthBarAttached();
                if (Utility.HealthBarCanvas.Instance != null)
                {
                    var hb = Utility.HealthBarCanvas.Instance.CreateHealthBarForUnit(w);
                    if (hb != null)
                    {
                        hb.gameObject.SetActive(true);
                        hb.SetProgress(1.0f);
                    }
                }
            }
        }

        private static float GetMapDefenseHpMultiplier()
        {
            var map = Environment.PrehistoricMapManager.CurrentMap;
            if (map == Environment.PrehistoricMapType.VolcanicGorge) return 1.35f;
            if (map == Environment.PrehistoricMapType.GlacialTundra) return 1.50f;
            return 1.0f;
        }

        public void ConfigureAllVillageFortifications(int level = 1)
        {
            bool isAssault = IsAssaultMode;
            float hpMult = (1.0f + Mathf.Max(0, level - 1) * 0.15f) * GetMapDefenseHpMultiplier();

            var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            bool hasCustomPerimeter = FindCustomPerimeterWall() != null;

            // BƯỚC 1: Dọn dẹp triệt để mọi Wall, Collider, NavMeshObstacle trên các CONTAINER CHA RỖNG
            // và đảm bảo các nhóm hàng rào cũ (Left_Wing_Wall, Right_Wing_Wall, Right_Flank_Wall) luôn bị vô hiệu hóa khi đã có hàng rào chính thức
            foreach (Transform t in allTransforms)
            {
                if (t == null) continue;
                string n = t.gameObject.name;

                if (n == "Left_Wing_Wall" || n == "Right_Wing_Wall" ||
                    n == "Right_Flank_Wall" || n == "Gate_Portcullis_Barricade")
                {
                    if (hasCustomPerimeter || !isAssault)
                    {
                        DisableStrayTransformImmediately(t);
                    }
                    continue;
                }

                bool isContainerGroup = n == "Village_Fortress_Wall" ||
                                        n == "Gate_Complex" ||
                                        n == "Fortress_Root" ||
                                        n == "Village_Custom_Perimeter_Wall" ||
                                        n == "Village Props";

                if (isContainerGroup)
                {
                    t.gameObject.SetActive(true);
                    if (t.TryGetComponent(out Unit.Wall cw)) Destroy(cw);
                    if (t.TryGetComponent(out BoxCollider cbc)) Destroy(cbc);
                    if (t.TryGetComponent(out UnityEngine.AI.NavMeshObstacle cobs)) Destroy(cobs);
                    if (t.TryGetComponent(out Unit.Unit cu) && Utility.HealthBarCanvas.HasInstance)
                    {
                        Utility.HealthBarCanvas.Instance.Unregister(cu);
                    }
                }
            }

            // BƯỚC 2: Cấu hình và kích hoạt các công trình vật lý thực sự
            foreach (Transform t in allTransforms)
            {
                if (t == null) continue;
                string n = t.gameObject.name;

                // 1. Không can thiệp vào tường do người chơi đặt (Clone)
                if (n.Contains("(Clone)")) continue;

                // Bỏ qua vật thể rác mồ côi ở root và các nhóm hàng rào cũ đã bị thay thế
                if (n.StartsWith("Plank_Defenses_low_standardSurface1_0") && t.parent == null) continue;
                if ((hasCustomPerimeter || !isAssault) && IsObsoleteFortressGroupOrChild(t)) continue;

                // 2. Không can thiệp vào sàn ngầm
                if (n.Contains("Smooth Floor") || n.Contains("Walkway_Deck"))
                {
                    continue;
                }

                // 3. Không can thiệp vào Player, Camera, Light, Canvas, Projectile, Căn cứ chính
                if (n.Contains("Camera") || n.Contains("Light") || n.Contains("Canvas") ||
                    n.Contains("Player") || n.Contains("Dino") || n.Contains("Base") || n.Contains("Egg"))
                {
                    continue;
                }

                // 4. Bỏ qua các container cha
                if (n == "Village_Fortress_Wall" || n == "Left_Wing_Wall" || n == "Right_Wing_Wall" || 
                    n == "Right_Flank_Wall" || n == "Gate_Complex" || n == "Fortress_Root" || n == "Village_Custom_Perimeter_Wall" || n == "Village Props")
                {
                    continue;
                }

                bool isBridge = n.StartsWith("Bridge_Tribal", StringComparison.OrdinalIgnoreCase) ||
                                n.StartsWith("Ramp_Tribal", StringComparison.OrdinalIgnoreCase);

                bool isTower = (n.Contains("Big Tower") || n.Contains("Bastion_Tower") || n.Contains("Tower_Tribal"))
                               && !n.Contains("HealthBar") && !n.Contains("(Clone)");
                bool isArch = (n.StartsWith("Arch Entry Wall", StringComparison.OrdinalIgnoreCase) || n.Contains("Overhead_Arch") || n.Contains("Arch_Entry"))
                              && !n.Contains("HealthBar") && !n.Contains("(Clone)");
                bool isHut = (n.Contains("Hut_Tribal") || n.Contains("Tribal_Tent") || n.Contains("Hut") || n.Contains("Tent") || n.Contains("Totem_Dinosaur") || n.Contains("Well"))
                             && !n.Contains("HealthBar") && !n.Contains("(Clone)") && !n.Contains("Shaman");
                bool isFence = n.Contains("Plank_Defenses") ||
                               n.Contains("Wall_Segment") || n.Contains("Flank_Barricade") ||
                               n.Contains("Perimeter_Barricade") || n.Contains("Custom_Perimeter") ||
                               n.Contains("wooden_barricade") || n.Contains("wooden__barricade") ||
                               n.Contains("Barricade") || n.Contains("Palisade") ||
                               n.Contains("Gate_Portcullis_Barricade") ||
                               n.Contains("Left_Wall_Segment") || n.Contains("Right_Wall_Segment") ||
                               n.Contains("Village_Left_Gap_Wall");

                // Nếu ở chế độ Thủ Thành: TUYỆT ĐỐI không bật hàng rào gỗ mặc định!
                if (isFence && !isAssault)
                {
                    if (t.TryGetComponent(out Unit.Unit fu) && Utility.HealthBarCanvas.HasInstance)
                    {
                        Utility.HealthBarCanvas.Instance.Unregister(fu);
                    }
                    t.gameObject.SetActive(false);
                    continue;
                }

                if (!isTower && !isArch && !isHut && !isFence && !isBridge) continue;

                // Nếu object đã có sẵn Unit khác (ví dụ ArcherTower / Watchtower), TUYỆT ĐỐI không gắn chồng thêm Wall
                // vì 2 component IDamageable trên cùng 1 object khiến khủng long đánh vào 1 cái mà công trình không vỡ!
                if (t.TryGetComponent(out Unit.Unit existingNonWallUnit) && !(existingNonWallUnit is Unit.Wall))
                {
                    continue;
                }

                // Nếu là node con bên trong một Wall khác, hủy triệt để Wall trùng lặp trên node con và không gắn mới
                Unit.Wall parentWall = t.parent != null ? t.parent.GetComponentInParent<Unit.Wall>(true) : null;
                if (parentWall != null && parentWall.gameObject != t.gameObject)
                {
                    if (t.TryGetComponent(out Unit.Wall strayChildWall))
                    {
                        if (Utility.HealthBarCanvas.HasInstance) Utility.HealthBarCanvas.Instance.Unregister(strayChildWall);
                        Destroy(strayChildWall);
                    }
                    continue;
                }

                // Kích hoạt GameObject và phục hồi toàn bộ Renderers
                t.gameObject.SetActive(true);
                Renderer[] rends = t.GetComponentsInChildren<Renderer>(true);
                foreach (var r in rends) if (r != null) r.enabled = true;

                // Cấu hình Collider & HP tùy theo loại công trình (Tăng máu Chòi: 2500, Cầu: 3500)
                int targetHp = 1200;
                Vector3 colSize = Vector3.zero;
                Vector3 colCenter = Vector3.zero;

                if (isBridge)
                {
                    targetHp = Mathf.RoundToInt(3500 * hpMult);
                    colSize = new Vector3(6.0f, 1.5f, 4.0f);
                    colCenter = new Vector3(0f, 0.75f, 0f);
                }
                else if (isTower)
                {
                    targetHp = Mathf.RoundToInt(2500 * hpMult);
                    colSize = new Vector3(5.5f, 7.0f, 5.5f);
                    colCenter = new Vector3(0f, 3.5f, 0f);
                }
                else if (isArch)
                {
                    targetHp = Mathf.RoundToInt(1500 * hpMult);
                    colSize = new Vector3(7.0f, 5.5f, 2.2f);
                    colCenter = new Vector3(0f, 2.75f, 0f);
                }
                else if (isHut)
                {
                    targetHp = Mathf.RoundToInt(1200 * hpMult);
                    colSize = new Vector3(4.5f, 4.5f, 4.5f);
                    colCenter = new Vector3(0f, 2.25f, 0f);
                }
                else if (isFence)
                {
                    targetHp = Mathf.RoundToInt(1200 * hpMult);
                    colSize = new Vector3(2.1f, 2.0f, 1.2f);
                    colCenter = new Vector3(0f, 1.0f, 0f);
                }

                // Cấu hình BoxCollider
                BoxCollider bc = t.GetComponent<BoxCollider>();
                if (bc == null)
                {
                    bc = t.gameObject.AddComponent<BoxCollider>();
                }
                if (colSize != Vector3.zero)
                {
                    bc.size = colSize;
                    bc.center = colCenter;
                }
                bc.enabled = true;

                // Phục hồi và kích hoạt toàn bộ Collider con
                Collider[] allCols = t.GetComponentsInChildren<Collider>(true);
                foreach (var c in allCols) if (c != null) c.enabled = true;

                // Cấu hình NavMeshObstacle: CHỈ bật carving cho hàng rào (isFence).
                // KHÔNG carve cho Chòi (isTower) và Lều (isHut) để tránh khoét lỗ NavMesh cắt đứt cầu/hành lang làm khủng long đứng yên một chỗ!
                if (!isBridge)
                {
                    UnityEngine.AI.NavMeshObstacle obs = t.GetComponent<UnityEngine.AI.NavMeshObstacle>();
                    if (obs == null) obs = t.gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                    obs.enabled = true;
                    obs.carving = isFence;
                    obs.carveOnlyStationary = false;
                    if (bc != null)
                    {
                        obs.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
                        obs.size = bc.size;
                        obs.center = bc.center;
                    }
                }
                else
                {
                    if (t.TryGetComponent(out UnityEngine.AI.NavMeshObstacle bObs))
                    {
                        bObs.enabled = false;
                        bObs.carving = false;
                        Destroy(bObs);
                    }
                }

                // Cấu hình Component Wall và Máu
                if (!t.TryGetComponent(out Unit.Wall w))
                {
                    w = t.gameObject.AddComponent<Unit.Wall>();
                }
                w.Root = t.gameObject;
                // Dọn sạch mọi component Wall trùng lặp nằm ở các node con cháu (VD: Tower_Tribal_Tier1 trong Big Tower, Bridge_Tribal_Tier1 trong Arch Entry Wall)
                // tránh tình trạng Android duyệt node con trước node cha tạo 2 thanh máu chồng nhau -> cắn hết máu lại hiện cây máu mới đầy 100%!
                foreach (var childWall in t.GetComponentsInChildren<Unit.Wall>(true))
                {
                    if (childWall != null && childWall != w)
                    {
                        if (Utility.HealthBarCanvas.HasInstance) Utility.HealthBarCanvas.Instance.Unregister(childWall);
                        Destroy(childWall);
                    }
                }
                w.MaxHealth = targetHp;
                w.Health = targetHp;
                w.FullRestore();

                // Tạo và gắn Thanh máu hiển thị trên màn hình
                w.EnsureHealthBarAttached();
                if (Utility.HealthBarCanvas.Instance != null)
                {
                    var hb = Utility.HealthBarCanvas.Instance.CreateHealthBarForUnit(w);
                    if (hb != null)
                    {
                        hb.gameObject.SetActive(true);
                        hb.SetProgress(1.0f);
                    }
                }
            }

            EnsureVillageBridgesDestructible();
            if (isAssault && !hasCustomPerimeter)
            {
                EnsureRightFlankBarricades();
            }
        }

        public void EnsureScenicBridgeWatchtowers()
        {
            EnsureScenicFortressWalkways();
            EnsureVillageBridgesDestructible();
        }

        /// <summary>
        /// Xây dựng và đảm bảo hàng rào gỗ kiên cố khép kín 100% bên sườn phải làng (Right Flank) trong chế độ Công Thành.
        /// Sử dụng trực tiếp Prefab_Barricade đồng bộ hoàn toàn với hàng rào mặt tiền (gỗ tự nhiên, khiên bảo vệ, cọc vót nhọn),
        /// khép kín từ đoạn tường mặt trước (X = +16.2f) cắm sâu vào vách núi đá phía Đông (X = +24.0f) và uốn quanh mép sân làng,
        /// triệt tiêu 100% kẽ hở khiến khủng long có thể luồn lách qua mà không cần phá tường.
        /// </summary>
        public void EnsureRightFlankBarricades()
        {
            // Nếu đã có hàng rào vòng ngoài chính thức do người chơi thiết kế (Village_Custom_Perimeter_Wall),
            // bỏ qua hoàn toàn hàm này và ẩn Right_Flank_Wall cũ để không bao giờ sinh ra các cọc rào xung đột hay đè lên hàng rào mới!
            GameObject customWall = FindCustomPerimeterWall();
            if (customWall != null && customWall.transform.childCount > 0)
            {
                foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (t != null && t.gameObject.name == "Right_Flank_Wall")
                    {
                        DisableStrayTransformImmediately(t);
                    }
                }
                return;
            }

            GameObject flankParent = GameObject.Find("Right_Flank_Wall");
            if (flankParent == null)
            {
                flankParent = new GameObject("Right_Flank_Wall");
                flankParent.transform.position = Vector3.zero;
            }

            // Nếu không phải chế độ Công Thành (ví dụ Thủ Thành): Vô hiệu hóa hàng rào sườn phải để sân chơi thông thoáng
            if (!IsAssaultMode)
            {
                flankParent.SetActive(false);
                return;
            }

            flankParent.SetActive(true);

            // Nạp Prefab_Barricade chính thức từ Resources
            GameObject barricadePrefab = Resources.Load<GameObject>("Prefabs/Prehistoric/Prefab_Barricade");
#if UNITY_EDITOR
            if (barricadePrefab == null)
            {
                barricadePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Prehistoric/Prefab_Barricade.prefab");
            }
#endif

            // Nếu không tìm thấy trong Resources/Assets, mượn template segment từ Right_Wing_Wall
            if (barricadePrefab == null)
            {
                GameObject rightWing = GameObject.Find("Right_Wing_Wall");
                if (rightWing != null && rightWing.transform.childCount > 0)
                {
                    barricadePrefab = rightWing.transform.GetChild(0).gameObject;
                }
            }

            // Tọa độ các cọc rào bảo vệ khép kín sườn phải làng (nối từ X = 18.8 vào vách núi và bo dọc theo gờ đá):
            Vector3[] flankPositions = new Vector3[]
            {
                // Tuyến 1: Nối dài từ mặt trước (X = 16.2f) đâm thẳng và cắm sâu vào vách núi đá (Z = -2.5f)
                new Vector3(18.8f, 0f, -2.5f),
                new Vector3(21.4f, 0f, -2.5f),
                new Vector3(24.0f, 0f, -2.5f),
                new Vector3(26.6f, 0f, -2.5f),

                // Tuyến 2: Uốn quanh gờ đá sườn phải để bịt kín lối đi vòng qua chòi canh vào làng
                new Vector3(18.2f, 0f, -5.0f),
                new Vector3(20.8f, 0f, -5.0f),
                new Vector3(23.4f, 0f, -5.0f),
                new Vector3(26.0f, 0f, -5.0f),

                // Tuyến 3: Khóa chặt lối bọc hậu phía sau chòi canh phải
                new Vector3(19.5f, 0f, -7.5f),
                new Vector3(22.1f, 0f, -7.5f),
                new Vector3(24.5f, 0f, -7.5f),
                new Vector3(21.0f, 0f, -10.0f),
                new Vector3(23.5f, 0f, -10.0f)
            };

            for (int i = 0; i < flankPositions.Length; i++)
            {
                string segName = $"Flank_Barricade_{i}";
                Transform existing = flankParent.transform.Find(segName);
                if (existing == null)
                {
                    existing = flankParent.transform.Find($"Flank_Blocker_{i}");
                }

                GameObject seg;
                if (existing != null)
                {
                    seg = existing.gameObject;
                    seg.name = segName;
                }
                else if (barricadePrefab != null)
                {
                    seg = Instantiate(barricadePrefab, flankParent.transform);
                    seg.name = segName;
                }
                else
                {
                    seg = new GameObject(segName);
                    seg.transform.SetParent(flankParent.transform, false);
                }

                Vector3 pos = flankPositions[i];
                if (UnityEngine.AI.NavMesh.SamplePosition(pos, out UnityEngine.AI.NavMeshHit hit, 3.0f, UnityEngine.AI.NavMesh.AllAreas))
                {
                    pos.y = hit.position.y;
                }
                seg.transform.position = pos;
                seg.transform.rotation = Quaternion.identity;
                seg.transform.localScale = new Vector3(1.25f, 1.25f, 1.2f);
                seg.SetActive(true);

                // Đảm bảo hiển thị đầy đủ MeshRenderer
                var rends = seg.GetComponentsInChildren<Renderer>(true);
                foreach (var r in rends)
                {
                    if (r != null) r.enabled = true;
                }

                // Cấu hình BoxCollider vật lý
                var col = seg.GetComponent<BoxCollider>();
                if (col == null) col = seg.AddComponent<BoxCollider>();
                col.size = new Vector3(2.1f, 2.5f, 1.2f);
                col.center = new Vector3(0f, 1.25f, 0f);
                col.enabled = true;

                // Cấu hình NavMeshObstacle có carving để khủng long nhận biết là tường rắn
                var obs = seg.GetComponent<UnityEngine.AI.NavMeshObstacle>();
                if (obs == null) obs = seg.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                obs.size = new Vector3(2.1f, 2.5f, 1.2f);
                obs.center = new Vector3(0f, 1.25f, 0f);
                obs.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
                obs.carving = true;
                obs.carveOnlyStationary = false;
                obs.enabled = true;

                // Cấu hình Wall và Máu chuẩn (1200 HP)
                var wall = seg.GetComponent<Unit.Wall>();
                if (wall == null) wall = seg.AddComponent<Unit.Wall>();
                wall.MaxHealth = 1200;
                wall.Health = 1200;
                wall.EnsureHealthBarAttached();
                seg.tag = "Wall";

                if (Utility.HealthBarCanvas.Instance != null)
                {
                    var hb = Utility.HealthBarCanvas.Instance.CreateHealthBarForUnit(wall);
                    if (hb != null)
                    {
                        hb.gameObject.SetActive(true);
                        hb.SetProgress(1.0f);
                    }
                }
            }
        }

        /// <summary>
        /// Đảm bảo tất cả các cầu gỗ, dốc gỗ, cổng vòm và hành lang kết nối làng
        /// (Bridge_Tribal, Ramp_Tribal, Arch Entry Wall, Overhead_Arch, Big Tower with Platform)
        /// TUYỆT ĐỐI THÔNG THOÁNG, không bị gắn NavMeshObstacle cản đường, không bị BoxCollider tàng hình bịt kín,
        /// đồng thời gán Wall máu cao (3500 HP) và gắn thanh máu rõ ràng cho cầu gỗ.
        /// </summary>
        public void EnsureVillageBridgesDestructible()
        {
            // Phục hồi lại Smooth Floor và các sàn gỗ kết nối
            var allFloors = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var fl in allFloors)
            {
                if (fl == null) continue;
                string fn = fl.gameObject.name;
                if (fn.Contains("Smooth Floor") || fn.Contains("Walkway_Deck") || fn.Contains("Collider_Walkway_Deck"))
                {
                    fl.gameObject.SetActive(true);
                    Unit.SmoothFloorMeshBackup.RestoreIfPresent(fl.gameObject);
                    foreach (var r in fl.GetComponentsInChildren<Renderer>(true)) if (r != null) r.enabled = true;
                    foreach (var c in fl.GetComponentsInChildren<Collider>(true)) if (c != null) c.enabled = true;
                    // Đảm bảo sàn không bao giờ có NavMeshObstacle
                    foreach (var obs in fl.GetComponentsInChildren<NavMeshObstacle>(true))
                    {
                        obs.enabled = false;
                        Destroy(obs);
                    }
                }
            }

            var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var t in allTransforms)
            {
                if (t == null) continue;
                string n = t.gameObject.name;

                // Chỉ xử lý các cầu gỗ / dốc gỗ (Bridge_Tribal, Ramp_Tribal) như vật cản phòng thủ có thể phá hủy
                bool isRiverBridge = n.StartsWith("Bridge_Tribal", StringComparison.OrdinalIgnoreCase) ||
                                     n.StartsWith("Ramp_Tribal", StringComparison.OrdinalIgnoreCase);

                if (!isRiverBridge) continue;

                // Nếu cầu gỗ (VD: Bridge_Tribal_Tier1) là node con nằm bên trong một công trình đã có Wall (như Arch Entry Wall),
                // TUYỆT ĐỐI không gắn thêm Wall thứ 2 lên node con — vì 2 Wall lồng nhau sẽ tạo 2 thanh máu chồng lên nhau,
                // khiến khủng long cắn hết máu Wall con thì Wall cha vẫn còn nguyên 100% máu như bị "tự hồi máu"!
                Unit.Wall parentBridgeWall = t.parent != null ? t.parent.GetComponentInParent<Unit.Wall>(true) : null;
                if (parentBridgeWall != null && parentBridgeWall.gameObject != t.gameObject)
                {
                    if (t.TryGetComponent(out Unit.Wall strayChildBridgeWall))
                    {
                        if (Utility.HealthBarCanvas.HasInstance) Utility.HealthBarCanvas.Instance.Unregister(strayChildBridgeWall);
                        Destroy(strayChildBridgeWall);
                    }
                    if (t.TryGetComponent(out NavMeshObstacle strayChildBridgeObs))
                    {
                        strayChildBridgeObs.enabled = false;
                        strayChildBridgeObs.carving = false;
                        Destroy(strayChildBridgeObs);
                    }
                    continue;
                }

                t.gameObject.SetActive(true);
                Renderer[] rends = t.GetComponentsInChildren<Renderer>(true);
                foreach (var r in rends) if (r != null) r.enabled = true;
                Collider[] cols = t.GetComponentsInChildren<Collider>(true);
                foreach (var c in cols) if (c != null) c.enabled = true;

                // Tính vùng bao thực tế của cầu trong không gian local để khắc NavMeshObstacle chuẩn xác (kể cả khi pivot lệch Y = -3.35)
                Bounds localBounds = new Bounds(Vector3.zero, new Vector3(4.5f, 3.0f, 3.0f));
                bool hasLocalBounds = false;
                Matrix4x4 worldToLocal = t.worldToLocalMatrix;
                foreach (var r in rends)
                {
                    if (r == null) continue;
                    Bounds wb = r.bounds;
                    if (wb.size.sqrMagnitude < 0.001f) continue;
                    Vector3 lc = worldToLocal.MultiplyPoint3x4(wb.center);
                    Vector3 we = wb.extents;
                    Vector3 le = new Vector3(
                        Mathf.Abs(worldToLocal.m00) * we.x + Mathf.Abs(worldToLocal.m01) * we.y + Mathf.Abs(worldToLocal.m02) * we.z,
                        Mathf.Abs(worldToLocal.m10) * we.x + Mathf.Abs(worldToLocal.m11) * we.y + Mathf.Abs(worldToLocal.m12) * we.z,
                        Mathf.Abs(worldToLocal.m20) * we.x + Mathf.Abs(worldToLocal.m21) * we.y + Mathf.Abs(worldToLocal.m22) * we.z);
                    Bounds lb = new Bounds(lc, le * 2f);
                    if (!hasLocalBounds) { localBounds = lb; hasLocalBounds = true; }
                    else localBounds.Encapsulate(lb);
                }

                // Gắn BoxCollider dự phòng nếu cầu chưa có collider bật để khủng long đo khoảng cách tiếp cận chính xác
                bool hasEnabledCollider = false;
                foreach (var c in cols) { if (c != null && c.enabled && !c.isTrigger) { hasEnabledCollider = true; break; } }
                if (!hasEnabledCollider)
                {
                    if (!t.TryGetComponent(out BoxCollider bc)) bc = t.gameObject.AddComponent<BoxCollider>();
                    bc.center = localBounds.center;
                    bc.size = new Vector3(Mathf.Max(1.5f, localBounds.size.x), Mathf.Max(2.2f, localBounds.size.y), Mathf.Max(1.5f, localBounds.size.z));
                    bc.enabled = true;
                }

                // Xóa các NavMeshObstacle cũ ở node con (nếu có) và gắn 1 NavMeshObstacle carving chuẩn ở root cầu gỗ
                NavMeshObstacle[] allObs = t.GetComponentsInChildren<NavMeshObstacle>(true);
                NavMeshObstacle bridgeObs = t.GetComponent<NavMeshObstacle>();
                foreach (var obs in allObs)
                {
                    if (obs != null && obs != bridgeObs)
                    {
                        obs.enabled = false;
                        obs.carving = false;
                        Destroy(obs);
                    }
                }
                if (bridgeObs == null) bridgeObs = t.gameObject.AddComponent<NavMeshObstacle>();
                bridgeObs.shape = NavMeshObstacleShape.Box;
                // Mở rộng nhẹ theo chiều dọc xuống mặt đất để chắc chắn đục lỗ được trên NavMesh phẳng bên dưới
                bridgeObs.center = new Vector3(localBounds.center.x, localBounds.center.y - 0.35f, localBounds.center.z);
                bridgeObs.size = new Vector3(
                    Mathf.Max(1.5f, localBounds.size.x * 0.94f),
                    Mathf.Max(3.2f, localBounds.size.y + 1.5f),
                    Mathf.Max(1.5f, localBounds.size.z * 0.94f));
                bridgeObs.carving = true;
                bridgeObs.carveOnlyStationary = false;
                bridgeObs.enabled = true;

                // Cấu hình Wall và Máu cao cho cầu gỗ (3500 HP)
                int bridgeHp = 3500;
                if (PrehistoricGameModeManager.Instance != null && PrehistoricGameModeManager.Instance.CurrentMode == PrehistoricGameMode.DinoAssault)
                {
                    float hpMult = (1.0f + Mathf.Max(0, PrehistoricGameModeManager.Instance.AssaultLevel - 1) * 0.15f) * GetMapDefenseHpMultiplier();
                    bridgeHp = Mathf.RoundToInt(3500 * hpMult);
                }
                if (!t.TryGetComponent(out Unit.Wall w))
                {
                    w = t.gameObject.AddComponent<Unit.Wall>();
                }
                w.Root = t.gameObject;
                foreach (var childWall in t.GetComponentsInChildren<Unit.Wall>(true))
                {
                    if (childWall != null && childWall != w)
                    {
                        if (Utility.HealthBarCanvas.HasInstance) Utility.HealthBarCanvas.Instance.Unregister(childWall);
                        Destroy(childWall);
                    }
                }
                w.MaxHealth = bridgeHp;
                w.Health = bridgeHp;
                w.FullRestore();
                w.EnsureHealthBarAttached();
                if (HealthBarCanvas.Instance != null)
                {
                    var hb = HealthBarCanvas.Instance.CreateHealthBarForUnit(w);
                    if (hb != null)
                    {
                        hb.gameObject.SetActive(true);
                        hb.SetProgress(1.0f);
                    }
                }
            }

            if (NavMeshManager.Instance != null)
            {
                NavMeshManager.Instance.NavMeshUpdatedByObstacles();
            }
            if (AI.ThreatAwarePathfinding.HasInstance)
            {
                AI.ThreatAwarePathfinding.Instance.RecalculateThreatField();
            }
        }


        private void EnsureAudioManagerAndSettingsMenu()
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
            if (UI.PrehistoricMainMenu.Instance == null && FindFirstObjectByType<UI.PrehistoricMainMenu>(FindObjectsInactive.Include) == null)
            {
                GameObject menuGO = new GameObject("PrehistoricMainMenu");
                menuGO.AddComponent<UI.PrehistoricMainMenu>();
            }
            if (AR.ARTabletopController.Instance == null && FindFirstObjectByType<AR.ARTabletopController>(FindObjectsInactive.Include) == null)
            {
                GameObject arGO = new GameObject("ARTabletopController");
                arGO.AddComponent<AR.ARTabletopController>();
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
            LocateBaseTarget();
            EnsureSpawnPoints();
            LoadDinoPrefabsIfNull();

            // Ghi nhận vị trí ban đầu của Camera
            if (Camera.main != null)
            {
                _InitialCameraPos = Camera.main.transform.position;
                _InitialCameraRot = Camera.main.transform.rotation;
            }

            // Ghi nhận vị trí ban đầu của Player (nếu có trong scene)
            _PlayerObj = GameObject.FindWithTag("Player");
            if (_PlayerObj != null)
            {
                _InitialPlayerPos = _PlayerObj.transform.position;
                _InitialPlayerRot = _PlayerObj.transform.rotation;
            }

            // Set Initial Gold in TowerPlacer (chỉ set mặc định nếu chưa được StartNewDefenseGameFromMenu/LoadDefenseWave khởi tạo khi đổi Scene)
            if (!_InitializedFromMenuOrSave)
            {
                if (TowerPlacer.Instance != null)
                {
                    TowerPlacer.Instance.ResetGoldToDefault(GetDefenseStartingGoldForWave(_CurrentWave));
                }

                // Sync with RoundManager if present
                SyncWithLegacyRoundManager();

                // 1. Vô hiệu hóa toàn bộ tường chắn/chòi mặc định của cảnh cho chế độ TD tự do mazing TRƯỚC TIÊN
                DeactivateDefaultSceneBarricades();
                ConfigureAllVillageFortifications(_CurrentWave);
                EnsureScenicBridgeWatchtowers();

                // 2. Cấu hình va chạm và AI nhận diện chướng ngại vật cho toàn bộ tường do người chơi đặt (Clone)
                ConfigureAllCustomBarricades();

                // 3. Kích hoạt NPC chiến binh bộ lạc xuất hiện cùng phòng thủ làng
                EnsureVillageDefendersActive();
            }

            foreach (var r in Resources.FindObjectsOfTypeAll<MeshRenderer>())
            {
                if (r != null && r.gameObject != null && r.gameObject.name.Contains("NavMeshVisualization"))
                {
                    r.enabled = false;
                    r.gameObject.SetActive(false);
                    Destroy(r.gameObject);
                }
            }

            // 4. Kích hoạt AdaptiveWaveManager làm Deep Learning AI Director phân tích chiến thuật
            AdaptiveWaveManager waveMgr = FindFirstObjectByType<AdaptiveWaveManager>();
            if (waveMgr != null)
            {
                waveMgr.enabled = true;
            }

            // 5. Kích hoạt On-Device Deep Learning Neural Director & XAI Monitor HUD (sau khi đã dọn sạch tường mặc định)
            if (AI.PrehistoricNeuralDirector.Instance != null)
            {
                AI.PrehistoricNeuralDirector.Instance.EnableOnDeviceInference = true;
                AI.PrehistoricNeuralDirector.Instance.Predict(_CurrentWave);
            }
            if (UI.PrehistoricNeuralMonitorUI.Instance != null)
            {
                // Sẵn sàng hiển thị XAI Monitor HUD
            }

            if (!_InitializedFromMenuOrSave)
            {
                SetPhase(PrehistoricWavePhase.BuildingPhase);
                if (UI.PrehistoricMainMenu.IsAnyMenuOrAuthOpen)
                {
                    Audio.PrehistoricAudioManager.Instance?.PlayOpeningBgm();
                }
                else
                {
                    ShowAnnouncement($"ĐỢT {_CurrentWave}: HÃY ĐẶT THÁP PHÒNG THỦ TRƯỚC KHI BẮT ĐẦU!", 4.0f);
                }
            }
        }

        private void Update()
        {
            if (PrehistoricGameModeManager.Instance != null && PrehistoricGameModeManager.Instance.CurrentMode == PrehistoricGameMode.DinoAssault)
            {
                return;
            }

            if (UI.PrehistoricMainMenu.IsAnyMenuOrAuthOpen)
            {
                return;
            }
            if (AnnouncementTimer > 0f)
            {
                AnnouncementTimer -= Time.deltaTime;
                if (AnnouncementTimer <= 0f) ScreenAnnouncement = "";
            }

            bool modalOpen = UI.PrehistoricUIModalManager.IsAnyModalOpen();
            bool isSpacePressed = !modalOpen && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
            bool isRPressed = !modalOpen && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
            bool isEnterPressed = !modalOpen && Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame);

            // Phase-specific input handling
            if (_CurrentPhase == PrehistoricWavePhase.BuildingPhase)
            {
                if (isSpacePressed)
                {
                    StartNextWave();
                }
            }
            else if (_CurrentPhase == PrehistoricWavePhase.GameOver)
            {
                bool isEscPressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
                bool isQPressed = Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame;

                if (isSpacePressed || isEnterPressed)
                {
                    RetryCurrentWave();
                }
                else if (isRPressed)
                {
                    FullResetGame();
                }
                else if (isEscPressed || isQPressed)
                {
                    QuitGame();
                }
            }
            else if (_CurrentPhase == PrehistoricWavePhase.Victory)
            {
                bool isEscPressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
                bool isQPressed = Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame;

                if (isSpacePressed || isEnterPressed || isRPressed)
                {
                    FullResetGame();
                }
                else if (isEscPressed || isQPressed)
                {
                    QuitGame();
                }
            }

            // Hotkey F11 hoặc Alt+Enter để chuyển đổi Fullscreen / Toàn màn hình
            if (!modalOpen && Keyboard.current != null)
            {
                bool isF11Pressed = Keyboard.current.f11Key.wasPressedThisFrame;
                bool isAltEnter = (Keyboard.current.leftAltKey.isPressed || Keyboard.current.rightAltKey.isPressed) && Keyboard.current.enterKey.wasPressedThisFrame;

                if (isF11Pressed || isAltEnter)
                {
                    ToggleFullscreen();
                }
            }

            // In Wave 10, track Boss health
            if (_CurrentWave >= 8 && _CurrentPhase == PrehistoricWavePhase.CombatPhase)
            {
                if (ActiveBossInstance == null || ActiveBossInstance.Health <= 0 || !ActiveBossInstance.gameObject.activeInHierarchy)
                {
                    var bosses = FindObjectsByType<BossDino>(FindObjectsSortMode.None);
                    for (int b = 0; b < bosses.Length; b++)
                    {
                        if (bosses[b] != null && bosses[b].Health > 0 && bosses[b].gameObject.activeInHierarchy)
                        {
                            ActiveBossInstance = bosses[b];
                            break;
                        }
                    }
                }
            }
        }

        public void ToggleFullscreen()
        {
            // Lưu ý: Trong Unity, thay đổi Screen.fullScreen có hiệu lực vào cuối frame (bất đồng bộ),
            // nên PHẢI lưu targetFullscreen vào biến cục bộ thay vì đọc lại Screen.fullScreen ngay dòng sau!
            bool targetFullscreen = !Screen.fullScreen;
            if (targetFullscreen)
            {
                int desktopW = Display.main != null ? Display.main.systemWidth : Screen.currentResolution.width;
                int desktopH = Display.main != null ? Display.main.systemHeight : Screen.currentResolution.height;
                Screen.SetResolution(desktopW, desktopH, FullScreenMode.FullScreenWindow);
                Screen.fullScreen = true;
                ShowAnnouncement("🖥 ĐÃ BẬT CHẾ ĐỘ TOÀN MÀN HÌNH (FULLSCREEN)", 2.5f);
            }
            else
            {
                int desktopW = Display.main != null ? Display.main.systemWidth : Screen.currentResolution.width;
                int desktopH = Display.main != null ? Display.main.systemHeight : Screen.currentResolution.height;
                int winW = Mathf.Clamp(Mathf.RoundToInt(desktopW * 0.8f), 1024, 1280);
                int winH = Mathf.Clamp(Mathf.RoundToInt(winW * 9f / 16f), 576, 720);
                if (winH > desktopH - 80)
                {
                    winH = Mathf.Max(576, desktopH - 80);
                    winW = Mathf.RoundToInt(winH * 16f / 9f);
                }
                Screen.SetResolution(winW, winH, FullScreenMode.Windowed);
                Screen.fullScreen = false;
                ShowAnnouncement($"🪟 ĐÃ CHUYỂN VỀ CHẾ ĐỘ CỬA SỔ ({winW}x{winH})", 2.5f);
            }
        }

        public void LocateBaseTarget()
        {
            try
            {
                if (BaseTarget != null && BaseTarget.gameObject != null)
                {
                    return;
                }
            }
            catch
            {
                BaseTarget = null;
            }

            GameObject eggSpawn = GameObject.Find("Dino Egg Spawn");
            if (eggSpawn != null)
            {
                BaseTarget = eggSpawn.transform;
            }
            else
            {
                GameObject baseObj = new GameObject("Dino Egg Spawn");
                baseObj.transform.position = new Vector3(-2.23f, 0f, -38.26f);
                BaseTarget = baseObj.transform;
            }

            if (BaseTarget != null)
            {
                if (!BaseTarget.TryGetComponent(out BoxCollider col))
                {
                    col = BaseTarget.gameObject.AddComponent<BoxCollider>();
                    col.size = new Vector3(4f, 3f, 4f);
                    col.center = new Vector3(0f, 1.5f, 0f);
                }
                if (!BaseTarget.TryGetComponent(out Unit.PrehistoricVillageBase vb))
                {
                    vb = BaseTarget.gameObject.AddComponent<Unit.PrehistoricVillageBase>();
                }
                vb.SetBaseStats(_CurrentBaseHealth);
            }

            if (RoundManager.Instance != null)
            {
                // Ensure legacy RoundManager also has DinoTarget set
                var prop = typeof(RoundManager).GetProperty("DinoTarget");
                if (prop != null && prop.CanWrite)
                {
                    prop.SetValue(RoundManager.Instance, BaseTarget);
                }
            }
        }

        public Vector3 GetValidBaseTargetPosition()
        {
            LocateBaseTarget();
            if (BaseTarget != null)
            {
                try
                {
                    if (BaseTarget.gameObject != null)
                    {
                        return BaseTarget.position;
                    }
                }
                catch { }
            }
            return new Vector3(-2.23f, 0f, -38.26f);
        }

        public void EnsureSpawnPoints()
        {
            bool allValid = SpawnPoints != null && SpawnPoints.Length >= 3;
            if (allValid)
            {
                for (int i = 0; i < SpawnPoints.Length; i++)
                {
                    try
                    {
                        if (SpawnPoints[i] == null || SpawnPoints[i].gameObject == null)
                        {
                            allValid = false;
                            break;
                        }
                    }
                    catch
                    {
                        allValid = false;
                        break;
                    }
                }
            }
            if (allValid) return;

            GameObject spRoot = GameObject.Find("Prehistoric_SpawnPoints");
            if (spRoot == null)
            {
                spRoot = new GameObject("Prehistoric_SpawnPoints");
            }

            Transform sp1 = spRoot.transform.Find("Spawn_North");
            if (sp1 == null)
            {
                GameObject g = new GameObject("Spawn_North");
                g.transform.SetParent(spRoot.transform);
                g.transform.position = new Vector3(-2.2f, 0f, 35f);
                sp1 = g.transform;
            }

            Transform sp2 = spRoot.transform.Find("Spawn_East");
            if (sp2 == null)
            {
                GameObject g = new GameObject("Spawn_East");
                g.transform.SetParent(spRoot.transform);
                g.transform.position = new Vector3(25f, 0f, 20f);
                sp2 = g.transform;
            }

            Transform sp3 = spRoot.transform.Find("Spawn_West");
            if (sp3 == null)
            {
                GameObject g = new GameObject("Spawn_West");
                g.transform.SetParent(spRoot.transform);
                g.transform.position = new Vector3(-30f, 0f, 15f);
                sp3 = g.transform;
            }

            SpawnPoints = new Transform[] { sp1, sp2, sp3 };
        }

        public Vector3 GetValidSpawnPosition(int routeIndex = -1)
        {
            return GetValidSpawnPosition(out _, routeIndex);
        }

        public Vector3 GetValidSpawnPosition(out int outRouteIndex, int routeIndex = -1)
        {
            outRouteIndex = 0;
            EnsureSpawnPoints();

            Transform chosenSpawn = null;
            if (AI.PrehistoricNeuralDirector.Instance != null && SpawnPoints != null && SpawnPoints.Length > 0)
            {
                try
                {
                    chosenSpawn = AI.PrehistoricNeuralDirector.Instance.SelectSpawnGateByQLearning(SpawnPoints, out outRouteIndex);
                }
                catch { }
            }

            if (chosenSpawn == null)
            {
                if (SpawnPoints != null)
                {
                    for (int i = 0; i < SpawnPoints.Length; i++)
                    {
                        try
                        {
                            if (SpawnPoints[i] != null && SpawnPoints[i].gameObject != null)
                            {
                                chosenSpawn = SpawnPoints[i];
                                outRouteIndex = i;
                                break;
                            }
                        }
                        catch { }
                    }
                }
            }

            Vector3 basePos;
            if (chosenSpawn != null)
            {
                try
                {
                    basePos = chosenSpawn.position;
                }
                catch
                {
                    basePos = new Vector3(-2.2f, 0f, 35f);
                }
            }
            else
            {
                Vector3[] fallbackGates = new Vector3[]
                {
                    new Vector3(-2.2f, 0f, 35f),
                    new Vector3(25f, 0f, 20f),
                    new Vector3(-30f, 0f, 15f)
                };
                int idx = routeIndex >= 0 ? (routeIndex % fallbackGates.Length) : UnityEngine.Random.Range(0, fallbackGates.Length);
                outRouteIndex = idx;
                basePos = fallbackGates[idx];
            }

            return basePos + new Vector3(UnityEngine.Random.Range(-2.5f, 2.5f), 0f, UnityEngine.Random.Range(-2.5f, 2.5f));
        }

        private void LoadDinoPrefabsIfNull()
        {
            if (RaptorPrefab == null) RaptorPrefab = Resources.Load<GameObject>("Prefabs/Prehistoric/Prefab_Velociraptor");
            if (PterodactylPrefab == null) PterodactylPrefab = Resources.Load<GameObject>("Prefabs/Prehistoric/Prefab_Pterodactyl");
            if (AnkylosaurusPrefab == null) AnkylosaurusPrefab = Resources.Load<GameObject>("Prefabs/Prehistoric/Prefab_Ankylosaurus");
            if (TRexBossPrefab == null) TRexBossPrefab = Resources.Load<GameObject>("Prefabs/Prehistoric/Prefab_TRexBoss");

#if UNITY_EDITOR
            if (RaptorPrefab == null) RaptorPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Prehistoric/Prefab_Velociraptor.prefab");
            if (PterodactylPrefab == null) PterodactylPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Prehistoric/Prefab_Pterodactyl.prefab");
            if (AnkylosaurusPrefab == null) AnkylosaurusPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Prehistoric/Prefab_Ankylosaurus.prefab");
            if (TRexBossPrefab == null) TRexBossPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Prehistoric/Prefab_TRexBoss.prefab");
#endif
        }

        public void StartNextWave()
        {
            if (PrehistoricGameModeManager.Instance != null && PrehistoricGameModeManager.Instance.CurrentMode == PrehistoricGameMode.DinoAssault) return;
            if (_CurrentPhase != PrehistoricWavePhase.BuildingPhase) return;

            LocateBaseTarget();
            EnsureSpawnPoints();
            LoadDinoPrefabsIfNull();

            // Xóa sạch toàn bộ rác và quái vật còn sót lại từ đợt cũ trước khi bắt đầu đợt mới
            CleanAllGameplayGarbage();

            // Đảm bảo các NPC chiến binh bộ lạc luôn có mặt để chiến đấu
            EnsureVillageDefendersActive();

            // THEO YÊU CẦU: Khóa không cho đặt vật thể và hủy tháp đang chọn khi bấm chiến đấu
            TowerPlacer.Instance?.DeselectTower();

            // KHỞI CHẠY PHA 5 GIÂY ĐẾM NGƯỢC CHIẾN THUẬT (Tactical Countdown)
            // AI phân tích ma trận phòng thủ đúng 1 lần duy nhất, định hình hành vi chiến đấu
            SetPhase(PrehistoricWavePhase.TacticalCountdown);

            Vector3 spawnPos = (SpawnPoints != null && SpawnPoints.Length > 0 && SpawnPoints[0] != null) 
                ? SpawnPoints[0].position 
                : new Vector3(-2.2f, 0f, 32f);
            Vector3 basePos = GetValidBaseTargetPosition();

            AI.ThreatAwarePathfinding.Instance?.AnalyzeDefenseLayoutOnce(spawnPos, basePos);

            if (_TacticalCountdownRoutine != null) StopCoroutine(_TacticalCountdownRoutine);
            _TacticalCountdownRoutine = StartCoroutine(TacticalCountdownRoutine(_CurrentWave));
        }

        private IEnumerator TacticalCountdownRoutine(int waveIndex)
        {
            _TacticalCountdownRemaining = 5f;
            // Xóa thông báo cũ để DrawTacticalCountdownOverlay hiển thị duy nhất 1 bảng đếm ngược rõ ràng, không bị chồng chữ
            ScreenAnnouncement = "";
            AnnouncementTimer = 0f;

            int lastAnnouncedSecond = 6;
            while (_TacticalCountdownRemaining > 0f)
            {
                int currentSec = Mathf.CeilToInt(_TacticalCountdownRemaining);
                if (currentSec != lastAnnouncedSecond && currentSec <= 5)
                {
                    lastAnnouncedSecond = currentSec;
                    Audio.PrehistoricAudioManager.Instance?.PlayButtonClick();
                }

                yield return null;
                _TacticalCountdownRemaining -= Time.deltaTime;
            }

            _TacticalCountdownRemaining = 0f;

            // Bắt đầu pha chiến đấu thực sự sau khi hết 5 giây
            SetPhase(PrehistoricWavePhase.CombatPhase);
            OnWaveStarted?.Invoke(waveIndex);
            Audio.PrehistoricAudioManager.Instance?.PlayWaveHorn();

            if (WaveSpawnRoutine != null) StopCoroutine(WaveSpawnRoutine);
            WaveSpawnRoutine = StartCoroutine(SpawnWaveRoutine(waveIndex));
        }

        private IEnumerator SpawnWaveRoutine(int waveIndex)
        {
            if (PrehistoricGameModeManager.Instance != null && PrehistoricGameModeManager.Instance.CurrentMode == PrehistoricGameMode.DinoAssault) yield break;

            LocateBaseTarget();
            EnsureSpawnPoints();
            LoadDinoPrefabsIfNull();

            ActiveMonsters.Clear();
            if (LlamAcademy.Dinos.AI.TacticalBreachMemory.Instance != null)
            {
                LlamAcademy.Dinos.AI.TacticalBreachMemory.Instance.ClearAll();
            }
            List<GameObject> spawnQueue = GenerateWaveComposition(waveIndex);
            TotalMonstersInWave = spawnQueue.Count;
            _MonstersRemainingToSpawn = spawnQueue.Count;
            MonstersAliveCount = _MonstersRemainingToSpawn;

            // Phát tiếng gầm của từng loài khủng long xuất hiện trong đợt này
            List<string> dinoTypesInWave = new List<string>();
            foreach (var prefab in spawnQueue)
            {
                if (prefab != null && !dinoTypesInWave.Contains(prefab.name))
                {
                    dinoTypesInWave.Add(prefab.name);
                }
            }
            Audio.PrehistoricAudioManager.Instance?.PlayWaveDinoRoars(dinoTypesInWave);

            ShowAnnouncement($"⚔ ĐỢT {waveIndex} BẮT ĐẦU! {TotalMonstersInWave} KHỦNG LONG ĐANG TẤN CÔNG! ⚔", 3.0f);
            Debug.Log($"<color=orange>[Prehistoric TD]</color> Starting Wave {waveIndex} with {TotalMonstersInWave} dinos!");

            // Send telemetry & query Deep Learning AI Director if connected to IO Cloud
            if (LlamAcademy.Dinos.Cloud.IOCloudManager.Instance != null && LlamAcademy.Dinos.Cloud.IOCloudManager.Instance.IsCloudConnected)
            {
                LlamAcademy.Dinos.Cloud.IOCloudManager.Instance.RequestDeepLearningWave(waveIndex);
            }

            yield return new WaitForSeconds(1.0f);

            for (int i = 0; i < spawnQueue.Count; i++)
            {
                if (_CurrentPhase == PrehistoricWavePhase.GameOver) yield break;

                GameObject dinoPrefab = spawnQueue[i];
                if (dinoPrefab != null)
                {
                    Vector3 spawnPos = GetValidSpawnPosition(out int chosenRoute, i % 3);
                    Vector3 targetPos = GetValidBaseTargetPosition();

                    // Đảm bảo spawnPos được định vị chuẩn xác trên NavMesh của Khủng long trước khi Instantiate
                    NavMeshQueryFilter spawnFilter = new NavMeshQueryFilter { agentTypeID = 1479372276, areaMask = NavMesh.AllAreas };
                    if (NavMesh.SamplePosition(spawnPos, out NavMeshHit sHit, 25f, spawnFilter))
                    {
                        spawnPos = sHit.position;
                    }
                    else if (NavMesh.SamplePosition(spawnPos, out sHit, 25f, NavMesh.AllAreas))
                    {
                        spawnPos = sHit.position;
                    }

                    Vector3 dir = (targetPos - spawnPos).normalized;
                    dir.y = 0;
                    Quaternion rot = dir != Vector3.zero ? Quaternion.LookRotation(dir) : Quaternion.identity;

                    GameObject spawned = Instantiate(dinoPrefab, spawnPos, rot);
                    if (Environment.PrehistoricMapManager.CurrentMap == Environment.PrehistoricMapType.VolcanicGorge)
                    {
                        Environment.PrehistoricVolcanicMutant.ApplyMutation(spawned);
                    }
                    else if (Environment.PrehistoricMapManager.CurrentMap == Environment.PrehistoricMapType.GlacialTundra)
                    {
                        Environment.PrehistoricGlacialMutant.ApplyMutation(spawned);
                    }
                    if (spawned.TryGetComponent(out Unit.Unit unitComp))
                    {
                        unitComp.SpawnRouteIndex = chosenRoute;
                        ActiveMonsters.Add(unitComp);
                        unitComp.OnDeath += HandleMonsterDeath;

                        // TĂNG MÁU KHỦNG LONG THEO MỖI MÀN (+20% mỗi màn) kết hợp đột biến từng bản đồ
                        float waveHpMult = 1.0f + (waveIndex - 1) * 0.20f;
                        int baseHp = unitComp.MaxHealth > 0 ? unitComp.MaxHealth : (unitComp.UnitType != null ? unitComp.UnitType.Health : 280);
                        int scaledMaxHp = Mathf.RoundToInt(baseHp * waveHpMult);
                        unitComp.MaxHealth = scaledMaxHp;
                        unitComp.Health = scaledMaxHp;
                        unitComp.EnsureHealthBarAttached();

                        // Đảm bảo nhãn quyết định AI hiển thị rõ ràng trên đầu khủng long
                        AI.DinoAISpeciesType species = AI.DinoAISpeciesType.VelociraptorFlanker;
                        if (dinoPrefab.name.ToLower().Contains("ankylo") || unitComp is Unit.SiegeDino)
                            species = AI.DinoAISpeciesType.AnkylosaurusTanker;
                        else if (dinoPrefab.name.ToLower().Contains("trex") || unitComp is Unit.BossDino)
                            species = AI.DinoAISpeciesType.TRexApexBoss;
                        else if (dinoPrefab.name.ToLower().Contains("ptero") || unitComp is Unit.FlyingUnit)
                            species = AI.DinoAISpeciesType.PterodactylFlyer;

                        AI.OverheadAIStateInspector.AttachTo(spawned, species);
                    }

                    if (spawned.TryGetComponent(out Unit.PrehistoricDinoBase dinoBase))
                    {
                        dinoBase.EnsureOnNavMesh(25f);
                        dinoBase.ConfigureNavMeshAgent();
                        dinoBase.InitializeOrAdvanceTacticalWaypoints();
                        if (dinoBase.Agent != null && dinoBase.Agent.isOnNavMesh)
                        {
                            dinoBase.Agent.isStopped = false;
                            dinoBase.Agent.updateRotation = true;
                            // Xuất phát đi ngay theo waypoint chiến thuật (Xanh Lam bọc sườn / Cam Đỏ đục phá) thay vì chạy thẳng giữa
                            var preWaypoints = AI.ThreatAwarePathfinding.HasInstance
                                ? AI.ThreatAwarePathfinding.Instance.GetPrecomputedWaypoints(dinoBase.AISpeciesType, spawnPos)
                                : null;
                            Vector3 firstTarget = (preWaypoints != null && preWaypoints.Count > 0) ? preWaypoints[0] : targetPos;
                            dinoBase.Agent.SetDestination(firstTarget);
                        }
                    }
                    else if (spawned.TryGetComponent(out Unit.FlyingUnit flyComp))
                    {
                        if (BaseTarget != null)
                        {
                            try
                            {
                                if (BaseTarget.gameObject != null) flyComp.SetTargetBase(BaseTarget);
                            }
                            catch { }
                        }
                    }
                }

                _MonstersRemainingToSpawn--;
                ActiveMonsters.RemoveAll(item => item == null);
                MonstersAliveCount = _MonstersRemainingToSpawn + ActiveMonsters.Count;

                // Staggered interval between dino spawns
                float spawnDelay = Mathf.Clamp(1.2f - (waveIndex * 0.05f), 0.5f, 1.2f);
                yield return new WaitForSeconds(spawnDelay);
            }

            // Chờ cho đến khi toàn bộ quái trong danh sách spawn ĐÃ RA HẾT VÀ TOÀN BỘ quái trên map ĐÃ CHẾT hoặc chạm căn cứ
            while ((_MonstersRemainingToSpawn > 0 || ActiveMonsters.Count > 0) && _CurrentPhase == PrehistoricWavePhase.CombatPhase)
            {
                ActiveMonsters.RemoveAll(item => item == null);
                MonstersAliveCount = _MonstersRemainingToSpawn + ActiveMonsters.Count;
                yield return new WaitForSeconds(0.25f);
            }

            if (_CurrentPhase != PrehistoricWavePhase.CombatPhase) yield break;

            // Wave cleared!
            if (_CurrentWave >= _MaxWaves)
            {
                TriggerVictory();
            }
            else
            {
                TriggerWaveCleared();
            }
        }

        private List<GameObject> GenerateWaveComposition(int waveIndex)
        {
            // 1. ƯU TIÊN SỐ 1: Deep Learning Neural Director trực tiếp điều phối đội hình quái vật theo thời gian thực
            if (AI.PrehistoricNeuralDirector.Instance != null)
            {
                var neuralQueue = BuildAdaptiveWaveFromNeuralPrediction(waveIndex);
                if (neuralQueue != null && neuralQueue.Count > 0)
                {
                    return neuralQueue;
                }
            }

            // 2. Dự phòng: AdaptiveWaveManager nếu có
            if (AdaptiveWaveManager.Instance != null)
            {
                string rationale;
                var adaptiveQueue = AdaptiveWaveManager.Instance.GenerateAdaptiveWave(waveIndex, RaptorPrefab, PterodactylPrefab, AnkylosaurusPrefab, TRexBossPrefab, out rationale);
                Debug.Log($"<color=#00FFAA><b>[AI Director Deep Learning]</b></color> Đợt {waveIndex}: {rationale}");
                ShowAnnouncement($"<b><color=#00FFAA>[AI TÁC CHIẾN]</color></b> ĐỢT {waveIndex}:\n{rationale}", 4.5f);
                if (adaptiveQueue != null && adaptiveQueue.Count > 0)
                {
                    return adaptiveQueue;
                }
            }

            List<GameObject> queue = new();

            switch (waveIndex)
            {
                case 1:
                    // Wave 1: 8 Velociraptors (giảm 40% từ 13)
                    AddMultiple(queue, RaptorPrefab, 8);
                    break;
                case 2:
                    // Wave 2: 7 Raptors + 3 Pterodactyls (Tổng: 10 con)
                    AddMultiple(queue, RaptorPrefab, 7);
                    AddMultiple(queue, PterodactylPrefab, 3);
                    break;
                case 3:
                    // Wave 3: 8 Raptors + 4 Pterodactyls + 2 Ankylosaurus (Tổng: 14 con)
                    AddMultiple(queue, RaptorPrefab, 8);
                    AddMultiple(queue, PterodactylPrefab, 4);
                    AddMultiple(queue, AnkylosaurusPrefab, 2);
                    break;
                case 4:
                    // Wave 4: 9 Raptors + 4 Pterodactyls + 3 Ankylosaurus (Tổng: 16 con)
                    AddMultiple(queue, RaptorPrefab, 9);
                    AddMultiple(queue, PterodactylPrefab, 4);
                    AddMultiple(queue, AnkylosaurusPrefab, 3);
                    break;
                case 5:
                    // Wave 5: 10 Raptors + 5 Pterodactyls + 4 Ankylosaurus (Tổng: 19 con)
                    AddMultiple(queue, RaptorPrefab, 10);
                    AddMultiple(queue, PterodactylPrefab, 5);
                    AddMultiple(queue, AnkylosaurusPrefab, 4);
                    break;
                case 6:
                    // Wave 6: 12 Raptors + 5 Pterodactyls + 4 Ankylosaurus (Tổng: 21 con)
                    AddMultiple(queue, RaptorPrefab, 12);
                    AddMultiple(queue, PterodactylPrefab, 5);
                    AddMultiple(queue, AnkylosaurusPrefab, 4);
                    break;
                case 7:
                    // Wave 7: 13 Raptors + 6 Pterodactyls + 4 Ankylosaurus (Tổng: 23 con)
                    AddMultiple(queue, RaptorPrefab, 13);
                    AddMultiple(queue, PterodactylPrefab, 6);
                    AddMultiple(queue, AnkylosaurusPrefab, 4);
                    break;
                case 8:
                    // Wave 8: 13 Raptors + 7 Pterodactyls + 5 Ankylosaurus + 1 BẠO CHÚA T-REX! (Tổng: 26 con)
                    AddMultiple(queue, RaptorPrefab, 13);
                    AddMultiple(queue, PterodactylPrefab, 7);
                    AddMultiple(queue, AnkylosaurusPrefab, 5);
                    if (TRexBossPrefab != null) queue.Add(TRexBossPrefab);
                    break;
                case 9:
                    // Wave 9: 14 Raptors + 7 Pterodactyls + 6 Ankylosaurus + 1 BẠO CHÚA T-REX! (Tổng: 28 con)
                    AddMultiple(queue, RaptorPrefab, 14);
                    AddMultiple(queue, PterodactylPrefab, 7);
                    AddMultiple(queue, AnkylosaurusPrefab, 6);
                    if (TRexBossPrefab != null) queue.Add(TRexBossPrefab);
                    break;
                case 10:
                default:
                    // Wave 10: ĐẠI CHIẾN TỐI HẬU - 2 CON BẠO CHÚA T-REX CÙNG XUẤT TRẬN! (Tổng: 22 con)
                    AddMultiple(queue, RaptorPrefab, 7);
                    AddMultiple(queue, PterodactylPrefab, 3);
                    AddMultiple(queue, AnkylosaurusPrefab, 3);
                    if (TRexBossPrefab != null)
                    {
                        queue.Add(TRexBossPrefab); // T-Rex Boss 1
                        queue.Add(TRexBossPrefab); // T-Rex Boss 2
                    }
                    AddMultiple(queue, RaptorPrefab, 5);
                    AddMultiple(queue, PterodactylPrefab, 2);
                    break;
            }

                        // Shuffle queue slightly so monster types alternate naturally
            for (int i = 0; i < queue.Count - 2; i++)
            {
                int r = UnityEngine.Random.Range(i, queue.Count);
                // Keep boss in the latter half
                if (queue[r] == TRexBossPrefab && i < queue.Count / 3) continue;
                (queue[i], queue[r]) = (queue[r], queue[i]);
            }

            return queue;
        }

        /// <summary>
        /// Sinh đội hình quái vật trực tiếp từ Mạng Nơ-ron Sâu Đa Nhiệm On-Device (PrehistoricTacticsNet)
        /// kết hợp Hệ số Thích ứng Độ khó (Dynamic Difficulty Adjustment - DDA).
        /// Đảm bảo tính thích ứng thực chiến 100%:
        /// - Căn cứ mở (0 tường): Tập trung bầy Velociraptor Swarm Rush càn quét tốc độ cao.
        /// - Căn cứ mê cung (Có tường): Lập tức triển khai Quái bay Pterodactyl vượt tường & Thiết giáp Ankylosaurus phá tường (kể cả từ Wave 1 hoặc 2).
        /// </summary>
        private List<GameObject> BuildAdaptiveWaveFromNeuralPrediction(int waveIndex)
        {
            List<GameObject> queue = new();
            var director = AI.PrehistoricNeuralDirector.Instance;
            if (director == null) return queue;

            // 1. Thực hiện suy luận Mạng Nơ-ron Đa Nhiệm On-Device (PrehistoricTacticsNet)
            var pred = director.Predict(waveIndex);
            string rationale = pred.TacticalRationale;
            Debug.Log($"<color=#00FFAA><b>[AI Director Deep Learning]</b></color> Đợt {waveIndex} | Tường: {pred.WallCount} | {rationale}");
            ShowAnnouncement($"<b><color=#00FFAA>[AI TÁC CHIẾN]</color></b> ĐỢT {waveIndex}:\n{rationale}", 4.5f);

            // 2. Tính quy mô đợt theo Dynamic Difficulty Adjustment (DDA) - đã giảm 40% tổng số lượng khủng long
            int totalMonsters = pred.RecommendedWaveSize;
            int minTotal = Mathf.Max(8, Mathf.RoundToInt((13 + (waveIndex - 1) * 3) * 0.6f));
            totalMonsters = Mathf.Max(totalMonsters, minTotal);

            // Boss T-Rex xuất hiện ở màn 8, 9 (1 con) và màn 10 (2 con)
            int bossCount = (waveIndex == 8 || waveIndex == 9) ? 1 : (waveIndex >= 10 ? 2 : 0);
            int normalCount = Mathf.Max(4, totalMonsters - bossCount);

            // 3. Phân bổ xác suất Softmax từng loài khủng long — TÔN TRỌNG TRỰC TIẾP KẾT QUẢ SUY LUẬN DEEP LEARNING!
            float runnerProb = pred.ArchetypeDistribution != null && pred.ArchetypeDistribution.Length > 0 ? pred.ArchetypeDistribution[0] : 0.65f;
            float flyerProb = pred.ArchetypeDistribution != null && pred.ArchetypeDistribution.Length > 1 ? pred.ArchetypeDistribution[1] : 0.20f;
            float tankProb = pred.ArchetypeDistribution != null && pred.ArchetypeDistribution.Length > 2 ? pred.ArchetypeDistribution[2] : 0.15f;

            float probSum = runnerProb + flyerProb + tankProb;
            if (probSum > 0.0001f)
            {
                runnerProb /= probSum;
                flyerProb /= probSum;
                tankProb /= probSum;
            }
            else
            {
                runnerProb = 0.6f; flyerProb = 0.2f; tankProb = 0.2f;
            }

            int raptorCount;
            int pteroCount;
            int ankylCount;

            if (pred.WallCount > 0)
            {
                // CĂN CỨ MÊ CUNG (NGƯỜI CHƠI XÂY TƯỜNG):
                // Deep Learning kích hoạt NGAY LẬP TỨC chiến thuật khắc chế:
                // Tăng quái bay (vượt tường) và thiết giáp (phá tường), giảm runner
                pteroCount = Mathf.Max(1, Mathf.RoundToInt(normalCount * flyerProb));
                ankylCount = Mathf.Max(1, Mathf.RoundToInt(normalCount * tankProb));
                raptorCount = Mathf.Max(1, normalCount - (pteroCount + ankylCount));
            }
            else
            {
                // CĂN CỨ MỞ (0 TƯỜNG):
                // Vẫn tôn trọng 100% kết quả suy luận Deep Learning!
                // VD: Nếu người chơi xây 4 Pháo Cối AoE (0 tường) và Deep Learning dự đoán 48% Thiết Giáp Ankylosaurus -> lập tức sinh Thiết Giáp ngay từ Đợt 1!
                ankylCount = (tankProb >= 0.18f) ? Mathf.Max(1, Mathf.RoundToInt(normalCount * tankProb)) : 0;
                pteroCount = (flyerProb >= 0.18f) ? Mathf.Max(1, Mathf.RoundToInt(normalCount * flyerProb)) : 0;
                raptorCount = Mathf.Max(1, normalCount - (pteroCount + ankylCount));

                // Nếu tổng làm tròn vượt quá normalCount, cắt giảm theo thứ tự giữ nguyên loài chủ đạo mà Deep Learning chọn
                while (raptorCount + pteroCount + ankylCount > normalCount)
                {
                    if (raptorCount > 1 && runnerProb <= tankProb && runnerProb <= flyerProb) raptorCount--;
                    else if (pteroCount > 1 && flyerProb <= tankProb) pteroCount--;
                    else if (ankylCount > 1) ankylCount--;
                    else if (raptorCount > 1) raptorCount--;
                    else break;
                }
            }

            // Đảm bảo tổng số lượng bù đắp nếu làm tròn bị thiếu
            int sumAlloc = raptorCount + pteroCount + ankylCount;
            if (sumAlloc < normalCount)
            {
                raptorCount += (normalCount - sumAlloc);
            }

            // Nạp vào hàng đợi xuất trận
            if (RaptorPrefab != null) for (int i = 0; i < raptorCount; i++) queue.Add(RaptorPrefab);
            if (PterodactylPrefab != null) for (int i = 0; i < pteroCount; i++) queue.Add(PterodactylPrefab);
            if (AnkylosaurusPrefab != null) for (int i = 0; i < ankylCount; i++) queue.Add(AnkylosaurusPrefab);
            if (TRexBossPrefab != null)
            {
                for (int b = 0; b < bossCount; b++)
                {
                    queue.Add(TRexBossPrefab);
                }
            }

            // Xáo trộn thứ tự xuất trận ngẫu nhiên tự nhiên (đảm bảo boss không đi đầu)
            for (int i = 0; i < queue.Count - 2; i++)
            {
                int r = UnityEngine.Random.Range(i, queue.Count);
                if (queue[r] == TRexBossPrefab && i < queue.Count / 3) continue;
                (queue[i], queue[r]) = (queue[r], queue[i]);
            }

            return queue;
        }

        private void AddMultiple(List<GameObject> list, GameObject prefab, int count)
        {
            if (prefab == null) return;
            for (int i = 0; i < count; i++) list.Add(prefab);
        }

        public void HandleMonsterDeath(IDamageable diedObject)
        {
            if (diedObject == null) return;
            diedObject.OnDeath -= HandleMonsterDeath;

            Unit.Unit deadMonster = diedObject as Unit.Unit;
            if (deadMonster != null)
            {
                // Chỉ xử lý nếu quái thực sự nằm trong danh sách ActiveMonsters (ngăn chặn triệt để đếm trừ 2 lần)
                if (!ActiveMonsters.Remove(deadMonster))
                {
                    return;
                }
            }
            else
            {
                return;
            }

            ActiveMonsters.RemoveAll(item => item == null);
            MonstersAliveCount = _MonstersRemainingToSpawn + ActiveMonsters.Count;

            // Award reward gold based on dino type
            int reward = 15;
            if (deadMonster is RunnerDino) reward = 15;
            else if (deadMonster is FlyingUnit) reward = 25;
            else if (deadMonster is SiegeDino) reward = 45;
            else if (deadMonster is BossDino) reward = 250;

            if (TowerPlacer.Instance != null)
            {
                TowerPlacer.Instance.AddGold(reward);
            }

            Save.PrehistoricSaveManager.Instance?.RecordMonsterKilled();

            // Heatmap feedback
            if (DeadlinessHeatmap.Instance != null && deadMonster != null)
            {
                DeadlinessHeatmap.Instance.RecordDeath(deadMonster.transform.position, _CurrentWave, deadMonster.GetType().Name);
            }

            // Reinforcement Learning Q-Learning Route feedback (phạt điểm tử vong trên cổng di chuyển)
            if (AI.PrehistoricNeuralDirector.Instance != null && deadMonster != null)
            {
                AI.PrehistoricNeuralDirector.Instance.RecordDinoDeath(deadMonster.SpawnRouteIndex, deadMonster.transform.position);
            }
        }

        public void HandleMonsterDeath(Unit.Unit deadMonster)
        {
            HandleMonsterDeath((IDamageable)deadMonster);
        }

        private float _LastBaseAnnouncementTime = -99f;

        public void OnDinoReachedBase(Unit.Unit dino, int damage = 10)
        {
            if (_CurrentPhase != PrehistoricWavePhase.CombatPhase) return;
            if (dino == null) return;

            // Khủng long tiếp cận căn cứ: KHÔNG phá hủy khủng long! Quái ở lại cắn phá căn cứ liên tục!
            DamageBase(damage, dino);
        }

        public void DamageBase(int damage, Unit.Unit attackingDino = null)
        {
            if (_CurrentPhase == PrehistoricWavePhase.GameOver) return;
            // Trong chế độ Công Thành (Dino Assault), Căn Cứ Làng là mục tiêu cần phá hủy của người chơi.
            // Phá hủy Căn cứ là CHIẾN THẮNG (Victory), TUYỆT ĐỐI không gọi TriggerGameOver của chế độ Thủ Thành!
            if (IsAssaultMode) return;

            _CurrentBaseHealth = Mathf.Max(0, _CurrentBaseHealth - damage);
            if (Unit.PrehistoricVillageBase.Instance != null && Unit.PrehistoricVillageBase.Instance.Health != _CurrentBaseHealth)
            {
                Unit.PrehistoricVillageBase.Instance.Health = _CurrentBaseHealth;
            }
            OnBaseHealthChanged?.Invoke(_CurrentBaseHealth, _MaxBaseHealth);

            // Reinforcement Learning: Thưởng điểm cho lộ trình đột kích thành công vào căn cứ (+30 reward)
            if (AI.PrehistoricNeuralDirector.Instance != null)
            {
                int route = attackingDino != null ? attackingDino.SpawnRouteIndex : 0;
                Vector3 hitPos = attackingDino != null ? attackingDino.transform.position : (BaseTarget != null ? BaseTarget.position : Vector3.zero);
                AI.PrehistoricNeuralDirector.Instance.RecordBaseHit(route, hitPos);
            }

            string attackerName = attackingDino != null ? attackingDino.GetType().Name : "Khủng long";
            if (Time.time - _LastBaseAnnouncementTime > 2.0f)
            {
                _LastBaseAnnouncementTime = Time.time;
                ShowAnnouncement($"<color=red>CẢNH BÁO: {attackerName} đang cắn phá Căn Cứ! -{damage} HP!</color>", 1.8f);
            }
            Debug.LogWarning($"<color=red>[Village Defense]</color> Base took {damage} damage! Remaining HP: {_CurrentBaseHealth}/{_MaxBaseHealth}");

            if (_CurrentBaseHealth <= 0)
            {
                TriggerGameOver();
            }
        }

        private void TriggerWaveCleared()
        {
            SetPhase(PrehistoricWavePhase.WaveCleared);

            if (WaveSpawnRoutine != null)
            {
                StopCoroutine(WaveSpawnRoutine);
                WaveSpawnRoutine = null;
            }

            // Dọn sạch toàn bộ rác và quái vật đợt vừa qua
            CleanAllGameplayGarbage();

            int rewardGold = WaveCompletionBaseGold + (_CurrentWave * 50);
            if (TowerPlacer.Instance != null)
            {
                TowerPlacer.Instance.AddGold(rewardGold);
            }

            ShowAnnouncement($"★ CHIẾN THẮNG ĐỢT {_CurrentWave}! THƯỞNG +{rewardGold} VÀNG! ★", 4.0f);
            OnWaveCompleted?.Invoke(_CurrentWave, rewardGold);
            Audio.PrehistoricAudioManager.Instance?.PlayVictory();
            // Tự động mở khóa bản đồ kế tiếp theo đúng bản đồ đang chiến đấu:
            // - Đang ở Thung Lũng (Map 1) đạt Đợt 10 -> Mở Map 2 (Núi Dung Nham)
            // - Đang ở Núi Dung Nham (Map 2) đạt Đợt 10 -> Mở Map 3 (Núi Băng Tuyết)
            if (Environment.PrehistoricMapManager.CurrentMap == Environment.PrehistoricMapType.AncientValley && _CurrentWave >= 10)
            {
                Save.PrehistoricSaveManager.Instance?.UnlockMap(Environment.PrehistoricMapType.VolcanicGorge, PrehistoricGameMode.TowerDefense);
            }
            else if (Environment.PrehistoricMapManager.CurrentMap == Environment.PrehistoricMapType.VolcanicGorge && _CurrentWave >= 10)
            {
                Save.PrehistoricSaveManager.Instance?.UnlockMap(Environment.PrehistoricMapType.GlacialTundra, PrehistoricGameMode.TowerDefense);
            }

            Save.PrehistoricSaveManager.Instance?.AutoSaveCurrentRun(hasActiveRun: true);

            // Cập nhật hệ số thích ứng độ khó DDA của AI Director
            AI.PrehistoricNeuralDirector.Instance?.RecordWaveOutcome(true, (float)_CurrentBaseHealth / _MaxBaseHealth, 45f);

            // Mở khóa chuột để người chơi tương tác chọn menu
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void ProceedToNextWave()
        {
            Time.timeScale = 1.0f;
            ClearAllActiveMonsters();

            _CurrentWave++;
            if (RoundManager.Instance != null)
            {
                RoundManager.Instance.SetCurrentRound(_CurrentWave);
            }

            // Phục hồi làng cho đợt mới và dọn tháp cũ nếu qua màn mới cần dàn trận mới
            ResetEntireVillage(keepPlayerTowers: false);
            TowerPlacer.Instance?.ClearAllPlacedTowers();
            int waveGold = GetDefenseStartingGoldForWave(_CurrentWave);
            TowerPlacer.Instance?.ResetGoldToDefault(waveGold);

            SetPhase(PrehistoricWavePhase.BuildingPhase);
            ResetPlayerAndCameraPosition();

            if (Environment.PrehistoricMapManager.CurrentMap == Environment.PrehistoricMapType.AncientValley && _CurrentWave >= 10)
            {
                Save.PrehistoricSaveManager.Instance?.UnlockMap(Environment.PrehistoricMapType.VolcanicGorge, PrehistoricGameMode.TowerDefense);
            }
            else if (Environment.PrehistoricMapManager.CurrentMap == Environment.PrehistoricMapType.VolcanicGorge && _CurrentWave >= 10)
            {
                Save.PrehistoricSaveManager.Instance?.UnlockMap(Environment.PrehistoricMapType.GlacialTundra, PrehistoricGameMode.TowerDefense);
            }

            Save.PrehistoricSaveManager.Instance?.AutoSaveCurrentRun(hasActiveRun: true);
            Audio.PrehistoricAudioManager.Instance?.PlayBgmForMode(PrehistoricGameMode.TowerDefense);
            ShowAnnouncement($"⚔️ ĐỢT {_CurrentWave}: HÃY ĐẶT THÊM THÁP VÀ BẤM 'BẮT ĐẦU ĐỢT' (SPACE)! 🛡️", 4.0f);
        }

        private IEnumerator TransitionToNextWaveRoutine()
        {
            yield return new WaitForSeconds(3.5f);
            ProceedToNextWave();
        }

        private void TriggerGameOver()
        {
            if (IsAssaultMode) return;
            SetPhase(PrehistoricWavePhase.GameOver);
            StopAllCoroutines();
            Audio.PrehistoricAudioManager.Instance?.PlayGameOver();

            // Khôi phục 100% máu nhà chính để khi người chơi chơi lại hoặc tiếp tục sẽ luôn bắt đầu nguyên vẹn
            _CurrentBaseHealth = _MaxBaseHealth;
            if (Unit.PrehistoricVillageBase.Instance != null)
            {
                Unit.PrehistoricVillageBase.Instance.RestoreBase(_MaxBaseHealth);
            }
            OnBaseHealthChanged?.Invoke(_CurrentBaseHealth, _MaxBaseHealth);

            Save.PrehistoricSaveManager.Instance?.AutoSaveCurrentRun(hasActiveRun: true);
            Save.PrehistoricSaveManager.Instance?.SaveDataToDisk();

            // Mở khóa con trỏ chuột để người chơi tương tác với menu
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            ShowAnnouncement("☠ THẤT THỦ! NGÔI LÀNG TIỀN SỬ ĐÃ BỊ PHÁ HỦY! ☠", 10.0f);
            Debug.LogWarning("<color=red>[Prehistoric TD]</color> GAME OVER! The village was destroyed by dinosaurs!");
            AI.PrehistoricNeuralDirector.Instance?.RecordWaveOutcome(false, 0f, 60f);
            OnGameOver?.Invoke();
        }

        private void TriggerVictory()
        {
            SetPhase(PrehistoricWavePhase.Victory);
            StopAllCoroutines();
            Audio.PrehistoricAudioManager.Instance?.PlayVictory();

            // Mở khóa bản đồ kế tiếp khi chiến thắng đợt 10
            if (Environment.PrehistoricMapManager.CurrentMap == Environment.PrehistoricMapType.AncientValley)
            {
                Save.PrehistoricSaveManager.Instance?.UnlockMap(Environment.PrehistoricMapType.VolcanicGorge, PrehistoricGameMode.TowerDefense);
            }
            else if (Environment.PrehistoricMapManager.CurrentMap == Environment.PrehistoricMapType.VolcanicGorge)
            {
                Save.PrehistoricSaveManager.Instance?.UnlockMap(Environment.PrehistoricMapType.GlacialTundra, PrehistoricGameMode.TowerDefense);
            }

            Save.PrehistoricSaveManager.Instance?.AutoSaveCurrentRun(hasActiveRun: false);
            Save.PrehistoricSaveManager.Instance?.SaveDataToDisk();

            // Mở khóa con trỏ chuột
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            ShowAnnouncement("🏆 CHIẾN THẮNG KHẢI HOÀN! BẠN ĐÃ BẢO VỆ NGÔI LÀNG THÀNH CÔNG! 🏆", 15.0f);
            Debug.Log("<color=green>[Prehistoric TD]</color> VICTORY! Boss T-Rex defeated!");
            AI.PrehistoricNeuralDirector.Instance?.RecordWaveOutcome(true, (float)_CurrentBaseHealth / _MaxBaseHealth, 60f);
            OnVictory?.Invoke();
        }

        private void SetPhase(PrehistoricWavePhase newPhase)
        {
            _CurrentPhase = newPhase;
            SyncWithLegacyRoundManager();
            OnPhaseChanged?.Invoke(_CurrentPhase);
        }

        private void SyncWithLegacyRoundManager()
        {
            if (RoundManager.Instance == null) return;

            GameState targetLegacyState = _CurrentPhase switch
            {
                PrehistoricWavePhase.BuildingPhase => GameState.Setup,
                PrehistoricWavePhase.TacticalCountdown => GameState.Setup,
                PrehistoricWavePhase.CombatPhase => GameState.Running,
                PrehistoricWavePhase.WaveCleared => GameState.Scoring,
                PrehistoricWavePhase.GameOver => GameState.GameOver,
                PrehistoricWavePhase.Victory => GameState.Victory,
                _ => GameState.Setup
            };

            // Safely set private State field via reflection if needed
            var stateProp = typeof(RoundManager).GetProperty("State");
            if (stateProp != null && stateProp.CanWrite)
            {
                stateProp.SetValue(RoundManager.Instance, targetLegacyState);
            }
            else
            {
                var field = typeof(RoundManager).GetField("_State", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (field != null)
                {
                    field.SetValue(RoundManager.Instance, targetLegacyState);
                }
            }
        }

        public void ClearAllActiveMonsters()
        {
            for (int i = ActiveMonsters.Count - 1; i >= 0; i--)
            {
                if (ActiveMonsters[i] != null)
                {
                    ActiveMonsters[i].OnDeath -= HandleMonsterDeath;
                    if (Utility.HealthBarCanvas.Instance != null) Utility.HealthBarCanvas.Instance.Unregister(ActiveMonsters[i]);
                    if (ActiveMonsters[i].gameObject != null)
                    {
                        ActiveMonsters[i].gameObject.SetActive(false);
                        Destroy(ActiveMonsters[i].gameObject);
                    }
                }
            }
            ActiveMonsters.Clear();

            // Quét dọn triệt để TOÀN BỘ Unit khủng long/quái vật kể cả inactive hoặc đang ngã chết (TUYỆT ĐỐI KHÔNG XÓA DEFENDER, TƯỜNG, THÁP HAY GHOST PREVIEW)
            var allUnits = FindObjectsByType<Unit.Unit>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var unit in allUnits)
            {
                if (unit == null || unit.gameObject == null) continue;

                // Bỏ qua các ghost unit đang preview đặt quân
                if (unit.transform.parent != null && unit.transform.parent.name.IndexOf("Visualization", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                string n = unit.gameObject.name.ToLowerInvariant();
                bool isMonster = (unit is Dino || unit is PrehistoricDinoBase || unit is RunnerDino || unit is FlyingUnit || unit is SiegeDino || unit is BossDino)
                    || n.Contains("dino") || n.Contains("raptor") || n.Contains("ankyl") || n.Contains("ptero") || n.Contains("trex") || n.Contains("t-rex");

                if (isMonster)
                {
                    unit.OnDeath -= HandleMonsterDeath;
                    if (Utility.HealthBarCanvas.Instance != null) Utility.HealthBarCanvas.Instance.Unregister(unit);
                    unit.gameObject.SetActive(false);
                    Destroy(unit.gameObject);
                }
            }

            _MonstersRemainingToSpawn = 0;
            MonstersAliveCount = 0;
            TotalMonstersInWave = 0;

            if (Utility.HealthBarCanvas.Instance != null)
            {
                Utility.HealthBarCanvas.Instance.ClearOrphaned();
            }
        }

        /// <summary>
        /// Dọn dẹp triệt để mọi vật thể rác còn sót lại sau mỗi ván chơi hoặc khi chuyển màn:
        /// 1. Tất cả đường đạn, vũ khí bay còn sót (Flying_Arrow, Flying_Spear, Giant_Spear, Flaming_Lava_Boulder, Tesla_Bolt...)
        /// 2. Toàn bộ khủng long/quái vật (kể cả inactive, disabled, đang ngã tumble)
        /// 3. Dọn dẹp các thanh máu mồ côi trên HealthBarCanvas
        /// 4. Xóa sạch bộ nhớ đột phá TacticalBreachMemory
        /// 5. Làm mới NavMesh để đảm bảo không còn lỗ thủng ảo do Obstacle cũ để lại
        /// </summary>
        public void CleanAllGameplayGarbage()
        {
            // 1. Quét dọn toàn bộ đường đạn và vũ khí bay còn lơ lửng trên scene
            string[] projectileNames = new string[]
            {
                "Flying_Arrow", "Flying_Spear", "Giant_Spear", "Flaming_Lava_Boulder", "Tesla_Bolt"
            };

            var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t == null) continue;
                string n = t.name;

                for (int j = 0; j < projectileNames.Length; j++)
                {
                    if (n.StartsWith(projectileNames[j], System.StringComparison.OrdinalIgnoreCase))
                    {
                        if (!n.Contains("Tower") && !n.Contains("Prefab") && t.GetComponent<Unit.Unit>() == null)
                        {
                            t.gameObject.SetActive(false);
                            Destroy(t.gameObject);
                            break;
                        }
                    }
                }
            }

            // 2. Xóa sạch toàn bộ khủng long/quái vật
            ClearAllActiveMonsters();

            // 3. Dọn dẹp thanh máu mồ côi
            if (Utility.HealthBarCanvas.Instance != null)
            {
                Utility.HealthBarCanvas.Instance.ClearOrphaned();
            }

            // 4. Xóa sạch bộ nhớ đột phá AI
            if (LlamAcademy.Dinos.AI.TacticalBreachMemory.Instance != null)
            {
                LlamAcademy.Dinos.AI.TacticalBreachMemory.Instance.ClearAll();
            }

            // 5. Cập nhật NavMesh
            if (NavMeshManager.Instance != null)
            {
                NavMeshManager.Instance.NavMeshUpdatedByObstacles();
            }
        }

        public bool IsActiveMonster(Unit.Unit unit)
        {
            if (unit == null) return false;
            return ActiveMonsters.Contains(unit);
        }

        public static int GetMonsterCountForWave(int wave)
        {
            switch (wave)
            {
                case 1: return 8;
                case 2: return 10;
                case 3: return 14;
                case 4: return 16;
                case 5: return 19;
                case 6: return 21;
                case 7: return 23;
                case 8: return 26; // có 1 Bạo Chúa T-Rex
                case 9: return 28; // có 1 Bạo Chúa T-Rex
                case 10: return 22; // ĐẠI CHIẾN: có 2 Bạo Chúa T-Rex
                default: return Mathf.Max(8, Mathf.RoundToInt((10 + wave * 4) * 0.6f));
            }
        }

        public static int GetTargetDefendersForWave(int wave)
        {
            // Quy định nghiêm ngặt 100% số lượng NPC theo mỗi màn (tăng số NPC theo yêu cầu người chơi):
            // Màn 1: 10 NPC (cũ: 6) | Màn 2: 13 NPC (cũ: 8) | Màn 3: 16 NPC (cũ: 10)
            // Màn 4: 19 NPC (cũ: 12) | Màn 5: 22 NPC (cũ: 14) | Màn 6: 25 NPC (cũ: 16)
            // Màn 7: 28 NPC (cũ: 18) | Màn 8: 31 NPC (cũ: 20) | Màn 9: 34 NPC (cũ: 22) | Màn 10+: 36 NPC (cũ: 24)
            return Mathf.Clamp(7 + wave * 3, 10, 36);
        }

        public void EnsureVillageDefendersActive()
        {
            if (PrehistoricGameModeManager.Instance == null || PrehistoricGameModeManager.Instance.CurrentMode == PrehistoricGameMode.TowerDefense)
            {
                // Ở chế độ Thủ Thành: Tuyệt đối không tự động sinh lính tự do trên cầu gỗ và sân làng!
                // Người chơi tự tay mua lính từ toolbar phím 5 nếu cần. Cầu gỗ phải hoàn toàn thông thoáng!
                var ai = LlamAcademy.Dinos.Enemy.EnemyAIController.Instance != null 
                    ? LlamAcademy.Dinos.Enemy.EnemyAIController.Instance 
                    : FindFirstObjectByType<LlamAcademy.Dinos.Enemy.EnemyAIController>();
                if (ai != null)
                {
                    ai.ClearAllDefenders(includePlayerPlaced: false);
                }
                return;
            }

            // Ở chế độ Công Thành (Dino Assault): Làng AI cần lính phòng thủ theo cấp độ màn
            var enemyAI = LlamAcademy.Dinos.Enemy.EnemyAIController.Instance != null 
                ? LlamAcademy.Dinos.Enemy.EnemyAIController.Instance 
                : FindFirstObjectByType<LlamAcademy.Dinos.Enemy.EnemyAIController>();
            if (enemyAI != null)
            {
                enemyAI.enabled = true;
                int assaultLvl = PrehistoricGameModeManager.Instance != null ? PrehistoricGameModeManager.Instance.AssaultLevel : _CurrentWave;
                int targetCount = GetTargetDefendersForWave(assaultLvl);
                enemyAI.ResetDefendersToExactCount(targetCount);
            }
        }

        /// <summary>
        /// Phục hồi và đảm bảo 2 chòi canh trên bờ tường thành (Village_Watchtower_Left & Right)
        /// luôn hiện diện nguyên vẹn 100%, renderers bật đầy đủ, máu tối đa (1200 HP) và gắn thanh máu chuẩn.
        /// </summary>
        public void EnsureVillageWatchtowers()
        {
            GameObject fortressRoot = GameObject.Find("Village_Fortress_Wall");
            Transform parentTransform = fortressRoot != null ? fortressRoot.transform : null;

            // 1. Chòi Cung Thủ Bên Trái (Front Left Flank: X = -6.0f, Y = 0f, Z = -5.5f)
            EnsureSingleWatchtower("Village_Watchtower_Left", new Vector3(-6.0f, 0f, -5.5f), Quaternion.Euler(0f, 15f, 0f), parentTransform);

            // 2. Chòi Cung Thủ Bên Phải (Front Right Flank: X = 1.6f, Y = 0f, Z = -5.5f)
            EnsureSingleWatchtower("Village_Watchtower_Right", new Vector3(1.6f, 0f, -5.5f), Quaternion.Euler(0f, -15f, 0f), parentTransform);
        }

        private void EnsureSingleWatchtower(string wtName, Vector3 defaultPos, Quaternion defaultRot, Transform parent)
        {
            GameObject wtObj = GameObject.Find(wtName);
            if (wtObj == null && parent != null)
            {
                Transform foundChild = parent.Find(wtName);
                if (foundChild != null) wtObj = foundChild.gameObject;
            }

            if (wtObj == null)
            {
                var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var t in allTransforms)
                {
                    if (t != null && t.gameObject.name == wtName)
                    {
                        wtObj = t.gameObject;
                        break;
                    }
                }
            }

            if (wtObj == null)
            {
                GameObject wtPrefab = Resources.Load<GameObject>("Prefabs/Prehistoric/Prefab_Watchtower");
                if (wtPrefab == null) wtPrefab = Resources.Load<GameObject>("Prefab_Watchtower");
                if (wtPrefab != null)
                {
                    wtObj = Instantiate(wtPrefab, defaultPos, defaultRot, parent);
                    wtObj.name = wtName;
                }
            }

            if (wtObj != null)
            {
                wtObj.SetActive(true);
                if (wtObj.TryGetComponent(out Unit.Wall strayWall))
                {
                    if (HealthBarCanvas.HasInstance) HealthBarCanvas.Instance.Unregister(strayWall);
                    Destroy(strayWall);
                }

                Bounds rendBounds = new Bounds();
                bool hasVisibleRenderer = false;
                foreach (var r in wtObj.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    r.enabled = true;
                    if (r is ParticleSystemRenderer || r is TrailRenderer) continue;
                    if (!hasVisibleRenderer) { rendBounds = r.bounds; hasVisibleRenderer = true; }
                    else rendBounds.Encapsulate(r.bounds);
                }

                if (!hasVisibleRenderer)
                {
                    foreach (var c in wtObj.GetComponentsInChildren<Collider>(true)) if (c != null) c.enabled = false;
                    foreach (var o in wtObj.GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>(true))
                    {
                        if (o != null) { o.carving = false; o.enabled = false; }
                    }
                    return;
                }

                // Nếu model con của chòi canh bị kéo lệch xa khỏi root (> 3.5m), đưa root về đúng tâm hình ảnh
                // để triệt tiêu collider & NavMeshObstacle tàng hình đứng chắn giữa hàng rào trung lộ!
                Vector2 rootXZ = new Vector2(wtObj.transform.position.x, wtObj.transform.position.z);
                Vector2 meshXZ = new Vector2(rendBounds.center.x, rendBounds.center.z);
                if (Vector2.Distance(rootXZ, meshXZ) > 3.5f)
                {
                    Vector3 delta = new Vector3(rendBounds.center.x - wtObj.transform.position.x, 0f, rendBounds.center.z - wtObj.transform.position.z);
                    int childCount = wtObj.transform.childCount;
                    Vector3[] savedChildWorldPos = new Vector3[childCount];
                    for (int ci = 0; ci < childCount; ci++) savedChildWorldPos[ci] = wtObj.transform.GetChild(ci).position;
                    wtObj.transform.position += delta;
                    for (int ci = 0; ci < childCount; ci++) wtObj.transform.GetChild(ci).position = savedChildWorldPos[ci];
                }

                foreach (var c in wtObj.GetComponentsInChildren<Collider>(true)) if (c != null) c.enabled = true;
                if (wtObj.TryGetComponent(out BoxCollider wtCol))
                {
                    wtCol.size = new Vector3(2.6f, 5.8f, 2.6f);
                    wtCol.center = new Vector3(0f, 2.9f, 0f);
                }

                if (wtObj.TryGetComponent(out Unit.Unit u))
                {
                    if (u.MaxHealth <= 0) u.MaxHealth = 1200;
                    u.Health = u.MaxHealth;
                    u.EnsureHealthBarAttached();
                }

                var obs = wtObj.GetComponent<UnityEngine.AI.NavMeshObstacle>();
                if (obs == null) obs = wtObj.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                obs.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
                obs.size = new Vector3(2.6f, 5.8f, 2.6f);
                obs.center = new Vector3(0f, 2.9f, 0f);
                obs.carving = true;
                obs.enabled = true;
            }
        }

        public void CleanupVillageWatchtowers()
        {
            EnsureVillageWatchtowers();
        }

        public void EnsureVillageFortressWallActive()
        {
            EnsureScenicFortressWalkways();
            EnsureVillageWatchtowers();
            DeactivateDefaultSceneBarricades();
        }

        /// <summary>
        /// Tự động quét và kích hoạt toàn bộ các tường chắn / barricade mà người chơi tự đặt thêm vào map trong Editor.
        /// Đảm bảo đầy đủ BoxCollider, NavMeshObstacle (Carving = true) và Component Wall để khủng long không thể đi xuyên qua.
        /// </summary>
        public void ConfigureAllCustomBarricades()
        {
            // Dọn dẹp component Wall/NavMeshObstacle/BoxCollider nếu vô tình bị gán trên các container nhóm cha
            string[] containerNames = new string[] {
                "Village_Fortress_Wall", "Left_Wing_Wall", "Right_Wing_Wall", "Right_Flank_Wall",
                "Gate_Complex", "Gate_Entryway"
            };
            foreach (var cName in containerNames)
            {
                GameObject cObj = GameObject.Find(cName);
                if (cObj != null)
                {
                    if (cObj.TryGetComponent(out Unit.Wall errW)) Destroy(errW);
                    if (cObj.TryGetComponent(out BoxCollider errB)) Destroy(errB);
                    if (cObj.TryGetComponent(out UnityEngine.AI.NavMeshObstacle errO)) Destroy(errO);
                }
            }

            var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var barricadeSO = Resources.Load<Config.TowerSO>("Config/Prehistoric/Tower_Barricade");
            if (barricadeSO == null) barricadeSO = Resources.Load<Config.TowerSO>("Tower_Barricade");

            int count = 0;
            foreach (Transform t in allTransforms)
            {
                if (t == null) continue;
                string n = t.gameObject.name.ToLower();

                // Bỏ qua nếu là đối tượng tuyến 2 (Big Tower / Arch Entry) để EnsureVillageInteriorDefenses xử lý riêng
                if (n.Contains("big tower") || n.Contains("arch entry"))
                {
                    continue;
                }

                // 1. Bỏ qua các container rỗng hoặc đối tượng hệ thống không phải tường, và TUYỆT ĐỐI không biến cầu/đường đi thành tường
                if (n == "gate_complex" || n == "village_fortress_wall" || n == "left_wing_wall" || n == "right_wing_wall" || n == "right_flank_wall" ||
                    n.Contains("bridge") || (n.Contains("plank") && !n.Contains("defenses")) || n.Contains("road") || n.Contains("path") || n.Contains("walkway") ||
                    n.Contains("floor") || n.Contains("ground") || n.Contains("watchtower") ||
                    n.Contains("camera") || n.Contains("light") || n.Contains("spawn") ||
                    n.Contains("system") || n.Contains("event") || n.Contains("healthbar") ||
                    n.Contains("canvas") || n.Contains("ui") || n.Contains("dino") ||
                    n.Contains("player") || n.Contains("projectile") || n.Contains("trap") ||
                    n.Contains("pot") || n.Contains("vase") || n.Contains("flag") ||
                    n.Contains("egg") || n.Contains("skull") || n.Contains("spine") ||
                    n.Contains("totem") || n.Contains("hut") || n.Contains("mountain") ||
                    n.Contains("torch") || n.Contains("ramp") || n.Contains("particle") ||
                    n.Contains("look target") || n.Contains("navmesh") || n.Contains("vegetation") ||
                    n.Contains("overhead") || n.Contains("gap"))
                {
                    continue;
                }

                // 2. Bỏ qua nếu object là node con bên trong bất kỳ đối tượng Wall nào khác
                Unit.Wall parentWall = t.GetComponentInParent<Unit.Wall>(true);
                if (parentWall != null && parentWall.gameObject != t.gameObject)
                {
                    if (t.TryGetComponent(out Unit.Wall errWall)) Destroy(errWall);
                    if (t.TryGetComponent(out UnityEngine.AI.NavMeshObstacle errObs)) Destroy(errObs);
                    continue;
                }

                // 3. Nhận diện các object rào chắn, tường thành thực sự (kể cả hàng rào sườn phải Plank_Defenses)
                bool hasWallTag = false;
                try { hasWallTag = t.CompareTag("Wall") || t.CompareTag("Obstacle"); } catch {}

                bool isWallCandidate = (n.Contains("barricade") || n.Contains("palisade") || n.Contains("fence") ||
                                       n.Contains("wooden__barricade") || n.Contains("wooden_barricade") ||
                                       n.Contains("plank_defenses") ||
                                       (n.Contains("wall") && !n.Contains("arch entry")) ||
                                       hasWallTag ||
                                       (t.GetComponent<Unit.Wall>() != null && !n.Contains("bridge") && (!n.Contains("plank") || n.Contains("defenses"))))
                                       && !n.Contains("big tower") && !n.Contains("arch entry");

                if (!isWallCandidate) continue;

                GameObject go = t.gameObject;

                // Chỉ cấu hình cho các tường do người chơi xây đặt trong trận (các bản Clone)
                // Các tường mặc định của cảnh đã bị xóa/tắt để quái không đi xuyên tường
                if (!go.name.Contains("(Clone)"))
                {
                    continue;
                }

                // 4. Tính toán bounds chính xác từ Renderer / Collider của go và các con cháu của nó
                Bounds combinedBounds = new Bounds();
                bool hasBounds = false;

                Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
                foreach (var r in renderers)
                {
                    if (r == null || !r.enabled) continue;
                    if (r is ParticleSystemRenderer || r is TrailRenderer) continue;
                    if (!hasBounds)
                    {
                        combinedBounds = r.bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        combinedBounds.Encapsulate(r.bounds);
                    }
                }

                if (!hasBounds)
                {
                    Collider[] childCols = go.GetComponentsInChildren<Collider>(true);
                    foreach (var c in childCols)
                    {
                        if (c == null || !c.enabled || (c is BoxCollider bc && bc.gameObject == go)) continue;
                        if (!hasBounds)
                        {
                            combinedBounds = c.bounds;
                            hasBounds = true;
                        }
                        else
                        {
                            combinedBounds.Encapsulate(c.bounds);
                        }
                    }
                }

                // Nếu không có renderer lẫn collider thì bỏ qua (node rỗng)
                if (!hasBounds && !go.TryGetComponent(out MeshFilter _)) continue;

                Vector3 localCenter;
                Vector3 localSize;

                if (hasBounds)
                {
                    localCenter = go.transform.InverseTransformPoint(combinedBounds.center);
                    Vector3 worldSize = combinedBounds.size;
                    Vector3 lossy = go.transform.lossyScale;

                    float absX = Mathf.Abs(lossy.x) > 0.0001f ? Mathf.Abs(lossy.x) : 1f;
                    float absY = Mathf.Abs(lossy.y) > 0.0001f ? Mathf.Abs(lossy.y) : 1f;
                    float absZ = Mathf.Abs(lossy.z) > 0.0001f ? Mathf.Abs(lossy.z) : 1f;

                    float lx = Mathf.Max(0.5f, worldSize.x / absX);
                    float ly = Mathf.Max(1.0f, worldSize.y / absY);
                    float lz = Mathf.Max(0.5f, worldSize.z / absZ);

                    // Đảm bảo độ dày tối thiểu 1.0m trong world space ở trục mỏng nhất để không bị lọt xuyên tường
                    if (lx * absX < 1.0f && lz * absZ >= lx * absX)
                    {
                        lx = 1.0f / absX;
                    }
                    else if (lz * absZ < 1.0f)
                    {
                        lz = 1.0f / absZ;
                    }

                    localSize = new Vector3(lx, ly, lz);
                }
                else
                {
                    if (go.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
                    {
                        localCenter = mf.sharedMesh.bounds.center;
                        localSize = mf.sharedMesh.bounds.size;
                    }
                    else
                    {
                        localCenter = new Vector3(0f, 1f, 0f);
                        localSize = new Vector3(3f, 2f, 1.2f);
                    }
                }

                // 5. Vô hiệu hóa triệt để mọi NavMeshLink trên bức tường này để khủng long không thể đi tắt/nhảy xuyên qua
                var links = go.GetComponentsInChildren<Unity.AI.Navigation.NavMeshLink>(true);
                foreach (var link in links)
                {
                    if (link != null) link.enabled = false;
                }

                // 6. BoxCollider bao phủ toàn bộ bề mặt rào chắn / tường (bảo tồn nguyên vẹn cấu trúc nếu collider đã tồn tại)
                if (!go.TryGetComponent(out BoxCollider col))
                {
                    col = go.AddComponent<BoxCollider>();
                    col.center = localCenter;
                    col.size = localSize;
                }
                else if (col.size.sqrMagnitude < 0.01f)
                {
                    col.center = localCenter;
                    col.size = localSize;
                }
                col.enabled = true;

                // 7. NavMeshObstacle Carving được bật tức thì (carveOnlyStationary = false)
                // để NavMeshAgent của khủng long lập tức coi đây là chướng ngại vật cản tuyệt đối không thể đi xuyên qua
                if (!go.TryGetComponent(out UnityEngine.AI.NavMeshObstacle obs))
                {
                    obs = go.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                    obs.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
                    obs.center = col.center;
                    obs.size = col.size;
                }
                else if (obs.size.sqrMagnitude < 0.01f)
                {
                    obs.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
                    obs.center = col.center;
                    obs.size = col.size;
                }
                obs.carving = true;
                obs.carveOnlyStationary = false;
                obs.enabled = true;

                // 8. Đảm bảo có Component Wall (Unit) với lượng máu cọc gỗ gấp đôi (900 HP)
                if (!go.TryGetComponent(out Unit.Wall wall))
                {
                    wall = go.AddComponent<Unit.Wall>();
                }
                if (wall.MaxHealth <= 0 || wall.MaxHealth == 450 || wall.MaxHealth == 250)
                {
                    wall.MaxHealth = 900;
                    wall.Health = 900;
                }
                if (barricadeSO != null && wall.UnitType == null)
                {
                    wall.UnitType = barricadeSO;
                }
                wall.EnsureHealthBarAttached();
                count++;
            }

            if (count > 0)
            {
                Debug.Log($"<color=green>[Prehistoric TD]</color> Đã tích hợp thành công {count} bức tường chắn/pháo đài/rào chắn vào hệ thống phòng thủ & NavMesh cản quái!");
            }
        }

        /// <summary>
        /// Cấu hình tuyến phòng thủ thứ 2 của làng: Các cổng vòm (Arch Entry Wall) và chòi bộ lạc trung tâm (Big Tower with Platform).
        /// 1. Vòm cổng Arch Entry Wall: Tắt convex collider đang bịt kín vòm, thêm BoxCollider ở 2 cột trụ và sàn đi bộ trên cao,
        ///    để vòm cổng ở giữa rộng 5.4m hoàn toàn thông thoáng cho khủng long chạy thẳng vào làng mà không bị kẹt vô hình.
        /// 2. Gán Wall component (HP) cho Arch Entry và Big Tower để nếu quái húc trực diện thì có thể tấn công và phá hủy được.
        /// 3. Bỏ qua va chạm vật lý giữa khủng long và khủng long (Layer 8) để quái không bị chèn ép nêm chặt lẫn nhau.
        /// </summary>
        public void EnsureVillageInteriorDefenses()
        {
            Physics.IgnoreLayerCollision(8, 8, true);
            EnsureScenicFortressWalkways();
            EnsureVillageBridgesDestructible();
            if (IsAssaultMode)
            {
                EnsureRightFlankBarricades();
            }
        }

        private static BoxCollider EnsureBoxCollider(GameObject go, Vector3 size, Vector3 center)
        {
            if (!go.TryGetComponent(out BoxCollider col)) col = go.AddComponent<BoxCollider>();
            col.size = size;
            col.center = center;
            return col;
        }

        private static NavMeshObstacle EnsureNavMeshObstacle(GameObject go, Vector3 size, Vector3 center)
        {
            if (!go.TryGetComponent(out NavMeshObstacle obs)) obs = go.AddComponent<NavMeshObstacle>();
            obs.shape = NavMeshObstacleShape.Box;
            obs.size = size;
            obs.center = center;
            obs.carving = true;
            obs.carveOnlyStationary = true;
            return obs;
        }

        public void ResetPlayerAndCameraPosition()
        {
            if (Camera.main != null && _InitialCameraPos != Vector3.zero)
            {
                Camera.main.transform.position = _InitialCameraPos;
                Camera.main.transform.rotation = _InitialCameraRot;
            }

            if (_PlayerObj != null && _InitialPlayerPos != Vector3.zero)
            {
                _PlayerObj.transform.position = _InitialPlayerPos;
                _PlayerObj.transform.rotation = _InitialPlayerRot;
            }
        }

        /// <summary>
        /// Thoát game hoàn toàn (Dừng PlayMode trong Editor hoặc tắt ứng dụng trong bản build).
        /// </summary>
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

        /// <summary>
        /// Reset và khôi phục toàn bộ ngôi làng:
        /// - Tường thành, rào chắn, chướng ngại vật (FullRestore)
        /// - Xóa bộ nhớ đột phá TacticalBreachMemory của khủng long
        /// - Cập nhật NavMesh
        /// - Căn cứ Làng (Base HP)
        /// - Làm mới và hồi sinh toàn bộ NPC dân làng / chiến binh bảo vệ làng
        /// - Nếu keepPlayerTowers = false: dọn tháp đã đặt và reset vàng về 500
        /// - Nếu keepPlayerTowers = true: hồi đầy 100% máu cho các tháp phòng thủ hiện có
        /// </summary>
        /// <summary>
        /// Dọn sạch thanh máu của tất cả các công trình cảnh quan map (chòi, lều, cọc rào cảnh) trong chế độ Thủ Thành,
        /// để tránh thanh máu ma xuất hiện lơ lửng trên màn hình (đặc biệt là góc trên bên phải dưới Mini-map).
        /// </summary>
        public void CleanAllScenicWallHealthBars()
        {
            if (Utility.HealthBarCanvas.HasInstance)
            {
                Utility.HealthBarCanvas.Instance.ClearOrphaned();
            }
        }

        /// <summary>
        /// Dọn dẹp triệt để 100% mọi công trình, tháp bắn, bẫy, rào gỗ do người chơi đặt và toàn bộ NPC lính chiến binh
        /// để đảm bảo khi chơi lại, tải màn, chọn đợt hoặc thử lại thì bản đồ hoàn toàn sạch tinh khôi.
        /// </summary>
        public void ClearAllPlayerPlacedObjectsAndDefenders()
        {
            // 1. Dọn dẹp triệt để các tháp và bẫy trong danh sách quản lý của TowerPlacer
            if (Player.TowerPlacer.Instance != null)
            {
                Player.TowerPlacer.Instance.ClearAllPlacedTowers();
            }

            // 2. Dọn sạch container [Player_Placed_Towers] nếu còn sót
            GameObject container = GameObject.Find("[Player_Placed_Towers]");
            if (container != null)
            {
                for (int i = container.transform.childCount - 1; i >= 0; i--)
                {
                    Transform child = container.transform.GetChild(i);
                    if (child != null)
                    {
                        if (child.TryGetComponent(out Unit.Unit u) && Utility.HealthBarCanvas.HasInstance)
                        {
                            Utility.HealthBarCanvas.Instance.Unregister(u);
                        }
                        DestroyImmediate(child.gameObject);
                    }
                }
            }

            // 3. Quét dọn toàn bộ các object có gắn PlayerPlacedTowerMarker nếu còn sót
            var markers = FindObjectsByType<Player.PlayerPlacedTowerMarker>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var marker in markers)
            {
                if (marker != null && marker.gameObject != null)
                {
                    if (marker.transform.parent != null && marker.transform.parent.name.Contains("Fortress")) continue;
                    if (marker.name.Contains("Village_")) continue;
                    if (marker.TryGetComponent(out Unit.Unit u) && Utility.HealthBarCanvas.HasInstance)
                    {
                        Utility.HealthBarCanvas.Instance.Unregister(u);
                    }
                    DestroyImmediate(marker.gameObject);
                }
            }

            // 4. Quét dọn mọi Unit do người chơi đặt (Clone / Defender) - bảo tồn các cấu trúc làng mặc định
            var allUnits = FindObjectsByType<Unit.Unit>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var u in allUnits)
            {
                if (u == null || u.gameObject == null) continue;
                if (u is Unit.PrehistoricDinoBase || u is Unit.Dino || u is Unit.FlyingUnit) continue;
                if (u is Unit.PrehistoricVillageBase) continue;
                string goName = u.gameObject.name;
                if (goName.Contains("Village_Watchtower") || goName.Contains("Village_Left") || goName.Contains("Village_Right")) continue;

                bool isClone = goName.Contains("(Clone)");
                bool isPlayerPlaced = u.GetComponent<Player.PlayerPlacedTowerMarker>() != null;
                bool isUnderContainer = container != null && u.transform.IsChildOf(container.transform);
                bool isDefender = (u is Enemy.Defender);

                if (isClone || isPlayerPlaced || isUnderContainer || isDefender)
                {
                    if (Utility.HealthBarCanvas.HasInstance)
                    {
                        Utility.HealthBarCanvas.Instance.Unregister(u);
                    }
                    DestroyImmediate(u.gameObject);
                }
            }

            // 5. Dọn sạch toàn bộ NPC Defender bằng EnemyAIController
            var enemyAI = Enemy.EnemyAIController.Instance != null 
                ? Enemy.EnemyAIController.Instance 
                : FindFirstObjectByType<Enemy.EnemyAIController>();
            if (enemyAI != null)
            {
                enemyAI.ClearAllDefenders(includePlayerPlaced: true);
            }

            // 6. Reset vàng và giải phóng lựa chọn tháp
            if (Player.TowerPlacer.Instance != null)
            {
                int waveGold = GetDefenseStartingGoldForWave(_CurrentWave);
                Player.TowerPlacer.Instance.ResetGoldToDefault(waveGold);
                Player.TowerPlacer.Instance.DeselectTower();
            }

            // 7. Cập nhật trường đe dọa và xóa sạch thanh máu mồ côi
            AI.ThreatAwarePathfinding.Instance?.RecalculateThreatField();
            if (Utility.HealthBarCanvas.HasInstance)
            {
                Utility.HealthBarCanvas.Instance.ClearOrphaned();
            }
        }

        public void ResetEntireVillage(bool keepPlayerTowers = true)
        {
            LocateBaseTarget();
            EnsureSpawnPoints();
            LoadDinoPrefabsIfNull();

            // Nếu không giữ lại tháp người chơi (chơi lại, tải màn mới, thử lại), dọn sạch 100% tháp & NPC TRƯỚC TIÊN
            if (!keepPlayerTowers)
            {
                ClearAllPlayerPlacedObjectsAndDefenders();
            }

            CleanupInvisibleAndStrayObjects();
            DeactivateDefaultSceneBarricades();

            bool isTowerDefense = (PrehistoricGameModeManager.Instance == null || 
                                   PrehistoricGameModeManager.Instance.CurrentMode == PrehistoricGameMode.TowerDefense);

            // Đảm bảo vô hiệu hóa triệt để tường mặc định của cảnh (để quái không đi xuyên tường)
            DeactivateDefaultSceneBarricades();

            // Đảm bảo cấu hình va chạm và chướng ngại vật cho tường người chơi đặt
            // Phục hồi và làm mới rào gỗ: chế độ Thủ Thành luôn xóa sạch hàng rào gỗ mặc định, chế độ Công Thành kích hoạt đầy đủ
            if (isTowerDefense)
            {
                RemoveAllVillageFrontBarricades();
            }
            else
            {
                RestoreAllVillageBarricades();
            }

            // Đảm bảo cấu hình va chạm, máu, thanh máu và NavMeshObstacle cho toàn bộ công trình làng (Chòi, Lều, Cầu) & tường người chơi đặt
            ConfigureAllVillageFortifications(_CurrentWave);
            ConfigureAllCustomBarricades();
            EnsureScenicFortressWalkways();
            EnsureVillageBridgesDestructible();

            // Phục hồi và đảm bảo 2 chòi canh trên bờ tường thành (Village_Watchtower_Left & Right)
            EnsureVillageWatchtowers();
            EnsureScenicBridgeWatchtowers();

            // 1. Phục hồi 100% TOÀN BỘ tường, cổng, cầu gỗ, rào chắn còn tồn tại (cả Scene lẫn Clone nếu keepPlayerTowers)
            bool hasCustomPerimeter = FindCustomPerimeterWall() != null;
            var allWalls = FindObjectsByType<Unit.Wall>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var wall in allWalls)
            {
                if (wall == null) continue;
                bool isClone = wall.gameObject.name.Contains("(Clone)");
                if (!keepPlayerTowers && isClone) continue;

                // Tuyệt đối KHÔNG hồi sinh các rào gỗ cũ đã bị xóa/tắt, hoặc hàng rào mặc định ở chế độ Thủ Thành
                if (IsObsoleteFortressGroupOrChild(wall.transform) && (hasCustomPerimeter || isTowerDefense)) continue;
                if (isTowerDefense && !isClone && IsDefaultFenceOrBarricade(wall.transform)) continue;

                wall.FullRestore();
                if (wall.ActiveHealthBar != null)
                {
                    wall.ActiveHealthBar.gameObject.SetActive(true);
                    wall.ActiveHealthBar.SetProgress(1.0f);
                }
            }

            // 1.1. Phục hồi 100% TOÀN BỘ Units phòng thủ của làng và người chơi (chòi canh, pháo đài bastion, tháp, căn cứ)
            var allUnits = FindObjectsByType<Unit.Unit>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var u in allUnits)
            {
                if (u == null) continue;
                if (u is Unit.PrehistoricDinoBase || u is Unit.Dino || u is Unit.FlyingUnit) continue;
                if (u is Unit.Wall) continue; // Đã xử lý ở allWalls
                bool isClone = u.gameObject.name.Contains("(Clone)");
                if (!keepPlayerTowers && isClone) continue;
                if (IsObsoleteFortressGroupOrChild(u.transform) && (hasCustomPerimeter || isTowerDefense)) continue;
                if (isTowerDefense && !isClone && IsDefaultFenceOrBarricade(u.transform)) continue;

                if (u.MaxHealth <= 0)
                {
                    if (u.gameObject.name.Contains("Watchtower")) u.MaxHealth = 1200;
                    else if (u.gameObject.name.Contains("Bastion")) u.MaxHealth = 2000;
                    else u.MaxHealth = 1000;
                }

                u.Health = u.MaxHealth;
                u.gameObject.SetActive(true);
                foreach (var r in u.GetComponentsInChildren<Renderer>(true)) if (r != null) r.enabled = true;
                foreach (var c in u.GetComponentsInChildren<Collider>(true)) if (c != null) c.enabled = true;

                u.EnsureHealthBarAttached();
                if (u.ActiveHealthBar != null)
                {
                    u.ActiveHealthBar.gameObject.SetActive(true);
                    u.ActiveHealthBar.SetProgress(1.0f);
                }
            }

            // 2. Xóa sạch bộ nhớ đột phá (Tactical Breach Memory) của AI khủng long
            if (LlamAcademy.Dinos.AI.TacticalBreachMemory.Instance != null)
            {
                LlamAcademy.Dinos.AI.TacticalBreachMemory.Instance.ClearAll();
            }

            // 3. Cập nhật NavMesh sau khi toàn bộ tường và chướng ngại vật được khôi phục
            if (NavMeshManager.Instance != null)
            {
                NavMeshManager.Instance.NavMeshUpdatedByObstacles();
                NavMeshManager.Instance.RecalculateTriangulation(false);
            }

            // 4. Hồi phục 100% Căn Cứ Làng (Base HP)
            _CurrentBaseHealth = _MaxBaseHealth;
            if (Unit.PrehistoricVillageBase.Instance != null)
            {
                Unit.PrehistoricVillageBase.Instance.RestoreBase(_MaxBaseHealth);
            }
            OnBaseHealthChanged?.Invoke(_CurrentBaseHealth, _MaxBaseHealth);

            // 5. Xử lý các công trình phòng thủ của người chơi:
            if (!keepPlayerTowers)
            {
                // Xóa bỏ tất cả các vật thể người chơi đã đặt (tháp, bẫy, NPC warrior) và reset vàng theo màn hiện tại
                if (TowerPlacer.Instance != null)
                {
                    TowerPlacer.Instance.ClearAllPlacedTowers();
                    int waveGold = GetDefenseStartingGoldForWave(_CurrentWave);
                    TowerPlacer.Instance.ResetGoldToDefault(waveGold);
                    TowerPlacer.Instance.DeselectTower();
                }
            }

            // 6. Xử lý NPC Chiến binh phòng thủ làng:
            var enemyAI = LlamAcademy.Dinos.Enemy.EnemyAIController.Instance != null 
                ? LlamAcademy.Dinos.Enemy.EnemyAIController.Instance 
                : FindFirstObjectByType<LlamAcademy.Dinos.Enemy.EnemyAIController>();

            if (isTowerDefense)
            {
                // Ở chế độ Thủ Thành: DỌN SẠCH TOÀN BỘ NPC CHIẾN BINH TỰ DO!
                // Tuyệt đối không sinh lính tự động dồn cục trên cầu gỗ!
                // Người chơi tự mua lính phòng thủ (Tribal Warrior 45g) từ Toolbar nếu muốn!
                if (enemyAI != null)
                {
                    enemyAI.ClearAllDefenders(includePlayerPlaced: !keepPlayerTowers);
                }
            }
            else
            {
                // Ở chế độ Công Thành (Dino Assault): Làng AI sinh số lượng lính phòng thủ theo cấp độ màn
                if (enemyAI != null)
                {
                    enemyAI.enabled = true;
                    int assaultLvl = PrehistoricGameModeManager.Instance != null ? PrehistoricGameModeManager.Instance.AssaultLevel : _CurrentWave;
                    int defenderCount = GetTargetDefendersForWave(assaultLvl);
                    enemyAI.ResetDefendersToExactCount(defenderCount);
                }
            }

            // 7. Dọn sạch các thanh máu rác/mồ côi nếu có trên màn hình
            if (Utility.HealthBarCanvas.HasInstance)
            {
                Utility.HealthBarCanvas.Instance.ClearOrphaned();
            }

            Debug.Log($"<color=green>[Prehistoric TD]</color> Đã thiết lập lại (Reset) 100% ngôi làng cho Màn {_CurrentWave}: Mode={(isTowerDefense ? "Thủ Thành" : "Công Thành")}, Căn cứ ({_CurrentBaseHealth} HP)!");
        }

        public void FullResetGame()
        {
            Time.timeScale = 1.0f;

            // 1. Dừng mọi tiến trình Coroutine sinh quái
            if (WaveSpawnRoutine != null)
            {
                StopCoroutine(WaveSpawnRoutine);
                WaveSpawnRoutine = null;
            }
            StopAllCoroutines();

            // 2. Dọn sạch 100% khủng long trên toàn bộ bản đồ
            CleanAllGameplayGarbage();
            PrehistoricDinoBase.ClearClipsCache();

            // 3. Đặt lại Đợt chơi về Màn 1
            _CurrentWave = 1;

            // 4. Đồng bộ với RoundManager TRƯỚC KHI reset làng để dọn dẹp state và hủy các Invoke cũ
            if (RoundManager.Instance != null)
            {
                RoundManager.Instance.ResetRoundToStart();
                RoundManager.Instance.State = GameState.Setup;
            }

            // 5. Chơi lại từ đầu: Reset toàn bộ và chơi từ màn 1 (xóa vật thể người chơi đặt, 500 vàng, không lính rác)
            ResetEntireVillage(keepPlayerTowers: false);

            // 6. Đặt lại trạng thái về Pha Xây Dựng (Building Phase)
            SetPhase(PrehistoricWavePhase.BuildingPhase);

            // 7. Đặt lại vị trí ban đầu của Camera và Nhân vật (Bảo tồn chế độ AR nếu đang bật)
            if (AR.ARTabletopController.Instance != null && AR.ARTabletopController.Instance.IsARModeActive)
            {
                AR.ARTabletopController.Instance.RefreshARState();
            }
            else
            {
                ResetPlayerAndCameraPosition();
                if (CameraControl.Instance != null)
                {
                    CameraControl.Instance.SetPerspective(CameraPerspective.Rear_TowerDefense);
                    CameraControl.Instance.ResetToCenter();
                }
            }

            ShowAnnouncement("⚔ CHƠI LẠI TỪ ĐẦU (MÀN 1)! HÃY XÂY DỰNG LẠI PHÒNG TUYẾN! ⚔", 4.0f);
            Save.PrehistoricSaveManager.Instance?.AutoSaveCurrentRun(hasActiveRun: true);
        }

        public void RetryCurrentWave()
        {
            Time.timeScale = 1.0f;

            if (WaveSpawnRoutine != null)
            {
                StopCoroutine(WaveSpawnRoutine);
                WaveSpawnRoutine = null;
            }
            StopAllCoroutines();

            CleanAllGameplayGarbage();
            PrehistoricDinoBase.ClearClipsCache();

            // Đồng bộ với RoundManager TRƯỚC KHI reset làng
            if (RoundManager.Instance != null)
            {
                RoundManager.Instance.SetCurrentRound(_CurrentWave);
                RoundManager.Instance.State = GameState.Setup;
            }

            // Chơi lại màn X: Reset hoàn toàn theo màn (xóa quái, xóa tháp cũ, xóa lính rác, reset vàng chuẩn cho màn X)
            ResetEntireVillage(keepPlayerTowers: false);

            if (Utility.HealthBarCanvas.HasInstance)
            {
                Utility.HealthBarCanvas.Instance.ClearOrphaned();
            }

            SetPhase(PrehistoricWavePhase.BuildingPhase);

            if (AR.ARTabletopController.Instance != null && AR.ARTabletopController.Instance.IsARModeActive)
            {
                AR.ARTabletopController.Instance.RefreshARState();
            }
            else
            {
                ResetPlayerAndCameraPosition();
                if (CameraControl.Instance != null)
                {
                    CameraControl.Instance.SetPerspective(CameraPerspective.Rear_TowerDefense);
                    CameraControl.Instance.ResetToCenter();
                }
            }

            // Tự động lưu tiến trình chuẩn bị cho Đợt _CurrentWave (luôn giữ đúng đợt hiện tại, không lùi đợt)
            Save.PrehistoricSaveManager.Instance?.AutoSaveCurrentRun(hasActiveRun: true);

            int waveGold = GetDefenseStartingGoldForWave(_CurrentWave);
            ShowAnnouncement($"🔄 ĐÃ RESET HOÀN TOÀN MÀN {_CurrentWave}! BẠN CÓ {waveGold}g ĐỂ DÀN TRẬN MỚI! BẤM SPACE ĐỂ BẮT ĐẦU! ⚔", 4.0f);
        }

        public void RestartGame()
        {
            FullResetGame();
        }

        public void StartNewDefenseGameFromMenu()
        {
            _InitializedFromMenuOrSave = true;
            if (PrehistoricGameModeManager.Instance != null)
            {
                PrehistoricGameModeManager.Instance.SetGameMode(PrehistoricGameMode.TowerDefense);
            }

            LocateBaseTarget();
            EnsureSpawnPoints();
            LoadDinoPrefabsIfNull();

            FullResetGame();

            if (Save.PrehistoricSaveManager.Instance != null)
            {
                var prof = Save.PrehistoricSaveManager.Instance.GetDefenseProfile(Environment.PrehistoricMapManager.CurrentMap);
                if (prof != null)
                {
                    prof.CurrentWave = 1;
                    prof.Gold = GetDefenseStartingGoldForWave(1);
                    prof.BaseHealth = _MaxBaseHealth;
                    prof.HasActiveRun = true;
                }
                Save.PrehistoricSaveManager.Instance.AutoSaveDefenseRun(true);
            }

            Audio.PrehistoricAudioManager.Instance?.PlayBgmForMode(PrehistoricGameMode.TowerDefense);
            ShowAnnouncement("⚔ BẮT ĐẦU CHIẾN DỊCH THỦ THÀNH MỚI: ĐỢT 1! ⚔", 4.0f);
        }

        public void SyncStateFromAccountSwitch(int wave, int gold, int maxHp)
        {
            _InitializedFromMenuOrSave = true;
            if (WaveSpawnRoutine != null)
            {
                StopCoroutine(WaveSpawnRoutine);
                WaveSpawnRoutine = null;
            }
            if (_TacticalCountdownRoutine != null)
            {
                StopCoroutine(_TacticalCountdownRoutine);
                _TacticalCountdownRoutine = null;
            }

            _CurrentWave = Mathf.Clamp(wave, 1, _MaxWaves);
            _MaxBaseHealth = Mathf.Max(2000, maxHp);
            _CurrentBaseHealth = _MaxBaseHealth;
            OnBaseHealthChanged?.Invoke(_CurrentBaseHealth, _MaxBaseHealth);

            if (RoundManager.Instance != null)
            {
                RoundManager.Instance.SetCurrentRound(_CurrentWave);
            }

            if (Player.TowerPlacer.Instance != null)
            {
                int finalGold = gold > 0 ? gold : GetDefenseStartingGoldForWave(_CurrentWave);
                Player.TowerPlacer.Instance.ResetGoldToDefault(finalGold);
            }

            if (UI.PrehistoricMainMenu.IsAnyMenuOrAuthOpen)
            {
                CleanAllGameplayGarbage();
                SetPhase(PrehistoricWavePhase.BuildingPhase);
            }
        }

        public void LoadDefenseWave(int targetWave, int savedGold, int savedHp)
        {
            _InitializedFromMenuOrSave = true;
            if (PrehistoricGameModeManager.Instance != null)
            {
                PrehistoricGameModeManager.Instance.SetGameMode(PrehistoricGameMode.TowerDefense);
            }

            LocateBaseTarget();
            EnsureSpawnPoints();
            LoadDinoPrefabsIfNull();

            Time.timeScale = 1.0f;
            if (WaveSpawnRoutine != null)
            {
                StopCoroutine(WaveSpawnRoutine);
                WaveSpawnRoutine = null;
            }
            StopAllCoroutines();

            CleanAllGameplayGarbage();
            PrehistoricDinoBase.ClearClipsCache();

            _CurrentWave = Mathf.Clamp(targetWave, 1, _MaxWaves);
            _CurrentBaseHealth = _MaxBaseHealth;
            if (Unit.PrehistoricVillageBase.Instance != null)
            {
                Unit.PrehistoricVillageBase.Instance.RestoreBase(_MaxBaseHealth);
            }
            OnBaseHealthChanged?.Invoke(_CurrentBaseHealth, _MaxBaseHealth);

            if (RoundManager.Instance != null)
            {
                RoundManager.Instance.SetCurrentRound(_CurrentWave);
            }

            ResetEntireVillage(keepPlayerTowers: false);

            if (Player.TowerPlacer.Instance != null)
            {
                int finalGold = savedGold > 0 ? savedGold : GetDefenseStartingGoldForWave(_CurrentWave);
                Player.TowerPlacer.Instance.ResetGoldToDefault(finalGold);
            }

            SetPhase(PrehistoricWavePhase.BuildingPhase);
            ResetPlayerAndCameraPosition();

            if (UI.PrehistoricMainMenu.Instance != null)
            {
                UI.PrehistoricMainMenu.Instance.IsOpen = false;
            }

            Audio.PrehistoricAudioManager.Instance?.PlayBgmForMode(PrehistoricGameMode.TowerDefense);
            ShowAnnouncement($"⚔ ĐÃ TẢI ĐỢT {_CurrentWave}: CHUẨN BỊ CHIẾN ĐẤU! ⚔", 4.0f);
            Save.PrehistoricSaveManager.Instance?.AutoSaveCurrentRun(hasActiveRun: true);
        }

        public void ContinueDefenseFromMenu()
        {
            int targetWave = 1;
            int savedGold = GetDefenseStartingGoldForWave(1);

            if (Save.PrehistoricSaveManager.Instance != null)
            {
                Save.PrehistoricSaveManager.Instance.LoadSaveData();
                var prof = Save.PrehistoricSaveManager.Instance.GetDefenseProfile(Environment.PrehistoricMapManager.CurrentMap);
                if (prof != null)
                {
                    targetWave = Mathf.Clamp(prof.CurrentWave, 1, _MaxWaves);
                    if (prof.Gold > 0) savedGold = prof.Gold;
                }
            }

            LoadDefenseWave(targetWave, savedGold, _MaxBaseHealth);
        }

        public void StartNewGameFromMenu()
        {
            StartNewDefenseGameFromMenu();
        }

        public void ContinueGameFromMenu()
        {
            ContinueDefenseFromMenu();
        }

                public void ReturnToMainMenu()
        {
            Time.timeScale = 1.0f;
            if (WaveSpawnRoutine != null)
            {
                StopCoroutine(WaveSpawnRoutine);
                WaveSpawnRoutine = null;
            }
            StopAllCoroutines();

            // LƯU TIẾN TRÌNH CHÍNH XÁC CỦA CHẾ ĐỘ ĐANG CHƠI TRƯỚC KHI DỌN DẸP
            Save.PrehistoricSaveManager.Instance?.AutoSaveCurrentRun(hasActiveRun: true);

            CleanAllGameplayGarbage();
            PrehistoricDinoBase.ClearClipsCache();

            if (PrehistoricGameModeManager.Instance != null)
            {
                PrehistoricGameModeManager.Instance.ClearAllDinos();
            }

            if (RoundManager.Instance != null)
            {
                RoundManager.Instance.State = GameState.Setup;
            }

            if (UI.PrehistoricSettingsMenu.Instance != null)
            {
                UI.PrehistoricSettingsMenu.Instance.IsOpen = false;
            }

            if (UI.PrehistoricMainMenu.Instance != null)
            {
                UI.PrehistoricMainMenu.Instance.IsOpen = true;
            }

            Audio.PrehistoricAudioManager.Instance?.PlayOpeningBgm();
        }

        public void ShowAnnouncement(string message, float duration = 3.0f)
        {
            ScreenAnnouncement = message;
            AnnouncementTimer = duration;
        }

        private void OnGUI()
        {
            if (PrehistoricGameModeManager.Instance != null && PrehistoricGameModeManager.Instance.CurrentMode == PrehistoricGameMode.DinoAssault)
            {
                return;
            }

            if (UI.PrehistoricMainMenu.IsAnyMenuOrAuthOpen)
            {
                return;
            }
            if (PrehistoricGameModeManager.Instance != null && PrehistoricGameModeManager.Instance.CurrentMode != PrehistoricGameMode.TowerDefense)
            {
                return;
            }

            Mobile.MobileUIHelper.BeginScaling();
            try
            {
                DrawTopLeftStatusBanner();
                DrawWaveActionControl();
                DrawScreenAnnouncement();

                // THEO YÊU CẦU: Khóa không cho đặt vật thể và ẩn hoàn toàn danh sách vật thể sau khi bấm chiến đấu
                // Chỉ mở lại thanh đặt vật thể trong Giai đoạn Xây dựng / Chuẩn bị (BuildingPhase)
                if (_CurrentPhase == PrehistoricWavePhase.BuildingPhase)
                {
                    DrawTowerPlacementToolbar();
                }
                else if (_CurrentPhase == PrehistoricWavePhase.TacticalCountdown)
                {
                    DrawTacticalCountdownOverlay();
                }

                if (_CurrentWave >= 8 && _CurrentPhase == PrehistoricWavePhase.CombatPhase)
                {
                    var aliveBosses = FindObjectsByType<BossDino>(FindObjectsSortMode.None);
                    bool hasAliveBoss = false;
                    for (int b = 0; b < aliveBosses.Length; b++)
                    {
                        if (aliveBosses[b] != null && aliveBosses[b].Health > 0 && aliveBosses[b].gameObject.activeInHierarchy)
                        {
                            hasAliveBoss = true;
                            break;
                        }
                    }
                    if (hasAliveBoss)
                    {
                        DrawBossHealthBar();
                    }
                }

                if (_CurrentPhase == PrehistoricWavePhase.GameOver)
                {
                    DrawGameOverModal();
                }
                else if (_CurrentPhase == PrehistoricWavePhase.Victory)
                {
                    DrawVictoryModal();
                }
                else if (_CurrentPhase == PrehistoricWavePhase.WaveCleared)
                {
                    DrawWaveVictoryModal();
                }
            }
            finally
            {
                Mobile.MobileUIHelper.EndScaling();
            }
        }

        private void DrawTowerPlacementToolbar()
        {
            if (TowerPlacer.Instance == null || TowerPlacer.Instance.AvailableTowers == null || TowerPlacer.Instance.AvailableTowers.Count == 0) return;

            var towers = TowerPlacer.Instance.AvailableTowers;
            int gold = TowerPlacer.Instance.Gold;

            float screenW = Mobile.MobileUIHelper.ScreenWidth;
            float screenH = Mobile.MobileUIHelper.ScreenHeight;

            // Kích thước chuẩn từng nút công trình đảm bảo text không bao giờ bị cắt cụt
            float slotWidth = 118f;
            float slotHeight = 56f;
            float spacing = 6f;

            // Tổng chiều dài nội dung cần để chứa toàn bộ danh sách tháp/NPC
            float totalContentWidth = towers.Count * (slotWidth + spacing) + 12f;

            // Chiều rộng khung chứa toolbar ở đáy màn hình
            float toolbarWidth = Mathf.Min(screenW - 20f, totalContentWidth + 24f);
            float toolbarHeight = 80f;
            float x = (screenW - toolbarWidth) / 2f;
            float y = screenH - toolbarHeight - 10f;

            Rect toolbarRect = new Rect(x, y, toolbarWidth, toolbarHeight);
            Mobile.MobileUIHelper.RegisterUIRect(toolbarRect);

            // Kiểm tra xem danh sách có cần cuộn không
            bool needsScroll = totalContentWidth > (toolbarWidth - 20f);
            float maxScrollX = Mathf.Max(0f, totalContentWidth - (toolbarWidth - (needsScroll ? 78f : 20f)));

            // Xử lý sự kiện kéo chuột / chạm vuốt (Drag to Scroll) và cuộn con lăn chuột (Mouse Scrollwheel)
            Event currentEvent = Event.current;
            if (currentEvent != null)
            {
                if (currentEvent.type == EventType.ScrollWheel && toolbarRect.Contains(currentEvent.mousePosition))
                {
                    _ToolbarScrollPosition.x = Mathf.Clamp(_ToolbarScrollPosition.x + currentEvent.delta.y * 45f, 0f, maxScrollX);
                    currentEvent.Use();
                }
                else if (currentEvent.type == EventType.MouseDown && toolbarRect.Contains(currentEvent.mousePosition))
                {
                    _IsDraggingToolbar = true;
                    _ToolbarDragStartMouseX = currentEvent.mousePosition.x;
                    _ToolbarDragStartScrollX = _ToolbarScrollPosition.x;
                }
                else if (currentEvent.type == EventType.MouseDrag && _IsDraggingToolbar)
                {
                    float delta = currentEvent.mousePosition.x - _ToolbarDragStartMouseX;
                    _ToolbarScrollPosition.x = Mathf.Clamp(_ToolbarDragStartScrollX - delta, 0f, maxScrollX);
                }
                else if (currentEvent.rawType == EventType.MouseUp)
                {
                    _IsDraggingToolbar = false;
                }
            }

            // Vẽ khung nền toolbar thanh lịch, mờ nhẹ
            GUI.backgroundColor = new Color(0.1f, 0.14f, 0.2f, 0.95f);
            GUI.Box(toolbarRect, "");
            GUI.backgroundColor = Color.white;

            // Nếu danh sách bị tràn, vẽ thêm 2 nút mũi tên [◀] và [▶] hai bên để bấm cuộn cực kỳ tiện lợi trên cả PC và Mobile
            float leftArrowWidth = needsScroll ? 28f : 0f;
            float rightArrowWidth = needsScroll ? 28f : 0f;
            float scrollAreaWidth = toolbarWidth - leftArrowWidth - rightArrowWidth - 8f;

            if (needsScroll)
            {
                Rect leftBtnRect = new Rect(x + 4, y + (toolbarHeight - slotHeight) / 2f, leftArrowWidth - 2, slotHeight);
                GUI.backgroundColor = _ToolbarScrollPosition.x > 5f ? new Color(0.3f, 0.7f, 1f, 1f) : new Color(0.5f, 0.5f, 0.5f, 0.5f);
                if (GUI.Button(leftBtnRect, "<b>◀</b>"))
                {
                    _ToolbarScrollPosition.x = Mathf.Max(0f, _ToolbarScrollPosition.x - (slotWidth + spacing));
                }

                Rect rightBtnRect = new Rect(x + toolbarWidth - rightArrowWidth - 2, y + (toolbarHeight - slotHeight) / 2f, rightArrowWidth - 2, slotHeight);
                GUI.backgroundColor = _ToolbarScrollPosition.x < maxScrollX - 5f ? new Color(0.3f, 0.7f, 1f, 1f) : new Color(0.5f, 0.5f, 0.5f, 0.5f);
                if (GUI.Button(rightBtnRect, "<b>▶</b>"))
                {
                    _ToolbarScrollPosition.x = Mathf.Min(maxScrollX, _ToolbarScrollPosition.x + (slotWidth + spacing));
                }
                GUI.backgroundColor = Color.white;
            }

            // Vùng ScrollView chứa danh sách các tháp / NPC
            Rect scrollAreaRect = new Rect(x + leftArrowWidth + 4, y + 6, scrollAreaWidth, toolbarHeight - 12);
            Rect viewContentRect = new Rect(0, 0, totalContentWidth, slotHeight + 6);

            _ToolbarScrollPosition = GUI.BeginScrollView(scrollAreaRect, _ToolbarScrollPosition, viewContentRect, false, false);

            for (int i = 0; i < towers.Count; i++)
            {
                var t = towers[i];
                if (t == null) continue;

                bool canAfford = gold >= t.Cost;
                bool isSelected = TowerPlacer.Instance.ActiveTower == t;

                GUI.enabled = canAfford || isSelected;

                if (isSelected) GUI.backgroundColor = new Color(0.2f, 0.95f, 0.35f, 1f);
                else if (!canAfford) GUI.backgroundColor = new Color(0.4f, 0.4f, 0.4f, 0.75f);
                else GUI.backgroundColor = Color.white;

                string hotkeyStr = (!Mobile.MobileUIHelper.IsMobile && i < 9) ? $"[{i + 1}] " : "";
                string label = $"{hotkeyStr}<b>{t.DisplayName}</b>\n<color=#FFD700>{t.Cost}g</color>";

                Rect btnRect = new Rect(i * (slotWidth + spacing) + 4, 3, slotWidth, slotHeight);

                if (GUI.Button(btnRect, label))
                {
                    if (isSelected)
                    {
                        TowerPlacer.Instance.DeselectTower();
                    }
                    else
                    {
                        TowerPlacer.Instance.SelectTower(t);
                        Mobile.MobileTouchController.Instance?.TriggerHapticFeedback();
                    }
                }
            }

            GUI.enabled = true;
            GUI.backgroundColor = Color.white;
            GUI.EndScrollView();

            if (TowerPlacer.Instance.ActiveTower != null && !Mobile.MobileUIHelper.IsMobile)
            {
                float tipW = 500f;
                float tipH = 30f;
                float tipX = (screenW - tipW) / 2f;
                float tipY = y - tipH - 4f;

                GUI.backgroundColor = new Color(0f, 0f, 0f, 0.88f);
                GUI.Box(new Rect(tipX, tipY, tipW, tipH), $"<size=12><color=#55FF55>Đang chọn: <b>{TowerPlacer.Instance.ActiveTower.DisplayName}</b> | [Chuột Trái] Đặt | [Shift] Đặt nhiều | [Chuột Phải/ESC] Hủy</color></size>");
                GUI.backgroundColor = Color.white;
            }
        }

        private void DrawTopLeftStatusBanner()
        {
            int gold = TowerPlacer.Instance != null ? TowerPlacer.Instance.Gold : 0;
            float hpPercent = Mathf.Clamp01((float)_CurrentBaseHealth / _MaxBaseHealth);

            Rect bannerRect = new Rect(20, 20, 360, 140);
            Mobile.MobileUIHelper.RegisterUIRect(bannerRect);

            GUILayout.BeginArea(bannerRect, GUI.skin.box);
            GUILayout.BeginVertical();

            // 1. Village Base Health Bar
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b><size=15>MÁU LÀNG:</size></b>", GUILayout.Width(90));
            Color hpColor = hpPercent > 0.5f ? Color.green : (hpPercent > 0.25f ? Color.yellow : Color.red);
            GUI.color = hpColor;
            GUILayout.Label($"<b><size=16>{_CurrentBaseHealth} / {_MaxBaseHealth} HP</size></b>");
            GUI.color = Color.white;
            GUILayout.EndHorizontal();

            // Progress bar
            Rect barRect = GUILayoutUtility.GetRect(340, 16);
            GUI.Box(barRect, "");
            Rect fillRect = new Rect(barRect.x + 1, barRect.y + 1, (barRect.width - 2) * hpPercent, barRect.height - 2);
            GUI.color = hpColor;
            GUI.DrawTexture(fillRect, Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUILayout.Space(6);

            // 2. Gold & Wave Stats
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b><size=16><color=#FFD700>VÀNG: {gold}g</color></size></b>", GUILayout.Width(160));
            GUILayout.Label($"<b><size=16><color=#00FFFF>ĐỢT: {_CurrentWave} / {_MaxWaves}</color></size></b>");
            GUILayout.EndHorizontal();

            // 3. Alive Monsters Counter
            if (_CurrentPhase == PrehistoricWavePhase.CombatPhase)
            {
                GUILayout.Label($"<color=#FF5555>Quái còn sống: <b>{MonstersAliveCount} / {TotalMonstersInWave}</b></color>");
            }
            else if (_CurrentPhase == PrehistoricWavePhase.TacticalCountdown)
            {
                int sec = Mathf.Max(1, Mathf.CeilToInt(_TacticalCountdownRemaining));
                string suffix = AI.PrehistoricDeveloperMode.IsDeveloperMode ? " (AI đang thiết lập chiến thuật)" : "";
                GUILayout.Label($"<color=#FFD700>⏳ Xuất trận sau: <b>{sec}s</b>{suffix}</color>");
            }
            else
            {
                GUILayout.Label("<color=#55FF55>Trạng thái: Giai đoạn xây dựng (Pha chuẩn bị)</color>");
            }

            GUILayout.EndVertical();
            GUILayout.EndArea();
        }

        private void DrawWaveActionControl()
        {
            // Bố trí thanh điều khiển góc phải thông minh (Dưới Minimap Radar, hoàn toàn không bị chồng lấn)
            float dockWidth = 165f;
            float x = Mobile.MobileUIHelper.ScreenWidth - dockWidth - 16f;
            float currentY = 208f;

            // 1. Nút Hành Động Chính: Bắt đầu đợt / Trạng thái chiến đấu
            if (_CurrentPhase == PrehistoricWavePhase.BuildingPhase)
            {
                float btnHeight = 46f;
                Rect waveRect = new Rect(x, currentY, dockWidth, btnHeight);
                Mobile.MobileUIHelper.RegisterUIRect(waveRect);

                GUI.backgroundColor = new Color(0.12f, 0.85f, 0.35f, 1f);
                string btnLabel = Mobile.MobileUIHelper.IsMobile 
                    ? $"<b><size=14>▶ BẮT ĐẦU ĐỢT {_CurrentWave}\n(CHẠM XUẤT TRẬN)</size></b>"
                    : $"<b><size=14>▶ BẮT ĐẦU ĐỢT {_CurrentWave}\n(PHÍM SPACE / BẤM)</size></b>";

                if (GUI.Button(waveRect, btnLabel))
                {
                    StartNextWave();
                    Mobile.MobileTouchController.Instance?.TriggerHapticFeedback();
                }
                GUI.backgroundColor = Color.white;
                currentY += btnHeight + 6f;
            }
            else if (_CurrentPhase == PrehistoricWavePhase.TacticalCountdown)
            {
                float boxHeight = 46f;
                Rect cdRect = new Rect(x, currentY, dockWidth, boxHeight);
                Mobile.MobileUIHelper.RegisterUIRect(cdRect);

                int sec = Mathf.Max(1, Mathf.CeilToInt(_TacticalCountdownRemaining));
                GUI.backgroundColor = new Color(0.95f, 0.65f, 0.1f, 0.95f);
                string subText = AI.PrehistoricDeveloperMode.IsDeveloperMode ? "AI đang khóa chiến thuật" : "Chuẩn bị nghênh chiến";
                GUI.Box(cdRect, $"<b><size=12><color=white>⏳ XUẤT TRẬN: {sec}s\n<size=10><color=#FFF8DC>{subText}</color></size></color></size></b>");
                GUI.backgroundColor = Color.white;
                currentY += boxHeight + 6f;
            }
            else if (_CurrentPhase == PrehistoricWavePhase.CombatPhase)
            {
                float boxHeight = 40f;
                Rect combatRect = new Rect(x, currentY, dockWidth, boxHeight);
                Mobile.MobileUIHelper.RegisterUIRect(combatRect);

                GUI.backgroundColor = new Color(0.85f, 0.22f, 0.15f, 0.92f);
                GUI.Box(combatRect, $"<b><size=13><color=white>⚔ ĐANG CHIẾN ĐẤU ⚔\nQuái còn: {MonstersAliveCount}</color></size></b>");
                GUI.backgroundColor = Color.white;
                currentY += boxHeight + 6f;
            }

            // 2. Các nút Explainable AI [F1] & Heatmap [H] chỉ hiện ở Chế độ Giảng viên / Developer
            float btnH = 28f;
            if (AI.PrehistoricDeveloperMode.IsDeveloperMode)
            {
                Rect aiRect = new Rect(x, currentY, dockWidth, btnH);
                Mobile.MobileUIHelper.RegisterUIRect(aiRect);

                bool isAiOpen = UI.PrehistoricNeuralMonitorUI.Instance != null && UI.PrehistoricNeuralMonitorUI.Instance.IsOpen;
                GUI.backgroundColor = isAiOpen ? new Color(0.2f, 0.9f, 0.6f, 0.95f) : new Color(0.12f, 0.28f, 0.36f, 0.88f);

                string aiLabel = isAiOpen ? "<b>🧠 AI Monitor: [BẬT]</b>" : "<b>🧠 AI Director [F1]</b>";
                if (GUI.Button(aiRect, aiLabel))
                {
                    UI.PrehistoricNeuralMonitorUI.Instance?.ToggleWindow();
                }
                currentY += btnH + 6f;

                // 2.5 Nút Bật/Tắt Bản Đồ Đe Dọa (Threat Heatmap A*)
                Rect heatmapRect = new Rect(x, currentY, dockWidth, btnH);
                Mobile.MobileUIHelper.RegisterUIRect(heatmapRect);

                bool isHeatmapOpen = AI.ThreatHeatmapVisualizer.Instance != null && AI.ThreatHeatmapVisualizer.Instance.IsHeatmapVisible;
                GUI.backgroundColor = isHeatmapOpen ? new Color(0.1f, 0.95f, 0.5f, 0.95f) : new Color(0.15f, 0.35f, 0.55f, 0.88f);

                string heatmapLabel = isHeatmapOpen ? "<b>🗺️ HEATMAP [H]: BẬT</b>" : "<b>🗺️ HEATMAP [H]</b>";
                if (GUI.Button(heatmapRect, heatmapLabel))
                {
                    AI.ThreatHeatmapVisualizer.Instance?.ToggleHeatmap();
                }
                currentY += btnH + 6f;
            }

            // 3. Nút Chuyển Đổi Chế Độ AR Tabletop
            Rect arRect = new Rect(x, currentY, dockWidth, btnH);
            Mobile.MobileUIHelper.RegisterUIRect(arRect);

            bool isArActive = AR.ARTabletopController.Instance != null && AR.ARTabletopController.Instance.IsARModeActive;
            GUI.backgroundColor = isArActive ? new Color(0.9f, 0.4f, 0.2f, 0.95f) : new Color(0.15f, 0.35f, 0.75f, 0.88f);

            string arLabel = isArActive ? "<b>🔙 THOÁT AR (3D)</b>" : "<b>📱 CHẾ ĐỘ AR</b>";
            if (GUI.Button(arRect, arLabel))
            {
                AR.ARTabletopController.Instance?.ToggleARMode();
            }
            currentY += btnH + 6f;

            // 4. Nút Toàn Màn Hình [F11] (Chỉ hiển thị trên PC, tự động ẩn trên Mobile)
            if (!Mobile.MobileUIHelper.IsMobile)
            {
                Rect fsRect = new Rect(x, currentY, dockWidth, btnH);
                Mobile.MobileUIHelper.RegisterUIRect(fsRect);

                GUI.backgroundColor = Screen.fullScreen ? new Color(0.2f, 0.7f, 0.9f, 0.85f) : new Color(0.22f, 0.24f, 0.28f, 0.88f);
                string fsLabel = Screen.fullScreen ? "<b>⛶ CỬA SỔ [F11]</b>" : "<b>⛶ FULLSCREEN [F11]</b>";
                if (GUI.Button(fsRect, fsLabel))
                {
                    ToggleFullscreen();
                }
            }

            GUI.backgroundColor = Color.white;
        }

        /// <summary>
        /// Cho phép chế độ Công Thành (Dino Assault) cập nhật timer và vẽ khung thông báo trung tâm đáp ứng tỉ lệ màn hình.
        /// </summary>
        public void TickAndDrawAnnouncementForAssault()
        {
            if (Event.current != null && Event.current.type == EventType.Layout && AnnouncementTimer > 0f)
            {
                AnnouncementTimer -= Time.unscaledDeltaTime;
                if (AnnouncementTimer <= 0f)
                {
                    AnnouncementTimer = 0f;
                    ScreenAnnouncement = "";
                }
            }
            DrawScreenAnnouncement();
        }

        private void DrawScreenAnnouncement()
        {
            if (string.IsNullOrEmpty(ScreenAnnouncement)) return;
            // Không vẽ banner phụ đè lên bảng đếm ngược chiến thuật (đã hiển thị đầy đủ AI Director)
            if (_CurrentPhase == PrehistoricWavePhase.TacticalCountdown && !IsAssaultMode) return;

            bool isAssault = IsAssaultMode;
            float baseTopY = Mobile.MobileUIHelper.GetSafeAnnouncementTopY(isAssault ? 136f : 168f);
            Mobile.MobileUIHelper.ComputeResponsiveBannerBounds(isAssault, baseTopY, 660f, out float x, out float y, out float w);

            int fontSz = Mathf.Clamp(Mathf.RoundToInt(13.5f * Mobile.MobileUIHelper.AspectScale), 11, 15);
            GUIStyle style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                richText = true,
                fontSize = fontSz,
                fontStyle = FontStyle.Bold
            };
            style.normal.textColor = new Color(1f, 0.92f, 0.45f);

            float padX = 14f;
            float padY = 10f;
            float contentW = Mathf.Max(140f, w - padX * 2f);
            float textH = style.CalcHeight(new GUIContent(ScreenAnnouncement), contentW);
            float h = Mathf.Max(44f, textH + padY * 2f);

            Rect rect = new Rect(x, y, w, h);
            Mobile.MobileUIHelper.RegisterUIRect(rect);

            GUI.backgroundColor = new Color(0.06f, 0.10f, 0.16f, 0.94f);
            GUI.Box(rect, "");
            GUI.backgroundColor = Color.white;

            GUI.Label(new Rect(x + padX, y + padY, contentW, h - padY * 2f), ScreenAnnouncement, style);
        }

        private void DrawTacticalCountdownOverlay()
        {
            int sec = Mathf.Max(1, Mathf.CeilToInt(_TacticalCountdownRemaining));
            float baseTopY = Mobile.MobileUIHelper.GetSafeAnnouncementTopY(168f);
            Mobile.MobileUIHelper.ComputeResponsiveBannerBounds(false, baseTopY, 740f, out float bannerX, out float bannerY, out float bannerW);

            float padX = 16f;
            float contentW = Mathf.Max(180f, bannerW - padX * 2f);
            float aScale = Mobile.MobileUIHelper.AspectScale;

            GUIStyle headerStyle = GetCenterHeaderStyle();
            headerStyle.wordWrap = true;
            headerStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(16f * aScale), 12, 18);

            GUIStyle stratStyle = new GUIStyle(headerStyle)
            {
                fontSize = Mathf.Clamp(Mathf.RoundToInt(12.5f * aScale), 10, 14)
            };

            GUIStyle subStyle = new GUIStyle(headerStyle)
            {
                fontSize = Mathf.Clamp(Mathf.RoundToInt(11f * aScale), 9, 12)
            };

            string strat = AI.ThreatAwarePathfinding.Instance != null
                ? AI.ThreatAwarePathfinding.Instance.StrategyDescription
                : "Phân tích ma trận bố phòng";

            bool isDev = AI.PrehistoricDeveloperMode.IsDeveloperMode;
            string line1 = $"<b><color=#FFD700>⏳ CHIẾN ĐẤU BẮT ĐẦU SAU {sec} GIÂY ĐẾM NGƯỢC ⏳</color></b>";
            string line2 = isDev
                ? $"<color=#00FFFF>🧠 AI DIRECTOR: <b>{strat}</b></color>"
                : $"<color=#55FFAA>🔭 <b>TRINH SÁT LÀNG (ĐỢT {_CurrentWave}):</b> Đàn khủng long đang tập kết tiến công!</color>";
            string line3 = isDev
                ? "<color=#E2E8F0>🔒 Đã khóa đặt công trình - Mạng nơ-ron đã lập kế hoạch tác chiến cho bầy khủng long!</color>"
                : "<color=#E2E8F0>🔒 Đã khóa đặt công trình - Các chiến binh bộ lạc sẵn sàng nghênh chiến!</color>";

            float h1 = headerStyle.CalcHeight(new GUIContent(line1), contentW);
            float h2 = stratStyle.CalcHeight(new GUIContent(line2), contentW);
            float h3 = subStyle.CalcHeight(new GUIContent(line3), contentW);
            float bannerH = Mathf.Max(90f, 10f + h1 + 5f + h2 + 4f + h3 + 10f);

            Rect rect = new Rect(bannerX, bannerY, bannerW, bannerH);
            Mobile.MobileUIHelper.RegisterUIRect(rect);

            GUI.backgroundColor = new Color(0.08f, 0.12f, 0.18f, 0.95f);
            GUI.Box(rect, "");

            float curY = bannerY + 10f;
            GUI.Label(new Rect(bannerX + padX, curY, contentW, h1), line1, headerStyle);
            curY += h1 + 5f;
            GUI.Label(new Rect(bannerX + padX, curY, contentW, h2), line2, stratStyle);
            curY += h2 + 4f;
            GUI.Label(new Rect(bannerX + padX, curY, contentW, h3), line3, subStyle);

            GUI.backgroundColor = Color.white;
        }

        private GUIStyle _centerHeaderStyle;
        private GUIStyle GetCenterHeaderStyle()
        {
            if (_centerHeaderStyle == null)
            {
                _centerHeaderStyle = new GUIStyle(GUI.skin.label);
                _centerHeaderStyle.alignment = TextAnchor.MiddleCenter;
                _centerHeaderStyle.richText = true;
            }
            return _centerHeaderStyle;
        }

        private void DrawBossHealthBar()
        {
            float w = Mathf.Min(550f, Mobile.MobileUIHelper.ScreenWidth - 40f);
            float h = 55f;
            float x = (Mobile.MobileUIHelper.ScreenWidth - w) / 2f;
            float y = 140f;

            float bossPercent = Mathf.Clamp01((float)ActiveBossInstance.Health / ActiveBossInstance.MaxHealth);

            GUI.backgroundColor = new Color(0.2f, 0.8f, 0.3f, 0.9f);
            GUILayout.BeginArea(new Rect(x, y, w, h), GUI.skin.box);
            GUILayout.BeginVertical();

            GUILayout.Label($"<b><size=15><color=#FF2222>👑 BẠO CHÚA T-REX (APEX BOSS) - {ActiveBossInstance.Health} / {ActiveBossInstance.MaxHealth} HP</color></size></b>", GUILayout.Width(w));

            Rect bRect = GUILayoutUtility.GetRect(w - 20, 18);
            GUI.Box(bRect, "");
            Rect fRect = new Rect(bRect.x + 1, bRect.y + 1, (bRect.width - 2) * bossPercent, bRect.height - 2);
            GUI.color = Color.red;
            GUI.DrawTexture(fRect, Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUILayout.EndVertical();
            GUILayout.EndArea();
            GUI.backgroundColor = Color.white;
        }

        private void DrawGameOverModal()
        {
            if (IsAssaultMode) return;
            GUI.depth = -1000;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Lớp phủ nền mờ đen toàn màn hình
            GUI.color = new Color(0f, 0f, 0f, 0.88f);
            GUI.DrawTexture(new Rect(0, 0, Mobile.MobileUIHelper.ScreenWidth, Mobile.MobileUIHelper.ScreenHeight), Texture2D.whiteTexture);
            GUI.color = Color.white;

            float modalW = Mathf.Min(740f, Mobile.MobileUIHelper.ScreenWidth - 24f);
            float modalH = 360f;
            float x = (Mobile.MobileUIHelper.ScreenWidth - modalW) / 2f;
            float y = (Mobile.MobileUIHelper.ScreenHeight - modalH) / 2f;

            Rect modalRect = new Rect(x, y, modalW, modalH);
            Mobile.MobileUIHelper.RegisterUIRect(modalRect);

            GUI.backgroundColor = new Color(0.28f, 0.05f, 0.05f, 0.98f);
            GUI.Box(modalRect, "");

            GUILayout.BeginArea(new Rect(x + 20, y + 16, modalW - 40, modalH - 32));
            GUILayout.BeginVertical();

            GUILayout.Label("<b><size=22><color=#FF4444>☠ THẤT THỦ! LÀNG TIỀN SỬ ĐÃ BỊ PHÁ HỦY ☠</color></size></b>", GUILayout.ExpandWidth(true));
            GUILayout.Space(8);
            GUILayout.Label($"<size=16>Bầy khủng long hung hãn đã tràn qua tuyến phòng thủ ở <b>Đợt {_CurrentWave} / {_MaxWaves}</b>!</size>");
            GUILayout.Label($"<size=14><color=#E0E0E0>Hệ thống phòng thủ làng (Căn cứ, Tháp) sẵn sàng thiết lập lại toàn bộ để chơi lại <b>Đợt {_CurrentWave}</b>.</color></size>");
            GUILayout.Space(18);

            // 4 nút lựa chọn rõ ràng: Thử lại đợt này / Lưu game chọn khe / Chơi từ Wave 1 / Về Menu
            GUILayout.BeginHorizontal();

            float btnW = (modalW - 65) / 4f;

            GUI.backgroundColor = new Color(0.2f, 0.85f, 0.35f, 1f);
            if (GUILayout.Button($"<b><size=14>🔄 CHƠI LẠI\nĐỢT {_CurrentWave}</size></b>", GUILayout.Height(64), GUILayout.Width(btnW)))
            {
                Audio.PrehistoricAudioManager.Instance?.PlayButtonClick();
                RetryCurrentWave();
            }

            GUI.backgroundColor = new Color(0.2f, 0.8f, 0.7f, 1f);
            if (GUILayout.Button("<b><size=14>💾 LƯU GAME\n(CHỌN KHE)</size></b>", GUILayout.Height(64), GUILayout.Width(btnW)))
            {
                Audio.PrehistoricAudioManager.Instance?.PlayButtonClick();
                UI.PrehistoricSaveLoadDialog.EnsureInstance().OpenSaveDialog(PrehistoricGameMode.TowerDefense);
            }

            GUI.backgroundColor = new Color(0.95f, 0.55f, 0.15f, 1f);
            if (GUILayout.Button("<b><size=14>⏮️ CHƠI LẠI\nTỪ ĐẦU</size></b>", GUILayout.Height(64), GUILayout.Width(btnW)))
            {
                Audio.PrehistoricAudioManager.Instance?.PlayButtonClick();
                FullResetGame();
            }

            GUI.backgroundColor = new Color(0.2f, 0.65f, 0.95f, 1f);
            if (GUILayout.Button("<b><size=14>🏠 MENU\nCHÍNH</size></b>", GUILayout.Height(64), GUILayout.Width(btnW)))
            {
                Audio.PrehistoricAudioManager.Instance?.PlayButtonClick();
                ReturnToMainMenu();
            }

            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
            GUILayout.EndArea();
            GUI.backgroundColor = Color.white;
        }

        private void DrawWaveVictoryModal()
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
            GUILayout.Space(8);
            GUILayout.Label($"<size=22><b><color=#FFD700>🏆 CHIẾN THẮNG ĐỢT {_CurrentWave}! 🏆</color></b></size>", GUI.skin.label);
            int rewardGold = WaveCompletionBaseGold + (_CurrentWave * 35);
            GUILayout.Label($"<size=15>Bảo vệ làng thành công! Thưởng đợt: <b><color=#55FF55>+{rewardGold} Vàng</color></b> | Căn cứ còn: <b>{_CurrentBaseHealth} / {_MaxBaseHealth} HP</b></size>");
            GUILayout.Space(10);

            int nextWave = _CurrentWave + 1;
            int nextMonsters = GetMonsterCountForWave(nextWave);
            int nextDefenders = GetTargetDefendersForWave(nextWave);

            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label($"<size=14><b><color=#55FF55>📊 THÔNG SỐ ĐỘ KHÓ ĐỢT TIẾP THEO (ĐỢT {nextWave} / {_MaxWaves}):</color></b></size>");
            GUILayout.Label($"• <b>Bầy khủng long tấn công</b>: {nextMonsters} con (Độ hung hãn và tốc độ gia tăng)\n" +
                            $"• <b>Phòng tuyến Làng</b>: Căn cứ phục hồi 100% HP\n" +
                            $"• <b>Chiến lược</b>: Sử dụng vàng vừa nhận để xây thêm tháp, đặt bẫy và chiêu mộ chiến binh!");
            GUILayout.EndVertical();

            GUILayout.Space(14);
            GUILayout.BeginHorizontal();

            GUI.backgroundColor = new Color(0.2f, 0.85f, 0.3f);
            if (GUILayout.Button("<b><size=14>⚔️ MÀN TIẾP THEO\n(ĐỢT " + nextWave + ")</size></b>", GUILayout.Height(55)))
            {
                Audio.PrehistoricAudioManager.Instance?.PlayButtonClick();
                ProceedToNextWave();
            }

            GUI.backgroundColor = new Color(0.9f, 0.5f, 0.15f);
            if (GUILayout.Button($"<b><size=14>🔄 CHƠI LẠI ĐỢT {_CurrentWave}</size></b>", GUILayout.Height(55)))
            {
                Audio.PrehistoricAudioManager.Instance?.PlayButtonClick();
                RetryCurrentWave();
            }

            GUI.backgroundColor = new Color(0.2f, 0.8f, 0.7f);
            if (GUILayout.Button("<b><size=14>💾 LƯU GAME\n(CHỌN KHE)</size></b>", GUILayout.Height(55)))
            {
                Audio.PrehistoricAudioManager.Instance?.PlayButtonClick();
                UI.PrehistoricSaveLoadDialog.EnsureInstance().OpenSaveDialog(PrehistoricGameMode.TowerDefense);
            }

            GUI.backgroundColor = new Color(0.2f, 0.65f, 0.95f);
            if (GUILayout.Button("<b><size=14>🏠 MENU CHÍNH\n(LƯU TIẾN TRÌNH)</size></b>", GUILayout.Height(55)))
            {
                Audio.PrehistoricAudioManager.Instance?.PlayButtonClick();
                Save.PrehistoricSaveManager.Instance?.AutoSaveCurrentRun(hasActiveRun: true);
                ReturnToMainMenu();
            }

            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawVictoryModal()
        {
            GUI.depth = -1000;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Lớp phủ nền mờ
            GUI.color = new Color(0f, 0.08f, 0.04f, 0.92f);
            GUI.DrawTexture(new Rect(0, 0, Mobile.MobileUIHelper.ScreenWidth, Mobile.MobileUIHelper.ScreenHeight), Texture2D.whiteTexture);
            GUI.color = Color.white;

            float modalW = Mathf.Min(740f, Mobile.MobileUIHelper.ScreenWidth - 24f);
            float modalH = 410f;
            float x = (Mobile.MobileUIHelper.ScreenWidth - modalW) / 2f;
            float y = (Mobile.MobileUIHelper.ScreenHeight - modalH) / 2f;

            Rect modalRect = new Rect(x, y, modalW, modalH);
            Mobile.MobileUIHelper.RegisterUIRect(modalRect);

            GUI.backgroundColor = new Color(0.06f, 0.24f, 0.12f, 0.98f);
            GUI.Box(modalRect, "");

            GUILayout.BeginArea(new Rect(x + 24, y + 18, modalW - 48, modalH - 36));
            GUILayout.BeginVertical();

            GUILayout.Label("<b><size=24><color=#FFD700>🏆 CHIẾN THẮNG KHẢI HOÀN - HOÀN THÀNH TRÒ CHƠI! 🏆</color></size></b>", GUILayout.ExpandWidth(true));
            GUILayout.Space(8);

            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("<size=16><b>🎉 Chúc mừng bạn đã phá đảo Màn 10 và hoàn thành xuất sắc trò chơi!</b></size>");
            GUILayout.Space(4);
            if (Environment.PrehistoricMapManager.CurrentMap == Environment.PrehistoricMapType.AncientValley)
            {
                GUILayout.Label("<size=14><color=#FF9900><b>🔥 ĐÃ MỞ KHÓA BẢN ĐỒ MỚI: NÚI DUNG NHAM (VOLCANIC GORGE)!</b></color></size>");
                GUILayout.Label("<size=12><color=#FFE0B2>Khủng long tại Núi Dung Nham đã biến dị thành quái vật dung nham rực lửa (Magma Explosion, Obsidian Armor, Shockwave)!</color></size>");
            }
            else if (Environment.PrehistoricMapManager.CurrentMap == Environment.PrehistoricMapType.VolcanicGorge)
            {
                GUILayout.Label("<size=14><color=#00E5FF><b>❄️ ĐÃ MỞ KHÓA BẢN ĐỒ CUỐI: ĐỈNH NÚI BĂNG TUYẾT (GLACIAL PEAK)!</b></color></size>");
                GUILayout.Label("<size=12><color=#E0F7FA>Chinh phục vùng băng tuyết khắc nghiệt ngàn năm với quái thú chịu rét dày dạn (+30% HP)!</color></size>");
            }
            else
            {
                GUILayout.Label("<size=14><color=#00FFAA><b>✨ BẠN ĐÃ CHINH PHỤC TOÀN BỘ 3 VÙNG ĐẤT TIỀN SỬ!</b></color></size>");
                GUILayout.Label("<size=12><color=#E0FFE8>Cảm ơn bạn đã đồng hành và chỉ huy bảo vệ bộ lạc tiền sử vượt qua mọi đợt tiến công khốc liệt.</color></size>");
            }
            GUILayout.Space(4);
            GUILayout.Label($"<size=13>Ngôi làng tiền sử được bảo vệ kiên cố với <b>{_CurrentBaseHealth} / {_MaxBaseHealth} HP</b> còn lại!</size>");
            GUILayout.EndVertical();

            GUILayout.Space(14);

            GUILayout.BeginHorizontal();

            float btnW = (modalW - 65) / 4f;

            GUI.backgroundColor = new Color(0.2f, 0.8f, 0.3f, 1f);
            if (GUILayout.Button("<b><size=14>🎉 CHƠI LẠI\nTỪ ĐẦU</size></b>", GUILayout.Height(62), GUILayout.Width(btnW)))
            {
                Audio.PrehistoricAudioManager.Instance?.PlayButtonClick();
                FullResetGame();
            }

            GUI.backgroundColor = new Color(0.2f, 0.8f, 0.7f, 1f);
            if (GUILayout.Button("<b><size=14>💾 LƯU GAME\n(CHỌN KHE)</size></b>", GUILayout.Height(62), GUILayout.Width(btnW)))
            {
                Audio.PrehistoricAudioManager.Instance?.PlayButtonClick();
                UI.PrehistoricSaveLoadDialog.EnsureInstance().OpenSaveDialog(PrehistoricGameMode.TowerDefense);
            }

            GUI.backgroundColor = new Color(0.2f, 0.65f, 0.95f, 1f);
            if (GUILayout.Button("<b><size=14>🏠 MENU\nCHÍNH</size></b>", GUILayout.Height(62), GUILayout.Width(btnW)))
            {
                Audio.PrehistoricAudioManager.Instance?.PlayButtonClick();
                ReturnToMainMenu();
            }

            if (Environment.PrehistoricMapManager.CurrentMap == Environment.PrehistoricMapType.AncientValley)
            {
                GUI.backgroundColor = new Color(0.95f, 0.40f, 0.12f, 1f);
                if (GUILayout.Button("<b><size=14>🌋 NÚI DUNG NHAM\n(BẢN ĐỒ MỚI)</size></b>", GUILayout.Height(62), GUILayout.Width(btnW)))
                {
                    Audio.PrehistoricAudioManager.Instance?.PlayButtonClick();
                    Environment.PrehistoricMapManager.LoadMap(Environment.PrehistoricMapType.VolcanicGorge, () =>
                    {
                        PrehistoricGameplayManager.Instance?.StartNewDefenseGameFromMenu();
                    });
                }
            }
            else if (Environment.PrehistoricMapManager.CurrentMap == Environment.PrehistoricMapType.VolcanicGorge)
            {
                GUI.backgroundColor = new Color(0.18f, 0.72f, 0.96f, 1f);
                if (GUILayout.Button("<b><size=14>❄️ NÚI BĂNG TUYẾT\n(BẢN ĐỒ CUỐI)</size></b>", GUILayout.Height(62), GUILayout.Width(btnW)))
                {
                    Audio.PrehistoricAudioManager.Instance?.PlayButtonClick();
                    Environment.PrehistoricMapManager.LoadMap(Environment.PrehistoricMapType.GlacialTundra, () =>
                    {
                        PrehistoricGameplayManager.Instance?.StartNewDefenseGameFromMenu();
                    });
                }
            }
            else
            {
                GUI.backgroundColor = new Color(0.85f, 0.25f, 0.25f, 1f);
                if (GUILayout.Button("<b><size=14>🚪 THOÁT\nGAME</size></b>", GUILayout.Height(62), GUILayout.Width(btnW)))
                {
                    Audio.PrehistoricAudioManager.Instance?.PlayButtonClick();
                    QuitGame();
                }
            }

            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
            GUILayout.EndArea();
            GUI.backgroundColor = Color.white;
        }
    }
}
