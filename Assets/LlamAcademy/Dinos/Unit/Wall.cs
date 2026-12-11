using System.Collections;
using LlamAcademy.Dinos.RoundManagement;
using LlamAcademy.Dinos.Utility;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace LlamAcademy.Dinos.Unit
{
    public class Wall : Unit
    {
        [field: SerializeField] public GameObject Root { get; set; }
        [field: SerializeField] public float HealthToCostMultiplier { get; private set; } = 0.2f;
        [SerializeField] private NavMeshUpdateData UpdateNavMeshData;

        private float ObstacleSpawnHeight;
        private readonly System.Collections.Generic.List<GameObject> _deactivatedAssociatedFloors = new();

        protected override void Awake()
        {
            base.Awake();

            if (Root == null)
            {
                Root = gameObject;
            }

            Rigidbody = null;

            ObstacleSpawnHeight = (UpdateNavMeshData.Obstacles != null && UpdateNavMeshData.Obstacles.Length > 0 && UpdateNavMeshData.Obstacles[0] != null)
                ? UpdateNavMeshData.Obstacles[0].transform.position.y
                : 0;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();

            if (HealthBar != null && HealthBar.gameObject != null)
            {
                Destroy(HealthBar.gameObject);
            }

            UpdateNavMeshData.Destroy();
            if (AI.ThreatAwarePathfinding.HasInstance)
            {
                AI.ThreatAwarePathfinding.Instance.RecalculateThreatField();
            }
        }

        private void OnEnable()
        {
            if (HealthBar != null)
            {
                HealthBar.gameObject.SetActive(true);

                if (HealthBarCanvas.Instance != null)
                {
                    HealthBarCanvas.Instance.Register(HealthBar, this);
                }
            }

            UpdateNavMeshData.RemoveNavMeshData();
            UpdateNavMeshData.RestoreOriginalObstaclePosition(ObstacleSpawnHeight);
        }

        protected override void OnTargetEnter(IDamageable target) {}

        protected override void OnTargetExit(IDamageable target) {}

        public void Repair(int amount)
        {
            if (Health == 0 && amount > 0)
            {
                gameObject.SetActive(true);
            }
            Health += amount;
            if (Health > MaxHealth)
            {
                Debug.LogWarning($"Health attempted to exceed max health by {MaxHealth - Health}. Clamped to Max Health. This probably means there is a math error elsewhere.");
                Health = MaxHealth;
            }

            if (HealthBar != null)
            {
                HealthBar.SetProgress((float)Health / MaxHealth);
            }
        }

        public void FullRestore()
        {
            if (_deactivatedAssociatedFloors.Count > 0)
            {
                foreach (var go in _deactivatedAssociatedFloors)
                {
                    if (go != null)
                    {
                        go.SetActive(true);
                        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) if (r != null) r.enabled = true;
                        foreach (var c in go.GetComponentsInChildren<Collider>(true)) if (c != null) c.enabled = true;
                    }
                }
                _deactivatedAssociatedFloors.Clear();
            }

            if (Root != null)
            {
                Root.SetActive(true);
            }
            gameObject.SetActive(true);

            // Kích hoạt lại toàn bộ các GameObject con cháu (bảo đảm cọc gỗ đứng và khiên tròn đều active)
            Transform[] allChildren = GetComponentsInChildren<Transform>(true);
            foreach (var child in allChildren)
            {
                if (child != null) child.gameObject.SetActive(true);
            }

            if (MaxHealth <= 0 || MaxHealth == 450 || MaxHealth == 250) MaxHealth = 900;
            Health = MaxHealth;

            Collider[] cols = GetComponentsInChildren<Collider>(true);
            foreach (var c in cols)
            {
                if (c != null) c.enabled = true;
            }

            Renderer[] rends = GetComponentsInChildren<Renderer>(true);
            foreach (var r in rends)
            {
                if (r != null) r.enabled = true;
            }

            string lowerName = gameObject.name.ToLowerInvariant();
            bool isLargeScenicBuilding = lowerName.Contains("big tower") || lowerName.Contains("hut") ||
                                         lowerName.Contains("tent") || lowerName.Contains("arch") ||
                                         lowerName.Contains("watchtower");

            NavMeshObstacle[] obstacles = GetComponentsInChildren<NavMeshObstacle>(true);
            foreach (var obs in obstacles)
            {
                if (obs != null)
                {
                    obs.enabled = true;
                    obs.carving = !isLargeScenicBuilding;
                }
            }

            UpdateNavMeshData.RestoreOriginalObstaclePosition(ObstacleSpawnHeight);
            EnsureHealthBarAttached();
            if (HealthBar != null)
            {
                HealthBar.SetProgress(1.0f);
            }
        }

        private static bool s_IsWideningBreach = false;

        private static void WidenBreachOpening(Vector3 breachPos, float collapseRadius)
        {
            // Mỗi đoạn tường là một thực thể phòng thủ độc lập.
            // Tuyệt đối không kích nổ dây chuyền làm sập các tường lân cận khi chỉ 1 đoạn bị húc đổ!
            if (s_IsWideningBreach) return;
            s_IsWideningBreach = true;
            try
            {
                // Chỉ tỉa nhẹ va chạm 2 mép để khủng long to lớn (T-Rex) không bị cấn kẹt khi chui qua lỗ thủng
                Collider[] edgeHits = Physics.OverlapSphere(breachPos, 3.5f);
                foreach (var hit in edgeHits)
                {
                    if (hit == null) continue;
                    Wall edgeWall = hit.GetComponentInParent<Wall>();
                    if (edgeWall != null && edgeWall.Health > 0)
                    {
                        if (edgeWall.TryGetComponent(out BoxCollider bc))
                        {
                            Vector3 sz = bc.size;
                            sz.x = Mathf.Max(sz.x * 0.85f, 1.2f);
                            bc.size = sz;
                        }
                        if (edgeWall.TryGetComponent(out NavMeshObstacle nmo))
                        {
                            Vector3 sz = nmo.size;
                            sz.x = Mathf.Max(sz.x * 0.85f, 1.2f);
                            nmo.size = sz;
                        }
                    }
                }
            }
            finally
            {
                s_IsWideningBreach = false;
            }
        }

        public override void Die()
        {
            // 0. Xử lý các chiến binh NPC đang đứng trên công trình này sụp đổ và hy sinh
            EliminateDefendersOnCollapsingStructure();

            // 1. Ghi nhận Bounds của công trình TRƯỚC khi tắt Renderer/Collider để xử lý mặt sàn gắn liền (cầu gỗ / dốc gỗ)
            GameObject targetRoot = Root != null ? Root : gameObject;
            Bounds collapsedBounds = new Bounds(transform.position, new Vector3(4.5f, 4.0f, 4.5f));
            bool hasCollapsedBounds = false;
            Renderer[] rends = targetRoot.GetComponentsInChildren<Renderer>(true);
            foreach (var r in rends)
            {
                if (r == null) continue;
                if (r.enabled)
                {
                    if (!hasCollapsedBounds) { collapsedBounds = r.bounds; hasCollapsedBounds = true; }
                    else collapsedBounds.Encapsulate(r.bounds);
                }
            }
            Collider[] cols = targetRoot.GetComponentsInChildren<Collider>(true);
            if (!hasCollapsedBounds)
            {
                foreach (var c in cols)
                {
                    if (c == null || !c.enabled) continue;
                    if (!hasCollapsedBounds) { collapsedBounds = c.bounds; hasCollapsedBounds = true; }
                    else collapsedBounds.Encapsulate(c.bounds);
                }
            }

            // Lập tức vô hiệu hóa Collider, NavMeshObstacle và Renderer của TOÀN BỘ đoạn tường
            foreach (var c in cols) if (c != null) c.enabled = false;
            NavMeshObstacle[] obstacles = targetRoot.GetComponentsInChildren<NavMeshObstacle>(true);
            foreach (var obs in obstacles) if (obs != null) { obs.enabled = false; obs.carving = false; }
            foreach (var r in rends) if (r != null) r.enabled = false;

            // 1b. Nếu công trình bị phá hủy là cầu gỗ / dốc gỗ, làm biến mất phần mặt sàn (Smooth Floor / Walkway_Deck) tương ứng ngay bên dưới
            DeactivateAssociatedBridgeFloors(collapsedBounds);

            // 2. Tự động sụp đổ đoạn tường liền kề để tạo khoảng trống đột phá rộng 5m thênh thang
            WidenBreachOpening(transform.position, 2.8f);

            UpdateNavMeshData.MoveObstacles();

            // 3. Đăng ký vị trí khe hở vào TacticalBreachMemory để điều phối quái và quân cố thủ
            Vector3 basePos = new Vector3(-2.23f, 0f, -38.26f);
            if (PrehistoricVillageBase.Instance != null)
            {
                basePos = PrehistoricVillageBase.Instance.transform.position;
            }
            else if (PrehistoricGameplayManager.Instance != null && PrehistoricGameplayManager.Instance.BaseTarget != null)
            {
                basePos = PrehistoricGameplayManager.Instance.BaseTarget.position;
            }
            else if (PrehistoricGameModeManager.Instance != null && PrehistoricGameModeManager.Instance.VillageBase != null)
            {
                basePos = PrehistoricGameModeManager.Instance.VillageBase.transform.position;
            }
            else if (RoundManager.Instance != null && RoundManager.Instance.DinoTarget != null)
            {
                basePos = RoundManager.Instance.DinoTarget.position;
            }

            Vector3 toBase = (basePos - transform.position);
            toBase.y = 0;
            if (toBase.sqrMagnitude > 0.01f) toBase.Normalize();
            else toBase = new Vector3(0, 0, -1f);

            // Bảo đảm toBase luôn hướng về phía nam (Z âm - vào sâu trong làng)
            if (toBase.z > -0.1f)
            {
                toBase = new Vector3(toBase.x, 0, -1f).normalized;
            }

            if (LlamAcademy.Dinos.AI.TacticalBreachMemory.Instance != null)
            {
                LlamAcademy.Dinos.AI.TacticalBreachMemory.Instance.RegisterBreach(transform.position, toBase, 5.0f);
            }

            AI.ThreatAwarePathfinding.Instance?.RecalculateThreatField();

            PrehistoricDinoBase.OnWallBreached(this);
            if (gameObject.activeInHierarchy)
            {
                StartCoroutine(HandleDeath());
            }
            else
            {
                if (Root != null)
                {
                    Root.gameObject.SetActive(false);
                }
                else
                {
                    gameObject.SetActive(false);
                }

                if (NavMeshManager.Instance != null)
                {
                    NavMeshManager.Instance.NavMeshUpdatedByObstacles();
                }
            }
        }

                
        /// <summary>
        /// Khi cầu gỗ (Bridge_Tribal) hoặc dốc gỗ (Ramp_Tribal) bị phá hủy, xóa bỏ luôn phần mặt sàn
        /// (Smooth Floor / Walkway_Deck / FloorDeck) gắn dưới nhịp cầu đó cả về hiển thị lẫn va chạm.
        /// </summary>
        private void DeactivateAssociatedBridgeFloors(Bounds collapsedBounds)
        {
            string selfName = gameObject.name.ToLowerInvariant();
            bool isCollapsedBridge = selfName.Contains("bridge") || selfName.Contains("ramp");

            Vector3 wallPos = transform.position;
            Bounds carveBox = collapsedBounds;
            carveBox.Expand(new Vector3(2.4f, 16f, 2.4f));

            var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var t in allTransforms)
            {
                if (t == null || t == transform || (Root != null && t == Root.transform)) continue;
                string tn = t.gameObject.name.ToLowerInvariant();

                // TUYỆT ĐỐI không can thiệp hoặc tắt nhầm hàng rào, cọc gỗ hay công trình phòng thủ khác
                if (tn.Contains("defenses") || tn.Contains("barricade") || tn.Contains("wall") ||
                    tn.Contains("segment") || tn.Contains("shield") || tn.Contains("palisade") || tn.Contains("fortress"))
                {
                    continue;
                }

                // Giữ nguyên các nhịp cầu / dốc gỗ / tháp / lều khác vẫn còn sống
                if (tn.Contains("ramp_tribal") || tn.Contains("bridge_tribal") ||
                    tn.Contains("overhead_arch") || tn.Contains("arch entry") ||
                    tn.Contains("big tower") || tn.Contains("watchtower") ||
                    tn.Contains("hut") || tn.Contains("tent") || tn.Contains("base"))
                {
                    continue;
                }

                // Nếu là Smooth Floor tổng hợp mặt sàn gỗ: cắt bỏ đúng phần tam giác thuộc nhịp cầu vừa sập
                if (isCollapsedBridge && tn.Contains("smooth floor"))
                {
                    CarveOutSmoothFloorUnderCollapsedBridge(t.gameObject, carveBox);
                    continue;
                }

                // Nhận diện sàn cầu / ván sàn rời đi kèm
                bool isFloor = tn.Contains("walkway") || tn.Contains("deck") || tn.Contains("floordeck") ||
                               tn.Contains("bridge") || tn.Contains("ramp") || tn.Contains("floor");

                if (isFloor && (isCollapsedBridge || (!tn.Contains("smooth floor") && !tn.Contains("walkway_deck"))))
                {
                    float dist = Vector2.Distance(new Vector2(t.position.x, t.position.z), new Vector2(wallPos.x, wallPos.z));

                    Collider floorCol = t.GetComponentInChildren<Collider>();
                    if (floorCol != null)
                    {
                        Vector3 closest = floorCol.ClosestPoint(wallPos);
                        float closestDist = Vector2.Distance(new Vector2(closest.x, closest.z), new Vector2(wallPos.x, wallPos.z));
                        dist = Mathf.Min(dist, closestDist);
                    }

                    bool inBreachCorridor = isCollapsedBridge
                        ? (dist <= 6.5f || IsPointInsideXZ(carveBox, t.position))
                        : (dist <= 4.5f);

                    if (inBreachCorridor)
                    {
                        Renderer[] rList = t.GetComponentsInChildren<Renderer>(true);
                        foreach (var r in rList) if (r != null) r.enabled = false;
                        Collider[] cList = t.GetComponentsInChildren<Collider>(true);
                        foreach (var c in cList) if (c != null) c.enabled = false;

                        Wall attachedWall = t.GetComponent<Wall>();
                        if (attachedWall != null && attachedWall != this)
                        {
                            if (Utility.HealthBarCanvas.Instance != null)
                            {
                                Utility.HealthBarCanvas.Instance.Unregister(attachedWall);
                            }
                            if (attachedWall.HealthBar != null && attachedWall.HealthBar.gameObject != null)
                            {
                                Destroy(attachedWall.HealthBar.gameObject);
                            }
                        }

                        _deactivatedAssociatedFloors.Add(t.gameObject);
                        t.gameObject.SetActive(false);
                    }
                }
            }
        }

        private static bool IsPointInsideXZ(Bounds b, Vector3 p)
        {
            return p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z;
        }

        private void CarveOutSmoothFloorUnderCollapsedBridge(GameObject smoothFloorGO, Bounds carveBox)
        {
            if (smoothFloorGO == null) return;
            MeshFilter mf = smoothFloorGO.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) return;

            SmoothFloorMeshBackup backup = smoothFloorGO.GetComponent<SmoothFloorMeshBackup>();
            if (backup == null)
            {
                backup = smoothFloorGO.AddComponent<SmoothFloorMeshBackup>();
                backup.CaptureOriginal(mf.sharedMesh);
            }

            // Thu thập Bounds của các cầu gỗ / dốc gỗ KHÁC đang còn sống để không cắt lẹm sang sàn của cầu chưa bị phá
            var aliveBridgeBounds = new System.Collections.Generic.List<Bounds>();
            var allWalls = FindObjectsByType<Wall>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var ow in allWalls)
            {
                if (ow == null || ow == this || ow.Health <= 0 || !ow.gameObject.activeInHierarchy) continue;
                string own = ow.gameObject.name.ToLowerInvariant();
                if (!own.Contains("bridge") && !own.Contains("ramp")) continue;

                Renderer owRend = ow.GetComponentInChildren<Renderer>();
                if (owRend != null)
                {
                    aliveBridgeBounds.Add(owRend.bounds);
                }
                else
                {
                    Collider owCol = ow.GetComponentInChildren<Collider>();
                    if (owCol != null) aliveBridgeBounds.Add(owCol.bounds);
                }
            }

            Mesh srcMesh = mf.sharedMesh;
            Vector3[] verts = srcMesh.vertices;
            Matrix4x4 localToWorld = smoothFloorGO.transform.localToWorldMatrix;

            Mesh carvedMesh = Instantiate(srcMesh);
            carvedMesh.name = srcMesh.name + "_RuntimeCarved";

            int totalRemainingTris = 0;
            for (int sub = 0; sub < srcMesh.subMeshCount; sub++)
            {
                int[] tris = srcMesh.GetTriangles(sub);
                var kept = new System.Collections.Generic.List<int>(tris.Length);

                for (int i = 0; i < tris.Length; i += 3)
                {
                    int i0 = tris[i];
                    int i1 = tris[i + 1];
                    int i2 = tris[i + 2];

                    Vector3 w0 = localToWorld.MultiplyPoint3x4(verts[i0]);
                    Vector3 w1 = localToWorld.MultiplyPoint3x4(verts[i1]);
                    Vector3 w2 = localToWorld.MultiplyPoint3x4(verts[i2]);
                    Vector3 centroid = (w0 + w1 + w2) / 3f;

                    bool hitsCollapsed = IsPointInsideXZ(carveBox, centroid) ||
                                         IsPointInsideXZ(carveBox, w0) ||
                                         IsPointInsideXZ(carveBox, w1) ||
                                         IsPointInsideXZ(carveBox, w2);

                    bool protectedByAliveBridge = false;
                    if (hitsCollapsed)
                    {
                        for (int ab = 0; ab < aliveBridgeBounds.Count; ab++)
                        {
                            if (IsPointInsideXZ(aliveBridgeBounds[ab], centroid))
                            {
                                protectedByAliveBridge = true;
                                break;
                            }
                        }
                    }

                    if (hitsCollapsed && !protectedByAliveBridge)
                    {
                        continue; // Cắt bỏ tam giác sàn cầu của nhịp cầu vừa sập
                    }

                    kept.Add(i0);
                    kept.Add(i1);
                    kept.Add(i2);
                    totalRemainingTris++;
                }

                carvedMesh.SetTriangles(kept, sub);
            }

            carvedMesh.RecalculateBounds();
            mf.sharedMesh = carvedMesh;

            MeshCollider mc = smoothFloorGO.GetComponent<MeshCollider>();
            if (mc != null)
            {
                mc.sharedMesh = null;
                mc.sharedMesh = carvedMesh;
                mc.enabled = totalRemainingTris > 0;
            }

            if (totalRemainingTris == 0)
            {
                foreach (var r in smoothFloorGO.GetComponentsInChildren<Renderer>(true)) if (r != null) r.enabled = false;
                smoothFloorGO.SetActive(false);
                _deactivatedAssociatedFloors.Add(smoothFloorGO);
            }
        }

private void EliminateDefendersOnCollapsingStructure()
        {
            Bounds b = new Bounds(transform.position, Vector3.one * 2f);
            Collider mainCol = GetComponent<Collider>();
            if (mainCol != null) b = mainCol.bounds;

            float minHeight = transform.position.y + 0.6f;
            float horizontalRadius = Mathf.Max(b.extents.x, b.extents.z, 2.0f) + 0.8f;

            var defenders = Enemy.Defender.AllDefenders;
            if (defenders == null || defenders.Count == 0) return;

            System.Collections.Generic.List<Enemy.Defender> toEliminate = null;

            for (int i = 0; i < defenders.Count; i++)
            {
                var d = defenders[i];
                if (d == null || d.Health <= 0 || !d.gameObject.activeInHierarchy) continue;

                Vector3 defPos = d.transform.position;
                bool standingOnThis = false;

                // 1. Bắn raycast xuống dưới từ vị trí NPC kiểm tra có trúng collider công trình này không
                if (Physics.Raycast(defPos + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 2.5f))
                {
                    if (hit.collider != null && (hit.collider.transform.IsChildOf(transform) || hit.collider.transform == transform || (Root != null && hit.collider.transform.IsChildOf(Root.transform))))
                    {
                        standingOnThis = true;
                    }
                }

                // 2. Dự phòng: Kiểm tra vị trí đứng trên cao trong phạm vi ngang của công trình
                if (!standingOnThis && defPos.y >= minHeight)
                {
                    Vector3 diff = defPos - transform.position;
                    diff.y = 0;
                    if (diff.magnitude <= horizontalRadius)
                    {
                        standingOnThis = true;
                    }
                }

                if (standingOnThis)
                {
                    if (toEliminate == null) toEliminate = new System.Collections.Generic.List<Enemy.Defender>();
                    toEliminate.Add(d);
                }
            }

            if (toEliminate != null)
            {
                for (int i = 0; i < toEliminate.Count; i++)
                {
                    var def = toEliminate[i];
                    if (def != null && def.Health > 0)
                    {
                        Debug.Log($"<color=orange>[Structure Collapse]</color> NPC {def.name} hy sinh khi công trình {gameObject.name} bị phá hủy!");
                        def.TakeDamage(def.Health);
                        def.Die();
                    }
                }
            }
        }

private IEnumerator HandleDeath()
        {
            yield return UpdateNavMeshData.Rebake();
            // destruction here would be cool
            if (Root != null)
            {
                Root.gameObject.SetActive(false);
            }
            else
            {
                gameObject.SetActive(false);
            }

            if (NavMeshManager.Instance != null)
            {
                NavMeshManager.Instance.NavMeshUpdatedByObstacles();
            }
            AI.ThreatAwarePathfinding.Instance?.RecalculateThreatField();
            PrehistoricDinoBase.OnWallBreached(this);
        }

        [System.Serializable]
        private struct NavMeshUpdateData
        {
            [field: SerializeField] public NavMeshObstacle[] Obstacles { get; private set; }
            [field: SerializeField] public float DeathObstacleHeight { get; private set; }
            [field: SerializeField] public NavMeshSurface[] RebakeSurfacesOnDeath { get; private set; }
            [field: SerializeField] public GameObject[] EnableObjectsBeforeRebake { get; private set; }
            [field: SerializeField] public MonoBehaviour[] EnableComponentsBeforeRebake { get; private set; }

            /// <summary>
            /// Bake all <see cref="RebakeSurfacesOnDeath"/> after enabling all <see cref="EnableObjectsBeforeRebake"/> and <see cref="EnableComponentsBeforeRebake"/>
            /// </summary>
            public IEnumerator Rebake()
            {
                if (EnableObjectsBeforeRebake != null)
                {
                    foreach (GameObject gameObject in EnableObjectsBeforeRebake)
                    {
                        if (gameObject != null)
                        {
                            gameObject.SetActive(true);
                            gameObject.transform.SetParent(null, true);
                        }
                    }
                }

                if (EnableComponentsBeforeRebake != null)
                {
                    foreach (MonoBehaviour behaviour in EnableComponentsBeforeRebake)
                    {
                        if (behaviour != null)
                        {
                            behaviour.enabled = true;
                        }
                    }
                }

                yield return null;

                // Runtime NavMeshObstacle carving handles passage opening automatically.
                // Rebuilding surface at runtime during combat throws 'Failed to create agent' in Unity.
                yield return null;
            }

            /// <summary>
            /// Remove all NavMeshData from all <see cref="RebakeSurfacesOnDeath"/> and disable all <see cref="EnableObjectsBeforeRebake"/> and <see cref="EnableComponentsBeforeRebake"/>
            /// </summary>
            public void RemoveNavMeshData()
            {
                // Do not remove surface data here as it wipes out the whole level's NavMesh for agents.

                if (EnableObjectsBeforeRebake != null)
                {
                    foreach (GameObject gameObject in EnableObjectsBeforeRebake)
                    {
                        if (gameObject != null)
                        {
                            gameObject.SetActive(false);
                        }
                    }
                }

                if (EnableComponentsBeforeRebake != null)
                {
                    foreach (MonoBehaviour behaviour in EnableComponentsBeforeRebake)
                    {
                        if (behaviour != null)
                        {
                            behaviour.enabled = false;
                        }
                    }
                }
            }

            /// <summary>
            /// Shift all obstacles by the <see cref="DeathObstacleHeight"/>
            /// </summary>
            public void MoveObstacles()
            {
                if (Obstacles == null) return;

                foreach (NavMeshObstacle obstacle in Obstacles)
                {
                    if (obstacle != null)
                    {
                        Vector3 originalPosition = obstacle.transform.position;
                        obstacle.transform.position = new Vector3(originalPosition.x, DeathObstacleHeight, originalPosition.z);
                    }
                }
            }

            /// <summary>
            /// Restores all obstacles to the specified height.
            /// Note this only supports Y shifting obstacles.
            /// </summary>
            /// <param name="spawnHeight"></param>
            public void RestoreOriginalObstaclePosition(float spawnHeight)
            {
                if (Obstacles == null) return;

                foreach (NavMeshObstacle obstacle in Obstacles)
                {
                    if (obstacle != null)
                    {
                        Vector3 originalPosition = obstacle.transform.position;
                        obstacle.transform.position = new Vector3(originalPosition.x, spawnHeight, originalPosition.z);
                        obstacle.transform.SetParent(null, true);
                    }
                }
            }

            /// <summary>
            /// Removes all baked NavMeshData and destroys all related obstacles
            /// </summary>
            public void Destroy()
            {
                if (Obstacles != null)
                {
                    foreach (NavMeshObstacle obstacle in Obstacles)
                    {
                        if (obstacle != null)
                        {
                            Object.Destroy(obstacle.gameObject);
                        }
                    }
                }

                // Do not remove surface data on obstacle destroy.
            }
        }
    }

    /// <summary>
    /// Lưu bản gốc của Smooth Floor để khôi phục nguyên vẹn khi chơi lại hoặc chuyển màn mới.
    /// </summary>
    public class SmoothFloorMeshBackup : MonoBehaviour
    {
        public Mesh OriginalMesh { get; private set; }

        public void CaptureOriginal(Mesh mesh)
        {
            if (OriginalMesh == null && mesh != null)
            {
                OriginalMesh = mesh;
            }
        }

        public static void RestoreIfPresent(GameObject go)
        {
            if (go == null) return;
            if (go.TryGetComponent(out SmoothFloorMeshBackup backup) && backup.OriginalMesh != null)
            {
                if (go.TryGetComponent(out MeshFilter mf)) mf.sharedMesh = backup.OriginalMesh;
                if (go.TryGetComponent(out MeshCollider mc))
                {
                    mc.sharedMesh = null;
                    mc.sharedMesh = backup.OriginalMesh;
                    mc.enabled = true;
                }
            }
        }
    }
}
