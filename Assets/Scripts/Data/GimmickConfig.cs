using UnityEngine;

namespace GravityGame.Data
{
    /// <summary>
    /// 重力で動くギミック（箱・瓦礫・崩れる壁）の調整値。
    /// </summary>
    [CreateAssetMenu(fileName = "GimmickConfig", menuName = "GravityGame/Gimmick Config")]
    public class GimmickConfig : ScriptableObject
    {
        [Header("重力")]
        [Tooltip("ギミックにかかる重力の倍率。1 より大きいとプレイヤーより速く落ちる。")]
        [SerializeField] private float _gravityMultiplier = 1.25f;

        [Header("圧殺")]
        [Tooltip("このスピード以上でぶつかったら、相手を押し潰す。")]
        [SerializeField] private float _crushMinSpeed = 4.5f;

        [Tooltip("押し潰したときのダメージ。")]
        [SerializeField] private int _crushDamage = 999;

        [Tooltip("押し潰したときに相手を吹き飛ばす速さ。")]
        [SerializeField] private float _crushKnockback = 8.0f;

        [Header("崩れる壁")]
        [Tooltip("崩れる壁が崩れるまでに耐えられるダメージ。")]
        [SerializeField] private int _breakableWallMaxHp = 3;

        [Header("瓦礫")]
        [Tooltip("瓦礫が自動で消えるまでの秒数。")]
        [SerializeField] private float _debrisLifeTime = 12.0f;

        /// <summary>ギミックにかかる重力の倍率。</summary>
        public float GravityMultiplier => _gravityMultiplier;

        /// <summary>このスピード以上でぶつかったら、相手を押し潰す。</summary>
        public float CrushMinSpeed => _crushMinSpeed;

        /// <summary>押し潰したときのダメージ。</summary>
        public int CrushDamage => _crushDamage;

        /// <summary>押し潰したときに相手を吹き飛ばす速さ。</summary>
        public float CrushKnockback => _crushKnockback;

        /// <summary>崩れる壁が崩れるまでに耐えられるダメージ。</summary>
        public int BreakableWallMaxHp => _breakableWallMaxHp;

        /// <summary>瓦礫が自動で消えるまでの秒数。</summary>
        public float DebrisLifeTime => _debrisLifeTime;
    }
}
