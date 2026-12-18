using System;
using GravityGame.Core;
using GravityGame.Player;
using UnityEngine;

namespace GravityGame.Boss
{
    /// <summary>
    /// ボスや敵が撃つ弾。まっすぐ飛んで、プレイヤーに当たるとダメージを与えて消える。
    /// 「撃ち落とせる弾」にすると、プレイヤーの弾を当てて壊せる（IDamageable として扱われる）。
    /// Collider2D は「Is Trigger」として使う（Awake で自動的にオンにする）。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class BossProjectile : MonoBehaviour, IDamageable
    {
        // Initialize が呼ばれる前に当たったときのダメージ
        private const int DefaultDamage = 1;

        // 飛ぶ向きの長さ（の2乗）がこれより小さいときは、向きが無いとみなして今の向きのまま飛ぶ
        private const float MinDirectionSqrMagnitude = 0.0001f;

        // 撃ち落とすのに必要なダメージ量の下限（0 以下だと最初から壊れている扱いになるため）
        private const int MinHp = 1;

        [Header("寿命")]
        [Tooltip("この秒数が過ぎたら自動で消える。")]
        [SerializeField] private float _lifeTime = 5.0f;

        [Header("当たり判定")]
        [Tooltip("当たったら弾が消える地形のレイヤー。")]
        [SerializeField] private LayerMask _groundLayers;

        [Tooltip("プレイヤーに当たったときに押し返す速さ。")]
        [SerializeField] private float _knockbackForce = 5.0f;

        [Header("撃ち落とし（破壊可能弾）")]
        [Tooltip("ON なら、プレイヤーの弾を当てて撃ち落とせる。")]
        [SerializeField] private bool _isDestructible = false;

        [Tooltip("撃ち落とすのに必要なダメージ量。")]
        [SerializeField] private int _maxHp = 1;

        [Header("見た目")]
        [Tooltip("ON なら、飛ぶ向きに合わせて弾を回転させる（右向きの画像を想定）。")]
        [SerializeField] private bool _shouldRotateToDirection = true;

        // ---- イベント ----

        /// <summary>どれかの弾が撃ち落とされたときに呼ばれる（HUD や演出用）。引数は撃ち落とされた弾。</summary>
        public static event Action<BossProjectile> OnAnyProjectileDestroyed;

        // ---- 公開プロパティ ----

        /// <summary>撃ち落とせる弾なら true。</summary>
        public bool IsDestructible => _isDestructible;

        /// <summary>
        /// 撃ち落とせる弾で、まだ壊れていないなら true。
        /// 撃ち落とせない弾は常に false なので、プレイヤーの弾はダメージを与えずに素通りする。
        /// </summary>
        public bool IsAlive => _isDestructible && _currentHp > 0;

        private Rigidbody2D _rigidbody;
        private GameObject _owner;
        private int _damage = DefaultDamage;
        private Vector2 _moveDirection = Vector2.right;
        private int _currentHp; // 撃ち落とされるまでの残りHP

        /// <summary>
        /// 「ドメインリロードなしでプレイ開始」の設定でも、前回のプレイの購読が残らないように static イベントを空にする。
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticEvents()
        {
            OnAnyProjectileDestroyed = null;
        }

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody2D>();
            _rigidbody.gravityScale = 0f; // 弾は重力の影響を受けない
            _rigidbody.collisionDetectionMode = CollisionDetectionMode2D.Continuous; // 速い弾のすり抜け防止

            GetComponent<Collider2D>().isTrigger = true;

            _currentHp = Mathf.Max(MinHp, _maxHp);
        }

        private void Start()
        {
            Destroy(gameObject, _lifeTime);
        }

        /// <summary>
        /// 弾を発射する。生成した直後に呼ぶ。
        /// </summary>
        /// <param name="direction">飛ぶ向き。</param>
        /// <param name="speed">スピード。</param>
        /// <param name="damage">当たったときのダメージ。</param>
        /// <param name="owner">撃ったボスや敵（自分には当たらない）。</param>
        public void Initialize(Vector2 direction, float speed, int damage, GameObject owner)
        {
            _damage = damage;
            _owner = owner;

            if (direction.sqrMagnitude > MinDirectionSqrMagnitude)
            {
                _moveDirection = direction.normalized;
            }
            _rigidbody.linearVelocity = _moveDirection * speed;

            if (_shouldRotateToDirection)
            {
                float angle = Mathf.Atan2(_moveDirection.y, _moveDirection.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }
        }

        /// <summary>
        /// 撃ち落とせる弾にするかを設定する。生成した直後に、撃った側から呼ぶ。
        /// </summary>
        /// <param name="isDestructible">撃ち落とせる弾にするなら true。</param>
        /// <param name="maxHp">撃ち落とすのに必要なダメージ量（1 以上）。</param>
        public void SetDestructible(bool isDestructible, int maxHp = 1)
        {
            _isDestructible = isDestructible;
            _maxHp = Mathf.Max(MinHp, maxHp);
            _currentHp = _maxHp;
        }

        /// <summary>
        /// ダメージを受ける（プレイヤーの弾が当たったとき）。撃ち落とせない弾は何もしない。
        /// HP が 0 になったら OnAnyProjectileDestroyed を発火して消える。
        /// </summary>
        /// <param name="amount">ダメージ量。</param>
        /// <param name="knockback">弾は吹き飛ばないので使わない。</param>
        /// <param name="isCrush">使わない。</param>
        public void TakeDamage(int amount, Vector2 knockback = default, bool isCrush = false)
        {
            if (!IsAlive || amount <= 0)
            {
                return;
            }

            _currentHp = Mathf.Max(0, _currentHp - amount);
            if (_currentHp <= 0)
            {
                OnAnyProjectileDestroyed?.Invoke(this);
                Destroy(gameObject);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            // 撃ったボス自身には当たらない
            if (_owner != null && other.transform.IsChildOf(_owner.transform))
            {
                return;
            }

            // ほかのボスの弾には当たらない
            if (other.GetComponent<BossProjectile>() != null)
            {
                return;
            }

            // プレイヤーの弾とぶつかっても、ここでは何もしない
            // （撃ち落とせる弾なら、プレイヤーの弾の側から TakeDamage が呼ばれる。撃ち落とせない弾は素通りする）
            if (other.GetComponent<PlayerBullet>() != null)
            {
                return;
            }

            // プレイヤーに当たったらダメージを与えて消える（倒れているプレイヤーはすり抜ける）
            PlayerController player = other.GetComponentInParent<PlayerController>();
            if (player != null)
            {
                if (player.IsAlive)
                {
                    IDamageable target = player;
                    target.TakeDamage(_damage, _moveDirection * _knockbackForce);
                    Destroy(gameObject);
                }
                return;
            }

            // 地形に当たったら消える
            if (IsInLayerMask(other.gameObject.layer, _groundLayers))
            {
                Destroy(gameObject);
            }
        }

        /// <summary>レイヤーがレイヤーマスクに含まれているか調べる。</summary>
        private static bool IsInLayerMask(int layer, LayerMask mask)
        {
            // 1 << layer で「そのレイヤーだけ 1 のビット」を作り、マスクと重なるか調べる
            return (mask.value & (1 << layer)) != 0;
        }
    }
}
