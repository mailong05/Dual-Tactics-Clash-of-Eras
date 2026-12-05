using LlamAcademy.Dinos.RoundManagement;
using LlamAcademy.Dinos.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LlamAcademy.Dinos.AI
{
    /// <summary>
    /// Quản lý 2 chế độ hiển thị trên cùng 1 bản build duy nhất:
    /// - Player Mode (mặc định = false): AI, Deep Learning, Q-Learning & Threat A* chạy ngầm 100%, HUD gọn sạch cho người chơi.
    /// - Developer / Giảng viên Mode (true - bật/tắt bằng phím F9 hoặc trong Cài đặt): Hiện đầy đủ AI Monitor [F1], Heatmap [H] và nhãn AI trên đầu quái.
    /// </summary>
    public class PrehistoricDeveloperMode : MonoBehaviour
    {
        private const string PREF_KEY = "AGY_DeveloperXaiMode";

        private static PrehistoricDeveloperMode _instance;
        private static bool _initialized = false;
        private static bool _isDeveloperMode = false;

        public static bool IsDeveloperMode
        {
            get
            {
                EnsureInitialized();
                return _isDeveloperMode;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            _initialized = false;
            _isDeveloperMode = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeRunner()
        {
            EnsureInitialized();
            if (_instance == null)
            {
                GameObject go = new GameObject("PrehistoricDeveloperMode");
                _instance = go.AddComponent<PrehistoricDeveloperMode>();
                DontDestroyOnLoad(go);
            }
        }

        private static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            _isDeveloperMode = PlayerPrefs.GetInt(PREF_KEY, 0) == 1;
            OverheadAIStateInspector.ShowOverheadTags = _isDeveloperMode;
        }

        public static void ToggleDeveloperMode(bool showToast = true)
        {
            SetDeveloperMode(!IsDeveloperMode, showToast);
        }

        public static void SetDeveloperMode(bool enabled, bool showToast = true)
        {
            EnsureInitialized();
            _isDeveloperMode = enabled;
            PlayerPrefs.SetInt(PREF_KEY, enabled ? 1 : 0);
            PlayerPrefs.Save();

            OverheadAIStateInspector.ShowOverheadTags = enabled;

            if (!enabled)
            {
                if (PrehistoricNeuralMonitorUI.Instance != null)
                {
                    PrehistoricNeuralMonitorUI.Instance.IsOpen = false;
                }
                if (ThreatHeatmapVisualizer.HasInstance)
                {
                    ThreatHeatmapVisualizer.Instance.SetVisibility(false);
                }
            }

            if (showToast && PrehistoricGameplayManager.Instance != null)
            {
                string msg = enabled
                    ? "🔬 <color=#55FFAA>ĐÃ BẬT CHẾ ĐỘ GIẢNG VIÊN / DEV (XAI):</color> Đã mở khóa AI Monitor [F1], Heatmap [H] & Nhãn AI!"
                    : "🎮 <color=#FFD700>ĐÃ CHUYỂN SANG CHẾ ĐỘ NGƯỜI CHƠI:</color> AI & Deep Learning đang chạy ngầm 100%!";
                PrehistoricGameplayManager.Instance.ShowAnnouncement(msg, 3.2f);
            }
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            DontDestroyOnLoad(gameObject);
            EnsureInitialized();
        }

        private void Update()
        {
            if (GUIUtility.keyboardControl != 0) return;

            var kb = Keyboard.current;
            if (kb == null) return;

            bool ctrlShiftD = (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed) &&
                              (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed) &&
                              kb.dKey.wasPressedThisFrame;

            if (kb.f9Key.wasPressedThisFrame || ctrlShiftD)
            {
                ToggleDeveloperMode(showToast: true);
                Audio.PrehistoricAudioManager.Instance?.PlayButtonClick();
            }
        }
    }
}
