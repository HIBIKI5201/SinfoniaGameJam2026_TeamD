using GravityGame.Core;
using GravityGame.Gravity;
using UnityEngine;

namespace GravityGame.Player
{
    /// <summary>
    /// 1P と 2P を光のエネルギー紐（LineRenderer）でつなぎ、一定距離以上離れたらゴムのように引き戻す。
    /// コライダーや Raycast は一切使わないので、壁・床・天井・箱を完全に貫通する。
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class PlayerTether : MonoBehaviour
    {
        // 紐の分割数の最小値（2 未満だとたるみの曲線が作れない）
        private const int MinSegmentCount = 2;

        // 0 で割らないための、とても小さい距離
        private const float MinDistance = 0.01f;

        // いちばん伸びたときの太さの割合（元の太さに対して）
        private const float MinWidthRatio = 0.6f;

        // 紐の端を丸くするための頂点数
        private const int DefaultCapVertices = 4;

        // マテリアル未設定のときに使うシェーダー
        private const string DefaultLineShaderName = "Sprites/Default";

        // 紐の色の初期値（RGBA、0〜1）。ゆるんでいるときは水色、張っているときはオレンジ
        private static readonly Color DefaultRelaxedColor = new Color(0.35f, 0.9f, 1.0f, 0.9f);
        private static readonly Color DefaultStretchedColor = new Color(1.0f, 0.45f, 0.25f, 1.0f);

        [Header("つなぐプレイヤー（未設定なら自動で探す）")]
        [Tooltip("1P のプレイヤー。")]
        [SerializeField] private PlayerController _player1;

        [Tooltip("2P のプレイヤー。")]
        [SerializeField] private PlayerController _player2;

        [Header("引っ張りの設定（壁や箱は貫通）")]
        [Tooltip("この距離より離れると引き戻し始める。")]
        [SerializeField] private float _maxDistance = 8.0f;

        [Tooltip("この距離以上離れると、いちばん強い速さで引き戻す。")]
        [SerializeField] private float _hardMaxDistance = 12.0f;

        [Tooltip("はみ出した距離 1 あたりの引き戻しの速さ。")]
        [SerializeField] private float _pullStrength = 6.0f;

        [Tooltip("引き戻しの速さの上限。")]
        [SerializeField] private float _maxPullSpeed = 10.0f;

        [Header("紐の見た目")]
        [Tooltip("紐を何個に区切って曲線にするか。多いほどなめらか。")]
        [SerializeField] private int _segmentCount = 16;

        [Tooltip("2人が近いときの、紐のたるみの最大量。")]
        [SerializeField] private float _maxSag = 0.6f;

        [Tooltip("紐の太さ。")]
        [SerializeField] private float _lineWidth = 0.12f;

        [Tooltip("ゆるんでいるときの色。")]
        [SerializeField] private Color _relaxedColor = DefaultRelaxedColor;

        [Tooltip("ピンと張っているときの色。")]
        [SerializeField] private Color _stretchedColor = DefaultStretchedColor;

        [Tooltip("描画の順番。大きいほど手前に描かれる。")]
        [SerializeField] private int _sortingOrder = 5;

        /// <summary>今の 1P と 2P の距離。</summary>
        public float CurrentDistance { get; private set; }

        /// <summary>この距離より離れると引き戻し始める。</summary>
        public float MaxDistance => _maxDistance;

        /// <summary>今引き戻しているなら true。</summary>
        public bool IsPulling { get; private set; }

        private LineRenderer _lineRenderer;
        private Material _runtimeMaterial; // マテリアル未設定のときに自分で作ったもの（OnDestroy で消す）

        private void Awake()
        {
            _lineRenderer = GetComponent<LineRenderer>();
            _lineRenderer.useWorldSpace = true;
            _lineRenderer.numCapVertices = DefaultCapVertices;
            _lineRenderer.sortingOrder = _sortingOrder;

            // マテリアルが無いとピンク色になるので、未設定のときだけ作る
            if (_lineRenderer.sharedMaterial == null)
            {
                Shader shader = Shader.Find(DefaultLineShaderName);
                if (shader == null)
                {
                    Debug.LogWarning($"{name}: シェーダー {DefaultLineShaderName} が見つからないため、紐のマテリアルを作れません。");
                    return;
                }
                _runtimeMaterial = new Material(shader);
                _lineRenderer.sharedMaterial = _runtimeMaterial;
            }
        }

        private void Start()
        {
            if (_player1 == null || _player2 == null)
            {
                PlayerController[] found = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
                foreach (PlayerController player in found)
                {
                    if (_player1 == null && player.PlayerId == PlayerId.Player1)
                    {
                        _player1 = player;
                    }
                    else if (_player2 == null && player.PlayerId == PlayerId.Player2)
                    {
                        _player2 = player;
                    }
                }
            }
        }

        private void OnDisable()
        {
            ClearPull();
        }

        private void OnDestroy()
        {
            if (_runtimeMaterial != null)
            {
                Destroy(_runtimeMaterial);
            }
        }

        private void FixedUpdate()
        {
            bool isPlaying = InGameManager.Instance == null || InGameManager.Instance.IsPlaying();
            if (!AreBothPlayersActive() || !isPlaying)
            {
                ClearPull();
                return;
            }

            Vector2 pos1 = _player1.transform.position;
            Vector2 pos2 = _player2.transform.position;
            Vector2 delta = pos2 - pos1;
            float distance = delta.magnitude;
            CurrentDistance = distance;

            if (distance > _maxDistance && distance > MinDistance)
            {
                // はみ出した分だけ強く引き戻す（ゴムのように）。限界距離を超えたら最大の速さ
                float excess = distance - _maxDistance;
                float pullSpeed = distance >= _hardMaxDistance ? _maxPullSpeed : Mathf.Min(excess * _pullStrength, _maxPullSpeed);

                // 1P は 2P の方へ、2P は 1P の方へ引っ張る
                Vector2 dir1To2 = delta / distance;
                _player1.SetTetherPullVelocity(dir1To2 * pullSpeed);
                _player2.SetTetherPullVelocity(-dir1To2 * pullSpeed);
                IsPulling = true;
            }
            else
            {
                ClearPull();
            }
        }

        private void LateUpdate()
        {
            if (!AreBothPlayersActive())
            {
                _lineRenderer.enabled = false;
                return;
            }
            _lineRenderer.enabled = true;

            Vector2 pos1 = _player1.transform.position;
            Vector2 pos2 = _player2.transform.position;
            float distance = Vector2.Distance(pos1, pos2);

            // 頂点の数は「区切りの数 + 1」
            int segments = Mathf.Max(MinSegmentCount, _segmentCount);
            _lineRenderer.positionCount = segments + 1;

            // 張り具合（0 = 重なっている、1 = 引き戻しが始まる距離）。張るほどたるみが減る
            float safeMaxDistance = Mathf.Max(MinDistance, _maxDistance);
            float tension = Mathf.Clamp01(distance / safeMaxDistance);
            float sag = (1f - tension) * _maxSag;

            // 今の重力の方向にたるませる
            bool isGravityUp = GravityController.Instance != null && GravityController.Instance.CurrentDirection == GravityDirection.Up;
            Vector2 sagDirection = isGravityUp ? Vector2.up : Vector2.down;

            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                Vector2 point = Vector2.Lerp(pos1, pos2, t);

                // 4f * t * (1f - t) は、両端（t = 0, 1）で 0、真ん中（t = 0.5）で 1 になる放物線の式
                point += sagDirection * (sag * 4f * t * (1f - t));
                _lineRenderer.SetPosition(i, point);
            }

            // 色：ゆるい → 張っている で色を変える
            Color color = Color.Lerp(_relaxedColor, _stretchedColor, tension);
            _lineRenderer.startColor = color;
            _lineRenderer.endColor = color;

            // 太さ：引き戻し距離を超えて伸びている間は、伸びるほど細くしてゴムっぽく見せる
            float width = _lineWidth;
            if (distance > _maxDistance)
            {
                float stretchRange = Mathf.Max(MinDistance, _hardMaxDistance - _maxDistance);
                float stretchRatio = Mathf.Clamp01((distance - _maxDistance) / stretchRange);
                width = Mathf.Lerp(_lineWidth, _lineWidth * MinWidthRatio, stretchRatio);
            }
            _lineRenderer.startWidth = width;
            _lineRenderer.endWidth = width;
        }

        /// <summary>2人とも揃っていて、有効で、生きているなら true。</summary>
        private bool AreBothPlayersActive()
        {
            return _player1 != null && _player2 != null
                && _player1.isActiveAndEnabled && _player1.IsAlive
                && _player2.isActiveAndEnabled && _player2.IsAlive;
        }

        /// <summary>2人への引き戻しを止める。</summary>
        private void ClearPull()
        {
            if (_player1 != null)
            {
                _player1.SetTetherPullVelocity(Vector2.zero);
            }
            if (_player2 != null)
            {
                _player2.SetTetherPullVelocity(Vector2.zero);
            }
            IsPulling = false;
        }
    }
}
