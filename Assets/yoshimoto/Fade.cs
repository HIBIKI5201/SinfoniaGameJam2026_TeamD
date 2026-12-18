using UnityEngine;
using DG.Tweening;

public class Fade : MonoBehaviour
{
    public static event System.Action Darkening;
    public static Fade Instance { get; private set; }
    [SerializeField] CanvasGroup _fadeObject;
    [SerializeField] GameObject _fadeCanvas;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public Tween FadeIn()
    {
        Darkening?.Invoke();
        _fadeCanvas.SetActive(true);
        return _fadeObject.DOFade(1f, 1f);
    }

    public Tween FadeOut()
    {
        return _fadeObject.DOFade(0f, 1f).OnComplete(() =>
        {
            _fadeCanvas.SetActive(false);
        });
    }

}
