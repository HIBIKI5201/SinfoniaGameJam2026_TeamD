using System;
using System.Collections.Generic;
using GravityGame.Core;
using GravityGame.Enemies;
using GravityGame.Player;
using UnityEngine;

namespace GravityGame.Gimmicks
{
    /// <summary>
    /// 吸引型機雷。吸引範囲に入ったプレイヤーと雑魚敵を、中心へ吸い寄せる。
    /// 中心まで吸い込まれた雑魚敵は一撃で壊れる。プレイヤーはダメージを受けて、少しの間動けなくなる。
    /// 同じプレイヤーが続けてダメージを受けないように、プレイヤーごとに待ち時間を設ける。
    /// 吸引範囲は円形のリング（LineRenderer）で常に表示し、吸い寄せている間は色と太さを強調する。
    /// </summary>
    public class GravityAttractionMine : MonoBehaviour
    {
        // 自動で作るリングのマテリアルに使うシェーダー
        private const string DefaultLineShaderName = "Sprites/Default";

        // 1周の角度（ラジアン）
        private const float FullCircleRadians = Mathf.PI * 2f;

        // 中心とほぼ同じ位置にいるときは、吸い寄せる向きが決まらないので吸い寄せない
        private const float MinPullDistance = 0.01f;

        // 円に見えるための、リングの線の最低本数
        private const int MinRingSegmentCount = 3;

        [Header("吸引")]
        [Tooltip("吸い寄せる範囲の半径。")]
        [SerializeField] private float _attractRadius = 4.0f;

        [Tooltip("吸い寄せる速さ。プレイヤーの移動スピードより小さければ、歩いて逃げられる。")]
        [SerializeField] private float _attractForce = 4.0f;

        [Tooltip("中心の半径。ここまで吸い込まれると、敵は壊れ、プレイヤーはダメージを受ける。")]
        [SerializeField] private float _coreRadius = 0.5f;

        [Tooltip("吸い寄せる相手を探すレイヤー（プレイヤー・敵のレイヤーを入れる）。")]
        [SerializeField] private LayerMask _targetLayers = ~0;

        [Header("プレイヤーへの効果")]
        [Tooltip("中心まで吸い込まれたプレイヤーに与えるダメージ。")]
        [SerializeField] private int _playerDamage = 1;

        [Tooltip("中心まで吸い込まれたプレイヤーが動けなくなる秒数。")]
        [SerializeField] private float _playerStunDuration = 0.7f;

        [Tooltip("一度ダメージを与えたプレイヤーに、次にダメージを与えられるまでの秒数。この間は吸い寄せもしない（逃げる時間）。")]
        [SerializeField] private float _retriggerCooldown = 1.5f;

        [Header("見た目（吸引範囲のリング）")]
        [Tooltip("吸引範囲のリングに使う LineRenderer。未設定ならプレイ開始時に子オブジェクトとして自動で作る。")]
        [SerializeField] private LineRenderer _rangeRing;

        [Tooltip("自動で作るリングのマテリアル。未設定なら Sprites/Default で作る。")]
        [SerializeField] private Material _ringMaterial;

        [Tooltip("リングを何本の線で描くか。多いほど丸く見える。")]
        [SerializeField] private int _ringSegmentCount = 48;

        [Tooltip("自動で作るリングの描画順（大きいほど手前）。")]
        [SerializeField] private int _ringSortingOrder = 4;

        [Tooltip("何も吸い寄せていないときのリングの色。")]
        [SerializeField] private Color _idleRingColor = new Color(0.6f, 0.3f, 1f, 0.35f);

        [Tooltip("吸い寄せているときのリングの色。")]
        [SerializeField] private Color _activeRingColor = new Color(1f, 0.3f, 0.9f, 0.9f);

        [Tooltip("何も吸い寄せていないときのリングの太さ。")]
        [SerializeField] private float _idleRingWidth = 0.05f;

        [Tooltip("吸い寄せているときのリングの太さ。")]
        [SerializeField] private float _activeRingWidth = 0.12f;

        // ---- イベント ----

        /// <summary>中心まで吸い込んだ相手にダメージを与えたときに呼ばれる。引数は相手。</summary>
        public event Action<GameObject> OnCoreHit;

        // ---- 公開プロパティ ----

        /// <summary>今、何かを吸い寄せているなら true。</summary>
        public bool IsAttracting { get; private set; }

        // ---- 内部で使う変数 ----
        private Material _runtimeRingMaterial; // 自分で作ったリングのマテリアル（OnDestroy で消す）

        // プレイヤーごとの「次にダメージを与えられる時刻」
        private readonly Dictionary<PlayerController, float> _playerRetriggerTimes = new Dictionary<PlayerController, float>();

        // 範囲内で見つかったコライダー（毎フレーム new しないように使い回す）
        private readonly List<Collider2D> _overlapHits = new List<Collider2D>();

        // 1つの相手に複数のコライダーがあっても、1フレームに1回だけ処理するための記録
        private readonly HashSet<GameObject> _handledThisFrame = new HashSet<GameObject>();

        private void Awake()
        {
            SetUpRangeRing();
        }

        private void OnDestroy()
        {
            if (_runtimeRingMaterial != null)
            {
                Destroy(_runtimeRingMaterial);
            }
        }

        private void Update()
        {
            UpdateRangeRing();
        }

        private void FixedUpdate()
        {
            IsAttracting = false;
            if (!IsPlaying())
            {
                return;
            }

            ContactFilter2D filter = new ContactFilter2D();
            filter.SetLayerMask(_targetLayers);
            filter.useTriggers = false;

            int count = Physics2D.OverlapCircle(transform.position, _attractRadius, filter, _overlapHits);
            _handledThisFrame.Clear();

            for (int i = 0; i < count; i++)
            {
                Collider2D hit = _overlapHits[i];

                PlayerController player = hit.GetComponentInParent<PlayerController>();
                if (player != null)
                {
                    if (_handledThisFrame.Add(player.gameObject))
                    {
                        HandlePlayer(player);
                    }
                    continue;
                }

                EnemyController enemy = hit.GetComponentInParent<EnemyController>();
                if (enemy != null)
                {
                    if (_handledThisFrame.Add(enemy.gameObject))
                    {
                        HandleWalkingEnemy(enemy);
                    }
                    continue;
                }

                FlyingShooterEnemy flyingEnemy = hit.GetComponentInParent<FlyingShooterEnemy>();
                if (flyingEnemy != null && _handledThisFrame.Add(flyingEnemy.gameObject))
                {
                    HandleFlyingEnemy(flyingEnemy);
                }
            }
        }

        // =====================================================================
        // 相手ごとの処理
        // =====================================================================

        /// <summary>プレイヤーを吸い寄せ、中心に着いたらダメージと拘束を与える。</summary>
        private void HandlePlayer(PlayerController player)
        {
            if (!player.IsAlive)
            {
                return;
            }

            // 待ち時間中は吸い寄せない（逃げられるようにする）
            if (_playerRetriggerTimes.TryGetValue(player, out float nextTime) && Time.time < nextTime)
            {
                return;
            }

            if (IsInCore(player.transform.position))
            {
                player.TakeDamage(_playerDamage);
                player.ApplyStun(_playerStunDuration);
                _playerRetriggerTimes[player] = Time.time + _retriggerCooldown;
                OnCoreHit?.Invoke(player.gameObject);
                return;
            }

            player.AddExternalPullVelocity(GetPullVelocity(player.transform.position));
            IsAttracting = true;
        }

        /// <summary>歩く雑魚敵を吸い寄せ、中心に着いたら一撃で倒す（押し潰しと同じ吹き飛び演出）。</summary>
        private void HandleWalkingEnemy(EnemyController enemy)
        {
            if (!enemy.IsAlive)
            {
                return;
            }

            if (IsInCore(enemy.transform.position))
            {
                // 残りの HP ぶんのダメージ（IDamageable.TakeDamage）で、確実に一撃で倒す
                enemy.TakeDamage(enemy.CurrentHp, Vector2.zero, true);
                OnCoreHit?.Invoke(enemy.gameObject);
                return;
            }

            enemy.AddExternalPullVelocity(GetPullVelocity(enemy.transform.position));
            IsAttracting = true;
        }

        /// <summary>飛ぶ雑魚敵を吸い寄せ、中心に着いたら一撃で倒す。</summary>
        private void HandleFlyingEnemy(FlyingShooterEnemy enemy)
        {
            if (!enemy.IsAlive)
            {
                return;
            }

            if (IsInCore(enemy.transform.position))
            {
                // 残りの HP ぶんのダメージ（IDamageable.TakeDamage）で、確実に一撃で倒す
                enemy.TakeDamage(enemy.CurrentHp);
                OnCoreHit?.Invoke(enemy.gameObject);
                return;
            }

            enemy.AddExternalPullVelocity(GetPullVelocity(enemy.transform.position));
            IsAttracting = true;
        }

        /// <summary>その位置が中心の範囲に入っているなら true。</summary>
        private bool IsInCore(Vector2 position)
        {
            return Vector2.Distance(position, transform.position) <= _coreRadius;
        }

        /// <summary>その位置から中心へ向かう、吸い寄せの速度を返す。</summary>
        private Vector2 GetPullVelocity(Vector2 position)
        {
            Vector2 toCenter = (Vector2)transform.position - position;
            if (toCenter.magnitude < MinPullDistance)
            {
                return Vector2.zero;
            }
            return toCenter.normalized * _attractForce;
        }

        // =====================================================================
        // 見た目
        // =====================================================================

        /// <summary>
        /// 吸引範囲のリングの準備。未設定なら子オブジェクトに LineRenderer を自動で作る。
        /// </summary>
        private void SetUpRangeRing()
        {
            if (_rangeRing == null)
            {
                GameObject ringObject = new GameObject("AttractRangeRing");
                ringObject.transform.SetParent(transform, false);
                _rangeRing = ringObject.AddComponent<LineRenderer>();
                _rangeRing.sortingOrder = _ringSortingOrder;
                _rangeRing.sharedMaterial = GetOrCreateRingMaterial();
            }

            _ringSegmentCount = Mathf.Max(MinRingSegmentCount, _ringSegmentCount);
            _rangeRing.useWorldSpace = true;
            _rangeRing.loop = true;
            _rangeRing.positionCount = _ringSegmentCount;
        }

        /// <summary>リングを今の位置に描き直し、吸い寄せているかで色と太さを変える。</summary>
        private void UpdateRangeRing()
        {
            if (_rangeRing == null)
            {
                return;
            }

            Vector3 center = transform.position;
            for (int i = 0; i < _ringSegmentCount; i++)
            {
                float angle = FullCircleRadians * i / _ringSegmentCount;
                Vector3 offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * _attractRadius;
                _rangeRing.SetPosition(i, center + offset);
            }

            Color color = IsAttracting ? _activeRingColor : _idleRingColor;
            float width = IsAttracting ? _activeRingWidth : _idleRingWidth;
            _rangeRing.startColor = color;
            _rangeRing.endColor = color;
            _rangeRing.startWidth = width;
            _rangeRing.endWidth = width;
        }

        /// <summary>リングのマテリアルを返す。未設定なら Sprites/Default で作る（作れなければ null）。</summary>
        private Material GetOrCreateRingMaterial()
        {
            if (_ringMaterial != null)
            {
                return _ringMaterial;
            }

            Shader shader = Shader.Find(DefaultLineShaderName);
            if (shader == null)
            {
                Debug.LogWarning($"{name}: シェーダー {DefaultLineShaderName} が見つからないため、リングのマテリアルを作れません。");
                return null;
            }
            _runtimeRingMaterial = new Material(shader);
            return _runtimeRingMaterial;
        }

        // =====================================================================
        // その他
        // =====================================================================

        /// <summary>今動いてよいなら true。InGameManager がシーンに無いとき（単体テスト）は動く。</summary>
        private static bool IsPlaying()
        {
            return InGameManager.Instance == null || InGameManager.Instance.IsPlaying();
        }

        private void OnDrawGizmosSelected()
        {
            // シーンビューで吸引範囲（外側）と中心（内側）を確認できるようにする
            Gizmos.color = _activeRingColor;
            Gizmos.DrawWireSphere(transform.position, _attractRadius);
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, _coreRadius);
        }
    }
}
