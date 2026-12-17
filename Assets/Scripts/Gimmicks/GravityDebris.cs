using UnityEngine;

namespace GravityGame.Gimmicks
{
    /// <summary>
    /// 重力反転で落ちる（上がる）瓦礫。
    /// ボスがたくさん生み出すので、一定時間で自動的に消えるようにできる。
    /// </summary>
    public class GravityDebris : GravityObjectBase
    {
        [Header("寿命")]
        [Tooltip("ON なら、GimmickConfig の DebrisLifeTime 秒後に自動で消える。")]
        [SerializeField] private bool _shouldUseLifeTime = true;

        private void Start()
        {
            if (_shouldUseLifeTime)
            {
                Destroy(gameObject, Config.DebrisLifeTime);
            }
        }
    }
}
