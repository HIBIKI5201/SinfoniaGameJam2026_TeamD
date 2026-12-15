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
        // 時間が普通の速さで進むときの Time.timeScale
        private const float NormalTimeScale = 1f;

        // TriggerHitStop で時間の速さを省略したときの値（ほぼ停止）
        private const float DefaultHitStopTimeScale = 0.05f;

        /// <summary>シーンに1つだけあるこのマネージャー。無ければ null。</summary>
        public static HitStopManager Instance { get; private set; }

        /// <summary>ヒットストップ中なら true。</summary>
        public bool IsHitStopping => _hitStopRoutine != null;

        private Coroutine _hitStopRoutine;
        private float _hitStopEndTime; // ヒットストップが終わる時刻（Time.unscaledTime 基準）
        private float _currentTimeScale = NormalTimeScale;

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
        public void TriggerHitStop(float duration, float hitStopTimeScale = DefaultHitStopTimeScale)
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
                _hitStopEndTime = Mathf.Max(_hitStopEndTime, endTime);
                _currentTimeScale = Mathf.Min(_currentTimeScale, scale);
                Time.timeScale = _currentTimeScale;
                return;
            }

            _hitStopEndTime = endTime;
            _currentTimeScale = scale;
            Time.timeScale = _currentTimeScale;
            _hitStopRoutine = StartCoroutine(HitStopRoutine());
        }

        /// <summary>
        /// ヒットストップをすぐにやめて、時間の速さを 1 に戻す。
        /// </summary>
        public void CancelHitStop()
        {
            if (_hitStopRoutine != null)
            {
                StopCoroutine(_hitStopRoutine);
                _hitStopRoutine = null;
                Time.timeScale = NormalTimeScale;
            }
            _currentTimeScale = NormalTimeScale;
        }

        /// <summary>
        /// 終わる時刻まで実時間で待ってから、時間の速さを 1 に戻す。
        /// 途中で延長されても、ループでもう一度待つ。
        /// </summary>
        private IEnumerator HitStopRoutine()
        {
            while (Time.unscaledTime < _hitStopEndTime)
            {
                float remaining = _hitStopEndTime - Time.unscaledTime;
                yield return new WaitForSecondsRealtime(remaining);
            }

            _hitStopRoutine = null;
            _currentTimeScale = NormalTimeScale;
            Time.timeScale = NormalTimeScale;
        }
    }
}
