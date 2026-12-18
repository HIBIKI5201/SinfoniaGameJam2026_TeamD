using GravityGame.Core;
using GravityGame.Player;
using UnityEngine;

namespace GravityGame.Gimmicks
{
    [RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D))]
    public sealed class RecoveryItem : MonoBehaviour
    {
        private const float FlashDuration = 0.18f;
        private const float BobHeight = 0.12f;
        private const float BobSpeed = 3f;

        [SerializeField, Min(1)] private int _healAmount = 1;

        private SpriteRenderer _heart;
        private Vector3 _origin;
        private bool _isCollected;
        private float _flashTime;

        private void Awake()
        {
            _heart = GetComponent<SpriteRenderer>();
            _origin = transform.localPosition;
        }

        private void Update()
        {
            if (!_isCollected)
            {
                transform.localPosition = _origin + Vector3.up * (BobHeight * Mathf.Sin(Time.time * BobSpeed));
                return;
            }

            _flashTime += Time.deltaTime;
            _heart.color = Color.Lerp(Color.white, Color.clear, _flashTime / FlashDuration);
            if (_flashTime >= FlashDuration)
            {
                Destroy(gameObject);
            }
        }

        private void OnTriggerEnter2D(Collider2D other) => TryCollect(other);

        // Allow recovery if damage occurs while a player is already touching the heart.
        private void OnTriggerStay2D(Collider2D other) => TryCollect(other);

        private void TryCollect(Collider2D other)
        {
            if (_isCollected || other.GetComponentInParent<PlayerController>() == null)
            {
                return;
            }

            var manager = InGameManager.Instance;
            if (manager == null || !manager.TryHealTeam(_healAmount))
            {
                return;
            }

            _isCollected = true;
            GetComponent<BoxCollider2D>().enabled = false;
            _heart.color = Color.white;
        }
    }
}
