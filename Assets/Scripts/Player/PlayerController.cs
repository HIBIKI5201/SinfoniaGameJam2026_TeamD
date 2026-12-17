using System;
using System.Collections.Generic;
using GravityGame.Core;
using GravityGame.Data;
using GravityGame.Gravity;
using GravityGame.Input;
using UnityEngine;

namespace GravityGame.Player
{
    /// <summary>
    /// プレイヤーの操作（移動・ジャンプ・重力反転・射撃）と被弾を管理する。
    /// 入力は LocalCoopInputHandler、重力は GravityBody2D から受け取る。
    /// HP は InGameManager のチーム共有HPを使い、無敵時間だけはプレイヤーごとに持つ。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(GravityBody2D), typeof(LocalCoopInputHandler))]
    public class PlayerController : MonoBehaviour, IDamageable
    {
        // 向きを表す値（右 = 1, 左 = -1）。Scale の X の符号にもそのまま使う
        private const int FacingRight = 1;
        private const int FacingLeft = -1;

        // 左右入力がこれより小さいときは、向きを変えない（スティックのわずかなブレを無視する）
        private const float FacingInputThreshold = 0.01f;

        // コライダーが無いときに使う、体の高さの半分（ワールド単位）
        private const float DefaultHalfHeight = 0.5f;

        // 見た目の Scale の Y の符号（重力が下なら正立 +1、上なら逆さま -1）
        private const float UprightScaleSign = 1f;
        private const float UpsideDownScaleSign = -1f;

        // 無敵中の点滅：この秒数ごとに「普通の見た目」と「薄い見た目」を切り替える
        private const float InvincibleBlinkInterval = 0.08f;

        // 無敵中の点滅で薄くなったときのアルファ（不透明度）
        private const float InvincibleBlinkAlpha = 0.35f;

        // 点滅は「普通」「薄い」の2つの見た目を交互に繰り返す
        private const int BlinkPatternCount = 2;

        [Header("プレイヤー")]
        [Tooltip("1P か 2P か。1P は重力を上へ、2P は下へ反転できる。")]
        [SerializeField] private PlayerId _playerId = PlayerId.Player1;

        [Tooltip("プレイヤーの調整値。未設定ならデフォルト値で動く。")]
        [SerializeField] private PlayerConfig _config;

        [Header("見た目")]
        [Tooltip("向きや上下反転に合わせて Scale を変える見た目のルート。未設定なら自分自身。")]
        [SerializeField] private Transform _visualRoot;

        [Header("射撃")]
        [Tooltip("弾が出る位置。未設定なら自分の位置。")]
        [SerializeField] private Transform _firePoint;

        [Tooltip("撃つ弾のプレハブ。")]
        [SerializeField] private PlayerBullet _bulletPrefab;

        [Header("接地判定")]
        [Tooltip("地面（床・天井・箱など）として扱うレイヤー。プレイヤー自身のレイヤーは入れない。")]
        [SerializeField] private LayerMask _groundLayers;

        [Tooltip("接地判定の位置。未設定ならコライダーの大きさから足元を自動で計算する。")]
        [SerializeField] private Transform _groundCheckPoint;

        [Tooltip("接地判定の円の半径。")]
        [SerializeField] private float _groundCheckRadius = 0.2f;

        // ---- イベント（UI や演出をつなぐ用） ----

        /// <summary>HP が変わったときに呼ばれる。引数は（今の HP, 最大 HP）。</summary>
        public event Action<int, int> OnHpChanged;

        /// <summary>溜めの割合が変わったときに呼ばれる。引数は 0〜1。</summary>
        public event Action<float> OnChargeChanged;

        /// <summary>弾を撃ったときに呼ばれる。引数は溜め弾なら true。</summary>
        public event Action<bool> OnShotFired;

        /// <summary>倒れたときに呼ばれる。</summary>
        public event Action<PlayerId> OnDefeated;

        // ---- 公開プロパティ ----

        /// <summary>1P か 2P か。</summary>
        public PlayerId PlayerId => _playerId;

        /// <summary>今の HP（チーム共有）。InGameManager が無いとき（単体テスト）は自分だけの HP。</summary>
        public int CurrentHp => InGameManager.Instance != null ? InGameManager.Instance.TeamCurrentHp : _fallbackHp;

        /// <summary>最大 HP（チーム共有）。InGameManager が無いとき（単体テスト）は PlayerConfig の値。</summary>
        public int MaxHp => InGameManager.Instance != null ? InGameManager.Instance.TeamMaxHp : _config.MaxHp;

        /// <summary>生きているなら true。</summary>
        public bool IsAlive => CurrentHp > 0;

        /// <summary>無敵時間中なら true。</summary>
        public bool IsInvincible => _invincibleTimer > 0f;

        /// <summary>地面（床か天井）に立っているなら true。</summary>
        public bool IsGrounded { get; private set; }

        /// <summary>溜めの割合（0〜1）。1 で溜め弾が撃てる。</summary>
        public float ChargeRatio
        {
            get
            {
                if (_config.ChargeRequiredTime <= 0f)
                {
                    return 1f; // 溜め時間が 0 以下なら、いつでも満タン扱い
                }
                return Mathf.Clamp01(_chargeTimer / _config.ChargeRequiredTime);
            }
        }

        /// <summary>溜めが完了しているなら true。</summary>
        public bool IsFullyCharged => _chargeTimer >= _config.ChargeRequiredTime;

        // ---- 内部で使う変数 ----
        private Rigidbody2D _rigidbody;
        private GravityBody2D _gravityBody;
        private LocalCoopInputHandler _input;
        private Collider2D _bodyCollider;

        private int _facing = FacingRight; // 向き（FacingRight か FacingLeft）
        private bool _isJumpRequested;     // Update で押されたジャンプを FixedUpdate で実行する
        private float _chargeTimer;        // 射撃ボタンを押し続けている時間
        private float _normalFireCooldown; // 通常弾を次に撃てるまでの時間
        private float _invincibleTimer;    // 無敵時間の残り（プレイヤーごと）
        private bool _hasWarnedNoBullet;   // 弾プレハブ未設定の警告を出したか

        private int _fallbackHp;                    // InGameManager が無いとき（単体テスト）だけ使う HP
        private InGameManager _subscribedManager;   // HP の変化を購読している InGameManager
        private bool _isDefeated;                   // もう倒れた処理をしたか（二重に倒れないため）

        private Vector2 _tetherPullVelocity;        // 紐（PlayerTether）から渡される引き戻しの速度

        private SpriteRenderer[] _visualRenderers;  // 無敵中に点滅させる見た目
        private float[] _originalAlphas;            // 点滅させる前の、それぞれのアルファ
        private bool _isBlinking;                   // 今点滅しているか（終わったら元に戻すため）

        private readonly List<Collider2D> _groundHits = new List<Collider2D>();

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody2D>();
            _gravityBody = GetComponent<GravityBody2D>();
            _input = GetComponent<LocalCoopInputHandler>();
            _bodyCollider = GetComponent<Collider2D>();

            // Inspector で片方だけ 2P に設定し忘れるミスを防ぐため、入力側の番号を自動で合わせる
            _input.SetPlayerId(_playerId);

            // 回転して転がらないようにする
            _rigidbody.freezeRotation = true;

            if (_config == null)
            {
                Debug.LogWarning($"{name}: PlayerConfig が設定されていません。デフォルト値を使います。");
                _config = ScriptableObject.CreateInstance<PlayerConfig>();
            }

            if (_visualRoot == null)
            {
                _visualRoot = transform;
            }
            if (_firePoint == null)
            {
                _firePoint = transform;
            }

            _fallbackHp = _config.MaxHp;

            // 点滅用に、見た目の SpriteRenderer と元のアルファを覚えておく
            _visualRenderers = _visualRoot.GetComponentsInChildren<SpriteRenderer>();
            _originalAlphas = new float[_visualRenderers.Length];
            for (int i = 0; i < _visualRenderers.Length; i++)
            {
                _originalAlphas[i] = _visualRenderers[i].color.a;
            }
        }

        private void OnEnable()
        {
            _gravityBody.OnGravityFlipped += HandleGravityFlipped;
            TrySubscribeToManager();
        }

        private void Start()
        {
            // OnEnable の時点で InGameManager がまだ準備できていなかった場合に備えて、もう一度試す
            TrySubscribeToManager();

            UpdateVisualScale();
            OnHpChanged?.Invoke(CurrentHp, MaxHp);
        }

        private void OnDisable()
        {
            _gravityBody.OnGravityFlipped -= HandleGravityFlipped;

            if (_subscribedManager != null)
            {
                _subscribedManager.OnTeamHpChanged -= HandleTeamHpChanged;
            }
            _subscribedManager = null;

            // 無効になったら、紐の引き戻しと点滅を止める
            _tetherPullVelocity = Vector2.zero;
            RestoreVisualAlpha();
        }

        private void Update()
        {
            // 無敵時間を減らす
            if (_invincibleTimer > 0f)
            {
                _invincibleTimer -= Time.deltaTime;
            }

            // 無敵中だけ点滅させる（被弾した本人だけが点滅する）
            UpdateInvincibleBlink();

            // 通常弾のクールタイムを減らす
            if (_normalFireCooldown > 0f)
            {
                _normalFireCooldown -= Time.deltaTime;
            }

            if (IsControlLocked())
            {
                _isJumpRequested = false;
                ResetCharge();
                return;
            }

            // 向きの更新
            if (_input.MoveX > FacingInputThreshold && _facing != FacingRight)
            {
                _facing = FacingRight;
                UpdateVisualScale();
            }
            else if (_input.MoveX < -FacingInputThreshold && _facing != FacingLeft)
            {
                _facing = FacingLeft;
                UpdateVisualScale();
            }

            // ジャンプは FixedUpdate で実行する
            if (_input.WasJumpPressedThisFrame)
            {
                _isJumpRequested = true;
            }

            // 重力反転（1P は上へ、2P は下へだけ）
            if (_input.WasGravityFlipPressedThisFrame && GravityController.Instance != null)
            {
                GravityController.Instance.TryFlipByPlayer(_playerId);
            }

            UpdateShooting();
        }

        private void FixedUpdate()
        {
            IsGrounded = CheckGrounded();

            Vector2 velocity = _rigidbody.linearVelocity;

            // ---- 左右移動 ----
            float targetSpeedX = 0f;
            if (!IsControlLocked())
            {
                targetSpeedX = _input.MoveX * _config.MoveSpeed;
            }

            if (IsGrounded)
            {
                // 地上ではすぐに目標スピードにする
                velocity.x = targetSpeedX;
            }
            else
            {
                // 空中では少しだけ滑らかに近づける
                velocity.x = Mathf.Lerp(velocity.x, targetSpeedX, _config.AirControlRate);
            }

            // ---- ジャンプ（一段だけ） ----
            if (_isJumpRequested)
            {
                _isJumpRequested = false;
                if (IsGrounded)
                {
                    // 頭上の方向へ跳ぶ（天井に立っているときは下へ跳ぶ）
                    Vector2 up = _gravityBody.GravityUpDirection;
                    velocity.y = up.y * _config.JumpForce;
                }
            }

            // ---- 紐（PlayerTether）による引き戻し ----
            if (!IsControlLocked())
            {
                // 左右は毎フレーム目標スピードで上書きされるので、そのまま引き戻し速度を足す
                velocity.x += _tetherPullVelocity.x;

                // 上下は毎フレーム足すと加速し続けるため、引っ張る向きに対して最低でもその速度になるようにする
                if (_tetherPullVelocity.y > 0f)
                {
                    velocity.y = Mathf.Max(velocity.y, _tetherPullVelocity.y);
                }
                else if (_tetherPullVelocity.y < 0f)
                {
                    velocity.y = Mathf.Min(velocity.y, _tetherPullVelocity.y);
                }
            }

            _rigidbody.linearVelocity = velocity;
        }

        // =====================================================================
        // 射撃
        // =====================================================================

        /// <summary>
        /// 射撃の処理。押した瞬間に通常弾、押し続けて離すと溜め弾。
        /// </summary>
        private void UpdateShooting()
        {
            // 押している間は溜める
            if (_input.IsFireHeld)
            {
                float previousRatio = ChargeRatio;
                _chargeTimer += Time.deltaTime;
                if (!Mathf.Approximately(previousRatio, ChargeRatio))
                {
                    OnChargeChanged?.Invoke(ChargeRatio);
                }
            }

            // 押した瞬間に通常弾（タップ撃ち）
            if (_input.WasFirePressedThisFrame && _normalFireCooldown <= 0f)
            {
                Shoot(false);
                _normalFireCooldown = _config.NormalFireInterval;
            }

            // 離した瞬間、溜めが完了していれば溜め弾
            if (_input.WasFireReleasedThisFrame)
            {
                if (IsFullyCharged)
                {
                    Shoot(true);
                }
                ResetCharge();
            }
        }

        /// <summary>
        /// 弾を1発撃つ。
        /// </summary>
        /// <param name="isCharged">溜め弾なら true。</param>
        private void Shoot(bool isCharged)
        {
            if (_bulletPrefab == null)
            {
                // 未設定でも止まらないように、警告を1回だけ出して何もしない
                if (!_hasWarnedNoBullet)
                {
                    Debug.LogWarning($"{name}: Bullet Prefab が設定されていないため、弾を撃てません。");
                    _hasWarnedNoBullet = true;
                }
                return;
            }

            float speed = isCharged ? _config.ChargeBulletSpeed : _config.NormalBulletSpeed;
            int damage = isCharged ? _config.ChargeDamage : _config.NormalDamage;
            Vector2 direction = new Vector2(_facing, 0f);

            PlayerBullet bullet = Instantiate(_bulletPrefab, _firePoint.position, Quaternion.identity);
            if (isCharged)
            {
                bullet.transform.localScale *= _config.ChargeBulletScale;
            }
            bullet.Initialize(direction, speed, damage, isCharged, gameObject);

            OnShotFired?.Invoke(isCharged);
        }

        /// <summary>溜めをリセットする。</summary>
        private void ResetCharge()
        {
            if (_chargeTimer > 0f)
            {
                _chargeTimer = 0f;
                OnChargeChanged?.Invoke(0f);
            }
        }

        // =====================================================================
        // 体力
        // =====================================================================

        /// <summary>
        /// ダメージを受ける。無敵時間中や、もう倒れているときは何もしない。
        /// HP はチーム共有なので InGameManager に減らしてもらう。無敵時間とノックバックは自分だけ。
        /// </summary>
        public void TakeDamage(int amount, Vector2 knockback = default, bool isCrush = false)
        {
            if (!IsAlive || IsInvincible || amount <= 0)
            {
                return;
            }

            // 無敵時間はプレイヤーごと（もう1人は無敵にならない）
            _invincibleTimer = _config.InvincibleDuration;

            // ノックバックは被弾した本人だけ
            if (knockback != Vector2.zero)
            {
                _rigidbody.linearVelocity = knockback;
            }

            if (InGameManager.Instance != null)
            {
                // HP が変わると OnTeamHpChanged → HandleTeamHpChanged が呼ばれる
                InGameManager.Instance.DamageTeam(amount, _playerId);
                return;
            }

            // InGameManager が無いとき（単体テスト）は自分の HP を減らす
            _fallbackHp = Mathf.Max(0, _fallbackHp - amount);
            OnHpChanged?.Invoke(_fallbackHp, _config.MaxHp);
            if (_fallbackHp <= 0 && !_isDefeated)
            {
                Defeat();
            }
        }

        /// <summary>
        /// 紐（PlayerTether）から引き戻しの速度を受け取る。FixedUpdate で移動の速度に足す。
        /// </summary>
        /// <param name="pullVelocity">引き戻しの速度。引っ張らないときは Vector2.zero。</param>
        public void SetTetherPullVelocity(Vector2 pullVelocity)
        {
            _tetherPullVelocity = pullVelocity;
        }

        /// <summary>チーム共有HPが変わったとき。UI 用のイベントを流し、0 になったら倒れる。</summary>
        private void HandleTeamHpChanged(int hp, int maxHp)
        {
            OnHpChanged?.Invoke(hp, maxHp);

            if (hp <= 0 && !_isDefeated)
            {
                Defeat();
            }
        }

        /// <summary>倒れたときの処理。</summary>
        private void Defeat()
        {
            _isDefeated = true;
            ResetCharge();
            OnDefeated?.Invoke(_playerId);
        }

        /// <summary>
        /// 無敵中は見た目を点滅させ、無敵が終わったら元のアルファに戻す。
        /// </summary>
        private void UpdateInvincibleBlink()
        {
            if (_visualRenderers.Length == 0)
            {
                return;
            }

            if (!IsInvincible)
            {
                if (_isBlinking)
                {
                    RestoreVisualAlpha();
                }
                return;
            }

            // 残り時間を InvincibleBlinkInterval で区切り、偶数番目は普通・奇数番目は薄くする
            int blinkStep = Mathf.FloorToInt(_invincibleTimer / InvincibleBlinkInterval);
            bool isFaded = blinkStep % BlinkPatternCount != 0;

            for (int i = 0; i < _visualRenderers.Length; i++)
            {
                if (_visualRenderers[i] == null)
                {
                    continue;
                }
                Color color = _visualRenderers[i].color;
                color.a = isFaded ? InvincibleBlinkAlpha : _originalAlphas[i];
                _visualRenderers[i].color = color;
            }
            _isBlinking = true;
        }

        /// <summary>点滅で変えたアルファを元に戻す。</summary>
        private void RestoreVisualAlpha()
        {
            if (_visualRenderers == null)
            {
                return;
            }

            for (int i = 0; i < _visualRenderers.Length; i++)
            {
                if (_visualRenderers[i] == null)
                {
                    continue;
                }
                Color color = _visualRenderers[i].color;
                color.a = _originalAlphas[i];
                _visualRenderers[i].color = color;
            }
            _isBlinking = false;
        }

        // =====================================================================
        // その他
        // =====================================================================

        /// <summary>
        /// 操作できない状態なら true。
        /// 倒れているとき、または InGameManager がプレイ中（Chase / Boss）以外のとき。
        /// InGameManager がシーンに無いとき（単体テスト）は操作できる。
        /// </summary>
        private bool IsControlLocked()
        {
            if (!IsAlive)
            {
                return true;
            }
            if (InGameManager.Instance == null)
            {
                return false;
            }
            return !InGameManager.Instance.IsPlaying();
        }

        /// <summary>InGameManager のチーム共有HPの変化を購読する（二重に購読しないように相手を覚えておく）。</summary>
        private void TrySubscribeToManager()
        {
            if (_subscribedManager != null || InGameManager.Instance == null)
            {
                return;
            }

            _subscribedManager = InGameManager.Instance;
            _subscribedManager.OnTeamHpChanged += HandleTeamHpChanged;
        }

        /// <summary>重力が反転したら、見た目の上下を合わせる。</summary>
        private void HandleGravityFlipped(GravityDirection newDirection)
        {
            UpdateVisualScale();
        }

        /// <summary>
        /// 見た目の Scale を更新する。
        /// X の符号 = 向き（右 +1 / 左 -1）、Y の符号 = 重力（下 +1 / 上 -1 で天井に逆さに立つ）。
        /// </summary>
        private void UpdateVisualScale()
        {
            Vector3 scale = _visualRoot.localScale;
            scale.x = Mathf.Abs(scale.x) * _facing;
            scale.y = Mathf.Abs(scale.y) * (_gravityBody.CurrentDirection == GravityDirection.Down ? UprightScaleSign : UpsideDownScaleSign);
            _visualRoot.localScale = scale;
        }

        /// <summary>
        /// 接地判定の円の中心を求める。重力の向きに合わせて、足元側（重力の方向）に置く。
        /// </summary>
        private Vector2 GetGroundCheckPosition()
        {
            Vector2 center = transform.position;
            Vector2 down = -_gravityBody.GravityUpDirection;

            if (_groundCheckPoint != null)
            {
                // 置かれた位置から「中心からの距離」だけ使い、上下は重力の向きに合わせる
                Vector2 offset = (Vector2)_groundCheckPoint.position - center;
                return center + new Vector2(offset.x, 0f) + down * Mathf.Abs(offset.y);
            }

            // 未設定なら、コライダーの下端から PlayerConfig の GroundCheckDistance だけ先まで届く位置に円を置く
            float halfHeight = DefaultHalfHeight;
            if (_bodyCollider != null)
            {
                center = _bodyCollider.bounds.center;
                halfHeight = _bodyCollider.bounds.extents.y;
            }
            float distance = halfHeight + _config.GroundCheckDistance - _groundCheckRadius;
            return center + down * distance;
        }

        /// <summary>地面（床か天井）に立っているか調べる。</summary>
        private bool CheckGrounded()
        {
            ContactFilter2D filter = new ContactFilter2D();
            filter.SetLayerMask(_groundLayers);
            filter.useTriggers = false;

            int count = Physics2D.OverlapCircle(GetGroundCheckPosition(), _groundCheckRadius, filter, _groundHits);
            for (int i = 0; i < count; i++)
            {
                // 自分自身のコライダーは無視する
                if (_groundHits[i].attachedRigidbody != _rigidbody)
                {
                    return true;
                }
            }
            return false;
        }

        private void OnDrawGizmosSelected()
        {
            // シーンビューで接地判定の位置を確認できるようにする
            if (_gravityBody == null)
            {
                _gravityBody = GetComponent<GravityBody2D>();
                _bodyCollider = GetComponent<Collider2D>();
            }
            if (_config == null || _gravityBody == null)
            {
                return;
            }

            Gizmos.color = IsGrounded ? Color.green : Color.red;
            Gizmos.DrawWireSphere(GetGroundCheckPosition(), _groundCheckRadius);
        }
    }
}
