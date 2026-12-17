using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GravityGame.UI
{
    /// <summary>
    /// チーム共有 HP を「アイコンの個数」で表示する（例：ハートが 6 個並び、ダメージで 1 個ずつ空になる）。
    /// アイコンの数は最大 HP に合わせて自動で増減する。
    /// イラストと色は Inspector から差し替えられるので、コードを触らずに見た目を変えられる。
    /// </summary>
    public class HealthIconView : MonoBehaviour
    {
        // 複製したアイコンにつける名前（例：HealthIcon_01）
        private const string IconNamePrefix = "HealthIcon_";
        private const string IconNumberFormat = "00";

        // 色の初期値（RGBA、0〜1）
        private static readonly Color DefaultFullColor = new Color(0.3f, 0.92f, 0.45f, 1f);
        private static readonly Color DefaultEmptyColor = new Color(0.25f, 0.25f, 0.3f, 0.45f);
        private static readonly Color DefaultLowHpColor = new Color(1f, 0.35f, 0.2f, 1f);

        // ピンチとみなす残り HP の割合の初期値
        private const float DefaultLowHpRatio = 0.34f;

        [Header("アイコンの配置")]
        [Tooltip("アイコンを並べる親。未設定ならこのオブジェクト自身。Horizontal Layout Group をつけると自動で横に並ぶ。")]
        [SerializeField] private Transform _iconContainer;

        [Tooltip("アイコンが足りないときに複製するひな形。実行時は非表示になる。")]
        [SerializeField] private Image _iconTemplate;

        [Header("見た目（イラスト差し替え用）")]
        [Tooltip("HP が残っているときのイラスト（任意）。未設定ならひな形の画像をそのまま使う。")]
        [SerializeField] private Sprite _fullSprite;

        [Tooltip("ダメージを受けて空になったときのイラスト（任意）。未設定ならひな形の画像をそのまま使う。")]
        [SerializeField] private Sprite _emptySprite;

        [Tooltip("HP が残っているときの色。イラストそのままの色を出したいときは白にする。")]
        [SerializeField] private Color _fullColor = DefaultFullColor;

        [Tooltip("空になったときの色。")]
        [SerializeField] private Color _emptyColor = DefaultEmptyColor;

        [Tooltip("HP がピンチのときに色を変えるか。")]
        [SerializeField] private bool _shouldUseLowHpColor = true;

        [Tooltip("ピンチとみなす残り HP の割合（0〜1）。例：0.34 なら 3 分の 1 以下でピンチ。")]
        [Range(0f, 1f)]
        [SerializeField] private float _lowHpRatio = DefaultLowHpRatio;

        [Tooltip("ピンチのときの色。")]
        [SerializeField] private Color _lowHpColor = DefaultLowHpColor;

        // 今使っているアイコンの一覧
        private readonly List<Image> _icons = new List<Image>();

        // ひな形にもともと設定されていたイラスト（差し替え用イラストが未設定のときに使う）
        private Sprite _originalSprite;

        private bool _isInitialized;

        /// <summary>
        /// HP をアイコンに反映する。
        /// </summary>
        /// <param name="currentHp">今の HP。</param>
        /// <param name="maxHp">最大 HP（アイコンの数になる）。</param>
        public void SetHealth(int currentHp, int maxHp)
        {
            InitializeIfNeeded();

            int iconCount = Mathf.Max(0, maxHp);
            int filledCount = Mathf.Clamp(currentHp, 0, iconCount);

            AdjustIconCount(iconCount);

            // ピンチかどうか（最大 HP が 0 のときは割り算しない）
            bool isLowHp = _shouldUseLowHpColor && iconCount > 0
                && (float)filledCount / iconCount <= _lowHpRatio;
            Color filledColor = isLowHp ? _lowHpColor : _fullColor;

            // ひな形が無くてアイコンを増やせなかったときに備えて、実際にある数までだけ塗る
            int shownCount = Mathf.Min(iconCount, _icons.Count);
            for (int i = 0; i < shownCount; i++)
            {
                Image icon = _icons[i];
                bool isFilled = i < filledCount;
                if (isFilled)
                {
                    icon.sprite = _fullSprite != null ? _fullSprite : _originalSprite;
                    icon.color = filledColor;
                }
                else
                {
                    icon.sprite = _emptySprite != null ? _emptySprite : _originalSprite;
                    icon.color = _emptyColor;
                }
            }
        }

        /// <summary>
        /// 最初の 1 回だけ、ひな形を隠し、エディタで並べておいたアイコンを回収する。
        /// </summary>
        private void InitializeIfNeeded()
        {
            if (_isInitialized)
            {
                return;
            }
            _isInitialized = true;

            if (_iconContainer == null)
            {
                _iconContainer = transform;
            }

            if (_iconTemplate != null)
            {
                _originalSprite = _iconTemplate.sprite;
                _iconTemplate.gameObject.SetActive(false);
            }

            // 親の直下にすでにあるアイコン（エディタでのプレビュー用など）をそのまま使う
            foreach (Transform child in _iconContainer)
            {
                Image image = child.GetComponent<Image>();
                if (image == null || image == _iconTemplate)
                {
                    continue;
                }
                _icons.Add(image);

                // ひな形がなければ、最初に見つけたアイコンの画像を元のイラストとして控える
                if (_originalSprite == null)
                {
                    _originalSprite = image.sprite;
                }
            }
        }

        /// <summary>
        /// アイコンの数を iconCount 個に合わせる。足りなければ複製し、多ければ余りを隠す。
        /// </summary>
        private void AdjustIconCount(int iconCount)
        {
            // 足りない分をひな形から作る
            while (_icons.Count < iconCount)
            {
                if (_iconTemplate == null)
                {
                    Debug.LogWarning($"{name}: アイコンのひな形（Icon Template）が未設定のため、アイコンを増やせません。");
                    break;
                }

                Image newIcon = Instantiate(_iconTemplate, _iconContainer);
                int number = _icons.Count + 1;
                newIcon.name = IconNamePrefix + number.ToString(IconNumberFormat);
                _icons.Add(newIcon);
            }

            // 使う分は表示し、余りは隠す
            for (int i = 0; i < _icons.Count; i++)
            {
                bool isUsed = i < iconCount;
                GameObject iconObject = _icons[i].gameObject;
                if (iconObject.activeSelf != isUsed)
                {
                    iconObject.SetActive(isUsed);
                }
            }
        }
    }
}
