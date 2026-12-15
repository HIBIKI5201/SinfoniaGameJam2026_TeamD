using System;
using GravityGame.Player;
using UnityEngine;

namespace GravityGame.Boss
{
    /// <summary>
    /// ボス部屋の入口に置くトリガー。プレイヤーが入ったら一度だけボス戦を始める。
    /// Collider2D は「Is Trigger」として使う（Awake で自動的にオンにする）。
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class BossArenaTrigger : MonoBehaviour
    {
        [Header("参照")]
        [Tooltip("ボス戦を始めるボス。未設定ならシーン内から自動で探す。")]
        [SerializeField] private BossController _bossController;

        [Header("条件")]
        [Tooltip("ON なら、生きているプレイヤー全員が入ったときに始める。OFF なら誰か1人が入ったら始める。")]
        [SerializeField] private bool _shouldRequireBothPlayers = false;

        /// <summary>プレイヤーがボス部屋に入ってボス戦が始まったときに呼ばれる（一度だけ）。</summary>
        public event Action OnArenaEntered;

        /// <summary>もうボス戦を始めたなら true。</summary>
        public bool HasTriggered { get; private set; }

        private Collider2D _areaCollider;
        private PlayerController[] _players;

        private void Awake()
        {
            _areaCollider = GetComponent<Collider2D>();
            _areaCollider.isTrigger = true;
        }

        private void Start()
        {
            if (_bossController == null)
            {
                _bossController = FindFirstObjectByType<BossController>();
                if (_bossController == null)
                {
                    Debug.LogWarning($"{name}: BossController が見つかりません。ボス戦を始められません。");
                }
            }

            _players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            CheckEnter(other);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            // 「全員そろったら」の設定のとき、先に入った人が中で待っていても判定できるようにする
            CheckEnter(other);
        }

        /// <summary>入ってきたのがプレイヤーなら、条件を満たしているか調べてボス戦を始める。</summary>
        private void CheckEnter(Collider2D other)
        {
            if (HasTriggered)
            {
                return;
            }

            PlayerController player = other.GetComponentInParent<PlayerController>();
            if (player == null || !player.IsAlive)
            {
                return;
            }

            if (_shouldRequireBothPlayers && !AreAllAlivePlayersInside())
            {
                return;
            }

            HasTriggered = true;

            if (_bossController != null)
            {
                _bossController.EnterBattlePhase();
            }
            OnArenaEntered?.Invoke();
        }

        /// <summary>生きているプレイヤー全員がこのエリアの中にいるなら true。</summary>
        private bool AreAllAlivePlayersInside()
        {
            if (_players == null || _players.Length == 0)
            {
                _players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
            }

            foreach (PlayerController player in _players)
            {
                if (player == null || !player.IsAlive)
                {
                    continue; // 倒れているプレイヤーは待たない
                }
                if (!_areaCollider.OverlapPoint(player.transform.position))
                {
                    return false;
                }
            }
            return true;
        }
    }
}
