using UnityEngine;

namespace GravityGame.Data
{
    /// <summary>
    /// 重力まわりの調整値。Project ウィンドウの右クリック → Create → GravityGame から作れる。
    /// </summary>
    [CreateAssetMenu(fileName = "GravityConfig", menuName = "GravityGame/Gravity Config")]
    public class GravityConfig : ScriptableObject
    {
        [Header("重力")]
        [Tooltip("重力の強さ。小さいほどふわふわ（宇宙船の低重力）。")]
        [SerializeField] private float _gravityStrength = 12f;

        [Tooltip("落下（上昇）スピードの上限。")]
        [SerializeField] private float _maxFallSpeed = 14f;

        [Header("重力反転")]
        [Tooltip("重力反転してから次に反転できるまでの秒数。")]
        [SerializeField] private float _flipCooldown = 0.5f;

        [Tooltip("反転した瞬間に、床・天井からスッと離れるための初速。")]
        [SerializeField] private float _flipImpulse = 2.0f;

        /// <summary>重力の強さ。</summary>
        public float GravityStrength => _gravityStrength;

        /// <summary>落下（上昇）スピードの上限。</summary>
        public float MaxFallSpeed => _maxFallSpeed;

        /// <summary>重力反転してから次に反転できるまでの秒数。</summary>
        public float FlipCooldown => _flipCooldown;

        /// <summary>反転した瞬間に、床・天井からスッと離れるための初速。</summary>
        public float FlipImpulse => _flipImpulse;
    }
}
