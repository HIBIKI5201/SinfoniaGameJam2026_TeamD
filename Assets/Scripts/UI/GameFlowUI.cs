using DG.Tweening;
using GravityGame.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace GravityGame.UI
{
    /// <summary>
    /// タイトル・プレイ中 HUD・クリア・ゲームオーバー・エンドロールの画面（パネル）を切り替える。
    /// ボタンの OnClick から呼べる公開メソッドも用意している。
    /// </summary>
    public class GameFlowUI : MonoBehaviour
    {
        // 時間が普通の速さで進むときの Time.timeScale
        private const float NormalTimeScale = 1f;

        // Build Settings に入っていないシーンの buildIndex（-1 になる）
        private const int NotInBuildSettingsIndex = -1;

        [Header("パネル（どれも任意）")]
        [Tooltip("タイトル画面。")]
        [SerializeField] private GameObject _titlePanel;

        [Tooltip("プレイ中の HUD（追跡パート・ボス戦）。")]
        [SerializeField] private GameObject _hudPanel;

        [Tooltip("クリア画面。")]
        [SerializeField] private GameObject _clearPanel;

        [Tooltip("ゲームオーバー画面。")]
        [SerializeField] private GameObject _gameOverPanel;

        [Tooltip("エンドロール（クレジット）画面。")]
        [SerializeField] private GameObject _creditsPanel;

        [Header("シーン")]
        [Tooltip("リトライで読み込むシーン名。空なら今のシーンを読み込み直す。")]
        [SerializeField] private string _retrySceneName = "";

        [Tooltip("タイトルへ戻るときに読み込むシーン名。空ならシーンを変えずにタイトルステートに戻す。")]
        [SerializeField] private string _titleSceneName = "";

        [SerializeField] private Result _resultPrefab;
        private Result _resultInstance;
        private InGameManager _subscribedManager;
        private bool _isCreditsOpen;

        private void Start()
        {
            if (!_isTransitioning && !IsRevealing && _resultPrefab != null && Fade.Instance != null)
            {
                Reveal();
            }

            _subscribedManager = InGameManager.Instance;
            if (_subscribedManager != null)
            {
                _subscribedManager.OnStateChanged += HandleStateChanged;
                ShowPanelForState(_subscribedManager.CurrentState);
            }
            else
            {
                Debug.LogWarning($"{name}: InGameManager が見つかりません。プレイ中の HUD を表示します。");
                ShowPanelForState(GameState.Chase);
            }
        }

        private void OnDestroy()
        {
            if (_subscribedManager != null)
            {
                _subscribedManager.OnStateChanged -= HandleStateChanged;
            }
            _subscribedManager = null;
        }

        private void HandleStateChanged(GameState previousState, GameState nextState)
        {
            _isCreditsOpen = false;
            ShowPanelForState(nextState);
        }

        /// <summary>
        /// ステートに合ったパネルだけを表示する。
        /// </summary>
        private void ShowPanelForState(GameState state)
        {
            bool isPlaying = state == GameState.Chase || state == GameState.Boss;

            SetPanelActive(_titlePanel, state == GameState.Title);
            SetPanelActive(_hudPanel, isPlaying);
            SetPanelActive(_clearPanel, _resultPrefab == null && state == GameState.Clear && !_isCreditsOpen);
            SetPanelActive(_gameOverPanel, _resultPrefab == null && state == GameState.GameOver);

            if (_resultPrefab != null && _resultInstance == null &&
                (state == GameState.Clear || state == GameState.GameOver))
            {
                int kills = GetComponent<BattleStatsUI>().DefeatedEnemies;
                _resultInstance = Instantiate(_resultPrefab);
                _resultInstance.GetComponent<Canvas>().sortingOrder = GetComponent<Canvas>().sortingOrder + 1;
                if (state == GameState.Clear)
                {
                    _resultInstance.GameClear(kills);
                }
                else
                {
                    _resultInstance.GameOver(kills);
                }
            }
            SetPanelActive(_creditsPanel, _isCreditsOpen);
        }

        // =====================================================================
        // ボタン用の公開メソッド
        // =====================================================================

        /// <summary>「スタート」ボタン：追跡パートを始める。</summary>
        public void OnStartGameClicked()
        {
            if (InGameManager.Instance != null)
            {
                InGameManager.Instance.StartChase();
            }
        }

        /// <summary>「リトライ」ボタン：シーンを読み込み直す。</summary>
        public void OnRetryClicked()
        {
            Transition(ReloadScene);
        }

        private static bool _isTransitioning;
        private static Tween _reveal;
        private static bool IsRevealing => _reveal != null && _reveal.IsActive();

        internal static void Transition(System.Action load, bool changesScene = true)
        {
            if (_isTransitioning || IsRevealing) return;

            Time.timeScale = NormalTimeScale;
            _isTransitioning = true;

            void Apply()
            {
                if (changesScene) SceneManager.sceneLoaded += OnSceneLoaded;
                try
                {
                    load();
                }
                catch
                {
                    Reveal();
                    throw;
                }
                if (!changesScene) Reveal();
            }

            if (Fade.Instance == null) Apply();
            else Fade.Instance.FadeIn().SetUpdate(true).OnComplete(Apply);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single) Reveal();
        }

        private static void Reveal()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            _isTransitioning = false;
            if (Fade.Instance != null) _reveal = Fade.Instance.FadeOut().SetUpdate(true).OnKill(() => _reveal = null);
        }

        private void ReloadScene()
        {
            if (!string.IsNullOrEmpty(_retrySceneName))
            {
                SceneManager.LoadScene(_retrySceneName);
                return;
            }

            Scene current = SceneManager.GetActiveScene();
            if (current.buildIndex != NotInBuildSettingsIndex)
            {
                SceneManager.LoadScene(current.buildIndex);
            }
            else
            {
#if UNITY_EDITOR
                // エディタでは、Build Settings に入っていないシーン（モックシーンなど）もパスで読み込み直せる
                EditorSceneManager.LoadSceneInPlayMode(current.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
                Debug.LogWarning($"{name}: 今のシーン「{current.name}」が Build Settings に入っていないため、読み込み直せません。");
#endif
            }
        }

        /// <summary>「タイトルへ」ボタン：タイトルシーンへ移動、またはタイトルステートに戻す。</summary>
        public void OnReturnToTitleClicked()
        {
            if (!string.IsNullOrEmpty(_titleSceneName))
            {
                Transition(() => SceneManager.LoadScene(_titleSceneName));
                return;
            }

            Transition(() =>
            {
                _isCreditsOpen = false;
                if (InGameManager.Instance != null)
                {
                    InGameManager.Instance.ChangeState(GameState.Title);
                }
            }, changesScene: false);
        }

        /// <summary>「エンドロール」ボタン：クリア画面からエンドロールを表示する。</summary>
        public void OnShowCreditsClicked()
        {
            _isCreditsOpen = true;
            SetPanelActive(_clearPanel, false);
            SetPanelActive(_creditsPanel, true);
        }

        /// <summary>「閉じる」ボタン：エンドロールを閉じて元の画面に戻す。</summary>
        public void OnCloseCreditsClicked()
        {
            _isCreditsOpen = false;

            GameState state = GameState.Clear;
            if (InGameManager.Instance != null)
            {
                state = InGameManager.Instance.CurrentState;
            }
            ShowPanelForState(state);
        }

        /// <summary>「ゲーム終了」ボタン：アプリを終了する（エディタではログだけ出す）。</summary>
        public void OnQuitGameClicked()
        {
#if UNITY_EDITOR
            Debug.Log("ゲーム終了ボタンが押されました（エディタでは終了しません）。");
#else
            Application.Quit();
#endif
        }

        /// <summary>パネルの表示を切り替える（null なら何もしない）。</summary>
        private static void SetPanelActive(GameObject panel, bool isActive)
        {
            if (panel != null && panel.activeSelf != isActive)
            {
                panel.SetActive(isActive);
            }
        }
    }
}
