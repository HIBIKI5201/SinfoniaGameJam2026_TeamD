using GravityGame.Core;
using GravityGame.Player;
using UnityEngine;

namespace GravityGame.Boss
{
    /// <summary>
    /// ボスが撃つ弾。まっすぐ飛んで、プレイヤーに当たるとダメージを与えて消える。
    /// Collider2D は「Is Trigger」として使う（Awake で自動的にオンにする）。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class BossProjectile : MonoBehaviour
    {
        // Initialize が呼ばれる前に当たったときのダメージ
        private const int DefaultDamage = 1;

        // 飛ぶ向きの長さ（の2乗）がこれより小さいときは、向きが無いとみなして今の向きのまま飛ぶ
        private const float MinDirectionSqrMagnitude = 0.0001f;

        [Header("寿命")]
        [Tooltip("この秒数が過ぎたら自動で消える。")]
        [SerializeField] private float _lifeTime = 5.0f;

        [Header("当たり判定")]
        [Tooltip("当たったら弾が消える地形のレイヤー。")]
        [SerializeField] private LayerMask _groundLayers;

        [Tooltip("プレイヤーに当たったときに押し返す速さ。")]
        [SerializeField] private float _knockbackForce = 5.0f;

        [Header("見た目")]
        [Tooltip("ON なら、飛ぶ向きに合わせて弾を回転させる（右向きの画像を想定）。")]
        [SerializeField] private bool _shouldRotateToDirection = true;

        private Rigidbody2D _rigidbody;
        private GameObject _owner;
        private int _damage = DefaultDamage;
        private Vector2 _moveDirection = Vector2.right;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody2D>();
            _rigidbody.gravityScale = 0f; // 弾は重力の影響を受けない
            _rigidbody.collisionDetectionMode = CollisionDetectionMode2D.Continuous; // 速い弾のすり抜け防止

            GetComponent<Collider2D>().isTrigger = true;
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
        /// <param name="owner">撃ったボス（自分には当たらない）。</param>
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
