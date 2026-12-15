using System.Collections;
using UnityEngine;

namespace GravityGame.Feedback
{
    /// <summary>
    /// ヒットストップ（一瞬だけ時間をほぼ止める演出）を管理する。シーンに1つだけ置く。
    /// 終わったとき・無効になったとき・消えたときに、必ず Time.timeScale を 1 に戻す。
    /// </summary>
    public class HitStopManager : MonoBehaviour
    {
        /// <summary>シーンに1つだけあるこのマネージャー。無ければ null。</summary>
        public static HitStopManager Instance { get; private set; }

        /// <summary>ヒットストップ中なら true。</summary>
        public bool IsHitStopping => hitStopRoutine != null;

        private Coroutine hitStopRoutine;
        private float hitStopEndTime;      // ヒットストップが終わる時刻（Time.unscaledTime 基準）
        private float currentTimeScale = 1f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("HitStopManager がシーンに2つあります。後から来た方を削除します。");
                Destroy(this);
                return;
            }

            Instance = this;
        }

        private void OnDisable()
        {
            // 無効になったときに止まったままにならないようにする
            CancelHitStop();
        }

        private void OnDestroy()
        {
            CancelHitStop();

            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// ヒットストップを始める。すでにヒットストップ中なら、終わる時刻が遅い方に延ばす。
        /// </summary>
        /// <param name="duration">止める長さ（実時間の秒）。</param>
        /// <param name="hitStopTimeScale">止めている間の時間の速さ（0 で完全停止、0.05 でほぼ停止）。</param>
        public void TriggerHitStop(float duration, float hitStopTimeScale = 0.05f)
        {
            if (duration <= 0f || !isActiveAndEnabled)
            {
                return;
            }

            float scale = Mathf.Clamp01(hitStopTimeScale);
            float endTime = Time.unscaledTime + duration;

            if (IsHitStopping)
            {
                // 残り時間が長い方を優先し、より強く止める方の速さを使う
                hitStopEndTime = Mathf.Max(hitStopEndTime, endTime);
                currentTimeScale = Mathf.Min(currentTimeScale, scale);
                Time.timeScale = currentTimeScale;
                return;
            }

            hitStopEndTime = endTime;
            currentTimeScale = scale;
            Time.timeScale = currentTimeScale;
            hitStopRoutine = StartCoroutine(HitStopRoutine());
        }

        /// <summary>
        /// ヒットストップをすぐにやめて、時間の速さを 1 に戻す。
        /// </summary>
        public void CancelHitStop()
        {
            if (hitStopRoutine != null)
            {
                StopCoroutine(hitStopRoutine);
                hitStopRoutine = null;
                Time.timeScale = 1f;
            }
            currentTimeScale = 1f;
        }

        /// <summary>
        /// 終わる時刻まで実時間で待ってから、時間の速さを 1 に戻す。
        /// 途中で延長されても、ループでもう一度待つ。
        /// </summary>
        private IEnumerator HitStopRoutine()
        {
            while (Time.unscaledTime < hitStopEndTime)
            {
                float remaining = hitStopEndTime - Time.unscaledTime;
                yield return new WaitForSecondsRealtime(remaining);
            }

            hitStopRoutine = null;
            currentTimeScale = 1f;
            Time.timeScale = 1f;
        }
    }
}
