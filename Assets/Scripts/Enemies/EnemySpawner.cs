using System;
using System.Collections.Generic;
using GravityGame.Core;
using UnityEngine;

namespace GravityGame.Enemies
{
    /// <summary>
    /// 雑魚敵を一定間隔で生み出すスポナー。同時に出ている数が上限を超えないようにする。
    /// </summary>
    public class EnemySpawner : MonoBehaviour
    {
        [Header("生成する敵")]
        [Tooltip("生み出す敵のプレハブ。")]
        [SerializeField] private EnemyController _enemyPrefab;

        [Tooltip("敵を出す位置（順番に使う）。空ならこのスポナーの位置に出す。")]
        [SerializeField] private Transform[] _spawnPoints;

        [Header("生成のペース")]
        [Tooltip("敵を出す間隔（秒）。")]
        [SerializeField] private float _spawnInterval = 4.0f;

        [Tooltip("同時に出ていられる敵の最大数。")]
        [SerializeField] private int _maxAliveCount = 3;

        [Header("開始設定")]
        [Tooltip("ON なら、プレイ中（Chase / Boss）になったら自動で生成を始め、それ以外では止める。")]
        [SerializeField] private bool _shouldAutoSpawnOnPlay = true;

        [Tooltip("ON なら、Start のときにすぐ1体出す。")]
        [SerializeField] private bool _shouldSpawnOnStart = false;

        /// <summary>敵を1体生み出したときに呼ばれる。引数は生み出した敵。</summary>
        public event Action<EnemyController> OnEnemySpawned;

        /// <summary>今生きている（このスポナーが出した）敵の数。</summary>
        public int AliveCount
        {
            get
            {
                RemoveDestroyedEnemies();
                return _aliveEnemies.Count;
            }
        }

        /// <summary>同時に出ていられる敵の最大数。</summary>
        public int MaxAliveCount => _maxAliveCount;

        /// <summary>定期的な生成をしている最中なら true。</summary>
        public bool IsSpawning { get; private set; }

        private readonly List<EnemyController> _aliveEnemies = new List<EnemyController>();
        private float _spawnTimer;
        private int _nextSpawnPointIndex;
        private bool _isSubscribed;
        private bool _hasWarnedNoPrefab;

        private void OnEnable()
        {
            TrySubscribe();
        }

        private void Start()
        {
            // OnEnable の時点で InGameManager がまだ準備できていなかった場合に備えて、もう一度試す
            TrySubscribe();

            if (_shouldAutoSpawnOnPlay && IsPlaying())
            {
                StartSpawning();
            }

            if (_shouldSpawnOnStart)
            {
                SpawnOne();
            }
        }

        private void OnDisable()
        {
            if (_isSubscribed && InGameManager.Instance != null)
            {
                InGameManager.Instance.OnStateChanged -= HandleStateChanged;
            }
            _isSubscribed = false;
        }

        private void OnDestroy()
        {
            // 生み出した敵のイベント購読を解除する
            foreach (EnemyController enemy in _aliveEnemies)
            {
                if (enemy != null)
                {
                    enemy.OnDefeated -= HandleEnemyDefeated;
                }
            }
            _aliveEnemies.Clear();
        }

        private void Update()
        {
            if (!IsSpawning || !IsPlaying())
            {
                return;
            }

            _spawnTimer += Time.deltaTime;
            if (_spawnTimer >= _spawnInterval)
            {
                _spawnTimer = 0f;
                SpawnOne();
            }
        }

        // =====================================================================
        // 公開メソッド
        // =====================================================================

        /// <summary>
        /// 敵を1体生み出す。上限に達しているときやプレハブ未設定のときは何もしない。
        /// </summary>
        /// <returns>生み出した敵。生み出せなかったら null。</returns>
        public EnemyController SpawnOne()
        {
            if (_enemyPrefab == null)
            {
                if (!_hasWarnedNoPrefab)
                {
                    Debug.LogWarning($"{name}: Enemy Prefab が設定されていないため、敵を出せません。");
                    _hasWarnedNoPrefab = true;
                }
                return null;
            }

            if (AliveCount >= _maxAliveCount)
            {
                return null;
            }

            EnemyController enemy = Instantiate(_enemyPrefab, GetNextSpawnPosition(), Quaternion.identity);
            _aliveEnemies.Add(enemy);
            enemy.OnDefeated += HandleEnemyDefeated;

            OnEnemySpawned?.Invoke(enemy);
            return enemy;
        }

        /// <summary>定期的な生成を始める。</summary>
        public void StartSpawning()
        {
            IsSpawning = true;
            _spawnTimer = 0f;
        }

        /// <summary>定期的な生成を止める（もう出ている敵は消さない）。</summary>
        public void StopSpawning()
        {
            IsSpawning = false;
        }

        // =====================================================================
        // 内部処理
        // =====================================================================

        /// <summary>次に敵を出す位置。_spawnPoints を順番に使う。</summary>
        private Vector3 GetNextSpawnPosition()
        {
            if (_spawnPoints == null || _spawnPoints.Length == 0)
            {
                return transform.position;
            }

            // null の要素は飛ばして、使える位置を探す
            for (int i = 0; i < _spawnPoints.Length; i++)
            {
                Transform point = _spawnPoints[_nextSpawnPointIndex];
                _nextSpawnPointIndex = (_nextSpawnPointIndex + 1) % _spawnPoints.Length;
                if (point != null)
                {
                    return point.position;
                }
            }

            return transform.position;
        }

        /// <summary>生み出した敵が倒れたら、リストから外す。</summary>
        private void HandleEnemyDefeated(EnemyController enemy, bool wasCrushed)
        {
            enemy.OnDefeated -= HandleEnemyDefeated;
            _aliveEnemies.Remove(enemy);
        }

        /// <summary>イベントを通らずに消えた敵（落下で消えた等）をリストから取り除く。</summary>
        private void RemoveDestroyedEnemies()
        {
            for (int i = _aliveEnemies.Count - 1; i >= 0; i--)
            {
                if (_aliveEnemies[i] == null)
                {
                    _aliveEnemies.RemoveAt(i);
                }
            }
        }

        /// <summary>今がプレイ中なら true。InGameManager が無いとき（単体テスト）もプレイ中とみなす。</summary>
        private bool IsPlaying()
        {
            if (InGameManager.Instance == null)
            {
                return true;
            }
            return InGameManager.Instance.IsPlaying();
        }

        /// <summary>ステートが変わったら、生成の開始・停止を切り替える。</summary>
        private void HandleStateChanged(GameState previousState, GameState nextState)
        {
            if (!_shouldAutoSpawnOnPlay)
            {
                return;
            }

            if (InGameManager.Instance != null && InGameManager.Instance.IsPlaying())
            {
                if (!IsSpawning)
                {
                    StartSpawning();
                }
            }
            else
            {
                StopSpawning();
            }
        }

        /// <summary>InGameManager のイベントを購読する（二重に購読しないようにフラグで管理）。</summary>
        private void TrySubscribe()
        {
            if (_isSubscribed || InGameManager.Instance == null)
            {
                return;
            }

            InGameManager.Instance.OnStateChanged += HandleStateChanged;
            _isSubscribed = true;
        }
    }
}
