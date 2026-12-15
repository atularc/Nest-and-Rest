using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AnimalHomes
{
    /// <summary>
    /// Press feedback for the matte buttons: the face (content) drops by the lip height while held,
    /// so the darker base lip disappears (design doc: pressed state removes the lip).
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class UIButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public RectTransform face;
        public float lip = 8f;
        public Image faceImage;
        public Image lipImage;
        Vector2 rest;
        bool down;

        void Awake() { if (face) rest = face.anchoredPosition; }

        public void OnPointerDown(PointerEventData e)
        {
            if (!GetComponent<Button>().interactable) return;
            down = true;
            if (face) face.anchoredPosition = rest + Vector2.down * lip;
            AudioService.I?.Play(AudioService.I.art.tap, 1f, 0.6f);
        }

        public void OnPointerUp(PointerEventData e) => Release();
        public void OnPointerExit(PointerEventData e) => Release();

        void Release()
        {
            if (!down) return;
            down = false;
            if (face) face.anchoredPosition = rest;
        }

        public void SetEnabled(bool on)
        {
            GetComponent<Button>().interactable = on;
            var cg = GetComponent<CanvasGroup>();
            if (cg) cg.alpha = on ? 1f : 0.5f;
        }
    }
}
