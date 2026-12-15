using System.Collections;
using GravityGame.Boss;
using GravityGame.CameraControl;
using GravityGame.Core;
using UnityEngine;

namespace GravityGame.Mock
{
    /// <summary>
    /// テストプレイ用のつなぎ役。
    /// ・ボス部屋に入った（またはボス戦ステートになった）ら、カメラをボス部屋に固定する。
    /// ・ボスがダメージを受けたら白く光らせ、倒されたら暗い灰色にする（見た目で分かりやすくする）。
    /// </summary>
    public class MockBossArenaBridge : MonoBehaviour
    {
        // ダメージを受けたときに白く光る秒数
        private const float FlashDuration = 0.1f;

        // 倒されたときの色（暗い灰色）
        private static readonly Color DefeatedColor = new Color(0.25f, 0.25f, 0.25f, 1f);

        [Header("参照")]
        [Tooltip("ボス部屋の入口のトリガー。")]
        [SerializeField] private BossArenaTrigger _bossArenaTrigger;

        [Tooltip("ボス。")]
        [SerializeField] private BossController _bossController;

        [Tooltip("2人用カメラ。未設定ならシーン内から探す。")]
        [SerializeField] private CoopCameraController _coopCamera;

        [Header("カメラの固定")]
        [Tooltip("ボス戦中に画面の中心にする位置。")]
        [SerializeField] private Vector2 _arenaCenter = Vector2.zero;

        [Tooltip("ボス戦中のズーム（OrthographicSize）。")]
        [SerializeField] private float _arenaOrthoSize = 8f;

        [Header("見た目")]
        [Tooltip("光らせる・暗くするボスの体のスプライト。")]
        [SerializeField] private SpriteRenderer _bossSpriteRenderer;

        private Color _originalColor = Color.white;  // ボスの元の色
        private Coroutine _flashRoutine;             // 白く光らせている処理
        private bool _isBossDefeated;                // ボスが倒されたら true
        private bool _hasLockedCamera;               // カメラをもう固定したら true

        private bool _isSubscribed;                  // トリガーとボスのイベントを購読中なら true
        private InGameManager _subscribedManager;    // 購読中の InGameManager

        private void Awake()
        {
            if (_bossSpriteRenderer != null)
            {
                _originalColor = _bossSpriteRenderer.color;
            }
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void Start()
        {
            if (_coopCamera == null)
            {
                _coopCamera = FindFirstObjectByType<CoopCameraController>();
            }

            // OnEnable の時点で InGameManager がまだ準備できていなかった場合に備えて、もう一度試す
            Subscribe();

            // すでにボス戦ステートで始まっていたら、すぐにカメラを固定する
            if (InGameManager.Instance != null && InGameManager.Instance.CurrentState == GameState.Boss)
            {
                LockCameraToArena();
            }
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        // =====================================================================
        // 購読
        // =====================================================================

        /// <summary>トリガー・ボス・InGameManager のイベントを購読する（二重に購読しない）。</summary>
        private void Subscribe()
        {
            if (!_isSubscribed)
            {
                if (_bossArenaTrigger != null)
                {
                    _bossArenaTrigger.OnArenaEntered += HandleArenaEntered;
                }
                if (_bossController != null)
                {
                    _bossController.OnDamaged += HandleBossDamaged;
                    _bossController.OnDefeated += HandleBossDefeated;
                }
                _isSubscribed = true;
            }

            // InGameManager は Awake の順番によってはまだ無いことがあるので、別に管理する
            if (_subscribedManager == null && InGameManager.Instance != null)
            {
                _subscribedManager = InGameManager.Instance;
                _subscribedManager.OnStateChanged += HandleStateChanged;
            }
        }

        /// <summary>購読をすべて解除する（何度呼んでも大丈夫）。</summary>
        private void Unsubscribe()
        {
            if (_isSubscribed)
            {
                if (_bossArenaTrigger != null)
                {
                    _bossArenaTrigger.OnArenaEntered -= HandleArenaEntered;
                }
                if (_bossController != null)
                {
                    _bossController.OnDamaged -= HandleBossDamaged;
                    _bossController.OnDefeated -= HandleBossDefeated;
                }
                _isSubscribed = false;
            }

            if (_subscribedManager != null)
            {
                _subscribedManager.OnStateChanged -= HandleStateChanged;
                _subscribedManager = null;
            }
        }

        // =====================================================================
        // カメラの固定
        // =====================================================================

        /// <summary>プレイヤーがボス部屋に入ったとき。</summary>
        private void HandleArenaEntered()
        {
            LockCameraToArena();
        }

        /// <summary>ゲームのステートが変わったとき。ボス戦になったらカメラを固定する。</summary>
        private void HandleStateChanged(GameState previousState, GameState nextState)
        {
            if (nextState == GameState.Boss)
            {
                LockCameraToArena();
            }
        }

        /// <summary>カメラをボス部屋に固定する（一度だけ）。</summary>
        private void LockCameraToArena()
        {
            if (_hasLockedCamera)
            {
                return;
            }

            if (_coopCamera == null)
            {
                Debug.LogWarning($"{name}: CoopCameraController が見つからないため、カメラを固定できません。");
                return;
            }

            _coopCamera.LockToArea(_arenaCenter, _arenaOrthoSize);
            _hasLockedCamera = true;
        }

        // =====================================================================
        // ボスの見た目
        // =====================================================================

        /// <summary>ボスがダメージを受けたとき。少しの間だけ白く光らせる。</summary>
        private void HandleBossDamaged(bool wasCrushed)
        {
            if (_bossSpriteRenderer == null || _isBossDefeated)
            {
                return;
            }

            if (_flashRoutine != null)
            {
                StopCoroutine(_flashRoutine);
            }
            _flashRoutine = StartCoroutine(FlashWhite());
        }

        /// <summary>白く光らせて、少し待ってから元の色に戻す。</summary>
        private IEnumerator FlashWhite()
        {
            _bossSpriteRenderer.color = Color.white;

            // ヒットストップで時間が遅くなっても、決まった時間で戻るように実時間で待つ
            yield return new WaitForSecondsRealtime(FlashDuration);

            if (!_isBossDefeated && _bossSpriteRenderer != null)
            {
                _bossSpriteRenderer.color = _originalColor;
            }
            _flashRoutine = null;
        }

        /// <summary>ボスが倒されたとき。暗い灰色にして、倒れたことを分かりやすくする。</summary>
        private void HandleBossDefeated()
        {
            _isBossDefeated = true;

            if (_flashRoutine != null)
            {
                StopCoroutine(_flashRoutine);
                _flashRoutine = null;
            }

            if (_bossSpriteRenderer != null)
            {
                _bossSpriteRenderer.color = DefeatedColor;
            }
        }
    }
}
