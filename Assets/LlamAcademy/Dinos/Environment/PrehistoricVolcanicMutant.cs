using System.Collections;
using System.Collections.Generic;
using LlamAcademy.Dinos.Audio;
using LlamAcademy.Dinos.Player;
using LlamAcademy.Dinos.RoundManagement;
using LlamAcademy.Dinos.Unit;
using UnityEngine;
using UnityEngine.AI;

namespace LlamAcademy.Dinos.Environment
{
    public enum VolcanicMutationType
    {
        MagmaRaptor,
        InfernoPterodactyl,
        ObsidianAnkylosaurus,
        VolcanicTRexBoss,
        GenericMagma
    }

    /// <summary>
    /// Hệ thống khủng long biến dị núi lửa dành riêng cho Bản đồ 2: "🌋 Hẻm Núi Dung Nham" (Volcanic Gorge).
    /// - Magma Raptor: +25% tốc độ di chuyển (áp dụng sau ConfigureNavMeshAgent), khi chết phát nổ dung nham (50 dmg lan 3.5m + vũng lửa 3s).
    /// - Inferno Pterodactyl: Trong chiến đấu bay lượn thả bom dung nham xuống tháp & NPC bên dưới (bỏ qua va chạm chính thân chủ để không nổ giữa trời).
    /// - Obsidian Ankylosaurus: Giảm 25% sát thương nhận vào và phản 25% sát thương lửa vào kẻ tấn công / tháp gần nhất.
    /// - Volcanic T-Rex Boss: Thể tích 1.25x, +45% HP, gầm sóng xung kích dung nham 10m (45 dmg) và kích nộ Raptor đồng minh.
    /// </summary>
    [DisallowMultipleComponent]
    public class PrehistoricVolcanicMutant : MonoBehaviour
    {
        [Header("Mutation Identity")]
        public VolcanicMutationType MutationType = VolcanicMutationType.GenericMagma;
        public string MutantDisplayName = "Khủng Long Nham Thạch";

        private Unit.Unit _unit;
        private NavMeshAgent _agent;
        private ParticleSystem _emberAura;

        private float _abilityTimer = 0f;
        private float _lastReflectTime = -99f;
        private bool _isDead = false;
        private bool _isFrenzied = false;
        private float _frenzyEndTime = 0f;
        private float _frenzyOriginalSpeed = 0f;

        public static void ApplyMutation(GameObject dinoObj)
        {
            if (dinoObj == null) return;
            if (dinoObj.GetComponent<PrehistoricVolcanicMutant>() != null) return;

            dinoObj.AddComponent<PrehistoricVolcanicMutant>();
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
            // Áp dụng tăng tốc trong Start() SAU khi PrehistoricGameplayManager / DinoSpawner hoàn tất ConfigureNavMeshAgent(),
            // đảm bảo Agent.speed không bị ghi đè ngược về MoveSpeed mặc định.
            if (MutationType == VolcanicMutationType.MagmaRaptor)
            {
                if (_unit is PrehistoricDinoBase pDino)
                {
                    pDino.MultiplyMoveSpeed(1.25f);
                }
                else if (_agent != null)
                {
                    _agent.speed *= 1.25f;
                }

                if (_agent != null)
                {
                    _agent.acceleration *= 1.35f;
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
                MutationType = VolcanicMutationType.MagmaRaptor;
                MutantDisplayName = "🌋 Magma Velociraptor";
            }
            else if (n.Contains("pterodactyl") || GetComponent<FlyingUnit>() != null)
            {
                MutationType = VolcanicMutationType.InfernoPterodactyl;
                MutantDisplayName = "🔥 Inferno Pterodactyl";
            }
            else if (n.Contains("ankylosaurus") || n.Contains("ankylo") || GetComponent<SiegeDino>() != null)
            {
                MutationType = VolcanicMutationType.ObsidianAnkylosaurus;
                MutantDisplayName = "🛡️ Obsidian Ankylosaurus";
            }
            else if (n.Contains("trex") || n.Contains("t-rex") || GetComponent<BossDino>() != null)
            {
                MutationType = VolcanicMutationType.VolcanicTRexBoss;
                MutantDisplayName = "👑🌋 Bạo Chúa T-Rex Nham Thạch";
            }
            else
            {
                MutationType = VolcanicMutationType.GenericMagma;
                MutantDisplayName = "🌋 Khủng Long Dung Nham";
            }
        }

        private void ApplyVisualTransformations()
        {
            var renderers = GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers)
            {
                if (r is ParticleSystemRenderer) continue;

                foreach (var mat in r.sharedMaterials)
                {
                    if (mat != null && mat.HasProperty("_EmissionColor"))
                    {
                        mat.DisableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", Color.black);
                    }
                }
            }

            if (MutationType == VolcanicMutationType.VolcanicTRexBoss)
            {
                transform.localScale *= 1.25f;
            }

            BuildEmberAura();
        }

        private void BuildEmberAura()
        {
            GameObject auraObj = new GameObject("[Volcanic_Ember_Aura]");
            auraObj.transform.SetParent(transform, false);
            auraObj.transform.localPosition = Vector3.up * 0.8f;

            _emberAura = auraObj.AddComponent<ParticleSystem>();
            var main = _emberAura.main;
            main.loop = true;
            main.startLifetime = 1.2f;
            main.startSpeed = 1.2f;
            main.startSize = 0.25f;
            main.maxParticles = 35;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var col = main.startColor;
            col.mode = ParticleSystemGradientMode.Color;
            col.color = new Color(1.0f, 0.45f, 0.10f, 0.85f);

            var emission = _emberAura.emission;
            emission.rateOverTime = MutationType == VolcanicMutationType.VolcanicTRexBoss ? 30f : 15f;

            var shape = _emberAura.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = MutationType == VolcanicMutationType.VolcanicTRexBoss ? 2.5f : 1.0f;

            var velOverLifetime = _emberAura.velocityOverLifetime;
            velOverLifetime.enabled = true;
            velOverLifetime.x = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            velOverLifetime.y = new ParticleSystem.MinMaxCurve(1.5f, 2.5f);
            velOverLifetime.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);

            var psRenderer = auraObj.GetComponent<ParticleSystemRenderer>();
            Material emberMat = Resources.Load<Material>("Materials/Particle_LavaEmber");
            if (emberMat != null)
            {
                psRenderer.material = emberMat;
            }
        }

        private void ApplyStatMutations()
        {
            if (_unit != null)
            {
                float hpMultiplier = MutationType switch
                {
                    VolcanicMutationType.VolcanicTRexBoss => 1.45f,
                    VolcanicMutationType.ObsidianAnkylosaurus => 1.30f,
                    VolcanicMutationType.MagmaRaptor => 1.15f,
                    _ => 1.20f
                };

                int currentMax = _unit.MaxHealth > 0 ? _unit.MaxHealth : 250;
                int mutatedHp = Mathf.RoundToInt(currentMax * hpMultiplier);
                _unit.MaxHealth = mutatedHp;
                _unit.Health = mutatedHp;

                if (MutationType == VolcanicMutationType.ObsidianAnkylosaurus)
                {
                    // Giảm thêm 25% sát thương nhận vào nhờ lớp giáp hắc diệu thạch
                    _unit.IncomingDamageMultiplier = 0.75f;
                }

                _unit.EnsureHealthBarAttached();
            }
        }

        private void Update()
        {
            if (_isDead) return;

            // Chỉ kích hoạt kỹ năng chủ động khi trận đấu thực sự diễn ra (tránh nổ bom/sóng xung kích lúc đang dàn trận)
            if (!Unit.Unit.IsCombatActive()) return;

            _abilityTimer += Time.deltaTime;

            if (MutationType == VolcanicMutationType.InfernoPterodactyl && _abilityTimer >= 4.0f)
            {
                _abilityTimer = 0f;
                DropMagmaBomb();
            }
            else if (MutationType == VolcanicMutationType.VolcanicTRexBoss && _abilityTimer >= 8.5f)
            {
                _abilityTimer = 0f;
                UnleashVolcanicShockwave();
            }
        }

        /// <summary>
        /// Kỹ năng Pterodactyl Hỏa Ngục: Thả bom dung nham thiêu đốt tháp và NPC bên dưới khi bay qua.
        /// </summary>
        private void DropMagmaBomb()
        {
            Vector3 dropPos = transform.position + Vector3.down * 0.6f;
            GameObject bomb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bomb.name = "Inferno_Magma_Bomb";
            bomb.transform.position = dropPos;
            bomb.transform.localScale = Vector3.one * 0.75f;

            Collider bombCol = bomb.GetComponent<Collider>();
            if (bombCol != null)
            {
                bombCol.isTrigger = true;
                // Bỏ qua va chạm với chính Pterodactyl để bom rơi xuống tới tháp/mặt đất thay vì nổ trên không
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
                bMat.color = new Color(1f, 0.25f, 0.05f);
                if (bMat.HasProperty("_EmissionColor"))
                {
                    bMat.EnableKeyword("_EMISSION");
                    bMat.SetColor("_EmissionColor", new Color(1f, 0.35f, 0.05f) * 3f);
                }
                r.material = bMat;
            }

            var rb = bomb.AddComponent<Rigidbody>();
            rb.mass = 2.0f;
            rb.useGravity = true;
            rb.linearVelocity = Vector3.down * 6.5f;

            var bombScript = bomb.AddComponent<MagmaBombExplosion>();
            bombScript.Owner = gameObject;
        }

        /// <summary>
        /// Kỹ năng Bạo Chúa T-Rex Nham Thạch: Gầm thét tạo sóng xung kích lửa địa chấn và kích nộ Raptor.
        /// </summary>
        private void UnleashVolcanicShockwave()
        {
            PrehistoricAudioManager.Instance?.PlayDinoSound("trex");

            GameObject waveObj = new GameObject("[Lava_Shockwave_VFX]");
            waveObj.transform.position = transform.position + Vector3.up * 0.3f;
            var light = waveObj.AddComponent<Light>();
            light.color = new Color(1f, 0.4f, 0.05f);
            light.range = 14f;
            light.intensity = 4.5f;
            Destroy(waveObj, 1.2f);

            CreateScorchedGround(transform.position, 2.5f, 10.0f);

            Collider[] hits = Physics.OverlapSphere(transform.position, 10.0f);
            foreach (var hit in hits)
            {
                Unit.Unit targetUnit = hit.GetComponent<Unit.Unit>() ?? hit.GetComponentInParent<Unit.Unit>();
                if (targetUnit != null && targetUnit.Health > 0 &&
                    !(targetUnit is PrehistoricDinoBase) && !(targetUnit is Dino) && !(targetUnit is FlyingUnit))
                {
                    targetUnit.TakeDamage(45);
                }
            }

            var nearbyMutants = FindObjectsByType<PrehistoricVolcanicMutant>(FindObjectsSortMode.None);
            foreach (var m in nearbyMutants)
            {
                if (m != null && m.MutationType == VolcanicMutationType.MagmaRaptor && Vector3.Distance(transform.position, m.transform.position) <= 12f)
                {
                    m.ApplyFrenzyBuff(4.5f);
                }
            }

            if (PrehistoricGameplayManager.Instance != null)
            {
                PrehistoricGameplayManager.Instance.ShowAnnouncement("🌋 BẠO CHÚA T-REX PHÁT ĐỘNG SÓNG XUNG KÍCH DUNG NHAM!", 2.5f);
            }
        }

        public void ApplyFrenzyBuff(float duration)
        {
            if (_unit is PrehistoricDinoBase pDino)
            {
                pDino.ApplyPrimalFrenzy(duration, 1.35f);
                return;
            }

            if (_agent != null)
            {
                _frenzyEndTime = Mathf.Max(_frenzyEndTime, Time.time + duration);
                if (!_isFrenzied)
                {
                    StartCoroutine(FrenzyRoutine());
                }
            }
        }

        private IEnumerator FrenzyRoutine()
        {
            _isFrenzied = true;
            _frenzyOriginalSpeed = _agent.speed;
            _agent.speed = _frenzyOriginalSpeed * 1.35f;

            while (Time.time < _frenzyEndTime && !_isDead)
            {
                yield return null;
            }

            if (_agent != null)
            {
                _agent.speed = _frenzyOriginalSpeed;
            }
            _isFrenzied = false;
        }

        private void HandleTakeDamage(IDamageable damageable, int damage)
        {
            if (_isDead || !Unit.Unit.IsCombatActive()) return;

            // Khủng long Obsidian Ankylosaurus: Phản 25% sát thương lửa lên mục tiêu/tháp tấn công gần nhất
            if (MutationType == VolcanicMutationType.ObsidianAnkylosaurus && damage > 5 && Time.time >= _lastReflectTime + 0.35f)
            {
                _lastReflectTime = Time.time;
                int reflectDmg = Mathf.Max(4, Mathf.RoundToInt(damage * 0.25f));

                Unit.Unit bestTarget = null;
                float bestDist = float.MaxValue;
                Collider[] hits = Physics.OverlapSphere(transform.position, 18.0f);
                foreach (var hit in hits)
                {
                    Unit.Unit target = hit.GetComponent<Unit.Unit>() ?? hit.GetComponentInParent<Unit.Unit>();
                    if (target == null || target.Health <= 0) continue;
                    if (target is PrehistoricDinoBase || target is Dino || target is FlyingUnit) continue;

                    float d = Vector3.Distance(transform.position, target.transform.position);
                    // Ưu tiên tháp canh / lính NPC gây sát thương hơn là tường rào vô tri
                    if (!(target is Wall) && d < bestDist)
                    {
                        bestDist = d;
                        bestTarget = target;
                    }
                    else if (bestTarget == null && d <= 4.5f)
                    {
                        bestTarget = target;
                    }
                }

                if (bestTarget != null)
                {
                    bestTarget.TakeDamage(reflectDmg);
                    SpawnReflectSpark(bestTarget.transform.position + Vector3.up * 1.5f);
                }
            }
        }

        private void SpawnReflectSpark(Vector3 targetPos)
        {
            GameObject beamObj = new GameObject("[Obsidian_Reflect_Spark]");
            var lr = beamObj.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.startWidth = 0.22f;
            lr.endWidth = 0.08f;
            lr.useWorldSpace = true;
            Shader s = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (s != null) lr.material = new Material(s);
            lr.startColor = new Color(1f, 0.45f, 0.05f, 1f);
            lr.endColor = new Color(1f, 0.85f, 0.2f, 0.8f);
            lr.SetPosition(0, transform.position + Vector3.up * 1.4f);
            lr.SetPosition(1, targetPos);
            Destroy(beamObj, 0.22f);
        }

        private void HandleDeath(IDamageable diedObject)
        {
            if (_isDead) return;
            _isDead = true;

            if (MutationType == VolcanicMutationType.MagmaRaptor)
            {
                TriggerMagmaDeathExplosion();
            }
            else if (MutationType == VolcanicMutationType.VolcanicTRexBoss)
            {
                TriggerBossDeathVolcano();
            }
        }

        private void TriggerMagmaDeathExplosion()
        {
            Vector3 pos = transform.position;

            GameObject explosionGo = new GameObject("[Magma_Death_Explosion]");
            explosionGo.transform.position = pos + Vector3.up * 0.5f;

            var light = explosionGo.AddComponent<Light>();
            light.color = new Color(1f, 0.35f, 0.05f);
            light.range = 7f;
            light.intensity = 5.0f;
            Destroy(explosionGo, 1.0f);

            Collider[] hits = Physics.OverlapSphere(pos, 3.8f);
            foreach (var hit in hits)
            {
                Unit.Unit target = hit.GetComponent<Unit.Unit>() ?? hit.GetComponentInParent<Unit.Unit>();
                if (target != null && target.Health > 0 &&
                    !(target is PrehistoricDinoBase) && !(target is Dino) && !(target is FlyingUnit))
                {
                    target.TakeDamage(50);
                }
            }

            CreateScorchedGround(pos, 3.0f, 3.2f);
        }

        private void TriggerBossDeathVolcano()
        {
            bool isDefenseMode = PrehistoricGameModeManager.Instance == null ||
                                 PrehistoricGameModeManager.Instance.CurrentMode == PrehistoricGameMode.TowerDefense;
            if (isDefenseMode && TowerPlacer.Instance != null)
            {
                TowerPlacer.Instance.AddGold(150);
                PrehistoricGameplayManager.Instance?.ShowAnnouncement("🏆 BẠO CHÚA DUNG NHAM ĐÃ BỊ HẠ GỤC! THƯỞNG ĐẶC BIỆT +150 VÀNG! 🏆", 4.0f);
            }
        }

        public static void CreateScorchedGround(Vector3 position, float duration, float diameter = 3.2f)
        {
            GameObject scorch = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            scorch.name = "Scorched_Lava_Puddle";
            scorch.transform.position = new Vector3(position.x, 0.04f, position.z);
            scorch.transform.localScale = new Vector3(diameter, 0.01f, diameter);

            var c = scorch.GetComponent<Collider>();
            if (c != null) Destroy(c);

            var r = scorch.GetComponent<Renderer>();
            if (r != null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                Material mat = new Material(s);
                mat.color = new Color(0.95f, 0.30f, 0.05f, 0.75f);
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(1f, 0.30f, 0.05f) * 2.5f);
                }
                r.material = mat;
            }

            Destroy(scorch, duration);
        }
    }

    /// <summary>
    /// Viên bom nham thạch rơi từ Pterodactyl hỏa ngục.
    /// </summary>
    public class MagmaBombExplosion : MonoBehaviour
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

            Collider[] hits = Physics.OverlapSphere(pos, 4.0f);
            foreach (var hit in hits)
            {
                Unit.Unit target = hit.GetComponent<Unit.Unit>() ?? hit.GetComponentInParent<Unit.Unit>();
                if (target != null && target.Health > 0 &&
                    !(target is PrehistoricDinoBase) && !(target is Dino) && !(target is FlyingUnit))
                {
                    target.TakeDamage(55);
                }
            }

            PrehistoricVolcanicMutant.CreateScorchedGround(pos, 2.2f, 3.6f);

            GameObject fx = new GameObject("[Magma_Bomb_Detonation]");
            fx.transform.position = pos + Vector3.up * 0.6f;
            var l = fx.AddComponent<Light>();
            l.color = new Color(1f, 0.35f, 0.05f);
            l.range = 6f;
            l.intensity = 4.5f;
            Destroy(fx, 0.8f);

            Destroy(gameObject);
        }
    }
}
