using UnityEngine;
using DG.Tweening;

public class Fade : MonoBehaviour
{
    public static Fade Instance { get; private set; }
    [SerializeField] CanvasGroup _fadeObject;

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

    public void FadeIn()
    {
        _fadeObject.DOFade(1f, 1f).OnComplete(() =>
        {
            // フェード終了後の処理
            Debug.Log("FadeIn終了");
        });
    }

    public void FadeOut()
    {
        _fadeObject.DOFade(0f, 1f).OnComplete(() =>
        {
            // フェード終了後の処理
            Debug.Log("FadeIn終了");
        });
    }

}
