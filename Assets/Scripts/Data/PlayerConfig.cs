using UnityEngine;

namespace GravityGame.Data
{
    /// <summary>
    /// プレイヤーの調整値（移動・体力・射撃）。
    /// </summary>
    [CreateAssetMenu(fileName = "PlayerConfig", menuName = "GravityGame/Player Config")]
    public class PlayerConfig : ScriptableObject
    {
        [Header("移動")]
        [Tooltip("左右の移動スピード。")]
        [SerializeField] private float _moveSpeed = 7.0f;

        [Tooltip("空中での操作の効きやすさ（0〜1）。1 で地上と同じ。")]
        [Range(0f, 1f)]
        [SerializeField] private float _airControlRate = 0.85f;

        [Tooltip("ジャンプの初速。")]
        [SerializeField] private float _jumpForce = 9.5f;

        [Tooltip("足元から何メートル下まで地面を探すか。")]
        [SerializeField] private float _groundCheckDistance = 0.15f;

        [Header("体力")]
        [Tooltip("単体テスト時（InGameManager が無いとき）に使う最大HP。通常は InGameManager のチーム共有HPを使う。")]
        [SerializeField] private int _maxHp = 5;

        [Tooltip("ダメージを受けた後の無敵時間（秒）。")]
        [SerializeField] private float _invincibleDuration = 1.0f;

        [Header("通常射撃")]
        [Tooltip("通常弾を撃てる間隔（秒）。")]
        [SerializeField] private float _normalFireInterval = 0.25f;

        [Tooltip("通常弾のスピード。")]
        [SerializeField] private float _normalBulletSpeed = 16.0f;

        [Tooltip("通常弾のダメージ。")]
        [SerializeField] private int _normalDamage = 1;

        [Header("溜め射撃")]
        [Tooltip("溜め弾になるまでボタンを押し続ける秒数。")]
        [SerializeField] private float _chargeRequiredTime = 0.8f;

        [Tooltip("溜め弾のスピード。")]
        [SerializeField] private float _chargeBulletSpeed = 20.0f;

        [Tooltip("溜め弾のダメージ。")]
        [SerializeField] private int _chargeDamage = 4;

        [Tooltip("溜め弾の大きさの倍率。")]
        [SerializeField] private float _chargeBulletScale = 1.8f;

        /// <summary>左右の移動スピード。</summary>
        public float MoveSpeed => _moveSpeed;

        /// <summary>空中での操作の効きやすさ（0〜1）。</summary>
        public float AirControlRate => _airControlRate;

        /// <summary>ジャンプの初速。</summary>
        public float JumpForce => _jumpForce;

        /// <summary>足元から何メートル下まで地面を探すか。</summary>
        public float GroundCheckDistance => _groundCheckDistance;

        /// <summary>最大HP。</summary>
        public int MaxHp => _maxHp;

        /// <summary>ダメージを受けた後の無敵時間（秒）。</summary>
        public float InvincibleDuration => _invincibleDuration;

        /// <summary>通常弾を撃てる間隔（秒）。</summary>
        public float NormalFireInterval => _normalFireInterval;

        /// <summary>通常弾のスピード。</summary>
        public float NormalBulletSpeed => _normalBulletSpeed;

        /// <summary>通常弾のダメージ。</summary>
        public int NormalDamage => _normalDamage;

        /// <summary>溜め弾になるまでボタンを押し続ける秒数。</summary>
        public float ChargeRequiredTime => _chargeRequiredTime;

        /// <summary>溜め弾のスピード。</summary>
        public float ChargeBulletSpeed => _chargeBulletSpeed;

        /// <summary>溜め弾のダメージ。</summary>
        public int ChargeDamage => _chargeDamage;

        /// <summary>溜め弾の大きさの倍率。</summary>
        public float ChargeBulletScale => _chargeBulletScale;
    }
}
