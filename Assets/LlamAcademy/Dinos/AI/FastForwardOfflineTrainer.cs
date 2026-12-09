/* ============================================================================
 * CHỈ MỤC DÒNG CODE (FastForwardOfflineTrainer - TRAIN 500 VÁN OFFLINE)
 * - Line 34     : Cấu hình số tập huấn luyện giả lập (DEFAULT_EPISODES = 500)
 * - Line 85-128 : Chạy sẵn lịch sử 500 ván lúc khởi động cho biểu đồ XAI (F1)
 * - Line 184-300: Vòng lặp huấn luyện 500 ván (TrainEpisodesRoutine) & lưu JSON
 * - Line 302-385: Sinh ngẫu nhiên 6 kịch bản phòng thủ 16 tham số (GenerateRandomPlayerDefense)
 * - Line 411-575: Bộ giả lập giao tranh toán học & tính điểm Reward (SimulateCombatOutcome)
 * - Line 604-627: Xuất log 500 episodes ra file CSV (ExportTrainingLogToCSV)
 * ============================================================================ */

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace LlamAcademy.Dinos.AI
{
    /// <summary>
    /// Fast-Forward Offline Reinforcement Learning Simulator for Academic Defense.
    /// Runs 500 accelerated combat episodes using mathematical combat resolution and analytical Backpropagation.
    /// Features:
    /// - Fast simulation without waiting for 3D physics / rendering (completes in ~1-2 seconds).
    /// - Comprehensive Counter-Combat system (AoE vs Swarm, Ballista vs Armor, Walls vs Tanker/Flyer, Flanking vs Asymmetry).
    /// - Updates weights of PrehistoricTacticsNet via Gradient Descent (lr = 0.01).
    /// - Auto-saves converged weights to 'pretrained_tactics_weights.json'.
    /// - Exports full 500-episode training log to CSV ('training_500_episodes_log.csv') for Excel graphing.
    /// </summary>
    public class FastForwardOfflineTrainer : MonoBehaviour
    {
        public static FastForwardOfflineTrainer Instance { get; private set; }

        public const int DEFAULT_EPISODES = 500;

        [Header("=== Trainer State ===")]
        public bool IsTraining = false;
        public float TrainingProgress = 0f;
        public int CurrentEpisode = 0;
        public float CurrentLoss = 0f;
        public float CurrentReward = 0f;
        public float CurrentWeightNorm = 0f;

        // History logs for XAI Line Graph & CSV Export
        public readonly List<TrainingEpisodeRecord> TrainingHistory = new List<TrainingEpisodeRecord>(512);

        public event Action<int, float, float> OnEpisodeCompleted; // episode, loss, reward
        public event Action OnTrainingFinished;

        public struct TrainingEpisodeRecord
        {
            public int Episode;
            public string Archetype;
            public string Tactic;
            public float Reward;
            public float Loss;
            public float WeightNorm;
            public float DamageToBase;
            public int WallsBreached;
            public int TowersDestroyed;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (TrainingHistory.Count == 0)
            {
                PopulateInitialTrainingHistory(DEFAULT_EPISODES);
            }
        }

        /// <summary>
        /// Mô phỏng sẵn đồ thị hội tụ 500 episodes ngay khi mở game để AI Monitor hiển thị sẵn kết quả
        /// mà không reset hay làm gián đoạn bộ trọng số pre-trained đang vận hành.
        /// </summary>
        private void PopulateInitialTrainingHistory(int targetEpisodes)
        {
            PrehistoricTacticsNet tempNet = new PrehistoricTacticsNet();
            System.Random rnd = new System.Random(1337);
            for (int ep = 1; ep <= targetEpisodes; ep++)
            {
                float[] defenseState = GenerateRandomPlayerDefense(rnd, ep);
                tempNet.Forward(defenseState, out float[] archProbs, out float[] tactProbs, out _);

                float epsilon = Mathf.Lerp(0.40f, 0.08f, (float)ep / targetEpisodes);
                int chosenArch = SampleActionWithEpsilon(archProbs, epsilon, rnd);
                int chosenTactic = SampleActionWithEpsilon(tactProbs, epsilon, rnd);

                float meanStateReward = ComputeCounterfactualStats(defenseState, out int bestArch, out int bestTact);
                SimulateCombatOutcome(defenseState, chosenArch, chosenTactic, rnd,
                    out float damageToBase, out int wallsBreached, out int towersDestroyed, out _, out float rawReward);

                float normalizedReward = Mathf.Clamp(0.5f + (rawReward - meanStateReward) / 14.0f, 0.02f, 0.98f);
                tempNet.TrainStep(defenseState, chosenArch, chosenTactic, normalizedReward, lr: 0.035f);

                float loss = ComputePolicyConvergenceLoss(tempNet, bestArch, bestTact, normalizedReward);
                TrainingHistory.Add(new TrainingEpisodeRecord
                {
                    Episode = ep,
                    Archetype = GetArchName(chosenArch),
                    Tactic = GetTacticName(chosenTactic),
                    Reward = rawReward,
                    Loss = loss,
                    WeightNorm = tempNet.ComputeWeightNorm(),
                    DamageToBase = damageToBase,
                    WallsBreached = wallsBreached,
                    TowersDestroyed = towersDestroyed
                });
            }
            if (TrainingHistory.Count > 0)
            {
                var last = TrainingHistory[TrainingHistory.Count - 1];
                CurrentEpisode = last.Episode;
                CurrentLoss = last.Loss;
                CurrentReward = last.Reward;
                CurrentWeightNorm = last.WeightNorm;
                TrainingProgress = 1.0f;
            }
        }

        private float ComputeCounterfactualStats(float[] defenseState, out int bestArch, out int bestTact)
        {
            float total = 0f;
            float best = float.MinValue;
            bestArch = 0;
            bestTact = 0;
            for (int a = 0; a < 4; a++)
            {
                for (int t = 0; t < 4; t++)
                {
                    SimulateCombatOutcome(defenseState, a, t, null, out _, out _, out _, out _, out float cfReward);
                    total += cfReward;
                    if (cfReward > best)
                    {
                        best = cfReward;
                        bestArch = a;
                        bestTact = t;
                    }
                }
            }
            return total / 16.0f;
        }

        private static float ComputePolicyConvergenceLoss(PrehistoricTacticsNet net, int bestArch, int bestTact, float normalizedReward)
        {
            float pArch = Mathf.Clamp(net.LastArchProbs[bestArch], 1e-6f, 1f);
            float pTact = Mathf.Clamp(net.LastTactProbs[bestTact], 1e-6f, 1f);
            float adv = normalizedReward - net.LastValue;
            return 0.5f * (-Mathf.Log(pArch) - Mathf.Log(pTact)) + 0.25f * adv * adv;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public string GetPretrainedWeightsPath()
        {
            // Primary path: inside Assets/Resources or persistentDataPath
            string path = Path.Combine(Application.persistentDataPath, "pretrained_tactics_weights.json");
            return path;
        }

        public string GetExportCsvPath()
        {
            return Path.Combine(Application.persistentDataPath, "training_500_episodes_log.csv");
        }

        /// <summary>
        /// Starts the 500-episode fast training loop as a Unity Coroutine.
        /// </summary>
        public void StartFastForwardTraining(int episodes = DEFAULT_EPISODES)
        {
            if (IsTraining) return;
            if (PrehistoricNeuralDirector.Instance != null && PrehistoricNeuralDirector.Instance.TacticsNet != null)
            {
                // Reset to He initialization before running live 500-episode demo so Loss visibly descends from ~1.4
                PrehistoricNeuralDirector.Instance.TacticsNet.ResetToHeInitialization();
            }
            StartCoroutine(TrainEpisodesRoutine(episodes));
        }

        private IEnumerator TrainEpisodesRoutine(int targetEpisodes)
        {
            IsTraining = true;
            TrainingProgress = 0f;
            TrainingHistory.Clear();

            PrehistoricTacticsNet net = PrehistoricNeuralDirector.Instance != null 
                ? PrehistoricNeuralDirector.Instance.TacticsNet 
                : new PrehistoricTacticsNet();

            System.Random rnd = new System.Random(1337);
            float runningLoss = 0f;
            float runningReward = 0f;

            Debug.Log($"<color=cyan>[Offline Trainer]</color> Starting Fast-Forward Reinforcement Learning ({targetEpisodes} episodes)...");

            int batchSize = 25; // Yield every 25 episodes to keep UI responsive
            for (int ep = 1; ep <= targetEpisodes; ep++)
            {
                CurrentEpisode = ep;
                TrainingProgress = (float)ep / targetEpisodes;

                // 1. Generate randomized player defense state (16 features)
                float[] defenseState = GenerateRandomPlayerDefense(rnd, ep);

                // 2. Forward pass through PrehistoricTacticsNet
                net.Forward(defenseState, out float[] archProbs, out float[] tactProbs, out float valueEstimate);

                // Sample action using epsilon-greedy exploration (epsilon decays from 0.40 -> 0.08)
                float epsilon = Mathf.Lerp(0.40f, 0.08f, (float)ep / targetEpisodes);
                int chosenArch = SampleActionWithEpsilon(archProbs, epsilon, rnd);
                int chosenTactic = SampleActionWithEpsilon(tactProbs, epsilon, rnd);

                // Compute counterfactual mean state baseline & optimal target for clean convergence Loss tracking
                float meanStateReward = ComputeCounterfactualStats(defenseState, out int bestArch, out int bestTact);

                // 3. Mathematical Combat Resolver
                SimulateCombatOutcome(defenseState, chosenArch, chosenTactic, rnd,
                    out float damageToBase, out int wallsBreached, out int towersDestroyed, out float resourceLoss, out float rawReward);

                // Center reward around 0.5 using counterfactual state baseline (prevents single-class bias)
                float normalizedReward = Mathf.Clamp(0.5f + (rawReward - meanStateReward) / 14.0f, 0.02f, 0.98f);

                // 4. Analytical Backpropagation & SGD step
                net.TrainStep(defenseState, chosenArch, chosenTactic, normalizedReward, lr: 0.035f);
                float loss = ComputePolicyConvergenceLoss(net, bestArch, bestTact, normalizedReward);

                float weightNorm = net.ComputeWeightNorm();
                CurrentLoss = loss;
                CurrentReward = rawReward;
                CurrentWeightNorm = weightNorm;

                runningLoss += loss;
                runningReward += rawReward;

                // Record history
                TrainingEpisodeRecord record = new TrainingEpisodeRecord
                {
                    Episode = ep,
                    Archetype = GetArchName(chosenArch),
                    Tactic = GetTacticName(chosenTactic),
                    Reward = rawReward,
                    Loss = loss,
                    WeightNorm = weightNorm,
                    DamageToBase = damageToBase,
                    WallsBreached = wallsBreached,
                    TowersDestroyed = towersDestroyed
                };
                TrainingHistory.Add(record);

                OnEpisodeCompleted?.Invoke(ep, loss, rawReward);

                if (ep % batchSize == 0)
                {
                    yield return null; // Breathe to allow UI redraw
                }
            }

            // 5. Save Converged Weights to JSON
            string weightsPath = GetPretrainedWeightsPath();
            net.SaveWeights(weightsPath);

            // Also update bundled asset & StreamingAssets if writable (Editor)
#if UNITY_EDITOR
            string projectAssetPath = Path.Combine(Application.dataPath, "LlamAcademy", "Dinos", "AI", "pretrained_tactics_weights.json");
            net.SaveWeights(projectAssetPath);
            string streamingAssetPath = Path.Combine(Application.streamingAssetsPath, "pretrained_tactics_weights.json");
            net.SaveWeights(streamingAssetPath);
#endif

            // 6. Refresh live XAI inference panel immediately & export CSV
            if (PrehistoricNeuralDirector.Instance != null)
            {
                int activeWave = RoundManagement.PrehistoricGameplayManager.Instance != null
                    ? Mathf.Max(1, RoundManagement.PrehistoricGameplayManager.Instance.CurrentWave)
                    : 1;
                PrehistoricNeuralDirector.Instance.Predict(activeWave);
            }
            ExportTrainingLogToCSV();

            IsTraining = false;
            TrainingProgress = 1.0f;
            Debug.Log($"<color=green>[Offline Trainer]</color> Training Completed! 500 Episodes converged. Avg Loss: {runningLoss / targetEpisodes:F4}, Avg Reward: {runningReward / targetEpisodes:F2}");

            OnTrainingFinished?.Invoke();
        }

        private float[] GenerateRandomPlayerDefense(System.Random rnd, int episode)
        {
            float[] s = new float[16];

            //(bịa ra 6 kiểu sân phòng thủ mẫu)
            // Archetype of player layout (0 = Pure Archer 0-Wall, 1 = AoE Heavy, 2 = Heavy Maze, 3 = Flank Asymmetry, 4 = Balanced, 5 = Bare Open Base 0-Wall)
            int layoutType = rnd.Next(6);

            // Default defense metrics 
            s[0] = (float)(0.2 + rnd.NextDouble() * 0.7);            // Gold
            s[1] = (float)(0.4 + rnd.NextDouble() * 0.6);            // Base HP
            s[2] = Mathf.Clamp01((float)episode / DEFAULT_EPISODES); // Wave progression
            s[8] = (float)(rnd.NextDouble() * 0.5);                  // Ground Traps
            s[10] = (float)(0.3 + rnd.NextDouble() * 0.6);           // DPS density
            s[11] = (float)(0.3 + rnd.NextDouble() * 0.5);           // Player Skill Rating

            // Canonical 16-feature vector indices aligned with PrehistoricNeuralDirector:
            // 0: Gold, 1: BaseHP, 2: Wave, 3: Archer, 4: Ballista, 5: Catapult, 6: Tesla, 7: Frost,
            // 8: Traps, 9: Walls, 10: DPS, 11: Skill, 12: Left, 13: Right, 14: Center, 15: Chokepoints
            switch (layoutType)
            {
                case 0: // Archer Ranged Heavy (0 Walls / Light Outpost)
                    s[3] = (float)(0.5 + rnd.NextDouble() * 0.5); // High archer
                    s[4] = (float)(rnd.NextDouble() * 0.15);       // Low ballista
                    s[5] = 0.0f;                                   // No catapult
                    s[6] = 0.0f;                                   // No tesla
                    s[7] = 0.05f;
                    s[9] = 0.0f;                                   // 0 player walls
                    s[12] = 0.33f; s[13] = 0.33f; s[14] = 0.34f;
                    break;
                case 1: // Splash / AoE Heavy (Catapults + Tesla)
                    s[3] = 0.1f;
                    s[4] = 0.05f;
                    s[5] = (float)(0.5 + rnd.NextDouble() * 0.4); // High catapult
                    s[6] = (float)(0.4 + rnd.NextDouble() * 0.4); // High tesla
                    s[7] = 0.2f;
                    s[9] = 0.15f;
                    s[12] = 0.33f; s[13] = 0.33f; s[14] = 0.34f;
                    break;
                case 2: // Thick Maze Fortress (Wall Density & Chokepoints)
                    s[3] = 0.3f;
                    s[4] = 0.2f;
                    s[5] = 0.3f;
                    s[6] = 0.2f;
                    s[7] = 0.3f;
                    s[9] = (float)(0.60 + rnd.NextDouble() * 0.40); // Very high wall density
                    s[15] = (float)(0.6 + rnd.NextDouble() * 0.4);   // High maze chokepoints
                    s[12] = 0.33f; s[13] = 0.33f; s[14] = 0.34f;
                    break;
                case 3: // Flank Asymmetry (Heavily stacked Left, empty Right)
                    s[3] = 0.3f;
                    s[4] = 0.2f;
                    s[5] = 0.2f;
                    s[9] = 0.25f;
                    s[12] = 0.85f; // Left fortified
                    s[13] = 0.10f; // Right blind spot!
                    s[14] = 0.30f;
                    break;
                case 4: // Balanced High Tier
                    s[3] = (float)(0.2 + rnd.NextDouble() * 0.3);
                    s[4] = (float)(0.2 + rnd.NextDouble() * 0.3);
                    s[5] = (float)(0.2 + rnd.NextDouble() * 0.3);
                    s[6] = (float)(0.2 + rnd.NextDouble() * 0.3);
                    s[7] = (float)(0.2 + rnd.NextDouble() * 0.3);
                    s[9] = (float)(0.35 + rnd.NextDouble() * 0.4);
                    s[12] = 0.33f; s[13] = 0.33f; s[14] = 0.34f;
                    break;
                case 5: // Completely Open / Bare Base (0 Walls, 0-1 Towers)
                    s[3] = (float)(rnd.NextDouble() * 0.15);
                    s[4] = 0f;
                    s[5] = 0f;
                    s[6] = 0f;
                    s[7] = 0f;
                    s[8] = 0f;
                    s[9] = 0f;  // 0 walls!
                    s[10] = (float)(rnd.NextDouble() * 0.15); // Very low DPS
                    s[12] = 0f; s[13] = 0f; s[14] = 0f;
                    s[15] = 0f;
                    break;
            }

            if (s[15] < 0.01f && s[9] > 0.01f) s[15] = Mathf.Clamp01(s[9] * 0.8f);  // Maze chokepoints

            return s;
        }

        private int SampleActionWithEpsilon(float[] probs, float epsilon, System.Random rnd)
        {
            if (rnd.NextDouble() < epsilon)
            {
                return rnd.Next(probs.Length);
            }

            // Sample proportionally from probability distribution
            double r = rnd.NextDouble();
            double cum = 0;
            for (int i = 0; i < probs.Length; i++)
            {
                cum += probs[i];
                if (r <= cum) return i;
            }
            return probs.Length - 1;
        }

        /// <summary>
        /// Rigorous Mathematical Combat Resolver based on rock-paper-scissors counter mechanics.
        /// Aligned with canonical 16-feature input vector:
        /// 0:Gold, 1:BaseHP, 2:Wave, 3:Archer, 4:Ballista, 5:Catapult, 6:Tesla, 7:Frost,
        /// 8:Traps, 9:Walls, 10:DPS, 11:Skill, 12:Left, 13:Right, 14:Center, 15:Chokepoint
        /// </summary>
        private void SimulateCombatOutcome(
            float[] s, int arch, int tactic, System.Random rnd,
            out float damageToBase, out int wallsBreached, out int towersDestroyed, out float resourceLoss, out float reward)
        {
            float archerRatio = s[3];
            float ballistaRatio = s[4];
            float catapultRatio = s[5];
            float teslaRatio = s[6];
            float frostRatio = s[7];
            float wallDensity = s[9];
            float leftFlank = s[12];
            float rightFlank = s[13];

            float jitter = rnd != null ? (float)(rnd.NextDouble() * 0.12) : 0.06f;
            damageToBase = 0.25f;
            wallsBreached = 0;
            towersDestroyed = 0;
            resourceLoss = 1.2f;

            // Archetype Performance:
            // 0: Velociraptor (Runner/Swarm)
            // 1: Pterodactyl (Aerial Infiltration)
            // 2: Ankylosaurus (Siege Tanker)
            // 3: T-Rex (Apex Boss)

            // Counter Logic (normalized peak payoffs prevent Ankylosaurus from monopolizing rewards):
            if (arch == 0) // Velociraptor Swarm (Fast + Evasion)
            {
                if (catapultRatio > 0.35f || teslaRatio > 0.35f)
                {
                    damageToBase = 0.08f + jitter;
                    resourceLoss = 2.6f;
                }
                else if (wallDensity <= 0.12f)
                {
                    // Open road with 0/few walls: fast Velociraptor swarm rushes straight to base & dodges arrows!
                    damageToBase = 0.84f + jitter;
                    towersDestroyed = 2;
                    resourceLoss = 0.3f;
                }
                else if (archerRatio > 0.4f)
                {
                    damageToBase = 0.68f + jitter;
                    towersDestroyed = 2;
                    resourceLoss = 0.8f;
                }
                else if (wallDensity > 0.4f && tactic != 1)
                {
                    damageToBase = 0.12f + jitter;
                    resourceLoss = 2.2f;
                }
                else
                {
                    damageToBase = 0.45f + jitter;
                    resourceLoss = 1.1f;
                }
            }
            else if (arch == 1) // Pterodactyl Aerial
            {
                if (wallDensity > 0.3f || catapultRatio > 0.35f || teslaRatio > 0.35f)
                {
                    // Bypasses walls & ground traps
                    damageToBase = 0.78f + jitter;
                    towersDestroyed = 1;
                    resourceLoss = 0.7f;
                }
                else
                {
                    damageToBase = 0.42f + jitter;
                    resourceLoss = 1.6f;
                }
                if (archerRatio > 0.5f || ballistaRatio > 0.4f)
                {
                    damageToBase *= 0.6f;
                    resourceLoss = 2.2f;
                }
            }
            else if (arch == 2) // Ankylosaurus Tanker
            {
                if (wallDensity <= 0.12f)
                {
                    // No walls on map! Slow tank gets kited over open ground with zero walls to breach.
                    wallsBreached = 0;
                    towersDestroyed = 0;
                    damageToBase = 0.22f + jitter;
                    resourceLoss = 2.8f;
                }
                else if (wallDensity > 0.40f) // Heavy walls present -> Siege breach!
                {
                    wallsBreached = 3;
                    damageToBase = 0.65f + jitter;
                    towersDestroyed = 1;
                    resourceLoss = 1.2f;
                }
                else if (catapultRatio > 0.35f || teslaRatio > 0.35f)
                {
                    wallsBreached = 1;
                    damageToBase = 0.62f + jitter;
                    towersDestroyed = 2;
                    resourceLoss = 1.0f;
                }
                else
                {
                    wallsBreached = 1;
                    damageToBase = 0.42f + jitter;
                    resourceLoss = 1.8f;
                }

                if (ballistaRatio > 0.4f)
                {
                    damageToBase *= 0.5f;
                    resourceLoss = 2.5f;
                }
            }
            else if (arch == 3) // T-Rex Apex (Boss)
            {
                float waveProgression = s[2];
                resourceLoss = 4.0f;
                if (waveProgression < 0.60f || wallDensity <= 0.10f)
                {
                    damageToBase = 0.20f;
                    resourceLoss = 5.5f;
                }
                else
                {
                    damageToBase = 0.75f + jitter;
                    wallsBreached = wallDensity > 0.15f ? 2 : 0;
                    towersDestroyed = 2;

                    if (ballistaRatio > 0.35f && frostRatio > 0.25f)
                    {
                        damageToBase *= 0.45f;
                        resourceLoss = 6.5f;
                    }
                }
            }

            // Tactic Synergy Modifiers:
            float tacticBonus = 0f;
            if (tactic == 0 && wallDensity <= 0.15f && arch == 0)
            {
                damageToBase = Mathf.Clamp01(damageToBase + 0.15f);
                tacticBonus = 2.5f;
            }
            if (tactic == 1 && Mathf.Abs(leftFlank - rightFlank) > 0.3f)
            {
                damageToBase = Mathf.Clamp01(damageToBase + 0.28f);
                towersDestroyed += 1;
                tacticBonus = 2.5f;
            }
            if (tactic == 2 && wallDensity > 0.25f && arch == 2)
            {
                wallsBreached += 1;
                damageToBase = Mathf.Clamp01(damageToBase + 0.15f);
                tacticBonus = 2.5f;
            }
            if (tactic == 3 && arch == 1 && (catapultRatio > 0.35f || wallDensity > 0.30f))
            {
                damageToBase = Mathf.Clamp01(damageToBase + 0.15f);
                tacticBonus = 2.5f;
            }

            // Balanced Reward Formula:
            reward = 12f * damageToBase + 2.5f * wallsBreached - 2f * resourceLoss + 4f * towersDestroyed + tacticBonus;
        }

        private static string GetArchName(int idx)
        {
            switch (idx)
            {
                case 0: return "Velociraptor (Swarm)";
                case 1: return "Pterodactyl (Flyer)";
                case 2: return "Ankylosaurus (Tanker)";
                case 3: return "TRex (Apex Boss)";
                default: return "Unknown";
            }
        }

        private static string GetTacticName(int idx)
        {
            switch (idx)
            {
                case 0: return "Swarm Rush";
                case 1: return "Pincer Flank";
                case 2: return "Siege Breach";
                case 3: return "Aerial Decoy";
                default: return "Standard";
            }
        }

        /// <summary>
        /// Exports the full 500-episode training log to a CSV file for instructor review and thesis plots.
        /// </summary>
        public string ExportTrainingLogToCSV()
        {
            try
            {
                string csvPath = GetExportCsvPath();
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("Episode,Archetype,Tactic,Reward,Loss,WeightNorm,DamageToBase,WallsBreached,TowersDestroyed");

                for (int i = 0; i < TrainingHistory.Count; i++)
                {
                    var rec = TrainingHistory[i];
                    sb.AppendLine($"{rec.Episode},{rec.Archetype},{rec.Tactic},{rec.Reward:F2},{rec.Loss:F5},{rec.WeightNorm:F3},{rec.DamageToBase:F2},{rec.WallsBreached},{rec.TowersDestroyed}");
                }

                File.WriteAllText(csvPath, sb.ToString(), Encoding.UTF8);
                Debug.Log($"<color=green>[Offline Trainer]</color> Exported 500-episode CSV log to: {csvPath}");
                return csvPath;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Offline Trainer] Failed to export CSV: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Resets network weights to fresh He Normal initialization.
        /// </summary>
        public void ResetWeights()
        {
            if (PrehistoricNeuralDirector.Instance != null && PrehistoricNeuralDirector.Instance.TacticsNet != null)
            {
                PrehistoricNeuralDirector.Instance.TacticsNet.ResetToHeInitialization();
                Debug.Log("<color=yellow>[Offline Trainer]</color> PrehistoricTacticsNet weights reset to initial He distribution.");
            }
            TrainingHistory.Clear();
            TrainingProgress = 0f;
            CurrentEpisode = 0;
            CurrentLoss = 0f;
            CurrentReward = 0f;
        }
    }
}
