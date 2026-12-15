using GravityGame.Player;
using UnityEngine;

namespace GravityGame.Mock
{
    /// <summary>
    /// テストプレイ用の 2D カメラ。プレイヤーたちの X 座標の平均を、横方向だけなめらかに追いかける。
    /// Y と Z は固定（ステージ全体の高さが画面に収まる前提）。
    /// </summary>
    public class MockCameraFollow : MonoBehaviour
    {
        [Header("追いかける相手")]
        [Tooltip("追いかける対象（ふつうは 1P と 2P）。")]
        [SerializeField] private Transform[] _targets;

        [Header("動き")]
        [Tooltip("目標に追いつくまでのおおよその秒数。小さいほどキビキビ動く。")]
        [SerializeField] private float _smoothTime = 0.2f;

        [Header("範囲")]
        [Tooltip("カメラの X 座標の最小値（ステージの左端より外を映さないため）。")]
        [SerializeField] private float _minX = -8f;

        [Tooltip("カメラの X 座標の最大値。")]
        [SerializeField] private float _maxX = 24f;

        [Tooltip("カメラの Y 座標（固定）。")]
        [SerializeField] private float _fixedY = 0f;

        [Tooltip("カメラの Z 座標（固定）。2D ではマイナスにしておく。")]
        [SerializeField] private float _fixedZ = -10f;

        private float _velocityX; // SmoothDamp が使う「今の速さ」

        private void LateUpdate()
        {
            // まずは生きているプレイヤーだけで平均を取る
            bool hasFound = TryGetAverageX(true, out float averageX);

            // 全員倒れていたら、倒れたプレイヤーも含めて平均を取る
            if (!hasFound)
            {
                hasFound = TryGetAverageX(false, out averageX);
            }

            // 追いかける相手が1人もいなければ動かない
            if (!hasFound)
            {
                return;
            }

            float targetX = Mathf.Clamp(averageX, _minX, _maxX);
            float newX = Mathf.SmoothDamp(transform.position.x, targetX, ref _velocityX, _smoothTime);
            transform.position = new Vector3(newX, _fixedY, _fixedZ);
        }

        /// <summary>
        /// 追いかける相手の X 座標の平均を求める。
        /// </summary>
        /// <param name="aliveOnly">true なら、倒れたプレイヤーを数えない。</param>
        /// <param name="averageX">求めた平均。</param>
        /// <returns>1人以上数えられたら true。</returns>
        private bool TryGetAverageX(bool isAliveOnly, out float averageX)
        {
            averageX = 0f;
            if (_targets == null)
            {
                return false;
            }

            float sumX = 0f;
            int count = 0;
            foreach (Transform target in _targets)
            {
                if (target == null)
                {
                    continue;
                }

                if (isAliveOnly)
                {
                    PlayerController player = target.GetComponent<PlayerController>();
                    if (player != null && !player.IsAlive)
                    {
                        continue;
                    }
                }

                sumX += target.position.x;
                count++;
            }

            if (count == 0)
            {
                return false;
            }

            averageX = sumX / count;
            return true;
        }
    }
}
