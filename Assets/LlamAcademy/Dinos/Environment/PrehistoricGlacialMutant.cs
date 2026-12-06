using System.Collections;
using System.Collections.Generic;
using LlamAcademy.Dinos.Audio;
using LlamAcademy.Dinos.Enemy;
using LlamAcademy.Dinos.Player;
using LlamAcademy.Dinos.RoundManagement;
using LlamAcademy.Dinos.Unit;
using UnityEngine;
using UnityEngine.AI;

namespace LlamAcademy.Dinos.Environment
{
    public enum GlacialMutationType
    {
        FrostVelociraptor,
        BlizzardPterodactyl,
        GlacierAnkylosaurus,
        GlacialTRexBoss,
        GenericGlacial
    }

    /// <summary>
    /// Hệ thống khủng long biến dị băng hà dành riêng cho Bản đồ 3: "❄️ Đỉnh Núi Băng Tuyết" (Glacial Tundra).
    /// Khác biệt hoàn toàn về lối chơi so với Map 1 & Map 2:
    /// - Toàn bộ khủng long vùng băng miễn nhiễm làm chậm từ Tháp Băng (FrostTower).
    /// - Frost Velociraptor: +15% tốc độ gốc và tự kích hoạt Frost Dash (+35% tốc trong 1.5s) mỗi 5 giây khi giao tranh.
    /// - Blizzard Pterodactyl: Thả Cầu Băng (Frost Nova Orb) mỗi 4.5s, gây sát thương 35 và ĐÓNG BĂNG tháp/NPC 2.5s trong bán kính 4.5m.
    /// - Glacier Ankylosaurus: +35% HP, giảm 20% sát thương nhận vào, tự hồi 1.5% MaxHP/giây và làm chậm NPC áp sát.
    /// - Glacial T-Rex Boss: Thể tích 1.20x, +45% HP, gầm Bão Tuyết Cực Địa 12m (40 dmg, đóng băng tháp 3.0s, tự hồi 5% HP & tăng tốc đồng minh).
    /// </summary>
    [DisallowMultipleComponent]
    public class PrehistoricGlacialMutant : MonoBehaviour
    {
        [Header("Mutation Identity")]
        public GlacialMutationType MutationType = GlacialMutationType.GenericGlacial;
        public string MutantDisplayName = "Khủng Long Băng Hà";

        private Unit.Unit _unit;
        private NavMeshAgent _agent;
        private ParticleSystem _frostAura;

        private float _abilityTimer = 0f;
        private float _regenAccumulator = 0f;
        private float _lastChillTime = -99f;
        private bool _isDead = false;

        // Theo dõi các công trình/NPC đang bị đóng băng để đảm bảo luôn rã băng đúng hạn ngay cả khi quái chết
        private static readonly Dictionary<Unit.Unit, float> s_FrozenUntil = new Dictionary<Unit.Unit, float>();
        private static readonly Dictionary<Unit.Unit, GameObject> s_IceEncasements = new Dictionary<Unit.Unit, GameObject>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_FrozenUntil.Clear();
            s_IceEncasements.Clear();
        }

        public static void ClearAllFreezes()
        {
            foreach (var kvp in s_IceEncasements)
            {
                if (kvp.Value != null) Destroy(kvp.Value);
            }
            foreach (var kvp in s_FrozenUntil)
            {
                if (kvp.Key != null && kvp.Key.Health > 0)
                {
                    kvp.Key.enabled = true;
                    NavMeshAgent ag = kvp.Key.GetComponent<NavMeshAgent>();
                    if (ag != null && ag.enabled && ag.isOnNavMesh) ag.isStopped = false;
                }
            }
            s_IceEncasements.Clear();
            s_FrozenUntil.Clear();
        }

        public static void ApplyMutation(GameObject dinoObj)
        {
            if (dinoObj == null) return;
            if (dinoObj.GetComponent<PrehistoricGlacialMutant>() != null) return;

            dinoObj.AddComponent<PrehistoricGlacialMutant>();
        }

        private void Awake()
        {
            _unit = GetComponent<Unit.Unit>();
            _agent = GetComponent<NavMeshAgent>();

            IdentifyMutationType();
            ApplyVisualTransformations();
            ApplyStatMutations();

            if (_unit != null)
            {
                _unit.OnTakeDamage += HandleTakeDamage;
                _unit.OnDeath += HandleDeath;
            }
        }

        private void Start()
        {
            // Áp dụng tăng tốc trong Start() sau khi ConfigureNavMeshAgent() hoàn tất ở frame Spawn
            if (MutationType == GlacialMutationType.FrostVelociraptor)
            {
                if (_unit is PrehistoricDinoBase pDino)
                {
                    pDino.MultiplyMoveSpeed(1.15f);
                }
                else if (_agent != null)
                {
                    _agent.speed *= 1.15f;
                }
            }
        }

        private void OnDestroy()
        {
            if (_unit != null)
            {
                _unit.OnTakeDamage -= HandleTakeDamage;
                _unit.OnDeath -= HandleDeath;
            }
        }

        private void IdentifyMutationType()
        {
            string n = gameObject.name.ToLower();

            if (n.Contains("velociraptor") || n.Contains("raptor") || GetComponent<RunnerDino>() != null)
            {
                MutationType = GlacialMutationType.FrostVelociraptor;
                MutantDisplayName = "❄️ Frost Velociraptor";
            }
            else if (n.Contains("pterodactyl") || GetComponent<FlyingUnit>() != null)
            {
                MutationType = GlacialMutationType.BlizzardPterodactyl;
                MutantDisplayName = "🌨️ Blizzard Pterodactyl";
            }
            else if (n.Contains("ankylosaurus") || n.Contains("ankylo") || GetComponent<SiegeDino>() != null)
            {
                MutationType = GlacialMutationType.GlacierAnkylosaurus;
                MutantDisplayName = "🧊 Glacier Ankylosaurus";
            }
            else if (n.Contains("trex") || n.Contains("t-rex") || GetComponent<BossDino>() != null)
            {
                MutationType = GlacialMutationType.GlacialTRexBoss;
                MutantDisplayName = "👑❄️ Bạo Chúa Băng Hà";
            }
            else
            {
                MutationType = GlacialMutationType.GenericGlacial;
                MutantDisplayName = "❄️ Khủng Long Băng Tuyết";
            }
        }

        private void ApplyVisualTransformations()
        {
            if (MutationType == GlacialMutationType.GlacialTRexBoss)
            {
                transform.localScale *= 1.20f;
            }

            BuildFrostAura();
        }

        private void BuildFrostAura()
        {
            GameObject auraObj = new GameObject("[Glacial_Frost_Aura]");
            auraObj.transform.SetParent(transform, false);
            auraObj.transform.localPosition = Vector3.up * 0.8f;

            _frostAura = auraObj.AddComponent<ParticleSystem>();
            var main = _frostAura.main;
            main.loop = true;
            main.startLifetime = 1.3f;
            main.startSpeed = 0.9f;
            main.startSize = 0.24f;
            main.maxParticles = 32;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var col = main.startColor;
            col.mode = ParticleSystemGradientMode.Color;
            col.color = new Color(0.55f, 0.90f, 1.0f, 0.85f);

            var emission = _frostAura.emission;
            emission.rateOverTime = MutationType == GlacialMutationType.GlacialTRexBoss ? 28f : 14f;

            var shape = _frostAura.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = MutationType == GlacialMutationType.GlacialTRexBoss ? 2.4f : 1.0f;

            var velOverLifetime = _frostAura.velocityOverLifetime;
            velOverLifetime.enabled = true;
            velOverLifetime.x = new ParticleSystem.MinMaxCurve(-0.45f, 0.45f);
            velOverLifetime.y = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            velOverLifetime.z = new ParticleSystem.MinMaxCurve(-0.45f, 0.45f);

            var psRenderer = auraObj.GetComponent<ParticleSystemRenderer>();
            Material snowMat = Resources.Load<Material>("Materials/Particle_SnowFlurry");
            if (snowMat != null)
            {
                psRenderer.material = snowMat;
            }
            else
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    Material mat = new Material(shader);
                    mat.color = new Color(0.65f, 0.92f, 1.0f, 0.9f);
                    psRenderer.material = mat;
                }
            }
        }

        private void ApplyStatMutations()
        {
            if (_unit == null) return;

            // Toàn bộ sinh vật vùng băng miễn nhiễm làm chậm từ Tháp Băng (FrostTower)
            _unit.IsSlowImmune = true;

            float hpMultiplier = MutationType switch
            {
                GlacialMutationType.GlacialTRexBoss => 1.45f,
                GlacialMutationType.GlacierAnkylosaurus => 1.35f,
                GlacialMutationType.FrostVelociraptor => 1.15f,
                _ => 1.20f
            };

            int currentMax = _unit.MaxHealth > 0 ? _unit.MaxHealth : 250;
            int mutatedHp = Mathf.RoundToInt(currentMax * hpMultiplier);
            _unit.MaxHealth = mutatedHp;
            _unit.Health = mutatedHp;

            if (MutationType == GlacialMutationType.GlacierAnkylosaurus)
            {
                // Lớp giáp băng vĩnh cửu giảm thêm 20% sát thương nhận vào
                _unit.IncomingDamageMultiplier = 0.80f;
            }

            _unit.EnsureHealthBarAttached();
        }

        private void Update()
        {
            if (_isDead || _unit == null || _unit.Health <= 0) return;

            // Chỉ kích hoạt kỹ năng chủ động và hồi máu trong pha chiến đấu
            if (!Unit.Unit.IsCombatActive()) return;

            _abilityTimer += Time.deltaTime;

            if (MutationType == GlacialMutationType.FrostVelociraptor && _abilityTimer >= 5.0f)
            {
                _abilityTimer = 0f;
                if (_unit is PrehistoricDinoBase pDino)
                {
                    pDino.ApplyPrimalFrenzy(1.5f, 1.35f);
                }
            }
            else if (MutationType == GlacialMutationType.BlizzardPterodactyl && _abilityTimer >= 4.5f)
            {
                _abilityTimer = 0f;
                DropFrostBomb();
            }
            else if (MutationType == GlacialMutationType.GlacialTRexBoss && _abilityTimer >= 8.0f)
            {
                _abilityTimer = 0f;
                UnleashArcticFreezeRoar();
            }
            else if (MutationType == GlacialMutationType.GlacierAnkylosaurus)
            {
                // Tự hồi 1.5% MaxHP mỗi giây nhờ giáp băng kết tinh
                if (_unit.Health < _unit.MaxHealth)
                {
                    _regenAccumulator += (_unit.MaxHealth * 0.015f) * Time.deltaTime;
                    if (_regenAccumulator >= 1f)
                    {
                        int healAmt = Mathf.FloorToInt(_regenAccumulator);
                        _regenAccumulator -= healAmt;
                        _unit.Health = Mathf.Min(_unit.MaxHealth, _unit.Health + healAmt);
                        if (_unit.ActiveHealthBar != null && _unit.MaxHealth > 0)
                        {
                            _unit.ActiveHealthBar.SetProgress((float)_unit.Health / _unit.MaxHealth);
                        }
                    }
                }
            }
        }

        private void DropFrostBomb()
        {
            Vector3 dropPos = transform.position + Vector3.down * 0.6f;
            GameObject bomb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bomb.name = "Blizzard_Frost_Bomb";
            bomb.transform.position = dropPos;
            bomb.transform.localScale = Vector3.one * 0.78f;

            Collider bombCol = bomb.GetComponent<Collider>();
            if (bombCol != null)
            {
                bombCol.isTrigger = true;
                foreach (var myCol in GetComponentsInChildren<Collider>(true))
                {
                    if (myCol != null) Physics.IgnoreCollision(bombCol, myCol);
                }
            }

            var r = bomb.GetComponent<Renderer>();
            if (r != null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                Material bMat = new Material(s);
                bMat.color = new Color(0.45f, 0.90f, 1.0f);
                if (bMat.HasProperty("_EmissionColor"))
                {
                    bMat.EnableKeyword("_EMISSION");
                    bMat.SetColor("_EmissionColor", new Color(0.35f, 0.85f, 1.0f) * 2.8f);
                }
                r.material = bMat;
            }

            var rb = bomb.AddComponent<Rigidbody>();
            rb.mass = 2.0f;
            rb.useGravity = true;
            rb.linearVelocity = Vector3.down * 6.5f;

            var bombScript = bomb.AddComponent<FrostBombExplosion>();
            bombScript.Owner = gameObject;
        }

        private void UnleashArcticFreezeRoar()
        {
            PrehistoricAudioManager.Instance?.PlayDinoSound("trex");

            GameObject waveObj = new GameObject("[Arctic_Roar_VFX]");
            waveObj.transform.position = transform.position + Vector3.up * 0.4f;
            var light = waveObj.AddComponent<Light>();
            light.color = new Color(0.35f, 0.85f, 1.0f);
            light.range = 16f;
            light.intensity = 4.5f;
            Destroy(waveObj, 1.4f);

            CreateFrostRing(transform.position, 2.5f, 11.5f);

            // Đóng băng & gây sát thương mọi tháp và lính NPC trong 12m
            Collider[] hits = Physics.OverlapSphere(transform.position, 12.0f);
            HashSet<Unit.Unit> processed = new HashSet<Unit.Unit>();
            foreach (var hit in hits)
            {
                Unit.Unit targetUnit = hit.GetComponent<Unit.Unit>() ?? hit.GetComponentInParent<Unit.Unit>();
                if (targetUnit == null || targetUnit.Health <= 0 || !processed.Add(targetUnit)) continue;
                if (targetUnit is PrehistoricDinoBase || targetUnit is Dino || targetUnit is FlyingUnit) continue;

                targetUnit.TakeDamage(40);
                if (!(targetUnit is Wall) && !(targetUnit is PrehistoricVillageBase))
                {
                    FreezeDefenseUnit(targetUnit, 3.0f);
                }
            }

            // Tự hồi 5% MaxHP & tăng tốc đồng minh băng xung quanh
            if (_unit != null && _unit.MaxHealth > 0)
            {
                int heal = Mathf.RoundToInt(_unit.MaxHealth * 0.05f);
                _unit.Health = Mathf.Min(_unit.MaxHealth, _unit.Health + heal);
                if (_unit.ActiveHealthBar != null)
                {
                    _unit.ActiveHealthBar.SetProgress((float)_unit.Health / _unit.MaxHealth);
                }
            }

            var nearbyAllies = FindObjectsByType<PrehistoricGlacialMutant>(FindObjectsSortMode.None);
            foreach (var m in nearbyAllies)
            {
                if (m != null && m != this && Vector3.Distance(transform.position, m.transform.position) <= 12f)
                {
                    if (m._unit is PrehistoricDinoBase pAlly)
                    {
                        pAlly.ApplyPrimalFrenzy(4.0f, 1.20f);
                    }
                }
            }

            PrehistoricGameplayManager.Instance?.ShowAnnouncement("❄️ BẠO CHÚA BĂNG HÀ PHÁT ĐỘNG BÃO TUYẾT ĐÓNG BĂNG THÁP!", 2.5f);
        }

        private void HandleTakeDamage(IDamageable damageable, int damage)
        {
            if (_isDead || !Unit.Unit.IsCombatActive()) return;

            // Glacier Ankylosaurus: Khi chịu đòn sẽ làm lạnh/đóng băng ngắn các NPC Defender đứng gần trong 4.5m
            if (MutationType == GlacialMutationType.GlacierAnkylosaurus && damage > 4 && Time.time >= _lastChillTime + 2.0f)
            {
                _lastChillTime = Time.time;
                Collider[] hits = Physics.OverlapSphere(transform.position, 4.5f);
                foreach (var hit in hits)
                {
                    Defender def = hit.GetComponent<Defender>() ?? hit.GetComponentInParent<Defender>();
                    if (def != null && def.Health > 0)
                    {
                        FreezeDefenseUnit(def, 1.2f);
                    }
                }
            }
        }

        private void HandleDeath(IDamageable diedObject)
        {
            if (_isDead) return;
            _isDead = true;

            if (MutationType == GlacialMutationType.GlacialTRexBoss)
            {
                bool isDefenseMode = PrehistoricGameModeManager.Instance == null ||
                                     PrehistoricGameModeManager.Instance.CurrentMode == PrehistoricGameMode.TowerDefense;
                if (isDefenseMode && TowerPlacer.Instance != null)
                {
                    TowerPlacer.Instance.AddGold(180);
                    PrehistoricGameplayManager.Instance?.ShowAnnouncement("🏆 BẠO CHÚA BĂNG HÀ ĐÃ BỊ HẠ GỤC! THƯỞNG +180 VÀNG! 🏆", 4.0f);
                }
            }
        }

        /// <summary>
        /// Đóng băng tháp phòng thủ hoặc lính NPC bằng coroutine chạy trên host bền vững (không mất khi quái chết).
        /// </summary>
        public static void FreezeDefenseUnit(Unit.Unit target, float duration)
        {
            if (target == null || target.Health <= 0 || duration <= 0f) return;
            if (target is PrehistoricDinoBase || target is Dino || target is FlyingUnit || target is Wall || target is PrehistoricVillageBase)
            {
                return;
            }

            MonoBehaviour host = (MonoBehaviour)PrehistoricGlacialMapTheme.Instance ?? PrehistoricGameplayManager.Instance;
            if (host == null) return;

            bool alreadyFrozen = s_FrozenUntil.TryGetValue(target, out float prevEnd) && Time.time < prevEnd;
            s_FrozenUntil[target] = Mathf.Max(prevEnd, Time.time + duration);

            if (!alreadyFrozen)
            {
                host.StartCoroutine(FreezeUnitRoutine(target));
            }
        }

        private static IEnumerator FreezeUnitRoutine(Unit.Unit target)
        {
            if (target == null) yield break;

            target.enabled = false;
            NavMeshAgent defAgent = target.GetComponent<NavMeshAgent>();
            bool prevAgentStopped = false;
            if (defAgent != null && defAgent.enabled && defAgent.isOnNavMesh)
            {
                prevAgentStopped = defAgent.isStopped;
                defAgent.isStopped = true;
            }

            // Bọc khối băng mờ quanh tháp/NPC bị đóng băng để nhìn rõ trên chiến trường
            GameObject iceBlock = GameObject.CreatePrimitive(PrimitiveType.Cube);
            iceBlock.name = "[Frozen_Ice_Block]";
            iceBlock.transform.position = target.transform.position + Vector3.up * 1.4f;
            iceBlock.transform.localScale = new Vector3(2.2f, 2.8f, 2.2f);
            var col = iceBlock.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var rend = iceBlock.GetComponent<Renderer>();
            if (rend != null)
            {
                Shader s = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                Material mat = new Material(s);
                mat.color = new Color(0.45f, 0.88f, 1.0f, 0.35f);
                rend.material = mat;
            }
            s_IceEncasements[target] = iceBlock;

            while (target != null && target.Health > 0 && s_FrozenUntil.TryGetValue(target, out float endTime) && Time.time < endTime)
            {
                yield return null;
            }

            if (s_IceEncasements.TryGetValue(target, out GameObject oldIce) && oldIce != null)
            {
                Destroy(oldIce);
            }
            s_IceEncasements.Remove(target);
            s_FrozenUntil.Remove(target);

            if (target != null && target.Health > 0)
            {
                target.enabled = true;
                if (defAgent != null && defAgent.enabled && defAgent.isOnNavMesh)
                {
                    defAgent.isStopped = prevAgentStopped;
                }
            }
        }

        public static void CreateFrostRing(Vector3 position, float duration, float diameter = 4.2f)
        {
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Glacial_Frost_Ring";
            ring.transform.position = new Vector3(position.x, 0.04f, position.z);
            ring.transform.localScale = new Vector3(diameter, 0.01f, diameter);

            var c = ring.GetComponent<Collider>();
            if (c != null) Destroy(c);

            var r = ring.GetComponent<Renderer>();
            if (r != null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                Material mat = new Material(s);
                mat.color = new Color(0.45f, 0.88f, 1.0f, 0.78f);
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(0.35f, 0.80f, 1.0f) * 2.0f);
                }
                r.material = mat;
            }

            Destroy(ring, duration);
        }
    }

    /// <summary>
    /// Quả cầu băng rơi từ Blizzard Pterodactyl xuống đóng băng tháp và NPC.
    /// </summary>
    public class FrostBombExplosion : MonoBehaviour
    {
        public GameObject Owner;
        private bool _detonated = false;

        private void Start()
        {
            Destroy(gameObject, 4.0f);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_detonated || other == null) return;
            if (Owner != null && other.transform.IsChildOf(Owner.transform)) return;
            if (other.GetComponentInParent<PrehistoricDinoBase>() != null ||
                other.GetComponentInParent<Dino>() != null ||
                other.GetComponentInParent<FlyingUnit>() != null)
            {
                return;
            }
            Detonate();
        }

        private void Update()
        {
            if (!_detonated && transform.position.y <= 0.35f)
            {
                Detonate();
            }
        }

        private void Detonate()
        {
            if (_detonated) return;
            _detonated = true;

            Vector3 pos = new Vector3(transform.position.x, 0.1f, transform.position.z);

            Collider[] hits = Physics.OverlapSphere(pos, 4.5f);
            HashSet<Unit.Unit> processed = new HashSet<Unit.Unit>();
            foreach (var hit in hits)
            {
                Unit.Unit target = hit.GetComponent<Unit.Unit>() ?? hit.GetComponentInParent<Unit.Unit>();
                if (target == null || target.Health <= 0 || !processed.Add(target)) continue;
                if (target is PrehistoricDinoBase || target is Dino || target is FlyingUnit) continue;

                target.TakeDamage(35);
                if (!(target is Wall) && !(target is PrehistoricVillageBase))
                {
                    PrehistoricGlacialMutant.FreezeDefenseUnit(target, 2.5f);
                }
            }

            PrehistoricGlacialMutant.CreateFrostRing(pos, 2.2f, 4.5f);

            GameObject fx = new GameObject("[Frost_Bomb_Detonation]");
            fx.transform.position = pos + Vector3.up * 0.6f;
            var l = fx.AddComponent<Light>();
            l.color = new Color(0.40f, 0.88f, 1.0f);
            l.range = 6f;
            l.intensity = 4.0f;
            Destroy(fx, 0.8f);

            Destroy(gameObject);
        }
    }
}
