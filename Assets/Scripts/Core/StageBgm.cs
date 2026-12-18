using DG.Tweening;
using UnityEngine;
using UnityEngine.Audio;

namespace GravityGame.Core
{
    public sealed class StageBgm : MonoBehaviour
    {
        [SerializeField] private AudioMixerGroup _output;
        [SerializeField] private AudioClip _track;
        [SerializeField] private AudioClip _bossTrack;
        [SerializeField] private bool _isOpening;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.4f;

        private InGameManager _manager;
        private AudioSource _main;
        private AudioSource _boss;

        private void Start()
        {
            _main = CreateSource(_track);
            Fade.Darkening += StopMusic;
            if (_isOpening)
            {
                SetPlaying(_main, true, 1f);
                return;
            }

            if (_bossTrack != null) _boss = CreateSource(_bossTrack);
            _manager = InGameManager.Instance;
            if (_manager == null) return;
            _manager.OnStateChanged += ChangeMusic;
            ChangeMusic(GameState.Title, _manager.CurrentState);
        }

        private AudioSource CreateSource(AudioClip clip)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.outputAudioMixerGroup = _output;
            source.volume = 0f;
            source.clip = clip;
            return source;
        }

        private void ChangeMusic(GameState previous, GameState next)
        {
            float duration = next == GameState.Boss ? 1.5f : 1f;
            SetPlaying(_main, next == GameState.Chase, duration);
            SetPlaying(_boss, next == GameState.Boss, duration);
        }

        private void StopMusic()
        {
            SetPlaying(_main, false, 1f);
            SetPlaying(_boss, false, 1f);
        }

        private void SetPlaying(AudioSource source, bool play, float duration)
        {
            if (source == null || source.clip == null) return;
            DOTween.Kill(source);
            if (play && !source.isPlaying) source.Play();
            Tween tween = source.DOFade(play ? _volume : 0f, duration)
                .SetEase(Ease.InOutSine).SetUpdate(true).SetLink(gameObject);
            if (!play) tween.OnComplete(source.Stop);
        }

        private void OnDestroy()
        {
            Fade.Darkening -= StopMusic;
            if (_manager != null) _manager.OnStateChanged -= ChangeMusic;
        }
    }
}
