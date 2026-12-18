using DG.Tweening;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainTitleScript : MonoBehaviour , IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    enum TitekButton
    {
        StartButton,
        SettingButton,
        ExitButton,
        CloseSettingButton
    }
    [SerializeField] TitekButton _button;
    [SerializeField] string _buttonName;
    [SerializeField] GameObject _settingObj;
    [SerializeField] Sprite _defaultButtonSprite;
    [SerializeField] Sprite _onButtonSprite;

    Image _image;
    void Start()
    {
        _image = GetComponent<Image>();
    }
    public void OnPointerClick(PointerEventData eventData)
    {
        switch(_button)
        {
            case TitekButton.StartButton:
                Fade.Instance.FadeIn().OnComplete(() =>
                {
                    SceneManager.LoadScene(_buttonName);
                });
                
                break;
            case TitekButton.SettingButton:
                _settingObj.SetActive(true);
                break;
            case TitekButton.ExitButton:
#if UNITY_EDITOR
                EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
                break;
            case TitekButton.CloseSettingButton:
                _settingObj.SetActive(false);
                break;
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        _image.sprite = _onButtonSprite;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _image.sprite = _defaultButtonSprite;
    }
}
