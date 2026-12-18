using System;
using GravityGame.Core;
using UnityEngine;

namespace GravityGame.Mock
{
    /// <summary>
    /// テストプレイ用の「的（まと）」の敵。動かずに置いてあるだけ。
    /// 弾でダメージを受けると白く光り、HP が 0 になると消える。
    /// 箱などに押し潰される（isCrush = true）と、HP に関係なく一撃で倒れる。
    /// </summary>
    public class MockTargetEnemy : MonoBehaviour, IDamageable
    {
        [Header("体力")]
        [Tooltip("最大HP。")]
        [SerializeField] private int _maxHp = 3;

        [Header("見た目")]
        [Tooltip("ダメージを受けたときに白く光る秒数。")]
        [SerializeField] private float _flashDuration = 0.12f;

        [Tooltip("光らせる SpriteRenderer。未設定なら自分に付いているものを使う。")]
        [SerializeField] private SpriteRenderer _spriteRenderer;

        /// <summary>倒れたときに呼ばれる。引数は（倒れた敵, 押し潰されたなら true）。</summary>
        public event Action<MockTargetEnemy, bool> OnDefeated;

        /// <summary>今の HP。</summary>
        public int CurrentHp { get; private set; }

        /// <summary>最大 HP。</summary>
        public int MaxHp => _maxHp;

        /// <summary>生きているなら true。</summary>
        public bool IsAlive => CurrentHp > 0;

        private Color _originalColor;   // 光る前の元の色
        private float _flashTimer;      // 白く光っている残り時間

        private void Awake()
        {
            if (_spriteRenderer == null)
            {
                _spriteRenderer = GetComponent<SpriteRenderer>();
            }
            if (_spriteRenderer != null)
            {
                _originalColor = _spriteRenderer.color;
            }

            CurrentHp = _maxHp;
        }

        private void Update()
        {
            // 光っている時間を減らし、0 になったら元の色に戻す
            if (_flashTimer > 0f)
            {
                _flashTimer -= Time.deltaTime;
                if (_flashTimer <= 0f && _spriteRenderer != null)
                {
                    _spriteRenderer.color = _originalColor;
                }
            }
        }

        /// <summary>
        /// ダメージを受ける。押し潰し攻撃なら一撃で倒れる。
        /// </summary>
        public void TakeDamage(int amount, Vector2 knockback = default, bool isCrush = false)
        {
            if (!IsAlive || amount <= 0)
            {
                return;
            }

            if (isCrush)
            {
                CurrentHp = 0;
            }
            else
            {
                CurrentHp = Mathf.Max(0, CurrentHp - amount);
            }

            // 白く光らせる（Update で時間が来たら元の色に戻す）
            if (_spriteRenderer != null)
            {
                _spriteRenderer.color = Color.white;
                _flashTimer = _flashDuration;
            }

            if (CurrentHp <= 0)
            {
                OnDefeated?.Invoke(this, isCrush);
                Destroy(gameObject);
            }
        }
    }
}
