using System.Collections;
using System.Collections.Generic;
using LlamAcademy.Dinos.RoundManagement;
using UnityEngine;

namespace LlamAcademy.Dinos.Unit
{
    public class ArcherTower : Unit
    {
        [Header("Archer Mechanics")]
        [SerializeField] private float AttackRange = 15.0f;
        [SerializeField] private float FireInterval = 1.0f;
        [SerializeField] private int ArrowDamage = 28;
        [SerializeField] private float ArrowSpeed = 24.0f;
        [SerializeField] private LayerMask EnemyLayers;
        [SerializeField] private Transform BowPivot;
        [SerializeField] private Transform FirePoint;
        [SerializeField] private GameObject ArrowPrefab;

        private float LastFireTime;
        private Collider[] OverlapBuffer = new Collider[64];

        protected override void Start()
        {
            base.Start();
            AttackRange = 20.0f;
            if (EnemyLayers.value == 0)
            {
                EnemyLayers = (1 << 8) | (1 << 7) | LayerMask.GetMask("Dinos", "Default");
            }
            if (FirePoint == null)
            {
                GameObject fp = new GameObject("FirePoint");
                fp.transform.SetParent(transform);
                fp.transform.localPosition = new Vector3(0, 4.5f, 0);
                FirePoint = fp.transform;
            }
            if (BowPivot == null) BowPivot = FirePoint;
        }

        protected override void Update()
        {
            base.Update();

            if (!IsCombatActive()) return;

            Collider target = FindTarget();
            if (target != null)
            {
                // Smoothly aim BowPivot toward target
                Vector3 aimDir = (target.bounds.center - FirePoint.position).normalized;
                if (aimDir != Vector3.zero && BowPivot != null)
                {
                    BowPivot.rotation = Quaternion.Slerp(BowPivot.rotation, Quaternion.LookRotation(aimDir), Time.deltaTime * 8f);
                }

                if (Time.time >= LastFireTime + FireInterval)
                {
                    LastFireTime = Time.time;
                    ShootArrow(target);
                }
            }
        }

        private Collider FindTarget()
        {
            Vector3 basePos = PrehistoricVillageBase.Instance != null 
                ? PrehistoricVillageBase.Instance.transform.position 
                : new Vector3(-2.23f, 0f, -38.26f);

            Collider bestTarget = null;
            float bestScore = float.MinValue;

            // 1. Quét trực tiếp ActiveDinos (cực nhanh, không lo nghẽn bộ đệm PhysX)
            if (PrehistoricDinoBase.ActiveDinos != null)
            {
                foreach (var dino in PrehistoricDinoBase.ActiveDinos)
                {
                    if (dino == null || dino.Health <= 0 || !dino.gameObject.activeInHierarchy) continue;
                    float distToTower = Vector3.Distance(transform.position, dino.transform.position);
                    if (distToTower > AttackRange) continue;

                    Collider col = dino.GetComponent<Collider>() ?? dino.GetComponentInChildren<Collider>();
                    if (col == null || !IsHostileMonster(col)) continue;

                    float distToBase = Vector3.Distance(dino.transform.position, basePos);
                    float score = 1500f - (distToBase * 10f) - distToTower;
                    if (dino.HasReachedBase) score += 500f;

                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestTarget = col;
                    }
                }
            }

            // 2. Quét quái bay FlyingUnit
            if (FlyingUnit.ActiveFlyers != null)
            {
                foreach (var fu in FlyingUnit.ActiveFlyers)
                {
                    if (fu == null || fu.Health <= 0 || !fu.gameObject.activeInHierarchy) continue;
                    float distToTower = Vector3.Distance(transform.position, fu.transform.position);
                    if (distToTower > AttackRange) continue;

                    Collider col = fu.GetComponent<Collider>() ?? fu.GetComponentInChildren<Collider>();
                    if (col == null || !IsHostileMonster(col)) continue;

                    float distToBase = Vector3.Distance(fu.transform.position, basePos);
                    float score = 1800f - (distToBase * 10f) - distToTower;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestTarget = col;
                    }
                }
            }

            if (bestTarget != null) return bestTarget;

            // 3. Fallback PhysX OverlapSphere cho các quái khác
            int count = Physics.OverlapSphereNonAlloc(transform.position, AttackRange, OverlapBuffer, EnemyLayers);
            for (int i = 0; i < count; i++)
            {
                Collider col = OverlapBuffer[i];
                if (col == null || !IsHostileMonster(col)) continue;

                float distToTower = Vector3.Distance(transform.position, col.transform.position);
                float distToBase = Vector3.Distance(col.transform.position, basePos);
                float score = 1000f - (distToBase * 10f) - distToTower;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestTarget = col;
                }
            }

            return bestTarget;
        }

        private void ShootArrow(Collider target)
        {
            Vector3 startPos = FirePoint.position;
            Vector3 targetPos = target.bounds.center;
            Vector3 dir = (targetPos - startPos).normalized;

            GameObject arrow;
            if (ArrowPrefab != null)
            {
                arrow = Instantiate(ArrowPrefab, startPos, Quaternion.LookRotation(dir));
            }
            else
            {
                arrow = CreateProceduralArrow(startPos, dir);
            }

            StartCoroutine(AnimateArrow(arrow, target, targetPos));
        }

        private IEnumerator AnimateArrow(GameObject arrow, Collider target, Vector3 lastKnownPos)
        {
            float elapsed = 0f;
            Vector3 start = arrow.transform.position;

            while (arrow != null)
            {
                Vector3 currentTargetPos = (target != null && target.gameObject.activeInHierarchy)
                    ? target.bounds.center
                    : lastKnownPos;

                float distance = Vector3.Distance(start, currentTargetPos);
                float duration = Mathf.Max(0.05f, distance / ArrowSpeed);

                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                // Small arc trajectory
                Vector3 linear = Vector3.Lerp(start, currentTargetPos, t);
                float arc = Mathf.Sin(t * Mathf.PI) * (distance * 0.12f);
                arrow.transform.position = new Vector3(linear.x, linear.y + arc, linear.z);

                Vector3 moveDir = (currentTargetPos - arrow.transform.position).normalized;
                if (moveDir != Vector3.zero) arrow.transform.rotation = Quaternion.LookRotation(moveDir);

                if (t >= 1.0f || (target != null && Vector3.Distance(arrow.transform.position, currentTargetPos) < 0.6f))
                {
                    if (target != null && IsHostileMonster(target) && target.TryGetComponent(out IDamageable damageable))
                    {
                        damageable.TakeDamage(ArrowDamage);
                    }
                    Destroy(arrow);
                    yield break;
                }

                yield return null;
            }
        }

        private GameObject CreateProceduralArrow(Vector3 position, Vector3 direction)
        {
            GameObject arrow = new GameObject("Procedural_Arrow");
            arrow.transform.position = position;
            arrow.transform.rotation = Quaternion.LookRotation(direction);

            // Shaft
            GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shaft.transform.SetParent(arrow.transform);
            shaft.transform.localPosition = Vector3.zero;
            shaft.transform.localRotation = Quaternion.Euler(90, 0, 0);
            shaft.transform.localScale = new Vector3(0.06f, 0.45f, 0.06f);
            if (shaft.TryGetComponent(out Collider c1)) Destroy(c1);

            // Brown wooden tint
            Renderer rend = shaft.GetComponent<Renderer>();
            if (rend != null)
            {
                rend.sharedMaterial = Rendering.PrehistoricShaderUtility.CreateSafeMaterial(new Color(0.48f, 0.30f, 0.15f), 0.15f);
            }

            // Arrow tip
            GameObject tip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            tip.transform.SetParent(arrow.transform);
            tip.transform.localPosition = new Vector3(0, 0, 0.45f);
            tip.transform.localScale = new Vector3(0.12f, 0.12f, 0.22f);
            if (tip.TryGetComponent(out Collider c2)) Destroy(c2);

            Renderer tipRend = tip.GetComponent<Renderer>();
            if (tipRend != null)
            {
                Shader fireShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
                Material fireTipMat = new Material(fireShader);
                fireTipMat.color = new Color(1.0f, 0.48f, 0.05f, 1f);
                if (fireTipMat.HasProperty("_BaseColor")) fireTipMat.SetColor("_BaseColor", new Color(1.0f, 0.48f, 0.05f, 1f));
                tipRend.sharedMaterial = fireTipMat;
            }

            // Gắn vệt lửa bùng cháy phía sau mũi tên (Tên Lửa)
            TrailRenderer fireTrail = arrow.AddComponent<TrailRenderer>();
            fireTrail.time = 0.24f;
            fireTrail.startWidth = 0.16f;
            fireTrail.endWidth = 0.01f;
            Shader trailShader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (trailShader != null) fireTrail.material = new Material(trailShader);
            fireTrail.startColor = new Color(1f, 0.88f, 0.2f, 0.95f);
            fireTrail.endColor = new Color(1f, 0.22f, 0.02f, 0f);
            fireTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fireTrail.receiveShadows = false;

            Destroy(arrow, 4f);
            return arrow;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.8f, 0.2f, 0.35f);
            Gizmos.DrawWireSphere(transform.position, AttackRange);
        }

        protected override void OnTargetEnter(IDamageable target) {}
        protected override void OnTargetExit(IDamageable target) {}
        public override void Die()
        {
            RaiseDeathEvent();
            if (name.Contains("Village_Watchtower") || (transform.parent != null && transform.parent.name.Contains("Fortress")))
            {
                // Đối với chòi cung thủ của làng: không Destroy hoàn toàn khỏi Scene
                // để khi kết thúc wave hoặc chơi lại ván mới có thể SetActive(true) và hồi phục 100% máu
                gameObject.SetActive(false);
            }
            else
            {
                Destroy(gameObject);
            }
        }
    }
}
