using UnityEngine;

namespace GravityGame.Data
{
    /// <summary>
    /// 雑魚敵の調整値（体力・移動・接触ダメージ・圧殺演出）。
    /// </summary>
    [CreateAssetMenu(fileName = "EnemyConfig", menuName = "GravityGame/Enemy Config")]
    public class EnemyConfig : ScriptableObject
    {
        [Header("体力")]
        [Tooltip("最大HP。1 なら弾1発・圧殺1回で倒れる（ワンパン）。")]
        [SerializeField] private int _maxHp = 1;

        [Header("移動")]
        [Tooltip("左右の移動スピード。")]
        [SerializeField] private float _moveSpeed = 2.5f;

        [Tooltip("敵にかかる重力の倍率。1 で普通。")]
        [SerializeField] private float _gravityMultiplier = 1.0f;

        [Tooltip("スタート地点から左右に何メートルまで歩くか。0 以下なら距離の制限なし（壁に当たるまで歩く）。")]
        [SerializeField] private float _patrolDistance = 4.0f;

        [Tooltip("前方の壁を探す距離（体の端からの距離）。")]
        [SerializeField] private float _wallCheckDistance = 0.6f;

        [Header("接触攻撃")]
        [Tooltip("プレイヤーに触れたときに与えるダメージ。")]
        [SerializeField] private int _contactDamage = 1;

        [Tooltip("プレイヤーに触れたときに押し返す速さ。")]
        [SerializeField] private float _contactKnockback = 6.0f;

        [Header("圧殺されたときの演出")]
        [Tooltip("押し潰されたときに吹き飛ぶスピード。")]
        [SerializeField] private float _crushFlySpeed = 14.0f;

        [Tooltip("押し潰されて吹き飛ぶときの回転スピード（度/秒）。")]
        [SerializeField] private float _crushSpinSpeed = 720.0f;

        [Tooltip("押し潰されて吹き飛んでから消えるまでの秒数。")]
        [SerializeField] private float _crushDestroyDelay = 0.6f;

        /// <summary>最大HP。</summary>
        public int MaxHp => _maxHp;

        /// <summary>左右の移動スピード。</summary>
        public float MoveSpeed => _moveSpeed;

        /// <summary>敵にかかる重力の倍率。1 で普通。</summary>
        public float GravityMultiplier => _gravityMultiplier;

        /// <summary>スタート地点から左右に何メートルまで歩くか。0 以下なら距離の制限なし。</summary>
        public float PatrolDistance => _patrolDistance;

        /// <summary>前方の壁を探す距離（体の端からの距離）。</summary>
        public float WallCheckDistance => _wallCheckDistance;

        /// <summary>プレイヤーに触れたときに与えるダメージ。</summary>
        public int ContactDamage => _contactDamage;

        /// <summary>プレイヤーに触れたときに押し返す速さ。</summary>
        public float ContactKnockback => _contactKnockback;

        /// <summary>押し潰されたときに吹き飛ぶスピード。</summary>
        public float CrushFlySpeed => _crushFlySpeed;

        /// <summary>押し潰されて吹き飛ぶときの回転スピード（度/秒）。</summary>
        public float CrushSpinSpeed => _crushSpinSpeed;

        /// <summary>押し潰されて吹き飛んでから消えるまでの秒数。</summary>
        public float CrushDestroyDelay => _crushDestroyDelay;
    }
}
