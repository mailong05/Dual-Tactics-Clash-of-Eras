using System.Collections;
using System.Collections.Generic;
using LlamAcademy.Dinos.Config;
using LlamAcademy.Dinos.Enemy;
using LlamAcademy.Dinos.Player;
using LlamAcademy.Dinos.UI;
using LlamAcademy.Dinos.Unit;
using TMPro;
using UnityEngine;

namespace LlamAcademy.Dinos.RoundManagement
{
    [DefaultExecutionOrder(0)]
    public class RoundManager : MonoBehaviour
    {
        public static RoundManager Instance { get; private set; }

        public int Round { get; private set; }
        [field: SerializeField] public int[] ResourcesPerRound { get; private set; } = new []
        {
            0,
            100,
            200,
            500,
            1000,
            2500,
            5000,
            10_000,
            25_000,
            50_000,
            100_000,
            250_000
        };
        [field: SerializeField] public Transform DinoTarget { get; private set; }
        [SerializeField] private GameState _State;
        public GameState State
        {
            get => _State;
            set
            {
                OnGameStateChange?.Invoke(_State, value);
                _State = value;
            }
        }

        [SerializeField] private AttackRadius EggRadius;
        public int AliveDinos => ActiveDinos.Count;
        [SerializeField] private ResourceSO DinoSupplyResource;

        public delegate void GameStateChangeEvent(GameState oldState, GameState newState);
        public event GameStateChangeEvent OnGameStateChange;

        private List<Unit.Unit> ActiveDinos = new();
        public void ClearActiveDinos() => ActiveDinos.Clear();
        private List<Defender> AliveDefenders = new();
        private bool IsEndingRound;
        private bool _roundExplicitlySet;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError($"Multiple RoundManagers detected. Deleting the second one {name}");
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (EggRadius != null) EggRadius.OnTargetEnter += HandleDinoEnterEggRadius;
            if (DinoSupplyResource != null) DinoSupplyResource.Amount = 0;
            if (DinoTarget == null)
            {
                GameObject eggObj = GameObject.Find("Dino Egg Spawn");
                if (eggObj != null) DinoTarget = eggObj.transform;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void ResetRoundToStart()
        {
            _roundExplicitlySet = true;
            CancelInvoke();
            Round = 1;
            State = GameState.Setup;
            IsEndingRound = false;
            ActiveDinos.Clear();
            AliveDefenders.Clear();
        }

        public void SetCurrentRound(int roundNumber)
        {
            _roundExplicitlySet = true;
            CancelInvoke();
            Round = Mathf.Max(1, roundNumber);
            State = GameState.Setup;
            IsEndingRound = false;
            ActiveDinos.Clear();
            AliveDefenders.Clear();
        }

        public void ClearAliveDefenders()
        {
            AliveDefenders.Clear();
        }

        private IEnumerator Start()
        {
            if (DinoSpawner.Instance != null)
            {
                DinoSpawner.Instance.OnSpawnDino += OnSpawnDino;
                DinoSpawner.Instance.OnDinoDeath += OnDinoDeath;
            }
            if (EnemyAIController.Instance != null)
            {
                EnemyAIController.Instance.OnSpawnDefender += OnSpawnDefender;
                EnemyAIController.Instance.OnDefenderDeath += OnDefenderDeath;
                EnemyAIController.Instance.OnSpawnWall += OnSpawnWall;
                EnemyAIController.Instance.OnWallDeath += OnWallDeath;
            }
            if (!_roundExplicitlySet)
            {
                Round = 1;
                AddRoundResources();

                yield return null;
                if (!_roundExplicitlySet)
                {
                    State = GameState.Setup;
                }
            }
        }

        public void StartRound()
        {
            if (PrehistoricGameModeManager.Instance != null && PrehistoricGameModeManager.Instance.CurrentMode == PrehistoricGameMode.DinoAssault)
            {
                State = GameState.Running;
                PrehistoricGameModeManager.Instance.LaunchAssault();
                return;
            }

            if (PrehistoricGameplayManager.Instance != null && PrehistoricGameplayManager.Instance.CurrentPhase == PrehistoricWavePhase.BuildingPhase)
            {
                PrehistoricGameplayManager.Instance.StartNextWave();
            }

            if (State == GameState.Setup)
            {
                State = GameState.Running;
                if (DinoTarget != null)
                {
                    foreach (Unit.Unit unit in ActiveDinos)
                    {
                        if (unit == null) continue;
                        if (unit is Dino dino)
                        {
                            dino.SetDestination(DinoTarget.position);
                        }
                        else if (unit is PrehistoricDinoBase dinoBase)
                        {
                            dinoBase.SetDestination(DinoTarget.position);
                        }
                    }
                }
            }
        }

        public void CompleteEnemySetup()
        {
            if (State == GameState.EnemyRepairs)
            {
                State = GameState.Ended;
                Invoke(nameof(SetSetup), 1.5f);
            }
        }

        private void AddRoundResources()
        {
            if (DinoSpawner.Instance != null && Round - 1 >= 0 && Round - 1 < ResourcesPerRound.Length)
            {
                DinoSpawner.Instance.ResourcesToSpend += ResourcesPerRound[Round - 1];
            }
            if (EnemyAIController.Instance != null && Round - 1 >= 0 && Round - 1 < ResourcesPerRound.Length)
            {
                EnemyAIController.Instance.ResourcesToSpend += Mathf.CeilToInt(ResourcesPerRound[Round - 1] * GetEnemyDifficultyResourceModifier());
            }
        }

        private void HandleDinoEnterEggRadius(IDamageable target)
        {
            if (PrehistoricGameModeManager.Instance != null && PrehistoricGameModeManager.Instance.CurrentMode == PrehistoricGameMode.DinoAssault)
            {
                return;
            }

            if (PrehistoricGameplayManager.Instance != null && PrehistoricGameplayManager.Instance.enabled)
            {
                return;
            }

            if (IsEndingRound) return;

            IsEndingRound = true;
            State = GameState.Ending;
            CancelInvoke(nameof(EndRound));
            Invoke(nameof(EndRound), 2.5f);
        }

        private void EndRound()
        {
            // Trong chế độ Công Thành (Dino Assault), toàn bộ tiến trình điều phối bởi PrehistoricGameModeManager.
            // TUYỆT ĐỐI KHÔNG GỌI EndRound VÀ KHÔNG SÁT HẠI KHỦNG LONG BẰNG TakeDamage(int.MaxValue)!
            if (PrehistoricGameModeManager.Instance != null && PrehistoricGameModeManager.Instance.CurrentMode == PrehistoricGameMode.DinoAssault)
            {
                CancelInvoke(nameof(EndRound));
                IsEndingRound = false;
                return;
            }

            if (PrehistoricGameplayManager.Instance != null && PrehistoricGameplayManager.Instance.enabled)
            {
                return;
            }

            Round++;
            for (int i = ActiveDinos.Count - 1; i >= 0; i--)
            {
                if (ActiveDinos[i] != null)
                {
                    if (ActiveDinos[i].UnitType != null && DinoSpawner.Instance != null)
                    {
                        DinoSpawner.Instance.ResourcesToSpend += ActiveDinos[i].UnitType.Cost; // give back cost of any surviving dinos
                    }
                    ActiveDinos[i].TakeDamage(int.MaxValue);
                }
            }
            ActiveDinos.Clear();

            for (int i = AliveDefenders.Count - 1; i >= 0; i--)
            {
                if (AliveDefenders[i] != null)
                {
                    if (AliveDefenders[i].UnitType != null && EnemyAIController.Instance != null)
                    {
                        EnemyAIController.Instance.ResourcesToSpend += AliveDefenders[i].UnitType.Cost; // give back cost of any surviving units
                    }
                    AliveDefenders[i].TakeDamage(int.MaxValue);
                }
            }
            AliveDefenders.Clear();

            AddRoundResources();
            IsEndingRound = false;
            State = GameState.Scoring;

            Invoke(nameof(SetEnemyRepairs), 3f);
        }

        private void SetEnemyRepairs()
        {
            State = GameState.EnemyRepairs;
            Invoke(nameof(CompleteEnemySetup), 2f);
        }

        private void SetSetup()
        {
            State = GameState.Setup;
        }

        private void OnDinoDeath(Unit.Unit deadDino)
        {
            if (deadDino == null) return;
            ActiveDinos.Remove(deadDino);
            if (DinoSupplyResource != null) DinoSupplyResource.Amount = ActiveDinos.Count;

            if (PrehistoricGameplayManager.Instance != null && PrehistoricGameplayManager.Instance.enabled)
            {
                return;
            }

            // Trong chế độ Công Thành (Dino Assault), người chơi được quyền liên tục triệu hồi quân tiếp viện từ lượng thịt
            // Tuyệt đối không tự động kết thúc round khi hết khủng long tạm thời trên sân!
            if (PrehistoricGameModeManager.Instance != null && PrehistoricGameModeManager.Instance.CurrentMode == PrehistoricGameMode.DinoAssault)
            {
                return;
            }

            if (ActiveDinos.Count == 0 && !IsEndingRound)
            {
                IsEndingRound = true;
                State = GameState.Ending;
                CancelInvoke(nameof(EndRound));
                Invoke(nameof(EndRound), 2.5f);
            }
        }

        private void OnSpawnDino(Unit.Unit spawnedDino)
        {
            if (spawnedDino == null) return;
            ActiveDinos.Add(spawnedDino);
            if (DinoSupplyResource != null) DinoSupplyResource.Amount = ActiveDinos.Count;
        }

        private void OnDefenderDeath(Defender defender)
        {
            AliveDefenders.Remove(defender);
            if (PrehistoricGameModeManager.Instance != null && PrehistoricGameModeManager.Instance.CurrentMode == PrehistoricGameMode.DinoAssault)
            {
                return; // Không cộng dồn thịt vô hạn trong chế độ Công Thành
            }
            if (State == GameState.Running)
            {
                DinoSpawner.Instance.ResourcesToSpend += Mathf.FloorToInt(defender.UnitType.Cost / 2f);
            }
        }

        private void OnSpawnDefender(Defender defender)
        {
            AliveDefenders.Add(defender);
        }

        private void OnSpawnWall(Wall wall)
        {
            // do we care?
        }

        private void OnWallDeath(Wall wall)
        {
            if (PrehistoricGameModeManager.Instance != null && PrehistoricGameModeManager.Instance.CurrentMode == PrehistoricGameMode.DinoAssault)
            {
                return; // Không cộng dồn thịt vô hạn trong chế độ Công Thành
            }
            if (State == GameState.Running)
            {
                if (DinoSpawner.Instance != null && wall != null && wall.UnitType != null)
                {
                    DinoSpawner.Instance.ResourcesToSpend += Mathf.FloorToInt(wall.UnitType.Cost / 2f);
                }
            }
        }

        private float GetEnemyDifficultyResourceModifier()
        {
            return EnemyAIController.Instance.Difficulty switch
            {
                Difficulty.Normal => 1,
                Difficulty.Hard => 1.5f,
                Difficulty.Insane => 2f,
                _ => 1
            };
        }
    }
}
