using UnityEngine;

namespace GravityGame.Core
{
    /// <summary>
    /// ダメージを受けられるもの（プレイヤー・敵・崩れる壁など）が実装するインターフェース。
    /// 弾や箱は相手がこれを持っているかだけを見て、ダメージを与える。
    /// </summary>
    public interface IDamageable
    {
        /// <summary>まだ生きている（壊れていない）なら true。</summary>
        bool IsAlive { get; }

        /// <summary>
        /// ダメージを受ける。
        /// </summary>
        /// <param name="amount">ダメージ量。</param>
        /// <param name="knockback">吹き飛ばす速度（不要なら省略）。</param>
        /// <param name="isCrush">重力で落ちてきた箱などに押し潰された攻撃なら true。</param>
        void TakeDamage(int amount, Vector2 knockback = default, bool isCrush = false);
    }
}
