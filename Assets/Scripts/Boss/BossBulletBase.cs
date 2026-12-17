using GravityGame.Core;
using GravityGame.Gravity;
using GravityGame.Player;
using UnityEngine;

namespace GravityGame.Boss
{
    /// <summary>
    /// ボスの弾の「土台（基底クラス）」。チームメンバーが自分の弾を作るときは、これを継承する。
    /// 新しい弾の作り方：
    ///   1. BossBulletBase を継承したスクリプトを1つ作る（StraightBossBullet.cs をコピーすると早い）。
    ///   2. 動きを変えたいときは UpdateMovement を override する。
    ///   3. 弾の見た目＋Rigidbody2D＋Collider2D＋そのスクリプトを付けたプレハブを作る。
    ///   4. BossController の「Bullet Prefabs」リストに登録する。
    /// Collider2D は「Is Trigger」として使う（Awake で自動的にオンにする）。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public abstract class BossBulletBase : MonoBehaviour
    {
        // 飛ぶ向きの長さ（の2乗）がこれより小さいときは、向きが無いとみなす
        private const float MinDirectionSqrMagnitude = 0.0001f;

        [Header("基本")]
        [Tooltip("弾のスピード。")]
        [SerializeField] private float _speed = 8f;

        [Tooltip("プレイヤーに当たったときのダメージ。")]
        [SerializeField] private int _damage = 1;

        [Tooltip("この秒数が過ぎたら自動で消える。")]
        [SerializeField] private float _lifeTime = 5f;

        [Tooltip("プレイヤーに当たったときに押し返す速さ。")]
        [SerializeField] private float _knockbackForce = 5f;

        [Header("当たり判定")]
        [Tooltip("当たったら弾が消える地形のレイヤー。")]
        [SerializeField] private LayerMask _groundLayers;

        [Header("見た目・動き")]
        [Tooltip("ON なら、飛ぶ向きに合わせて弾を回転させる（右向きの画像を想定）。")]
        [SerializeField] private bool _shouldRotateToDirection = true;

        [Tooltip("ON なら、ステージの重力（GravityController）の影響を受けて落ちる。")]
        [SerializeField] private bool _isAffectedByGravity = false;

        // ---- 子クラスから使うプロパティ ----

        /// <summary>弾のスピード。</summary>
        protected float Speed => _speed;

        /// <summary>当たったときのダメージ。</summary>
        protected int Damage => _damage;

        /// <summary>飛ぶ向き（長さ 1）。</summary>
        protected Vector2 MoveDirection { get; private set; } = Vector2.right;

        /// <summary>撃ったボス（自分には当たらない）。</summary>
        protected GameObject Owner { get; private set; }

        /// <summary>狙っているプレイヤー（追いかける弾などで使う。無ければ null）。</summary>
        protected Transform TargetPlayer { get; private set; }

        /// <summary>弾の Rigidbody2D。</summary>
        protected Rigidbody2D Rigidbody { get; private set; }

        /// <summary>撃たれてからの経過時間（秒）。</summary>
        protected float ElapsedTime { get; private set; }

        // 重力で加わった速度（重力の影響を受けるときだけ使う）
        private Vector2 _gravityVelocity;

        protected virtual void Awake()
        {
            Rigidbody = GetComponent<Rigidbody2D>();
            Rigidbody.gravityScale = 0f; // Unity 標準の重力は使わない（必要なら自分で足す）
            Rigidbody.collisionDetectionMode = CollisionDetectionMode2D.Continuous; // 速い弾のすり抜け防止

            GetComponent<Collider2D>().isTrigger = true;
        }

        protected virtual void Start()
        {
            Destroy(gameObject, _lifeTime);
        }

        /// <summary>
        /// 弾を発射する。生成した直後に、撃った側から呼ぶ。
        /// </summary>
        /// <param name="direction">飛ぶ向き。</param>
        /// <param name="owner">撃ったボス（自分には当たらない）。</param>
        /// <param name="targetPlayer">狙うプレイヤー（無くてもよい）。</param>
        public void Initialize(Vector2 direction, GameObject owner, Transform targetPlayer = null)
        {
            Owner = owner;
            TargetPlayer = targetPlayer;
            ElapsedTime = 0f;
            _gravityVelocity = Vector2.zero;

            if (direction.sqrMagnitude > MinDirectionSqrMagnitude)
            {
                MoveDirection = direction.normalized;
            }

            RotateToDirection(MoveDirection);
            OnFired();
        }

        /// <summary>
        /// 発射された瞬間に1回だけ呼ばれる。演出や初期設定を足したいときに override する。
        /// </summary>
        protected virtual void OnFired()
        {
        }

        private void FixedUpdate()
        {
            ElapsedTime += Time.fixedDeltaTime;
            UpdateMovement(Time.fixedDeltaTime);
        }

        /// <summary>
        /// 毎物理フレーム呼ばれる弾の動き。デフォルトは「向き × スピード」でまっすぐ飛ぶ。
        /// 重力の影響を受ける設定なら、GravityController の重力も足していく。
        /// 動きを変えたい弾は override する。
        /// </summary>
        /// <param name="deltaTime">前のフレームからの経過時間（秒）。</param>
        protected virtual void UpdateMovement(float deltaTime)
        {
            Vector2 velocity = MoveDirection * Speed;

            if (_isAffectedByGravity && GravityController.Instance != null)
            {
                _gravityVelocity += GravityController.Instance.GravityVector * deltaTime;
                velocity += _gravityVelocity;
            }

            Rigidbody.linearVelocity = velocity;
        }

        /// <summary>
        /// 回転させる設定が ON なら、弾を指定した向きに回す（右向きの画像を想定）。
        /// </summary>
        /// <param name="direction">向けたい方向。</param>
        protected void RotateToDirection(Vector2 direction)
        {
            if (!_shouldRotateToDirection || direction.sqrMagnitude <= MinDirectionSqrMagnitude)
            {
                return;
            }

            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            // 撃ったボス自身には当たらない
            if (Owner != null && other.transform.IsChildOf(Owner.transform))
            {
                return;
            }

            // ほかのボスの弾どうしは当たらない
            if (other.GetComponent<BossBulletBase>() != null || other.GetComponent<BossProjectile>() != null)
            {
                return;
            }

            // プレイヤーの弾とぶつかっても何もしない（素通りする）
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
                    target.TakeDamage(_damage, MoveDirection * _knockbackForce);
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
