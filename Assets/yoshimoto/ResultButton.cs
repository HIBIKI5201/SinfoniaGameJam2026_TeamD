using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class ResultButton : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] Sprite _defaultButtonSprite;
    [SerializeField] Sprite _onButtonSprite;

    Image _image;
    void Start()
    {
        _image = GetComponent<Image>();
    }
    public void OnPointerClick(PointerEventData eventData)
    {
        GravityGame.UI.GameFlowUI.Transition(() => SceneManager.LoadScene("Taitl"));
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
