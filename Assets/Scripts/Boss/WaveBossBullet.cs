using UnityEngine;

namespace GravityGame.Boss
{
    /// <summary>
    /// 進む向きに対して横（垂直方向）に、波のように揺れながら飛ぶボスの弾（カスタム弾の見本）。
    /// BossBulletBase の UpdateMovement を override して、動きだけを変えている。
    /// </summary>
    public class WaveBossBullet : BossBulletBase
    {
        // 1 周期ぶんの角度（ラジアン）。周波数（1秒に何回揺れるか）を角度に直すのに使う
        private const float FullCircleRadians = Mathf.PI * 2f;

        [Header("波の動き")]
        [Tooltip("横に揺れる幅（中心から片側の距離）。")]
        [SerializeField] private float _waveAmplitude = 1.0f;

        [Tooltip("1 秒間に何回揺れるか。")]
        [SerializeField] private float _waveFrequency = 2.0f;

        /// <summary>
        /// まっすぐ進む速度に、横向きの揺れの速度を足して飛ぶ。
        /// </summary>
        /// <param name="deltaTime">前のフレームからの経過時間（秒）。</param>
        protected override void UpdateMovement(float deltaTime)
        {
            // 進む向きを 90 度回した向き（横向き）
            Vector2 sideDirection = new Vector2(-MoveDirection.y, MoveDirection.x);

            // 横の位置は「幅 × sin(角速度 × 時間)」。
            // 速度はその変化の速さなので「幅 × 角速度 × cos(角速度 × 時間)」になる。
            float angularSpeed = _waveFrequency * FullCircleRadians;
            float sideSpeed = _waveAmplitude * angularSpeed * Mathf.Cos(angularSpeed * ElapsedTime);

            Vector2 velocity = MoveDirection * Speed + sideDirection * sideSpeed;
            Rigidbody.linearVelocity = velocity;

            // 見た目も実際に飛んでいる向きに合わせる
            RotateToDirection(velocity);
        }
    }
}
