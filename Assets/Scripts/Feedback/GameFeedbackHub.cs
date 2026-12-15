using System;
using System.Collections.Generic;
using GravityGame.Boss;
using GravityGame.Core;
using GravityGame.Enemies;
using GravityGame.Gimmicks;
using GravityGame.Gravity;
using GravityGame.Player;
using Unity.Cinemachine;
using UnityEngine;

namespace GravityGame.Feedback
{
    /// <summary>
    /// ゲーム中の出来事（重力反転・射撃・被弾・圧殺・撃破など）に合わせて、
    /// 効果音（SE）・エフェクト（VFX）・画面揺れ・ヒットストップを鳴らす。
    /// Inspector に素材を差し込むだけで演出が付く。未設定の素材は鳴らさない（エラーにならない）。
    /// </summary>
    public class GameFeedbackHub : MonoBehaviour
    {
        [Header("再生に使うもの")]
        [Tooltip("SE を鳴らす AudioSource。未設定ならこのオブジェクトから探し、無ければ自動で追加する。")]
        [SerializeField] private AudioSource seAudioSource;

        [Tooltip("画面揺れを起こす CinemachineImpulseSource（CinemachineCamera 側に CinemachineImpulseListener が必要）。未設定なら揺らさない。")]
        [SerializeField] private CinemachineImpulseSource impulseSource;

        [Tooltip("SE 全体の音量。")]
        [Range(0f, 1f)]
        [SerializeField] private float seVolume = 1f;

        [Header("SE（どれも任意）")]
        [Tooltip("重力反転したとき。")]
        [SerializeField] private AudioClip gravityFlipSe;

        [Tooltip("通常弾を撃ったとき。")]
        [SerializeField] private AudioClip normalShotSe;

        [Tooltip("溜め弾を撃ったとき。")]
        [SerializeField] private AudioClip chargeShotSe;

        [Tooltip("プレイヤーがダメージを受けたとき。")]
        [SerializeField] private AudioClip playerDamageSe;

        [Tooltip("敵を弾で倒したとき。")]
        [SerializeField] private AudioClip enemyDefeatSe;

        [Tooltip("箱などで押し潰したとき。")]
        [SerializeField] private AudioClip crushSe;

        [Tooltip("1回の落下で2体以上まとめて押し潰したとき。")]
        [SerializeField] private AudioClip multiCrushSe;

        [Tooltip("崩れる壁が崩れたとき。")]
        [SerializeField] private AudioClip wallCollapseSe;

        [Tooltip("ボスがダメージを受けたとき。")]
        [SerializeField] private AudioClip bossDamageSe;

        [Tooltip("ボスを倒したとき。")]
        [SerializeField] private AudioClip bossDefeatSe;

        [Header("VFX（どれも任意）")]
        [Tooltip("押し潰した場所に出すエフェクト。")]
        [SerializeField] private GameObject crushVfxPrefab;

        [Tooltip("敵を弾で倒した場所に出すエフェクト。")]
        [SerializeField] private GameObject enemyDefeatVfxPrefab;

        [Tooltip("壁が崩れた場所に出すエフェクト。")]
        [SerializeField] private GameObject wallCollapseVfxPrefab;

        [Tooltip("ボスを倒した場所に出すエフェクト。")]
        [SerializeField] private GameObject bossDefeatVfxPrefab;

        [Tooltip("エフェクトが自動で消えるまでの秒数。")]
        [SerializeField] private float vfxLifeTime = 2.0f;

        [Header("画面揺れの強さ（0 で揺らさない）")]
        [Tooltip("押し潰したとき。")]
        [SerializeField] private float crushShakeForce = 0.6f;

        [Tooltip("まとめて押し潰したとき。")]
        [SerializeField] private float multiCrushShakeForce = 1.2f;

        [Tooltip("プレイヤーがダメージを受けたとき。")]
        [SerializeField] private float playerDamageShakeForce = 0.4f;

        [Tooltip("壁が崩れたとき。")]
        [SerializeField] private float wallCollapseShakeForce = 0.5f;

        [Tooltip("ボスがダメージを受けたとき。")]
        [SerializeField] private float bossDamageShakeForce = 0.2f;

        [Tooltip("ボスを倒したとき。")]
        [SerializeField] private float bossDefeatShakeForce = 2.0f;

        [Header("ヒットストップの長さ（実時間の秒、0 で止めない）")]
        [Tooltip("押し潰したとき。")]
        [SerializeField] private float crushHitStop = 0.06f;

        [Tooltip("まとめて押し潰したとき。")]
        [SerializeField] private float multiCrushHitStop = 0.12f;

        [Tooltip("プレイヤーがダメージを受けたとき。")]
        [SerializeField] private float playerDamageHitStop = 0.05f;

        [Tooltip("ボスを倒したとき。")]
        [SerializeField] private float bossDefeatHitStop = 0.4f;

        [Tooltip("ヒットストップ中の時間の速さ（0 で完全停止）。")]
        [Range(0f, 1f)]
        [SerializeField] private float hitStopTimeScale = 0.05f;

        // ---- 購読中の相手（OnDisable で全部解除するために覚えておく） ----
        private GravityController subscribedGravity;
        private readonly List<PlayerController> subscribedPlayers = new List<PlayerController>();
        private readonly List<GravityObjectBase> subscribedGravityObjects = new List<GravityObjectBase>();
        private readonly List<GravityCrate> subscribedCrates = new List<GravityCrate>();
        private readonly List<BossController> subscribedBosses = new List<BossController>();

        // 壁の OnCollapsed は「どの壁か」を教えてくれないので、壁ごとに専用の処理を作って覚えておく
        private readonly Dictionary<BreakableWall, Action> wallCollapseHandlers =
            new Dictionary<BreakableWall, Action>();

        private bool isSubscribed;
        private bool hasStarted;
        private bool hasWarnedNoImpulse;

        private void Awake()
        {
            if (seAudioSource == null)
            {
                seAudioSource = GetComponent<AudioSource>();
            }
            if (seAudioSource == null)
            {
                seAudioSource = gameObject.AddComponent<AudioSource>();
                seAudioSource.playOnAwake = false;
            }
        }

        private void OnEnable()
        {
            // 初回は Start で購読する（ほかのスクリプトの Awake が終わってから探すため）
            if (hasStarted)
            {
                SubscribeAll();
            }
        }

        private void Start()
        {
            SubscribeAll();
            hasStarted = true;
        }

        private void OnDisable()
        {
            UnsubscribeAll();
        }

        // =====================================================================
        // 外から直接呼べる公開メソッド
        // =====================================================================

        /// <summary>
        /// SE を1回鳴らす。clip が null なら何もしない。
        /// </summary>
        /// <param name="clip">鳴らす音。</param>
        /// <param name="volumeScale">音量の倍率（seVolume にかけ算する）。</param>
        public void PlaySe(AudioClip clip, float volumeScale = 1f)
        {
            if (clip == null || seAudioSource == null)
            {
                return;
            }
            seAudioSource.PlayOneShot(clip, seVolume * volumeScale);
        }

        /// <summary>
        /// エフェクトを出して、vfxLifeTime 秒後に消す。prefab が null なら何もしない。
        /// </summary>
        /// <param name="prefab">出すエフェクトのプレハブ。</param>
        /// <param name="position">出す位置。</param>
        /// <returns>出したエフェクト。出さなかったら null。</returns>
        public GameObject SpawnVfx(GameObject prefab, Vector3 position)
        {
            if (prefab == null)
            {
                return null;
            }

            GameObject vfx = Instantiate(prefab, position, Quaternion.identity);
            Destroy(vfx, vfxLifeTime);
            return vfx;
        }

        /// <summary>
        /// 画面を揺らす。impulseSource が未設定、または force が 0 以下なら何もしない。
        /// </summary>
        /// <param name="force">揺れの強さ。</param>
        public void TriggerShake(float force)
        {
            if (force <= 0f)
            {
                return;
            }
            if (impulseSource == null)
            {
                if (!hasWarnedNoImpulse)
                {
                    Debug.LogWarning($"{name}: CinemachineImpulseSource が設定されていないため、画面は揺れません。");
                    hasWarnedNoImpulse = true;
                }
                return;
            }
            impulseSource.GenerateImpulseWithForce(force);
        }

        /// <summary>
        /// ヒットストップを起こす。HitStopManager がシーンに無ければ自動で作る。
        /// </summary>
        /// <param name="duration">止める長さ（実時間の秒）。0 以下なら何もしない。</param>
        public void TriggerHitStop(float duration)
        {
            if (duration <= 0f)
            {
                return;
            }

            if (HitStopManager.Instance == null)
            {
                GameObject managerObject = new GameObject("HitStopManager");
                managerObject.AddComponent<HitStopManager>();
            }
            HitStopManager.Instance.TriggerHitStop(duration, hitStopTimeScale);
        }

        /// <summary>
        /// 後から生まれた重力ギミック（ボスが出した瓦礫など）の演出も鳴るように登録する。
        /// </summary>
        public void RegisterGravityObject(GravityObjectBase gravityObject)
        {
            if (gravityObject == null || subscribedGravityObjects.Contains(gravityObject))
            {
                return;
            }

            gravityObject.OnCrushedTarget += HandleCrushedTarget;
            subscribedGravityObjects.Add(gravityObject);

            GravityCrate crate = gravityObject as GravityCrate;
            if (crate != null)
            {
                crate.OnMultiCrush += HandleMultiCrush;
                subscribedCrates.Add(crate);
            }

            BreakableWall wall = gravityObject as BreakableWall;
            if (wall != null && !wallCollapseHandlers.ContainsKey(wall))
            {
                // どの壁が崩れたか分かるように、壁ごとの処理を作る
                Action handler = () => HandleWallCollapsed(wall);
                wall.OnCollapsed += handler;
                wallCollapseHandlers.Add(wall, handler);
            }
        }

        // =====================================================================
        // 購読
        // =====================================================================

        /// <summary>シーン内の対象を探して、すべてのイベントを購読する。</summary>
        private void SubscribeAll()
        {
            if (isSubscribed)
            {
                return;
            }
            isSubscribed = true;

            // 重力
            subscribedGravity = GravityController.Instance;
            if (subscribedGravity != null)
            {
                subscribedGravity.OnGravityChanged += HandleGravityChanged;
            }

            // プレイヤー
            PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
            foreach (PlayerController player in players)
            {
                player.OnShotFired += HandleShotFired;
                player.OnHpChanged += HandlePlayerHpChanged;
                subscribedPlayers.Add(player);
            }

            // 重力ギミック（箱・瓦礫・崩れる壁）
            GravityObjectBase[] gravityObjects = FindObjectsByType<GravityObjectBase>(FindObjectsSortMode.None);
            foreach (GravityObjectBase gravityObject in gravityObjects)
            {
                RegisterGravityObject(gravityObject);
            }

            // ボス
            BossController[] bosses = FindObjectsByType<BossController>(FindObjectsSortMode.None);
            foreach (BossController boss in bosses)
            {
                boss.OnDamaged += HandleBossDamaged;
                boss.OnDefeated += HandleBossDefeated;
                boss.OnObjectSpawned += HandleBossSpawnedObject;
                subscribedBosses.Add(boss);
            }

            // 敵（どの敵が倒れても呼ばれる static イベント）
            EnemyController.OnAnyEnemyDefeated += HandleEnemyDefeated;
        }

        /// <summary>すべてのイベントの購読を解除する。</summary>
        private void UnsubscribeAll()
        {
            if (!isSubscribed)
            {
                return;
            }
            isSubscribed = false;

            // ※ リストに入っているのは購読したときに見つけたオブジェクト。
            //   もう Destroy されていても、C# のイベントの解除はそのまま安全にできる。
            if (subscribedGravity != null)
            {
                subscribedGravity.OnGravityChanged -= HandleGravityChanged;
            }
            subscribedGravity = null;

            foreach (PlayerController player in subscribedPlayers)
            {
                player.OnShotFired -= HandleShotFired;
                player.OnHpChanged -= HandlePlayerHpChanged;
            }
            subscribedPlayers.Clear();

            foreach (GravityObjectBase gravityObject in subscribedGravityObjects)
            {
                gravityObject.OnCrushedTarget -= HandleCrushedTarget;
            }
            subscribedGravityObjects.Clear();

            foreach (GravityCrate crate in subscribedCrates)
            {
                crate.OnMultiCrush -= HandleMultiCrush;
            }
            subscribedCrates.Clear();

            foreach (KeyValuePair<BreakableWall, Action> pair in wallCollapseHandlers)
            {
                pair.Key.OnCollapsed -= pair.Value;
            }
            wallCollapseHandlers.Clear();

            foreach (BossController boss in subscribedBosses)
            {
                boss.OnDamaged -= HandleBossDamaged;
                boss.OnDefeated -= HandleBossDefeated;
                boss.OnObjectSpawned -= HandleBossSpawnedObject;
            }
            subscribedBosses.Clear();

            EnemyController.OnAnyEnemyDefeated -= HandleEnemyDefeated;
        }

        // =====================================================================
        // イベントを受け取ったときの演出
        // =====================================================================

        private void HandleGravityChanged(GravityDirection newDirection)
        {
            PlaySe(gravityFlipSe);
        }

        private void HandleShotFired(bool isCharged)
        {
            PlaySe(isCharged ? chargeShotSe : normalShotSe);
        }

        /// <summary>
        /// プレイヤーの HP が変わったとき。
        /// HP が回復する仕組みは無く、開始時は満タン（hp == maxHp）で呼ばれるので、
        /// 「満タンより少ない」ときはダメージを受けたときだとわかる。
        /// </summary>
        private void HandlePlayerHpChanged(int hp, int maxHp)
        {
            if (hp >= maxHp)
            {
                return;
            }

            PlaySe(playerDamageSe);
            TriggerShake(playerDamageShakeForce);
            TriggerHitStop(playerDamageHitStop);
        }

        private void HandleCrushedTarget(GameObject target)
        {
            PlaySe(crushSe);
            if (target != null)
            {
                SpawnVfx(crushVfxPrefab, target.transform.position);
            }
            TriggerShake(crushShakeForce);
            TriggerHitStop(crushHitStop);
        }

        private void HandleMultiCrush(int crushCount)
        {
            PlaySe(multiCrushSe);
            TriggerShake(multiCrushShakeForce);
            TriggerHitStop(multiCrushHitStop);
        }

        private void HandleWallCollapsed(BreakableWall wall)
        {
            PlaySe(wallCollapseSe);
            if (wall != null)
            {
                SpawnVfx(wallCollapseVfxPrefab, wall.transform.position);
            }
            TriggerShake(wallCollapseShakeForce);
        }

        /// <summary>
        /// 敵が倒れたとき。押し潰しの演出は HandleCrushedTarget で鳴らすので、ここでは弾で倒したときだけ鳴らす。
        /// </summary>
        private void HandleEnemyDefeated(EnemyController enemy, bool wasCrushed)
        {
            if (wasCrushed)
            {
                return;
            }

            PlaySe(enemyDefeatSe);
            if (enemy != null)
            {
                SpawnVfx(enemyDefeatVfxPrefab, enemy.transform.position);
            }
        }

        private void HandleBossDamaged(bool isCrush)
        {
            PlaySe(bossDamageSe);
            TriggerShake(bossDamageShakeForce);
        }

        private void HandleBossDefeated()
        {
            PlaySe(bossDefeatSe);

            // どのボスが倒れたか分からないので、倒れているボスの位置にエフェクトを出す
            foreach (BossController boss in subscribedBosses)
            {
                if (boss != null && !boss.IsAlive)
                {
                    SpawnVfx(bossDefeatVfxPrefab, boss.transform.position);
                }
            }

            TriggerShake(bossDefeatShakeForce);
            TriggerHitStop(bossDefeatHitStop);
        }

        /// <summary>ボスが瓦礫などを出したら、その演出も鳴るように登録する。</summary>
        private void HandleBossSpawnedObject(GameObject spawned)
        {
            if (spawned == null)
            {
                return;
            }

            GravityObjectBase gravityObject = spawned.GetComponent<GravityObjectBase>();
            if (gravityObject != null)
            {
                RegisterGravityObject(gravityObject);
            }
        }
    }
}
